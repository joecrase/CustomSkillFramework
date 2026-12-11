using System;
using System.Collections.Generic;
using UnityEngine;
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

            Dictionary<string, object> serialized = CustomMaterialRegistry.ExportMaterialDictionary(def);
            callBack?.Invoke("GetMaterial", serialized);
        }

        private static void HandleGetRegisteredMaterials(object data, DFModMessageCallback callBack)
        {
            List<Dictionary<string, object>> exported = CustomMaterialRegistry.ExportAllMaterialDictionaries();
            callBack?.Invoke("GetRegisteredMaterials", exported);
        }

        private static void HandleGetEquippedCustomMaterials(object data, DFModMessageCallback callBack)
        {
            Dictionary<string, int> equipped = CustomMaterialRegistry.GetEquippedCustomMaterials();
            callBack?.Invoke("GetEquippedCustomMaterials", equipped);
        }
    }
}
