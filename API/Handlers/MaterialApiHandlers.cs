using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    internal static class MaterialApiHandlers
    {
        public static void Register(Dictionary<string, Action<object, DFModMessageCallback>> table)
        {
            table[ModMessageNames.REGISTER_MATERIAL] = HandleRegisterMaterial;
            table[ModMessageNames.UPDATE_MATERIAL] = HandleUpdateMaterial;
            table[ModMessageNames.UNREGISTER_MATERIAL] = HandleUnregisterMaterial;
            table[ModMessageNames.APPLY_MATERIAL] = HandleApplyMaterial;
            table[ModMessageNames.GET_MATERIAL] = HandleGetMaterial;
            table[ModMessageNames.GET_REGISTERED_MATERIALS] = HandleGetRegisteredMaterials;
            table[ModMessageNames.GET_EQUIPPED_CUSTOM_MATERIALS] = HandleGetEquippedCustomMaterials;
            table[ModMessageNames.ROLL_CUSTOM_MATERIAL_LOOT] = HandleRollCustomMaterialLoot;
            table[ModMessageNames.GET_ITEM_MATERIAL] = HandleGetItemMaterial;
            table[ModMessageNames.GET_MATERIALS_BY_TAG] = HandleGetMaterialsByTag;
            table[ModMessageNames.HAS_MATERIAL] = HandleHasMaterial;
            table[ModMessageNames.CAN_MATERIAL_HIT_TARGET] = HandleCanMaterialHitTarget;
            table[ModMessageNames.CREATE_CUSTOM_MATERIAL_ITEM] = HandleCreateCustomMaterialItem;
        }


        private static void HandleRegisterMaterial(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"MaterialApiHandlers.HandleRegisterMaterial: enter (payloadType='{data?.GetType().Name ?? "null"}').");

            bool success = false;
            if (data is CustomMaterialDefinition def)
            {
                success = CustomMaterialRegistry.RegisterMaterial(def);
            }
            else if (data is Dictionary<string, object> dict)
            {
                success = CustomMaterialRegistry.RegisterMaterialFromDictionary(dict);
            }

            else
            {
                Debug.LogWarning($"[CustomSkillFramework] RegisterMaterial received unsupported payload type: {data?.GetType().Name ?? "null"}");
                CustomSkillFrameworkMod.LogTrace("MaterialApiHandlers.HandleRegisterMaterial: early exit (unsupported payload type).");
            }

            callBack?.Invoke(ModMessageNames.REGISTER_MATERIAL, success);
            CustomSkillFrameworkMod.LogTrace($"MaterialApiHandlers.HandleRegisterMaterial: exit (success={success}).");
        }

        private static void HandleUpdateMaterial(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"MaterialApiHandlers.HandleUpdateMaterial: enter (payloadType='{data?.GetType().Name ?? "null"}').");

            bool success = false;
            if (data is Dictionary<string, object> dict)
            {
                success = CustomMaterialRegistry.UpdateMaterialFromDictionary(dict);
            }
            else
            {
                Debug.LogWarning($"[CustomSkillFramework] UpdateMaterial received unsupported payload type: {data?.GetType().Name ?? "null"}");
                CustomSkillFrameworkMod.LogTrace("MaterialApiHandlers.HandleUpdateMaterial: early exit (unsupported payload type).");
            }

            callBack?.Invoke(ModMessageNames.UPDATE_MATERIAL, success);
            CustomSkillFrameworkMod.LogTrace($"MaterialApiHandlers.HandleUpdateMaterial: exit (success={success}).");
        }

        private static void HandleUnregisterMaterial(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"MaterialApiHandlers.HandleUnregisterMaterial: enter (payloadType='{data?.GetType().Name ?? "null"}').");

            bool removed = false;
            if (data is string materialId)
            {
                removed = CustomMaterialRegistry.UnregisterMaterial(materialId);
            }
            else if (data is int materialValue)
            {
                removed = CustomMaterialRegistry.UnregisterMaterialByValue(materialValue);
            }
            else if (data is Dictionary<string, object> dict)
            {
                if (dict.TryGetValue(ModPayloadKeys.MATERIAL_ID, out object idObj) && idObj is string idStr)
                    removed = CustomMaterialRegistry.UnregisterMaterial(idStr);
                else if (dict.TryGetValue(ModPayloadKeys.MATERIAL_VALUE, out object valObj) && valObj != null)
                    removed = CustomMaterialRegistry.UnregisterMaterialByValue(Convert.ToInt32(valObj));
            }
            else
            {
                Debug.LogWarning($"[CustomSkillFramework] UnregisterMaterial received unsupported payload type: {data?.GetType().Name ?? "null"}");
                CustomSkillFrameworkMod.LogTrace("MaterialApiHandlers.HandleUnregisterMaterial: early exit (unsupported payload type).");
            }

            callBack?.Invoke(ModMessageNames.UNREGISTER_MATERIAL, removed);
            CustomSkillFrameworkMod.LogTrace($"MaterialApiHandlers.HandleUnregisterMaterial: exit (removed={removed}).");
        }
        private static void HandleApplyMaterial(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"MaterialApiHandlers.HandleApplyMaterial: enter (payloadType='{data?.GetType().Name ?? "null"}').");

            bool success = false;
            if (data is Dictionary<string, object> dict)
            {
                DaggerfallUnityItem item = dict.TryGetValue(ModPayloadKeys.ITEM, out object itemObj) ? itemObj as DaggerfallUnityItem : null;
                if (item == null)
                {
                    Debug.LogWarning("[CustomSkillFramework] ApplyMaterial rejected: missing or invalid 'Item' (DaggerfallUnityItem).");
                    CustomSkillFrameworkMod.LogTrace("MaterialApiHandlers.HandleApplyMaterial: early exit (missing Item).");
                }
                else if (dict.TryGetValue(ModPayloadKeys.MATERIAL_ID, out object idObj) && idObj is string idStr && !string.IsNullOrWhiteSpace(idStr))
                {
                    success = CustomMaterialRegistry.ApplyMaterial(item, idStr);
                }
                else if (dict.TryGetValue(ModPayloadKeys.MATERIAL_VALUE, out object valObj) && valObj != null)
                {
                    success = CustomMaterialRegistry.ApplyMaterialByValue(item, Convert.ToInt32(valObj));
                }
                else
                {
                    Debug.LogWarning("[CustomSkillFramework] ApplyMaterial rejected: missing 'MaterialId' or 'MaterialValue'.");
                    CustomSkillFrameworkMod.LogTrace("MaterialApiHandlers.HandleApplyMaterial: early exit (missing MaterialId/MaterialValue).");
                }
            }
            else if (data is object[] arr && arr.Length >= 2 && arr[0] is DaggerfallUnityItem arrItem)
            {
                if (arr[1] is string arrId)
                    success = CustomMaterialRegistry.ApplyMaterial(arrItem, arrId);
                else if (arr[1] != null)
                    success = CustomMaterialRegistry.ApplyMaterialByValue(arrItem, Convert.ToInt32(arr[1]));
            }
            else
            {
                Debug.LogWarning($"[CustomSkillFramework] ApplyMaterial received unsupported payload type: {data?.GetType().Name ?? "null"}");
                CustomSkillFrameworkMod.LogTrace("MaterialApiHandlers.HandleApplyMaterial: early exit (unsupported payload type).");
            }

            callBack?.Invoke(ModMessageNames.APPLY_MATERIAL, success);
            CustomSkillFrameworkMod.LogTrace($"MaterialApiHandlers.HandleApplyMaterial: exit (success={success}).");
        }

        private static void HandleGetMaterial(object data, DFModMessageCallback callBack)
        {
            CustomMaterialDefinition def = null;
            if (data is string idStr)
                def = CustomMaterialRegistry.GetById(idStr);
            else if (data is int valInt)
                def = CustomMaterialRegistry.GetByValue(valInt);
            else if (data is Dictionary<string, object> dict)
            {
                if (dict.TryGetValue(ModPayloadKeys.MATERIAL_ID, out object idObj) && idObj is string dictId)
                    def = CustomMaterialRegistry.GetById(dictId);
                else if (dict.TryGetValue(ModPayloadKeys.MATERIAL_VALUE, out object valObj) && valObj != null)
                    def = CustomMaterialRegistry.GetByValue(Convert.ToInt32(valObj));
            }

            Dictionary<string, object> serialized = CustomMaterialExporter.ExportMaterialDictionary(def);
            callBack?.Invoke(ModMessageNames.GET_MATERIAL, serialized);
        }

        private static void HandleGetRegisteredMaterials(object data, DFModMessageCallback callBack)
        {
            List<Dictionary<string, object>> exported = CustomMaterialRegistry.ExportAllMaterialDictionaries();
            callBack?.Invoke(ModMessageNames.GET_REGISTERED_MATERIALS, exported);
        }

        private static void HandleGetEquippedCustomMaterials(object data, DFModMessageCallback callBack)
        {
            Dictionary<string, int> equipped = CustomMaterialEquipmentTracker.GetEquippedCustomMaterials();
            callBack?.Invoke(ModMessageNames.GET_EQUIPPED_CUSTOM_MATERIALS, equipped);
        }
        private static void HandleRollCustomMaterialLoot(object data, DFModMessageCallback callBack)
        {
            int converted = 0;
            if (data is ItemCollection directCollection)
            {
                converted = CustomMaterialLootHook.ProcessItemCollection(directCollection);
            }
            else if (data is Dictionary<string, object> dict &&
                     dict.TryGetValue(ModPayloadKeys.ITEMS, out object itemsObj) &&
                     itemsObj is ItemCollection collection)
            {
                bool forShop = ModPayloadMapper.GetBool(dict, ModPayloadKeys.FOR_SHOP, false);
                float? overrideChance = dict.ContainsKey(ModPayloadKeys.CONVERSION_CHANCE) && dict[ModPayloadKeys.CONVERSION_CHANCE] != null
                    ? (float?)ModPayloadMapper.GetFloat(dict, ModPayloadKeys.CONVERSION_CHANCE, 0f)
                    : null;
                int? overrideLevel = dict.ContainsKey(ModPayloadKeys.PLAYER_LEVEL) && dict[ModPayloadKeys.PLAYER_LEVEL] != null
                    ? (int?)ModPayloadMapper.GetInt(dict, ModPayloadKeys.PLAYER_LEVEL, 1)
                    : null;
                converted = CustomMaterialLootHook.ProcessItemCollection(collection, forShop, overrideChance, overrideLevel);
            }

            callBack?.Invoke(ModMessageNames.ROLL_CUSTOM_MATERIAL_LOOT, converted);
        }

        private static void HandleGetItemMaterial(object data, DFModMessageCallback callBack)
        {
            DaggerfallUnityItem item = data as DaggerfallUnityItem;
            if (item == null && data is Dictionary<string, object> dict && dict.TryGetValue(ModPayloadKeys.ITEM, out object itemObj))
                item = itemObj as DaggerfallUnityItem;

            CustomMaterialDefinition def = item != null ? CustomMaterialRegistry.GetMaterialForItem(item) : null;
            callBack?.Invoke(ModMessageNames.GET_ITEM_MATERIAL, CustomMaterialExporter.ExportMaterialDictionary(def));
        }

        private static void HandleGetMaterialsByTag(object data, DFModMessageCallback callBack)
        {
            string tag = data as string;
            if (string.IsNullOrWhiteSpace(tag) && data is Dictionary<string, object> dict)
                tag = ModPayloadMapper.GetString(dict, ModPayloadKeys.TAG, null);

            var results = new List<Dictionary<string, object>>();
            if (!string.IsNullOrWhiteSpace(tag) && CustomMaterialRegistry.HasAnyMaterials)
            {
                string trimmedTag = tag.Trim();
                foreach (var kvp in CustomMaterialRegistry.DefinitionsById)
                {
                    CustomMaterialDefinition def = kvp.Value;
                    if (def?.Tags == null)
                        continue;

                    for (int i = 0; i < def.Tags.Count; i++)
                    {
                        if (string.Equals(def.Tags[i], trimmedTag, StringComparison.OrdinalIgnoreCase))
                        {
                            Dictionary<string, object> exported = CustomMaterialExporter.ExportMaterialDictionary(def);
                            if (exported != null)
                                results.Add(exported);
                            break;
                        }
                    }
                }
            }

            callBack?.Invoke(ModMessageNames.GET_MATERIALS_BY_TAG, results);
        }

        private static void HandleHasMaterial(object data, DFModMessageCallback callBack)
        {
            bool exists = false;
            if (data is string idStr)
                exists = CustomMaterialRegistry.GetById(idStr) != null;
            else if (data is int valInt)
                exists = CustomMaterialRegistry.GetByValue(valInt) != null;
            else if (data is DaggerfallUnityItem item)
                exists = CustomMaterialRegistry.GetMaterialForItem(item) != null;
            else if (data is Dictionary<string, object> dict)
            {
                if (dict.TryGetValue(ModPayloadKeys.ITEM, out object itemObj) && itemObj is DaggerfallUnityItem dictItem)
                    exists = CustomMaterialRegistry.GetMaterialForItem(dictItem) != null;
                else if (dict.TryGetValue(ModPayloadKeys.MATERIAL_ID, out object idObj) && idObj is string dictId)
                    exists = CustomMaterialRegistry.GetById(dictId) != null;
                else if (dict.TryGetValue(ModPayloadKeys.MATERIAL_VALUE, out object valObj) && valObj != null)
                    exists = CustomMaterialRegistry.GetByValue(Convert.ToInt32(valObj)) != null;
            }

            callBack?.Invoke(ModMessageNames.HAS_MATERIAL, exists);
        }

        private static void HandleCanMaterialHitTarget(object data, DFModMessageCallback callBack)
        {
            bool canHit = true;
            if (data is Dictionary<string, object> dict)
            {
                DaggerfallEntity target = dict.TryGetValue(ModPayloadKeys.TARGET, out object targetObj) ? targetObj as DaggerfallEntity : null;
                CustomMaterialDefinition mat = null;

                if (dict.TryGetValue(ModPayloadKeys.ITEM, out object itemObj) && itemObj is DaggerfallUnityItem item)
                {
                    mat = CustomMaterialRegistry.GetMaterialForItem(item);
                    if (mat == null && target != null)
                        canHit = target.MinMetalToHit <= (WeaponMaterialTypes)item.NativeMaterialValue;
                }
                else if (dict.TryGetValue(ModPayloadKeys.MATERIAL_ID, out object idObj) && idObj is string idStr)
                {
                    mat = CustomMaterialRegistry.GetById(idStr);
                }
                else if (dict.TryGetValue(ModPayloadKeys.MATERIAL_VALUE, out object valObj) && valObj != null)
                {
                    mat = CustomMaterialRegistry.GetByValue(Convert.ToInt32(valObj));
                }

                if (mat != null && target != null)
                    canHit = CustomMaterialTargetResolver.CanMaterialHitTarget(mat, target);
            }

            callBack?.Invoke(ModMessageNames.CAN_MATERIAL_HIT_TARGET, canHit);
        }

        private static void HandleCreateCustomMaterialItem(object data, DFModMessageCallback callBack)
        {
            DaggerfallUnityItem created = null;
            if (data is Dictionary<string, object> dict)
            {
                ItemGroups group = ModPayloadMapper.ParseEnum(dict, ModPayloadKeys.ITEM_GROUP, ItemGroups.None);
                int templateIndex = ModPayloadMapper.GetInt(dict, ModPayloadKeys.TEMPLATE_INDEX, -1);
                int count = Mathf.Max(1, ModPayloadMapper.GetInt(dict, ModPayloadKeys.COUNT, 1));

                CustomMaterialDefinition mat = null;
                if (dict.TryGetValue(ModPayloadKeys.MATERIAL_ID, out object idObj) && idObj is string idStr)
                    mat = CustomMaterialRegistry.GetById(idStr);
                else if (dict.TryGetValue(ModPayloadKeys.MATERIAL_VALUE, out object valObj) && valObj != null)
                    mat = CustomMaterialRegistry.GetByValue(Convert.ToInt32(valObj));

                if (group != ItemGroups.None && templateIndex >= 0 && mat != null)
                {
                    if (group == ItemGroups.Armor)
                    {
                        PlayerEntity player = GameManager.Instance?.PlayerEntity;
                        Genders gender = ModPayloadMapper.ParseEnum(dict, ModPayloadKeys.GENDER, player?.Gender ?? Genders.Male);
                        Races race = ModPayloadMapper.ParseEnum(dict, ModPayloadKeys.RACE, player?.Race ?? Races.Breton);
                        created = ItemBuilder.CreateArmor(gender, race, (Armor)templateIndex, ArmorMaterialTypes.Iron);
                    }
                    else
                    {
                        created = ItemBuilder.CreateItem(group, templateIndex);
                    }

                    if (created != null)
                    {
                        if (count > 1 && created.IsStackable())
                            created.stackCount = count;

                        if (!CustomMaterialItemApplier.ApplyDefinitionToItem(created, mat))
                            created = null;
                    }
                }
            }

            callBack?.Invoke(ModMessageNames.CREATE_CUSTOM_MATERIAL_ITEM, created);
        }
    }
}
