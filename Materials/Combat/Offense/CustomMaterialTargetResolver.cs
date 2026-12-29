using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Resolves signed offensive and defensive modifier totals from target-keyed material
    /// dictionaries (summing specific creature ID/name entries alongside matching creature group
    /// entries), while delegating target predicates to <see cref="CustomMaterialTargetMatcher"/>.
    /// </summary>
    /// <seealso cref="CustomMaterialTargetMatcher"/>
    /// <seealso cref="EntityTargetClassificationHelper"/>
    internal static class CustomMaterialTargetResolver
    {
        /// <summary>
        /// Determines whether a weapon made of <paramref name="mat"/> can bypass
        /// <paramref name="target"/>'s <see cref="DaggerfallEntity.MinMetalToHit"/> immunity.
        /// </summary>
        public static bool CanMaterialHitTarget(CustomMaterialDefinition mat, DaggerfallEntity target)
        {
            return CustomMaterialTargetMatcher.CanMaterialHitTarget(mat, target);
        }

        /// <summary>
        /// Evaluates <paramref name="dict"/> against , summing any matching
        /// creature-specific modifier (by mobile ID, enum name, or localized/raw name) with all
        /// applicable creature group modifiers (<see cref="DFCareer.EnemyGroups"/>, Atronachs, Fey,
        /// or player Humanoid/Undead state).
        /// </summary>
        /// <param name="dict">Target-keyed signed modifier dictionary.</param>
        /// The target or attacker <see cref="DaggerfallEntity"/>.</param>
        /// <returns>The summed signed modifier value, or <c>0</c> if none matched.</returns>
        public static int ResolveTargetDictionaryValue(Dictionary<string, int> dict, DaggerfallEntity entity)
        {
            if (dict == null || dict.Count == 0 || entity == null)
                return 0;

            if (entity is EnemyEntity enemy)
                return ResolveEnemyTargetValue(dict, enemy);

            if (entity is PlayerEntity)
            {
                string groupKey = EntityTargetClassificationHelper.ResolvePlayerTargetGroupKey();
                return dict.TryGetValue(groupKey, out int byPlayerGroup) ? byPlayerGroup : 0;
            }

            return 0;
        }

        /// <summary>
        /// Checks whether  matches <paramref name="targetKey"/> by numeric
        /// mobile ID, <see cref="MobileTypes"/> enum name, localized/raw entity name, or creature group.
        /// </summary>
        public static bool MatchesTargetKey(DaggerfallEntity entity, string targetKey)
        {
            return CustomMaterialTargetMatcher.MatchesTargetKey(entity, targetKey);
        }

        /// <summary>
        /// Sums creature-specific and creature-group dictionary entries matching <paramref name="enemy"/>.
        /// </summary>
        private static int ResolveEnemyTargetValue(Dictionary<string, int> dict, EnemyEntity enemy)
        {
            int mobileId = enemy.MobileEnemy.ID;
            string idStr = EntityTargetClassificationHelper.GetCachedMobileIdString(mobileId);
            string enumStr = EntityTargetClassificationHelper.GetCachedMobileTypeName(mobileId);

            int total = ResolveEnemyIdentityBonus(dict, enemy, mobileId, idStr, enumStr);

            DFCareer.EnemyGroups group = EntityTargetClassificationHelper.GetEffectiveEnemyGroup(enemy);
            if (dict.TryGetValue(EntityTargetClassificationHelper.GetCachedEnemyGroupName(group), out int byGroup))
                total += byGroup;
            else if (group == DFCareer.EnemyGroups.Animals && dict.TryGetValue(MonsterGroupNames.ANIMAL, out int byAnimalSingular))
                total += byAnimalSingular;

            if (group == DFCareer.EnemyGroups.None &&
                EntityTargetClassificationHelper.IsAtronach(enemy.CareerIndex) &&
                dict.TryGetValue(MonsterGroupNames.ATRONACHS, out int byAtronach))
            {
                total += byAtronach;
            }

            if (EntityTargetClassificationHelper.IsFey(enemy.CareerIndex) &&
                dict.TryGetValue(MonsterGroupNames.FEY, out int byFey))
            {
                total += byFey;
            }

            return total;
        }

        /// <summary>
        /// Resolves creature-specific entries in <paramref name="dict"/> by numeric ID, enum name,
        /// and distinct localized or raw display name without double-counting identical strings.
        /// </summary>
        private static int ResolveEnemyIdentityBonus(
            Dictionary<string, int> dict,
            EnemyEntity enemy,
            int mobileId,
            string idStr,
            string enumStr)
        {
            int total = 0;
            if (dict.TryGetValue(idStr, out int byNumId))
                total += byNumId;
            else if (dict.TryGetValue(enumStr, out int byEnumName))
                total += byEnumName;

            string trimmedLoc = EntityTargetClassificationHelper.GetCachedLocalizedEnemyName(mobileId);
            string trimmedRaw = !string.IsNullOrWhiteSpace(enemy.Name) ? enemy.Name.Trim() : null;

            if (trimmedLoc != null &&
                !string.Equals(trimmedLoc, enumStr, StringComparison.OrdinalIgnoreCase) &&
                dict.TryGetValue(trimmedLoc, out int byLocName))
            {
                total += byLocName;
            }
            else if (trimmedRaw != null &&
                     !string.Equals(trimmedRaw, enumStr, StringComparison.OrdinalIgnoreCase) &&
                     dict.TryGetValue(trimmedRaw, out int byRawName))
            {
                total += byRawName;
            }

            return total;
        }
    }
}
