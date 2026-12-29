using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Formats human-readable modifier, target-penetration, on-hit trigger, and restriction
    /// summaries for <see cref="CustomMaterialDefinition"/> entries across both the Materials
    /// inspector and the Equipped Gear inspector.
    /// </summary>
    /// <seealso cref="CustomMaterialDetailDrawer"/>
    /// <seealso cref="EquippedGearRowRenderer"/>
    internal static class MaterialModifierFormatter
    {
        /// <summary>
        /// Appends target-penetration rules (<c>IgnoreMaterialCheck</c>, <c>CanHitTargets</c>,
        /// <c>CanHitTiers</c>) for <paramref name="mat"/> to <paramref name="parts"/>.
        /// </summary>
        internal static void AppendTargetPenetrationParts(CustomMaterialDefinition mat, List<string> parts)
        {
            if (mat == null || parts == null)
                return;

            if (mat.IgnoreMaterialCheck)
                parts.Add("Hits all tiers");
            else if (mat.CanHitTargets.Count > 0 || mat.CanHitTiers.Count > 0)
                parts.Add("Hits(" + string.Join(",", mat.CanHitTargets.Concat(mat.CanHitTiers.Select(t => t.ToString()))) + ")");
        }

        /// <summary>
        /// Appends offensive dictionary modifiers (<c>DamageVsTarget</c>, <c>ToHitVsTarget</c>)
        /// using either compact parenthesized syntax (<c>DmgVs(Undead:+4)</c>) or expanded drawer
        /// syntax (<c>DmgVs: Undead +4</c>).
        /// </summary>
        internal static void AppendOffensiveDictionaryParts(CustomMaterialDefinition mat, List<string> parts, bool expandedStyle)
        {
            if (mat == null || parts == null)
                return;

            if (mat.DamageVsTarget.Count > 0)
                parts.Add(FormatDictEntries("DmgVs", mat.DamageVsTarget, string.Empty, expandedStyle));
            if (mat.ToHitVsTarget.Count > 0)
                parts.Add(FormatDictEntries("HitVs", mat.ToHitVsTarget, "%", expandedStyle));
        }

        /// <summary>
        /// Appends defensive dictionary modifiers (DR/Evade vs Target, WeaponType, Material,
        /// <c>SavingThrowModifiers</c>, and <c>ElementalDamageReduction</c>) to <paramref name="parts"/>.
        /// </summary>
        internal static void AppendDefensiveDictionaryParts(CustomMaterialDefinition mat, List<string> parts, bool expandedStyle)
        {
            if (mat == null || parts == null)
                return;

            if (mat.DamageReductionVsTarget.Count > 0)
                parts.Add(FormatDictEntries("DRVs", mat.DamageReductionVsTarget, string.Empty, expandedStyle));
            if (mat.DefenseToHitVsTarget.Count > 0)
                parts.Add(FormatDictEntries("EvadeVs", mat.DefenseToHitVsTarget, "%", expandedStyle));
            if (mat.DamageReductionVsWeaponType.Count > 0)
                parts.Add(FormatDictEntries("DRVsType", mat.DamageReductionVsWeaponType, string.Empty, expandedStyle));
            if (mat.DefenseToHitVsWeaponType.Count > 0)
                parts.Add(FormatDictEntries("EvadeVsType", mat.DefenseToHitVsWeaponType, "%", expandedStyle));
            if (mat.DamageReductionVsMaterial.Count > 0)
                parts.Add(FormatDictEntries("DRVsMat", mat.DamageReductionVsMaterial, string.Empty, expandedStyle));
            if (mat.DefenseToHitVsMaterial.Count > 0)
                parts.Add(FormatDictEntries("EvadeVsMat", mat.DefenseToHitVsMaterial, "%", expandedStyle));
            if (mat.SavingThrowModifiers.Count > 0)
                parts.Add(FormatDictEntries("Saves", mat.SavingThrowModifiers, string.Empty, expandedStyle));
            if (mat.ElementalDamageReduction.Count > 0)
                parts.Add(FormatDictEntries("ElemDR", mat.ElementalDamageReduction, string.Empty, expandedStyle));
        }

        /// <summary>
        /// Appends on-hit poison/spell triggers, poison-immunity flags, and optional armor poison-duration
        /// or condition/wear multipliers to <paramref name="parts"/>.
        /// </summary>
        /// <param name="mat">The material definition to summarize.</param>
        /// <param name="parts">The destination list of formatted summary fragments.</param>
        /// <param name="expandedStyle">
        /// <see langword="true"/> for verbose drawer labels; <see langword="false"/> for compact row summaries.
        /// </param>
        /// <param name="includeArmorMultipliers">
        /// <see langword="true"/> to include armor poison-duration, condition, and wear multipliers.
        /// </param>
        internal static void AppendOnHitAndRestrictionParts(
            CustomMaterialDefinition mat,
            List<string> parts,
            bool expandedStyle,
            bool includeArmorMultipliers)
        {
            if (mat == null || parts == null)
                return;

            if (includeArmorMultipliers && !Mathf.Approximately(mat.PoisonDurationMultiplier, 1.0f))
                parts.Add($"PoisonDur {mat.PoisonDurationMultiplier:F2}x");

            AppendOnHitTriggerParts(mat, parts, expandedStyle);
            if (!expandedStyle)
                AppendCompactRestrictionParts(mat, parts, includeArmorMultipliers);
        }

        /// <summary>
        /// Appends active on-hit poison and on-hit spell trigger descriptions for <paramref name="mat"/>.
        /// </summary>
        private static void AppendOnHitTriggerParts(CustomMaterialDefinition mat, List<string> parts, bool expandedStyle)
        {
            if (mat.ApplyPoisonOnHit != Poisons.None && mat.PoisonChance > 0)
                parts.Add(expandedStyle
                    ? $"OnHit Poison: {mat.PoisonChance}% {mat.ApplyPoisonOnHit}"
                    : $"{mat.PoisonChance}% {mat.ApplyPoisonOnHit}");

            if (!string.IsNullOrWhiteSpace(mat.ApplyEffectOnHit) && mat.EffectChance > 0)
                parts.Add(expandedStyle
                    ? $"OnHit Effect: {mat.EffectChance}% {mat.ApplyEffectOnHit}"
                    : $"{mat.EffectChance}% {mat.ApplyEffectOnHit}");
        }

        /// <summary>
        /// Appends compact-mode restriction badges (<c>No enchant</c>, <c>No poison</c>) and armor durability
        /// multipliers (<c>Cond</c>, <c>Wear</c>) to <paramref name="parts"/>.
        /// </summary>
        private static void AppendCompactRestrictionParts(
            CustomMaterialDefinition mat,
            List<string> parts,
            bool includeArmorMultipliers)
        {
            if (!mat.CanBeEnchanted)
                parts.Add("No enchant");
            if (!mat.AllowPoison)
                parts.Add("No poison");
            if (includeArmorMultipliers && !Mathf.Approximately(mat.ConditionMultiplier, 1.0f))
                parts.Add($"Cond {mat.ConditionMultiplier:F2}x");
            if (includeArmorMultipliers && !Mathf.Approximately(mat.ConditionLossMultiplier, 1.0f))
                parts.Add($"Wear {mat.ConditionLossMultiplier:F2}x");
        }

        /// <summary>
        /// Formats a signed integer dictionary into either compact <c>"Prefix(Key:+4,Key2:-2%)"</c>
        /// or expanded <c>"Prefix: Key +4, Key2 -2%"</c> text.
        /// </summary>
        private static string FormatDictEntries(
            string prefix,
            Dictionary<string, int> dict,
            string unitSuffix,
            bool expandedStyle)
        {
            if (expandedStyle)
                return prefix + ": " + string.Join(", ", dict.Select(kv => $"{kv.Key} {kv.Value:+#;-#;0}{unitSuffix}"));

            return prefix + "(" + string.Join(",", dict.Select(kv => $"{kv.Key}:{kv.Value:+#;-#;0}{unitSuffix}")) + ")";
        }
    }
}
