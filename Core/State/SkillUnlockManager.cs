using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;
using System.Linq;

namespace CustomSkillFramework
{
    public static class SkillUnlockManager
    {

        private static readonly Dictionary<string, List<string>> unlockSkillsByEvent =
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, List<List<string>>> unlockGroupsBySkill =
            new Dictionary<string, List<List<string>>>(StringComparer.OrdinalIgnoreCase);

        private static int lockedSkillCount = 0;

        public static bool IsSkillUnlocked(string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId))
            {
                Debug.LogWarning("[CustomSkillFramework] IsSkillUnlocked called with null or empty SkillId.");
                return false;
            }

            if (CustomSkillRegistry.ActiveStates.TryGetValue(skillId, out CustomSkillState state))
                return state.IsUnlocked;

            if (CustomSkillRegistry.Definitions.TryGetValue(skillId, out CustomSkillDefinition def))
                return !def.StartHidden;

            Debug.LogWarning($"[CustomSkillFramework] IsSkillUnlocked called for unregistered SkillId '{skillId}'.");
            return false;
        }

        public static bool UnlockSkill(string skillId, bool showNotification = true)
        {
            CustomSkillFrameworkMod.LogTrace($"SkillUnlockManager.UnlockSkill: enter (SkillId='{skillId ?? "null"}', showNotification={showNotification}).");

            if (string.IsNullOrWhiteSpace(skillId))
            {
                Debug.LogWarning("[CustomSkillFramework] UnlockSkill ignored: SkillId is null or empty.");
                CustomSkillFrameworkMod.LogTrace("SkillUnlockManager.UnlockSkill: early exit (null or empty SkillId).");
                return false;
            }

            if (!CustomSkillRegistry.Definitions.TryGetValue(skillId, out CustomSkillDefinition def))
            {
                Debug.LogWarning($"[CustomSkillFramework] UnlockSkill ignored: '{skillId}' is not registered.");
                CustomSkillFrameworkMod.LogTrace($"SkillUnlockManager.UnlockSkill: early exit ('{skillId}' not registered).");
                return false;
            }

            if (!CustomSkillRegistry.ActiveStates.TryGetValue(skillId, out CustomSkillState state))
            {
                Debug.LogWarning($"[CustomSkillFramework] UnlockSkill ignored: '{skillId}' has no active state.");
                CustomSkillFrameworkMod.LogTrace($"SkillUnlockManager.UnlockSkill: early exit ('{skillId}' has no active state).");
                return false;
            }

            if (state.IsUnlocked)
            {
                CustomSkillFrameworkMod.LogTrace($"SkillUnlockManager.UnlockSkill: early exit ('{skillId}' is already unlocked).");
                return false;
            }

            state.IsUnlocked = true;
            state.UnlockStateInitialized = true;
            state.Uses = 0;
            state.CompletedUnlockEvents?.Clear();
            RecomputeLockedSkillCount();

            if (showNotification && !string.IsNullOrWhiteSpace(def.UnlockMessage))
            {
                string formatted = FormatUnlockMessage(def.UnlockMessage, def.DisplayName);
                DaggerfallUI.AddHUDText(formatted, 4.0f);
            }

            SkillAdvancementFormulas.SyncPlayerLevelUpSkillSum(GameManager.Instance?.PlayerEntity);
            SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_SKILL_UNLOCKED, 1);
            SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_SKILL_UNLOCKED}:{def.SkillId}", 1);

            CustomSkillFrameworkMod.LogTrace($"SkillUnlockManager.UnlockSkill: exit (SkillId='{def.SkillId}', DisplayName='{def.DisplayName}', result=true).");
            return true;
        }

        private static string FormatUnlockMessage(string template, string displayName)
        {
            if (string.IsNullOrEmpty(template))
                return string.Empty;

            if (template.Contains("%s"))
                return template.Replace("%s", displayName);

            if (template.Contains("{0}"))
            {
                try
                {
                    return string.Format(template, displayName);
                }
                catch (FormatException ex)
                {
                    Debug.LogWarning($"[CustomSkillFramework] Invalid UnlockMessage format string '{template}': {ex.Message}");
                    return template;
                }
            }

            return template;
        }

        internal static void RegisterUnlockConditions(CustomSkillDefinition def)
        {
            CustomSkillFrameworkMod.LogTrace($"SkillUnlockManager.RegisterUnlockConditions: enter (SkillId='{def?.SkillId ?? "null"}').");

            if (def == null || string.IsNullOrWhiteSpace(def.SkillId))
            {
                CustomSkillFrameworkMod.LogTrace("SkillUnlockManager.RegisterUnlockConditions: early exit (null definition or empty SkillId).");
                return;
            }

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
                {
                    List<string> rawGroup = def.UnlockConditionGroups[i];
                    if (rawGroup == null || rawGroup.Count == 0)
                        continue;

                    var normalizedGroup = new List<string>();
                    for (int j = 0; j < rawGroup.Count; j++)
                    {
                        if (!string.IsNullOrWhiteSpace(rawGroup[j]))
                            normalizedGroup.Add(rawGroup[j].Trim());
                    }

                    if (normalizedGroup.Count > 0)
                        groups.Add(normalizedGroup);
                }
            }

            if (groups.Count == 0)
            {
                CustomSkillFrameworkMod.LogTrace($"SkillUnlockManager.RegisterUnlockConditions: early exit (SkillId='{def.SkillId}' has 0 unlock condition groups).");
                return;
            }

            unlockGroupsBySkill[def.SkillId] = groups;

            for (int g = 0; g < groups.Count; g++)
            {
                List<string> andGroup = groups[g];
                for (int k = 0; k < andGroup.Count; k++)
                {
                    IndexEventForSkillUnlock(def.SkillId, andGroup[k]);
                }
            }

            CustomSkillFrameworkMod.LogTrace($"SkillUnlockManager.RegisterUnlockConditions: exit (SkillId='{def.SkillId}', groupCount={groups.Count}).");
        }
        internal static void HandleUnlockEventFired(string eventKey)
        {
            if (lockedSkillCount <= 0 || string.IsNullOrWhiteSpace(eventKey) || unlockSkillsByEvent.Count == 0)
                return;

            if (!unlockSkillsByEvent.TryGetValue(eventKey, out List<string> skillIds) || skillIds == null || skillIds.Count == 0)
                return;

            CustomSkillFrameworkMod.LogTrace($"SkillUnlockManager.HandleUnlockEventFired: enter (eventKey='{eventKey}', candidateSkills={skillIds.Count}).");

            int unlockedNow = 0;
            for (int i = 0; i < skillIds.Count; i++)
            {
                string skillId = skillIds[i];
                if (!CustomSkillRegistry.ActiveStates.TryGetValue(skillId, out CustomSkillState state) || state.IsUnlocked)
                    continue;

                if (state.CompletedUnlockEvents == null)
                    state.CompletedUnlockEvents = new List<string>();

                int maxNeededForThisEvent = GetMaxRequiredOccurrencesForEvent(skillId, eventKey);
                int currentCountForThisEvent = CountOccurrencesIgnoreCase(state.CompletedUnlockEvents, eventKey);
                if (currentCountForThisEvent < maxNeededForThisEvent)
                {
                    state.CompletedUnlockEvents.Add(eventKey);
                }

                if (HasSatisfiedAnyUnlockGroup(skillId, state.CompletedUnlockEvents))
                {
                    if (UnlockSkill(skillId, showNotification: true))
                        unlockedNow++;
                }
                else
                {
                    CustomSkillFrameworkMod.LogTrace($"SkillUnlockManager.HandleUnlockEventFired: progress recorded for '{skillId}' on '{eventKey}' ({state.CompletedUnlockEvents.Count} step(s) completed).");
                }
            }

            CustomSkillFrameworkMod.LogTrace($"SkillUnlockManager.HandleUnlockEventFired: exit (eventKey='{eventKey}', unlockedNow={unlockedNow}).");
        }

        internal static void RecomputeLockedSkillCount()
        {
            int count = 0;
            foreach (var kvp in CustomSkillRegistry.ActiveStates)
            {
                if (kvp.Value != null && !kvp.Value.IsUnlocked)
                    count++;
            }
            lockedSkillCount = count;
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

        private static int GetMaxRequiredOccurrencesForEvent(string skillId, string eventKey)
        {
            if (!unlockGroupsBySkill.TryGetValue(skillId, out List<List<string>> groups) || groups == null)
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

        private static void IndexEventForSkillUnlock(string skillId, string eventKey)
        {
            if (!unlockSkillsByEvent.TryGetValue(eventKey, out List<string> skillIds))
            {
                skillIds = new List<string>();
                unlockSkillsByEvent[eventKey] = skillIds;
            }

            if (!skillIds.Contains(skillId, StringComparer.OrdinalIgnoreCase))
                skillIds.Add(skillId);
        }
        private static bool HasSatisfiedAnyUnlockGroup(string skillId, List<string> completedEvents)
        {
            if (completedEvents == null || completedEvents.Count == 0)
                return false;
            if (!unlockGroupsBySkill.TryGetValue(skillId, out List<List<string>> groups) || groups == null)
                return false;
            for (int g = 0; g < groups.Count; g++)
            {
                List<string> andGroup = groups[g];
                if (andGroup == null || andGroup.Count == 0)
                    continue;
                bool allStepsMet = true;
                for (int s = 0; s < andGroup.Count; s++)
                {
                    string requiredStep = andGroup[s];
                    int requiredCount = CountOccurrencesIgnoreCase(andGroup, requiredStep);
                    int completedCount = CountOccurrencesIgnoreCase(completedEvents, requiredStep);
                    if (completedCount < requiredCount)
                    {
                        allStepsMet = false;
                        break;
                    }
                }
                if (allStepsMet)
                    return true;
            }
            return false;
        }
        internal static void UnregisterUnlockConditions(string skillId)
        {
            CustomSkillFrameworkMod.LogTrace($"SkillUnlockManager.UnregisterUnlockConditions: enter (SkillId='{skillId ?? "null"}').");

            if (string.IsNullOrWhiteSpace(skillId))
            {
                CustomSkillFrameworkMod.LogTrace("SkillUnlockManager.UnregisterUnlockConditions: early exit (null or empty SkillId).");
                return;
            }

            bool removedGroups = unlockGroupsBySkill.Remove(skillId);
            var emptyEventKeys = new List<string>();

            foreach (var kvp in unlockSkillsByEvent)
            {
                kvp.Value.RemoveAll(id => string.Equals(id, skillId, StringComparison.OrdinalIgnoreCase));
                if (kvp.Value.Count == 0)
                    emptyEventKeys.Add(kvp.Key);
            }
            for (int i = 0; i < emptyEventKeys.Count; i++)
            {
                unlockSkillsByEvent.Remove(emptyEventKeys[i]);
            }

            CustomSkillFrameworkMod.LogTrace($"SkillUnlockManager.UnregisterUnlockConditions: exit (SkillId='{skillId}', removedGroups={removedGroups}, prunedEventKeys={emptyEventKeys.Count}).");
        }
    }
}
