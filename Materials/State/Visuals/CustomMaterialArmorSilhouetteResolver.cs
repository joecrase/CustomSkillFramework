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
        public static ArmorMaterialTypes ResolveTargetArmorMaterialType(CustomMaterialDefinition def)
        {
            if (def == null)
                return ArmorMaterialTypes.Iron;

            if (def.VisualArmorTypes != null && def.VisualArmorTypes.Count > 0)
            {
                List<ArmorMaterialTypes> validCandidates = CollectVisualArmorCandidates(def.VisualArmorTypes);
                if (validCandidates.Count > 0)
                {
                    ArmorMaterialTypes chosen = validCandidates.Count == 1
                        ? validCandidates[0]
                        : validCandidates[UnityEngine.Random.Range(0, validCandidates.Count)];

                    if (CustomSkillFrameworkMod.VerboseLogging)
                        CustomSkillFrameworkMod.LogTrace($"CustomMaterialArmorSilhouetteResolver.ResolveTargetArmorMaterialType: '{def.MaterialId}' -> {chosen} (from VisualArmorTypes).");
                    return chosen;
                }
            }

            // Vanilla DFU ArmorRating parity fallback (Leather = 3, Chain = 6, Iron..Daedric Plate = 7..21)
            ArmorMaterialTypes fallbackMat = def.ArmorRating >= 7
                ? ArmorMaterialTypes.Iron
                : (def.ArmorRating >= 4 ? ArmorMaterialTypes.Chain : ArmorMaterialTypes.Leather);

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialArmorSilhouetteResolver.ResolveTargetArmorMaterialType: '{def.MaterialId}' -> {fallbackMat} (ArmorRating={def.ArmorRating} fallback).");
            return fallbackMat;
        }

        /// <summary>
        /// Parses a visual armor silhouette token (<c>"Leather"</c>, <c>"Chain"</c>, or plate metal names)
        /// into its corresponding <see cref="ArmorMaterialTypes"/> family.
        /// </summary>
        public static bool TryParseKnownArmorSilhouette(string token, out ArmorMaterialTypes armorMat)
        {
            armorMat = ArmorMaterialTypes.Iron;
            if (string.IsNullOrWhiteSpace(token))
                return false;

            switch (token.Trim().ToLowerInvariant())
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
        private static List<ArmorMaterialTypes> CollectVisualArmorCandidates(List<string> visualArmorTypes)
        {
            var validCandidates = new List<ArmorMaterialTypes>(visualArmorTypes.Count);
            for (int i = 0; i < visualArmorTypes.Count; i++)
            {
                string rawEntry = visualArmorTypes[i];
                if (string.IsNullOrWhiteSpace(rawEntry))
                    continue;

                string[] parts = rawEntry.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                for (int p = 0; p < parts.Length; p++)
                {
                    if (TryParseKnownArmorSilhouette(parts[p], out ArmorMaterialTypes parsed))
                        validCandidates.Add(parsed);
                }
            }
            return validCandidates;
        }
    }
}
