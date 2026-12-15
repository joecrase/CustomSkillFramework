using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 12C: Live Enemy-versus-Enemy combat and spawned enemy equipment verification
    /// covering All-Custom, Mixed, and All-Vanilla enemy armor sync, player HUD/skill anti-leak
    /// isolation during NPC-on-NPC combat, and natural DFU enemy spawn equipment conversion.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 12C.1   | All-Custom, Mixed &amp; All-Vanilla EvE melee/bow/monster | AC syncs per loadout; live hits land; 0 player leak
    /// 12C.2   | Natural DFU enemy spawn with high-weight custom mat   | OnLootSpawned converts spawned equipped gear
    /// </code>
    /// </remarks>
    internal static class Suite12_EnemyVsEnemyAndSpawnLiveTests
    {
        private const string LEAK_SKILL_ID = "CSF.S12.EveLeakGuard";
        private const string MAT_EVE_WEP = "csf_s12_eve_wep";
        private const string MAT_EVE_ARMOR = "csf_s12_eve_armor";
        private const string MAT_EVE_NATURAL_SPAWN = "csf_s12_eve_natural_spawn";

        /// <summary>
        /// Executes all Section 12C live Enemy-versus-Enemy and spawned equipment checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12C] Running Enemy -> Enemy & Spawned Equipment (All-Custom, All-Vanilla, Mixed) live tests...");

            RegisterEnemyVsEnemyMaterials();
            VerifyEnemyVsEnemyAndLoadouts(ref passed, ref total, failures);
            VerifyNaturalSpawnEquipmentConversion(ref passed, ref total, failures);
        }

        /// <summary>
        /// Test 12C.1: Verifies All-Custom, Mixed, and All-Vanilla enemy armor syncing,
        /// live Enemy-versus-Enemy melee/ranged/monster combat, and zero bleed into player
        /// HUD snapshots or <c>OnMaterialHit</c> skill progression.
        /// </summary>
        private static void VerifyEnemyVsEnemyAndLoadouts(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillRegistry.Unregister(LEAK_SKILL_ID);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, LEAK_SKILL_ID },
                { SkillDefinitionKeys.DISPLAY_NAME, "S12 EvE Leak Guard" },
                { SkillDefinitionKeys.GOVERNING_STAT, "Agility" },
                {
                    SkillDefinitionKeys.TRIGGERS, new List<Dictionary<string, object>>
                    {
                        new Dictionary<string, object> { { SkillDefinitionKeys.EVENT_KEY, CombatDomainKeys.EVENT_ON_MATERIAL_HIT }, { SkillDefinitionKeys.FLAT_AMOUNT, 5 } },
                        new Dictionary<string, object> { { SkillDefinitionKeys.EVENT_KEY, $"{CombatDomainKeys.EVENT_ON_MATERIAL_HIT}:{MAT_EVE_WEP}" }, { SkillDefinitionKeys.FLAT_AMOUNT, 5 } }
                    }
                }
            }, out bool _);

            CombatToHitHudOverlay.ResetLastAttackForTest();
            CombatIncomingHudOverlay.ResetLastEnemyAttackForTest();

            GameObject humAttGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_EveHumAtt", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 300, new Vector3(0f, 0f, 5f),
                out DaggerfallEntityBehaviour _, out EnemyEntity humAtt);

            GameObject humDefGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_EveHumDef", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 800, new Vector3(0f, 0f, 6f),
                out DaggerfallEntityBehaviour humDefBeh, out EnemyEntity humDef);

            GameObject monAttGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_EveMonAtt", MobileTypes.SkeletalWarrior, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 300, new Vector3(0f, 0f, 7f),
                out DaggerfallEntityBehaviour _, out EnemyEntity monAtt);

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
                CustomMaterialRegistry.ApplyMaterial(customSword, MAT_EVE_WEP);
                DaggerfallUnityItem customBow = ItemBuilder.CreateWeapon(Weapons.Long_Bow, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(customBow, MAT_EVE_WEP);
                DaggerfallUnityItem vanillaSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                DaggerfallUnityItem vanillaHammer = ItemBuilder.CreateWeapon(Weapons.Warhammer, WeaponMaterialTypes.Iron);

                // Loadout A: ALL-CUSTOM Equipment
                humDef.ItemEquipTable.Clear();
                DaggerfallUnityItem customCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(customCuirass, MAT_EVE_ARMOR);
                DaggerfallUnityItem customGreaves = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Greaves, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(customGreaves, MAT_EVE_ARMOR);
                DaggerfallUnityItem customHelm = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Helm, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(customHelm, MAT_EVE_ARMOR);

                for (int i = 0; i != humDef.ArmorValues.Length; i++)
                    humDef.ArmorValues[i] = 60;
                int preSyncChestAc = humDef.ArmorValues[(int)BodyParts.Chest];
                humDef.ItemEquipTable.EquipItem(customCuirass, alwaysEquip: true, playEquipSounds: false);
                humDef.ItemEquipTable.EquipItem(customGreaves, alwaysEquip: true, playEquipSounds: false);
                humDef.ItemEquipTable.EquipItem(customHelm, alwaysEquip: true, playEquipSounds: false);
                humDef.ItemEquipTable.EquipItem(customSword, alwaysEquip: true, playEquipSounds: false);
                bool allCustomSynced = CustomMaterialEntityArmorSync.SyncEnemyArmorValues(humDef) &&
                                       humDef.ArmorValues[(int)BodyParts.Chest] == preSyncChestAc - (10 * 5);

                // Loadout B: MIXED Equipment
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

                Suite12_CombatTestFixtures.SetPermissiveHitAc(humDef);

                int hp0 = humDef.CurrentHealth;
                int dmgCustomVsMixedMelee = Suite12_CombatTestFixtures.ExecuteLiveSwing(humAtt, humDefBeh, customSword);
                int hp1 = humDef.CurrentHealth;
                int dmgCustomVsMixedBow = Suite12_CombatTestFixtures.ExecuteLiveSwing(humAtt, humDefBeh, customBow);
                int hp2 = humDef.CurrentHealth;
                int dmgVanillaHammerVsMixed = Suite12_CombatTestFixtures.ExecuteLiveSwing(humAtt, humDefBeh, vanillaHammer);
                int hp3 = humDef.CurrentHealth;
                int dmgMonsterVsMixed = Suite12_CombatTestFixtures.ExecuteLiveSwing(monAtt, humDefBeh, null);

                // Loadout C: ALL-VANILLA Equipment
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

                int leakedUses = CustomSkillRegistry.ActiveStates.TryGetValue(LEAK_SKILL_ID, out CustomSkillState st) ? st.Uses : 0;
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

                if (!allCombosOk)
                    Debug.LogWarning($"[12C.1-Diag] EvE loadout matrix failed: allCust={allCustomSynced}, mix={mixedSynced}, allVan={allVanillaNoCustom}, noLeak={noPlayerLeak} (uses={leakedUses})");

                CustomSkillTestHarness.Assert(
                    allCombosOk,
                    $"12C.1: Enemy->Enemy / Spawn loadout matrix failed (allCust={allCustomSynced}, mix={mixedSynced}, allVan={allVanillaNoCustom}, noLeak={noPlayerLeak})",
ref passed, ref total, failures);
            }
            finally
            {
                CustomSkillRegistry.Unregister(LEAK_SKILL_ID);
                CombatToHitHudOverlay.ResetLastAttackForTest();
                CombatIncomingHudOverlay.ResetLastEnemyAttackForTest();
                UnityEngine.Object.DestroyImmediate(humAttGo);
                UnityEngine.Object.DestroyImmediate(humDefGo);
                UnityEngine.Object.DestroyImmediate(monAttGo);
            }
        }
        /// <summary>
        /// Test 12C.2: Verifies that spawning an authentic DFU enemy prefab via
        /// <see cref="GameObjectHelper.CreateEnemy"/> triggers <c>OnLootSpawned</c> and converts
        /// spawned equipped gear into high-weight eligible custom materials.
        /// </summary>
        private static void VerifyNaturalSpawnEquipmentConversion(ref int passed, ref int total, List<string> failures)
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_EVE_NATURAL_SPAWN,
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
                out DaggerfallEntityBehaviour _, out EnemyEntity naturalKnight);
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
                if (naturalCustomEquippedCount == 0)
                    Debug.LogWarning("[12C.2-Diag] Natural DFU enemy spawn equipped 0 custom items via OnLootSpawned.");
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

        /// <summary>
        /// Registers the temporary custom weapon (<c>Dusksteel</c>) and armor (<c>Ironbark</c>)
        /// materials exercised across Section 12C.
        /// </summary>
        private static void RegisterEnemyVsEnemyMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_EVE_WEP,
                DisplayName = "Dusksteel",
                EquivalentTier = WeaponMaterialTypes.Ebony,
                DamageModifier = 6,
                ToHitModifier = 100,
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.TARGET_HUMANOID, 5 }
                }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_EVE_ARMOR,
                DisplayName = "Ironbark",
                ArmorRating = 10,
                FlatDamageReduction = 3,
                DefenseStackMode = DefenseStackMode.VanillaParity,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.TARGET_HUMANOID, 3 }
                },
                DamageReductionVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.WEAPON_SLASHING, 4 },
                    { CombatDomainKeys.WEAPON_BLUNT, -5 }
                }
            });
        }
    }
}