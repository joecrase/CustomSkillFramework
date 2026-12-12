using System;
using System.Collections.Generic;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    internal static class CustomMaterialExporter
    {
        private static readonly Dictionary<Poisons, string> poisonDisplayNameCache =
            new Dictionary<Poisons, string>();

        private static string GetCachedPoisonDisplayName(Poisons poison)
        {
            if (!poisonDisplayNameCache.TryGetValue(poison, out string name))
            {
                name = poison.ToString().Replace('_', ' ');
                poisonDisplayNameCache[poison] = name;
            }
            return name;
        }

        public static Dictionary<string, object> ExportMaterialDictionary(CustomMaterialDefinition def)
        {
            return DefinitionFieldMapper<CustomMaterialDefinition>.ExportToDictionary(def);
        }


        public static string BuildMaterialTooltipSummary(CustomMaterialDefinition mat)
        {
            if (mat == null)
                return null;
            if (mat.TooltipDescription != null)
                return mat.TooltipDescription;
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(mat.DisplayName))
                parts.Add($"Material: {mat.DisplayName}");
            if (mat.DamageModifier != 0)
                parts.Add($"Damage {mat.DamageModifier:+#;-#;0}");
            if (mat.ArmorRating != 0)
                parts.Add($"Armor {mat.ArmorRating:+#;-#;0}");
            if (mat.ApplyPoisonOnHit != Poisons.None && mat.PoisonChance > 0)
                parts.Add($"{mat.PoisonChance}% {GetCachedPoisonDisplayName(mat.ApplyPoisonOnHit)}");
            if (!string.IsNullOrWhiteSpace(mat.ApplyEffectOnHit) && mat.EffectChance > 0)
                parts.Add($"{mat.EffectChance}% {mat.ApplyEffectOnHit}");
            return parts.Count > 0 ? string.Join(" | ", parts) : null;
        }
    }
}