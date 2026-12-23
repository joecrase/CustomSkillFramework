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
        /// Evaluates DFU's baseline saving-throw roll for <paramref name="target"/> and records
        /// the classic roll in <see cref="CombatMagicTelemetryTracker"/>.
        /// </summary>
        /// <param name="elementType">Spell element category.</param>
        /// <param name="effectFlags">Spell effect flags bitmask.</param>
        /// <param name="target">Defending entity.</param>
        /// <param name="modifier">Combined base resistance and custom material saving-throw modifier.</param>
        /// <returns>Resulting spell effect percentage (<c>0..100</c>).</returns>
        internal static int EvaluateVanillaSavingThrow(
            DFCareer.Elements elementType,
            DFCareer.EffectFlags effectFlags,
            DaggerfallEntity target,
            int modifier)
        {
            if (target == null)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("VanillaSavingThrowEvaluator.EvaluateVanillaSavingThrow: early exit (target is null).");
                return FULL_SPELL_EFFECT_PERCENT;
            }

            if (elementType >= DFCareer.Elements.Fire && elementType <= DFCareer.Elements.Magic &&
                target.HasResistanceFlag(elementType) &&
                UnityEngine.Random.Range(D100_MIN_ROLL, D100_MAX_EXCLUSIVE) <= target.GetResistanceChance(elementType))
            {
                return 0;
            }

            int savingThrow = BASE_SAVING_THROW_CHANCE;
            PlayerEntity playerEntity = GameManager.Instance?.PlayerEntity;
            if (target == playerEntity && playerEntity != null)
                ApplyPlayerRacialSavingThrowModifiers(playerEntity, elementType, effectFlags, ref savingThrow);

            DFCareer.ToleranceFlags toleranceFlags = CollectCareerToleranceAndBiographyMod(
                target, playerEntity, effectFlags, out int biographyMod);
            savingThrow = ApplyToleranceFlagsOffset(toleranceFlags, savingThrow) + biographyMod + modifier;

            if (savingThrow >= FULL_SPELL_EFFECT_PERCENT)
                return 0;

            savingThrow = Mathf.Clamp(savingThrow + target.MagicResist, MIN_SAVING_THROW_CHANCE, MAX_SAVING_THROW_CHANCE);
            int percentDamageOrDuration = FULL_SPELL_EFFECT_PERCENT;
            int roll = UnityEngine.Random.Range(D100_MIN_ROLL, D100_MAX_EXCLUSIVE);
            if (roll <= savingThrow)
            {
                percentDamageOrDuration = (savingThrow - PARTIAL_SAVE_MARGIN <= roll)
                    ? FULL_SPELL_EFFECT_PERCENT - PARTIAL_SAVE_STEP_PERCENT * (savingThrow - roll)
                    : 0;
            }

            CombatMagicTelemetryTracker.RecordClassicSavingThrowRoll(target, roll, savingThrow);
            return Mathf.Clamp(percentDamageOrDuration, 0, FULL_SPELL_EFFECT_PERCENT);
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
