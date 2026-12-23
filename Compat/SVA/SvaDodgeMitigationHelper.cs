using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop;

namespace CustomSkillFramework
{
    /// <summary>
    /// Computes <c>SphincterVision Attacks!</c> (<c>SVA v2.9</c>) dodge hit-chance mitigation
    /// (<c>svCalculateSkillsToHit</c>), accounting for un-neutralized placeholder <c>Dodging</c>
    /// baselines, career multipliers, <see cref="DFCareer.ForbiddenArmors"/> penalties, and
    /// equipped armor weight tier (<c>1</c>=Leather, <c>2</c>=Chain, <c>3</c>=Plate).
    /// </summary>
    /// <seealso cref="SvaDefenseAndSkillHelper"/>
    /// <seealso cref="SvaSkillBaselineHelper"/>
    internal static class SvaDodgeMitigationHelper
    {
        internal const int SVA_ARMOR_TYPE_LEATHER = 1;
        internal const int SVA_ARMOR_TYPE_CHAIN = 2;
        internal const int SVA_ARMOR_TYPE_PLATE = 3;

        private const float SVA_ENEMY_DODGE_NUMERATOR = 75f;
        private const float SVA_ENEMY_DODGE_BASE = 25f;
        private const float SVA_ENEMY_DODGE_MAX = 100f;
        private const float SVA_BASE_DODGE_DIVISOR = 4f;
        private const float SVA_FORBIDDEN_LEATHER_STEP = 0.25f;
        private const float SVA_FORBIDDEN_CHAIN_STEP = 0.75f;
        private const float SVA_FORBIDDEN_PLATE_STEP = 2f;
        private const float SVA_PLATE_DODGE_MULT = 0.5f;
        private const float SVA_CHAIN_DODGE_MULT = 0.8125f;
        private const float SVA_LEATHER_DODGE_MULT = 0.9375f;

        /// <summary>
        /// Computes SVA's <c>svCalculateSkillsToHit</c> negative to-hit penalty applied to the attacker's roll.
        /// </summary>
        /// <param name="target">Defending entity.</param>
        /// <param name="player">Active player entity.</param>
        /// <param name="armorTypeMod">SVA armor weight tier (<c>1</c>=Leather, <c>2</c>=Chain, <c>3</c>=Plate).</param>
        /// <returns>Negative to-hit delta applied to the attacker's roll, or <c>0</c> if paralyzed/null.</returns>
        internal static int EvaluateSkillsToHit(DaggerfallEntity target, PlayerEntity player, int armorTypeMod)
        {
            if (target == null || target.IsParalyzed)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("SvaDodgeMitigationHelper.EvaluateSkillsToHit: early exit (null or paralyzed target).");
                return 0;
            }

            int enemySkill = Mathf.Max(1, SvaReflectionCache.EnemySkill);
            float scale = SVA_ENEMY_DODGE_NUMERATOR / enemySkill;
            int dodgeBase = target == player
                ? SvaSkillBaselineHelper.GetTrueSkillValue(player, DFCareer.Skills.Dodging)
                : (int)Mathf.Clamp(scale * target.Level + SVA_ENEMY_DODGE_BASE, SVA_ENEMY_DODGE_BASE, SVA_ENEMY_DODGE_MAX);

            if (target == player || (target as EnemyEntity)?.EntityType == EntityTypes.EnemyClass)
                dodgeBase = (int)(dodgeBase * SvaSkillBaselineHelper.GetTrueCareerSkillMultiplier(target, DFCareer.Skills.Dodging));

            // Forbidden armor flags shrink the divisor, increasing dodge effectiveness for restricted classes
            float divisor = SVA_BASE_DODGE_DIVISOR;
            if (target.Career.ForbiddenArmors.HasFlag(DFCareer.ArmorFlags.Leather))
                divisor -= SVA_FORBIDDEN_LEATHER_STEP;
            if (target.Career.ForbiddenArmors.HasFlag(DFCareer.ArmorFlags.Chain))
                divisor -= SVA_FORBIDDEN_CHAIN_STEP;
            if (target.Career.ForbiddenArmors.HasFlag(DFCareer.ArmorFlags.Plate))
                divisor -= SVA_FORBIDDEN_PLATE_STEP;

            int toHitDelta = (int)(-dodgeBase / divisor);

            // Heavier armor reduces effective dodge penalty (Leather 93.75%, Chain 81.25%, Plate 50%)
            if (armorTypeMod >= SVA_ARMOR_TYPE_PLATE)
                toHitDelta = (int)(toHitDelta * SVA_PLATE_DODGE_MULT);
            else if (armorTypeMod == SVA_ARMOR_TYPE_CHAIN)
                toHitDelta = (int)(toHitDelta * SVA_CHAIN_DODGE_MULT);
            else if (armorTypeMod == SVA_ARMOR_TYPE_LEATHER)
                toHitDelta = (int)(toHitDelta * SVA_LEATHER_DODGE_MULT);

            return toHitDelta;
        }
    }
}
