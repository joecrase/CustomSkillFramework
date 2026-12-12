using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    public static class CustomMaterialRegistry
    {
        public const int MinCustomMaterialValue = 10;
        public const int AutoHashBaseOffset = 1000;

        private static readonly Dictionary<string, CustomMaterialDefinition> byId =
            new Dictionary<string, CustomMaterialDefinition>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<int, CustomMaterialDefinition> byValue =
            new Dictionary<int, CustomMaterialDefinition>();

        private static bool isRepairHooked = false;
        private static DaggerfallUnityItem lastHoveredRepairItem = null;

        public static IReadOnlyDictionary<string, CustomMaterialDefinition> DefinitionsById => byId;
        public static IReadOnlyDictionary<int, CustomMaterialDefinition> DefinitionsByValue => byValue;
        public static bool HasAnyMaterials => byId.Count > 0;

        public static void InitializeRepairHook()
        {
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.InitializeRepairHook: enter (alreadyHooked={isRepairHooked}).");
            if (isRepairHooked)
            {
                CustomSkillFrameworkMod.LogTrace("CustomMaterialRegistry.InitializeRepairHook: early exit (already initialized).");
                return;
            }

            WindowRouter.OnWindowPushed<DaggerfallTradeWindow>(AttachTradeRepairHoverTracker);
            WindowRouter.OnWindowPushed<DaggerfallInventoryWindow>(AttachInventoryRepairHoverTracker);
            isRepairHooked = true;
            CustomSkillFrameworkMod.LogTrace("CustomMaterialRegistry.InitializeRepairHook: exit (initialized=true).");
        }

        private static void AttachTradeRepairHoverTracker(DaggerfallTradeWindow tradeWindow)
        {
            if (tradeWindow == null)
                return;

            lastHoveredRepairItem = null;
            tradeWindow.OnItemHover -= OnRepairWindowItemHover;
            tradeWindow.OnItemHover += OnRepairWindowItemHover;
        }

        private static void AttachInventoryRepairHoverTracker(DaggerfallInventoryWindow invWindow)
        {
            if (invWindow == null)
                return;

            invWindow.OnItemHover -= OnRepairItemHover;
            invWindow.OnItemHover += OnRepairItemHover;
        }

        private static void OnRepairWindowItemHover(DaggerfallUnityItem item, DaggerfallInventoryWindow.ItemHoverLocation loc)
        {
            if (item != null)
                lastHoveredRepairItem = item;
        }

        private static void OnRepairItemHover(DaggerfallUnityItem item, DaggerfallInventoryWindow.ItemHoverLocation loc)
        {
            if (item != null)
                lastHoveredRepairItem = item;
        }

        public static DaggerfallUnityItem GetActiveRepairItemContext()
        {
            IUserInterfaceWindow top = DaggerfallUI.UIManager?.TopWindow;
            if (top is DaggerfallTradeWindow || top is DaggerfallInventoryWindow)
                return lastHoveredRepairItem;
            return null;
        }

        public static int ComputeDeterministicMaterialValue(string materialId)
        {
            if (string.IsNullOrWhiteSpace(materialId))
                return 0;

            string normalized = materialId.Trim().ToLowerInvariant();
            unchecked
            {
                uint hash = 2166136261u;
                for (int i = 0; i < normalized.Length; i++)
                {
                    hash ^= normalized[i];
                    hash *= 16777619u;
                }

                // Keep low byte in [16..255] so DFU's GetArmorMaterialName((ArmorMaterialTypes)value)
                // never masks the low nibble into vanilla plate sub-materials (0..9, e.g., Daedric = 9).
                int lowByte = 16 + (int)(hash % 240u);
                int highBlocks = (int)((hash / 240u) % 4194300u);
                return 1024 + (highBlocks * 256) + lowByte;
            }
        }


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

            if (def.MaterialValue == 0)
            {
                int candidate = ComputeDeterministicMaterialValue(def.MaterialId);
                while (byValue.TryGetValue(candidate, out CustomMaterialDefinition existingVal) &&
                       !string.Equals(existingVal.MaterialId, def.MaterialId, StringComparison.OrdinalIgnoreCase))
                {
                    candidate++;
                }
                def.MaterialValue = candidate;
            }
            else if (def.MaterialValue < MinCustomMaterialValue)
            {
                Debug.LogWarning($"[CustomSkillFramework] RegisterMaterial rejected: MaterialValue ({def.MaterialValue}) for '{def.MaterialId}' must be >= {MinCustomMaterialValue} (0..9 are reserved for vanilla materials).");
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.RegisterMaterial: early exit (MaterialValue={def.MaterialValue} < {MinCustomMaterialValue}).");
                return false;
            }

            if (string.IsNullOrWhiteSpace(def.DisplayName))
                def.DisplayName = def.MaterialId;

            if (def.DropWeight < 0f || float.IsNaN(def.DropWeight) || float.IsInfinity(def.DropWeight))
                def.DropWeight = 1.0f;

            if (def.MinPlayerLevel < 1)
                def.MinPlayerLevel = 1;

            if (def.ValueMultiplier <= 0f || float.IsNaN(def.ValueMultiplier) || float.IsInfinity(def.ValueMultiplier))
                def.ValueMultiplier = 1.0f;

            if (def.WeightMultiplier <= 0f || float.IsNaN(def.WeightMultiplier) || float.IsInfinity(def.WeightMultiplier))
                def.WeightMultiplier = 1.0f;

            if (def.ConditionMultiplier <= 0f || float.IsNaN(def.ConditionMultiplier) || float.IsInfinity(def.ConditionMultiplier))
                def.ConditionMultiplier = 1.0f;

            if (def.ConditionLossMultiplier < 0f || float.IsNaN(def.ConditionLossMultiplier) || float.IsInfinity(def.ConditionLossMultiplier))
                def.ConditionLossMultiplier = 1.0f;

            if (def.RepairCostMultiplier < 0f || float.IsNaN(def.RepairCostMultiplier) || float.IsInfinity(def.RepairCostMultiplier))
                def.RepairCostMultiplier = 1.0f;

            if (def.PoisonDurationMultiplier < 0f || float.IsNaN(def.PoisonDurationMultiplier) || float.IsInfinity(def.PoisonDurationMultiplier))
                def.PoisonDurationMultiplier = 1.0f;

            def.PoisonChance = Mathf.Clamp(def.PoisonChance, 0, 100);
            def.EffectChance = Mathf.Clamp(def.EffectChance, 0, 100);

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
            if (replacedLive && !def.IsFallback)
            {
                Debug.LogWarning($"[CustomSkillFramework] Custom material '{def.MaterialId}' (MaterialValue={def.MaterialValue}) replaced an existing definition.");
            }

            CustomMaterialFpsWeaponAtlasHelper.InvalidateMaterial(def.MaterialId);
            CustomMaterialItemTintHelper.InvalidateMaterial(def.MaterialId);
            byId[def.MaterialId] = def;
            byValue[def.MaterialValue] = def;
            CustomMaterialFormulaHooks.EnsureOverridesInstalled();

            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.RegisterMaterial: exit (MaterialId='{def.MaterialId}', MaterialValue={def.MaterialValue}, DisplayName='{def.DisplayName}', replaced={replacedLive}, result=true).");
            return true;
        }

        public static bool RegisterMaterialFromDictionary(Dictionary<string, object> dict)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.RegisterMaterialFromDictionary: enter (keys={dict?.Count ?? 0}).");
            if (dict == null)
            {
                Debug.LogWarning("[CustomSkillFramework] RegisterMaterial rejected: null payload.");
                CustomSkillFrameworkMod.LogTrace("CustomMaterialRegistry.RegisterMaterialFromDictionary: early exit (null dict).");
                return false;
            }

            CustomMaterialDefinition def = CustomMaterialSerializer.ParseNewDefinition(dict);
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
        public static bool UpdateMaterialFromDictionary(Dictionary<string, object> dict)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.UpdateMaterialFromDictionary: enter (keys={dict?.Count ?? 0}).");
            if (dict == null)
            {
                Debug.LogWarning("[CustomSkillFramework] UpdateMaterial rejected: null payload.");
                CustomSkillFrameworkMod.LogTrace("CustomMaterialRegistry.UpdateMaterialFromDictionary: early exit (null dict).");
                return false;
            }
            CustomMaterialDefinition def = null;
            string idQuery = ModPayloadMapper.GetString(dict, "MaterialId", null);
            if (!string.IsNullOrWhiteSpace(idQuery))
            {
                byId.TryGetValue(idQuery.Trim(), out def);
            }
            else if (dict.TryGetValue("MaterialValue", out object valObj) && valObj != null)
            {
                byValue.TryGetValue(Convert.ToInt32(valObj), out def);
            }
            if (def == null)
            {
                Debug.LogWarning("[CustomSkillFramework] UpdateMaterial rejected: target material not found.");
                CustomSkillFrameworkMod.LogTrace("CustomMaterialRegistry.UpdateMaterialFromDictionary: early exit (target material not found).");
                return false;
            }
            CustomMaterialSerializer.ApplyPartialUpdate(def, dict);
            CustomMaterialFpsWeaponAtlasHelper.InvalidateMaterial(def.MaterialId);
            CustomMaterialItemTintHelper.InvalidateMaterial(def.MaterialId);
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.UpdateMaterialFromDictionary: exit (MaterialId='{def.MaterialId}', result=true).");
            return true;
        }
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
        public static CustomMaterialDefinition GetById(string materialId)
        {
            if (string.IsNullOrWhiteSpace(materialId))
                return null;
            byId.TryGetValue(materialId.Trim(), out CustomMaterialDefinition def);
            return def;
        }
        public static CustomMaterialDefinition GetByValue(int materialValue)
        {
            if (materialValue < MinCustomMaterialValue)
                return null;
            byValue.TryGetValue(materialValue, out CustomMaterialDefinition def);
            return def;
        }
        public static CustomMaterialDefinition GetMaterialForItem(DaggerfallUnityItem item)
        {
            if (item == null)
                return null;
            return GetByValue(item.NativeMaterialValue);
        }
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
        // Backward-compatible forwarding wrapper -> CustomMaterialSerializer.ExportMaterialDictionary
        public static Dictionary<string, object> ExportMaterialDictionary(CustomMaterialDefinition def)
        {
            return CustomMaterialSerializer.ExportMaterialDictionary(def);
        }
        public static List<Dictionary<string, object>> ExportAllMaterialDictionaries()
        {
            var list = new List<Dictionary<string, object>>(byId.Count);
            foreach (var kvp in byId)
            {
                list.Add(CustomMaterialSerializer.ExportMaterialDictionary(kvp.Value));
            }
            return list;
        }
        // Backward-compatible forwarding wrapper -> CustomMaterialEquipmentTracker.GetEquippedCustomMaterials
        public static Dictionary<string, int> GetEquippedCustomMaterials(PlayerEntity player = null)
        {
            return CustomMaterialEquipmentTracker.GetEquippedCustomMaterials(player);
        }
        // Backward-compatible forwarding wrapper -> CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials
        public static void ForceSyncEquippedMaterials(PlayerEntity overridePlayer = null)
        {
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer);
        }
        // Backward-compatible forwarding wrapper -> CustomMaterialCombatResolver.CanMaterialHitTarget
        public static bool CanMaterialHitTarget(CustomMaterialDefinition mat, DaggerfallEntity target)
        {
            return CustomMaterialCombatResolver.CanMaterialHitTarget(mat, target);
        }
        // Backward-compatible forwarding wrapper -> CustomMaterialCombatResolver.ResolveTargetDictionaryValue
        public static int ResolveTargetDictionaryValue(Dictionary<string, int> dict, DaggerfallEntity entity)
        {
            return CustomMaterialCombatResolver.ResolveTargetDictionaryValue(dict, entity);
        }
        // Backward-compatible forwarding wrapper -> CustomMaterialCombatResolver.MatchesTargetKey
        public static bool MatchesTargetKey(DaggerfallEntity entity, string targetKey)
        {
            return CustomMaterialCombatResolver.MatchesTargetKey(entity, targetKey);
        }
        // Backward-compatible forwarding wrapper -> CustomMaterialCombatResolver.GetDistinctEquippedItems
        public static List<DaggerfallUnityItem> GetDistinctEquippedItems(DaggerfallEntity entity)
        {
            return CustomMaterialCombatResolver.GetDistinctEquippedItems(entity);
        }
        // Backward-compatible forwarding wrapper -> CustomMaterialCombatResolver.GetPhysicalDefenseItemsForBodyPart
        public static List<DaggerfallUnityItem> GetPhysicalDefenseItemsForBodyPart(DaggerfallEntity target, int struckBodyPart)
        {
            return CustomMaterialCombatResolver.GetPhysicalDefenseItemsForBodyPart(target, struckBodyPart);
        }
        // Backward-compatible forwarding wrapper -> CustomMaterialCombatResolver.EvaluateStackedDefenseBonus
        public static int EvaluateStackedDefenseBonus(
        DaggerfallEntity target,
        int struckBodyPart,
        bool isPhysicalSlotScoped,
        Func<CustomMaterialDefinition, int> selector)
        {
            return CustomMaterialCombatResolver.EvaluateStackedDefenseBonus(target, struckBodyPart, isPhysicalSlotScoped, selector);
        }
        // Backward-compatible forwarding wrapper -> CustomMaterialCombatResolver.EvaluatePoisonDurationMultiplier
        public static float EvaluatePoisonDurationMultiplier(DaggerfallEntity target)
        {
            return CustomMaterialCombatResolver.EvaluatePoisonDurationMultiplier(target);
        }
        // Backward-compatible forwarding wrapper -> CustomMaterialSerializer.BuildMaterialTooltipSummary
        public static string BuildMaterialTooltipSummary(CustomMaterialDefinition mat)
        {
            return CustomMaterialSerializer.BuildMaterialTooltipSummary(mat);
        }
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

        public static void ClearAllForTests()
        {
            byId.Clear();
            byValue.Clear();
            CustomMaterialEquipmentTracker.ClearCache();
            CustomMaterialFpsWeaponAtlasHelper.ClearCache();
            CustomMaterialItemTintHelper.ClearCache();
            lastHoveredRepairItem = null;
        }
    }
}
