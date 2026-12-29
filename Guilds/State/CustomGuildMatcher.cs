using System;
using System.Collections.Generic;
using System.Reflection;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Guilds;

namespace CustomSkillFramework
{
    /// <summary>
    /// Evaluates guild-to-binding matching rules (by <see cref="FactionFile.GuildGroups"/>,
    /// faction ID, exact/normalized guild title, or non-member guild stub), filters rank and
    /// training skill lists for an <see cref="IGuild"/>, and resolves effective training caps.
    /// </summary>
    /// <seealso cref="CustomGuildRegistry"/>
    /// <seealso cref="GuildCustomSkillBinding"/>
    internal static class CustomGuildMatcher
    {
        /// <summary>
        /// Instantiates a concrete DFU <see cref="IGuild"/> implementation for <paramref name="group"/>
        /// when a non-member guild popup lacks implemented <c>GuildSkills</c>.
        /// </summary>
        internal static IGuild CreateConcreteGuildTemplate(FactionFile.GuildGroups group)
        {
            switch (group)
            {
                case FactionFile.GuildGroups.MagesGuild:
                    return new MagesGuild();
                case FactionFile.GuildGroups.FightersGuild:
                    return new FightersGuild();
                case FactionFile.GuildGroups.GeneralPopulace:
                    return new ThievesGuild();
                case FactionFile.GuildGroups.DarkBrotherHood:
                    return new DarkBrotherhood();
                default:
                    return null;
            }
        }

        /// <summary>
        /// Determines whether <paramref name="binding"/> applies to <paramref name="guild"/> by
        /// matching either <see cref="GuildCustomSkillBinding.GuildGroup"/> or
        /// <see cref="GuildCustomSkillBinding.GuildName"/>.
        /// </summary>
        internal static bool DoesBindingMatchGuild(GuildCustomSkillBinding binding, IGuild guild)
        {
            if (binding == null || guild == null)
                return false;

            bool hasNonMemberGroup = TryGetNonMemberGuildGroup(guild, out FactionFile.GuildGroups nonMemberGroup);
            string actualTitle = guild.GetGuildName();
            string normActual = NormalizeGuildName(actualTitle);

            if (binding.GuildGroup != FactionFile.GuildGroups.None &&
                MatchesGuildGroup(binding.GuildGroup, guild, hasNonMemberGroup, nonMemberGroup, normActual))
            {
                return true;
            }

            if (!string.IsNullOrWhiteSpace(binding.GuildName) &&
                MatchesGuildName(binding.GuildName, guild, hasNonMemberGroup, nonMemberGroup, actualTitle, normActual))
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// Returns all unlocked custom skill bindings that count toward guild rank/join checks for <paramref name="guild"/>.
        /// </summary>
        internal static List<GuildCustomSkillBinding> GetRankSkillsForGuild(
            IReadOnlyList<GuildCustomSkillBinding> bindings,
            IGuild guild)
        {
            var result = new List<GuildCustomSkillBinding>();
            if (bindings == null || guild == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomGuildMatcher.GetRankSkillsForGuild: early exit (null bindings or guild).");
                return result;
            }

            for (int i = 0; i < bindings.Count; i++)
            {
                GuildCustomSkillBinding b = bindings[i];
                if (b.CountsForRank &&
                    SkillUnlockManager.IsSkillUnlocked(b.SkillId) &&
                    DoesBindingMatchGuild(b, guild))
                {
                    result.Add(b);
                }
            }

            CustomSkillFrameworkMod.LogTrace($"CustomGuildMatcher.GetRankSkillsForGuild: matched {result.Count} rank skills for '{guild.GetGuildName()}'.");
            return result;
        }

        /// <summary>
        /// Returns all custom skill bindings available for training at <paramref name="guild"/>,
        /// including hidden skills explicitly flagged with <c>ShowInGuildTrainingWhileHidden</c>.
        /// </summary>
        internal static List<GuildCustomSkillBinding> GetTrainingSkillsForGuild(
            IReadOnlyList<GuildCustomSkillBinding> bindings,
            IGuild guild)
        {
            var result = new List<GuildCustomSkillBinding>();
            if (bindings == null || guild == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomGuildMatcher.GetTrainingSkillsForGuild: early exit (null bindings or guild).");
                return result;
            }

            for (int i = 0; i < bindings.Count; i++)
            {
                GuildCustomSkillBinding b = bindings[i];
                if (!b.AvailableForTraining || !DoesBindingMatchGuild(b, guild))
                    continue;

                if (SkillUnlockManager.IsSkillUnlocked(b.SkillId) ||
                    (CustomSkillRegistry.Definitions.TryGetValue(b.SkillId, out CustomSkillDefinition def) &&
                     def.ShowInGuildTrainingWhileHidden))
                {
                    result.Add(b);
                }
            }

            CustomSkillFrameworkMod.LogTrace($"CustomGuildMatcher.GetTrainingSkillsForGuild: matched {result.Count} training skills for '{guild.GetGuildName()}'.");
            return result;
        }

        /// <summary>
        /// Resolves the effective maximum training skill cap for <paramref name="binding"/>,
        /// honoring per-binding overrides, global training caps, and Roleplay Realism stat caps.
        /// </summary>
        internal static int GetEffectiveMaxTrainingSkill(GuildCustomSkillBinding binding, IGuild guild)
        {
            if (binding == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomGuildMatcher.GetEffectiveMaxTrainingSkill: early exit (null binding, default=50).");
                return 50;
            }

            if (binding.TrainingMaxOverride > 0)
                return binding.TrainingMaxOverride;

            if (CustomGuildTrainingConfig.GlobalTrainingMax.HasValue)
                return CustomGuildTrainingConfig.GlobalTrainingMax.Value;

            int baseCap = binding.MaxTrainingSkill;

            if (CustomGuildRrCompat.IsRoleplayRealismActive &&
                CustomSkillRegistry.Definitions.TryGetValue(binding.SkillId, out CustomSkillDefinition def) &&
                CustomGuildRrCompat.TryGetRoleplayRealismCap(def.GoverningStat, out int rrCap))
            {
                CustomSkillFrameworkMod.LogTrace($"CustomGuildMatcher.GetEffectiveMaxTrainingSkill: '{binding.SkillId}' capped by RoleplayRealism to {rrCap}.");
                return rrCap;
            }

            return baseCap;
        }

        /// <summary>
        /// Checks whether <paramref name="group"/> matches <paramref name="guild"/> via non-member
        /// stub group, active <see cref="GuildManager"/> faction ID, or normalized guild title.
        /// </summary>
        private static bool MatchesGuildGroup(
            FactionFile.GuildGroups group,
            IGuild guild,
            bool hasNonMemberGroup,
            FactionFile.GuildGroups nonMemberGroup,
            string normActual)
        {
            if (hasNonMemberGroup && group == nonMemberGroup)
                return true;

            IGuild groupGuild = GameManager.Instance?.GuildManager?.GetGuild(group);
            if (groupGuild != null && groupGuild.GetFactionId() > 0 && groupGuild.GetFactionId() == guild.GetFactionId())
                return true;

            return !string.IsNullOrEmpty(normActual) &&
                   string.Equals(normActual, group.ToString(), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Checks whether <paramref name="bindingGuildName"/> matches <paramref name="guild"/> by
        /// exact title, normalized title, or parsed <see cref="FactionFile.GuildGroups"/> enum name.
        /// </summary>
        private static bool MatchesGuildName(
            string bindingGuildName,
            IGuild guild,
            bool hasNonMemberGroup,
            FactionFile.GuildGroups nonMemberGroup,
            string actualTitle,
            string normActual)
        {
            if (!string.IsNullOrEmpty(actualTitle) &&
                string.Equals(actualTitle, bindingGuildName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            string normBinding = NormalizeGuildName(bindingGuildName);
            if (!string.IsNullOrEmpty(normActual) &&
                string.Equals(normActual, normBinding, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return Enum.TryParse(normBinding, true, out FactionFile.GuildGroups parsedGroup) &&
                   parsedGroup != FactionFile.GuildGroups.None &&
                   MatchesGuildGroup(parsedGroup, guild, hasNonMemberGroup, nonMemberGroup, normActual);
        }

        /// <summary>
        /// Strips leading <c>"The "</c>, whitespace, and apostrophes so titles like
        /// <c>"The Mages Guild"</c> and <c>"Fighters' Guild"</c> normalize to enum-comparable keys.
        /// </summary>
        private static string NormalizeGuildName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return string.Empty;

            string trimmed = name.Trim();
            if (trimmed.StartsWith("The ", StringComparison.OrdinalIgnoreCase))
                trimmed = trimmed.Substring(4);

            return trimmed.Replace(" ", string.Empty).Replace("'", string.Empty);
        }

        /// <summary>
        /// Reflects the guildGroup field off DFU's NonMemberGuild stub when
        ///  returns <= 0.
        /// 
        private static bool TryGetNonMemberGuildGroup(IGuild guild, out FactionFile.GuildGroups group)
        {
            group = FactionFile.GuildGroups.None;
            if (guild == null || guild.GetFactionId() > 0)
                return false;
            FieldInfo field = guild.GetType().GetField(
            "guildGroup",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (field != null && field.GetValue(guild) is FactionFile.GuildGroups g && g != FactionFile.GuildGroups.None)
            {
                group = g;
                return true;
            }
            return false;
        }
    }
}