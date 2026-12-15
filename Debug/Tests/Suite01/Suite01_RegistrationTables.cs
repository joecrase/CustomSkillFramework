using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;

namespace CustomSkillFramework
{
    /// <summary>
    /// Declarative test case for invalid registration rejection guards (Section 1A.1–1A.3).
    /// </summary>
    internal struct RegistrationRejectionCase
    {
        public string TestId;
        public string Label;
        public bool UseModMessage;
        public object Payload;
    }

    /// <summary>
    /// Declarative test case for missing/invalid <see cref="DFCareer.Stats"/> fallback to
    /// <see cref="DFCareer.Stats.Intelligence"/> (Section 1A.4–1A.5).
    /// </summary>
    internal struct StatFallbackCase
    {
        public string TestId;
        public string Label;
        public bool UseModMessage;
        public object Payload;
    }

    /// <summary>
    /// Declarative test case for <see cref="CustomSkillTier"/> starting values and <c>Uses</c> reset (Section 1C.1–1C.4).
    /// </summary>
    internal struct TierStartingValueCase
    {
        public string TestId;
        public CustomSkillTier Tier;
        public short ExpectedLevel;
        public bool ExpectUsesReset;
    }

    /// <summary>
    /// Declarative test case for dictionary payload coercion, inline triggers, and guild bindings (Section 1B.1–1B.5).
    /// </summary>
    internal struct SkillPayloadTestCase
    {
        public string TestId;
        public string Label;
        public string SkillId;
        public Dictionary<string, object> Payload;
        public DFCareer.Stats ExpectedStat;
        public string ExpectedDisplayName;
        public int ExpectedUnregisteredGuilds;
        public string InlineTriggerEvent;
        public short ExpectedTriggerUses;
    }

    /// <summary>
    /// Declarative test case for duplicate SkillId / DisplayName rejection and child rollback (Section 1B.6–1B.7).
    /// </summary>
    internal struct DuplicateRejectionCase
    {
        public string TestId;
        public string Label;
        public Dictionary<string, object> Payload;
        public bool VerifyNoChildLeak;
    }

    /// <summary>
    /// Declarative test case for case-insensitive <see cref="CustomSkillRegistry.FindDefinition"/> lookups (Section 1B.8).
    /// </summary>
    internal struct DefinitionLookupCase
    {
        public string Label;
        public string LookupKey;
        public bool ExpectFound;
    }

    /// <summary>
    /// Declarative test case for <see cref="CustomSkillRegistry.TallySkill"/> boundary checks (Section 1C.5–1C.7).
    /// </summary>
    internal struct TallyBoundaryCase
    {
        public string TestId;
        public short Delta;
        public short ExpectedUses;
        public string Description;
    }

    /// <summary>
    /// Centralized data-driven test tables for Suite 01 (<see cref="Suite01_RegistrationAndTiersTests"/>).
    /// </summary>
    internal static class Suite01_RegistrationTables
    {
        internal static readonly RegistrationRejectionCase[] RejectionCases =
        {
            new RegistrationRejectionCase { TestId = "1A.1", Label = "null definition", UseModMessage = false, Payload = null },
            new RegistrationRejectionCase { TestId = "1A.2", Label = "empty SkillId", UseModMessage = false, Payload = new CustomSkillDefinition { SkillId = "", DisplayName = "EmptyId" } },
            new RegistrationRejectionCase { TestId = "1A.2", Label = "whitespace SkillId", UseModMessage = false, Payload = new CustomSkillDefinition { SkillId = "   ", DisplayName = "WhitespaceId" } },
            new RegistrationRejectionCase { TestId = "1A.3", Label = "non-dictionary int payload (12345)", UseModMessage = true, Payload = 12345 }
        };

        internal static StatFallbackCase[] BuildStatFallbackCases()
        {
            return new[]
            {
                new StatFallbackCase
                {
                    TestId = "1A.4", Label = "GoverningStat.None in C#", UseModMessage = false,
                    Payload = new CustomSkillDefinition { SkillId = CustomSkillTestHarness.TestSkillA, DisplayName = "None Stat CS Skill", GoverningStat = DFCareer.Stats.None }
                },
                new StatFallbackCase
                {
                    TestId = "1A.4", Label = "invalid GoverningStat string in dict", UseModMessage = true,
                    Payload = new Dictionary<string, object>
                    {
                        { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                        { SkillDefinitionKeys.DISPLAY_NAME, "Bogus Stat Skill" },
                        { SkillDefinitionKeys.GOVERNING_STAT, "NotARealStat" }
                    }
                },
                new StatFallbackCase
                {
                    TestId = "1A.5", Label = "omitted GoverningStat in dict", UseModMessage = true,
                    Payload = new Dictionary<string, object>
                    {
                        { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                        { SkillDefinitionKeys.DISPLAY_NAME, "Default Stat Skill" }
                    }
                }
            };
        }

        internal static readonly TierStartingValueCase[] TierCases =
        {
            new TierStartingValueCase { TestId = "1C.1", Tier = CustomSkillTier.Miscellaneous, ExpectedLevel = 7, ExpectUsesReset = false },
            new TierStartingValueCase { TestId = "1C.2", Tier = CustomSkillTier.Minor, ExpectedLevel = 16, ExpectUsesReset = false },
            new TierStartingValueCase { TestId = "1C.3", Tier = CustomSkillTier.Major, ExpectedLevel = 24, ExpectUsesReset = false },
            new TierStartingValueCase { TestId = "1C.4", Tier = CustomSkillTier.Primary, ExpectedLevel = 33, ExpectUsesReset = true }
        };

        internal static SkillPayloadTestCase[] BuildSkillPayloadCases()
        {
            return new[]
            {
                new SkillPayloadTestCase
                {
                    TestId = "1B.1", Label = "full payload with string stat ('agility'), inline trigger & guild",
                    SkillId = CustomSkillTestHarness.TestSkillA,
                    Payload = new Dictionary<string, object>
                    {
                        { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                        { SkillDefinitionKeys.DISPLAY_NAME, "CSF SelfTest Skill A" },
                        { SkillDefinitionKeys.GOVERNING_STAT, "agility" },
                        { SkillDefinitionKeys.ADVANCEMENT_MULTIPLIER, 1.5f },
                        { SkillDefinitionKeys.STARTING_VALUE_MISC, (short)7 },
                        { SkillDefinitionKeys.STARTING_VALUE_MINOR, (short)16 },
                        { SkillDefinitionKeys.STARTING_VALUE_MAJOR, (short)24 },
                        { SkillDefinitionKeys.STARTING_VALUE_PRIMARY, (short)33 },
                        { SkillDefinitionKeys.TRIGGERS, new List<Dictionary<string, object>> { new Dictionary<string, object> { { SkillDefinitionKeys.EVENT_KEY, CustomSkillTestConstants.EVENT_INLINE_TRIG }, { SkillDefinitionKeys.FLAT_AMOUNT, (short)3 } } } },
                        { SkillDefinitionKeys.GUILDS, new List<Dictionary<string, object>> { new Dictionary<string, object> { { SkillDefinitionKeys.GUILD_GROUP, FactionFile.GuildGroups.MagesGuild }, { SkillDefinitionKeys.AVAILABLE_FOR_TRAINING, true }, { SkillDefinitionKeys.COUNTS_FOR_RANK, true } } } }
                    },
                    ExpectedStat = DFCareer.Stats.Agility, ExpectedDisplayName = "CSF SelfTest Skill A",
                    ExpectedUnregisteredGuilds = 1, InlineTriggerEvent = CustomSkillTestConstants.EVENT_INLINE_TRIG, ExpectedTriggerUses = 3
                },
                new SkillPayloadTestCase
                {
                    TestId = "1B.4", Label = "int GoverningStat, omitted DisplayName fallback & string-list Guilds",
                    SkillId = CustomSkillTestHarness.TestSkillB,
                    Payload = new Dictionary<string, object>
                    {
                        { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillB },
                        { SkillDefinitionKeys.GOVERNING_STAT, (int)DFCareer.Stats.Endurance },
                        { SkillDefinitionKeys.GUILDS, new List<string> { CustomSkillTestConstants.GUILD_FIGHTERS_NAME } }
                    },
                    ExpectedStat = DFCareer.Stats.Endurance, ExpectedDisplayName = CustomSkillTestHarness.TestSkillB,
                    ExpectedUnregisteredGuilds = 1, InlineTriggerEvent = null, ExpectedTriggerUses = 0
                }
            };
        }

        internal static DuplicateRejectionCase[] BuildDuplicateCases()
        {
            return new[]
            {
                new DuplicateRejectionCase
                {
                    TestId = "1B.6", Label = "duplicate SkillId (case-insensitive) with nested Triggers/Guilds",
                    VerifyNoChildLeak = true,
                    Payload = new Dictionary<string, object>
                    {
                        { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA.ToLowerInvariant() },
                        { SkillDefinitionKeys.DISPLAY_NAME, "Unique Name But Dup Id" },
                        { SkillDefinitionKeys.GOVERNING_STAT, DFCareer.Stats.Luck },
                        { SkillDefinitionKeys.TRIGGERS, new List<Dictionary<string, object>> { new Dictionary<string, object> { { SkillDefinitionKeys.EVENT_KEY, CustomSkillTestConstants.EVENT_SHOULD_NOT_EXIST }, { SkillDefinitionKeys.FLAT_AMOUNT, (short)99 } } } },
                        { SkillDefinitionKeys.GUILDS, new List<string> { CustomSkillTestConstants.GUILD_MAGES_NAME } }
                    }
                },
                new DuplicateRejectionCase
                {
                    TestId = "1B.7", Label = "duplicate DisplayName (case-insensitive) across distinct SkillId",
                    VerifyNoChildLeak = false,
                    Payload = new Dictionary<string, object>
                    {
                        { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestHiddenSkill },
                        { SkillDefinitionKeys.DISPLAY_NAME, "csf selftest skill a" },
                        { SkillDefinitionKeys.GOVERNING_STAT, DFCareer.Stats.Personality }
                    }
                }
            };
        }

        internal static DefinitionLookupCase[] BuildLookupCases()
        {
            return new[]
            {
                new DefinitionLookupCase { Label = "byId", LookupKey = CustomSkillTestHarness.TestSkillA, ExpectFound = true },
                new DefinitionLookupCase { Label = "byNameUpper", LookupKey = "CSF SELFTEST SKILL A", ExpectFound = true },
                new DefinitionLookupCase { Label = "unknownNull", LookupKey = CustomSkillTestConstants.NON_EXISTENT_SKILL, ExpectFound = false }
            };
        }

        internal static readonly TallyBoundaryCase[] TallyCases =
        {
            new TallyBoundaryCase { TestId = "1C.5", Delta = 0, ExpectedUses = 0, Description = "TallySkill with 0 amount should be ignored" },
            new TallyBoundaryCase { TestId = "1C.5", Delta = -10, ExpectedUses = 0, Description = "TallySkill with negative amount should be ignored" },
            new TallyBoundaryCase { TestId = "1C.6", Delta = 12, ExpectedUses = 12, Description = "TallySkill(+12) did not set Uses to 12" },
            new TallyBoundaryCase { TestId = "1C.7", Delta = short.MaxValue, ExpectedUses = short.MaxValue, Description = "TallySkill overflow expected clamped to short.MaxValue" }
        };
    }
}
