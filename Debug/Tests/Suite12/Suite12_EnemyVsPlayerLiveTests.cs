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
    internal static class Suite12_EnemyVsPlayerLiveTests
    {
        private const string MAT_EVP_WEP = "csf_s12_evp_wep";
        private const string MAT_EVP_ARMOR = "csf_s12_evp_armor";
        private const string MAT_EVP_SHIELD = "csf_s12_evp_shield";

        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12B] Running Enemy -> Player live combat matrix (Melee, Ranged, Multi-Attack, Stacking, Shields, Broken Armor)...");

            RegisterEnemyVsPlayerMaterials();
            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);

            player.MaxHealth = Math.Max(player.MaxHealth, 1000);
            player.CurrentHealth = 1000;

            DaggerfallUnityItem playerCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(playerCuirass, MAT_EVP_ARMOR);
            DaggerfallUnityItem playerGreaves = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Greaves, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(playerGreaves, MAT_EVP_ARMOR);
            DaggerfallUnityItem playerShield = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Tower_Shield, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(playerShield, MAT_EVP_SHIELD);
            DaggerfallUnityItem vanillaPlayerHelm = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Helm, ArmorMaterialTypes.Steel);

            DaggerfallUnityItem enemyCustomSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(enemyCustomSword, MAT_EVP_WEP);
            DaggerfallUnityItem enemyVanillaSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            DaggerfallUnityItem enemyVanillaHammer = ItemBuilder.CreateWeapon(Weapons.Warhammer, WeaponMaterialTypes.Iron);
            DaggerfallUnityItem enemyVanillaBow = ItemBuilder.CreateWeapon(Weapons.Long_Bow, WeaponMaterialTypes.Iron);

            GameObject knightGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_EvpKnight", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 300, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour knightBeh, out EnemyEntity knight);

            GameObject skeletonGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_EvpSkeleton", MobileTypes.SkeletalWarrior, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 300, new Vector3(0f, 0f, 4f),
                out DaggerfallEntityBehaviour skeletonBeh, out EnemyEntity skeleton);

            try
            {
                // Keep Knight's unarmed natural average at 0 so DFU never discards Long_Bow for HandToHand
                knight.SetEnemyCareer(new MobileEnemy
                {
                    ID = (int)MobileTypes.Knight,
                    MinMetalToHit = WeaponMaterialTypes.Iron,
                    MinHealth = 300,
                    MaxHealth = 300,
                    MinDamage = 0,
                    MaxDamage = 0,
                    Level = 5,
                    LootTableKey = string.Empty
                }, EntityTypes.EnemyClass);

                knight.Stats.SetPermanentStatValue(DFCareer.Stats.Strength, 60);
                knight.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
                knight.Skills.SetPermanentSkillValue(DFCareer.Skills.BluntWeapon, 100);
                knight.Skills.SetPermanentSkillValue(DFCareer.Skills.Archery, 100);
                knight.Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, 100);

                // Configure 3-slot natural multi-attack on SkeletalWarrior
                skeleton.SetEnemyCareer(new MobileEnemy
                {
                    ID = (int)MobileTypes.SkeletalWarrior,
                    MinMetalToHit = WeaponMaterialTypes.Iron,
                    MinHealth = 300,
                    MaxHealth = 300,
                    MinDamage = 14,
                    MaxDamage = 20,
                    MinDamage2 = 12,
                    MaxDamage2 = 16,
                    MinDamage3 = 10,
                    MaxDamage3 = 14,
                    Level = 5,
                    LootTableKey = string.Empty
                }, EntityTypes.EnemyMonster);

                // Equip Mixed Player Gear: Custom Cuirass + Custom Greaves + Custom Tower Shield + Vanilla Steel Helm
                player.ItemEquipTable.EquipItem(playerCuirass, alwaysEquip: true, playEquipSounds: false);
                player.ItemEquipTable.EquipItem(playerGreaves, alwaysEquip: true, playEquipSounds: false);
                player.ItemEquipTable.EquipItem(playerShield, alwaysEquip: true, playEquipSounds: false);
                player.ItemEquipTable.EquipItem(vanillaPlayerHelm, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

                // 1) Verify DefenseStackMode: PerPiece + Shield vs HighestOnly vs VanillaParity
                CustomMaterialDefinition armorDef = CustomMaterialRegistry.GetById(MAT_EVP_ARMOR);
                armorDef.DefenseStackMode = DefenseStackMode.PerPiece;
                // Chest: Cuirass (Flat 3 + Humanoid 4 + Slashing 5 = 12) + Greaves (12) + Shield (Flat 4, protects Chest) = 28 -> clamped at MaxStackBonus=20
                int drPerPieceWithShield = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, knight, (int)BodyParts.Chest, enemyVanillaSword);

                armorDef.DefenseStackMode = DefenseStackMode.HighestOnly;
                // HighestOnly across armor (12) + Shield (4) = 16
                int drHighestOnly = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, knight, (int)BodyParts.Chest, enemyVanillaSword);

                armorDef.DefenseStackMode = DefenseStackMode.VanillaParity;
                // VanillaParity: Chest piece (12) + Tower Shield protecting Chest (4) = 16;
                // Tower Shield protects all 7 body parts in DFU (4 on Head and 4 on Hands)
                int drVanillaParityChest = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, knight, (int)BodyParts.Chest, enemyVanillaSword);
                int drVanillaParityHead = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, knight, (int)BodyParts.Head, enemyVanillaSword);
                int drVanillaParityHands = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, knight, (int)BodyParts.Hands, enemyVanillaSword);

                bool stackModesOk = drPerPieceWithShield == 24 &&
                                    drHighestOnly == 16 &&
                                    drVanillaParityChest == 16 &&
                                    drVanillaParityHead == 4 &&
                                    drVanillaParityHands == 4;

                // 2) Live Combat: Custom Enemy Weapon, Vanilla Sword, Vanilla Warhammer (Blunt vuln), Vanilla Bow, and 3-Slot Monster Attack vs Player Custom Armor
                Suite12_CombatTestFixtures.SetPermissiveHitAc(player);

                int hp0 = player.CurrentHealth;
                int dmgCustomWep = Suite12_CombatTestFixtures.ExecuteLiveSwing(knight, player.EntityBehaviour, enemyCustomSword);
                int hp1 = player.CurrentHealth;
                int dmgVanillaSword = Suite12_CombatTestFixtures.ExecuteLiveSwing(knight, player.EntityBehaviour, enemyVanillaSword);
                int hp2 = player.CurrentHealth;
                int dmgVanillaHammer = Suite12_CombatTestFixtures.ExecuteLiveSwing(knight, player.EntityBehaviour, enemyVanillaHammer);
                int hp3 = player.CurrentHealth;
                // Long_Bow deals 4-18 raw damage; use HighestOnly (11 DR) and full bow draw (1000ms) for RoleplayRealism Advanced Archery compatibility
                armorDef.DefenseStackMode = DefenseStackMode.HighestOnly;
                knight.ItemEquipTable.EquipItem(enemyVanillaBow, alwaysEquip: true, playEquipSounds: false);
                int dmgVanillaBow = Suite12_CombatTestFixtures.ExecuteLiveSwing(knight, player.EntityBehaviour, enemyVanillaBow, isBackstab: false, weaponAnimTime: 1000);
                knight.ItemEquipTable.UnequipItem(enemyVanillaBow);
                armorDef.DefenseStackMode = DefenseStackMode.PerPiece;
                int hp4 = player.CurrentHealth;
                int dmgMonsterMulti = Suite12_CombatTestFixtures.ExecuteLiveSwing(skeleton, player.EntityBehaviour, null);

                bool liveEvpHitsOk = dmgCustomWep > 0 && hp1 == hp0 - dmgCustomWep &&
                                     dmgVanillaSword > 0 && hp2 == hp1 - dmgVanillaSword &&
                                     dmgVanillaHammer > 0 && hp3 == hp2 - dmgVanillaHammer &&
                                     dmgVanillaBow > 0 && hp4 == hp3 - dmgVanillaBow &&
                                     dmgMonsterMulti > 0 && player.CurrentHealth == hp4 - dmgMonsterMulti;

                // 3) Breaking all player custom armor & shield mid-fight suspends all custom DR immediately
                playerCuirass.currentCondition = 0;
                playerGreaves.currentCondition = 0;
                playerShield.currentCondition = 0;
                int drAfterAllBroken = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, knight, (int)BodyParts.Chest, enemyVanillaSword);

                // 4) Pure Vanilla Player vs Custom Enemy Weapon & Pure Vanilla Enemy Weapon
                Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
                player.ItemEquipTable.EquipItem(vanillaPlayerHelm, alwaysEquip: true, playEquipSounds: false);
                Suite12_CombatTestFixtures.SetPermissiveHitAc(player);

                int hp5 = player.CurrentHealth;
                int dmgCustomVsVanillaPlayer = Suite12_CombatTestFixtures.ExecuteLiveSwing(knight, player.EntityBehaviour, enemyCustomSword);
                int hp6 = player.CurrentHealth;
                int dmgVanillaVsVanillaPlayer = Suite12_CombatTestFixtures.ExecuteLiveSwing(knight, player.EntityBehaviour, enemyVanillaSword);
                bool vanillaPlayerOk = dmgCustomVsVanillaPlayer > 0 &&
                                       dmgVanillaVsVanillaPlayer > 0 &&
                                       player.CurrentHealth == hp5 - dmgCustomVsVanillaPlayer - dmgVanillaVsVanillaPlayer &&
                                       drAfterAllBroken == 0;

                CustomSkillTestHarness.Assert(
                    stackModesOk && liveEvpHitsOk && vanillaPlayerOk,
                    $"12B: Enemy->Player live combat failed (stacks={stackModesOk} [{drPerPieceWithShield}/{drHighestOnly}/{drVanillaParityChest}/{drVanillaParityHead}/{drVanillaParityHands}], hits={liveEvpHitsOk} [{dmgCustomWep}/{dmgVanillaSword}/{dmgVanillaHammer}/{dmgVanillaBow}/{dmgMonsterMulti}], vanPlayer={vanillaPlayerOk}, brkDr={drAfterAllBroken})",
                    ref passed, ref total, failures);
            }
            finally
            {
                Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
                UnityEngine.Object.DestroyImmediate(knightGo);
                UnityEngine.Object.DestroyImmediate(skeletonGo);
            }
        }
        private static void RegisterEnemyVsPlayerMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_EVP_WEP,
                DisplayName = "Reaversteel",
                EquivalentTier = WeaponMaterialTypes.Ebony,
                DamageModifier = 7,
                ToHitModifier = 100,
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.TARGET_HUMANOID, 6 }
                }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_EVP_ARMOR,
                DisplayName = "Aegisplate",
                ArmorRating = 12,
                FlatDamageReduction = 3,
                DefenseStackMode = DefenseStackMode.PerPiece,
                MaxStackBonus = 20,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.TARGET_HUMANOID, 4 },
                    { MonsterGroupNames.UNDEAD, 5 }
                },
                DamageReductionVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.WEAPON_SLASHING, 5 },
                    { CombatDomainKeys.WEAPON_BLUNT, -6 },
                    { CombatDomainKeys.WEAPON_UNARMED, 4 }
                }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_EVP_SHIELD,
                DisplayName = "Bulwarkite",
                ArmorRating = 6,
                FlatDamageReduction = 4,
                DefenseStackMode = DefenseStackMode.PerPiece,
                MaxStackBonus = 20
            });
        }
    }
}