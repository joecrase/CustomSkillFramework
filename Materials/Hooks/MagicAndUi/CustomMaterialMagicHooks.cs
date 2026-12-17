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
    /// <summary>
    /// Formula override hooks for <c>SavingThrow</c> and <c>SavingThrowSpellEffect</c>, applying
    /// equipped custom material saving-throw bonuses, poison duration multipliers, and flat
    /// elemental damage reduction on direct HP-damaging spell effects.
    /// </summary>
    /// <seealso cref="CustomMaterialDefenseResolver"/>
    /// <seealso cref="CustomMaterialFormulaHooks"/>
    internal static class CustomMaterialMagicHooks
    {
        private static readonly Dictionary<Type, bool> isDamageEffectCache =
            new Dictionary<Type, bool>();

        /// <summary>Gets or sets the previously registered <c>SavingThrow</c> formula delegate.</summary>
        internal static Func<DFCareer.Elements, DFCareer.EffectFlags, DaggerfallEntity, int, int> prevSavingThrow { get; set; }

        /// <summary>Gets or sets the previously registered <c>SavingThrowSpellEffect</c> formula delegate.</summary>
        internal static Func<IEntityEffect, DaggerfallEntity, int> prevSavingThrowSpellEffect { get; set; }

        /// <summary>
        /// Formula override entry point for <c>SavingThrow</c>, adding material saving-throw bonuses
        /// and scaling poison saving-throw duration percentages by <see cref="CustomMaterialDefinition.PoisonDurationMultiplier"/>.
        /// </summary>
        internal static int OnSavingThrow(DFCareer.Elements elementType, DFCareer.EffectFlags effectFlags, DaggerfallEntity target, int modifier)
        {
            int matSaveBonus = CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(target, elementType, effectFlags);
            int adjustedMod = modifier + matSaveBonus;

            int result;
            if (prevSavingThrow != null)
                result = prevSavingThrow(elementType, effectFlags, target, adjustedMod);
            else
                result = EvaluateVanillaSavingThrow(elementType, effectFlags, target, adjustedMod);

            bool poisonScaled = false;
            if ((effectFlags & DFCareer.EffectFlags.Poison) != 0 && result > 0)
            {
                float poisonMult = CustomMaterialDefenseResolver.ComputePoisonDurationMaterialMultiplier(target);
                if (!Mathf.Approximately(poisonMult, 1.0f))
                {
                    result = Mathf.Max(0, Mathf.RoundToInt(result * poisonMult));
                    poisonScaled = true;
                }
            }

            // Forward OnSavingThrow when prevSavingThrow did not already invoke VCEH, poison scaling updated result, or self-test subscribers are active
            if (!CustomCombatEventHandlerCompat.IsVcehDelegate(prevSavingThrow) || poisonScaled || CustomCombatEventHandlerCompat.HasTestSubscribersForSelfTest)
                CustomCombatEventHandlerCompat.NotifySavingThrow(elementType, effectFlags, target, result);

            return result;
        }

        private static bool IsDamageSpellEffect(IEntityEffect sourceEffect)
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
        private static int EstimateCasterScaledMagnitude(IEntityEffect sourceEffect)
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
        /// Formula override entry point for <c>SavingThrowSpellEffect</c>, chaining upstream overrides
        /// and applying flat <c>ElementalDamageReduction</c> on direct HP-damaging spell effects.
        /// </summary>
        internal static int OnSavingThrowSpellEffect(IEntityEffect sourceEffect, DaggerfallEntity target)
        {
            if (sourceEffect == null || sourceEffect.ParentBundle == null)
                return 100;

            DFCareer.EffectFlags effectFlags = FormulaHelper.GetEffectFlags(sourceEffect);
            DFCareer.Elements elementType = FormulaHelper.GetElementType(sourceEffect);
            int percentDamageOrDuration;

            if (prevSavingThrowSpellEffect != null)
            {
                // Chain onto upstream mod override first; if material saving-throw modifiers are equipped,
                // evaluate our saving-throw chain when upstream did not already nullify the effect.
                int upstreamPct = prevSavingThrowSpellEffect(sourceEffect, target);
                int matSaveBonus = CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(target, elementType, effectFlags);
                if (matSaveBonus != 0 && upstreamPct > 0)
                {
                    int baseMod = FormulaHelper.GetResistanceModifier(effectFlags, target);
                    percentDamageOrDuration = Mathf.Clamp(OnSavingThrow(elementType, effectFlags, target, baseMod), 0, 100);
                }
                else
                {
                    percentDamageOrDuration = upstreamPct;
                }
            }
            else
            {
                int baseMod = FormulaHelper.GetResistanceModifier(effectFlags, target);
                percentDamageOrDuration = OnSavingThrow(elementType, effectFlags, target, baseMod);
            }

            // Apply flat ElementalDamageReduction for incoming direct HP-damage spell effects (DamageHealth, ContinuousDamageHealth, DrainHealth)
            if (percentDamageOrDuration > 0 && target?.ItemEquipTable?.EquipTable != null && IsDamageSpellEffect(sourceEffect))
            {
                int flatReduction = CustomMaterialDefenseResolver.ComputeElementalDamageReduction(target, elementType, effectFlags);
                if (flatReduction != 0)
                {
                    int rolledEst = EstimateCasterScaledMagnitude(sourceEffect);
                    int afterSave = Mathf.Max(1, Mathf.RoundToInt(rolledEst * (percentDamageOrDuration / 100f)));
                    int targetAfterDr = Mathf.Max(0, afterSave - flatReduction);
                    percentDamageOrDuration = Mathf.Max(0, Mathf.RoundToInt((targetAfterDr / (float)rolledEst) * 100f));
                }
            }
            return percentDamageOrDuration;
        }

        /// <summary>
        /// Evaluates DFU's baseline saving-throw roll when no upstream <c>SavingThrow</c> override is chained.
        /// </summary>
        private static int EvaluateVanillaSavingThrow(
            DFCareer.Elements elementType,
            DFCareer.EffectFlags effectFlags,
            DaggerfallEntity target,
            int modifier)
        {
            if (target == null)
                return 100;

            if (target.HasResistanceFlag(elementType) &&
                UnityEngine.Random.Range(1, 101) <= target.GetResistanceChance(elementType))
            {
                return 0;
            }

            int savingThrow = 50;
            PlayerEntity playerEntity = GameManager.Instance?.PlayerEntity;
            if (target == playerEntity && playerEntity != null)
                ApplyPlayerRacialSavingThrowModifiers(playerEntity, elementType, effectFlags, ref savingThrow);

            DFCareer.ToleranceFlags toleranceFlags = CollectCareerToleranceAndBiographyMod(
                target, playerEntity, effectFlags, out int biographyMod);
            savingThrow = ApplyToleranceFlagsOffset(toleranceFlags, savingThrow) + biographyMod + modifier;

            if (savingThrow >= 100)
                return 0;

            savingThrow = Mathf.Clamp(savingThrow + target.MagicResist, 5, 95);
            int percentDamageOrDuration = 100;
            int roll = UnityEngine.Random.Range(1, 101);
            if (roll <= savingThrow)
            {
                percentDamageOrDuration = (savingThrow - 20 <= roll)
                    ? 100 - 5 * (savingThrow - roll)
                    : 0;
            }
            return Mathf.Clamp(percentDamageOrDuration, 0, 100);
        }

        /// <summary>
        /// Applies racial resistance (<c>+30</c>) and racial immunity (<c>= 100</c>) bonuses from
        /// <paramref name="playerEntity"/>'s active race template.
        /// </summary>
        private static void ApplyPlayerRacialSavingThrowModifiers(
            PlayerEntity playerEntity,
            DFCareer.Elements elementType,
            DFCareer.EffectFlags effectFlags,
            ref int savingThrow)
        {
            var raceTemplate = playerEntity.GetLiveRaceTemplate();
            DFCareer.EffectFlags relevantFlags = MapElementToEffectFlag(elementType, effectFlags);
            if ((effectFlags & DFCareer.EffectFlags.Paralysis) != 0)
                relevantFlags |= DFCareer.EffectFlags.Paralysis;

            if ((raceTemplate.ResistanceFlags & relevantFlags) != 0)
                savingThrow += 30;
            if ((raceTemplate.ImmunityFlags & relevantFlags) != 0)
                savingThrow = 100;
        }

        /// <summary>
        /// Maps a <see cref="DFCareer.Elements"/> value (plus masked Disease/Poison flags) to its
        /// corresponding <see cref="DFCareer.EffectFlags"/> bitmask.
        /// </summary>
        private static DFCareer.EffectFlags MapElementToEffectFlag(
            DFCareer.Elements elementType,
            DFCareer.EffectFlags effectFlags)
        {
            switch (elementType)
            {
                case DFCareer.Elements.Fire:
                    return DFCareer.EffectFlags.Fire;
                case DFCareer.Elements.Frost:
                    return DFCareer.EffectFlags.Frost;
                case DFCareer.Elements.Shock:
                    return DFCareer.EffectFlags.Shock;
                case DFCareer.Elements.Magic:
                    return DFCareer.EffectFlags.Magic;
                case DFCareer.Elements.DiseaseOrPoison:
                    return effectFlags & (DFCareer.EffectFlags.Disease | DFCareer.EffectFlags.Poison);
                default:
                    return DFCareer.EffectFlags.None;
            }
        }

        /// <summary>
        /// Collects combined <see cref="DFCareer.ToleranceFlags"/> and player biography resistance
        /// modifiers across all matching <paramref name="effectFlags"/>.
        /// </summary>
        private static DFCareer.ToleranceFlags CollectCareerToleranceAndBiographyMod(
            DaggerfallEntity target,
            PlayerEntity playerEntity,
            DFCareer.EffectFlags effectFlags,
            out int biographyMod)
        {
            DFCareer.ToleranceFlags toleranceFlags = DFCareer.ToleranceFlags.Normal;
            biographyMod = 0;
            bool isPlayer = target == playerEntity && playerEntity != null;

            if ((effectFlags & DFCareer.EffectFlags.Paralysis) != 0)
                toleranceFlags |= FormulaHelper.GetToleranceFlag(target.Career.Paralysis);
            if ((effectFlags & DFCareer.EffectFlags.Magic) != 0)
            {
                toleranceFlags |= FormulaHelper.GetToleranceFlag(target.Career.Magic);
                if (isPlayer) biographyMod += playerEntity.BiographyResistMagicMod;
            }
            if ((effectFlags & DFCareer.EffectFlags.Poison) != 0)
            {
                toleranceFlags |= FormulaHelper.GetToleranceFlag(target.Career.Poison);
                if (isPlayer) biographyMod += playerEntity.BiographyResistPoisonMod;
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
                if (isPlayer) biographyMod += playerEntity.BiographyResistDiseaseMod;
            }

            return toleranceFlags;
        }

        /// <summary>
        /// Applies career tolerance score adjustments (<c>+50</c> Immune, <c>+25</c> Resistant,
        /// <c>-25</c> LowTolerance, <c>-50</c> CriticalWeakness).
        /// </summary>
        private static int ApplyToleranceFlagsOffset(DFCareer.ToleranceFlags toleranceFlags, int savingThrow)
        {
            if ((toleranceFlags & DFCareer.ToleranceFlags.Immune) != 0) savingThrow += 50;
            if ((toleranceFlags & DFCareer.ToleranceFlags.CriticalWeakness) != 0) savingThrow -= 50;
            if ((toleranceFlags & DFCareer.ToleranceFlags.LowTolerance) != 0) savingThrow -= 25;
            if ((toleranceFlags & DFCareer.ToleranceFlags.Resistant) != 0) savingThrow += 25;
            return savingThrow;
        }
    }
}

