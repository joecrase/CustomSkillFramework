using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Concise one-liner enemy-spawning and spell-casting shortcuts over
    /// <see cref="LiveEnemySpawnRequest"/> and <see cref="LiveSpellCastRequest"/>
    /// to keep live test suites (<c>Suites 12–14</c>) readable and compact.
    /// </summary>
    internal static partial class LiveCombatTestFixtures
    {
        /// <summary>
        /// Spawns a hostile <see cref="EntityTypes.EnemyClass"/> NPC using <see cref="LiveEnemySpawnRequest"/>.
        /// </summary>
        internal static GameObject SpawnEnemyClass(
            string name,
            MobileTypes mobileType,
            int maxHealth,
            Vector3 position,
            out DaggerfallEntityBehaviour behaviour,
            out EnemyEntity enemy,
            WeaponMaterialTypes minMetal = WeaponMaterialTypes.Iron)
        {
            return CreateLiveEnemy(
                new LiveEnemySpawnRequest
                {
                    Name = name,
                    MobileType = mobileType,
                    EntityType = EntityTypes.EnemyClass,
                    MinMetal = minMetal,
                    MaxHealth = maxHealth,
                    Position = position
                },
                out behaviour,
                out enemy);
        }

        /// <summary>
        /// Spawns a hostile <see cref="EntityTypes.EnemyMonster"/> creature using <see cref="LiveEnemySpawnRequest"/>.
        /// </summary>
        internal static GameObject SpawnEnemyMonster(
            string name,
            MobileTypes mobileType,
            int maxHealth,
            Vector3 position,
            out DaggerfallEntityBehaviour behaviour,
            out EnemyEntity enemy,
            WeaponMaterialTypes minMetal = WeaponMaterialTypes.Iron)
        {
            return CreateLiveEnemy(
                new LiveEnemySpawnRequest
                {
                    Name = name,
                    MobileType = mobileType,
                    EntityType = EntityTypes.EnemyMonster,
                    MinMetal = minMetal,
                    MaxHealth = maxHealth,
                    Position = position
                },
                out behaviour,
                out enemy);
        }

        /// <summary>
        /// Casts a deterministic <see cref="TargetTypes.ByTouch"/> spell onto <paramref name="target"/>.
        /// </summary>
        internal static int CastTouchSpell(
            DaggerfallEntityBehaviour caster,
            DaggerfallEntityBehaviour target,
            ElementTypes element,
            string effectKey,
            int magnitude,
            int durationRounds = 1)
        {
            return CastLiveSpellByTargetType(new LiveSpellCastRequest
            {
                CasterBehaviour = caster,
                PrimaryTarget = target,
                TargetType = TargetTypes.ByTouch,
                Element = element,
                EffectKey = effectKey,
                FixedMagnitude = magnitude,
                DurationRounds = durationRounds
            });
        }

        /// <summary>
        /// Casts a deterministic <see cref="TargetTypes.CasterOnly"/> self-buff or self-cure spell.
        /// </summary>
        internal static int CastSelfSpell(
            DaggerfallEntityBehaviour caster,
            string effectKey,
            int magnitude,
            int durationRounds = 1,
            ElementTypes element = ElementTypes.Magic)
        {
            return CastLiveSpellByTargetType(new LiveSpellCastRequest
            {
                CasterBehaviour = caster,
                PrimaryTarget = caster,
                TargetType = TargetTypes.CasterOnly,
                Element = element,
                EffectKey = effectKey,
                FixedMagnitude = magnitude,
                DurationRounds = durationRounds
            });
        }

        /// <summary>
        /// Casts a deterministic <see cref="TargetTypes.SingleTargetAtRange"/> spell onto <paramref name="target"/>.
        /// </summary>
        internal static int CastRangedSpell(
            DaggerfallEntityBehaviour caster,
            DaggerfallEntityBehaviour target,
            ElementTypes element,
            string effectKey,
            int magnitude,
            int durationRounds = 1)
        {
            return CastLiveSpellByTargetType(new LiveSpellCastRequest
            {
                CasterBehaviour = caster,
                PrimaryTarget = target,
                TargetType = TargetTypes.SingleTargetAtRange,
                Element = element,
                EffectKey = effectKey,
                FixedMagnitude = magnitude,
                DurationRounds = durationRounds
            });
        }

        /// <summary>
        /// Casts a deterministic <see cref="TargetTypes.AreaAtRange"/> or <see cref="TargetTypes.AreaAroundCaster"/> spell.
        /// </summary>
        internal static int CastAreaSpell(
            DaggerfallEntityBehaviour caster,
            DaggerfallEntityBehaviour primaryTarget,
            TargetTypes areaType,
            ElementTypes element,
            string effectKey,
            int magnitude,
            int durationRounds = 1)
        {
            return CastLiveSpellByTargetType(new LiveSpellCastRequest
            {
                CasterBehaviour = caster,
                PrimaryTarget = primaryTarget,
                TargetType = areaType,
                Element = element,
                EffectKey = effectKey,
                FixedMagnitude = magnitude,
                DurationRounds = durationRounds
            });
        }
    }
}
