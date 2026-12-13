using System;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;



namespace CustomSkillFramework
{
    internal static class CustomMaterialItemApplier
    {
        public static bool ApplyDefinitionToItem(DaggerfallUnityItem item, CustomMaterialDefinition def)
        {
            if (item == null || def == null)
                return false;

            // Strip any previously applied custom material prefix and restore baseline template stats
            // so re-applying a new custom material never compounds names or multipliers.
            CustomMaterialDefinition prevDef = CustomMaterialRegistry.GetByValue(item.NativeMaterialValue);
            ItemTemplate template = item.ItemTemplate;
            string baseItemName = StripKnownMaterialPrefix(item.shortName, prevDef, template);

            int baseValue = template.basePrice > 0 ? template.basePrice : Mathf.Max(1, item.value);
            float baseWeight = template.baseWeight > 0f ? template.baseWeight : item.weightInKg;
            int baseMaxCond = template.hitPoints > 0 ? template.hitPoints : item.maxCondition;

            if (prevDef != null)
            {
                if (template.basePrice <= 0)
                    baseValue = Mathf.Max(1, Mathf.RoundToInt(item.value / Mathf.Max(0.0001f, prevDef.ValueMultiplier)));
                if (template.baseWeight <= 0f)
                    baseWeight = Mathf.Max(0.01f, item.weightInKg / Mathf.Max(0.0001f, prevDef.WeightMultiplier));
                if (template.hitPoints <= 0)
                    baseMaxCond = Mathf.Max(1, Mathf.RoundToInt(item.maxCondition / Mathf.Max(0.0001f, prevDef.ConditionMultiplier)));
            }

            float conditionRatio = item.maxCondition > 0
                ? Mathf.Clamp01((float)item.currentCondition / item.maxCondition)
                : 1.0f;

            if (item.ItemGroup == ItemGroups.Armor)
                CustomMaterialArmorVisualHelper.ApplyArmorVisualSilhouette(item, def);

            item.nativeMaterialValue = def.MaterialValue;
            item.shortName = baseItemName;

            if (def.DyeColor != DyeColors.Unchanged)
                item.dyeColor = def.DyeColor;

            CustomMaterialItemTintHelper.ApplyCustomItemTintIfConfigured(item, def);

            item.value = Mathf.Max(0, Mathf.RoundToInt(baseValue * def.ValueMultiplier));
            item.weightInKg = Mathf.Max(0.01f, baseWeight * def.WeightMultiplier);

            int newMaxCond = Mathf.Max(1, Mathf.RoundToInt(baseMaxCond * def.ConditionMultiplier));
            item.maxCondition = newMaxCond;
            item.currentCondition = Mathf.Clamp(Mathf.RoundToInt(newMaxCond * conditionRatio), 0, newMaxCond);

            if (!def.AllowPoison && item.poisonType != Poisons.None)
                item.poisonType = Poisons.None;

            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials();
            return true;
        }

        private static string StripKnownMaterialPrefix(string currentShortName, CustomMaterialDefinition prevDef, ItemTemplate template)
        {
            string candidate = !string.IsNullOrWhiteSpace(currentShortName)
                ? currentShortName.Trim()
                : (!string.IsNullOrWhiteSpace(template.name) ? template.name.Trim() : "Item");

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
    }
}