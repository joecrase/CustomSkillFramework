using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.MagicAndEffects;

namespace CustomSkillFramework
{
    internal static class CustomMaterialMagicHooks
    {
        private static readonly Dictionary<Type, bool> isDamageEffectCache =
            new Dictionary<Type, bool>();

        internal static Func<DFCareer.Elements, DFCareer.EffectFlags, DaggerfallEntity, int, int> prevSavingThrow;
        internal static Func<IEntityEffect, DaggerfallEntity, int> prevSavingThrowSpellEffect;

        internal static int OnSavingThrow(DFCareer.Elements elementType, DFCareer.EffectFlags effectFlags, DaggerfallEntity target, int modifier)
        {
            int matSaveBonus = CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(target, elementType, effectFlags);
            int adjustedMod = modifier + matSaveBonus;

            int result;
            if (prevSavingThrow != null)
                result = prevSavingThrow(elementType, effectFlags, target, adjustedMod);
            else
                result = EvaluateVanillaSavingThrow(elementType, effectFlags, target, adjustedMod);

            if ((effectFlags & DFCareer.EffectFlags.Poison) != 0 && result > 0)
            {
                float poisonMult = CustomMaterialDefenseResolver.ComputePoisonDurationMaterialMultiplier(target);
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
            if (percentDamageOrDuration > 0 && target?.ItemEquipTable?.EquipTable != null && IsDamageSpellEffect(sourceEffect))
            {
                int flatReduction = CustomMaterialDefenseResolver.ComputeElementalDamageReduction(target, elementType, effectFlags);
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
    }
}
