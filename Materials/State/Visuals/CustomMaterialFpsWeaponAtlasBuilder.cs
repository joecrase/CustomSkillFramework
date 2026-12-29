using System.Collections.Generic;
using System.IO;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Utility;

namespace CustomSkillFramework
{
    /// <summary>
    /// Cached first-person weapon sprite atlas with blade-only metallic tinting applied.
    /// </summary>
    /// <seealso cref="CustomMaterialFpsWeaponAtlasBuilder"/>
    /// <seealso cref="CustomMaterialFpsWeaponAtlasHelper"/>
    internal sealed class CachedBladeTintedAtlas
    {
        public string FileName;
        public string MaterialId;
        public Color32 TintColor;
        public Texture2D AtlasTexture;
        public Rect[] WeaponRects;
        public RecordIndex[] WeaponIndices;
    }

    /// <summary>
    /// Reads raw DFU <see cref="CifRciFile"/> weapon frames, applies metallic tinting strictly to
    /// blade palette indices (<c>0x70..0x7F</c>) on top of a luminous Silver dye ramp while leaving
    /// hilts/hands untouched, dilates borders, and packs the frames into a <see cref="Texture2D"/> atlas.
    /// </summary>
    /// <seealso cref="CustomMaterialFpsWeaponAtlasHelper"/>
    /// <seealso cref="CustomMaterialItemTintTextureBuilder"/>
    internal static class CustomMaterialFpsWeaponAtlasBuilder
    {
        private const int AtlasPadding = 2;
        private const int FrameBorder = 2;

        /// <summary>
        /// Builds and packs a blade-tinted <see cref="CachedBladeTintedAtlas"/> for <paramref name="filename"/>.
        /// </summary>
        public static CachedBladeTintedAtlas BuildBladeTintedAtlas(string filename, string materialId, Color32 tint32)
        {
            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || !dfUnity.IsReady || string.IsNullOrEmpty(dfUnity.Arena2Path))
                return null;

            string cifPath = Path.Combine(dfUnity.Arena2Path, filename);
            if (!File.Exists(cifPath))
                return null;

            var cif = new CifRciFile();
            cif.Palette.Load(Path.Combine(dfUnity.Arena2Path, cif.PaletteName));
            if (!cif.Load(cifPath, FileUsage.UseMemory, true))
                return null;

            Color tintLinear = tint32;
            var textures = new List<Texture2D>();
            var indices = new List<RecordIndex>();

            for (int record = 0; record < cif.RecordCount; record++)
            {
                int frames = cif.GetFrameCount(record);
                DFSize size = cif.GetSize(record);
                indices.Add(new RecordIndex
                {
                    startIndex = textures.Count,
                    frameCount = frames,
                    width = size.Width,
                    height = size.Height
                });

                for (int frame = 0; frame < frames; frame++)
                {
                    DFBitmap rawBitmap = cif.GetDFBitmap(record, frame);
                    DFBitmap silverBitmap = ImageProcessing.ChangeDye(rawBitmap, DyeColors.Silver, DyeTargets.WeaponsAndArmor);

                    DFSize sz;
                    Color32[] colors = cif.GetColor32(silverBitmap, 0, FrameBorder, out sz);

                    ApplyBladeMaskTintToColor32(
                        rawBitmap.Data,
                        rawBitmap.Width,
                        rawBitmap.Height,
                        colors,
                        sz.Width,
                        FrameBorder,
                        tintLinear);

                    ImageProcessing.DilateColors(ref colors, sz);

                    var tex = new Texture2D(sz.Width, sz.Height, TextureFormat.ARGB32, false);
                    tex.SetPixels32(colors);
                    tex.Apply(true);
                    textures.Add(tex);
                }
            }

            if (textures.Count == 0)
                return null;

            var atlasTexture = new Texture2D(512, 512, TextureFormat.ARGB32, false);
            Rect[] rectsOut = atlasTexture.PackTextures(textures.ToArray(), AtlasPadding, 2048);

            for (int i = 0; i < textures.Count; i++)
                UnityEngine.Object.Destroy(textures[i]);

            float ru = 1f / atlasTexture.width;
            float rv = 1f / atlasTexture.height;
            for (int i = 0; i < rectsOut.Length; i++)
            {
                Rect rct = rectsOut[i];
                rct.xMin += FrameBorder * ru;
                rct.xMax -= FrameBorder * ru;
                rct.yMin += FrameBorder * rv;
                rct.yMax -= FrameBorder * rv;
                rectsOut[i] = rct;
            }

            return new CachedBladeTintedAtlas
            {
                FileName = filename,
                MaterialId = materialId,
                TintColor = tint32,
                AtlasTexture = atlasTexture,
                WeaponRects = rectsOut,
                WeaponIndices = indices.ToArray()
            };
        }

        internal static bool IsBladeMetalPaletteIndex(byte palIdx)
        {
            // Daggerfall's official WeaponsAndArmor metal dye ramp is strictly 0x70..0x7F.
            return palIdx >= 0x70 && palIdx <= 0x7F;
        }

        internal static void ApplyBladeMaskTintToColor32(
            byte[] rawPaletteIndices,
            int rawWidth,
            int rawHeight,
            Color32[] borderedColors,
            int borderedWidth,
            int border,
            Color tintColor)
        {
            if (rawPaletteIndices == null || borderedColors == null)
                return;

            for (int y = 0; y < rawHeight; y++)
            {
                int rawRow = y * rawWidth;
                // BaseImageFile.GetColor32 flips Y (top-to-bottom DFBitmap -> bottom-to-top Unity Texture2D)
                int dstY = (rawHeight - 1 - y) + border;
                int dstRow = dstY * borderedWidth + border;
                for (int x = 0; x < rawWidth; x++)
                {
                    byte palIdx = rawPaletteIndices[rawRow + x];
                    if (IsBladeMetalPaletteIndex(palIdx))
                    {
                        int dstIdx = dstRow + x;
                        Color32 src = borderedColors[dstIdx];
                        if (src.a != 0)
                        {
                            borderedColors[dstIdx] = new Color32(
                                (byte)Mathf.Clamp(Mathf.RoundToInt(src.r * tintColor.r), 0, 255),
                                (byte)Mathf.Clamp(Mathf.RoundToInt(src.g * tintColor.g), 0, 255),
                                (byte)Mathf.Clamp(Mathf.RoundToInt(src.b * tintColor.b), 0, 255),
                                src.a);
                        }
                    }
                }
            }
        }
    }
}
