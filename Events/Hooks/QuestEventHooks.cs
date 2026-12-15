using System;
using System.Collections.Generic;
using DaggerfallWorkshop.Game.Questing;

namespace CustomSkillFramework
{
    /// <summary>
    /// Subscribes to Daggerfall Unity's <see cref="QuestMachine"/> lifecycle and tick events
    /// to dispatch quest start, completion/failure, faction quest, and individual quest task
    /// activation triggers into <see cref="SkillEventTriggerSystem"/>.
    /// </summary>
    internal static class QuestEventHooks
    {
        private const string EVENT_ON_QUEST_TASK_PREFIX = "OnQuestTask";

        private static readonly Dictionary<ulong, HashSet<string>> triggeredTasksByQuestUid =
            new Dictionary<ulong, HashSet<string>>();
        private static readonly HashSet<ulong> activeUidScratch = new HashSet<ulong>();
        private static readonly List<ulong> staleQuestUids = new List<ulong>();

        /// <summary>
        /// Subscribes to <see cref="QuestMachine"/> start, end, and tick events and clears cached task state.
        /// </summary>
        public static void RegisterAll()
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("QuestEventHooks.RegisterAll: enter.");

            triggeredTasksByQuestUid.Clear();
            QuestMachine.OnQuestStarted += HandleQuestStarted;
            QuestMachine.OnQuestEnded += HandleQuestEnded;
            QuestMachine.OnTick += HandleQuestMachineTick;

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("QuestEventHooks.RegisterAll: exit.");
        }

        /// <summary>
        /// Unsubscribes from <see cref="QuestMachine"/> events and clears cached task state.
        /// </summary>
        public static void UnregisterAll()
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("QuestEventHooks.UnregisterAll: enter.");

            QuestMachine.OnQuestStarted -= HandleQuestStarted;
            QuestMachine.OnQuestEnded -= HandleQuestEnded;
            QuestMachine.OnTick -= HandleQuestMachineTick;
            triggeredTasksByQuestUid.Clear();

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("QuestEventHooks.UnregisterAll: exit.");
        }


        private static void HandleQuestStarted(Quest quest)
        {
            if (quest == null)
                return;

            SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_QUEST_STARTED, 1);

            if (!string.IsNullOrWhiteSpace(quest.QuestName))
                SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_QUEST_STARTED}:{quest.QuestName}", 1);

            if (quest.FactionId > 0)
                SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_QUEST_FACTION_STARTED}:{quest.FactionId}", 1);

            // Seed initial task states so startup tasks aren't treated as mid-quest transitions
            SeedInitialTaskStates(quest);
        }

        private static void HandleQuestEnded(Quest quest)
        {
            if (quest == null)
                return;

            triggeredTasksByQuestUid.Remove(quest.UID);

            bool success = quest.QuestSuccess;
            string prefix = success ? EventTriggerKeys.ON_QUEST_COMPLETED : EventTriggerKeys.ON_QUEST_FAILED;
            SkillEventTriggerSystem.FireEvent(prefix, 1);

            if (!string.IsNullOrWhiteSpace(quest.QuestName))
            {
                SkillEventTriggerSystem.FireEvent($"{prefix}:{quest.QuestName}", 1);
            }

            if (quest.FactionId > 0)
            {
                string factionPrefix = success ? EventTriggerKeys.ON_QUEST_FACTION_COMPLETED : EventTriggerKeys.ON_QUEST_FACTION_FAILED;
                SkillEventTriggerSystem.FireEvent($"{factionPrefix}:{quest.FactionId}", 1);
            }
        }

        private static void HandleQuestMachineTick()
        {
            if (!QuestMachine.HasInstance)
                return;

            ulong[] activeUids = QuestMachine.Instance.GetAllActiveQuests();
            if (activeUids == null || activeUids.Length == 0)
            {
                triggeredTasksByQuestUid.Clear();
                return;
            }

            activeUidScratch.Clear();
            for (int i = 0; i < activeUids.Length; i++)
                PollSingleActiveQuest(activeUids[i]);

            PruneInactiveQuestStates();
        }

        private static void PollSingleActiveQuest(ulong uid)
        {
            activeUidScratch.Add(uid);

            Quest quest = QuestMachine.Instance.GetQuest(uid);
            if (quest == null || quest.QuestComplete || string.IsNullOrWhiteSpace(quest.QuestName))
                return;

            // First time seeing this quest (e.g. right after loading a save):
            // snapshot already-triggered tasks without firing duplicate events.
            if (!triggeredTasksByQuestUid.TryGetValue(uid, out HashSet<string> triggeredSet))
            {
                SeedInitialTaskStates(quest);
                return;
            }

            PollQuestTaskStates(quest, triggeredSet);
        }

        private static void PollQuestTaskStates(Quest quest, HashSet<string> triggeredSet)
        {
            Quest.TaskState[] taskStates = quest.GetTaskStates();
            if (taskStates == null)
                return;

            for (int t = 0; t < taskStates.Length; t++)
            {
                Quest.TaskState state = taskStates[t];
                if (!IsTrackableTaskState(state, out string taskName))
                    continue;

                if (state.set)
                {
                    if (triggeredSet.Add(taskName))
                        SkillEventTriggerSystem.FireEvent($"{EVENT_ON_QUEST_TASK_PREFIX}:{quest.QuestName}:{taskName}", 1);
                }
                else
                {
                    // Allow re-triggering if a quest clears/rearms a task (ClearTask)
                    triggeredSet.Remove(taskName);
                }
            }
        }

        private static void PruneInactiveQuestStates()
        {
            if (triggeredTasksByQuestUid.Count <= activeUidScratch.Count)
                return;

            staleQuestUids.Clear();
            foreach (ulong key in triggeredTasksByQuestUid.Keys)
            {
                if (!activeUidScratch.Contains(key))
                    staleQuestUids.Add(key);
            }

            for (int i = 0; i < staleQuestUids.Count; i++)
                triggeredTasksByQuestUid.Remove(staleQuestUids[i]);
        }

        private static void SeedInitialTaskStates(Quest quest)
        {
            var initialSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Quest.TaskState[] taskStates = quest.GetTaskStates();
            if (taskStates != null)
            {
                for (int i = 0; i < taskStates.Length; i++)
                {
                    Quest.TaskState state = taskStates[i];
                    if (state.set && IsTrackableTaskState(state, out string taskName))
                        initialSet.Add(taskName);
                }
            }
            triggeredTasksByQuestUid[quest.UID] = initialSet;
        }

        private static bool IsTrackableTaskState(Quest.TaskState state, out string taskName)
        {
            taskName = null;
            if (state.type == Task.TaskType.Headless || state.type == Task.TaskType.PersistUntil)
                return false;

            taskName = state.symbol?.Name;
            return !string.IsNullOrWhiteSpace(taskName);
        }
    }
}
