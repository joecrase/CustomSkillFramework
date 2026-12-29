using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Utility;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tracks recent player-to-enemy combat interactions, aimed melee raycasts, and active enemy
    /// aggro targeting so <c>OnEnemyKilled</c> triggers and auto-pacify rules accurately attribute
    /// kills and combat engagement to the player without false positives from NPC infighting.
    /// </summary>
    /// <seealso cref="CombatAndEnemyEventTracker"/>
    /// <seealso cref="CustomSkillAutoPacifySystem"/>
    internal static class CombatAttributionTracker
    {
        private const float PlayerKillAttributionWindowSeconds = 10.0f;

        private static readonly Dictionary<int, float> lastPlayerHitTimeByEnemyId =
            new Dictionary<int, float>();
        private static readonly Dictionary<int, EnemySenses> cachedEnemySensesById =
            new Dictionary<int, EnemySenses>();
        private static readonly List<int> staleAttributionIds = new List<int>();
        private static int lastAimedRaycastFrame = -1;

        /// <summary>
        /// Resets all tracked enemy hit timestamps, cached <see cref="EnemySenses"/> lookups, and
        /// per-frame raycast deduplication state (typically on save load or new game).
        /// </summary>
        public static void Clear()
        {
            lastPlayerHitTimeByEnemyId.Clear();
            cachedEnemySensesById.Clear();
            lastAimedRaycastFrame = -1;
            CustomSkillFrameworkMod.LogTrace("CombatAttributionTracker.Clear: cleared attribution caches.");
        }

        /// <summary>
        /// Retrieves and caches the <see cref="EnemySenses"/> component for <paramref name="enemyBehav"/>
        /// to avoid repeated <see cref="Component.GetComponent{T}()"/> calls during periodic scans.
        /// </summary>
        private static EnemySenses GetCachedEnemySenses(DaggerfallEntityBehaviour enemyBehav)
        {
            if (enemyBehav == null)
                return null;

            int id = enemyBehav.GetInstanceID();
            if (!cachedEnemySensesById.TryGetValue(id, out EnemySenses senses))
            {
                senses = enemyBehav.GetComponent<EnemySenses>();
                cachedEnemySensesById[id] = senses;
            }
            return senses;
        }

        /// <summary>
        /// Records the current unscaled timestamp as the latest player-attributed hit or aggro
        /// engagement against <paramref name="enemyBehaviour"/>.
        /// </summary>
        /// <param name="enemyBehaviour">The target enemy's <see cref="DaggerfallEntityBehaviour"/>.</param>
        public static void RecordPlayerHitOnEnemy(DaggerfallEntityBehaviour enemyBehaviour)
        {
            if (enemyBehaviour == null)
                return;

            lastPlayerHitTimeByEnemyId[enemyBehaviour.GetInstanceID()] = Time.unscaledTime;
        }

        /// <summary>
        /// Performs a once-per-frame forward <see cref="Physics.SphereCast"/> from the main camera
        /// to attribute close-range melee swings to the targeted enemy entity.
        /// </summary>
        public static void RecordAimedEnemyHit()
        {
            int frame = Time.frameCount;
            if (frame == lastAimedRaycastFrame)
                return;
            lastAimedRaycastFrame = frame;

            Camera mainCam = GameManager.Instance?.MainCamera;
            if (mainCam == null)
                return;

            Ray ray = new Ray(mainCam.transform.position, mainCam.transform.forward);
            if (Physics.SphereCast(ray, 0.35f, out RaycastHit hit, 4.5f))
            {
                DaggerfallEntityBehaviour hitEnemy = hit.transform.GetComponent<DaggerfallEntityBehaviour>();
                if (hitEnemy != null && hitEnemy != GameManager.Instance?.PlayerEntityBehaviour)
                {
                    RecordPlayerHitOnEnemy(hitEnemy);
                }
            }
        }

        /// <summary>
        /// Prunes expired attribution entries and refreshes timestamps for all active enemies
        /// currently targeting and detecting the player.
        /// </summary>
        public static void RefreshActivePlayerTargetsAndPrune()
        {
            PruneStaleAttributions();

            DaggerfallEntityBehaviour playerBehav = GameManager.Instance?.PlayerEntityBehaviour;
            if (playerBehav == null)
                return;

            foreach (DaggerfallEntityBehaviour enemyBehav in ActiveGameObjectDatabase.GetActiveEnemyBehaviours())
            {
                if (enemyBehav == null)
                    continue;

                EnemySenses senses = GetCachedEnemySenses(enemyBehav);
                if (senses != null && senses.Target == playerBehav && (senses.DetectedTarget || senses.TargetInSight))
                {
                    RecordPlayerHitOnEnemy(enemyBehav);
                }
            }
        }

        /// <summary>
        /// Determines whether the death of <paramref name="enemy"/> (<paramref name="behaviour"/>)
        /// should be credited to the player based on recent hit timestamps or active aggro state,
        /// excluding friendly <see cref="MobileTeams.PlayerAlly"/> entities.
        /// </summary>
        /// <param name="behaviour">The dying enemy's <see cref="DaggerfallEntityBehaviour"/>.</param>
        /// <param name="enemy">The dying <see cref="EnemyEntity"/>.</param>
        /// <returns><see langword="true"/> if the kill is player-attributed; otherwise, <see langword="false"/>.</returns>
        public static bool IsPlayerAttributedKill(DaggerfallEntityBehaviour behaviour, EnemyEntity enemy)
        {
            if (behaviour == null || enemy == null)
            {
                CustomSkillFrameworkMod.LogTrace("CombatAttributionTracker.IsPlayerAttributedKill: early exit (null behaviour or enemy).");
                return false;
            }

            // Friendly summons/pacified allies should never grant player kill credit
            if (enemy.Team == MobileTeams.PlayerAlly)
            {
                CustomSkillFrameworkMod.LogTrace($"CombatAttributionTracker.IsPlayerAttributedKill: early exit (PlayerAlly '{enemy.Name}').");
                return false;
            }

            DaggerfallEntityBehaviour playerBehaviour = GameManager.Instance?.PlayerEntityBehaviour;
            if (playerBehaviour == null)
                return false;

            int instanceId = behaviour.GetInstanceID();
            cachedEnemySensesById.Remove(instanceId);

            bool attributed = ConsumeRecentPlayerHit(instanceId) || IsActivelyTargetingPlayer(behaviour, playerBehaviour);
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CombatAttributionTracker.IsPlayerAttributedKill: '{enemy.Name}' attributed={attributed}.");

            return attributed;
        }

        /// <summary>
        /// Consumes and validates any recorded player hit timestamp for <paramref name="instanceId"/>
        /// against <see cref="PlayerKillAttributionWindowSeconds"/>.
        /// </summary>
        private static bool ConsumeRecentPlayerHit(int instanceId)
        {
            if (!lastPlayerHitTimeByEnemyId.TryGetValue(instanceId, out float hitTime))
                return false;

            lastPlayerHitTimeByEnemyId.Remove(instanceId);
            return (Time.unscaledTime - hitTime) <= PlayerKillAttributionWindowSeconds;
        }

        /// <summary>
        /// Checks whether <paramref name="behaviour"/> has an <see cref="EnemySenses"/> component
        /// currently targeting and detecting <paramref name="playerBehaviour"/>.
        /// </summary>
        private static bool IsActivelyTargetingPlayer(DaggerfallEntityBehaviour behaviour, DaggerfallEntityBehaviour playerBehaviour)
        {
            EnemySenses senses = behaviour.GetComponent<EnemySenses>();
            return senses != null && senses.Target == playerBehaviour && (senses.DetectedTarget || senses.TargetInSight);
        }

        /// <summary>
        /// Evicts expired hit timestamps and destroyed <see cref="EnemySenses"/> entries without
        /// allocating temporary collections.
        /// </summary>
        private static void PruneStaleAttributions()
        {
            PruneExpiredHitTimestamps();
            PruneDestroyedEnemySensesCache();
        }

        /// <summary>
        /// Removes enemy instance IDs whose latest player hit timestamp has aged past
        /// <see cref="PlayerKillAttributionWindowSeconds"/>.
        /// </summary>
        private static void PruneExpiredHitTimestamps()
        {
            if (lastPlayerHitTimeByEnemyId.Count == 0)
                return;

            float cutoff = Time.unscaledTime - PlayerKillAttributionWindowSeconds;
            staleAttributionIds.Clear();
            foreach (var kvp in lastPlayerHitTimeByEnemyId)
            {
                if (kvp.Value < cutoff)
                    staleAttributionIds.Add(kvp.Key);
            }

            for (int i = 0; i < staleAttributionIds.Count; i++)
                lastPlayerHitTimeByEnemyId.Remove(staleAttributionIds[i]);
        }

        /// <summary>
        /// Removes destroyed Unity <see cref="EnemySenses"/> references when the cache exceeds 64 entries.
        /// </summary>
        private static void PruneDestroyedEnemySensesCache()
        {
            if (cachedEnemySensesById.Count <= 64)
                return;

            staleAttributionIds.Clear();
            foreach (var kvp in cachedEnemySensesById)
            {
                if (kvp.Value == null)
                    staleAttributionIds.Add(kvp.Key);
            }

            for (int i = 0; i < staleAttributionIds.Count; i++)
                cachedEnemySensesById.Remove(staleAttributionIds[i]);
        }

        /// <summary>
        /// Returns whether the player has attacked or provoked the enemy identified by
        /// <paramref name="enemyInstanceId"/> within the active tracking window.
        /// </summary>
        /// <param name="enemyInstanceId">The <see cref="UnityEngine.Object.GetInstanceID"/> of the enemy behaviour.</param>
        /// <returns><see langword="true"/> if the enemy has a recorded player hit entry; otherwise, <see langword="false"/>.</returns>
        public static bool HasPlayerAttackedEnemy(int enemyInstanceId)
        {
            return lastPlayerHitTimeByEnemyId.ContainsKey(enemyInstanceId);
        }
    }
}
