using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Utility;

namespace CustomSkillFramework
{
    internal static class CombatAttributionTracker
    {
        private const float PlayerKillAttributionWindowSeconds = 10.0f;

        private static readonly Dictionary<int, float> lastPlayerHitTimeByEnemyId =
            new Dictionary<int, float>();
        private static readonly List<int> staleAttributionIds = new List<int>();

        public static void Clear()
        {
            lastPlayerHitTimeByEnemyId.Clear();
        }

        public static void RecordPlayerHitOnEnemy(DaggerfallEntityBehaviour enemyBehaviour)
        {
            if (enemyBehaviour == null)
                return;

            lastPlayerHitTimeByEnemyId[enemyBehaviour.GetInstanceID()] = Time.unscaledTime;
        }

        public static void RecordAimedEnemyHit()
        {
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

                EnemySenses senses = enemyBehav.GetComponent<EnemySenses>();
                if (senses != null && senses.Target == playerBehav && (senses.DetectedTarget || senses.TargetInSight))
                {
                    RecordPlayerHitOnEnemy(enemyBehav);
                }
            }
        }

        public static bool IsPlayerAttributedKill(DaggerfallEntityBehaviour behaviour, EnemyEntity enemy)
        {
            if (behaviour == null || enemy == null)
                return false;

            if (enemy.Team == MobileTeams.PlayerAlly)
                return false;

            DaggerfallEntityBehaviour playerBehaviour = GameManager.Instance?.PlayerEntityBehaviour;
            if (playerBehaviour == null)
                return false;

            int instanceId = behaviour.GetInstanceID();
            if (lastPlayerHitTimeByEnemyId.TryGetValue(instanceId, out float hitTime))
            {
                lastPlayerHitTimeByEnemyId.Remove(instanceId);
                if ((Time.unscaledTime - hitTime) <= PlayerKillAttributionWindowSeconds)
                    return true;
            }

            EnemySenses senses = behaviour.GetComponent<EnemySenses>();
            if (senses != null && senses.Target == playerBehaviour && (senses.DetectedTarget || senses.TargetInSight))
                return true;

            return false;
        }

        private static void PruneStaleAttributions()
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
        public static bool HasPlayerAttackedEnemy(int enemyInstanceId)
        {
            return lastPlayerHitTimeByEnemyId.ContainsKey(enemyInstanceId);
        }

    }
}