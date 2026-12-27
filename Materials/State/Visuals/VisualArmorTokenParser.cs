using System;
using System.Collections.Generic;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Target mod scope qualifier parsed from an inline <c>VisualArmorTypes</c> suffix
    /// (such as <c>"Leather:Vanilla"</c> or <c>"Leather:RRI"</c>).
    /// </summary>
    internal enum VisualArmorScope
    {
        Any = 0,
        VanillaOnly = 1,
        RriOnly = 2,
        CapOnly = 3
    }

    /// <summary>
    /// Parsed representation of a single <see cref="CustomMaterialDefinition.VisualArmorTypes"/> entry,
    /// separating the base family token from optional inline variant indices and mod-scope qualifiers.
    /// </summary>
    internal readonly struct VisualArmorSpec
    {
        public string FamilyToken { get; }
        public VisualArmorScope Scope { get; }
        public IReadOnlyList<int> InlineVariants { get; }

        public VisualArmorSpec(string familyToken, VisualArmorScope scope, IReadOnlyList<int> inlineVariants)
        {
            FamilyToken = familyToken ?? string.Empty;
            Scope = scope;
            InlineVariants = inlineVariants ?? Array.Empty<int>();
        }
    }

    /// <summary>
    /// Parses <see cref="CustomMaterialDefinition.VisualArmorTypes"/> strings into <see cref="VisualArmorSpec"/>
    /// records so vanilla DFU armor silhouettes and <c>RoleplayRealism-Items</c> sub-variants share one schema.
    /// </summary>
    internal static class VisualArmorTokenParser
    {
        public const string SCOPE_VANILLA = "vanilla";
        public const string SCOPE_RRI = "rri";
        public const string SCOPE_CAP = "cap";

        /// <summary>
        /// Splits <paramref name="visualArmorTypes"/> on commas (outside <c>family:v1,v2</c> lists) and
        /// parses each entry into a normalized <see cref="VisualArmorSpec"/>.
        /// </summary>
        public static List<VisualArmorSpec> ParseAll(List<string> visualArmorTypes)
        {
            var results = new List<VisualArmorSpec>();
            if (visualArmorTypes == null || visualArmorTypes.Count == 0)
                return results;

            for (int i = 0; i < visualArmorTypes.Count; i++)
            {
                string raw = visualArmorTypes[i];
                if (string.IsNullOrWhiteSpace(raw))
                    continue;

                if (raw.IndexOf(':') >= 0)
                {
                    if (TryParseSingleToken(raw, out VisualArmorSpec spec))
                        results.Add(spec);
                    continue;
                }

                string[] parts = raw.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                for (int p = 0; p < parts.Length; p++)
                {
                    if (TryParseSingleToken(parts[p], out VisualArmorSpec spec))
                        results.Add(spec);
                }
            }
            return results;
        }

        /// <summary>
        /// Parses a single <c>"Family"</c> or <c>"Family:Qualifier"</c> entry into a <see cref="VisualArmorSpec"/>.
        /// </summary>
        public static bool TryParseSingleToken(string rawToken, out VisualArmorSpec spec)
        {
            spec = default;
            if (string.IsNullOrWhiteSpace(rawToken))
                return false;

            string trimmed = rawToken.Trim();
            int colonIdx = trimmed.IndexOf(':');
            if (colonIdx < 0)
            {
                spec = new VisualArmorSpec(trimmed.ToLowerInvariant(), VisualArmorScope.Any, Array.Empty<int>());
                return true;
            }

            string family = trimmed.Substring(0, colonIdx).Trim().ToLowerInvariant();
            string qualifier = trimmed.Substring(colonIdx + 1).Trim();
            if (string.IsNullOrEmpty(family))
                return false;

            VisualArmorScope scope = VisualArmorScope.Any;
            var variants = new List<int>();
            string[] subParts = qualifier.Split(new[] { ',', ':' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < subParts.Length; i++)
            {
                string part = subParts[i].Trim();
                if (string.Equals(part, SCOPE_VANILLA, StringComparison.OrdinalIgnoreCase))
                {
                    scope = VisualArmorScope.VanillaOnly;
                }
                else if (string.Equals(part, SCOPE_RRI, StringComparison.OrdinalIgnoreCase))
                {
                    scope = VisualArmorScope.RriOnly;
                }
                else if (string.Equals(part, SCOPE_CAP, StringComparison.OrdinalIgnoreCase))
                {
                    scope = VisualArmorScope.CapOnly;
                }
                else if (int.TryParse(part, out int parsedIdx) && parsedIdx >= 0)
                {
                    if (parsedIdx >= 10 && scope == VisualArmorScope.Any)
                        scope = VisualArmorScope.RriOnly;
                    if (!variants.Contains(parsedIdx))
                        variants.Add(parsedIdx);
                }
            }

            spec = new VisualArmorSpec(family, scope, variants);
            return true;
        }
    }
}
