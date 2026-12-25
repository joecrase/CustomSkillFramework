using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 13D: Live Destruction magic verification covering all 4 spell targeting types
    /// (<see cref="TargetTypes.ByTouch"/>, <see cref="TargetTypes.SingleTargetAtRange"/>,
    /// <see cref="TargetTypes.AreaAtRange"/>, <see cref="TargetTypes.AreaAroundCaster"/>),
    /// elemental resistances/vulnerabilities, fatigue/magicka destruction, all 8 attribute drains,
    /// all 11 vital/stat transfers, and <c>Disintegrate</c>.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 13D.1   | Touch Fire, Ranged Shock, AoE DoT &amp; Self-AoE vs wards | Elemental wards/vulns scale damage; far target unharmed
    /// 13D.2   | Instant &amp; Continuous Damage-Fatigue &amp; SpellPoints     | Player Fatigue and Magicka both decrease from 500
    /// 13D.3   | All 8 Drain-Attribute &amp; all 11 Transfer effects       | All 8 stats drain; all 8 stats + HP/Fat/MP transfer
    /// 13D.4   | Touch Disintegrate spell against 200 HP Rat           | Target CurrentHealth drops immediately to 0
    /// </code>
    /// </remarks>
    internal static class Suite13_MagicDestructionTests
    {
        /// <summary>
        /// Executes all Section 13D live Destruction magic checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite13][13D] Running Destruction effects x 4 targeting types x elements live tests...");

            Suite13_MaterialCatalog.RegisterDestructionMaterials();
            CustomMaterialFormulaHooks.ReverifyOverrides();
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);

            DFCareer.Tolerance savedPlayerMagicTol = player.Career != null ? player.Career.Magic : DFCareer.Tolerance.Normal;
            if (player.Career != null)
                player.Career.Magic = DFCareer.Tolerance.CriticalWeakness;

            player.MaxHealth = Math.Max(player.MaxHealth, 1000);
            player.CurrentHealth = 1000;
            player.CurrentFatigue = 500;
            player.MaxMagicka = Math.Max(player.MaxMagicka, 1000);
            player.CurrentMagicka = 500;
            LiveCombatAssertionHelpers.SetUniformPermanentStats(player, 60);
            if (MightyMagickCompat.IsSavingThrowActive)
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 50);


            EntityEffectManager playerEffMgr = player.EntityBehaviour.GetComponent<EntityEffectManager>();
            GameObject enemyNearAGo = LiveCombatTestFixtures.SpawnEnemyClass(
                "CSF_S13_DestNearA", MobileTypes.Knight, 800, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour enemyNearABeh, out EnemyEntity enemyNearA);
            GameObject enemyNearBGo = LiveCombatTestFixtures.SpawnEnemyMonster(
                "CSF_S13_DestNearB", MobileTypes.OrcWarlord, 800, new Vector3(1.5f, 0f, 3f), out DaggerfallEntityBehaviour enemyNearBBeh, out EnemyEntity enemyNearB);
            GameObject enemyFarGo = LiveCombatTestFixtures.SpawnEnemyMonster(
                "CSF_S13_DestFar", MobileTypes.Rat, 500, new Vector3(0f, 0f, 25f), out DaggerfallEntityBehaviour _, out EnemyEntity enemyFar);


            try
            {
                DaggerfallUnityItem wardCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_DEST_WARD);
                enemyNearA.ItemEquipTable.Clear();
                enemyNearA.ItemEquipTable.EquipItem(wardCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(enemyNearA);

                DaggerfallUnityItem vulnCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_DEST_VULN);
                enemyNearB.ItemEquipTable.Clear();
                enemyNearB.ItemEquipTable.EquipItem(vulnCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(enemyNearB);

                LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(enemyNearA);
                LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(enemyNearB);

                var arena = new DestructionArena { NearAGo = enemyNearAGo, NearABeh = enemyNearABeh, NearA = enemyNearA, NearBGo = enemyNearBGo, NearBBeh = enemyNearBBeh, NearB = enemyNearB, FarGo = enemyFarGo, Far = enemyFar };
                VerifyTargetingTypesAndElementalWards(player.EntityBehaviour, arena, ref passed, ref total, failures);
                VerifyFatigueAndMagickaDestruction(player, playerEffMgr, enemyNearABeh, ref passed, ref total, failures);
                VerifyDrainAndTransferMatrix(player, playerEffMgr, enemyNearABeh, ref passed, ref total, failures);
                VerifyDisintegrateEffect(player.EntityBehaviour, ref passed, ref total, failures);
            }
            finally
            {
                if (player.Career != null)
                    player.Career.Magic = savedPlayerMagicTol;
                LiveCombatAssertionHelpers.SetUniformPermanentStats(player, 60);
                playerEffMgr?.CureAllAttributes();
                playerEffMgr?.ClearSpellBundles();
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                UnityEngine.Object.DestroyImmediate(enemyNearAGo);
                UnityEngine.Object.DestroyImmediate(enemyNearBGo);
                UnityEngine.Object.DestroyImmediate(enemyFarGo);
            }
        }

        private static void VerifyTargetingTypesAndElementalWards(DaggerfallEntityBehaviour playerBeh, DestructionArena arena, ref int passed, ref int total, List<string> failures)
        {
            // DFU clamps +100 Fire SavingThrow at 95%, so verify Fire save rate across 40 touch casts (>= 30/40 blocks)
            const int fireTrials = 40;
            int fireBlocksA = 0;
            for (int t = 0; t != fireTrials; t++)
            {
                arena.NearA.CurrentHealth = 800;
                LiveCombatTestFixtures.CastTouchSpell(playerBeh, arena.NearABeh, ElementTypes.Fire, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                if (arena.NearA.CurrentHealth == 800)
                    fireBlocksA++;
            }
            arena.NearA.CurrentHealth = 800;

            Suite13_SpellDefenseOrderTests.ScaleExpectedSpellLossRange(30, 40, out int fireMinB, out int fireMaxB);
            Suite13_SpellDefenseOrderTests.ScaleExpectedSpellLossRange(15, 30, out int shockMinA, out int shockMaxA);
            Suite13_SpellDefenseOrderTests.ScaleExpectedSpellLossRange(45, 60, out int shockMinB, out int shockMaxB);

            int hpB0 = arena.NearB.CurrentHealth;
            LiveCombatTestFixtures.CastTouchSpell(playerBeh, arena.NearBBeh, ElementTypes.Fire, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
            int fireLossB = hpB0 - arena.NearB.CurrentHealth;
            bool touchFireOk = fireBlocksA >= 30 && fireLossB >= fireMinB && fireLossB <= fireMaxB;

            int hpA1 = arena.NearA.CurrentHealth;
            int hpB1 = arena.NearB.CurrentHealth;
            LiveCombatTestFixtures.CastRangedSpell(playerBeh, arena.NearABeh, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
            LiveCombatTestFixtures.CastRangedSpell(playerBeh, arena.NearBBeh, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
            int shockLossA = hpA1 - arena.NearA.CurrentHealth;
            int shockLossB = hpB1 - arena.NearB.CurrentHealth;
            bool rangedShockOk = shockLossA >= shockMinA && shockLossA <= shockMaxA && shockLossB >= shockMinB && shockLossB <= shockMaxB;

            int hpA2 = arena.NearA.CurrentHealth;
            int hpB2 = arena.NearB.CurrentHealth;
            int hpFar0 = arena.Far.CurrentHealth;
            LiveCombatTestFixtures.CastAreaSpell(playerBeh, arena.NearABeh, TargetTypes.AreaAtRange, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_CONTINUOUS_DAMAGE_HEALTH, 40, durationRounds: 2);
            EntityEffectManager effMgrA = arena.NearAGo.GetComponent<EntityEffectManager>();
            EntityEffectManager effMgrB = arena.NearBGo.GetComponent<EntityEffectManager>();
            effMgrA.SendMessage(DfuReflectionKeys.MSG_ON_NEW_MAGIC_ROUND, SendMessageOptions.DontRequireReceiver);
            effMgrB.SendMessage(DfuReflectionKeys.MSG_ON_NEW_MAGIC_ROUND, SendMessageOptions.DontRequireReceiver);
            effMgrA.SendMessage(DfuReflectionKeys.MSG_ON_NEW_MAGIC_ROUND, SendMessageOptions.DontRequireReceiver);
            effMgrB.SendMessage(DfuReflectionKeys.MSG_ON_NEW_MAGIC_ROUND, SendMessageOptions.DontRequireReceiver);
            bool aoeContinuousOk = arena.NearA.CurrentHealth != hpA2 && arena.NearB.CurrentHealth != hpB2 && arena.Far.CurrentHealth == hpFar0;

            int hpA3 = arena.NearA.CurrentHealth;
            int hpB3 = arena.NearB.CurrentHealth;
            LiveCombatTestFixtures.CastAreaSpell(arena.NearABeh, null, TargetTypes.AreaAroundCaster, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
            bool aroundCasterOk = arena.NearA.CurrentHealth == hpA3 && arena.NearB.CurrentHealth != hpB3;

            effMgrA.ClearSpellBundles();
            effMgrB.ClearSpellBundles();

            bool allTargetingOk = touchFireOk && rangedShockOk && aoeContinuousOk && aroundCasterOk;
            if (!allTargetingOk)
                Debug.LogWarning($"[13D.1-Diag] Targeting/Elemental ward check failed: touch={touchFireOk} (blocksA={fireBlocksA}/{fireTrials}, lossB={fireLossB}/{fireMinB}..{fireMaxB}), shock={rangedShockOk} (lossA={shockLossA}/{shockMinA}..{shockMaxA}, lossB={shockLossB}/{shockMinB}..{shockMaxB}), aoe={aoeContinuousOk} (hpA={arena.NearA.CurrentHealth}/{hpA2}, hpB={arena.NearB.CurrentHealth}/{hpB2}, far={arena.Far.CurrentHealth}/{hpFar0}), selfAoe={aroundCasterOk} (hpA={arena.NearA.CurrentHealth}/{hpA3}, hpB={arena.NearB.CurrentHealth}/{hpB3}, enemyWil={arena.NearB.Stats.LiveWillpower})");

            CustomSkillTestHarness.Assert(allTargetingOk, $"13D.1: Destruction targeting types & elemental wards failed (touch={touchFireOk}[{fireBlocksA}/{fireTrials},{fireLossB}], shock={rangedShockOk}[{shockLossA},{shockLossB}], aoe={aoeContinuousOk}, selfAoe={aroundCasterOk})", ref passed, ref total, failures);
        }
        private static void VerifyFatigueAndMagickaDestruction(PlayerEntity player, EntityEffectManager playerEffMgr, DaggerfallEntityBehaviour casterBeh, ref int passed, ref int total, List<string> failures)
        {
            DaggerfallUnityItem playerWardCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Cuirass, Suite13_MaterialCatalog.MAT_DEST_WARD);
            player.ItemEquipTable.EquipItem(playerWardCuirass, alwaysEquip: true, playEquipSounds: false);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            player.CurrentFatigue = 500;
            player.CurrentMagicka = 500;
            LiveCombatTestFixtures.CastTouchSpell(casterBeh, player.EntityBehaviour, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_FATIGUE, 30);
            LiveCombatTestFixtures.CastTouchSpell(casterBeh, player.EntityBehaviour, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_CONTINUOUS_DAMAGE_FATIGUE, 15, durationRounds: 2);
            LiveCombatTestFixtures.CastTouchSpell(casterBeh, player.EntityBehaviour, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_SPELL_POINTS, 30);
            LiveCombatTestFixtures.CastTouchSpell(casterBeh, player.EntityBehaviour, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_CONTINUOUS_DAMAGE_SPELL_POINTS, 15, durationRounds: 2);
            bool fatigueAndMagickaDrained = player.CurrentFatigue != 500 && player.CurrentMagicka != 500;
            if (!fatigueAndMagickaDrained)
                Debug.LogWarning($"[13D.2-Diag] Fatigue/Magicka destruction failed: fat={player.CurrentFatigue}/500, mp={player.CurrentMagicka}/500");
            playerEffMgr.ClearSpellBundles();
            CustomSkillTestHarness.Assert(fatigueAndMagickaDrained, $"13D.2: Damage-Fatigue & Damage-SpellPoints failed (fat={player.CurrentFatigue}/500, mp={player.CurrentMagicka}/500)", ref passed, ref total, failures);
        }
        private static void VerifyDrainAndTransferMatrix(PlayerEntity player, EntityEffectManager playerEffMgr, DaggerfallEntityBehaviour casterBeh, ref int passed, ref int total, List<string> failures)
        {
            var failedDrains = new List<string>();
            var failedTransfers = new List<string>();
            int drainsVerified = CountStatEffectApplications(player, playerEffMgr, casterBeh, CombatDomainKeys.ALL_DRAIN_STAT_KEYS, failedDrains);
            int transfersVerified = CountStatEffectApplications(player, playerEffMgr, casterBeh, CombatDomainKeys.ALL_TRANSFER_STAT_KEYS, failedTransfers);
            player.CurrentHealth = 500;
            player.CurrentFatigue = 500;
            player.CurrentMagicka = 500;
            LiveCombatTestFixtures.CastTouchSpell(casterBeh, player.EntityBehaviour, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_TRANSFER_HEALTH, 100);
            LiveCombatTestFixtures.CastTouchSpell(casterBeh, player.EntityBehaviour, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_TRANSFER_FATIGUE, 100);
            LiveCombatTestFixtures.CastTouchSpell(casterBeh, player.EntityBehaviour, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_TRANSFER_SPELL_POINTS, 100);
            if (player.CurrentHealth != 500) transfersVerified++;
            else failedTransfers.Add($"Transfer-Health(hp={player.CurrentHealth}/500)");
            if (player.CurrentFatigue != 500) transfersVerified++;
            else failedTransfers.Add($"Transfer-Fatigue(fat={player.CurrentFatigue}/500)");
            if (player.CurrentMagicka != 500) transfersVerified++;
            else failedTransfers.Add($"Transfer-Magicka(mp={player.CurrentMagicka}/500)");
            playerEffMgr.ClearSpellBundles();
            bool drainsAndTransfersOk = drainsVerified == CombatDomainKeys.ALL_DRAIN_STAT_KEYS.Length && transfersVerified == 11;
            if (!drainsAndTransfersOk)
                Debug.LogWarning($"[13D.3-Diag] Drain/Transfer matrix failed: drains={drainsVerified}/8 [{string.Join(", ", failedDrains)}], transfers={transfersVerified}/11 [{string.Join(", ", failedTransfers)}]");
            CustomSkillTestHarness.Assert(drainsAndTransfersOk, $"13D.3: Drain-Attribute (8) & Transfer (11) matrix failed (drains={drainsVerified}/8 [{string.Join(", ", failedDrains)}], transfers={transfersVerified}/11 [{string.Join(", ", failedTransfers)}])", ref passed, ref total, failures);
        }
        private static int CountStatEffectApplications(PlayerEntity player, EntityEffectManager playerEffMgr, DaggerfallEntityBehaviour casterBeh, string[] effectKeys, List<string> failedKeys)
        {
            int verified = 0;
            for (int i = 0; i != effectKeys.Length; i++)
            {
                DFCareer.Stats stat = SkillDefinitionKeys.ALL_STATS[i];
                LiveCombatTestFixtures.CastTouchSpell(casterBeh, player.EntityBehaviour, ElementTypes.Magic, effectKeys[i], 100, durationRounds: 2);
                playerEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
                int liveVal = player.Stats.GetLiveStatValue(stat);
                if (liveVal != 60)
                    verified++;
                else
                    failedKeys.Add($"{effectKeys[i]}(live={liveVal}/60)");
                playerEffMgr.CureAllAttributes();
                playerEffMgr.ClearSpellBundles();
            }
            return verified;
        }
        private static void VerifyDisintegrateEffect(DaggerfallEntityBehaviour playerBeh, ref int passed, ref int total, List<string> failures)
        {
            GameObject disintGo = LiveCombatTestFixtures.SpawnEnemyMonster(
                "CSF_S13_DisintTarget", MobileTypes.Rat, 200, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour disintBeh, out EnemyEntity disintTarget);
            try
            {
                LiveCombatTestFixtures.CastTouchSpell(playerBeh, disintBeh, ElementTypes.Magic, CombatDomainKeys.HIT_EFFECT_DISINTEGRATE, 10);
                bool disintegrateOk = disintTarget.CurrentHealth == 0;
                if (!disintegrateOk)
                    Debug.LogWarning($"[13D.4-Diag] Disintegrate failed: hp={disintTarget.CurrentHealth}/0");
                CustomSkillTestHarness.Assert(disintegrateOk, $"13D.4: Disintegrate spell failed to set target HP to 0 (hp={disintTarget.CurrentHealth})", ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(disintGo);
            }
        }
    }
}
