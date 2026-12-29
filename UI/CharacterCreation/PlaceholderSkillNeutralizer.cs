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
        /// career (recording newly backfilled legacy slots in <see cref="CharacterCreationStaging.SetLegacyBackfilledCareerSkills"/>
        /// so their skill values and character-sheet visibility remain completely untouched), migrates any
        /// legacy neutralized magic-school placeholders to non-magic skills when <c>MightyMagick</c> spell-skill
        /// gating is active, and zeroes out only true creation placeholder skills while caching their original base values.
        /// </summary>
        /// <param name="targetPlayer">
        /// Optional target <see cref="PlayerEntity"/>; defaults to <see cref="GameManager.PlayerEntity"/> when <see langword="null"/>.
        /// </param>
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
            List<DFCareer.Skills> legacyBackfills = CharacterCreationStaging.ExportLegacyBackfilledCareerSkills() ?? new List<DFCareer.Skills>();
            if (player.Career != null)
            {
                BackfillEmptyCareerSlots(player, player.Career, savedPlaceholders, legacyBackfills);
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

        /// <summary>
        /// Finds an unused non-magic vanilla <see cref="DFCareer.Skills"/> candidate not present in
        /// <paramref name="usedCareerSkills"/>, preferring skills with the lowest permanent value
        /// (below 95% when available) so mastered skills are never placed into Primary slots.
        /// </summary>
        /// <param name="usedCareerSkills">Set of vanilla skills already occupying career slots.</param>
        /// <param name="player">Optional <see cref="PlayerEntity"/> used to prefer lowest-value skills.</param>
        /// <returns>The best available non-magic vanilla skill, or <see cref="DFCareer.Skills.None"/> if none exist.</returns>
        private static DFCareer.Skills FindUnusedNonMagicSkill(HashSet<DFCareer.Skills> usedCareerSkills, PlayerEntity player = null)
        {
            DFCareer.Skills bestCandidate = DFCareer.Skills.None;
            short lowestSkillValue = short.MaxValue;

            for (int v = 0; v < DaggerfallSkills.Count; v++)
            {
                DFCareer.Skills candidate = (DFCareer.Skills)v;
                if (candidate == DFCareer.Skills.None || candidate == DFCareer.Skills.Count)
                    continue;
                if (MightyMagickCompat.IsMagicSchoolSkill(candidate))
                    continue;
                if (usedCareerSkills.Contains(candidate))
                    continue;

                if (player == null || player.Skills == null)
                    return candidate;

                short permVal = player.Skills.GetPermanentSkillValue(candidate);
                if (permVal < lowestSkillValue)
                {
                    lowestSkillValue = permVal;
                    bestCandidate = candidate;
                    if (permVal <= DEFAULT_PLACEHOLDER_BASE_VALUE)
                        break;
                }
            }
            return bestCandidate;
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
        /// vanilla skills so external mods never index <c>SkillUses[-1]</c>, tracking newly borrowed
        /// legacy slots in <paramref name="legacyBackfills"/> so their values and visibility stay intact.
        /// </summary>
        /// <param name="player">The active <see cref="PlayerEntity"/> being restored.</param>
        /// <param name="career">The player's <see cref="DFCareer"/> instance.</param>
        /// <param name="savedPlaceholders">Mutable list of true creation placeholder skills.</param>
        /// <param name="legacyBackfills">Mutable list of active legacy Miscellaneous skills backfilled into empty slots.</param>
        private static void BackfillEmptyCareerSlots(
            PlayerEntity player,
            DFCareer career,
            List<DFCareer.Skills> savedPlaceholders,
            List<DFCareer.Skills> legacyBackfills)
        {
            var usedCareerSkills = new HashSet<DFCareer.Skills>();
            for (int s = 0; s < CAREER_SLOT_COUNT; s++)
            {
                DFCareer.Skills existing = CustomCreateCharCustomClassHook.GetCareerSlotSkill(career, s);
                if (existing != DFCareer.Skills.None)
                    usedCareerSkills.Add(existing);
            }

            int phIdx = 0;
            int lbIdx = 0;
            int repairedSlots = 0;
            bool legacyBackfillsUpdated = false;

            for (int slot = 0; slot < CAREER_SLOT_COUNT; slot++)
            {
                if (CustomCreateCharCustomClassHook.GetCareerSlotSkill(career, slot) != DFCareer.Skills.None)
                    continue;

                DFCareer.Skills replacement = PickUnusedPlaceholderSkill(
                    player, savedPlaceholders, legacyBackfills, usedCareerSkills, ref phIdx, ref lbIdx, ref legacyBackfillsUpdated);
                if (replacement != DFCareer.Skills.None)
                {
                    CustomCreateCharCustomClassHook.SetCareerSlotSkill(career, slot, replacement);
                    usedCareerSkills.Add(replacement);
                    repairedSlots++;
                }
            }

            if (legacyBackfillsUpdated)
                CharacterCreationStaging.SetLegacyBackfilledCareerSkills(legacyBackfills);

            if (repairedSlots > 0)
                CustomSkillFrameworkMod.LogTrace($"PlaceholderSkillNeutralizer.BackfillEmptyCareerSlots: backfilled {repairedSlots} DFCareer.Skills.None slot(s) (legacyBackfills={legacyBackfills.Count}).");
        }

        /// <summary>
        /// Selects the next unused skill from <paramref name="savedPlaceholders"/> or <paramref name="legacyBackfills"/>,
        /// or allocates an unused vanilla <see cref="DFCareer.Skills"/> entry and appends it to
        /// <paramref name="legacyBackfills"/> so legacy save skill values are never zeroed or hidden.
        /// </summary>
        /// <param name="player">The active <see cref="PlayerEntity"/> being restored.</param>
        /// <param name="savedPlaceholders">List of true creation placeholder skills.</param>
        /// <param name="legacyBackfills">Mutable list of legacy-backfilled career skills.</param>
        /// <param name="usedCareerSkills">Set of vanilla skills already occupying career slots.</param>
        /// <param name="phIdx">Current scan index into <paramref name="savedPlaceholders"/>.</param>
        /// <param name="lbIdx">Current scan index into <paramref name="legacyBackfills"/>.</param>
        /// <param name="legacyBackfillsUpdated">Set to <see langword="true"/> if a new entry was added to <paramref name="legacyBackfills"/>.</param>
        /// <returns>A valid unused <see cref="DFCareer.Skills"/> value, or <see cref="DFCareer.Skills.None"/> if all skills are used.</returns>
        private static DFCareer.Skills PickUnusedPlaceholderSkill(
            PlayerEntity player,
            List<DFCareer.Skills> savedPlaceholders,
            List<DFCareer.Skills> legacyBackfills,
            HashSet<DFCareer.Skills> usedCareerSkills,
            ref int phIdx,
            ref int lbIdx,
            ref bool legacyBackfillsUpdated)
        {
            while (phIdx < savedPlaceholders.Count)
            {
                DFCareer.Skills candidate = savedPlaceholders[phIdx++];
                if (candidate != DFCareer.Skills.None && !usedCareerSkills.Contains(candidate))
                    return candidate;
            }

            while (lbIdx < legacyBackfills.Count)
            {
                DFCareer.Skills candidate = legacyBackfills[lbIdx++];
                if (candidate != DFCareer.Skills.None && !usedCareerSkills.Contains(candidate))
                    return candidate;
            }

            DFCareer.Skills nonMagicCandidate = FindUnusedNonMagicSkill(usedCareerSkills, player);
            if (nonMagicCandidate != DFCareer.Skills.None)
            {
                legacyBackfills.Add(nonMagicCandidate);
                legacyBackfillsUpdated = true;
                return nonMagicCandidate;
            }

            for (int v = 0; v < DaggerfallSkills.Count; v++)
            {
                DFCareer.Skills candidate = (DFCareer.Skills)v;
                if (!usedCareerSkills.Contains(candidate))
                {
                    legacyBackfills.Add(candidate);
                    legacyBackfillsUpdated = true;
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
