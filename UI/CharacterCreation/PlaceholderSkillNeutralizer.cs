using System.Collections.Generic;
using System.Reflection;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using UnityEngine;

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

        private const int CAREER_SLOT_COUNT = 12;
        private const short DEFAULT_PLACEHOLDER_BASE_VALUE = 5;

        /// <summary>
        /// Repairs any <see cref="DFCareer.Skills.None"/> slots on <paramref name="targetPlayer"/>'s
        /// career, migrates any legacy neutralized magic-school placeholders to non-magic skills when
        /// <c>MightyMagick</c> spell-skill gating is active, and zeroes out tracked placeholder skills
        /// while caching their original base values.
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
            {
                BackfillEmptyCareerSlots(player.Career, savedPlaceholders);
                MigrateLegacyMagicPlaceholdersIfNeeded(player, player.Career, savedPlaceholders);
            }

            if (savedPlaceholders.Count == 0)
                return;

            ZeroOutPlaceholderSkills(player, savedPlaceholders);
        }

        /// <summary>
        /// Migrates any neutralized magic-school placeholder on <paramref name="career"/> to an unused
        /// non-magic vanilla skill when <see cref="MightyMagickCompat.IsSpellProgressionActive"/> is active,
        /// restoring the magic school to <c>Max(currentPermanentValue, originalBaseValue)</c> so zero
        /// earned skill-ups are lost.
        /// </summary>
        private static void MigrateLegacyMagicPlaceholdersIfNeeded(
            PlayerEntity player,
            DFCareer career,
            List<DFCareer.Skills> savedPlaceholders)
        {
            if (!MightyMagickCompat.IsSpellProgressionActive || savedPlaceholders == null || savedPlaceholders.Count == 0)
                return;

            var usedCareerSkills = new HashSet<DFCareer.Skills>();
            for (int s = 0; s < CAREER_SLOT_COUNT; s++)
            {
                DFCareer.Skills existing = CustomCreateCharCustomClassHook.GetCareerSlotSkill(career, s);
                if (existing != DFCareer.Skills.None)
                    usedCareerSkills.Add(existing);
            }

            short[] skillsArray = playerEntitySkillsField?.GetValue(player) as short[];
            bool migratedAny = false;

            for (int i = 0; i < savedPlaceholders.Count; i++)
            {
                DFCareer.Skills oldSkill = savedPlaceholders[i];
                if (!MightyMagickCompat.IsMagicSchoolSkill(oldSkill))
                    continue;

                DFCareer.Skills replacement = FindUnusedNonMagicSkill(usedCareerSkills);
                if (replacement == DFCareer.Skills.None)
                    break;

                int replacedSlot = -1;
                for (int slot = 0; slot < CAREER_SLOT_COUNT; slot++)
                {
                    if (CustomCreateCharCustomClassHook.GetCareerSlotSkill(career, slot) == oldSkill)
                    {
                        CustomCreateCharCustomClassHook.SetCareerSlotSkill(career, slot, replacement);
                        replacedSlot = slot;
                        break;
                    }
                }

                if (replacedSlot < 0)
                {
                    Debug.LogWarning($"[CustomSkillFramework] PlaceholderSkillNeutralizer: magic placeholder {oldSkill} was not present in any career slot; migrated placeholder list entry to {replacement}.");
                }

                usedCareerSkills.Remove(oldSkill);
                usedCareerSkills.Add(replacement);
                savedPlaceholders[i] = replacement;
                migratedAny = true;

                short currentPerm = player.Skills.GetPermanentSkillValue(oldSkill);
                short origBase = GetOriginalPlaceholderBaseValue(oldSkill);
                short restoredVal = currentPerm > origBase ? currentPerm : origBase;
                originalPlaceholderBaseValues.Remove(oldSkill);

                if (skillsArray != null && (int)oldSkill < skillsArray.Length)
                    skillsArray[(int)oldSkill] = restoredVal;
                else
                    player.Skills.SetPermanentSkillValue(oldSkill, restoredVal);

                CustomSkillFrameworkMod.LogTrace(
                    $"PlaceholderSkillNeutralizer.MigrateLegacyMagicPlaceholdersIfNeeded: migrated placeholder {oldSkill} -> {replacement} (restored {oldSkill} to {restoredVal}).");
            }

            if (migratedAny)
                CharacterCreationStaging.SetPlaceholderCareerSkills(savedPlaceholders);
        }

        private static DFCareer.Skills FindUnusedNonMagicSkill(HashSet<DFCareer.Skills> usedCareerSkills)
        {
            for (int v = 0; v < DaggerfallSkills.Count; v++)
            {
                DFCareer.Skills candidate = (DFCareer.Skills)v;
                if (candidate == DFCareer.Skills.None || candidate == DFCareer.Skills.Count)
                    continue;
                if (MightyMagickCompat.IsMagicSchoolSkill(candidate))
                    continue;
                if (!usedCareerSkills.Contains(candidate))
                    return candidate;
            }
            return DFCareer.Skills.None;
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

            DFCareer.Skills nonMagicCandidate = FindUnusedNonMagicSkill(usedCareerSkills);
            if (nonMagicCandidate != DFCareer.Skills.None)
            {
                savedPlaceholders.Add(nonMagicCandidate);
                placeholdersUpdated = true;
                return nonMagicCandidate;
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
