using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 12C: Live Enemy-versus-Enemy combat verification covering All-Custom, Mixed,
    /// and All-Vanilla enemy armor syncing, melee/ranged/monster combat, and player HUD/skill
    /// anti-leak isolation during NPC-on-NPC fights.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 12C.1   | All-Custom, Mixed &amp; All-Vanilla EvE melee/bow/monster | AC syncs per loadout; live hits land; 0 player leak
    /// </code>
    /// </remarks>
    internal static class Suite12_EnemyVsEnemyLiveTests
    {
        private const string LEAK_SKILL_ID = "CSF.S12.EveLeakGuard";

        /// <summary>
        /// Executes all Section 12C live Enemy-versus-Enemy combat checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12C] Running Enemy -> Enemy live combat & anti-leak tests...");

            Suite12_MaterialCatalog.RegisterEnemyVsEnemyMaterials();
            LiveCombatAssertionHelpers.RegisterTestSkillWithTriggers(
                LEAK_SKILL_ID,
                "S12 EvE Leak Guard",
                "Agility",
                (CombatDomainKeys.EVENT_ON_MATERIAL_HIT, 5),
                ($"{CombatDomainKeys.EVENT_ON_MATERIAL_HIT}:{Suite12_MaterialCatalog.MAT_EVE_WEP}", 5));

            CombatToHitHudOverlay.ResetLastAttackForTest();
            CombatIncomingHudOverlay.ResetLastEnemyAttackForTest();

            GameObject humAttGo = LiveCombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_EveHumAtt", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 300, new Vector3(0f, 0f, 5f),
                out DaggerfallEntityBehaviour _, out EnemyEntity humAtt);
            GameObject humDefGo = LiveCombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_EveHumDef", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 800, new Vector3(0f, 0f, 6f),
                out DaggerfallEntityBehaviour humDefBeh, out EnemyEntity humDef);
            GameObject monAttGo = LiveCombatTestFixtures.CreateLiveEnemy(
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

                DaggerfallUnityItem customSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite12_MaterialCatalog.MAT_EVE_WEP);
                DaggerfallUnityItem customBow = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Long_Bow, Suite12_MaterialCatalog.MAT_EVE_WEP);
                DaggerfallUnityItem vanillaSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                DaggerfallUnityItem vanillaHammer = ItemBuilder.CreateWeapon(Weapons.Warhammer, WeaponMaterialTypes.Iron);

                DaggerfallUnityItem customCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite12_MaterialCatalog.MAT_EVE_ARMOR);
                DaggerfallUnityItem customGreaves = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Greaves, Suite12_MaterialCatalog.MAT_EVE_ARMOR);
                DaggerfallUnityItem customHelm = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Helm, Suite12_MaterialCatalog.MAT_EVE_ARMOR);
                DaggerfallUnityItem vanillaGreaves = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Greaves, ArmorMaterialTypes.Steel);
                DaggerfallUnityItem vanillaCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Steel);

                // Loadout A: All-Custom
                humDef.ItemEquipTable.Clear();
                LiveCombatTestFixtures.SetUniformArmorValues(humDef, 60);
                humDef.ItemEquipTable.EquipItem(customCuirass, alwaysEquip: true, playEquipSounds: false);
                humDef.ItemEquipTable.EquipItem(customGreaves, alwaysEquip: true, playEquipSounds: false);
                humDef.ItemEquipTable.EquipItem(customHelm, alwaysEquip: true, playEquipSounds: false);
                humDef.ItemEquipTable.EquipItem(customSword, alwaysEquip: true, playEquipSounds: false);
                bool allCustomSynced = CustomMaterialEntityArmorSync.SyncEnemyArmorValues(humDef) &&
                                       humDef.ArmorValues[(int)BodyParts.Chest] == 60 - (10 * 5);

                // Loadout B: Mixed
                humDef.ItemEquipTable.Clear();
                LiveCombatTestFixtures.SetUniformArmorValues(humDef, 60);
                humDef.ItemEquipTable.EquipItem(customCuirass, alwaysEquip: true, playEquipSounds: false);
                humDef.ItemEquipTable.EquipItem(vanillaGreaves, alwaysEquip: true, playEquipSounds: false);
                humDef.ItemEquipTable.EquipItem(customSword, alwaysEquip: true, playEquipSounds: false);
                bool mixedSynced = CustomMaterialEntityArmorSync.SyncEnemyArmorValues(humDef) &&
                                   humDef.ArmorValues[(int)BodyParts.Chest] == 60 - (10 * 5) &&
                                   humDef.ArmorValues[(int)BodyParts.Legs] == 60;

                LiveCombatTestFixtures.SetPermissiveHitAc(humDef);
                int hp0 = humDef.CurrentHealth;
                int dmgCustomMelee = LiveCombatTestFixtures.ExecuteLiveSwing(humAtt, humDefBeh, customSword);
                int hp1 = humDef.CurrentHealth;
                int dmgCustomBow = LiveCombatTestFixtures.ExecuteLiveSwing(humAtt, humDefBeh, customBow);
                int hp2 = humDef.CurrentHealth;
                int dmgVanillaHammer = LiveCombatTestFixtures.ExecuteLiveSwing(humAtt, humDefBeh, vanillaHammer);
                int hp3 = humDef.CurrentHealth;
                int dmgMonster = LiveCombatTestFixtures.ExecuteLiveSwing(monAtt, humDefBeh, null);

                // Loadout C: All-Vanilla
                humDef.ItemEquipTable.Clear();
                LiveCombatTestFixtures.SetUniformArmorValues(humDef, 60);
                humDef.ItemEquipTable.EquipItem(vanillaCuirass, alwaysEquip: true, playEquipSounds: false);
                humDef.ItemEquipTable.EquipItem(vanillaGreaves, alwaysEquip: true, playEquipSounds: false);
                bool allVanillaNoCustom = !CustomMaterialEntityArmorSync.SyncEnemyArmorValues(humDef) &&
                                          humDef.ArmorValues[(int)BodyParts.Chest] == 60;

                LiveCombatTestFixtures.SetPermissiveHitAc(humDef);
                int hp4 = humDef.CurrentHealth;
                int dmgCustomVsVan = LiveCombatTestFixtures.ExecuteLiveSwing(humAtt, humDefBeh, customSword);
                int hp5 = humDef.CurrentHealth;
                int dmgVanVsVan = LiveCombatTestFixtures.ExecuteLiveSwing(humAtt, humDefBeh, vanillaSword);

                int leakedUses = CustomSkillRegistry.ActiveStates.TryGetValue(LEAK_SKILL_ID, out CustomSkillState st) ? st.Uses : 0;
                bool noPlayerLeak = !CombatToHitHudOverlay.GetLastAttackSnapshotForTest().HasAttack &&
                                    !CombatIncomingHudOverlay.GetLastEnemyAttackSnapshotForTest().HasAttack &&
                                    leakedUses == 0;

                bool allOk = allCustomSynced && mixedSynced && allVanillaNoCustom &&
                             dmgCustomMelee > 0 && hp1 == hp0 - dmgCustomMelee &&
                             dmgCustomBow > 0 && hp2 == hp1 - dmgCustomBow &&
                             dmgVanillaHammer > 0 && hp3 == hp2 - dmgVanillaHammer &&
                             dmgMonster > 0 && hp4 == hp3 - dmgMonster &&
                             dmgCustomVsVan > 0 && hp5 == hp4 - dmgCustomVsVan &&
                             dmgVanVsVan > 0 && humDef.CurrentHealth == hp5 - dmgVanVsVan &&
                             noPlayerLeak;

                if (!allOk)
                    Debug.LogWarning($"[12C.1-Diag] EvE loadout matrix failed: allCust={allCustomSynced}, mix={mixedSynced}, allVan={allVanillaNoCustom}, chestAc={humDef.ArmorValues[(int)BodyParts.Chest]}, legsAc={humDef.ArmorValues[(int)BodyParts.Legs]}, dmgs=[melee={dmgCustomMelee}, bow={dmgCustomBow}, hammer={dmgVanillaHammer}, mon={dmgMonster}, custVsVan={dmgCustomVsVan}, vanVsVan={dmgVanVsVan}], noLeak={noPlayerLeak} (uses={leakedUses})");

                CustomSkillTestHarness.Assert(
                    allOk,
                    $"12C.1: Enemy->Enemy loadout matrix failed (allCust={allCustomSynced}, mix={mixedSynced}, allVan={allVanillaNoCustom}, dmgs=[{dmgCustomMelee},{dmgCustomBow},{dmgVanillaHammer},{dmgMonster},{dmgCustomVsVan},{dmgVanVsVan}], noLeak={noPlayerLeak})",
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
    }
}