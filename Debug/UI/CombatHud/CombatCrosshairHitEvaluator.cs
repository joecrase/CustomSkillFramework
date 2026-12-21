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
            int agiDiff = (player.Stats.LiveAgility - target.Stats.LiveAgility) / 10;
            int luckDiff = (player.Stats.LiveLuck - target.Stats.LiveLuck) / 10;
            int dodgePenalty = -(target.Skills.GetLiveSkillValue(DFCareer.Skills.Dodging) / 4);
            int monsterAdj = (target.EntityType == EntityTypes.EnemyMonster ? 40 : 0) - 50;
            int adrenaline = FormulaHelper.CalculateAdrenalineRushToHit(player, target);
            SvaCombatHudTelemetry.ApplyCrosshairTargetModifiers(
                player, target, ref agiDiff, ref luckDiff, ref dodgePenalty, ref monsterAdj, ref adrenaline);
            PcaoCombatHudTelemetry.ApplyCrosshairTargetModifiers(player, target, ref dodgePenalty, ref monsterAdj);

            int weaponVsTarget = (weapon != null && weaponMat != null)
                ? CustomMaterialTargetResolver.ResolveTargetDictionaryValue(weaponMat.ToHitVsTarget, target)
                : 0;

            int targetOnlyPreAdj = agiDiff + luckDiff + dodgePenalty + monsterAdj + weaponVsTarget + adrenaline;

            string targetOverhaulBadge = SvaCompatBridge.IsActive
                ? CombatFormulaPanelRenderer.FormatModBadge(ModCompatKeys.MOD_SVA)
                : (PcaoCompatBridge.IsArmorHitFormulaActive ? CombatFormulaPanelRenderer.FormatModBadge(ModCompatKeys.MOD_PCAO) : string.Empty);
            string statOverhaulBadge = (SvaCompatBridge.IsActive && SvaReflectionCache.StatsToHitDelegate != null)
                ? CombatFormulaPanelRenderer.FormatModBadge(ModCompatKeys.MOD_SVA)
                : string.Empty;

            var parts = new List<string>(7)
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
        /// Appends non-zero conditional target matchup terms (adrenaline rush and custom material
        /// vs-target accuracy) to <paramref name="parts"/>.
        /// </summary>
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
