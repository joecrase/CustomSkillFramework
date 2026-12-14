using System;
using System.Collections.Generic;
using DaggerfallWorkshop.Game.Questing;

namespace CustomSkillFramework
{
    internal static class QuestEventHooks
    {

        private static readonly Dictionary<ulong, HashSet<string>> triggeredTasksByQuestUid =
            new Dictionary<ulong, HashSet<string>>();
        private static readonly HashSet<ulong> activeUidScratch = new HashSet<ulong>();
        private static readonly List<ulong> staleQuestUids = new List<ulong>();

        public static void RegisterAll()
        {
            CustomSkillFrameworkMod.LogTrace("QuestEventHooks.RegisterAll: enter.");
            triggeredTasksByQuestUid.Clear();
            QuestMachine.OnQuestStarted += HandleQuestStarted;
            QuestMachine.OnQuestEnded += HandleQuestEnded;
            QuestMachine.OnTick += HandleQuestMachineTick;
            CustomSkillFrameworkMod.LogTrace("QuestEventHooks.RegisterAll: exit.");
        }

        public static void UnregisterAll()
        {
            CustomSkillFrameworkMod.LogTrace("QuestEventHooks.UnregisterAll: enter.");
            QuestMachine.OnQuestStarted -= HandleQuestStarted;
            QuestMachine.OnQuestEnded -= HandleQuestEnded;
            QuestMachine.OnTick -= HandleQuestMachineTick;
            triggeredTasksByQuestUid.Clear();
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
                if (triggeredTasksByQuestUid.Count > 0)
                    triggeredTasksByQuestUid.Clear();
                return;
            }

            activeUidScratch.Clear();
            for (int i = 0; i < activeUids.Length; i++)
            {
                ulong uid = activeUids[i];
                activeUidScratch.Add(uid);

                Quest quest = QuestMachine.Instance.GetQuest(uid);
                if (quest == null || quest.QuestComplete || string.IsNullOrWhiteSpace(quest.QuestName))
                    continue;

                // First time seeing this quest (e.g. right after loading a save):
                // snapshot already-triggered tasks without firing duplicate events.
                if (!triggeredTasksByQuestUid.TryGetValue(uid, out HashSet<string> triggeredSet))
                {
                    SeedInitialTaskStates(quest);
                    continue;
                }

                Quest.TaskState[] taskStates = quest.GetTaskStates();
                if (taskStates == null)
                    continue;

                for (int t = 0; t < taskStates.Length; t++)
                {
                    Quest.TaskState state = taskStates[t];
                    if (state.type == Task.TaskType.Headless || state.type == Task.TaskType.PersistUntil)
                        continue;

                    string taskName = state.symbol?.Name;
                    if (string.IsNullOrWhiteSpace(taskName))
                        continue;

                    if (state.set)
                    {
                        if (triggeredSet.Add(taskName))
                        {
                            SkillEventTriggerSystem.FireEvent($"OnQuestTask:{quest.QuestName}:{taskName}", 1);
                        }
                    }
                    else
                    {
                        // Allow re-triggering if a quest clears/rearms a task (ClearTask)
                        triggeredSet.Remove(taskName);
                    }
                }
            }

            if (triggeredTasksByQuestUid.Count > activeUidScratch.Count)
            {
                staleQuestUids.Clear();
                foreach (ulong key in triggeredTasksByQuestUid.Keys)
                {
                    if (!activeUidScratch.Contains(key))
                        staleQuestUids.Add(key);
                }
                for (int i = 0; i < staleQuestUids.Count; i++)
                    triggeredTasksByQuestUid.Remove(staleQuestUids[i]);
            }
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
                    if (state.type == Task.TaskType.Headless || state.type == Task.TaskType.PersistUntil)
                        continue;

                    if (state.set && !string.IsNullOrWhiteSpace(state.symbol?.Name))
                        initialSet.Add(state.symbol.Name);
                }
            }
            triggeredTasksByQuestUid[quest.UID] = initialSet;
        }
    }
}
