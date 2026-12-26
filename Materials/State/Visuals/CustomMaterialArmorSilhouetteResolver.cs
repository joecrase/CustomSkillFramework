using System;
using System.Collections.Generic;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Parses configured <see cref="CustomMaterialDefinition.VisualArmorTypes"/> silhouette tokens
    /// (<c>"Leather"</c>, <c>"Chain"</c>, or plate metal names) and resolves the target
    /// <see cref="ArmorMaterialTypes"/> family with <see cref="CustomMaterialDefinition.ArmorRating"/> fallback.
    /// </summary>
    /// <seealso cref="CustomMaterialArmorVisualHelper"/>
    internal static class CustomMaterialArmorSilhouetteResolver
    {
        /// <summary>
        /// Resolves the target <see cref="ArmorMaterialTypes"/> visual silhouette family from
        /// <see cref="CustomMaterialDefinition.VisualArmorTypes"/> or vanilla <c>ArmorRating</c> parity.
        /// </summary>
        /// <summary>
        /// Resolves the target vanilla <see cref="ArmorMaterialTypes"/> family along with any inline
        /// variant indices pinned on the chosen <see cref="CustomMaterialDefinition.VisualArmorTypes"/> token.
        /// </summary>
        public static ArmorMaterialTypes ResolveTargetArmorMaterialType(CustomMaterialDefinition def, out IReadOnlyList<int> inlineVariants)
        {
            inlineVariants = Array.Empty<int>();
            if (def == null)
                return ArmorMaterialTypes.Iron;

            if (def.VisualArmorTypes != null && def.VisualArmorTypes.Count > 0)
            {
                List<(ArmorMaterialTypes Mat, IReadOnlyList<int> Variants)> validCandidates = CollectVisualArmorCandidates(def.VisualArmorTypes);
                if (validCandidates.Count > 0)
                {
                    var chosen = validCandidates.Count == 1
                        ? validCandidates[0]
                        : validCandidates[UnityEngine.Random.Range(0, validCandidates.Count)];

                    inlineVariants = chosen.Variants;
                    if (CustomSkillFrameworkMod.VerboseLogging)
                        CustomSkillFrameworkMod.LogTrace($"CustomMaterialArmorSilhouetteResolver.ResolveTargetArmorMaterialType: '{def.MaterialId}' -> {chosen.Mat} (inlineVariants={inlineVariants.Count}).");
                    return chosen.Mat;
                }
            }

            ArmorMaterialTypes fallbackMat = ResolveFallbackArmorMaterialByRating(def.ArmorRating);

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialArmorSilhouetteResolver.ResolveTargetArmorMaterialType: '{def.MaterialId}' -> {fallbackMat} (ArmorRating={def.ArmorRating} fallback).");
            return fallbackMat;
        }

        /// <summary>
        /// Resolves the target <see cref="ArmorMaterialTypes"/> visual silhouette family from
        /// <see cref="CustomMaterialDefinition.VisualArmorTypes"/> or vanilla <c>ArmorRating</c> parity.
        /// </summary>
        public static ArmorMaterialTypes ResolveTargetArmorMaterialType(CustomMaterialDefinition def)
        {
            return ResolveTargetArmorMaterialType(def, out _);
        }


        /// <summary>
        /// Maps a custom material's <see cref="CustomMaterialDefinition.ArmorRating"/> to its vanilla DFU
        /// armor silhouette parity (<c>Leather</c> = 1–3, <c>Chain</c> = 4–6, <c>Iron</c> plate = 7+).
        /// </summary>
        private static ArmorMaterialTypes ResolveFallbackArmorMaterialByRating(int armorRating)
        {
            // Vanilla DFU ArmorRating parity fallback (Leather = 3, Chain = 6, Iron..Daedric Plate = 7..21)
            if (armorRating >= 7)
                return ArmorMaterialTypes.Iron;

            if (armorRating >= 4)
                return ArmorMaterialTypes.Chain;

            return ArmorMaterialTypes.Leather;
        }

        /// <summary>
        /// Parses a visual armor silhouette token (<c>"Leather"</c>, <c>"Chain"</c>, or plate metal names)
        /// into its corresponding <see cref="ArmorMaterialTypes"/> family.
        /// </summary>
        public static bool TryParseKnownArmorSilhouette(string token, out ArmorMaterialTypes armorMat)
        {
            armorMat = ArmorMaterialTypes.Iron;
            if (!VisualArmorTokenParser.TryParseSingleToken(token, out VisualArmorSpec spec))
                return false;

            if (spec.Scope == VisualArmorScope.RriOnly || spec.Scope == VisualArmorScope.CapOnly)
                return false;

            string normalized = spec.FamilyToken;
            if (CustomMaterialRriCompat.TryResolveVisualArmorAlias(normalized, out armorMat))
                return true;

            switch (normalized)
            {
                case "leather":
                    armorMat = ArmorMaterialTypes.Leather;
                    return true;

                case "chain":
                case "chain2":
                case "chainmail":
                    armorMat = ArmorMaterialTypes.Chain;
                    return true;

                case "plate":
                case "iron":
                case "steel":
                case "silver":
                case "elven":
                case "dwarven":
                case "mithril":
                case "adamantium":
                case "ebony":
                case "orcish":
                case "daedric":
                    armorMat = ArmorMaterialTypes.Iron;
                    return true;

                default:
                    // Unrecognized/future armor silhouette types (e.g. "Scale") are ignored rather than defaulting to Leather
                    return false;
            }
        }

        /// <summary>
        /// Splits comma-delimited entries in <paramref name="visualArmorTypes"/> and collects all valid
        /// <see cref="ArmorMaterialTypes"/> silhouette candidates.
        /// </summary>
        private static List<(ArmorMaterialTypes Mat, IReadOnlyList<int> Variants)> CollectVisualArmorCandidates(List<string> visualArmorTypes)
        {
            List<VisualArmorSpec> specs = VisualArmorTokenParser.ParseAll(visualArmorTypes);
            var validCandidates = new List<(ArmorMaterialTypes, IReadOnlyList<int>)>(specs.Count);
            for (int i = 0; i < specs.Count; i++)
            {
                VisualArmorSpec spec = specs[i];
                if (spec.Scope == VisualArmorScope.RriOnly || spec.Scope == VisualArmorScope.CapOnly)
                    continue;

                if (TryParseKnownArmorSilhouette(spec.FamilyToken, out ArmorMaterialTypes parsed))
                    validCandidates.Add((parsed, spec.InlineVariants));
            }
            return validCandidates;
        }
    }
}
