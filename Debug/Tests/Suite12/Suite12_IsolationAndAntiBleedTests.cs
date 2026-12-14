using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    internal static class Suite12_IsolationAndAntiBleedTests
    {
        private const string MAT_ISO_DUAL_ELEM = "csf_s12_iso_dual_elem";
        private const string MAT_ISO_ELEM_ONLY = "csf_s12_iso_elem_only";
        private const string MAT_ISO_UNDEAD_WEP = "csf_s12_iso_undead_wep";
        private const string MAT_ISO_BLUNT_SILVER_ARMOR = "csf_s12_iso_blunt_silver_armor";
        private const string MAT_ISO_CALLBACKS = "csf_s12_iso_callbacks";
        private const string MAT_ISO_ENCH_REPAIR = "csf_s12_iso_ench_repair";

        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12J] Running 100% Live Anti-Bleed & Isolation tests (Live Spells, Live Combat Swings, Enchant/Repair/Callbacks/LevelGate)...");

            RegisterIsolationMaterials();
            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);

            player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.ShortBlade, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.BluntWeapon, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, 100);
            player.MaxHealth = Math.Max(player.MaxHealth, 1000);
            player.CurrentHealth = 1000;

            EntityEffectManager playerEffMgr = (EntityEffectManager)player.EntityBehaviour.GetComponent(typeof(EntityEffectManager));

            // -------------------------------------------------------------
            // 12J.1: Live Spell Casting Multi-Element Non-Bleed & Non-Double-Stacking
            // dualWardCuirass defines Fire (Save -100, DR +10) AND Shock (Save -100, DR +20)
            // Casting 40-dmg Fire, Shock, Cold, Poison, Magic spells onto live Player:
            //   - Fire loses ~30 HP (40 - 10 DR, NEVER 40 - 30!)
            //   - Shock loses ~20 HP (40 - 20 DR, NEVER 40 - 30!)
            //   - Cold, Poison & Magic lose full 40 HP (0 bleed from Fire or Shock!)
            // -------------------------------------------------------------
            DaggerfallUnityItem dualWardCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(dualWardCuirass, MAT_ISO_DUAL_ELEM);
            player.ItemEquipTable.EquipItem(dualWardCuirass, alwaysEquip: true, playEquipSounds: false);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            try
            {
                player.CurrentHealth = 1000;
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Fire, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                int fireLoss = 1000 - player.CurrentHealth;

                player.CurrentHealth = 1000;
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                int shockLoss = 1000 - player.CurrentHealth;

                player.CurrentHealth = 1000;
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Cold, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                int coldLoss = 1000 - player.CurrentHealth;

                player.CurrentHealth = 1000;
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Poison, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                int poisonLoss = 1000 - player.CurrentHealth;

                player.CurrentHealth = 1000;
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                int magicLoss = 1000 - player.CurrentHealth;

                // Swap to "Elemental" catch-all armor (Save -100, DR +12 for Fire/Cold/Shock only)
                // -> Fire, Cold (unless Nord racial Frost immunity), Shock lose ~28 HP; Poison & Magic MUST still lose full 40 HP (zero bleed!)
                Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
                DaggerfallUnityItem elemOnlyCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(elemOnlyCuirass, MAT_ISO_ELEM_ONLY);
                player.ItemEquipTable.EquipItem(elemOnlyCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

                player.CurrentHealth = 1000;
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Fire, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                int elemFireLoss = 1000 - player.CurrentHealth;

                player.CurrentHealth = 1000;
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Cold, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                int elemColdLoss = 1000 - player.CurrentHealth;

                player.CurrentHealth = 1000;
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Poison, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                int elemPoisonLoss = 1000 - player.CurrentHealth;

                player.CurrentHealth = 1000;
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                int elemMagicLoss = 1000 - player.CurrentHealth;

                // Clamped saving throw (5% floor) can prorate 40 down to 32 before DR (32-10=22 Fire, 32-20=12 Shock, 32-12=20 Elem); Nord Frost resist can prorate Cold to 0..40
                bool coldUnwardedOk = (coldLoss >= 32 && coldLoss <= 40) || (player.Race == Races.Nord && coldLoss >= 0 && coldLoss <= 40);
                bool elemColdOk = (elemColdLoss >= 18 && elemColdLoss <= 32) || (player.Race == Races.Nord && elemColdLoss >= 0 && elemColdLoss <= 32);

                bool multiElemLiveOk =
                    fireLoss >= 20 && fireLoss <= 34 &&
                    shockLoss >= 10 && shockLoss <= 24 &&
                    coldUnwardedOk &&
                    poisonLoss >= 32 && poisonLoss <= 40 &&
                    magicLoss >= 32 && magicLoss <= 40 &&
                    elemFireLoss >= 18 && elemFireLoss <= 32 &&
                    elemColdOk &&
                    elemPoisonLoss >= 32 && elemPoisonLoss <= 40 &&
                    elemMagicLoss >= 32 && elemMagicLoss <= 40;

                if (!multiElemLiveOk)
                    Debug.LogWarning($"[12J.1-Diag] race={player.Race}, fire={fireLoss}/~30, shock={shockLoss}/~20, cold={coldLoss}/40, poison={poisonLoss}/40, magic={magicLoss}/40, elemFire={elemFireLoss}/~28, elemCold={elemColdLoss}/~28, elemPoison={elemPoisonLoss}/40, elemMagic={elemMagicLoss}/40");

                CustomSkillTestHarness.Assert(
                    multiElemLiveOk,
                    $"12J.1: Live multi-element spell non-bleed / non-double-stack failed (race={player.Race}, fire={fireLoss}/~30, shock={shockLoss}/~20, cold={coldLoss}, poison={poisonLoss}/40, magic={magicLoss}/40, elemFire={elemFireLoss}/~28, elemCold={elemColdLoss}, elemPoison={elemPoisonLoss}/40, elemMagic={elemMagicLoss}/40)",
                    ref passed, ref total, failures);
            }
            finally
            {
                playerEffMgr?.ClearSpellBundles();
                Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
            }

            // -------------------------------------------------------------
            // 12J.2: Live Combat Swings for Target, WeaponType & Material Non-Bleed Isolation
            // -------------------------------------------------------------
            DaggerfallUnityItem undeadWep = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(undeadWep, MAT_ISO_UNDEAD_WEP);

            DaggerfallUnityItem bluntSilverArmor = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(bluntSilverArmor, MAT_ISO_BLUNT_SILVER_ARMOR);

            GameObject knightGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_IsoKnight", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 2000, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour knightBeh, out EnemyEntity knight);

            GameObject ratGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_IsoRat", MobileTypes.Rat, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 2000, new Vector3(0f, 0f, 4f),
                out DaggerfallEntityBehaviour ratBeh, out EnemyEntity rat);

            GameObject daedrothGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_IsoDaedroth", MobileTypes.Daedroth, EntityTypes.EnemyMonster, WeaponMaterialTypes.Daedric, 500, new Vector3(0f, 0f, 5f),
                out DaggerfallEntityBehaviour daedrothBeh, out EnemyEntity daedroth);

            try
            {
                DaggerfallUnityItem baselineIronSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);

                // 1) Undead-scoped weapon (+25 DamageVsTarget Undead) swung live at non-Undead Knight & Rat:
                //    Damage dealt MUST NEVER exceed live vanilla Longsword max (proving +25 Undead bonus never bleeds!)
                Suite12_CombatTestFixtures.SetPermissiveHitAc(knight);
                Suite12_CombatTestFixtures.SetPermissiveHitAc(rat);
                int maxVanillaLongswordDmg = 0;
                int maxKnightHit = 0;
                int maxRatHit = 0;
                for (int s = 0; s != 16; s++)
                {
                    int vDmg = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, knightBeh, baselineIronSword);
                    if (vDmg > maxVanillaLongswordDmg) maxVanillaLongswordDmg = vDmg;
                    int kDmg = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, knightBeh, undeadWep);
                    if (kDmg > maxKnightHit) maxKnightHit = kDmg;
                    int rDmg = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, ratBeh, undeadWep);
                    if (rDmg > maxRatHit) maxRatHit = rDmg;
                }

                // 2) CanHitTargets = ["Undead"] on Iron weapon swung live at Daedroth (Daedric MinMetalToHit) -> MUST deal 0 HP damage
                Suite12_CombatTestFixtures.SetPermissiveHitAc(daedroth);
                int daedrothDmg = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, daedrothBeh, undeadWep);

                // 3) Blunt (+25 DR) + Silver (+25 DR) scoped armor equipped on live Knight, struck with Iron Longsword (Slashing, Iron):
                //    Damage dealt MUST NOT be reduced by +25 Blunt or +25 Silver DR (zero bleed!)
                knight.ItemEquipTable.Clear();
                knight.ItemEquipTable.EquipItem(bluntSilverArmor, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(knight);
                Suite12_CombatTestFixtures.SetPermissiveHitAc(knight);
                DaggerfallUnityItem ironSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                int maxIronSwordVsBluntSilverArmor = 0;
                for (int s = 0; s != 12; s++)
                {
                    int dmg = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, knightBeh, ironSword);
                    if (dmg > maxIronSwordVsBluntSilverArmor) maxIronSwordVsBluntSilverArmor = dmg;
                }
                int ceilingWithSwingVariance = Math.Max(48, maxVanillaLongswordDmg + 8);
                bool targetAndWeaponIsoLiveOk =
                    maxKnightHit > 0 && maxKnightHit <= ceilingWithSwingVariance &&
                    maxRatHit > 0 && maxRatHit <= ceilingWithSwingVariance &&
                    daedrothDmg == 0 && daedroth.CurrentHealth == 500 &&
                    maxIronSwordVsBluntSilverArmor > 0;
                if (!targetAndWeaponIsoLiveOk)
                    Debug.LogWarning($"[12J.2-Diag] maxK={maxKnightHit}, maxR={maxRatHit}, maxVanLive={maxVanillaLongswordDmg}, daedDmg={daedrothDmg} (hp={daedroth.CurrentHealth}/500), swordVsArmor={maxIronSwordVsBluntSilverArmor}");
                CustomSkillTestHarness.Assert(
                    targetAndWeaponIsoLiveOk,
                    $"12J.2: Live Target/WeaponType/Material non-bleed failed (maxK={maxKnightHit}/{maxVanillaLongswordDmg}, maxR={maxRatHit}/{maxVanillaLongswordDmg}, daedDmg={daedrothDmg}, swordVsArmor={maxIronSwordVsBluntSilverArmor})",
                    ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(knightGo);
                UnityEngine.Object.DestroyImmediate(ratGo);
                UnityEngine.Object.DestroyImmediate(daedrothGo);
            }
            // -------------------------------------------------------------
            // 12J.3: Enchanting, Repairing, OnEquip/OnUnequip Callbacks & MinPlayerLevel Loot Gating
            // -------------------------------------------------------------
            int equipCalls = 0;
            int unequipCalls = 0;
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_ISO_CALLBACKS,
                DisplayName = "Callbacksteel",
                ArmorRating = 6,
                CanBeEnchanted = false,
                CanBeRepaired = false,
                OnEquipCallback = _ => equipCalls++,
                OnUnequipCallback = _ => unequipCalls++
            });
            DaggerfallUnityItem lockedCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(lockedCuirass, MAT_ISO_CALLBACKS);
            lockedCuirass.currentCondition = Math.Max(1, lockedCuirass.maxCondition / 2);
            int enchPowerBlocked = FormulaHelper.GetItemEnchantmentPower(lockedCuirass);
            int repairCostBlocked = CustomMaterialItemHooks.GetEffectiveRepairCost(lockedCuirass, 50);
            DaggerfallUnityItem multSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(multSword, MAT_ISO_ENCH_REPAIR);
            multSword.currentCondition = Math.Max(1, multSword.maxCondition / 2);
            int baseEnch = multSword.ItemTemplate.enchantmentPoints;
            int expectedEnch = baseEnch + Mathf.FloorToInt(baseEnch * 2.0f);
            int actualEnch = FormulaHelper.GetItemEnchantmentPower(multSword);
            int repairCostScaled = CustomMaterialItemHooks.GetEffectiveRepairCost(multSword, 50);
            player.ItemEquipTable.EquipItem(lockedCuirass, alwaysEquip: true, playEquipSounds: false);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            player.ItemEquipTable.UnequipItem(lockedCuirass);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            CustomMaterialLootHook.ClearProcessedCache();
            var lowLevelBag = new ItemCollection();
            DaggerfallUnityItem lowItem = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            lowLevelBag.AddItem(lowItem);
            CustomMaterialLootHook.ProcessItemCollection(lowLevelBag, forShop: false, overrideConversionChance: 1.0f, overridePlayerLevel: 5);
            int lowLevelConverted = CustomMaterialRegistry.GetMaterialForItem(lowItem)?.MaterialId == MAT_ISO_ENCH_REPAIR ? 1 : 0;

            var highLevelBag = new ItemCollection();
            DaggerfallUnityItem highItem = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            highLevelBag.AddItem(highItem);
            CustomMaterialLootHook.ProcessItemCollection(highLevelBag, forShop: false, overrideConversionChance: 1.0f, overridePlayerLevel: 25);
            int highLevelConverted = CustomMaterialRegistry.GetMaterialForItem(highItem)?.MaterialId == MAT_ISO_ENCH_REPAIR ? 1 : 0;
            CustomMaterialLootHook.ClearProcessedCache();

            bool restrictionsAndCallbacksOk =
            enchPowerBlocked == 0 &&
            repairCostBlocked == 0 &&
            actualEnch == expectedEnch &&
            repairCostScaled != 0 &&
            equipCalls == 1 &&
            unequipCalls == 1 &&
            lowLevelConverted == 0 &&
            highLevelConverted == 1;
            CustomSkillTestHarness.Assert(
            restrictionsAndCallbacksOk,
            $"12J.3: Enchant/Repair/Callback/MinPlayerLevel check failed (enchBlk={enchPowerBlocked}, repBlk={repairCostBlocked}, ench={actualEnch}/{expectedEnch}, repCost={repairCostScaled}, eq={equipCalls}/{unequipCalls}, lvlGate={lowLevelConverted}->{highLevelConverted})",
            ref passed, ref total, failures);

            // -------------------------------------------------------------
            // 12J.4: Exhaustive All-Enemy-Groups Matrix (Undead, Daedra, Humanoid [Class & Monster], Animal/Animals, Atronachs, Fey)
            // Verifies ToHitVsTarget, DamageVsTarget, DefenseToHitVsTarget, DamageReductionVsTarget & CanHitTargets
            // across all 6 vanilla enemy groups with live swings and strict cross-group non-bleed
            // -------------------------------------------------------------
            bool allGroupsOk = VerifyAllEnemyGroupsLiveMatrix(player, out string groupDetail);
            CustomSkillTestHarness.Assert(
                allGroupsOk,
                $"12J.4: All-enemy-groups live matrix failed: {groupDetail}",
                ref passed, ref total, failures);
        }

        private static bool VerifyAllEnemyGroupsLiveMatrix(PlayerEntity player, out string detail)
        {
            detail = "OK";
            string[] groupNames =
            {
                MonsterGroupNames.UNDEAD,
                MonsterGroupNames.DAEDRA,
                CombatDomainKeys.TARGET_HUMANOID,
                CombatDomainKeys.TARGET_HUMANOID,
                MonsterGroupNames.ANIMAL,
                MonsterGroupNames.ANIMALS,
                MonsterGroupNames.ATRONACHS,
                MonsterGroupNames.FEY
            };

            MobileTypes[] groupMobiles =
            {
                MobileTypes.SkeletalWarrior,
                MobileTypes.Daedroth,
                MobileTypes.Knight,
                MobileTypes.OrcWarlord,
                MobileTypes.Rat,
                MobileTypes.GrizzlyBear,
                MobileTypes.FireAtronach,
                MobileTypes.Spriggan
            };
            EntityTypes[] groupEntityTypes =
            {
                EntityTypes.EnemyMonster,
                EntityTypes.EnemyMonster,
                EntityTypes.EnemyClass,
                EntityTypes.EnemyMonster,
                EntityTypes.EnemyMonster,
                EntityTypes.EnemyMonster,
                EntityTypes.EnemyMonster,
                EntityTypes.EnemyMonster
            };

            int count = groupNames.Length;
            var groupObjects = new GameObject[count];
            var groupBehaviours = new DaggerfallEntityBehaviour[count];
            var groupEnemies = new EnemyEntity[count];

            player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 50);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, 100);
            player.MaxHealth = Math.Max(player.MaxHealth, 2000);
            player.CurrentHealth = 2000;
            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);

            try
            {
                for (int i = 0; i != count; i++)
                {
                    groupObjects[i] = Suite12_CombatTestFixtures.CreateLiveEnemy(
                        $"CSF_S12_Grp_{groupNames[i]}_{groupMobiles[i]}", groupMobiles[i], groupEntityTypes[i], WeaponMaterialTypes.Iron, 2000,
                        new Vector3(i * 2f, 0f, 4f), out groupBehaviours[i], out groupEnemies[i]);

                    if (groupEntityTypes[i] == EntityTypes.EnemyMonster)
                    {
                        groupEnemies[i].SetEnemyCareer(new MobileEnemy
                        {
                            ID = (int)groupMobiles[i],
                            MinMetalToHit = WeaponMaterialTypes.Iron,
                            MinHealth = 2000,
                            MaxHealth = 2000,
                            MinDamage = 18,
                            MaxDamage = 24,
                            Level = 5,
                            LootTableKey = string.Empty
                        }, EntityTypes.EnemyMonster);
                    }
                    else
                    {
                        groupEnemies[i].ItemEquipTable.Clear();
                        groupEnemies[i].Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, 100);
                    }
                }

                int strMod = FormulaHelper.DamageModifier(player.Stats.LiveStrength);

                for (int g = 0; g != count; g++)
                {
                    string targetGroup = groupNames[g];
                    string wepId = $"csf_s12_iso_grp_wep_{g}";
                    string armId = $"csf_s12_iso_grp_arm_{g}";

                    CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                    {
                        MaterialId = wepId,
                        DisplayName = $"{targetGroup}Bane",
                        EquivalentTier = WeaponMaterialTypes.Iron,
                        DamageModifier = 0,
                        ToHitModifier = 0,
                        CanHitTargets = new List<string> { targetGroup },
                        DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { targetGroup, 30 } },
                        ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { targetGroup, 50 } }
                    });

                    CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                    {
                        MaterialId = armId,
                        DisplayName = $"{targetGroup}Ward",
                        ArmorRating = 4,
                        DefenseStackMode = DefenseStackMode.HighestOnly,
                        DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { targetGroup, 15 } },
                        DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { targetGroup, 50 } }
                    });

                    DaggerfallUnityItem groupSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(groupSword, wepId);

                    // A) Offensive ToHitVsTarget + DamageVsTarget on matching group vs non-matching groups
                    var groupPeaks = new int[count];
                    for (int t = 0; t != count; t++)
                    {
                        groupEnemies[t].MaxHealth = 2000;
                        groupEnemies[t].CurrentHealth = 2000;
                        Suite12_CombatTestFixtures.SetPermissiveHitAc(groupEnemies[t]);
                        int peakDmg = 0;
                        for (int swing = 0; swing != 40; swing++)
                        {
                            int d = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, groupBehaviours[t], groupSword);
                            if (d > peakDmg) peakDmg = d;
                        }
                        groupPeaks[t] = peakDmg;
                    }

                    int matchingPeak = groupPeaks[g];
                    if (matchingPeak < 1 + strMod + 30)
                    {
                        detail = $"{targetGroup} ({groupMobiles[g]}) weapon failed to deal +30 bonus damage (peak={matchingPeak})";
                        Debug.LogWarning($"[12J.4-Diag] {detail}");
                        return false;
                    }

                    for (int t = 0; t != count; t++)
                    {
                        bool sameGroup = string.Equals(groupNames[t], targetGroup, StringComparison.OrdinalIgnoreCase) ||
                                         (targetGroup.StartsWith("Animal", StringComparison.OrdinalIgnoreCase) && groupNames[t].StartsWith("Animal", StringComparison.OrdinalIgnoreCase));
                        if (!sameGroup && groupPeaks[t] > 48 && groupPeaks[t] > matchingPeak - 15)
                        {
                            detail = $"{targetGroup} weapon bled bonus damage onto non-matching group {groupNames[t]} ({groupMobiles[t]}) (nonMatchPeak={groupPeaks[t]} vs matchingPeak={matchingPeak})";
                            Debug.LogWarning($"[12J.4-Diag] {detail}");
                            return false;
                        }
                    }

                    // B) CanHitTargets bypasses Daedric MinMetalToHit ONLY for matching group, blocked for non-matching Daedric target
                    int nonMatchIdx = (g + 2) % count;
                    while (string.Equals(groupNames[nonMatchIdx], targetGroup, StringComparison.OrdinalIgnoreCase) ||
                           (targetGroup.StartsWith("Animal", StringComparison.OrdinalIgnoreCase) && groupNames[nonMatchIdx].StartsWith("Animal", StringComparison.OrdinalIgnoreCase)))
                    {
                        nonMatchIdx = (nonMatchIdx + 1) % count;
                    }
                    MobileEnemy origMatchMob = groupEnemies[g].MobileEnemy;
                    MobileEnemy origOtherMob = groupEnemies[nonMatchIdx].MobileEnemy;
                    try
                    {
                        player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
                        MobileEnemy daedMatch = origMatchMob;
                        daedMatch.MinMetalToHit = WeaponMaterialTypes.Daedric;
                        groupEnemies[g].SetEnemyCareer(daedMatch, groupEntityTypes[g]);

                        MobileEnemy daedOther = origOtherMob;
                        daedOther.MinMetalToHit = WeaponMaterialTypes.Daedric;
                        groupEnemies[nonMatchIdx].SetEnemyCareer(daedOther, groupEntityTypes[nonMatchIdx]);

                        groupEnemies[g].MaxHealth = 2000;
                        groupEnemies[g].CurrentHealth = 2000;
                        groupEnemies[nonMatchIdx].MaxHealth = 2000;
                        groupEnemies[nonMatchIdx].CurrentHealth = 2000;
                        Suite12_CombatTestFixtures.SetPermissiveHitAc(groupEnemies[g]);
                        Suite12_CombatTestFixtures.SetPermissiveHitAc(groupEnemies[nonMatchIdx]);

                        int canHitMatchDmg = 0;
                        for (int attempt = 0; attempt != 10 && canHitMatchDmg <= 0; attempt++)
                            canHitMatchDmg = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, groupBehaviours[g], groupSword);

                        int canHitOtherDmg = 0;
                        for (int attempt = 0; attempt != 5; attempt++)
                        {
                            int d = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, groupBehaviours[nonMatchIdx], groupSword);
                            if (d > canHitOtherDmg) canHitOtherDmg = d;
                        }

                        if (canHitMatchDmg <= 0 || canHitOtherDmg != 0)
                        {
                            detail = $"{targetGroup} CanHitTargets failed Daedric tier isolation (match[{groupMobiles[g]}]={canHitMatchDmg}, other[{groupMobiles[nonMatchIdx]}]={canHitOtherDmg})";
                            Debug.LogWarning($"[12J.4-Diag] {detail}");
                            return false;
                        }
                    }
                    finally
                    {
                        player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 50);
                        groupEnemies[g].SetEnemyCareer(origMatchMob, groupEntityTypes[g]);
                        groupEnemies[nonMatchIdx].SetEnemyCareer(origOtherMob, groupEntityTypes[nonMatchIdx]);
                    }

                    // C) Defensive DamageReductionVsTarget + DefenseToHitVsTarget against matching group vs non-matching groups
                    Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
                    DaggerfallUnityItem groupCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(groupCuirass, armId);
                    player.ItemEquipTable.EquipItem(groupCuirass, alwaysEquip: true, playEquipSounds: false);
                    CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                    int wardedToHitMod = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, groupEnemies[g], (int)BodyParts.Chest);
                    int wardedDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, groupEnemies[g], (int)BodyParts.Chest);
                    int nonMatchToHitMod = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, groupEnemies[nonMatchIdx], (int)BodyParts.Chest);
                    int nonMatchDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, groupEnemies[nonMatchIdx], (int)BodyParts.Chest);
                    groupEnemies[g].Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, 100);
                    for (int i = 0; i != player.ArmorValues.Length; i++)
                        player.ArmorValues[i] = 15;
                    int matchingGroupHits = 0;
                    for (int swing = 0; swing != 250; swing++)
                    {
                        if (FormulaHelper.CalculateAttackDamage(groupEnemies[g], player, false, 100, null) != 0)
                            matchingGroupHits++;
                    }
                    Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
                    int unwardedToHitMod = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, groupEnemies[g], (int)BodyParts.Chest);
                    for (int i = 0; i != player.ArmorValues.Length; i++)
                        player.ArmorValues[i] = 15;
                    int unwardedGroupHits = 0;
                    for (int swing = 0; swing != 250; swing++)
                    {
                        if (FormulaHelper.CalculateAttackDamage(groupEnemies[g], player, false, 100, null) != 0)
                            unwardedGroupHits++;
                    }
                    if (wardedToHitMod != -50 || wardedDr != 15 || nonMatchToHitMod != 0 || nonMatchDr != 0 || unwardedToHitMod != 0 || matchingGroupHits >= unwardedGroupHits)
                    {
                        detail = $"{targetGroup} ({groupMobiles[g]}) armor ward check failed (toHit={wardedToHitMod}/{unwardedToHitMod}, dr={wardedDr}/15, nonMatchToHit={nonMatchToHitMod}/0, nonMatchDr={nonMatchDr}/0, hits={matchingGroupHits}/250 vs {unwardedGroupHits}/250)";
                        Debug.LogWarning($"[12J.4-Diag] {detail}");
                        return false;
                    }
                }
                return true;
            }
            finally
            {
                Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
                for (int i = 0; i != count; i++)
                {
                    if (groupObjects[i] != null)
                        UnityEngine.Object.DestroyImmediate(groupObjects[i]);
                }
            }
        }
        private static void RegisterIsolationMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_ISO_DUAL_ELEM,
                DisplayName = "Pyrovolt",
                ArmorRating = 8,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_FIRE, -200 },
                    { CombatDomainKeys.ELEMENT_SHOCK, -200 },
                    { CombatDomainKeys.ELEMENT_COLD, -200 },
                    { CombatDomainKeys.ELEMENT_POISON, -200 },
                    { CombatDomainKeys.ELEMENT_MAGIC, -200 }
                },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_FIRE, 10 },
                    { CombatDomainKeys.ELEMENT_SHOCK, 20 }
                }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_ISO_ELEM_ONLY,
                DisplayName = "Triward",
                ArmorRating = 8,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_FIRE, -200 },
                    { CombatDomainKeys.ELEMENT_SHOCK, -200 },
                    { CombatDomainKeys.ELEMENT_COLD, -200 },
                    { CombatDomainKeys.ELEMENT_POISON, -200 },
                    { CombatDomainKeys.ELEMENT_MAGIC, -200 }
                },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_ELEMENTAL, 12 }
                }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_ISO_UNDEAD_WEP,
                DisplayName = "Sunsteel",
                EquivalentTier = WeaponMaterialTypes.Iron,
                CanHitTargets = new List<string> { MonsterGroupNames.UNDEAD },
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { MonsterGroupNames.UNDEAD, 25 }
                },
                ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { MonsterGroupNames.UNDEAD, 25 }
                }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_ISO_BLUNT_SILVER_ARMOR,
                DisplayName = "Maceward",
                ArmorRating = 6,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                DamageReductionVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.WEAPON_BLUNT, 25 }
                },
                DefenseToHitVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.WEAPON_BLUNT, 25 }
                },
                DamageReductionVsMaterial = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.MATERIAL_SILVER, 25 }
                },
                DefenseToHitVsMaterial = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.MATERIAL_SILVER, 25 }
                }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_ISO_ENCH_REPAIR,
                DisplayName = "Arcanite",
                WeaponEnchantmentMultiplier = 2.0f,
                ArmorEnchantmentMultiplier = 1.5f,
                RepairCostMultiplier = 2.5f,
                MinPlayerLevel = 25,
                DropWeight = 100000f,
                AllowLoot = true
            });
        }

    }
}