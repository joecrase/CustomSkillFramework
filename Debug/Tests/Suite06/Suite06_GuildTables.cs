using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;

namespace CustomSkillFramework
{
    /// <summary>
    /// Declarative test case for invalid guild skill registration guards (Section 6A.1).
    /// </summary>
    internal struct InvalidGuildLinkCase
    {
        public string Label;
        public object Payload;
    }

    /// <summary>
    /// Declarative test case for training skill cap priority order (Section 6B.2).
    /// </summary>
    internal struct TrainingCapPrecedenceCase
    {
        public string Label;
        public int BindingMaxOverride;
        public int? GlobalMax;
        public int ExpectedCap;
    }

    /// <summary>
    /// Declarative test case for guild training session rejection boundaries (cooldown, gold, over-cap, Section 6C.1–6C.2, 6C.4).
    /// </summary>
    internal struct TrainingRejectionCase
    {
        public string TestId;
        public string Label;
        public short SkillLevel;
        public uint MinutesSinceLastTrain;
        public int GoldOffsetFromCost;
    }

    /// <summary>
    /// Declarative descriptor for rank vs. non-rank test skills in guild promotion checks (Section 6D.1).
    /// </summary>
    internal struct GuildRankSkillCase
    {
        public string SkillId;
        public string DisplayName;
        public DFCareer.Stats GoverningStat;
        public short StartingValue;
        public bool CountsForRank;
    }

    /// <summary>
    /// Centralized data-driven test tables for Suite 06 (<see cref="Suite06_GuildRegistrationAndConfigTests"/>,
    /// <see cref="Suite06_GuildTrainingExecutionTests"/>, and <see cref="Suite06_GuildProgressionPromotionTests"/>).
    /// </summary>
    internal static class Suite06_GuildTables
    {
        internal static InvalidGuildLinkCase[] BuildInvalidGuildLinkCases()
        {
            return new[]
            {
                new InvalidGuildLinkCase { Label = "null payload", Payload = null },
                new InvalidGuildLinkCase
                {
                    Label = "empty SkillId",
                    Payload = new Dictionary<string, object> { { SkillDefinitionKeys.SKILL_ID, "" }, { SkillDefinitionKeys.GUILD_GROUP, FactionFile.GuildGroups.MagesGuild } }
                },
                new InvalidGuildLinkCase
                {
                    Label = "unregistered SkillId",
                    Payload = new Dictionary<string, object> { { SkillDefinitionKeys.SKILL_ID, CustomSkillTestConstants.NON_EXISTENT_SKILL }, { SkillDefinitionKeys.GUILD_GROUP, FactionFile.GuildGroups.MagesGuild } }
                },
                new InvalidGuildLinkCase
                {
                    Label = "GuildGroup.None with blank GuildName",
                    Payload = new Dictionary<string, object> { { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA }, { SkillDefinitionKeys.GUILD_GROUP, FactionFile.GuildGroups.None }, { SkillDefinitionKeys.GUILD_NAME, "" } }
                }
            };
        }

        internal static TrainingCapPrecedenceCase[] BuildCapPrecedenceCases(int fallbackCap)
        {
            return new[]
            {
                new TrainingCapPrecedenceCase { Label = "TrainingMaxOverride (75)", BindingMaxOverride = 75, GlobalMax = 60, ExpectedCap = 75 },
                new TrainingCapPrecedenceCase { Label = "GlobalTrainingMax (60)", BindingMaxOverride = -1, GlobalMax = 60, ExpectedCap = 60 },
                new TrainingCapPrecedenceCase { Label = "RR/Base MaxTrainingSkill", BindingMaxOverride = -1, GlobalMax = null, ExpectedCap = fallbackCap }
            };
        }

        internal static readonly TrainingRejectionCase[] TrainingRejectionCases =
        {
            new TrainingRejectionCase { TestId = "6C.1", Label = "Within 720-minute cooldown", SkillLevel = 50, MinutesSinceLastTrain = 100, GoldOffsetFromCost = 50000 },
            new TrainingRejectionCase { TestId = "6C.2", Label = "Insufficient gold (cost - 1)", SkillLevel = 50, MinutesSinceLastTrain = 1000, GoldOffsetFromCost = -1 },
            new TrainingRejectionCase { TestId = "6C.4", Label = "Above cap (level 51 > 50)", SkillLevel = 51, MinutesSinceLastTrain = 1000, GoldOffsetFromCost = 500 }
        };

        internal static GuildRankSkillCase[] BuildGuildRankSkillCases()
        {
            return new[]
            {
                new GuildRankSkillCase { SkillId = CustomSkillTestHarness.TestSkillA, DisplayName = "CSF SelfTest RankHigh", GoverningStat = DFCareer.Stats.Intelligence, StartingValue = 75, CountsForRank = true },
                new GuildRankSkillCase { SkillId = CustomSkillTestConstants.TEST_EXTRA_GUILD_SKILL, DisplayName = "CSF SelfTest RankLow", GoverningStat = DFCareer.Stats.Willpower, StartingValue = 42, CountsForRank = true },
                new GuildRankSkillCase { SkillId = CustomSkillTestHarness.TestSkillB, DisplayName = "CSF SelfTest NonRank", GoverningStat = DFCareer.Stats.Intelligence, StartingValue = 95, CountsForRank = false }
            };
        }
    }
}
