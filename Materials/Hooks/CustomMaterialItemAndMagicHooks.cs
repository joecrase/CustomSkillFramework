using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    internal static class CustomMaterialItemAndMagicHooks
    {
        private static readonly Dictionary<Type, bool> isDamageEffectCache =
            new Dictionary<Type, bool>();

        private static bool repairWindowHooked = false;
        private static DaggerfallUnityItem lastHoveredRepairItem = null;

        internal static Func<DaggerfallUnityItem, int> prevGetItemEnchantmentPower;
        internal static Func<DaggerfallUnityItem, DaggerfallEntity, int, bool> prevApplyConditionDamage;
        internal static Func<DFCareer.Elements, DFCareer.EffectFlags, DaggerfallEntity, int, int> prevSavingThrow;
        internal static Func<IEntityEffect, DaggerfallEntity, int> prevSavingThrowSpellEffect;
        internal static Func<int, int, int, int, IGuild, int> prevCalculateItemRepairCost;

        public static void InitializeRepairWindowTracker()
        {
            if (repairWindowHooked)
                return;

            WindowRouter.OnWindowPushed<DaggerfallTradeWindow>(AttachTradeRepairHoverTracker);
            WindowRouter.OnWindowPushed<DaggerfallInventoryWindow>(AttachInventoryRepairHoverTracker);
            repairWindowHooked = true;
        }

        private static void AttachTradeRepairHoverTracker(DaggerfallTradeWindow tradeWin)
        {
            if (tradeWin == null)
                return;

            lastHoveredRepairItem = null;
            tradeWin.OnItemHover -= OnRepairItemHover;
            tradeWin.OnItemHover += OnRepairItemHover;
        }

        private static void AttachInventoryRepairHoverTracker(DaggerfallInventoryWindow invWin)
        {
            if (invWin == null)
                return;

            invWin.OnItemHover -= OnRepairItemHover;
            invWin.OnItemHover += OnRepairItemHover;
        }

        private static void OnRepairItemHover(DaggerfallUnityItem item, DaggerfallInventoryWindow.ItemHoverLocation loc)
        {
            if (item != null)
                lastHoveredRepairItem = item;
        }

        internal static int OnGetItemEnchantmentPower(DaggerfallUnityItem item)
        {
            if (item == null)
                throw new Exception("GetItemEnchantmentPower: item is null");

            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (mat == null)
            {
                if (prevGetItemEnchantmentPower != null)
                    return prevGetItemEnchantmentPower(item);

                float vanillaMult = 0f;
                if (item.ItemGroup == ItemGroups.Weapons)
                    vanillaMult = FormulaHelper.GetWeaponEnchantmentMultiplier((WeaponMaterialTypes)item.NativeMaterialValue);
                else if (item.ItemGroup == ItemGroups.Armor)
                    vanillaMult = FormulaHelper.GetArmorEnchantmentMultiplier((ArmorMaterialTypes)item.NativeMaterialValue);

                int vanillaBase = item.ItemTemplate.enchantmentPoints;
                return vanillaBase + Mathf.FloorToInt(vanillaBase * vanillaMult);
            }

            if (!mat.CanBeEnchanted)
                return 0;

            float mult = item.ItemGroup == ItemGroups.Armor
                ? mat.EffectiveArmorEnchantmentMultiplier
                : mat.WeaponEnchantmentMultiplier;

            int basePower = item.ItemTemplate.enchantmentPoints;
            return Mathf.Max(0, basePower + Mathf.FloorToInt(basePower * mult));
        }

        internal static bool OnApplyConditionDamageThroughPhysicalHit(DaggerfallUnityItem item, DaggerfallEntity owner, int damage)
        {
            if (item == null)
                return false;

            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (mat == null)
            {
                if (prevApplyConditionDamage != null)
                    return prevApplyConditionDamage(item, owner, damage);
                return false; // Let vanilla execute
            }

            int baseAmount = (10 * damage + 50) / 100;
            if ((baseAmount == 0) && UnityEngine.Random.Range(1, 101) <= 20)
                baseAmount = 1;

            int scaledAmount = Mathf.RoundToInt(baseAmount * mat.ConditionLossMultiplier);
            if (scaledAmount <= 0)
                return true; // Handled (0 condition loss)

            if (item.IsEnchanted && owner is PlayerEntity playerOwner)
                item.LowerCondition(scaledAmount, owner, playerOwner.Items);
            else
                item.LowerCondition(scaledAmount, owner);

            return true;
        }

        internal static int OnSavingThrow(DFCareer.Elements elementType, DFCareer.EffectFlags effectFlags, DaggerfallEntity target, int modifier)
        {
            int matSaveBonus = CustomMaterialCombatResolver.ComputeSavingThrowMaterialBonus(target, elementType, effectFlags);
            int adjustedMod = modifier + matSaveBonus;

            int result;
            if (prevSavingThrow != null)
                result = prevSavingThrow(elementType, effectFlags, target, adjustedMod);
            else
                result = EvaluateVanillaSavingThrow(elementType, effectFlags, target, adjustedMod);

            if ((effectFlags & DFCareer.EffectFlags.Poison) != 0 && result > 0)
            {
                float poisonMult = CustomMaterialCombatResolver.ComputePoisonDurationMaterialMultiplier(target);
                if (!Mathf.Approximately(poisonMult, 1.0f))
                    result = Mathf.Max(0, Mathf.RoundToInt(result * poisonMult));
            }
            return result;
        }

        private static bool IsDamageSpellEffect(IEntityEffect sourceEffect)
        {
            if (sourceEffect == null)
                return false;

            Type effectType = sourceEffect.GetType();
            if (!isDamageEffectCache.TryGetValue(effectType, out bool isDamage))
            {
                isDamage = effectType.Name.IndexOf("Damage", StringComparison.OrdinalIgnoreCase) >= 0;
                isDamageEffectCache[effectType] = isDamage;
            }
            return isDamage;
        }

        internal static int OnSavingThrowSpellEffect(IEntityEffect sourceEffect, DaggerfallEntity target)
        {
            if (sourceEffect == null || sourceEffect.ParentBundle == null)
                return 100;

            DFCareer.EffectFlags effectFlags = FormulaHelper.GetEffectFlags(sourceEffect);
            DFCareer.Elements elementType = FormulaHelper.GetElementType(sourceEffect);
            int baseMod = FormulaHelper.GetResistanceModifier(effectFlags, target);
            int percentDamageOrDuration = OnSavingThrow(elementType, effectFlags, target, baseMod);

            // Apply flat ElementalDamageReduction for incoming direct-damage spell effects
            if (percentDamageOrDuration > 0 && IsDamageSpellEffect(sourceEffect))
            {
                int flatReduction = CustomMaterialCombatResolver.ComputeElementalDamageReduction(target, elementType, effectFlags);
                if (flatReduction != 0)
                {
                    int rolledEst = Mathf.Max(1, sourceEffect.Settings.MagnitudeBaseMax);
                    int afterSave = Mathf.Max(1, (int)(rolledEst * (percentDamageOrDuration / 100f)));
                    int targetAfterDr = Mathf.Max(0, afterSave - flatReduction);
                    percentDamageOrDuration = Mathf.Max(0, Mathf.RoundToInt((targetAfterDr / (float)rolledEst) * 100f));
                }
            }
            return percentDamageOrDuration;
        }

        private static int EvaluateVanillaSavingThrow(DFCareer.Elements elementType, DFCareer.EffectFlags effectFlags, DaggerfallEntity target, int modifier)
        {
            if (target == null)
                return 100;

            if (target.HasResistanceFlag(elementType))
            {
                int chance = target.GetResistanceChance(elementType);
                if (UnityEngine.Random.Range(1, 101) <= chance)
                    return 0;
            }

            int savingThrow = 50;
            DFCareer.ToleranceFlags toleranceFlags = DFCareer.ToleranceFlags.Normal;
            int biographyMod = 0;
            PlayerEntity playerEntity = GameManager.Instance?.PlayerEntity;

            if (target == playerEntity && playerEntity != null)
            {
                var raceTemplate = playerEntity.GetLiveRaceTemplate();
                if (elementType == DFCareer.Elements.Fire && (raceTemplate.ResistanceFlags & DFCareer.EffectFlags.Fire) != 0) savingThrow += 30;
                if (elementType == DFCareer.Elements.Frost && (raceTemplate.ResistanceFlags & DFCareer.EffectFlags.Frost) != 0) savingThrow += 30;
                if (elementType == DFCareer.Elements.Shock && (raceTemplate.ResistanceFlags & DFCareer.EffectFlags.Shock) != 0) savingThrow += 30;
                if (elementType == DFCareer.Elements.Magic && (raceTemplate.ResistanceFlags & DFCareer.EffectFlags.Magic) != 0) savingThrow += 30;
                if (elementType == DFCareer.Elements.DiseaseOrPoison && (raceTemplate.ResistanceFlags & effectFlags & (DFCareer.EffectFlags.Disease | DFCareer.EffectFlags.Poison)) != 0) savingThrow += 30;
                if ((effectFlags & DFCareer.EffectFlags.Paralysis) != 0 && (raceTemplate.ResistanceFlags & DFCareer.EffectFlags.Paralysis) != 0) savingThrow += 30;
                if (elementType == DFCareer.Elements.Fire && (raceTemplate.ImmunityFlags & DFCareer.EffectFlags.Fire) != 0) savingThrow = 100;
                if (elementType == DFCareer.Elements.Frost && (raceTemplate.ImmunityFlags & DFCareer.EffectFlags.Frost) != 0) savingThrow = 100;
                if (elementType == DFCareer.Elements.Shock && (raceTemplate.ImmunityFlags & DFCareer.EffectFlags.Shock) != 0) savingThrow = 100;
                if (elementType == DFCareer.Elements.Magic && (raceTemplate.ImmunityFlags & DFCareer.EffectFlags.Magic) != 0) savingThrow = 100;
                if (elementType == DFCareer.Elements.DiseaseOrPoison && (raceTemplate.ImmunityFlags & effectFlags & (DFCareer.EffectFlags.Disease | DFCareer.EffectFlags.Poison)) != 0) savingThrow = 100;
                if ((effectFlags & DFCareer.EffectFlags.Paralysis) != 0 && (raceTemplate.ImmunityFlags & DFCareer.EffectFlags.Paralysis) != 0) savingThrow = 100;
            }
            if ((effectFlags & DFCareer.EffectFlags.Paralysis) != 0)
                toleranceFlags |= FormulaHelper.GetToleranceFlag(target.Career.Paralysis);
            if ((effectFlags & DFCareer.EffectFlags.Magic) != 0)
            {
                toleranceFlags |= FormulaHelper.GetToleranceFlag(target.Career.Magic);
                if (target == playerEntity && playerEntity != null)
                    biographyMod += playerEntity.BiographyResistMagicMod;
            }
            if ((effectFlags & DFCareer.EffectFlags.Poison) != 0)
            {
                toleranceFlags |= FormulaHelper.GetToleranceFlag(target.Career.Poison);
                if (target == playerEntity && playerEntity != null)
                    biographyMod += playerEntity.BiographyResistPoisonMod;
            }
            if ((effectFlags & DFCareer.EffectFlags.Fire) != 0)
                toleranceFlags |= FormulaHelper.GetToleranceFlag(target.Career.Fire);
            if ((effectFlags & DFCareer.EffectFlags.Frost) != 0)
                toleranceFlags |= FormulaHelper.GetToleranceFlag(target.Career.Frost);
            if ((effectFlags & DFCareer.EffectFlags.Shock) != 0)
                toleranceFlags |= FormulaHelper.GetToleranceFlag(target.Career.Shock);
            if ((effectFlags & DFCareer.EffectFlags.Disease) != 0)
            {
                toleranceFlags |= FormulaHelper.GetToleranceFlag(target.Career.Disease);
                if (target == playerEntity && playerEntity != null)
                    biographyMod += playerEntity.BiographyResistDiseaseMod;
            }
            if ((toleranceFlags & DFCareer.ToleranceFlags.Immune) != 0) savingThrow += 50;
            if ((toleranceFlags & DFCareer.ToleranceFlags.CriticalWeakness) != 0) savingThrow -= 50;
            if ((toleranceFlags & DFCareer.ToleranceFlags.LowTolerance) != 0) savingThrow -= 25;
            if ((toleranceFlags & DFCareer.ToleranceFlags.Resistant) != 0) savingThrow += 25;
            savingThrow += biographyMod + modifier;
            if (savingThrow >= 100)
                return 0;
            savingThrow += target.MagicResist;
            savingThrow = Mathf.Clamp(savingThrow, 5, 95);
            int percentDamageOrDuration = 100;
            int roll = UnityEngine.Random.Range(1, 101);
            if (roll <= savingThrow)
            {
                if (savingThrow - 20 <= roll)
                    percentDamageOrDuration = 100 - 5 * (savingThrow - roll);
                else
                    percentDamageOrDuration = 0;
            }
            return Mathf.Clamp(percentDamageOrDuration, 0, 100);
        }
        internal static int OnCalculateItemRepairCost(int baseItemValue, int shopQuality, int condition, int max, IGuild guild)
        {
            int baseCost;
            if (prevCalculateItemRepairCost != null)
            {
                baseCost = prevCalculateItemRepairCost(baseItemValue, shopQuality, condition, max, guild);
            }
            else
            {
                if (condition == max)
                    return 0;
                int cost = 10 * baseItemValue / 100;
                if (cost < 1)
                    cost = 1;
                cost = FormulaHelper.CalculateCost(cost, shopQuality);
                if (guild != null)
                    cost = guild.ReducedRepairCost(cost);
                baseCost = cost;
            }
            if (baseCost <= 0)
                return baseCost;
            CustomMaterialDefinition hoveredMat = lastHoveredRepairItem != null && lastHoveredRepairItem.value == baseItemValue
            ? CustomMaterialRegistry.GetMaterialForItem(lastHoveredRepairItem)
            : null;
            if (hoveredMat != null && !Mathf.Approximately(hoveredMat.RepairCostMultiplier, 1.0f))
                return Mathf.Max(1, Mathf.RoundToInt(baseCost * hoveredMat.RepairCostMultiplier));
            return baseCost;
        }
        public static int GetEffectiveRepairCost(DaggerfallUnityItem item, int shopQuality, IGuild guild = null)
        {
            if (item == null)
                return 0;
            int baseCost = FormulaHelper.CalculateItemRepairCost(item.value, shopQuality, item.currentCondition, item.maxCondition, guild);
            if (baseCost <= 0)
                return baseCost;
            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (mat != null && !Mathf.Approximately(mat.RepairCostMultiplier, 1.0f))
            {
                // Avoid double-multiplying if OnCalculateItemRepairCost already applied hoveredMat
                if (lastHoveredRepairItem == null || lastHoveredRepairItem.UID != item.UID)
                    return Mathf.Max(1, Mathf.RoundToInt(baseCost * mat.RepairCostMultiplier));
            }
            return baseCost;
        }
    }
}