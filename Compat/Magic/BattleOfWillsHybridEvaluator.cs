using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop;

namespace CustomSkillFramework
{
    /// <summary>
    /// Evaluates magnitude-based spells (<c>SupportMagnitude == true</c>) in <c>Hybrid (BoW + MightyMagick)</c>
    /// mode, combining <c>MightyMagick</c>'s deterministic resistance/Willpower percentage formula with
    /// <c>Battle of Wills</c>' Endurance substitution on Poison/Disease, Luck differential, and additive
    /// <c>Bonus to Hit</c> / <c>Phobia</c> career traits.
    /// </summary>
    /// <seealso cref="BattleOfWillsCompat"/>
    /// <seealso cref="MightyMagickCompat"/>
    internal static class BattleOfWillsHybridEvaluator
    {
        private const int STAT_BASELINE = 50;
        private const int LUCK_DIVISOR = 10;
        private const int FULL_PERCENT = 100;
        private const float PERCENT_SCALE_F = 100f;
        private const int MM_RACIAL_RESIST_BONUS = 50;
        private const int MM_TOLERANCE_IMMUNE = 100;
        private const int MM_TOLERANCE_RESISTANT = 50;
        private const int MM_TOLERANCE_LOW = -50;
        private const int MM_TOLERANCE_CRITICAL_WEAKNESS = -100;
        private const int BOW_ENEMY_BONUS_RESIST_DELTA = -25;
        private const int BOW_ENEMY_PHOBIA_BASE_RESIST = 20;
        private const int BOW_ENEMY_PHOBIA_LEVEL_OFFSET = 4;

        /// <summary>
        /// Computes the <c>Hybrid (BoW + MightyMagick)</c> post-material-save percentage for a
        /// magnitude-capable spell effect (<paramref name="sourceEffect"/>).
        /// </summary>
        internal static int EvaluateHybridMagnitudeSpell(
            IEntityEffect sourceEffect,
            DaggerfallEntity target,
            DFCareer.Elements elementType,
            DFCareer.EffectFlags effectFlags,
            int matSaveBonus,
            out int upstreamRecordedPct)
        {
            DaggerfallEntity caster = sourceEffect?.Caster?.Entity ?? sourceEffect?.ParentBundle?.caster?.Entity;
            bool isPoisonOrDisease = (effectFlags & (DFCareer.EffectFlags.Poison | DFCareer.EffectFlags.Disease)) != 0 ||
                                     elementType == DFCareer.Elements.DiseaseOrPoison;

            int casterWill = caster?.Stats != null ? caster.Stats.LiveWillpower : STAT_BASELINE;
            int targetDefStat = target?.Stats != null
                ? (isPoisonOrDisease ? target.Stats.LiveEndurance : target.Stats.LiveWillpower)
                : STAT_BASELINE;

            int casterLuck = caster?.Stats != null ? caster.Stats.LiveLuck : STAT_BASELINE;
            int targetLuck = target?.Stats != null ? target.Stats.LiveLuck : STAT_BASELINE;
            int luckDiff = Mathf.FloorToInt((casterLuck - STAT_BASELINE) / (float)LUCK_DIVISOR) -
                           Mathf.FloorToInt((targetLuck - STAT_BASELINE) / (float)LUCK_DIVISOR);

            int statFactor = FULL_PERCENT + (casterWill - STAT_BASELINE) - (targetDefStat - STAT_BASELINE) + luckDiff;
            float multiplier = MightyMagickCompat.SavingThrowMultiplier;

            int baseResistance = ComputeMightyMagickBaseResistance(target, elementType, effectFlags);
            int enemyTraitResistance = ComputeBoWEnemyTraitResistance(target, caster);
            int preMatResistance = baseResistance + enemyTraitResistance;

            upstreamRecordedPct = Mathf.Max(0, Mathf.RoundToInt(((FULL_PERCENT - preMatResistance) * statFactor * multiplier) / PERCENT_SCALE_F));
            int totalResistance = preMatResistance + matSaveBonus;
            int postMatPct = Mathf.Max(0, Mathf.RoundToInt(((FULL_PERCENT - totalResistance) * statFactor * multiplier) / PERCENT_SCALE_F));

            CombatMagicTelemetryTracker.RecordHybridBoWBreakdown(
                target,
                isPoisonOrDisease,
                targetDefStat,
                luckDiff,
                enemyTraitResistance,
                baseResistance);

            return postMatPct;
        }

        /// <summary>
        /// Reconstructs the deterministic <see cref="BoWSaveBreakdown"/> for <c>BoW</c>'s
        /// <c>svSavingThrow</c> evaluation (used by Standalone <c>BoW</c> and <c>Hybrid</c>
        /// non-magnitude spells).
        /// </summary>
        internal static BoWSaveBreakdown BuildStandaloneBoWBreakdown(
            DFCareer.Elements elementType,
            DFCareer.EffectFlags effectFlags,
            DaggerfallEntity target,
            DaggerfallEntity caster,
            int baseResistanceMod,
            int matSaveBonus,
            int returnedPercent)
        {
            bool isPoisonOrDisease = effectFlags == DFCareer.EffectFlags.Poison ||
                                     effectFlags == DFCareer.EffectFlags.Disease;
            int targetStat = target?.Stats != null
                ? (isPoisonOrDisease ? target.Stats.LiveEndurance : target.Stats.LiveWillpower)
                : STAT_BASELINE;
            int casterWill = caster?.Stats != null ? caster.Stats.LiveWillpower : STAT_BASELINE;

            var bd = new BoWSaveBreakdown
            {
                HasBoWBreakdown = true,
                UsesTargetEndurance = isPoisonOrDisease,
                TargetStatValue = targetStat,
                CasterWillpower = casterWill,
                BaseThreshold = STAT_BASELINE,
                BaseResistanceMod = baseResistanceMod,
                MaterialSaveBonus = matSaveBonus
            };

            if (target == null)
                return bd;

            int num = STAT_BASELINE;
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            bool isPlayer = target == player && player != null;

            DFCareer.ToleranceFlags toleranceFlags = DFCareer.ToleranceFlags.Normal;
            int bioMod = 0;
            if ((effectFlags & DFCareer.EffectFlags.Paralysis) != 0)
            {
                toleranceFlags |= FormulaHelper.GetToleranceFlag(target.Career.Paralysis);
                if (isPlayer && player.Race == Races.HighElf)
                    num = FULL_PERCENT;
            }
            if ((effectFlags & DFCareer.EffectFlags.Magic) != 0)
            {
                toleranceFlags |= FormulaHelper.GetToleranceFlag(target.Career.Magic);
                if (isPlayer) bioMod += player.BiographyResistMagicMod;
            }
            if ((effectFlags & DFCareer.EffectFlags.Poison) != 0)
            {
                toleranceFlags |= FormulaHelper.GetToleranceFlag(target.Career.Poison);
                if (isPlayer) bioMod += player.BiographyResistPoisonMod;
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
                if (isPlayer) bioMod += player.BiographyResistDiseaseMod;
            }

            int beforeTol = num;
            if ((toleranceFlags & DFCareer.ToleranceFlags.Immune) != 0) num += 50;
            if ((toleranceFlags & DFCareer.ToleranceFlags.CriticalWeakness) != 0) num -= 50;
            if ((toleranceFlags & DFCareer.ToleranceFlags.LowTolerance) != 0) num -= 25;
            if ((toleranceFlags & DFCareer.ToleranceFlags.Resistant) != 0) num += 25;
            bd.CareerToleranceMod = num - beforeTol;
            bd.BiographyMod = bioMod;

            int racialMod = 0;
            if (isPlayer)
            {
                if (elementType == DFCareer.Elements.Frost && player.Race == Races.Nord)
                    racialMod = 30;
                else if (elementType == DFCareer.Elements.Magic && player.Race == Races.Breton)
                    racialMod = 30;
            }
            bd.RacialMod = racialMod;
            num += bioMod + baseResistanceMod + matSaveBonus + racialMod;

            if (num >= FULL_PERCENT)
            {
                bd.ImmunityReason = (isPlayer && player.Race == Races.HighElf && (effectFlags & DFCareer.EffectFlags.Paralysis) != 0)
                    ? SpellImmunityReason.RacialImmunity
                    : SpellImmunityReason.ThresholdCap;
                bd.UnclampedThreshold = num;
                bd.ClampedThreshold = FULL_PERCENT;
                return bd;
            }

            int selfMod = isPoisonOrDisease
                ? Mathf.FloorToInt(targetStat / 5f - 10f)
                : target.MagicResist;
            int targetLuck = target.Stats != null ? target.Stats.LiveLuck : STAT_BASELINE;
            int casterLuck = caster?.Stats != null ? caster.Stats.LiveLuck : STAT_BASELINE;
            int luckDiff = Mathf.FloorToInt((targetLuck - STAT_BASELINE) / (float)LUCK_DIVISOR);
            int opposedMod = 0;
            int enemyTraitMod = 0;

            if (caster != null)
            {
                opposedMod = Mathf.FloorToInt((targetStat - casterWill) / 2f);
                luckDiff -= Mathf.FloorToInt((casterLuck - STAT_BASELINE) / (float)LUCK_DIVISOR);
                enemyTraitMod = ComputeBoWEnemyTraitResistance(target, caster);
            }

            bd.TargetStatSelfMod = selfMod;
            bd.OpposedStatMod = opposedMod;
            bd.TargetLuck = targetLuck;
            bd.CasterLuck = casterLuck;
            bd.LuckDifferential = luckDiff;
            bd.EnemyTraitMod = enemyTraitMod;

            int rawThreshold = num + selfMod + luckDiff + opposedMod + enemyTraitMod;
            bd.UnclampedThreshold = rawThreshold;
            bd.ClampedThreshold = Mathf.Clamp(rawThreshold, 5, 95);

            if (returnedPercent == 0 && bd.ClampedThreshold <= 50 &&
                elementType >= DFCareer.Elements.Fire && elementType <= DFCareer.Elements.Magic &&
                target.HasResistanceFlag(elementType))
            {
                bd.ImmunityReason = SpellImmunityReason.NativeResistFlag;
                bd.NativeResistChance = target.GetResistanceChance(elementType);
            }

            return bd;
        }

        /// <summary>
        /// Computes <c>BoW</c>'s additive target resistance adjustment from the caster's career
        /// <c>Bonus to Hit</c> (<c>-25%</c>) or <c>Phobia</c> (<c>+(20 + Level + 4)%</c>) against
        /// <see cref="EnemyEntity"/> targets.
        /// </summary>
        internal static int ComputeBoWEnemyTraitResistance(DaggerfallEntity target, DaggerfallEntity caster)
        {
            if (!(target is EnemyEntity enemyTarget) || caster?.Career == null)
                return 0;

            DFCareer.AttackModifier modifier = ResolveEnemyGroupAttackModifier(enemyTarget, caster.Career);
            int resistanceDelta = 0;
            if ((modifier & DFCareer.AttackModifier.Bonus) != 0)
                resistanceDelta += BOW_ENEMY_BONUS_RESIST_DELTA;
            if ((modifier & DFCareer.AttackModifier.Phobia) != 0)
                resistanceDelta += BOW_ENEMY_PHOBIA_BASE_RESIST + enemyTarget.Level + BOW_ENEMY_PHOBIA_LEVEL_OFFSET;

            return resistanceDelta;
        }

        private static DFCareer.AttackModifier ResolveEnemyGroupAttackModifier(EnemyEntity enemy, DFCareer casterCareer)
        {
            if (enemy.MobileEnemy.Affinity == MobileAffinity.Human)
                return casterCareer.HumanoidAttackModifier;

            switch (enemy.GetEnemyGroup())
            {
                case DFCareer.EnemyGroups.Undead:
                    return casterCareer.UndeadAttackModifier;
                case DFCareer.EnemyGroups.Daedra:
                    return casterCareer.DaedraAttackModifier;
                case DFCareer.EnemyGroups.Animals:
                    return casterCareer.AnimalsAttackModifier;
                default:
                    return DFCareer.AttackModifier.Normal;
            }
        }

        private static int ComputeMightyMagickBaseResistance(
            DaggerfallEntity target,
            DFCareer.Elements elementType,
            DFCareer.EffectFlags effectFlags)
        {
            if (target == null)
                return 0;

            if (elementType >= DFCareer.Elements.Fire && elementType <= DFCareer.Elements.Magic &&
                target.HasResistanceFlag(elementType))
            {
                return target.GetResistanceChance(elementType);
            }

            int resistance = 0;
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            bool isPlayer = target == player && player != null;

            DFCareer.ToleranceFlags toleranceFlags = DFCareer.ToleranceFlags.Normal;
            if ((effectFlags & DFCareer.EffectFlags.Paralysis) != 0)
                toleranceFlags |= FormulaHelper.GetToleranceFlag(target.Career.Paralysis);
            if ((effectFlags & DFCareer.EffectFlags.Magic) != 0)
            {
                toleranceFlags |= FormulaHelper.GetToleranceFlag(target.Career.Magic);
                if (isPlayer) resistance += player.BiographyResistMagicMod;
            }
            if ((effectFlags & DFCareer.EffectFlags.Poison) != 0)
            {
                toleranceFlags |= FormulaHelper.GetToleranceFlag(target.Career.Poison);
                if (isPlayer) resistance += player.BiographyResistPoisonMod;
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
                if (isPlayer) resistance += player.BiographyResistDiseaseMod;
            }

            if ((toleranceFlags & DFCareer.ToleranceFlags.Immune) != 0) resistance += MM_TOLERANCE_IMMUNE;
            if ((toleranceFlags & DFCareer.ToleranceFlags.CriticalWeakness) != 0) resistance += MM_TOLERANCE_CRITICAL_WEAKNESS;
            if ((toleranceFlags & DFCareer.ToleranceFlags.LowTolerance) != 0) resistance += MM_TOLERANCE_LOW;
            if ((toleranceFlags & DFCareer.ToleranceFlags.Resistant) != 0) resistance += MM_TOLERANCE_RESISTANT;

            if (isPlayer)
            {
                if (elementType == DFCareer.Elements.Frost && player.Race == Races.Nord)
                    resistance += MM_RACIAL_RESIST_BONUS;
                else if (elementType == DFCareer.Elements.Magic && player.Race == Races.Breton)
                    resistance += MM_RACIAL_RESIST_BONUS;
            }

            resistance += FormulaHelper.GetResistanceModifier(effectFlags, target) * 2;
            return resistance;
        }
    }
}
