using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    internal static class CustomMaterialSerializer
    {
        public static CustomMaterialDefinition ParseNewDefinition(Dictionary<string, object> dict)
            => CustomMaterialParser.ParseNewDefinition(dict);

        public static void ApplyPartialUpdate(CustomMaterialDefinition def, Dictionary<string, object> dict)
            => CustomMaterialUpdater.ApplyPartialUpdate(def, dict);

        public static Dictionary<string, object> ExportMaterialDictionary(CustomMaterialDefinition def)
            => CustomMaterialExporter.ExportMaterialDictionary(def);

        public static string BuildMaterialTooltipSummary(CustomMaterialDefinition mat)
            => CustomMaterialExporter.BuildMaterialTooltipSummary(mat);
    }
}