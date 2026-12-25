using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.MagicAndEffects;

namespace CustomSkillFramework
{
    /// <summary>
    /// Formula override entry points for <c>CalculateTotalEffectCosts</c>, <c>SavingThrow</c>, and
    /// <c>SavingThrowSpellEffect</c>, chaining upstream mod delegates and delegating baseline
    /// saving-throw rolls to <see cref="VanillaSavingThrowEvaluator"/> and elemental damage/armor
    /// wear to <see cref="ElementalSpellMitigationHelper"/>.
    /// </summary>
    /// <seealso cref="VanillaSavingThrowEvaluator"/>
    /// <seealso cref="ElementalSpellMitigationHelper"/>
    /// <seealso cref="CustomMaterialFormulaHooks"/>
    internal static class CustomMaterialMagicHooks
    {
        private static readonly HashSet<int> observedEffectManagerIds =
            new HashSet<int>();

        private const int MIN_BASE_SPELL_POINT_COST = 5;
        private const int FULL_SPELL_EFFECT_PERCENT = 100;
        private const float FULL_SPELL_EFFECT_PERCENT_F = 100f;

        /// <summary>
        /// Subscribes once to <paramref name="target"/>'s <see cref="EntityEffectManager.OnAssignBundle"/>
        /// so subsequent incumbent spell casts (e.g. spam-casting <c>Paralyze</c> on an already-paralyzed
        /// target) are reported as <c>N/A (Already Active / Merged)</c> in the Magic HUD.
        /// </summary>
        private static void EnsureIncumbentMergeObserver(DaggerfallEntity target)
        {
            EntityEffectManager effMgr = target?.EntityBehaviour?.GetComponent<EntityEffectManager>();
            if (effMgr == null)
                return;

            int instanceId = effMgr.GetInstanceID();
            if (!observedEffectManagerIds.Add(instanceId))
                return;

            effMgr.OnAssignBundle += bundleAdded =>
            {
                if (bundleAdded != null &&
                    bundleAdded.bundleType == BundleTypes.Spell &&
                    (bundleAdded.liveEffects == null || bundleAdded.liveEffects.Count == 0))
                {
                    CombatMagicTelemetryTracker.RecordIncumbentAlreadyActive(bundleAdded, effMgr.EntityBehaviour?.Entity);
                }
            };
        }

        /// <summary>Gets or sets the previously registered <c>SavingThrow</c> formula delegate.</summary>
        internal static Func<DFCareer.Elements, DFCareer.EffectFlags, DaggerfallEntity, int, int> prevSavingThrow { get; set; }

        /// <summary>Gets or sets the previously registered <c>SavingThrowSpellEffect</c> formula delegate.</summary>
        internal static Func<IEntityEffect, DaggerfallEntity, int> prevSavingThrowSpellEffect { get; set; }

        /// <summary>Gets or sets the previously registered <c>CalculateTotalEffectCosts</c> formula delegate.</summary>
        internal static Func<EffectEntry[], TargetTypes, DaggerfallEntity, bool, FormulaHelper.SpellCost> prevCalculateTotalEffectCosts { get; set; }

        /// <summary>
        /// Formula override entry point for <c>CalculateTotalEffectCosts</c>, chaining upstream overrides
        /// and adjusting spell-point costs for custom-material armor protection tiers when <c>MightyMagick</c>'s
        /// <c>EquipmentPenalty</c> module is active.
        /// </summary>
        internal static FormulaHelper.SpellCost OnCalculateTotalEffectCosts(
            EffectEntry[] effectEntries,
            TargetTypes targetType,
            DaggerfallEntity casterEntity = null,
            bool minimumCastingCost = false)
        {
            FormulaHelper.SpellCost costs = prevCalculateTotalEffectCosts != null
                ? prevCalculateTotalEffectCosts(effectEntries, targetType, casterEntity, minimumCastingCost)
                : EvaluateVanillaTotalEffectCosts(effectEntries, targetType, casterEntity, minimumCastingCost);

            return MightyMagickEquipmentPenaltyBridge.ApplyEquipmentPenalty(costs, casterEntity);
        }

        /// <summary>
        /// Evaluates DFU's baseline <c>CalculateTotalEffectCosts</c> formula when no upstream delegate is chained.
        /// </summary>
        private static FormulaHelper.SpellCost EvaluateVanillaTotalEffectCosts(
            EffectEntry[] effectEntries,
            TargetTypes targetType,
            DaggerfallEntity casterEntity,
            bool minimumCastingCost)
        {
            var totalCost = new FormulaHelper.SpellCost();
            if (effectEntries == null || effectEntries.Length == 0)
                return totalCost;

            for (int i = 0; i < effectEntries.Length; i++)
            {
                if (string.IsNullOrEmpty(effectEntries[i].Key))
                    continue;

                FormulaHelper.SpellCost entryCost = FormulaHelper.CalculateEffectCosts(effectEntries[i], casterEntity);
                totalCost.goldCost += entryCost.goldCost;
                totalCost.spellPointCost += entryCost.spellPointCost;
            }

            totalCost.goldCost = FormulaHelper.ApplyTargetCostMultiplier(totalCost.goldCost, targetType);
            totalCost.spellPointCost = FormulaHelper.ApplyTargetCostMultiplier(totalCost.spellPointCost, targetType);

            if (minimumCastingCost)
                totalCost.spellPointCost = MIN_BASE_SPELL_POINT_COST;

            if (totalCost.spellPointCost < MIN_BASE_SPELL_POINT_COST)
                totalCost.spellPointCost = MIN_BASE_SPELL_POINT_COST;

            return totalCost;
        }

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
            {
                string upstreamTitle = ResolveDelegateModTitle(prevSavingThrow);
                string saveHandler = matSaveBonus != 0 ? $"CSF + {upstreamTitle}" : upstreamTitle;
                CombatMagicTelemetryTracker.RecordSavingThrowHandler(saveHandler);
                if (target != null)
                {
                    SpellSaveBreakdown externalBreakdown = VanillaSavingThrowEvaluator.BuildClassicFactorBreakdown(
                        elementType, effectFlags, target, modifier, matSaveBonus, rollNativeResistFlag: false);
                    CombatMagicTelemetryTracker.RecordClassicSavingThrowBreakdown(target, externalBreakdown);
                }
                result = prevSavingThrow(elementType, effectFlags, target, adjustedMod);
            }
            else
            {
                CombatMagicTelemetryTracker.RecordSavingThrowHandler(matSaveBonus != 0 ? ModCompatKeys.LABEL_CSF_MAT_SAVE : ModCompatKeys.LABEL_VANILLA_DFU);
                result = VanillaSavingThrowEvaluator.EvaluateVanillaSavingThrow(elementType, effectFlags, target, modifier, matSaveBonus);
            }

            bool poisonScaled = false;
            if ((effectFlags & DFCareer.EffectFlags.Poison) != 0 && result > 0)
            {
                float poisonMult = CustomMaterialDefenseResolver.ComputePoisonDurationMaterialMultiplier(target);
                if (!Mathf.Approximately(poisonMult, 1.0f))
                {
                    result = Mathf.Max(0, Mathf.RoundToInt(result * poisonMult));
                    CombatMagicTelemetryTracker.RecordPoisonDurationMultiplier(target, poisonMult);
                    poisonScaled = true;
                }
            }

            // Forward OnSavingThrow when prevSavingThrow did not already invoke VCEH, poison scaling updated result, or self-test subscribers are active
            if (!CustomCombatEventHandlerCompat.IsVcehDelegate(prevSavingThrow) || poisonScaled || CustomCombatEventHandlerCompat.HasTestSubscribersForSelfTest)
                CustomCombatEventHandlerCompat.NotifySavingThrow(elementType, effectFlags, target, result);

            return result;
        }

        /// <summary>
        /// Formula override entry point for <c>SavingThrowSpellEffect</c>, chaining upstream overrides
        /// and applying flat <c>ElementalDamageReduction</c>, slot-weighted <c>ElementalDamageMultiplier</c>,
        /// and per-piece <c>ConditionLossMultiplierVsElement</c> on direct HP-damaging spell effects.
        /// </summary>
        /// <param name="sourceEffect">Incoming spell effect instance.</param>
        /// <param name="target">Defending entity.</param>
        /// <returns>Final spell effect percentage (<c>0..100</c>).</returns>
        internal static int OnSavingThrowSpellEffect(IEntityEffect sourceEffect, DaggerfallEntity target)
        {
            if (sourceEffect == null || sourceEffect.ParentBundle == null)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("CustomMaterialMagicHooks.OnSavingThrowSpellEffect: early exit (sourceEffect or ParentBundle is null).");
                return FULL_SPELL_EFFECT_PERCENT;
            }

            EnsureIncumbentMergeObserver(target);
            DFCareer.EffectFlags effectFlags = FormulaHelper.GetEffectFlags(sourceEffect);
            DFCareer.Elements elementType = FormulaHelper.GetElementType(sourceEffect);
            int matSaveBonus = CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(target, elementType, effectFlags);

            int percentDamageOrDuration;
            int upstreamRecordedPct;
            bool handledByBoWDirect = BattleOfWillsCompat.TryEvaluateSavingThrowSpellEffect(
                sourceEffect,
                target,
                elementType,
                effectFlags,
                matSaveBonus,
                out percentDamageOrDuration,
                out upstreamRecordedPct,
                out bool handledByHybridMagnitude,
                out string bowHandlerLabel);

            if (!handledByBoWDirect)
            {
                percentDamageOrDuration = EvaluateSpellSavingThrowChain(
                    sourceEffect, target, elementType, effectFlags, matSaveBonus, out upstreamRecordedPct);
            }
            int postMatSavePct = percentDamageOrDuration;

            bool isDamageSpell = ElementalSpellMitigationHelper.IsDamageSpellEffect(sourceEffect);
            int recordedBaseDmg = isDamageSpell ? ElementalSpellMitigationHelper.EstimateCasterScaledMagnitude(sourceEffect) : 0;
            var mitigation = new ElementalSpellMitigationHelper.ElementalMitigationResult
            {
                FinalDamage = isDamageSpell
                    ? Mathf.Max(0, Mathf.RoundToInt(recordedBaseDmg * (postMatSavePct / FULL_SPELL_EFFECT_PERCENT_F)))
                    : 0,
                ElementalMultiplier = 1.0f
            };

            if (percentDamageOrDuration > 0 && target?.ItemEquipTable?.EquipTable != null && isDamageSpell)
            {
                percentDamageOrDuration = ElementalSpellMitigationHelper.ApplyElementalDamageMitigationAndWear(
                    sourceEffect,
                    target,
                    elementType,
                    effectFlags,
                    percentDamageOrDuration,
                    recordedBaseDmg,
                    out mitigation);
            }

            int recordedFlatDr = mitigation.FlatDamageReduction;
            float recordedElemMult = mitigation.ElementalMultiplier;
            int recordedFinalDmg = mitigation.FinalDamage;

            bool handledByMightyMagickFormula = handledByHybridMagnitude ||
                (!handledByBoWDirect &&
                 prevSavingThrowSpellEffect != null &&
                 MightyMagickCompat.IsSavingThrowActive &&
                 sourceEffect.Caster != null &&
                 sourceEffect.Properties.SupportMagnitude);

            bool hasCsfEffectMod = matSaveBonus != 0 || recordedFlatDr != 0 || !Mathf.Approximately(recordedElemMult, 1.0f);
            string handlerLabel = !string.IsNullOrEmpty(bowHandlerLabel)
                ? bowHandlerLabel
                : ResolveSpellSaveHandlerLabel(handledByMightyMagickFormula, hasCsfEffectMod);

            CombatMagicTelemetryTracker.RecordPlayerInvolvedSpellSave(
                sourceEffect,
                target,
                elementType,
                upstreamRecordedPct,
                postMatSavePct,
                percentDamageOrDuration,
                matSaveBonus,
                recordedFlatDr,
                recordedElemMult,
                isDamageSpell,
                recordedBaseDmg,
                recordedFinalDmg,
                handledByMightyMagickFormula,
                handlerLabel);

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialMagicHooks.OnSavingThrowSpellEffect: effect='{sourceEffect.Properties.Key}', target='{target?.Name ?? "null"}', upstreamPct={upstreamRecordedPct}%, finalPct={percentDamageOrDuration}%.");

            return percentDamageOrDuration;
        }

        private static int EvaluateSpellSavingThrowChain(
            IEntityEffect sourceEffect,
            DaggerfallEntity target,
            DFCareer.Elements elementType,
            DFCareer.EffectFlags effectFlags,
            int matSaveBonus,
            out int upstreamRecordedPct)
        {
            if (prevSavingThrowSpellEffect == null)
            {
                int baseMod = FormulaHelper.GetResistanceModifier(effectFlags, target);
                int vanillaPct = OnSavingThrow(elementType, effectFlags, target, baseMod);
                upstreamRecordedPct = vanillaPct;
                return vanillaPct;
            }

            if (MightyMagickCompat.IsSavingThrowActive)
            {
                // Guard against MightyMagick's CalculateWithWillPower dereferencing sourceEffect.Caster when null
                if (sourceEffect.Caster == null && sourceEffect.Properties.SupportMagnitude)
                {
                    int baseMod = FormulaHelper.GetResistanceModifier(effectFlags, target);
                    int fallbackPct = OnSavingThrow(elementType, effectFlags, target, baseMod);
                    upstreamRecordedPct = fallbackPct;
                    return fallbackPct;
                }

                upstreamRecordedPct = prevSavingThrowSpellEffect(sourceEffect, target);
                return MightyMagickCompat.BlendMaterialBonusIntoMightyMagickSavingThrow(
                    upstreamRecordedPct,
                    matSaveBonus,
                    sourceEffect,
                    target);
            }

            // Chain onto upstream mod override first; if material saving-throw modifiers are equipped,
            // evaluate our saving-throw chain when upstream did not already nullify the effect.
            upstreamRecordedPct = prevSavingThrowSpellEffect(sourceEffect, target);
            if (matSaveBonus != 0 && upstreamRecordedPct > 0)
            {
                int baseMod = FormulaHelper.GetResistanceModifier(effectFlags, target);
                return Mathf.Clamp(OnSavingThrow(elementType, effectFlags, target, baseMod), 0, FULL_SPELL_EFFECT_PERCENT);
            }

            return upstreamRecordedPct;
        }

        private static string ResolveSpellSaveHandlerLabel(bool handledByMightyMagickFormula, bool hasCsfEffectMod)
        {
            if (handledByMightyMagickFormula)
            {
                return hasCsfEffectMod
                    ? $"MM {MightyMagickCompat.SavingThrowMultiplier:F2}x + CSF"
                    : $"MM {MightyMagickCompat.SavingThrowMultiplier:F2}x";
            }

            if (!string.IsNullOrEmpty(CombatMagicTelemetryTracker.ConsumePendingSavingThrowHandler()))
                return CombatMagicTelemetryTracker.LastConsumedHandlerLabel;

            if (prevSavingThrowSpellEffect != null)
            {
                string upstreamEffectMod = ResolveDelegateModTitle(prevSavingThrowSpellEffect);
                return hasCsfEffectMod ? $"CSF -> {upstreamEffectMod}" : upstreamEffectMod;
            }

            return hasCsfEffectMod ? ModCompatKeys.LABEL_CSF_MAT_SAVE : ModCompatKeys.LABEL_VANILLA_DFU;
        }

        private static string ResolveDelegateModTitle(Delegate del)
        {
            string modTitle = CombatFormulaPanelRenderer.ResolveModTitleFromDelegate(del);
            if (!string.IsNullOrEmpty(modTitle))
            {
                if (string.Equals(modTitle, ModCompatKeys.MOD_VANILLA_COMBAT_EVENT_HANDLER, StringComparison.OrdinalIgnoreCase))
                    return ModCompatKeys.LABEL_VCEH;
                return modTitle;
            }

            Type declaringType = del?.Method?.DeclaringType;
            if (declaringType == null)
                return ModCompatKeys.LABEL_UPSTREAM_MOD;

            return !string.IsNullOrEmpty(declaringType.Namespace) ? declaringType.Namespace : declaringType.Name;
        }
    }
}

