using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    internal static class CustomMaterialParser
    {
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

