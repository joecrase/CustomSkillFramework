using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Isolated compatibility bridge for <c>MightyMagick</c>'s <c>SpellCostModule.EquipmentPenalty</c>.
    /// Because Mono's JIT inlines <see cref="FormulaHelper.CalculateTotalEffectCosts"/> into callers
    /// (<c>DaggerfallSpellBookWindow</c> and <c>EntityEffectManager</c>), <c>MightyMagick</c>'s Harmony
    /// postfix on <c>CalculateTotalEffectCosts</c> is bypassed in Release builds; this bridge applies the
    /// equipment spell-point multiplier directly via CSF's <see cref="FormulaHelper"/> override using a
    /// slot-weighted, weight-scaled, and material-aware encumbrance model.
    /// </summary>
    /// <seealso cref="MightyMagickCompat"/>
    /// <seealso cref="CustomMaterialMagicHooks"/>
    internal static class MightyMagickEquipmentPenaltyBridge
    {
        // Body armor slot coverage weights (sum = 15 across a full 7-piece set)
        private const float SLOT_WEIGHT_CUIRASS = 4f;
        private const float SLOT_WEIGHT_GREAVES = 3f;
        private const float SLOT_WEIGHT_HELM = 2f;
        private const float SLOT_WEIGHT_PAULDRON = 2f;
        private const float SLOT_WEIGHT_GAUNTLETS = 1f;
        private const float SLOT_WEIGHT_BOOTS = 1f;
        private const float TOTAL_ARMOR_SLOT_WEIGHT = 15f;

        // Full-set body armor base penalties by protection tier
        private const float ARMOR_SET_BASE_LEATHER_PERCENT = 20f;
        private const float ARMOR_SET_BASE_CHAIN_PERCENT = 45f;
        private const float ARMOR_SET_BASE_PLATE_PERCENT = 80f;

        // Shield size base penalties
        private const float SHIELD_BASE_BUCKLER_PERCENT = 3f;
        private const float SHIELD_BASE_ROUND_PERCENT = 6f;
        private const float SHIELD_BASE_KITE_PERCENT = 10f;
        private const float SHIELD_BASE_TOWER_PERCENT = 15f;

        // Weapon hand-occupancy base penalties
        private const float WEAPON_BASE_1H_FREE_OFFHAND_PERCENT = 6f;
        private const float WEAPON_BASE_1H_DUAL_WIELD_PER_HAND_PERCENT = 8f;
        private const float WEAPON_BASE_2H_PERCENT = 16f;

        // Inverted Staff arcane focus discount constants (Iron tier 0 = -5%, Daedric tier 9 = -20%)
        private const float STAFF_MIN_DISCOUNT_PERCENT = 5f;
        private const float STAFF_MAX_ADDITIONAL_DISCOUNT_PERCENT = 15f;
        private const float MAX_MATERIAL_TIER_INDEX = 9f;

        // Weight ratio & custom SpellCostPenaltyMultiplier bounds
        private const float MIN_WEIGHT_RATIO = 0.50f;
        private const float MAX_WEIGHT_RATIO = 1.25f;
        private const float MIN_COST_PENALTY_MULTIPLIER = 0.0f;
        private const float MAX_COST_PENALTY_MULTIPLIER = 3.0f;
        private const float MIN_STAFF_DIVISOR_MULTIPLIER = 0.50f;
        private const float MAX_STAFF_DIVISOR_MULTIPLIER = 2.00f;

        // DFU / CSF material classification constants
        private const int DFU_NATIVE_LEATHER_MATERIAL = 0;
        private const int DFU_NATIVE_CHAIN_MATERIAL = 256;
        private const int DFU_NATIVE_CHAIN2_MATERIAL = 257;
        private const int DFU_PLATE_MATERIAL_OFFSET = 0x0200;
        private const int CSF_ARMOR_RATING_LEATHER_MAX = 3;
        private const int CSF_ARMOR_RATING_CHAIN_MAX = 6;
        private const float PERCENT_SCALE = 100f;
        private const float MIN_SPELL_COST_FACTOR = 0.10f;
        private const float DEFAULT_NEUTRAL_MULTIPLIER = 1.0f;
        private const int MIN_ADJUSTED_SPELL_COST = 1;

        /// <summary>
        /// Represents a single equipped item's spell-cost penalty or arcane focus discount contribution.
        /// </summary>
        internal struct EquipmentSpellCostSlotEntry
        {
            public EquipSlots Slot;
            public string ItemName;
            public float PenaltyPercent;
            public bool IsCustomMaterial;
        }

        /// <summary>
        /// Applies the hybrid equipment spell-point penalty/discount to <paramref name="costs"/>
        /// when <see cref="MightyMagickCompat.IsEquipmentPenaltyActive"/> is <c>true</c> and
        /// <paramref name="casterEntity"/> is <c>null</c> (matching <c>MightyMagick</c>'s player-caster guard).
        /// </summary>
        internal static FormulaHelper.SpellCost ApplyEquipmentPenalty(
            FormulaHelper.SpellCost costs,
            DaggerfallEntity casterEntity)
        {
            if (casterEntity != null || costs.spellPointCost <= 0 || !MightyMagickCompat.IsEquipmentPenaltyActive)
                return costs;

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            DaggerfallUnityItem[] equipTable = player?.ItemEquipTable?.EquipTable;
            if (equipTable == null)
                return costs;

            float netPenaltyPercent = ComputeTotalEquipmentPenaltyPercent(equipTable);
            if (Mathf.Approximately(netPenaltyPercent, 0f))
                return costs;

            int baseCost = costs.spellPointCost;
            float factor = Mathf.Max(MIN_SPELL_COST_FACTOR, DEFAULT_NEUTRAL_MULTIPLIER + (netPenaltyPercent / PERCENT_SCALE));
            costs.spellPointCost = Mathf.Max(MIN_ADJUSTED_SPELL_COST, Mathf.RoundToInt(baseCost * factor));

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"MightyMagickEquipmentPenaltyBridge.ApplyEquipmentPenalty: baseCost={baseCost}, netPenalty={netPenaltyPercent:+0.0;-0.0;0.0}%, factor={factor:F2}x -> finalCost={costs.spellPointCost}.");

            return costs;
        }

        /// <summary>
        /// Computes the net spell-cost percentage modifier across all equipped armor, shields,
        /// weapons, and staves in <paramref name="equipTable"/>.
        /// </summary>
        internal static float ComputeTotalEquipmentPenaltyPercent(DaggerfallUnityItem[] equipTable)
        {
            ComputeEquipmentPenaltyBreakdown(equipTable, null, out float netPercent);
            return netPercent;
        }

        /// <summary>
        /// Evaluates per-slot spell-cost penalties/discounts across <paramref name="equipTable"/>,
        /// optionally populating <paramref name="entries"/> for HUD and Debug Inspector display.
        /// </summary>
        internal static void ComputeEquipmentPenaltyBreakdown(
            DaggerfallUnityItem[] equipTable,
            List<EquipmentSpellCostSlotEntry> entries,
            out float netPercent)
        {
            netPercent = 0f;
            if (entries != null)
                entries.Clear();
            if (equipTable == null)
                return;

            DaggerfallUnityItem rightHand = GetEquippedSlotItem(equipTable, EquipSlots.RightHand);
            DaggerfallUnityItem leftHand = GetEquippedSlotItem(equipTable, EquipSlots.LeftHand);

            bool rightIsWeapon = rightHand != null && rightHand.ItemGroup == ItemGroups.Weapons;
            bool leftIsWeapon = leftHand != null && leftHand.ItemGroup == ItemGroups.Weapons;
            bool isDualWieldingWeapons = rightIsWeapon && leftIsWeapon &&
                                         !IsStaffWeapon(rightHand) && !IsStaffWeapon(leftHand);

            for (int i = 0; i < equipTable.Length; i++)
            {
                DaggerfallUnityItem item = equipTable[i];
                if (item == null)
                    continue;

                float piecePercent = 0f;
                if (item.ItemGroup == ItemGroups.Armor)
                {
                    piecePercent = item.IsShield
                        ? EvaluateShieldPenaltyPercent(item)
                        : EvaluateBodyArmorPenaltyPercent(item, (EquipSlots)i);
                }
                else if (item.ItemGroup == ItemGroups.Weapons)
                {
                    piecePercent = EvaluateWeaponOrStaffPercent(item, isDualWieldingWeapons);
                }

                netPercent += piecePercent;
                if (entries != null && !Mathf.Approximately(piecePercent, 0f))
                {
                    entries.Add(new EquipmentSpellCostSlotEntry
                    {
                        Slot = (EquipSlots)i,
                        ItemName = item.LongName != null ? item.LongName.Trim() : item.shortName,
                        PenaltyPercent = piecePercent,
                        IsCustomMaterial = CustomMaterialRegistry.GetMaterialForItem(item) != null
                    });
                }
            }
        }

        private static float EvaluateBodyArmorPenaltyPercent(DaggerfallUnityItem item, EquipSlots slot)
        {
            float slotWeight = GetBodyArmorSlotWeight(slot);
            if (slotWeight <= 0f)
                return 0f;

            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            float setBasePercent = ResolveBodyArmorSetBasePercent(item, mat);
            float weightRatio = ResolveClampedWeightRatio(item);
            float customMultiplier = ResolveCustomCostPenaltyMultiplier(mat);

            return setBasePercent * (slotWeight / TOTAL_ARMOR_SLOT_WEIGHT) * weightRatio * customMultiplier;
        }

        private static float EvaluateShieldPenaltyPercent(DaggerfallUnityItem item)
        {
            float sizeBasePercent = GetShieldSizeBasePercent(item.TemplateIndex);
            if (sizeBasePercent <= 0f)
                return 0f;

            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            float weightRatio = ResolveClampedWeightRatio(item);
            float customMultiplier = ResolveCustomCostPenaltyMultiplier(mat);

            return sizeBasePercent * weightRatio * customMultiplier;
        }

        private static float EvaluateWeaponOrStaffPercent(DaggerfallUnityItem item, bool isDualWieldingWeapons)
        {
            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);

            if (IsStaffWeapon(item))
            {
                int tierIndex = ResolveWeaponMaterialTierIndex(item, mat);
                float rawDiscount = STAFF_MIN_DISCOUNT_PERCENT +
                    (Mathf.Clamp(tierIndex, 0f, MAX_MATERIAL_TIER_INDEX) * (STAFF_MAX_ADDITIONAL_DISCOUNT_PERCENT / MAX_MATERIAL_TIER_INDEX));
                float rawMult = mat != null ? mat.SpellCostPenaltyMultiplier : 1.0f;
                float clampedDivisor = Mathf.Clamp(rawMult, MIN_STAFF_DIVISOR_MULTIPLIER, MAX_STAFF_DIVISOR_MULTIPLIER);
                return -(rawDiscount / clampedDivisor);
            }

            float loadoutBasePercent;
            if (IsTwoHandedWeapon(item))
                loadoutBasePercent = WEAPON_BASE_2H_PERCENT;
            else if (isDualWieldingWeapons)
                loadoutBasePercent = WEAPON_BASE_1H_DUAL_WIELD_PER_HAND_PERCENT;
            else
                loadoutBasePercent = WEAPON_BASE_1H_FREE_OFFHAND_PERCENT;

            float weightRatio = ResolveClampedWeightRatio(item);
            float customMultiplier = ResolveCustomCostPenaltyMultiplier(mat);
            return loadoutBasePercent * weightRatio * customMultiplier;
        }

        private static float GetBodyArmorSlotWeight(EquipSlots slot)
        {
            switch (slot)
            {
                case EquipSlots.ChestArmor:
                    return SLOT_WEIGHT_CUIRASS;
                case EquipSlots.LegsArmor:
                    return SLOT_WEIGHT_GREAVES;
                case EquipSlots.Head:
                    return SLOT_WEIGHT_HELM;
                case EquipSlots.LeftArm:
                case EquipSlots.RightArm:
                    return SLOT_WEIGHT_PAULDRON;
                case EquipSlots.Gloves:
                    return SLOT_WEIGHT_GAUNTLETS;
                case EquipSlots.Feet:
                    return SLOT_WEIGHT_BOOTS;
                default:
                    return 0f;
            }
        }
        private static float ResolveBodyArmorSetBasePercent(DaggerfallUnityItem item, CustomMaterialDefinition mat)
        {
            if (CustomMaterialCapCompat.TryResolveActiveCapArmorType(item, out int capType))
            {
                if (capType == ModCompatKeys.CAP_TYPE_LEATHER)
                    return ARMOR_SET_BASE_LEATHER_PERCENT;
                if (capType == ModCompatKeys.CAP_TYPE_CHAIN)
                    return ARMOR_SET_BASE_CHAIN_PERCENT;
                return ARMOR_SET_BASE_PLATE_PERCENT;
            }

            if (CustomMaterialRriClassifier.TryGetRriTemplate(item, out RriTemplateSpec rriSpec))
            {
                if (rriSpec.ArmorTier == RriArmorTier.Brigandine)
                {
                    if (mat != null)
                    {
                        RriSubVariant subVariant = CustomMaterialRriClassifier.ResolveRriSubVariant(rriSpec, mat);
                        if (subVariant == RriSubVariant.Fur || subVariant == RriSubVariant.Leather)
                            return ARMOR_SET_BASE_LEATHER_PERCENT;
                    }
                    else if (item.nativeMaterialValue == DFU_NATIVE_LEATHER_MATERIAL)
                    {
                        return ARMOR_SET_BASE_LEATHER_PERCENT;
                    }
                }
                return ARMOR_SET_BASE_CHAIN_PERCENT;
            }
            if (mat != null)
            {
                if (TryResolveSetBaseFromVisualArmorTypes(mat.VisualArmorTypes, out float visualBase))
                    return visualBase;
                if (mat.ArmorRating <= CSF_ARMOR_RATING_LEATHER_MAX)
                    return ARMOR_SET_BASE_LEATHER_PERCENT;
                if (mat.ArmorRating <= CSF_ARMOR_RATING_CHAIN_MAX)
                    return ARMOR_SET_BASE_CHAIN_PERCENT;
                return ARMOR_SET_BASE_PLATE_PERCENT;
            }
            if (item.NativeMaterialValue == DFU_NATIVE_LEATHER_MATERIAL)
                return ARMOR_SET_BASE_LEATHER_PERCENT;
            if (item.NativeMaterialValue == DFU_NATIVE_CHAIN_MATERIAL ||
                item.NativeMaterialValue == DFU_NATIVE_CHAIN2_MATERIAL)
            {
                return ARMOR_SET_BASE_CHAIN_PERCENT;
            }
            return ARMOR_SET_BASE_PLATE_PERCENT;
        }
        private static bool TryResolveSetBaseFromVisualArmorTypes(List<string> visualArmorTypes, out float setBasePercent)
        {
            setBasePercent = ARMOR_SET_BASE_PLATE_PERCENT;
            if (visualArmorTypes == null || visualArmorTypes.Count == 0)
                return false;
            for (int i = 0; i < visualArmorTypes.Count; i++)
            {
                string raw = visualArmorTypes[i];
                if (string.IsNullOrWhiteSpace(raw))
                    continue;
                int colonIdx = raw.IndexOf(':');
                string family = (colonIdx >= 0 ? raw.Substring(0, colonIdx) : raw).Trim().ToLowerInvariant();
                switch (family)
                {
                    case CombatDomainKeys.ARMOR_VISUAL_LEATHER:
                    case CombatDomainKeys.ARMOR_VISUAL_FUR:
                    case CombatDomainKeys.ARMOR_VISUAL_HIDE:
                        setBasePercent = ARMOR_SET_BASE_LEATHER_PERCENT;
                        return true;
                    case CombatDomainKeys.ARMOR_VISUAL_CHAIN:
                    case CombatDomainKeys.ARMOR_VISUAL_MAIL:
                    case CombatDomainKeys.ARMOR_VISUAL_BRIGANDINE:
                        setBasePercent = ARMOR_SET_BASE_CHAIN_PERCENT;
                        return true;
                    case CombatDomainKeys.ARMOR_VISUAL_PLATE:
                        setBasePercent = ARMOR_SET_BASE_PLATE_PERCENT;
                        return true;
                }
            }
            return false;
        }
        private static float GetShieldSizeBasePercent(int templateIndex)
        {
            switch (templateIndex)
            {
                case (int)Armor.Buckler:
                    return SHIELD_BASE_BUCKLER_PERCENT;
                case (int)Armor.Round_Shield:
                    return SHIELD_BASE_ROUND_PERCENT;
                case (int)Armor.Kite_Shield:
                    return SHIELD_BASE_KITE_PERCENT;
                case (int)Armor.Tower_Shield:
                    return SHIELD_BASE_TOWER_PERCENT;
                default:
                    return SHIELD_BASE_ROUND_PERCENT;
            }
        }
        private static int ResolveWeaponMaterialTierIndex(DaggerfallUnityItem item, CustomMaterialDefinition mat)
        {
            if (mat != null)
                return (int)mat.EquivalentTier;
            if (item.NativeMaterialValue >= DFU_PLATE_MATERIAL_OFFSET)
                return item.NativeMaterialValue - DFU_PLATE_MATERIAL_OFFSET;
            return Mathf.Clamp(item.NativeMaterialValue, 0, (int)MAX_MATERIAL_TIER_INDEX);
        }
        private static float ResolveClampedWeightRatio(DaggerfallUnityItem item)
        {
            float baseWeight = item.ItemTemplate.baseWeight;
            if (baseWeight <= 0f)
                return 1.0f;
            float ratio = item.weightInKg / baseWeight;
            return Mathf.Clamp(ratio, MIN_WEIGHT_RATIO, MAX_WEIGHT_RATIO);
        }
        private static float ResolveCustomCostPenaltyMultiplier(CustomMaterialDefinition mat)
        {
            if (mat == null)
                return 1.0f;
            return Mathf.Clamp(mat.SpellCostPenaltyMultiplier, MIN_COST_PENALTY_MULTIPLIER, MAX_COST_PENALTY_MULTIPLIER);
        }
        private static bool IsStaffWeapon(DaggerfallUnityItem item)
        {
            return item != null &&
            item.ItemGroup == ItemGroups.Weapons &&
            item.TemplateIndex == (int)Weapons.Staff;
        }
        private static bool IsTwoHandedWeapon(DaggerfallUnityItem item)
        {
            if (item == null || item.ItemGroup != ItemGroups.Weapons)
                return false;
            if (item.GetItemHands() == DaggerfallWorkshop.ItemHands.Both)
                return true;
            switch (item.TemplateIndex)
            {
                case (int)Weapons.Claymore:
                case (int)Weapons.Dai_Katana:
                case (int)Weapons.Battle_Axe:
                case (int)Weapons.Warhammer:
                case (int)Weapons.Flail:
                case (int)Weapons.Short_Bow:
                case (int)Weapons.Long_Bow:
                case ModCompatKeys.TOBA_TEMPLATE_CROSSBOW:
                case ModCompatKeys.TOBA_TEMPLATE_SPEAR:
                    return true;
                default:
                    return false;
            }
        }
        private static DaggerfallUnityItem GetEquippedSlotItem(DaggerfallUnityItem[] equipTable, EquipSlots slot)
        {
            int idx = (int)slot;
            if (idx < 0 || idx >= equipTable.Length)
                return null;
            return equipTable[idx];
        }
    }
}
