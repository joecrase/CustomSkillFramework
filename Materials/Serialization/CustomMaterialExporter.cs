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
        private const string TOOLTIP_PART_SEPARATOR = " | ";
        private const int TOOLTIP_PARTS_INITIAL_CAPACITY = 8;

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
        /// <param name="def">Material definition to export.</param>
        /// <returns>Serialized field dictionary.</returns>
        public static Dictionary<string, object> ExportMaterialDictionary(CustomMaterialDefinition def)
        {
            return DefinitionFieldMapper<CustomMaterialDefinition>.ExportToDictionary(def);
        }

        /// <summary>
        /// Builds the tooltip summary line shown in item-info popups (honoring explicit
        /// <see cref="CustomMaterialDefinition.TooltipDescription"/> overrides when set).
        /// </summary>
        /// <param name="mat">Custom material definition to summarize.</param>
        /// <returns>Formatted tooltip summary string, or <see langword="null"/> when empty.</returns>
        public static string BuildMaterialTooltipSummary(CustomMaterialDefinition mat)
        {
            return BuildMaterialTooltipSummary(mat, null);
        }

        /// <summary>
        /// Builds the tooltip summary line shown in item-info popups for <paramref name="item"/>,
        /// preferring <see cref="CustomMaterialDefinition.WeaponTooltipDescription"/> on weapons and
        /// <see cref="CustomMaterialDefinition.ArmorTooltipDescription"/> on armor/shields before
        /// falling back to <see cref="CustomMaterialDefinition.TooltipDescription"/> or auto-summary.
        /// </summary>
        /// <param name="mat">Custom material definition to summarize.</param>
        /// <param name="item">Optional inspected item used to filter weapon vs. armor/shield stats.</param>
        /// <returns>Formatted tooltip summary string, or <see langword="null"/> when empty.</returns>
        public static string BuildMaterialTooltipSummary(CustomMaterialDefinition mat, DaggerfallUnityItem item)
        {
            if (mat == null)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("CustomMaterialExporter.BuildMaterialTooltipSummary: early exit (mat is null).");
                return null;
            }

            if (TryGetExplicitTooltipOverride(mat, item, out string overrideText))
                return overrideText;

            var parts = new List<string>(TOOLTIP_PARTS_INITIAL_CAPACITY);
            AppendCombatStatSummaryParts(mat, item, parts);
            AppendOnHitEffectParts(mat, parts);
            AppendEquippedEffectParts(mat, parts);

            return parts.Count > 0 ? string.Join(TOOLTIP_PART_SEPARATOR, parts) : null;
        }

        private static bool TryGetExplicitTooltipOverride(
            CustomMaterialDefinition mat,
            DaggerfallUnityItem item,
            out string overrideText)
        {
            overrideText = null;
            if (item != null)
            {
                if (item.ItemGroup == ItemGroups.Weapons && mat.WeaponTooltipDescription != null)
                {
                    overrideText = mat.WeaponTooltipDescription;
                    return true;
                }
                if (item.ItemGroup == ItemGroups.Armor && mat.ArmorTooltipDescription != null)
                {
                    overrideText = mat.ArmorTooltipDescription;
                    return true;
                }
            }

            if (mat.TooltipDescription != null)
            {
                overrideText = mat.TooltipDescription;
                return true;
            }

            return false;
        }

        private static void AppendCombatStatSummaryParts(
            CustomMaterialDefinition mat,
            DaggerfallUnityItem item,
            List<string> parts)
        {
            if (!string.IsNullOrWhiteSpace(mat.DisplayName))
                parts.Add($"Material: {mat.DisplayName}");
            if (mat.DamageModifier != 0 && (item == null || item.ItemGroup == ItemGroups.Weapons))
                parts.Add($"Damage {mat.DamageModifier:+#;-#;0}");
            if (mat.ArmorRating != 0 && (item == null || (item.ItemGroup == ItemGroups.Armor && !item.IsShield)))
                parts.Add($"Armor {mat.ArmorRating:+#;-#;0}");
            if (mat.ShieldArmorRating != 0 && (item == null || item.IsShield))
                parts.Add($"Shield Armor {mat.ShieldArmorRating:+#;-#;0}");
        }

        private static void AppendOnHitEffectParts(CustomMaterialDefinition mat, List<string> parts)
        {
            if (mat.ApplyPoisonOnHit != Poisons.None && mat.PoisonChance > 0)
                parts.Add($"{mat.PoisonChance}% {GetCachedPoisonDisplayName(mat.ApplyPoisonOnHit)}");
            if (!string.IsNullOrWhiteSpace(mat.ApplyEffectOnHit) && mat.EffectChance > 0)
                parts.Add($"{mat.EffectChance}% {mat.ApplyEffectOnHit}");

            if (mat.OnHitEffects == null)
                return;

            for (int i = 0; i < mat.OnHitEffects.Count; i++)
            {
                CustomMaterialOnHitEffect entry = mat.OnHitEffects[i];
                if (entry != null && !string.IsNullOrWhiteSpace(entry.EffectKey) && entry.Chance > 0)
                    parts.Add($"{entry.Chance}% {entry.EffectKey}");
            }
        }

        private static void AppendEquippedEffectParts(CustomMaterialDefinition mat, List<string> parts)
        {
            if (mat.EquippedEffects == null)
                return;

            for (int i = 0; i < mat.EquippedEffects.Count; i++)
            {
                CustomMaterialEquippedEffect entry = mat.EquippedEffects[i];
                if (entry != null && !string.IsNullOrWhiteSpace(entry.EffectKey))
                    parts.Add($"Equipped: {entry.EffectKey}");
            }
        }
    }
}