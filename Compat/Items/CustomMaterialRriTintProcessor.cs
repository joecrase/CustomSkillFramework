using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Performs pixel-level RGB tinting for <c>RoleplayRealism-Items</c> weapon and armor textures,
    /// independently tinting neutral-grey metallic pixels (<c>spread &lt;= 28</c>, optionally using
    /// <c>_Silver</c> highlights) and warm leather/fur pixels (<c>spread &gt; 28</c>) while preserving
    /// luminance shading and alpha masks.
    /// </summary>
    /// <seealso cref="CustomMaterialRriVisualBridge"/>
    internal static class CustomMaterialRriTintProcessor
    {
        private const int NEUTRAL_METAL_MAX_SPREAD = 28;
        private const int SILVER_HIGHLIGHT_MAX_SPREAD = 32;
        private const float LUMA_WEIGHT_R = 0.299f;
        private const float LUMA_WEIGHT_G = 0.587f;
        private const float LUMA_WEIGHT_B = 0.114f;
        private const float METAL_LUMA_REFERENCE_WHITE = 210f;
        private const float LEATHER_LUMA_REFERENCE_WHITE = 180f;
        private const float METAL_BOOST_MIN = 0.45f;
        private const float LEATHER_BOOST_MIN = 0.40f;
        private const float TINT_BOOST_MAX = 1.15f;
        private const float BYTE_MAX_CHANNEL = 255f;

        /// <summary>
        /// Tints strictly metallic studs, rivets, trim, and weapon blades while keeping warm brown
        /// leather/cloth bodies and wooden shafts natural.
        /// </summary>
        /// <param name="basePixels">Mutable RGBA pixel buffer to tint in-place.</param>
        /// <param name="silverPixels">Optional <c>_Silver</c> variant pixel buffer used for specular highlights.</param>
        /// <param name="tintColor">Target metallic RGB tint color.</param>
        internal static void ApplyMetalOnlyTint(Color32[] basePixels, Color32[] silverPixels, Color tintColor)
        {
            ApplySurfaceTints(basePixels, silverPixels, tintColor, null);
        }

        /// <summary>
        /// Applies independent metallic (<c>spread &lt;= 28</c>) and leather/fur (<c>spread &gt; 28</c>)
        /// RGB tints to <paramref name="basePixels"/> while preserving luminance shading.
        /// </summary>
        /// <param name="basePixels">Mutable RGBA pixel buffer to tint in-place.</param>
        /// <param name="silverPixels">Optional <c>_Silver</c> variant pixel buffer used for metallic highlights.</param>
        /// <param name="metalTint">Optional RGB tint applied to neutral-grey metallic pixels.</param>
        /// <param name="leatherTint">Optional RGB tint applied to warm leather/fur/cloth pixels.</param>
        internal static void ApplySurfaceTints(
            Color32[] basePixels,
            Color32[] silverPixels,
            Color? metalTint,
            Color? leatherTint)
        {
            if (basePixels == null)
                return;

            for (int i = 0; i < basePixels.Length; i++)
            {
                Color32 p = basePixels[i];
                if (p.a == 0)
                    continue;

                int maxC = Mathf.Max(p.r, Mathf.Max(p.g, p.b));
                int minC = Mathf.Min(p.r, Mathf.Min(p.g, p.b));
                bool isNeutralMetal = (maxC - minC) <= NEUTRAL_METAL_MAX_SPREAD;

                if (isNeutralMetal && metalTint.HasValue)
                    basePixels[i] = TintNeutralMetalPixel(p, silverPixels != null ? silverPixels[i] : p, silverPixels != null, metalTint.Value);
                else if (!isNeutralMetal && leatherTint.HasValue)
                    basePixels[i] = TintLeatherOrFurPixel(p, leatherTint.Value);
            }
        }

        /// <summary>
        /// Tints a single neutral-grey metallic pixel using <paramref name="silverPixel"/> luminance when valid.
        /// </summary>
        private static Color32 TintNeutralMetalPixel(Color32 basePixel, Color32 silverPixel, bool hasSilver, Color tintColor)
        {
            Color32 highlight = silverPixel;
            if (hasSilver)
            {
                int hMax = Mathf.Max(highlight.r, Mathf.Max(highlight.g, highlight.b));
                int hMin = Mathf.Min(highlight.r, Mathf.Min(highlight.g, highlight.b));
                if ((hMax - hMin) > SILVER_HIGHLIGHT_MAX_SPREAD)
                    highlight = basePixel;
            }

            float lum = Mathf.Clamp01((highlight.r * LUMA_WEIGHT_R + highlight.g * LUMA_WEIGHT_G + highlight.b * LUMA_WEIGHT_B) / METAL_LUMA_REFERENCE_WHITE);
            float boost = Mathf.Lerp(METAL_BOOST_MIN, TINT_BOOST_MAX, lum);
            return new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt(tintColor.r * BYTE_MAX_CHANNEL * boost), 0, byte.MaxValue),
                (byte)Mathf.Clamp(Mathf.RoundToInt(tintColor.g * BYTE_MAX_CHANNEL * boost), 0, byte.MaxValue),
                (byte)Mathf.Clamp(Mathf.RoundToInt(tintColor.b * BYTE_MAX_CHANNEL * boost), 0, byte.MaxValue),
                basePixel.a);
        }

        /// <summary>
        /// Tints a single warm leather, fur, or cloth pixel while preserving its underlying Rec. 601 shading.
        /// </summary>
        private static Color32 TintLeatherOrFurPixel(Color32 basePixel, Color tintColor)
        {
            float lum = Mathf.Clamp01((basePixel.r * LUMA_WEIGHT_R + basePixel.g * LUMA_WEIGHT_G + basePixel.b * LUMA_WEIGHT_B) / LEATHER_LUMA_REFERENCE_WHITE);
            float boost = Mathf.Lerp(LEATHER_BOOST_MIN, TINT_BOOST_MAX, lum);
            return new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt(tintColor.r * BYTE_MAX_CHANNEL * boost), 0, byte.MaxValue),
                (byte)Mathf.Clamp(Mathf.RoundToInt(tintColor.g * BYTE_MAX_CHANNEL * boost), 0, byte.MaxValue),
                (byte)Mathf.Clamp(Mathf.RoundToInt(tintColor.b * BYTE_MAX_CHANNEL * boost), 0, byte.MaxValue),
                basePixel.a);
        }
    }
}
