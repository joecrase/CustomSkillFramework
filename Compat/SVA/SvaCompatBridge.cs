using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Single entry-point compatibility bridge for <c>SphincterVision Attacks!</c> (<c>SVA v2.9</c>),
    /// fast-pathing pure vanilla combat directly to SVA while routing custom-material or
    /// neutralized-placeholder-skill combat through <see cref="SvaAttackPipeline"/>.
    /// </summary>
    internal static class SvaCompatBridge
    {
        /// <summary>Gets whether SVA is active (installed or simulated in <c>Suite 15</c>).</summary>
        internal static bool IsActive => SvaReflectionCache.IsActive;

        /// <summary>Gets whether <c>SphincterVision Attacks! Short Bow</c> is active or simulated in <c>Suite 15</c>.</summary>
        internal static bool IsShortBowModuleActive => SvaReflectionCache.IsShortBowModuleActive;

        /// <summary>Gets whether <c>SphincterVision Improved Shields</c> is active or simulated in <c>Suite 15</c>.</summary>
        internal static bool IsImprovedShieldsActive => SvaReflectionCache.IsImprovedShieldsActive;

        /// <summary>Refreshes SVA reflection handles and ensures CSF's formula overrides wrap SVA.</summary>
        internal static void ReverifyWrappers()
        {
            SvaReflectionCache.Refresh();
            if (SvaReflectionCache.IsActive && !CustomMaterialFormulaHooks.AreOverridesInstalled)
            {
                CustomSkillFrameworkMod.LogTrace("SvaCompatBridge.ReverifyWrappers: installing CSF FormulaHelper wrappers above active SVA.");
                CustomMaterialFormulaHooks.EnsureOverridesInstalledForHud();
            }
        }

        /// <summary>
        /// Returns whether <paramref name="attacker"/>, <paramref name="target"/>, or <paramref name="weapon"/>
        /// involves any CSF custom material or neutralized placeholder career skill.
        /// </summary>
        internal static bool HasCustomInvolvement(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            DaggerfallUnityItem weapon)
        {
            if (NoticeBoardsCompat.IsEliteBoss(attacker))
                return true;

            if (weapon != null && CustomMaterialRegistry.GetMaterialForItem(weapon) != null)
                return true;

            if (MaterialAttackPipeline.EntityHasEquippedCustomMaterialArmor(target))
                return true;

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player != null && (attacker == player || target == player))
            {
                if (CombatToHitHudOverlay.IsOutgoingVisible || CombatIncomingHudOverlay.IsVisible)
                    return true;

                List<DFCareer.Skills> placeholders = CharacterCreationStaging.ExportPlaceholderCareerSkills();
                if (placeholders != null && placeholders.Count > 0)
                    return true;
            }

            return false;
        }

        /// <summary>Evaluates <c>CalculateAttackDamage</c> via <see cref="SvaAttackPipeline"/>.</summary>
        internal static int CalculateAttackDamage(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            bool isEnemyFacingAwayFromPlayer,
            int weaponAnimTime,
            DaggerfallUnityItem weapon)
        {
            return SvaAttackPipeline.CalculateAttackDamage(
                attacker, target, isEnemyFacingAwayFromPlayer, weaponAnimTime, weapon);
        }
    }
}
