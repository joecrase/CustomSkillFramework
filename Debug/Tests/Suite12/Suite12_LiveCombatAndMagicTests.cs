using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    internal static class Suite12_LiveCombatAndMagicTests
    {
        internal static SuiteOutcome Run()
        {
            int passed = 0, total = 0;
            var failures = new List<string>();
            CustomSkillFrameworkMod.LogTrace("[Suite12] Starting Exhaustive Live Combat & Magic Verification Suite...");

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null || player.EntityBehaviour == null)
            {
                failures.Add("12.0: PlayerEntity or PlayerEntityBehaviour is null; cannot run live combat tests.");
                return new SuiteOutcome { Name = "12. Live Combat & Magic Verification", Passed = 0, Total = 1, Failures = failures };
            }

            Suite12_CombatTestFixtures.PlayerSnapshot snapshot = Suite12_CombatTestFixtures.CapturePlayerSnapshot(player);
            Suite12_CombatTestFixtures.CleanupSuite12Materials();

            try
            {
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
