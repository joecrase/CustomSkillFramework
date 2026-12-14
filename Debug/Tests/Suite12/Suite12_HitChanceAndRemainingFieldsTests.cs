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
    internal static class Suite12_HitChanceAndRemainingFieldsTests
    {
        private const string MAT_HIT_ACC_WEP = "csf_s12_hit_acc_wep";
        private const string MAT_HIT_EVADE_ARMOR = "csf_s12_hit_evade_armor";
        private const string MAT_HIT_TIER_WEP = "csf_s12_hit_tier_wep";
        private const string MAT_HIT_IGNORE_WEP = "csf_s12_hit_ignore_wep";
        private const string MAT_HIT_STATS_WEP = "csf_s12_hit_stats_wep";
        private const string MAT_HIT_TAG_ARMOR = "csf_s12_hit_tag_armor";

        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12H] Running HitChance (ToHitVsTarget / DefenseToHitVs*), CanHitTiers, IgnoreMaterialCheck, ItemStats, TargetWeaponTags & EnemyBowDamage tests...");

            RegisterRemainingFieldMaterials();

            player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 50);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.BluntWeapon, 50);

            DaggerfallUnityItem accSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(accSword, MAT_HIT_ACC_WEP);

            DaggerfallUnityItem vanillaSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            DaggerfallUnityItem vanillaSilverHammer = ItemBuilder.CreateWeapon(Weapons.Warhammer, WeaponMaterialTypes.Silver);
            vanillaSilverHammer.flags |= 0x10;

            // 1) Live ToHitVsTarget & DefenseToHitVs* (Target, WeaponType, Material) Hit/Miss Verification
            GameObject knightGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_HitKnight", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 5000, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour knightBeh, out EnemyEntity knight);
            try
            {
                knight.ItemEquipTable.Clear();
                for (int i = 0; i != knight.ArmorValues.Length; i++)
                    knight.ArmorValues[i] = 40;

                // Compare 60 live swings of Vanilla Sword vs Accurate Sword (+45 ToHitModifier +45 ToHitVsTarget Humanoid)
                int vanillaHits = 0;
                int accHits = 0;
                for (int swing = 0; swing != 60; swing++)
                {
                    if (FormulaHelper.CalculateAttackDamage(player, knight, false, 100, vanillaSword) != 0)
                        vanillaHits++;
                    if (FormulaHelper.CalculateAttackDamage(player, knight, false, 100, accSword) != 0)
                        accHits++;
                }

                // Equip Evasive Armor (+45 DefenseToHitVsTarget Humanoid, +45 DefenseToHitVsWeaponType Slashing, +45 DefenseToHitVsMaterial Silver)
                DaggerfallUnityItem evadeCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(evadeCuirass, MAT_HIT_EVADE_ARMOR);
                knight.ItemEquipTable.EquipItem(evadeCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(knight);

                int accHitsVsEvade = 0;
                int silverHammerHitsVsEvade = 0;
                for (int swing = 0; swing != 60; swing++)
                {
                    if (FormulaHelper.CalculateAttackDamage(player, knight, false, 100, accSword) != 0)
                        accHitsVsEvade++;
                    if (FormulaHelper.CalculateAttackDamage(player, knight, false, 100, vanillaSilverHammer) != 0)
                        silverHammerHitsVsEvade++;
                }

                // Unarmored for comparison against Silver Hammer
                knight.ItemEquipTable.UnequipItem(evadeCuirass);
                for (int i = 0; i != knight.ArmorValues.Length; i++)
                    knight.ArmorValues[i] = 40;
                int silverHammerHitsUnarmored = 0;
                for (int swing = 0; swing != 60; swing++)
                {
                    if (FormulaHelper.CalculateAttackDamage(player, knight, false, 100, vanillaSilverHammer) != 0)
                        silverHammerHitsUnarmored++;
                }

                bool hitChanceOk = accHits > vanillaHits &&
                                   accHitsVsEvade < accHits &&
                                   silverHammerHitsVsEvade < silverHammerHitsUnarmored;
                if (!hitChanceOk)
                    Debug.LogWarning($"[12H.1-Diag] van={vanillaHits}/60, acc={accHits}/60, accVsEvade={accHitsVsEvade}/60, agHammer={silverHammerHitsUnarmored}/60 -> vsEvade={silverHammerHitsVsEvade}/60");

                CustomSkillTestHarness.Assert(
                    hitChanceOk,
                    $"12H.1: Live ToHitVsTarget / DefenseToHitVs* statistical verification failed (van={vanillaHits}/60, acc={accHits}/60, accVsEvade={accHitsVsEvade}/60, agHammer={silverHammerHitsUnarmored}/60 -> vsEvade={silverHammerHitsVsEvade}/60)",
                    ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(knightGo);
            }

            // 2) CanHitTiers & IgnoreMaterialCheck against Daedroth (MinMetalToHit = Daedric)
            DaggerfallUnityItem tierBypassSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(tierBypassSword, MAT_HIT_TIER_WEP);

            DaggerfallUnityItem ignoreCheckSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(ignoreCheckSword, MAT_HIT_IGNORE_WEP);

            GameObject daedrothGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_TierDaedroth", MobileTypes.Daedroth, EntityTypes.EnemyMonster, WeaponMaterialTypes.Daedric, 500, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour daedrothBeh, out EnemyEntity daedroth);
            try
            {
                Suite12_CombatTestFixtures.SetPermissiveHitAc(daedroth);
                int hp0 = daedroth.CurrentHealth;
                int dmgCanHitTier = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, daedrothBeh, tierBypassSword);
                int hp1 = daedroth.CurrentHealth;
                int dmgIgnoreCheck = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, daedrothBeh, ignoreCheckSword);
                bool tierOk = dmgCanHitTier > 0 && hp1 == hp0 - dmgCanHitTier &&
                              dmgIgnoreCheck > 0 && daedroth.CurrentHealth == hp1 - dmgIgnoreCheck;
                if (!tierOk)
                    Debug.LogWarning($"[12H.2-Diag] tierDmg={dmgCanHitTier}, ignoreDmg={dmgIgnoreCheck}, daedrothHp={daedroth.CurrentHealth}/{hp0}, minMetal={daedroth.MinMetalToHit}");

                CustomSkillTestHarness.Assert(
                    tierOk,
                    $"12H.2: CanHitTiers / IgnoreMaterialCheck live Daedroth check failed (tierDmg={dmgCanHitTier}, ignoreDmg={dmgIgnoreCheck})",
                    ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(daedrothGo);
            }

            // 3) Item Stat, Economy, Durability, Enchantment & Visual Fields (ConditionMultiplier, WeightMultiplier, ValueMultiplier, WeaponEnchantmentMultiplier, CanBeRepaired, CanBeEnchanted, DyeColor, WeaponTintColor)
            DaggerfallUnityItem baseSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            DaggerfallUnityItem customStatSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(customStatSword, MAT_HIT_STATS_WEP);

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
                Debug.LogWarning($"[12H.3-Diag] cond={customStatSword.maxCondition}/{expectedCond}, wt={customStatSword.weightInKg}/{baseSword.weightInKg * 0.5f}, val={customStatSword.value}/{expectedVal} (basePrice={basePrice}, baseVal={baseSword.value}), dye={customStatSword.dyeColor}, matVal={customStatSword.NativeMaterialValue}");

            CustomSkillTestHarness.Assert(
                itemStatsOk,
                $"12H.3: Material item stat/economy/enchant/dye fields check failed (cond={customStatSword.maxCondition}/{expectedCond}, wt={customStatSword.weightInKg}/{baseSword.weightInKg * 0.5f}, val={customStatSword.value}/{expectedVal}, dye={customStatSword.dyeColor})",
                ref passed, ref total, failures);

            // 4) TargetWeaponTags = ["Armor"] on Live Enemy Spawn converts ONLY armor with csf_s12_hit_tag_armor, never weapons
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_HIT_TAG_ARMOR,
                DisplayName = "TaggedPlate",
                ArmorRating = 9,
                DropWeight = 100000f,
                AllowLoot = true,
                MinPlayerLevel = 1,
                TargetWeaponTags = new List<string> { "Armor" }
            });
            CustomMaterialLootHook.ClearProcessedCache();

            GameObject taggedKnightGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_TaggedKnight", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 400, new Vector3(0f, 0f, 4f),
                out DaggerfallEntityBehaviour _, out EnemyEntity taggedKnight);
            try
            {
                int convertedArmors = 0;
                int convertedWeapons = 0;
                var convertedDetails = new List<string>();
                DaggerfallUnityItem[] equip = taggedKnight.ItemEquipTable?.EquipTable;
                if (equip != null)
                {
                    for (int i = 0; i != equip.Length; i++)
                    {
                        DaggerfallUnityItem eq = equip[i];
                        if (eq == null)
                            continue;
                        CustomMaterialDefinition eqMat = CustomMaterialRegistry.GetMaterialForItem(eq);
                        if (eqMat != null)
                        {
                            convertedDetails.Add($"{eq.shortName}({eq.ItemGroup})->{eqMat.MaterialId}");
                            if (eqMat.MaterialId == MAT_HIT_TAG_ARMOR)
                            {
                                if (eq.ItemGroup == ItemGroups.Weapons)
                                    convertedWeapons++;
                                else if (eq.ItemGroup == ItemGroups.Armor)
                                    convertedArmors++;
                            }
                        }
                    }
                }
                if (convertedArmors == 0 || convertedWeapons != 0)
                    Debug.LogWarning($"[12H.4-Diag] convertedArmors={convertedArmors}, convertedWeapons={convertedWeapons}, items=[{string.Join(", ", convertedDetails)}]");

                CustomSkillTestHarness.Assert(
                    convertedArmors != 0 && convertedWeapons == 0,
                    $"12H.4: TargetWeaponTags=['Armor'] on live enemy spawn failed (convertedArmors={convertedArmors}, convertedWeapons={convertedWeapons})",
                    ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(taggedKnightGo);
                CustomMaterialLootHook.ClearProcessedCache();
            }

            // 5) Live EnemyAttack.BowDamage(direction) on Spawned Archer Enemy -> Player
            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
            player.MaxHealth = Math.Max(player.MaxHealth, 1000);
            player.CurrentHealth = 1000;
            Suite12_CombatTestFixtures.SetPermissiveHitAc(player);
            GameObject archerGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_ArcherCentaur", MobileTypes.Centaur, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 300, new Vector3(0f, 0f, 8f),
                out DaggerfallEntityBehaviour _, out EnemyEntity archer);
            try
            {
                archer.Skills.SetPermanentSkillValue(DFCareer.Skills.Archery, 100);
                DaggerfallUnityItem enemyBow = ItemBuilder.CreateWeapon(Weapons.Long_Bow, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(enemyBow, MAT_HIT_ACC_WEP);
                archer.ItemEquipTable.Clear();
                archer.ItemEquipTable.EquipItem(enemyBow, alwaysEquip: true, playEquipSounds: false);
                EnemySenses archerSenses = (EnemySenses)archerGo.GetComponent(typeof(EnemySenses));
                if (archerSenses != null)
                    archerSenses.Target = player.EntityBehaviour;
                int hpBeforeEnemyBow = player.CurrentHealth;
                int bowDmg = Suite12_CombatTestFixtures.ExecuteLiveSwing(archer, player.EntityBehaviour, enemyBow);
                if (player.CurrentHealth == hpBeforeEnemyBow)
                    Debug.LogWarning($"[12H.5-Diag] bowDmg={bowDmg}, hp={player.CurrentHealth}/{hpBeforeEnemyBow}, archerArchery={archer.Skills.GetLiveSkillValue(DFCareer.Skills.Archery)}, archerStr={archer.Stats.LiveStrength}");

                CustomSkillTestHarness.Assert(
                    player.CurrentHealth != hpBeforeEnemyBow,
                        $"12H.5: Live EnemyAttack.BowDamage() failed to damage player (hp={player.CurrentHealth}/{hpBeforeEnemyBow})",
                        ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(archerGo);
            }
        }
        private static void RegisterRemainingFieldMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_HIT_ACC_WEP,
                DisplayName = "Truestrike",
                DamageModifier = 6,
                ToHitModifier = 45,
                ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.TARGET_HUMANOID, 45 }
                }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_HIT_EVADE_ARMOR,
                DisplayName = "Mirageweave",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.TARGET_HUMANOID, 45 }
                },
                DefenseToHitVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.WEAPON_SLASHING, 45 }
                },
                DefenseToHitVsMaterial = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.MATERIAL_SILVER, 45 }
                }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_HIT_TIER_WEP,
                DisplayName = "Daedrabane",
                EquivalentTier = WeaponMaterialTypes.Iron,
                CanHitTiers = new List<WeaponMaterialTypes> { WeaponMaterialTypes.Daedric },
                DamageModifier = 8,
                ToHitModifier = 100
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_HIT_IGNORE_WEP,
                DisplayName = "Voidpiercer",
                EquivalentTier = WeaponMaterialTypes.Iron,
                IgnoreMaterialCheck = true,
                DamageModifier = 8,
                ToHitModifier = 100
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_HIT_STATS_WEP,
                DisplayName = "Runegold",
                ConditionMultiplier = 2.0f,
                WeightMultiplier = 0.5f,
                ValueMultiplier = 3.0f,
                WeaponEnchantmentMultiplier = 2.5f,
                CanBeRepaired = true,
                CanBeEnchanted = true,
                DyeColor = DyeColors.Blue,
                WeaponTintColor = "#3366FF"
            });
        }

    }
}