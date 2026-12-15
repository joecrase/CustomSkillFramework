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
    /// Section 12F: Live item stat/economy multiplier, <c>TargetWeaponTags</c> spawn filtering,
    /// and live enemy archer <c>BowDamage</c> verification.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 12F.1   | Condition/Weight/Value multipliers, DyeColor &amp; Tint   | Condition 2x, Weight 0.5x, Value 3x &amp; DyeColor Blue
    /// 12F.2   | TargetWeaponTags=["Armor"] on live enemy spawn        | Only armor pieces convert; weapons remain untouched
    /// 12F.3   | Live spawned Centaur archer firing BowDamage at player| Live bow shot lands and reduces player HP
    /// </code>
    /// </remarks>
    internal static class Suite12_ItemStatsSpawnAndBowTests
    {
        /// <summary>
        /// Executes all Section 12F item stat, spawn tag-filtering, and enemy bow checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12F] Running ItemStats, TargetWeaponTags & EnemyBowDamage tests...");

            Suite12_MaterialCatalog.RegisterRemainingFieldMaterials();
            VerifyItemStatAndEconomyMultipliers(ref passed, ref total, failures);
            VerifyTargetWeaponTagsSpawnFiltering(ref passed, ref total, failures);
            VerifyLiveEnemyArcherBowDamage(player, ref passed, ref total, failures);
        }

        private static void VerifyItemStatAndEconomyMultipliers(ref int passed, ref int total, List<string> failures)
        {
            DaggerfallUnityItem baseSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            DaggerfallUnityItem customStatSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite12_MaterialCatalog.MAT_HIT_STATS_WEP);

            int expectedCond = Mathf.Max(1, Mathf.RoundToInt(baseSword.maxCondition * 2.0f));
            int basePrice = baseSword.ItemTemplate.basePrice > 0 ? baseSword.ItemTemplate.basePrice : baseSword.value;
            int expectedVal = Mathf.Max(1, Mathf.RoundToInt(basePrice * 3.0f));
            bool itemStatsOk =
                customStatSword.maxCondition == expectedCond &&
                customStatSword.currentCondition == expectedCond &&
                Mathf.Approximately(customStatSword.weightInKg, baseSword.weightInKg * 0.5f) &&
                customStatSword.value == expectedVal &&
                customStatSword.dyeColor == DyeColors.Blue &&
                customStatSword.NativeMaterialValue >= CustomMaterialRegistry.MinCustomMaterialValue;

            if (!itemStatsOk)
                Debug.LogWarning($"[12F.1-Diag] cond={customStatSword.maxCondition}/{expectedCond}, wt={customStatSword.weightInKg}/{baseSword.weightInKg * 0.5f}, val={customStatSword.value}/{expectedVal}, dye={customStatSword.dyeColor}");

            CustomSkillTestHarness.Assert(
                itemStatsOk,
                $"12F.1: Material item stat/economy/dye fields check failed (cond={customStatSword.maxCondition}/{expectedCond}, wt={customStatSword.weightInKg}/{baseSword.weightInKg * 0.5f}, val={customStatSword.value}/{expectedVal})",
                ref passed, ref total, failures);
        }

        private static void VerifyTargetWeaponTagsSpawnFiltering(ref int passed, ref int total, List<string> failures)
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = Suite12_MaterialCatalog.MAT_HIT_TAG_ARMOR,
                DisplayName = "TaggedPlate",
                ArmorRating = 9,
                DropWeight = 100000f,
                AllowLoot = true,
                MinPlayerLevel = 1,
                TargetWeaponTags = new List<string> { "Armor" }
            });
            CustomMaterialLootHook.ClearProcessedCache();

            GameObject taggedKnightGo = LiveCombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_TaggedKnight", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 400, new Vector3(0f, 0f, 4f),
                out DaggerfallEntityBehaviour _, out EnemyEntity taggedKnight);
            try
            {
                int armors = 0;
                int weapons = 0;
                DaggerfallUnityItem[] equipTable = taggedKnight.ItemEquipTable?.EquipTable;
                if (equipTable != null)
                {
                    for (int i = 0; i != equipTable.Length; i++)
                    {
                        DaggerfallUnityItem eq = equipTable[i];
                        CustomMaterialDefinition eqMat = eq != null ? CustomMaterialRegistry.GetMaterialForItem(eq) : null;
                        if (eqMat == null || eqMat.MaterialId != Suite12_MaterialCatalog.MAT_HIT_TAG_ARMOR)
                            continue;
                        if (eq.ItemGroup == ItemGroups.Weapons) weapons++;
                        else if (eq.ItemGroup == ItemGroups.Armor) armors++;
                    }
                }

                if (armors == 0 || weapons != 0)
                    Debug.LogWarning($"[12F.2-Diag] convertedArmors={armors}, convertedWeapons={weapons}");

                CustomSkillTestHarness.Assert(
                    armors != 0 && weapons == 0,
                    $"12F.2: TargetWeaponTags=['Armor'] on live enemy spawn failed (convertedArmors={armors}, convertedWeapons={weapons})",
                    ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(taggedKnightGo);
                CustomMaterialLootHook.ClearProcessedCache();
            }
        }

        private static void VerifyLiveEnemyArcherBowDamage(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            player.MaxHealth = Math.Max(player.MaxHealth, 1000);
            player.CurrentHealth = 1000;
            LiveCombatTestFixtures.SetPermissiveHitAc(player);

            GameObject archerGo = LiveCombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_ArcherCentaur", MobileTypes.Centaur, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 300, new Vector3(0f, 0f, 8f),
                out DaggerfallEntityBehaviour _, out EnemyEntity archer);
            try
            {
                archer.Skills.SetPermanentSkillValue(DFCareer.Skills.Archery, 100);
                DaggerfallUnityItem enemyBow = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Long_Bow, Suite12_MaterialCatalog.MAT_HIT_ACC_WEP);
                archer.ItemEquipTable.Clear();
                archer.ItemEquipTable.EquipItem(enemyBow, alwaysEquip: true, playEquipSounds: false);
                EnemySenses archerSenses = (EnemySenses)archerGo.GetComponent(typeof(EnemySenses));
                if (archerSenses != null)
                    archerSenses.Target = player.EntityBehaviour;

                int hpBeforeEnemyBow = player.CurrentHealth;
                LiveCombatTestFixtures.ExecuteLiveSwing(archer, player.EntityBehaviour, enemyBow);
                if (player.CurrentHealth == hpBeforeEnemyBow)
                    Debug.LogWarning($"[12F.3-Diag] hp={player.CurrentHealth}/{hpBeforeEnemyBow}");

                CustomSkillTestHarness.Assert(
                    player.CurrentHealth != hpBeforeEnemyBow,
                    $"12F.3: Live EnemyAttack.BowDamage() failed to damage player (hp={player.CurrentHealth}/{hpBeforeEnemyBow})",
                    ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(archerGo);
            }
        }
    }
}
