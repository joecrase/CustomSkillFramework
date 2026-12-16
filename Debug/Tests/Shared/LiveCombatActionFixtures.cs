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
    /// Live entity spawning, AC normalization, physical swing execution, and multi-target
    /// spell casting helpers shared across live combat, magic, and physics suites (<c>Suites 12–14</c>).
    /// </summary>
    internal static partial class LiveCombatTestFixtures
    {
        /// <summary>
        /// Instantiates a live DFU enemy prefab via <see cref="GameObjectHelper.CreateEnemy"/>,
        /// disables AI motor/senses for deterministic positioning, and sets metal tier and HP.
        /// </summary>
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
            MobileGender gender = entityType == EntityTypes.EnemyClass ? MobileGender.Male : MobileGender.Unspecified;
            GameObject go = GameObjectHelper.CreateEnemy(name, mobileType, position, gender, GameObjectHelper.GetBestParent(), MobileReactions.Hostile);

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
        /// Enables <see cref="EnemySenses"/> on <paramref name="enemyGo"/> and assigns
        /// <paramref name="attacker"/> as its active target so DFU's <c>WeaponManager</c>
        /// never treats the enemy as unaware and applies a random <c>3x</c> backstab multiplier.
        /// </summary>
        internal static void SetEnemyAwareOfAttacker(GameObject enemyGo, DaggerfallEntityBehaviour attacker)
        {
            if (enemyGo == null)
                return;
            EnemySenses senses = enemyGo.GetComponent<EnemySenses>();
            if (senses != null)
            {
                senses.enabled = true;
                senses.Target = attacker;
            }
        }

        /// <summary>
        /// Sets every body-part armor slot on  to permissive AC (<c>100</c>).
        /// </summary>
        internal static void SetPermissiveHitAc(DaggerfallEntity entity)
        {
            SetUniformArmorValues(entity, 100);
        }

        /// <summary>
        /// Sets every body-part armor slot on  to <paramref name="acValue"/>.
        /// </summary>
        internal static void SetUniformArmorValues(DaggerfallEntity entity, sbyte acValue)
        {
            if (entity?.ArmorValues == null)
                return;
            for (int i = 0; i != entity.ArmorValues.Length; i++)
                entity.ArmorValues[i] = acValue;
        }

        /// <summary>
        /// Executes a live melee or bow swing from <paramref name="attacker"/> against <paramref name="targetBehaviour"/>,
        /// retrying up to 35 times until a non-zero hit lands.
        /// </summary>
        internal static int ExecuteLiveSwing(
            DaggerfallEntity attacker,
            DaggerfallEntityBehaviour targetBehaviour,
            DaggerfallUnityItem weapon,
            bool isBackstab = false,
            int weaponAnimTime = 1000)
        {
            if (attacker == null || targetBehaviour?.Entity == null)
                return 0;

            if (!isBackstab &&
                attacker == GameManager.Instance?.PlayerEntity &&
                GameManager.Instance?.WeaponManager != null &&
                targetBehaviour.Entity is EnemyEntity)
            {
                CombatAttributionTracker.RecordPlayerHitOnEnemy(targetBehaviour);
                bool isBow = weapon != null && (weapon.TemplateIndex == (int)Weapons.Short_Bow || weapon.TemplateIndex == (int)Weapons.Long_Bow);
                int hpBefore = targetBehaviour.Entity.CurrentHealth;
                // Allow up to 80 swings so even DFU's 5% minimum hit-chance floor reliably lands a strike
                for (int attempt = 0; attempt != 80; attempt++)
                {
                    GameManager.Instance.WeaponManager.WeaponDamage(
                        weapon, isBow, false, targetBehaviour.transform, targetBehaviour.transform.position, Vector3.forward);
                    int dealt = hpBefore - targetBehaviour.Entity.CurrentHealth;
                    if (dealt > 0)
                        return dealt;
                }
                return 0;
            }

            // Allow up to 80 swings so even DFU's 5% minimum hit-chance floor reliably lands a strike
            int dmg = 0;
            for (int attempt = 0; attempt != 80 && dmg <= 0; attempt++)
            {
                dmg = FormulaHelper.CalculateAttackDamage(attacker, targetBehaviour.Entity, isBackstab, weaponAnimTime, weapon);
                if (dmg > 0)
                {
                    targetBehaviour.Entity.DecreaseHealth(dmg);
                    break;
                }
            }
            return dmg;
        }

        /// <summary>
        /// Builds a deterministic, level-invariant <see cref="EffectBundleSettings"/> spell bundle and assigns it
        /// across all entities matching <paramref name="targetType"/> and <paramref name="explosionRadius"/>.
        /// </summary>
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
            // Use 1 (not 0) so DFU's GetEffectComponentCosts/SetDuration never divide by zero,
            // while integer division (casterLevel / 1 == 0) keeps magnitude & duration level-invariant
            var settings = new EffectSettings
            {
                MagnitudeBaseMin = fixedMagnitude,
                MagnitudeBaseMax = fixedMagnitude,
                MagnitudePerLevel = 1,
                DurationBase = durationRounds,
                DurationPerLevel = 1,
                ChanceBase = 100,
                ChancePerLevel = 1
            };

            var bundleSettings = new EffectBundleSettings
            {
                Version = EntityEffectBroker.CurrentSpellVersion,
                Name = CustomSkillTestConstants.LIVE_TEST_SPELL_NAME,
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

            DaggerfallEntityBehaviour[] allBehaviours = Object.FindObjectsOfType<DaggerfallEntityBehaviour>();
            for (int b = 0; b != allBehaviours.Length; b++)
            {
                DaggerfallEntityBehaviour beh = allBehaviours[b];
                if (beh == null || (targetType == TargetTypes.AreaAroundCaster && beh == casterBehaviour))
                    continue;
                if (Vector3.Distance(center, beh.transform.position) <= explosionRadius && !targets.Contains(beh))
                    targets.Add(beh);
            }
            return targets;
        }
    }
}
