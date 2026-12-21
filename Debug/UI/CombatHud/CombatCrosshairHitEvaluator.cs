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
            int dodgePenalty = SvaCompatBridge.IsActive
                ? SvaDefenseAndSkillHelper.EvaluateSkillsToHit(target, player, 0)
                : -(target.Skills.GetLiveSkillValue(DFCareer.Skills.Dodging) / 4);
            int monsterAdj = (target.EntityType == EntityTypes.EnemyMonster ? 40 : 0) - 50;
            if (SvaCompatBridge.IsActive)
                monsterAdj += SvaDefenseAndSkillHelper.ComputeCombatProwessSum(player) / 15;

            int weaponVsTarget = (weapon != null && weaponMat != null)
                ? CustomMaterialTargetResolver.ResolveTargetDictionaryValue(weaponMat.ToHitVsTarget, target)
                : 0;

            int adrenaline = FormulaHelper.CalculateAdrenalineRushToHit(player, target);

            int playerBaseSum = baseMods.Total;
            int targetOnlyPreAdj = agiDiff + luckDiff + dodgePenalty + monsterAdj + weaponVsTarget + adrenaline;

            // Probe FormulaHelper.AdjustWeaponHitChanceMod so third-party weapon hit hooks appear live
            int postAdjFull = weapon != null
                ? FormulaHelper.AdjustWeaponHitChanceMod(player, target, playerBaseSum + targetOnlyPreAdj, 0, weapon)
                : (playerBaseSum + targetOnlyPreAdj);
            int wepAdjDelta = postAdjFull - (playerBaseSum + targetOnlyPreAdj);
            string wepAdjProvider = wepAdjDelta != 0
                ? CombatFormulaPanelRenderer.GetFormulaOverrideProviderTitle(FormulaHookNames.ADJUST_WEAPON_HIT_CHANCE_MOD)
                : null;

            var parts = new List<string>(9)
            {
                $"AgiDiff {agiDiff:+#;-#;0}%",
                $"LuckDiff {luckDiff:+#;-#;0}%",
                $"Dodge {dodgePenalty:+#;-#;0}%",
                $"Base/Monster {monsterAdj:+#;-#;0}%"
            };
            AppendOptionalCrosshairTerms(parts, adrenaline, weaponVsTarget, weaponMat, wepAdjDelta, wepAdjProvider);

            breakdown = string.Join(", ", parts);
            return targetOnlyPreAdj + wepAdjDelta;
        }

        /// <summary>
        /// Appends non-zero conditional terms (adrenaline rush, custom material vs-target accuracy,
        /// and third-party weapon hit hook adjustments) to <paramref name="parts"/>.
        /// </summary>
        private static void AppendOptionalCrosshairTerms(
            List<string> parts,
            int adrenaline,
            int weaponVsTarget,
            CustomMaterialDefinition weaponMat,
            int wepAdjDelta,
            string wepAdjProvider)
        {
            if (adrenaline != 0)
                parts.Add($"Adren {adrenaline:+#;-#;0}%");

            if (weaponVsTarget != 0)
            {
                string src = !string.IsNullOrEmpty(weaponMat?.DisplayName) ? $" [{weaponMat.DisplayName}]" : string.Empty;
                parts.Add($"MatVs {weaponVsTarget:+#;-#;0}%{src}");
            }

            if (wepAdjDelta != 0)
            {
                string src = !string.IsNullOrEmpty(wepAdjProvider) ? $" [{wepAdjProvider}]" : string.Empty;
                parts.Add($"WepAdj {wepAdjDelta:+#;-#;0}%{src}");
            }
        }
    }
}
