using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Utility;

namespace CustomSkillFramework
{
    internal static class CustomMaterialItemTintHelper
    {
        // Vanilla DyeColors occupy 0..25 (0..15 clothing, 16..25 Iron..Daedric weapons/armor).
        // Slots 26..31 are completely unused by vanilla DFU and never collide with vanilla itemImages keys.
        private const int FirstCustomDyeSlot = 26;
        private const int CustomDyeSlotCount = 6; // 26..31

        private static readonly FieldInfo itemImagesField =
            typeof(ItemHelper).GetField("itemImages", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly Dictionary<string, int> assignedDyeSlots =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<int, string> cacheKeyOwnerMaterial =
            new Dictionary<int, string>();

        // Secondary persistent cache keyed by MaterialId + archive + record + removeMask + Color32
        // so tinted textures are never rebuilt even if ItemHelper.itemImages is cleared or slots rotate.
        private static readonly Dictionary<string, ImageData> tintedImageDataCache =
            new Dictionary<string, ImageData>(StringComparer.OrdinalIgnoreCase);

        private static int ResolveSafeCustomDyeSlot(string materialId, int materialValue)
        {
            if (!string.IsNullOrWhiteSpace(materialId) && assignedDyeSlots.TryGetValue(materialId, out int existingSlot))
                return existingSlot;

            int slot = FirstCustomDyeSlot + (assignedDyeSlots.Count % CustomDyeSlotCount);
            if (assignedDyeSlots.Count >= CustomDyeSlotCount)
                slot = FirstCustomDyeSlot + (Math.Abs(materialValue) % CustomDyeSlotCount);

            if (!string.IsNullOrWhiteSpace(materialId))
                assignedDyeSlots[materialId] = slot;

            return slot;
        }

        public static void InvalidateMaterial(string materialId)
        {
            if (string.IsNullOrWhiteSpace(materialId))
                return;

            string trimmed = materialId.Trim();
            string prefix = trimmed + "|";
            var keysToRemove = new List<string>();
            foreach (var kvp in tintedImageDataCache)
            {
                if (kvp.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    if (kvp.Value.texture != null)
                        UnityEngine.Object.Destroy(kvp.Value.texture);
                    keysToRemove.Add(kvp.Key);
                }
            }
            for (int i = 0; i < keysToRemove.Count; i++)
                tintedImageDataCache.Remove(keysToRemove[i]);

            var ownerKeys = new List<int>();
            foreach (var kvp in cacheKeyOwnerMaterial)
            {
                if (string.Equals(kvp.Value, trimmed, StringComparison.OrdinalIgnoreCase))
                    ownerKeys.Add(kvp.Key);
            }
            for (int i = 0; i < ownerKeys.Count; i++)
                cacheKeyOwnerMaterial.Remove(ownerKeys[i]);
        }

        public static void ClearCache()
        {
            foreach (var kvp in tintedImageDataCache)
            {
                if (kvp.Value.texture != null)
                    UnityEngine.Object.Destroy(kvp.Value.texture);
            }
            tintedImageDataCache.Clear();
            assignedDyeSlots.Clear();
            cacheKeyOwnerMaterial.Clear();
        }

        public static void ApplyCustomItemTintIfConfigured(DaggerfallUnityItem item, CustomMaterialDefinition def)
        {
            if (item == null || def == null || string.IsNullOrWhiteSpace(def.ItemTintColor))
                return;

            if (!CustomMaterialWeaponVisualHook.TryResolveWeaponTintColor(def.ItemTintColor, out Color tintColor))
                return;

            int customDyeSlot = ResolveSafeCustomDyeSlot(def.MaterialId, def.MaterialValue);
            item.dyeColor = (DyeColors)customDyeSlot;

            ItemHelper helper = DaggerfallUnity.Instance?.ItemHelper;
            if (helper == null || itemImagesField == null)
                return;

            var cache = itemImagesField.GetValue(helper) as Dictionary<int, ImageData>;
            if (cache == null)
                return;

            int invArchive = item.InventoryTextureArchive;
            int invRecord = item.InventoryTextureRecord;
            if (invArchive == 0 && invRecord == 0)
            {
                invArchive = item.ItemTemplate.worldTextureArchive;
                invRecord = item.ItemTemplate.worldTextureRecord;
            }

            if (invArchive != 0 || invRecord != 0)
            {
                SeedTintedVariant(cache, def.MaterialId, customDyeSlot, invArchive, invRecord, removeMask: true, tintColor);
                SeedTintedVariant(cache, def.MaterialId, customDyeSlot, invArchive, invRecord, removeMask: false, tintColor);

                // 1H weapons in RightHand and Katanas use baseRecord + 1
                if (item.ItemGroup == ItemGroups.Weapons)
                {
                    SeedTintedVariant(cache, def.MaterialId, customDyeSlot, invArchive, invRecord + 1, removeMask: true, tintColor);
                    SeedTintedVariant(cache, def.MaterialId, customDyeSlot, invArchive, invRecord + 1, removeMask: false, tintColor);
                }
            }

            // Also seed paperdoll archive when distinct from inventory icon (e.g., shields, helms, and gender/race archives 245..252)
            int dollArchive = item.PlayerTextureArchive;
            if (dollArchive != 0 && dollArchive != invArchive && invRecord != 0)
            {
                SeedTintedVariant(cache, def.MaterialId, customDyeSlot, dollArchive, invRecord, removeMask: true, tintColor);
                SeedTintedVariant(cache, def.MaterialId, customDyeSlot, dollArchive, invRecord, removeMask: false, tintColor);
            }
        }

        private static void SeedTintedVariant(
            Dictionary<int, ImageData> cache,
            string materialId,
            int customDyeSlot,
            int archive,
            int record,
            bool removeMask,
            Color tintColor)
        {
            int key = MakeImageKey(customDyeSlot, archive, record, removeMask);
            if (cache.ContainsKey(key) &&
                cacheKeyOwnerMaterial.TryGetValue(key, out string ownerId) &&
                string.Equals(ownerId, materialId, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            Color32 tint32 = tintColor;
            string persistentKey = $"{materialId ?? string.Empty}|{archive}|{record}|{(removeMask ? 1 : 0)}|{tint32.r:X2}{tint32.g:X2}{tint32.b:X2}{tint32.a:X2}";

            if (tintedImageDataCache.TryGetValue(persistentKey, out ImageData cachedData) && cachedData.texture != null)
            {
                cache[key] = cachedData;
                if (!string.IsNullOrWhiteSpace(materialId))
                    cacheKeyOwnerMaterial[key] = materialId;
                return;
            }

            string filename = TextureFile.IndexToFileName(archive);
            ImageData data = ImageReader.GetImageData(filename, record, 0, true, false, false);
            if (data.type == ImageTypes.None || data.dfBitmap == null)
                return;

            if (archive == 237 && (record == 52 || record == 54))
                data.offset = new DaggerfallConnect.Utility.DFPosition(237, 43);

            ImageReader.UpdateMaskTexture(ref data);

            if (removeMask)
                data.dfBitmap = ImageProcessing.ChangeMask(data.dfBitmap);

            // Capture raw 8-bit palette indices BEFORE ChangeDye so we only tint metal pixels (0x70..0x7F),
            // leaving wooden shield bodies, leather boot straps, and weapon hilts/scabbards untouched.
            byte[] rawIndices = (byte[])data.dfBitmap.Data.Clone();
            int rawWidth = data.dfBitmap.Width;
            int rawHeight = data.dfBitmap.Height;

            // Start from luminous Silver dye ramp so highlights stay bright when multiplied by tintColor
            data.dfBitmap = ImageProcessing.ChangeDye(data.dfBitmap, DyeColors.Silver, DyeTargets.WeaponsAndArmor);

            Color32[] colors = data.dfBitmap.GetColor32(data.hasAlpha ? data.alphaIndex : -1);
            if (colors == null)
                return;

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

            tintedImageDataCache[persistentKey] = data;
            cache[key] = data;
            if (!string.IsNullOrWhiteSpace(materialId))
                cacheKeyOwnerMaterial[key] = materialId;
        }

        private static int MakeImageKey(int color, int archive, int record, bool removeMask)
        {
            int mask = removeMask ? 1 : 0;
            return (color << 27) + (archive << 18) + (record << 11) + (mask << 10);
        }
    }
}
