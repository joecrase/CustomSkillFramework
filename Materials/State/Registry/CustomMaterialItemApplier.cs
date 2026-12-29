using System;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Applies a <see cref="CustomMaterialDefinition"/> onto a <see cref="DaggerfallUnityItem"/>,
    /// stripping any prior custom material prefix and restoring baseline template stats first so
    /// re-applying materials never compounds names or multipliers.
    /// </summary>
    /// <seealso cref="CustomMaterialArmorVisualHelper"/>
    /// <seealso cref="CustomMaterialItemTintHelper"/>
    /// <seealso cref="CustomMaterialEquipmentTracker"/>
    internal static class CustomMaterialItemApplier
    {
        private const float MIN_ITEM_WEIGHT_KG = 0.01f;
        private const float MIN_MULTIPLIER_DIVISOR = 0.0001f;
        private const string FALLBACK_ITEM_NAME = "Item";

        /// <summary>
        /// Configures <paramref name="item"/> with <paramref name="def"/>'s material value, armor
        /// silhouette, tint, scaled gold value, scaled weight, scaled durability, and poison rules.
        /// </summary>
        /// <param name="item">The target weapon or armor item.</param>
        /// <param name="def">The custom material definition to apply.</param>
        /// <returns><see langword="true"/> if applied; <see langword="false"/> if <paramref name="item"/> or <paramref name="def"/> is <see langword="null"/>.</returns>
        public static bool ApplyDefinitionToItem(DaggerfallUnityItem item, CustomMaterialDefinition def)
        {
            if (item == null || def == null)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("CustomMaterialItemApplier.ApplyDefinitionToItem: early exit (item or def is null).");
                return false;
            }

            // Strip any previously applied custom material prefix and restore baseline template stats
            // so re-applying a new custom material never compounds names or multipliers.
            CustomMaterialDefinition prevDef = CustomMaterialRegistry.GetByValue(CustomMaterialRriCompat.ResolveRawMaterialValue(item));
            ItemTemplate template = item.ItemTemplate;
            bool isRriItem = CustomMaterialRriCompat.TryGetCanonicalItemName(item, out string rriCanonicalName);
            string baseItemName = isRriItem
                ? rriCanonicalName
                : StripKnownMaterialPrefix(item.shortName, prevDef, template);

            ResolveBaselineItemStats(
                item, prevDef, template,
                out int baseValue, out float baseWeight, out int baseMaxCond);

            float conditionRatio = item.maxCondition > 0
                ? Mathf.Clamp01((float)item.currentCondition / item.maxCondition)
                : 1.0f;

            bool isCapItem = !isRriItem && CustomMaterialCapCompat.IsCapItem(item);
            if (!isRriItem && !isCapItem && item.ItemGroup == ItemGroups.Armor)
                CustomMaterialArmorVisualHelper.ApplyArmorVisualSilhouette(item, def);

            item.nativeMaterialValue = def.MaterialValue;
            ApplyItemNameAndStackKey(item, def, baseItemName);
            if (isCapItem)
                CustomMaterialCapCompat.ApplyCapItemSetup(item, def);
            else
                ApplyItemVisualsAndTint(item, def);

            float capTierScale = (isCapItem && CustomMaterialCapCompat.TryResolveActiveCapArmorType(item, out int activeCapType))
                ? CustomMaterialCapCompat.ResolveTierStatMultiplier(activeCapType)
                : 1.0f;
            item.value = Mathf.Max(0, Mathf.RoundToInt(baseValue * def.ValueMultiplier));
            item.weightInKg = Mathf.Max(MIN_ITEM_WEIGHT_KG, baseWeight * def.WeightMultiplier * capTierScale);

            int newMaxCond = Mathf.Max(1, Mathf.RoundToInt(baseMaxCond * def.ConditionMultiplier));
            item.maxCondition = newMaxCond;
            item.currentCondition = Mathf.Clamp(Mathf.RoundToInt(newMaxCond * conditionRatio), 0, newMaxCond);

            if (!def.AllowPoison && item.poisonType != Poisons.None)
                item.poisonType = Poisons.None;

            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials();

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialItemApplier.ApplyDefinitionToItem: applied '{def.MaterialId}' to '{item.shortName}' (uid={item.UID}).");

            return true;
        }

        private static void ApplyItemNameAndStackKey(DaggerfallUnityItem item, CustomMaterialDefinition def, string baseItemName)
        {
            bool isStackableAmmo = item.IsStackable() || item.IsOfTemplate(ItemGroups.Weapons, (int)Weapons.Arrow);
            if (isStackableAmmo)
            {
                // DFU ItemCollection.FindExistingStack compares item.message (unused on arrows/ammo) to merge stacks.
                item.message = def.MaterialValue;
            }

            item.shortName = (isStackableAmmo && !string.IsNullOrWhiteSpace(def.DisplayName))
                ? $"{def.DisplayName.Trim()} {baseItemName}"
                : baseItemName;
        }

        private static void ApplyItemVisualsAndTint(DaggerfallUnityItem item, CustomMaterialDefinition def)
        {
            if (CustomMaterialRriCompat.TryApplyItemVisuals(item, def))
                return;

            if (def.MetalDyeColor != DyeColors.Unchanged)
                item.dyeColor = def.MetalDyeColor;

            CustomMaterialItemTintHelper.ApplyCustomItemTintIfConfigured(item, def);
        }

        /// <summary>
        /// Recovers unscaled template price, weight, and max condition for <paramref name="item"/>,
        /// reversing <paramref name="prevDef"/>'s multipliers when the template lacks positive defaults.
        /// </summary>
        private static void ResolveBaselineItemStats(
            DaggerfallUnityItem item,
            CustomMaterialDefinition prevDef,
            ItemTemplate template,
            out int baseValue,
            out float baseWeight,
            out int baseMaxCond)
        {
            baseValue = template.basePrice > 0 ? template.basePrice : Mathf.Max(1, item.value);
            baseWeight = template.baseWeight > 0f ? template.baseWeight : item.weightInKg;
            baseMaxCond = template.hitPoints > 0 ? template.hitPoints : item.maxCondition;

            if (prevDef == null)
                return;

            if (template.basePrice <= 0)
                baseValue = Mathf.Max(1, Mathf.RoundToInt(item.value / Mathf.Max(MIN_MULTIPLIER_DIVISOR, prevDef.ValueMultiplier)));
            if (template.baseWeight <= 0f)
                baseWeight = Mathf.Max(MIN_ITEM_WEIGHT_KG, item.weightInKg / Mathf.Max(MIN_MULTIPLIER_DIVISOR, prevDef.WeightMultiplier));
            if (template.hitPoints <= 0)
                baseMaxCond = Mathf.Max(1, Mathf.RoundToInt(item.maxCondition / Mathf.Max(MIN_MULTIPLIER_DIVISOR, prevDef.ConditionMultiplier)));
        }


        /// <summary>
        /// Removes any leading custom material display-name prefix from <paramref name="currentShortName"/>
        /// so <see cref="DaggerfallUnityItem.LongName"/> does not duplicate the material name.
        /// </summary>
        private static string StripKnownMaterialPrefix(string currentShortName, CustomMaterialDefinition prevDef, ItemTemplate template)
        {
            string candidate = ResolveInitialNameCandidate(currentShortName, template);

            if (prevDef != null && !string.IsNullOrWhiteSpace(prevDef.DisplayName))
            {
                string prevPrefix = prevDef.DisplayName.Trim() + " ";
                if (candidate.StartsWith(prevPrefix, StringComparison.OrdinalIgnoreCase) && candidate.Length > prevPrefix.Length)
                    return candidate.Substring(prevPrefix.Length).Trim();
            }

            foreach (var kvp in CustomMaterialRegistry.DefinitionsById)
            {
                string dn = kvp.Value?.DisplayName;
                if (string.IsNullOrWhiteSpace(dn))
                    continue;

                string prefix = dn.Trim() + " ";
                if (candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && candidate.Length > prefix.Length)
                    return candidate.Substring(prefix.Length).Trim();
            }

            if (!string.IsNullOrWhiteSpace(template.name))
                return template.name.Trim();

            return candidate;
        }

        /// <summary>
        /// Selects the starting non-empty item name from <paramref name="currentShortName"/>,
        /// <paramref name="template"/>, or <c>"Item"</c>.
        /// </summary>
        private static string ResolveInitialNameCandidate(string currentShortName, ItemTemplate template)
        {
            if (!string.IsNullOrWhiteSpace(currentShortName))
                return currentShortName.Trim();

            if (!string.IsNullOrWhiteSpace(template.name))
                return template.name.Trim();

            return FALLBACK_ITEM_NAME;
        }
    }
}
