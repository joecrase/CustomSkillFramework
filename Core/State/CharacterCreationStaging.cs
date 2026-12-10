using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DaggerfallConnect;

namespace CustomSkillFramework
{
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

        public static bool HasPendingCreationSlots => placeholderToCustomSkill.Count > 0;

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

        public static List<DFCareer.Skills> ExportPlaceholderCareerSkills()
        {
            return placeholderCareerSkills.ToList();
        }

        public static bool IsPlaceholderSkill(DFCareer.Skills skill)
        {
            return placeholderCareerSkills.Contains(skill);
        }

        public static void ClearPendingCreationTiers()
        {
            CustomSkillFrameworkMod.LogTrace("CharacterCreationStaging.ClearPendingCreationTiers: enter.");
            pendingCreationTiers.Clear();
            placeholderToCustomSkill.Clear();
            pendingCreationFinalLevels.Clear();
            pendingCreationBonusDeltas.Clear();
            CustomSkillFrameworkMod.LogTrace("CharacterCreationStaging.ClearPendingCreationTiers: exit.");
        }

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

        public static void ApplyPendingCreationTiers()
        {
            CustomSkillFrameworkMod.LogTrace($"CharacterCreationStaging.ApplyPendingCreationTiers: enter (pendingCount={pendingCreationTiers.Count}).");
            foreach (var kvp in pendingCreationTiers)
            {
                CustomSkillRegistry.SetSkillTier(kvp.Key, kvp.Value);
                if (CustomSkillRegistry.ActiveStates.TryGetValue(kvp.Key, out CustomSkillState state))
                {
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
        public static bool ApplyCreationSkillBonus(string skillId, short delta)
        {
            CustomSkillFrameworkMod.LogTrace($"CharacterCreationStaging.ApplyCreationSkillBonus: enter (SkillId='{skillId ?? "null"}', delta={delta}).");

            if (string.IsNullOrWhiteSpace(skillId) || !CustomSkillRegistry.Definitions.TryGetValue(skillId, out CustomSkillDefinition def))
            {
                CustomSkillFrameworkMod.LogTrace($"CharacterCreationStaging.ApplyCreationSkillBonus: early exit ('{skillId ?? "null"}' not registered).");
                return false;
            }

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

        private static short GetStartingValueForTier(CustomSkillDefinition def, CustomSkillTier tier)
        {
            switch (tier)
            {
                case CustomSkillTier.Primary:
                    return def.StartingValuePrimary;
                case CustomSkillTier.Major:
                    return def.StartingValueMajor;
                case CustomSkillTier.Minor:
                    return def.StartingValueMinor;
                default:
                    return def.StartingValueMisc;
            }
        }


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
