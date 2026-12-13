using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using UnityEngine;

namespace CustomSkillFramework
{
    internal static class Suite12_EnemyVsEnemyAndSpawnLiveTests
    {
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12C] Running Enemy -> Enemy & Spawned Equipment (All-Custom, All-Vanilla, Mixed) live tests...");

            RegisterEnemyVsEnemyMaterials();

            const string leakSkillId = "CSF.S12.EveLeakGuard";
            CustomSkillRegistry.Unregister(leakSkillId);
            CustomSkillTestHarness.SendModMessageSync("RegisterSkill", new Dictionary<string, object>
            {
                { "SkillId", leakSkillId },
                { "DisplayName", "S12 EvE Leak Guard" },
                { "GoverningStat", "Agility" },
                {
                    "Triggers", new List<Dictionary<string, object>>
                    {
                        new Dictionary<string, object> { { "EventKey", "OnMaterialHit" }, { "FlatAmount", 5 } },
                        new Dictionary<string, object> { { "EventKey", "OnMaterialHit:csf_s12_eve_wep" }, { "FlatAmount", 5 } }
                    }
                }
            }, out bool _);

            CombatToHitHudOverlay.ResetLastAttackForTest();
            CombatIncomingHudOverlay.ResetLastEnemyAttackForTest();

            GameObject humAttGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_EveHumAtt", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 300, new Vector3(0f, 0f, 5f),
                out DaggerfallEntityBehaviour humAttBeh, out EnemyEntity humAtt);

            GameObject humDefGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_EveHumDef", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 800, new Vector3(0f, 0f, 6f),
                out DaggerfallEntityBehaviour humDefBeh, out EnemyEntity humDef);

            GameObject monAttGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_EveMonAtt", MobileTypes.SkeletalWarrior, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 300, new Vector3(0f, 0f, 7f),
                out DaggerfallEntityBehaviour monAttBeh, out EnemyEntity monAtt);

            try
            {
                humAtt.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
                humAtt.Skills.SetPermanentSkillValue(DFCareer.Skills.BluntWeapon, 100);
                humAtt.Skills.SetPermanentSkillValue(DFCareer.Skills.Archery, 100);
                humAtt.Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, 100);

                monAtt.SetEnemyCareer(new MobileEnemy
                {
                    ID = (int)MobileTypes.SkeletalWarrior,
                    MinMetalToHit = WeaponMaterialTypes.Iron,
                    MinHealth = 300,
                    MaxHealth = 300,
                    MinDamage = 12,
                    MaxDamage = 18,
                    MinDamage2 = 10,
                    MaxDamage2 = 15,
                    Level = 5,
                    LootTableKey = string.Empty
                }, EntityTypes.EnemyMonster);

                DaggerfallUnityItem customSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(customSword, "csf_s12_eve_wep");
                DaggerfallUnityItem customBow = ItemBuilder.CreateWeapon(Weapons.Long_Bow, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(customBow, "csf_s12_eve_wep");
                DaggerfallUnityItem vanillaSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                DaggerfallUnityItem vanillaHammer = ItemBuilder.CreateWeapon(Weapons.Warhammer, WeaponMaterialTypes.Iron);

                // 1) Spawned Enemy Loadout A: ALL-CUSTOM Equipment (Cuirass + Greaves + Helm + Sword)
                humDef.ItemEquipTable.Clear();
                DaggerfallUnityItem customCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(customCuirass, "csf_s12_eve_armor");
                DaggerfallUnityItem customGreaves = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Greaves, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(customGreaves, "csf_s12_eve_armor");
                DaggerfallUnityItem customHelm = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Helm, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(customHelm, "csf_s12_eve_armor");

                for (int i = 0; i != humDef.ArmorValues.Length; i++)
                    humDef.ArmorValues[i] = 60;
                int preSyncChestAc = humDef.ArmorValues[(int)BodyParts.Chest];
                humDef.ItemEquipTable.EquipItem(customCuirass, alwaysEquip: true, playEquipSounds: false);
                humDef.ItemEquipTable.EquipItem(customGreaves, alwaysEquip: true, playEquipSounds: false);
                humDef.ItemEquipTable.EquipItem(customHelm, alwaysEquip: true, playEquipSounds: false);
                humDef.ItemEquipTable.EquipItem(customSword, alwaysEquip: true, playEquipSounds: false);
                bool allCustomSynced = CustomMaterialEntityArmorSync.SyncEnemyArmorValues(humDef) &&
                                       humDef.ArmorValues[(int)BodyParts.Chest] == preSyncChestAc - (10 * 5);

                // 2) Spawned Enemy Loadout B: MIXED Equipment (Custom Cuirass on Chest + Vanilla Steel Greaves on Legs + Custom Sword)
                humDef.ItemEquipTable.Clear();
                for (int i = 0; i != humDef.ArmorValues.Length; i++)
                    humDef.ArmorValues[i] = 60;
                DaggerfallUnityItem vanillaGreaves = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Greaves, ArmorMaterialTypes.Steel);
                humDef.ItemEquipTable.EquipItem(customCuirass, alwaysEquip: true, playEquipSounds: false);
                humDef.ItemEquipTable.EquipItem(vanillaGreaves, alwaysEquip: true, playEquipSounds: false);
                humDef.ItemEquipTable.EquipItem(customSword, alwaysEquip: true, playEquipSounds: false);
                bool mixedSynced = CustomMaterialEntityArmorSync.SyncEnemyArmorValues(humDef) &&
                                   humDef.ArmorValues[(int)BodyParts.Chest] == 60 - (10 * 5) &&
                                   humDef.ArmorValues[(int)BodyParts.Legs] == 60;

                // Execute Live Enemy -> Enemy Combat across Custom x Custom, Vanilla x Custom, Monster x Custom, Custom x Vanilla, Vanilla x Vanilla
                Suite12_CombatTestFixtures.SetPermissiveHitAc(humDef);

                int hp0 = humDef.CurrentHealth;
                int dmgCustomVsMixedMelee = Suite12_CombatTestFixtures.ExecuteLiveSwing(humAtt, humDefBeh, customSword);
                int hp1 = humDef.CurrentHealth;
                int dmgCustomVsMixedBow = Suite12_CombatTestFixtures.ExecuteLiveSwing(humAtt, humDefBeh, customBow);
                int hp2 = humDef.CurrentHealth;
                int dmgVanillaHammerVsMixed = Suite12_CombatTestFixtures.ExecuteLiveSwing(humAtt, humDefBeh, vanillaHammer);
                int hp3 = humDef.CurrentHealth;
                int dmgMonsterVsMixed = Suite12_CombatTestFixtures.ExecuteLiveSwing(monAtt, humDefBeh, null);

                // 3) Spawned Enemy Loadout C: ALL-VANILLA Equipment
                humDef.ItemEquipTable.Clear();
                for (int i = 0; i != humDef.ArmorValues.Length; i++)
                    humDef.ArmorValues[i] = 60;
                DaggerfallUnityItem vanillaCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Steel);
                humDef.ItemEquipTable.EquipItem(vanillaCuirass, alwaysEquip: true, playEquipSounds: false);
                humDef.ItemEquipTable.EquipItem(vanillaGreaves, alwaysEquip: true, playEquipSounds: false);
                bool allVanillaNoCustom = !CustomMaterialEntityArmorSync.SyncEnemyArmorValues(humDef) &&
                                          humDef.ArmorValues[(int)BodyParts.Chest] == 60;

                Suite12_CombatTestFixtures.SetPermissiveHitAc(humDef);
                int hp4 = humDef.CurrentHealth;
                int dmgCustomVsVanilla = Suite12_CombatTestFixtures.ExecuteLiveSwing(humAtt, humDefBeh, customSword);
                int hp5 = humDef.CurrentHealth;
                int dmgVanillaVsVanilla = Suite12_CombatTestFixtures.ExecuteLiveSwing(humAtt, humDefBeh, vanillaSword);

                int leakedUses = CustomSkillRegistry.ActiveStates.TryGetValue(leakSkillId, out CustomSkillState st) ? st.Uses : 0;
                bool noPlayerLeak = !CombatToHitHudOverlay.GetLastAttackSnapshotForTest().HasAttack &&
                                    !CombatIncomingHudOverlay.GetLastEnemyAttackSnapshotForTest().HasAttack &&
                                    leakedUses == 0;

                bool allCombosOk = allCustomSynced && mixedSynced && allVanillaNoCustom &&
                                   dmgCustomVsMixedMelee > 0 && hp1 == hp0 - dmgCustomVsMixedMelee &&
                                   dmgCustomVsMixedBow > 0 && hp2 == hp1 - dmgCustomVsMixedBow &&
                                   dmgVanillaHammerVsMixed > 0 && hp3 == hp2 - dmgVanillaHammerVsMixed &&
                                   dmgMonsterVsMixed > 0 && hp4 == hp3 - dmgMonsterVsMixed &&
dmgCustomVsVanilla > 0 && hp5 == hp4 - dmgCustomVsVanilla &&
dmgVanillaVsVanilla > 0 && humDef.CurrentHealth == hp5 - dmgVanillaVsVanilla &&
noPlayerLeak;
                CustomSkillTestHarness.Assert(
                allCombosOk,
                $"12C.1: Enemy->Enemy / Spawn loadout matrix failed (allCust={allCustomSynced}, mix={mixedSynced}, allVan={allVanillaNoCustom}, noLeak={noPlayerLeak})",
                ref passed, ref total, failures);

                // 4) Natural Real DFU Spawn Equipment Conversion via GameObjectHelper.CreateEnemy -> SetEnemyEquipment -> OnLootSpawned
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = "csf_s12_eve_natural_spawn",
                    DisplayName = "Spawnforged",
                    ArmorRating = 8,
                    DamageModifier = 5,
                    DropWeight = 100000f,
                    AllowLoot = true,
                    MinPlayerLevel = 1
                });
                CustomMaterialLootHook.ClearProcessedCache();

                GameObject naturalKnightGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                    "CSF_S12_NaturalSpawnKnight", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 400, new Vector3(0f, 0f, 8f),
                    out DaggerfallEntityBehaviour naturalKnightBeh, out EnemyEntity naturalKnight);
                try
                {
                    int naturalCustomEquippedCount = 0;
                    DaggerfallUnityItem[] naturalEquip = naturalKnight.ItemEquipTable?.EquipTable;
                    if (naturalEquip != null)
                    {
                        for (int eqIdx = 0; eqIdx != naturalEquip.Length; eqIdx++)
                        {
                            DaggerfallUnityItem eq = naturalEquip[eqIdx];
                            if (eq != null && CustomMaterialRegistry.GetMaterialForItem(eq) != null)
                                naturalCustomEquippedCount++;
                        }
                    }

                    CustomSkillTestHarness.Assert(
                        naturalCustomEquippedCount != 0,
                        $"12C.2: Natural DFU enemy spawn (GameObjectHelper.CreateEnemy) failed to convert spawned enemy equipment via OnLootSpawned (convertedEquipped={naturalCustomEquippedCount})",
                        ref passed, ref total, failures);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(naturalKnightGo);
                    CustomMaterialLootHook.ClearProcessedCache();
                }
            }
            finally
            {
                CustomSkillRegistry.Unregister(leakSkillId);
                CombatToHitHudOverlay.ResetLastAttackForTest();
                CombatIncomingHudOverlay.ResetLastEnemyAttackForTest();
                UnityEngine.Object.DestroyImmediate(humAttGo);
                UnityEngine.Object.DestroyImmediate(humDefGo);
                UnityEngine.Object.DestroyImmediate(monAttGo);
            }
        }
        private static void RegisterEnemyVsEnemyMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_eve_wep",
                DisplayName = "Dusksteel",
                EquivalentTier = WeaponMaterialTypes.Ebony,
                DamageModifier = 6,
                ToHitModifier = 100,
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
{
{ "Humanoid", 5 }
}
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_eve_armor",
                DisplayName = "Ironbark",
                ArmorRating = 10,
                FlatDamageReduction = 3,
                DefenseStackMode = DefenseStackMode.VanillaParity,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
{
{ "Humanoid", 3 }
},
                DamageReductionVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
{
{ "Slashing", 4 },
{ "Blunt", -5 }
}
            });
        }
    }
}