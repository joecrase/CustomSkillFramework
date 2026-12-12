using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Utility;

namespace CustomSkillFramework
{
    internal static class CustomMaterialItemTintHelper
    {
        private static readonly FieldInfo itemImagesField =
            typeof(ItemHelper).GetField("itemImages", BindingFlags.Instance | BindingFlags.NonPublic);

        public static void ApplyCustomItemTintIfConfigured(DaggerfallUnityItem item, CustomMaterialDefinition def)
        {
            if (item == null || def == null || string.IsNullOrWhiteSpace(def.ItemTintColor))
                return;

            if (!CustomMaterialWeaponVisualHook.TryResolveWeaponTintColor(def.ItemTintColor, out Color tintColor))
                return;

            // Use dye slots 16..31 (5-bit color field in ItemHelper.MakeImageKey supports 0..31)
            int customDyeSlot = 16 + (Math.Abs(def.MaterialValue) & 0x0F);
            item.dyeColor = (DyeColors)customDyeSlot;

            ItemHelper helper = DaggerfallUnity.Instance?.ItemHelper;
            if (helper == null || itemImagesField == null)
                return;

            var cache = itemImagesField.GetValue(helper) as Dictionary<int, ImageData>;
            if (cache == null)
                return;

            int archive = item.InventoryTextureArchive;
            int baseRecord = item.InventoryTextureRecord;
            if (archive == 0 && baseRecord == 0)
            {
                archive = item.ItemTemplate.worldTextureArchive;
                baseRecord = item.ItemTemplate.worldTextureRecord;
            }
            if (archive == 0 && baseRecord == 0)
                return;

            SeedTintedVariant(cache, customDyeSlot, archive, baseRecord, removeMask: true, tintColor);
            SeedTintedVariant(cache, customDyeSlot, archive, baseRecord, removeMask: false, tintColor);

            // 1H weapons in RightHand and Katanas use baseRecord + 1
            if (item.ItemGroup == ItemGroups.Weapons)
            {
                SeedTintedVariant(cache, customDyeSlot, archive, baseRecord + 1, removeMask: true, tintColor);
                SeedTintedVariant(cache, customDyeSlot, archive, baseRecord + 1, removeMask: false, tintColor);
            }
        }

        private static void SeedTintedVariant(
            Dictionary<int, ImageData> cache,
            int customDyeSlot,
            int archive,
            int record,
            bool removeMask,
            Color tintColor)
        {
            int key = MakeImageKey(customDyeSlot, archive, record, removeMask);
            if (cache.ContainsKey(key))
                return;

            string filename = TextureFile.IndexToFileName(archive);
            ImageData data = ImageReader.GetImageData(filename, record, 0, true, false, false);
            if (data.type == ImageTypes.None || data.dfBitmap == null)
                return;

            if (archive == 237 && (record == 52 || record == 54))
                data.offset = new DaggerfallConnect.Utility.DFPosition(237, 43);

            ImageReader.UpdateMaskTexture(ref data);

            if (removeMask)
                data.dfBitmap = ImageProcessing.ChangeMask(data.dfBitmap);

            // Start from luminous Silver dye ramp so highlights stay bright when multiplied by tintColor
            data.dfBitmap = ImageProcessing.ChangeDye(data.dfBitmap, DyeColors.Silver, DyeTargets.WeaponsAndArmor);
            ImageReader.UpdateTexture(ref data);

            if (data.texture != null)
            {
                Texture2D src = data.texture;
                var tinted = new Texture2D(src.width, src.height, TextureFormat.ARGB32, false, true);
                tinted.filterMode = src.filterMode;
                tinted.wrapMode = src.wrapMode;

                Color[] pixels = src.GetPixels();
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color p = pixels[i];
                    if (p.a > 0f)
                        pixels[i] = new Color(p.r * tintColor.r, p.g * tintColor.g, p.b * tintColor.b, p.a);
                }
                tinted.SetPixels(pixels);
                tinted.Apply(false, false); // Keep readable for PaperDollRenderer.GetEquipIndex pixel picking
                data.texture = tinted;
            }

            cache[key] = data;
        }

        private static int MakeImageKey(int color, int archive, int record, bool removeMask)
        {
            int mask = removeMask ? 1 : 0;
            return (color << 27) + (archive << 18) + (record << 11) + (mask << 10);
        }
    }
}
