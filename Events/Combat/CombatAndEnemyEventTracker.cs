using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    internal static class CombatAndEnemyEventTracker
    {

        private static readonly FieldInfo missileImpactDetectedField =
            typeof(DaggerfallMissile).GetField("impactDetected", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo missileImpactAssignedField =
            typeof(DaggerfallMissile).GetField("impactAssigned", BindingFlags.Instance | BindingFlags.NonPublic);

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
        private static int lastHealth = 0;
        private static bool wasEnemyAlert = false;
        private static WeaponStates lastWeaponState = WeaponStates.Idle;
        private static float nextCombatScanTime = 0f;

        public static void RegisterAll()
        {
            CustomSkillFrameworkMod.LogTrace("CombatAndEnemyEventTracker.RegisterAll: enter.");
            trackedPlayer = null;
            cachedEnemyComponents.Clear();
            trackedEnemyHostility.Clear();
            autoPacifiedEnemyIds.Clear();
            lastWeaponState = WeaponStates.Idle;
            nextCombatScanTime = 0f;

            EnemyDeath.OnEnemyDeath += HandleEnemyDeath;
            DaggerfallMissile.OnComplete += HandleMissileComplete;
            CustomSkillFrameworkMod.LogTrace("CombatAndEnemyEventTracker.RegisterAll: exit.");
        }

        public static void UnregisterAll()
        {
            CustomSkillFrameworkMod.LogTrace("CombatAndEnemyEventTracker.UnregisterAll: enter.");
            EnemyDeath.OnEnemyDeath -= HandleEnemyDeath;
            DaggerfallMissile.OnComplete -= HandleMissileComplete;
            cachedEnemyComponents.Clear();
            trackedEnemyHostility.Clear();
            autoPacifiedEnemyIds.Clear();
            trackedPlayer = null;
            CustomSkillFrameworkMod.LogTrace("CombatAndEnemyEventTracker.UnregisterAll: exit.");
        }


        public static void MarkAutoPacified(int enemyInstanceId)
        {
            autoPacifiedEnemyIds.Add(enemyInstanceId);
            trackedEnemyHostility[enemyInstanceId] = false;
        }

        public static void TickUpdate()
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return;

            if (!ReferenceEquals(trackedPlayer, player))
            {
                trackedPlayer = player;
                cachedEnemyComponents.Clear();
                trackedEnemyHostility.Clear();
                autoPacifiedEnemyIds.Clear();
                CustomSkillAutoPacifySystem.ClearCycleCache();
                lastHealth = player.CurrentHealth;
                wasEnemyAlert = player.EnemyAlertActive;
                lastWeaponState = WeaponStates.Idle;
                nextCombatScanTime = Time.unscaledTime + 0.25f;
                return;
            }


            FPSWeapon screenWeapon = GameManager.Instance?.WeaponManager?.ScreenWeapon;
            if (screenWeapon != null)
            {
                WeaponStates curState = screenWeapon.WeaponState;
                if (curState != lastWeaponState && curState != WeaponStates.Idle)
                {
                    SkillEventTriggerSystem.FireEvent("OnWeaponAttack", 1);
                    CombatAttributionTracker.RecordAimedEnemyHit();
                }
                lastWeaponState = curState;
            }

            int curHealth = player.CurrentHealth;
            if (curHealth < lastHealth)
            {
                short dmg = (short)Mathf.Clamp(lastHealth - curHealth, 1, short.MaxValue);
                SkillEventTriggerSystem.FireEvent("OnPlayerDamaged", dmg);
            }
            else if (curHealth > lastHealth)
            {
                short healed = (short)Mathf.Clamp(curHealth - lastHealth, 1, short.MaxValue);
                SkillEventTriggerSystem.FireEvent("OnPlayerHealed", healed);
            }
            lastHealth = curHealth;

            if (player.EnemyAlertActive && !wasEnemyAlert)
            {
                CustomSkillAutoPacifySystem.ClearCycleCache();
                SkillEventTriggerSystem.FireEvent("OnCombatStarted", 1);
            }
            else if (!player.EnemyAlertActive && wasEnemyAlert)
            {
                SkillEventTriggerSystem.FireEvent("OnCombatEnded", 1);
            }
            wasEnemyAlert = player.EnemyAlertActive;

            if (Time.unscaledTime >= nextCombatScanTime)
            {
                nextCombatScanTime = Time.unscaledTime + 0.25f;
                CombatAttributionTracker.RefreshActivePlayerTargetsAndPrune();

                if (SkillEventTriggerSystem.HasAnyPacifyTriggers || CustomSkillAutoPacifySystem.HasRules)
                    ScanEnemyHostilityAndAutoPacify();
            }
        }

        private static void ScanEnemyHostilityAndAutoPacify()
        {
            IEnumerable<GameObject> activeEnemies = ActiveGameObjectDatabase.GetActiveEnemyObjects();
            if (activeEnemies == null)
            {
                if (trackedEnemyHostility.Count > 0)
                    trackedEnemyHostility.Clear();
                if (cachedEnemyComponents.Count > 0)
                    cachedEnemyComponents.Clear();
                return;
            }

            activeEnemyIds.Clear();
            foreach (GameObject enemyObj in activeEnemies)
            {
                if (enemyObj == null)
                    continue;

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

                EnemyMotor motor = cached.Motor;
                if (motor == null || !motor.isActiveAndEnabled)
                    continue;

                int id = motor.GetInstanceID();
                activeEnemyIds.Add(id);
                bool curHostile = motor.IsHostile;

                EnemyEntity enemy = cached.Behaviour?.Entity as EnemyEntity;

                if (curHostile && enemy != null && enemy.CurrentHealth > 0 && CustomSkillAutoPacifySystem.HasRules)
                {
                    CustomSkillAutoPacifySystem.EvaluateNewlyAlertedEnemy(motor, enemy, id);
                    curHostile = motor.IsHostile;
                }

                if (trackedEnemyHostility.TryGetValue(id, out bool prevHostile) && prevHostile && !curHostile)
                {
                    if (!autoPacifiedEnemyIds.Contains(id) &&
                        SkillEventTriggerSystem.HasAnyPacifyTriggers &&
                        enemy != null && enemy.CurrentHealth > 0)
                    {
                        FireEnemyPacifiedEvents(id, enemy);
                    }
                }

                trackedEnemyHostility[id] = curHostile;
            }

            if (trackedEnemyHostility.Count > activeEnemyIds.Count)
            {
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

            if (cachedEnemyComponents.Count > activeEnemyIds.Count + 16)
            {
                staleEnemyIds.Clear();
                foreach (var kvp in cachedEnemyComponents)
                {
                    if (kvp.Value.Motor == null)
                        staleEnemyIds.Add(kvp.Key);
                }
                for (int i = 0; i < staleEnemyIds.Count; i++)
                {
                    cachedEnemyComponents.Remove(staleEnemyIds[i]);
                }
            }
        }



        private static void FireEnemyPacifiedEvents(int instanceId, EnemyEntity enemy)
        {
            CustomSkillFrameworkMod.LogTrace($"Enemy pacified: instanceId={instanceId}, type={(MobileTypes)enemy.MobileEnemy.ID}, group={enemy.GetEnemyGroup()}");
            SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_ENEMY_PACIFIED, 1);

            DFCareer.EnemyGroups group = enemy.GetEnemyGroup();
            SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_ENEMY_PACIFIED}:{group}", 1);

            MobileTypes mobileType = (MobileTypes)enemy.MobileEnemy.ID;
            SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_ENEMY_PACIFIED}Type:{mobileType}", 1);
            SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_ENEMY_PACIFIED}Id:{enemy.MobileEnemy.ID}", 1);

            string localizedName = TextManager.Instance.GetLocalizedEnemyName(enemy.MobileEnemy.ID);
            if (!string.IsNullOrWhiteSpace(localizedName))
                SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_ENEMY_PACIFIED}Name:{localizedName}", 1);

            if (!string.IsNullOrWhiteSpace(enemy.Name) &&
                !string.Equals(enemy.Name, localizedName, StringComparison.OrdinalIgnoreCase))
            {
                SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_ENEMY_PACIFIED}Name:{enemy.Name}", 1);
            }
        }

        private static void HandleEnemyDeath(object sender, EventArgs e)
        {
            if (!(sender is Component comp))
                return;

            DaggerfallEntityBehaviour behaviour = null;
            int objId = comp.gameObject != null ? comp.gameObject.GetInstanceID() : 0;
            if (objId != 0 && cachedEnemyComponents.TryGetValue(objId, out CachedEnemyComponents cached) && cached.Behaviour != null)
            {
                behaviour = cached.Behaviour;
            }
            else
            {
                behaviour = comp.GetComponent<DaggerfallEntityBehaviour>();
            }

            if (!(behaviour?.Entity is EnemyEntity enemy))
                return;

            if (!CombatAttributionTracker.IsPlayerAttributedKill(behaviour, enemy))
            {
                CustomSkillFrameworkMod.LogTrace($"CombatAndEnemyEventTracker.HandleEnemyDeath: early exit (non-player kill: '{enemy.Name}', type={(MobileTypes)enemy.MobileEnemy.ID}).");
                return;
            }

            CustomSkillFrameworkMod.LogTrace($"CombatAndEnemyEventTracker.HandleEnemyDeath: player-attributed kill '{enemy.Name}' (type={(MobileTypes)enemy.MobileEnemy.ID}, group={enemy.GetEnemyGroup()}).");
            SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_ENEMY_KILLED, 1);

            DFCareer.EnemyGroups group = enemy.GetEnemyGroup();
            SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_ENEMY_KILLED}:{group}", 1);

            MobileTypes mobileType = (MobileTypes)enemy.MobileEnemy.ID;
            SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_ENEMY_KILLED}Type:{mobileType}", 1);
            SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_ENEMY_KILLED}Id:{enemy.MobileEnemy.ID}", 1);

            string localizedName = TextManager.Instance.GetLocalizedEnemyName(enemy.MobileEnemy.ID);
            if (!string.IsNullOrWhiteSpace(localizedName))
                SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_ENEMY_KILLED}Name:{localizedName}", 1);

            if (!string.IsNullOrWhiteSpace(enemy.Name) &&
                !string.Equals(enemy.Name, localizedName, StringComparison.OrdinalIgnoreCase))
            {
                SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_ENEMY_KILLED}Name:{enemy.Name}", 1);
            }

            string killingMaterialId = CustomMaterialHitEffects.ConsumeKillingMaterialIdForEnemy(behaviour.GetInstanceID());
            if (!string.IsNullOrEmpty(killingMaterialId))
            {
                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_MATERIAL_KILL, 1);
                SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_MATERIAL_KILL}:{killingMaterialId}", 1);
            }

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
                if (missile == null)
                    continue;
                bool impactDetected = missileImpactDetectedField != null && (bool)missileImpactDetectedField.GetValue(missile);
                bool impactAssigned = missileImpactAssignedField != null && (bool)missileImpactAssignedField.GetValue(missile);
                if (!impactDetected || impactAssigned)
                    continue;
                if (missile.Caster != playerBehaviour)
                    continue;
                playerImpactCount++;
                DaggerfallEntityBehaviour[] targets = missile.Targets;
                if (targets != null)
                {
                    for (int t = 0; t < targets.Length; t++)
                    {
                        if (targets[t] != null && targets[t] != playerBehaviour)
                            CombatAttributionTracker.RecordPlayerHitOnEnemy(targets[t]);
                    }
                }
            }
            if (playerImpactCount > 0)
            {
                SkillEventTriggerSystem.FireEvent("OnMissileImpact", (short)Mathf.Clamp(playerImpactCount, 1, short.MaxValue));
            }
        }
    }
}