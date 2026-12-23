using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.Items;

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

        private static readonly HashSet<int> observedEffectManagerIds =
            new HashSet<int>();

        private const int MIN_BASE_SPELL_POINT_COST = 5;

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
                string saveHandler = matSaveBonus != 0 ? $"{ModCompatKeys.LABEL_CSF_MAT_SAVE} -> {upstreamTitle}" : upstreamTitle;
                CombatMagicTelemetryTracker.RecordSavingThrowHandler(saveHandler);
                result = prevSavingThrow(elementType, effectFlags, target, adjustedMod);
            }
            else
            {
                CombatMagicTelemetryTracker.RecordSavingThrowHandler(matSaveBonus != 0 ? ModCompatKeys.LABEL_CSF_MAT_SAVE : ModCompatKeys.LABEL_VANILLA_DFU);
                result = EvaluateVanillaSavingThrow(elementType, effectFlags, target, adjustedMod);
            }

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

            EnsureIncumbentMergeObserver(target);
            DFCareer.EffectFlags effectFlags = FormulaHelper.GetEffectFlags(sourceEffect);
            DFCareer.Elements elementType = FormulaHelper.GetElementType(sourceEffect);
            int matSaveBonus = CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(target, elementType, effectFlags);
            int upstreamRecordedPct = 100;
            int percentDamageOrDuration;

            if (prevSavingThrowSpellEffect != null)
            {
                if (MightyMagickCompat.IsSavingThrowActive)
                {
                    // Guard against MightyMagick's CalculateWithWillPower dereferencing sourceEffect.Caster when null
                    if (sourceEffect.Caster == null && sourceEffect.Properties.SupportMagnitude)
                    {
                        int baseMod = FormulaHelper.GetResistanceModifier(effectFlags, target);
                        percentDamageOrDuration = OnSavingThrow(elementType, effectFlags, target, baseMod);
                        upstreamRecordedPct = percentDamageOrDuration;
                    }
                    else
                    {
                        int upstreamPct = prevSavingThrowSpellEffect(sourceEffect, target);
                        upstreamRecordedPct = upstreamPct;
                        percentDamageOrDuration = MightyMagickCompat.BlendMaterialBonusIntoMightyMagickSavingThrow(
                            upstreamPct,
                            matSaveBonus,
                            sourceEffect,
                            target);
                    }
                }
                else
                {
                    // Chain onto upstream mod override first; if material saving-throw modifiers are equipped,
                    // evaluate our saving-throw chain when upstream did not already nullify the effect.
                    int upstreamPct = prevSavingThrowSpellEffect(sourceEffect, target);
                    upstreamRecordedPct = upstreamPct;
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
            }
            else
            {
                int baseMod = FormulaHelper.GetResistanceModifier(effectFlags, target);
                percentDamageOrDuration = OnSavingThrow(elementType, effectFlags, target, baseMod);
                upstreamRecordedPct = percentDamageOrDuration;
            }

            int recordedFlatDr = 0;
            float recordedElemMult = 1.0f;
            bool isDamageSpell = IsDamageSpellEffect(sourceEffect);
            int recordedBaseDmg = isDamageSpell ? EstimateCasterScaledMagnitude(sourceEffect) : 0;
            int recordedFinalDmg = isDamageSpell
                ? Mathf.Max(0, Mathf.RoundToInt(recordedBaseDmg * (percentDamageOrDuration / 100f)))
                : 0;

            // Apply flat ElementalDamageReduction, slot-weighted ElementalDamageMultiplier, and per-item ConditionLossMultiplierVsElement
            if (percentDamageOrDuration > 0 && target?.ItemEquipTable?.EquipTable != null && isDamageSpell)
            {
                string effectKey = sourceEffect.Properties.Key;
                recordedFlatDr = CustomMaterialDefenseResolver.ComputeElementalDamageReduction(target, elementType, effectFlags);
                recordedElemMult = CustomMaterialMultiplierResolver.ComputeElementalDamageMultiplier(target, elementType, effectFlags, effectKey);

                int afterSave = Mathf.Max(1, Mathf.RoundToInt(recordedBaseDmg * (percentDamageOrDuration / 100f)));
                int targetAfterDr = Mathf.Max(0, afterSave - recordedFlatDr);
                int finalMagnitude = Mathf.Max(0, Mathf.RoundToInt(targetAfterDr * recordedElemMult));
                recordedFinalDmg = finalMagnitude;

                if (recordedFlatDr != 0 || !Mathf.Approximately(recordedElemMult, 1.0f))
                    percentDamageOrDuration = Mathf.Max(0, Mathf.RoundToInt((finalMagnitude / (float)recordedBaseDmg) * 100f));

                if (finalMagnitude > 0)
                    ApplyElementalArmorConditionWear(target, elementType, effectFlags, effectKey, finalMagnitude);
            }

            bool handledByMightyMagickFormula =
                prevSavingThrowSpellEffect != null &&
                MightyMagickCompat.IsSavingThrowActive &&
                sourceEffect.Caster != null &&
                sourceEffect.Properties.SupportMagnitude;

            bool hasCsfEffectMod = matSaveBonus != 0 || recordedFlatDr != 0 || !Mathf.Approximately(recordedElemMult, 1.0f);
            string handlerLabel;
            if (handledByMightyMagickFormula)
            {
                handlerLabel = hasCsfEffectMod
                    ? $"MM {MightyMagickCompat.SavingThrowMultiplier:F2}x + CSF"
                    : $"MM {MightyMagickCompat.SavingThrowMultiplier:F2}x";
            }
            else if (!string.IsNullOrEmpty(CombatMagicTelemetryTracker.ConsumePendingSavingThrowHandler()))
            {
                handlerLabel = CombatMagicTelemetryTracker.LastConsumedHandlerLabel;
            }
            else if (prevSavingThrowSpellEffect != null)
            {
                string upstreamEffectMod = ResolveDelegateModTitle(prevSavingThrowSpellEffect);
                handlerLabel = hasCsfEffectMod ? $"CSF -> {upstreamEffectMod}" : upstreamEffectMod;
            }
            else
            {
                handlerLabel = hasCsfEffectMod ? ModCompatKeys.LABEL_CSF_MAT_SAVE : ModCompatKeys.LABEL_VANILLA_DFU;
            }

            CombatMagicTelemetryTracker.RecordPlayerInvolvedSpellSave(
                sourceEffect,
                target,
                elementType,
                upstreamRecordedPct,
                percentDamageOrDuration,
                matSaveBonus,
                recordedFlatDr,
                recordedElemMult,
                isDamageSpell,
                recordedBaseDmg,
                recordedFinalDmg,
                handledByMightyMagickFormula,
                handlerLabel);

            return percentDamageOrDuration;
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

            int baseWear = Mathf.Max(1, finalMagnitude / 10);
            PlayerEntity playerTarget = target as PlayerEntity;
            bool anyBroken = false;

            for (int i = 0; i < equipped.Count; i++)
            {
                DaggerfallUnityItem item = equipped[i];
                if (item.ItemGroup != ItemGroups.Armor && !item.IsShield)
                    continue;

                CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
                if (mat == null)
                    continue;

                float combinedWearMult = CustomMaterialMultiplierResolver.ResolveElementalConditionLossMultiplier(
                    mat, elementType, effectFlags, effectKey);
                if (combinedWearMult < 0f)
                    continue;

                int finalWear = Mathf.RoundToInt(baseWear * combinedWearMult);
                if (finalWear <= 0)
                    continue;

                if (item.IsEnchanted && playerTarget != null)
                    item.LowerCondition(finalWear, target, playerTarget.Items);
                else
                    item.LowerCondition(finalWear, target);

                if (item.currentCondition <= 0)
                    anyBroken = true;
            }

            if (anyBroken && playerTarget != null)
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: playerTarget);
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

            if (elementType >= DFCareer.Elements.Fire && elementType <= DFCareer.Elements.Magic &&
                target.HasResistanceFlag(elementType) &&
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
            CombatMagicTelemetryTracker.RecordClassicSavingThrowRoll(target, roll, savingThrow);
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

