using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 12I: Live anti-bleed and cross-domain isolation verification covering
    /// multi-element spell non-double-stacking, target/weapon-type/material physical non-bleed,
    /// enchanting/repair/equip-callback/player-level loot gating, and an exhaustive live matrix
    /// across all 6 vanilla enemy groups (<c>Undead</c>, <c>Daedra</c>, <c>Humanoid</c>,
    /// <c>Animal/Animals</c>, <c>Atronachs</c>, and <c>Fey</c>).
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 12I.1   | Fire+Shock dual ward &amp; Elemental catch-all vs 5 spells | Each element applies only its own DR; 0 cross-bleed
    /// 12I.2   | Undead-scoped weapon &amp; Blunt/Silver ward vs non-match | Zero bonus bleed onto Knight/Rat/Daedroth or Slashing
    /// 12I.3   | CanBeEnchanted/Repaired=false, multipliers &amp; MinLevel | Blocked=0, multipliers scale, callbacks &amp; lvl gate work
    /// 12I.4   | Live offense, CanHitTargets &amp; defense across 6 groups | Bonuses, tier bypass &amp; wards apply only to own group
    /// </code>
    /// </remarks>
    internal static class Suite12_IsolationAndAntiBleedTests
    {
        private const string MAT_ISO_DUAL_ELEM = "csf_s12_iso_dual_elem";
        private const string MAT_ISO_ELEM_ONLY = "csf_s12_iso_elem_only";
        private const string MAT_ISO_UNDEAD_WEP = "csf_s12_iso_undead_wep";
        private const string MAT_ISO_BLUNT_SILVER_ARMOR = "csf_s12_iso_blunt_silver_armor";
        private const string MAT_ISO_CALLBACKS = "csf_s12_iso_callbacks";
        private const string MAT_ISO_ENCH_REPAIR = "csf_s12_iso_ench_repair";

        /// <summary>
        /// Executes all Section 12I live anti-bleed and isolation checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12I] Running 100% Live Anti-Bleed & Isolation tests (Live Spells, Live Combat Swings, Enchant/Repair/Callbacks/LevelGate)...");

            RegisterIsolationMaterials();
            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);

            player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.ShortBlade, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.BluntWeapon, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, 100);
            player.MaxHealth = Math.Max(player.MaxHealth, 1000);
            player.CurrentHealth = 1000;

            EntityEffectManager playerEffMgr = (EntityEffectManager)player.EntityBehaviour.GetComponent(typeof(EntityEffectManager));

            VerifyMultiElementSpellNonBleed(player, playerEffMgr, ref passed, ref total, failures);
            VerifyTargetAndWeaponTypeNonBleed(player, ref passed, ref total, failures);
            VerifyEnchantRepairCallbacksAndLevelGate(player, ref passed, ref total, failures);

            bool allGroupsOk = VerifyAllEnemyGroupsLiveMatrix(player, out string groupDetail);
            if (!allGroupsOk)
                Debug.LogWarning($"[12I.4-Diag] All-enemy-groups live matrix failed: {groupDetail}");

            CustomSkillTestHarness.Assert(
                allGroupsOk,
                $"12I.4: All-enemy-groups live matrix failed: {groupDetail}",
                ref passed, ref total, failures);
        }

        /// <summary>
        /// Test 12I.1: Verifies that dual-element wards (<c>Fire</c> + <c>Shock</c>) and
        /// <c>Elemental</c> catch-all wards apply only their matching elemental DR without
        /// double-stacking or bleeding onto <c>Poison</c> and <c>Magic</c>.
        /// </summary>
        private static void VerifyMultiElementSpellNonBleed(
            PlayerEntity player,
            EntityEffectManager playerEffMgr,
            ref int passed,
            ref int total,
            List<string> failures)
        {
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
                    Debug.LogWarning($"[12I.1-Diag] race={player.Race}, fire={fireLoss}/~30, shock={shockLoss}/~20, cold={coldLoss}/40, poison={poisonLoss}/40, magic={magicLoss}/40, elemFire={elemFireLoss}/~28, elemCold={elemColdLoss}/~28, elemPoison={elemPoisonLoss}/40, elemMagic={elemMagicLoss}/40");

                CustomSkillTestHarness.Assert(
                    multiElemLiveOk,
                    $"12I.1: Live multi-element spell non-bleed / non-double-stack failed (race={player.Race}, fire={fireLoss}/~30, shock={shockLoss}/~20, cold={coldLoss}, poison={poisonLoss}/40, magic={magicLoss}/40, elemFire={elemFireLoss}/~28, elemCold={elemColdLoss}, elemPoison={elemPoisonLoss}/40, elemMagic={elemMagicLoss}/40)",
                    ref passed, ref total, failures);
            }
            finally
            {
                playerEffMgr?.ClearSpellBundles();
                Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
            }
        }
        /// <summary>
        /// Test 12I.2: Verifies that <c>Undead</c>-scoped weapon bonuses and <c>CanHitTargets</c>
        /// never bleed onto non-Undead targets (<see cref="MobileTypes.Knight"/>, <see cref="MobileTypes.Rat"/>,
        /// or <see cref="MobileTypes.Daedroth"/>), and <c>Blunt</c>/<c>Silver</c> armor wards do not reduce
        /// Iron Slashing sword damage.
        /// </summary>
        private static void VerifyTargetAndWeaponTypeNonBleed(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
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

                Suite12_CombatTestFixtures.SetPermissiveHitAc(daedroth);
                int daedrothDmg = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, daedrothBeh, undeadWep);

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
                    Debug.LogWarning($"[12I.2-Diag] maxK={maxKnightHit}, maxR={maxRatHit}, maxVanLive={maxVanillaLongswordDmg}, daedDmg={daedrothDmg} (hp={daedroth.CurrentHealth}/500), swordVsArmor={maxIronSwordVsBluntSilverArmor}");

                CustomSkillTestHarness.Assert(
                    targetAndWeaponIsoLiveOk,
                    $"12I.2: Live Target/WeaponType/Material non-bleed failed (maxK={maxKnightHit}/{maxVanillaLongswordDmg}, maxR={maxRatHit}/{maxVanillaLongswordDmg}, daedDmg={daedrothDmg}, swordVsArmor={maxIronSwordVsBluntSilverArmor})",
                    ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(knightGo);
                UnityEngine.Object.DestroyImmediate(ratGo);
                UnityEngine.Object.DestroyImmediate(daedrothGo);
            }
        }

        /// <summary>
        /// Test 12I.3: Verifies <c>CanBeEnchanted = false</c>, <c>CanBeRepaired = false</c>,
        /// enchantment/repair multipliers, <c>OnEquipCallback</c>/<c>OnUnequipCallback</c> firing,
        /// and <c>MinPlayerLevel</c> loot gating.
        /// </summary>
        private static void VerifyEnchantRepairCallbacksAndLevelGate(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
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

            if (!restrictionsAndCallbacksOk)
                Debug.LogWarning($"[12I.3-Diag] Enchant/Repair/Callback/LevelGate failed: enchBlk={enchPowerBlocked}, repBlk={repairCostBlocked}, ench={actualEnch}/{expectedEnch}, repCost={repairCostScaled}, eq={equipCalls}/{unequipCalls}, lvlGate={lowLevelConverted}->{highLevelConverted}");

            CustomSkillTestHarness.Assert(
                restrictionsAndCallbacksOk,
                $"12I.3: Enchant/Repair/Callback/MinPlayerLevel check failed (enchBlk={enchPowerBlocked}, repBlk={repairCostBlocked}, ench={actualEnch}/{expectedEnch}, repCost={repairCostScaled}, eq={equipCalls}/{unequipCalls}, lvlGate={lowLevelConverted}->{highLevelConverted})",
                ref passed, ref total, failures);
        }

        /// <summary>
        /// Test 12I.4: Spawns live representatives for all 6 vanilla enemy groups (<c>Undead</c>,
        /// <c>Daedra</c>, <c>Humanoid</c>, <c>Animal/Animals</c>, <c>Atronachs</c>, and <c>Fey</c>)
        /// and verifies offensive bonuses, <c>CanHitTargets</c> tier bypass, and defensive wards
        /// apply strictly to their matching enemy group without cross-group bleed.
        /// </summary>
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
            var arena = new EnemyGroupArena
            {
                GroupNames = groupNames,
                GroupMobiles = groupMobiles,
                GroupEntityTypes = groupEntityTypes,
                Objects = new GameObject[count],
                Behaviours = new DaggerfallEntityBehaviour[count],
                Enemies = new EnemyEntity[count]
            };

            player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 50);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, 100);
            player.MaxHealth = Math.Max(player.MaxHealth, 2000);
            player.CurrentHealth = 2000;
            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);

            try
            {
                for (int i = 0; i != count; i++)
                {
                    arena.Objects[i] = Suite12_CombatTestFixtures.CreateLiveEnemy(
                        $"CSF_S12_Grp_{groupNames[i]}_{groupMobiles[i]}", groupMobiles[i], groupEntityTypes[i], WeaponMaterialTypes.Iron, 2000,
                        new Vector3(i * 2f, 0f, 4f), out arena.Behaviours[i], out arena.Enemies[i]);

                    if (groupEntityTypes[i] == EntityTypes.EnemyMonster)
                    {
                        arena.Enemies[i].SetEnemyCareer(new MobileEnemy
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
                        arena.Enemies[i].ItemEquipTable.Clear();
                        arena.Enemies[i].Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, 100);
                    }
                }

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

                    int nonMatchIdx = FindNonMatchingGroupIndex(groupNames, g);
                    if (!VerifyGroupOffenseNonBleed(player, arena, g, groupSword, out detail) ||
                        !VerifyGroupTierBypassIsolation(player, arena, g, nonMatchIdx, groupSword, out detail) ||
                        !VerifyGroupDefenseWardIsolation(player, arena, g, nonMatchIdx, armId, out detail))
                    {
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
                    if (arena.Objects[i] != null)
                        UnityEngine.Object.DestroyImmediate(arena.Objects[i]);
                }
            }
        }

        private struct EnemyGroupArena
        {
            public string[] GroupNames;
            public MobileTypes[] GroupMobiles;
            public EntityTypes[] GroupEntityTypes;
            public GameObject[] Objects;
            public DaggerfallEntityBehaviour[] Behaviours;
            public EnemyEntity[] Enemies;
        }

        /// <summary>
        /// Returns whether <paramref name="candidateGroup"/> belongs to the same target family as <paramref name="targetGroup"/>.
        /// </summary>
        private static bool IsSameTargetGroupFamily(string targetGroup, string candidateGroup)
        {
            return string.Equals(candidateGroup, targetGroup, StringComparison.OrdinalIgnoreCase) ||
                   (targetGroup.StartsWith("Animal", StringComparison.OrdinalIgnoreCase) &&
                    candidateGroup.StartsWith("Animal", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Finds the index of an enemy whose group does not match <paramref name="groupNames"/>[<paramref name="matchIdx"/>].
        /// </summary>
        private static int FindNonMatchingGroupIndex(string[] groupNames, int matchIdx)
        {
            string targetGroup = groupNames[matchIdx];
            int idx = (matchIdx + 2) % groupNames.Length;
            while (IsSameTargetGroupFamily(targetGroup, groupNames[idx]))
                idx = (idx + 1) % groupNames.Length;
            return idx;
        }

        /// <summary>
        /// Verifies offensive <c>DamageVsTarget</c> deals +30 bonus damage to <paramref name="matchIdx"/>
        /// without bleeding onto non-matching groups.
        /// </summary>
        private static bool VerifyGroupOffenseNonBleed(
            PlayerEntity player,
            EnemyGroupArena arena,
            int matchIdx,
            DaggerfallUnityItem groupSword,
            out string detail)
        {
            detail = "OK";
            int strMod = FormulaHelper.DamageModifier(player.Stats.LiveStrength);
            string targetGroup = arena.GroupNames[matchIdx];
            var groupPeaks = new int[arena.GroupNames.Length];

            for (int t = 0; t != arena.GroupNames.Length; t++)
            {
                arena.Enemies[t].MaxHealth = 2000;
                arena.Enemies[t].CurrentHealth = 2000;
                Suite12_CombatTestFixtures.SetPermissiveHitAc(arena.Enemies[t]);
                int peakDmg = 0;
                for (int swing = 0; swing != 40; swing++)
                {
                    int d = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, arena.Behaviours[t], groupSword);
                    if (d > peakDmg) peakDmg = d;
                }
                groupPeaks[t] = peakDmg;
            }

            int matchingPeak = groupPeaks[matchIdx];
            if (matchingPeak < 1 + strMod + 30)
            {
                detail = $"{targetGroup} ({arena.GroupMobiles[matchIdx]}) weapon failed to deal +30 bonus damage (peak={matchingPeak})";
                Debug.LogWarning($"[12I.4-Diag] {detail}");
                return false;
            }

            for (int t = 0; t != arena.GroupNames.Length; t++)
            {
                if (!IsSameTargetGroupFamily(targetGroup, arena.GroupNames[t]) && groupPeaks[t] > 48 && groupPeaks[t] > matchingPeak - 15)
                {
                    detail = $"{targetGroup} weapon bled bonus damage onto non-matching group {arena.GroupNames[t]} ({arena.GroupMobiles[t]}) (nonMatchPeak={groupPeaks[t]} vs matchingPeak={matchingPeak})";
                    Debug.LogWarning($"[12I.4-Diag] {detail}");
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Verifies <c>CanHitTargets</c> bypasses Daedric <c>MinMetalToHit</c> strictly for
        /// <paramref name="matchIdx"/> while remaining blocked against <paramref name="nonMatchIdx"/>.
        /// </summary>
        private static bool VerifyGroupTierBypassIsolation(
            PlayerEntity player,
            EnemyGroupArena arena,
            int matchIdx,
            int nonMatchIdx,
            DaggerfallUnityItem groupSword,
            out string detail)
        {
            detail = "OK";
            string targetGroup = arena.GroupNames[matchIdx];
            MobileEnemy origMatchMob = arena.Enemies[matchIdx].MobileEnemy;
            MobileEnemy origOtherMob = arena.Enemies[nonMatchIdx].MobileEnemy;
            try
            {
                player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
                MobileEnemy daedMatch = origMatchMob;
                daedMatch.MinMetalToHit = WeaponMaterialTypes.Daedric;
                arena.Enemies[matchIdx].SetEnemyCareer(daedMatch, arena.GroupEntityTypes[matchIdx]);

                MobileEnemy daedOther = origOtherMob;
                daedOther.MinMetalToHit = WeaponMaterialTypes.Daedric;
                arena.Enemies[nonMatchIdx].SetEnemyCareer(daedOther, arena.GroupEntityTypes[nonMatchIdx]);

                arena.Enemies[matchIdx].MaxHealth = 2000;
                arena.Enemies[matchIdx].CurrentHealth = 2000;
                arena.Enemies[nonMatchIdx].MaxHealth = 2000;
                arena.Enemies[nonMatchIdx].CurrentHealth = 2000;
                Suite12_CombatTestFixtures.SetPermissiveHitAc(arena.Enemies[matchIdx]);
                Suite12_CombatTestFixtures.SetPermissiveHitAc(arena.Enemies[nonMatchIdx]);

                int canHitMatchDmg = 0;
                for (int attempt = 0; attempt != 10 && canHitMatchDmg <= 0; attempt++)
                    canHitMatchDmg = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, arena.Behaviours[matchIdx], groupSword);

                int canHitOtherDmg = 0;
                for (int attempt = 0; attempt != 5; attempt++)
                {
                    int d = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, arena.Behaviours[nonMatchIdx], groupSword);
                    if (d > canHitOtherDmg) canHitOtherDmg = d;
                }

                if (canHitMatchDmg <= 0 || canHitOtherDmg != 0)
                {
                    detail = $"{targetGroup} CanHitTargets failed Daedric tier isolation (match[{arena.GroupMobiles[matchIdx]}]={canHitMatchDmg}, other[{arena.GroupMobiles[nonMatchIdx]}]={canHitOtherDmg})";
                    Debug.LogWarning($"[12I.4-Diag] {detail}");
                    return false;
                }
                return true;
            }
            finally
            {
                player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 50);
                arena.Enemies[matchIdx].SetEnemyCareer(origMatchMob, arena.GroupEntityTypes[matchIdx]);
                arena.Enemies[nonMatchIdx].SetEnemyCareer(origOtherMob, arena.GroupEntityTypes[nonMatchIdx]);
            }
        }

        /// <summary>
        /// Verifies defensive <c>DamageReductionVsTarget</c> and <c>DefenseToHitVsTarget</c> protect
        /// against <paramref name="matchIdx"/> without bleeding onto <paramref name="nonMatchIdx"/>.
        /// </summary>
        private static bool VerifyGroupDefenseWardIsolation(
            PlayerEntity player,
            EnemyGroupArena arena,
            int matchIdx,
            int nonMatchIdx,
            string armId,
            out string detail)
        {
            detail = "OK";
            string targetGroup = arena.GroupNames[matchIdx];

            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
            DaggerfallUnityItem groupCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(groupCuirass, armId);
            player.ItemEquipTable.EquipItem(groupCuirass, alwaysEquip: true, playEquipSounds: false);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            int wardedToHitMod = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, arena.Enemies[matchIdx], (int)BodyParts.Chest);
            int wardedDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, arena.Enemies[matchIdx], (int)BodyParts.Chest);
            int nonMatchToHitMod = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, arena.Enemies[nonMatchIdx], (int)BodyParts.Chest);
            int nonMatchDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, arena.Enemies[nonMatchIdx], (int)BodyParts.Chest);

            arena.Enemies[matchIdx].Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, 100);
            for (int i = 0; i != player.ArmorValues.Length; i++)
                player.ArmorValues[i] = 15;
            int matchingGroupHits = 0;
            for (int swing = 0; swing != 250; swing++)
            {
                if (FormulaHelper.CalculateAttackDamage(arena.Enemies[matchIdx], player, false, 100, null) != 0)
                    matchingGroupHits++;
            }

            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
            int unwardedToHitMod = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, arena.Enemies[matchIdx], (int)BodyParts.Chest);
            for (int i = 0; i != player.ArmorValues.Length; i++)
                player.ArmorValues[i] = 15;
            int unwardedGroupHits = 0;
            for (int swing = 0; swing != 250; swing++)
            {
                if (FormulaHelper.CalculateAttackDamage(arena.Enemies[matchIdx], player, false, 100, null) != 0)
                    unwardedGroupHits++;
            }

            if (wardedToHitMod != -50 || wardedDr != 15 || nonMatchToHitMod != 0 || nonMatchDr != 0 || unwardedToHitMod != 0 || matchingGroupHits >= unwardedGroupHits)
            {
                detail = $"{targetGroup} ({arena.GroupMobiles[matchIdx]}) armor ward check failed (toHit={wardedToHitMod}/{unwardedToHitMod}, dr={wardedDr}/15, nonMatchToHit={nonMatchToHitMod}/0, nonMatchDr={nonMatchDr}/0, hits={matchingGroupHits}/250 vs {unwardedGroupHits}/250)";
                Debug.LogWarning($"[12I.4-Diag] {detail}");
                return false;
            }
            return true;
        }

        /// <summary>
        /// Registers the five temporary anti-bleed and isolation materials exercised across Section 12I.
        /// </summary>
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