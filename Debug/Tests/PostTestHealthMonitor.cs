using System;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.MagicAndEffects;

namespace CustomSkillFramework
{
    /// <summary>
    /// Temporary per-frame watchdog armed across automated test runs and for a short post-run
    /// window so any unexpected player HP loss or death logs exact suite phase, active spell
    /// bundles, poison/disease counts, and vital stats.
    /// </summary>
    /// <seealso cref="CustomSkillTestRunner"/>
    internal static class PostTestHealthMonitor
    {
        internal const float DEFAULT_WATCH_SECONDS = 5.0f;

        private static bool monitorActive = false;
        private static string currentPhase = "Idle";
        private static int baselineHp = 0;
        private static int lastLoggedHp = 0;
        private static float endRealtime = 0f;

        /// <summary>
        /// Arms the health and death watchdog starting at <paramref name="initialPhase"/> and
        /// continuing for <paramref name="postRunWatchSeconds"/> after all suites complete.
        /// </summary>
        /// <param name="initialPhase">Initial diagnostic phase label.</param>
        /// <param name="postRunWatchSeconds">Trailing watch duration in real-time seconds.</param>
        internal static void Arm(string initialPhase, float postRunWatchSeconds = DEFAULT_WATCH_SECONDS)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return;

            currentPhase = initialPhase;
            baselineHp = player.CurrentHealth;
            lastLoggedHp = player.CurrentHealth;
            endRealtime = Time.realtimeSinceStartup + postRunWatchSeconds;
            monitorActive = true;
            Debug.LogWarning($"[CustomSkillFramework][HealthDiag] Armed monitor at phase='{currentPhase}', hp={player.CurrentHealth}/{player.MaxHealth}, fatigue={player.CurrentFatigue}/{player.MaxFatigue}.");
        }

        /// <summary>
        /// Updates the active phase label and extends the trailing watch deadline.
        /// </summary>
        /// <param name="phase">New diagnostic phase label.</param>
        /// <param name="extendSeconds">Minimum remaining watch window in seconds.</param>
        internal static void SetPhase(string phase, float extendSeconds = DEFAULT_WATCH_SECONDS)
        {
            currentPhase = phase;
            endRealtime = Math.Max(endRealtime, Time.realtimeSinceStartup + extendSeconds);
        }

        /// <summary>
        /// Evaluates one frame of player health/death telemetry and disarms once all coroutine
        /// suites finish and the trailing watch window expires.
        /// </summary>
        /// <param name="anyCoroutineRunning"><see langword="true"/> while any coroutine suite is active.</param>
        internal static void Tick(bool anyCoroutineRunning)
        {
            if (!monitorActive)
                return;

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
            {
                monitorActive = false;
                return;
            }

            bool deathInProgress = GameManager.Instance.PlayerDeath != null &&
                                   GameManager.Instance.PlayerDeath.DeathInProgress;
            int curHp = player.CurrentHealth;
            if (curHp < lastLoggedHp || curHp <= 0 || deathInProgress)
            {
                LogHealthDropOrDeath(player, curHp, deathInProgress);
                lastLoggedHp = curHp;
            }
            else if (curHp > lastLoggedHp && curHp <= baselineHp)
            {
                lastLoggedHp = curHp;
            }

            if (!anyCoroutineRunning && Time.realtimeSinceStartup >= endRealtime)
            {
                Debug.LogWarning($"[CustomSkillFramework][HealthDiag] Monitor finished cleanly (finalHp={player.CurrentHealth}/{player.MaxHealth}).");
                monitorActive = false;
            }
        }

        private static void LogHealthDropOrDeath(PlayerEntity player, int curHp, bool deathInProgress)
        {
            EntityEffectManager effMgr = player.EntityBehaviour?.GetComponent<EntityEffectManager>();
            int bundleCount = effMgr != null && effMgr.EffectBundles != null ? effMgr.EffectBundles.Length : -1;
            int poisonCount = effMgr != null ? effMgr.PoisonCount : -1;
            int diseaseCount = effMgr != null ? effMgr.DiseaseCount : -1;

            Debug.LogError(
                $"[CustomSkillFramework][HealthDiag] HP drop/death detected! phase='{currentPhase}', " +
                $"hp={lastLoggedHp}->{curHp}/{player.MaxHealth} (baseline={baselineHp}), " +
                $"fatigue={player.CurrentFatigue}/{player.MaxFatigue}, deathInProgress={deathInProgress}, " +
                $"poisons={poisonCount}, diseases={diseaseCount}, activeBundles={bundleCount}");
        }
    }
}
