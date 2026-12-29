using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DaggerfallConnect;

namespace CustomSkillFramework
{
    /// <summary>
    /// Stages custom-skill tier assignments, placeholder vanilla skill slots, rolled final levels,
    /// and biography/background bonus deltas during character creation before committing them to
    /// <see cref="CustomSkillRegistry"/> when the character finishes creation.
    /// </summary>
    /// <seealso cref="CustomSkillRegistry"/>
    /// <seealso cref="CustomClassCreationHook"/>
    public static class CharacterCreationStaging
    {
        private static readonly Dictionary<string, CustomSkillTier> pendingCreationTiers =
            new Dictionary<string, CustomSkillTier>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<DFCareer.Skills, string> placeholderToCustomSkill =
            new Dictionary<DFCareer.Skills, string>();

        private static readonly Dictionary<string, short> pendingCreationFinalLevels =
            new Dictionary<string, short>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, int> pendingCreationBonusDeltas =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<DFCareer.Skills> placeholderCareerSkills =
            new HashSet<DFCareer.Skills>();

        private static readonly HashSet<DFCareer.Skills> legacyBackfilledCareerSkills =
            new HashSet<DFCareer.Skills>();

        /// <summary>
        /// Gets a value indicating whether at least one vanilla career slot is currently staged as a
        /// placeholder for a custom skill during character creation.
        /// </summary>
        public static bool HasPendingCreationSlots => placeholderToCustomSkill.Count > 0;

        /// <summary>
        /// Replaces the tracked set of neutralized vanilla <see cref="DFCareer.Skills"/> slots used as
        /// placeholders for custom skills on the active character career.
        /// </summary>
        /// <param name="placeholders">
        /// Collection of vanilla placeholder skills to track (entries equal to <see cref="DFCareer.Skills.None"/>
        /// are ignored). Passing <see langword="null"/> clears the tracked set.
        /// </param>
        /// <seealso cref="ExportPlaceholderCareerSkills"/>
        /// <seealso cref="IsPlaceholderSkill"/>
        public static void SetPlaceholderCareerSkills(IEnumerable<DFCareer.Skills> placeholders)
        {
            CustomSkillFrameworkMod.LogTrace($"CharacterCreationStaging.SetPlaceholderCareerSkills: enter (isNull={placeholders == null}).");
            placeholderCareerSkills.Clear();
            if (placeholders == null)
            {
                CustomSkillFrameworkMod.LogTrace("CharacterCreationStaging.SetPlaceholderCareerSkills: early exit (null placeholders; cleared).");
                return;
            }

            foreach (var skill in placeholders)
            {
                if (skill != DFCareer.Skills.None)
                    placeholderCareerSkills.Add(skill);
            }
            CustomSkillFrameworkMod.LogTrace($"CharacterCreationStaging.SetPlaceholderCareerSkills: exit (count={placeholderCareerSkills.Count}).");
        }

        /// <summary>
        /// Exports a snapshot list of all currently tracked placeholder <see cref="DFCareer.Skills"/>
        /// for save-data persistence.
        /// </summary>
        /// <returns>A new <see cref="List{T}"/> containing all tracked placeholder career skills.</returns>
        /// <seealso cref="SetPlaceholderCareerSkills"/>
        public static List<DFCareer.Skills> ExportPlaceholderCareerSkills()
        {
            return placeholderCareerSkills.ToList();
        }

        /// <summary>
        /// Determines whether the specified vanilla <paramref name="skill"/> is currently neutralized
        /// as a placeholder slot for a custom skill.
        /// </summary>
        /// <param name="skill">The vanilla <see cref="DFCareer.Skills"/> enum value to test.</param>
        /// <returns>
        /// <see langword="true"/> if <paramref name="skill"/> is a tracked placeholder slot; otherwise, <see langword="false"/>.
        /// </returns>
        /// <seealso cref="SetPlaceholderCareerSkills"/>
        public static bool IsPlaceholderSkill(DFCareer.Skills skill)
        {
            return placeholderCareerSkills.Contains(skill);
        }

        /// <summary>
        /// Replaces the tracked set of active vanilla <see cref="DFCareer.Skills"/> borrowed to
        /// backfill <see cref="DFCareer.Skills.None"/> career slots on legacy saves so external mods
        /// never index <c>SkillUses[-1]</c>, without zeroing or hiding those skills.
        /// </summary>
        /// <param name="backfilledSkills">
        /// Collection of backfilled vanilla skills to track (entries equal to <see cref="DFCareer.Skills.None"/>
        /// or already tracked in <see cref="placeholderCareerSkills"/> are ignored). Passing <see langword="null"/> clears the set.
        /// </param>
        /// <seealso cref="ExportLegacyBackfilledCareerSkills"/>
        /// <seealso cref="IsLegacyBackfilledSkill"/>
        public static void SetLegacyBackfilledCareerSkills(IEnumerable<DFCareer.Skills> backfilledSkills)
        {
            CustomSkillFrameworkMod.LogTrace($"CharacterCreationStaging.SetLegacyBackfilledCareerSkills: enter (isNull={backfilledSkills == null}).");
            legacyBackfilledCareerSkills.Clear();
            if (backfilledSkills == null)
            {
                CustomSkillFrameworkMod.LogTrace("CharacterCreationStaging.SetLegacyBackfilledCareerSkills: early exit (null backfilledSkills; cleared).");
                return;
            }

            foreach (var skill in backfilledSkills)
            {
                if (skill != DFCareer.Skills.None && !placeholderCareerSkills.Contains(skill))
                    legacyBackfilledCareerSkills.Add(skill);
            }
            CustomSkillFrameworkMod.LogTrace($"CharacterCreationStaging.SetLegacyBackfilledCareerSkills: exit (count={legacyBackfilledCareerSkills.Count}).");
        }

        /// <summary>
        /// Exports a snapshot list of all currently tracked legacy-backfilled <see cref="DFCareer.Skills"/>
        /// for save-data persistence.
        /// </summary>
        /// <returns>A new <see cref="List{T}"/> containing all tracked legacy-backfilled career skills.</returns>
        /// <seealso cref="SetLegacyBackfilledCareerSkills"/>
        public static List<DFCareer.Skills> ExportLegacyBackfilledCareerSkills()
        {
            return legacyBackfilledCareerSkills.ToList();
        }

        /// <summary>
        /// Determines whether the specified vanilla <paramref name="skill"/> was backfilled into a
        /// legacy <see cref="DFCareer.Skills.None"/> career slot while remaining an active Miscellaneous skill.
        /// </summary>
        /// <param name="skill">The vanilla <see cref="DFCareer.Skills"/> enum value to test.</param>
        /// <returns>
        /// <see langword="true"/> if <paramref name="skill"/> is a legacy-backfilled career slot; otherwise, <see langword="false"/>.
        /// </returns>
        /// <seealso cref="SetLegacyBackfilledCareerSkills"/>
        public static bool IsLegacyBackfilledSkill(DFCareer.Skills skill)
        {
            return legacyBackfilledCareerSkills.Contains(skill);
        }

        /// <summary>
        /// Determines whether the specified vanilla <paramref name="skill"/> is either a neutralized
        /// creation placeholder or a legacy-backfilled career slot that should be excluded from
        /// Primary, Major, and Minor career tier calculations.
        /// </summary>
        /// <param name="skill">The vanilla <see cref="DFCareer.Skills"/> enum value to test.</param>
        /// <returns>
        /// <see langword="true"/> if <paramref name="skill"/> occupies a non-native career slot; otherwise, <see langword="false"/>.
        /// </returns>
        public static bool IsCareerPaddingSkill(DFCareer.Skills skill)
        {
            return placeholderCareerSkills.Contains(skill) || legacyBackfilledCareerSkills.Contains(skill);
        }

        /// <summary>
        /// Discards all staged character-creation tiers, placeholder mappings, rolled final levels,
        /// and pending bonus deltas without modifying <see cref="CustomSkillRegistry"/>.
        /// </summary>
        /// <seealso cref="ApplyPendingCreationTiers"/>
        public static void ClearPendingCreationTiers()
        {
            CustomSkillFrameworkMod.LogTrace("CharacterCreationStaging.ClearPendingCreationTiers: enter.");
            pendingCreationTiers.Clear();
            placeholderToCustomSkill.Clear();
            pendingCreationFinalLevels.Clear();
            pendingCreationBonusDeltas.Clear();
            CustomSkillFrameworkMod.LogTrace("CharacterCreationStaging.ClearPendingCreationTiers: exit.");
        }

        /// <summary>
        /// Stages a custom skill's chosen <see cref="CustomSkillTier"/> and optional vanilla career
        /// placeholder slot during character creation.
        /// </summary>
        /// <param name="skillId">The registered custom skill identifier being staged.</param>
        /// <param name="tier">The <see cref="CustomSkillTier"/> assigned to the custom skill.</param>
        /// <param name="placeholderSkill">
        /// The neutralized vanilla <see cref="DFCareer.Skills"/> slot backing this skill during creation,
        /// or <see cref="DFCareer.Skills.None"/> if unslotted.
        /// </param>
        /// <seealso cref="GetPendingDefinitionForPlaceholder"/>
        /// <seealso cref="ApplyPendingCreationTiers"/>
        public static void SetPendingCreationSkill(string skillId, CustomSkillTier tier, DFCareer.Skills placeholderSkill)
        {
            CustomSkillFrameworkMod.LogTrace($"CharacterCreationStaging.SetPendingCreationSkill: enter (SkillId='{skillId ?? "null"}', tier={tier}, placeholder={placeholderSkill}).");
            if (string.IsNullOrWhiteSpace(skillId))
            {
                CustomSkillFrameworkMod.LogTrace("CharacterCreationStaging.SetPendingCreationSkill: early exit (null or empty SkillId).");
                return;
            }

            pendingCreationTiers[skillId] = tier;
            if (placeholderSkill != DFCareer.Skills.None)
            {
                placeholderToCustomSkill[placeholderSkill] = skillId;
            }
            CustomSkillFrameworkMod.LogTrace($"CharacterCreationStaging.SetPendingCreationSkill: exit (SkillId='{skillId}', tier={tier}, placeholder={placeholderSkill}).");
        }

        /// <summary>
        /// Looks up the <see cref="CustomSkillDefinition"/> currently mapped to a vanilla career
        /// <paramref name="placeholderSkill"/> during character creation.
        /// </summary>
        /// <param name="placeholderSkill">The vanilla placeholder skill slot to query.</param>
        /// <returns>
        /// The matching <see cref="CustomSkillDefinition"/>, or <see langword="null"/> if not mapped or unregistered.
        /// </returns>
        /// <seealso cref="SetPendingCreationSkill"/>
        public static CustomSkillDefinition GetPendingDefinitionForPlaceholder(DFCareer.Skills placeholderSkill)
        {
            if (placeholderSkill != DFCareer.Skills.None &&
                placeholderToCustomSkill.TryGetValue(placeholderSkill, out string skillId) &&
                CustomSkillRegistry.Definitions.TryGetValue(skillId, out CustomSkillDefinition def))
            {
                return def;
            }
            return null;
        }

        /// <summary>
        /// Records the player's rolled/allocated final starting level (clamped to <c>[1, 100]</c>) for a
        /// staged custom skill before character creation is finalized.
        /// </summary>
        /// <param name="skillId">The custom skill identifier whose rolled starting level is being staged.</param>
        /// <param name="finalLevel">The raw starting skill level from the character creation summary screen.</param>
        /// <seealso cref="ApplyPendingCreationTiers"/>
        public static void SetPendingCreationFinalLevel(string skillId, short finalLevel)
        {
            CustomSkillFrameworkMod.LogTrace($"CharacterCreationStaging.SetPendingCreationFinalLevel: enter (SkillId='{skillId ?? "null"}', finalLevel={finalLevel}).");
            if (string.IsNullOrWhiteSpace(skillId))
            {
                CustomSkillFrameworkMod.LogTrace("CharacterCreationStaging.SetPendingCreationFinalLevel: early exit (null or empty SkillId).");
                return;
            }

            short clamped = (short)Mathf.Clamp(finalLevel, 1, 100);
            pendingCreationFinalLevels[skillId] = clamped;
            CustomSkillFrameworkMod.LogTrace($"CharacterCreationStaging.SetPendingCreationFinalLevel: exit (SkillId='{skillId}', clamped={clamped}%).");
        }

        /// <summary>
        /// Commits all staged character-creation tiers, rolled starting levels, and accumulated bonus
        /// deltas into <see cref="CustomSkillRegistry"/> and clears the staging buffers.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Applies <see cref="CustomSkillRegistry.SetSkillTier"/> first so each skill's tier baseline
        /// is initialized before overriding <see cref="CustomSkillState.Level"/> with the clamped sum
        /// of its rolled final level and any biography/background bonus deltas.
        /// </para>
        /// </remarks>
        /// <seealso cref="ClearPendingCreationTiers"/>
        /// <seealso cref="ApplyCreationSkillBonus"/>
        public static void ApplyPendingCreationTiers()
        {
            CustomSkillFrameworkMod.LogTrace($"CharacterCreationStaging.ApplyPendingCreationTiers: enter (pendingCount={pendingCreationTiers.Count}).");
            foreach (var kvp in pendingCreationTiers)
            {
                CustomSkillRegistry.SetSkillTier(kvp.Key, kvp.Value);
                if (CustomSkillRegistry.ActiveStates.TryGetValue(kvp.Key, out CustomSkillState state))
                {
                    // Combine rolled summary-screen starting level with any staged biography/background bonuses
                    int baseLevel = pendingCreationFinalLevels.TryGetValue(kvp.Key, out short finalLevel)
                        ? Mathf.Clamp(finalLevel, 1, 100)
                        : state.Level;
                    int bonusDelta = pendingCreationBonusDeltas.TryGetValue(kvp.Key, out int delta) ? delta : 0;
                    state.Level = (short)Mathf.Clamp(baseLevel + bonusDelta, 1, 100);
                    CustomSkillFrameworkMod.LogTrace($"CharacterCreationStaging.ApplyPendingCreationTiers: applied '{kvp.Key}' (Tier={kvp.Value}, BonusDelta={bonusDelta}, Level={state.Level}%).");
                }
            }
            pendingCreationTiers.Clear();
            placeholderToCustomSkill.Clear();
            pendingCreationFinalLevels.Clear();
            pendingCreationBonusDeltas.Clear();
            CustomSkillFrameworkMod.LogTrace("CharacterCreationStaging.ApplyPendingCreationTiers: exit.");
        }

        /// <summary>
        /// Applies a signed creation/biography bonus delta to a registered custom skill, staging the
        /// delta if the skill is currently pending character-creation finalization or mutating its
        /// active level directly otherwise.
        /// </summary>
        /// <param name="skillId">The registered custom skill identifier receiving the bonus.</param>
        /// <param name="delta">The signed skill-point adjustment to apply.</param>
        /// <returns>
        /// <see langword="true"/> if the bonus was staged or applied to an active skill state;
        /// <see langword="false"/> if <paramref name="skillId"/> is unregistered or has no state.
        /// </returns>
        /// <seealso cref="ApplyPendingCreationTiers"/>
        public static bool ApplyCreationSkillBonus(string skillId, short delta)
        {
            CustomSkillFrameworkMod.LogTrace($"CharacterCreationStaging.ApplyCreationSkillBonus: enter (SkillId='{skillId ?? "null"}', delta={delta}).");

            if (string.IsNullOrWhiteSpace(skillId) || !CustomSkillRegistry.Definitions.ContainsKey(skillId))
            {
                CustomSkillFrameworkMod.LogTrace($"CharacterCreationStaging.ApplyCreationSkillBonus: early exit ('{skillId ?? "null"}' not registered).");
                return false;
            }

            // Defer applying deltas until ApplyPendingCreationTiers if creation finalization hasn't run yet
            if (pendingCreationTiers.ContainsKey(skillId) || pendingCreationFinalLevels.ContainsKey(skillId))
            {
                pendingCreationBonusDeltas.TryGetValue(skillId, out int existingDelta);
                pendingCreationBonusDeltas[skillId] = existingDelta + delta;
                CustomSkillFrameworkMod.LogTrace($"CharacterCreationStaging.ApplyCreationSkillBonus: exit (staged pending delta for '{skillId}': {delta:+#;-#;0}, totalDelta={pendingCreationBonusDeltas[skillId]}).");
                return true;
            }

            if (CustomSkillRegistry.ActiveStates.TryGetValue(skillId, out CustomSkillState state))
            {
                state.Level = (short)Mathf.Clamp(state.Level + delta, 1, 100);
                CustomSkillFrameworkMod.LogTrace($"CharacterCreationStaging.ApplyCreationSkillBonus: exit (applied active bonus to '{skillId}': {delta:+#;-#;0} -> {state.Level}%).");
                return true;
            }

            CustomSkillFrameworkMod.LogTrace($"CharacterCreationStaging.ApplyCreationSkillBonus: early exit ('{skillId}' has no pending or active state).");
            return false;
        }

        /// <summary>
        /// Exports a case-insensitive snapshot mapping staged custom skill IDs to their integer
        /// <see cref="CustomSkillTier"/> values.
        /// </summary>
        /// <returns>A dictionary of pending custom skill IDs and tier integer values.</returns>
        /// <seealso cref="SetPendingCreationSkill"/>
        public static Dictionary<string, int> ExportPendingCreationSkills()
        {
            var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var kvp in pendingCreationTiers)
            {
                result[kvp.Key] = (int)kvp.Value;
            }
            return result;
        }
    }
}
