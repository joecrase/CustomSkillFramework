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
    /// Section 12B: Live Enemy-versus-Player physical combat verification covering
    /// armor defense stacking modes (<see cref="DefenseStackMode.PerPiece"/>,
    /// <see cref="DefenseStackMode.HighestOnly"/>, <see cref="DefenseStackMode.VanillaParity"/>),
    /// Tower Shield multi-body-part protection, live melee/ranged/multi-attack swings,
    /// mid-fight armor breakage, and pure vanilla player fallback behavior.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 12B.1   | PerPiece, HighestOnly &amp; VanillaParity + Tower Shield  | DR sums/caps per mode; Tower Shield protects all 7 parts
    /// 12B.2   | Custom weapon, sword, warhammer, bow &amp; 3-slot monster | All 5 hits deal live damage; broken armor sets DR=0
    /// 12B.3   | Pure vanilla player helm vs. custom &amp; vanilla weapons | Vanilla player takes normal live damage with 0 drift
    /// </code>
    /// </remarks>
    internal static class Suite12_EnemyVsPlayerLiveTests
    {
        private const string MAT_EVP_WEP = "csf_s12_evp_wep";
        private const string MAT_EVP_ARMOR = "csf_s12_evp_armor";
        private const string MAT_EVP_SHIELD = "csf_s12_evp_shield";

        /// <summary>
        /// Executes all Section 12B live Enemy-versus-Player combat checks.
        /// </summary>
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
            DaggerfallUnityItem enemyVanillaSword = ItemBuilder.CreateWeapon(Weapons.Claymore, WeaponMaterialTypes.Daedric);
            DaggerfallUnityItem enemyVanillaHammer = ItemBuilder.CreateWeapon(Weapons.Warhammer, WeaponMaterialTypes.Iron);
            DaggerfallUnityItem enemyVanillaBow = ItemBuilder.CreateWeapon(Weapons.Long_Bow, WeaponMaterialTypes.Iron);

            GameObject knightGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_EvpKnight", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 300, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour _, out EnemyEntity knight);

            GameObject skeletonGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_EvpSkeleton", MobileTypes.SkeletalWarrior, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 300, new Vector3(0f, 0f, 4f),
                out DaggerfallEntityBehaviour _, out EnemyEntity skeleton);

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

                var loadout = new EvpTestLoadout
                {
                    Knight = knight,
                    Skeleton = skeleton,
                    PlayerCuirass = playerCuirass,
                    PlayerGreaves = playerGreaves,
                    PlayerShield = playerShield,
                    VanillaPlayerHelm = vanillaPlayerHelm,
                    EnemyCustomSword = enemyCustomSword,
                    EnemyVanillaSword = enemyVanillaSword,
                    EnemyVanillaHammer = enemyVanillaHammer,
                    EnemyVanillaBow = enemyVanillaBow
                };

                VerifyDefenseStackModesAndShield(player, knight, enemyVanillaSword, ref passed, ref total, failures);
                VerifyLiveEnemyAttacksAndBrokenArmor(player, loadout, ref passed, ref total, failures);
                VerifyVanillaPlayerFallback(player, loadout, ref passed, ref total, failures);
            }
            finally
            {
                Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
                UnityEngine.Object.DestroyImmediate(knightGo);
                UnityEngine.Object.DestroyImmediate(skeletonGo);
            }
        }

        private struct EvpTestLoadout
        {
            public EnemyEntity Knight;
            public EnemyEntity Skeleton;
            public DaggerfallUnityItem PlayerCuirass;
            public DaggerfallUnityItem PlayerGreaves;
            public DaggerfallUnityItem PlayerShield;
            public DaggerfallUnityItem VanillaPlayerHelm;
            public DaggerfallUnityItem EnemyCustomSword;
            public DaggerfallUnityItem EnemyVanillaSword;
            public DaggerfallUnityItem EnemyVanillaHammer;
            public DaggerfallUnityItem EnemyVanillaBow;
        }

        /// <summary>
        /// Test 12B.1: Verifies <see cref="DefenseStackMode.PerPiece"/>, <see cref="DefenseStackMode.HighestOnly"/>,
        /// and <see cref="DefenseStackMode.VanillaParity"/> DR math plus Tower Shield coverage across all body parts.
        /// </summary>
        private static void VerifyDefenseStackModesAndShield(
            PlayerEntity player,
            EnemyEntity knight,
            DaggerfallUnityItem enemyVanillaSword,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            CustomMaterialDefinition armorDef = CustomMaterialRegistry.GetById(MAT_EVP_ARMOR);
            armorDef.DefenseStackMode = DefenseStackMode.PerPiece;
            int drPerPieceWithShield = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, knight, (int)BodyParts.Chest, enemyVanillaSword);

            armorDef.DefenseStackMode = DefenseStackMode.HighestOnly;
            int drHighestOnly = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, knight, (int)BodyParts.Chest, enemyVanillaSword);

            armorDef.DefenseStackMode = DefenseStackMode.VanillaParity;
            int drVanillaParityChest = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, knight, (int)BodyParts.Chest, enemyVanillaSword);
            int drVanillaParityHead = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, knight, (int)BodyParts.Head, enemyVanillaSword);
            int drVanillaParityHands = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, knight, (int)BodyParts.Hands, enemyVanillaSword);

            bool stackModesOk = drPerPieceWithShield == 24 &&
                                drHighestOnly == 16 &&
                                drVanillaParityChest == 16 &&
                                drVanillaParityHead == 4 &&
                                drVanillaParityHands == 4;

            if (!stackModesOk)
                Debug.LogWarning($"[12B.1-Diag] DefenseStackMode/Shield mismatch: perPiece={drPerPieceWithShield}/24, highest={drHighestOnly}/16, parityChest={drVanillaParityChest}/16, parityHead={drVanillaParityHead}/4, parityHands={drVanillaParityHands}/4");

            CustomSkillTestHarness.Assert(
                stackModesOk,
                $"12B.1: DefenseStackMode & Tower Shield DR failed ({drPerPieceWithShield}/{drHighestOnly}/{drVanillaParityChest}/{drVanillaParityHead}/{drVanillaParityHands})",
                ref passed, ref total, failures);
        }

        /// <summary>
        /// Test 12B.2: Verifies live Enemy-versus-Player hits across custom sword, vanilla sword,
        /// warhammer, bow, and 3-slot monster multi-attack, plus immediate DR suspension when armor breaks.
        /// </summary>
        private static void VerifyLiveEnemyAttacksAndBrokenArmor(
            PlayerEntity player,
            EvpTestLoadout loadout,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            EnemyEntity knight = loadout.Knight;
            CustomMaterialDefinition armorDef = CustomMaterialRegistry.GetById(MAT_EVP_ARMOR);
            armorDef.DefenseStackMode = DefenseStackMode.PerPiece;
            knight.Stats.SetPermanentStatValue(DFCareer.Stats.Strength, 100);
            knight.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
            knight.Skills.SetPermanentSkillValue(DFCareer.Skills.BluntWeapon, 100);
            knight.Skills.SetPermanentSkillValue(DFCareer.Skills.Archery, 100);
            Suite12_CombatTestFixtures.SetPermissiveHitAc(player);

            int hp0 = player.CurrentHealth;
            int dmgCustomWep = Suite12_CombatTestFixtures.ExecuteLiveSwing(knight, player.EntityBehaviour, loadout.EnemyCustomSword);
            int hp1 = player.CurrentHealth;
            int dmgVanillaSword = Suite12_CombatTestFixtures.ExecuteLiveSwing(knight, player.EntityBehaviour, loadout.EnemyVanillaSword);
            int hp2 = player.CurrentHealth;
            int dmgVanillaHammer = Suite12_CombatTestFixtures.ExecuteLiveSwing(knight, player.EntityBehaviour, loadout.EnemyVanillaHammer);
            int hp3 = player.CurrentHealth;

            // Use HighestOnly (11 DR) and full bow draw (1000ms) for RoleplayRealism Advanced Archery compatibility.
            armorDef.DefenseStackMode = DefenseStackMode.HighestOnly;
            knight.ItemEquipTable.EquipItem(loadout.EnemyVanillaBow, alwaysEquip: true, playEquipSounds: false);
            int dmgVanillaBow = Suite12_CombatTestFixtures.ExecuteLiveSwing(knight, player.EntityBehaviour, loadout.EnemyVanillaBow, isBackstab: false, weaponAnimTime: 1000);
            knight.ItemEquipTable.UnequipItem(loadout.EnemyVanillaBow);
            armorDef.DefenseStackMode = DefenseStackMode.PerPiece;

            int hp4 = player.CurrentHealth;
            int dmgMonsterMulti = Suite12_CombatTestFixtures.ExecuteLiveSwing(loadout.Skeleton, player.EntityBehaviour, null);

            loadout.PlayerCuirass.currentCondition = 0;
            loadout.PlayerGreaves.currentCondition = 0;
            loadout.PlayerShield.currentCondition = 0;
            int drAfterAllBroken = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, knight, (int)BodyParts.Chest, loadout.EnemyVanillaSword);

            bool liveEvpHitsOk = dmgCustomWep > 0 && hp1 == hp0 - dmgCustomWep &&
                                 dmgVanillaSword > 0 && hp2 == hp1 - dmgVanillaSword &&
                                 dmgVanillaHammer > 0 && hp3 == hp2 - dmgVanillaHammer &&
                                 dmgVanillaBow > 0 && hp4 == hp3 - dmgVanillaBow &&
                                 dmgMonsterMulti > 0 && player.CurrentHealth == hp4 - dmgMonsterMulti &&
                                 drAfterAllBroken == 0;

            if (!liveEvpHitsOk)
                Debug.LogWarning($"[12B.2-Diag] Live EvP hits/broken armor failed: custWep={dmgCustomWep}, vanSword={dmgVanillaSword}, hammer={dmgVanillaHammer}, bow={dmgVanillaBow}, multi={dmgMonsterMulti}, brkDr={drAfterAllBroken}");

            CustomSkillTestHarness.Assert(
                liveEvpHitsOk,
                $"12B.2: Live Enemy->Player hits or broken armor DR failed ({dmgCustomWep}/{dmgVanillaSword}/{dmgVanillaHammer}/{dmgVanillaBow}/{dmgMonsterMulti}, brkDr={drAfterAllBroken})",
                ref passed, ref total, failures);
        }

        /// <summary>
        /// Test 12B.3: Verifies a player wearing purely vanilla armor takes standard live damage
        /// from both custom and vanilla enemy weapons without unintended framework drift.
        /// </summary>
        private static void VerifyVanillaPlayerFallback(
            PlayerEntity player,
            EvpTestLoadout loadout,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
            player.ItemEquipTable.EquipItem(loadout.VanillaPlayerHelm, alwaysEquip: true, playEquipSounds: false);
            Suite12_CombatTestFixtures.SetPermissiveHitAc(player);

            int hp5 = player.CurrentHealth;
            int dmgCustomVsVanillaPlayer = Suite12_CombatTestFixtures.ExecuteLiveSwing(loadout.Knight, player.EntityBehaviour, loadout.EnemyCustomSword);
            int dmgVanillaVsVanillaPlayer = Suite12_CombatTestFixtures.ExecuteLiveSwing(loadout.Knight, player.EntityBehaviour, loadout.EnemyVanillaSword);
            bool vanillaPlayerOk = dmgCustomVsVanillaPlayer > 0 &&
                                   dmgVanillaVsVanillaPlayer > 0 &&
                                   player.CurrentHealth == hp5 - dmgCustomVsVanillaPlayer - dmgVanillaVsVanillaPlayer;

            if (!vanillaPlayerOk)
                Debug.LogWarning($"[12B.3-Diag] Pure vanilla player fallback failed: custVsVan={dmgCustomVsVanillaPlayer}, vanVsVan={dmgVanillaVsVanillaPlayer}, hpDelta={hp5 - player.CurrentHealth}");

            CustomSkillTestHarness.Assert(
                vanillaPlayerOk,
                $"12B.3: Pure vanilla player combat fallback failed (cust={dmgCustomVsVanillaPlayer}, van={dmgVanillaVsVanillaPlayer})",
                ref passed, ref total, failures);
        }
        /// <summary>
        /// Registers the temporary <c>Reaversteel</c>, <c>Aegisplate</c>, and <c>Bulwarkite</c>
        /// materials exercised across Section 12B.
        /// </summary>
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