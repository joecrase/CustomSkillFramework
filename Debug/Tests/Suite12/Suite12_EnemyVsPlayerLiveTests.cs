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
    /// 12B.4   | Live enemy swings vs. armored &amp; unarmored player      | Fires OnArmorHit/Mitigated when armored &amp; OnUnarmoredHit bare
    /// </code>
    /// </remarks>

    internal static class Suite12_EnemyVsPlayerLiveTests
    {
        /// <summary>
        /// Executes all Section 12B live Enemy-versus-Player combat checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12B] Running Enemy -> Player live combat matrix...");

            Suite12_MaterialCatalog.RegisterEnemyVsPlayerMaterials();
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);

            player.MaxHealth = Math.Max(player.MaxHealth, 1000);
            player.CurrentHealth = 1000;

            DaggerfallUnityItem playerCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Cuirass, Suite12_MaterialCatalog.MAT_EVP_ARMOR);
            DaggerfallUnityItem playerGreaves = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Greaves, Suite12_MaterialCatalog.MAT_EVP_ARMOR);
            DaggerfallUnityItem playerShield = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Tower_Shield, Suite12_MaterialCatalog.MAT_EVP_SHIELD);
            DaggerfallUnityItem vanillaPlayerHelm = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Helm, ArmorMaterialTypes.Steel);

            DaggerfallUnityItem enemyCustomSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite12_MaterialCatalog.MAT_EVP_WEP);
            DaggerfallUnityItem enemyVanillaSword = ItemBuilder.CreateWeapon(Weapons.Claymore, WeaponMaterialTypes.Daedric);
            DaggerfallUnityItem enemyVanillaHammer = ItemBuilder.CreateWeapon(Weapons.Warhammer, WeaponMaterialTypes.Iron);
            DaggerfallUnityItem enemyVanillaBow = ItemBuilder.CreateWeapon(Weapons.Long_Bow, WeaponMaterialTypes.Iron);

            GameObject knightGo = LiveCombatTestFixtures.SpawnEnemyClass(
                "CSF_S12_EvpKnight", MobileTypes.Knight, 300, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour _, out EnemyEntity knight);

            GameObject skeletonGo = LiveCombatTestFixtures.SpawnEnemyMonster(
                "CSF_S12_EvpSkeleton", MobileTypes.SkeletalWarrior, 300, new Vector3(0f, 0f, 4f), out DaggerfallEntityBehaviour _, out EnemyEntity skeleton);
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
                VerifyLiveArmorAndUnarmoredHitEventDispatch(player, loadout, ref passed, ref total, failures);
            }

            finally
            {
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                UnityEngine.Object.DestroyImmediate(knightGo);
                UnityEngine.Object.DestroyImmediate(skeletonGo);
            }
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
            CustomMaterialDefinition armorDef = CustomMaterialRegistry.GetById(Suite12_MaterialCatalog.MAT_EVP_ARMOR);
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
            CustomMaterialDefinition armorDef = CustomMaterialRegistry.GetById(Suite12_MaterialCatalog.MAT_EVP_ARMOR);
            armorDef.DefenseStackMode = DefenseStackMode.PerPiece;
            knight.Stats.SetPermanentStatValue(DFCareer.Stats.Strength, 100);
            knight.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
            knight.Skills.SetPermanentSkillValue(DFCareer.Skills.BluntWeapon, 100);
            knight.Skills.SetPermanentSkillValue(DFCareer.Skills.Archery, 100);
            LiveCombatTestFixtures.SetPermissiveHitAc(player);

            int hp0 = player.CurrentHealth;
            int dmgCustomWep = LiveCombatTestFixtures.ExecuteLiveSwing(knight, player.EntityBehaviour, loadout.EnemyCustomSword);
            int hp1 = player.CurrentHealth;
            int dmgVanillaSword = LiveCombatTestFixtures.ExecuteLiveSwing(knight, player.EntityBehaviour, loadout.EnemyVanillaSword);
            int hp2 = player.CurrentHealth;
            int dmgVanillaHammer = LiveCombatTestFixtures.ExecuteLiveSwing(knight, player.EntityBehaviour, loadout.EnemyVanillaHammer);
            int hp3 = player.CurrentHealth;

            armorDef.DefenseStackMode = DefenseStackMode.HighestOnly;
            knight.ItemEquipTable.EquipItem(loadout.EnemyVanillaBow, alwaysEquip: true, playEquipSounds: false);
            int dmgVanillaBow = LiveCombatTestFixtures.ExecuteLiveSwing(knight, player.EntityBehaviour, loadout.EnemyVanillaBow, isBackstab: false, weaponAnimTime: 1000);
            knight.ItemEquipTable.UnequipItem(loadout.EnemyVanillaBow);
            armorDef.DefenseStackMode = DefenseStackMode.PerPiece;

            int hp4 = player.CurrentHealth;
            int dmgMonsterMulti = LiveCombatTestFixtures.ExecuteLiveSwing(loadout.Skeleton, player.EntityBehaviour, null);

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
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            player.ItemEquipTable.EquipItem(loadout.VanillaPlayerHelm, alwaysEquip: true, playEquipSounds: false);
            LiveCombatTestFixtures.SetPermissiveHitAc(player);

            int hp5 = player.CurrentHealth;
            int dmgCustomVsVanillaPlayer = LiveCombatTestFixtures.ExecuteLiveSwing(loadout.Knight, player.EntityBehaviour, loadout.EnemyCustomSword);
            int dmgVanillaVsVanillaPlayer = LiveCombatTestFixtures.ExecuteLiveSwing(loadout.Knight, player.EntityBehaviour, loadout.EnemyVanillaSword);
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
        /// Test 12B.4: Verifies live Enemy-versus-Player physical swings through
        /// <see cref="MaterialAttackPipeline"/> dispatch <c>OnArmorHit</c> + <c>OnArmorMitigated</c>
        /// when armored and <c>OnUnarmoredHit</c> when unarmored.
        /// </summary>
        private static void VerifyLiveArmorAndUnarmoredHitEventDispatch(
            PlayerEntity player,
            EvpTestLoadout loadout,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            const string skillLiveArmorHit = "CSF.SelfTest.S12.LiveArmorHit";
            const string skillLiveArmorMit = "CSF.SelfTest.S12.LiveArmorMit";
            const string skillLiveUnarmored = "CSF.SelfTest.S12.LiveUnarmored";

            var issues = new List<string>();
            try
            {
                CustomSkillRegistry.Register(new CustomSkillDefinition { SkillId = skillLiveArmorHit, DisplayName = "Live Armor Hit" });
                CustomSkillRegistry.Register(new CustomSkillDefinition { SkillId = skillLiveArmorMit, DisplayName = "Live Armor Mit" });
                CustomSkillRegistry.Register(new CustomSkillDefinition { SkillId = skillLiveUnarmored, DisplayName = "Live Unarmored" });

                SkillEventTriggerSystem.RegisterTrigger(skillLiveArmorHit, EventTriggerKeys.ON_ARMOR_HIT, flatAmount: 0, multiplier: 1.0f);
                SkillEventTriggerSystem.RegisterTrigger(skillLiveArmorMit, EventTriggerKeys.ON_ARMOR_MITIGATED, flatAmount: 0, multiplier: 1.0f);
                SkillEventTriggerSystem.RegisterTrigger(skillLiveUnarmored, EventTriggerKeys.ON_UNARMORED_HIT, flatAmount: 0, multiplier: 1.0f);
                // 1. Armored player across all 7 body parts (Helm, Cuirass, Pauldrons, Gauntlets, Greaves, Boots, Tower Shield)
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                loadout.PlayerCuirass.currentCondition = loadout.PlayerCuirass.maxCondition;
                loadout.PlayerShield.currentCondition = loadout.PlayerShield.maxCondition;
                var spawnedSuitPieces = new List<DaggerfallUnityItem>(8) { loadout.PlayerCuirass, loadout.PlayerShield };
                Armor[] fullSuitSlots = { Armor.Helm, Armor.Left_Pauldron, Armor.Right_Pauldron, Armor.Gauntlets, Armor.Greaves, Armor.Boots };
                for (int s = 0; s < fullSuitSlots.Length; s++)
                {
                    DaggerfallUnityItem piece = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, fullSuitSlots[s], Suite12_MaterialCatalog.MAT_EVP_ARMOR);
                    spawnedSuitPieces.Add(piece);
                }
                for (int p = 0; p < spawnedSuitPieces.Count; p++)
                {
                    player.Items.AddItem(spawnedSuitPieces[p]);
                    EquipSlots slot = player.ItemEquipTable.GetEquipSlot(spawnedSuitPieces[p]);
                    if (slot != EquipSlots.None && (int)slot < player.ItemEquipTable.EquipTable.Length)
                        player.ItemEquipTable.EquipTable[(int)slot] = spawnedSuitPieces[p];
                }
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                LiveCombatTestFixtures.SetPermissiveHitAc(player);

                int dmgArmored = 0;
                for (int attempt = 0; attempt != 6 && dmgArmored <= 0; attempt++)
                {
                    CustomSkillRegistry.ActiveStates[skillLiveArmorHit].Uses = 0;
                    CustomSkillRegistry.ActiveStates[skillLiveArmorMit].Uses = 0;
                    CustomSkillRegistry.ActiveStates[skillLiveUnarmored].Uses = 0;
                    dmgArmored = LiveCombatTestFixtures.ExecuteLiveSwing(loadout.Knight, player.EntityBehaviour, loadout.EnemyVanillaSword);
                }
                short armorUses = CustomSkillRegistry.ActiveStates[skillLiveArmorHit].Uses;
                short mitUses = CustomSkillRegistry.ActiveStates[skillLiveArmorMit].Uses;
                short unarmoredWhileArmored = CustomSkillRegistry.ActiveStates[skillLiveUnarmored].Uses;

                if (dmgArmored <= 0 || armorUses < dmgArmored || mitUses <= 0 || unarmoredWhileArmored != 0)
                {
                    int nonNullSlots = 0;
                    for (int eq = 0; eq < player.ItemEquipTable.EquipTable.Length; eq++)
                        if (player.ItemEquipTable.EquipTable[eq] != null) nonNullSlots++;
                    issues.Add($"ArmoredSwingMismatch(dmg={dmgArmored}, armorUses={armorUses}, mitUses={mitUses}, unarmoredUses={unarmoredWhileArmored}, nonNullSlots={nonNullSlots})");
                }
                // 2. Completely unarmored player -> guaranteed OnUnarmoredHit
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                for (int p = 0; p < spawnedSuitPieces.Count; p++)
                    player.Items.RemoveItem(spawnedSuitPieces[p]);
                LiveCombatTestFixtures.SetPermissiveHitAc(player);
                CustomSkillRegistry.ActiveStates[skillLiveUnarmored].Uses = 0;

                int dmgUnarmored = LiveCombatTestFixtures.ExecuteLiveSwing(loadout.Knight, player.EntityBehaviour, loadout.EnemyVanillaSword);
                short unarmoredUses = CustomSkillRegistry.ActiveStates[skillLiveUnarmored].Uses;
                if (dmgUnarmored <= 0 || unarmoredUses < dmgUnarmored)
                    issues.Add($"UnarmoredSwingMismatch(dmg={dmgUnarmored}, unarmoredUses={unarmoredUses})");
            }
            finally
            {
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                SkillEventTriggerSystem.UnregisterAllTriggersForSkill(skillLiveArmorHit);
                SkillEventTriggerSystem.UnregisterAllTriggersForSkill(skillLiveArmorMit);
                SkillEventTriggerSystem.UnregisterAllTriggersForSkill(skillLiveUnarmored);
                CustomSkillRegistry.Unregister(skillLiveArmorHit);
                CustomSkillRegistry.Unregister(skillLiveArmorMit);
                CustomSkillRegistry.Unregister(skillLiveUnarmored);
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[12B.4-Diag] Live Enemy->Player armor/unarmored hit event dispatch failed: [{string.Join(", ", issues)}]");

            CustomSkillTestHarness.Assert(
                ok,
                $"12B.4: Live Enemy->Player armor/unarmored hit event dispatch failed: [{string.Join(", ", issues)}]",
                ref passed, ref total, failures);
        }
    }
}
