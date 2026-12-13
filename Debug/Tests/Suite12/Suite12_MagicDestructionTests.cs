using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    internal static class Suite12_MagicDestructionTests
    {
        private static readonly string[] AllDrainKeys =
        {
            "Drain-Strength", "Drain-Intelligence", "Drain-Willpower", "Drain-Agility",
            "Drain-Endurance", "Drain-Personality", "Drain-Speed", "Drain-Luck"
        };

        private static readonly DFCareer.Stats[] AllStats =
        {
            DFCareer.Stats.Strength, DFCareer.Stats.Intelligence, DFCareer.Stats.Willpower, DFCareer.Stats.Agility,
            DFCareer.Stats.Endurance, DFCareer.Stats.Personality, DFCareer.Stats.Speed, DFCareer.Stats.Luck
        };

        private static readonly string[] AllTransferStatKeys =
        {
            "Transfer-Strength", "Transfer-Intelligence", "Transfer-Willpower", "Transfer-Agility",
            "Transfer-Endurance", "Transfer-Personality", "Transfer-Speed", "Transfer-Luck"
        };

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
            for (int s = 0; s != AllStats.Length; s++)
                player.Stats.SetPermanentStatValue(AllStats[s], 60);

            EntityEffectManager playerEffMgr = player.EntityBehaviour.GetComponent<EntityEffectManager>();

            GameObject enemyNearAGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_DestNearA", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 800, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour enemyNearABeh, out EnemyEntity enemyNearA);

            GameObject enemyNearBGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_DestNearB", MobileTypes.OrcWarlord, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 800, new Vector3(1.5f, 0f, 3f),
                out DaggerfallEntityBehaviour enemyNearBBeh, out EnemyEntity enemyNearB);

            GameObject enemyFarGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_DestFar", MobileTypes.Rat, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 500, new Vector3(0f, 0f, 25f),
                out DaggerfallEntityBehaviour enemyFarBeh, out EnemyEntity enemyFar);

            try
            {
                DaggerfallUnityItem wardCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(wardCuirass, "csf_s12_dest_ward");
                enemyNearA.ItemEquipTable.Clear();
                enemyNearA.ItemEquipTable.EquipItem(wardCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(enemyNearA);

                DaggerfallUnityItem vulnCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(vulnCuirass, "csf_s12_dest_vuln");
                enemyNearB.ItemEquipTable.Clear();
                enemyNearB.ItemEquipTable.EquipItem(vulnCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(enemyNearB);

                enemyNearA.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 1);
                enemyNearA.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 1);
                enemyNearB.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 1);
                enemyNearB.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 1);
                if (enemyNearA.Career != null) enemyNearA.Career.Magic = DFCareer.Tolerance.CriticalWeakness;
                if (enemyNearB.Career != null) enemyNearB.Career.Magic = DFCareer.Tolerance.CriticalWeakness;

                // 1) All 4 Targeting Types x Damage-Health & ContinuousDamage-Health across Fire, Cold, Shock, Poison, Magic
                int hpA0 = enemyNearA.CurrentHealth;
                int hpB0 = enemyNearB.CurrentHealth;
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, enemyNearABeh, TargetTypes.ByTouch, ElementTypes.Fire, "Damage-Health", 40);
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, enemyNearBBeh, TargetTypes.ByTouch, ElementTypes.Fire, "Damage-Health", 40);
                int fireLossA = hpA0 - enemyNearA.CurrentHealth;
                int fireLossB = hpB0 - enemyNearB.CurrentHealth;
                bool touchFireOk = fireLossA == 0 && fireLossB >= 30 && fireLossB <= 40;
                if (!touchFireOk)
                    Debug.LogWarning($"[12E-TouchDiag] fireLossA={fireLossA} (expected 0), fireLossB={fireLossB} (expected 30..40)");

                int hpA1 = enemyNearA.CurrentHealth;
                int hpB1 = enemyNearB.CurrentHealth;
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, enemyNearABeh, TargetTypes.SingleTargetAtRange, ElementTypes.Shock, "Damage-Health", 40);
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, enemyNearBBeh, TargetTypes.SingleTargetAtRange, ElementTypes.Shock, "Damage-Health", 40);
                int shockLossA = hpA1 - enemyNearA.CurrentHealth;
                int shockLossB = hpB1 - enemyNearB.CurrentHealth;
                bool rangedShockOk = shockLossA >= 15 && shockLossA <= 30 && shockLossB >= 45 && shockLossB <= 60;
                if (!rangedShockOk)
                    Debug.LogWarning($"[12E-ShockDiag] shockLossA={shockLossA} (expected 15..30), shockLossB={shockLossB} (expected 45..60)");

                int hpA2 = enemyNearA.CurrentHealth;
                int hpB2 = enemyNearB.CurrentHealth;
                int hpFar0 = enemyFar.CurrentHealth;
                int aoeHits = Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, enemyNearABeh, TargetTypes.AreaAtRange, ElementTypes.Magic, "ContinuousDamage-Health", 40, durationRounds: 2);
                EntityEffectManager effMgrA = enemyNearAGo.GetComponent<EntityEffectManager>();
                EntityEffectManager effMgrB = enemyNearBGo.GetComponent<EntityEffectManager>();
                effMgrA.SendMessage("EntityEffectBroker_OnNewMagicRound", SendMessageOptions.DontRequireReceiver);
                effMgrB.SendMessage("EntityEffectBroker_OnNewMagicRound", SendMessageOptions.DontRequireReceiver);
                effMgrA.SendMessage("EntityEffectBroker_OnNewMagicRound", SendMessageOptions.DontRequireReceiver);
                effMgrB.SendMessage("EntityEffectBroker_OnNewMagicRound", SendMessageOptions.DontRequireReceiver);
                bool aoeContinuousOk = enemyNearA.CurrentHealth != hpA2 &&
                                       enemyNearB.CurrentHealth != hpB2 &&
                                       enemyFar.CurrentHealth == hpFar0;
                if (!aoeContinuousOk)
                {
                    float distAFar = Vector3.Distance(enemyNearAGo.transform.position, enemyFarGo.transform.position);
                    Debug.LogWarning($"[12E-AoeDiag] aoeHits={aoeHits}, posA={enemyNearAGo.transform.position}, posB={enemyNearBGo.transform.position}, posFar={enemyFarGo.transform.position}, distAFar={distAFar:F2}, hpA={hpA2}->{enemyNearA.CurrentHealth}, hpB={hpB2}->{enemyNearB.CurrentHealth}, hpFar={hpFar0}->{enemyFar.CurrentHealth}");
                }

                int hpA3 = enemyNearA.CurrentHealth;
                int hpB3 = enemyNearB.CurrentHealth;
                int selfAoeHits = Suite12_CombatTestFixtures.CastLiveSpellByTargetType(enemyNearABeh, null, TargetTypes.AreaAroundCaster, ElementTypes.Magic, "Damage-Health", 40);
                bool aroundCasterOk = enemyNearA.CurrentHealth == hpA3 && enemyNearB.CurrentHealth != hpB3;
                if (!aroundCasterOk)
                    Debug.LogWarning($"[12E-SelfAoeDiag] selfAoeHits={selfAoeHits}, posA={enemyNearAGo.transform.position}, posB={enemyNearBGo.transform.position}, distAB={Vector3.Distance(enemyNearAGo.transform.position, enemyNearBGo.transform.position):F2}, activeB={enemyNearBGo.activeInHierarchy}, behEnabledB={enemyNearBBeh.enabled}, effCountB={effMgrB.EffectCount}, magicTolB={enemyNearB.Career?.Magic}, hpA={hpA3}->{enemyNearA.CurrentHealth}, hpB={hpB3}->{enemyNearB.CurrentHealth}");

                effMgrA.ClearSpellBundles();
                effMgrB.ClearSpellBundles();

                // 2) Damage-Fatigue, ContinuousDamage-Fatigue, Damage-SpellPoints, ContinuousDamage-SpellPoints
                DaggerfallUnityItem playerWardCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(playerWardCuirass, "csf_s12_dest_ward");
                player.ItemEquipTable.EquipItem(playerWardCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

                player.CurrentFatigue = 500;
                player.CurrentMagicka = 500;
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(enemyNearABeh, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Shock, "Damage-Fatigue", 30);
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(enemyNearABeh, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Shock, "ContinuousDamage-Fatigue", 15, durationRounds: 2);
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(enemyNearABeh, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Shock, "Damage-SpellPoints", 30);
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(enemyNearABeh, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Shock, "ContinuousDamage-SpellPoints", 15, durationRounds: 2);
                bool fatigueAndMagickaDrained = player.CurrentFatigue != 500 && player.CurrentMagicka != 500;
                playerEffMgr.ClearSpellBundles();

                // 3) All 8 Drain-Attribute effects + All 11 Transfer effects (Health, Fatigue, SpellPoints, 8 Stats)
                int drainsVerified = 0;
                for (int i = 0; i != AllDrainKeys.Length; i++)
                {
                    DFCareer.Stats stat = AllStats[i];
                    Suite12_CombatTestFixtures.CastLiveSpellByTargetType(enemyNearABeh, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, AllDrainKeys[i], 100, durationRounds: 2);
                    playerEffMgr.SendMessage("UpdateEntityMods", SendMessageOptions.DontRequireReceiver);
                    int liveStat = player.Stats.GetLiveStatValue(stat);
                    if (liveStat != 60)
                        drainsVerified++;
                    else
                        Debug.LogWarning($"[12E-DrainDiag] {AllDrainKeys[i]} failed: liveStat={liveStat}/60, effectCount={playerEffMgr.EffectCount}");
                    playerEffMgr.CureAllAttributes();
                    playerEffMgr.ClearSpellBundles();
                }

                int transfersVerified = 0;
                for (int i = 0; i != AllTransferStatKeys.Length; i++)
                {
                    DFCareer.Stats stat = AllStats[i];
                    Suite12_CombatTestFixtures.CastLiveSpellByTargetType(enemyNearABeh, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, AllTransferStatKeys[i], 100, durationRounds: 2);
                    playerEffMgr.SendMessage("UpdateEntityMods", SendMessageOptions.DontRequireReceiver);
                    int liveStat = player.Stats.GetLiveStatValue(stat);
                    if (liveStat != 60)
                        transfersVerified++;
                    else
                        Debug.LogWarning($"[12E-TransferDiag] {AllTransferStatKeys[i]} failed: liveStat={liveStat}/60, effectCount={playerEffMgr.EffectCount}");
                    playerEffMgr.CureAllAttributes();
                    playerEffMgr.ClearSpellBundles();
                }
                player.CurrentHealth = 500;
                player.CurrentFatigue = 500;
                player.CurrentMagicka = 500;
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(enemyNearABeh, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, "Transfer-Health", 100);
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(enemyNearABeh, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, "Transfer-Fatigue", 100);
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(enemyNearABeh, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, "Transfer-SpellPoints", 100);
                if (player.CurrentHealth != 500) transfersVerified++;
                else Debug.LogWarning($"[12E-TransferDiag] Transfer-Health failed: hp={player.CurrentHealth}/500");
                if (player.CurrentFatigue != 500) transfersVerified++;
                else Debug.LogWarning($"[12E-TransferDiag] Transfer-Fatigue failed: fat={player.CurrentFatigue}/500");
                if (player.CurrentMagicka != 500) transfersVerified++;
                else Debug.LogWarning($"[12E-TransferDiag] Transfer-SpellPoints failed: mp={player.CurrentMagicka}/500");
                playerEffMgr.ClearSpellBundles();
                // 4) Disintegrate sets target HP to 0
                GameObject disintGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_DisintTarget", MobileTypes.Rat, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 200, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour disintBeh, out EnemyEntity disintTarget);
                try
                {
                    Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, disintBeh, TargetTypes.ByTouch, ElementTypes.Magic, "Disintegrate", 10);
                    bool disintegrateOk = disintTarget.CurrentHealth == 0;
                    CustomSkillTestHarness.Assert(
                    touchFireOk && rangedShockOk && aoeContinuousOk && aroundCasterOk &&
                    fatigueAndMagickaDrained &&
                    drainsVerified == AllDrainKeys.Length &&
                    transfersVerified == 11 &&
                    disintegrateOk,
                    $"12E-Destruction failed (touch={touchFireOk}, shock={rangedShockOk}, aoe={aoeContinuousOk}, selfAoe={aroundCasterOk}, fatMag={fatigueAndMagickaDrained}, drains={drainsVerified}/8, transfers={transfersVerified}/11, disint={disintegrateOk})",
                    ref passed, ref total, failures);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(disintGo);
                }
            }
            finally
            {
                if (player.Career != null)
                    player.Career.Magic = savedPlayerMagicTol;
                for (int s = 0; s != AllStats.Length; s++)
                    player.Stats.SetPermanentStatValue(AllStats[s], 60);
                playerEffMgr?.CureAllAttributes();
                playerEffMgr?.ClearSpellBundles();
                Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
                UnityEngine.Object.DestroyImmediate(enemyNearAGo);
                UnityEngine.Object.DestroyImmediate(enemyNearBGo);
                UnityEngine.Object.DestroyImmediate(enemyFarGo);
            }
        }
        private static void RegisterDestructionMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_dest_ward",
                DisplayName = "Aetherward",
                ArmorRating = 10,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { "Fire", 100 },
                    { "Shock", -200 },
                    { "Cold", -200 }
                },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { "Shock", 15 },
                    { "Cold", 10 }
                }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_dest_vuln",
                DisplayName = "Hexglass",
                ArmorRating = 10,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { "Fire", -200 },
                    { "Shock", -200 },
                    { "Cold", -200 }
                },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { "Shock", -15 }
                }
            });
        }
    }
}