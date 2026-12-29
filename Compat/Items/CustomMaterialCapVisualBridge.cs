using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.Utility.AssetInjection;
using DaggerfallWorkshop.Game;

namespace CustomSkillFramework
{
    /// <summary>
    /// Resolves <c>Configurable Armor Progression</c> (<c>112350..112357</c> and <c>245..252</c>)
    /// textures, applies independent two-tone metallic (<c>MetalTintColor</c>/<c>MetalDyeColor</c>)
    /// and leather/fur (<c>LeatherTintColor</c>/<c>LeatherDyeColor</c>) RGB surface tints, and
    /// seeds <see cref="ItemHelper"/> so CAP items render custom colors across inventory icons and paperdolls.
    /// </summary>
    /// <seealso cref="CustomMaterialCapCompat"/>
    /// <seealso cref="CustomMaterialItemTintHelper"/>
    internal static class CustomMaterialCapVisualBridge
    {
        private static readonly Dictionary<string, ImageData> builtImageDataCache =
            new Dictionary<string, ImageData>(StringComparer.OrdinalIgnoreCase);

        private struct SeededCapSlotKey : IEquatable<SeededCapSlotKey>
        {
            public readonly int Archive;
            public readonly int Record;
            public readonly int DyeSlot;

            public SeededCapSlotKey(int archive, int record, int dyeSlot)
            {
                Archive = archive;
                Record = record;
                DyeSlot = dyeSlot;
            }

            public bool Equals(SeededCapSlotKey other) => Archive == other.Archive && Record == other.Record && DyeSlot == other.DyeSlot;
            public override bool Equals(object obj) => obj is SeededCapSlotKey other && Equals(other);
            public override int GetHashCode() => unchecked((((Archive * 397) ^ Record) * 397) ^ DyeSlot);
        }

        private static readonly HashSet<string> seededCapVisualKeys =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<SeededCapSlotKey> trackedSeededSlots =
            new HashSet<SeededCapSlotKey>();

        /// <summary>
        /// Applies two-tone surface tinting and CAP archive/record seeding to <paramref name="item"/>,
        /// reusing memoized <see cref="ImageData"/> textures so inventory opens and hovers take &lt;1 ms.
        /// </summary>
        public static void ApplyCapVisuals(
            DaggerfallUnityItem item,
            CustomMaterialDefinition def,
            int activeType,
            int activeVariant)
        {
            if (item == null || def == null || !CustomMaterialCapCompat.IsCapItem(item))
                return;

            int mode = CustomMaterialCapCompat.TextureArchiveMode;
            if (mode == 0 || mode == 1)
            {
                if (def.MetalDyeColor != DyeColors.Unchanged)
                    item.dyeColor = def.MetalDyeColor;
                CustomMaterialItemTintHelper.ApplyCustomItemTintIfConfigured(item, def);
                return;
            }

            int archive = ResolveEffectiveCapArchive(item);
            int recIdx = CustomMaterialCapCompat.ResolveCapBaseTextureRecord(item);
            string visualKey = $"{def.MaterialId}:{archive}:{recIdx}:{activeType}:{activeVariant}";
            if (seededCapVisualKeys.Contains(visualKey))
                return;

            CustomMaterialItemTintHelper.ResolveEffectiveSurfaceTints(
                def, out Color? baseMetalTint, out Color? leatherTint);
            Color? vanillaMetalTint = CustomMaterialItemTintHelper.ResolveVanillaArmorMetalTint(def, baseMetalTint);
            Color? capMetalTint = CustomMaterialItemTintHelper.ResolveCapArmorMetalTint(def, baseMetalTint);
            if (!vanillaMetalTint.HasValue && !capMetalTint.HasValue && !leatherTint.HasValue)
                return;

            string vanillaTintTag = vanillaMetalTint.HasValue ? ColorUtility.ToHtmlStringRGBA(vanillaMetalTint.Value) : "NONE";
            string capTintTag = capMetalTint.HasValue ? ColorUtility.ToHtmlStringRGBA(capMetalTint.Value) : "NONE";

            List<int> allowedTypes = CustomMaterialCapCompat.ResolveAllowedCapArmorTypes(def);
            if (!allowedTypes.Contains(activeType))
                allowedTypes.Add(activeType);

            for (int t = 0; t < allowedTypes.Count; t++)
            {
                int tierType = allowedTypes[t];
                List<int> allowedVariants = CustomMaterialCapCompat.ResolveAllowedCapVariants(item, def, tierType);
                if (tierType == activeType && !allowedVariants.Contains(activeVariant))
                    allowedVariants.Add(activeVariant);

                for (int i = 0; i < allowedVariants.Count; i++)
                {
                    int variant = allowedVariants[i];
                    int record = ResolveCapRecordForTypeAndVariant(item, tierType, variant);
                    bool isVanillaInjected = CustomMaterialCapCompat.TryResolveInjectedVanillaSource(
                        item, tierType, variant, out int vanillaArch, out int vanillaRec);

                    if (isVanillaInjected)
                    {
                        string memoKeyInv = $"{def.MaterialId}:{archive}:{record}:INV:{vanillaTintTag}";
                        if (!builtImageDataCache.TryGetValue(memoKeyInv, out ImageData invData) || invData.texture == null)
                        {
                            if (!TryBuildTintedVanillaSourceImageData(vanillaArch, vanillaRec, vanillaMetalTint, leatherTint, out invData, removeMask: true))
                                continue;
                            builtImageDataCache[memoKeyInv] = invData;
                        }

                        string memoKeyDoll = $"{def.MaterialId}:{archive}:{record}:DOLL:{vanillaTintTag}";
                        if (!builtImageDataCache.TryGetValue(memoKeyDoll, out ImageData dollData) || dollData.texture == null)
                        {
                            if (!TryBuildTintedVanillaSourceImageData(vanillaArch, vanillaRec, vanillaMetalTint, leatherTint, out dollData, removeMask: false))
                                dollData = invData;
                            builtImageDataCache[memoKeyDoll] = dollData;
                        }

                        CustomMaterialItemTintHelper.SeedCustomImageDataPairForItem(item, def, archive, record, invData, dollData);
                        TrackSeededCapSlot(item, archive, record, (int)item.dyeColor);
                        continue;
                    }

                    string memoKey = $"{def.MaterialId}:{archive}:{record}:{capTintTag}";
                    if (!builtImageDataCache.TryGetValue(memoKey, out ImageData builtData) || builtData.texture == null)
                    {
                        if (!TryBuildTintedCapImageData(archive, record, capMetalTint, leatherTint, out builtData))
                            continue;

                        builtImageDataCache[memoKey] = builtData;
                    }

                    CustomMaterialItemTintHelper.SeedCustomImageDataForItem(item, def, archive, record, builtData);
                    TrackSeededCapSlot(item, archive, record, (int)item.dyeColor);
                }
            }
            seededCapVisualKeys.Add(visualKey);
        }

        /// <summary>
        /// Seeds DFU's vanilla armor dye palette (<see cref="ItemHelper.GetArmorDyeColor"/> + <see cref="ItemHelper.ChangeDye"/>)
        /// onto injected vanilla silhouette slots (<c>245..252</c>) for vanilla-material CAP items.
        /// </summary>
        public static void SyncVanillaCapItemVisuals(DaggerfallUnityItem item)
        {
            if (item == null || !CustomMaterialCapCompat.IsCapItem(item))
                return;

            if (CustomMaterialRegistry.GetMaterialForItem(item) != null)
                return;

            int mode = CustomMaterialCapCompat.TextureArchiveMode;
            if (mode == 0 || mode == 1)
                return;

            int archive = ResolveEffectiveCapArchive(item);
            int recIdx = CustomMaterialCapCompat.ResolveCapBaseTextureRecord(item);
            int rawMat = CustomMaterialRriCompat.ResolveRawMaterialValue(item);
            DyeColors targetDye = DaggerfallUnity.Instance != null && DaggerfallUnity.Instance.ItemHelper != null
                ? DaggerfallUnity.Instance.ItemHelper.GetArmorDyeColor((ArmorMaterialTypes)rawMat)
                : DyeColors.Steel;

            for (int tierType = ModCompatKeys.CAP_TYPE_LEATHER; tierType <= ModCompatKeys.CAP_TYPE_PLATE; tierType++)
            {
                CustomMaterialCapCompat.ResolveAvailableCapVariantCount(item, tierType);
                int itemLimit = CustomMaterialCapCompat.ResolveItemTierVariantLimit(item, tierType, recIdx);
                int totalSlots = Mathf.Max(itemLimit, CustomMaterialCapCompat.ReadCapVariantArrayCount(tierType, recIdx));

                for (int variant = 0; variant < totalSlots; variant++)
                {
                    int capRecord = ResolveCapRecordForTypeAndVariant(item, tierType, variant);
                    if (variant >= itemLimit ||
                        !CustomMaterialCapCompat.TryResolveInjectedVanillaSource(item, tierType, variant, out int vanillaArch, out int vanillaRec))
                    {
                        CustomMaterialItemTintHelper.EvictExplicitDyeSlotForTest(archive, capRecord, (int)DyeColors.Chain);
                        continue;
                    }

                    int dyeKey = targetDye != DyeColors.Unchanged ? (int)targetDye : (int)DyeColors.Chain;
                    SeedVanillaMaskPairForSlot(item, dyeKey, archive, capRecord, vanillaArch, vanillaRec, targetDye);
                }
            }
        }

        internal static void EnsureVanillaRecordSeeded(
            DaggerfallUnityItem item,
            int capArchive,
            int actualCapRecord,
            int vanillaArchive,
            int vanillaRecord,
            DyeColors targetDye)
        {
            if (item == null || vanillaRecord < 0)
                return;

            int dyeKey = targetDye != DyeColors.Unchanged ? (int)targetDye : (int)DyeColors.Chain;
            if (CustomMaterialItemTintHelper.HasSeededImageKeyForTest(dyeKey, capArchive, actualCapRecord, true))
                return;

            SeedVanillaMaskPairForSlot(item, dyeKey, capArchive, actualCapRecord, vanillaArchive, vanillaRecord, targetDye);
        }

        private static void SeedVanillaMaskPairForSlot(
            DaggerfallUnityItem item,
            int dyeKey,
            int capArchive,
            int capRecord,
            int vanillaArchive,
            int vanillaRecord,
            DyeColors targetDye)
        {
            string memoKeyInv = $"VANILLA_INV:{dyeKey}:{vanillaArchive}:{vanillaRecord}";
            if (!builtImageDataCache.TryGetValue(memoKeyInv, out ImageData invData) || invData.texture == null)
            {
                if (!CustomMaterialCapVanillaVariantBridge.TryBuildVanillaPaletteDyedImageData(vanillaArchive, vanillaRecord, targetDye, out invData, removeMask: true))
                    return;
                builtImageDataCache[memoKeyInv] = invData;
            }

            string memoKeyDoll = $"VANILLA_DOLL:{dyeKey}:{vanillaArchive}:{vanillaRecord}";
            if (!builtImageDataCache.TryGetValue(memoKeyDoll, out ImageData dollData) || dollData.texture == null)
            {
                if (!CustomMaterialCapVanillaVariantBridge.TryBuildVanillaPaletteDyedImageData(vanillaArchive, vanillaRecord, targetDye, out dollData, removeMask: false))
                    dollData = invData;
                builtImageDataCache[memoKeyDoll] = dollData;
            }

            CustomMaterialItemTintHelper.SeedExplicitDyeSlotPairForItem(item, dyeKey, capArchive, capRecord, invData, dollData);
            TrackSeededCapSlot(item, capArchive, capRecord, dyeKey);
            if (dyeKey != (int)DyeColors.Chain)
            {
                CustomMaterialItemTintHelper.SeedExplicitDyeSlotPairForItem(item, (int)DyeColors.Chain, capArchive, capRecord, invData, dollData);
                TrackSeededCapSlot(item, capArchive, capRecord, (int)DyeColors.Chain);
            }
        }

        private static void TrackSeededCapSlot(DaggerfallUnityItem item, int archive, int record, int dyeSlot)
        {
            trackedSeededSlots.Add(new SeededCapSlotKey(archive, record, dyeSlot));
            int dollArchive = item != null ? item.PlayerTextureArchive : 0;
            if (dollArchive != 0 && dollArchive != archive)
                trackedSeededSlots.Add(new SeededCapSlotKey(dollArchive, record, dyeSlot));
        }

        /// <summary>
        /// Destroys cached CAP readable source textures and evicts all tracked custom/vanilla dye entries
        /// (including <c>10000+</c> multi-digit variant records) in <c>O(k)</c> time.
        /// </summary>
        public static void ClearCache()
        {
            CustomMaterialCapDynamicSubclassBridge.ClearSyncedStateCache();
            seededCapVisualKeys.Clear();
            foreach (var kvp in builtImageDataCache)
            {
                if (kvp.Value.texture != null)
                    UnityEngine.Object.Destroy(kvp.Value.texture);
            }
            builtImageDataCache.Clear();
            CustomMaterialCapTintProcessor.ClearCache();

            foreach (SeededCapSlotKey slot in trackedSeededSlots)
                CustomMaterialItemTintHelper.EvictExplicitDyeSlotForTest(slot.Archive, slot.Record, slot.DyeSlot);
            trackedSeededSlots.Clear();
        }


        internal static int ResolveEffectiveCapArchive(DaggerfallUnityItem item)
        {
            if (item == null)
                return ModCompatKeys.CAP_ARCHIVE_MIN;

            int invArch = item.InventoryTextureArchive;
            if (invArch >= ModCompatKeys.CAP_ARCHIVE_MIN && invArch <= ModCompatKeys.CAP_ARCHIVE_MAX)
                return invArch;

            // Matches CAP's exact ItemHelm (8-archive) vs. body armor (2-archive: 112350 Male / 112354 Female) rules
            int offset = item.PlayerTextureArchive - ItemBuilder.firstFemaleArchive;
            if (item.TemplateIndex == 1305) // ItemHelm
            {
                switch (offset)
                {
                    case 0: return ModCompatKeys.CAP_ARCHIVE_MIN + 7; // 112357 Female Human
                    case 1: return ModCompatKeys.CAP_ARCHIVE_MIN + 5; // 112355 Female Elf
                    case 2: return ModCompatKeys.CAP_ARCHIVE_MIN + 4; // 112354 Female Khajiit
                    case 3: return ModCompatKeys.CAP_ARCHIVE_MIN + 6; // 112356 Female Argonian
                    case 4: return ModCompatKeys.CAP_ARCHIVE_MIN + 3; // 112353 Male Human
                    case 5: return ModCompatKeys.CAP_ARCHIVE_MIN + 1; // 112351 Male Elf
                    case 6: return ModCompatKeys.CAP_ARCHIVE_MIN;     // 112350 Male Khajiit
                    case 7: return ModCompatKeys.CAP_ARCHIVE_MIN + 2; // 112352 Male Argonian
                }
            }

            return (offset >= 0 && offset < 4) ? ModCompatKeys.CAP_ARCHIVE_MIN + 4 : ModCompatKeys.CAP_ARCHIVE_MIN;
        }

        private static int ResolveCapRecordForTypeAndVariant(DaggerfallUnityItem item, int activeType, int variant)
        {
            int baseRec = CustomMaterialCapCompat.ResolveCapBaseTextureRecord(item);
            int typeOffset = activeType == ModCompatKeys.CAP_TYPE_PLATE ? 200 : (activeType == ModCompatKeys.CAP_TYPE_CHAIN ? 100 : 0);
            int safeVariant = Mathf.Max(0, variant);
            return baseRec + typeOffset + (safeVariant * 1000);
        }

        private static bool TryBuildTintedVanillaSourceImageData(
            int vanillaArchive,
            int vanillaRecord,
            Color? metalTint,
            Color? leatherTint,
            out ImageData result,
            bool removeMask = false)
        {
            return CustomMaterialCapVanillaVariantBridge.TryBuildTintedVanillaSourceImageData(
                vanillaArchive, vanillaRecord, metalTint, leatherTint, out result, removeMask);
        }

        private static bool TryBuildTintedCapImageData(
            int archive,
            int record,
            Color? metalTint,
            Color? leatherTint,
            out ImageData result)
        {
            return CustomMaterialCapTintProcessor.TryBuildTintedCapImageData(
                archive, record, metalTint, leatherTint, out result);
        }

        internal static void ApplyCapSurfaceTints(Color32[] pixels, Color? metalTint, Color? leatherTint)
            => CustomMaterialCapTintProcessor.ApplyCapSurfaceTints(pixels, metalTint, leatherTint);

        internal static Texture2D BlitToReadableTexture(Texture2D rawTex)
            => CustomMaterialCapTintProcessor.BlitToReadableTexture(rawTex);
    }
}
