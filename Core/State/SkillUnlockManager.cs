using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace CustomSkillFramework
{
    /// <summary>
    /// Manages hidden custom skill lock states, runtime unlocking transitions, HUD unlock
    /// notifications, and event-driven unlock progression via <see cref="SkillUnlockConditionIndex"/>.
    /// </summary>
    public static class SkillUnlockManager
    {
        private static int lockedSkillCount;

        /// <summary>
        /// Checks whether the custom skill identified by <paramref name="skillId"/> is currently unlocked.
        /// </summary>
        /// <param name="skillId">The unique custom skill identifier.</param>
        /// <returns><c>true</c> if the skill is registered and unlocked; otherwise <c>false</c>.</returns>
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

        /// <summary>
        /// Unlocks a hidden custom skill, initializes its live state, updates character level-up
        /// skill pooling, and fires <see cref="EventTriggerKeys.ON_SKILL_UNLOCKED"/> events.
        /// </summary>
        /// <param name="skillId">The unique custom skill identifier to unlock.</param>
        /// <param name="showNotification"><c>true</c> to display the skill's configured HUD unlock message.</param>
        /// <returns><c>true</c> if the skill transitioned from locked to unlocked; <c>false</c> if already unlocked or invalid.</returns>
        public static bool UnlockSkill(string skillId, bool showNotification = true)
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillUnlockManager.UnlockSkill: enter (SkillId='{skillId ?? "null"}', showNotification={showNotification}).");

            if (!TryGetLockedSkillForUnlock(skillId, out CustomSkillDefinition def, out CustomSkillState state))
                return false;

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

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillUnlockManager.UnlockSkill: exit (SkillId='{def.SkillId}', DisplayName='{def.DisplayName}', result=true).");
            return true;
        }

        private static bool TryGetLockedSkillForUnlock(
            string skillId,
            out CustomSkillDefinition def,
            out CustomSkillState state)
        {
            def = null;
            state = null;

            if (string.IsNullOrWhiteSpace(skillId))
            {
                Debug.LogWarning("[CustomSkillFramework] UnlockSkill ignored: SkillId is null or empty.");
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("SkillUnlockManager.UnlockSkill: early exit (null or empty SkillId).");
                return false;
            }

            if (!CustomSkillRegistry.Definitions.TryGetValue(skillId, out def))
            {
                Debug.LogWarning($"[CustomSkillFramework] UnlockSkill ignored: '{skillId}' is not registered.");
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"SkillUnlockManager.UnlockSkill: early exit ('{skillId}' not registered).");
                return false;
            }

            if (!CustomSkillRegistry.ActiveStates.TryGetValue(skillId, out state))
            {
                Debug.LogWarning($"[CustomSkillFramework] UnlockSkill ignored: '{skillId}' has no active state.");
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"SkillUnlockManager.UnlockSkill: early exit ('{skillId}' has no active state).");
                return false;
            }

            if (state.IsUnlocked)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"SkillUnlockManager.UnlockSkill: early exit ('{skillId}' is already unlocked).");
                return false;
            }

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

        /// <summary>
        /// Indexes all event-based unlock conditions defined on <paramref name="def"/>.
        /// </summary>
        /// <param name="def">The registered custom skill definition.</param>
        internal static void RegisterUnlockConditions(CustomSkillDefinition def)
        {
            SkillUnlockConditionIndex.RegisterConditions(def);
        }

        /// <summary>
        /// Removes all indexed event-based unlock conditions for <paramref name="skillId"/>.
        /// </summary>
        /// <param name="skillId">The skill identifier to unregister.</param>
        internal static void UnregisterUnlockConditions(string skillId)
        {
            SkillUnlockConditionIndex.UnregisterConditions(skillId);
        }

        /// <summary>
        /// Evaluates any locked custom skills subscribed to <paramref name="eventKey"/> and
        /// unlocks those whose condition group requirements are satisfied.
        /// </summary>
        /// <param name="eventKey">The event key that was just fired.</param>
        internal static void HandleUnlockEventFired(string eventKey)
        {
            if (lockedSkillCount <= 0 || !SkillUnlockConditionIndex.TryGetCandidateSkills(eventKey, out List<string> skillIds))
                return;

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillUnlockManager.HandleUnlockEventFired: enter (eventKey='{eventKey}', candidateSkills={skillIds.Count}).");

            int unlockedNow = 0;
            for (int i = 0; i < skillIds.Count; i++)
            {
                if (TryAdvanceCandidateSkillUnlock(skillIds[i], eventKey))
                    unlockedNow++;
            }

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillUnlockManager.HandleUnlockEventFired: exit (eventKey='{eventKey}', unlockedNow={unlockedNow}).");
        }

        private static bool TryAdvanceCandidateSkillUnlock(string skillId, string eventKey)
        {
            if (!CustomSkillRegistry.ActiveStates.TryGetValue(skillId, out CustomSkillState state) || state.IsUnlocked)
                return false;

            if (SkillUnlockConditionIndex.RecordEventAndCheckSatisfied(skillId, state, eventKey))
                return UnlockSkill(skillId, showNotification: true);

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillUnlockManager.HandleUnlockEventFired: progress recorded for '{skillId}' on '{eventKey}' ({state.CompletedUnlockEvents.Count} step(s) completed).");
            return false;
        }

        /// <summary>
        /// Recomputes the cached count of currently locked custom skills across <see cref="CustomSkillRegistry.ActiveStates"/>.
        /// </summary>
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
    }
}
