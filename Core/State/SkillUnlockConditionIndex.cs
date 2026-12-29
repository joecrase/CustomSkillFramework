using System;
using System.Collections.Generic;
using System.Linq;

namespace CustomSkillFramework
{
    /// <summary>
    /// Parses, indexes, and evaluates compound (<c>AND</c>/<c>OR</c>) event unlock
    /// conditions for hidden custom skills.
    /// </summary>
    internal static class SkillUnlockConditionIndex
    {
        private static readonly Dictionary<string, List<string>> UnlockSkillsByEvent =
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, List<List<string>>> UnlockGroupsBySkill =
            new Dictionary<string, List<List<string>>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Parses and indexes all unlock expressions and condition groups defined on
        /// <paramref name="def"/> for fast event-driven lookup.
        /// </summary>
        /// <param name="def">The custom skill definition whose unlock rules should be indexed.</param>
        internal static void RegisterConditions(CustomSkillDefinition def)
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillUnlockConditionIndex.RegisterConditions: enter (SkillId='{def?.SkillId ?? "null"}').");

            if (def == null || string.IsNullOrWhiteSpace(def.SkillId))
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("SkillUnlockConditionIndex.RegisterConditions: early exit (null definition or empty SkillId).");
                return;
            }

            List<List<string>> groups = BuildNormalizedUnlockGroups(def);
            if (groups.Count == 0)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"SkillUnlockConditionIndex.RegisterConditions: early exit (SkillId='{def.SkillId}' has 0 unlock condition groups).");
                return;
            }

            UnlockGroupsBySkill[def.SkillId] = groups;
            IndexSkillUnlockGroups(def.SkillId, groups);

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillUnlockConditionIndex.RegisterConditions: exit (SkillId='{def.SkillId}', groupCount={groups.Count}).");
        }

        /// <summary>
        /// Removes all indexed unlock condition groups and reverse event mappings for <paramref name="skillId"/>.
        /// </summary>
        /// <param name="skillId">The skill identifier to unregister.</param>
        internal static void UnregisterConditions(string skillId)
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillUnlockConditionIndex.UnregisterConditions: enter (SkillId='{skillId ?? "null"}').");

            if (string.IsNullOrWhiteSpace(skillId))
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("SkillUnlockConditionIndex.UnregisterConditions: early exit (null or empty SkillId).");
                return;
            }

            bool removedGroups = UnlockGroupsBySkill.Remove(skillId);
            var emptyEventKeys = new List<string>();

            foreach (var kvp in UnlockSkillsByEvent)
            {
                kvp.Value.RemoveAll(id => string.Equals(id, skillId, StringComparison.OrdinalIgnoreCase));
                if (kvp.Value.Count == 0)
                    emptyEventKeys.Add(kvp.Key);
            }

            for (int i = 0; i < emptyEventKeys.Count; i++)
                UnlockSkillsByEvent.Remove(emptyEventKeys[i]);

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillUnlockConditionIndex.UnregisterConditions: exit (SkillId='{skillId}', removedGroups={removedGroups}, prunedEventKeys={emptyEventKeys.Count}).");
        }

        /// <summary>
        /// Retrieves the list of skill IDs subscribed to <paramref name="eventKey"/> for unlock evaluation.
        /// </summary>
        internal static bool TryGetCandidateSkills(string eventKey, out List<string> skillIds)
        {
            skillIds = null;
            if (string.IsNullOrWhiteSpace(eventKey) || UnlockSkillsByEvent.Count == 0)
                return false;

            return UnlockSkillsByEvent.TryGetValue(eventKey, out skillIds) && skillIds != null && skillIds.Count > 0;
        }

        /// <summary>
        /// Records a single occurrence of <paramref name="eventKey"/> on <paramref name="state"/>
        /// (up to the maximum count required by any condition group) and returns whether any
        /// <c>AND</c> condition group for <paramref name="skillId"/> is now fully satisfied.
        /// </summary>
        internal static bool RecordEventAndCheckSatisfied(string skillId, CustomSkillState state, string eventKey)
        {
            if (state.CompletedUnlockEvents == null)
                state.CompletedUnlockEvents = new List<string>();

            int maxNeeded = GetMaxRequiredOccurrencesForEvent(skillId, eventKey);
            int currentCount = CountOccurrencesIgnoreCase(state.CompletedUnlockEvents, eventKey);
            if (currentCount < maxNeeded)
                state.CompletedUnlockEvents.Add(eventKey);

            return HasSatisfiedAnyUnlockGroup(skillId, state.CompletedUnlockEvents);
        }

        private static List<List<string>> BuildNormalizedUnlockGroups(CustomSkillDefinition def)
        {
            var groups = new List<List<string>>();

            if (!string.IsNullOrWhiteSpace(def.UnlockEventKey))
                AddParsedUnlockExpression(groups, def.UnlockEventKey);

            if (def.UnlockEventKeys != null)
            {
                for (int i = 0; i < def.UnlockEventKeys.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(def.UnlockEventKeys[i]))
                        AddParsedUnlockExpression(groups, def.UnlockEventKeys[i]);
                }
            }

            if (def.UnlockConditionGroups != null)
            {
                for (int i = 0; i < def.UnlockConditionGroups.Count; i++)
                    AddNormalizedConditionGroup(groups, def.UnlockConditionGroups[i]);
            }

            return groups;
        }

        private static void AddNormalizedConditionGroup(List<List<string>> targetGroups, List<string> rawGroup)
        {
            if (rawGroup == null || rawGroup.Count == 0)
                return;

            var normalizedGroup = new List<string>();
            for (int j = 0; j < rawGroup.Count; j++)
            {
                if (!string.IsNullOrWhiteSpace(rawGroup[j]))
                    normalizedGroup.Add(rawGroup[j].Trim());
            }

            if (normalizedGroup.Count > 0)
                targetGroups.Add(normalizedGroup);
        }

        private static void IndexSkillUnlockGroups(string skillId, List<List<string>> groups)
        {
            for (int g = 0; g < groups.Count; g++)
            {
                List<string> andGroup = groups[g];
                for (int k = 0; k < andGroup.Count; k++)
                    IndexEventForSkillUnlock(skillId, andGroup[k]);
            }
        }

        private static void AddParsedUnlockExpression(List<List<string>> targetGroups, string expression)
        {
            string[] parts = expression.Split('+');
            var andGroup = new List<string>(parts.Length);
            for (int i = 0; i < parts.Length; i++)
            {
                string trimmed = parts[i].Trim();
                if (!string.IsNullOrEmpty(trimmed))
                    andGroup.Add(trimmed);
            }

            if (andGroup.Count > 0)
                targetGroups.Add(andGroup);
        }

        private static void IndexEventForSkillUnlock(string skillId, string eventKey)
        {
            if (!UnlockSkillsByEvent.TryGetValue(eventKey, out List<string> skillIds))
            {
                skillIds = new List<string>();
                UnlockSkillsByEvent[eventKey] = skillIds;
            }

            if (!skillIds.Contains(skillId, StringComparer.OrdinalIgnoreCase))
                skillIds.Add(skillId);
        }

        private static int GetMaxRequiredOccurrencesForEvent(string skillId, string eventKey)
        {
            if (!UnlockGroupsBySkill.TryGetValue(skillId, out List<List<string>> groups) || groups == null)
                return 1;

            int maxReq = 1;
            for (int g = 0; g < groups.Count; g++)
            {
                List<string> andGroup = groups[g];
                if (andGroup == null)
                    continue;

                int countInGroup = CountOccurrencesIgnoreCase(andGroup, eventKey);
                if (countInGroup > maxReq)
                    maxReq = countInGroup;
            }
            return maxReq;
        }

        private static int CountOccurrencesIgnoreCase(List<string> list, string value)
        {
            if (list == null || value == null)
                return 0;

            int count = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], value, StringComparison.OrdinalIgnoreCase))
                    count++;
            }
            return count;
        }

        private static bool HasSatisfiedAnyUnlockGroup(string skillId, List<string> completedEvents)
        {
            if (completedEvents == null || completedEvents.Count == 0)
                return false;
            if (!UnlockGroupsBySkill.TryGetValue(skillId, out List<List<string>> groups) || groups == null)
                return false;

            for (int g = 0; g < groups.Count; g++)
            {
                List<string> andGroup = groups[g];
                if (andGroup != null && andGroup.Count > 0 && AreAllGroupStepsMet(andGroup, completedEvents))
                    return true;
            }
            return false;
        }
        private static bool AreAllGroupStepsMet(List<string> andGroup, List<string> completedEvents)
        {
            for (int s = 0; s < andGroup.Count; s++)
            {
                string requiredStep = andGroup[s];
                int requiredCount = CountOccurrencesIgnoreCase(andGroup, requiredStep);
                int completedCount = CountOccurrencesIgnoreCase(completedEvents, requiredStep);
                if (completedCount < requiredCount)
                    return false;
            }
            return true;
        }
    }
}