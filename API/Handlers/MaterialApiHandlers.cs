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
            table["RegisterMaterial"] = HandleRegisterMaterial;
            table["UpdateMaterial"] = HandleUpdateMaterial;
            table["UnregisterMaterial"] = HandleUnregisterMaterial;
            table["ApplyMaterial"] = HandleApplyMaterial;
            table["GetMaterial"] = HandleGetMaterial;
            table["GetRegisteredMaterials"] = HandleGetRegisteredMaterials;
            table["GetEquippedCustomMaterials"] = HandleGetEquippedCustomMaterials;
            table["RollCustomMaterialLoot"] = HandleRollCustomMaterialLoot;
            table["GetItemMaterial"] = HandleGetItemMaterial;
            table["GetMaterialsByTag"] = HandleGetMaterialsByTag;
            table["HasMaterial"] = HandleHasMaterial;
            table["CanMaterialHitTarget"] = HandleCanMaterialHitTarget;
            table["CreateCustomMaterialItem"] = HandleCreateCustomMaterialItem;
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

            callBack?.Invoke("RegisterMaterial", success);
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

            callBack?.Invoke("UpdateMaterial", success);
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
                if (dict.TryGetValue("MaterialId", out object idObj) && idObj is string idStr)
                    removed = CustomMaterialRegistry.UnregisterMaterial(idStr);
                else if (dict.TryGetValue("MaterialValue", out object valObj) && valObj != null)
                    removed = CustomMaterialRegistry.UnregisterMaterialByValue(Convert.ToInt32(valObj));
            }
            else
            {
                Debug.LogWarning($"[CustomSkillFramework] UnregisterMaterial received unsupported payload type: {data?.GetType().Name ?? "null"}");
                CustomSkillFrameworkMod.LogTrace("MaterialApiHandlers.HandleUnregisterMaterial: early exit (unsupported payload type).");
            }

            callBack?.Invoke("UnregisterMaterial", removed);
            CustomSkillFrameworkMod.LogTrace($"MaterialApiHandlers.HandleUnregisterMaterial: exit (removed={removed}).");
        }

        private static void HandleApplyMaterial(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"MaterialApiHandlers.HandleApplyMaterial: enter (payloadType='{data?.GetType().Name ?? "null"}').");

            bool success = false;
            if (data is Dictionary<string, object> dict)
            {
                DaggerfallUnityItem item = dict.TryGetValue("Item", out object itemObj) ? itemObj as DaggerfallUnityItem : null;
                if (item == null)
                {
                    Debug.LogWarning("[CustomSkillFramework] ApplyMaterial rejected: missing or invalid 'Item' (DaggerfallUnityItem).");
                    CustomSkillFrameworkMod.LogTrace("MaterialApiHandlers.HandleApplyMaterial: early exit (missing Item).");
                }
                else if (dict.TryGetValue("MaterialId", out object idObj) && idObj is string idStr && !string.IsNullOrWhiteSpace(idStr))
                {
                    success = CustomMaterialRegistry.ApplyMaterial(item, idStr);
                }
                else if (dict.TryGetValue("MaterialValue", out object valObj) && valObj != null)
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

            callBack?.Invoke("ApplyMaterial", success);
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
                if (dict.TryGetValue("MaterialId", out object idObj) && idObj is string dictId)
                    def = CustomMaterialRegistry.GetById(dictId);
                else if (dict.TryGetValue("MaterialValue", out object valObj) && valObj != null)
                    def = CustomMaterialRegistry.GetByValue(Convert.ToInt32(valObj));
            }

            Dictionary<string, object> serialized = CustomMaterialExporter.ExportMaterialDictionary(def);
            callBack?.Invoke("GetMaterial", serialized);
        }

        private static void HandleGetRegisteredMaterials(object data, DFModMessageCallback callBack)
        {
            List<Dictionary<string, object>> exported = CustomMaterialRegistry.ExportAllMaterialDictionaries();
            callBack?.Invoke("GetRegisteredMaterials", exported);
        }

        private static void HandleGetEquippedCustomMaterials(object data, DFModMessageCallback callBack)
        {
            Dictionary<string, int> equipped = CustomMaterialEquipmentTracker.GetEquippedCustomMaterials();
            callBack?.Invoke("GetEquippedCustomMaterials", equipped);
        }
        private static void HandleRollCustomMaterialLoot(object data, DFModMessageCallback callBack)
        {
            int converted = 0;
            if (data is ItemCollection directCollection)
            {
                converted = CustomMaterialLootHook.ProcessItemCollection(directCollection);
            }
            else if (data is Dictionary<string, object> dict &&
                     dict.TryGetValue("Items", out object itemsObj) &&
                     itemsObj is ItemCollection collection)
            {
                bool forShop = ModPayloadMapper.GetBool(dict, "ForShop", false);
                float? overrideChance = dict.ContainsKey("ConversionChance") && dict["ConversionChance"] != null
                    ? (float?)ModPayloadMapper.GetFloat(dict, "ConversionChance", 0f)
                    : null;
                int? overrideLevel = dict.ContainsKey("PlayerLevel") && dict["PlayerLevel"] != null
                    ? (int?)ModPayloadMapper.GetInt(dict, "PlayerLevel", 1)
                    : null;
                converted = CustomMaterialLootHook.ProcessItemCollection(collection, forShop, overrideChance, overrideLevel);
            }

            callBack?.Invoke("RollCustomMaterialLoot", converted);
        }

        private static void HandleGetItemMaterial(object data, DFModMessageCallback callBack)
        {
            DaggerfallUnityItem item = data as DaggerfallUnityItem;
            if (item == null && data is Dictionary<string, object> dict && dict.TryGetValue("Item", out object itemObj))
                item = itemObj as DaggerfallUnityItem;

            CustomMaterialDefinition def = item != null ? CustomMaterialRegistry.GetMaterialForItem(item) : null;
            callBack?.Invoke("GetItemMaterial", CustomMaterialExporter.ExportMaterialDictionary(def));
        }

        private static void HandleGetMaterialsByTag(object data, DFModMessageCallback callBack)
        {
            string tag = data as string;
            if (string.IsNullOrWhiteSpace(tag) && data is Dictionary<string, object> dict)
                tag = ModPayloadMapper.GetString(dict, "Tag", null);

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

            callBack?.Invoke("GetMaterialsByTag", results);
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
                if (dict.TryGetValue("Item", out object itemObj) && itemObj is DaggerfallUnityItem dictItem)
                    exists = CustomMaterialRegistry.GetMaterialForItem(dictItem) != null;
                else if (dict.TryGetValue("MaterialId", out object idObj) && idObj is string dictId)
                    exists = CustomMaterialRegistry.GetById(dictId) != null;
                else if (dict.TryGetValue("MaterialValue", out object valObj) && valObj != null)
                    exists = CustomMaterialRegistry.GetByValue(Convert.ToInt32(valObj)) != null;
            }

            callBack?.Invoke("HasMaterial", exists);
        }

        private static void HandleCanMaterialHitTarget(object data, DFModMessageCallback callBack)
        {
            bool canHit = true;
            if (data is Dictionary<string, object> dict)
            {
                DaggerfallEntity target = dict.TryGetValue("Target", out object targetObj) ? targetObj as DaggerfallEntity : null;
                CustomMaterialDefinition mat = null;

                if (dict.TryGetValue("Item", out object itemObj) && itemObj is DaggerfallUnityItem item)
                {
                    mat = CustomMaterialRegistry.GetMaterialForItem(item);
                    if (mat == null && target != null)
                        canHit = target.MinMetalToHit <= (WeaponMaterialTypes)item.NativeMaterialValue;
                }
                else if (dict.TryGetValue("MaterialId", out object idObj) && idObj is string idStr)
                {
                    mat = CustomMaterialRegistry.GetById(idStr);
                }
                else if (dict.TryGetValue("MaterialValue", out object valObj) && valObj != null)
                {
                    mat = CustomMaterialRegistry.GetByValue(Convert.ToInt32(valObj));
                }

                if (mat != null && target != null)
                    canHit = CustomMaterialTargetResolver.CanMaterialHitTarget(mat, target);
            }

            callBack?.Invoke("CanMaterialHitTarget", canHit);
        }

        private static void HandleCreateCustomMaterialItem(object data, DFModMessageCallback callBack)
        {
            DaggerfallUnityItem created = null;
            if (data is Dictionary<string, object> dict)
            {
                ItemGroups group = ModPayloadMapper.ParseEnum(dict, "ItemGroup", ItemGroups.None);
                int templateIndex = ModPayloadMapper.GetInt(dict, "TemplateIndex", -1);
                int count = Mathf.Max(1, ModPayloadMapper.GetInt(dict, "Count", 1));

                CustomMaterialDefinition mat = null;
                if (dict.TryGetValue("MaterialId", out object idObj) && idObj is string idStr)
                    mat = CustomMaterialRegistry.GetById(idStr);
                else if (dict.TryGetValue("MaterialValue", out object valObj) && valObj != null)
                    mat = CustomMaterialRegistry.GetByValue(Convert.ToInt32(valObj));

                if (group != ItemGroups.None && templateIndex >= 0 && mat != null)
                {
                    if (group == ItemGroups.Armor)
                    {
                        PlayerEntity player = GameManager.Instance?.PlayerEntity;
                        Genders gender = ModPayloadMapper.ParseEnum(dict, "Gender", player?.Gender ?? Genders.Male);
                        Races race = ModPayloadMapper.ParseEnum(dict, "Race", player?.Race ?? Races.Breton);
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

            callBack?.Invoke("CreateCustomMaterialItem", created);
        }
    }
}
