using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    internal static class CustomMaterialCombatResolver
    {
        private struct DefenseMaterialAccumulator
        {
            public CustomMaterialDefinition Material;
            public int TotalValue;
            public int MaxPositive;
            public int MinNegative;
        }

        private struct PoisonDurationAccumulator
        {
            public CustomMaterialDefinition Material;
            public float Product;
            public float Extreme;
        }

        private static readonly Dictionary<int, string> localizedEnemyNameCache =
            new Dictionary<int, string>();

        private static readonly List<DaggerfallUnityItem> reusableEquippedItems =
            new List<DaggerfallUnityItem>(16);

        private static readonly HashSet<ulong> reusableSeenUids =
            new HashSet<ulong>();

        private static readonly List<DaggerfallUnityItem> reusableBodyPartItems =
            new List<DaggerfallUnityItem>(4);

        private static readonly Dictionary<string, DefenseMaterialAccumulator> reusableDefenseAccumulators =
            new Dictionary<string, DefenseMaterialAccumulator>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, PoisonDurationAccumulator> reusablePoisonAccumulators =
            new Dictionary<string, PoisonDurationAccumulator>(StringComparer.OrdinalIgnoreCase);

        private static readonly List<string> reusableElementKeys =
            new List<string>(4);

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
                MobileTypes mType = (MobileTypes)mobileId;
                string idStr = mobileId.ToString();
                string enumStr = mType.ToString();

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

                DFCareer.EnemyGroups group = enemy.GetEnemyGroup();
                if (dict.TryGetValue(group.ToString(), out int byGroup))
                    total += byGroup;

                if (group == DFCareer.EnemyGroups.None && IsAtronach(enemy.CareerIndex) && dict.TryGetValue("Atronachs", out int byAtronach))
                    total += byAtronach;

                if (IsFey(enemy.CareerIndex) && dict.TryGetValue("Fey", out int byFey))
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

                string groupKey = isVampire ? DFCareer.EnemyGroups.Undead.ToString() : DFCareer.EnemyGroups.Humanoid.ToString();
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

                MobileTypes mType = (MobileTypes)mobileId;
                if (string.Equals(mType.ToString(), key, StringComparison.OrdinalIgnoreCase))
                    return true;

                string localizedName = GetCachedLocalizedEnemyName(mobileId);
                if (localizedName != null &&
                    string.Equals(localizedName, key, StringComparison.OrdinalIgnoreCase))
                    return true;

                if (!string.IsNullOrWhiteSpace(enemy.Name) &&
                    string.Equals(enemy.Name.Trim(), key, StringComparison.OrdinalIgnoreCase))
                    return true;

                DFCareer.EnemyGroups group = enemy.GetEnemyGroup();
                if (string.Equals(group.ToString(), key, StringComparison.OrdinalIgnoreCase))
                    return true;

                if (string.Equals(key, "Atronachs", StringComparison.OrdinalIgnoreCase) && IsAtronach(enemy.CareerIndex))
                    return true;

                if (string.Equals(key, "Fey", StringComparison.OrdinalIgnoreCase) && IsFey(enemy.CareerIndex))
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

                string groupKey = isVampire ? DFCareer.EnemyGroups.Undead.ToString() : DFCareer.EnemyGroups.Humanoid.ToString();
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

        public static List<DaggerfallUnityItem> GetDistinctEquippedItems(DaggerfallEntity entity)
        {
            var items = new List<DaggerfallUnityItem>();
            FillDistinctEquippedItems(entity, items);
            return items;
        }

        private static void FillDistinctEquippedItems(DaggerfallEntity entity, List<DaggerfallUnityItem> targetList)
        {
            targetList.Clear();
            DaggerfallUnityItem[] equipTable = entity?.ItemEquipTable?.EquipTable;
            if (equipTable == null)
                return;

            reusableSeenUids.Clear();
            for (int i = 0; i < equipTable.Length; i++)
            {
                DaggerfallUnityItem item = equipTable[i];
                if (item == null || item.currentCondition <= 0)
                    continue;
                if (item.UID != 0)
                {
                    if (!reusableSeenUids.Add(item.UID))
                        continue;
                }
                else if (targetList.Contains(item))
                {
                    continue;
                }
                targetList.Add(item);
            }
        }

        public static List<DaggerfallUnityItem> GetPhysicalDefenseItemsForBodyPart(DaggerfallEntity target, int struckBodyPart)
        {
            var items = new List<DaggerfallUnityItem>();
            FillPhysicalDefenseItemsForBodyPart(target, struckBodyPart, items);
            return items;
        }
        private static void FillPhysicalDefenseItemsForBodyPart(DaggerfallEntity target, int struckBodyPart, List<DaggerfallUnityItem> targetList)
        {
            targetList.Clear();
            if (target?.ItemEquipTable == null)
                return;
            DaggerfallUnityItem shield = target.ItemEquipTable.GetItem(EquipSlots.LeftHand);
            if (shield != null && shield.currentCondition > 0 && shield.IsShield)
            {
                BodyParts[] protectedParts = shield.GetShieldProtectedBodyParts();
                for (int i = 0; i < protectedParts.Length; i++)
                {
                    if ((int)protectedParts[i] == struckBodyPart)
                    {
                        targetList.Add(shield);
                        break;
                    }
                }
            }
            if (struckBodyPart >= 0 && struckBodyPart <= (int)BodyParts.Feet)
            {
                EquipSlots hitSlot = DaggerfallUnityItem.GetEquipSlotForBodyPart((BodyParts)struckBodyPart);
                DaggerfallUnityItem armor = target.ItemEquipTable.GetItem(hitSlot);
                if (armor != null && armor.currentCondition > 0 && !targetList.Contains(armor))
                {
                    targetList.Add(armor);
                }
            }
        }
        public static int EvaluateStackedDefenseBonus(
        DaggerfallEntity target,
        int struckBodyPart,
        bool isPhysicalSlotScoped,
        Func<CustomMaterialDefinition, int> selector)
        {
            if (target == null || selector == null || !CustomMaterialRegistry.HasAnyMaterials)
                return 0;
            FillDistinctEquippedItems(target, reusableEquippedItems);
            if (reusableEquippedItems.Count == 0)
                return 0;
            if (isPhysicalSlotScoped)
                FillPhysicalDefenseItemsForBodyPart(target, struckBodyPart, reusableBodyPartItems);
            reusableDefenseAccumulators.Clear();
            for (int i = 0; i < reusableEquippedItems.Count; i++)
            {
                DaggerfallUnityItem item = reusableEquippedItems[i];
                if (item.ItemGroup != ItemGroups.Armor && !item.IsShield)
                    continue;
                CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
                if (mat == null)
                    continue;
                if (isPhysicalSlotScoped && mat.DefenseStackMode == DefenseStackMode.VanillaParity)
                {
                    if (!reusableBodyPartItems.Contains(item))
                        continue;
                }
                int val = selector(mat);
                if (val == 0)
                    continue;
                if (!reusableDefenseAccumulators.TryGetValue(mat.MaterialId, out DefenseMaterialAccumulator acc))
                {
                    acc = new DefenseMaterialAccumulator
                    {
                        Material = mat,
                        TotalValue = 0,
                        MaxPositive = int.MinValue,
                        MinNegative = int.MaxValue
                    };
                }
                acc.TotalValue += val;
                if (val > acc.MaxPositive) acc.MaxPositive = val;
                if (val < acc.MinNegative) acc.MinNegative = val;
                reusableDefenseAccumulators[mat.MaterialId] = acc;
            }
            int grandTotal = 0;
            foreach (var kvp in reusableDefenseAccumulators)
            {
                DefenseMaterialAccumulator acc = kvp.Value;
                int materialContribution;
                if (acc.Material.DefenseStackMode == DefenseStackMode.HighestOnly)
                {
                    materialContribution = acc.MaxPositive > 0 ? acc.MaxPositive : (acc.MinNegative < 0 ? acc.MinNegative : 0);
                }
                else
                {
                    materialContribution = acc.TotalValue;
                }
                if (acc.Material.MaxStackBonus >= 0)
                {
                    materialContribution = Mathf.Clamp(materialContribution, -acc.Material.MaxStackBonus, acc.Material.MaxStackBonus);
                }
                grandTotal += materialContribution;
            }
            return grandTotal;
        }
        public static float EvaluatePoisonDurationMultiplier(DaggerfallEntity target)
        {
            if (target == null || !CustomMaterialRegistry.HasAnyMaterials)
                return 1.0f;
            FillDistinctEquippedItems(target, reusableEquippedItems);
            if (reusableEquippedItems.Count == 0)
                return 1.0f;
            reusablePoisonAccumulators.Clear();
            for (int i = 0; i < reusableEquippedItems.Count; i++)
            {
                DaggerfallUnityItem item = reusableEquippedItems[i];
                if (item.ItemGroup != ItemGroups.Armor && !item.IsShield)
                    continue;
                CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
                if (mat == null || Mathf.Approximately(mat.PoisonDurationMultiplier, 1.0f))
                    continue;
                if (!reusablePoisonAccumulators.TryGetValue(mat.MaterialId, out PoisonDurationAccumulator acc))
                {
                    acc = new PoisonDurationAccumulator
                    {
                        Material = mat,
                        Product = 1.0f,
                        Extreme = mat.PoisonDurationMultiplier
                    };
                }
                acc.Product *= mat.PoisonDurationMultiplier;
                if (Mathf.Abs(mat.PoisonDurationMultiplier - 1.0f) > Mathf.Abs(acc.Extreme - 1.0f))
                    acc.Extreme = mat.PoisonDurationMultiplier;
                reusablePoisonAccumulators[mat.MaterialId] = acc;
            }
            float finalMult = 1.0f;
            foreach (var kvp in reusablePoisonAccumulators)
            {
                PoisonDurationAccumulator acc = kvp.Value;
                float contrib = acc.Material.DefenseStackMode == DefenseStackMode.HighestOnly ? acc.Extreme : acc.Product;
                finalMult *= contrib;
            }
            return Mathf.Max(0f, finalMult);
        }
        public static int ComputeDefenderPhysicalToHitMod(DaggerfallEntity defender, DaggerfallEntity attacker, int struckBodyPart)
        {
            int totalDefenseEvasion = EvaluateStackedDefenseBonus(
            defender,
            struckBodyPart,
            isPhysicalSlotScoped: true,
            mat => ResolveTargetDictionaryValue(mat.DefenseToHitVsTarget, attacker));
            // Positive DefenseToHitVsTarget = harder to hit = negative to-hit modifier for attacker
            return -totalDefenseEvasion;
        }
        public static int ComputeDefenderPhysicalDamageReduction(DaggerfallEntity defender, DaggerfallEntity attacker, int struckBodyPart)
        {
            return EvaluateStackedDefenseBonus(
            defender,
            struckBodyPart,
            isPhysicalSlotScoped: true,
            mat => mat.FlatDamageReduction + ResolveTargetDictionaryValue(mat.DamageReductionVsTarget, attacker));
        }
        public static int ComputeSavingThrowMaterialBonus(DaggerfallEntity target, DFCareer.Elements elementType, DFCareer.EffectFlags effectFlags)
        {
            if (!CustomMaterialRegistry.HasAnyMaterials)
                return 0;
            FillElementDictionaryKeys(elementType, effectFlags, reusableElementKeys);
            return EvaluateStackedDefenseBonus(
            target,
            -1,
            isPhysicalSlotScoped: false,
            mat => LookupBestElementValue(mat.SavingThrowModifiers, reusableElementKeys));
        }
        public static int ComputeElementalDamageReduction(DaggerfallEntity target, DFCareer.Elements elementType, DFCareer.EffectFlags effectFlags)
        {
            if (!CustomMaterialRegistry.HasAnyMaterials)
                return 0;
            FillElementDictionaryKeys(elementType, effectFlags, reusableElementKeys);
            return EvaluateStackedDefenseBonus(
            target,
            -1,
            isPhysicalSlotScoped: false,
            mat => LookupBestElementValue(mat.ElementalDamageReduction, reusableElementKeys));
        }
        public static float ComputePoisonDurationMaterialMultiplier(DaggerfallEntity target)
        {
            if (!CustomMaterialRegistry.HasAnyMaterials)
                return 1.0f;
            return EvaluatePoisonDurationMultiplier(target);
        }
        private static void FillElementDictionaryKeys(DFCareer.Elements elementType, DFCareer.EffectFlags effectFlags, List<string> targetList)
        {
            targetList.Clear();
            if ((effectFlags & DFCareer.EffectFlags.Paralysis) != 0)
                targetList.Add("Paralysis");
            if ((effectFlags & DFCareer.EffectFlags.Disease) != 0)
                targetList.Add("Disease");
            if ((effectFlags & DFCareer.EffectFlags.Poison) != 0 || elementType == DFCareer.Elements.DiseaseOrPoison)
                targetList.Add("Poison");
            if ((effectFlags & DFCareer.EffectFlags.Fire) != 0 || elementType == DFCareer.Elements.Fire)
                targetList.Add("Fire");
            if ((effectFlags & DFCareer.EffectFlags.Frost) != 0 || elementType == DFCareer.Elements.Frost)
                targetList.Add("Frost");
            if ((effectFlags & DFCareer.EffectFlags.Shock) != 0 || elementType == DFCareer.Elements.Shock)
                targetList.Add("Shock");
            if ((effectFlags & DFCareer.EffectFlags.Magic) != 0 || elementType == DFCareer.Elements.Magic)
                targetList.Add("Magic");
        }
        private static int LookupBestElementValue(Dictionary<string, int> dict, List<string> keys)
        {
            if (dict == null || dict.Count == 0 || keys == null)
                return 0;
            for (int i = 0; i < keys.Count; i++)
            {
                if (dict.TryGetValue(keys[i], out int val))
                    return val;
            }
            return 0;
        }
    }
}