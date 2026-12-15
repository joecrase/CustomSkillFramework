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
    /// Section 12E: Live Destruction magic verification covering all 4 spell targeting types
    /// (<see cref="TargetTypes.ByTouch"/>, <see cref="TargetTypes.SingleTargetAtRange"/>,
    /// <see cref="TargetTypes.AreaAtRange"/>, <see cref="TargetTypes.AreaAroundCaster"/>),
    /// elemental resistances/vulnerabilities, fatigue/magicka destruction, all 8 attribute drains,
    /// all 11 vital/stat transfers, and <c>Disintegrate</c>.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 12E.1   | Touch Fire, Ranged Shock, AoE DoT &amp; Self-AoE vs wards | Elemental wards/vulns scale damage; far target unharmed
    /// 12E.2   | Instant &amp; Continuous Damage-Fatigue &amp; SpellPoints     | Player Fatigue and Magicka both decrease from 500
    /// 12E.3   | All 8 Drain-Attribute &amp; all 11 Transfer effects       | All 8 stats drain; all 8 stats + HP/Fat/MP transfer
    /// 12E.4   | Touch Disintegrate spell against 200 HP Rat           | Target CurrentHealth drops immediately to 0
    /// </code>
    /// </remarks>
    internal static class Suite12_MagicDestructionTests
    {
        private const string MAT_DEST_WARD = "csf_s12_dest_ward";
        private const string MAT_DEST_VULN = "csf_s12_dest_vuln";

        /// <summary>
        /// Executes all Section 12E live Destruction magic checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12E-Destruction] Running exhaustive Destruction effects x 4 targeting types x elements live tests...");

            RegisterDestructionMaterials();
            CustomMaterialFormulaHooks.ReverifyOverrides();
            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);

            DFCareer.Tolerance savedPlayerMagicTol = player.Career != null ? player.Career.Magic : DFCareer.Tolerance.Normal;
            if (player.Career != null)
                player.Career.Magic = DFCareer.Tolerance.CriticalWeakness;

            player.MaxHealth = Math.Max(player.MaxHealth, 1000);
            player.CurrentHealth = 1000;
            player.CurrentFatigue = 500;
            player.MaxMagicka = Math.Max(player.MaxMagicka, 1000);
            player.CurrentMagicka = 500;
            for (int s = 0; s != SkillDefinitionKeys.ALL_STATS.Length; s++)
                player.Stats.SetPermanentStatValue(SkillDefinitionKeys.ALL_STATS[s], 60);

            EntityEffectManager playerEffMgr = player.EntityBehaviour.GetComponent<EntityEffectManager>();

            GameObject enemyNearAGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_DestNearA", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 800, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour enemyNearABeh, out EnemyEntity enemyNearA);

            GameObject enemyNearBGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_DestNearB", MobileTypes.OrcWarlord, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 800, new Vector3(1.5f, 0f, 3f),
                out DaggerfallEntityBehaviour enemyNearBBeh, out EnemyEntity enemyNearB);

            GameObject enemyFarGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_DestFar", MobileTypes.Rat, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 500, new Vector3(0f, 0f, 25f),
                out DaggerfallEntityBehaviour _, out EnemyEntity enemyFar);

            try
            {
                DaggerfallUnityItem wardCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(wardCuirass, MAT_DEST_WARD);
                enemyNearA.ItemEquipTable.Clear();
                enemyNearA.ItemEquipTable.EquipItem(wardCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(enemyNearA);

                DaggerfallUnityItem vulnCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(vulnCuirass, MAT_DEST_VULN);
                enemyNearB.ItemEquipTable.Clear();
                enemyNearB.ItemEquipTable.EquipItem(vulnCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(enemyNearB);

                enemyNearA.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 1);
                enemyNearA.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 1);
                enemyNearB.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 1);
                enemyNearB.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 1);
                if (enemyNearA.Career != null) enemyNearA.Career.Magic = DFCareer.Tolerance.CriticalWeakness;
                if (enemyNearB.Career != null) enemyNearB.Career.Magic = DFCareer.Tolerance.CriticalWeakness;

                var arena = new DestructionArena
                {
                    NearAGo = enemyNearAGo,
                    NearABeh = enemyNearABeh,
                    NearA = enemyNearA,
                    NearBGo = enemyNearBGo,
                    NearBBeh = enemyNearBBeh,
                    NearB = enemyNearB,
                    FarGo = enemyFarGo,
                    Far = enemyFar
                };
                VerifyTargetingTypesAndElementalWards(player.EntityBehaviour, arena, ref passed, ref total, failures);

                VerifyFatigueAndMagickaDestruction(player, playerEffMgr, enemyNearABeh, ref passed, ref total, failures);

                VerifyDrainAndTransferMatrix(player, playerEffMgr, enemyNearABeh, ref passed, ref total, failures);
                VerifyDisintegrateEffect(player.EntityBehaviour, ref passed, ref total, failures);
            }
            finally
            {
                if (player.Career != null)
                    player.Career.Magic = savedPlayerMagicTol;
                for (int s = 0; s != SkillDefinitionKeys.ALL_STATS.Length; s++)
                    player.Stats.SetPermanentStatValue(SkillDefinitionKeys.ALL_STATS[s], 60);
                playerEffMgr?.CureAllAttributes();
                playerEffMgr?.ClearSpellBundles();
                Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
                UnityEngine.Object.DestroyImmediate(enemyNearAGo);
                UnityEngine.Object.DestroyImmediate(enemyNearBGo);
                UnityEngine.Object.DestroyImmediate(enemyFarGo);
            }
        }

        /// <summary>
        /// Test 12E.1: Verifies <see cref="TargetTypes.ByTouch"/>, <see cref="TargetTypes.SingleTargetAtRange"/>,
        /// <see cref="TargetTypes.AreaAtRange"/>, and <see cref="TargetTypes.AreaAroundCaster"/> against
        /// custom elemental resistance/vulnerability armor and out-of-radius bystander isolation.
        /// </summary>
        private struct DestructionArena
        {
            public GameObject NearAGo;
            public DaggerfallEntityBehaviour NearABeh;
            public EnemyEntity NearA;
            public GameObject NearBGo;
            public DaggerfallEntityBehaviour NearBBeh;
            public EnemyEntity NearB;
            public GameObject FarGo;
            public EnemyEntity Far;
        }

        private static void VerifyTargetingTypesAndElementalWards(
            DaggerfallEntityBehaviour playerBeh,
            DestructionArena arena,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            EnemyEntity enemyNearA = arena.NearA;
            EnemyEntity enemyNearB = arena.NearB;
            int hpA0 = enemyNearA.CurrentHealth;
            int hpB0 = enemyNearB.CurrentHealth;
            Suite12_CombatTestFixtures.CastLiveSpellByTargetType(playerBeh, arena.NearABeh, TargetTypes.ByTouch, ElementTypes.Fire, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
            Suite12_CombatTestFixtures.CastLiveSpellByTargetType(playerBeh, arena.NearBBeh, TargetTypes.ByTouch, ElementTypes.Fire, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
            int fireLossA = hpA0 - enemyNearA.CurrentHealth;
            int fireLossB = hpB0 - enemyNearB.CurrentHealth;
            bool touchFireOk = fireLossA == 0 && fireLossB >= 30 && fireLossB <= 40;
            if (!touchFireOk)
                Debug.LogWarning($"[12E-TouchDiag] fireLossA={fireLossA} (expected 0), fireLossB={fireLossB} (expected 30..40)");

            int hpA1 = enemyNearA.CurrentHealth;
            int hpB1 = enemyNearB.CurrentHealth;
            Suite12_CombatTestFixtures.CastLiveSpellByTargetType(playerBeh, arena.NearABeh, TargetTypes.SingleTargetAtRange, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
            Suite12_CombatTestFixtures.CastLiveSpellByTargetType(playerBeh, arena.NearBBeh, TargetTypes.SingleTargetAtRange, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
            int shockLossA = hpA1 - enemyNearA.CurrentHealth;
            int shockLossB = hpB1 - enemyNearB.CurrentHealth;
            bool rangedShockOk = shockLossA >= 15 && shockLossA <= 30 && shockLossB >= 45 && shockLossB <= 60;
            if (!rangedShockOk)
                Debug.LogWarning($"[12E-ShockDiag] shockLossA={shockLossA} (expected 15..30), shockLossB={shockLossB} (expected 45..60)");

            int hpA2 = enemyNearA.CurrentHealth;
            int hpB2 = enemyNearB.CurrentHealth;
            int hpFar0 = arena.Far.CurrentHealth;
            int aoeHits = Suite12_CombatTestFixtures.CastLiveSpellByTargetType(playerBeh, arena.NearABeh, TargetTypes.AreaAtRange, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_CONTINUOUS_DAMAGE_HEALTH, 40, durationRounds: 2);
            EntityEffectManager effMgrA = arena.NearAGo.GetComponent<EntityEffectManager>();
            EntityEffectManager effMgrB = arena.NearBGo.GetComponent<EntityEffectManager>();
            effMgrA.SendMessage(DfuReflectionKeys.MSG_ON_NEW_MAGIC_ROUND, SendMessageOptions.DontRequireReceiver);
            effMgrB.SendMessage(DfuReflectionKeys.MSG_ON_NEW_MAGIC_ROUND, SendMessageOptions.DontRequireReceiver);
            effMgrA.SendMessage(DfuReflectionKeys.MSG_ON_NEW_MAGIC_ROUND, SendMessageOptions.DontRequireReceiver);
            effMgrB.SendMessage(DfuReflectionKeys.MSG_ON_NEW_MAGIC_ROUND, SendMessageOptions.DontRequireReceiver);
            bool aoeContinuousOk = enemyNearA.CurrentHealth != hpA2 &&
                                   enemyNearB.CurrentHealth != hpB2 &&
                                   arena.Far.CurrentHealth == hpFar0;
            if (!aoeContinuousOk)
            {
                float distAFar = Vector3.Distance(arena.NearAGo.transform.position, arena.FarGo.transform.position);
                Debug.LogWarning($"[12E-AoeDiag] aoeHits={aoeHits}, distAFar={distAFar:F2}, hpA={hpA2}->{enemyNearA.CurrentHealth}, hpB={hpB2}->{enemyNearB.CurrentHealth}, hpFar={hpFar0}->{arena.Far.CurrentHealth}");
            }

            int hpA3 = enemyNearA.CurrentHealth;
            int hpB3 = enemyNearB.CurrentHealth;
            int selfAoeHits = Suite12_CombatTestFixtures.CastLiveSpellByTargetType(arena.NearABeh, null, TargetTypes.AreaAroundCaster, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
            bool aroundCasterOk = enemyNearA.CurrentHealth == hpA3 && enemyNearB.CurrentHealth != hpB3;
            if (!aroundCasterOk)
                Debug.LogWarning($"[12E-SelfAoeDiag] selfAoeHits={selfAoeHits}, hpA={hpA3}->{enemyNearA.CurrentHealth}, hpB={hpB3}->{enemyNearB.CurrentHealth}");

            effMgrA.ClearSpellBundles();
            effMgrB.ClearSpellBundles();

            bool allTargetingOk = touchFireOk && rangedShockOk && aoeContinuousOk && aroundCasterOk;
            if (!allTargetingOk)
                Debug.LogWarning($"[12E.1-Diag] Targeting/Elemental ward check failed: touch={touchFireOk}, shock={rangedShockOk}, aoe={aoeContinuousOk}, selfAoe={aroundCasterOk}");

            CustomSkillTestHarness.Assert(
                allTargetingOk,
                $"12E.1: Destruction targeting types & elemental wards failed (touch={touchFireOk}, shock={rangedShockOk}, aoe={aoeContinuousOk}, selfAoe={aroundCasterOk})",
                ref passed, ref total, failures);
        }

        /// <summary>
        /// Test 12E.2: Verifies instant and continuous Fatigue and SpellPoints destruction effects.
        /// </summary>
        private static void VerifyFatigueAndMagickaDestruction(
            PlayerEntity player,
            EntityEffectManager playerEffMgr,
            DaggerfallEntityBehaviour casterBeh,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            DaggerfallUnityItem playerWardCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(playerWardCuirass, MAT_DEST_WARD);
            player.ItemEquipTable.EquipItem(playerWardCuirass, alwaysEquip: true, playEquipSounds: false);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            player.CurrentFatigue = 500;
            player.CurrentMagicka = 500;
            Suite12_CombatTestFixtures.CastLiveSpellByTargetType(casterBeh, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_FATIGUE, 30);
            Suite12_CombatTestFixtures.CastLiveSpellByTargetType(casterBeh, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_CONTINUOUS_DAMAGE_FATIGUE, 15, durationRounds: 2);
            Suite12_CombatTestFixtures.CastLiveSpellByTargetType(casterBeh, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_SPELL_POINTS, 30);
            Suite12_CombatTestFixtures.CastLiveSpellByTargetType(casterBeh, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_CONTINUOUS_DAMAGE_SPELL_POINTS, 15, durationRounds: 2);

            bool fatigueAndMagickaDrained = player.CurrentFatigue != 500 && player.CurrentMagicka != 500;
            if (!fatigueAndMagickaDrained)
                Debug.LogWarning($"[12E.2-Diag] Fatigue/Magicka destruction failed: fat={player.CurrentFatigue}/500, mp={player.CurrentMagicka}/500");

            playerEffMgr.ClearSpellBundles();

            CustomSkillTestHarness.Assert(
                fatigueAndMagickaDrained,
                $"12E.2: Damage-Fatigue & Damage-SpellPoints failed (fat={player.CurrentFatigue}/500, mp={player.CurrentMagicka}/500)",
                ref passed, ref total, failures);
        }

        /// <summary>
        /// Test 12E.3: Verifies all 8 <c>Drain-Attribute</c> effects and all 11 <c>Transfer-*</c>
        /// effects (8 stats + Health, Fatigue, and SpellPoints).
        /// </summary>
        private static void VerifyDrainAndTransferMatrix(
            PlayerEntity player,
            EntityEffectManager playerEffMgr,
            DaggerfallEntityBehaviour casterBeh,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            int drainsVerified = CountStatEffectApplications(player, playerEffMgr, casterBeh, CombatDomainKeys.ALL_DRAIN_STAT_KEYS, "[12E-DrainDiag]");
            int transfersVerified = CountStatEffectApplications(player, playerEffMgr, casterBeh, CombatDomainKeys.ALL_TRANSFER_STAT_KEYS, "[12E-TransferDiag]");
            player.CurrentHealth = 500;
            player.CurrentFatigue = 500;
            player.CurrentMagicka = 500;
            Suite12_CombatTestFixtures.CastLiveSpellByTargetType(casterBeh, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_TRANSFER_HEALTH, 100);
            Suite12_CombatTestFixtures.CastLiveSpellByTargetType(casterBeh, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_TRANSFER_FATIGUE, 100);
            Suite12_CombatTestFixtures.CastLiveSpellByTargetType(casterBeh, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_TRANSFER_SPELL_POINTS, 100);
            if (player.CurrentHealth != 500) transfersVerified++;
            else Debug.LogWarning($"[12E-TransferDiag] Transfer-Health failed: hp={player.CurrentHealth}/500");
            if (player.CurrentFatigue != 500) transfersVerified++;
            else Debug.LogWarning($"[12E-TransferDiag] Transfer-Fatigue failed: fat={player.CurrentFatigue}/500");
            if (player.CurrentMagicka != 500) transfersVerified++;
            else Debug.LogWarning($"[12E-TransferDiag] Transfer-SpellPoints failed: mp={player.CurrentMagicka}/500");
            playerEffMgr.ClearSpellBundles();
            bool drainsAndTransfersOk = drainsVerified == CombatDomainKeys.ALL_DRAIN_STAT_KEYS.Length && transfersVerified == 11;
            if (!drainsAndTransfersOk)
                Debug.LogWarning($"[12E.3-Diag] Drain/Transfer matrix failed: drains={drainsVerified}/8, transfers={transfersVerified}/11");
            CustomSkillTestHarness.Assert(
                drainsAndTransfersOk,
                $"12E.3: Drain-Attribute (8) & Transfer (11) matrix failed (drains={drainsVerified}/8, transfers={transfersVerified}/11)",
                ref passed, ref total, failures);
        }

        /// <summary>
        /// Casts each effect key in <paramref name="effectKeys"/> onto <paramref name="player"/>
        /// and counts how many modify their corresponding live stat away from the baseline 60.
        /// </summary>
        private static int CountStatEffectApplications(
            PlayerEntity player,
            EntityEffectManager playerEffMgr,
            DaggerfallEntityBehaviour casterBeh,
            string[] effectKeys,
            string diagTag)
        {
            int verified = 0;
            for (int i = 0; i != effectKeys.Length; i++)
            {
                DFCareer.Stats stat = SkillDefinitionKeys.ALL_STATS[i];
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(casterBeh, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, effectKeys[i], 100, durationRounds: 2);
                playerEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
                int liveStat = player.Stats.GetLiveStatValue(stat);
                if (liveStat != 60)
                    verified++;
                else
                    Debug.LogWarning($"{diagTag} {effectKeys[i]} failed: liveStat={liveStat}/60, effectCount={playerEffMgr.EffectCount}");
                playerEffMgr.CureAllAttributes();
                playerEffMgr.ClearSpellBundles();
            }
            return verified;
        }

        /// <summary>
        /// Test 12E.4: Verifies that <c>Disintegrate</c> reduces a live target's
        /// <see cref="DaggerfallEntity.CurrentHealth"/> to <c>0</c>.
        /// </summary>
        private static void VerifyDisintegrateEffect(
            DaggerfallEntityBehaviour playerBeh,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            GameObject disintGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
            "CSF_S12_DisintTarget", MobileTypes.Rat, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 200, new Vector3(0f, 0f, 3f),
            out DaggerfallEntityBehaviour disintBeh, out EnemyEntity disintTarget);
            try
            {
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(playerBeh, disintBeh, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.HIT_EFFECT_DISINTEGRATE, 10);
                bool disintegrateOk = disintTarget.CurrentHealth == 0;
                if (!disintegrateOk)
                    Debug.LogWarning($"[12E.4-Diag] Disintegrate failed: hp={disintTarget.CurrentHealth}/0");
                CustomSkillTestHarness.Assert(
                disintegrateOk,
                $"12E.4: Disintegrate spell failed to set target HP to 0 (hp={disintTarget.CurrentHealth})",
                ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(disintGo);
            }
        }

        /// <summary>
        /// Registers the temporary elemental ward (<c>Aetherward</c>) and elemental vulnerability
        /// (<c>Hexglass</c>) armor materials exercised across Section 12E.
        /// </summary>
        private static void RegisterDestructionMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_DEST_WARD,
                DisplayName = "Aetherward",
                ArmorRating = 10,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_FIRE, 100 },
                    { CombatDomainKeys.ELEMENT_SHOCK, -200 },
                    { CombatDomainKeys.ELEMENT_COLD, -200 }
                },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_SHOCK, 15 },
                    { CombatDomainKeys.ELEMENT_COLD, 10 }
                }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_DEST_VULN,
                DisplayName = "Hexglass",
                ArmorRating = 10,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_FIRE, -200 },
                    { CombatDomainKeys.ELEMENT_SHOCK, -200 },
                    { CombatDomainKeys.ELEMENT_COLD, -200 }
                },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_SHOCK, -15 }
                }
            });
        }
    }
}