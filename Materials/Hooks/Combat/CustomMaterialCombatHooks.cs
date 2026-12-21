using System;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Entry-point DFU formula hooks for <c>CalculateAttackDamage</c>, <c>CalculateSuccessfulHit</c>,
    /// and <c>AdjustWeaponAttackDamage</c>, preserving delegate chaining for vanilla items while
    /// routing custom-material combat through <see cref="MaterialWeaponCombatResolver"/>,
    /// <see cref="MaterialHandToHandCombatResolver"/>, and <see cref="MaterialHitChanceEvaluator"/>.
    /// </summary>
    /// <seealso cref="MaterialWeaponCombatResolver"/>
    /// <seealso cref="MaterialHandToHandCombatResolver"/>
    /// <seealso cref="MaterialHitChanceEvaluator"/>
    /// <seealso cref="CombatHudTelemetryRecorder"/>
    internal static class CustomMaterialCombatHooks
    {
        private static bool inCalculateAttackDamage = false;
        private static bool inCalculateSuccessfulHit = false;

        /// <summary>Gets or sets the previously registered <c>CalculateAttackDamage</c> formula delegate.</summary>
        internal static Func<DaggerfallEntity, DaggerfallEntity, bool, int, DaggerfallUnityItem, int> prevCalculateAttackDamage { get; set; }

        /// <summary>Gets or sets the previously registered <c>CalculateSuccessfulHit</c> formula delegate.</summary>
        internal static Func<DaggerfallEntity, DaggerfallEntity, int, int, bool> prevCalculateSuccessfulHit { get; set; }

        /// <summary>Gets or sets the previously registered <c>AdjustWeaponAttackDamage</c> formula delegate.</summary>
        internal static Func<DaggerfallEntity, DaggerfallEntity, int, int, DaggerfallUnityItem, int> prevAdjustWeaponAttackDamage { get; set; }

        /// <summary>Gets or sets the display title of the chained <c>CalculateAttackDamage</c> provider mod.</summary>
        internal static string chainedAttackDamageProviderTitle { get; set; } = null;

        /// <summary>Gets or sets the display title of the chained <c>CalculateSuccessfulHit</c> provider mod.</summary>
        internal static string chainedSuccessfulHitProviderTitle { get; set; } = null;

        /// <summary>Gets or sets the display title of the chained <c>AdjustWeaponAttackDamage</c> provider mod.</summary>
        internal static string chainedAdjustWeaponAttackDamageProviderTitle { get; set; } = null;

        /// <summary>Gets the net damage delta applied by <see cref="prevAdjustWeaponAttackDamage"/> on the current swing.</summary>
        internal static int LastExternalWeaponDamageDelta { get; private set; } = 0;

        /// <summary>Gets the most recent custom material ID used by the player to strike an enemy.</summary>
        public static string LastHitCustomMaterialId => CustomMaterialHitEffects.LastHitCustomMaterialId;

        /// <summary>
        /// Consumes and returns the custom material ID that last struck <paramref name="enemyInstanceId"/>.
        /// </summary>
        public static string ConsumeKillingMaterialIdForEnemy(int enemyInstanceId)
            => CustomMaterialHitEffects.ConsumeKillingMaterialIdForEnemy(enemyInstanceId);

        /// <summary>
        /// Wraps any chained <c>AdjustWeaponAttackDamage</c> delegate to measure its external damage delta.
        /// </summary>
        internal static int OnAdjustWeaponAttackDamageSpy(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            int damage,
            int weaponAnimTime,
            DaggerfallUnityItem weapon)
        {
            if (prevAdjustWeaponAttackDamage == null)
            {
                LastExternalWeaponDamageDelta = 0;
                return damage;
            }

            int adjusted = prevAdjustWeaponAttackDamage(attacker, target, damage, weaponAnimTime, weapon);
            LastExternalWeaponDamageDelta = adjusted - damage;
            return adjusted;
        }

        /// <summary>
        /// Formula override entry point for <c>CalculateAttackDamage</c>.
        /// </summary>
        internal static int OnCalculateAttackDamage(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            bool isEnemyFacingAwayFromPlayer,
            int weaponAnimTime,
            DaggerfallUnityItem weapon)
        {
            if (attacker == null || target == null)
                return 0;

            if (inCalculateAttackDamage)
                return MaterialAttackPipeline.EvaluateCombatAttackDamage(attacker, target, isEnemyFacingAwayFromPlayer, weaponAnimTime, weapon);

            inCalculateAttackDamage = true;
            LastExternalWeaponDamageDelta = 0;
            CustomMaterialHitEffects.ResetLastRollState();
            try
            {
                if (SvaCompatBridge.IsActive && SvaCompatBridge.HasCustomInvolvement(attacker, target, weapon))
                    return SvaCompatBridge.CalculateAttackDamage(attacker, target, isEnemyFacingAwayFromPlayer, weaponAnimTime, weapon);

                if (PcaoCompatBridge.IsArmorHitFormulaActive && PcaoCompatBridge.HasCustomInvolvement(attacker, target, weapon))
                    return PcaoCompatBridge.CalculateAttackDamage(attacker, target, isEnemyFacingAwayFromPlayer, weaponAnimTime, weapon);

                CustomMaterialDefinition weaponMat = weapon != null ? CustomMaterialRegistry.GetMaterialForItem(weapon) : null;
                bool defenderHasCustomArmor = MaterialAttackPipeline.EntityHasEquippedCustomMaterialArmor(target);

                if (weaponMat == null && !defenderHasCustomArmor)
                    return ExecuteVanillaFastPath(attacker, target, isEnemyFacingAwayFromPlayer, weaponAnimTime, weapon);

                int customDmg = MaterialAttackPipeline.EvaluateCombatAttackDamage(
                    attacker, target, isEnemyFacingAwayFromPlayer, weaponAnimTime, weapon, weaponMat, defenderHasCustomArmor);

                PlayerEntity player = GameManager.Instance?.PlayerEntity;
                if (CombatToHitHudOverlay.IsOutgoingVisible && attacker == player)
                {
                    CombatHudTelemetryRecorder.RecordPlayerWeaponDamageBreakdown(
                        player, target, weapon, weaponMat, isEnemyFacingAwayFromPlayer, Mathf.Max(0, customDmg));
                }
                return customDmg;
            }
            finally
            {
                inCalculateAttackDamage = false;
            }
        }

        /// <summary>
        /// Formula override entry point for <c>CalculateSuccessfulHit</c>.
        /// </summary>
        internal static bool OnCalculateSuccessfulHit(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            int chanceToHitMod,
            int struckBodyPart)
        {
            if (attacker == null || target == null)
                return false;

            if (inCalculateSuccessfulHit)
                return MaterialAttackPipeline.RollFallbackSuccessfulHit(attacker, target, chanceToHitMod, struckBodyPart);

            inCalculateSuccessfulHit = true;
            try
            {
                PlayerEntity player = GameManager.Instance?.PlayerEntity;
                bool recordPlayerForHud = CombatToHitHudOverlay.IsOutgoingVisible && attacker == player;
                bool recordEnemyForHud = CombatIncomingHudOverlay.IsVisible && target == player && attacker != player;
                if (!recordPlayerForHud && !recordEnemyForHud && prevCalculateSuccessfulHit != null)
                    return prevCalculateSuccessfulHit(attacker, target, chanceToHitMod, struckBodyPart);

                FPSWeapon screenWep = GameManager.Instance?.WeaponManager?.ScreenWeapon;
                var hitCtx = new HitEvaluationContext
                {
                    Attacker = attacker,
                    Target = target,
                    ChanceToHitMod = chanceToHitMod,
                    StruckBodyPart = struckBodyPart,
                    SwingDirection = (attacker == player && screenWep != null)
                        ? MaterialHitChanceEvaluator.GetCachedWeaponStateName(screenWep.WeaponState)
                        : "None",
                    SwingToHitMod = (attacker == player) ? FormulaHelper.CalculateSwingModifiers(screenWep).toHitMod : 0,
                    WeaponAdjHitProvider = CombatToHitHudOverlay.GetFormulaOverrideProviderTitle(FormulaHookNames.ADJUST_WEAPON_HIT_CHANCE_MOD),
                    AllowDelegateToPrev = true
                };

                bool isHit = MaterialHitChanceEvaluator.EvaluateAndRecordHit(in hitCtx, out LastPlayerAttackSnapshot snap);
                if (recordPlayerForHud)
                    CombatToHitHudOverlay.RecordLastPlayerAttack(snap);
                return isHit;
            }
            finally
            {
                inCalculateSuccessfulHit = false;
            }
        }

        /// <summary>
        /// Delegates non-custom-material combat to <see cref="prevCalculateAttackDamage"/> (or DFU
        /// baseline math) while passively recording Combat HUD snapshots when active.
        /// </summary>
        private static int ExecuteVanillaFastPath(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            bool isEnemyFacingAwayFromPlayer,
            int weaponAnimTime,
            DaggerfallUnityItem weapon)
        {
            bool skipVcehInTests = CustomCombatEventHandlerCompat.IsTestSuiteIsolated &&
                                   CustomCombatEventHandlerCompat.IsVcehDelegate(prevCalculateAttackDamage);

            int vanillaDmg = (prevCalculateAttackDamage != null && !skipVcehInTests)
                ? prevCalculateAttackDamage(attacker, target, isEnemyFacingAwayFromPlayer, weaponAnimTime, weapon)
                : MaterialAttackPipeline.EvaluateCombatAttackDamage(attacker, target, isEnemyFacingAwayFromPlayer, weaponAnimTime, weapon, null, false);

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (target == player && attacker != player && vanillaDmg > 0)
            {
                LastEnemyAttackSnapshot lastSnap = CombatIncomingHudOverlay.GetLastEnemyAttackSnapshotForTest();
                int struckBodyPart = lastSnap.HasAttack ? lastSnap.BodyPart : FormulaHelper.CalculateStruckBodyPart();
                PlayerArmorHitEventEmitter.EmitPlayerStruckArmorEvents(player, attacker, weapon, struckBodyPart, vanillaDmg);
            }

            if (CombatToHitHudOverlay.IsOutgoingVisible && attacker == player)
            {
                if (vanillaDmg == 0 && weapon != null && target.MinMetalToHit > (WeaponMaterialTypes)weapon.NativeMaterialValue)
                    CombatHudTelemetryRecorder.RecordIneffectiveMaterialAttack(attacker, target, weapon, null, player);
                else
                    CombatHudTelemetryRecorder.RecordPlayerWeaponDamageBreakdown(player, target, weapon, null, isEnemyFacingAwayFromPlayer, Mathf.Max(0, vanillaDmg));
            }
            else if (CombatIncomingHudOverlay.IsVisible && target == player && attacker != player)
            {
                CombatHudTelemetryRecorder.RecordEnemyAttackSummaryOnFastPath(attacker as EnemyEntity, player, weapon, null, Mathf.Max(0, vanillaDmg));
            }

            return vanillaDmg;
        }
    }
}