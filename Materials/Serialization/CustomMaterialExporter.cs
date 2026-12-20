using System.Collections.Generic;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Exports <see cref="CustomMaterialDefinition"/> instances to mod-message dictionaries and
    /// builds concise item-inspection tooltip summaries.
    /// </summary>
    /// <seealso cref="CustomMaterialParser"/>
    /// <seealso cref="CustomSkillItemTooltipHook"/>
    internal static class CustomMaterialExporter
    {
        private static readonly Dictionary<Poisons, string> poisonDisplayNameCache =
            new Dictionary<Poisons, string>();

        /// <summary>
        /// Returns a cached human-readable name for <paramref name="poison"/> with underscores replaced by spaces.
        /// </summary>
        private static string GetCachedPoisonDisplayName(Poisons poison)
        {
            if (!poisonDisplayNameCache.TryGetValue(poison, out string name))
            {
                name = poison.ToString().Replace('_', ' ');
                poisonDisplayNameCache[poison] = name;
            }
            return name;
        }

        /// <summary>
        /// Serializes <paramref name="def"/> into a key-value dictionary using <see cref="DefinitionFieldMapper{T}"/>.
        /// </summary>
        public static Dictionary<string, object> ExportMaterialDictionary(CustomMaterialDefinition def)
        {
            return DefinitionFieldMapper<CustomMaterialDefinition>.ExportToDictionary(def);
        }

        /// <summary>
        /// Builds the tooltip summary line shown in item-info popups (honoring explicit
        /// <see cref="CustomMaterialDefinition.TooltipDescription"/> overrides when set).
        /// </summary>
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
            if (mat.OnHitEffects != null)
            {
                for (int i = 0; i < mat.OnHitEffects.Count; i++)
                {
                    CustomMaterialOnHitEffect entry = mat.OnHitEffects[i];
                    if (entry != null && !string.IsNullOrWhiteSpace(entry.EffectKey) && entry.Chance > 0)
                        parts.Add($"{entry.Chance}% {entry.EffectKey}");
                }
            }
            if (mat.EquippedEffects != null)
            {
                for (int i = 0; i < mat.EquippedEffects.Count; i++)
                {
                    CustomMaterialEquippedEffect entry = mat.EquippedEffects[i];
                    if (entry != null && !string.IsNullOrWhiteSpace(entry.EffectKey))
                        parts.Add($"Equipped: {entry.EffectKey}");
                }
            }
            return parts.Count > 0 ? string.Join(" | ", parts) : null;
        }
    }
}