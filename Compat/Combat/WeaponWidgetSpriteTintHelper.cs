using System;
using System.Collections.Generic;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Builds and caches metal-only RGB-tinted sprite frames for third-party custom first-person
    /// weapon sprite overrides (such as <c>Weapon Widget</c>'s <c>FPSWeaponClone.customTextures</c>
    /// for TOBA <c>Crossbow</c> 1307 and <c>Spear</c> 1308), keeping wooden shafts/stocks and
    /// gloved hands natural while tinting metallic blades and prods.
    /// </summary>
    /// <seealso cref="CustomWeaponWidgetCompat"/>
    /// <seealso cref="CustomTomeOfBattleAddendumVisualBridge"/>
    internal static class WeaponWidgetSpriteTintHelper
    {
        private const int DARK_WOOD_BORDER_MAX_CHANNEL = 28;
        private const float LUMA_WEIGHT_R = 0.299f;
        private const float LUMA_WEIGHT_G = 0.587f;
        private const float LUMA_WEIGHT_B = 0.114f;
        private const float LUMA_REFERENCE_WHITE = 210f;
        private const float TINT_BOOST_MIN = 0.45f;
        private const float TINT_BOOST_MAX = 1.15f;
        private const float BYTE_MAX_CHANNEL = 255f;
        private const int CROSSBOW_SLEEVE_SEED_ROWS = 3;
        private const float CROSSBOW_SLEEVE_SEED_WIDTH_RATIO = 0.45f;

        /// <summary>
        /// Pixel classification counts returned by <see cref="ApplyBrightMetalSpriteTint"/> for trace diagnostics.
        /// </summary>
        private struct SpriteTintStats
        {
            public int TintedCount;
            public int SkippedDarkCount;
            public int SkippedWarmCount;
        }

        private static readonly Dictionary<string, Dictionary<int, Texture2D>> tintedSpriteSetCache =
            new Dictionary<string, Dictionary<int, Texture2D>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Returns a cached or newly built dictionary of metal-only RGB-tinted sprite textures
        /// matching <paramref name="liveTextures"/> for <paramref name="cacheKey"/>.
        /// </summary>
        /// <param name="cacheKey">Composite key encoding material ID, template index, enchantment flag, and RGB hex.</param>
        /// <param name="liveTextures">Untinted source frames keyed by animation frame index.</param>
        /// <param name="templateIndex">Weapon template index (used to activate crossbow forearm sleeve masking).</param>
        /// <param name="parsedTint">Target metallic RGB tint color.</param>
        /// <returns>Dictionary of readable tinted <see cref="Texture2D"/> frames keyed by animation frame index.</returns>
        internal static Dictionary<int, Texture2D> GetOrBuildTintedSpriteSet(
            string cacheKey,
            Dictionary<int, Texture2D> liveTextures,
            int templateIndex,
            Color parsedTint)
        {
            if (tintedSpriteSetCache.TryGetValue(cacheKey, out Dictionary<int, Texture2D> tintedDict))
                return tintedDict;

            tintedDict = new Dictionary<int, Texture2D>(liveTextures.Count);
            foreach (var kvp in liveTextures)
            {
                if (kvp.Value == null)
                    continue;

                Texture2D readable = CustomTomeOfBattleAddendumVisualBridge.CopyToReadableTexture(kvp.Value);
                Color32[] pixels = readable.GetPixels32();
                SpriteTintStats stats = ApplyBrightMetalSpriteTint(
                    pixels,
                    readable.width,
                    readable.height,
                    templateIndex,
                    parsedTint);

                if (CustomSkillFrameworkMod.VerboseLogging)
                {
                    CustomSkillFrameworkMod.LogTrace(
                        $"WeaponWidgetSpriteTintHelper.GetOrBuildTintedSpriteSet: key={kvp.Key} ({readable.width}x{readable.height}) tinted={stats.TintedCount}, skippedDark={stats.SkippedDarkCount}, skippedWarm={stats.SkippedWarmCount}.");
                }

                readable.SetPixels32(pixels);
                readable.Apply(false, false);
                readable.filterMode = kvp.Value.filterMode;
                readable.wrapMode = kvp.Value.wrapMode;
                tintedDict[kvp.Key] = readable;
            }

            tintedSpriteSetCache[cacheKey] = tintedDict;
            return tintedDict;
        }

        /// <summary>
        /// Destroys all cached tinted sprite <see cref="Texture2D"/> frames and clears the cache.
        /// </summary>
        internal static void ClearCache()
        {
            int destroyedCount = 0;
            foreach (var setKvp in tintedSpriteSetCache)
            {
                if (setKvp.Value == null)
                    continue;
                foreach (var texKvp in setKvp.Value)
                {
                    if (texKvp.Value != null)
                    {
                        UnityEngine.Object.Destroy(texKvp.Value);
                        destroyedCount++;
                    }
                }
            }
            tintedSpriteSetCache.Clear();

            if (CustomSkillFrameworkMod.VerboseLogging && destroyedCount > 0)
                CustomSkillFrameworkMod.LogTrace($"WeaponWidgetSpriteTintHelper.ClearCache: destroyed {destroyedCount} cached sprite texture(s).");
        }

        /// <summary>
        /// Tints cool/neutral metallic sprite pixels in-place while preserving warm brown wooden
        /// shafts/stocks, dark wood shadow borders, and gloved hands/sleeves.
        /// </summary>
        /// <param name="pixels">Mutable RGBA pixel buffer for a single weapon sprite frame.</param>
        /// <param name="width">Frame width in pixels.</param>
        /// <param name="height">Frame height in pixels.</param>
        /// <param name="templateIndex">Weapon template index (crossbow frames mask the lower-left forearm sleeve).</param>
        /// <param name="tintColor">Target metallic RGB tint color.</param>
        /// <returns>Pixel classification counts for trace diagnostics.</returns>
        private static SpriteTintStats ApplyBrightMetalSpriteTint(
            Color32[] pixels,
            int width,
            int height,
            int templateIndex,
            Color tintColor)
        {
            var stats = new SpriteTintStats();

            bool[] sleeveMask = templateIndex == ModCompatKeys.TOBA_TEMPLATE_CROSSBOW
                ? BuildCrossbowSleeveMask(pixels, width, height)
                : null;

            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 p = pixels[i];
                if (p.a == 0)
                    continue;

                if (sleeveMask != null && sleeveMask[i])
                {
                    stats.SkippedWarmCount++;
                    continue;
                }

                // Preserve near-black outlines and dark wood shadow borders without tint bleed
                int maxC = Mathf.Max(p.r, Mathf.Max(p.g, p.b));
                if (maxC < DARK_WOOD_BORDER_MAX_CHANNEL)
                {
                    stats.SkippedDarkCount++;
                    continue;
                }

                if (!CustomTomeOfBattleAddendumVisualBridge.IsNeutralGreyPixel(p))
                {
                    stats.SkippedWarmCount++;
                    continue;
                }

                stats.TintedCount++;
                // Scale tint intensity by Rec. 601 luminance so metallic highlights remain crisp
                float lum = Mathf.Clamp01((p.r * LUMA_WEIGHT_R + p.g * LUMA_WEIGHT_G + p.b * LUMA_WEIGHT_B) / LUMA_REFERENCE_WHITE);
                float boost = Mathf.Lerp(TINT_BOOST_MIN, TINT_BOOST_MAX, lum);
                pixels[i] = new Color32(
                    (byte)Mathf.Clamp(Mathf.RoundToInt(tintColor.r * BYTE_MAX_CHANNEL * boost), 0, byte.MaxValue),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(tintColor.g * BYTE_MAX_CHANNEL * boost), 0, byte.MaxValue),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(tintColor.b * BYTE_MAX_CHANNEL * boost), 0, byte.MaxValue),
                    p.a);
            }

            return stats;
        }

        /// <summary>
        /// Flood-fills connected neutral grey pixels anchored along the bottom-left edge
        /// of a crossbow frame so the forearm sleeve is excluded without affecting the prod above the glove.
        /// </summary>
        /// <param name="pixels">RGBA pixel buffer for the crossbow frame.</param>
        /// <param name="width">Frame width in pixels.</param>
        /// <param name="height">Frame height in pixels.</param>
        /// <returns>Boolean mask where <see langword="true"/> marks forearm sleeve pixels to keep untinted.</returns>
        private static bool[] BuildCrossbowSleeveMask(Color32[] pixels, int width, int height)
        {
            var mask = new bool[pixels.Length];
            var queue = new Queue<int>();
            int seedRows = Mathf.Min(CROSSBOW_SLEEVE_SEED_ROWS, height);
            int seedMaxX = Mathf.RoundToInt(width * CROSSBOW_SLEEVE_SEED_WIDTH_RATIO);

            for (int y = 0; y < seedRows; y++)
            {
                int rowOffset = y * width;
                for (int x = 0; x < seedMaxX; x++)
                {
                    int idx = rowOffset + x;
                    if (CustomTomeOfBattleAddendumVisualBridge.IsNeutralGreyPixel(pixels[idx]))
                    {
                        mask[idx] = true;
                        queue.Enqueue(idx);
                    }
                }
            }

            while (queue.Count > 0)
            {
                int idx = queue.Dequeue();
                int x = idx % width;
                int y = idx / width;

                TryEnqueueSleeveNeighbor(pixels, mask, queue, x - 1, y, width, height);
                TryEnqueueSleeveNeighbor(pixels, mask, queue, x + 1, y, width, height);
                TryEnqueueSleeveNeighbor(pixels, mask, queue, x, y - 1, width, height);
                TryEnqueueSleeveNeighbor(pixels, mask, queue, x, y + 1, width, height);
            }

            return mask;
        }

        /// <summary>
        /// Marks <c>(x, y)</c> as part of the forearm sleeve mask and enqueues it for 4-way flood-fill
        /// when in bounds, unvisited, and neutral grey.
        /// </summary>
        private static void TryEnqueueSleeveNeighbor(
            Color32[] pixels,
            bool[] mask,
            Queue<int> queue,
            int x,
            int y,
            int width,
            int height)
        {
            if (x < 0 || x >= width || y < 0 || y >= height)
                return;

            int idx = y * width + x;
            if (!mask[idx] && CustomTomeOfBattleAddendumVisualBridge.IsNeutralGreyPixel(pixels[idx]))
            {
                mask[idx] = true;
                queue.Enqueue(idx);
            }
        }
    }
}

