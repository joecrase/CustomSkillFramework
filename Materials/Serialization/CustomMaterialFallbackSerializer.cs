using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    [Serializable]
    public class SerializedMaterialFallback
    {
        public string MaterialId;
        public int MaterialValue;
        public List<SerializedDefinitionFieldEntry> Fields = new List<SerializedDefinitionFieldEntry>();
    }

    internal static class CustomMaterialFallbackSerializer
    {
        public static List<SerializedMaterialFallback> ExportMaterialFallbacks()
        {
            var list = new List<SerializedMaterialFallback>(CustomMaterialRegistry.DefinitionsById.Count);
            foreach (var kvp in CustomMaterialRegistry.DefinitionsById)
            {
                CustomMaterialDefinition def = kvp.Value;
                if (def == null || string.IsNullOrWhiteSpace(def.MaterialId))
                    continue;

                list.Add(new SerializedMaterialFallback
                {
                    MaterialId = def.MaterialId,
                    MaterialValue = def.MaterialValue,
                    Fields = DefinitionFieldMapper<CustomMaterialDefinition>.ExportFallbackEntries(def)
                });
            }
            return list;
        }

        public static void ImportMaterialFallbacks(List<SerializedMaterialFallback> fallbacks)
        {
            CustomMaterialRegistry.ClearFallbacksOnly();
            if (fallbacks == null || fallbacks.Count == 0)
                return;

            for (int i = 0; i < fallbacks.Count; i++)
            {
                SerializedMaterialFallback snap = fallbacks[i];
                if (snap == null || string.IsNullOrWhiteSpace(snap.MaterialId) || snap.MaterialValue < CustomMaterialRegistry.MinCustomMaterialValue)
                    continue;

                // Active live registrations always take precedence over saved fallback snapshots.
                if (CustomMaterialRegistry.GetById(snap.MaterialId) != null || CustomMaterialRegistry.GetByValue(snap.MaterialValue) != null)
                    continue;

                var fallbackDef = new CustomMaterialDefinition
                {
                    MaterialId = snap.MaterialId,
                    MaterialValue = snap.MaterialValue
                };
                DefinitionFieldMapper<CustomMaterialDefinition>.ApplyFallbackEntries(fallbackDef, snap.Fields);
                fallbackDef.MaterialId = snap.MaterialId;
                fallbackDef.MaterialValue = snap.MaterialValue;
                fallbackDef.AllowLoot = false;
                fallbackDef.AllowShops = false;
                fallbackDef.DropWeight = 0f;
                fallbackDef.IsFallback = true;

                CustomMaterialRegistry.RegisterMaterial(fallbackDef);
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialFallbackSerializer.ImportMaterialFallbacks: restored fallback material '{fallbackDef.MaterialId}' (value={fallbackDef.MaterialValue}).");
            }
        }
    }
}
