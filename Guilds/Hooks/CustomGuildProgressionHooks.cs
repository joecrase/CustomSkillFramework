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
            {
                RestoreTemporarySkillOverrides();
            }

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



            List<short> customValues = new List<short>(customRankSkills.Count);
            for (int i = 0; i < customRankSkills.Count; i++)
            {
                string skillId = customRankSkills[i].SkillId;
                short val = player.Career != null && player.Career.AdvancementMultiplier > 0
                    ? CustomSkillRegistry.GetSkillLevel(skillId)
                    : CustomSkillModifierSystem.GetLiveSkillLevel(skillId);
                customValues.Add(val);
            }
            customValues.Sort((a, b) => b.CompareTo(a));

            List<KeyValuePair<DFCareer.Skills, short>> vanillaOrdered = new List<KeyValuePair<DFCareer.Skills, short>>();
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
                    {
                        temporarySkillOverrides[targetVanillaSkill] = vanillaVal;
                    }
                    player.Skills.SetPermanentSkillValue(targetVanillaSkill, customVal);
                    appliedCount++;
                }
            }

            if (appliedCount > 0)
            {
                lastAppliedGuildFactionId = factionId;
            }
            CustomSkillFrameworkMod.LogTrace($"CustomGuildProgressionHook.ApplyCustomGuildSkillOverrides: exit (guild='{guild.GetGuildName()}', factionId={factionId}, customRankSkills={customRankSkills.Count}, appliedCount={appliedCount}).");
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
                        try { return concrete.GuildSkills; } catch { }
                    }
                }
                return null;
            }
        }
    }
}
