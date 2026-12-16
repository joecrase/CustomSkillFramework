using System.Collections.Generic;
using System.Reflection;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Finalizes custom career skills after character creation, backfills any legacy
    /// <see cref="DFCareer.Skills.None"/> career slots with safe placeholder skills so external
    /// mods never index <c>SkillUses[-1]</c>, and zeroes out placeholder vanilla skill values
    /// while preserving their original base values for UI display.
    /// </summary>
    /// <seealso cref="CustomClassCreationHook"/>
    /// <seealso cref="CharacterCreationStaging"/>
    internal static class PlaceholderSkillNeutralizer
    {
        private static readonly FieldInfo playerEntitySkillsField =
            typeof(PlayerEntity).GetField(DfuReflectionKeys.FIELD_SKILLS, BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly Dictionary<DFCareer.Skills, short> originalPlaceholderBaseValues =
            new Dictionary<DFCareer.Skills, short>();

        private static int lastNeutralizedPlayerInstanceId = 0;

        /// <summary>
        /// Captures post-biography final levels for all custom career slots on <paramref name="targetPlayer"/>,
        /// promotes pending creation tiers into active player skill records, and neutralizes placeholder skills.
        /// </summary>
        internal static void FinalizeCustomSkillsOnCreatedCharacter(PlayerEntity targetPlayer = null)
        {
            PlayerEntity player = targetPlayer ?? GameManager.Instance?.PlayerEntity;
            CustomSkillFrameworkMod.LogTrace($"PlaceholderSkillNeutralizer.FinalizeCustomSkillsOnCreatedCharacter: enter (hasPlayer={player != null}, hasCareer={player?.Career != null}).");

            if (player == null || player.Career == null)
            {
                CharacterCreationStaging.ApplyPendingCreationTiers();
                CustomSkillFrameworkMod.LogTrace("PlaceholderSkillNeutralizer.FinalizeCustomSkillsOnCreatedCharacter: early exit (player or career is null; applied pending tiers only).");
                return;
            }

            DFCareer career = player.Career;
            var placeholders = new List<DFCareer.Skills>();
            for (int slot = 0; slot < 12; slot++)
            {
                DFCareer.Skills skill = CustomCreateCharCustomClassHook.GetCareerSlotSkill(career, slot);
                CustomSkillDefinition def = CharacterCreationStaging.GetPendingDefinitionForPlaceholder(skill);
                if (def != null)
                {
                    short finalSummaryValue = player.Skills.GetPermanentSkillValue(skill);
                    short clampedSummary = finalSummaryValue <= 0 ? (short)1 : finalSummaryValue;
                    CharacterCreationStaging.SetPendingCreationFinalLevel(def.SkillId, clampedSummary);
                    placeholders.Add(skill);
                }
            }

            CharacterCreationStaging.SetPlaceholderCareerSkills(placeholders);
            CharacterCreationStaging.ApplyPendingCreationTiers();
            NeutralizeAndRestorePlaceholderSkills(player);
            SkillAdvancementFormulas.SyncPlayerLevelUpSkillSum(player);
            CustomSkillFrameworkMod.LogTrace($"PlaceholderSkillNeutralizer.FinalizeCustomSkillsOnCreatedCharacter: exit (neutralizedPlaceholders={placeholders.Count}).");
        }

        /// <summary>
        /// Repairs any <see cref="DFCareer.Skills.None"/> slots on <paramref name="targetPlayer"/>'s
        /// career and zeroes out all tracked vanilla placeholder skills while caching their original base values.
        /// </summary>
        public static void NeutralizeAndRestorePlaceholderSkills(PlayerEntity targetPlayer = null)
        {
            PlayerEntity player = targetPlayer ?? GameManager.Instance?.PlayerEntity;
            if (player == null)
                return;

            int currentPlayerId = player.GetHashCode();
            if (lastNeutralizedPlayerInstanceId != currentPlayerId)
            {
                originalPlaceholderBaseValues.Clear();
                lastNeutralizedPlayerInstanceId = currentPlayerId;
            }

            List<DFCareer.Skills> savedPlaceholders = CharacterCreationStaging.ExportPlaceholderCareerSkills() ?? new List<DFCareer.Skills>();
            if (player.Career != null)
                BackfillEmptyCareerSlots(player.Career, savedPlaceholders);

            if (savedPlaceholders.Count == 0)
                return;

            ZeroOutPlaceholderSkills(player, savedPlaceholders);
        }

        /// <summary>
        /// Returns the cached pre-neutralization base value for a placeholder vanilla <paramref name="skill"/>.
        /// </summary>
        public static short GetOriginalPlaceholderBaseValue(DFCareer.Skills skill)
        {
            if (originalPlaceholderBaseValues.TryGetValue(skill, out short val) && val > 0)
                return val;
            return 5;
        }

        /// <summary>
        /// Backfills any <see cref="DFCareer.Skills.None"/> career slots from older saves with unused
        /// neutralized placeholder skills so external mods never index <c>SkillUses[-1]</c>.
        /// </summary>
        private static void BackfillEmptyCareerSlots(DFCareer career, List<DFCareer.Skills> savedPlaceholders)
        {
            var usedCareerSkills = new HashSet<DFCareer.Skills>();
            for (int s = 0; s < 12; s++)
            {
                DFCareer.Skills existing = CustomCreateCharCustomClassHook.GetCareerSlotSkill(career, s);
                if (existing != DFCareer.Skills.None)
                    usedCareerSkills.Add(existing);
            }

            int phIdx = 0;
            int repairedSlots = 0;
            bool placeholdersUpdated = false;

            for (int slot = 0; slot < 12; slot++)
            {
                if (CustomCreateCharCustomClassHook.GetCareerSlotSkill(career, slot) != DFCareer.Skills.None)
                    continue;

                DFCareer.Skills replacement = PickUnusedPlaceholderSkill(savedPlaceholders, usedCareerSkills, ref phIdx, ref placeholdersUpdated);
                if (replacement != DFCareer.Skills.None)
                {
                    CustomCreateCharCustomClassHook.SetCareerSlotSkill(career, slot, replacement);
                    usedCareerSkills.Add(replacement);
                    repairedSlots++;
                }
            }

            if (placeholdersUpdated)
                CharacterCreationStaging.SetPlaceholderCareerSkills(savedPlaceholders);

            if (repairedSlots > 0)
                CustomSkillFrameworkMod.LogTrace($"PlaceholderSkillNeutralizer.BackfillEmptyCareerSlots: backfilled {repairedSlots} DFCareer.Skills.None slot(s).");
        }

        /// <summary>
        /// Selects the next unused placeholder skill from <paramref name="savedPlaceholders"/> or allocates
        /// an unused vanilla <see cref="DFCareer.Skills"/> entry and appends it to <paramref name="savedPlaceholders"/>.
        /// </summary>
        private static DFCareer.Skills PickUnusedPlaceholderSkill(
            List<DFCareer.Skills> savedPlaceholders,
            HashSet<DFCareer.Skills> usedCareerSkills,
            ref int phIdx,
            ref bool placeholdersUpdated)
        {
            while (phIdx < savedPlaceholders.Count)
            {
                DFCareer.Skills candidate = savedPlaceholders[phIdx++];
                if (candidate != DFCareer.Skills.None && !usedCareerSkills.Contains(candidate))
                    return candidate;
            }

            for (int v = 0; v < DaggerfallSkills.Count; v++)
            {
                DFCareer.Skills candidate = (DFCareer.Skills)v;
                if (!usedCareerSkills.Contains(candidate))
                {
                    savedPlaceholders.Add(candidate);
                    placeholdersUpdated = true;
                    return candidate;
                }
            }

            return DFCareer.Skills.None;
        }

        /// <summary>
        /// Records original permanent values for <paramref name="savedPlaceholders"/> on <paramref name="player"/>
        /// and sets their stored skill values to <c>0</c>.
        /// </summary>
        private static void ZeroOutPlaceholderSkills(PlayerEntity player, List<DFCareer.Skills> savedPlaceholders)
        {
            short[] skillsArray = playerEntitySkillsField?.GetValue(player) as short[];
            int neutralizedCount = 0;

            for (int i = 0; i < savedPlaceholders.Count; i++)
            {
                DFCareer.Skills skill = savedPlaceholders[i];
                if (skill == DFCareer.Skills.None || skill == DFCareer.Skills.Count)
                    continue;

                if (!originalPlaceholderBaseValues.ContainsKey(skill))
                {
                    short currentVal = player.Skills.GetPermanentSkillValue(skill);
                    originalPlaceholderBaseValues[skill] = currentVal > 0 ? currentVal : (short)5;
                }

                if (skillsArray != null && (int)skill < skillsArray.Length)
                    skillsArray[(int)skill] = 0;
                else
                    player.Skills.SetPermanentSkillValue(skill, 0);

                neutralizedCount++;
            }

            CustomSkillFrameworkMod.LogTrace($"PlaceholderSkillNeutralizer.ZeroOutPlaceholderSkills: exit (neutralizedCount={neutralizedCount}).");
        }
    }
}
