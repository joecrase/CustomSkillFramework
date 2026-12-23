using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop.Utility.AssetInjection;

namespace CustomSkillFramework
{
    /// <summary>
    /// Resolves <c>RoleplayRealism-Items</c> visual sub-variants (<c>Fur</c>, <c>Brigandine</c>, <c>Leather</c>),
    /// metal-suffixed variant textures (<c>_Iron</c>..<c>_Daedric</c>), and metal-only RGB dyeing
    /// (preserving brown leather bodies and wooden weapon shafts) into <see cref="ItemHelper"/>'s
    /// custom dye slots (<c>26..31</c>).
    /// </summary>
    /// <seealso cref="CustomMaterialRriClassifier"/>
    /// <seealso cref="CustomMaterialItemTintHelper"/>
    internal static class CustomMaterialRriVisualBridge
    {
        private const int COIF_METAL_RECORD_BAND = 4;
        private const int MITTS_METAL_RECORD_BAND = 2;
        private const int PAPERDOLL_BASE_OFFSET_X = 200;
        private const int PAPERDOLL_BASE_OFFSET_Y = 8;
        private const string SUFFIX_SILVER = "_Silver";
        private const string SUFFIX_MASK = "_Mask";
        private const string XML_KEY_RECT = "rect";

        // DFU PlayerTextureArchive offsets relative to ItemBuilder.firstFemaleArchive (245..252)
        private const int ARCHIVE_OFFSET_FEMALE_HUMAN = 0;      // 245
        private const int MALE_ARCHIVE_OFFSET_START = 4;        // 249..252 = Male archives
        private const int ARCHIVE_OFFSET_MALE_HUMAN = 4;        // 249
        private const int ARCHIVE_OFFSET_MALE_ELF = 5;          // 250
        private const int ARCHIVE_OFFSET_MALE_KHAJIIT = 6;      // 251
        private const int ARCHIVE_OFFSET_MALE_ARGONIAN = 7;     // 252

        // R&R-Items TEXTURE.520..526 record layout: 0..7 Fur, 8..15 Brigandine (+8), 16..19 Leather
        private const int BRIGANDINE_RECORD_BAND_OFFSET = 8;
        private const int BODY_FUR_RECORD_FEMALE = 2;
        private const int BODY_FUR_RECORD_MALE = 6;
        private const int BODY_LEATHER_RECORD_FEMALE = 16;
        private const int BODY_LEATHER_RECORD_MALE = 17;

        private const int HELMET_FUR_RECORD_FEMALE_HUMAN = 1;
        private const int HELMET_FUR_RECORD_FEMALE_OTHER = 2;
        private const int HELMET_FUR_RECORD_MALE_ELF_ARG = 5;
        private const int HELMET_FUR_RECORD_MALE_HUMAN_KHJ = 6;
        private const int HELMET_LEATHER_RECORD_FEMALE_OTHER = 16;
        private const int HELMET_LEATHER_RECORD_MALE_HUMAN_KHJ = 17;
        private const int HELMET_LEATHER_RECORD_FEMALE_HUMAN = 18;
        private const int HELMET_LEATHER_RECORD_MALE_ELF_ARG = 19;

        private static readonly Dictionary<string, Texture2D> rriTextureCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Applies configured <c>RoleplayRealism-Items</c> visual variants and/or metal-only tinting
        /// to <paramref name="item"/> when <paramref name="spec"/> is an R&amp;R-Items template.
        /// </summary>
        /// <param name="item">Target R&amp;R-Items weapon or armor instance.</param>
        /// <param name="spec">Resolved R&amp;R-Items template specification.</param>
        /// <param name="def">Custom material definition being applied.</param>
        public static void ApplyRriVisuals(DaggerfallUnityItem item, RriTemplateSpec spec, CustomMaterialDefinition def)
        {
            if (item == null || spec == null || def == null)
                return;

            if (spec.ItemGroup == ItemGroups.Armor)
                CustomMaterialRriCompat.AlignArmorGenderRaceArchive(item);

            // Mail armors (515..519) use vanilla paperdoll archives (245..252), which CSF's standard tint helper handles directly.
            if (spec.TextureSource == RriTextureSource.VanillaPaperdoll)
            {
                ApplyVanillaPaperdollRriVisuals(item, def);
                return;
            }

            RriSubVariant subVariant = CustomMaterialRriClassifier.ResolveRriSubVariant(spec, def);
            bool hasSurfaceTint = CustomMaterialItemTintHelper.ResolveEffectiveSurfaceTints(def, out Color? metalTint, out Color? leatherTint);

            bool hasMetalVariant = def.VisualMetalType != MetalTypes.None && spec.HasMaterialVariantTextures &&
                                   (subVariant == RriSubVariant.Default || subVariant == RriSubVariant.Brigandine);
            bool hasSubVariantOverride = subVariant == RriSubVariant.Fur || subVariant == RriSubVariant.Leather;

            if (!hasSurfaceTint && !hasMetalVariant && !hasSubVariantOverride)
            {
                if (def.MetalDyeColor != DyeColors.Unchanged)
                    item.dyeColor = def.MetalDyeColor;
                return;
            }

            string metalSuffix = (hasMetalVariant && def.VisualMetalType != MetalTypes.Silver)
                ? $"_{def.VisualMetalType}"
                : string.Empty;

            SeedCustomRriArchiveRecords(item, spec, def, subVariant, metalSuffix, metalTint, leatherTint);
        }

        private static void ApplyVanillaPaperdollRriVisuals(DaggerfallUnityItem item, CustomMaterialDefinition def)
        {
            if (def.MetalDyeColor != DyeColors.Unchanged)
                item.dyeColor = def.MetalDyeColor;
            CustomMaterialItemTintHelper.ApplyCustomItemTintIfConfigured(item, def);
        }

        private static void SeedCustomRriArchiveRecords(
            DaggerfallUnityItem item,
            RriTemplateSpec spec,
            CustomMaterialDefinition def,
            RriSubVariant subVariant,
            string metalSuffix,
            Color? metalTint,
            Color? leatherTint)
        {
            int archive = item.InventoryTextureArchive;
            int returnedRecord = item.InventoryTextureRecord;
            int sourceRecord = ResolveSourceRecordForSubVariant(item, spec, subVariant, returnedRecord);

            // RRI Armor Adds (7580 Coif -> records 0..3; 7581 Mitts -> records 0..1) maps MaterialValue < 512
            // to Leather (+4/+2) or Chain (+8/+4) records; modulo onto the metal record band so custom
            // materials with MaterialValue 10..511 still resolve the metallic/tintable base sprites.
            if (spec.TemplateIndex == ModCompatKeys.RRI_TEMPLATE_COIF)
                sourceRecord = returnedRecord % COIF_METAL_RECORD_BAND;
            else if (spec.TemplateIndex == ModCompatKeys.RRI_TEMPLATE_MITTS)
                sourceRecord = returnedRecord % MITTS_METAL_RECORD_BAND;

            if (!TryBuildRriImageData(archive, sourceRecord, metalSuffix, metalTint, leatherTint, out ImageData builtData))
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"CustomMaterialRriVisualBridge.SeedCustomRriArchiveRecords: asset missing for archive={archive}, record={sourceRecord}, suffix='{metalSuffix}'.");
                return;
            }

            CustomMaterialItemTintHelper.SeedCustomImageDataForItem(item, def, archive, returnedRecord, builtData);

            // One-handed R&R weapons (513 Archer's Axe, 514 Light Flail) use record 0 for inventory/right-hand
            // and record 1 (513_1-0 / 514_1-0) when equipped in the off-hand (LeftHand).
            if (spec.ItemGroup == ItemGroups.Weapons)
            {
                int altRecord = sourceRecord == 0 ? 1 : 0;
                if (TryBuildRriImageData(archive, altRecord, metalSuffix, metalTint, leatherTint, out ImageData altData))
                    CustomMaterialItemTintHelper.SeedCustomImageDataForItem(item, def, archive, altRecord, altData);
            }

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialRriVisualBridge.SeedCustomRriArchiveRecords: seeded archive={archive}, rec={returnedRecord} (src={sourceRecord}, subVariant={subVariant}) for '{def.MaterialId}'.");
        }

        /// <summary>Clears cached R&amp;R-Items textures.</summary>
        public static void ClearCache()
        {
            foreach (var kvp in rriTextureCache)
            {
                if (kvp.Value != null)
                    UnityEngine.Object.Destroy(kvp.Value);
            }
            rriTextureCache.Clear();
        }
        /// <summary>
        /// Maps <paramref name="subVariant"/> (<c>Fur</c>, <c>Brigandine</c>, or <c>Leather</c>) to the exact
        /// texture record index in R&amp;R-Items' <c>520..526</c> archive using the player's gender/race archive offset.
        /// </summary>
        /// <param name="item">Armor item whose <c>PlayerTextureArchive</c> encodes gender and race.</param>
        /// <param name="spec">Resolved R&amp;R-Items template specification.</param>
        /// <param name="subVariant">Target visual sub-variant (<c>Fur</c>, <c>Brigandine</c>, or <c>Leather</c>).</param>
        /// <param name="fallbackRecord">Record index returned when <paramref name="spec"/> has no sub-variants.</param>
        /// <returns>Archive record index matching the gender/race and sub-variant.</returns>
        internal static int ResolveSourceRecordForSubVariant(
            DaggerfallUnityItem item,
            RriTemplateSpec spec,
            RriSubVariant subVariant,
            int fallbackRecord)
        {
            if (!spec.SupportsFurAndLeatherVariants)
                return fallbackRecord;

            int rawOffset = item.PlayerTextureArchive - ItemBuilder.firstFemaleArchive;
            int furRecord;
            int leatherRecord;

            if (spec.TemplateIndex == ModCompatKeys.RRI_TEMPLATE_HELMET)
            {
                ResolveHelmetSubVariantRecords(rawOffset, out furRecord, out leatherRecord);
            }
            else
            {
                // Body/limb templates (520, 521, 523..526) split strictly by Female (245..248) vs. Male (249..252).
                bool isMale = rawOffset >= MALE_ARCHIVE_OFFSET_START;
                furRecord = isMale ? BODY_FUR_RECORD_MALE : BODY_FUR_RECORD_FEMALE;
                leatherRecord = isMale ? BODY_LEATHER_RECORD_MALE : BODY_LEATHER_RECORD_FEMALE;
            }

            switch (subVariant)
            {
                case RriSubVariant.Fur:
                    return furRecord;
                case RriSubVariant.Leather:
                    return leatherRecord;
                default:
                    return BRIGANDINE_RECORD_BAND_OFFSET + furRecord;
            }
        }

        /// <summary>
        /// Resolves the <c>Fur</c> (<c>1, 2, 5, 6</c>) and <c>Leather</c> (<c>16..19</c>) archive records
        /// for <c>ItemHelmet</c> (<c>522</c>), which uses distinct head silhouettes for Female Human,
        /// Female Non-Human, Male Human/Khajiit, and Male Elf/Argonian.
        /// </summary>
        /// <param name="rawOffset">Player archive offset relative to <see cref="ItemBuilder.firstFemaleArchive"/> (<c>0..7</c>).</param>
        /// <param name="furRecord">Resolved Fur record index (also used as base for Brigandine <c>+8</c>).</param>
        /// <param name="leatherRecord">Resolved Leather record index (<c>16..19</c>).</param>
        private static void ResolveHelmetSubVariantRecords(int rawOffset, out int furRecord, out int leatherRecord)
        {
            switch (rawOffset)
            {
                case ARCHIVE_OFFSET_MALE_HUMAN:
                case ARCHIVE_OFFSET_MALE_KHAJIIT:
                    furRecord = HELMET_FUR_RECORD_MALE_HUMAN_KHJ;
                    leatherRecord = HELMET_LEATHER_RECORD_MALE_HUMAN_KHJ;
                    break;

                case ARCHIVE_OFFSET_FEMALE_HUMAN:
                    furRecord = HELMET_FUR_RECORD_FEMALE_HUMAN;
                    leatherRecord = HELMET_LEATHER_RECORD_FEMALE_HUMAN;
                    break;

                case ARCHIVE_OFFSET_MALE_ELF:
                case ARCHIVE_OFFSET_MALE_ARGONIAN:
                    furRecord = HELMET_FUR_RECORD_MALE_ELF_ARG;
                    leatherRecord = HELMET_LEATHER_RECORD_MALE_ELF_ARG;
                    break;

                default:
                    // Female Elf (1), Female Khajiit (2), and Female Argonian (3)
                    furRecord = HELMET_FUR_RECORD_FEMALE_OTHER;
                    leatherRecord = HELMET_LEATHER_RECORD_FEMALE_OTHER;
                    break;
            }
        }

        /// <summary>
        /// Loads R&amp;R-Items <see cref="Texture2D"/> assets from <c>RoleplayRealism-Items</c>, applies
        /// optional surface RGB tints, resolves paperdoll rect offsets and cutout masks, and packs the
        /// result into an <see cref="ImageData"/> descriptor.
        /// </summary>
        private static bool TryBuildRriImageData(
            int archive,
            int sourceRecord,
            string metalSuffix,
            Color? metalTint,
            Color? leatherTint,
            out ImageData result)
        {
            result = default;
            string baseAssetName = $"{archive}_{sourceRecord}-0";
            string targetAssetName = string.IsNullOrEmpty(metalSuffix) ? baseAssetName : baseAssetName + metalSuffix;

            Texture2D sourceTex = LoadReadableRriTexture(targetAssetName) ?? LoadReadableRriTexture(baseAssetName);
            if (sourceTex == null)
                return false;

            int width = sourceTex.width;
            int height = sourceTex.height;
            Texture2D outputTex = BuildTintedRriOutputTexture(sourceTex, baseAssetName, metalTint, leatherTint);
            DFPosition paperdollOffset = ResolveRriPaperdollOffset(targetAssetName, baseAssetName, width, height);
            Texture2D maskTex = ResolveRriMaskTexture(archive, sourceRecord, targetAssetName, baseAssetName, metalSuffix);

            result = new ImageData
            {
                type = ImageTypes.TEXTURE,
                filename = $"TEXTURE.{archive:000}",
                record = sourceRecord,
                frame = 0,
                texture = outputTex,
                maskTexture = maskTex,
                width = width,
                height = height,
                offset = paperdollOffset
            };
            return true;
        }

        /// <summary>
        /// Clones <paramref name="sourceTex"/> pixels, applies optional metal/leather surface tints
        /// (using <c>_Silver</c> highlights when available), and uploads the final <see cref="Texture2D"/>.
        /// </summary>
        private static Texture2D BuildTintedRriOutputTexture(
            Texture2D sourceTex,
            string baseAssetName,
            Color? metalTint,
            Color? leatherTint)
        {
            int width = sourceTex.width;
            int height = sourceTex.height;
            Color32[] pixels = sourceTex.GetPixels32();

            if (metalTint.HasValue || leatherTint.HasValue)
            {
                Color32[] silverPixels = null;
                if (metalTint.HasValue)
                {
                    Texture2D silverTex = LoadReadableRriTexture(baseAssetName + SUFFIX_SILVER);
                    if (silverTex != null && silverTex.width == width && silverTex.height == height)
                        silverPixels = silverTex.GetPixels32();
                }

                CustomMaterialRriTintProcessor.ApplySurfaceTints(pixels, silverPixels, metalTint, leatherTint);
            }

            var outputTex = new Texture2D(width, height, TextureFormat.ARGB32, false);
            outputTex.SetPixels32(pixels);
            outputTex.Apply(false, false);
            if (DaggerfallUI.Instance != null)
                outputTex.filterMode = DaggerfallUI.Instance.GlobalFilterMode;

            return outputTex;
        }

        /// <summary>
        /// Reads R&amp;R-Items' paperdoll placement rect from <see cref="XMLManager"/> and converts it
        /// into a paperdoll <see cref="DFPosition"/> offset relative to <c>(200, 8)</c>.
        /// </summary>
        private static DFPosition ResolveRriPaperdollOffset(string targetAssetName, string baseAssetName, int width, int height)
        {
            if (XMLManager.TryReadXml(TextureReplacement.TexturesPath, targetAssetName, out XMLManager xml) ||
                XMLManager.TryReadXml(TextureReplacement.TexturesPath, baseAssetName, out xml))
            {
                Rect paperdollRect = xml.GetRect(XML_KEY_RECT, new Rect(0, 0, width, height), 1f);
                return new DFPosition(
                    PAPERDOLL_BASE_OFFSET_X + Mathf.RoundToInt(paperdollRect.x),
                    PAPERDOLL_BASE_OFFSET_Y + Mathf.RoundToInt(paperdollRect.y));
            }

            return new DFPosition(PAPERDOLL_BASE_OFFSET_X, PAPERDOLL_BASE_OFFSET_Y);
        }

        /// <summary>
        /// Resolves the paperdoll cutout mask <see cref="Texture2D"/> from <see cref="TextureReplacement"/>
        /// or directly from the <c>RoleplayRealism-Items</c> / addon mod archive for headgear templates.
        /// </summary>
        private static Texture2D ResolveRriMaskTexture(
            int archive,
            int sourceRecord,
            string targetAssetName,
            string baseAssetName,
            string metalSuffix)
        {
            if (TextureReplacement.TryImportTexture(archive, sourceRecord, 0, TextureMap.Mask, true, out Texture2D maskTex))
                return maskTex;

            if (!string.IsNullOrEmpty(metalSuffix) &&
                TextureReplacement.TryImportTexture(targetAssetName + SUFFIX_MASK, true, out maskTex))
            {
                return maskTex;
            }

            if (archive == ModCompatKeys.RRI_TEMPLATE_COIF || archive == ModCompatKeys.RRI_TEMPLATE_HELMET)
            {
                return (!string.IsNullOrEmpty(metalSuffix) ? LoadRawRriOrAddonAsset(targetAssetName + SUFFIX_MASK) : null)
                       ?? LoadRawRriOrAddonAsset(baseAssetName + SUFFIX_MASK);
            }

            return null;
        }

        /// <summary>
        /// Tints strictly metallic studs, rivets, trim, and weapon blades while keeping warm brown
        /// leather/cloth bodies and wooden shafts natural.
        /// </summary>
        internal static void ApplyMetalOnlyTint(Color32[] basePixels, Color32[] silverPixels, Color tintColor)
        {
            CustomMaterialRriTintProcessor.ApplyMetalOnlyTint(basePixels, silverPixels, tintColor);
        }

        /// <summary>
        /// Applies independent metallic (<c>spread &lt;= 28</c>) and leather/fur (<c>spread &gt; 28</c>)
        /// RGB tints to <paramref name="basePixels"/> while preserving luminance shading.
        /// </summary>
        internal static void ApplyRriSurfaceTints(
            Color32[] basePixels,
            Color32[] silverPixels,
            Color? metalTint,
            Color? leatherTint)
        {
            CustomMaterialRriTintProcessor.ApplySurfaceTints(basePixels, silverPixels, metalTint, leatherTint);
        }

        /// <summary>Loads an R&amp;R-Items <see cref="Texture2D"/> asset as a CPU-readable copy via <see cref="RenderTexture"/>.</summary>
        private static Texture2D LoadReadableRriTexture(string assetName)
        {
            if (string.IsNullOrEmpty(assetName))
                return null;

            if (rriTextureCache.TryGetValue(assetName, out Texture2D cached) && cached != null)
                return cached;

            Texture2D rawTex = LoadRawRriOrAddonAsset(assetName);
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

            rriTextureCache[assetName] = readable;
            return readable;
        }
        private static Texture2D LoadRawRriOrAddonAsset(string assetName)
        {
            if (string.IsNullOrEmpty(assetName))
                return null;

            Mod rriMod = ModCompatHelper.FindEnabledMod(ModCompatKeys.GUID_ROLEPLAY_REALISM_ITEMS, ModCompatKeys.MOD_ROLEPLAY_REALISM_ITEMS);
            if (rriMod != null && rriMod.HasAsset(assetName))
                return rriMod.GetAsset<Texture2D>(assetName);

            Mod addonMod = ModCompatHelper.FindEnabledMod(ModCompatKeys.GUID_ROLEPLAY_REALISM_ITEMS_ADDON, ModCompatKeys.MOD_ROLEPLAY_REALISM_ITEMS_ADDON);
            if (addonMod != null && addonMod.HasAsset(assetName))
                return addonMod.GetAsset<Texture2D>(assetName);

            return null;
        }

    }
}
