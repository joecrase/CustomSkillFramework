using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Utility;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Live entity spawning, physical attack execution, and multi-target spell casting helpers
    /// for Suite 12 live combat and magic verification tests.
    /// </summary>
    internal static partial class Suite12_CombatTestFixtures
    {
        /// <summary>
        /// Instantiates a live Daggerfall Unity enemy prefab via <see cref="GameObjectHelper.CreateEnemy"/>,
        /// disables AI motor/senses so the enemy remains stationary during deterministic test assertions,
        /// and configures its metal requirement and health pool.
        /// </summary>
        /// <param name="name">GameObject name assigned to the spawned enemy.</param>
        /// <param name="mobileType">DFU <see cref="MobileTypes"/> archetype to instantiate.</param>
        /// Whether the enemy is <see cref="EntityTypes.EnemyMonster"/> or <see cref="EntityTypes.EnemyClass"/>.</param>
        /// <param name="minMetal">Minimum <see cref="WeaponMaterialTypes"/> required to harm this enemy.</param>
        /// <param name="maxHealth">Initial <see cref="DaggerfallEntity.MaxHealth"/> and <see cref="DaggerfallEntity.CurrentHealth"/>.</param>
        /// <param name="position">World-space spawn coordinates.</param>
        /// <param name="behaviour">Receives the enabled <see cref="DaggerfallEntityBehaviour"/> attached to the enemy.</param>
        /// <param name="enemy">Receives the initialized <see cref="EnemyEntity"/> instance.</param>
        /// <returns>The instantiated enemy <see cref="GameObject"/> (caller must destroy in <c>finally</c>).</returns>
        internal static GameObject CreateLiveEnemy(
            string name,
            MobileTypes mobileType,
            EntityTypes entityType,
            WeaponMaterialTypes minMetal,
            int maxHealth,
            Vector3 position,
            out DaggerfallEntityBehaviour behaviour,
            out EnemyEntity enemy)
        {
            // Spawn an authentic DFU enemy prefab via GameObjectHelper.CreateEnemy.
            MobileGender gender = entityType == EntityTypes.EnemyClass ? MobileGender.Male : MobileGender.Unspecified;
            GameObject go = GameObjectHelper.CreateEnemy(name, mobileType, position, gender, GameObjectHelper.GetBestParent(), MobileReactions.Hostile);

            // Pause AI locomotion/aggro during deterministic assertions while keeping all real components intact.
            EnemyMotor motor = go.GetComponent<EnemyMotor>();
            if (motor != null)
                motor.enabled = false;
            EnemySenses senses = go.GetComponent<EnemySenses>();
            if (senses != null)
                senses.enabled = false;

            behaviour = go.GetComponent<DaggerfallEntityBehaviour>();
            if (behaviour != null)
                behaviour.enabled = true;
            enemy = behaviour.Entity as EnemyEntity;
            enemy.MinMetalToHit = minMetal;
            enemy.MaxHealth = maxHealth;
            enemy.CurrentHealth = maxHealth;
            return go;
        }

        /// <summary>
        /// Sets every body-part armor slot on  to permissive AC (<c>100</c>)
        /// so physical attack roll retries land reliably without random miss streaks.
        /// </summary>
        /// The target <see cref="DaggerfallEntity"/> whose armor values are adjusted.</param>
        internal static void SetPermissiveHitAc(DaggerfallEntity entity)
        {
            if (entity?.ArmorValues == null)
                return;
            for (int i = 0; i != entity.ArmorValues.Length; i++)
                entity.ArmorValues[i] = 100;
        }

        /// <summary>
        /// Executes a live melee or bow swing from <paramref name="attacker"/> against <paramref name="targetBehaviour"/>,
        /// retrying up to 35 times until a non-zero hit lands. Non-backstab player attacks route through DFU's
        /// live <see cref="WeaponManager.WeaponDamage"/> pipeline; backstabs and enemy attacks route through
        /// <see cref="FormulaHelper.CalculateAttackDamage"/> plus <see cref="DaggerfallEntityBehaviour.DamageHealthFromSource"/>.
        /// </summary>
        /// <param name="attacker">The attacking <see cref="DaggerfallEntity"/>.</param>
        /// <param name="targetBehaviour">The defending <see cref="DaggerfallEntityBehaviour"/>.</param>
        /// <param name="weapon">Equipped weapon item, or <c>null</c> for unarmed / natural monster attacks.</param>
        /// <param name="isBackstab">Whether the swing should be evaluated as a stealth backstab.</param>
        /// <param name="weaponAnimTime">Simulated swing animation duration in milliseconds.</param>
        /// <returns>The positive HP damage dealt on the first landing swing, or <c>0</c> if all 35 attempts missed.</returns>
        internal static int ExecuteLiveSwing(
            DaggerfallEntity attacker,
            DaggerfallEntityBehaviour targetBehaviour,
            DaggerfallUnityItem weapon,
            bool isBackstab = false,
            int weaponAnimTime = 1000)
        {
            if (attacker == null || targetBehaviour?.Entity == null)
                return 0;

            // Route Player attacks through the real DFU WeaponManager.WeaponDamage pipeline
            // (which executes CalculateAttackDamage, DamageEquipment, weapon enchantment strike payloads,
            // CustomMaterialHitEffects, DecreaseHealth, and HandleAttackFromSource -> OnMaterialKill).
            if (!isBackstab &&
                attacker == GameManager.Instance?.PlayerEntity &&
                GameManager.Instance?.WeaponManager != null &&
                targetBehaviour.Entity is EnemyEntity)
            {
                CombatAttributionTracker.RecordPlayerHitOnEnemy(targetBehaviour);
                bool isBow = weapon != null && (weapon.TemplateIndex == (int)Weapons.Short_Bow || weapon.TemplateIndex == (int)Weapons.Long_Bow);
                int hpBefore = targetBehaviour.Entity.CurrentHealth;
                for (int attempt = 0; attempt != 35; attempt++)
                {
                    GameManager.Instance.WeaponManager.WeaponDamage(
                        weapon,
                        isBow,
                        false,
                        targetBehaviour.transform,
                        targetBehaviour.transform.position,
                        Vector3.forward);

                    int dealt = hpBefore - targetBehaviour.Entity.CurrentHealth;
                    if (dealt > 0)
                        return dealt;
                }
                return 0;
            }

            // Backstabs, Enemy -> Player, and Enemy -> Enemy use FormulaHelper + DamageHealthFromSource + HandleAttackFromSource.
            int dmg = 0;
            for (int attempt = 0; attempt != 35 && dmg <= 0; attempt++)
            {
                dmg = FormulaHelper.CalculateAttackDamage(attacker, targetBehaviour.Entity, isBackstab, weaponAnimTime, weapon);
                if (dmg > 0)
                {
                    targetBehaviour.DamageHealthFromSource(attacker.EntityBehaviour, dmg, false, Vector3.zero);
                    targetBehaviour.HandleAttackFromSource(attacker.EntityBehaviour);
                    break;
                }
            }
            return dmg;
        }

        /// <summary>
        /// Builds a deterministic <see cref="EffectBundleSettings"/> spell bundle and assigns it
        /// across all entities matching <paramref name="targetType"/> and <paramref name="explosionRadius"/>.
        /// </summary>
        /// <param name="casterBehaviour">The casting <see cref="DaggerfallEntityBehaviour"/>.</param>
        /// <param name="primaryTarget">Primary target behaviour for touch, ranged single, or ranged AoE spells.</param>
        /// <param name="targetType">DFU <see cref="TargetTypes"/> delivery mode.</param>
        /// <param name="element">DFU <see cref="ElementTypes"/> school/element classification.</param>
        /// <param name="effectKey">Registered DFU effect key (e.g., <c>"Damage-Health"</c>).</param>
        /// <param name="fixedMagnitude">Deterministic fixed magnitude applied to min and max settings.</param>
        /// <param name="durationRounds">Duration in magic rounds.</param>
        /// <param name="explosionRadius">Radius in meters for <see cref="TargetTypes.AreaAtRange"/> and <see cref="TargetTypes.AreaAroundCaster"/>.</param>
        /// <returns>The number of distinct <see cref="DaggerfallEntityBehaviour"/> targets that received the spell bundle.</returns>
        internal static int CastLiveSpellByTargetType(
            DaggerfallEntityBehaviour casterBehaviour,
            DaggerfallEntityBehaviour primaryTarget,
            TargetTypes targetType,
            ElementTypes element,
            string effectKey,
            int fixedMagnitude,
            int durationRounds = 1,
            float explosionRadius = 4.0f)
        {
            var settings = new EffectSettings
            {
                MagnitudeBaseMin = fixedMagnitude,
                MagnitudeBaseMax = fixedMagnitude,
                MagnitudePlusMin = 0,
                MagnitudePlusMax = 0,
                MagnitudePerLevel = 1,
                DurationBase = durationRounds,
                DurationPlus = 0,
                DurationPerLevel = 1,
                ChanceBase = 100,
                ChancePlus = 0,
                ChancePerLevel = 1
            };

            var bundleSettings = new EffectBundleSettings
            {
                Version = EntityEffectBroker.CurrentSpellVersion,
                Name = CustomSkillTestConstants.SUITE12_TEST_SPELL_NAME,
                BundleType = BundleTypes.Spell,
                TargetType = targetType,
                ElementType = element,
                Effects = new EffectEntry[] { new EffectEntry(effectKey, settings) }
            };

            List<DaggerfallEntityBehaviour> targets = ResolveSpellTargets(casterBehaviour, primaryTarget, targetType, explosionRadius);
            AssignBundleFlags flags = element == ElementTypes.Magic
            ? (AssignBundleFlags.BypassChance | AssignBundleFlags.BypassSavingThrows)
            : AssignBundleFlags.BypassChance;
            foreach (DaggerfallEntityBehaviour tgt in targets)
            {
                var perTargetBundle = new EntityEffectBundle(bundleSettings, casterBehaviour);
                EntityEffectManager effMgr = (EntityEffectManager)tgt.GetComponent(typeof(EntityEffectManager));
                effMgr?.AssignBundle(perTargetBundle, flags);
            }
            return targets.Count;
        }
        /// <summary>
        /// Resolves all unique <see cref="DaggerfallEntityBehaviour"/> recipients for a test spell
        /// based on <paramref name="targetType"/> and <paramref name="explosionRadius"/>.
        /// </summary>
        private static List<DaggerfallEntityBehaviour> ResolveSpellTargets(
            DaggerfallEntityBehaviour casterBehaviour,
            DaggerfallEntityBehaviour primaryTarget,
            TargetTypes targetType,
            float explosionRadius)
        {
            var targets = new List<DaggerfallEntityBehaviour>();
            if (targetType == TargetTypes.CasterOnly)
            {
                if (casterBehaviour != null)
                    targets.Add(casterBehaviour);
                return targets;
            }
            if (targetType == TargetTypes.ByTouch || targetType == TargetTypes.SingleTargetAtRange)
            {
                if (primaryTarget != null)
                    targets.Add(primaryTarget);
                return targets;
            }
            if (targetType != TargetTypes.AreaAtRange && targetType != TargetTypes.AreaAroundCaster)
                return targets;
            Physics.SyncTransforms();
            Vector3 center = (targetType == TargetTypes.AreaAroundCaster && casterBehaviour != null)
            ? casterBehaviour.transform.position
            : (primaryTarget != null ? primaryTarget.transform.position : Vector3.zero);
            Collider[] overlaps = Physics.OverlapSphere(center, explosionRadius);
            foreach (Collider col in overlaps)
            {
                DaggerfallEntityBehaviour beh = (DaggerfallEntityBehaviour)col.GetComponent(typeof(DaggerfallEntityBehaviour));
                if (beh == null || (targetType == TargetTypes.AreaAroundCaster && beh == casterBehaviour))
                    continue;
                if (Vector3.Distance(center, beh.transform.position) <= explosionRadius && !targets.Contains(beh))
                    targets.Add(beh);
            }
            // Newly instantiated EnemyEntity CharacterControllers may not register in PhysX until a FixedUpdate step.
            DaggerfallEntityBehaviour[] allBehaviours = Object.FindObjectsOfType<DaggerfallEntityBehaviour>();
            for (int b = 0; b != allBehaviours.Length; b++)
            {
                DaggerfallEntityBehaviour beh = allBehaviours[b];
                if (beh == null || (targetType == TargetTypes.AreaAroundCaster && beh == casterBehaviour))
                    continue;
                if (Vector3.Distance(center, beh.transform.position) <= explosionRadius && !targets.Contains(beh))
                    targets.Add(beh);
            }

            if (targets.Count > 2)
            {
                var names = new List<string>(targets.Count);
                for (int t = 0; t != targets.Count; t++)
                    names.Add($"{targets[t].name}@{targets[t].transform.position}");
                Debug.LogWarning($"[12E-AoeTargets] center={center}, radius={explosionRadius}, targets=[{string.Join(", ", names)}]");
            }
            return targets;
        }
    }
}