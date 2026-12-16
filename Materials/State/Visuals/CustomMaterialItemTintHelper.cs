using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Utility;

namespace CustomSkillFramework
{
    /// <summary>
    /// Allocates collision-free custom dye slots (<c>26..31</c>), caches tinted inventory and
    /// paperdoll <see cref="ImageData"/> frames built by <see cref="CustomMaterialItemTintTextureBuilder"/>,
    /// injects them into <see cref="ItemHelper"/>, and resynchronizes player item tints across
    /// equipped gear, inventory, and wagon collections.
    /// </summary>
    /// <seealso cref="CustomMaterialItemTintTextureBuilder"/>
    /// <seealso cref="CustomMaterialItemApplier"/>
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

        /// <summary>
        /// Resolves a deterministic, collision-free custom dye slot in <c>26..31</c> for <paramref name="materialId"/>.
        /// </summary>
        private static int ResolveSafeCustomDyeSlot(string materialId, int materialValue)
        {
            if (!string.IsNullOrWhiteSpace(materialId) && assignedDyeSlots.TryGetValue(materialId, out int existingSlot))
                return existingSlot;

            // Deterministic slot derived from MaterialValue so save-deserialized items keep their exact slot across sessions
            int preferredOffset = Math.Abs(materialValue) % CustomDyeSlotCount;
            int slot = FirstCustomDyeSlot + preferredOffset;

            if (assignedDyeSlots.Count < CustomDyeSlotCount)
            {
                for (int probe = 0; probe < CustomDyeSlotCount; probe++)
                {
                    int candidate = FirstCustomDyeSlot + ((preferredOffset + probe) % CustomDyeSlotCount);
                    if (!IsDyeSlotUsedByAnotherMaterial(candidate, materialId))
                    {
                        slot = candidate;
                        break;
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(materialId))
                assignedDyeSlots[materialId] = slot;

            return slot;
        }

        /// <summary>
        /// Returns whether <paramref name="candidateSlot"/> is already assigned to a material other than <paramref name="materialId"/>.
        /// </summary>
        private static bool IsDyeSlotUsedByAnotherMaterial(int candidateSlot, string materialId)
        {
            foreach (var kvp in assignedDyeSlots)
            {
                if (kvp.Value == candidateSlot && !string.Equals(kvp.Key, materialId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Destroys and evicts all cached tinted <see cref="ImageData"/> entries belonging to
        /// <paramref name="materialId"/> (called when a material definition is updated or unregistered).
        /// </summary>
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

            if ((keysToRemove.Count > 0 || ownerKeys.Count > 0) && CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialItemTintHelper.InvalidateMaterial: evicted {keysToRemove.Count} textures and {ownerKeys.Count} slot owners for '{trimmed}'.");
        }

        /// <summary>
        /// Destroys all cached tinted <see cref="Texture2D"/> frames and clears custom dye slot assignments.
        /// </summary>
        public static void ClearCache()
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialItemTintHelper.ClearCache: destroying {tintedImageDataCache.Count} cached textures.");
            foreach (var kvp in tintedImageDataCache)
            {
                if (kvp.Value.texture != null)
                    UnityEngine.Object.Destroy(kvp.Value.texture);
            }
            tintedImageDataCache.Clear();
            assignedDyeSlots.Clear();
            cacheKeyOwnerMaterial.Clear();
            CustomMaterialRriVisualBridge.ClearCache();
        }

        /// <summary>
        /// Resynchronizes custom material dye slots and tinted textures across equipped items,
        /// inventory items, and wagon items for <paramref name="overridePlayer"/>.
        /// </summary>
        public static int SyncAllPlayerItemTints(PlayerEntity overridePlayer = null, string filterMaterialId = null)

        {
            if (!CustomMaterialRegistry.HasAnyMaterials)
                return 0;

            PlayerEntity player = overridePlayer ?? GameManager.Instance?.PlayerEntity;
            if (player == null)
                return 0;

            int synced = 0;
            DaggerfallUnityItem[] equipTable = player.ItemEquipTable?.EquipTable;
            if (equipTable != null)
            {
                for (int i = 0; i < equipTable.Length; i++)
                {
                    if (TryResyncSingleItemTint(equipTable[i], filterMaterialId))
                        synced++;
                }
            }

            synced += SyncItemCollectionTints(player.Items, filterMaterialId);
            synced += SyncItemCollectionTints(player.WagonItems, filterMaterialId);
            return synced;
        }

        internal static int SyncItemCollectionTints(ItemCollection collection, string filterMaterialId = null)
        {
            if (collection == null || collection.Count == 0)
                return 0;

            int synced = 0;
            for (int i = 0; i < collection.Count; i++)
            {
                if (TryResyncSingleItemTint(collection.GetItem(i), filterMaterialId))
                    synced++;
            }
            return synced;
        }

        private static bool TryResyncSingleItemTint(DaggerfallUnityItem item, string filterMaterialId)
        {
            if (item == null)
                return false;

            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (mat == null)
                return false;

            if (!string.IsNullOrWhiteSpace(filterMaterialId) &&
                !string.Equals(mat.MaterialId, filterMaterialId, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (CustomMaterialRriClassifier.TryGetRriTemplate(item, out RriTemplateSpec rriSpec))
            {
                CustomMaterialRriVisualBridge.ApplyRriVisuals(item, rriSpec, mat);
                return true;
            }

            if (!string.IsNullOrWhiteSpace(mat.ItemTintColor))
            {
                ApplyCustomItemTintIfConfigured(item, mat);
                return true;
            }
            else if (mat.DyeColor != DyeColors.Silver || item.dyeColor != mat.DyeColor)
            {
                item.dyeColor = mat.DyeColor;
                return true;
            }

            return false;
        }

        internal static bool HasSeededTextureInItemHelperForTest(DaggerfallUnityItem item)
        {
            ItemHelper helper = DaggerfallUnity.Instance?.ItemHelper;
            if (item == null || helper == null || itemImagesField == null)
                return false;

            var cache = itemImagesField.GetValue(helper) as Dictionary<int, ImageData>;
            if (cache == null)
                return false;

            ResolveInventoryArchiveAndRecord(item, out int invArchive, out int invRecord);
            int key = MakeImageKey((int)item.dyeColor, invArchive, invRecord, removeMask: true);
            return cache.TryGetValue(key, out ImageData data) && data.texture != null;
        }

        internal static void EvictItemFromItemHelperCacheForTest(DaggerfallUnityItem item)
        {
            ItemHelper helper = DaggerfallUnity.Instance?.ItemHelper;
            if (item == null || helper == null || itemImagesField == null)
                return;

            var cache = itemImagesField.GetValue(helper) as Dictionary<int, ImageData>;
            if (cache == null)
                return;

            ResolveInventoryArchiveAndRecord(item, out int invArchive, out int invRecord);
            int dollArchive = item.PlayerTextureArchive;
            int slot = (int)item.dyeColor;

            cache.Remove(MakeImageKey(slot, invArchive, invRecord, true));
            cache.Remove(MakeImageKey(slot, invArchive, invRecord, false));
            cache.Remove(MakeImageKey(slot, invArchive, invRecord + 1, true));
            cache.Remove(MakeImageKey(slot, invArchive, invRecord + 1, false));
            if (dollArchive != 0)
            {
                cache.Remove(MakeImageKey(slot, dollArchive, invRecord, true));
                cache.Remove(MakeImageKey(slot, dollArchive, invRecord, false));
            }
        }

        /// <summary>
        /// Assigns a custom dye slot and seeds tinted inventory and paperdoll <see cref="ImageData"/>
        /// entries into <see cref="ItemHelper"/> when <paramref name="def"/> configures <see cref="CustomMaterialDefinition.ItemTintColor"/>.
        /// </summary>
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

            ResolveInventoryArchiveAndRecord(item, out int invArchive, out int invRecord);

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

        /// <summary>
        /// Ensures <paramref name="cache"/> contains a tinted <see cref="ImageData"/> entry for
        /// <paramref name="archive"/>/<paramref name="record"/> under <paramref name="customDyeSlot"/>,
        /// reusing <see cref="tintedImageDataCache"/> or building via <see cref="CustomMaterialItemTintTextureBuilder"/>.
        /// </summary>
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

            if (!tintedImageDataCache.TryGetValue(persistentKey, out ImageData data) || data.texture == null)
            {
                if (!CustomMaterialItemTintTextureBuilder.TryBuildTintedItemImageData(archive, record, removeMask, tintColor, out data))
                    return;

                tintedImageDataCache[persistentKey] = data;
            }

            cache[key] = data;
            if (!string.IsNullOrWhiteSpace(materialId))
                cacheKeyOwnerMaterial[key] = materialId;
        }

        /// <summary>
        /// Assigns a custom dye slot (<c>26..31</c>) to <paramref name="item"/> and injects a prebuilt
        /// <see cref="ImageData"/> frame (such as an R&amp;R-Items variant or metal-tinted texture) into <see cref="ItemHelper"/>.
        /// </summary>
        internal static void SeedCustomImageDataForItem(
            DaggerfallUnityItem item,
            CustomMaterialDefinition def,
            int archive,
            int record,
            ImageData data)
        {
            if (item == null || def == null || data.texture == null)
                return;

            int customDyeSlot = ResolveSafeCustomDyeSlot(def.MaterialId, def.MaterialValue);
            item.dyeColor = (DyeColors)customDyeSlot;

            ItemHelper helper = DaggerfallUnity.Instance?.ItemHelper;
            if (helper == null || itemImagesField == null)
                return;

            var cache = itemImagesField.GetValue(helper) as Dictionary<int, ImageData>;
            if (cache == null)
                return;

            StoreCustomImageKeys(cache, def.MaterialId, customDyeSlot, archive, record, data);

            int dollArchive = item.PlayerTextureArchive;
            if (dollArchive != 0 && dollArchive != archive)
                StoreCustomImageKeys(cache, def.MaterialId, customDyeSlot, dollArchive, record, data);
        }

        private static void StoreCustomImageKeys(
            Dictionary<int, ImageData> cache,
            string materialId,
            int customDyeSlot,
            int archive,
            int record,
            ImageData data)
        {
            int keyTrue = MakeImageKey(customDyeSlot, archive, record, removeMask: true);
            int keyFalse = MakeImageKey(customDyeSlot, archive, record, removeMask: false);
            cache[keyTrue] = data;
            cache[keyFalse] = data;
            if (!string.IsNullOrWhiteSpace(materialId))
            {
                cacheKeyOwnerMaterial[keyTrue] = materialId;
                cacheKeyOwnerMaterial[keyFalse] = materialId;
            }
        }

        /// <summary>
        /// Resolves the effective inventory texture archive and record for <paramref name="item"/>,
        /// falling back to <see cref="ItemTemplate.worldTextureArchive"/> and <see cref="ItemTemplate.worldTextureRecord"/>.
        /// </summary>
        private static void ResolveInventoryArchiveAndRecord(DaggerfallUnityItem item, out int invArchive, out int invRecord)
        {
            invArchive = item.InventoryTextureArchive;
            invRecord = item.InventoryTextureRecord;

            // Match ItemHelper.GetItemImage: only fall back to worldTextureArchive/Record when BOTH are 0.
            if (invArchive == 0 && invRecord == 0)
            {
                invArchive = item.ItemTemplate.worldTextureArchive;
                invRecord = item.ItemTemplate.worldTextureRecord;
            }
        }

        /// <summary>
        /// Computes DFU's packed <see cref="ItemHelper"/> cache key for (<paramref name="color"/>, <paramref name="archive"/>, <paramref name="record"/>, <paramref name="removeMask"/>).
        /// </summary>
        private static int MakeImageKey(int color, int archive, int record, bool removeMask)
        {
            int mask = removeMask ? 1 : 0;
            return (color << 27) + (archive << 18) + (record << 11) + (mask << 10);
        }
    }
}
