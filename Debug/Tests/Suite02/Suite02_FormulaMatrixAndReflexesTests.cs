using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;

namespace CustomSkillFramework
{
    /// <summary>
    /// Runs an exhaustive 3,000-case math verification matrix across Standard Daggerfall and
    /// Penwick Governing Attributes advancement formulas, plus exact threshold boundary tests
    /// for Penwick stat penalties and all five <see cref="PlayerReflexes"/> speeds (Section 2G).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Section 2G):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 2G.1    | 1,500 combinations of skill, stat, level,  | Matches Standard Daggerfall advancement math     |
    /// |         | skill multiplier, and career multiplier    | across all 1,500 parameter combinations          |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 2G.2    | Same 1,500 combinations with Penwick       | Matches Penwick Governing Attributes scaling     |
    /// |         | Governing Attributes compatibility enabled | across all 1,500 parameter combinations          |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 2G.3    | Skill level 49 vs 50 with governing stat 50| Level 50 triggers Penwick's 2.0x exceeding-stat  |
    /// |         | under Penwick Governing Attributes         | penalty (> 1.8x tallies needed vs level 49)      |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 2G.4    | Skill with GoverningStat.None under Penwick| Skips stat scaling and matches unmodified vanilla |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 2G.5    | All 5 PlayerReflexes (VeryHigh to VeryLow) | Stays at level 40 with minRaw-1 uses; advances   |
    /// |         | tested at exact minimum raw use thresholds | to 41 and resets uses to 0 at exact minRaw uses  |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite02_FormulaMatrixAndReflexesTests
    {
        internal const string TestMatrixSkill = CustomSkillTestConstants.TEST_MATRIX_SKILL;

        private static readonly short[] SampleSkillLevels = CustomSkillTestConstants.SampleSkillLevels;
        private static readonly int[] SampleStatValues = CustomSkillTestConstants.SampleStatValues;
        private static readonly int[] SamplePlayerLevels = CustomSkillTestConstants.SamplePlayerLevels;
        private static readonly float[] SampleSkillMults = CustomSkillTestConstants.SampleSkillMults;
        private static readonly float[] SampleCareerMults = CustomSkillTestConstants.SampleCareerMults;

        /// <summary>
        /// Runs section 2G on an isolated <see cref="PlayerEntity"/> and restores Penwick override flags afterward.
        /// </summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite02][2G] Starting exhaustive Penwick/Standard 5-point Stat/Skill/Level/Multiplier & Reflexes matrix...");
            bool? prevForcePenwick = CustomSkillPenwickCompat.ForceGoverningAttributesForTest;

            try
            {
                var isoPlayer = new PlayerEntity(null);
                isoPlayer.Level = 1;
                isoPlayer.Reflexes = PlayerReflexes.Average;
                isoPlayer.Stats.SetDefaults();
                isoPlayer.Career = new DFCareer { AdvancementMultiplier = 1.0f };

                var matrixDef = new CustomSkillDefinition
                {
                    SkillId = TestMatrixSkill,
                    DisplayName = "CSF SelfTest MatrixSkill",
                    GoverningStat = DFCareer.Stats.Agility,
                    AdvancementMultiplier = 1.0f,
                    StartingValuePrimary = 1
                };
                CustomSkillRegistry.Register(matrixDef);
                CustomSkillRegistry.SetSkillTier(matrixDef.SkillId, CustomSkillTier.Primary);
                CustomSkillState matrixState = CustomSkillRegistry.ActiveStates[matrixDef.SkillId];

                // 2G.1 & 2G.2: 3,000-case Standard & Penwick Governing Attributes formula matrices (table-driven)
                FormulaMatrixModeCase[] matrixModes = BuildFormulaMatrixModes();
                for (int m = 0; m != matrixModes.Length; m++)
                    RunFormulaMatrixSweep(matrixModes[m], isoPlayer, matrixDef, matrixState, ref passed, ref total, failures);

                // 2G.3 - 2G.5: Delegated to Suite02_ReflexesBoundaryTests
                Suite02_ReflexesBoundaryTests.Run(isoPlayer, matrixDef, matrixState, ref passed, ref total, failures);
            }
            finally
            {
                CustomSkillRegistry.Unregister(TestMatrixSkill);
                CustomSkillPenwickCompat.ForceGoverningAttributesForTest = prevForcePenwick;
            }
        }

        private static FormulaMatrixModeCase[] BuildFormulaMatrixModes()
        {
            return new[]
            {
                new FormulaMatrixModeCase
                {
                    TestId = "2G.1",
                    Label = "Standard formula matrix (1,500 cases)",
                    ForcePenwick = false,
                    ExpectedCalculator = ComputeExpectedStandardTallies
                },
                new FormulaMatrixModeCase
                {
                    TestId = "2G.2",
                    Label = "Penwick GoverningAttributes matrix (1,500 cases)",
                    ForcePenwick = true,
                    ExpectedCalculator = ComputeExpectedPenwickTallies
                }
            };
        }

        private static int ComputeExpectedStandardTallies(FormulaMatrixPoint pt)
        {
            int wholeMult = Mathf.RoundToInt(pt.EffSkillMult);
            return Mathf.Approximately(pt.EffSkillMult, wholeMult)
                ? Mathf.Max(1, FormulaHelper.CalculateSkillUsesForAdvancement(pt.SkillLevel, wholeMult, pt.CareerMult, pt.PlayerLevel))
                : Mathf.Max(1, (int)Math.Floor((pt.SkillLevel * pt.EffSkillMult * pt.CareerMult * Math.Pow(1.04, pt.PlayerLevel) * 2.0 / 5.0) + 1.0));
        }

        private static int ComputeExpectedPenwickTallies(FormulaMatrixPoint pt)
        {
            double govMult = 1.0 / Math.Sqrt((pt.StatValue - 9.0f) / 50.0f);
            double exceedMult = pt.SkillLevel >= pt.StatValue ? 2.0 : 1.0;
            double basic = (pt.SkillLevel * pt.EffSkillMult * pt.CareerMult * Math.Pow(1.04, pt.PlayerLevel) * 2.0 / 5.0) + 1.0;
            return Mathf.Max(1, (int)Math.Floor(basic * govMult * exceedMult));
        }

        /// <summary>
        /// Evaluates all 1,500 combinations of skill level, stat value, player level,
        /// skill multiplier, and career multiplier for <paramref name="mode"/>.
        /// </summary>
        private static void RunFormulaMatrixSweep(
            FormulaMatrixModeCase mode,
            PlayerEntity isoPlayer,
            CustomSkillDefinition matrixDef,
            CustomSkillState matrixState,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            CustomSkillPenwickCompat.ForceGoverningAttributesForTest = mode.ForcePenwick;
            int mismatches = 0;
            string firstErr = null;

            for (int si = 0; si != SampleSkillLevels.Length; si++)
            {
                matrixState.Level = SampleSkillLevels[si];
                for (int st = 0; st != SampleStatValues.Length; st++)
                {
                    isoPlayer.Stats.SetPermanentStatValue(DFCareer.Stats.Agility, SampleStatValues[st]);
                    for (int pl = 0; pl != SamplePlayerLevels.Length; pl++)
                    {
                        isoPlayer.Level = SamplePlayerLevels[pl];
                        var basePt = new FormulaMatrixPoint { SkillLevel = SampleSkillLevels[si], StatValue = SampleStatValues[st], PlayerLevel = SamplePlayerLevels[pl] };
                        EvaluateMultiplierCombos(mode, isoPlayer, matrixDef, matrixState, basePt, ref mismatches, ref firstErr);
                    }
                }
            }

            if (mismatches != 0)
                Debug.LogWarning($"[{mode.TestId}-Diag] {mode.Label} mismatches={mismatches}, first='{firstErr}'");
            CustomSkillTestHarness.Assert(mismatches == 0,
                $"{mode.TestId}: {mode.Label} had {mismatches} mismatch(es): {firstErr}",
                ref passed, ref total, failures);
        }

        private static void EvaluateMultiplierCombos(
            FormulaMatrixModeCase mode,
            PlayerEntity isoPlayer,
            CustomSkillDefinition matrixDef,
            CustomSkillState matrixState,
            FormulaMatrixPoint basePt,
            ref int mismatches,
            ref string firstErr)
        {
            for (int sm = 0; sm != SampleSkillMults.Length; sm++)
            {
                matrixDef.AdvancementMultiplier = SampleSkillMults[sm];
                float effSkillMult = SampleSkillMults[sm] > 0f ? SampleSkillMults[sm] : 1.0f;
                for (int cm = 0; cm != SampleCareerMults.Length; cm++)
                {
                    isoPlayer.Career.AdvancementMultiplier = SampleCareerMults[cm];
                    var pt = new FormulaMatrixPoint { SkillLevel = basePt.SkillLevel, StatValue = basePt.StatValue, PlayerLevel = basePt.PlayerLevel, EffSkillMult = effSkillMult, CareerMult = SampleCareerMults[cm] };
                    int expected = mode.ExpectedCalculator(pt);
                    int actual = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(matrixDef, matrixState, isoPlayer);
                    if (actual != expected)
                    {
                        mismatches++;
                        firstErr = firstErr ?? $"skill={pt.SkillLevel}, stat={pt.StatValue}, pLvl={pt.PlayerLevel}, sMult={SampleSkillMults[sm]}, cMult={SampleCareerMults[cm]} -> expected={expected}, actual={actual}";
                    }
                }
            }
        }
    }
}