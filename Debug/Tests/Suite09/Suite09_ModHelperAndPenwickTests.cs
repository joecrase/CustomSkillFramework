using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests <see cref="ModCompatHelper"/> mod lookup/settings wrappers and the Penwick Papers
    /// Governing Attributes compatibility bridge across Sections 9A and 9B.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Sections 9A-9B):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 9A.1    | Searching for unknown vs loaded mod title  | Returns null for missing; finds CSF by title     |
    /// | 9A.2    | Reading settings from a null Mod object    | TryGetSettings/Bool/Int/Float return false safely|
    /// | 9A.3    | Resolving blank, fake, and valid C# types  | Returns null for blank/fake; finds valid type    |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 9B.1    | Querying Penwick scaling when inactive     | Returns false with fallback tallies = 1          |
    /// | 9B.2    | Checking Penwick minimum floor (Lvl 1, 100)| Returns true with tallies clamped &gt;= 1           |
    /// | 9B.3    | Comparing tallies at Stat 100, 50, and 10  | Higher governing stat requires fewer tallies     |
    /// | 9B.4    | Crossing Skill &gt;= Stat boundary (49 vs 50)| Level 50 triggers Penwick's 2.0x penalty         |
    /// | 9B.5    | Testing max level (100) &amp; GoverningStat.None| Scales up cleanly and handles None stat safely   |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite09_ModHelperAndPenwickTests
    {
        /// <summary>
        /// Runs sections 9A and 9B sequentially, cleaning up temporary test skills afterward.
        /// </summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            RunSection9A(ref passed, ref total, failures);
            RunSection9B(ref passed, ref total, failures);
            Suite09_ThirdPartyCompatibilitiesTests.CleanupAllSuite09Artifacts();
        }

        /// <summary>
        /// Section 9A: Verifies <see cref="ModCompatHelper"/> mod discovery, null settings guards, and type resolution.
        /// </summary>
        private static void RunSection9A(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite09][9A] Testing ModCompatHelper lookups, settings wrappers & type resolution...");

            // 9A.1: FindEnabledMod: missing/null/empty vs exact & substring title match (table-driven)
            ModLookupTestCase[] modCases = Suite09_CompatTables.BuildModLookupCases();
            var failedModLookups = new List<string>();
            for (int i = 0; i != modCases.Length; i++)
            {
                ModLookupTestCase mc = modCases[i];
                bool found = ModCompatHelper.FindEnabledMod(mc.Guid, mc.Names) != null;
                if (found != mc.ExpectFound)
                    failedModLookups.Add($"{mc.Label}({found}/{mc.ExpectFound})");
            }
            if (failedModLookups.Count != 0)
                Debug.LogWarning($"[9A.1-Diag] FindEnabledMod mismatches: [{string.Join(", ", failedModLookups)}]");
            CustomSkillTestHarness.Assert(failedModLookups.Count == 0,
                $"9A.1: FindEnabledMod failed: [{string.Join(", ", failedModLookups)}]", ref passed, ref total, failures);

            // 9A.2: Null ModSettings safe guards
            bool nullSettingsOk =
                !ModCompatHelper.TryGetSettings(null, out _) &&
                !ModCompatHelper.TryGetBool(null, "Sec", "Key", out _) &&
                !ModCompatHelper.TryGetInt(null, "Sec", "Key", out _) &&
                !ModCompatHelper.TryGetFloat(null, "Sec", "Key", out _);
            if (!nullSettingsOk)
                Debug.LogWarning("[9A.2-Diag] One or more ModCompatHelper null Mod guards returned true.");
            CustomSkillTestHarness.Assert(nullSettingsOk,
                "9A.2: ModCompatHelper null Mod guards must return false", ref passed, ref total, failures);

            // 9A.3: FindLoadedType valid vs null/whitespace/unknown (table-driven)
            TypeLookupTestCase[] typeCases = Suite09_CompatTables.TypeLookupCases;
            var failedTypeLookups = new List<string>();
            for (int i = 0; i != typeCases.Length; i++)
            {
                TypeLookupTestCase tc = typeCases[i];
                bool found = ModCompatHelper.FindLoadedType(tc.TypeName) != null;
                if (found != tc.ExpectFound)
                    failedTypeLookups.Add($"{tc.Label}({found}/{tc.ExpectFound})");
            }
            if (failedTypeLookups.Count != 0)
                Debug.LogWarning($"[9A.3-Diag] FindLoadedType mismatches: [{string.Join(", ", failedTypeLookups)}]");
            CustomSkillTestHarness.Assert(failedTypeLookups.Count == 0,
                $"9A.3: FindLoadedType failed: [{string.Join(", ", failedTypeLookups)}]", ref passed, ref total, failures);
        }
        /// <summary>
        /// Section 9B: Verifies Penwick Papers Governing Attributes inactive fallback or active
        /// min/mid/max governing stat scaling, 2.0x exceeding-stat penalty, and <c>GoverningStat.None</c> branch.
        /// </summary>
        private static void RunSection9B(ref int passed, ref int total, List<string> failures)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            CustomSkillPenwickCompat.ResetCache();
            CustomSkillPenwickCompat.DetectPenwickPapers();

            var def = new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillA,
                DisplayName = "CSF SelfTest Penwick",
                GoverningStat = DFCareer.Stats.Intelligence,
                AdvancementMultiplier = 1.0f,
                StartingValueMisc = 15
            };
            CustomSkillRegistry.Register(def);
            CustomSkillState state = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA];

            // 9B.1: Inactive Penwick Papers clean fallback
            Mod penwickMod = ModCompatHelper.FindEnabledMod(null, "The-Penwick-Papers", "Penwick");
            if (penwickMod == null || !CustomSkillPenwickCompat.IsGoverningAttributesActive || player == null)
            {
                CustomSkillFrameworkMod.LogTrace("[Suite09][9B] Penwick Papers GoverningAttributes inactive; verifying clean false fallback.");
                bool inactiveResult = CustomSkillPenwickCompat.TryCalculateTalliesNeeded(def, state, player, out int fallbackTallies);
                if (inactiveResult || fallbackTallies != 1)
                    Debug.LogWarning($"[9B.1-Diag] Inactive Penwick fallback mismatch: ok={inactiveResult}, tallies={fallbackTallies}.");
                CustomSkillTestHarness.Assert(!inactiveResult && fallbackTallies == 1,
                    $"9B.1: Penwick TryCalculateTalliesNeeded should return false (tallies=1) when inactive (got ok={inactiveResult}, tallies={fallbackTallies})",
                    ref passed, ref total, failures);
                return;
            }

            CustomSkillFrameworkMod.LogTrace($"[Suite09][9B] Penwick Papers GoverningAttributes active (SkillPerLevel={CustomSkillPenwickCompat.SkillPerLevel}); testing min/mid/max stat & level math...");
            if (CustomSkillPenwickCompat.SkillPerLevel <= 0)
                Debug.LogWarning($"[9B.1-Diag] Active Penwick Papers reported SkillPerLevel={CustomSkillPenwickCompat.SkillPerLevel}.");
            CustomSkillTestHarness.Assert(CustomSkillPenwickCompat.SkillPerLevel > 0,
                $"9B.1: Penwick Papers active but SkillPerLevel={CustomSkillPenwickCompat.SkillPerLevel}", ref passed, ref total, failures);

            int origInt = player.Stats.GetPermanentStatValue(DFCareer.Stats.Intelligence);
            try
            {
                VerifyActivePenwickMathAndBoundaries(player, def, state, ref passed, ref total, failures);
            }
            finally
            {
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Intelligence, origInt);
            }
        }

        /// <summary>
        /// Sections 9B.2–9B.5 helper: Verifies Penwick floor clamping, 100/50/10 stat scaling,
        /// 2.0x exceeding-stat penalty boundary, and <see cref="DFCareer.Stats.None"/> fallback.
        /// </summary>
        private static void VerifyActivePenwickMathAndBoundaries(
            PlayerEntity player,
            CustomSkillDefinition def,
            CustomSkillState state,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            // 9B.2: Minimum floor boundary: Level=1, GoverningStat=100 (clamped >= 1)
            player.Stats.SetPermanentStatValue(DFCareer.Stats.Intelligence, 100);
            state.Level = 1;
            bool minOk = CustomSkillPenwickCompat.TryCalculateTalliesNeeded(def, state, player, out int minTallies);
            if (!minOk || minTallies < 1)
                Debug.LogWarning($"[9B.2-Diag] Penwick min boundary failed: ok={minOk}, tallies={minTallies}.");
            CustomSkillTestHarness.Assert(minOk && minTallies >= 1,
                $"9B.2: Penwick min boundary (Level=1, Stat=100) expected >=1, got {minTallies}", ref passed, ref total, failures);

            // 9B.3: Mid-range comparison across Suite09_CompatTables.PenwickStatSamples (100, 50, 10)
            state.Level = 30;
            PenwickStatSampleCase[] statSamples = Suite09_CompatTables.PenwickStatSamples;
            int[] talliesByStat = new int[statSamples.Length];
            for (int i = 0; i != statSamples.Length; i++)
            {
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Intelligence, statSamples[i].StatValue);
                CustomSkillPenwickCompat.TryCalculateTalliesNeeded(def, state, player, out talliesByStat[i]);
            }
            bool statOrderOk = talliesByStat[0] < talliesByStat[1] && talliesByStat[1] < talliesByStat[2];
            if (!statOrderOk)
                Debug.LogWarning($"[9B.3-Diag] Penwick stat scaling mismatch: 100->{talliesByStat[0]}, 50->{talliesByStat[1]}, 10->{talliesByStat[2]}.");
            CustomSkillTestHarness.Assert(statOrderOk,
                $"9B.3: Penwick governing stat scaling failed at Level=30: Stat100({talliesByStat[0]}) < Stat50({talliesByStat[1]}) < Stat10({talliesByStat[2]})",
                ref passed, ref total, failures);

            // 9B.4: Exceeding-governing-attribute 2x penalty boundary: Level=49 (< Stat=50) vs Level=50 (>= Stat=50)
            player.Stats.SetPermanentStatValue(DFCareer.Stats.Intelligence, 50);
            state.Level = 49;
            CustomSkillPenwickCompat.TryCalculateTalliesNeeded(def, state, player, out int belowStatTallies);
            state.Level = 50;
            CustomSkillPenwickCompat.TryCalculateTalliesNeeded(def, state, player, out int atOrAboveStatTallies);
            if (atOrAboveStatTallies < Mathf.FloorToInt(belowStatTallies * 1.9f))
                Debug.LogWarning($"[9B.4-Diag] Penwick 2x penalty failed: Lvl49={belowStatTallies}, Lvl50={atOrAboveStatTallies}.");
            CustomSkillTestHarness.Assert(atOrAboveStatTallies >= Mathf.FloorToInt(belowStatTallies * 1.9f),
                $"9B.4: Penwick 2x penalty at Level >= GoverningStat failed (Level49={belowStatTallies}, Level50={atOrAboveStatTallies})",
                ref passed, ref total, failures);

            // 9B.5: Max level (Level=100, Stat=10) & GoverningStat == None branch
            player.Stats.SetPermanentStatValue(DFCareer.Stats.Intelligence, 10);
            state.Level = 100;
            bool maxOk = CustomSkillPenwickCompat.TryCalculateTalliesNeeded(def, state, player, out int maxTallies);
            def.GoverningStat = DFCareer.Stats.None;
            bool noneStatOk = CustomSkillPenwickCompat.TryCalculateTalliesNeeded(def, state, player, out int noneStatTallies);
            if (!maxOk || maxTallies <= atOrAboveStatTallies || !noneStatOk || noneStatTallies < 1)
                Debug.LogWarning($"[9B.5-Diag] Penwick max/None boundary failed: max={maxTallies}/{atOrAboveStatTallies}, none={noneStatTallies}.");
            CustomSkillTestHarness.Assert(maxOk && maxTallies > atOrAboveStatTallies && noneStatOk && noneStatTallies >= 1,
                $"9B.5: Penwick max boundary (Level=100) or GoverningStat=None failed (max={maxTallies}, none={noneStatTallies})",
                ref passed, ref total, failures);
        }
    }
}
