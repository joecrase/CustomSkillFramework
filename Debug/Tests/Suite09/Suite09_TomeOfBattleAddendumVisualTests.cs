using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility.AssetInjection;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section <c>9K.6–9K.10</c>: Tome of Battle Addendum (<c>TOBA</c>) surface pixel tinting,
    /// Weapon Widget crossbow sleeve exclusion, <see cref="ItemHelper"/> custom dye-slot seeding,
    /// live TOBA asset/paperdoll verification, and dual-slot Save/Load persistence round-trips.
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | Test ID | Scenario / Input                                   | Expected Behavior                        |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9K.6    | CustomTomeOfBattleAddendumVisualBridge             | Tints neutral grey metal pixels while    |
    /// |         | ApplyTobaSurfaceTints metal vs wood/leather        | preserving brown wood &amp; alpha=0 pixels   |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9K.7    | WeaponWidgetSpriteTintHelper crossbow sleeve mask  | Excludes bottom-left crossbow sleeve     |
    /// |         | &amp; spear shaft preservation + ClearCache            | from tinting &amp; cleans up textures        |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9K.8    | TryApplyItemVisuals ItemHelper cache seeding,      | Seeds custom dye slot (26..31) or falls  |
    /// |         | Crossbow 58x62 offset &amp; MetalDyeColor fallback     | back to MetalDyeColor when asset absent  |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9K.9    | Live TOBA mod asset &amp; paperdoll archive matrix     | Enabled TOBA templates resolve textures  |
    /// |         | across _Iron.._Daedric &amp; Female/Male archives      | &amp; valid paperdoll offsets when active    |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9K.10   | Save/Load round-trip (CustomSkillSaveData) on      | Preserves custom materials &amp; resyncs dye |
    /// |         | equipped/inventory 1307, 1308 &amp; 1309               | slots cleanly across RestoreSaveData     |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// </code>
    /// </remarks>
    /// <seealso cref="Suite09_TomeOfBattleAddendumCompatTests"/>
    internal static class Suite09_TomeOfBattleAddendumVisualTests
    {
        private const string MAT_TOBA_VISUAL_ID = "csf.test.s09.toba_visual";
        private const string MAT_TOBA_DYE_FALLBACK_ID = "csf.test.s09.toba_dye_fallback";

        /// <summary>Executes checks <c>9K.6</c> through <c>9K.10</c>.</summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            VerifyTobaSurfacePixelTinting(ref passed, ref total, failures);
            VerifyCrossbowSleeveMaskAndSpriteTintCache(ref passed, ref total, failures);
            VerifyVisualBridgeSeedingAndDyeFallback(ref passed, ref total, failures);
            VerifyLiveTobaAssetAndPaperdollMatrix(ref passed, ref total, failures);
            VerifyTobaSaveLoadRoundTrip(ref passed, ref total, failures);
        }

        private static void VerifyTobaSurfacePixelTinting(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            var woodStock = new Color32(132, 78, 36, 255);
            var steelProd = new Color32(152, 152, 154, 255);
            var transparent = new Color32(0, 0, 0, 0);

            var pixelsOnlyMetal = new[] { woodStock, steelProd, transparent };
            var silverRef = new[] { new Color32(210, 210, 215, 255), new Color32(220, 220, 225, 255), transparent };
            CustomTomeOfBattleAddendumVisualBridge.ApplyTobaSurfaceTints(
                pixelsOnlyMetal, silverRef, new Color(0.15f, 0.85f, 1.0f, 1.0f), leatherTint: null);

            if (pixelsOnlyMetal[0].r != woodStock.r || pixelsOnlyMetal[0].g != woodStock.g || pixelsOnlyMetal[0].b != woodStock.b)
                issues.Add($"WoodStockModifiedWithoutLeatherTint({pixelsOnlyMetal[0]})");
            if (pixelsOnlyMetal[1].b <= pixelsOnlyMetal[1].r || pixelsOnlyMetal[1].b < 180)
                issues.Add($"SteelProdNotTintedCyan({pixelsOnlyMetal[1]})");
            if (pixelsOnlyMetal[2].a != 0)
                issues.Add("TransparentPixelModified");

            var pixelsDual = new[] { woodStock, steelProd };
            CustomTomeOfBattleAddendumVisualBridge.ApplyTobaSurfaceTints(
                pixelsDual, silverRef, new Color(0.15f, 0.85f, 1.0f, 1.0f), new Color(0.95f, 0.25f, 0.25f, 1.0f));
            if (pixelsDual[0].r <= pixelsDual[0].b)
                issues.Add($"LeatherStockNotTintedRed({pixelsDual[0]})");

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9K.6-Diag] TOBA surface pixel tinting failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9K.6 ApplyTobaSurfaceTints tints neutral metal while preserving brown wood/stock & alpha=0 pixels", ref passed, ref total, failures);
        }

        private static void VerifyCrossbowSleeveMaskAndSpriteTintCache(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            var srcTex = new Texture2D(10, 10, TextureFormat.ARGB32, false);
            var pixels = new Color32[100];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32(0, 0, 0, 0);

            // Bottom-left neutral grey sleeve anchored at y=0..2, x=0..2 (must be excluded by sleeve mask)
            pixels[0 * 10 + 1] = new Color32(140, 140, 142, 255);
            pixels[1 * 10 + 1] = new Color32(145, 145, 147, 255);
            // Upper neutral grey crossbow prod at y=8, x=5 (disconnected from sleeve; must be tinted)
            pixels[8 * 10 + 5] = new Color32(160, 160, 162, 255);
            // Warm brown stock at y=5, x=5 (must stay untinted)
            pixels[5 * 10 + 5] = new Color32(130, 75, 35, 255);

            srcTex.SetPixels32(pixels);
            srcTex.Apply(false, false);

            try
            {
                var liveDict = new Dictionary<int, Texture2D> { { 0, srcTex } };
                var tintedDict = WeaponWidgetSpriteTintHelper.GetOrBuildTintedSpriteSet(
                    "csf.test.s09.xbow_sleeve_probe",
                    liveDict,
                    ModCompatKeys.TOBA_TEMPLATE_CROSSBOW,
                    new Color(0.1f, 0.9f, 1.0f, 1.0f));

                if (!tintedDict.TryGetValue(0, out Texture2D outTex) || outTex == null)
                {
                    issues.Add("TintedSpriteTextureMissing");
                }
                else
                {
                    Color32[] outPx = outTex.GetPixels32();
                    Color32 sleevePx = outPx[1 * 10 + 1];
                    Color32 prodPx = outPx[8 * 10 + 5];
                    Color32 stockPx = outPx[5 * 10 + 5];

                    if (sleevePx.r != 145 || sleevePx.g != 145 || sleevePx.b != 147)
                        issues.Add($"CrossbowSleeveWasTinted({sleevePx})");
                    if (prodPx.b <= prodPx.r || prodPx.b < 180)
                        issues.Add($"CrossbowProdNotTinted({prodPx})");
                    if (stockPx.r != 130 || stockPx.g != 75 || stockPx.b != 35)
                        issues.Add($"CrossbowStockModified({stockPx})");
                }
            }
            finally
            {
                WeaponWidgetSpriteTintHelper.ClearCache();
                UnityEngine.Object.DestroyImmediate(srcTex);
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9K.7-Diag] TOBA crossbow sleeve mask / sprite cache failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9K.7 WeaponWidgetSpriteTintHelper excludes crossbow forearm sleeve while tinting upper prod & preserving stock", ref passed, ref total, failures);
        }

        private static void VerifyVisualBridgeSeedingAndDyeFallback(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            DaggerfallUnityItem crossbow = Suite09_TomeOfBattleAddendumCompatTests.CreateTobaWeaponProbe(ModCompatKeys.TOBA_TEMPLATE_CROSSBOW, "Crossbow");
            DaggerfallUnityItem vanillaSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);

            try
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_TOBA_VISUAL_ID,
                    DisplayName = "Orichalcum",
                    VisualMetalType = MetalTypes.Silver,
                    MetalTintColor = "#2488E0",
                    WeaponTintColor = "#2488E0"
                });
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_TOBA_DYE_FALLBACK_ID,
                    DisplayName = "Cobalt",
                    MetalDyeColor = DyeColors.Blue
                });
                bool tobaBundleLoaded = ModCompatHelper.FindEnabledMod(ModCompatKeys.GUID_TOME_OF_BATTLE_ADDENDUM, ModCompatKeys.MOD_TOME_OF_BATTLE_ADDENDUM) != null;
                CustomTomeOfBattleAddendumCompat.SetSelfTestOverrides(isActive: true, crossbowEnabled: true, spearEnabled: true, knucklesEnabled: true);
                CustomMaterialDefinition visMat = CustomMaterialRegistry.GetById(MAT_TOBA_VISUAL_ID);
                CustomMaterialDefinition dyeMat = CustomMaterialRegistry.GetById(MAT_TOBA_DYE_FALLBACK_ID);
                if (CustomTomeOfBattleAddendumVisualBridge.TryApplyItemVisuals(vanillaSword, visMat))
                    issues.Add("VisualBridgeAcceptedVanillaWeapon");
                bool handled = CustomTomeOfBattleAddendumVisualBridge.TryApplyItemVisuals(crossbow, visMat);
                if (!handled)
                    issues.Add("VisualBridgeRejectedCrossbow");
                if (tobaBundleLoaded && (int)crossbow.dyeColor < 26)
                    issues.Add($"ActiveTobaDidNotAssignCustomDyeSlot(dye={crossbow.dyeColor})");
                // Dye-only fallback when no RGB tint is configured (seeds custom dye slot when TOBA asset bundle is loaded, else MetalDyeColor)
                crossbow.dyeColor = DyeColors.Silver;
                bool dyeHandled = CustomTomeOfBattleAddendumVisualBridge.TryApplyItemVisuals(crossbow, dyeMat);
                if (!dyeHandled)
                    issues.Add("DyeFallbackRejectedCrossbow");
                bool dyeAppliedOk = tobaBundleLoaded
                    ? ((int)crossbow.dyeColor >= 26 || crossbow.dyeColor == DyeColors.Blue)
                    : (crossbow.dyeColor == DyeColors.Blue);
                if (!dyeAppliedOk)
                    issues.Add($"MetalDyeFallbackNotApplied(dye={crossbow.dyeColor}, tobaBundle={tobaBundleLoaded})");
            }
            finally
            {
                CustomTomeOfBattleAddendumCompat.ClearSelfTestOverrides();
                CustomTomeOfBattleAddendumVisualBridge.ClearCache();
                CustomMaterialRegistry.UnregisterMaterial(MAT_TOBA_VISUAL_ID);
                CustomMaterialRegistry.UnregisterMaterial(MAT_TOBA_DYE_FALLBACK_ID);
            }
            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9K.8-Diag] TOBA visual bridge seeding / dye fallback failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9K.8 TryApplyItemVisuals rejects non-TOBA items, seeds custom dye slots when TOBA active, and honors MetalDyeColor fallback", ref passed, ref total, failures);
        }
        private static void VerifyLiveTobaAssetAndPaperdollMatrix(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            Mod tobaMod = ModCompatHelper.FindEnabledMod(
                ModCompatKeys.GUID_TOME_OF_BATTLE_ADDENDUM,
                ModCompatKeys.MOD_TOME_OF_BATTLE_ADDENDUM);

            if (tobaMod != null &&
                CustomTomeOfBattleAddendumCompat.TryGetWeaponToggles(out bool xbowOn, out bool spearOn, out bool knuckOn))
            {
                var checks = new List<(bool enabled, int templateId, string label)>
                {
                    (xbowOn, ModCompatKeys.TOBA_TEMPLATE_CROSSBOW, "Crossbow"),
                    (spearOn, ModCompatKeys.TOBA_TEMPLATE_SPEAR, "Spear"),
                    (knuckOn, ModCompatKeys.TOBA_TEMPLATE_KNUCKLES, "Cesti")
                };

                MetalTypes[] tiers = CombatDomainKeys.ALL_VANILLA_METAL_TYPES;
                for (int c = 0; c < checks.Count; c++)
                {
                    if (!checks[c].enabled)
                        continue;

                    DaggerfallUnityItem probe = Suite09_TomeOfBattleAddendumCompatTests.CreateTobaWeaponProbe(checks[c].templateId, checks[c].label);
                    int archive = probe.InventoryTextureArchive;
                    int record = probe.InventoryTextureRecord;
                    string baseAsset = $"{archive}_{record}-0";

                    bool hasAnyMetal = false;
                    for (int t = 0; t < tiers.Length; t++)
                    {
                        if (tobaMod.HasAsset($"{baseAsset}_{tiers[t]}"))
                        {
                            hasAnyMetal = true;
                            break;
                        }
                    }

                    if (!hasAnyMetal && !tobaMod.HasAsset(baseAsset))
                        issues.Add($"MissingTobaAsset({checks[c].label}, base='{baseAsset}')");

                    if (DaggerfallUnity.Instance?.ItemHelper != null)
                    {
                        try
                        {
                            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                            {
                                MaterialId = MAT_TOBA_VISUAL_ID,
                                DisplayName = "Orichalcum",
                                VisualMetalType = MetalTypes.Silver,
                                MetalTintColor = "#2488E0",
                                WeaponTintColor = "#2488E0"
                            });
                            CustomMaterialRegistry.ApplyMaterial(probe, MAT_TOBA_VISUAL_ID);
                            ImageData img = DaggerfallUnity.Instance.ItemHelper.GetItemImage(probe, true, true);
                            if (img.texture == null || img.width <= 0 || img.height <= 0)
                                issues.Add($"NullTobaItemImage({checks[c].label}, w={img.width}, h={img.height})");
                            if (checks[c].templateId == ModCompatKeys.TOBA_TEMPLATE_CROSSBOW && (img.width != 58 || img.height != 62))
                                issues.Add($"CrossbowDrawSizeMismatch(got={img.width}x{img.height}, expected=58x62)");
                        }
                        finally
                        {
                            CustomMaterialItemTintHelper.EvictItemFromItemHelperCacheForTest(probe);
                            CustomTomeOfBattleAddendumVisualBridge.ClearCache();
                            CustomMaterialRegistry.UnregisterMaterial(MAT_TOBA_VISUAL_ID);
                        }
                    }
                }
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9K.9-Diag] Live TOBA asset/paperdoll matrix failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9K.9 Live TOBA mod asset & paperdoll archive matrix passes for all enabled TOBA weapons", ref passed, ref total, failures);
        }

        private static void VerifyTobaSaveLoadRoundTrip(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player != null)
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_TOBA_VISUAL_ID,
                    DisplayName = "Orichalcum",
                    EquivalentTier = WeaponMaterialTypes.Ebony,
                    DamageModifier = 6,
                    MetalTintColor = "#2488E0",
                    WeaponTintColor = "#2488E0"
                });

                DaggerfallUnityItem prevRight = player.ItemEquipTable?.GetItem(EquipSlots.RightHand);
                DaggerfallUnityItem crossbow = Suite09_TomeOfBattleAddendumCompatTests.CreateTobaWeaponProbe(ModCompatKeys.TOBA_TEMPLATE_CROSSBOW, "Crossbow");
                DaggerfallUnityItem spear = Suite09_TomeOfBattleAddendumCompatTests.CreateTobaWeaponProbe(ModCompatKeys.TOBA_TEMPLATE_SPEAR, "Spear");
                DaggerfallUnityItem knuckles = Suite09_TomeOfBattleAddendumCompatTests.CreateTobaWeaponProbe(ModCompatKeys.TOBA_TEMPLATE_KNUCKLES, "Cesti");

                CustomMaterialRegistry.ApplyMaterial(crossbow, MAT_TOBA_VISUAL_ID);
                CustomMaterialRegistry.ApplyMaterial(spear, MAT_TOBA_VISUAL_ID);
                CustomMaterialRegistry.ApplyMaterial(knuckles, MAT_TOBA_VISUAL_ID);

                var saveInterface = new CustomSkillSaveData();
                object preBlob = saveInterface.GetSaveData();

                try
                {
                    player.Items.AddItem(crossbow);
                    player.Items.AddItem(spear);
                    player.Items.AddItem(knuckles);
                    player.ItemEquipTable?.EquipItem(crossbow, alwaysEquip: true, playEquipSounds: false);

                    var blob = saveInterface.GetSaveData() as CustomSkillSaveDataBlob;
                    bool hasTobaMatFallback = blob?.MaterialFallbacks != null &&
                                              blob.MaterialFallbacks.Exists(f => string.Equals(f.MaterialId, MAT_TOBA_VISUAL_ID, StringComparison.Ordinal));
                    if (!hasTobaMatFallback)
                        issues.Add($"TobaMaterialFallbacksMissing(mat='{MAT_TOBA_VISUAL_ID}', count={blob?.MaterialFallbacks?.Count ?? -1})");

                    crossbow.dyeColor = DyeColors.Iron;
                    spear.dyeColor = DyeColors.Iron;
                    knuckles.dyeColor = DyeColors.Iron;

                    saveInterface.RestoreSaveData(blob);

                    bool tobaBundleLoaded = ModCompatHelper.FindEnabledMod(ModCompatKeys.GUID_TOME_OF_BATTLE_ADDENDUM, ModCompatKeys.MOD_TOME_OF_BATTLE_ADDENDUM) != null;
                    DaggerfallUnityItem[] allThree = { crossbow, spear, knuckles };
                    for (int i = 0; i != allThree.Length; i++)
                    {
                        DaggerfallUnityItem it = allThree[i];
                        CustomMaterialDefinition restored = CustomMaterialRegistry.GetMaterialForItem(it);
                        if (restored == null || !string.Equals(restored.MaterialId, MAT_TOBA_VISUAL_ID, StringComparison.Ordinal))
                            issues.Add($"TobaRestoreMaterialMismatch(id={it.TemplateIndex}, got='{restored?.MaterialId ?? "null"}')");
                        if (tobaBundleLoaded && it.dyeColor == DyeColors.Iron)
                            issues.Add($"TobaDyeNotResynced(id={it.TemplateIndex}, dye={it.dyeColor})");
                    }

                }
                finally
                {
                    if (prevRight != null)
                        player.ItemEquipTable?.EquipItem(prevRight, alwaysEquip: true, playEquipSounds: false);
                    else
                        player.ItemEquipTable?.UnequipItem(EquipSlots.RightHand);

                    player.Items.RemoveItem(crossbow);
                    player.Items.RemoveItem(spear);
                    player.Items.RemoveItem(knuckles);
                    saveInterface.RestoreSaveData(preBlob);
                    CustomTomeOfBattleAddendumVisualBridge.ClearCache();
                    CustomMaterialRegistry.UnregisterMaterial(MAT_TOBA_VISUAL_ID);
                }
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9K.10-Diag] TOBA Save/Load round-trip failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9K.10 Save/Load round-trip preserves custom materials and resyncs visuals on 1307, 1308, and 1309", ref passed, ref total, failures);
        }
    }
}
