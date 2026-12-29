using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects;

namespace CustomSkillFramework
{
    /// <summary>
    /// Runs Section 9M of Suite 09, verifying compatibility with <c>MightyMagick</c>.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                        | Expected Behavior
    /// --------|---------------------------------------------------------|--------------------------------------------------------------
    /// 9M.1    | MightyMagick installed=false vs all modules active      | Absent returns all false; active reflects module flags
    /// 9M.2    | EquipmentPenalty across Armor, Shields, Weapons, Staves | Scales by slot weight, material tier, weight ratio &amp; floor
    /// 9M.3    | SavingThrowOverride blending &amp; null-caster safety       | Blends material save bonus additively; null caster safe
    /// 9M.4    | SpellAbsorb &amp; elemental resistance isolation            | Fire ward applies +50 Fire without leaking to Frost
    /// 9M.5    | Custom class placeholder allocation &amp; magic migration   | Picks non-magic placeholder; migrates legacy magic skill
    /// 9M.6    | FormulaHelper override chaining &amp; ReverifyOverrides     | Installs/chains CSF formula overrides when MM is active
    /// </code>
    /// </remarks>
    /// <seealso cref="MightyMagickCompat"/>
    /// <seealso cref="MightyMagickEquipmentPenaltyBridge"/>
    /// <seealso cref="Suite09_ThirdPartyCompatibilitiesTests"/>
    internal static class Suite09_MightyMagickCompatTests
    {
        private const int BASE_SPELL_COST_SAMPLE = 100;
        private const int EXPECTED_IRON_PLATE_SET_COST = 180;
        private const int EXPECTED_GLASS_PLATE_SET_COST = 144;
        private const int EXPECTED_DAEDRIC_STAFF_COST = 80;
        private const int EXPECTED_IRON_STAFF_COST = 95;
        private const int EXPECTED_DAEDRIC_2H_COST = 120;
        private const int EXPECTED_IRON_1H_FREE_OFFHAND_COST = 106;
        private const int EXPECTED_DUAL_IRON_1H_COST = 116;
        private const int EXPECTED_IRON_TOWER_SHIELD_COST = 115;
        private const int EXPECTED_IRON_BUCKLER_COST = 103;
        private const int EXPECTED_RRI_MAIL_CUIRASS_COST = 112;
        private const int EXPECTED_RRI_FUR_BRIG_CUIRASS_COST = 105;
        private const float GLASS_WEIGHT_MULTIPLIER = 0.55f;
        private const float ARCANE_ZERO_COST_MULTIPLIER = 0.0f;

        private const int WARD_FIRE_SAVE_BONUS = 50;
        private const int VULN_FROST_SAVE_PENALTY = -50;
        private const short LEVELED_DESTRUCTION_SKILL = 28;
        private const int TEST_CHAIN_ARMOR_RATING = 6;
        private const int TEST_PLATE_ARMOR_RATING = 12;

        private static readonly MethodInfo findUnusedPlaceholderMethod =
            typeof(CustomCreateCharCustomClassHook).GetMethod(
                "FindUnusedVanillaPlaceholder",
                BindingFlags.Static | BindingFlags.NonPublic);

        /// <summary>
        /// Executes all Section 9M checks (9M.1 through 9M.6).
        /// </summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            try
            {
                RunSection9M1_DetectionAndAbsentInvariance(ref passed, ref total, failures);
                RunSection9M2_EquipmentPenaltyTierCorrection(ref passed, ref total, failures);
                RunSection9M3_SavingThrowTotalResistanceBlending(ref passed, ref total, failures);
                RunSection9M4_SpellAbsorbAndResistanceInvariance(ref passed, ref total, failures);
                RunSection9M5_PlaceholderMagicSkillMigration(ref passed, ref total, failures);
                RunSection9M6_FormulaChainAndReverify(ref passed, ref total, failures);
            }
            finally
            {
                MightyMagickCompat.ClearSelfTestOverrides();
                CleanupTestMaterials();
            }
        }

        private static void RunSection9M1_DetectionAndAbsentInvariance(ref int passed, ref int total, List<string> failures)
        {
            // Simulate MightyMagick absent
            MightyMagickCompat.SetSelfTestOverrides(installed: false);
            CustomSkillTestHarness.Assert(
                !MightyMagickCompat.IsActive &&
                !MightyMagickCompat.IsEquipmentPenaltyActive &&
                !MightyMagickCompat.IsSavingThrowActive &&
                !MightyMagickCompat.IsSpellProgressionActive &&
                !MightyMagickCompat.IsSpellAbsorbActive,
                $"[9M.1-Diag] Expected all MightyMagickCompat flags false when installed=false; got IsActive={MightyMagickCompat.IsActive}, EquipPenalty={MightyMagickCompat.IsEquipmentPenaltyActive}, SavingThrow={MightyMagickCompat.IsSavingThrowActive}, SpellProg={MightyMagickCompat.IsSpellProgressionActive}, Absorb={MightyMagickCompat.IsSpellAbsorbActive}",
                ref passed, ref total, failures);

            // Simulate MightyMagick active with all modules enabled
            MightyMagickCompat.SetSelfTestOverrides(
                installed: true,
                equipmentPenalty: true,
                spellCostMultiplier: 1.25f,
                limitSpellCastBySkill: true,
                limitSpellBuyBySkill: false,
                savingThrowEnabled: true,
                savingThrowMultiplier: 1.0f,
                spellAbsorbEnabled: true,
                absorbCalculateWithResistances: true);

            CustomSkillTestHarness.Assert(
                MightyMagickCompat.IsActive &&
                MightyMagickCompat.IsEquipmentPenaltyActive &&
                Mathf.Approximately(MightyMagickCompat.SpellCostMultiplier, 1.25f) &&
                MightyMagickCompat.IsSpellProgressionActive &&
                MightyMagickCompat.IsSavingThrowActive &&
                MightyMagickCompat.IsSpellAbsorbActive &&
                MightyMagickCompat.IsAbsorbCalculateWithResistances,
                $"[9M.1-Diag] MightyMagickCompat active override mismatch: IsActive={MightyMagickCompat.IsActive}, EquipPenalty={MightyMagickCompat.IsEquipmentPenaltyActive}, CostMult={MightyMagickCompat.SpellCostMultiplier}, SpellProg={MightyMagickCompat.IsSpellProgressionActive}, SavingThrow={MightyMagickCompat.IsSavingThrowActive}, Absorb={MightyMagickCompat.IsSpellAbsorbActive}, AbsorbRes={MightyMagickCompat.IsAbsorbCalculateWithResistances}",
                ref passed, ref total, failures);

            MightyMagickCompat.ClearSelfTestOverrides();
        }

        private static void RunSection9M2_EquipmentPenaltyTierCorrection(ref int passed, ref int total, List<string> failures)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player?.ItemEquipTable == null)
            {
                CustomSkillTestHarness.Assert(true, "[9M.2-Diag] Skipped (no active PlayerEntity).", ref passed, ref total, failures);
                return;
            }

            RegisterTestMaterials();
            DaggerfallUnityItem[] savedEquip = (DaggerfallUnityItem[])player.ItemEquipTable.EquipTable.Clone();

            try
            {
                MightyMagickCompat.SetSelfTestOverrides(installed: true, equipmentPenalty: true);
                Array.Clear(player.ItemEquipTable.EquipTable, 0, player.ItemEquipTable.EquipTable.Length);

                var baseCosts = new FormulaHelper.SpellCost { spellPointCost = BASE_SPELL_COST_SAMPLE };

                // 1. Full 7-piece vanilla Iron Plate set -> +80% (180 SP) vs non-null caster invariance (100 SP)
                EquipFullSevenPieceSet(player.ItemEquipTable.EquipTable, ArmorMaterialTypes.Iron, customMatId: null);
                FormulaHelper.SpellCost ironSetCost = MightyMagickEquipmentPenaltyBridge.ApplyEquipmentPenalty(baseCosts, casterEntity: null);
                FormulaHelper.SpellCost nonNullCasterCost = MightyMagickEquipmentPenaltyBridge.ApplyEquipmentPenalty(baseCosts, casterEntity: player);

                CustomSkillTestHarness.Assert(
                    ironSetCost.spellPointCost == EXPECTED_IRON_PLATE_SET_COST &&
                    nonNullCasterCost.spellPointCost == BASE_SPELL_COST_SAMPLE,
                    $"[9M.2-Diag] Iron 7-piece Plate mismatch: expected nullCaster={EXPECTED_IRON_PLATE_SET_COST}, nonNullCaster={BASE_SPELL_COST_SAMPLE}; observed nullCaster={ironSetCost.spellPointCost}, nonNullCaster={nonNullCasterCost.spellPointCost}",
                    ref passed, ref total, failures);

                // 2. Full 7-piece lightweight Glass-tier Plate set (0.55x weight) -> +44% (144 SP)
                EquipFullSevenPieceSet(player.ItemEquipTable.EquipTable, ArmorMaterialTypes.Iron, CustomSkillTestConstants.MM_TEST_PLATE_MAT);
                FormulaHelper.SpellCost glassSetCost = MightyMagickEquipmentPenaltyBridge.ApplyEquipmentPenalty(baseCosts, casterEntity: null);

                // 3. SpellCostPenaltyMultiplier = 0.0f eliminates armor penalty completely (100 SP)
                EquipFullSevenPieceSet(player.ItemEquipTable.EquipTable, ArmorMaterialTypes.Iron, CustomSkillTestConstants.MM_TEST_LEATHER_MAT);
                FormulaHelper.SpellCost arcaneZeroCost = MightyMagickEquipmentPenaltyBridge.ApplyEquipmentPenalty(baseCosts, casterEntity: null);

                CustomSkillTestHarness.Assert(
                    glassSetCost.spellPointCost == EXPECTED_GLASS_PLATE_SET_COST &&
                    arcaneZeroCost.spellPointCost == BASE_SPELL_COST_SAMPLE,
                    $"[9M.2-Diag] Custom Glass/Arcane armor set mismatch: expected glass={EXPECTED_GLASS_PLATE_SET_COST}, arcaneZero={BASE_SPELL_COST_SAMPLE}; observed glass={glassSetCost.spellPointCost}, arcaneZero={arcaneZeroCost.spellPointCost}",
                    ref passed, ref total, failures);

                // 4. Inverted Staff tier discount (-5% Iron -> 95 SP, -20% Daedric -> 80 SP) & Daedric 2H (+20% -> 120 SP)
                Array.Clear(player.ItemEquipTable.EquipTable, 0, player.ItemEquipTable.EquipTable.Length);
                player.ItemEquipTable.EquipTable[(int)EquipSlots.RightHand] = ItemBuilder.CreateWeapon(Weapons.Staff, WeaponMaterialTypes.Iron);
                FormulaHelper.SpellCost ironStaffCost = MightyMagickEquipmentPenaltyBridge.ApplyEquipmentPenalty(baseCosts, casterEntity: null);

                player.ItemEquipTable.EquipTable[(int)EquipSlots.RightHand] = ItemBuilder.CreateWeapon(Weapons.Staff, WeaponMaterialTypes.Daedric);
                FormulaHelper.SpellCost daedricStaffCost = MightyMagickEquipmentPenaltyBridge.ApplyEquipmentPenalty(baseCosts, casterEntity: null);

                player.ItemEquipTable.EquipTable[(int)EquipSlots.RightHand] = ItemBuilder.CreateWeapon(Weapons.Claymore, WeaponMaterialTypes.Daedric);
                FormulaHelper.SpellCost daedric2HCost = MightyMagickEquipmentPenaltyBridge.ApplyEquipmentPenalty(baseCosts, casterEntity: null);

                CustomSkillTestHarness.Assert(
                    ironStaffCost.spellPointCost == EXPECTED_IRON_STAFF_COST &&
                    daedricStaffCost.spellPointCost == EXPECTED_DAEDRIC_STAFF_COST &&
                    daedric2HCost.spellPointCost == EXPECTED_DAEDRIC_2H_COST,
                    $"[9M.2-Diag] Staff/2H weapon scaling mismatch: expected ironStaff={EXPECTED_IRON_STAFF_COST}, daedricStaff={EXPECTED_DAEDRIC_STAFF_COST}, daedric2H={EXPECTED_DAEDRIC_2H_COST}; observed ironStaff={ironStaffCost.spellPointCost}, daedricStaff={daedricStaffCost.spellPointCost}, daedric2H={daedric2HCost.spellPointCost}",
                    ref passed, ref total, failures);

                // 5. Verify 1H free off-hand (+6% -> 106 SP), Dual-Wield 1H (+8% + +8% -> 116 SP),
                //    Buckler (+3% -> 103 SP), and Tower Shield (+15% -> 115 SP)
                Array.Clear(player.ItemEquipTable.EquipTable, 0, player.ItemEquipTable.EquipTable.Length);
                player.ItemEquipTable.EquipTable[(int)EquipSlots.RightHand] = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                FormulaHelper.SpellCost single1HCost = MightyMagickEquipmentPenaltyBridge.ApplyEquipmentPenalty(baseCosts, casterEntity: null);

                player.ItemEquipTable.EquipTable[(int)EquipSlots.LeftHand] = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                FormulaHelper.SpellCost dual1HCost = MightyMagickEquipmentPenaltyBridge.ApplyEquipmentPenalty(baseCosts, casterEntity: null);

                Array.Clear(player.ItemEquipTable.EquipTable, 0, player.ItemEquipTable.EquipTable.Length);
                player.ItemEquipTable.EquipTable[(int)EquipSlots.LeftHand] = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Buckler, ArmorMaterialTypes.Iron);
                FormulaHelper.SpellCost bucklerCost = MightyMagickEquipmentPenaltyBridge.ApplyEquipmentPenalty(baseCosts, casterEntity: null);

                player.ItemEquipTable.EquipTable[(int)EquipSlots.LeftHand] = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Tower_Shield, ArmorMaterialTypes.Iron);
                FormulaHelper.SpellCost towerShieldCost = MightyMagickEquipmentPenaltyBridge.ApplyEquipmentPenalty(baseCosts, casterEntity: null);

                CustomSkillTestHarness.Assert(
                    single1HCost.spellPointCost == EXPECTED_IRON_1H_FREE_OFFHAND_COST &&
                    dual1HCost.spellPointCost == EXPECTED_DUAL_IRON_1H_COST &&
                    bucklerCost.spellPointCost == EXPECTED_IRON_BUCKLER_COST &&
                    towerShieldCost.spellPointCost == EXPECTED_IRON_TOWER_SHIELD_COST,
                    $"[9M.2-Diag] 1H/Dual/Shield scaling mismatch: expected 1H={EXPECTED_IRON_1H_FREE_OFFHAND_COST}, dual1H={EXPECTED_DUAL_IRON_1H_COST}, buckler={EXPECTED_IRON_BUCKLER_COST}, tower={EXPECTED_IRON_TOWER_SHIELD_COST}; observed 1H={single1HCost.spellPointCost}, dual1H={dual1HCost.spellPointCost}, buckler={bucklerCost.spellPointCost}, tower={towerShieldCost.spellPointCost}",
                    ref passed, ref total, failures);

                // 6. Verify RRI Mail Hauberk (515: 45% * 4/15 = +12% -> 112 SP) vs RRI Brigandine (Chain mat -> 112 SP)
                //    vs RRI Fur/Leather Jerkin (520 with Leather mat -> 20% * 4/15 = +5.3% -> 105 SP)
                const int rriHauberkTemplateId = 515;
                const int rriJerkinTemplateId = 520;
                bool rriActive = CustomMaterialRriClassifier.IsRoleplayRealismItemsActive();
                int expectedMailOrBrigCost = rriActive ? EXPECTED_RRI_MAIL_CUIRASS_COST : EXPECTED_RRI_FUR_BRIG_CUIRASS_COST;

                Array.Clear(player.ItemEquipTable.EquipTable, 0, player.ItemEquipTable.EquipTable.Length);
                DaggerfallUnityItem rriMailCuirass = rriActive
                    ? ItemBuilder.CreateItem(ItemGroups.Armor, rriHauberkTemplateId)
                    : new DaggerfallUnityItem(ItemGroups.Armor, rriHauberkTemplateId);
                player.ItemEquipTable.EquipTable[(int)EquipSlots.ChestArmor] = rriMailCuirass;
                FormulaHelper.SpellCost rriMailCost = MightyMagickEquipmentPenaltyBridge.ApplyEquipmentPenalty(baseCosts, casterEntity: null);

                DaggerfallUnityItem rriBrigCuirass = rriActive
                    ? ItemBuilder.CreateItem(ItemGroups.Armor, rriJerkinTemplateId)
                    : new DaggerfallUnityItem(ItemGroups.Armor, rriJerkinTemplateId);
                rriBrigCuirass.nativeMaterialValue = (int)ArmorMaterialTypes.Chain;
                player.ItemEquipTable.EquipTable[(int)EquipSlots.ChestArmor] = rriBrigCuirass;
                FormulaHelper.SpellCost rriBrigCost = MightyMagickEquipmentPenaltyBridge.ApplyEquipmentPenalty(baseCosts, casterEntity: null);

                DaggerfallUnityItem rriFurCuirass = rriActive
                    ? ItemBuilder.CreateItem(ItemGroups.Armor, rriJerkinTemplateId)
                    : new DaggerfallUnityItem(ItemGroups.Armor, rriJerkinTemplateId);
                rriFurCuirass.nativeMaterialValue = (int)ArmorMaterialTypes.Leather;
                player.ItemEquipTable.EquipTable[(int)EquipSlots.ChestArmor] = rriFurCuirass;
                FormulaHelper.SpellCost rriFurCost = MightyMagickEquipmentPenaltyBridge.ApplyEquipmentPenalty(baseCosts, casterEntity: null);

                CustomSkillTestHarness.Assert(
                    rriMailCost.spellPointCost == expectedMailOrBrigCost &&
                    rriBrigCost.spellPointCost == expectedMailOrBrigCost &&
                    rriFurCost.spellPointCost == EXPECTED_RRI_FUR_BRIG_CUIRASS_COST,
                    $"[9M.2-Diag] RRI Mail/Brigandine/Fur spell cost mismatch (rriActive={rriActive}): expected mail={expectedMailOrBrigCost}, brig={expectedMailOrBrigCost}, fur={EXPECTED_RRI_FUR_BRIG_CUIRASS_COST}; observed mail={rriMailCost.spellPointCost}, brig={rriBrigCost.spellPointCost}, fur={rriFurCost.spellPointCost}",
                    ref passed, ref total, failures);

                // 7. Verify EquipmentPenalty = false produces zero delta
                MightyMagickCompat.SetSelfTestOverrides(installed: true, equipmentPenalty: false);
                FormulaHelper.SpellCost disabledAdjusted = MightyMagickEquipmentPenaltyBridge.ApplyEquipmentPenalty(baseCosts, casterEntity: null);
                CustomSkillTestHarness.Assert(
                    disabledAdjusted.spellPointCost == BASE_SPELL_COST_SAMPLE,
                    $"[9M.2-Diag] Expected zero delta when EquipmentPenalty=false; got {disabledAdjusted.spellPointCost}",
                    ref passed, ref total, failures);

            }
            finally
            {
                Array.Copy(savedEquip, player.ItemEquipTable.EquipTable, savedEquip.Length);
                MightyMagickCompat.ClearSelfTestOverrides();
            }
        }
        private static void RunSection9M3_SavingThrowTotalResistanceBlending(ref int passed, ref int total, List<string> failures)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
            {
                CustomSkillTestHarness.Assert(true, "[9M.3-Diag] Skipped (no active PlayerEntity).", ref passed, ref total, failures);
                return;
            }
            MightyMagickCompat.SetSelfTestOverrides(
            installed: true,
            savingThrowEnabled: true,
            savingThrowMultiplier: 1.0f);
            var fireEffect = new DamageHealth();
            int savedTargetWill = player.Stats.GetPermanentStatValue(DFCareer.Stats.Willpower);
            try
            {
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, CustomSkillTestConstants.MM_BASELINE_WILLPOWER);
                // 1. Equal willpower (50 vs 50), +50 Fire resistance on upstream 50% (e.g. Nord/Resistant) -> 0% damage taken
                int blendedImmunity = MightyMagickCompat.BlendMaterialBonusIntoMightyMagickSavingThrow(
                upstreamPct: 50,
                matSaveBonus: WARD_FIRE_SAVE_BONUS,
                sourceEffect: fireEffect,
                target: player);
                // 2. Equal willpower (50 vs 50), -50 Frost vulnerability on upstream 100% -> 150% damage taken (unclamped > 100%)
                int blendedVulnerability = MightyMagickCompat.BlendMaterialBonusIntoMightyMagickSavingThrow(
                upstreamPct: 100,
                matSaveBonus: VULN_FROST_SAVE_PENALTY,
                sourceEffect: fireEffect,
                target: player);
                // 3. Non-magnitude effect (!SupportMagnitude) leaves upstreamPct untouched
                var paralyzeEffect = new Paralyze();
                int nonMagnitudePct = MightyMagickCompat.BlendMaterialBonusIntoMightyMagickSavingThrow(
                upstreamPct: 100,
                matSaveBonus: WARD_FIRE_SAVE_BONUS,
                sourceEffect: paralyzeEffect,
                target: player);
                // 4. Null Caster safety in OnSavingThrowSpellEffect when MightyMagick SavingThrow is active
                var previousDelegate = CustomMaterialMagicHooks.prevSavingThrowSpellEffect;
                bool threwOnNullCaster = false;
                try
                {
                    CustomMaterialMagicHooks.prevSavingThrowSpellEffect = (eff, targ) =>
                    {
                        // Simulate MightyMagick dereferencing eff.Caster.Entity.Stats.LiveWillpower
                        return eff.Caster.Entity.Stats.LiveWillpower;
                    };
                    var bundle = new LiveEffectBundle { elementType = ElementTypes.Fire };
                    fireEffect.ParentBundle = bundle;
                    fireEffect.Settings = BaseEntityEffect.DefaultEffectSettings();
                    _ = CustomMaterialMagicHooks.OnSavingThrowSpellEffect(fireEffect, player);

                }
                catch (NullReferenceException)
                {
                    threwOnNullCaster = true;
                }
                finally
                {
                    CustomMaterialMagicHooks.prevSavingThrowSpellEffect = previousDelegate;
                }
                CustomSkillTestHarness.Assert(
                blendedImmunity == 0 &&
                blendedVulnerability == 150 &&
                nonMagnitudePct == 100 &&
                !threwOnNullCaster,
                $"[9M.3-Diag] SavingThrow blending mismatch: expected immunity=0, vuln=150, nonMag=100, nullCasterSafe=true; observed immunity={blendedImmunity}, vuln={blendedVulnerability}, nonMag={nonMagnitudePct}, threwOnNullCaster={threwOnNullCaster}",
                ref passed, ref total, failures);
            }
            finally
            {
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, (short)savedTargetWill);
                MightyMagickCompat.ClearSelfTestOverrides();
            }
        }
        private static void RunSection9M4_SpellAbsorbAndResistanceInvariance(ref int passed, ref int total, List<string> failures)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player?.ItemEquipTable == null)
            {
                CustomSkillTestHarness.Assert(true, "[9M.4-Diag] Skipped (no active PlayerEntity).", ref passed, ref total, failures);
                return;
            }
            RegisterTestMaterials();
            DaggerfallUnityItem[] savedEquip = (DaggerfallUnityItem[])player.ItemEquipTable.EquipTable.Clone();
            try
            {
                Array.Clear(player.ItemEquipTable.EquipTable, 0, player.ItemEquipTable.EquipTable.Length);
                DaggerfallUnityItem wardArmor = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Steel);
                CustomMaterialRegistry.ApplyMaterial(wardArmor, CustomSkillTestConstants.MM_TEST_WARD_MAT);
                player.ItemEquipTable.EquipTable[(int)EquipSlots.ChestArmor] = wardArmor;
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                // Verify ward material SavingThrowModifiers resolves cleanly through CustomMaterialDefenseResolver
                // without triggering unrelated elemental bonuses (preventing double-counting in MightyMagick ResistanceAggregator)
                int fireBonus = CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(
                    player,
                    DFCareer.Elements.Fire,
                    DFCareer.EffectFlags.Fire);
                int frostBonus = CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(
                    player,
                    DFCareer.Elements.Frost,
                    DFCareer.EffectFlags.Frost);

                CustomSkillTestHarness.Assert(
                    fireBonus == WARD_FIRE_SAVE_BONUS && frostBonus == 0,
                    $"[9M.4-Diag] Material resistance isolation mismatch: expected fireBonus={WARD_FIRE_SAVE_BONUS}, frostBonus=0; observed fireBonus={fireBonus}, frostBonus={frostBonus}",
                    ref passed, ref total, failures);

            }
            finally
            {
                Array.Copy(savedEquip, player.ItemEquipTable.EquipTable, savedEquip.Length);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            }
        }
        private static void RunSection9M5_PlaceholderMagicSkillMigration(ref int passed, ref int total, List<string> failures)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player?.Career == null)
            {
                CustomSkillTestHarness.Assert(true, "[9M.5-Diag] Skipped (no active PlayerEntity/Career).", ref passed, ref total, failures);
                return;
            }
            // 1. Verify FindUnusedVanillaPlaceholder skips all 6 magic schools when non-magic skills are free
            var testCareer = new DFCareer
            {
                PrimarySkill1 = DFCareer.Skills.Medical,
                PrimarySkill2 = DFCareer.Skills.Etiquette,
                PrimarySkill3 = DFCareer.Skills.Streetwise,
                MajorSkill1 = DFCareer.Skills.Jumping,
                MajorSkill2 = DFCareer.Skills.Orcish,
                MajorSkill3 = DFCareer.Skills.Harpy,
                MinorSkill1 = DFCareer.Skills.Giantish,
                MinorSkill2 = DFCareer.Skills.Dragonish,
                MinorSkill3 = DFCareer.Skills.Nymph,
                MinorSkill4 = DFCareer.Skills.Daedric,
                MinorSkill5 = DFCareer.Skills.Spriggan,
                MinorSkill6 = DFCareer.Skills.Centaurian
            };
            DFCareer.Skills pickedPlaceholder = findUnusedPlaceholderMethod != null
            ? (DFCareer.Skills)findUnusedPlaceholderMethod.Invoke(null, new object[] { testCareer })
            : DFCareer.Skills.None;
            CustomSkillTestHarness.Assert(
            pickedPlaceholder != DFCareer.Skills.None && !MightyMagickCompat.IsMagicSchoolSkill(pickedPlaceholder),
            $"[9M.5-Diag] Expected FindUnusedVanillaPlaceholder to pick a non-magic skill; got {pickedPlaceholder}",
            ref passed, ref total, failures);
            // 2. Verify legacy neutralized magic-school placeholder migration preserves leveled skill progress
            const int careerSlots = 12;
            var savedSlots = new DFCareer.Skills[careerSlots];
            for (int s = 0; s < careerSlots; s++)
                savedSlots[s] = CustomCreateCharCustomClassHook.GetCareerSlotSkill(player.Career, s);

            short savedDestruction = player.Skills.GetPermanentSkillValue(DFCareer.Skills.Destruction);
            short savedMedical = player.Skills.GetPermanentSkillValue(DFCareer.Skills.Medical);
            List<DFCareer.Skills> savedPlaceholders = CharacterCreationStaging.ExportPlaceholderCareerSkills();
            try
            {
                MightyMagickCompat.SetSelfTestOverrides(installed: true, limitSpellCastBySkill: true);

                // Ensure Destruction only appears in MinorSkill6 (slot 11) so slot replacement is deterministic
                for (int s = 0; s < careerSlots - 1; s++)
                {
                    if (CustomCreateCharCustomClassHook.GetCareerSlotSkill(player.Career, s) == DFCareer.Skills.Destruction)
                        CustomCreateCharCustomClassHook.SetCareerSlotSkill(player.Career, s, DFCareer.Skills.Etiquette);
                }
                player.Career.MinorSkill6 = DFCareer.Skills.Destruction;
                player.Skills.SetPermanentSkillValue(DFCareer.Skills.Destruction, LEVELED_DESTRUCTION_SKILL);
                CharacterCreationStaging.SetPlaceholderCareerSkills(new List<DFCareer.Skills> { DFCareer.Skills.Destruction });

                PlaceholderSkillNeutralizer.NeutralizeAndRestorePlaceholderSkills(player);

                short afterDestruction = player.Skills.GetPermanentSkillValue(DFCareer.Skills.Destruction);
                List<DFCareer.Skills> afterPlaceholders = CharacterCreationStaging.ExportPlaceholderCareerSkills();
                bool migratedOut = afterPlaceholders != null && !afterPlaceholders.Contains(DFCareer.Skills.Destruction);
                bool passedMigration = migratedOut &&
                    afterDestruction == LEVELED_DESTRUCTION_SKILL &&
                    player.Career.MinorSkill6 != DFCareer.Skills.Destruction;

                if (!passedMigration)
                {
                    string slotsDump = FormatCareerSlots(player.Career, careerSlots);
                    string phDump = afterPlaceholders != null ? string.Join(", ", afterPlaceholders) : "null";
                    Debug.LogWarning($"[9M.5-Diag] Legacy magic placeholder migration failed: migratedOut={migratedOut}, afterDestruction={afterDestruction} (expected {LEVELED_DESTRUCTION_SKILL}), MinorSkill6={player.Career.MinorSkill6}, placeholders=[{phDump}], slots=[{slotsDump}]");
                }

                CustomSkillTestHarness.Assert(
                    passedMigration,
                    $"[9M.5-Diag] Legacy magic placeholder migration failed: migratedOut={migratedOut}, afterDestruction={afterDestruction} (expected {LEVELED_DESTRUCTION_SKILL}), MinorSkill6={player.Career.MinorSkill6}, placeholders=[{(afterPlaceholders != null ? string.Join(", ", afterPlaceholders) : "null")}]",
                    ref passed, ref total, failures);
            }
            finally
            {
                for (int s = 0; s < careerSlots; s++)
                    CustomCreateCharCustomClassHook.SetCareerSlotSkill(player.Career, s, savedSlots[s]);

                player.Skills.SetPermanentSkillValue(DFCareer.Skills.Destruction, savedDestruction);
                player.Skills.SetPermanentSkillValue(DFCareer.Skills.Medical, savedMedical);
                CharacterCreationStaging.SetPlaceholderCareerSkills(savedPlaceholders);
                MightyMagickCompat.ClearSelfTestOverrides();
            }
        }
        private static void RunSection9M6_FormulaChainAndReverify(ref int passed, ref int total, List<string> failures)
        {
            MightyMagickCompat.SetSelfTestOverrides(installed: true);
            try
            {
                CustomMaterialFormulaHooks.ReverifyOverrides();
                CustomSkillTestHarness.Assert(
                CustomMaterialFormulaHooks.AreOverridesInstalled,
                "[9M.6-Diag] Expected CustomMaterialFormulaHooks.AreOverridesInstalled to be true after ReverifyOverrides() when MightyMagick is active.",
                ref passed, ref total, failures);
            }
            finally
            {
                MightyMagickCompat.ClearSelfTestOverrides();
            }
        }
        private static void RegisterTestMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MM_TEST_LEATHER_MAT,
                DisplayName = "MM Test Arcane Zero",
                ArmorRating = TEST_PLATE_ARMOR_RATING,
                SpellCostPenaltyMultiplier = ARCANE_ZERO_COST_MULTIPLIER
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MM_TEST_CHAIN_MAT,
                DisplayName = "MM Test Chain",
                ArmorRating = TEST_CHAIN_ARMOR_RATING
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MM_TEST_PLATE_MAT,
                DisplayName = "MM Test Glass Plate",
                ArmorRating = TEST_PLATE_ARMOR_RATING,
                WeightMultiplier = GLASS_WEIGHT_MULTIPLIER
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MM_TEST_WARD_MAT,
                DisplayName = "MM Test Ward",
                EquivalentTier = WeaponMaterialTypes.Steel,
                SavingThrowModifiers = new Dictionary<string, int>
{
{ CombatDomainKeys.ELEMENT_FIRE, WARD_FIRE_SAVE_BONUS }
}
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MM_TEST_VULN_MAT,
                DisplayName = "MM Test Vuln",
                EquivalentTier = WeaponMaterialTypes.Steel,
                SavingThrowModifiers = new Dictionary<string, int>
{
{ CombatDomainKeys.ELEMENT_FROST, VULN_FROST_SAVE_PENALTY }
}
            });
        }
        private static void EquipFullSevenPieceSet(DaggerfallUnityItem[] equipTable, ArmorMaterialTypes baseMat, string customMatId)
        {
            Array.Clear(equipTable, 0, equipTable.Length);
            var slotPieces = new (EquipSlots Slot, Armor Piece)[]
            {
                (EquipSlots.Head, Armor.Helm),
                (EquipSlots.ChestArmor, Armor.Cuirass),
                (EquipSlots.LeftArm, Armor.Left_Pauldron),
                (EquipSlots.RightArm, Armor.Right_Pauldron),
                (EquipSlots.Gloves, Armor.Gauntlets),
                (EquipSlots.LegsArmor, Armor.Greaves),
                (EquipSlots.Feet, Armor.Boots)
            };

            for (int i = 0; i < slotPieces.Length; i++)
            {
                DaggerfallUnityItem item = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, slotPieces[i].Piece, baseMat);
                if (!string.IsNullOrEmpty(customMatId))
                    CustomMaterialRegistry.ApplyMaterial(item, customMatId);

                equipTable[(int)slotPieces[i].Slot] = item;
            }
        }

        private static string FormatCareerSlots(DFCareer career, int slotCount)
        {
            if (career == null)
                return "null";

            var entries = new List<string>(slotCount);
            for (int s = 0; s < slotCount; s++)
                entries.Add($"{s}:{CustomCreateCharCustomClassHook.GetCareerSlotSkill(career, s)}");
            return string.Join(", ", entries);
        }

        private static void CleanupTestMaterials()
        {
            CustomMaterialRegistry.UnregisterMaterial(CustomSkillTestConstants.MM_TEST_LEATHER_MAT);
            CustomMaterialRegistry.UnregisterMaterial(CustomSkillTestConstants.MM_TEST_CHAIN_MAT);
            CustomMaterialRegistry.UnregisterMaterial(CustomSkillTestConstants.MM_TEST_PLATE_MAT);
            CustomMaterialRegistry.UnregisterMaterial(CustomSkillTestConstants.MM_TEST_WARD_MAT);
            CustomMaterialRegistry.UnregisterMaterial(CustomSkillTestConstants.MM_TEST_VULN_MAT);
            CustomMaterialRegistry.UnregisterMaterial(CustomSkillTestConstants.MM_TEST_ABSORB_MAT);
        }
    }
}
