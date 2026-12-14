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

                // 2G.1: 1,500-case Standard formula matrix
                RunStandardFormulaMatrix(isoPlayer, matrixDef, matrixState, ref passed, ref total, failures);

                // 2G.2: 1,500-case Penwick Governing Attributes formula matrix
                RunPenwickFormulaMatrix(isoPlayer, matrixDef, matrixState, ref passed, ref total, failures);

                // 2G.3 - 2G.5: Penwick threshold boundaries & all 5 PlayerReflexes progression thresholds
                RunBoundaryAndReflexesChecks(isoPlayer, matrixDef, matrixState, ref passed, ref total, failures);
            }
            finally
            {
                CustomSkillRegistry.Unregister(TestMatrixSkill);
                CustomSkillPenwickCompat.ForceGoverningAttributesForTest = prevForcePenwick;
            }
        }
        /// <summary>
        /// Section 2G.1: Verifies all 1,500 combinations of skill level, stat value, player level,
        /// skill multiplier, and career multiplier against Standard Daggerfall advancement math.
        /// </summary>
        private static void RunStandardFormulaMatrix(
            PlayerEntity isoPlayer,
            CustomSkillDefinition matrixDef,
            CustomSkillState matrixState,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            CustomSkillPenwickCompat.ForceGoverningAttributesForTest = false;
            int stdMismatches = 0;
            string firstStdErr = null;

            for (int si = 0; si < SampleSkillLevels.Length; si++)
            {
                matrixState.Level = SampleSkillLevels[si];
                for (int st = 0; st < SampleStatValues.Length; st++)
                {
                    isoPlayer.Stats.SetPermanentStatValue(DFCareer.Stats.Agility, SampleStatValues[st]);
                    for (int pl = 0; pl < SamplePlayerLevels.Length; pl++)
                    {
                        isoPlayer.Level = SamplePlayerLevels[pl];
                        for (int sm = 0; sm < SampleSkillMults.Length; sm++)
                        {
                            matrixDef.AdvancementMultiplier = SampleSkillMults[sm];
                            float effSkillMult = SampleSkillMults[sm] > 0f ? SampleSkillMults[sm] : 1.0f;
                            for (int cm = 0; cm < SampleCareerMults.Length; cm++)
                            {
                                isoPlayer.Career.AdvancementMultiplier = SampleCareerMults[cm];
                                int wholeMult = Mathf.RoundToInt(effSkillMult);
                                int expected = Mathf.Approximately(effSkillMult, wholeMult)
                                    ? Mathf.Max(1, FormulaHelper.CalculateSkillUsesForAdvancement(SampleSkillLevels[si], wholeMult, SampleCareerMults[cm], SamplePlayerLevels[pl]))
                                    : Mathf.Max(1, (int)Math.Floor((SampleSkillLevels[si] * effSkillMult * SampleCareerMults[cm] * Math.Pow(1.04, SamplePlayerLevels[pl]) * 2.0 / 5.0) + 1.0));

                                int actual = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(matrixDef, matrixState, isoPlayer);
                                if (actual != expected)
                                {
                                    stdMismatches++;
                                    if (firstStdErr == null)
                                        firstStdErr = $"skill={SampleSkillLevels[si]}, stat={SampleStatValues[st]}, pLvl={SamplePlayerLevels[pl]}, sMult={SampleSkillMults[sm]}, cMult={SampleCareerMults[cm]} -> expected={expected}, actual={actual}";
                                }
                            }
                        }
                    }
                }
            }

            if (stdMismatches != 0)
                Debug.LogWarning($"[2G.1-Diag] Standard matrix mismatches={stdMismatches}, first='{firstStdErr}'");
            CustomSkillTestHarness.Assert(stdMismatches == 0,
                $"2G.1: Standard formula matrix (1,500 cases) had {stdMismatches} mismatch(es): {firstStdErr}",
                ref passed, ref total, failures);
        }

        /// <summary>
        /// Section 2G.2: Verifies all 1,500 combinations with Penwick Governing Attributes scaling enabled.
        /// </summary>
        private static void RunPenwickFormulaMatrix(
            PlayerEntity isoPlayer,
            CustomSkillDefinition matrixDef,
            CustomSkillState matrixState,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            CustomSkillPenwickCompat.ForceGoverningAttributesForTest = true;
            int penwickMismatches = 0;
            string firstPenwickErr = null;

            for (int si = 0; si < SampleSkillLevels.Length; si++)
            {
                matrixState.Level = SampleSkillLevels[si];
                for (int st = 0; st < SampleStatValues.Length; st++)
                {
                    isoPlayer.Stats.SetPermanentStatValue(DFCareer.Stats.Agility, SampleStatValues[st]);
                    double govMult = 1.0 / Math.Sqrt((SampleStatValues[st] - 9.0f) / 50.0f);
                    double exceedMult = SampleSkillLevels[si] >= SampleStatValues[st] ? 2.0 : 1.0;

                    for (int pl = 0; pl < SamplePlayerLevels.Length; pl++)
                    {
                        isoPlayer.Level = SamplePlayerLevels[pl];
                        double levelMod = Math.Pow(1.04, SamplePlayerLevels[pl]);
                        for (int sm = 0; sm < SampleSkillMults.Length; sm++)
                        {
                            matrixDef.AdvancementMultiplier = SampleSkillMults[sm];
                            float effSkillMult = SampleSkillMults[sm] > 0f ? SampleSkillMults[sm] : 1.0f;
                            for (int cm = 0; cm < SampleCareerMults.Length; cm++)
                            {
                                isoPlayer.Career.AdvancementMultiplier = SampleCareerMults[cm];
                                double basic = (SampleSkillLevels[si] * effSkillMult * SampleCareerMults[cm] * levelMod * 2.0 / 5.0) + 1.0;
                                int expected = Mathf.Max(1, (int)Math.Floor(basic * govMult * exceedMult));
                                int actual = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(matrixDef, matrixState, isoPlayer);
                                if (actual != expected)
                                {
                                    penwickMismatches++;
                                    if (firstPenwickErr == null)
                                        firstPenwickErr = $"skill={SampleSkillLevels[si]}, stat={SampleStatValues[st]}, pLvl={SamplePlayerLevels[pl]}, sMult={SampleSkillMults[sm]}, cMult={SampleCareerMults[cm]} -> expected={expected}, actual={actual}";
                                }
                            }
                        }
                    }
                }
            }

            if (penwickMismatches != 0)
                Debug.LogWarning($"[2G.2-Diag] Penwick matrix mismatches={penwickMismatches}, first='{firstPenwickErr}'");
            CustomSkillTestHarness.Assert(penwickMismatches == 0,
                $"2G.2: Penwick GoverningAttributes matrix (1,500 cases) had {penwickMismatches} mismatch(es): {firstPenwickErr}",
                ref passed, ref total, failures);
        }

        /// <summary>
        /// Sections 2G.3 through 2G.5: Verifies Penwick's 2.0x exceeding-stat threshold,
        /// <see cref="DFCareer.Stats.None"/> fallback under Penwick, and exact raw use advancement
        /// thresholds across all five <see cref="PlayerReflexes"/> tiers.
        /// </summary>
        private static void RunBoundaryAndReflexesChecks(
            PlayerEntity isoPlayer,
            CustomSkillDefinition matrixDef,
            CustomSkillState matrixState,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            // 2G.3: Penwick exact threshold boundary (skill 49 vs skill 50 against stat 50)
            isoPlayer.Level = 10;
            isoPlayer.Career.AdvancementMultiplier = 1.0f;
            matrixDef.AdvancementMultiplier = 1.0f;
            isoPlayer.Stats.SetPermanentStatValue(DFCareer.Stats.Agility, 50);

            matrixState.Level = 49;
            int belowStatNeeded = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(matrixDef, matrixState, isoPlayer);
            matrixState.Level = 50;
            int atOrAboveStatNeeded = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(matrixDef, matrixState, isoPlayer);
            if (atOrAboveStatNeeded <= belowStatNeeded * 1.8f)
                Debug.LogWarning($"[2G.3-Diag] Penwick 2.0x boundary failed: level 49={belowStatNeeded}, level 50={atOrAboveStatNeeded}.");
            CustomSkillTestHarness.Assert(atOrAboveStatNeeded > belowStatNeeded * 1.8f,
                $"2G.3: Penwick exceeding-stat 2.0x penalty failed at boundary (level 49 needed={belowStatNeeded}, level 50 needed={atOrAboveStatNeeded})",
                ref passed, ref total, failures);

            // 2G.4: GoverningStat.None under Penwick matches unmodified vanilla formula
            matrixDef.GoverningStat = DFCareer.Stats.None;
            int noneStatPenwick = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(matrixDef, matrixState, isoPlayer);
            int expectedUnmodifiedVanilla = Mathf.Max(1, (int)Math.Floor((50 * 1.0 * 1.0 * Math.Pow(1.04, 10) * 2.0 / 5.0) + 1.0));
            if (noneStatPenwick != expectedUnmodifiedVanilla)
                Debug.LogWarning($"[2G.4-Diag] GoverningStat.None under Penwick={noneStatPenwick}, expected vanilla={expectedUnmodifiedVanilla}.");
            CustomSkillTestHarness.Assert(noneStatPenwick == expectedUnmodifiedVanilla,
                $"2G.4: GoverningStat.None under Penwick ({noneStatPenwick}) must equal unmodified vanilla equation ({expectedUnmodifiedVanilla})",
                ref passed, ref total, failures);
            CustomSkillPenwickCompat.ForceGoverningAttributesForTest = false;

            // 2G.5: All 5 PlayerReflexes exact threshold progression in EvaluateAllSkills
            matrixDef.GoverningStat = DFCareer.Stats.Agility;
            isoPlayer.Stats.SetPermanentStatValue(DFCareer.Stats.Agility, 59);
            isoPlayer.Level = 15;
            matrixDef.AdvancementMultiplier = 2.0f;
            isoPlayer.Career.AdvancementMultiplier = 1.5f;

            PlayerReflexes[] allReflexes = new[]
            {
                PlayerReflexes.VeryHigh,
                PlayerReflexes.High,
                PlayerReflexes.Average,
                PlayerReflexes.Low,
                PlayerReflexes.VeryLow
            };
            for (int r = 0; r < allReflexes.Length; r++)
            {
                isoPlayer.Reflexes = allReflexes[r];
                matrixState.Level = 40;
                matrixState.Uses = 0;
                int needed = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(matrixDef, matrixState, isoPlayer);
                short minRawToAdvance = 1;
                while (minRawToAdvance < short.MaxValue &&
                SkillAdvancementFormulas.GetEffectiveSkillUses(minRawToAdvance, isoPlayer) < needed)
                {
                    minRawToAdvance++;
                }
                matrixState.Uses = (short)(minRawToAdvance - 1);
                CustomSkillAdvancementSystem.EvaluateAllSkills(isoPlayer);
                bool stayedAt40 = matrixState.Level == 40 && matrixState.Uses == minRawToAdvance - 1;
                matrixState.Uses = minRawToAdvance;
                CustomSkillAdvancementSystem.EvaluateAllSkills(isoPlayer);
                bool advancedTo41 = matrixState.Level == 41 && matrixState.Uses == 0;
                if (!stayedAt40 || !advancedTo41)
                    Debug.LogWarning($"[2G.5-Diag] Reflexes.{allReflexes[r]} failed: needed={needed}, minRaw={minRawToAdvance}, stayedAt40={stayedAt40}, advancedTo41={advancedTo41}");
                CustomSkillTestHarness.Assert(stayedAt40 && advancedTo41,
                $"2G.5: Reflexes.{allReflexes[r]} threshold check failed (needed={needed}, minRaw={minRawToAdvance}, stayedAt40={stayedAt40}, advancedTo41={advancedTo41})",
                ref passed, ref total, failures);
            }
        }
    }
}
