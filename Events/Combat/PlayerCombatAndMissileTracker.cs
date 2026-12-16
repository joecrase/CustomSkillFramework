using System.Reflection;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tracks player weapon swing transitions, player health deltas, combat alert state changes,
    /// and player-cast <see cref="DaggerfallMissile"/> impact events.
    /// </summary>
    internal static class PlayerCombatAndMissileTracker
    {
        private const string EVENT_ON_WEAPON_ATTACK = "OnWeaponAttack";
        private const string EVENT_ON_PLAYER_DAMAGED = "OnPlayerDamaged";
        private const string EVENT_ON_PLAYER_HEALED = "OnPlayerHealed";
        private const string EVENT_ON_COMBAT_STARTED = "OnCombatStarted";
        private const string EVENT_ON_COMBAT_ENDED = "OnCombatEnded";
        private const string EVENT_ON_MISSILE_IMPACT = "OnMissileImpact";
        private const string FIELD_IMPACT_DETECTED = "impactDetected";
        private const string FIELD_IMPACT_ASSIGNED = "impactAssigned";

        private static readonly FieldInfo missileImpactDetectedField =
            typeof(DaggerfallMissile).GetField(FIELD_IMPACT_DETECTED, BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo missileImpactAssignedField =
            typeof(DaggerfallMissile).GetField(FIELD_IMPACT_ASSIGNED, BindingFlags.Instance | BindingFlags.NonPublic);

        private static int lastHealth;
        private static bool wasEnemyAlert;
        private static WeaponStates lastWeaponState = WeaponStates.Idle;

        /// <summary>
        /// Subscribes to <see cref="DaggerfallMissile.OnComplete"/> and resets player combat tracking state.
        /// </summary>
        internal static void RegisterAll()
        {
            lastWeaponState = WeaponStates.Idle;
            DaggerfallMissile.OnComplete += HandleMissileComplete;
        }

        /// <summary>
        /// Unsubscribes from <see cref="DaggerfallMissile.OnComplete"/>.
        /// </summary>
        internal static void UnregisterAll()
        {
            DaggerfallMissile.OnComplete -= HandleMissileComplete;
        }

        /// <summary>
        /// Initializes baseline health, alert, and weapon state snapshots when a new <see cref="PlayerEntity"/> is detected.
        /// </summary>
        /// <param name="player">The active player entity.</param>
        internal static void ResetForPlayer(PlayerEntity player)
        {
            lastHealth = player.CurrentHealth;
            wasEnemyAlert = player.EnemyAlertActive;
            lastWeaponState = WeaponStates.Idle;
        }

        /// <summary>
        /// Polls weapon swing transitions, player health deltas, and combat alert state changes for <paramref name="player"/>.
        /// </summary>
        /// <param name="player">The active player entity.</param>
        internal static void TickPlayerCombat(PlayerEntity player)
        {
            PollWeaponSwingState();
            PollPlayerHealthChanges(player);
            PollCombatAlertTransitions(player);
        }

        private static void PollWeaponSwingState()
        {
            FPSWeapon screenWeapon = GameManager.Instance?.WeaponManager?.ScreenWeapon;
            if (screenWeapon == null)
                return;

            WeaponStates curState = screenWeapon.WeaponState;
            if (curState != lastWeaponState && curState != WeaponStates.Idle)
            {
                SkillEventTriggerSystem.FireEvent(EVENT_ON_WEAPON_ATTACK, 1);
                CombatAttributionTracker.RecordAimedEnemyHit();
            }
            lastWeaponState = curState;
        }

        private static void PollPlayerHealthChanges(PlayerEntity player)
        {
            int curHealth = player.CurrentHealth;
            if (curHealth < lastHealth)
            {
                short dmg = (short)Mathf.Clamp(lastHealth - curHealth, 1, short.MaxValue);
                SkillEventTriggerSystem.FireEvent(EVENT_ON_PLAYER_DAMAGED, dmg);
            }
            else if (curHealth > lastHealth)
            {
                short healed = (short)Mathf.Clamp(curHealth - lastHealth, 1, short.MaxValue);
                SkillEventTriggerSystem.FireEvent(EVENT_ON_PLAYER_HEALED, healed);
            }
            lastHealth = curHealth;
        }

        private static void PollCombatAlertTransitions(PlayerEntity player)
        {
            if (player.EnemyAlertActive && !wasEnemyAlert)
            {
                CustomSkillAutoPacifySystem.ClearCycleCache();
                SkillEventTriggerSystem.FireEvent(EVENT_ON_COMBAT_STARTED, 1);
            }
            else if (!player.EnemyAlertActive && wasEnemyAlert)
            {
                SkillEventTriggerSystem.FireEvent(EVENT_ON_COMBAT_ENDED, 1);
            }
            wasEnemyAlert = player.EnemyAlertActive;
        }

        private static void HandleMissileComplete()
        {
            DaggerfallEntityBehaviour playerBehaviour = GameManager.Instance?.PlayerEntityBehaviour;
            if (playerBehaviour == null)
                return;

            DaggerfallMissile[] missiles = UnityEngine.Object.FindObjectsOfType<DaggerfallMissile>();
            int playerImpactCount = 0;
            for (int i = 0; i < missiles.Length; i++)
            {
                DaggerfallMissile missile = missiles[i];
                if (!IsUnassignedPlayerMissileImpact(missile, playerBehaviour))
                    continue;

                playerImpactCount++;
                RecordMissileEnemyTargets(missile, playerBehaviour);
            }

            if (playerImpactCount > 0)
                SkillEventTriggerSystem.FireEvent(EVENT_ON_MISSILE_IMPACT, (short)Mathf.Clamp(playerImpactCount, 1, short.MaxValue));
        }

        private static bool IsUnassignedPlayerMissileImpact(DaggerfallMissile missile, DaggerfallEntityBehaviour playerBehaviour)
        {
            if (missile == null || missile.Caster != playerBehaviour)
                return false;

            bool impactDetected = missileImpactDetectedField != null && (bool)missileImpactDetectedField.GetValue(missile);
            bool impactAssigned = missileImpactAssignedField != null && (bool)missileImpactAssignedField.GetValue(missile);
            return impactDetected && !impactAssigned;
        }

        private static void RecordMissileEnemyTargets(DaggerfallMissile missile, DaggerfallEntityBehaviour playerBehaviour)
        {
            DaggerfallEntityBehaviour[] targets = missile.Targets;
            if (targets == null)
                return;

            for (int t = 0; t < targets.Length; t++)
            {
                if (targets[t] != null && targets[t] != playerBehaviour)
                    CombatAttributionTracker.RecordPlayerHitOnEnemy(targets[t]);
            }
        }
    }
}
