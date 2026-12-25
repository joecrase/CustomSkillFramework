using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Utility;

namespace CustomSkillFramework
{
    /// <summary>
    /// Reads raw DFU inventory/paperdoll <see cref="ImageData"/> frames, preserves non-metal
    /// wood/leather/hilt palette pixels while tinting metallic pixels (<c>0x70..0x7F</c>) on top
    /// of a luminous Silver dye ramp, and produces readable <see cref="Texture2D"/> instances for
    /// <see cref="CustomMaterialItemTintHelper"/>.
    /// </summary>
    /// <seealso cref="CustomMaterialItemTintHelper"/>
    /// <seealso cref="CustomMaterialFpsWeaponAtlasBuilder"/>
    internal static class CustomMaterialItemTintTextureBuilder
    {
        /// <summary>
        /// Returns <see langword="true"/> when <paramref name="idx"/> belongs to DFU's brown, tan,
        /// buckskin, and ochre leather/hide/strap palette ramps (<c>0x00</c>, <c>0x20..0x5F</c>,
        /// <c>0x80..0x9F</c>, <c>0xB0..0xBF</c>, and optionally <c>0x79..0x7F</c> when not overridden
        /// by a metallic tint), strictly excluding paperdoll skin (<c>0x60..0x6F</c>) and lower metallic
        /// (<c>0x70..0x78</c>) ramps.
        /// </summary>
        private static bool IsLeatherPaletteIndex(byte idx, bool includeFleshBrownRamp)
        {
            if (idx == 0x00 || (idx >= 0x79 && idx <= 0x7F))
                return true;

            byte rampBase = (byte)(idx & 0xF0);
            if (rampBase == 0x40)
                return includeFleshBrownRamp;

            return rampBase == 0x20 ||
                   rampBase == 0x30 ||
                   rampBase == 0x90 ||
                   rampBase == 0xB0;
        }

        /// <summary>
        /// Builds a tinted <see cref="ImageData"/> (with a readable <see cref="Texture2D"/>) applying
        /// optional metallic (<c>0x70..0x7F</c>) and/or leather (<c>0x20..0x4F</c>, <c>0x79..0x7F</c>) tints.
        /// </summary>
        internal static bool TryBuildTintedItemImageData(
            int archive,
            int record,
            bool removeMask,
            Color? metalTintColor,
            Color? leatherTintColor,
            out ImageData result,
            bool isFootwear = false)
        {
            result = default;
            if (!metalTintColor.HasValue && !leatherTintColor.HasValue)
                return false;

            if (!TryLoadPreparedBitmap(archive, record, removeMask, out ImageData data))
                return false;

            // Capture raw 8-bit palette indices and pre-dye RGB colors BEFORE ChangeDye so metal and
            // warm brown leather pixels are masked independently while neutral grey shadows and skin stay untouched.
            byte[] rawIndices = (byte[])data.dfBitmap.Data.Clone();
            int alphaIndex = data.hasAlpha ? data.alphaIndex : -1;
            Color32[] origColors = leatherTintColor.HasValue ? data.dfBitmap.GetColor32(alphaIndex) : null;
            int rawWidth = data.dfBitmap.Width;
            int rawHeight = data.dfBitmap.Height;
            if (rawWidth <= 0 || rawHeight <= 0)
                return false;

            if (metalTintColor.HasValue)
            {
                // Start from luminous Silver dye ramp so highlights stay bright when multiplied by metalTintColor
                data.dfBitmap = ImageProcessing.ChangeDye(data.dfBitmap, DyeColors.Silver, DyeTargets.WeaponsAndArmor);
                if (data.dfBitmap == null || data.dfBitmap.Data == null)
                    return false;
            }

            Color32[] colors = data.dfBitmap.GetColor32(alphaIndex);
            if (colors == null)
                return false;

            if (metalTintColor.HasValue)
            {
                CustomMaterialFpsWeaponAtlasBuilder.ApplyBladeMaskTintToColor32(
                    rawIndices,
                    rawWidth,
                    rawHeight,
                    colors,
                    rawWidth,
                    border: 0,
                    metalTintColor.Value);
            }

            // Footwear (shin greaves) exposes bare calves using 0x40..0x4F while leather shoe toes use 0x79..0x7F.
            if (leatherTintColor.HasValue)
                ApplyLeatherRampTint(rawIndices, colors, leatherTintColor.Value, origColors: origColors, includeFleshBrownRamp: !isFootwear);

            var tinted = new Texture2D(rawWidth, rawHeight, TextureFormat.ARGB32, false);
            tinted.SetPixels32(colors, 0);
            tinted.Apply(false, false); // Keep readable for PaperDollRenderer.GetEquipIndex pixel picking
            if (DaggerfallUI.Instance != null)
                tinted.filterMode = DaggerfallUI.Instance.GlobalFilterMode;

            data.texture = tinted;
            result = data;
            return true;
        }

        /// <summary>
        /// Tints warm brown vanilla leather, fur, and strap palette pixels while preserving underlying
        /// luminance shading and leaving neutral grey shadows, metallic (<c>0x70..0x78</c>), and skin (<c>0x60..0x6F</c>) pixels intact.
        /// </summary>
        internal static void ApplyLeatherRampTint(
            byte[] rawIndices,
            Color32[] colors,
            Color leatherTint,
            Color32[] origColors = null,
            bool includeFleshBrownRamp = true)
        {
            Color32[] paletteRef = origColors ?? colors;
            int count = Mathf.Min(rawIndices.Length, Mathf.Min(colors.Length, paletteRef.Length));
            for (int i = 0; i < count; i++)
            {
                byte idx = rawIndices[i];
                if (!IsLeatherPaletteIndex(idx, includeFleshBrownRamp))
                    continue;

                Color32 orig = paletteRef[i];
                if (orig.a == 0 || orig.r <= orig.b + 5)
                    continue;

                // Preserve bright yellow/gold belt buckles in 0x90..0x9F while tinting brown leather
                if ((idx & 0xF0) == 0x90 && orig.g > orig.r * 0.84f)
                    continue;

                float lum = Mathf.Clamp01((orig.r * 0.299f + orig.g * 0.587f + orig.b * 0.114f) / 180f);
                float boost = Mathf.Lerp(0.40f, 1.15f, lum);
                colors[i] = new Color32(
                    (byte)Mathf.Clamp(Mathf.RoundToInt(leatherTint.r * 255f * boost), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(leatherTint.g * 255f * boost), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(leatherTint.b * 255f * boost), 0, 255),
                    orig.a);
            }
        }

        /// <summary>Maps a <see cref="DyeColors"/> enum preset to an RGB <see cref="Color"/> for custom-slot leather tinting.</summary>
        internal static bool TryResolveDyePresetColor(DyeColors dye, out Color color)
        {
            color = Color.white;
            switch (dye)
            {
                case DyeColors.Blue: color = new Color(0.24f, 0.44f, 0.88f); return true;
                case DyeColors.Grey: color = new Color(0.55f, 0.57f, 0.60f); return true;
                case DyeColors.Red: color = new Color(0.84f, 0.20f, 0.20f); return true;
                case DyeColors.DarkBrown: color = new Color(0.42f, 0.25f, 0.14f); return true;
                case DyeColors.Purple: color = new Color(0.58f, 0.26f, 0.78f); return true;
                case DyeColors.LightBrown: color = new Color(0.76f, 0.54f, 0.34f); return true;
                case DyeColors.White: color = new Color(0.92f, 0.92f, 0.94f); return true;
                case DyeColors.Aquamarine: color = new Color(0.22f, 0.82f, 0.78f); return true;
                case DyeColors.Yellow: color = new Color(0.92f, 0.80f, 0.22f); return true;
                case DyeColors.Green: color = new Color(0.22f, 0.68f, 0.28f); return true;
                case DyeColors.Iron: color = new Color(0.50f, 0.52f, 0.56f); return true;
                case DyeColors.Steel: color = new Color(0.62f, 0.66f, 0.72f); return true;
                case DyeColors.Elven: color = new Color(0.58f, 0.76f, 0.64f); return true;
                case DyeColors.Dwarven: color = new Color(0.76f, 0.56f, 0.28f); return true;
                case DyeColors.Mithril: color = new Color(0.56f, 0.72f, 0.92f); return true;
                case DyeColors.Adamantium: color = new Color(0.36f, 0.44f, 0.58f); return true;
                case DyeColors.Ebony: color = new Color(0.22f, 0.22f, 0.26f); return true;
                case DyeColors.Orcish: color = new Color(0.34f, 0.54f, 0.32f); return true;
                case DyeColors.Daedric: color = new Color(0.68f, 0.16f, 0.18f); return true;
                default: return false;
            }
        }

        /// <summary>
        /// Loads raw DFU <see cref="ImageData"/> for <paramref name="archive"/> and <paramref name="record"/>,
        /// applies DFU's hardcoded archive 237 offset adjustment and mask updates, and strips mask pixels when requested.
        /// </summary>
        private static bool TryLoadPreparedBitmap(int archive, int record, bool removeMask, out ImageData data)
        {
            data = default;
            string filename = TextureFile.IndexToFileName(archive);
            if (string.IsNullOrEmpty(filename))
                return false;

            data = ImageReader.GetImageData(filename, record, 0, true, false, false);
            if (data.type == ImageTypes.None || data.dfBitmap == null || data.dfBitmap.Data == null)
                return false;

            // Preserve DFU's hardcoded offset adjustment for archive 237 records 52/54
            if (archive == 237 && (record == 52 || record == 54))
                data.offset = new DFPosition(237, 43);

            ImageReader.UpdateMaskTexture(ref data);

            if (removeMask)
                data.dfBitmap = ImageProcessing.ChangeMask(data.dfBitmap);

            return data.dfBitmap != null && data.dfBitmap.Data != null;
        }
    }
}
