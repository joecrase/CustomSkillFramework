using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.Utility.AssetInjection;
using DaggerfallWorkshop.Game;

namespace CustomSkillFramework
{
    /// <summary>
    /// Handles low-level texture blitting, two-tone metallic and leather/fur RGB pixel tinting,
    /// XML paperdoll <c>DFPosition</c> offset resolution, and <c>_mask</c> loading for
    /// <c>Configurable Armor Progression</c> (<c>112350..112357</c>) armor sprites.
    /// </summary>
    /// <seealso cref="CustomMaterialCapVisualBridge"/>
    internal static class CustomMaterialCapTintProcessor
    {
        private const int PAPERDOLL_BASE_OFFSET_X = 200;
        private const int PAPERDOLL_BASE_OFFSET_Y = 8;
        private const string SUFFIX_MASK = "_mask";
        private const string XML_KEY_RECT = "rect";

        private static readonly Dictionary<string, Texture2D> capTextureCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Destroys all cached readable source textures loaded from CAP archives or loose PNGs.</summary>
        public static void ClearCache()
        {
            foreach (var kvp in capTextureCache)
            {
                if (kvp.Value != null)
                    UnityEngine.Object.Destroy(kvp.Value);
            }
            capTextureCache.Clear();
        }

        /// <summary>
        /// Builds a two-tone tinted <see cref="ImageData"/> frame for CAP archive <paramref name="archive"/>
        /// and record <paramref name="record"/>, including paperdoll offsets and mask textures.
        /// </summary>
        public static bool TryBuildTintedCapImageData(
            int archive,
            int record,
            Color? metalTint,
            Color? leatherTint,
            out ImageData result)
        {
            result = default;
            string assetName = $"{archive}_{record}-0";
            Texture2D sourceTex = LoadReadableCapTexture(archive, record, assetName);
            if (sourceTex == null)
                return false;

            int width = sourceTex.width;
            int height = sourceTex.height;
            Color32[] pixels = sourceTex.GetPixels32();
            ApplyCapSurfaceTints(pixels, metalTint, leatherTint);

            var outputTex = new Texture2D(width, height, TextureFormat.ARGB32, false);
            outputTex.SetPixels32(pixels);
            outputTex.Apply(false, false);
            if (DaggerfallUI.Instance != null)
                outputTex.filterMode = DaggerfallUI.Instance.GlobalFilterMode;

            DFPosition offset = ResolveCapPaperdollOffset(assetName, width, height);
            Texture2D maskTex = ResolveCapMaskTexture(archive, record, assetName);

            result = new ImageData
            {
                type = ImageTypes.TEXTURE,
                filename = $"TEXTURE.{archive}",
                record = record,
                frame = 0,
                texture = outputTex,
                maskTexture = maskTex,
                width = width,
                height = height,
                offset = offset
            };
            return true;
        }

        /// <summary>
        /// Tints neutral/metallic pixels in CAP sprites with <paramref name="metalTint"/> while
        /// preserving warm brown/tan leather shading untouched unless <paramref name="leatherTint"/> is set.
        /// </summary>
        internal static void ApplyCapSurfaceTints(Color32[] pixels, Color? metalTint, Color? leatherTint)
        {
            if (pixels == null)
                return;

            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 px = pixels[i];
                if (px.a == 0)
                    continue;

                float r = px.r / 255f;
                float g = px.g / 255f;
                float b = px.b / 255f;
                float max = Mathf.Max(r, Mathf.Max(g, b));
                float min = Mathf.Min(r, Mathf.Min(g, b));
                float chroma = max - min;

                // Warm brown/tan/ochre pixels (R > G >= B with noticeable warm separation) are leather/skin/straps.
                bool isWarmLeather = (r > g + 0.03f) && (g >= b - 0.02f) && (chroma > 0.06f);
                if (isWarmLeather)
                {
                    if (leatherTint.HasValue)
                    {
                        Color lt = leatherTint.Value;
                        float lum = max;
                        pixels[i] = new Color32(
                            (byte)Mathf.Clamp(Mathf.RoundToInt(lum * lt.r * 255f), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(lum * lt.g * 255f), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(lum * lt.b * 255f), 0, 255),
                            px.a);
                    }
                    continue;
                }

                // Neutral/desaturated gray & steel-blue pixels are metallic surfaces.
                if (metalTint.HasValue && chroma <= 0.18f)
                {
                    Color mt = metalTint.Value;
                    float lum = max;
                    pixels[i] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(lum * mt.r * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(lum * mt.g * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(lum * mt.b * 255f), 0, 255),
                        px.a);
                }
            }
        }

        internal static Texture2D BlitToReadableTexture(Texture2D rawTex)
        {
            if (rawTex == null)
                return null;

            RenderTexture tmp = RenderTexture.GetTemporary(rawTex.width, rawTex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture prev = RenderTexture.active;
            Graphics.Blit(rawTex, tmp);
            RenderTexture.active = tmp;

            var readable = new Texture2D(rawTex.width, rawTex.height, TextureFormat.ARGB32, false);
            readable.ReadPixels(new Rect(0, 0, rawTex.width, rawTex.height), 0, 0);
            readable.Apply(false, false);

            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(tmp);
            return readable;
        }

        private static DFPosition ResolveCapPaperdollOffset(string assetName, int width, int height)
        {
            if (XMLManager.TryReadXml(TextureReplacement.TexturesPath, assetName, out XMLManager xml))
            {
                Rect rect = xml.GetRect(XML_KEY_RECT, new Rect(0, 0, width, height), 1f);
                return new DFPosition(
                    PAPERDOLL_BASE_OFFSET_X + Mathf.RoundToInt(rect.x),
                    PAPERDOLL_BASE_OFFSET_Y + Mathf.RoundToInt(rect.y));
            }
            return new DFPosition(PAPERDOLL_BASE_OFFSET_X, PAPERDOLL_BASE_OFFSET_Y);
        }

        private static Texture2D ResolveCapMaskTexture(int archive, int record, string assetName)
        {
            if (TextureReplacement.TryImportTexture(archive, record, 0, TextureMap.Mask, true, out Texture2D maskTex))
                return maskTex;

            Mod capMod = CustomMaterialCapCompat.GetCachedCapMod();
            if (capMod != null && capMod.HasAsset(assetName + SUFFIX_MASK))
                return capMod.GetAsset<Texture2D>(assetName + SUFFIX_MASK);

            return null;
        }

        private static Texture2D LoadReadableCapTexture(int archive, int record, string assetName)
        {
            if (capTextureCache.TryGetValue(assetName, out Texture2D cached) && cached != null)
                return cached;

            Texture2D rawTex = null;
            if (TextureReplacement.TryImportTexture(archive, record, 0, out Texture2D imported))
            {
                rawTex = imported;
            }
            else
            {
                Mod capMod = CustomMaterialCapCompat.GetCachedCapMod();
                if (capMod != null && capMod.HasAsset(assetName))
                    rawTex = capMod.GetAsset<Texture2D>(assetName);
            }

            Texture2D readable = BlitToReadableTexture(rawTex);
            if (readable != null)
                capTextureCache[assetName] = readable;
            return readable;
        }
    }
}
