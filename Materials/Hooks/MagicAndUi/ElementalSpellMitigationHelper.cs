using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;

namespace CustomSkillFramework
{
    /// <summary>
    /// Classifies direct HP-damaging spell effects, estimates caster-scaled base spell magnitudes,
    /// applies flat <see cref="CustomMaterialDefinition.ElementalDamageReduction"/> and slot-weighted
    /// <see cref="CustomMaterialDefinition.ElementalDamageMultiplier"/>, and degrades custom armor
    /// declaring <see cref="CustomMaterialDefinition.ConditionLossMultiplierVsElement"/>.
    /// </summary>
    /// <seealso cref="CustomMaterialMagicHooks"/>
    /// <seealso cref="VanillaSavingThrowEvaluator"/>
    internal static class ElementalSpellMitigationHelper
    {
        private const float FULL_SPELL_EFFECT_PERCENT_F = 100f;
        private const int ELEMENTAL_WEAR_MAGNITUDE_DIVISOR = 10;

        private static readonly Dictionary<Type, bool> isDamageEffectCache =
            new Dictionary<Type, bool>();

        /// <summary>
        /// Captures the flat DR, slot-weighted multiplier, and post-mitigation magnitude from
        /// <see cref="ApplyElementalDamageMitigationAndWear"/>.
        /// </summary>
        internal struct ElementalMitigationResult
        {
            public int FlatDamageReduction;
            public float ElementalMultiplier;
            public int FinalDamage;
        }

        /// <summary>
        /// Returns <see langword="true"/> when <paramref name="sourceEffect"/> is a direct or
        /// continuous HP-damaging/draining spell effect.
        /// </summary>
        internal static bool IsDamageSpellEffect(IEntityEffect sourceEffect)
        {
            if (sourceEffect == null)
                return false;

            Type effectType = sourceEffect.GetType();
            if (!isDamageEffectCache.TryGetValue(effectType, out bool isDamage))
            {
                string typeName = effectType.Name ?? string.Empty;
                bool isHealthType =
                    typeName.IndexOf("DamageHealth", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    typeName.IndexOf("ContinuousDamageHealth", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    typeName.IndexOf("DrainHealth", StringComparison.OrdinalIgnoreCase) >= 0;

                string propKey = sourceEffect.Properties.Key ?? string.Empty;
                bool isHealthKey =
                    propKey.IndexOf(CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    propKey.IndexOf(CombatDomainKeys.SPELL_EFFECT_CONTINUOUS_DAMAGE_HEALTH, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    propKey.IndexOf(CombatDomainKeys.SPELL_EFFECT_DRAIN_HEALTH, StringComparison.OrdinalIgnoreCase) >= 0;
                isDamage = isHealthType || isHealthKey;
                isDamageEffectCache[effectType] = isDamage;
            }
            return isDamage;
        }

        /// <summary>
        /// Estimates the caster-level-scaled maximum magnitude of <paramref name="sourceEffect"/>
        /// when converting flat <c>ElementalDamageReduction</c> into a spell-effect percentage.
        /// </summary>
        internal static int EstimateCasterScaledMagnitude(IEntityEffect sourceEffect)
        {
            EffectSettings settings = sourceEffect.Settings;
            DaggerfallEntity casterEntity = sourceEffect.ParentBundle?.caster?.Entity;
            int casterLevel = FormulaHelper.CalculateCasterLevel(casterEntity, sourceEffect);
            int perLevel = Mathf.Max(1, settings.MagnitudePerLevel);
            int levelSteps = Mathf.Max(0, casterLevel / perLevel);
            int scaledMax = settings.MagnitudeBaseMax + (settings.MagnitudePlusMax * levelSteps);
            return Mathf.Max(1, scaledMax);
        }

        /// <summary>
        /// Applies flat <c>ElementalDamageReduction</c>, slot-weighted <c>ElementalDamageMultiplier</c>,
        /// and per-piece <c>ConditionLossMultiplierVsElement</c> to a direct HP-damaging spell effect.
        /// </summary>
        internal static int ApplyElementalDamageMitigationAndWear(
            IEntityEffect sourceEffect,
            DaggerfallEntity target,
            DFCareer.Elements elementType,
            DFCareer.EffectFlags effectFlags,
            int currentPercent,
            int recordedBaseDmg,
            out ElementalMitigationResult mitigation)
        {
            string effectKey = sourceEffect.Properties.Key;
            int flatDr = CustomMaterialDefenseResolver.ComputeElementalDamageReduction(target, elementType, effectFlags);
            float elemMult = CustomMaterialMultiplierResolver.ComputeElementalDamageMultiplier(target, elementType, effectFlags, effectKey);

            int afterSave = Mathf.Max(1, Mathf.RoundToInt(recordedBaseDmg * (currentPercent / FULL_SPELL_EFFECT_PERCENT_F)));
            int targetAfterDr = Mathf.Max(0, afterSave - flatDr);
            int finalMagnitude = Mathf.Max(0, Mathf.RoundToInt(targetAfterDr * elemMult));

            mitigation = new ElementalMitigationResult
            {
                FlatDamageReduction = flatDr,
                ElementalMultiplier = elemMult,
                FinalDamage = finalMagnitude
            };

            int adjustedPercent = currentPercent;
            if (flatDr != 0 || !Mathf.Approximately(elemMult, 1.0f))
                adjustedPercent = Mathf.Max(0, Mathf.RoundToInt((finalMagnitude / (float)recordedBaseDmg) * FULL_SPELL_EFFECT_PERCENT_F));

            if (finalMagnitude > 0)
                ApplyElementalArmorConditionWear(target, elementType, effectFlags, effectKey, finalMagnitude);

            return adjustedPercent;
        }

        /// <summary>
        /// Applies independent per-piece condition wear to equipped custom-material armor and shields
        /// that declare a matching <see cref="CustomMaterialDefinition.ConditionLossMultiplierVsElement"/> rule.
        /// </summary>
        private static void ApplyElementalArmorConditionWear(
            DaggerfallEntity target,
            DFCareer.Elements elementType,
            DFCareer.EffectFlags effectFlags,
            string effectKey,
            int finalMagnitude)
        {
            if (target == null || !CustomMaterialRegistry.HasAnyMaterials)
                return;

            List<DaggerfallUnityItem> equipped = CustomMaterialDefenseResolver.GetDistinctEquippedItems(target);
            if (equipped.Count == 0)
                return;

            int baseWear = Mathf.Max(1, finalMagnitude / ELEMENTAL_WEAR_MAGNITUDE_DIVISOR);
            PlayerEntity playerTarget = target as PlayerEntity;
            bool anyBroken = false;

            for (int i = 0; i < equipped.Count; i++)
            {
                if (TryApplySinglePieceElementalWear(equipped[i], target, playerTarget, elementType, effectFlags, effectKey, baseWear))
                    anyBroken = true;
            }

            if (anyBroken && playerTarget != null)
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: playerTarget);
        }

        private static bool TryApplySinglePieceElementalWear(
            DaggerfallUnityItem item,
            DaggerfallEntity target,
            PlayerEntity playerTarget,
            DFCareer.Elements elementType,
            DFCareer.EffectFlags effectFlags,
            string effectKey,
            int baseWear)
        {
            if (item.ItemGroup != ItemGroups.Armor && !item.IsShield)
                return false;

            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (mat == null)
                return false;

            float combinedWearMult = CustomMaterialMultiplierResolver.ResolveElementalConditionLossMultiplier(
                mat, elementType, effectFlags, effectKey);
            if (combinedWearMult < 0f)
                return false;

            int finalWear = Mathf.RoundToInt(baseWear * combinedWearMult);
            if (finalWear <= 0)
                return false;

            if (item.IsEnchanted && playerTarget != null)
                item.LowerCondition(finalWear, target, playerTarget.Items);
            else
                item.LowerCondition(finalWear, target);

            return item.currentCondition <= 0;
        }
    }
}
