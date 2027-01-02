using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section <c>9L</c>: Regression tests for <see cref="NoticeBoardsCompat"/> (makotojo10's
    /// <b>Notice Boards</b>), verifying <c>EliteFoe</c> detection, <c>Mathf.CeilToInt</c> pre-armor
    /// scaling (<c>1.2x</c>–<c>2.5x</c>), double-application protection when <c>Notice Boards</c> is
    /// already chained in <c>FormulaHelper</c>, pre-armor execution before custom armor DR, and
    /// <see cref="CombatIncomingHudOverlay"/> snapshot delta &amp; <c>[Notice Boards]</c> provider attribution.
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | Test ID | Scenario / Input                                   | Expected Behavior                        |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9L.1    | NoticeBoardsCompat.IsActive, IsEliteBoss &amp;         | Honors self-test overrides, returns      |
    /// |         | null-attacker guards                               | false when inactive or non-elite         |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9L.2    | ApplyPreArmorEliteBossDamage rounding &amp;            | Applies CeilToInt(dmg * mult) &amp; skips    |
    /// |         | IsNoticeBoardsAlreadyInDamageChain guard           | scaling when already chained             |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9L.3    | Pre-armor scaling before custom armor DR in        | Multiplies raw hit (e.g. 10 * 2.5 = 25)  |
    /// |         | MaterialAttackPipeline (25 - 12 DR = 13)           | BEFORE subtracting 12 DR (not 0)         |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9L.4    | UpdateIncomingHudForEliteBoss snapshot update      | Updates DamageDealt, ExternalDamageDelta |
    /// |         |                                                    | &amp; appends "Notice Boards" provider       |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// </code>
    /// </remarks>
    /// <seealso cref="NoticeBoardsCompat"/>
    internal static class Suite09_NoticeBoardsCompatTests
    {
        private const string MAT_NB_ARMOR_ID = "CSF.SelfTest.S09.NbPreArmorWard";

        /// <summary>Executes all Section <c>9L</c> Notice Boards compatibility checks (<c>9L.1–9L.4</c>).</summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            try
            {
                VerifyDetectionAndNullGuards(ref passed, ref total, failures);
                VerifyMultiplierRoundingAndDoubleApplyGuard(ref passed, ref total, failures);
                VerifyPreArmorScalingBeforeCustomArmorDr(ref passed, ref total, failures);
                VerifyIncomingHudSnapshotAttribution(ref passed, ref total, failures);
            }
            finally
            {
                NoticeBoardsCompat.ClearSelfTestOverrides();
            }
        }

        private static void VerifyDetectionAndNullGuards(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            GameObject bossGo = LiveCombatTestFixtures.SpawnEnemyClass(
                "CSF_S09_NbDetectBoss", MobileTypes.Orc, 200, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour _, out EnemyEntity boss);
            GameObject gruntGo = LiveCombatTestFixtures.SpawnEnemyClass(
                "CSF_S09_NbDetectGrunt", MobileTypes.Orc, 200, new Vector3(1f, 0f, 3f), out DaggerfallEntityBehaviour _, out EnemyEntity grunt);

            try
            {
                NoticeBoardsCompat.SetSelfTestOverrides(isActive: false, eliteAttacker: boss, eliteMultiplier: 2.5f, alreadyInChain: false);
                if (NoticeBoardsCompat.IsActive)
                    issues.Add("InactiveOverrideReturnedTrue");
                if (NoticeBoardsCompat.IsEliteBoss(boss))
                    issues.Add("IsEliteBossTrueWhenInactive");

                NoticeBoardsCompat.SetSelfTestOverrides(isActive: true, eliteAttacker: boss, eliteMultiplier: 2.5f, alreadyInChain: false);
                if (!NoticeBoardsCompat.IsActive)
                    issues.Add("ActiveOverrideReturnedFalse");
                if (!NoticeBoardsCompat.IsEliteBoss(boss))
                    issues.Add("IsEliteBossFalseForEliteAttacker");
                if (NoticeBoardsCompat.IsEliteBoss(grunt))
                    issues.Add("IsEliteBossTrueForNonEliteAttacker");
                if (NoticeBoardsCompat.IsEliteBoss(null))
                    issues.Add("IsEliteBossTrueForNull");
            }
            finally
            {
                NoticeBoardsCompat.ClearSelfTestOverrides();
                UnityEngine.Object.DestroyImmediate(bossGo);
                UnityEngine.Object.DestroyImmediate(gruntGo);
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9L.1-Diag] NoticeBoardsCompat detection/guard failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9L.1: NoticeBoardsCompat detection, IsEliteBoss matching & null guards pass", ref passed, ref total, failures);
        }

        private static void VerifyMultiplierRoundingAndDoubleApplyGuard(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            GameObject bossGo = LiveCombatTestFixtures.SpawnEnemyClass(
                "CSF_S09_NbMathBoss", MobileTypes.Orc, 200, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour _, out EnemyEntity boss);

            try
            {
                // 1. Standard 1.2x elite: ceil(13 * 1.2) = ceil(15.6) = 16 (+3 delta)
                NoticeBoardsCompat.SetSelfTestOverrides(isActive: true, eliteAttacker: boss, eliteMultiplier: 1.2f, alreadyInChain: false);
                int extDelta = 0;
                string extProvider = null;
                int scaled12 = NoticeBoardsCompat.ApplyPreArmorEliteBossDamage(boss, 13, ref extDelta, ref extProvider);
                if (scaled12 != 16 || extDelta != 3 || extProvider != "Notice Boards")
                    issues.Add($"StandardEliteMathMismatch(got={scaled12}, expected=16, delta={extDelta}, provider='{extProvider ?? "null"}')");

                // 2. Ancient Beast 2.5x elite: ceil(15 * 2.5) = ceil(37.5) = 38 (+23 delta)
                NoticeBoardsCompat.SetSelfTestOverrides(isActive: true, eliteAttacker: boss, eliteMultiplier: 2.5f, alreadyInChain: false);
                int scaled25 = NoticeBoardsCompat.ApplyPreArmorEliteBossDamage(boss, 15, out int delta25);
                if (scaled25 != 38 || delta25 != 23)
                    issues.Add($"AncientBeastMathMismatch(got={scaled25}, expected=38, delta={delta25})");

                // 3. Double-application guard: when Notice Boards is already in FormulaHelper chain, must not scale again
                NoticeBoardsCompat.SetSelfTestOverrides(isActive: true, eliteAttacker: boss, eliteMultiplier: 2.5f, alreadyInChain: true);
                int guarded = NoticeBoardsCompat.ApplyPreArmorEliteBossDamage(boss, 15, out int guardedDelta);
                if (guarded != 15 || guardedDelta != 0)
                    issues.Add($"DoubleApplicationGuardFailed(got={guarded}, delta={guardedDelta})");
            }
            finally
            {
                NoticeBoardsCompat.ClearSelfTestOverrides();
                UnityEngine.Object.DestroyImmediate(bossGo);
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9L.2-Diag] NoticeBoardsCompat rounding/guard failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9L.2: NoticeBoardsCompat CeilToInt rounding (1.2x/2.5x) & chain double-apply guard pass", ref passed, ref total, failures);
        }

        private static void VerifyPreArmorScalingBeforeCustomArmorDr(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player != null)
            {
                DaggerfallUnityItem[] savedEquip = (DaggerfallUnityItem[])player.ItemEquipTable.EquipTable.Clone();
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_NB_ARMOR_ID,
                    DisplayName = "NbTestPlate",
                    EquivalentTier = WeaponMaterialTypes.Daedric,
                    FlatDamageReduction = 8
                });

                GameObject bossGo = LiveCombatTestFixtures.SpawnEnemyClass(
                    "CSF_S09_NbPreArmorBoss", MobileTypes.Orc, 300, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour _, out EnemyEntity boss);

                try
                {
                    DaggerfallUnityItem cuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(cuirass, MAT_NB_ARMOR_ID);
                    player.ItemEquipTable.EquipItem(cuirass, alwaysEquip: true, playEquipSounds: false);
                    CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                    // Non-elite baseline vs 2.5x Ancient Beast elite: if 2.5x runs BEFORE 8 FlatDamageReduction,
                    // peak damage on a ~12-damage roll is ceil(12*2.5)-8 = 22 (whereas post-armor would be ceil((12-8)*2.5) = 10).
                    DaggerfallUnityItem mace = ItemBuilder.CreateWeapon(Weapons.Mace, WeaponMaterialTypes.Iron);
                    NoticeBoardsCompat.SetSelfTestOverrides(isActive: true, eliteAttacker: boss, eliteMultiplier: 2.5f, alreadyInChain: false);
                    int maxEliteHit = 0;
                    for (int attempt = 0; attempt < 25; attempt++)
                    {
                        int hit = MaterialAttackPipeline.EvaluateCombatAttackDamage(boss, player, false, 100, mace);
                        if (hit > maxEliteHit)
                            maxEliteHit = hit;
                    }
                    if (maxEliteHit <= 10)
                        issues.Add($"PreArmorScalingTooLow(maxEliteHit={maxEliteHit}, expected>10 after 2.5x pre-armor vs 8 DR)");
                }
                finally
                {
                    NoticeBoardsCompat.ClearSelfTestOverrides();
                    Array.Copy(savedEquip, player.ItemEquipTable.EquipTable, savedEquip.Length);
                    CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                    UnityEngine.Object.DestroyImmediate(bossGo);
                    CustomMaterialRegistry.UnregisterMaterial(MAT_NB_ARMOR_ID);
                }
            }
            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9L.3-Diag] NoticeBoardsCompat pre-armor DR ordering failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9L.3: NoticeBoardsCompat multiplies elite boss damage BEFORE custom armor DR", ref passed, ref total, failures);
        }
        private static void VerifyIncomingHudSnapshotAttribution(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player != null)
            {
                bool prevIncomingVisible = CombatIncomingHudOverlay.IsVisible;
                LastEnemyAttackSnapshot prevSnap = CombatIncomingHudOverlay.GetLastEnemyAttackSnapshotForTest();
                GameObject bossGo = LiveCombatTestFixtures.SpawnEnemyClass(
                    "CSF_S09_NbHudBoss", MobileTypes.Werewolf, 300, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour _, out EnemyEntity boss);
                try
                {
                    // Enable incoming HUD visibility so UpdateIncomingHudForEliteBoss updates the snapshot
                    CombatIncomingHudOverlay.SetVisible(true);

                    CombatIncomingHudOverlay.RecordLastEnemyAttack(new LastEnemyAttackSnapshot
                    {
                        HasAttack = true,
                        DamageDealt = 10,
                        ExternalDamageDelta = 0,
                        ExternalDamageProvider = null
                    });
                    NoticeBoardsCompat.UpdateIncomingHudForEliteBoss(boss, player, baseDamage: 10, finalDamage: 25);
                    LastEnemyAttackSnapshot updated = CombatIncomingHudOverlay.GetLastEnemyAttackSnapshotForTest();
                    if (updated.DamageDealt != 25)
                        issues.Add($"HudDamageDealtMismatch(got={updated.DamageDealt}, expected=25)");
                    if (updated.ExternalDamageDelta != 15)
                        issues.Add($"HudExternalDeltaMismatch(got={updated.ExternalDamageDelta}, expected=15)");
                    if (updated.ExternalDamageProvider != "Notice Boards")
                        issues.Add($"HudExternalProviderMismatch(got='{updated.ExternalDamageProvider ?? "null"}', expected='Notice Boards')");
                }
                finally
                {
                    // Restore prior incoming HUD visibility and snapshot state
                    CombatIncomingHudOverlay.SetVisible(prevIncomingVisible);
                    CombatIncomingHudOverlay.RecordLastEnemyAttack(prevSnap);
                    UnityEngine.Object.DestroyImmediate(bossGo);
                }
            }
            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9L.4-Diag] NoticeBoardsCompat Incoming HUD attribution failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9L.4: NoticeBoardsCompat updates Incoming HUD DamageDealt, ExternalDamageDelta & provider", ref passed, ref total, failures);
        }
    }
}
