using System.Collections.Generic;

namespace CustomSkillFramework
{
    /// <summary>
    /// Parses a new <see cref="CustomMaterialDefinition"/> from an incoming ModMessage payload dictionary.
    /// </summary>
    /// <seealso cref="CustomMaterialUpdater"/>
    /// <seealso cref="CustomMaterialExporter"/>
    internal static class CustomMaterialParser
    {
        /// <summary>
        /// Creates and populates a <see cref="CustomMaterialDefinition"/> from <paramref name="dict"/>,
        /// returning <see langword="null"/> if <see cref="ModPayloadKeys.MATERIAL_ID"/> is missing or blank.
        /// </summary>
        public static CustomMaterialDefinition ParseNewDefinition(Dictionary<string, object> dict)
        {
            if (dict == null)
                return null;

            string materialId = ModPayloadMapper.GetString(dict, ModPayloadKeys.MATERIAL_ID, null);
            if (string.IsNullOrWhiteSpace(materialId))
                return null;

            var def = new CustomMaterialDefinition();
            DefinitionFieldMapper<CustomMaterialDefinition>.ApplyFromDictionary(def, dict, isPartialUpdate: false);
            def.MaterialId = materialId;
            return def;
        }
    }
}

