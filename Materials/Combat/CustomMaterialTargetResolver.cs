using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    internal static class CustomMaterialTargetResolver
    {
        private static readonly Dictionary<int, string> localizedEnemyNameCache =
            new Dictionary<int, string>();

        private static readonly Dictionary<int, string> mobileTypeNameCache =
            new Dictionary<int, string>();

        private static readonly Dictionary<DFCareer.EnemyGroups, string> enemyGroupNameCache =
            new Dictionary<DFCareer.EnemyGroups, string>();

        private static readonly string undeadGroupKey = DFCareer.EnemyGroups.Undead.ToString();
        private static readonly string humanoidGroupKey = DFCareer.EnemyGroups.Humanoid.ToString();

        private static string GetCachedMobileTypeName(int mobileId)
        {
            if (!mobileTypeNameCache.TryGetValue(mobileId, out string name))
            {
                name = ((MobileTypes)mobileId).ToString();
                mobileTypeNameCache[mobileId] = name;
            }
            return name;
        }

        private static string GetCachedEnemyGroupName(DFCareer.EnemyGroups group)
        {
            if (!enemyGroupNameCache.TryGetValue(group, out string name))
            {
                name = group.ToString();
                enemyGroupNameCache[group] = name;
            }
            return name;
        }


        public static bool CanMaterialHitTarget(CustomMaterialDefinition mat, DaggerfallEntity target)
        {
            if (mat == null || target == null)
                return true;
            if (mat.IgnoreMaterialCheck)
                return true;

            WeaponMaterialTypes requiredTier = target.MinMetalToHit;
            if (requiredTier <= mat.EquivalentTier)
                return true;

            if (mat.CanHitTiers != null && mat.CanHitTiers.Contains(requiredTier))
                return true;

            if (mat.CanHitTargets != null && mat.CanHitTargets.Count > 0)
            {
                for (int i = 0; i < mat.CanHitTargets.Count; i++)
                {
                    if (MatchesTargetKey(target, mat.CanHitTargets[i]))
                        return true;
                }
            }
            return false;
        }

        private static string GetCachedLocalizedEnemyName(int mobileId)
        {
            if (localizedEnemyNameCache.TryGetValue(mobileId, out string cached))
                return cached;

            string trimmed = null;
            try
            {
                string raw = TextManager.Instance?.GetLocalizedEnemyName(mobileId);
                if (!string.IsNullOrWhiteSpace(raw))
                    trimmed = raw.Trim();
            }
            catch
            {
            }

            localizedEnemyNameCache[mobileId] = trimmed;
            return trimmed;
        }

        public static int ResolveTargetDictionaryValue(Dictionary<string, int> dict, DaggerfallEntity entity)
        {
            if (dict == null || dict.Count == 0 || entity == null)
                return 0;

            int total = 0;
            if (entity is EnemyEntity enemy)
            {
                int mobileId = enemy.MobileEnemy.ID;
                string idStr = mobileId.ToString();
                string enumStr = GetCachedMobileTypeName(mobileId);

                if (dict.TryGetValue(idStr, out int byNumId))
                    total += byNumId;
                else if (dict.TryGetValue(enumStr, out int byEnumName))
                    total += byEnumName;

                string trimmedLoc = GetCachedLocalizedEnemyName(mobileId);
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

                DFCareer.EnemyGroups group = enemy.EntityType == EntityTypes.EnemyClass
                    ? DFCareer.EnemyGroups.Humanoid
                    : enemy.GetEnemyGroup();
                if (dict.TryGetValue(GetCachedEnemyGroupName(group), out int byGroup))
                    total += byGroup;
                else if (group == DFCareer.EnemyGroups.Animals && dict.TryGetValue(MonsterGroupNames.ANIMAL, out int byAnimalSingular))
                    total += byAnimalSingular;

                if (group == DFCareer.EnemyGroups.None && IsAtronach(enemy.CareerIndex) && dict.TryGetValue(MonsterGroupNames.ATRONACHS, out int byAtronach))
                    total += byAtronach;

                if (IsFey(enemy.CareerIndex) && dict.TryGetValue(MonsterGroupNames.FEY, out int byFey))
                    total += byFey;
            }
            else if (entity is PlayerEntity)
            {
                bool isVampire = false;
                try
                {
                    isVampire = GameManager.Instance?.PlayerEffectManager?.HasVampirism() ?? false;
                }
                catch
                {
                }

                string groupKey = isVampire ? undeadGroupKey : humanoidGroupKey;
                if (dict.TryGetValue(groupKey, out int byPlayerGroup))
                    total += byPlayerGroup;
            }


            return total;
        }

        public static bool MatchesTargetKey(DaggerfallEntity entity, string targetKey)
        {
            if (entity == null || string.IsNullOrWhiteSpace(targetKey))
                return false;

            string key = targetKey.Trim();
            if (entity is EnemyEntity enemy)
            {
                int mobileId = enemy.MobileEnemy.ID;
                if (int.TryParse(key, out int parsedId) && parsedId == mobileId)
                    return true;

                if (string.Equals(GetCachedMobileTypeName(mobileId), key, StringComparison.OrdinalIgnoreCase))
                    return true;

                string localizedName = GetCachedLocalizedEnemyName(mobileId);
                if (localizedName != null &&
                    string.Equals(localizedName, key, StringComparison.OrdinalIgnoreCase))
                    return true;

                if (!string.IsNullOrWhiteSpace(enemy.Name) &&
                    string.Equals(enemy.Name.Trim(), key, StringComparison.OrdinalIgnoreCase))
                    return true;

                DFCareer.EnemyGroups group = enemy.EntityType == EntityTypes.EnemyClass
                    ? DFCareer.EnemyGroups.Humanoid
                    : enemy.GetEnemyGroup();
                if (string.Equals(GetCachedEnemyGroupName(group), key, StringComparison.OrdinalIgnoreCase))
                    return true;
                if (group == DFCareer.EnemyGroups.Animals && string.Equals(key, MonsterGroupNames.ANIMAL, StringComparison.OrdinalIgnoreCase))
                    return true;

                if (string.Equals(key, MonsterGroupNames.ATRONACHS, StringComparison.OrdinalIgnoreCase) && IsAtronach(enemy.CareerIndex))
                    return true;

                if (string.Equals(key, MonsterGroupNames.FEY, StringComparison.OrdinalIgnoreCase) && IsFey(enemy.CareerIndex))
                    return true;

            }
            else if (entity is PlayerEntity)
            {
                bool isVampire = false;
                try
                {
                    isVampire = GameManager.Instance?.PlayerEffectManager?.HasVampirism() ?? false;
                }
                catch
                {
                }

                string groupKey = isVampire ? undeadGroupKey : humanoidGroupKey;
                if (string.Equals(groupKey, key, StringComparison.OrdinalIgnoreCase))
                    return true;
            }


            return false;
        }

        private static bool IsAtronach(int careerIndex)
        {
            return careerIndex == (int)MonsterCareers.FireAtronach ||
                   careerIndex == (int)MonsterCareers.IronAtronach ||
                   careerIndex == (int)MonsterCareers.FleshAtronach ||
                   careerIndex == (int)MonsterCareers.IceAtronach;
        }

        private static bool IsFey(int careerIndex)
        {
            return careerIndex == (int)MonsterCareers.Imp ||
                   careerIndex == (int)MonsterCareers.Spriggan ||
                   careerIndex == (int)MonsterCareers.Nymph;
        }
    }
}
