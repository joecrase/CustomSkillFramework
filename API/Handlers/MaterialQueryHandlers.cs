using System;
using System.Collections.Generic;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    internal static class MaterialQueryHandlers
    {
        /// <summary>
        /// Handles the <see cref="ModMessageNames.GET_MATERIAL"/> mod message by resolving a registered
        /// custom material definition and returning its exported dictionary representation.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Accepts a string material ID, an integer material value, or a payload dictionary containing
        /// <see cref="ModPayloadKeys.MATERIAL_ID"/> or <see cref="ModPayloadKeys.MATERIAL_VALUE"/>.
        /// </para>
        /// </remarks>
        /// <param name="data">
        /// The incoming mod message payload identifying the material to look up.
        /// </param>
        /// <param name="callBack">
        /// Optional callback invoked with <see cref="ModMessageNames.GET_MATERIAL"/> and the exported
        /// <see cref="Dictionary{TKey, TValue}"/> (or <see langword="null"/> if not found).
        /// </param>
        /// <seealso cref="HandleGetRegisteredMaterials"/>
        /// <seealso cref="HandleHasMaterial"/>
        public static void HandleGetMaterial(object data, DFModMessageCallback callBack)
        {
            CustomMaterialDefinition def = null;
            if (data is string idStr)
                def = CustomMaterialRegistry.GetById(idStr);
            else if (data is int valInt)
                def = CustomMaterialRegistry.GetByValue(valInt);
            else if (data is Dictionary<string, object> dict)
                def = MaterialApiHandlers.ResolveMaterialFromDictionary(dict);

            Dictionary<string, object> serialized = CustomMaterialExporter.ExportMaterialDictionary(def);
            callBack?.Invoke(ModMessageNames.GET_MATERIAL, serialized);
        }

        /// <summary>
        /// Handles the <see cref="ModMessageNames.GET_REGISTERED_MATERIALS"/> mod message by exporting
        /// all currently registered custom material definitions.
        /// </summary>
        /// <param name="data">
        /// Unused payload parameter required by the <see cref="ModManager"/> handler signature.
        /// </param>
        /// <param name="callBack">
        /// Optional callback invoked with <see cref="ModMessageNames.GET_REGISTERED_MATERIALS"/> and a
        /// <see cref="List{T}"/> of exported material dictionaries.
        /// </param>
        /// <seealso cref="HandleGetMaterial"/>
        public static void HandleGetRegisteredMaterials(object data, DFModMessageCallback callBack)
        {
            List<Dictionary<string, object>> exported = CustomMaterialRegistry.ExportAllMaterialDictionaries();
            callBack?.Invoke(ModMessageNames.GET_REGISTERED_MATERIALS, exported);
        }

        /// <summary>
        /// Handles the <see cref="ModMessageNames.GET_EQUIPPED_CUSTOM_MATERIALS"/> mod message by returning
        /// a map of equipped custom material IDs to their equipped piece counts on the active player.
        /// </summary>
        /// <param name="data">
        /// Unused payload parameter required by the <see cref="ModManager"/> handler signature.
        /// </param>
        /// <param name="callBack">
        /// Optional callback invoked with <see cref="ModMessageNames.GET_EQUIPPED_CUSTOM_MATERIALS"/> and a
        /// <see cref="Dictionary{TKey, TValue}"/> mapping material IDs to equipped piece counts.
        /// </param>
        /// <seealso cref="CustomMaterialEquipmentTracker.GetEquippedCustomMaterials"/>
        public static void HandleGetEquippedCustomMaterials(object data, DFModMessageCallback callBack)
        {
            Dictionary<string, int> equipped = CustomMaterialEquipmentTracker.GetEquippedCustomMaterials();
            callBack?.Invoke(ModMessageNames.GET_EQUIPPED_CUSTOM_MATERIALS, equipped);
        }

        /// <summary>
        /// Handles the <see cref="ModMessageNames.GET_ITEM_MATERIAL"/> mod message by resolving the
        /// custom material applied to a specific <see cref="DaggerfallUnityItem"/> instance.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Accepts either a direct <see cref="DaggerfallUnityItem"/> instance or a payload dictionary
        /// containing an <see cref="ModPayloadKeys.ITEM"/> entry.
        /// </para>
        /// </remarks>
        /// <param name="data">
        /// A <see cref="DaggerfallUnityItem"/> or a dictionary containing <see cref="ModPayloadKeys.ITEM"/>.
        /// </param>
        /// <param name="callBack">
        /// Optional callback invoked with <see cref="ModMessageNames.GET_ITEM_MATERIAL"/> and the exported
        /// material dictionary, or <see langword="null"/> if the item uses a vanilla material.
        /// </param>
        /// <seealso cref="HandleHasMaterial"/>
        public static void HandleGetItemMaterial(object data, DFModMessageCallback callBack)
        {
            DaggerfallUnityItem item = data as DaggerfallUnityItem;
            if (item == null && data is Dictionary<string, object> dict && dict.TryGetValue(ModPayloadKeys.ITEM, out object itemObj))
                item = itemObj as DaggerfallUnityItem;

            CustomMaterialDefinition def = item != null ? CustomMaterialRegistry.GetMaterialForItem(item) : null;
            callBack?.Invoke(ModMessageNames.GET_ITEM_MATERIAL, CustomMaterialExporter.ExportMaterialDictionary(def));
        }

        /// <summary>
        /// Handles the <see cref="ModMessageNames.GET_MATERIALS_BY_TAG"/> mod message by returning all
        /// registered custom materials whose tag list contains the requested tag (case-insensitive).
        /// </summary>
        /// <param name="data">
        /// A tag <see cref="string"/> or a dictionary containing <see cref="ModPayloadKeys.TAG"/>.
        /// </param>
        /// <param name="callBack">
        /// Optional callback invoked with <see cref="ModMessageNames.GET_MATERIALS_BY_TAG"/> and a
        /// <see cref="List{T}"/> of matching exported material dictionaries.
        /// </param>
        /// <seealso cref="DefinitionHasTag"/>
        public static void HandleGetMaterialsByTag(object data, DFModMessageCallback callBack)
        {
            string tag = data as string;
            if (string.IsNullOrWhiteSpace(tag) && data is Dictionary<string, object> dict)
                tag = ModPayloadMapper.GetString(dict, ModPayloadKeys.TAG, null);

            var results = new List<Dictionary<string, object>>();
            if (!string.IsNullOrWhiteSpace(tag) && CustomMaterialRegistry.HasAnyMaterials)
            {
                // Trim incoming tag once before scanning registered definitions
                string trimmedTag = tag.Trim();
                foreach (var kvp in CustomMaterialRegistry.DefinitionsById)
                {
                    CustomMaterialDefinition def = kvp.Value;
                    if (DefinitionHasTag(def, trimmedTag))
                    {
                        Dictionary<string, object> exported = CustomMaterialExporter.ExportMaterialDictionary(def);
                        if (exported != null)
                            results.Add(exported);
                    }
                }
            }

            callBack?.Invoke(ModMessageNames.GET_MATERIALS_BY_TAG, results);
        }

        /// <summary>
        /// Handles the <see cref="ModMessageNames.HAS_MATERIAL"/> mod message by checking whether a
        /// custom material exists by ID, numeric material value, item instance, or payload dictionary.
        /// </summary>
        /// <param name="data">
        /// A material ID <see cref="string"/>, material <see cref="int"/> value,
        /// <see cref="DaggerfallUnityItem"/>, or dictionary payload.
        /// </param>
        /// <param name="callBack">
        /// Optional callback invoked with <see cref="ModMessageNames.HAS_MATERIAL"/> and a
        /// <see cref="bool"/> indicating whether a matching custom material was found.
        /// </param>
        /// <seealso cref="HasMaterialInDictionary"/>
        public static void HandleHasMaterial(object data, DFModMessageCallback callBack)
        {
            bool exists = false;
            if (data is string idStr)
                exists = CustomMaterialRegistry.GetById(idStr) != null;
            else if (data is int valInt)
                exists = CustomMaterialRegistry.GetByValue(valInt) != null;
            else if (data is DaggerfallUnityItem item)
                exists = CustomMaterialRegistry.GetMaterialForItem(item) != null;
            else if (data is Dictionary<string, object> dict)
                exists = HasMaterialInDictionary(dict);

            callBack?.Invoke(ModMessageNames.HAS_MATERIAL, exists);
        }

        /// <summary>
        /// Handles the <see cref="ModMessageNames.CAN_MATERIAL_HIT_TARGET"/> mod message by evaluating
        /// whether a custom material or item bypasses a target entity's weapon-material immunity.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Returns <see langword="true"/> by default when <paramref name="data"/> is not a dictionary
        /// or omits a target entity, preserving permissive hit behavior for incomplete payloads.
        /// </para>
        /// </remarks>
        /// <param name="data">
        /// A dictionary payload containing <see cref="ModPayloadKeys.TARGET"/> alongside
        /// <see cref="ModPayloadKeys.ITEM"/>, <see cref="ModPayloadKeys.MATERIAL_ID"/>, or
        /// <see cref="ModPayloadKeys.MATERIAL_VALUE"/>.
        /// </param>
        /// <param name="callBack">
        /// Optional callback invoked with <see cref="ModMessageNames.CAN_MATERIAL_HIT_TARGET"/> and a
        /// <see cref="bool"/> indicating whether the material can damage the target.
        /// </param>
        /// <seealso cref="ResolveCanHitTargetFromDictionary"/>
        public static void HandleCanMaterialHitTarget(object data, DFModMessageCallback callBack)
        {
            bool canHit = !(data is Dictionary<string, object> dict) || ResolveCanHitTargetFromDictionary(dict);
            callBack?.Invoke(ModMessageNames.CAN_MATERIAL_HIT_TARGET, canHit);
        }

        /// <summary>
        /// Checks whether a <see cref="CustomMaterialDefinition"/> declares a matching tag string
        /// using case-insensitive comparison.
        /// </summary>
        /// <param name="def">
        /// The material definition whose <see cref="CustomMaterialDefinition.Tags"/> list is searched.
        /// </param>
        /// <param name="trimmedTag">
        /// The pre-trimmed tag string to search for.
        /// </param>
        /// <returns>
        /// <see langword="true"/> if <paramref name="def"/> contains <paramref name="trimmedTag"/>;
        /// otherwise, <see langword="false"/>.
        /// </returns>
        /// <seealso cref="HandleGetMaterialsByTag"/>
        private static bool DefinitionHasTag(CustomMaterialDefinition def, string trimmedTag)
        {
            if (def?.Tags == null)
                return false;

            for (int i = 0; i < def.Tags.Count; i++)
            {
                if (string.Equals(def.Tags[i], trimmedTag, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Evaluates whether a dictionary payload references either an item with a registered custom
        /// material or a valid custom material ID/value.
        /// </summary>
        /// <param name="dict">
        /// The payload dictionary supplied to <see cref="HandleHasMaterial"/>.
        /// </param>
        /// <returns>
        /// <see langword="true"/> if a registered custom material is resolved; otherwise, <see langword="false"/>.
        /// </returns>
        /// <seealso cref="HandleHasMaterial"/>
        private static bool HasMaterialInDictionary(Dictionary<string, object> dict)
        {
            if (dict.TryGetValue(ModPayloadKeys.ITEM, out object itemObj) && itemObj is DaggerfallUnityItem dictItem)
                return CustomMaterialRegistry.GetMaterialForItem(dictItem) != null;

            return MaterialApiHandlers.ResolveMaterialFromDictionary(dict) != null;
        }

        /// <summary>
        /// Resolves the material (from an item or material ID/value) and target entity from a dictionary
        /// payload and evaluates whether the material can hit the target.
        /// </summary>
        /// <remarks>
        /// <para>
        /// When an item is provided without a custom material, falls back to Daggerfall's vanilla
        /// <see cref="DaggerfallEntity.MinMetalToHit"/> comparison against
        /// <see cref="DaggerfallUnityItem.NativeMaterialValue"/>.
        /// </para>
        /// </remarks>
        /// <param name="dict">
        /// The payload dictionary supplied to <see cref="HandleCanMaterialHitTarget"/>.
        /// </param>
        /// <returns>
        /// <see langword="true"/> if the resolved material or vanilla weapon can hit the target, or if
        /// either operand is missing; otherwise, <see langword="false"/>.
        /// </returns>
        /// <seealso cref="HandleCanMaterialHitTarget"/>
        /// <seealso cref="CustomMaterialTargetResolver.CanMaterialHitTarget"/>
        private static bool ResolveCanHitTargetFromDictionary(Dictionary<string, object> dict)
        {
            DaggerfallEntity target = dict.TryGetValue(ModPayloadKeys.TARGET, out object targetObj) ? targetObj as DaggerfallEntity : null;
            CustomMaterialDefinition mat = null;

            if (dict.TryGetValue(ModPayloadKeys.ITEM, out object itemObj) && itemObj is DaggerfallUnityItem item)
            {
                // Fall back to vanilla MinMetalToHit check if the item does not carry a custom material
                mat = CustomMaterialRegistry.GetMaterialForItem(item);
                if (mat == null && target != null)
                    return target.MinMetalToHit <= (WeaponMaterialTypes)item.NativeMaterialValue;
            }
            else
            {
                mat = MaterialApiHandlers.ResolveMaterialFromDictionary(dict);
            }

            if (mat != null && target != null)
                return CustomMaterialTargetResolver.CanMaterialHitTarget(mat, target);

            return true;
        }
    }
}
