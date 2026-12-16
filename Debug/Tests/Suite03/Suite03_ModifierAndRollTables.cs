namespace CustomSkillFramework
{
    /// <summary>
    /// Declarative test case for invalid skill modifier add/remove guards (Section 3A.2–3A.3).
    /// </summary>
    internal struct InvalidModifierGuardCase
    {
        public string TestId;
        public string Label;
        public bool IsRemove;
        public string SkillId;
        public string SourceId;
    }

    /// <summary>
    /// Declarative test case for live skill level floor (<c>1</c>) and ceiling (<c>200</c>) clamping (Section 3C.1–3C.2).
    /// </summary>
    internal struct ModifierClampCase
    {
        public string TestId;
        public string Label;
        public int Delta;
        public short ExpectedLiveLevel;
        public short ExpectedBaseLevel;
    }

    /// <summary>
    /// Declarative timeline step for timed modifier expiration and duration refresh (Section 3D.2–3D.4).
    /// </summary>
    internal struct TimedModifierStepCase
    {
        public string TestId;
        public string Label;
        public float AdvanceSeconds;
        public bool ApplyRefresh;
        public int RefreshAmount;
        public uint RefreshDuration;
        public short ExpectedLiveLevel;
    }

    /// <summary>
    /// Declarative test case for <c>RollSkillCheck</c> chance clamping, buffs, <c>IncludeStats</c>,
    /// and locked/unregistered skill handling (Section 3E.1–3E.5, 3E.7).
    /// </summary>
    internal struct SkillRollChanceCase
    {
        public string TestId;
        public string Label;
        public string SkillId;
        public bool UseDefaultOptions;
        public int Difficulty;
        public int BuffAmount;
        public short TallyOnSuccess;
        public short TallyOnFail;
        public bool IncludeStats;
        public int ExpectedChance;
        public short ExpectedEffective;
        public short ExpectedBase;
        public int ExpectedKeyCount;
        public bool ExpectSuppressedUses;
    }

    /// <summary>
    /// Declarative test case for deterministic <c>TallyOnSuccess</c> and <c>TallyOnFail</c> awards (Section 3E.6).
    /// </summary>
    internal struct DeterministicRollTallyCase
    {
        public string Label;
        public int Difficulty;
        public short TallyOnSuccess;
        public short TallyOnFail;
        public bool ExpectSuccess;
        public short ExpectedUses;
    }

    /// <summary>
    /// Centralized data-driven test tables for Suite 03 (<see cref="Suite03_SkillModifierTests"/>
    /// and <see cref="Suite03_SkillCheckRollTests"/>).
    /// </summary>
    internal static class Suite03_ModifierAndRollTables
    {
        internal static readonly InvalidModifierGuardCase[] InvalidGuardCases =
        {
            new InvalidModifierGuardCase { TestId = "3A.2", Label = "AddOrUpdateModifier for unregistered skill", IsRemove = false, SkillId = CustomSkillTestConstants.NON_EXISTENT_SKILL, SourceId = "Src1" },
            new InvalidModifierGuardCase { TestId = "3A.2", Label = "AddOrUpdateModifier for empty SkillId", IsRemove = false, SkillId = "", SourceId = "Src1" },
            new InvalidModifierGuardCase { TestId = "3A.3", Label = "RemoveModifier for unregistered skill", IsRemove = true, SkillId = CustomSkillTestConstants.NON_EXISTENT_SKILL, SourceId = "Src1" }
        };

        internal static readonly ModifierClampCase[] ClampCases =
        {
            new ModifierClampCase { TestId = "3C.1", Label = "Drain -100 clamped to 1", Delta = -100, ExpectedLiveLevel = 1, ExpectedBaseLevel = 25 },
            new ModifierClampCase { TestId = "3C.2", Label = "Fortify +500 clamped to 200", Delta = 500, ExpectedLiveLevel = 200, ExpectedBaseLevel = 25 }
        };

        internal static readonly TimedModifierStepCase[] TimedSteps =
        {
            new TimedModifierStepCase { TestId = "3D.2", Label = "Active at 3s of 5s", AdvanceSeconds = 3f, ApplyRefresh = false, ExpectedLiveLevel = 40 },
            new TimedModifierStepCase { TestId = "3D.3", Label = "Refreshed (+20, +5s) active at t=6s", AdvanceSeconds = 3f, ApplyRefresh = true, RefreshAmount = 20, RefreshDuration = 5u, ExpectedLiveLevel = 45 },
            new TimedModifierStepCase { TestId = "3D.4", Label = "Expired back to 25 at t=9s", AdvanceSeconds = 3f, ApplyRefresh = false, ExpectedLiveLevel = 25 }
        };

        internal static SkillRollChanceCase[] BuildRollChanceCases()
        {
            return new[]
            {
                new SkillRollChanceCase
                {
                    TestId = "3E.1", Label = "Unregistered skill returns Success=false & 0 stats",
                    SkillId = CustomSkillTestConstants.NON_EXISTENT_SKILL, Difficulty = 0, IncludeStats = true,
                    ExpectedChance = 0, ExpectedEffective = 0, ExpectedBase = 0, ExpectedKeyCount = 5
                },
                new SkillRollChanceCase
                {
                    TestId = "3E.2", Label = "Difficulty=+500 clamps Chance to 5%",
                    SkillId = CustomSkillTestHarness.TestSkillA, Difficulty = 500, IncludeStats = true,
                    ExpectedChance = 5, ExpectedEffective = 25, ExpectedBase = 25, ExpectedKeyCount = 5, ExpectSuppressedUses = true
                },
                new SkillRollChanceCase
                {
                    TestId = "3E.2", Label = "Difficulty=-500 clamps Chance to 95% & Uses=0",
                    SkillId = CustomSkillTestHarness.TestSkillA, Difficulty = -500, IncludeStats = true,
                    ExpectedChance = 95, ExpectedEffective = 25, ExpectedBase = 25, ExpectedKeyCount = 5, ExpectSuppressedUses = true
                },
                new SkillRollChanceCase
                {
                    TestId = "3E.3", Label = "Fortified +25 buff & Difficulty=10 yields Chance=40%",
                    SkillId = CustomSkillTestHarness.TestSkillA, Difficulty = 10, BuffAmount = 25, TallyOnSuccess = 4, TallyOnFail = 2, IncludeStats = true,
                    ExpectedChance = 40, ExpectedEffective = 50, ExpectedBase = 25, ExpectedKeyCount = 5
                },
                new SkillRollChanceCase
                {
                    TestId = "3E.4", Label = "IncludeStats=false returns 1-key dictionary",
                    SkillId = CustomSkillTestHarness.TestSkillA, Difficulty = 0, IncludeStats = false,
                    ExpectedKeyCount = 1
                },
                new SkillRollChanceCase
                {
                    TestId = "3E.5", Label = "Omitted options default to Difficulty=0, Chance=25%, Uses=0",
                    SkillId = CustomSkillTestHarness.TestSkillA, UseDefaultOptions = true, IncludeStats = true,
                    ExpectedChance = 25, ExpectedEffective = 25, ExpectedBase = 25, ExpectedKeyCount = 5, ExpectSuppressedUses = true
                },
                new SkillRollChanceCase
                {
                    TestId = "3E.7", Label = "Locked hidden skill rolls at 45% while suppressing tallies",
                    SkillId = CustomSkillTestHarness.TestHiddenSkill, Difficulty = 0, TallyOnSuccess = 5, TallyOnFail = 5, IncludeStats = true,
                    ExpectedChance = 45, ExpectedEffective = 45, ExpectedBase = 45, ExpectedKeyCount = 5, ExpectSuppressedUses = true
                }
            };
        }

        internal static readonly DeterministicRollTallyCase[] DeterministicTallyCases =
        {
            new DeterministicRollTallyCase { Label = "TallyOnSuccess (+6)", Difficulty = -500, TallyOnSuccess = 6, TallyOnFail = 3, ExpectSuccess = true, ExpectedUses = 6 },
            new DeterministicRollTallyCase { Label = "TallyOnFail (+3)", Difficulty = 500, TallyOnSuccess = 6, TallyOnFail = 3, ExpectSuccess = false, ExpectedUses = 3 }
        };
    }
}
