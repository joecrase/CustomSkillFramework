using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;

namespace CustomSkillFramework
{
    public class SkillModifierEntry
    {
        public string SourceId;
        public int Amount;
        public ulong ExpiresAtWorldSeconds;
    }

    public static class CustomSkillModifierSystem
    {
        private const string DEFAULT_SOURCE_ID = "GenericMod";

        private static readonly Dictionary<string, List<SkillModifierEntry>> activeModifiers =
            new Dictionary<string, List<SkillModifierEntry>>(StringComparer.OrdinalIgnoreCase);

        public static bool AddOrUpdateModifier(string skillId, string sourceId, int amount, uint durationSeconds = 0)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillModifierSystem.AddOrUpdateModifier: enter (SkillId='{skillId ?? "null"}', SourceId='{sourceId ?? "null"}', amount={amount}, durationSeconds={durationSeconds}).");

            if (string.IsNullOrWhiteSpace(skillId) || !CustomSkillRegistry.Definitions.ContainsKey(skillId))
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillModifierSystem.AddOrUpdateModifier: early exit ('{skillId ?? "null"}' not registered).");
                return false;
            }

            if (string.IsNullOrWhiteSpace(sourceId))
                sourceId = DEFAULT_SOURCE_ID;

            if (amount == 0)
            {
                RemoveModifier(skillId, sourceId);
                CustomSkillFrameworkMod.LogTrace($"CustomSkillModifierSystem.AddOrUpdateModifier: early exit (amount=0; removed modifier for '{skillId}' [{sourceId}]).");
                return true;
            }

            if (!activeModifiers.TryGetValue(skillId, out List<SkillModifierEntry> list))
            {
                list = new List<SkillModifierEntry>();
                activeModifiers[skillId] = list;
            }

            ulong expiresAt = 0;
            if (durationSeconds > 0 && DaggerfallUnity.Instance != null && DaggerfallUnity.Instance.WorldTime != null)
            {
                expiresAt = DaggerfallUnity.Instance.WorldTime.Now.ToSeconds() + durationSeconds;
            }

            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].SourceId, sourceId, StringComparison.OrdinalIgnoreCase))
                {
                    list[i].Amount = amount;
                    list[i].ExpiresAtWorldSeconds = expiresAt;
                    CustomSkillFrameworkMod.LogTrace($"CustomSkillModifierSystem.AddOrUpdateModifier: exit (updated '{skillId}' [{sourceId}] = {amount:+#;-#;0}, duration={durationSeconds}s, result=true).");
                    return true;
                }
            }

            list.Add(new SkillModifierEntry
            {
                SourceId = sourceId,
                Amount = amount,
                ExpiresAtWorldSeconds = expiresAt
            });
            CustomSkillFrameworkMod.LogTrace($"CustomSkillModifierSystem.AddOrUpdateModifier: exit (added '{skillId}' [{sourceId}] = {amount:+#;-#;0}, duration={durationSeconds}s, result=true).");
            return true;
        }


        public static bool RemoveModifier(string skillId, string sourceId)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillModifierSystem.RemoveModifier: enter (SkillId='{skillId ?? "null"}', SourceId='{sourceId ?? "null"}').");

            if (string.IsNullOrWhiteSpace(skillId))
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillModifierSystem.RemoveModifier: early exit (null or empty SkillId).");
                return false;
            }

            if (string.IsNullOrWhiteSpace(sourceId))
                sourceId = DEFAULT_SOURCE_ID;

            if (!activeModifiers.TryGetValue(skillId, out List<SkillModifierEntry> list))
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillModifierSystem.RemoveModifier: early exit (no active modifiers for '{skillId}').");
                return false;
            }

            bool removed = false;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (string.Equals(list[i].SourceId, sourceId, StringComparison.OrdinalIgnoreCase))
                {
                    list.RemoveAt(i);
                    removed = true;
                }
            }

            if (list.Count == 0)
                activeModifiers.Remove(skillId);

            CustomSkillFrameworkMod.LogTrace($"CustomSkillModifierSystem.RemoveModifier: exit (SkillId='{skillId}', SourceId='{sourceId}', removed={removed}).");
            return removed;
        }

        public static int GetTotalModifier(string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId) || !activeModifiers.TryGetValue(skillId, out List<SkillModifierEntry> list))
                return 0;

            ulong nowSeconds = (DaggerfallUnity.Instance != null && DaggerfallUnity.Instance.WorldTime != null)
                ? DaggerfallUnity.Instance.WorldTime.Now.ToSeconds()
                : 0;

            int sum = 0;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i].ExpiresAtWorldSeconds > 0 && nowSeconds >= list[i].ExpiresAtWorldSeconds)
                {
                    list.RemoveAt(i);
                    continue;
                }
                sum += list[i].Amount;
            }

            if (list.Count == 0)
                activeModifiers.Remove(skillId);

            return sum;
        }

        public static short GetLiveSkillLevel(string skillId)
        {
            short baseLevel = CustomSkillRegistry.GetSkillLevel(skillId);
            if (baseLevel <= 0)
                return 0;

            int totalMod = GetTotalModifier(skillId);
            return (short)Mathf.Clamp(baseLevel + totalMod, 1, 200);
        }

        public static void ClearModifiersForSkill(string skillId)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillModifierSystem.ClearModifiersForSkill: enter (SkillId='{skillId ?? "null"}').");
            if (string.IsNullOrWhiteSpace(skillId))
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillModifierSystem.ClearModifiersForSkill: early exit (null or empty SkillId).");
                return;
            }

            bool removed = activeModifiers.Remove(skillId);
            CustomSkillFrameworkMod.LogTrace($"CustomSkillModifierSystem.ClearModifiersForSkill: exit (SkillId='{skillId}', removed={removed}).");
        }

        public static void ClearAll()
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillModifierSystem.ClearAll: enter (skillBucketCount={activeModifiers.Count}).");
            activeModifiers.Clear();
            CustomSkillFrameworkMod.LogTrace("CustomSkillModifierSystem.ClearAll: exit.");
        }

    }
}

