using System;
using System.Collections.Generic;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Orchestrates Suite 12, which executes live Player-vs-Enemy, Enemy-vs-Player,
    /// Enemy-vs-Enemy, spawning, hit-chance, anti-bleed isolation, stacking, creature matrix,
    /// and third-party material probe verification against active Daggerfall Unity entities.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Section | What Is Tested                                        | Where to Find It
    /// --------+-------------------------------------------------------+--------------------------------------------
    /// 12.0    | Player snapshot/restore &amp; shared combat fixtures      | LiveCombatTestFixtures.cs / ActionFixtures
    /// 12A     | Player vs. enemy melee/ranged damage &amp; target bonuses | Suite12_PlayerVsEnemyLiveTests.cs
    /// 12B     | Enemy vs. player damage, mitigation &amp; armor hit events| Suite12_EnemyVsPlayerLiveTests.cs
    /// 12C     | Enemy vs. enemy damage &amp; NPC-on-NPC anti-leak checks  | Suite12_EnemyVsEnemyLiveTests.cs
    /// 12D     | Natural DFU enemy spawn OnLootSpawned gear conversion| Suite12_EnemySpawnAndLootLiveTests.cs
    /// 12E     | Hit-chance modifiers, CanHitTiers &amp; IgnoreMaterialCheck| Suite12_HitChanceAndTierBypassTests.cs
    /// 12F     | Item stat/economy multipliers, tags &amp; enemy BowDamage | Suite12_ItemStatsSpawnAndBowTests.cs
    /// 12G     | Elemental, target, weapon-type &amp; gating anti-bleed    | Suite12_ElementalAndTargetAntiBleedTests.cs
    /// 12H     | Exhaustive 6-group live enemy arena isolation matrix  | Suite12_AllEnemyGroupsMatrixTests.cs
    /// 12I     | Negative modifiers, poison bypass, clamping &amp; save/load| Suite12_NegativeModifiersAndClampingTests.cs
    /// 12J     | 6-piece + shield stacking, dual-wield &amp; weapon prec.  | Suite12_ArmorStackingAndPrecedenceTests.cs
    /// 12K     | "All" wildcard, 4-material 7-slot &amp; poison dur. stack | Suite12_WildcardAndMultiMaterialStackingTests.cs
    /// 12L     | 42 named creatures, shop/loot stocking &amp; group overlap| Suite12_NamedCreatureAndStockingMatrixTests.cs
    /// 12M     | Live probe of third-party registered custom materials | Suite12_DynamicMaterialProbeTests.cs
    /// 12N     | Mortal / Vampire / Lycanthrope target-group matrix  | Suite12_PlayerTransformationTargetTests.cs
    /// 12O     | Exhaustive 4-shield body-part, AC, evasion &amp; wear matrix| Suite12_ShieldCombatMatrixTests.cs
    /// 12P     | Live armor durability wear/breakage &amp; DamageTags combat| Suite12_ArmorDurabilityAndDamageTagsLiveTests.cs
    /// </code>
    /// </remarks>
    internal static class Suite12_LivePhysicalCombatTests
    {
        internal static SuiteOutcome Run()
        {
            int passed = 0, total = 0;
            var failures = new List<string>();
            CustomSkillFrameworkMod.LogTrace("[Suite12] Starting Live Physical Combat, Gear & Spawning Verification Suite...");

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null || player.EntityBehaviour == null)
            {
                const string missingPlayerMsg = "12.0: PlayerEntity or PlayerEntityBehaviour is null; cannot run live physical combat tests.";
                Debug.LogWarning($"[12.0-Diag] {missingPlayerMsg}");
                failures.Add(missingPlayerMsg);
                return new SuiteOutcome { Name = "12. Live Physical Combat & Gear", Passed = 0, Total = 1, Failures = failures };
            }

            LiveCombatTestFixtures.PlayerSnapshot snapshot = LiveCombatTestFixtures.CapturePlayerSnapshot(player);
            if (CustomMaterialRegistry.DefinitionsById.ContainsKey(Suite12_MaterialCatalog.MAT_PVE_WEP))
                LiveCombatTestFixtures.CleanupTestMaterialsByPrefix(CustomSkillTestConstants.SUITE12_MATERIAL_PREFIX);

            CustomTomeOfBattleCompat.BeginTestSuiteIsolation();
            try
            {
                RunSectionIsolated("Suite12.PlayerVsEnemy", () => Suite12_PlayerVsEnemyLiveTests.Run(player, ref passed, ref total, failures), ref total, failures);
                RunSectionIsolated("Suite12.EnemyVsPlayer", () => Suite12_EnemyVsPlayerLiveTests.Run(player, ref passed, ref total, failures), ref total, failures);
                RunSectionIsolated("Suite12.EnemyVsEnemy", () => Suite12_EnemyVsEnemyLiveTests.Run(player, ref passed, ref total, failures), ref total, failures);
                RunSectionIsolated("Suite12.EnemySpawnAndLoot", () => Suite12_EnemySpawnAndLootLiveTests.Run(player, ref passed, ref total, failures), ref total, failures);
                RunSectionIsolated("Suite12.HitChanceAndTierBypass", () => Suite12_HitChanceAndTierBypassTests.Run(player, ref passed, ref total, failures), ref total, failures);
                RunSectionIsolated("Suite12.ItemStatsSpawnAndBow", () => Suite12_ItemStatsSpawnAndBowTests.Run(player, ref passed, ref total, failures), ref total, failures);
                RunSectionIsolated("Suite12.ElementalAndTargetAntiBleed", () => Suite12_ElementalAndTargetAntiBleedTests.Run(player, ref passed, ref total, failures), ref total, failures);
                RunSectionIsolated("Suite12.AllEnemyGroupsMatrix", () => Suite12_AllEnemyGroupsMatrixTests.Run(player, ref passed, ref total, failures), ref total, failures);
                RunSectionIsolated("Suite12.NegativeModifiersAndClamping", () => Suite12_NegativeModifiersAndClampingTests.Run(player, ref passed, ref total, failures), ref total, failures);
                RunSectionIsolated("Suite12.ArmorStackingAndPrecedence", () => Suite12_ArmorStackingAndPrecedenceTests.Run(player, ref passed, ref total, failures), ref total, failures);
                RunSectionIsolated("Suite12.WildcardAndMultiMaterialStacking", () => Suite12_WildcardAndMultiMaterialStackingTests.Run(player, ref passed, ref total, failures), ref total, failures);
                RunSectionIsolated("Suite12.NamedCreatureAndStockingMatrix", () => Suite12_NamedCreatureAndStockingMatrixTests.Run(player, ref passed, ref total, failures), ref total, failures);
                RunSectionIsolated("Suite12.DynamicRegisteredMaterials", () => Suite12_DynamicMaterialProbeTests.Run(player, ref passed, ref total, failures), ref total, failures);
                RunSectionIsolated("Suite12.PlayerTransformations", () => Suite12_PlayerTransformationTargetTests.Run(player, ref passed, ref total, failures), ref total, failures);
                RunSectionIsolated("Suite12.ShieldCombatMatrix", () => Suite12_ShieldCombatMatrixTests.Run(player, ref passed, ref total, failures), ref total, failures);
                RunSectionIsolated("Suite12.ArmorDurabilityAndDamageTags", () => Suite12_ArmorDurabilityAndDamageTagsLiveTests.Run(player, ref passed, ref total, failures), ref total, failures);
                CustomSkillFrameworkMod.LogTrace($"[Suite12] Completed ({passed}/{total} checks passed).");
            }
            catch (Exception ex)
            {
                CustomSkillTestHarness.RecordException("Suite12", ex, ref total, failures);
            }
            finally
            {
                CustomTomeOfBattleCompat.EndTestSuiteIsolation();
                LiveCombatTestFixtures.CleanupTestMaterialsByPrefix(CustomSkillTestConstants.SUITE12_MATERIAL_PREFIX);
                LiveCombatTestFixtures.RestorePlayerSnapshot(player, snapshot);
            }

            return new SuiteOutcome { Name = "12. Live Physical Combat & Gear", Passed = passed, Total = total, Failures = failures };
        }

        private static void RunSectionIsolated(string sectionName, Action body, ref int total, List<string> failures)
        {
            CustomSkillTestHarness.RunSection(sectionName, () =>
            {
                try
                {
                    PlayerEntity p = GameManager.Instance?.PlayerEntity;
                    if (p != null)
                    {
                        p.MaxHealth = Mathf.Max(p.MaxHealth, 50000);
                        p.CurrentHealth = p.MaxHealth;
                    }
                    body();
                }
                finally { LiveCombatTestFixtures.CleanupTestMaterialsByPrefix(CustomSkillTestConstants.SUITE12_MATERIAL_PREFIX); }
            }, ref total, failures);
        }
    }
}
