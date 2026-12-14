using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    internal static class CustomMaterialDefenseResolver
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

        internal struct PhysicalDefenseBreakdown
        {
            public int TotalToHitMod;
            public int TargetToHitMod;
            public int WeaponTypeToHitMod;
            public int WeaponMaterialToHitMod;

            public int TotalDamageReduction;
            public int FlatDamageReduction;
            public int TargetDamageReduction;
            public int WeaponTypeDamageReduction;
            public int WeaponMaterialDamageReduction;

            public string ContributingMaterials;
        }

        internal static PhysicalDefenseBreakdown ComputeDefenderPhysicalDefenseBreakdown(
            DaggerfallEntity defender,
            DaggerfallEntity attacker,
            int struckBodyPart,
            DaggerfallUnityItem weapon)
        {
            var result = default(PhysicalDefenseBreakdown);
            if (defender == null || !CustomMaterialRegistry.HasAnyMaterials)
                return result;

            int evadeVsTarget = EvaluateStackedDefenseBonus(
                defender, struckBodyPart, isPhysicalSlotScoped: true,
                mat => CustomMaterialTargetResolver.ResolveTargetDictionaryValue(mat.DefenseToHitVsTarget, attacker));
            int evadeVsWeaponType = EvaluateStackedDefenseBonus(
                defender, struckBodyPart, isPhysicalSlotScoped: true,
                mat => CustomMaterialWeaponAttackResolver.ResolveWeaponTypeDictionaryValue(mat.DefenseToHitVsWeaponType, weapon));
            int evadeVsWeaponMat = EvaluateStackedDefenseBonus(
                defender, struckBodyPart, isPhysicalSlotScoped: true,
                mat => CustomMaterialWeaponAttackResolver.ResolveWeaponMaterialDictionaryValue(mat.DefenseToHitVsMaterial, weapon));

            result.TargetToHitMod = -evadeVsTarget;
            result.WeaponTypeToHitMod = -evadeVsWeaponType;
            result.WeaponMaterialToHitMod = -evadeVsWeaponMat;
            result.TotalToHitMod = ComputeDefenderPhysicalToHitMod(defender, attacker, struckBodyPart, weapon);

            result.FlatDamageReduction = EvaluateStackedDefenseBonus(
                defender, struckBodyPart, isPhysicalSlotScoped: true,
                mat => mat.FlatDamageReduction);
            result.TargetDamageReduction = EvaluateStackedDefenseBonus(
                defender, struckBodyPart, isPhysicalSlotScoped: true,
                mat => CustomMaterialTargetResolver.ResolveTargetDictionaryValue(mat.DamageReductionVsTarget, attacker));
            result.WeaponTypeDamageReduction = EvaluateStackedDefenseBonus(
                defender, struckBodyPart, isPhysicalSlotScoped: true,
                mat => CustomMaterialWeaponAttackResolver.ResolveWeaponTypeDictionaryValue(mat.DamageReductionVsWeaponType, weapon));
            result.WeaponMaterialDamageReduction = EvaluateStackedDefenseBonus(
                defender, struckBodyPart, isPhysicalSlotScoped: true,
                mat => CustomMaterialWeaponAttackResolver.ResolveWeaponMaterialDictionaryValue(mat.DamageReductionVsMaterial, weapon));
            result.TotalDamageReduction = ComputeDefenderPhysicalDamageReduction(defender, attacker, struckBodyPart, weapon);

            if (result.TotalToHitMod != 0 || result.TotalDamageReduction != 0)
            {
                FillDistinctEquippedItems(defender, reusableEquippedItems);
                FillPhysicalDefenseItemsForBodyPart(defender, struckBodyPart, reusableBodyPartItems);
                var names = new List<string>(2);
                for (int i = 0; i < reusableEquippedItems.Count; i++)
                {
                    DaggerfallUnityItem item = reusableEquippedItems[i];
                    if (item.ItemGroup != ItemGroups.Armor && !item.IsShield)
                        continue;
                    CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
                    if (mat == null)
                        continue;
                    if (mat.DefenseStackMode == DefenseStackMode.VanillaParity && !reusableBodyPartItems.Contains(item))
                        continue;
                    if (!string.IsNullOrEmpty(mat.DisplayName) && !names.Contains(mat.DisplayName))
                        names.Add(mat.DisplayName);
                }
                if (names.Count > 0)
                    result.ContributingMaterials = string.Join("/", names);
            }

            return result;
        }

        public static int ComputeDefenderPhysicalToHitMod(DaggerfallEntity defender, DaggerfallEntity attacker, int struckBodyPart)
        {
            return ComputeDefenderPhysicalToHitMod(defender, attacker, struckBodyPart, null);
        }

        public static int ComputeDefenderPhysicalToHitMod(DaggerfallEntity defender, DaggerfallEntity attacker, int struckBodyPart, DaggerfallUnityItem weapon)
        {
            int totalDefenseEvasion = EvaluateStackedDefenseBonus(
                defender,
                struckBodyPart,
                isPhysicalSlotScoped: true,
                mat => CustomMaterialTargetResolver.ResolveTargetDictionaryValue(mat.DefenseToHitVsTarget, attacker)
                     + CustomMaterialWeaponAttackResolver.ResolveWeaponTypeDictionaryValue(mat.DefenseToHitVsWeaponType, weapon)
                     + CustomMaterialWeaponAttackResolver.ResolveWeaponMaterialDictionaryValue(mat.DefenseToHitVsMaterial, weapon));
            // Positive DefenseToHit* = harder to hit = negative to-hit modifier for attacker
            return -totalDefenseEvasion;
        }

        public static int ComputeDefenderPhysicalDamageReduction(DaggerfallEntity defender, DaggerfallEntity attacker, int struckBodyPart)
        {
            return ComputeDefenderPhysicalDamageReduction(defender, attacker, struckBodyPart, null);
        }

        public static int ComputeDefenderPhysicalDamageReduction(DaggerfallEntity defender, DaggerfallEntity attacker, int struckBodyPart, DaggerfallUnityItem weapon)
        {
            return EvaluateStackedDefenseBonus(
                defender,
                struckBodyPart,
                isPhysicalSlotScoped: true,
                mat => mat.FlatDamageReduction
                     + CustomMaterialTargetResolver.ResolveTargetDictionaryValue(mat.DamageReductionVsTarget, attacker)
                     + CustomMaterialWeaponAttackResolver.ResolveWeaponTypeDictionaryValue(mat.DamageReductionVsWeaponType, weapon)
                     + CustomMaterialWeaponAttackResolver.ResolveWeaponMaterialDictionaryValue(mat.DamageReductionVsMaterial, weapon));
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
            bool isElemental = false;
            if ((effectFlags & DFCareer.EffectFlags.Paralysis) != 0)
                targetList.Add(CombatDomainKeys.ELEMENT_PARALYSIS);
            if ((effectFlags & DFCareer.EffectFlags.Disease) != 0)
                targetList.Add(CombatDomainKeys.ELEMENT_DISEASE);
            if ((effectFlags & DFCareer.EffectFlags.Poison) != 0 || elementType == DFCareer.Elements.DiseaseOrPoison)
                targetList.Add(CombatDomainKeys.ELEMENT_POISON);
            if ((effectFlags & DFCareer.EffectFlags.Fire) != 0 || elementType == DFCareer.Elements.Fire)
            {
                targetList.Add(CombatDomainKeys.ELEMENT_FIRE);
                isElemental = true;
            }
            if ((effectFlags & DFCareer.EffectFlags.Frost) != 0 || elementType == DFCareer.Elements.Frost)
            {
                targetList.Add(CombatDomainKeys.ELEMENT_FROST);
                targetList.Add(CombatDomainKeys.ELEMENT_COLD);
                isElemental = true;
            }
            if ((effectFlags & DFCareer.EffectFlags.Shock) != 0 || elementType == DFCareer.Elements.Shock)
            {
                targetList.Add(CombatDomainKeys.ELEMENT_SHOCK);
                isElemental = true;
            }
            if ((effectFlags & DFCareer.EffectFlags.Magic) != 0 || elementType == DFCareer.Elements.Magic)
                targetList.Add(CombatDomainKeys.ELEMENT_MAGIC);

            if (isElemental)
                targetList.Add(CombatDomainKeys.ELEMENT_ELEMENTAL);
            if (targetList.Count > 0)
                targetList.Add(CombatDomainKeys.ELEMENT_ALL);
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