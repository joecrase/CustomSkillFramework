using System;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Game;

namespace CustomSkillFramework
{
    /// <summary>
    /// Optional, toggleable bridge (<see cref="EnableVanillaVariantInjection"/>) that appends vanilla
    /// Daggerfall <c>245..252</c> armor silhouettes as extra variant slots inside CAP's
    /// <c>112350..112357</c> archives and translates <c>:vanilla</c> tokens to those slots.
    /// </summary>
    /// <remarks>
    /// <code>
    /// +-----+-------------------+-------------+---------------+------------------------------------+---------------+
    /// | Rec | Armor Piece (Tpl) | CAP Tier    | Built-In CAP  | CSF Injected Vanilla Records       | Free Add-On   |
    /// | Idx |                   | (Offset)    | Slots (0..3)  | (TEXTURE.245..252, Appended at 4+) | Variant Slots |
    /// +-----+-------------------+-------------+---------------+------------------------------------+---------------+
    /// |  0  | Boots (1306)      | Leather (0) | 0..3          | [4]=rec 0 (Leather var 0)          | 5..9          |
    /// |     |                   | Chain (100) | 0..3          | [4]=rec 1, [5]=rec 2 (Chain/Plate) | 6..9          |
    /// |     |                   | Plate (200) | 0..3          | [4]=rec 1, [5]=rec 2 (Plate)       | 6..9          |
    /// +-----+-------------------+-------------+---------------+------------------------------------+---------------+
    /// |  1  | Cuirass (1300)    | Leather (0) | 0..2/3        | [base]=rec 3 (Leather var 0)       | +1..9         |
    /// |     |                   | Chain (100) | 0..2/3        | [base]=rec 7 (Chain var 4)         | +1..9         |
    /// |     |                   | Plate (200) | 0..2/3        | [base+0..2]=rec 4, 5, 6 (Plate 1-3)| +3..9         |
    /// +-----+-------------------+-------------+---------------+------------------------------------+---------------+
    /// |  2  | Gauntlets (1301)  | Leather (0) | 0..2/3        | [base]=rec 8 (Leather var 0)       | +1..9         |
    /// |     |                   | Chain (100) | 0..2/3        | [base]=rec 9 (Chain/Plate var 1)   | +1..9         |
    /// |     |                   | Plate (200) | 0..2/3        | [base]=rec 9 (Plate var 1)         | +1..9         |
    /// +-----+-------------------+-------------+---------------+------------------------------------+---------------+
    /// |  3  | Greaves (1302)    | Leather (0) | 0..2/3        | [base+0..1]=rec 10, 11 (Leather)   | +2..9         |
    /// |     |                   | Chain (100) | 0..2/3        | [base]=rec 16 (Chain var 6)        | +1..9         |
    /// |     |                   | Plate (200) | 0..2/3        | [base+0..3]=rec 12, 13, 14, 15     | +4..9         |
    /// +-----+-------------------+-------------+---------------+------------------------------------+---------------+
    /// |  4  | Helm (1305)       | Leather (0) | 0..2/3        | [base+0..1]=rec 27, 28 (Leather)   | +2..9         |
    /// |     |                   | Chain (100) | 0..2/3        | [base+0..1]=rec 29, 30 (Chain)     | +2..9         |
    /// |     |                   | Plate (200) | 0..2/3        | [base+0..1]=rec 31, 32 (Plate)     | +2..9         |
    /// +-----+-------------------+-------------+---------------+------------------------------------+---------------+
    /// |  5  | L. Pauldron (1303)| Leather (0) | 0..2/3        | [base]=rec 17 (Leather var 0)      | +1..9         |
    /// |     |                   | Chain (100) | 0..2/3        | [base]=rec 21 (Chain var 4)        | +1..9         |
    /// |     |                   | Plate (200) | 0..2/3        | [base+0..2]=rec 18, 19, 20 (Plate) | +3..9         |
    /// +-----+-------------------+-------------+---------------+------------------------------------+---------------+
    /// |  6  | R. Pauldron (1304)| Leather (0) | 0..2/3        | [base]=rec 22 (Leather var 0)      | +1..9         |
    /// |     |                   | Chain (100) | 0..2/3        | [base]=rec 26 (Chain var 4)        | +1..9         |
    /// |     |                   | Plate (200) | 0..2/3        | [base+0..2]=rec 23, 24, 25 (Plate) | +3..9         |
    /// +-----+-------------------+-------------+---------------+------------------------------------+---------------+
    /// </code>
    /// </remarks>
    /// <seealso cref="CustomMaterialCapCompat"/>
    /// <seealso cref="CustomMaterialCapVisualBridge"/>
    internal static class CustomMaterialCapVanillaVariantBridge
    {
        private static bool? testOverrideEnableVanillaInjection;

        /// <summary>
        /// Master toggle for injecting vanilla <c>245..252</c> silhouettes into CAP's variant pool,
        /// backed by <c>Compatibility.InjectVanillaCapVariants</c> in <c>modsettings.json</c> (default <see langword="false"/>).
        /// </summary>
        public static bool EnableVanillaVariantInjection
        {
            get
            {
                if (testOverrideEnableVanillaInjection.HasValue)
                    return testOverrideEnableVanillaInjection.Value;

                Mod selfMod = CustomSkillFrameworkMod.ModInstance ?? ModManager.Instance?.GetMod(CustomSkillFrameworkMod.ModTitle);
                if (selfMod != null && selfMod.HasSettings)
                {
                    var settings = selfMod.GetSettings();
                    if (settings != null)
                        return settings.GetValue<bool>(ModCompatKeys.CAP_SETTINGS_SECTION_COMPAT, ModCompatKeys.CAP_SETTINGS_KEY_INJECT_VANILLA);
                }
                return false;
            }
            set => testOverrideEnableVanillaInjection = value;
        }

        private sealed class VanillaTextureProbeItem : DaggerfallUnityItem
        {
            private readonly int probeArchive;
            private readonly int probeRecord;

            public VanillaTextureProbeItem(int archive, int record, DyeColors dye)
                : base(ItemGroups.Armor, 0)
            {
                probeArchive = archive;
                probeRecord = record;
                dyeColor = dye;
            }

            public override int InventoryTextureArchive => probeArchive;
            public override int InventoryTextureRecord => probeRecord;
        }

        /// <summary>
        /// Returns the material-appropriate vanilla <c>245..252</c> records for <paramref name="item"/>:
        /// metal materials (<c>Iron..Daedric</c>, <c>rawMat &gt;= 512</c>) omit vanilla Leather silhouettes
        /// (<c>capType == 0</c>) so non-leather metals use only CAP's native Leather variants on tier <c>0</c>.
        /// </summary>
        public static int[] GetVanillaRecordsForCapItem(DaggerfallUnityItem item, int recIdx, int capType)
        {
            if (!EnableVanillaVariantInjection)
                return Array.Empty<int>();

            if (item != null && CustomMaterialRegistry.GetMaterialForItem(item) == null && capType == ModCompatKeys.CAP_TYPE_LEATHER)
            {
                int rawMat = CustomMaterialRriCompat.ResolveRawMaterialValue(item);
                if (rawMat >= (int)ArmorMaterialTypes.Iron)
                    return Array.Empty<int>();
            }

            return GetVanillaRecordsForCapSlot(recIdx, capType);
        }

        /// <summary>
        /// Maps a CAP base record (<c>0..6</c>) and CAP tier (<c>0..2</c>) to vanilla <c>245..252</c> records.
        /// </summary>
        public static int[] GetVanillaRecordsForCapSlot(int recIdx, int capType)
        {
            if (!EnableVanillaVariantInjection)
                return Array.Empty<int>();

            switch (recIdx)
            {
                case 0: // Boots (base 0: var 0=Leather, vars 1..2=Chain/Plate)
                    return capType == ModCompatKeys.CAP_TYPE_LEATHER ? new[] { 0 } : new[] { 1, 2 };
                case 1: // Cuirass (base 3: var 0=Leather, vars 1..3=Plate, var 4=Chain)
                    return capType == ModCompatKeys.CAP_TYPE_LEATHER ? new[] { 3 }
                        : (capType == ModCompatKeys.CAP_TYPE_CHAIN ? new[] { 7 } : new[] { 4, 5, 6 });
                case 2: // Gauntlets (base 8: var 0=Leather, var 1=Chain/Plate)
                    return capType == ModCompatKeys.CAP_TYPE_LEATHER ? new[] { 8 } : new[] { 9 };
                case 3: // Greaves (base 10: vars 0..1=Leather, vars 2..5=Plate [12..15], var 6=Chain)
                    return capType == ModCompatKeys.CAP_TYPE_LEATHER ? new[] { 10, 11 }
                        : (capType == ModCompatKeys.CAP_TYPE_CHAIN ? new[] { 16 } : new[] { 12, 13, 14, 15 });
                case 4: // Helm (base 27: vars 0..1=Leather, vars 2..3=Chain, vars 4..5=Plate)
                    return capType == ModCompatKeys.CAP_TYPE_LEATHER ? new[] { 27, 28 }
                        : (capType == ModCompatKeys.CAP_TYPE_CHAIN ? new[] { 29, 30 } : new[] { 31, 32 });
                case 5: // Left Pauldron (base 17: var 0=Leather, vars 1..3=Plate, var 4=Chain)
                    return capType == ModCompatKeys.CAP_TYPE_LEATHER ? new[] { 17 }
                        : (capType == ModCompatKeys.CAP_TYPE_CHAIN ? new[] { 21 } : new[] { 18, 19, 20 });
                case 6: // Right Pauldron (base 22: var 0=Leather, vars 1..3=Plate, var 4=Chain)
                    return capType == ModCompatKeys.CAP_TYPE_LEATHER ? new[] { 22 }
                        : (capType == ModCompatKeys.CAP_TYPE_CHAIN ? new[] { 26 } : new[] { 23, 24, 25 });
                default:
                    return new[] { 4 };
            }
        }

        /// <summary>
        /// Maps a vanilla silhouette variant index onto its offset within <see cref="GetVanillaRecordsForCapSlot"/>.
        /// </summary>
        public static int MapVanillaVariantToInjectedOffset(int recIdx, int capType, int vanillaVariant, int injectedCount)
        {
            if (injectedCount <= 1)
                return 0;

            if (capType == ModCompatKeys.CAP_TYPE_PLATE)
            {
                if (recIdx == 1 || recIdx == 5 || recIdx == 6) // Plate Cuirass/Pauldrons: vanilla variants 1, 2, 3 -> offsets 0, 1, 2
                    return Mathf.Clamp(vanillaVariant - 1, 0, injectedCount - 1);
                if (recIdx == 3) // Plate Greaves: vanilla variants 2, 3, 4, 5 -> offsets 0, 1, 2, 3
                    return Mathf.Clamp(vanillaVariant - 2, 0, injectedCount - 1);
                if (recIdx == 4) // Plate Helm: vanilla variants 4, 5 -> offsets 0, 1
                    return Mathf.Clamp(vanillaVariant - 4, 0, injectedCount - 1);
                if (recIdx == 0) // Plate Boots: vanilla variants 1, 2 -> offsets 0, 1
                    return Mathf.Clamp(vanillaVariant - 1, 0, injectedCount - 1);
            }
            else if (capType == ModCompatKeys.CAP_TYPE_CHAIN)
            {
                if (recIdx == 4)
                    return Mathf.Clamp(vanillaVariant - 2, 0, injectedCount - 1);
                if (recIdx == 0)
                    return Mathf.Clamp(vanillaVariant - 1, 0, injectedCount - 1);
            }
            else if (capType == ModCompatKeys.CAP_TYPE_LEATHER)
            {
                return Mathf.Clamp(vanillaVariant, 0, injectedCount - 1);
            }

            return 0;
        }

        /// <summary>
        /// Resolves the vanilla <c>245..252</c> archive and record when <paramref name="variant"/> points to
        /// an injected vanilla slot (<c>&gt;= baseCapCount</c>).
        /// </summary>
        public static bool TryResolveInjectedVanillaSource(
            DaggerfallUnityItem item,
            int capType,
            int variant,
            out int vanillaArchive,
            out int vanillaRecord)
        {
            vanillaArchive = item != null && item.PlayerTextureArchive >= ItemBuilder.firstFemaleArchive
                ? item.PlayerTextureArchive
                : ItemBuilder.firstMaleArchive;
            vanillaRecord = -1;

            if (!EnableVanillaVariantInjection)
                return false;

            int recIdx = CustomMaterialCapCompat.ResolveCapBaseTextureRecord(item);
            int baseCapCount = CustomMaterialCapCompat.ResolveBaseCapOnlyVariantCount(item, capType, recIdx);
            int vanillaOffset = variant - baseCapCount;
            if (vanillaOffset < 0)
                return false;

            int[] vanillaRecs = GetVanillaRecordsForCapItem(item, recIdx, capType);
            if (vanillaOffset >= vanillaRecs.Length)
                return false;

            vanillaRecord = vanillaRecs[vanillaOffset];
            return true;
        }

        /// <summary>
        /// Builds a custom-tinted <see cref="ImageData"/> frame from a vanilla <c>245..252</c> sprite,
        /// stripping <c>0x0F</c> mask pixels when <paramref name="removeMask"/> is <see langword="true"/>
        /// (inventory grid icons) while preserving paperdoll mask cutouts when <see langword="false"/>.
        /// </summary>
        public static bool TryBuildTintedVanillaSourceImageData(
            int vanillaArchive,
            int vanillaRecord,
            Color? metalTint,
            Color? leatherTint,
            out ImageData result,
            bool removeMask = false)
        {
            result = default;
            if (!EnableVanillaVariantInjection || DaggerfallUnity.Instance?.ItemHelper == null)
                return false;

            var probe = new VanillaTextureProbeItem(vanillaArchive, vanillaRecord, DyeColors.Steel);
            ImageData vanillaImg = DaggerfallUnity.Instance.ItemHelper.GetItemImage(probe, removeMask: removeMask);
            if (vanillaImg.texture == null)
                return false;

            Texture2D readable = CustomMaterialCapVisualBridge.BlitToReadableTexture(vanillaImg.texture);
            if (readable == null)
                return false;

            int width = readable.width;
            int height = readable.height;
            Color32[] pixels = readable.GetPixels32();
            UnityEngine.Object.Destroy(readable);
            if (pixels == null || pixels.Length != width * height)
                return false;

            CustomMaterialCapVisualBridge.ApplyCapSurfaceTints(pixels, metalTint, leatherTint);

            var outputTex = new Texture2D(width, height, TextureFormat.ARGB32, false);
            outputTex.SetPixels32(pixels);
            outputTex.Apply(false, false);
            if (DaggerfallUI.Instance != null)
                outputTex.filterMode = DaggerfallUI.Instance.GlobalFilterMode;

            result = new ImageData
            {
                type = ImageTypes.TEXTURE,
                filename = $"TEXTURE.{vanillaArchive}",
                record = vanillaRecord,
                frame = 0,
                texture = outputTex,
                maskTexture = vanillaImg.maskTexture,
                width = width,
                height = height,
                offset = vanillaImg.offset
            };
            return true;
        }

        /// <summary>
        /// Builds a DFU vanilla-palette-dyed <see cref="ImageData"/> frame for non-custom CAP items,
        /// stripping <c>0x0F</c> mask pixels via <see cref="ImageProcessing.ChangeMask"/> when
        /// <paramref name="removeMask"/> is <see langword="true"/> (inventory icons) while preserving
        /// mask cutouts for paperdoll rendering (<paramref name="removeMask"/> = <see langword="false"/>).
        /// </summary>
        public static bool TryBuildVanillaPaletteDyedImageData(
            int vanillaArchive,
            int vanillaRecord,
            DyeColors targetDye,
            out ImageData result,
            bool removeMask = false)
        {
            result = default;
            if (!EnableVanillaVariantInjection || DaggerfallUnity.Instance?.ItemHelper == null)
                return false;

            string filename = TextureFile.IndexToFileName(vanillaArchive);
            ImageData rawImg = ImageReader.GetImageData(filename, vanillaRecord, 0, hasAlpha: true, createTexture: false);
            if (rawImg.type == ImageTypes.None || rawImg.dfBitmap == null)
                return false;

            if (removeMask)
                rawImg.dfBitmap = ImageProcessing.ChangeMask(rawImg.dfBitmap);
            else
                ImageReader.UpdateMaskTexture(ref rawImg);

            ImageData dyedImg = DaggerfallUnity.Instance.ItemHelper.ChangeDye(rawImg, targetDye, DyeTargets.WeaponsAndArmor);
            if (dyedImg.texture == null)
                return false;

            result = dyedImg;
            return true;
        }
    }
}
