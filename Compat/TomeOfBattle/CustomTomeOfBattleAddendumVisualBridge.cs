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
    /// Resolves <c>Tome of Battle Addendum</c> (<c>TOBA</c>) custom inventory icon archives
    /// (<c>112391</c> Female / <c>112392</c> Male) and modded paperdoll weapon textures (<c>18020</c>)
    /// into <see cref="ItemHelper"/>'s custom dye slots (<c>26..31</c>) so custom-material Crossbows,
    /// Spears, and Cesti render visibly in both inventory grids and equipped paperdolls.
    /// </summary>
    /// <seealso cref="CustomTomeOfBattleAddendumCompat"/>
    /// <seealso cref="CustomMaterialItemTintHelper"/>
    internal static class CustomTomeOfBattleAddendumVisualBridge
    {
        private static readonly Dictionary<string, Texture2D> tobaTextureCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Applies <paramref name="def"/>'s visual metal variant and/or custom RGB tinting onto
        /// <paramref name="item"/> when <paramref name="item"/> is a <c>TOBA</c> weapon (<c>1307..1309</c>).
        /// </summary>
        internal static bool TryApplyItemVisuals(DaggerfallUnityItem item, CustomMaterialDefinition def)
        {
            if (item == null || def == null || !CustomTomeOfBattleAddendumCompat.IsTobaWeapon(item))
                return false;

            bool hasSurfaceTint = CustomMaterialItemTintHelper.ResolveEffectiveSurfaceTints(def, out Color? metalTint, out Color? leatherTint);
            string metalSuffix = ResolveMetalSuffix(def.VisualMetalType);

            int invArchive = item.InventoryTextureArchive;
            int invRecord = item.InventoryTextureRecord;

            if (TryBuildTobaInventoryImageData(item, invArchive, invRecord, metalSuffix, metalTint, leatherTint, out ImageData invData))
                CustomMaterialItemTintHelper.SeedCustomImageDataForItem(item, def, invArchive, invRecord, invData);
            else if (!hasSurfaceTint && def.MetalDyeColor != DyeColors.Unchanged)
                item.dyeColor = def.MetalDyeColor;

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomTomeOfBattleAddendumVisualBridge.TryApplyItemVisuals: applied visuals for template={item.TemplateIndex}, material='{def.MaterialId}'.");

            return true;
        }

        /// <summary>
        /// Configures first-person <see cref="FPSWeapon"/> state for <c>TOBA</c> custom-sprite weapons
        /// (<c>Crossbow</c> 1307, <c>Spear</c> 1308, <c>Cesti</c> 1309), keeping <see cref="FPSWeapon.Tint"/>
        /// at <see cref="Color.white"/> so metal-only custom sprite tinting handles visual coloring.
        /// </summary>
        internal static bool TryApplyFirstPersonVisuals(FPSWeapon screenWeapon, DaggerfallUnityItem specificWeapon)
        {
            if (screenWeapon == null || !CustomTomeOfBattleAddendumCompat.IsTobaWeapon(specificWeapon))
                return false;

            if (screenWeapon.MetalType != MetalTypes.Steel)
                screenWeapon.MetalType = MetalTypes.Steel;
            if (screenWeapon.Tint != Color.white)
                screenWeapon.Tint = Color.white;
            return true;
        }

        /// <summary>Clears cached <c>TOBA</c> readable textures.</summary>
        internal static void ClearCache()
        {
            foreach (var kvp in tobaTextureCache)
            {
                if (kvp.Value != null)
                    UnityEngine.Object.Destroy(kvp.Value);
            }
            tobaTextureCache.Clear();
        }

        private static string ResolveMetalSuffix(MetalTypes visualMetal)
        {
            switch (visualMetal)
            {
                case MetalTypes.Iron:
                case MetalTypes.Steel:
                case MetalTypes.Silver:
                case MetalTypes.Elven:
                case MetalTypes.Dwarven:
                case MetalTypes.Mithril:
                case MetalTypes.Adamantium:
                case MetalTypes.Ebony:
                case MetalTypes.Orcish:
                case MetalTypes.Daedric:
                    return $"_{visualMetal}";
                default:
                    return "_Silver";
            }
        }

        private static bool TryBuildTobaInventoryImageData(
            DaggerfallUnityItem item,
            int archive,
            int record,
            string metalSuffix,
            Color? metalTint,
            Color? leatherTint,
            out ImageData result)
        {
            result = default;
            string baseAssetName = $"{archive}_{record}-0";
            Texture2D sourceTex = LoadReadableTobaTexture(baseAssetName + metalSuffix)
                ?? LoadReadableTobaTexture(baseAssetName + "_Silver")
                ?? LoadReadableTobaTexture(baseAssetName + "_Iron")
                ?? LoadReadableTobaTexture(baseAssetName);
            if (sourceTex == null)
                return false;

            Texture2D silverTex = metalTint.HasValue ? LoadReadableTobaTexture(baseAssetName + "_Silver") : null;
            Texture2D outputTex = BuildTintedCopy(sourceTex, silverTex, metalTint, leatherTint);

            // ItemHelper.GetItemImage uses InventoryTextureArchive/Record for both inventory icons and
            // PaperDollRenderer (which subtracts paperDollOrigin = (200, 8) from ImageData.offset).
            DFPosition paperdollOffset = ResolveTobaPaperdollOffset(item, baseAssetName, metalSuffix, outputTex.width, outputTex.height);
            int drawWidth = outputTex.width;
            int drawHeight = outputTex.height;
            if (item.TemplateIndex == ModCompatKeys.TOBA_TEMPLATE_CROSSBOW)
            {
                drawWidth = 58;
                drawHeight = 62;
            }

            result = new ImageData
            {
                type = ImageTypes.TEXTURE,
                filename = $"TEXTURE.{archive}",
                record = record,
                frame = 0,
                texture = outputTex,
                width = drawWidth,
                height = drawHeight,
                offset = paperdollOffset
            };

            return true;
        }

        private static DFPosition ResolveTobaPaperdollOffset(
            DaggerfallUnityItem item,
            string baseAssetName,
            string metalSuffix,
            int texWidth,
            int texHeight)
        {
            // Crossbow (1307) sits squarely in the character's right fist on the paperdoll
            if (item.TemplateIndex == ModCompatKeys.TOBA_TEMPLATE_CROSSBOW)
                return new DFPosition(210, 94);

            if (XMLManager.TryReadXml(TextureReplacement.TexturesPath, baseAssetName + metalSuffix, out XMLManager xml) ||
                XMLManager.TryReadXml(TextureReplacement.TexturesPath, baseAssetName + "_Silver", out xml) ||
                XMLManager.TryReadXml(TextureReplacement.TexturesPath, baseAssetName, out xml))
            {
                Rect rect = xml.GetRect("rect", new Rect(0, 0, texWidth, texHeight), 1f);
                return new DFPosition(200 + Mathf.RoundToInt(rect.x), 8 + Mathf.RoundToInt(rect.y));
            }

            // Fallback to native paperdoll hand offset from TEXTURE.237..244 (Spear=5, Cestus=15)
            int raceWeaponArchive = ResolvePlayerPaperdollWeaponArchive();
            int rightHandRecord = item.ItemTemplate.playerTextureRecord + 1;
            ImageData refDoll = ImageReader.GetImageData($"TEXTURE.{raceWeaponArchive}", rightHandRecord, 0, hasAlpha: true, createTexture: false);
            if (refDoll.type != ImageTypes.None && refDoll.offset.X >= 200)
                return refDoll.offset;

            return new DFPosition(235, 75);
        }

        /// <summary>
        /// Resolves the active player's race/gender paperdoll weapon archive (<c>TEXTURE.237..244</c>)
        /// matching DFU's <c>18020</c> virtual paperdoll weapon archive mapping.
        /// </summary>
        private static int ResolvePlayerPaperdollWeaponArchive()
        {
            var player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return 241;

            int baseArchive = player.Gender == DaggerfallWorkshop.Game.Entity.Genders.Female ? 237 : 241;
            switch (player.Race)
            {
                case DaggerfallWorkshop.Game.Entity.Races.DarkElf:
                case DaggerfallWorkshop.Game.Entity.Races.HighElf:
                case DaggerfallWorkshop.Game.Entity.Races.WoodElf:
                    return baseArchive + 1;
                case DaggerfallWorkshop.Game.Entity.Races.Khajiit:
                    return baseArchive + 2;
                case DaggerfallWorkshop.Game.Entity.Races.Argonian:
                    return baseArchive + 3;
                default:
                    return baseArchive;
            }
        }


        private static Texture2D BuildTintedCopy(
            Texture2D sourceTex,
            Texture2D silverTex,
            Color? metalTint,
            Color? leatherTint)
        {
            int width = sourceTex.width;
            int height = sourceTex.height;
            Color32[] pixels = sourceTex.GetPixels32();

            if (metalTint.HasValue || leatherTint.HasValue)
            {
                Color32[] silverPixels = (silverTex != null && silverTex.width == width && silverTex.height == height)
                    ? silverTex.GetPixels32()
                    : null;
                ApplyTobaSurfaceTints(pixels, silverPixels, metalTint, leatherTint);
            }

            var outputTex = new Texture2D(width, height, TextureFormat.ARGB32, false);
            outputTex.SetPixels32(pixels);
            outputTex.Apply(false, false);
            if (DaggerfallUI.Instance != null)
                outputTex.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            return outputTex;
        }

        private static Texture2D LoadReadableTobaTexture(string assetName)
        {
            if (string.IsNullOrEmpty(assetName))
                return null;

            if (tobaTextureCache.TryGetValue(assetName, out Texture2D cached) && cached != null)
                return cached;

            Mod tobaMod = ModCompatHelper.FindEnabledMod(ModCompatKeys.GUID_TOME_OF_BATTLE_ADDENDUM, ModCompatKeys.MOD_TOME_OF_BATTLE_ADDENDUM);
            if (tobaMod == null || !tobaMod.HasAsset(assetName))
                return null;

            Texture2D rawTex = tobaMod.GetAsset<Texture2D>(assetName);
            if (rawTex == null)
                return null;

            Texture2D readable = CopyToReadableTexture(rawTex);
            tobaTextureCache[assetName] = readable;
            return readable;
        }

        internal static Texture2D CopyToReadableTexture(Texture2D rawTex)
        {
            RenderTexture tmp = RenderTexture.GetTemporary(rawTex.width, rawTex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture prev = RenderTexture.active;
            Graphics.Blit(rawTex, tmp);
            RenderTexture.active = tmp;

            var readable = new Texture2D(rawTex.width, rawTex.height, TextureFormat.ARGB32, false);
            readable.ReadPixels(new Rect(0, 0, rawTex.width, rawTex.height), 0, 0);
            readable.Apply(false, false);

            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(tmp);
            return readable;
        }

        /// <summary>
        /// Applies metallic (<see cref="IsNeutralGreyPixel"/>) and leather tints to <c>TOBA</c> inventory
        /// and paperdoll textures without tinting warm brown wooden spear shafts or crossbow stocks.
        /// </summary>
        internal static void ApplyTobaSurfaceTints(
            Color32[] basePixels,
            Color32[] silverPixels,
            Color? metalTint,
            Color? leatherTint)
        {
            for (int i = 0; i < basePixels.Length; i++)
            {
                Color32 p = basePixels[i];
                if (p.a == 0)
                    continue;

                if (IsNeutralGreyPixel(p))
                {
                    if (metalTint.HasValue)
                    {
                        Color32 hi = (silverPixels != null && IsNeutralGreyPixel(silverPixels[i])) ? silverPixels[i] : p;
                        float lum = Mathf.Clamp01((hi.r * 0.299f + hi.g * 0.587f + hi.b * 0.114f) / 210f);
                        float boost = Mathf.Lerp(0.45f, 1.15f, lum);
                        basePixels[i] = new Color32(
                            (byte)Mathf.Clamp(Mathf.RoundToInt(metalTint.Value.r * 255f * boost), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(metalTint.Value.g * 255f * boost), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(metalTint.Value.b * 255f * boost), 0, 255),
                            p.a);
                    }
                }
                else if (leatherTint.HasValue)
                {
                    float lum = Mathf.Clamp01((p.r * 0.299f + p.g * 0.587f + p.b * 0.114f) / 180f);
                    float boost = Mathf.Lerp(0.40f, 1.15f, lum);
                    basePixels[i] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(leatherTint.Value.r * 255f * boost), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(leatherTint.Value.g * 255f * boost), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(leatherTint.Value.b * 255f * boost), 0, 255),
                        p.a);
                }
            }
        }

        /// <summary>Returns <see langword="true"/> when <paramref name="p"/> is an opaque, cool/neutral metallic grey pixel.</summary>
        internal static bool IsNeutralGreyPixel(Color32 p)
        {
            if (p.a == 0)
                return false;

            int maxC = Mathf.Max(p.r, Mathf.Max(p.g, p.b));
            int minC = Mathf.Min(p.r, Mathf.Min(p.g, p.b));
            return maxC >= 28 && (maxC - minC) <= 28 && p.r <= p.b + 4;
        }
    }
}
