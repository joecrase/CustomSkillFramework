using System;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Evaluates target-penetration eligibility (<see cref="CustomMaterialDefinition.IgnoreMaterialCheck"/>,
    /// <see cref="CustomMaterialDefinition.CanHitTiers"/>, <see cref="CustomMaterialDefinition.CanHitTargets"/>)
    /// and case-insensitive target key matching against <see cref="EnemyEntity"/> and <see cref="PlayerEntity"/> instances.
    /// </summary>
    /// <seealso cref="CustomMaterialTargetResolver"/>
    /// <seealso cref="EntityTargetClassificationHelper"/>
    internal static class CustomMaterialTargetMatcher
    {
        /// <summary>
        /// Determines whether a weapon made of <paramref name="mat"/> can bypass
        /// <paramref name="target"/>'s <see cref="DaggerfallEntity.MinMetalToHit"/> immunity.
        /// </summary>
        /// <param name="mat">The striking weapon's custom material definition.</param>
        /// <param name="target">The defending <see cref="DaggerfallEntity"/>.</param>
        /// <returns><see langword="true"/> if the weapon can damage <paramref name="target"/>; otherwise, <see langword="false"/>.</returns>
        public static bool CanMaterialHitTarget(CustomMaterialDefinition mat, DaggerfallEntity target)
        {
            if (mat == null || target == null || mat.IgnoreMaterialCheck)
                return true;

            WeaponMaterialTypes requiredTier = target.MinMetalToHit;
            if (requiredTier <= mat.EquivalentTier)
                return true;

            if (mat.CanHitTiers != null && mat.CanHitTiers.Contains(requiredTier))
                return true;

            if (mat.CanHitTargets != null)
            {
                for (int i = 0; i < mat.CanHitTargets.Count; i++)
                {
                    if (MatchesTargetKey(target, mat.CanHitTargets[i]))
                        return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Checks whether  matches <paramref name="targetKey"/> by numeric
        /// mobile ID, <see cref="MobileTypes"/> enum name, localized/raw entity name, or creature group.
        /// </summary>
        /// The entity to evaluate.</param>
        /// <param name="targetKey">A creature ID, name, or group tag.</param>
        /// <returns><see langword="true"/> if  matches <paramref name="targetKey"/>; otherwise, <see langword="false"/>.</returns>
        public static bool MatchesTargetKey(DaggerfallEntity entity, string targetKey)
        {
            if (entity == null || string.IsNullOrWhiteSpace(targetKey))
                return false;

            string key = targetKey.Trim();
            if (entity is EnemyEntity enemy)
                return MatchesEnemyTargetKey(enemy, key);

            if (entity is PlayerEntity)
                return string.Equals(EntityTargetClassificationHelper.ResolvePlayerTargetGroupKey(), key, StringComparison.OrdinalIgnoreCase);

            return false;
        }

        /// <summary>
        /// Evaluates identity and group predicates for an <see cref="EnemyEntity"/> against a trimmed <paramref name="key"/>.
        /// </summary>
        private static bool MatchesEnemyTargetKey(EnemyEntity enemy, string key)
        {
            int mobileId = enemy.MobileEnemy.ID;
            if (int.TryParse(key, out int parsedId) && parsedId == mobileId)
                return true;

            if (string.Equals(EntityTargetClassificationHelper.GetCachedMobileTypeName(mobileId), key, StringComparison.OrdinalIgnoreCase))
                return true;

            string localizedName = EntityTargetClassificationHelper.GetCachedLocalizedEnemyName(mobileId);
            if (localizedName != null && string.Equals(localizedName, key, StringComparison.OrdinalIgnoreCase))
                return true;

            if (!string.IsNullOrWhiteSpace(enemy.Name) && string.Equals(enemy.Name.Trim(), key, StringComparison.OrdinalIgnoreCase))
                return true;

            return MatchesEnemyGroupKey(enemy, key);
        }

        /// <summary>
        /// Checks whether <paramref name="enemy"/> belongs to the creature group named by <paramref name="key"/>
        /// (including <c>"Animal"</c> singular alias, <c>"Atronachs"</c>, and <c>"Fey"</c>).
        /// </summary>
        private static bool MatchesEnemyGroupKey(EnemyEntity enemy, string key)
        {
            DFCareer.EnemyGroups group = EntityTargetClassificationHelper.GetEffectiveEnemyGroup(enemy);
            if (string.Equals(EntityTargetClassificationHelper.GetCachedEnemyGroupName(group), key, StringComparison.OrdinalIgnoreCase))
                return true;

            if (group == DFCareer.EnemyGroups.Animals && string.Equals(key, MonsterGroupNames.ANIMAL, StringComparison.OrdinalIgnoreCase))
                return true;

            if (string.Equals(key, MonsterGroupNames.ATRONACHS, StringComparison.OrdinalIgnoreCase) &&
                EntityTargetClassificationHelper.IsAtronach(enemy.CareerIndex))
            {
                return true;
            }

            return string.Equals(key, MonsterGroupNames.FEY, StringComparison.OrdinalIgnoreCase) &&
                   EntityTargetClassificationHelper.IsFey(enemy.CareerIndex);
        }
    }
}
