using System;
using System.Collections.Generic;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Orchestrates Suite 12, which executes end-to-end live combat, magic, poison,
    /// anti-bleed isolation, and dynamic material probe tests against active Daggerfall Unity
    /// entities while safeguarding and restoring player state.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Section | What Is Tested                                        | Where to Find It
    /// --------+-------------------------------------------------------+--------------------------------------------
    /// 12.0    | Fixtures, player snapshot/restore &amp; test helpers   | Suite12_CombatTestFixtures.cs / Assertions
    /// 12A     | Player vs. enemy melee/ranged damage &amp; target bonuses | Suite12_PlayerVsEnemyLiveTests.cs
    /// 12B     | Enemy vs. player physical damage &amp; armor mitigation   | Suite12_EnemyVsPlayerLiveTests.cs
    /// 12C     | Enemy vs. enemy damage &amp; loot/equipment spawning      | Suite12_EnemyVsEnemyAndSpawnLiveTests.cs
    /// 12D     | Poisons, diseases &amp; custom material on-hit effects    | Suite12_PoisonAndEffectLiveTests.cs
    /// 12E     | Destruction magic damage, elements &amp; resistances      | Suite12_MagicDestructionTests.cs
    /// 12F     | Restoration magic healing, cure &amp; fortify interactions| Suite12_MagicRestorationTests.cs
    /// 12G     | Illusion, Alteration, Thaumaturgy &amp; Mysticism effects | Suite12_MagicSchoolsUtilityTests.cs
    /// 12H     | Hit-chance formulas &amp; remaining material schema fields| Suite12_HitChanceAndRemainingFieldsTests.cs
    /// 12I     | Vanilla isolation &amp; cross-entity anti-bleed checks    | Suite12_IsolationAndAntiBleedTests.cs
    /// 12J     | Boundary values, zero/negative &amp; modifier stacking    | Suite12_EdgeCasesAndStackingTests.cs
    /// 12K     | Exhaustive magic school/element x material matrix     | Suite12_MagicMaterialExhaustiveMatrixTests.cs
    /// 12L     | Exhaustive edge-case &amp; state-transition matrix        | Suite12_ExhaustiveEdgeMatrixTests.cs
    /// 12M     | Live probe of third-party registered custom materials | Suite12_DynamicMaterialProbeTests.cs
    /// </code>
    /// </remarks>
    internal static class Suite12_LiveCombatAndMagicTests
    {
        /// <summary>
        /// Runs all 13 live combat and magic test sections in sequence, capturing a full
        /// <see cref="Suite12_CombatTestFixtures.PlayerSnapshot"/> beforehand and guaranteeing
        /// cleanup of temporary materials and restoration of player state in <c>finally</c>.
        /// </summary>
        /// <returns>
        /// A <see cref="SuiteOutcome"/> summarizing total checks executed, passed count,
        /// and any section-tagged failure messages.
        /// </returns>
        internal static SuiteOutcome Run()
        {
            int passed = 0, total = 0;
            var failures = new List<string>();
            CustomSkillFrameworkMod.LogTrace("[Suite12] Starting Exhaustive Live Combat & Magic Verification Suite...");

            // Live combat and active magic effect hooks require a spawned PlayerEntity and EntityBehaviour.
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null || player.EntityBehaviour == null)
            {
                const string missingPlayerMsg = "12.0: PlayerEntity or PlayerEntityBehaviour is null; cannot run live combat tests.";
                Debug.LogWarning($"[12.0-Diag] {missingPlayerMsg}");
                failures.Add(missingPlayerMsg);
                return new SuiteOutcome { Name = "12. Live Combat & Magic Verification", Passed = 0, Total = 1, Failures = failures };
            }

            // Capture live player HP, stats, equipment, and active effects before mutating combat state.
            Suite12_CombatTestFixtures.PlayerSnapshot snapshot = Suite12_CombatTestFixtures.CapturePlayerSnapshot(player);
            Suite12_CombatTestFixtures.CleanupSuite12Materials();

            try
            {
                // Run each live combat/magic section with per-section material cleanup so tests stay isolated.
                CustomSkillTestHarness.RunSection("Suite12.PlayerVsEnemy", () =>
                {
                    try { Suite12_PlayerVsEnemyLiveTests.Run(player, ref passed, ref total, failures); }
                    finally { Suite12_CombatTestFixtures.CleanupSuite12Materials(); }
                }, ref total, failures);

                CustomSkillTestHarness.RunSection("Suite12.EnemyVsPlayer", () =>
                {
                    try { Suite12_EnemyVsPlayerLiveTests.Run(player, ref passed, ref total, failures); }
                    finally { Suite12_CombatTestFixtures.CleanupSuite12Materials(); }
                }, ref total, failures);

                CustomSkillTestHarness.RunSection("Suite12.EnemyVsEnemyAndSpawn", () =>
                {
                    try { Suite12_EnemyVsEnemyAndSpawnLiveTests.Run(player, ref passed, ref total, failures); }
                    finally { Suite12_CombatTestFixtures.CleanupSuite12Materials(); }
                }, ref total, failures);

                CustomSkillTestHarness.RunSection("Suite12.PoisonsAndOnHitEffects", () =>
                {
                    try { Suite12_PoisonAndEffectLiveTests.Run(player, ref passed, ref total, failures); }
                    finally { Suite12_CombatTestFixtures.CleanupSuite12Materials(); }
                }, ref total, failures);

                CustomSkillTestHarness.RunSection("Suite12.MagicDestruction", () =>
                {
                    try { Suite12_MagicDestructionTests.Run(player, ref passed, ref total, failures); }
                    finally { Suite12_CombatTestFixtures.CleanupSuite12Materials(); }
                }, ref total, failures);

                CustomSkillTestHarness.RunSection("Suite12.MagicRestoration", () =>
                {
                    try { Suite12_MagicRestorationTests.Run(player, ref passed, ref total, failures); }
                    finally { Suite12_CombatTestFixtures.CleanupSuite12Materials(); }
                }, ref total, failures);

                CustomSkillTestHarness.RunSection("Suite12.MagicSchoolsUtility", () =>
                {
                    try { Suite12_MagicSchoolsUtilityTests.Run(player, ref passed, ref total, failures); }
                    finally { Suite12_CombatTestFixtures.CleanupSuite12Materials(); }
                }, ref total, failures);

                CustomSkillTestHarness.RunSection("Suite12.HitChanceAndRemainingFields", () =>
                {
                    try { Suite12_HitChanceAndRemainingFieldsTests.Run(player, ref passed, ref total, failures); }
                    finally { Suite12_CombatTestFixtures.CleanupSuite12Materials(); }
                }, ref total, failures);

                CustomSkillTestHarness.RunSection("Suite12.IsolationAndAntiBleed", () =>
                {
                    try { Suite12_IsolationAndAntiBleedTests.Run(player, ref passed, ref total, failures); }
                    finally { Suite12_CombatTestFixtures.CleanupSuite12Materials(); }
                }, ref total, failures);

                CustomSkillTestHarness.RunSection("Suite12.EdgeCasesAndStacking", () =>
                {
                    try { Suite12_EdgeCasesAndStackingTests.Run(player, ref passed, ref total, failures); }
                    finally { Suite12_CombatTestFixtures.CleanupSuite12Materials(); }
                }, ref total, failures);

                CustomSkillTestHarness.RunSection("Suite12.MagicMaterialExhaustiveMatrix", () =>
                {
                    try { Suite12_MagicMaterialExhaustiveMatrixTests.Run(player, ref passed, ref total, failures); }
                    finally { Suite12_CombatTestFixtures.CleanupSuite12Materials(); }
                }, ref total, failures);

                CustomSkillTestHarness.RunSection("Suite12.ExhaustiveEdgeMatrix", () =>
                {
                    try { Suite12_ExhaustiveEdgeMatrixTests.Run(player, ref passed, ref total, failures); }
                    finally { Suite12_CombatTestFixtures.CleanupSuite12Materials(); }
                }, ref total, failures);

                CustomSkillTestHarness.RunSection("Suite12.DynamicRegisteredMaterials", () =>
                {
                    try { Suite12_DynamicMaterialProbeTests.Run(player, ref passed, ref total, failures); }
                    finally { Suite12_CombatTestFixtures.CleanupSuite12Materials(); }
                }, ref total, failures);
                CustomSkillFrameworkMod.LogTrace($"[Suite12] Completed ({passed}/{total} checks passed).");
            }
            catch (Exception ex)
            {
                CustomSkillTestHarness.RecordException("Suite12", ex, ref total, failures);
            }
            finally
            {
                Suite12_CombatTestFixtures.CleanupSuite12Materials();
                Suite12_CombatTestFixtures.RestorePlayerSnapshot(player, snapshot);
            }

            return new SuiteOutcome
            {
                Name = "12. Live Combat & Magic Verification",
                Passed = passed,
                Total = total,
                Failures = failures
            };
        }
    }
}
