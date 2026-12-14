using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Guilds;

namespace CustomSkillFramework
{
    /// <summary>
    /// Stores and manages registered <see cref="GuildCustomSkillBinding"/> entries linking custom
    /// skills to vanilla or custom guilds, and exposes query helpers backed by
    /// <see cref="CustomGuildMatcher"/>.
    /// </summary>
    /// <seealso cref="GuildCustomSkillBinding"/>
    /// <seealso cref="CustomGuildMatcher"/>
    /// <seealso cref="CustomGuildProgressionHook"/>
    /// <seealso cref="CustomGuildTrainingHook"/>
    public static class CustomGuildRegistry
    {
        private static readonly List<GuildCustomSkillBinding> bindings = new List<GuildCustomSkillBinding>();

        /// <summary>Gets all currently registered guild-skill bindings.</summary>
        public static IReadOnlyList<GuildCustomSkillBinding> Bindings => bindings;

        /// <summary>
        /// Registers or replaces a <see cref="GuildCustomSkillBinding"/> for an already-registered custom skill.
        /// </summary>
        /// <param name="binding">The binding configuration to register.</param>
        /// <returns><see langword="true"/> if valid and registered; otherwise, <see langword="false"/>.</returns>
        public static bool RegisterGuildSkill(GuildCustomSkillBinding binding)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomGuildRegistry.RegisterGuildSkill: enter (SkillId='{binding?.SkillId ?? "null"}', GuildGroup={binding?.GuildGroup ?? FactionFile.GuildGroups.None}, GuildName='{binding?.GuildName ?? "null"}').");

            if (binding == null || string.IsNullOrWhiteSpace(binding.SkillId))
            {
                Debug.LogWarning("[CustomSkillFramework] RegisterGuildSkill ignored: missing SkillId.");
                CustomSkillFrameworkMod.LogTrace("CustomGuildRegistry.RegisterGuildSkill: early exit (null binding or empty SkillId).");
                return false;
            }

            if (!CustomSkillRegistry.Definitions.ContainsKey(binding.SkillId))
            {
                Debug.LogWarning($"[CustomSkillFramework] RegisterGuildSkill ignored: '{binding.SkillId}' is not a registered custom skill.");
                CustomSkillFrameworkMod.LogTrace($"CustomGuildRegistry.RegisterGuildSkill: early exit ('{binding.SkillId}' not registered).");
                return false;
            }

            if (binding.GuildGroup == FactionFile.GuildGroups.None && string.IsNullOrWhiteSpace(binding.GuildName))
            {
                Debug.LogWarning($"[CustomSkillFramework] RegisterGuildSkill ignored for '{binding.SkillId}': must specify GuildGroup or GuildName.");
                CustomSkillFrameworkMod.LogTrace($"CustomGuildRegistry.RegisterGuildSkill: early exit ('{binding.SkillId}' missing GuildGroup and GuildName).");
                return false;
            }

            int replacedCount = bindings.RemoveAll(b =>
                string.Equals(b.SkillId, binding.SkillId, StringComparison.OrdinalIgnoreCase) &&
                MatchesSameGuild(b, binding));

            bindings.Add(binding);
            CustomSkillFrameworkMod.LogTrace($"CustomGuildRegistry.RegisterGuildSkill: exit (SkillId='{binding.SkillId}', GuildGroup={binding.GuildGroup}, GuildName='{binding.GuildName}', Train={binding.AvailableForTraining}, Max={binding.MaxTrainingSkill}, Rank={binding.CountsForRank}, replaced={replacedCount > 0}, result=true).");
            return true;
        }

        /// <summary>
        /// Parses a mod-message payload dictionary into a <see cref="GuildCustomSkillBinding"/> and
        /// registers it via <see cref="RegisterGuildSkill"/>.
        /// </summary>
        /// <param name="dict">Payload dictionary keyed by <see cref="ModPayloadKeys"/> and binding field names.</param>
        /// <returns><see langword="true"/> if parsed and registered; otherwise, <see langword="false"/>.</returns>
        public static bool RegisterGuildSkillFromDictionary(Dictionary<string, object> dict)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomGuildRegistry.RegisterGuildSkillFromDictionary: enter (keys={dict?.Count ?? 0}).");

            if (dict == null)
            {
                Debug.LogWarning("[CustomSkillFramework] RegisterGuildSkill ignored: payload dictionary is null.");
                CustomSkillFrameworkMod.LogTrace("CustomGuildRegistry.RegisterGuildSkillFromDictionary: early exit (null dictionary).");
                return false;
            }

            string skillId = ModPayloadMapper.GetString(dict, ModPayloadKeys.SKILL_ID, null);
            if (string.IsNullOrWhiteSpace(skillId))
            {
                Debug.LogWarning("[CustomSkillFramework] RegisterGuildSkill ignored: missing SkillId.");
                CustomSkillFrameworkMod.LogTrace("CustomGuildRegistry.RegisterGuildSkillFromDictionary: early exit (missing or empty 'SkillId').");
                return false;
            }

            var binding = new GuildCustomSkillBinding();
            DefinitionFieldMapper<GuildCustomSkillBinding>.ApplyFromDictionary(binding, dict, isPartialUpdate: false);
            binding.SkillId = skillId;

            bool ok = RegisterGuildSkill(binding);
            CustomSkillFrameworkMod.LogTrace($"CustomGuildRegistry.RegisterGuildSkillFromDictionary: exit (SkillId='{skillId}', result={ok}).");
            return ok;
        }

        /// <summary>
        /// Instantiates a concrete DFU <see cref="IGuild"/> template for <paramref name="group"/>.
        /// </summary>
        internal static IGuild CreateConcreteGuildTemplate(FactionFile.GuildGroups group)
        {
            return CustomGuildMatcher.CreateConcreteGuildTemplate(group);
        }

        /// <summary>
        /// Returns whether <paramref name="binding"/> matches <paramref name="guild"/>.
        /// </summary>
        public static bool DoesBindingMatchGuild(GuildCustomSkillBinding binding, IGuild guild)
        {
            return CustomGuildMatcher.DoesBindingMatchGuild(binding, guild);
        }

        /// <summary>
        /// Returns all unlocked custom skill bindings that count toward rank/join checks for <paramref name="guild"/>.
        /// </summary>
        public static List<GuildCustomSkillBinding> GetRankSkillsForGuild(IGuild guild)
        {
            return CustomGuildMatcher.GetRankSkillsForGuild(bindings, guild);
        }

        /// <summary>
        /// Returns all custom skill bindings available for training at <paramref name="guild"/>.
        /// </summary>
        public static List<GuildCustomSkillBinding> GetTrainingSkillsForGuild(IGuild guild)
        {
            return CustomGuildMatcher.GetTrainingSkillsForGuild(bindings, guild);
        }

        /// <summary>
        /// Resolves the effective maximum training skill cap for <paramref name="binding"/> at <paramref name="guild"/>.
        /// </summary>
        public static int GetEffectiveMaxTrainingSkill(GuildCustomSkillBinding binding, IGuild guild)
        {
            return CustomGuildMatcher.GetEffectiveMaxTrainingSkill(binding, guild);
        }

        /// <summary>
        /// Removes all guild-skill bindings associated with <paramref name="skillId"/>.
        /// </summary>
        internal static int UnregisterAllForSkill(string skillId)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomGuildRegistry.UnregisterAllForSkill: enter (SkillId='{skillId ?? "null"}').");
            if (string.IsNullOrWhiteSpace(skillId))
            {
                CustomSkillFrameworkMod.LogTrace("CustomGuildRegistry.UnregisterAllForSkill: early exit (null or empty SkillId).");
                return 0;
            }

            int removed = bindings.RemoveAll(b => string.Equals(b.SkillId, skillId, StringComparison.OrdinalIgnoreCase));
            CustomSkillFrameworkMod.LogTrace($"CustomGuildRegistry.UnregisterAllForSkill: exit (SkillId='{skillId}', removed={removed}).");
            return removed;
        }

        /// <summary>
        /// Determines whether two bindings target the exact same guild so re-registration replaces cleanly.
        /// </summary>
        private static bool MatchesSameGuild(GuildCustomSkillBinding a, GuildCustomSkillBinding b)
        {
            if (a.GuildGroup != FactionFile.GuildGroups.None && b.GuildGroup != FactionFile.GuildGroups.None)
                return a.GuildGroup == b.GuildGroup;

            return !string.IsNullOrWhiteSpace(a.GuildName) &&
                   !string.IsNullOrWhiteSpace(b.GuildName) &&
                   string.Equals(a.GuildName, b.GuildName, StringComparison.OrdinalIgnoreCase);
        }
    }
}