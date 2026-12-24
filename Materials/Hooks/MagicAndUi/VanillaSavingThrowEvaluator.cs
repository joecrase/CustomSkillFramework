using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;

namespace CustomSkillFramework
{
    /// <summary>
    /// Evaluates Daggerfall Unity's baseline <c>SavingThrow</c> roll (including racial resistance/immunity,
    /// career tolerance flags, and player biography resistance modifiers) when no upstream mod override is chained.
    /// </summary>
    /// <seealso cref="CustomMaterialMagicHooks"/>
    /// <seealso cref="ElementalSpellMitigationHelper"/>
    internal static class VanillaSavingThrowEvaluator
    {
        private const int FULL_SPELL_EFFECT_PERCENT = 100;
        private const int BASE_SAVING_THROW_CHANCE = 50;
        private const int MIN_SAVING_THROW_CHANCE = 5;
        private const int MAX_SAVING_THROW_CHANCE = 95;
        private const int PARTIAL_SAVE_MARGIN = 20;
        private const int PARTIAL_SAVE_STEP_PERCENT = 5;
        private const int RACIAL_RESISTANCE_SAVE_BONUS = 30;
        private const int TOLERANCE_IMMUNE_BONUS = 50;
        private const int TOLERANCE_RESISTANT_BONUS = 25;
        private const int D100_MIN_ROLL = 1;
        private const int D100_MAX_EXCLUSIVE = 101;

        /// <summary>
        /// Evaluates DFU's baseline saving-throw roll for <paramref name="target"/> when callers
        /// pass a single pre-combined modifier.
        /// </summary>
        internal static int EvaluateVanillaSavingThrow(
            DFCareer.Elements elementType,
            DFCareer.EffectFlags effectFlags,
            DaggerfallEntity target,
            int modifier)
        {
            return EvaluateVanillaSavingThrow(elementType, effectFlags, target, modifier, 0);
        }

        /// <summary>
        /// Evaluates DFU's baseline saving-throw roll for <paramref name="target"/> and records
        /// the itemized factor breakdown in <see cref="CombatMagicTelemetryTracker"/>.
        /// </summary>
        internal static int EvaluateVanillaSavingThrow(
            DFCareer.Elements elementType,
            DFCareer.EffectFlags effectFlags,
            DaggerfallEntity target,
            int baseResistanceMod,
            int matSaveBonus)
        {
            if (target == null)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("VanillaSavingThrowEvaluator.EvaluateVanillaSavingThrow: early exit (target is null).");
                return FULL_SPELL_EFFECT_PERCENT;
            }

            SpellSaveBreakdown breakdown = BuildClassicFactorBreakdown(
                elementType, effectFlags, target, baseResistanceMod, matSaveBonus, rollNativeResistFlag: true);

            if (breakdown.ImmunityReason != SpellImmunityReason.None)
            {
                CombatMagicTelemetryTracker.RecordClassicSavingThrowBreakdown(target, breakdown);
                return 0;
            }

            int savingThrow = breakdown.ClampedThreshold;
            int percentDamageOrDuration = FULL_SPELL_EFFECT_PERCENT;
            int roll = UnityEngine.Random.Range(D100_MIN_ROLL, D100_MAX_EXCLUSIVE);
            if (roll <= savingThrow)
            {
                percentDamageOrDuration = (savingThrow - PARTIAL_SAVE_MARGIN <= roll)
                    ? FULL_SPELL_EFFECT_PERCENT - PARTIAL_SAVE_STEP_PERCENT * (savingThrow - roll)
                    : 0;
            }

            breakdown.HasRoll = true;
            breakdown.Roll = roll;
            CombatMagicTelemetryTracker.RecordClassicSavingThrowBreakdown(target, breakdown);
            return Mathf.Clamp(percentDamageOrDuration, 0, FULL_SPELL_EFFECT_PERCENT);
        }

        /// <summary>
        /// Computes the deterministic classic saving-throw factor breakdown (<c>Base 50</c>, Racial,
        /// Career tolerance, Biography, active effect resistance, <c>MagicResist</c>, and custom material
        /// bonus) without rolling <c>d100</c> when <paramref name="rollNativeResistFlag"/> is <see langword="false"/>.
        /// </summary>
        internal static SpellSaveBreakdown BuildClassicFactorBreakdown(
            DFCareer.Elements elementType,
            DFCareer.EffectFlags effectFlags,
            DaggerfallEntity target,
            int baseResistanceMod,
            int matSaveBonus,
            bool rollNativeResistFlag)
        {
            var breakdown = new SpellSaveBreakdown
            {
                HasClassicBreakdown = true,
                BaseThreshold = BASE_SAVING_THROW_CHANCE,
                BaseResistanceMod = baseResistanceMod,
                MaterialSaveBonus = matSaveBonus,
                MagicResistMod = target.MagicResist
            };

            if (rollNativeResistFlag &&
                elementType >= DFCareer.Elements.Fire && elementType <= DFCareer.Elements.Magic &&
                target.HasResistanceFlag(elementType))
            {
                int nativeChance = target.GetResistanceChance(elementType);
                if (UnityEngine.Random.Range(D100_MIN_ROLL, D100_MAX_EXCLUSIVE) <= nativeChance)
                {
                    breakdown.ImmunityReason = SpellImmunityReason.NativeResistFlag;
                    breakdown.NativeResistChance = nativeChance;
                    breakdown.ClampedThreshold = FULL_SPELL_EFFECT_PERCENT;
                    return breakdown;
                }
            }

            int savingThrow = BASE_SAVING_THROW_CHANCE;
            PlayerEntity playerEntity = GameManager.Instance?.PlayerEntity;
            if (target == playerEntity && playerEntity != null)
            {
                int beforeRace = savingThrow;
                ApplyPlayerRacialSavingThrowModifiers(playerEntity, elementType, effectFlags, ref savingThrow);
                if (savingThrow >= FULL_SPELL_EFFECT_PERCENT)
                    breakdown.ImmunityReason = SpellImmunityReason.RacialImmunity;
                else
                    breakdown.RacialMod = savingThrow - beforeRace;
            }

            DFCareer.ToleranceFlags toleranceFlags = CollectCareerToleranceAndBiographyMod(
                target, playerEntity, effectFlags, out int biographyMod);
            int beforeTolerance = savingThrow;
            savingThrow = ApplyToleranceFlagsOffset(toleranceFlags, savingThrow);
            breakdown.CareerToleranceMod = savingThrow - beforeTolerance;
            breakdown.BiographyMod = biographyMod;

            int combinedMod = baseResistanceMod + matSaveBonus;
            savingThrow += biographyMod + combinedMod;
            breakdown.UnclampedThreshold = savingThrow + target.MagicResist;

            if (savingThrow >= FULL_SPELL_EFFECT_PERCENT)
            {
                if (breakdown.ImmunityReason == SpellImmunityReason.None)
                    breakdown.ImmunityReason = SpellImmunityReason.ThresholdCap;
                breakdown.ClampedThreshold = FULL_SPELL_EFFECT_PERCENT;
                return breakdown;
            }

            breakdown.ClampedThreshold = Mathf.Clamp(savingThrow + target.MagicResist, MIN_SAVING_THROW_CHANCE, MAX_SAVING_THROW_CHANCE);
            return breakdown;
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
                savingThrow += RACIAL_RESISTANCE_SAVE_BONUS;
            if ((raceTemplate.ImmunityFlags & relevantFlags) != 0)
                savingThrow = FULL_SPELL_EFFECT_PERCENT;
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
            if ((toleranceFlags & DFCareer.ToleranceFlags.Immune) != 0) savingThrow += TOLERANCE_IMMUNE_BONUS;
            if ((toleranceFlags & DFCareer.ToleranceFlags.CriticalWeakness) != 0) savingThrow -= TOLERANCE_IMMUNE_BONUS;
            if ((toleranceFlags & DFCareer.ToleranceFlags.LowTolerance) != 0) savingThrow -= TOLERANCE_RESISTANT_BONUS;
            if ((toleranceFlags & DFCareer.ToleranceFlags.Resistant) != 0) savingThrow += TOLERANCE_RESISTANT_BONUS;
            return savingThrow;
        }
    }
}
