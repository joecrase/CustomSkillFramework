using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    /// <summary>
    /// Temporarily substitutes higher-level custom guild rank skills into the player's lowest
    /// vanilla guild skill slots while <see cref="DaggerfallGuildServicePopupWindow"/> (and its
    /// join confirmation prompt) is open, then restores original vanilla skill levels on close.
    /// </summary>
    /// <seealso cref="CustomGuildRegistry"/>
    /// <seealso cref="CustomGuildTrainingHook"/>
    public static class CustomGuildProgressionHook
    {
        private static bool isHooked = false;
        private static int lastAppliedGuildFactionId = -1;
        private static bool awaitingJoinPopup = false;
        private static readonly Dictionary<DFCareer.Skills, short> temporarySkillOverrides =
            new Dictionary<DFCareer.Skills, short>();

        // Verified against DaggerfallGuildServicePopupWindow.cs line 64 (protected IGuild guild;)
        private static readonly FieldInfo guildWindowGuildField =
            typeof(DaggerfallGuildServicePopupWindow).GetField("guild", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>
        /// Subscribes to <see cref="WindowRouter"/> window-change notifications once per session.
        /// </summary>
        public static void Initialize()
        {
            CustomSkillFrameworkMod.LogTrace($"CustomGuildProgressionHook.Initialize: enter (alreadyHooked={isHooked}).");
            if (isHooked)
            {
                CustomSkillFrameworkMod.LogTrace("CustomGuildProgressionHook.Initialize: early exit (already initialized).");
                return;
            }

            WindowRouter.OnAnyWindowChange(OnWindowChange);
            isHooked = true;
            CustomSkillFrameworkMod.LogTrace("CustomGuildProgressionHook.Initialize: exit (initialized=true).");
        }


        private static void OnWindowChange(IUserInterfaceWindow topWindow)
        {
            if (topWindow is DaggerfallGuildServicePopupWindow guildWindow)
            {
                awaitingJoinPopup = true;
                ApplyCustomGuildSkillOverrides(guildWindow);
            }
            else if (topWindow is DaggerfallMessageBox msgBox &&
                     (awaitingJoinPopup || msgBox.PreviousWindow is DaggerfallGuildServicePopupWindow))
            {
                // Keep overrides active through JoinButton_OnMouseClick (which closes the guild popup
                // right before calling guild.IsEligibleToJoin(playerEntity) and pushing this MessageBox)
                awaitingJoinPopup = false;
            }
            else if (awaitingJoinPopup)
            {
                // Transient window state between guildWindow.CloseWindow() and join confirmation MessageBox.Show()
                awaitingJoinPopup = false;
            }
            else
            {
                awaitingJoinPopup = false;
                RestoreTemporarySkillOverrides();
            }
        }

        /// <summary>
        /// Evaluates custom rank-eligible skills for the guild backing <paramref name="guildWindow"/>
        /// and temporarily writes higher custom skill levels into the lowest-valued vanilla guild slots.
        /// </summary>
        private static void ApplyCustomGuildSkillOverrides(DaggerfallGuildServicePopupWindow guildWindow)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomGuildProgressionHook.ApplyCustomGuildSkillOverrides: enter (hasWindow={guildWindow != null}).");

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomGuildProgressionHook.ApplyCustomGuildSkillOverrides: early exit (player is null).");
                return;
            }

            IGuild guild = guildWindowGuildField?.GetValue(guildWindow) as IGuild;
            if (guild == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomGuildProgressionHook.ApplyCustomGuildSkillOverrides: early exit (guild is null).");
                return;
            }

            int factionId = guild.GetFactionId();
            if (temporarySkillOverrides.Count > 0 && lastAppliedGuildFactionId != factionId)
                RestoreTemporarySkillOverrides();

            List<GuildCustomSkillBinding> customRankSkills = CustomGuildRegistry.GetRankSkillsForGuild(guild);
            if (customRankSkills.Count == 0)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomGuildProgressionHook.ApplyCustomGuildSkillOverrides: early exit (0 custom rank skills for '{guild.GetGuildName()}', factionId={factionId}).");
                return;
            }

            List<DFCareer.Skills> vanillaGuildSkills = ResolveGuildSkillsSafe(guild, guildWindow);
            if (vanillaGuildSkills == null || vanillaGuildSkills.Count == 0)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomGuildProgressionHook.ApplyCustomGuildSkillOverrides: early exit (0 vanilla guild skills for '{guild.GetGuildName()}').");
                return;
            }

            List<short> customValues = CollectSortedCustomRankValues(player, customRankSkills);
            List<KeyValuePair<DFCareer.Skills, short>> vanillaOrdered = CollectSortedVanillaGuildValues(player, vanillaGuildSkills);
            int appliedCount = SwapHighestCustomIntoLowestVanilla(player, customValues, vanillaOrdered);

            if (appliedCount > 0)
                lastAppliedGuildFactionId = factionId;

            CustomSkillFrameworkMod.LogTrace($"CustomGuildProgressionHook.ApplyCustomGuildSkillOverrides: exit (guild='{guild.GetGuildName()}', factionId={factionId}, customRankSkills={customRankSkills.Count}, appliedCount={appliedCount}).");
        }

        /// <summary>
        /// Collects effective custom skill levels for <paramref name="customRankSkills"/> sorted highest-first.
        /// </summary>
        private static List<short> CollectSortedCustomRankValues(PlayerEntity player, List<GuildCustomSkillBinding> customRankSkills)
        {
            bool useBaseLevel = player.Career != null && player.Career.AdvancementMultiplier > 0;
            var customValues = new List<short>(customRankSkills.Count);
            for (int i = 0; i < customRankSkills.Count; i++)
            {
                string skillId = customRankSkills[i].SkillId;
                short val = useBaseLevel
                    ? CustomSkillRegistry.GetSkillLevel(skillId)
                    : CustomSkillModifierSystem.GetLiveSkillLevel(skillId);
                customValues.Add(val);
            }
            customValues.Sort((a, b) => b.CompareTo(a));
            return customValues;
        }

        /// <summary>
        /// Collects un-overridden vanilla guild skill values sorted lowest-first so the highest custom
        /// skills replace the weakest vanilla guild skills during promotion/join checks.
        /// </summary>
        private static List<KeyValuePair<DFCareer.Skills, short>> CollectSortedVanillaGuildValues(
            PlayerEntity player,
            List<DFCareer.Skills> vanillaGuildSkills)
        {
            var vanillaOrdered = new List<KeyValuePair<DFCareer.Skills, short>>(vanillaGuildSkills.Count);
            for (int i = 0; i < vanillaGuildSkills.Count; i++)
            {
                DFCareer.Skills vSkill = vanillaGuildSkills[i];
                if (vSkill == DFCareer.Skills.None || vSkill == DFCareer.Skills.Count)
                    continue;

                short currentVal = temporarySkillOverrides.TryGetValue(vSkill, out short origVal)
                    ? origVal
                    : player.Skills.GetPermanentSkillValue(vSkill);

                vanillaOrdered.Add(new KeyValuePair<DFCareer.Skills, short>(vSkill, currentVal));
            }
            vanillaOrdered.Sort((a, b) => a.Value.CompareTo(b.Value));
            return vanillaOrdered;
        }

        /// <summary>
        /// Overwrites the lowest vanilla guild skill slots with higher custom skill values, recording
        /// original values in <see cref="temporarySkillOverrides"/> for restoration when the window closes.
        /// </summary>
        private static int SwapHighestCustomIntoLowestVanilla(
            PlayerEntity player,
            List<short> customValues,
            List<KeyValuePair<DFCareer.Skills, short>> vanillaOrdered)
        {
            int swapSlots = Mathf.Min(customValues.Count, vanillaOrdered.Count);
            int appliedCount = 0;

            for (int i = 0; i < swapSlots; i++)
            {
                DFCareer.Skills targetVanillaSkill = vanillaOrdered[i].Key;
                short vanillaVal = vanillaOrdered[i].Value;
                short customVal = customValues[i];

                if (customVal > vanillaVal)
                {
                    if (!temporarySkillOverrides.ContainsKey(targetVanillaSkill))
                        temporarySkillOverrides[targetVanillaSkill] = vanillaVal;

                    player.Skills.SetPermanentSkillValue(targetVanillaSkill, customVal);
                    appliedCount++;
                }
            }

            return appliedCount;
        }


        private static void RestoreTemporarySkillOverrides()
        {
            if (temporarySkillOverrides.Count == 0)
                return;

            int count = temporarySkillOverrides.Count;
            CustomSkillFrameworkMod.LogTrace($"CustomGuildProgressionHook.RestoreTemporarySkillOverrides: enter (count={count}, factionId={lastAppliedGuildFactionId}).");

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player != null)
            {
                foreach (var kvp in temporarySkillOverrides)
                {
                    player.Skills.SetPermanentSkillValue(kvp.Key, kvp.Value);
                }
            }

            temporarySkillOverrides.Clear();
            lastAppliedGuildFactionId = -1;
            CustomSkillFrameworkMod.LogTrace($"CustomGuildProgressionHook.RestoreTemporarySkillOverrides: exit (restoredCount={count}, hasPlayer={player != null}).");
        }

        private static readonly FieldInfo guildWindowGroupField =
            typeof(DaggerfallGuildServicePopupWindow).GetField("guildGroup", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>
        /// Safely retrieves <see cref="IGuild.GuildSkills"/>, falling back to a concrete guild
        /// template when a base <c>Guild</c> stub throws <see cref="NotImplementedException"/>.
        /// </summary>
        internal static List<DFCareer.Skills> ResolveGuildSkillsSafe(IGuild guild, DaggerfallGuildServicePopupWindow guildWindow = null)
        {
            if (guild == null)
                return null;

            try
            {
                return guild.GuildSkills;
            }
            catch (NotImplementedException)
            {
                if (guildWindow != null && guildWindowGroupField != null &&
                    guildWindowGroupField.GetValue(guildWindow) is FactionFile.GuildGroups grp)
                {
                    IGuild concrete = CustomGuildRegistry.CreateConcreteGuildTemplate(grp);
                    if (concrete != null)
                    {
                        try
                        {
                            return concrete.GuildSkills;
                        }
                        catch (NotImplementedException ex)
                        {
                            // Fallback template also lacked GuildSkills implementation; treat guild as having no skill list
                            CustomSkillFrameworkMod.LogTrace($"CustomGuildProgressionHook.ResolveGuildSkillsSafe: concrete template for {grp} threw NotImplementedException ({ex.Message}).");
                        }
                    }
                }
                return null;
            }
        }
    }
}
