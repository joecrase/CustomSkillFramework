using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Groups the player's Line 1 base accuracy terms so crosshair target matchup calculations
    /// avoid passing excessive scalar parameters.
    /// </summary>
    /// <seealso cref="CombatCrosshairHitEvaluator"/>
    internal struct CrosshairBaseModifiers
    {
        public int LiveSkill;
        public int MaterialToHit;
        public int ProficiencyToHit;
        public int RacialToHit;
        public int EnchantToHit;

        /// <summary>
        /// Gets the sum of all five player base hit-chance terms.
        /// </summary>
        public int Total => LiveSkill + MaterialToHit + ProficiencyToHit + RacialToHit + EnchantToHit;
    }

    /// <summary>
    /// Evaluates live target matchup accuracy modifiers (agility/luck differentials, target dodging,
    /// monster/base adjustment, adrenaline rush, custom material vs-target accuracy, and external
    /// <see cref="FormulaHelper.AdjustWeaponHitChanceMod"/> hooks) for the crosshair target line.
    /// </summary>
    /// <seealso cref="CombatCrosshairScanner"/>
    /// <seealso cref="CombatOutgoingHudRenderer"/>
    internal static class CombatCrosshairHitEvaluator
    {
        private const int STAT_DIFF_DIVISOR = 10;
        private const int DODGING_SKILL_DIVISOR = 4;
        private const int MONSTER_HIT_BONUS = 40;
        private const int BASE_DEFENDER_HIT_OFFSET = 50;
        private const int BREAKDOWN_INITIAL_CAPACITY = 7;

        /// <summary>
        /// Computes the net target-dependent hit-chance modifier against <paramref name="target"/> and
        /// formats the comma-separated breakdown string displayed on HUD Line 2.
        /// </summary>
        /// <param name="player">The active <see cref="PlayerEntity"/>.</param>
        /// <param name="target">The locked crosshair <see cref="EnemyEntity"/>.</param>
        /// <param name="weapon">The player's equipped weapon, or <see langword="null"/> if unarmed.</param>
        /// <param name="weaponMat">The weapon's <see cref="CustomMaterialDefinition"/>, if any.</param>
        /// <param name="baseMods">The player's Line 1 base accuracy modifiers.</param>
        /// <param name="breakdown">Receives the formatted comma-separated breakdown string.</param>
        /// <returns>The net target matchup modifier percentage.</returns>
        /// <seealso cref="AppendOptionalCrosshairTerms"/>
        internal static int ComputeLiveCrosshairHitChance(
            PlayerEntity player,
            EnemyEntity target,
            DaggerfallUnityItem weapon,
            CustomMaterialDefinition weaponMat,
            CrosshairBaseModifiers baseMods,
            out string breakdown)
        {
            if (player == null || target == null)
            {
                breakdown = string.Empty;
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("CombatCrosshairHitEvaluator.ComputeLiveCrosshairHitChance: early exit (player or target is null).");
                return 0;
            }

            int agiDiff = (player.Stats.LiveAgility - target.Stats.LiveAgility) / STAT_DIFF_DIVISOR;
            int luckDiff = (player.Stats.LiveLuck - target.Stats.LiveLuck) / STAT_DIFF_DIVISOR;
            int dodgePenalty = -(target.Skills.GetLiveSkillValue(DFCareer.Skills.Dodging) / DODGING_SKILL_DIVISOR);
            int monsterAdj = (target.EntityType == EntityTypes.EnemyMonster ? MONSTER_HIT_BONUS : 0) - BASE_DEFENDER_HIT_OFFSET;
            int adrenaline = FormulaHelper.CalculateAdrenalineRushToHit(player, target);
            SvaCombatHudTelemetry.ApplyCrosshairTargetModifiers(
                player, target, ref agiDiff, ref luckDiff, ref dodgePenalty, ref monsterAdj, ref adrenaline);
            PcaoCombatHudTelemetry.ApplyCrosshairTargetModifiers(player, target, ref dodgePenalty, ref monsterAdj);

            int weaponVsTarget = (weapon != null && weaponMat != null)
                ? CustomMaterialTargetResolver.ResolveTargetDictionaryValue(weaponMat.ToHitVsTarget, target)
                : 0;

            int targetOnlyPreAdj = agiDiff + luckDiff + dodgePenalty + monsterAdj + weaponVsTarget + adrenaline;

            string targetOverhaulBadge = ResolveTargetOverhaulBadge();
            string statOverhaulBadge = (SvaCompatBridge.IsActive && SvaReflectionCache.StatsToHitDelegate != null)
                ? CombatFormulaPanelRenderer.FormatModBadge(ModCompatKeys.MOD_SVA)
                : string.Empty;

            var parts = new List<string>(BREAKDOWN_INITIAL_CAPACITY)
            {
                $"AgiDiff {agiDiff:+#;-#;0}%{statOverhaulBadge}",
                $"LuckDiff {luckDiff:+#;-#;0}%{statOverhaulBadge}",
                $"Dodge {dodgePenalty:+#;-#;0}%{targetOverhaulBadge}",
                $"Base/Monster {monsterAdj:+#;-#;0}%{targetOverhaulBadge}"
            };
            AppendOptionalCrosshairTerms(parts, adrenaline, weaponVsTarget, weaponMat);

            breakdown = string.Join(", ", parts);
            return targetOnlyPreAdj;
        }

        /// <summary>
        /// Returns the active overhaul badge (<c>[SVA]</c>, <c>[PCAO]</c>, or empty) for target dodge/monster terms.
        /// </summary>
        private static string ResolveTargetOverhaulBadge()
        {
            if (SvaCompatBridge.IsActive)
                return CombatFormulaPanelRenderer.FormatModBadge(ModCompatKeys.MOD_SVA);
            if (PcaoCompatBridge.IsArmorHitFormulaActive)
                return CombatFormulaPanelRenderer.FormatModBadge(ModCompatKeys.MOD_PCAO);
            return string.Empty;
        }

        /// <summary>
        /// Appends non-zero conditional target matchup terms (adrenaline rush and custom material
        /// vs-target accuracy) to <paramref name="parts"/>.
        /// </summary>
        /// <param name="parts">Mutable list of formatted HUD breakdown segments.</param>
        /// <param name="adrenaline">Adrenaline rush hit bonus.</param>
        /// <param name="weaponVsTarget">Custom material vs-target accuracy bonus.</param>
        /// <param name="weaponMat">Resolved custom material definition, if any.</param>
        private static void AppendOptionalCrosshairTerms(
            List<string> parts,
            int adrenaline,
            int weaponVsTarget,
            CustomMaterialDefinition weaponMat)
        {
            if (adrenaline != 0)
                parts.Add($"Adren {adrenaline:+#;-#;0}%");

            if (weaponVsTarget != 0)
            {
                string src = !string.IsNullOrEmpty(weaponMat?.DisplayName) ? $" [{weaponMat.DisplayName}]" : string.Empty;
                parts.Add($"MatVs {weaponVsTarget:+#;-#;0}%{src}");
            }
        }
    }
}
