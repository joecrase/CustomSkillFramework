using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.Player;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 12G: Live elemental, target-group, weapon-type, and restriction anti-bleed
    /// verification ensuring wards, bonuses, and gating rules never leak across unrelated domains.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 12G.1   | Fire+Shock dual ward &amp; Elemental catch-all vs 5 spells | Each element applies only its own DR; 0 cross-bleed
    /// 12G.2   | Undead-scoped weapon &amp; Blunt/Silver ward vs non-match | Zero bonus bleed onto Knight/Rat/Daedroth or Slashing
    /// 12G.3   | CanBeEnchanted/Repaired=false, multipliers &amp; MinLevel | Blocked=0, multipliers scale, callbacks &amp; lvl gate work
    /// </code>
    /// </remarks>
    internal static class Suite12_ElementalAndTargetAntiBleedTests
    {
        /// <summary>
        /// Executes all Section 12G anti-bleed and restriction isolation checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12G] Running live Elemental, Target, WeaponType & Restriction anti-bleed tests...");

            Suite12_MaterialCatalog.RegisterIsolationMaterials();
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);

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
        }

        private static void VerifyMultiElementSpellNonBleed(
            PlayerEntity player,
            EntityEffectManager playerEffMgr,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            RaceTemplate origBirthRace = player.BirthRaceTemplate;
            int origBioMagic = player.BiographyResistMagicMod;
            int origBioPoison = player.BiographyResistPoisonMod;
            int origWillpower = player.Stats.GetPermanentStatValue(DFCareer.Stats.Willpower);
            DFCareer.Tolerance origFire = player.Career.Fire;
            DFCareer.Tolerance origFrost = player.Career.Frost;
            DFCareer.Tolerance origShock = player.Career.Shock;
            DFCareer.Tolerance origPoison = player.Career.Poison;
            DFCareer.Tolerance origMagic = player.Career.Magic;

            // Normalize racial elemental tolerances so Dark Elf, Nord, Breton, Argonian & Redguard saves evaluate identically
            player.Career.Fire = DFCareer.Tolerance.Normal;
            player.Career.Frost = DFCareer.Tolerance.Normal;
            player.Career.Shock = DFCareer.Tolerance.Normal;
            player.Career.Poison = DFCareer.Tolerance.Normal;
            player.Career.Magic = DFCareer.Tolerance.Normal;
            if (MightyMagickCompat.IsSavingThrowActive)
            {
                player.BirthRaceTemplate = CharacterDocument.GetRaceTemplate(Races.Redguard);
                player.BiographyResistMagicMod = 0;
                player.BiographyResistPoisonMod = 0;
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 50);
            }

            DaggerfallUnityItem dualWardCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Cuirass, Suite12_MaterialCatalog.MAT_ISO_DUAL_ELEM);
            player.ItemEquipTable.EquipItem(dualWardCuirass, alwaysEquip: true, playEquipSounds: false);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            try
            {
                int fireLoss = CastSelfDamage(player, ElementTypes.Fire);
                int shockLoss = CastSelfDamage(player, ElementTypes.Shock);
                int coldLoss = CastSelfDamage(player, ElementTypes.Cold);
                int poisonLoss = CastSelfDamage(player, ElementTypes.Poison);
                int magicLoss = CastSelfDamage(player, ElementTypes.Magic);

                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                DaggerfallUnityItem elemOnlyCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Cuirass, Suite12_MaterialCatalog.MAT_ISO_ELEM_ONLY);
                player.ItemEquipTable.EquipItem(elemOnlyCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

                int elemFireLoss = CastSelfDamage(player, ElementTypes.Fire);
                int elemColdLoss = CastSelfDamage(player, ElementTypes.Cold);
                int elemPoisonLoss = CastSelfDamage(player, ElementTypes.Poison);
                int elemMagicLoss = CastSelfDamage(player, ElementTypes.Magic);

                Suite13_SpellDefenseOrderTests.ScaleExpectedSpellLossRange(20, 34, out int fireMin, out int fireMax);
                Suite13_SpellDefenseOrderTests.ScaleExpectedSpellLossRange(10, 24, out int shockMin, out int shockMax);
                Suite13_SpellDefenseOrderTests.ScaleExpectedSpellLossRange(32, 40, out int baseMin, out int baseMax);
                Suite13_SpellDefenseOrderTests.ScaleExpectedSpellLossRange(18, 32, out int elemMin, out int elemMax);

                bool multiElemLiveOk =
                    fireLoss >= fireMin && fireLoss <= fireMax &&
                    shockLoss >= shockMin && shockLoss <= shockMax &&
                    coldLoss >= baseMin && coldLoss <= baseMax &&
                    poisonLoss >= baseMin && poisonLoss <= baseMax &&
                    magicLoss >= baseMin && magicLoss <= baseMax &&
                    elemFireLoss >= elemMin && elemFireLoss <= elemMax &&
                    elemColdLoss >= elemMin && elemColdLoss <= elemMax &&
                    elemPoisonLoss >= baseMin && elemPoisonLoss <= baseMax &&
                    elemMagicLoss >= baseMin && elemMagicLoss <= baseMax;

                if (!multiElemLiveOk)
                    Debug.LogWarning($"[12G.1-Diag] race={player.Race}, pWil={player.Stats.LiveWillpower}, mmMult={MightyMagickCompat.SavingThrowMultiplier}, fire={fireLoss}/{fireMin}..{fireMax}, shock={shockLoss}/{shockMin}..{shockMax}, cold={coldLoss}/{baseMin}..{baseMax}, poison={poisonLoss}/{baseMin}..{baseMax}, magic={magicLoss}/{baseMin}..{baseMax}, elemFire={elemFireLoss}/{elemMin}..{elemMax}, elemCold={elemColdLoss}/{elemMin}..{elemMax}, elemPoison={elemPoisonLoss}/{baseMin}..{baseMax}, elemMagic={elemMagicLoss}/{baseMin}..{baseMax}");

                CustomSkillTestHarness.Assert(
                    multiElemLiveOk,
                    $"12G.1: Live multi-element spell non-bleed failed (race={player.Race}, fire={fireLoss}, shock={shockLoss}, cold={coldLoss}, poison={poisonLoss}, magic={magicLoss})",
                    ref passed, ref total, failures);
            }
            finally
            {
                player.BirthRaceTemplate = origBirthRace;
                player.BiographyResistMagicMod = origBioMagic;
                player.BiographyResistPoisonMod = origBioPoison;
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, (short)origWillpower);
                player.Career.Fire = origFire;
                player.Career.Frost = origFrost;
                player.Career.Shock = origShock;
                player.Career.Poison = origPoison;
                player.Career.Magic = origMagic;
                playerEffMgr?.ClearSpellBundles();
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            }
        }

        private static int CastSelfDamage(PlayerEntity player, ElementTypes element)
        {
            player.CurrentHealth = 1000;
            LiveCombatTestFixtures.CastTouchSpell(
                player.EntityBehaviour, player.EntityBehaviour, element, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
            return 1000 - player.CurrentHealth;
        }

        private static void VerifyTargetAndWeaponTypeNonBleed(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            DaggerfallUnityItem undeadWep = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite12_MaterialCatalog.MAT_ISO_UNDEAD_WEP);
            DaggerfallUnityItem bluntSilverArmor = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite12_MaterialCatalog.MAT_ISO_BLUNT_SILVER_ARMOR);

            GameObject knightGo = LiveCombatTestFixtures.SpawnEnemyClass(
                "CSF_S12_IsoKnight", MobileTypes.Knight, 2000, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour knightBeh, out EnemyEntity knight);
            GameObject ratGo = LiveCombatTestFixtures.SpawnEnemyMonster(
                "CSF_S12_IsoRat", MobileTypes.Rat, 2000, new Vector3(0f, 0f, 4f), out DaggerfallEntityBehaviour ratBeh, out EnemyEntity rat);
            GameObject daedrothGo = LiveCombatTestFixtures.SpawnEnemyMonster(
                "CSF_S12_IsoDaedroth", MobileTypes.Daedroth, 500, new Vector3(0f, 0f, 5f), out DaggerfallEntityBehaviour daedrothBeh, out EnemyEntity daedroth, WeaponMaterialTypes.Daedric);

            try
            {
                LiveCombatTestFixtures.SetEnemyAwareOfAttacker(knightGo, player.EntityBehaviour);
                LiveCombatTestFixtures.SetEnemyAwareOfAttacker(ratGo, player.EntityBehaviour);
                LiveCombatTestFixtures.SetEnemyAwareOfAttacker(daedrothGo, player.EntityBehaviour);

                DaggerfallUnityItem baselineIronSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                int maxVanillaLongswordDmg = LiveCombatAssertionHelpers.MeasurePeakLiveSwing(player, knightBeh, knight, baselineIronSword, 16);
                int maxKnightHit = LiveCombatAssertionHelpers.MeasurePeakLiveSwing(player, knightBeh, knight, undeadWep, 16);
                int maxRatHit = LiveCombatAssertionHelpers.MeasurePeakLiveSwing(player, ratBeh, rat, undeadWep, 16);

                LiveCombatTestFixtures.SetPermissiveHitAc(daedroth);
                int daedrothDmg = LiveCombatAssertionHelpers.MeasurePeakLiveSwing(player, daedrothBeh, daedroth, undeadWep, 8);

                knight.ItemEquipTable.Clear();
                knight.ItemEquipTable.EquipItem(bluntSilverArmor, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(knight);
                DaggerfallUnityItem ironSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                int maxIronSwordVsBluntSilverArmor = LiveCombatAssertionHelpers.MeasurePeakLiveSwing(player, knightBeh, knight, ironSword, 12);

                int ceilingWithSwingVariance = Math.Max(55, maxVanillaLongswordDmg + 12);
                bool targetAndWeaponIsoLiveOk =
                    maxKnightHit > 0 && maxKnightHit <= ceilingWithSwingVariance &&
                    maxRatHit > 0 && maxRatHit <= ceilingWithSwingVariance &&
                    daedrothDmg == 0 &&
                    maxIronSwordVsBluntSilverArmor > 0;
                if (!targetAndWeaponIsoLiveOk)
                    Debug.LogWarning($"[12G.2-Diag] maxK={maxKnightHit}, maxR={maxRatHit}, maxVanLive={maxVanillaLongswordDmg}, daedDmg={daedrothDmg}, swordVsArmor={maxIronSwordVsBluntSilverArmor}");

                CustomSkillTestHarness.Assert(
                targetAndWeaponIsoLiveOk,
                $"12G.2: Live Target/WeaponType/Material non-bleed failed (maxK={maxKnightHit}/{maxVanillaLongswordDmg}, maxR={maxRatHit}/{maxVanillaLongswordDmg}, daedDmg={daedrothDmg}, swordVsArmor={maxIronSwordVsBluntSilverArmor})",
                ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(knightGo);
                UnityEngine.Object.DestroyImmediate(ratGo);
                UnityEngine.Object.DestroyImmediate(daedrothGo);
            }
        }
        private static void VerifyEnchantRepairCallbacksAndLevelGate(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            int equipCalls = 0;
            int unequipCalls = 0;
            Suite12_MaterialCatalog.RegisterCallbackMaterial(() => equipCalls++, () => unequipCalls++);
            DaggerfallUnityItem lockedCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Cuirass, Suite12_MaterialCatalog.MAT_ISO_CALLBACKS);
            lockedCuirass.currentCondition = Math.Max(1, lockedCuirass.maxCondition / 2);
            int enchPowerBlocked = FormulaHelper.GetItemEnchantmentPower(lockedCuirass);
            int repairCostBlocked = CustomMaterialItemHooks.GetEffectiveRepairCost(lockedCuirass, 50);
            DaggerfallUnityItem multSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite12_MaterialCatalog.MAT_ISO_ENCH_REPAIR);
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
            int lowLevelConverted = ProbeLevelLootConversion(5);
            int highLevelConverted = ProbeLevelLootConversion(25);
            CustomMaterialLootHook.ClearProcessedCache();
            bool restrictionsAndCallbacksOk =
            enchPowerBlocked == 0 && repairCostBlocked == 0 &&
            actualEnch == expectedEnch && repairCostScaled != 0 &&
            equipCalls == 1 && unequipCalls == 1 &&
            lowLevelConverted == 0 && highLevelConverted == 1;
            if (!restrictionsAndCallbacksOk)
                Debug.LogWarning($"[12G.3-Diag] enchBlk={enchPowerBlocked}, repBlk={repairCostBlocked}, ench={actualEnch}/{expectedEnch}, repCost={repairCostScaled}, eq={equipCalls}/{unequipCalls}, lvlGate={lowLevelConverted}->{highLevelConverted}");
            CustomSkillTestHarness.Assert(
            restrictionsAndCallbacksOk,
            $"12G.3: Enchant/Repair/Callback/MinPlayerLevel check failed (enchBlk={enchPowerBlocked}, repBlk={repairCostBlocked}, ench={actualEnch}/{expectedEnch}, eq={equipCalls}/{unequipCalls}, lvlGate={lowLevelConverted}->{highLevelConverted})",
            ref passed, ref total, failures);
        }
        private static int ProbeLevelLootConversion(int overridePlayerLevel)
        {
            var bag = new ItemCollection();
            DaggerfallUnityItem item = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            bag.AddItem(item);
            CustomMaterialLootHook.ProcessItemCollection(bag, forShop: false, overrideConversionChance: 1.0f, overridePlayerLevel: overridePlayerLevel);
            return CustomMaterialRegistry.GetMaterialForItem(item)?.MaterialId == Suite12_MaterialCatalog.MAT_ISO_ENCH_REPAIR ? 1 : 0;
        }
    }
}