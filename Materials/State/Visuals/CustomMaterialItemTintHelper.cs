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
        /// Resolves the assigned custom dye slot (<c>26..31</c>) for <paramref name="def"/>.
        /// </summary>
        internal static int ResolveCustomDyeSlot(CustomMaterialDefinition def)
        {
            if (def == null)
                return -1;
            return ResolveSafeCustomDyeSlot(def.MaterialId, def.MaterialValue);
        }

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
            CustomMaterialRriCompat.ClearVisualCache();
            CustomMaterialCapVisualBridge.ClearCache();
            CustomMaterialCapVariantIndex.ClearIndex();
            CustomTomeOfBattleAddendumVisualBridge.ClearCache();
            CustomWeaponWidgetCompat.ClearCache();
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

            if (CustomMaterialRriCompat.TryApplyItemVisuals(item, mat))
                return true;

            if (CustomMaterialCapCompat.IsCapItem(item))
            {
                CustomMaterialCapCompat.ApplyCapItemSetup(item, mat);
                return true;
            }

            if (CustomTomeOfBattleAddendumVisualBridge.TryApplyItemVisuals(item, mat))
                return true;

            if (HasCustomSurfaceTint(mat))
            {
                ApplyCustomItemTintIfConfigured(item, mat);
                return true;
            }
            else if (mat.MetalDyeColor != DyeColors.Silver || item.dyeColor != mat.MetalDyeColor)
            {
                item.dyeColor = mat.MetalDyeColor;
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
        /// Returns <see langword="true"/> when <paramref name="def"/> configures any custom-slot
        /// metal tint (<see cref="CustomMaterialDefinition.MetalTintColor"/>,
        /// <see cref="CustomMaterialDefinition.VanillaArmorTintColor"/>, or
        /// <see cref="CustomMaterialDefinition.CapArmorTintColor"/>) or leather tint/dye
        /// (<see cref="CustomMaterialDefinition.LeatherTintColor"/> / <see cref="CustomMaterialDefinition.LeatherDyeColor"/>).
        /// </summary>
        internal static bool HasCustomSurfaceTint(CustomMaterialDefinition def)
        {
            if (ResolveEffectiveSurfaceTints(def, out _, out _))
                return true;

            if (def == null)
                return false;

            return (!string.IsNullOrWhiteSpace(def.VanillaArmorTintColor) &&
                    CustomMaterialWeaponVisualHook.TryResolveWeaponTintColor(def.VanillaArmorTintColor, out _)) ||
                   (!string.IsNullOrWhiteSpace(def.CapArmorTintColor) &&
                    CustomMaterialWeaponVisualHook.TryResolveWeaponTintColor(def.CapArmorTintColor, out _));
        }

        /// <summary>
        /// Resolves effective metallic (<c>0x70..0x7F</c>) and leather (<c>0x40..0x5F</c>) tint colors
        /// from <paramref name="def"/>, honoring <c>MetalTintColor</c>, <c>MetalDyeColor</c>,
        /// <c>LeatherTintColor</c>, and <c>LeatherDyeColor</c>.
        /// </summary>
        internal static bool ResolveEffectiveSurfaceTints(
            CustomMaterialDefinition def,
            out Color? metalTint,
            out Color? leatherTint)
        {
            metalTint = null;
            leatherTint = null;
            if (def == null)
                return false;

            if (!string.IsNullOrWhiteSpace(def.LeatherTintColor) &&
                CustomMaterialWeaponVisualHook.TryResolveWeaponTintColor(def.LeatherTintColor, out Color parsedLeather))
            {
                leatherTint = parsedLeather;
            }
            else if (def.LeatherDyeColor != DyeColors.Unchanged &&
                     CustomMaterialItemTintTextureBuilder.TryResolveDyePresetColor(def.LeatherDyeColor, out Color presetLeather))
            {
                leatherTint = presetLeather;
            }

            if (!string.IsNullOrWhiteSpace(def.MetalTintColor) &&
                CustomMaterialWeaponVisualHook.TryResolveWeaponTintColor(def.MetalTintColor, out Color parsedMetal))
            {
                metalTint = parsedMetal;
            }
            else if (leatherTint.HasValue && def.MetalDyeColor != DyeColors.Unchanged &&
                     CustomMaterialItemTintTextureBuilder.TryResolveDyePresetColor(def.MetalDyeColor, out Color presetMetal))
            {
                // When both MetalDyeColor and a leather tint are set, compose both in the custom dye slot.
                metalTint = presetMetal;
            }

            return metalTint.HasValue || leatherTint.HasValue;
        }

        /// <summary>
        /// Resolves the metallic tint for vanilla <c>245..252</c> body armor sprites, preferring
        /// <see cref="CustomMaterialDefinition.VanillaArmorTintColor"/> when configured and falling
        /// back to <paramref name="defaultMetalTint"/> (<see cref="CustomMaterialDefinition.MetalTintColor"/>).
        /// </summary>
        internal static Color? ResolveVanillaArmorMetalTint(CustomMaterialDefinition def, Color? defaultMetalTint)
        {
            if (def != null && !string.IsNullOrWhiteSpace(def.VanillaArmorTintColor) &&
                CustomMaterialWeaponVisualHook.TryResolveWeaponTintColor(def.VanillaArmorTintColor, out Color overrideTint))
            {
                return overrideTint;
            }
            return defaultMetalTint;
        }

        /// <summary>
        /// Resolves the metallic tint for native CAP <c>112350..112357</c> armor sprites, preferring
        /// <see cref="CustomMaterialDefinition.CapArmorTintColor"/> when configured and falling
        /// back to <paramref name="defaultMetalTint"/> (<see cref="CustomMaterialDefinition.MetalTintColor"/>).
        /// </summary>
        internal static Color? ResolveCapArmorMetalTint(CustomMaterialDefinition def, Color? defaultMetalTint)
        {
            if (def != null && !string.IsNullOrWhiteSpace(def.CapArmorTintColor) &&
                CustomMaterialWeaponVisualHook.TryResolveWeaponTintColor(def.CapArmorTintColor, out Color overrideTint))
            {
                return overrideTint;
            }
            return defaultMetalTint;
        }

        /// <summary>
        /// Assigns a custom dye slot and seeds tinted inventory and paperdoll <see cref="ImageData"/>
        /// entries into <see cref="ItemHelper"/> when <paramref name="def"/> configures metal and/or leather tints.
        /// </summary>
        public static void ApplyCustomItemTintIfConfigured(DaggerfallUnityItem item, CustomMaterialDefinition def)
        {
            if (item == null || def == null)
                return;

            if (CustomTomeOfBattleAddendumVisualBridge.TryApplyItemVisuals(item, def))
                return;

            ResolveEffectiveSurfaceTints(def, out Color? metalTint, out Color? leatherTint);
            if (item.ItemGroup == ItemGroups.Armor && !item.IsShield)
                metalTint = ResolveVanillaArmorMetalTint(def, metalTint);

            if (!metalTint.HasValue && !leatherTint.HasValue)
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
            bool isFootwear = item.EquipSlot == EquipSlots.Feet;

            var request = new TintSeedRequest
            {
                MaterialId = def.MaterialId,
                CustomDyeSlot = customDyeSlot,
                MetalTint = metalTint,
                LeatherTint = leatherTint,
                IsFootwear = isFootwear
            };

            if (invArchive != 0 || invRecord != 0)
            {
                SeedArchiveRecordPair(cache, request, invArchive, invRecord);

                // 1H weapons in RightHand and Katanas use baseRecord + 1
                if (item.ItemGroup == ItemGroups.Weapons)
                    SeedArchiveRecordPair(cache, request, invArchive, invRecord + 1);
            }

            // Also seed paperdoll archive when distinct from inventory icon (e.g., shields, helms, and gender/race archives 245..252)
            int dollArchive = item.PlayerTextureArchive;
            if (dollArchive != 0 && dollArchive != invArchive && invRecord != 0)
                SeedArchiveRecordPair(cache, request, dollArchive, invRecord);
        }

        private struct TintSeedRequest
        {
            public string MaterialId;
            public int CustomDyeSlot;
            public Color? MetalTint;
            public Color? LeatherTint;
            public bool IsFootwear;
        }

        private static void SeedArchiveRecordPair(
            Dictionary<int, ImageData> cache,
            TintSeedRequest request,
            int archive,
            int record)
        {
            SeedTintedVariant(cache, request, archive, record, removeMask: true);
            SeedTintedVariant(cache, request, archive, record, removeMask: false);
        }

        /// <summary>
        /// Ensures <paramref name="cache"/> contains a tinted <see cref="ImageData"/> entry for
        /// <paramref name="archive"/>/<paramref name="record"/> under <paramref name="request"/>,
        /// reusing <see cref="tintedImageDataCache"/> or building via <see cref="CustomMaterialItemTintTextureBuilder"/>.
        /// </summary>
        private static void SeedTintedVariant(
            Dictionary<int, ImageData> cache,
            TintSeedRequest request,
            int archive,
            int record,
            bool removeMask)
        {
            int key = MakeImageKey(request.CustomDyeSlot, archive, record, removeMask);
            if (cache.ContainsKey(key) &&
                cacheKeyOwnerMaterial.TryGetValue(key, out string ownerId) &&
                string.Equals(ownerId, request.MaterialId, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            string metalHex = FormatNullableTintHex(request.MetalTint);
            string leatherHex = FormatNullableTintHex(request.LeatherTint);
            string persistentKey = $"{request.MaterialId ?? string.Empty}|{archive}|{record}|{(removeMask ? 1 : 0)}|{(request.IsFootwear ? 1 : 0)}|M:{metalHex}|L:{leatherHex}";

            if (!tintedImageDataCache.TryGetValue(persistentKey, out ImageData data) || data.texture == null)
            {
                if (!CustomMaterialItemTintTextureBuilder.TryBuildTintedItemImageData(archive, record, removeMask, request.MetalTint, request.LeatherTint, out data, request.IsFootwear))
                    return;

                tintedImageDataCache[persistentKey] = data;
            }

            cache[key] = data;
            if (!string.IsNullOrWhiteSpace(request.MaterialId))
                cacheKeyOwnerMaterial[key] = request.MaterialId;
        }

        private static string FormatNullableTintHex(Color? tint)
        {
            if (!tint.HasValue)
                return "NONE";
            Color32 c = tint.Value;
            return $"{c.r:X2}{c.g:X2}{c.b:X2}{c.a:X2}";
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

        internal static void SeedCustomImageDataPairForItem(
            DaggerfallUnityItem item,
            CustomMaterialDefinition def,
            int archive,
            int record,
            ImageData inventoryData,
            ImageData paperDollData)
        {
            if (item == null || def == null || inventoryData.texture == null)
                return;

            ItemHelper helper = DaggerfallUnity.Instance?.ItemHelper;
            if (helper == null || itemImagesField == null)
                return;

            var cache = itemImagesField.GetValue(helper) as Dictionary<int, ImageData>;
            if (cache == null)
                return;

            int customDyeSlot = ResolveSafeCustomDyeSlot(def.MaterialId, def.MaterialValue);
            item.dyeColor = (DyeColors)customDyeSlot;

            ImageData doll = paperDollData.texture != null ? paperDollData : inventoryData;
            cache[MakeImageKey(customDyeSlot, archive, record, removeMask: true)] = inventoryData;
            cache[MakeImageKey(customDyeSlot, archive, record, removeMask: false)] = doll;

            int dollArchive = item.PlayerTextureArchive;
            if (dollArchive != 0 && dollArchive != archive)
            {
                cache[MakeImageKey(customDyeSlot, dollArchive, record, removeMask: true)] = inventoryData;
                cache[MakeImageKey(customDyeSlot, dollArchive, record, removeMask: false)] = doll;
            }
        }

        internal static void SeedExplicitDyeSlotForItem(
            DaggerfallUnityItem item,
            int dyeSlot,
            int archive,
            int record,
            ImageData data)
        {
            if (item == null || data.texture == null)
                return;

            ItemHelper helper = DaggerfallUnity.Instance?.ItemHelper;
            if (helper == null || itemImagesField == null)
                return;

            var cache = itemImagesField.GetValue(helper) as Dictionary<int, ImageData>;
            if (cache == null)
                return;

            StoreCustomImageKeys(cache, null, dyeSlot, archive, record, data);
        }

        internal static void SeedExplicitDyeSlotPairForItem(
            DaggerfallUnityItem item,
            int dyeSlot,
            int archive,
            int record,
            ImageData inventoryData,
            ImageData paperDollData)
        {
            if (item == null || inventoryData.texture == null)
                return;

            ItemHelper helper = DaggerfallUnity.Instance?.ItemHelper;
            if (helper == null || itemImagesField == null)
                return;

            var cache = itemImagesField.GetValue(helper) as Dictionary<int, ImageData>;
            if (cache == null)
                return;

            int keyTrue = MakeImageKey(dyeSlot, archive, record, removeMask: true);
            int keyFalse = MakeImageKey(dyeSlot, archive, record, removeMask: false);
            cache[keyTrue] = inventoryData;
            cache[keyFalse] = paperDollData.texture != null ? paperDollData : inventoryData;
        }

        internal static bool HasSeededImageKeyForTest(int dyeSlot, int archive, int record, bool removeMask)
        {
            ItemHelper helper = DaggerfallUnity.Instance?.ItemHelper;
            if (helper == null || itemImagesField == null)
                return false;

            var cache = itemImagesField.GetValue(helper) as Dictionary<int, ImageData>;
            if (cache == null)
                return false;

            return cache.ContainsKey(MakeImageKey(dyeSlot, archive, record, removeMask));
        }

        internal static void EvictExplicitDyeSlotForTest(int archive, int record, int dyeSlot)
        {
            ItemHelper helper = DaggerfallUnity.Instance?.ItemHelper;
            if (helper == null || itemImagesField == null)
                return;

            var cache = itemImagesField.GetValue(helper) as Dictionary<int, ImageData>;
            if (cache == null)
                return;

            cache.Remove(MakeImageKey(dyeSlot, archive, record, removeMask: true));
            cache.Remove(MakeImageKey(dyeSlot, archive, record, removeMask: false));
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
