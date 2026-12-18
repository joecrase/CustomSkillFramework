using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tracks active enemy hostility/pacification transitions and player-attributed enemy death events,
    /// while delegating player combat and projectile tracking to <see cref="PlayerCombatAndMissileTracker"/>.
    /// </summary>
    internal static class CombatAndEnemyEventTracker
    {
        private const float COMBAT_SCAN_INTERVAL_SECONDS = 0.25f;

        private struct CachedEnemyComponents
        {
            public EnemyMotor Motor;
            public DaggerfallEntityBehaviour Behaviour;
        }

        private static readonly Dictionary<int, CachedEnemyComponents> cachedEnemyComponents = new Dictionary<int, CachedEnemyComponents>();
        private static readonly Dictionary<int, bool> trackedEnemyHostility = new Dictionary<int, bool>();
        private static readonly HashSet<int> activeEnemyIds = new HashSet<int>();
        private static readonly List<int> staleEnemyIds = new List<int>();
        private static readonly HashSet<int> autoPacifiedEnemyIds = new HashSet<int>();

        private static PlayerEntity trackedPlayer;
        private static float nextCombatScanTime;

        /// <summary>
        /// Subscribes to enemy death and player projectile completion events and resets combat tracking state.
        /// </summary>
        public static void RegisterAll()
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("CombatAndEnemyEventTracker.RegisterAll: enter.");

            trackedPlayer = null;
            cachedEnemyComponents.Clear();
            trackedEnemyHostility.Clear();
            autoPacifiedEnemyIds.Clear();
            nextCombatScanTime = 0f;

            EnemyDeath.OnEnemyDeath += HandleEnemyDeath;
            PlayerCombatAndMissileTracker.RegisterAll();

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("CombatAndEnemyEventTracker.RegisterAll: exit.");
        }

        /// <summary>
        /// Unsubscribes from enemy death and player projectile completion events and clears cached enemy state.
        /// </summary>
        public static void UnregisterAll()
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("CombatAndEnemyEventTracker.UnregisterAll: enter.");

            EnemyDeath.OnEnemyDeath -= HandleEnemyDeath;
            PlayerCombatAndMissileTracker.UnregisterAll();
            cachedEnemyComponents.Clear();
            trackedEnemyHostility.Clear();
            autoPacifiedEnemyIds.Clear();
            trackedPlayer = null;

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("CombatAndEnemyEventTracker.UnregisterAll: exit.");
        }

        /// <summary>
        /// Marks an enemy <see cref="EnemyMotor"/> instance ID as already handled by auto-pacify
        /// so its hostility drop does not double-fire generic pacify events.
        /// </summary>
        /// <param name="enemyInstanceId">The <see cref="UnityEngine.Object.GetInstanceID"/> of the enemy's <see cref="EnemyMotor"/>.</param>
        public static void MarkAutoPacified(int enemyInstanceId)
        {
            autoPacifiedEnemyIds.Add(enemyInstanceId);
            trackedEnemyHostility[enemyInstanceId] = false;
        }

        /// <summary>
        /// Polls per-frame player combat transitions and periodic active-enemy hostility/auto-pacify scans.
        /// </summary>
        public static void TickUpdate()
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return;

            if (!ReferenceEquals(trackedPlayer, player))
            {
                ResetTrackingForNewPlayer(player);
                return;
            }

            PlayerCombatAndMissileTracker.TickPlayerCombat(player);
            CustomTomeOfBattleCompat.TickOffHandAttackTracker();

            if (Time.unscaledTime >= nextCombatScanTime)
            {
                nextCombatScanTime = Time.unscaledTime + COMBAT_SCAN_INTERVAL_SECONDS;
                CombatAttributionTracker.RefreshActivePlayerTargetsAndPrune();

                if (SkillEventTriggerSystem.HasAnyPacifyTriggers || CustomSkillAutoPacifySystem.HasRules)
                    ScanEnemyHostilityAndAutoPacify();
            }
        }

        private static void ResetTrackingForNewPlayer(PlayerEntity player)
        {
            trackedPlayer = player;
            cachedEnemyComponents.Clear();
            trackedEnemyHostility.Clear();
            autoPacifiedEnemyIds.Clear();
            CustomSkillAutoPacifySystem.ClearCycleCache();
            PlayerCombatAndMissileTracker.ResetForPlayer(player);
            nextCombatScanTime = Time.unscaledTime + COMBAT_SCAN_INTERVAL_SECONDS;
        }

        private static void ScanEnemyHostilityAndAutoPacify()
        {
            IEnumerable<GameObject> activeEnemies = ActiveGameObjectDatabase.GetActiveEnemyObjects();
            if (activeEnemies == null)
            {
                trackedEnemyHostility.Clear();
                cachedEnemyComponents.Clear();
                return;
            }

            activeEnemyIds.Clear();
            foreach (GameObject enemyObj in activeEnemies)
            {
                if (enemyObj != null)
                    ProcessSingleActiveEnemy(enemyObj);
            }

            PruneStaleHostilityEntries();
            PruneDestroyedCachedComponents();
        }

        private static CachedEnemyComponents GetOrCacheEnemyComponents(GameObject enemyObj)
        {
            int objId = enemyObj.GetInstanceID();
            if (!cachedEnemyComponents.TryGetValue(objId, out CachedEnemyComponents cached))
            {
                cached = new CachedEnemyComponents
                {
                    Motor = enemyObj.GetComponent<EnemyMotor>(),
                    Behaviour = enemyObj.GetComponent<DaggerfallEntityBehaviour>()
                };
                cachedEnemyComponents[objId] = cached;
            }
            return cached;
        }

        private static void ProcessSingleActiveEnemy(GameObject enemyObj)
        {
            CachedEnemyComponents cached = GetOrCacheEnemyComponents(enemyObj);
            EnemyMotor motor = cached.Motor;
            if (motor == null || !motor.isActiveAndEnabled)
                return;

            int id = motor.GetInstanceID();
            activeEnemyIds.Add(id);
            bool curHostile = motor.IsHostile;
            EnemyEntity enemy = cached.Behaviour?.Entity as EnemyEntity;

            if (curHostile && enemy != null && enemy.CurrentHealth > 0 && CustomSkillAutoPacifySystem.HasRules)
            {
                CustomSkillAutoPacifySystem.EvaluateNewlyAlertedEnemy(motor, enemy, id);
                curHostile = motor.IsHostile;
            }

            if (trackedEnemyHostility.TryGetValue(id, out bool prevHostile) &&
                prevHostile && !curHostile &&
                !autoPacifiedEnemyIds.Contains(id) &&
                SkillEventTriggerSystem.HasAnyPacifyTriggers &&
                enemy != null && enemy.CurrentHealth > 0)
            {
                FireEnemyPacifiedEvents(id, enemy);
            }

            trackedEnemyHostility[id] = curHostile;
        }

        private static void PruneStaleHostilityEntries()
        {
            if (trackedEnemyHostility.Count <= activeEnemyIds.Count)
                return;

            staleEnemyIds.Clear();
            foreach (int key in trackedEnemyHostility.Keys)
            {
                if (!activeEnemyIds.Contains(key))
                    staleEnemyIds.Add(key);
            }
            for (int i = 0; i < staleEnemyIds.Count; i++)
            {
                trackedEnemyHostility.Remove(staleEnemyIds[i]);
                autoPacifiedEnemyIds.Remove(staleEnemyIds[i]);
            }
        }

        private static void PruneDestroyedCachedComponents()
        {
            if (cachedEnemyComponents.Count <= activeEnemyIds.Count + 16)
                return;

            staleEnemyIds.Clear();
            foreach (var kvp in cachedEnemyComponents)
            {
                if (kvp.Value.Motor == null)
                    staleEnemyIds.Add(kvp.Key);
            }
            for (int i = 0; i < staleEnemyIds.Count; i++)
                cachedEnemyComponents.Remove(staleEnemyIds[i]);
        }

        private static void FireEnemyPacifiedEvents(int instanceId, EnemyEntity enemy)
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"Enemy pacified: instanceId={instanceId}, type={(MobileTypes)enemy.MobileEnemy.ID}, group={enemy.GetEnemyGroup()}");

            FireEnemyScopeEvents(EventTriggerKeys.ON_ENEMY_PACIFIED, enemy);
        }

        private static void HandleEnemyDeath(object sender, EventArgs e)
        {
            if (!(sender is Component comp))
                return;

            DaggerfallEntityBehaviour behaviour = ResolveEnemyBehaviour(comp);
            if (!(behaviour?.Entity is EnemyEntity enemy))
                return;

            if (!CombatAttributionTracker.IsPlayerAttributedKill(behaviour, enemy))
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"CombatAndEnemyEventTracker.HandleEnemyDeath: early exit (non-player kill: '{enemy.Name}', type={(MobileTypes)enemy.MobileEnemy.ID}).");
                return;
            }

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CombatAndEnemyEventTracker.HandleEnemyDeath: player-attributed kill '{enemy.Name}' (type={(MobileTypes)enemy.MobileEnemy.ID}, group={enemy.GetEnemyGroup()}).");
            FireEnemyScopeEvents(EventTriggerKeys.ON_ENEMY_KILLED, enemy);
            string killingMaterialId = CustomMaterialHitEffects.ConsumeKillingMaterialIdForEnemy(behaviour.GetInstanceID());
            if (!string.IsNullOrEmpty(killingMaterialId))
            {
                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_MATERIAL_KILL, 1);
                SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_MATERIAL_KILL}:{killingMaterialId}", 1);
            }
        }
        private static DaggerfallEntityBehaviour ResolveEnemyBehaviour(Component comp)
        {
            int objId = comp.gameObject != null ? comp.gameObject.GetInstanceID() : 0;
            if (objId != 0 && cachedEnemyComponents.TryGetValue(objId, out CachedEnemyComponents cached) && cached.Behaviour != null)
                return cached.Behaviour;

            return comp.GetComponent<DaggerfallEntityBehaviour>();
        }
        private static void FireEnemyScopeEvents(string baseEventKey, EnemyEntity enemy)
        {
            SkillEventTriggerSystem.FireEvent(baseEventKey, 1);
            DFCareer.EnemyGroups group = enemy.GetEnemyGroup();
            SkillEventTriggerSystem.FireEvent($"{baseEventKey}:{group}", 1);
            MobileTypes mobileType = (MobileTypes)enemy.MobileEnemy.ID;
            SkillEventTriggerSystem.FireEvent($"{baseEventKey}Type:{mobileType}", 1);
            SkillEventTriggerSystem.FireEvent($"{baseEventKey}Id:{enemy.MobileEnemy.ID}", 1);
            string localizedName = TextManager.Instance.GetLocalizedEnemyName(enemy.MobileEnemy.ID);
            if (!string.IsNullOrWhiteSpace(localizedName))
                SkillEventTriggerSystem.FireEvent($"{baseEventKey}Name:{localizedName}", 1);
            if (!string.IsNullOrWhiteSpace(enemy.Name) &&
            !string.Equals(enemy.Name, localizedName, StringComparison.OrdinalIgnoreCase))
            {
                SkillEventTriggerSystem.FireEvent($"{baseEventKey}Name:{enemy.Name}", 1);
            }
        }
    }
}