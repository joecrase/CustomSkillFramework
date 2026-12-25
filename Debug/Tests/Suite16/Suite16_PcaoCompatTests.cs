using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop;

namespace CustomSkillFramework
{
    /// <summary>
    /// Master orchestrator for <c>Suite 16</c> (<c>PhysicalCombatAndArmorOverhaul v1.44</c> compatibility),
    /// owning test material registration, live/simulated PCAO settings snapshotting, player state
    /// isolation, section dispatch (<c>16.1–16.2</c>), and deterministic <c>finally</c> cleanup.
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+---------------------------------------------------+-----------------------------------------+
    /// | Section | What Is Tested                                    | Where to Find It                        |
    /// +---------+---------------------------------------------------+-----------------------------------------+
    /// | 16.1    | Involvement gate, 1..10 tiers, shields &amp; wear     | Suite16_PcaoArmorAndShieldTests.cs      |
    /// | 16.2    | Offense, soft-req, condition, silver, skills &amp; HUD| Suite16_PcaoCombatAndHudTests.cs        |
    /// +---------+---------------------------------------------------+-----------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite16_PcaoCompatTests
    {
        internal const string MAT_PCAO_GLASS = "csf_test_pcao_glass";
        internal const string MAT_PCAO_IRON_LOW = "csf_test_pcao_iron_low";
        internal const string MAT_PCAO_SILVER = "csf_test_pcao_silver";
        internal const string MAT_PCAO_WARD_PLATE = "csf_test_pcao_ward_plate";
        internal const string MAT_PCAO_TOWER_SHIELD = "csf_test_pcao_tower_shield";
        internal const string MAT_PCAO_ETERNAL = "csf_test_pcao_eternal";
        internal const string MAT_PCAO_BRITTLE = "csf_test_pcao_brittle";

        private static readonly string[] testMaterialIds =
        {
            MAT_PCAO_GLASS, MAT_PCAO_IRON_LOW, MAT_PCAO_SILVER,
            MAT_PCAO_WARD_PLATE, MAT_PCAO_TOWER_SHIELD, MAT_PCAO_ETERNAL, MAT_PCAO_BRITTLE
        };

        internal static SuiteOutcome Run()
        {
            int passed = 0;
            int total = 0;
            var failures = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return new SuiteOutcome { Name = "16. PCAO Compat", Passed = 0, Total = 0, Failures = failures };

            int origLevel = player.Level;
            int origHp = player.CurrentHealth;
            int origMaxHp = player.MaxHealth;
            List<DFCareer.Skills> origPlaceholders = CharacterCreationStaging.ExportPlaceholderCareerSkills();
            DaggerfallUnityItem origChest = player.ItemEquipTable.GetItem(EquipSlots.ChestArmor);
            DaggerfallUnityItem origLeft = player.ItemEquipTable.GetItem(EquipSlots.LeftHand);
            DaggerfallUnityItem origRight = player.ItemEquipTable.GetItem(EquipSlots.RightHand);
            bool prevSuppressSva = SvaReflectionCache.TestSuppressLiveMod;
            PcaoLiveSettingsSnapshot settingsSnap = PcaoLiveSettingsSnapshot.Capture();

            try
            {
                SvaReflectionCache.TestSuppressLiveMod = true;
                player.MaxHealth = Mathf.Max(origMaxHp, 5000);
                player.CurrentHealth = player.MaxHealth;
                if (player.Level < 2)
                    player.Level = 2;

                RegisterSuite16Materials();
                PcaoLiveSettingsSnapshot.Apply(
                    armorHitFormula: true,
                    critStrike: true,
                    condBasedEffect: true,
                    softMatRequire: true,
                    fadingEnchanted: true);

                Suite16_PcaoArmorAndShieldTests.Run(player, origChest, origLeft, ref passed, ref total, failures);
                Suite16_PcaoCombatAndHudTests.Run(player, origChest, origLeft, ref passed, ref total, failures);
            }
            catch (Exception ex)
            {
                CustomSkillTestHarness.RecordException("Suite16_PcaoCompatTests", ex, ref total, failures);
            }
            finally
            {
                SvaReflectionCache.TestSuppressLiveMod = prevSuppressSva;
                settingsSnap.Restore();
                CustomCombatEventHandlerCompat.ClearTestSubscribersForSelfTest();
                RestorePlayerEquipment(player, origChest, origLeft, origRight);
                CharacterCreationStaging.SetPlaceholderCareerSkills(origPlaceholders);
                PlaceholderSkillNeutralizer.NeutralizeAndRestorePlaceholderSkills(player);
                CleanupSuite16Materials();
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(player);
                player.Level = origLevel;
                player.MaxHealth = origMaxHp;
                player.CurrentHealth = Mathf.Min(origHp, origMaxHp);
            }

            return new SuiteOutcome { Name = "16. PCAO Compat", Passed = passed, Total = total, Failures = failures };
        }
        private static void RegisterSuite16Materials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_PCAO_GLASS,
                DisplayName = "PCAO Glass",
                EquivalentTier = WeaponMaterialTypes.Ebony,
                DamageModifier = 5,
                ArmorRating = 18,
                ShieldArmorRating = 3,
                FlatDamageReduction = 2,
                DamageReductionVsWeaponType = new Dictionary<string, int> { { CombatDomainKeys.WEAPON_BLUNT, -5 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_PCAO_IRON_LOW,
                DisplayName = "PCAO Low Iron",
                EquivalentTier = WeaponMaterialTypes.Iron,
                DamageModifier = 10,
                SvaToHitModifier = 95
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_PCAO_SILVER,
                DisplayName = "PCAO Blessed Silver",
                EquivalentTier = WeaponMaterialTypes.Silver,
                DamageModifier = 2,
                AllowPoison = false,
                Tags = new List<string> { CombatDomainKeys.MATERIAL_SILVER }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_PCAO_WARD_PLATE,
                DisplayName = "PCAO Ward Plate",
                EquivalentTier = WeaponMaterialTypes.Ebony,
                ArmorRating = 18,
                FlatDamageReduction = 3,
                DamageMultiplierVsWeaponType = new Dictionary<string, float> { { CombatDomainKeys.WEAPON_SLASHING, 0.5f } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_PCAO_TOWER_SHIELD,
                DisplayName = "PCAO Bastion Tower",
                EquivalentTier = WeaponMaterialTypes.Daedric,
                ShieldArmorRating = 4
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_PCAO_ETERNAL,
                DisplayName = "PCAO Eternal Alloy",
                EquivalentTier = WeaponMaterialTypes.Ebony,
                DamageModifier = 25,
                SvaToHitModifier = 95,
                ConditionLossMultiplier = 0f
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_PCAO_BRITTLE,
                DisplayName = "PCAO Brittle Crystal",
                EquivalentTier = WeaponMaterialTypes.Ebony,
                DamageModifier = 25,
                SvaToHitModifier = 95,
                ConditionLossMultiplier = 3.0f
            });
        }

        private static void CleanupSuite16Materials()
        {
            for (int i = 0; i < testMaterialIds.Length; i++)
                CustomMaterialRegistry.UnregisterMaterial(testMaterialIds[i]);
        }

        internal static void RestorePlayerEquipment(
            PlayerEntity player,
            DaggerfallUnityItem origChest,
            DaggerfallUnityItem origLeft,
            DaggerfallUnityItem origRight = null)
        {
            RestoreSingleSlot(player, EquipSlots.ChestArmor, origChest);
            RestoreSingleSlot(player, EquipSlots.LeftHand, origLeft);
            if (origRight != null)
                RestoreSingleSlot(player, EquipSlots.RightHand, origRight);
        }

        private static void RestoreSingleSlot(PlayerEntity player, EquipSlots slot, DaggerfallUnityItem origItem)
        {
            DaggerfallUnityItem cur = player.ItemEquipTable.GetItem(slot);
            if (cur != null && cur != origItem)
                player.ItemEquipTable.UnequipItem(cur);
            if (origItem != null)
                player.ItemEquipTable.EquipItem(origItem, alwaysEquip: true);
        }

        internal static EnemyEntity CreateIsolatedEnemy(MobileTypes mobileType, WeaponMaterialTypes minMetal)
        {
            var go = new GameObject("Suite16_TestEnemy");
            go.SetActive(false);
            var beh = go.AddComponent<DaggerfallEntityBehaviour>();
            var enemy = new EnemyEntity(beh);
            beh.Entity = enemy;
            int mobId = (int)mobileType;
            if (mobId >= 128)
            {
                enemy.SetEnemyCareer(new MobileEnemy
                {
                    ID = mobId,
                    MinMetalToHit = minMetal,
                    MinHealth = 500,
                    MaxHealth = 500,
                    Level = 5,
                    LootTableKey = string.Empty
                }, EntityTypes.EnemyClass);
            }
            else
            {
                enemy.SetEnemyCareer(EnemyBasics.Enemies[mobId], EntityTypes.EnemyMonster);
            }
            enemy.Level = 5;
            enemy.MaxHealth = 500;
            enemy.CurrentHealth = 500;
            enemy.MinMetalToHit = minMetal;
            var senses = go.GetComponent<EnemySenses>();
            if (senses != null)
            {
                senses.enabled = true;
                senses.Target = GameManager.Instance?.PlayerEntityBehaviour;
            }
            UnityEngine.Object.DestroyImmediate(go);
            return enemy;
        }
    }
}
