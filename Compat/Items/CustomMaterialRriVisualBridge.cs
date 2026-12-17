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
        private static readonly Dictionary<string, Texture2D> rriTextureCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Applies configured <c>RoleplayRealism-Items</c> visual variants and/or metal-only tinting
        /// to <paramref name="item"/> when <paramref name="spec"/> is an R&amp;R-Items template.
        /// </summary>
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
            Color tintColor = Color.white;
            bool hasCustomTint = !string.IsNullOrWhiteSpace(def.MetalTintColor) &&
                                 CustomMaterialWeaponVisualHook.TryResolveWeaponTintColor(def.MetalTintColor, out tintColor);

            bool hasMetalVariant = def.VisualMetalType != MetalTypes.None && spec.HasMaterialVariantTextures &&
                                   (subVariant == RriSubVariant.Default || subVariant == RriSubVariant.Brigandine);
            bool hasSubVariantOverride = subVariant == RriSubVariant.Fur || subVariant == RriSubVariant.Leather;

            if (!hasCustomTint && !hasMetalVariant && !hasSubVariantOverride)
            {
                if (def.MetalDyeColor != DyeColors.Unchanged)
                    item.dyeColor = def.MetalDyeColor;
                return;
            }

            string metalSuffix = (hasMetalVariant && def.VisualMetalType != MetalTypes.Silver)
                ? $"_{def.VisualMetalType}"
                : string.Empty;

            SeedCustomRriArchiveRecords(item, spec, def, subVariant, metalSuffix, hasCustomTint, tintColor);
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
            bool hasCustomTint,
            Color tintColor)
        {
            int archive = item.InventoryTextureArchive;
            int returnedRecord = item.InventoryTextureRecord;
            int sourceRecord = ResolveSourceRecordForSubVariant(item, spec, subVariant, returnedRecord);

            if (!TryBuildRriImageData(archive, sourceRecord, metalSuffix, hasCustomTint, tintColor, out ImageData builtData))
                return;

            CustomMaterialItemTintHelper.SeedCustomImageDataForItem(item, def, archive, returnedRecord, builtData);

            // One-handed R&R weapons (513 Archer's Axe, 514 Light Flail) use record 0 for inventory/right-hand
            // and record 1 (513_1-0 / 514_1-0) when equipped in the off-hand (LeftHand).
            if (spec.ItemGroup == ItemGroups.Weapons)
            {
                int altRecord = sourceRecord == 0 ? 1 : 0;
                if (TryBuildRriImageData(archive, altRecord, metalSuffix, hasCustomTint, tintColor, out ImageData altData))
                    CustomMaterialItemTintHelper.SeedCustomImageDataForItem(item, def, archive, altRecord, altData);
            }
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
        internal static int ResolveSourceRecordForSubVariant(
            DaggerfallUnityItem item,
            RriTemplateSpec spec,
            RriSubVariant subVariant,
            int fallbackRecord)
        {
            if (!spec.SupportsFurAndLeatherVariants)
                return fallbackRecord;

            int rawOffset = item.PlayerTextureArchive - ItemBuilder.firstFemaleArchive;
            int offset;
            int leatherRecord;

            if (spec.TemplateIndex == 522)
            {
                // ItemHelmet maps race/gender archives across 1, 2, 5, 6 and leather records 16..19.
                switch (rawOffset)
                {
                    case 4:
                    case 6:
                        offset = 6;
                        leatherRecord = 17;
                        break;
                    case 0:
                        offset = 1;
                        leatherRecord = 18;
                        break;
                    case 5:
                    case 7:
                        offset = 5;
                        leatherRecord = 19;
                        break;
                    default:
                        offset = 2;
                        leatherRecord = 16;
                        break;
                }
            }
            else
            {
                // ItemJerkin, ItemCuisse, ItemBoots, ItemGloves, and ItemLeft/RightVambrace use 2/6 (10/14) and 16/17.
                offset = (rawOffset < 4) ? 2 : 6;
                leatherRecord = (rawOffset < 4) ? 16 : 17;
            }

            switch (subVariant)
            {
                case RriSubVariant.Fur:
                    return offset;
                case RriSubVariant.Leather:
                    return leatherRecord;
                default:
                    return 8 + offset;
            }
        }

        /// <summary>
        /// Loads R&amp;R-Items <see cref="Texture2D"/> assets from <c>RoleplayRealism-Items</c> and optionally
        /// applies metal-only RGB tinting using <c>_Silver</c> highlights on neutral-grey metallic pixels.
        /// </summary>
        private static bool TryBuildRriImageData(
            int archive,
            int sourceRecord,
            string metalSuffix,
            bool applyMetalTint,
            Color tintColor,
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
            Color32[] pixels = sourceTex.GetPixels32();

            if (applyMetalTint)
            {
                Texture2D silverTex = LoadReadableRriTexture(baseAssetName + "_Silver");
                Color32[] silverPixels = silverTex != null && silverTex.width == width && silverTex.height == height
                    ? silverTex.GetPixels32()
                    : null;

                ApplyMetalOnlyTint(pixels, silverPixels, tintColor);
            }

            var outputTex = new Texture2D(width, height, TextureFormat.ARGB32, false);
            outputTex.SetPixels32(pixels);
            outputTex.Apply(false, false);
            if (DaggerfallUI.Instance != null)
                outputTex.filterMode = DaggerfallUI.Instance.GlobalFilterMode;

            // Read R&R-Items' paperdoll rect from XMLManager (searches mods + loose files without warnings).
            DFPosition paperdollOffset = new DFPosition(200, 8);
            if (XMLManager.TryReadXml(TextureReplacement.TexturesPath, targetAssetName, out XMLManager xml) ||
                XMLManager.TryReadXml(TextureReplacement.TexturesPath, baseAssetName, out xml))
            {
                Rect paperdollRect = xml.GetRect("rect", new Rect(0, 0, width, height), 1f);
                paperdollOffset = new DFPosition(
                    200 + Mathf.RoundToInt(paperdollRect.x),
                    8 + Mathf.RoundToInt(paperdollRect.y));
            }

            Texture2D maskTex = null;
            if (!TextureReplacement.TryImportTexture(archive, sourceRecord, 0, TextureMap.Mask, true, out maskTex) &&
                !string.IsNullOrEmpty(metalSuffix))
            {
                TextureReplacement.TryImportTexture($"{targetAssetName}_Mask", true, out maskTex);
            }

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
        /// Tints strictly metallic studs, rivets, trim, and weapon blades while keeping warm brown
        /// leather/cloth bodies and wooden shafts natural.
        /// </summary>
        internal static void ApplyMetalOnlyTint(Color32[] basePixels, Color32[] silverPixels, Color tintColor)
        {
            for (int i = 0; i < basePixels.Length; i++)
            {
                Color32 p = basePixels[i];
                if (p.a == 0)
                    continue;

                int maxC = Mathf.Max(p.r, Mathf.Max(p.g, p.b));
                int minC = Mathf.Min(p.r, Mathf.Min(p.g, p.b));
                bool isNeutralMetal = (maxC - minC) <= 28;
                if (!isNeutralMetal)
                    continue;

                Color32 highlight = silverPixels != null ? silverPixels[i] : p;
                int hMax = Mathf.Max(highlight.r, Mathf.Max(highlight.g, highlight.b));
                int hMin = Mathf.Min(highlight.r, Mathf.Min(highlight.g, highlight.b));
                if (silverPixels != null && (hMax - hMin) > 32)
                    highlight = p;

                float lum = Mathf.Clamp01((highlight.r * 0.299f + highlight.g * 0.587f + highlight.b * 0.114f) / 210f);
                float boost = Mathf.Lerp(0.45f, 1.15f, lum);
                basePixels[i] = new Color32(
                    (byte)Mathf.Clamp(Mathf.RoundToInt(tintColor.r * 255f * boost), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(tintColor.g * 255f * boost), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(tintColor.b * 255f * boost), 0, 255),
                    p.a);
            }
        }

        /// <summary>Loads an R&amp;R-Items <see cref="Texture2D"/> asset as a CPU-readable copy via <see cref="RenderTexture"/>.</summary>
        private static Texture2D LoadReadableRriTexture(string assetName)
        {
            if (string.IsNullOrEmpty(assetName))
                return null;

            if (rriTextureCache.TryGetValue(assetName, out Texture2D cached) && cached != null)
                return cached;

            Mod rriMod = ModCompatHelper.FindEnabledMod(ModCompatKeys.GUID_ROLEPLAY_REALISM_ITEMS, ModCompatKeys.MOD_ROLEPLAY_REALISM_ITEMS);
            if (rriMod == null || !rriMod.HasAsset(assetName))
                return null;

            Texture2D rawTex = rriMod.GetAsset<Texture2D>(assetName);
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
    }
}
