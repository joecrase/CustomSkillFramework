using System;
using System.Collections.Generic;

namespace CustomSkillFramework
{
    /// <summary>
    /// Save-game snapshot of a registered <see cref="CustomMaterialDefinition"/> used to preserve
    /// item stats and visuals when loading a save without the original registering mod installed.
    /// </summary>
    /// <seealso cref="CustomMaterialFallbackSerializer"/>
    [Serializable]
    public class SerializedMaterialFallback
    {
        public string MaterialId;
        public int MaterialValue;
        public List<SerializedDefinitionFieldEntry> Fields = new List<SerializedDefinitionFieldEntry>();
        public List<CustomMaterialOnHitEffect> OnHitEffects = new List<CustomMaterialOnHitEffect>();
        public List<CustomMaterialEquippedEffect> EquippedEffects = new List<CustomMaterialEquippedEffect>();
    }

    /// <summary>
    /// Exports and restores save-game <see cref="SerializedMaterialFallback"/> snapshots for
    /// <see cref="CustomMaterialRegistry"/>.
    /// </summary>
    internal static class CustomMaterialFallbackSerializer
    {
        /// <summary>
        /// Captures serializable fallback snapshots for all currently registered custom materials.
        /// </summary>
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
                    Fields = DefinitionFieldMapper<CustomMaterialDefinition>.ExportFallbackEntries(def),
                    OnHitEffects = def.OnHitEffects != null ? new List<CustomMaterialOnHitEffect>(def.OnHitEffects) : new List<CustomMaterialOnHitEffect>(),
                    EquippedEffects = def.EquippedEffects != null ? new List<CustomMaterialEquippedEffect>(def.EquippedEffects) : new List<CustomMaterialEquippedEffect>()
                });
            }
            return list;
        }

        /// <summary>
        /// Clears prior fallback entries and restores any snapshots from <paramref name="fallbacks"/>
        /// whose <c>MaterialId</c> and <c>MaterialValue</c> are not already claimed by a live mod.
        /// </summary>
        public static void ImportMaterialFallbacks(List<SerializedMaterialFallback> fallbacks)
        {
            CustomMaterialRegistry.ClearFallbacksOnly();
            if (fallbacks == null || fallbacks.Count == 0)
                return;

            for (int i = 0; i < fallbacks.Count; i++)
            {
                TryRestoreSingleFallback(fallbacks[i]);
            }
        }

        /// <summary>
        /// Validates and registers a single non-spawning fallback material definition from <paramref name="snap"/>.
        /// </summary>
        private static void TryRestoreSingleFallback(SerializedMaterialFallback snap)
        {
            if (snap == null || string.IsNullOrWhiteSpace(snap.MaterialId) || snap.MaterialValue < CustomMaterialRegistry.MinCustomMaterialValue)
                return;

            // Active live registrations always take precedence over saved fallback snapshots.
            if (CustomMaterialRegistry.GetById(snap.MaterialId) != null || CustomMaterialRegistry.GetByValue(snap.MaterialValue) != null)
                return;

            var fallbackDef = new CustomMaterialDefinition
            {
                MaterialId = snap.MaterialId,
                MaterialValue = snap.MaterialValue
            };
            DefinitionFieldMapper<CustomMaterialDefinition>.ApplyFallbackEntries(fallbackDef, snap.Fields);
            if (snap.OnHitEffects != null && snap.OnHitEffects.Count > 0)
                fallbackDef.OnHitEffects = new List<CustomMaterialOnHitEffect>(snap.OnHitEffects);
            if (snap.EquippedEffects != null && snap.EquippedEffects.Count > 0)
                fallbackDef.EquippedEffects = new List<CustomMaterialEquippedEffect>(snap.EquippedEffects);
            fallbackDef.MaterialId = snap.MaterialId;
            fallbackDef.MaterialValue = snap.MaterialValue;
            fallbackDef.AllowLoot = false;
            fallbackDef.AllowShops = false;
            fallbackDef.DropWeight = 0f;
            fallbackDef.IsFallback = true;

            CustomMaterialRegistry.RegisterMaterial(fallbackDef);
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialFallbackSerializer.TryRestoreSingleFallback: restored fallback material '{fallbackDef.MaterialId}' (value={fallbackDef.MaterialValue}).");
        }
    }
}
