using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    internal static class CustomMaterialUpdater
    {
        public static void ApplyPartialUpdate(CustomMaterialDefinition def, Dictionary<string, object> dict)
        {
            if (def == null || dict == null)
                return;

            DefinitionFieldMapper<CustomMaterialDefinition>.ApplyFromDictionary(def, dict, isPartialUpdate: true);
        }
    }
}
