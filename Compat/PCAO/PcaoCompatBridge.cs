using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Single entry-point compatibility bridge for <c>PhysicalCombatAndArmorOverhaul</c> (<c>PCAO v1.44</c>),
    /// fast-pathing pure vanilla combat directly to PCAO while routing custom-material, HUD-active,
    /// or neutralized-placeholder-skill combat through <see cref="PcaoAttackPipeline"/>.
    /// </summary>
    internal static class PcaoCompatBridge
    {
        /// <summary>Gets whether PCAO is active (installed or simulated in <c>Suite 16</c>).</summary>
        internal static bool IsActive => PcaoReflectionCache.IsActive;

        /// <summary>Gets whether PCAO's <c>armorHitFormulaRedone</c> module is active.</summary>
        internal static bool IsArmorHitFormulaActive => PcaoReflectionCache.IsActive && PcaoReflectionCache.ArmorHitFormulaRedone;

        /// <summary>Gets whether PCAO's <c>equipmentDamageEnhanced</c> module is active.</summary>
        internal static bool IsEquipmentDamageEnhancedActive => PcaoReflectionCache.IsActive && PcaoReflectionCache.EquipmentDamageEnhanced;

        /// <summary>Refreshes PCAO reflection handles and ensures CSF's formula overrides wrap PCAO.</summary>
        internal static void ReverifyWrappers()
        {
            PcaoReflectionCache.Refresh();
            if (PcaoReflectionCache.IsActive && !CustomMaterialFormulaHooks.AreOverridesInstalled)
            {
                CustomSkillFrameworkMod.LogTrace("PcaoCompatBridge.ReverifyWrappers: installing CSF FormulaHelper wrappers above active PCAO.");
                CustomMaterialFormulaHooks.EnsureOverridesInstalledForHud();
            }
        }

        /// <summary>
        /// Returns whether <paramref name="attacker"/>, <paramref name="target"/>, or <paramref name="weapon"/>
        /// involves any CSF custom material, active HUD telemetry, or neutralized placeholder career skill.
        /// </summary>
        internal static bool HasCustomInvolvement(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            DaggerfallUnityItem weapon)
        {
            // Route Notice Boards elite bosses into PcaoAttackPipeline so pre-armor damage
            // scaling runs before PCAO's armor mitigation.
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

        /// <summary>Evaluates <c>CalculateAttackDamage</c> via <see cref="PcaoAttackPipeline"/>.</summary>
        internal static int CalculateAttackDamage(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            bool isEnemyFacingAwayFromPlayer,
            int weaponAnimTime,
            DaggerfallUnityItem weapon)
        {
            return PcaoAttackPipeline.CalculateAttackDamage(
                attacker, target, isEnemyFacingAwayFromPlayer, weaponAnimTime, weapon);
        }
    }
}

