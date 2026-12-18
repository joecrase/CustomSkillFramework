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
        private static readonly Dictionary<string, Dictionary<int, Texture2D>> tintedSpriteSetCache =
            new Dictionary<string, Dictionary<int, Texture2D>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Returns a cached or newly built dictionary of metal-only RGB-tinted sprite textures
        /// matching <paramref name="liveTextures"/> for <paramref name="cacheKey"/>.
        /// </summary>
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
                ApplyBrightMetalSpriteTint(
                    pixels,
                    readable.width,
                    readable.height,
                    templateIndex,
                    parsedTint,
                    out int tintedCount,
                    out int skippedDarkCount,
                    out int skippedWarmCount);

                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"WeaponWidgetSpriteTintHelper.GetOrBuildTintedSpriteSet: key={kvp.Key} ({readable.width}x{readable.height}) tinted={tintedCount}, skippedDark={skippedDarkCount}, skippedWarm={skippedWarmCount}.");

                readable.SetPixels32(pixels);
                readable.Apply(false, false);
                readable.filterMode = kvp.Value.filterMode;
                readable.wrapMode = kvp.Value.wrapMode;
                tintedDict[kvp.Key] = readable;
            }

            tintedSpriteSetCache[cacheKey] = tintedDict;
            return tintedDict;
        }

        /// <summary>Destroys all cached tinted sprite <see cref="Texture2D"/> frames and clears the cache.</summary>
        internal static void ClearCache()
        {
            foreach (var setKvp in tintedSpriteSetCache)
            {
                if (setKvp.Value == null)
                    continue;
                foreach (var texKvp in setKvp.Value)
                {
                    if (texKvp.Value != null)
                        UnityEngine.Object.Destroy(texKvp.Value);
                }
            }
            tintedSpriteSetCache.Clear();
        }

        /// <summary>
        /// Tints cool/neutral metallic sprite pixels while preserving warm brown wooden shafts/stocks,
        /// dark wood shadow borders, and gloved hands.
        /// </summary>
        private static void ApplyBrightMetalSpriteTint(
            Color32[] pixels,
            int width,
            int height,
            int templateIndex,
            Color tintColor,
            out int tintedCount,
            out int skippedDarkCount,
            out int skippedWarmCount)
        {
            tintedCount = 0;
            skippedDarkCount = 0;
            skippedWarmCount = 0;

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
                    skippedWarmCount++;
                    continue;
                }

                int maxC = Mathf.Max(p.r, Mathf.Max(p.g, p.b));
                if (maxC < 28)
                {
                    skippedDarkCount++;
                    continue;
                }

                if (!CustomTomeOfBattleAddendumVisualBridge.IsNeutralGreyPixel(p))
                {
                    skippedWarmCount++;
                    continue;
                }

                tintedCount++;
                float lum = Mathf.Clamp01((p.r * 0.299f + p.g * 0.587f + p.b * 0.114f) / 210f);
                float boost = Mathf.Lerp(0.45f, 1.15f, lum);
                pixels[i] = new Color32(
                    (byte)Mathf.Clamp(Mathf.RoundToInt(tintColor.r * 255f * boost), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(tintColor.g * 255f * boost), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(tintColor.b * 255f * boost), 0, 255),
                    p.a);
            }
        }

        /// <summary>
        /// Flood-fills connected neutral grey pixels anchored along the bottom edge (<c>y &lt;= 2</c>)
        /// of a crossbow frame so the forearm sleeve is excluded without affecting the prod above the glove.
        /// </summary>
        private static bool[] BuildCrossbowSleeveMask(Color32[] pixels, int width, int height)
        {
            var mask = new bool[pixels.Length];
            var queue = new Queue<int>();
            int seedRows = Mathf.Min(3, height);
            int seedMaxX = Mathf.RoundToInt(width * 0.45f);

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

