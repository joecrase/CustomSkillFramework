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
            if (def == null)
                return null;
            return new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
            {
                { "MaterialId", def.MaterialId },
                { "MaterialValue", def.MaterialValue },
                { "DisplayName", def.DisplayName },
                { "TooltipDescription", def.TooltipDescription },
                { "EquivalentTier", def.EquivalentTier },
                { "VisualMetalType", def.VisualMetalType },
                { "DamageModifier", def.DamageModifier },
                { "ToHitModifier", def.EffectiveToHitModifier },
                { "ArmorRating", def.ArmorRating },
                { "WeaponEnchantmentMultiplier", def.WeaponEnchantmentMultiplier },
                { "ArmorEnchantmentMultiplier", def.EffectiveArmorEnchantmentMultiplier },
                { "CanBeEnchanted", def.CanBeEnchanted },
                { "AllowPoison", def.AllowPoison },
                { "ApplyPoisonOnHit", def.ApplyPoisonOnHit },
                { "PoisonChance", def.PoisonChance },
                { "BypassPoisonResistance", def.BypassPoisonResistance },
                { "ApplyEffectOnHit", def.ApplyEffectOnHit },
                { "EffectChance", def.EffectChance },
                { "EffectMagnitude", def.EffectMagnitude },
                { "EffectDuration", def.EffectDuration },
                { "ValueMultiplier", def.ValueMultiplier },
                { "WeightMultiplier", def.WeightMultiplier },
                { "ConditionMultiplier", def.ConditionMultiplier },
                { "ConditionLossMultiplier", def.ConditionLossMultiplier },
                { "RepairCostMultiplier", def.RepairCostMultiplier },
                { "MinPlayerLevel", def.MinPlayerLevel },
                { "DropWeight", def.DropWeight },
                { "DyeColor", def.DyeColor },
                { "IgnoreMaterialCheck", def.IgnoreMaterialCheck },
                { "CanHitTiers", new List<WeaponMaterialTypes>(def.CanHitTiers) },
                { "CanHitTargets", new List<string>(def.CanHitTargets) },
                { "DamageVsTarget", new Dictionary<string, int>(def.DamageVsTarget, StringComparer.OrdinalIgnoreCase) },
                { "ToHitVsTarget", new Dictionary<string, int>(def.ToHitVsTarget, StringComparer.OrdinalIgnoreCase) },
                { "DefenseToHitVsTarget", new Dictionary<string, int>(def.DefenseToHitVsTarget, StringComparer.OrdinalIgnoreCase) },
                { "DamageReductionVsTarget", new Dictionary<string, int>(def.DamageReductionVsTarget, StringComparer.OrdinalIgnoreCase) },
                { "FlatDamageReduction", def.FlatDamageReduction },
                { "SavingThrowModifiers", new Dictionary<string, int>(def.SavingThrowModifiers, StringComparer.OrdinalIgnoreCase) },
                { "ElementalDamageReduction", new Dictionary<string, int>(def.ElementalDamageReduction, StringComparer.OrdinalIgnoreCase) },
                { "PoisonDurationMultiplier", def.PoisonDurationMultiplier },
                { "DefenseStackMode", def.DefenseStackMode.ToString() },
                { "MaxStackBonus", def.MaxStackBonus },
                { "Tags", new List<string>(def.Tags) },
                { "TargetWeaponTags", new List<string>(def.TargetWeaponTags) },
                { "CustomProperties", new Dictionary<string, object>(def.CustomProperties, StringComparer.OrdinalIgnoreCase) }
            };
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