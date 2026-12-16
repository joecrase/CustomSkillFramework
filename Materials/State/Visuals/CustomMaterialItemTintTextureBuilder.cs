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
        /// Builds a tinted <see cref="ImageData"/> (with a readable <see cref="Texture2D"/>) for
        /// the specified <paramref name="archive"/>, <paramref name="record"/>, and mask mode.
        /// </summary>
        /// <param name="archive">DFU texture archive index.</param>
        /// <param name="record">DFU texture record index.</param>
        /// <param name="removeMask">Whether mask pixels should be stripped via <see cref="ImageProcessing.ChangeMask"/>.</param>
        /// <param name="tintColor">Target metallic tint color.</param>
        /// <param name="result">Populated <see cref="ImageData"/> when successful.</param>
        /// <returns><see langword="true"/> if the tinted texture was built; otherwise, <see langword="false"/>.</returns>
        internal static bool TryBuildTintedItemImageData(
            int archive,
            int record,
            bool removeMask,
            Color tintColor,
            out ImageData result)
        {
            result = default;
            if (!TryLoadPreparedBitmap(archive, record, removeMask, out ImageData data))
                return false;

            // Capture raw 8-bit palette indices BEFORE ChangeDye so we only tint metal pixels (0x70..0x7F),
            // leaving wooden shield bodies, leather boot straps, and weapon hilts/scabbards untouched.
            byte[] rawIndices = (byte[])data.dfBitmap.Data.Clone();
            int rawWidth = data.dfBitmap.Width;
            int rawHeight = data.dfBitmap.Height;
            if (rawWidth <= 0 || rawHeight <= 0)
                return false;

            // Start from luminous Silver dye ramp so highlights stay bright when multiplied by tintColor
            data.dfBitmap = ImageProcessing.ChangeDye(data.dfBitmap, DyeColors.Silver, DyeTargets.WeaponsAndArmor);
            if (data.dfBitmap == null || data.dfBitmap.Data == null)
                return false;

            Color32[] colors = data.dfBitmap.GetColor32(data.hasAlpha ? data.alphaIndex : -1);
            if (colors == null)
                return false;

            CustomMaterialFpsWeaponAtlasBuilder.ApplyBladeMaskTintToColor32(
                rawIndices,
                rawWidth,
                rawHeight,
                colors,
                rawWidth,
                border: 0,
                tintColor);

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
