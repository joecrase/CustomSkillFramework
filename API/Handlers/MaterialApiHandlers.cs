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
            table[ModMessageNames.GET_MATERIAL] = MaterialQueryHandlers.HandleGetMaterial;
            table[ModMessageNames.GET_REGISTERED_MATERIALS] = MaterialQueryHandlers.HandleGetRegisteredMaterials;
            table[ModMessageNames.GET_EQUIPPED_CUSTOM_MATERIALS] = MaterialQueryHandlers.HandleGetEquippedCustomMaterials;
            table[ModMessageNames.ROLL_CUSTOM_MATERIAL_LOOT] = HandleRollCustomMaterialLoot;
            table[ModMessageNames.GET_ITEM_MATERIAL] = MaterialQueryHandlers.HandleGetItemMaterial;
            table[ModMessageNames.GET_MATERIALS_BY_TAG] = MaterialQueryHandlers.HandleGetMaterialsByTag;
            table[ModMessageNames.HAS_MATERIAL] = MaterialQueryHandlers.HandleHasMaterial;
            table[ModMessageNames.CAN_MATERIAL_HIT_TARGET] = MaterialQueryHandlers.HandleCanMaterialHitTarget;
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
                success = ApplyMaterialFromDictionary(dict);
            }
            else if (data is object[] arr)
            {
                success = ApplyMaterialFromArray(arr);
            }
            else
            {
                Debug.LogWarning($"[CustomSkillFramework] ApplyMaterial received unsupported payload type: {data?.GetType().Name ?? "null"}");
                CustomSkillFrameworkMod.LogTrace("MaterialApiHandlers.HandleApplyMaterial: early exit (unsupported payload type).");
            }

            callBack?.Invoke(ModMessageNames.APPLY_MATERIAL, success);
            CustomSkillFrameworkMod.LogTrace($"MaterialApiHandlers.HandleApplyMaterial: exit (success={success}).");
        }

        private static bool ApplyMaterialFromDictionary(Dictionary<string, object> dict)
        {
            DaggerfallUnityItem item = dict.TryGetValue(ModPayloadKeys.ITEM, out object itemObj) ? itemObj as DaggerfallUnityItem : null;
            if (item == null)
            {
                Debug.LogWarning("[CustomSkillFramework] ApplyMaterial rejected: missing or invalid 'Item' (DaggerfallUnityItem).");
                CustomSkillFrameworkMod.LogTrace("MaterialApiHandlers.HandleApplyMaterial: early exit (missing Item).");
                return false;
            }

            if (dict.TryGetValue(ModPayloadKeys.MATERIAL_ID, out object idObj) && idObj is string idStr && !string.IsNullOrWhiteSpace(idStr))
                return CustomMaterialRegistry.ApplyMaterial(item, idStr);

            if (dict.TryGetValue(ModPayloadKeys.MATERIAL_VALUE, out object valObj) && valObj != null)
                return CustomMaterialRegistry.ApplyMaterialByValue(item, Convert.ToInt32(valObj));

            Debug.LogWarning("[CustomSkillFramework] ApplyMaterial rejected: missing 'MaterialId' or 'MaterialValue'.");
            CustomSkillFrameworkMod.LogTrace("MaterialApiHandlers.HandleApplyMaterial: early exit (missing MaterialId/MaterialValue).");
            return false;
        }

        private static bool ApplyMaterialFromArray(object[] arr)
        {
            if (arr.Length < 2 || !(arr[0] is DaggerfallUnityItem arrItem))
                return false;

            if (arr[1] is string arrId)
                return CustomMaterialRegistry.ApplyMaterial(arrItem, arrId);
            if (arr[1] != null)
                return CustomMaterialRegistry.ApplyMaterialByValue(arrItem, Convert.ToInt32(arr[1]));

            return false;
        }
        internal static CustomMaterialDefinition ResolveMaterialFromDictionary(Dictionary<string, object> dict)
        {
            if (dict == null)
                return null;

            if (dict.TryGetValue(ModPayloadKeys.MATERIAL_ID, out object idObj) && idObj is string idStr)
                return CustomMaterialRegistry.GetById(idStr);
            if (dict.TryGetValue(ModPayloadKeys.MATERIAL_VALUE, out object valObj) && valObj != null)
                return CustomMaterialRegistry.GetByValue(Convert.ToInt32(valObj));

            return null;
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

        private static void HandleCreateCustomMaterialItem(object data, DFModMessageCallback callBack)
        {
            DaggerfallUnityItem created = data is Dictionary<string, object> dict
                ? CreateCustomMaterialItemFromDictionary(dict)
                : null;

            callBack?.Invoke(ModMessageNames.CREATE_CUSTOM_MATERIAL_ITEM, created);
        }

        private static DaggerfallUnityItem CreateCustomMaterialItemFromDictionary(Dictionary<string, object> dict)
        {
            ItemGroups group = ModPayloadMapper.ParseEnum(dict, ModPayloadKeys.ITEM_GROUP, ItemGroups.None);
            int templateIndex = ModPayloadMapper.GetInt(dict, ModPayloadKeys.TEMPLATE_INDEX, -1);
            CustomMaterialDefinition mat = ResolveMaterialFromDictionary(dict);
            if (group == ItemGroups.None || templateIndex < 0 || mat == null)
                return null;

            DaggerfallUnityItem created = InstantiateBaseItemForMaterial(dict, group, templateIndex);
            if (created == null)
                return null;

            int count = Mathf.Max(1, ModPayloadMapper.GetInt(dict, ModPayloadKeys.COUNT, 1));
            if (count > 1 && created.IsStackable())
                created.stackCount = count;

            return CustomMaterialItemApplier.ApplyDefinitionToItem(created, mat) ? created : null;
        }

        private static DaggerfallUnityItem InstantiateBaseItemForMaterial(Dictionary<string, object> dict, ItemGroups group, int templateIndex)
        {
            if (group != ItemGroups.Armor)
                return ItemBuilder.CreateItem(group, templateIndex);

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            Genders gender = ModPayloadMapper.ParseEnum(dict, ModPayloadKeys.GENDER, player?.Gender ?? Genders.Male);
            Races race = ModPayloadMapper.ParseEnum(dict, ModPayloadKeys.RACE, player?.Race ?? Races.Breton);
            return ItemBuilder.CreateArmor(gender, race, (Armor)templateIndex, ArmorMaterialTypes.Iron);
        }
    }
}
