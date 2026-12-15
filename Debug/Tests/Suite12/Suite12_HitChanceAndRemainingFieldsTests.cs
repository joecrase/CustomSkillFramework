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
    /// <summary>
    /// Section 12H: Live hit-chance modifier verification and remaining material schema fields
    /// covering <c>ToHitVsTarget</c>, <c>DefenseToHitVs*</c> (Target, WeaponType, Material),
    /// <c>CanHitTiers</c>, <c>IgnoreMaterialCheck</c>, item stat/economy/visual multipliers,
    /// <c>TargetWeaponTags</c> spawn filtering, and live enemy archer <c>BowDamage</c>.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 12H.1   | 60 swings comparing ToHitVsTarget &amp; DefenseToHitVs*   | Hit rates shift higher with ToHit &amp; lower vs Evasion
    /// 12H.2   | CanHitTiers=[Daedric] &amp; IgnoreMaterialCheck vs Daedroth | Both Iron-base custom swords deal live HP damage
    /// 12H.3   | Condition/Weight/Value multipliers, DyeColor &amp; Tint   | Condition 2x, Weight 0.5x, Value 3x &amp; DyeColor Blue
    /// 12H.4   | TargetWeaponTags=["Armor"] on live enemy spawn        | Only armor pieces convert; weapons remain untouched
    /// 12H.5   | Live spawned Centaur archer firing BowDamage at player| Live bow shot lands and reduces player HP
    /// </code>
    /// </remarks>
    internal static class Suite12_HitChanceAndRemainingFieldsTests
    {
        private const string MAT_HIT_ACC_WEP = "csf_s12_hit_acc_wep";
        private const string MAT_HIT_EVADE_ARMOR = "csf_s12_hit_evade_armor";
        private const string MAT_HIT_TIER_WEP = "csf_s12_hit_tier_wep";
        private const string MAT_HIT_IGNORE_WEP = "csf_s12_hit_ignore_wep";
        private const string MAT_HIT_STATS_WEP = "csf_s12_hit_stats_wep";
        private const string MAT_HIT_TAG_ARMOR = "csf_s12_hit_tag_armor";

        /// <summary>
        /// Executes all Section 12H hit-chance and schema-field checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12H] Running HitChance (ToHitVsTarget / DefenseToHitVs*), CanHitTiers, IgnoreMaterialCheck, ItemStats, TargetWeaponTags & EnemyBowDamage tests...");

            RegisterRemainingFieldMaterials();

            player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 50);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.BluntWeapon, 50);

            VerifyToHitAndDefenseEvasion(player, ref passed, ref total, failures);
            VerifyTierAndIgnoreMaterialBypass(player, ref passed, ref total, failures);
            VerifyItemStatAndEconomyMultipliers(ref passed, ref total, failures);
            VerifyTargetWeaponTagsSpawnFiltering(ref passed, ref total, failures);
            VerifyLiveEnemyArcherBowDamage(player, ref passed, ref total, failures);
        }

        /// <summary>
        /// Test 12H.1: Runs 60-swing statistical trials comparing hit rates for
        /// <c>ToHitVsTarget</c> and <c>DefenseToHitVsTarget</c> / <c>WeaponType</c> / <c>Material</c>.
        /// </summary>
        private static void VerifyToHitAndDefenseEvasion(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            DaggerfallUnityItem accSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(accSword, MAT_HIT_ACC_WEP);
            DaggerfallUnityItem vanillaSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            DaggerfallUnityItem vanillaSilverHammer = ItemBuilder.CreateWeapon(Weapons.Warhammer, WeaponMaterialTypes.Silver);
            vanillaSilverHammer.flags |= 0x10;

            GameObject knightGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_HitKnight", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 5000, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour _, out EnemyEntity knight);
            try
            {
                ResetKnightBaseArmor(knight);
                int vanillaHits = CountHitsInSixtySwings(player, knight, vanillaSword);
                int accHits = CountHitsInSixtySwings(player, knight, accSword);

                DaggerfallUnityItem evadeCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(evadeCuirass, MAT_HIT_EVADE_ARMOR);
                knight.ItemEquipTable.EquipItem(evadeCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(knight);

                int accHitsVsEvade = CountHitsInSixtySwings(player, knight, accSword);
                int silverHammerHitsVsEvade = CountHitsInSixtySwings(player, knight, vanillaSilverHammer);

                knight.ItemEquipTable.UnequipItem(evadeCuirass);
                ResetKnightBaseArmor(knight);
                int silverHammerHitsUnarmored = CountHitsInSixtySwings(player, knight, vanillaSilverHammer);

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
        }

        /// <summary>
        /// Clears equipped armor on <paramref name="knight"/> and sets all body-part armor values to 40.
        /// </summary>
        private static void ResetKnightBaseArmor(EnemyEntity knight)
        {
            knight.ItemEquipTable.Clear();
            for (int i = 0; i != knight.ArmorValues.Length; i++)
                knight.ArmorValues[i] = 40;
        }

        /// <summary>
        /// Evaluates 60 simulated physical attack swings from <paramref name="attacker"/> against
        /// <paramref name="defender"/> with <paramref name="weapon"/> and returns the total hit count.
        /// </summary>
        private static int CountHitsInSixtySwings(PlayerEntity attacker, EnemyEntity defender, DaggerfallUnityItem weapon)
        {
            int hits = 0;
            for (int swing = 0; swing != 60; swing++)
            {
                if (FormulaHelper.CalculateAttackDamage(attacker, defender, false, 100, weapon) != 0)
                    hits++;
            }
            return hits;
        }

        /// <summary>
        /// Test 12H.2: Verifies <c>CanHitTiers</c> and <c>IgnoreMaterialCheck</c> allow Iron-tier
        /// custom weapons to damage a Daedric-gated <see cref="MobileTypes.Daedroth"/>.
        /// </summary>
        private static void VerifyTierAndIgnoreMaterialBypass(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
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
        }

        /// <summary>
        /// Test 12H.3: Verifies <c>ConditionMultiplier</c>, <c>WeightMultiplier</c>,
        /// <c>ValueMultiplier</c>, <c>DyeColor</c>, and custom material native value assignment.
        /// </summary>
        private static void VerifyItemStatAndEconomyMultipliers(ref int passed, ref int total, List<string> failures)
        {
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
        }

        /// <summary>
        /// Test 12H.4: Verifies <c>TargetWeaponTags = ["Armor"]</c> restricts loot/spawn conversion
        /// strictly to armor pieces without converting weapons.
        /// </summary>
        private static void VerifyTargetWeaponTagsSpawnFiltering(ref int passed, ref int total, List<string> failures)
        {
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
                var convertedDetails = new List<string>();
                (int convertedArmors, int convertedWeapons) = CountTaggedConversions(taggedKnight.ItemEquipTable?.EquipTable, MAT_HIT_TAG_ARMOR, convertedDetails);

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
        }

        /// <summary>
        /// Counts how many armor and weapon items in <paramref name="equipTable"/> were converted
        /// to <paramref name="targetMaterialId"/>, recording diagnostic labels in <paramref name="details"/>.
        /// </summary>
        private static (int Armors, int Weapons) CountTaggedConversions(
            DaggerfallUnityItem[] equipTable,
            string targetMaterialId,
            List<string> details)
        {
            int armors = 0;
            int weapons = 0;
            if (equipTable == null)
                return (0, 0);

            for (int i = 0; i != equipTable.Length; i++)
            {
                DaggerfallUnityItem eq = equipTable[i];
                if (eq == null)
                    continue;
                CustomMaterialDefinition eqMat = CustomMaterialRegistry.GetMaterialForItem(eq);
                if (eqMat == null)
                    continue;

                details.Add($"{eq.shortName}({eq.ItemGroup})->{eqMat.MaterialId}");
                if (eqMat.MaterialId != targetMaterialId)
                    continue;

                if (eq.ItemGroup == ItemGroups.Weapons)
                    weapons++;
                else if (eq.ItemGroup == ItemGroups.Armor)
                    armors++;
            }
            return (armors, weapons);
        }

        /// <summary>
        /// Test 12H.5: Verifies a spawned archer enemy (<see cref="MobileTypes.Centaur"/>) equipped
        /// with a custom bow deals live ranged damage to the player.
        /// </summary>
        private static void VerifyLiveEnemyArcherBowDamage(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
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

        /// <summary>
        /// Registers the five temporary materials exercised across Section 12H.
        /// </summary>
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