using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests Penwick Governing Attributes boundary thresholds (2G.3–2G.4) and exact raw practice
    /// use advancement thresholds across all five <see cref="PlayerReflexes"/> speeds (2G.5).
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 2G.3    | Skill level 49 vs 50 with governing stat 50| Level 50 triggers Penwick's 2.0x exceeding-stat  |
    /// |         | under Penwick Governing Attributes         | penalty (&gt; 1.8x tallies needed vs level 49)      |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 2G.4    | Skill with GoverningStat.None under Penwick| Skips stat scaling and matches unmodified vanilla |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 2G.5    | All 5 PlayerReflexes (VeryHigh to VeryLow) | Stays at level 40 with minRaw-1 uses; advances   |
    /// |         | tested at exact minimum raw use thresholds | to 41 and resets uses to 0 at exact minRaw uses  |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite02_ReflexesBoundaryTests
    {
        /// <summary>
        /// Runs sections 2G.3 through 2G.5 on <paramref name="isoPlayer"/>.
        /// </summary>
        internal static void Run(
            PlayerEntity isoPlayer,
            CustomSkillDefinition matrixDef,
            CustomSkillState matrixState,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            VerifyPenwickBoundaries(isoPlayer, matrixDef, matrixState, ref passed, ref total, failures);
            VerifyAllReflexesThresholds(isoPlayer, matrixDef, matrixState, ref passed, ref total, failures);
        }

        private static void VerifyPenwickBoundaries(
            PlayerEntity isoPlayer,
            CustomSkillDefinition matrixDef,
            CustomSkillState matrixState,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            CustomSkillPenwickCompat.ForceGoverningAttributesForTest = true;
            isoPlayer.Level = 10;
            isoPlayer.Career.AdvancementMultiplier = 1.0f;
            matrixDef.AdvancementMultiplier = 1.0f;
            isoPlayer.Stats.SetPermanentStatValue(DFCareer.Stats.Agility, 50);

            // 2G.3: Penwick exact threshold boundary (skill 49 vs skill 50 against stat 50)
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
        }

        private static void VerifyAllReflexesThresholds(
            PlayerEntity isoPlayer,
            CustomSkillDefinition matrixDef,
            CustomSkillState matrixState,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            matrixDef.GoverningStat = DFCareer.Stats.Agility;
            isoPlayer.Stats.SetPermanentStatValue(DFCareer.Stats.Agility, 59);
            isoPlayer.Level = 15;
            matrixDef.AdvancementMultiplier = 2.0f;
            isoPlayer.Career.AdvancementMultiplier = 1.5f;

            PlayerReflexes[] allReflexes = Suite02_AdvancementTables.AllPlayerReflexes;
            for (int r = 0; r != allReflexes.Length; r++)
            {
                isoPlayer.Reflexes = allReflexes[r];
                matrixState.Level = 40;
                matrixState.Uses = 0;
                int needed = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(matrixDef, matrixState, isoPlayer);
                short minRaw = FindMinRawUsesForThreshold(isoPlayer, needed);

                matrixState.Uses = (short)(minRaw - 1);
                CustomSkillAdvancementSystem.EvaluateAllSkills(isoPlayer);
                bool stayedAt40 = matrixState.Level == 40 && matrixState.Uses == minRaw - 1;

                matrixState.Uses = minRaw;
                CustomSkillAdvancementSystem.EvaluateAllSkills(isoPlayer);
                bool advancedTo41 = matrixState.Level == 41 && matrixState.Uses == 0;

                if (!stayedAt40 || !advancedTo41)
                    Debug.LogWarning($"[2G.5-Diag] Reflexes.{allReflexes[r]} failed: needed={needed}, minRaw={minRaw}, stayedAt40={stayedAt40}, advancedTo41={advancedTo41}");
                CustomSkillTestHarness.Assert(stayedAt40 && advancedTo41,
                    $"2G.5: Reflexes.{allReflexes[r]} threshold check failed (needed={needed}, minRaw={minRaw}, stayedAt40={stayedAt40}, advancedTo41={advancedTo41})",
                    ref passed, ref total, failures);
            }
        }

        private static short FindMinRawUsesForThreshold(PlayerEntity isoPlayer, int needed)
        {
            short minRaw = 1;
            while (minRaw < short.MaxValue && SkillAdvancementFormulas.GetEffectiveSkillUses(minRaw, isoPlayer) < needed)
                minRaw++;
            return minRaw;
        }
    }
}
