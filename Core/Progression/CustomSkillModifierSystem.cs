using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;

namespace CustomSkillFramework
{
    /// <summary>
    /// Represents a single temporary or persistent additive modifier applied to a custom skill
    /// from an identified source (such as an equipped item, spell, potion, or external mod).
    /// </summary>
    /// <seealso cref="CustomSkillModifierSystem"/>
    public class SkillModifierEntry
    {
        /// <summary>
        /// The unique source identifier used to update or remove this modifier independently of other sources.
        /// </summary>
        public string SourceId;

        /// <summary>
        /// The signed skill-level delta added to the skill's permanent base level.
        /// </summary>
        public int Amount;

        /// <summary>
        /// The classic Daggerfall world-time timestamp in seconds at which this modifier expires,
        /// or <c>0</c> if the modifier persists until explicitly removed.
        /// </summary>
        public ulong ExpiresAtWorldSeconds;
    }

    /// <summary>
    /// Manages temporary and persistent additive modifiers on registered custom skills, lazily
    /// expiring time-limited entries against Daggerfall's world clock and clamping live skill levels
    /// to <c>[1, 200]</c>.
    /// </summary>
    /// <seealso cref="SkillModifierEntry"/>
    /// <seealso cref="CustomSkillRegistry"/>
    public static class CustomSkillModifierSystem
    {
        private const string DEFAULT_SOURCE_ID = "GenericMod";

        private static readonly Dictionary<string, List<SkillModifierEntry>> activeModifiers =
            new Dictionary<string, List<SkillModifierEntry>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Adds a new modifier or updates an existing modifier from <paramref name="sourceId"/> on
        /// the registered custom skill identified by <paramref name="skillId"/>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Passing <paramref name="amount"/> equal to <c>0</c> removes any existing modifier from
        /// <paramref name="sourceId"/> and returns <see langword="true"/>. If <paramref name="durationSeconds"/>
        /// is greater than <c>0</c>, the expiration timestamp is computed from
        /// <see cref="DaggerfallUnity.WorldTime"/>.
        /// </para>
        /// </remarks>
        /// <param name="skillId">The registered custom skill identifier to modify.</param>
        /// <param name="sourceId">
        /// The source identifier (defaults to <c>"GenericMod"</c> when <see langword="null"/> or whitespace).
        /// </param>
        /// <param name="amount">The signed skill modifier delta to apply.</param>
        /// <param name="durationSeconds">
        /// Optional duration in in-game seconds before automatic expiration (<c>0</c> for permanent).
        /// </param>
        /// <returns>
        /// <see langword="true"/> if the modifier was added, updated, or cleared on a registered skill;
        /// <see langword="false"/> if <paramref name="skillId"/> is invalid or unregistered.
        /// </returns>
        /// <seealso cref="RemoveModifier"/>
        /// <seealso cref="GetTotalModifier"/>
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


        /// <summary>
        /// Removes all modifier entries matching <paramref name="sourceId"/> (case-insensitive)
        /// from the custom skill identified by <paramref name="skillId"/>.
        /// </summary>
        /// <param name="skillId">The custom skill identifier whose modifier bucket is searched.</param>
        /// <param name="sourceId">
        /// The source identifier to remove (defaults to <c>"GenericMod"</c> when <see langword="null"/> or whitespace).
        /// </param>
        /// <returns>
        /// <see langword="true"/> if at least one matching modifier entry was removed; otherwise, <see langword="false"/>.
        /// </returns>
        /// <seealso cref="AddOrUpdateModifier"/>
        /// <seealso cref="ClearModifiersForSkill"/>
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

        /// <summary>
        /// Computes the net active modifier sum for <paramref name="skillId"/>, lazily pruning any
        /// entries whose <see cref="SkillModifierEntry.ExpiresAtWorldSeconds"/> has elapsed.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Intentionally avoids entry/exit trace spam on frequent UI/combat reads, logging only when
        /// one or more expired modifier entries are pruned.
        /// </para>
        /// </remarks>
        /// <param name="skillId">The custom skill identifier to query.</param>
        /// <returns>
        /// The net signed sum of all non-expired modifiers on <paramref name="skillId"/>, or <c>0</c> if none are active.
        /// </returns>
        /// <seealso cref="GetLiveSkillLevel"/>
        public static int GetTotalModifier(string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId) || !activeModifiers.TryGetValue(skillId, out List<SkillModifierEntry> list))
                return 0;

            ulong nowSeconds = (DaggerfallUnity.Instance != null && DaggerfallUnity.Instance.WorldTime != null)
                ? DaggerfallUnity.Instance.WorldTime.Now.ToSeconds()
                : 0;

            // Prune expired entries in reverse order while summing remaining active modifiers
            int sum = 0;
            int expiredCount = 0;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i].ExpiresAtWorldSeconds > 0 && nowSeconds >= list[i].ExpiresAtWorldSeconds)
                {
                    list.RemoveAt(i);
                    expiredCount++;
                    continue;
                }
                sum += list[i].Amount;
            }

            if (list.Count == 0)
                activeModifiers.Remove(skillId);

            if (expiredCount > 0 && CustomSkillFrameworkMod.VerboseLogging)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillModifierSystem.GetTotalModifier: pruned {expiredCount} expired modifier(s) for '{skillId}' (net={sum}).");
            }

            return sum;
        }

        /// <summary>
        /// Returns the effective live level of <paramref name="skillId"/> by combining its permanent
        /// base level from <see cref="CustomSkillRegistry.GetSkillLevel"/> with <see cref="GetTotalModifier"/>,
        /// clamped to <c>[1, 200]</c>.
        /// </summary>
        /// <param name="skillId">The custom skill identifier to query.</param>
        /// <returns>
        /// The clamped effective skill level in <c>[1, 200]</c>, or <c>0</c> if the skill is unregistered or uninitialized.
        /// </returns>
        /// <seealso cref="GetTotalModifier"/>
        public static short GetLiveSkillLevel(string skillId)
        {
            short baseLevel = CustomSkillRegistry.GetSkillLevel(skillId);
            if (baseLevel <= 0)
                return 0;

            int totalMod = GetTotalModifier(skillId);
            return (short)Mathf.Clamp(baseLevel + totalMod, 1, 200);
        }

        /// <summary>
        /// Removes all active modifiers across every source for the specified <paramref name="skillId"/>.
        /// </summary>
        /// <param name="skillId">The custom skill identifier whose modifier bucket should be cleared.</param>
        /// <seealso cref="RemoveModifier"/>
        /// <seealso cref="ClearAll"/>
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

        /// <summary>
        /// Clears all active skill modifiers across all registered custom skills (typically invoked on save load or new game).
        /// </summary>
        /// <seealso cref="ClearModifiersForSkill"/>
        public static void ClearAll()
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillModifierSystem.ClearAll: enter (skillBucketCount={activeModifiers.Count}).");
            activeModifiers.Clear();
            CustomSkillFrameworkMod.LogTrace("CustomSkillModifierSystem.ClearAll: exit.");
        }

    }
}

