using System;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Declarative test case for invalid <c>AdvancementMultiplier</c> validation fallback (Section 2A.1–2A.2).
    /// </summary>
    internal struct MultiplierFallbackCase
    {
        public string TestId;
        public string SkillId;
        public string DisplayName;
        public DFCareer.Stats GoverningStat;
        public float RawMultiplier;
        public float ExpectedMultiplier;
    }

    /// <summary>
    /// Declarative test case for practice-use advancement threshold boundaries (Section 2C.1–2C.4).
    /// </summary>
    internal struct AdvancementThresholdCase
    {
        public string TestId;
        public string Label;
        public short StartLevel;
        public bool UseZeroUses;
        public int OffsetFromNeeded;
        public short ExpectedEndLevel;
        public bool ExpectUsesReset;
    }

    /// <summary>
    /// Declarative test case for sequential 95/100 skill mastery cap steps (Section 2E.1–2E.4).
    /// </summary>
    internal struct MasteryCapStepCase
    {
        public string TestId;
        public string Label;
        public string TargetSkillId;
        public short StartLevel;
        public short ExpectedEndLevel;
        public bool ExpectMasteredFlag;
    }

    /// <summary>
    /// Declarative test case for <see cref="SkillAdvancementFormulas.CountsTowardCharacterLevel"/> (Section 2F.1).
    /// </summary>
    internal struct TierLevelCountCase
    {
        public CustomSkillTier Tier;
        public bool ExpectedCountsTowardLevel;
    }

    /// <summary>
    /// Parameter point passed to <see cref="FormulaMatrixModeCase.ExpectedCalculator"/> during 1,500-case sweeps.
    /// </summary>
    internal struct FormulaMatrixPoint
    {
        public short SkillLevel;
        public int StatValue;
        public int PlayerLevel;
        public float EffSkillMult;
        public float CareerMult;
    }

    /// <summary>
    /// Declarative descriptor for a 1,500-case advancement formula matrix sweep (Section 2G.1–2G.2).
    /// </summary>
    internal struct FormulaMatrixModeCase
    {
        public string TestId;
        public string Label;
        public bool ForcePenwick;
        public Func<FormulaMatrixPoint, int> ExpectedCalculator;
    }

    /// <summary>
    /// Centralized data-driven test tables for Suite 02 (<see cref="Suite02_ThresholdAndMasteryTests"/>,
    /// <see cref="Suite02_CareerPoolingAndLevelSyncTests"/>, and <see cref="Suite02_FormulaMatrixAndReflexesTests"/>).
    /// </summary>
    internal static class Suite02_AdvancementTables
    {
        internal static readonly PlayerReflexes[] AllPlayerReflexes =
        {
            PlayerReflexes.VeryHigh,
            PlayerReflexes.High,
            PlayerReflexes.Average,
            PlayerReflexes.Low,
            PlayerReflexes.VeryLow
        };

        internal static MultiplierFallbackCase[] BuildMultiplierFallbackCases()
        {
            return new[]
            {
                new MultiplierFallbackCase
                {
                    TestId = "2A.1", SkillId = CustomSkillTestHarness.TestSkillA, DisplayName = "CSF SelfTest ZeroMult",
                    GoverningStat = DFCareer.Stats.Agility, RawMultiplier = 0f, ExpectedMultiplier = 1.0f
                },
                new MultiplierFallbackCase
                {
                    TestId = "2A.2", SkillId = CustomSkillTestHarness.TestSkillB, DisplayName = "CSF SelfTest NegMult",
                    GoverningStat = DFCareer.Stats.Intelligence, RawMultiplier = -2.5f, ExpectedMultiplier = 1.0f
                }
            };
        }

        internal static readonly AdvancementThresholdCase[] ThresholdCases =
        {
            new AdvancementThresholdCase { TestId = "2C.1", Label = "Uses=0", StartLevel = 30, UseZeroUses = true, OffsetFromNeeded = 0, ExpectedEndLevel = 30, ExpectUsesReset = true },
            new AdvancementThresholdCase { TestId = "2C.2", Label = "Uses=needed-1", StartLevel = 30, UseZeroUses = false, OffsetFromNeeded = -1, ExpectedEndLevel = 30, ExpectUsesReset = false },
            new AdvancementThresholdCase { TestId = "2C.3", Label = "Uses=exact needed", StartLevel = 30, UseZeroUses = false, OffsetFromNeeded = 0, ExpectedEndLevel = 31, ExpectUsesReset = true },
            new AdvancementThresholdCase { TestId = "2C.4", Label = "Uses=needed+50 excess", StartLevel = 31, UseZeroUses = false, OffsetFromNeeded = 50, ExpectedEndLevel = 32, ExpectUsesReset = true }
        };

        internal static MasteryCapStepCase[] BuildMasteryCapStepCases()
        {
            return new[]
            {
                new MasteryCapStepCase { TestId = "2E.1", Label = "Uncapped Major 95->96", TargetSkillId = CustomSkillTestHarness.TestSkillB, StartLevel = 95, ExpectedEndLevel = 96, ExpectMasteredFlag = false },
                new MasteryCapStepCase { TestId = "2E.2", Label = "Primary 99->100 Master", TargetSkillId = CustomSkillTestHarness.TestSkillA, StartLevel = 99, ExpectedEndLevel = 100, ExpectMasteredFlag = true },
                new MasteryCapStepCase { TestId = "2E.3", Label = "Capped Major stays 95", TargetSkillId = CustomSkillTestHarness.TestSkillB, StartLevel = 95, ExpectedEndLevel = 95, ExpectMasteredFlag = true },
                new MasteryCapStepCase { TestId = "2E.4", Label = "Mastered stays 100", TargetSkillId = CustomSkillTestHarness.TestSkillA, StartLevel = 100, ExpectedEndLevel = 100, ExpectMasteredFlag = true }
            };
        }

        internal static readonly TierLevelCountCase[] TierLevelCountCases =
        {
            new TierLevelCountCase { Tier = CustomSkillTier.Primary, ExpectedCountsTowardLevel = true },
            new TierLevelCountCase { Tier = CustomSkillTier.Major, ExpectedCountsTowardLevel = true },
            new TierLevelCountCase { Tier = CustomSkillTier.Minor, ExpectedCountsTowardLevel = true },
            new TierLevelCountCase { Tier = CustomSkillTier.Miscellaneous, ExpectedCountsTowardLevel = false }
        };
    }
}
