using System.Collections.Generic;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Resolves the target <see cref="RriSubVariant"/> (<c>Fur</c>, <c>Brigandine</c>, or <c>Leather</c>)
    /// for <c>RoleplayRealism-Items</c> armor templates (<c>520..526</c>) from
    /// <see cref="CustomMaterialDefinition.VisualArmorTypes"/> or explicit <c>0..2</c> variant indices.
    /// </summary>
    /// <seealso cref="CustomMaterialRriClassifier"/>
    /// <seealso cref="RriTemplateSpec"/>
    internal static class CustomMaterialRriSubVariantResolver
    {
        private const int RRI_VARIANT_INDEX_FUR = 0;
        private const int RRI_VARIANT_INDEX_BRIGANDINE = 1;
        private const int RRI_VARIANT_INDEX_LEATHER = 2;

        /// <summary>
        /// Resolves the target <see cref="RriSubVariant"/> for <paramref name="spec"/> and <paramref name="def"/>,
        /// checking <see cref="CustomMaterialDefinition.VisualArmorTypes"/> first (skipping <c>:Vanilla</c>-scoped
        /// tokens) and falling back to <see cref="CustomMaterialDefinition.ArmorVariants"/> /
        /// <see cref="CustomMaterialDefinition.ArmorVariant"/>.
        /// </summary>
        /// <param name="spec">Resolved R&amp;R-Items template specification.</param>
        /// <param name="def">Custom material definition being applied.</param>
        /// <returns>Resolved <see cref="RriSubVariant"/>, or <see cref="RriSubVariant.Default"/> when unsupported.</returns>
        public static RriSubVariant ResolveSubVariant(RriTemplateSpec spec, CustomMaterialDefinition def)
        {
            if (spec == null || def == null || !spec.SupportsFurAndLeatherVariants)
                return RriSubVariant.Default;

            // Tier 1: Semantic VisualArmorTypes tokens (e.g., "Fur", "Leather", "Leather:RRI", skipping ":Vanilla").
            if (TryResolveFromVisualTypes(def.VisualArmorTypes, out RriSubVariant visualSubVariant))
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"CustomMaterialRriSubVariantResolver.ResolveSubVariant: mat='{def.MaterialId}', template={spec.TemplateIndex} -> {visualSubVariant} (via VisualArmorTypes).");
                return visualSubVariant;
            }

            // Tier 2: Top-level ArmorVariants / ArmorVariant fallback (0 = Fur, 1 = Brigandine, 2 = Leather).
            if (TryResolveFromExplicitIndices(def, out RriSubVariant explicitSubVariant))
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"CustomMaterialRriSubVariantResolver.ResolveSubVariant: mat='{def.MaterialId}', template={spec.TemplateIndex} -> {explicitSubVariant} (via explicit ArmorVariant index).");
                return explicitSubVariant;
            }

            return RriSubVariant.Brigandine;
        }

        /// <summary>
        /// Parses <paramref name="visualArmorTypes"/> and picks a matching R&amp;R sub-variant token.
        /// </summary>
        private static bool TryResolveFromVisualTypes(List<string> visualArmorTypes, out RriSubVariant resolved)
        {
            resolved = RriSubVariant.Brigandine;
            List<VisualArmorSpec> specs = VisualArmorTokenParser.ParseAll(visualArmorTypes);
            if (specs.Count == 0)
                return false;

            var rriCandidates = new List<RriSubVariant>(specs.Count);
            for (int i = 0; i < specs.Count; i++)
            {
                VisualArmorSpec entry = specs[i];
                if (entry.Scope == VisualArmorScope.VanillaOnly)
                    continue;

                if (TryMapFamilyTokenToSubVariant(entry.FamilyToken, out RriSubVariant mapped) &&
                    !rriCandidates.Contains(mapped))
                {
                    rriCandidates.Add(mapped);
                }
            }

            if (rriCandidates.Count == 0)
                return false;

            resolved = rriCandidates.Count == 1
                ? rriCandidates[0]
                : rriCandidates[Random.Range(0, rriCandidates.Count)];
            return true;
        }

        /// <summary>
        /// Maps a lowercase visual family token (<c>"fur"</c>, <c>"hide"</c>, <c>"leather"</c>, <c>"brigandine"</c>)
        /// to its <see cref="RriSubVariant"/>.
        /// </summary>
        private static bool TryMapFamilyTokenToSubVariant(string familyToken, out RriSubVariant subVariant)
        {
            subVariant = RriSubVariant.Brigandine;
            switch (familyToken)
            {
                case ModCompatKeys.RRI_TOKEN_FUR:
                case ModCompatKeys.RRI_TOKEN_HIDE:
                    subVariant = RriSubVariant.Fur;
                    return true;

                case ModCompatKeys.RRI_TOKEN_LEATHER:
                    subVariant = RriSubVariant.Leather;
                    return true;

                case ModCompatKeys.RRI_TOKEN_BRIGANDINE:
                    subVariant = RriSubVariant.Brigandine;
                    return true;

                default:
                    return false;
            }
        }

        /// <summary>
        /// Resolves an <see cref="RriSubVariant"/> from explicit <c>0..2</c> indices in
        /// <see cref="CustomMaterialDefinition.ArmorVariants"/> or <see cref="CustomMaterialDefinition.ArmorVariant"/>.
        /// </summary>
        private static bool TryResolveFromExplicitIndices(CustomMaterialDefinition def, out RriSubVariant resolved)
        {
            resolved = RriSubVariant.Brigandine;
            if (def.ArmorVariants != null && def.ArmorVariants.Count > 0)
            {
                var validRri = new List<RriSubVariant>(def.ArmorVariants.Count);
                for (int i = 0; i < def.ArmorVariants.Count; i++)
                {
                    if (TryMapIndexToSubVariant(def.ArmorVariants[i], out RriSubVariant mapped) && !validRri.Contains(mapped))
                        validRri.Add(mapped);
                }

                if (validRri.Count > 0)
                {
                    resolved = validRri.Count == 1
                        ? validRri[0]
                        : validRri[Random.Range(0, validRri.Count)];
                    return true;
                }
            }

            if (def.ArmorVariant >= 0 && TryMapIndexToSubVariant(def.ArmorVariant, out resolved))
                return true;

            return false;
        }

        /// <summary>
        /// Maps a numeric R&amp;R sub-variant index (<c>0 = Fur</c>, <c>1 = Brigandine</c>, <c>2 = Leather</c>)
        /// to its <see cref="RriSubVariant"/> enum value.
        /// </summary>
        private static bool TryMapIndexToSubVariant(int index, out RriSubVariant subVariant)
        {
            subVariant = RriSubVariant.Brigandine;
            switch (index)
            {
                case RRI_VARIANT_INDEX_FUR:
                    subVariant = RriSubVariant.Fur;
                    return true;
                case RRI_VARIANT_INDEX_BRIGANDINE:
                    subVariant = RriSubVariant.Brigandine;
                    return true;
                case RRI_VARIANT_INDEX_LEATHER:
                    subVariant = RriSubVariant.Leather;
                    return true;
                default:
                    return false;
            }
        }
    }
}

