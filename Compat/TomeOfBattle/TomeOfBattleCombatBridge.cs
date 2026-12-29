using System;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    /// <summary>
    /// Bridges Tome of Battle combat mechanics into CustomSkillFramework:
    /// scales custom material damage bonuses by <c>LastPower</c> in Power Attacks Mode 1,
    /// forwards <c>onMissileHit</c>/<c>onSpellHit</c> callbacks into <see cref="EventTriggerKeys.ON_MISSILE_IMPACT"/>,
    /// and dispatches <see cref="EventTriggerKeys.ON_WEAPON_ATTACK"/> on off-hand swing edges.
    /// </summary>
    internal static class TomeOfBattleCombatBridge
    {
        private static bool missileEventsSubscribed;
        private static bool wasOffHandAttacking;

        /// <summary>Gets whether Tome of Battle's <c>onMissileHit</c>/<c>onSpellHit</c> events are subscribed.</summary>
        internal static bool AreMissileEventsSubscribed => missileEventsSubscribed;

        /// <summary>Idempotently subscribes to Tome of Battle's <c>onMissileHit</c> and <c>onSpellHit</c> messages.</summary>
        internal static void EnsureSubscribed(Mod tobMod)
        {
            if (missileEventsSubscribed || tobMod == null || ModManager.Instance == null)
                return;

            ModManager.Instance.SendModMessage(
                tobMod.Title,
                ModCompatKeys.TOB_MSG_ON_MISSILE_HIT,
                (Action<GameObject, DaggerfallUnityItem, GameObject, Vector3>)HandleTobMissileHit);
            ModManager.Instance.SendModMessage(
                tobMod.Title,
                ModCompatKeys.TOB_MSG_ON_SPELL_HIT,
                (Action<GameObject, EntityEffectBundle, GameObject, Vector3>)HandleTobSpellHit);

            missileEventsSubscribed = true;
            CustomSkillFrameworkMod.LogTrace("TomeOfBattleCombatBridge.EnsureSubscribed: subscribed to TOB onMissileHit and onSpellHit.");
        }

        /// <summary>
        /// Scales <paramref name="customMaterialBonus"/> by Tome of Battle's <c>LastPower</c> when
        /// <paramref name="attacker"/> is the player and Power Attacks Mode 1 (<c>Random Range With Scaling</c>)
        /// is active; returns <paramref name="customMaterialBonus"/> unchanged otherwise.
        /// </summary>
        internal static int ApplyScaledPowerToCustomMaterialBonus(DaggerfallEntity attacker, int customMaterialBonus)
        {
            if (customMaterialBonus == 0 || !TryGetScaledPowerMultiplier(attacker, out float lastPower))
                return customMaterialBonus;

            if (lastPower <= 0f)
                return 0;

            return Mathf.CeilToInt(customMaterialBonus * lastPower);
        }

        /// <summary>
        /// Outputs Tome of Battle's <c>LastPower</c> multiplier when <paramref name="attacker"/> is the player
        /// and Power Attacks Mode 1 (<see cref="CustomTomeOfBattleCompat.POWER_DAMAGE_MODE_SCALED"/>) is enabled.
        /// </summary>
        internal static bool TryGetScaledPowerMultiplier(DaggerfallEntity attacker, out float lastPower)
        {
            lastPower = 1f;
            if (!CustomTomeOfBattleCompat.IsTomeOfBattleActive())
                return false;

            if (CustomTomeOfBattleCompat.IsSuiteIsolationBlockingPowerScaling())
                return false;

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null || attacker != player)
                return false;

            if (!CustomTomeOfBattleCompat.TryGetFeatureSettings(out bool powerEnabled, out int powerDamageMode, out _, out _) ||
                !powerEnabled ||
                powerDamageMode != CustomTomeOfBattleCompat.POWER_DAMAGE_MODE_SCALED)
            {
                return false;
            }

            return CustomTomeOfBattleCompat.TryReadLastPower(out lastPower);
        }

        /// <summary>
        /// Evaluates a rising-edge transition in off-hand attack state, firing
        /// <see cref="EventTriggerKeys.ON_WEAPON_ATTACK"/> once per dual-wield or polearm haft swing.
        /// </summary>
        internal static void EvaluateOffHandAttackEdge(bool isAttackingNow)
        {
            if (isAttackingNow && !wasOffHandAttacking)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("TomeOfBattleCombatBridge.EvaluateOffHandAttackEdge: firing OnWeaponAttack for off-hand/polearm swing.");

                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_WEAPON_ATTACK, 1);
                CombatAttributionTracker.RecordAimedEnemyHit();
            }
            wasOffHandAttacking = isAttackingNow;
        }

        /// <summary>Resets tracked off-hand attack edge state (used on player reset or self-tests).</summary>
        internal static void ResetOffHandAttackTracker()
        {
            wasOffHandAttacking = false;
        }

        /// <summary>Forwards Tome of Battle's <c>onMissileHit</c> callback into <see cref="EventTriggerKeys.ON_MISSILE_IMPACT"/>.</summary>
        internal static void HandleTobMissileHit(
            GameObject missileObject,
            DaggerfallUnityItem bowWeapon,
            GameObject hitObject,
            Vector3 hitPoint)
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("TomeOfBattleCombatBridge.HandleTobMissileHit: firing OnMissileImpact.");

            SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_MISSILE_IMPACT, 1);
        }

        /// <summary>
        /// Forwards Tome of Battle's <c>onSpellHit</c> callback into <see cref="EventTriggerKeys.ON_MISSILE_IMPACT"/>
        /// when the player is the spell's caster.
        /// </summary>
        internal static void HandleTobSpellHit(
            GameObject missileObject,
            EntityEffectBundle payload,
            GameObject hitObject,
            Vector3 hitPoint)
        {
            DaggerfallEntityBehaviour playerBeh = GameManager.Instance?.PlayerEntityBehaviour;
            if (playerBeh == null || payload?.CasterEntityBehaviour != playerBeh)
                return;

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("TomeOfBattleCombatBridge.HandleTobSpellHit: firing OnMissileImpact for player spell.");

            SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_MISSILE_IMPACT, 1);
        }
    }
}
