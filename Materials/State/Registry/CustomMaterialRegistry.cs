using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Central runtime store and CRUD registry for <see cref="CustomMaterialDefinition"/> instances,
    /// indexed by case-insensitive <see cref="CustomMaterialDefinition.MaterialId"/> and integer
    /// <see cref="CustomMaterialDefinition.MaterialValue"/>.
    /// </summary>
    /// <seealso cref="CustomMaterialValidationHelper"/>
    /// <seealso cref="CustomMaterialItemApplier"/>
    /// <seealso cref="CustomMaterialRepairHook"/>
    public static class CustomMaterialRegistry
    {
        public const int MinCustomMaterialValue = 10;
        public const int AutoHashBaseOffset = 1000;

        private static readonly Dictionary<string, CustomMaterialDefinition> byId =
            new Dictionary<string, CustomMaterialDefinition>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<int, CustomMaterialDefinition> byValue =
            new Dictionary<int, CustomMaterialDefinition>();

        public static IReadOnlyDictionary<string, CustomMaterialDefinition> DefinitionsById => byId;
        public static IReadOnlyDictionary<int, CustomMaterialDefinition> DefinitionsByValue => byValue;
        public static bool HasAnyMaterials => byId.Count > 0;

        /// <summary>
        /// Initializes repair window hover tracking via <see cref="CustomMaterialRepairHook"/>.
        /// </summary>
        public static void InitializeRepairHook()
        {
            CustomMaterialRepairHook.InitializeRepairWindowTracker();
        }

        /// <summary>
        /// Returns the last hovered <see cref="DaggerfallUnityItem"/> while a Trade or Inventory window is active.
        /// </summary>
        public static DaggerfallUnityItem GetActiveRepairItemContext()
        {
            return CustomMaterialRepairHook.GetActiveRepairItemContext();
        }

        /// <summary>
        /// Computes a deterministic, non-vanilla <see cref="CustomMaterialDefinition.MaterialValue"/>
        /// from <paramref name="materialId"/> via <see cref="CustomMaterialValidationHelper"/>.
        /// </summary>
        public static int ComputeDeterministicMaterialValue(string materialId)
        {
            return CustomMaterialValidationHelper.ComputeDeterministicMaterialValue(materialId);
        }

        /// <summary>
        /// Validates, normalizes, and registers <paramref name="def"/> in the material registry,
        /// invalidating stale visual caches and syncing player item tints when updated.
        /// </summary>
        public static bool RegisterMaterial(CustomMaterialDefinition def)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.RegisterMaterial: enter (MaterialId='{def?.MaterialId ?? "null"}', MaterialValue={def?.MaterialValue ?? 0}).");

            if (def == null || string.IsNullOrWhiteSpace(def.MaterialId))
            {
                Debug.LogWarning("[CustomSkillFramework] RegisterMaterial rejected: null or empty MaterialId.");
                CustomSkillFrameworkMod.LogTrace("CustomMaterialRegistry.RegisterMaterial: early exit (null or empty MaterialId).");
                return false;
            }

            def.MaterialId = def.MaterialId.Trim();
            if (!CustomMaterialValidationHelper.TryAssignMaterialValue(def, byValue))
                return false;

            CustomMaterialValidationHelper.SanitizeDefinitionDefaults(def);

            bool replacedLive = RemoveCollidingMaterialEntries(def);
            if (replacedLive && !def.IsFallback)
            {
                Debug.LogWarning($"[CustomSkillFramework] Custom material '{def.MaterialId}' (MaterialValue={def.MaterialValue}) replaced an existing definition.");
            }

            CustomMaterialFpsWeaponAtlasHelper.InvalidateMaterial(def.MaterialId);
            CustomMaterialItemTintHelper.InvalidateMaterial(def.MaterialId);
            byId[def.MaterialId] = def;
            byValue[def.MaterialValue] = def;
            if (!def.IsFallback)
                CustomMaterialItemTintHelper.SyncAllPlayerItemTints(filterMaterialId: def.MaterialId);
            CustomMaterialFormulaHooks.EnsureOverridesInstalled();

            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.RegisterMaterial: exit (MaterialId='{def.MaterialId}', MaterialValue={def.MaterialValue}, DisplayName='{def.DisplayName}', replaced={replacedLive}, result=true).");
            return true;
        }

        /// <summary>
        /// Removes any existing entries colliding on <see cref="CustomMaterialDefinition.MaterialId"/>
        /// or <see cref="CustomMaterialDefinition.MaterialValue"/>, returning whether a non-fallback entry was replaced.
        /// </summary>
        private static bool RemoveCollidingMaterialEntries(CustomMaterialDefinition def)
        {
            bool replacedLive = false;
            if (byId.TryGetValue(def.MaterialId, out CustomMaterialDefinition oldById))
            {
                byValue.Remove(oldById.MaterialValue);
                if (!oldById.IsFallback)
                    replacedLive = true;
            }
            if (byValue.TryGetValue(def.MaterialValue, out CustomMaterialDefinition oldByVal))
            {
                byId.Remove(oldByVal.MaterialId);
                if (!oldByVal.IsFallback)
                    replacedLive = true;
            }
            return replacedLive;
        }


        /// <summary>
        /// Parses a new <see cref="CustomMaterialDefinition"/> from <paramref name="dict"/> via
        /// <see cref="CustomMaterialParser"/> and registers it via <see cref="RegisterMaterial"/>.
        /// </summary>
        public static bool RegisterMaterialFromDictionary(Dictionary<string, object> dict)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.RegisterMaterialFromDictionary: enter (keys={dict?.Count ?? 0}).");
            if (dict == null)
            {
                Debug.LogWarning("[CustomSkillFramework] RegisterMaterial rejected: null payload.");
                CustomSkillFrameworkMod.LogTrace("CustomMaterialRegistry.RegisterMaterialFromDictionary: early exit (null dict).");
                return false;
            }

            CustomMaterialDefinition def = CustomMaterialParser.ParseNewDefinition(dict);
            if (def == null)
            {
                Debug.LogWarning("[CustomSkillFramework] RegisterMaterial rejected: missing or empty 'MaterialId'.");
                CustomSkillFrameworkMod.LogTrace("CustomMaterialRegistry.RegisterMaterialFromDictionary: early exit (missing MaterialId).");
                return false;
            }

            bool ok = RegisterMaterial(def);
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.RegisterMaterialFromDictionary: exit (MaterialId='{def.MaterialId}', result={ok}).");
            return ok;
        }

        /// <summary>
        /// Applies a partial update payload from <paramref name="dict"/> to an existing material
        /// looked up by <c>MaterialId</c> or <c>MaterialValue</c>, refreshing visual caches.
        /// </summary>
        public static bool UpdateMaterialFromDictionary(Dictionary<string, object> dict)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.UpdateMaterialFromDictionary: enter (keys={dict?.Count ?? 0}).");
            if (dict == null)
            {
                Debug.LogWarning("[CustomSkillFramework] UpdateMaterial rejected: null payload.");
                CustomSkillFrameworkMod.LogTrace("CustomMaterialRegistry.UpdateMaterialFromDictionary: early exit (null dict).");
                return false;
            }

            if (!TryResolveTargetMaterial(dict, out CustomMaterialDefinition def))
            {
                Debug.LogWarning("[CustomSkillFramework] UpdateMaterial rejected: target material not found.");
                CustomSkillFrameworkMod.LogTrace("CustomMaterialRegistry.UpdateMaterialFromDictionary: early exit (target material not found).");
                return false;
            }

            CustomMaterialUpdater.ApplyPartialUpdate(def, dict);
            CustomMaterialFpsWeaponAtlasHelper.InvalidateMaterial(def.MaterialId);
            CustomMaterialItemTintHelper.InvalidateMaterial(def.MaterialId);
            CustomMaterialItemTintHelper.SyncAllPlayerItemTints(filterMaterialId: def.MaterialId);
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.UpdateMaterialFromDictionary: exit (MaterialId='{def.MaterialId}', result=true).");
            return true;
        }

        /// <summary>
        /// Resolves an existing <see cref="CustomMaterialDefinition"/> from <paramref name="dict"/>
        /// using <see cref="ModPayloadKeys.MATERIAL_ID"/> or <see cref="ModPayloadKeys.MATERIAL_VALUE"/>.
        /// </summary>
        private static bool TryResolveTargetMaterial(Dictionary<string, object> dict, out CustomMaterialDefinition def)
        {
            def = null;
            string idQuery = ModPayloadMapper.GetString(dict, ModPayloadKeys.MATERIAL_ID, null);
            if (!string.IsNullOrWhiteSpace(idQuery))
                return byId.TryGetValue(idQuery.Trim(), out def);

            if (dict.TryGetValue(ModPayloadKeys.MATERIAL_VALUE, out object valObj) && valObj != null)
                return byValue.TryGetValue(Convert.ToInt32(valObj), out def);

            return false;
        }

        /// <summary>
        /// Unregisters the custom material matching <paramref name="materialId"/> and evicts its visual caches.
        /// </summary>
        public static bool UnregisterMaterial(string materialId)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.UnregisterMaterial: enter (materialId='{materialId ?? "null"}').");
            if (string.IsNullOrWhiteSpace(materialId))
            {
                CustomSkillFrameworkMod.LogTrace("CustomMaterialRegistry.UnregisterMaterial: early exit (empty materialId).");
                return false;
            }
            if (!byId.TryGetValue(materialId.Trim(), out CustomMaterialDefinition def))
            {
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.UnregisterMaterial: early exit ('{materialId}' not found).");
                return false;
            }
            byId.Remove(def.MaterialId);
            byValue.Remove(def.MaterialValue);
            CustomMaterialFpsWeaponAtlasHelper.InvalidateMaterial(def.MaterialId);
            CustomMaterialItemTintHelper.InvalidateMaterial(def.MaterialId);
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.UnregisterMaterial: exit (MaterialId='{def.MaterialId}', MaterialValue={def.MaterialValue}, removed=true).");
            return true;
        }

        /// <summary>
        /// Unregisters the custom material matching <paramref name="materialValue"/> and evicts its visual caches.
        /// </summary>
        public static bool UnregisterMaterialByValue(int materialValue)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.UnregisterMaterialByValue: enter (materialValue={materialValue}).");
            if (!byValue.TryGetValue(materialValue, out CustomMaterialDefinition def))
            {
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.UnregisterMaterialByValue: early exit (value={materialValue} not found).");
                return false;
            }
            bool removed = UnregisterMaterial(def.MaterialId);
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.UnregisterMaterialByValue: exit (materialValue={materialValue}, removed={removed}).");
            return removed;
        }
        /// <summary>
        /// Looks up a registered <see cref="CustomMaterialDefinition"/> by case-insensitive <paramref name="materialId"/>.
        /// </summary>
        public static CustomMaterialDefinition GetById(string materialId)
        {
            if (string.IsNullOrWhiteSpace(materialId))
                return null;
            byId.TryGetValue(materialId.Trim(), out CustomMaterialDefinition def);
            return def;
        }

        /// <summary>
        /// Looks up a registered <see cref="CustomMaterialDefinition"/> by <paramref name="materialValue"/> (<c>&gt;= 10</c>).
        /// </summary>
        public static CustomMaterialDefinition GetByValue(int materialValue)
        {
            if (materialValue < MinCustomMaterialValue)
                return null;
            byValue.TryGetValue(materialValue, out CustomMaterialDefinition def);
            return def;
        }

        /// <summary>
        /// Resolves the registered <see cref="CustomMaterialDefinition"/> attached to <paramref name="item"/>
        /// using the raw <see cref="DaggerfallUnityItem.nativeMaterialValue"/> field, or <see langword="null"/> if vanilla.
        /// </summary>
        public static CustomMaterialDefinition GetMaterialForItem(DaggerfallUnityItem item)
        {
            if (item == null)
                return null;
            // Read raw nativeMaterialValue because R&R-Items overrides NativeMaterialValue (-0x0100 / -0x0200).
            return GetByValue(item.nativeMaterialValue);
        }

        /// <summary>
        /// Applies the custom material identified by <paramref name="materialId"/> onto <paramref name="item"/>.
        /// </summary>
        public static bool ApplyMaterial(DaggerfallUnityItem item, string materialId)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.ApplyMaterial: enter (item='{item?.shortName ?? "null"}', materialId='{materialId ?? "null"}').");
            if (item == null || string.IsNullOrWhiteSpace(materialId))
            {
                Debug.LogWarning("[CustomSkillFramework] ApplyMaterial rejected: null item or empty MaterialId.");
                CustomSkillFrameworkMod.LogTrace("CustomMaterialRegistry.ApplyMaterial: early exit (null item or empty materialId).");
                return false;
            }
            CustomMaterialDefinition def = GetById(materialId);
            if (def == null)
            {
                Debug.LogWarning($"[CustomSkillFramework] ApplyMaterial rejected: MaterialId '{materialId}' is not registered.");
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.ApplyMaterial: early exit ('{materialId}' not registered).");
                return false;
            }
            bool ok = CustomMaterialItemApplier.ApplyDefinitionToItem(item, def);
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.ApplyMaterial: exit (item='{item.shortName}', MaterialId='{def.MaterialId}', result={ok}).");
            return ok;
        }

        /// <summary>
        /// Applies the custom material identified by <paramref name="materialValue"/> onto <paramref name="item"/>.
        /// </summary>
        public static bool ApplyMaterialByValue(DaggerfallUnityItem item, int materialValue)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.ApplyMaterialByValue: enter (item='{item?.shortName ?? "null"}', materialValue={materialValue}).");
            if (item == null)
            {
                Debug.LogWarning("[CustomSkillFramework] ApplyMaterial rejected: null item.");
                CustomSkillFrameworkMod.LogTrace("CustomMaterialRegistry.ApplyMaterialByValue: early exit (null item).");
                return false;
            }
            CustomMaterialDefinition def = GetByValue(materialValue);
            if (def == null)
            {
                Debug.LogWarning($"[CustomSkillFramework] ApplyMaterial rejected: MaterialValue {materialValue} is not registered.");
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.ApplyMaterialByValue: early exit (value={materialValue} not registered).");
                return false;
            }
            bool ok = CustomMaterialItemApplier.ApplyDefinitionToItem(item, def);
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.ApplyMaterialByValue: exit (item='{item.shortName}', MaterialValue={materialValue}, result={ok}).");
            return ok;
        }

        /// <summary>
        /// Exports all registered custom materials as serialized dictionary snapshots via <see cref="CustomMaterialExporter"/>.
        /// </summary>
        public static List<Dictionary<string, object>> ExportAllMaterialDictionaries()
        {
            var list = new List<Dictionary<string, object>>(byId.Count);
            foreach (var kvp in byId)
            {
                list.Add(CustomMaterialExporter.ExportMaterialDictionary(kvp.Value));
            }
            return list;
        }

        /// <summary>
        /// Removes any auto-synthesized fallback material definitions (<see cref="CustomMaterialDefinition.IsFallback"/>)
        /// when loading a save that has no unknown material values.
        /// </summary>
        internal static void ClearFallbacksOnly()
        {
            var fallbackIds = new List<string>();
            foreach (var kvp in byId)
            {
                if (kvp.Value != null && kvp.Value.IsFallback)
                    fallbackIds.Add(kvp.Key);
            }
            for (int i = 0; i < fallbackIds.Count; i++)
                UnregisterMaterial(fallbackIds[i]);
        }

        /// <summary>
        /// Clears all registered materials, visual caches, and repair hover state for test isolation.
        /// </summary>
        public static void ClearAllForTests()
        {
            byId.Clear();
            byValue.Clear();
            CustomMaterialEquipmentTracker.ClearCache();
            CustomMaterialFpsWeaponAtlasHelper.ClearCache();
            CustomMaterialItemTintHelper.ClearCache();
            CustomMaterialRepairHook.ResetHoverContext();
        }
    }
}
