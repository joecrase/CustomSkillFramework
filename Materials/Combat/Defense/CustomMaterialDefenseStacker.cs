using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Deduplicates equipped armor/shield pieces, resolves body-part protection scope, and
    /// aggregates custom material defense bonuses and poison-duration multipliers according to
    /// each material's <see cref="DefenseStackMode"/> and <see cref="CustomMaterialDefinition.MaxStackBonus"/>
    /// without per-hit heap allocations.
    /// </summary>
    /// <seealso cref="CustomMaterialDefenseResolver"/>
    /// <seealso cref="DefenseStackMode"/>
    internal static class CustomMaterialDefenseStacker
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

        /// <summary>
        /// Returns a newly allocated list of distinct, unbroken equipped items on .
        /// </summary>
        internal static List<DaggerfallUnityItem> GetDistinctEquippedItems(DaggerfallEntity entity)
        {
            var items = new List<DaggerfallUnityItem>();
            FillDistinctEquippedItems(entity, items);
            return items;
        }

        /// <summary>
        /// Populates <paramref name="targetList"/> with unique, unbroken equipped items from
        /// 's equip table (deduplicating two-handed items occupying two slots).
        /// </summary>
        internal static void FillDistinctEquippedItems(DaggerfallEntity entity, List<DaggerfallUnityItem> targetList)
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

        /// <summary>
        /// Returns a newly allocated list of unbroken equipped shield and body-part armor pieces
        /// protecting <paramref name="struckBodyPart"/> on <paramref name="target"/>.
        /// </summary>
        internal static List<DaggerfallUnityItem> GetPhysicalDefenseItemsForBodyPart(DaggerfallEntity target, int struckBodyPart)
        {
            var items = new List<DaggerfallUnityItem>();
            FillPhysicalDefenseItemsForBodyPart(target, struckBodyPart, items);
            return items;
        }

        /// <summary>
        /// Populates <paramref name="targetList"/> with any unbroken left-hand shield protecting
        /// <paramref name="struckBodyPart"/> plus the armor piece equipped in the slot matching
        /// <paramref name="struckBodyPart"/>.
        /// </summary>
        internal static void FillPhysicalDefenseItemsForBodyPart(
            DaggerfallEntity target,
            int struckBodyPart,
            List<DaggerfallUnityItem> targetList)
        {
            targetList.Clear();
            if (target?.ItemEquipTable == null)
                return;

            DaggerfallUnityItem shield = target.ItemEquipTable.GetItem(EquipSlots.LeftHand);
            if (shield != null && shield.currentCondition > 0 && shield.IsShield)
            {
                BodyParts[] protectedParts = CustomMaterialDefenseResolver.ResolveEffectiveShieldBodyParts(shield);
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

        /// <summary>
        /// Evaluates a defense metric selected by <paramref name="selector"/> across all unbroken
        /// custom-material armor and shield pieces on <paramref name="target"/>, applying each
        /// material's <see cref="DefenseStackMode"/> and <see cref="CustomMaterialDefinition.MaxStackBonus"/>.
        /// </summary>
        internal static int EvaluateStackedDefenseBonus(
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

            AccumulateMaterialDefenseBonuses(isPhysicalSlotScoped, selector);
            return SumStackedDefenseAccumulators();
        }

        /// <summary>
        /// Evaluates the combined <see cref="CustomMaterialDefinition.PoisonDurationMultiplier"/>
        /// across all unbroken equipped custom-material armor and shield pieces on <paramref name="target"/>.
        /// </summary>
        internal static float EvaluatePoisonDurationMultiplier(DaggerfallEntity target)
        {
            if (target == null || !CustomMaterialRegistry.HasAnyMaterials)
                return 1.0f;

            FillDistinctEquippedItems(target, reusableEquippedItems);
            if (reusableEquippedItems.Count == 0)
                return 1.0f;

            AccumulatePoisonDurationMultipliers();
            return MultiplyPoisonDurationAccumulators();
        }

        /// <summary>
        /// Builds a slash-delimited display string of custom material names actively contributing
        /// physical defense for <paramref name="struckBodyPart"/> on <paramref name="defender"/>.
        /// </summary>
        internal static string CollectContributingDefenseMaterialNames(DaggerfallEntity defender, int struckBodyPart)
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

            return names.Count > 0 ? string.Join("/", names) : null;
        }

        /// <summary>
        /// Groups equipped armor/shield defense values by <see cref="CustomMaterialDefinition.MaterialId"/>
        /// into <see cref="reusableDefenseAccumulators"/> without per-hit heap allocations.
        /// </summary>
        /// <param name="isPhysicalSlotScoped">
        /// <see langword="true"/> when <see cref="DefenseStackMode.VanillaParity"/> pieces must protect the struck body part.
        /// </param>
        /// <param name="selector">Delegate selecting the integer defense metric from each material definition.</param>
        private static void AccumulateMaterialDefenseBonuses(
            bool isPhysicalSlotScoped,
            Func<CustomMaterialDefinition, int> selector)
        {
            reusableDefenseAccumulators.Clear();

            for (int i = 0; i < reusableEquippedItems.Count; i++)
            {
                CustomMaterialDefinition mat = TryResolveEligibleDefenseMaterial(reusableEquippedItems[i], isPhysicalSlotScoped);
                if (mat == null)
                    continue;

                int val = selector(mat);
                if (val != 0)
                    RecordDefenseMaterialSample(mat, val);
            }
        }

        /// <summary>
        /// Resolves the <see cref="CustomMaterialDefinition"/> for an equipped armor or shield piece when
        /// eligible for the current defense scope, or returns <see langword="null"/> if excluded.
        /// </summary>
        private static CustomMaterialDefinition TryResolveEligibleDefenseMaterial(
            DaggerfallUnityItem item,
            bool isPhysicalSlotScoped)
        {
            if (item.ItemGroup != ItemGroups.Armor && !item.IsShield)
                return null;

            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (mat == null)
                return null;

            // VanillaParity pieces only protect body parts covered by their equipped armor slot or shield.
            if (isPhysicalSlotScoped &&
                mat.DefenseStackMode == DefenseStackMode.VanillaParity &&
                !reusableBodyPartItems.Contains(item))
            {
                return null;
            }

            return mat;
        }

        /// <summary>
        /// Updates <see cref="reusableDefenseAccumulators"/> for <paramref name="mat"/> with a non-zero
        /// defense sample <paramref name="val"/>, tracking cumulative total, maximum positive, and minimum negative values.
        /// </summary>
        private static void RecordDefenseMaterialSample(CustomMaterialDefinition mat, int val)
        {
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
        /// <summary>
        /// Resolves each material's stacked contribution (applying <see cref="DefenseStackMode"/>
        /// and <see cref="CustomMaterialDefinition.MaxStackBonus"/>) and sums across distinct materials.
        /// </summary>
        private static int SumStackedDefenseAccumulators()
        {
            int grandTotal = 0;
            foreach (var kvp in reusableDefenseAccumulators)
            {
                DefenseMaterialAccumulator acc = kvp.Value;
                int materialContribution = acc.Material.DefenseStackMode == DefenseStackMode.HighestOnly
                    ? ResolveHighestOnlyContribution(acc)
                    : acc.TotalValue;
                if (acc.Material.MaxStackBonus >= 0)
                {
                    materialContribution = Mathf.Clamp(
                        materialContribution,
                        -acc.Material.MaxStackBonus,
                        acc.Material.MaxStackBonus);
                }
                grandTotal += materialContribution;
            }
            return grandTotal;
        }

        /// <summary>
        /// Selects the strongest positive bonus (or strongest negative penalty when no positive
        /// bonus is present) for a <see cref="DefenseStackMode.HighestOnly"/> material accumulator.
        /// </summary>
        private static int ResolveHighestOnlyContribution(DefenseMaterialAccumulator acc)
        {
            if (acc.MaxPositive > 0)
                return acc.MaxPositive;
            return acc.MinNegative < 0 ? acc.MinNegative : 0;
        }
        /// <summary>
        /// Groups equipped armor/shield poison duration multipliers by
        /// <see cref="CustomMaterialDefinition.MaterialId"/> into <see cref="reusablePoisonAccumulators"/>.
        /// </summary>
        private static void AccumulatePoisonDurationMultipliers()
        {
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
        }

        /// <summary>
        /// Multiplies per-material poison duration contributions together, clamped to non-negative values.
        /// </summary>
        private static float MultiplyPoisonDurationAccumulators()
        {
            float finalMult = 1.0f;
            foreach (var kvp in reusablePoisonAccumulators)
            {
                PoisonDurationAccumulator acc = kvp.Value;
                float contrib = acc.Material.DefenseStackMode == DefenseStackMode.HighestOnly
                ? acc.Extreme
                : acc.Product;
                finalMult *= contrib;
            }
            return Mathf.Max(0f, finalMult);
        }
    }
}