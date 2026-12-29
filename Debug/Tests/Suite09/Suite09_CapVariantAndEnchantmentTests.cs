using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section <c>9P.6–9P.9</c>: Exhaustive regression coverage for CAP vanilla variant injection
    /// (<see cref="CustomMaterialCapVanillaVariantBridge"/>), <c>UniversalArmorTypes</c> tier/variant
    /// cycling fixes (<see cref="CustomMaterialCapCyclingFixBridge"/>), per-material dye isolation
    /// (<see cref="CustomMaterialCapVisualBridge.EnsureVanillaRecordSeeded"/>), all 8 race/gender
    /// archive mappings (<c>112350..112357</c>), and legacy/custom enchantment persistence across
    /// CAP + injected vanilla variants.
    /// </summary>
    /// <seealso cref="Suite09_CapCompatTests"/>
    /// <seealso cref="CustomMaterialCapVanillaVariantBridge"/>
    /// <seealso cref="CustomMaterialCapCyclingFixBridge"/>
    internal static class Suite09_CapVariantAndEnchantmentTests
    {
        private const string MAT_CAP_VANILLA_TOKENS = "CSF.SelfTest.S09.CapVanillaTokens";
        private const string MAT_CAP_ENCHANTED_GLASS = "CSF.SelfTest.S09.CapEnchantedGlass";

        /// <summary>Executes Section <c>9P.6–9P.9</c> tests.</summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            try
            {
                VerifyAllMaterialsCyclingAndNoMetalLeatherVanillaSlots(ref passed, ref total, failures);
                VerifyPerMaterialDyeIsolationAndRaceArchives(ref passed, ref total, failures);
                VerifyCustomMaterialVanillaTokensAndDyedIsolation(ref passed, ref total, failures);
                VerifyLegacyAndCustomEnchantmentsAcrossCapVariants(ref passed, ref total, failures);
                Suite09_CapWatchdogAndShopTests.Run(ref passed, ref total, failures);
            }
            finally
            {
                Cleanup();
            }
        }


        private static void Cleanup()
        {
            CustomMaterialCapCompat.SetTestOverrides(null, null, null);
            CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection = false;
            CustomMaterialRegistry.UnregisterMaterial(MAT_CAP_VANILLA_TOKENS);
            CustomMaterialRegistry.UnregisterMaterial(MAT_CAP_ENCHANTED_GLASS);
            CustomMaterialItemTintHelper.ClearCache();
        }

        private static void VerifyAllMaterialsCyclingAndNoMetalLeatherVanillaSlots(
            ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            bool prevInject = CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection;
            try
            {
                CustomMaterialCapCompat.SetTestOverrides(isCapActive: true, textureArchive: 3, universalArmorTypes: true);
                CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection = true;

                ArmorMaterialTypes[] allMaterials =
                {
                    ArmorMaterialTypes.Leather,
                    ArmorMaterialTypes.Chain,
                    ArmorMaterialTypes.Iron,
                    ArmorMaterialTypes.Steel,
                    ArmorMaterialTypes.Silver,
                    ArmorMaterialTypes.Elven,
                    ArmorMaterialTypes.Dwarven,
                    ArmorMaterialTypes.Mithril,
                    ArmorMaterialTypes.Adamantium,
                    ArmorMaterialTypes.Ebony,
                    ArmorMaterialTypes.Orcish,
                    ArmorMaterialTypes.Daedric
                };

                int[] capTemplates = { 1300, 1301, 1302, 1303, 1304, 1305, 1306 };

                for (int m = 0; m < allMaterials.Length; m++)
                {
                    ArmorMaterialTypes matType = allMaterials[m];
                    bool isMetal = (int)matType >= (int)ArmorMaterialTypes.Iron;

                    for (int t = 0; t < capTemplates.Length; t++)
                    {
                        DaggerfallUnityItem item = Suite09_CapCompatTests.CreateMockCapItemForSubtests(ItemGroups.Armor, capTemplates[t]);
                        item.nativeMaterialValue = (int)matType;
                        int recIdx = CustomMaterialCapCompat.ResolveCapBaseTextureRecord(item);

                        // 1. Iron+ must NOT inject vanilla Leather silhouettes on tier 0 (Leather)
                        int[] leatherVanilla = CustomMaterialCapVanillaVariantBridge.GetVanillaRecordsForCapItem(
                            item, recIdx, ModCompatKeys.CAP_TYPE_LEATHER);
                        if (isMetal && leatherVanilla.Length != 0)
                            issues.Add($"MetalGotLeatherVanillaSlots(mat={matType}, tpl={capTemplates[t]}, count={leatherVanilla.Length})");
                        if (!isMetal && matType == ArmorMaterialTypes.Leather && leatherVanilla.Length == 0)
                            issues.Add($"LeatherMissingLeatherVanillaSlots(tpl={capTemplates[t]})");

                        // 2. Chain (1) and Plate (2) must always inject their vanilla silhouettes across every material
                        int[] chainVanilla = CustomMaterialCapVanillaVariantBridge.GetVanillaRecordsForCapItem(
                            item, recIdx, ModCompatKeys.CAP_TYPE_CHAIN);
                        int[] plateVanilla = CustomMaterialCapVanillaVariantBridge.GetVanillaRecordsForCapItem(
                            item, recIdx, ModCompatKeys.CAP_TYPE_PLATE);
                        if (chainVanilla.Length == 0 || plateVanilla.Length == 0)
                            issues.Add($"MissingChainOrPlateVanillaSlots(mat={matType}, tpl={capTemplates[t]})");

                        // 3. Simulate LeftShift+Use into Plate (2) and stepping through every valid Plate variant without snapping back to Leather
                        List<int> platePool = CustomMaterialCapVariantIndex.GetValidVariantPoolForItem(item, ModCompatKeys.CAP_TYPE_PLATE, recIdx);
                        int rawTier = matType == ArmorMaterialTypes.Leather ? ModCompatKeys.CAP_TYPE_LEATHER
                            : ((matType == ArmorMaterialTypes.Chain || matType == ArmorMaterialTypes.Chain2) ? ModCompatKeys.CAP_TYPE_CHAIN : ModCompatKeys.CAP_TYPE_PLATE);
                        int rawTierArrayCount = Mathf.Max(1, CustomMaterialCapCompat.ReadCapVariantArrayCount(rawTier, recIdx));
                        for (int pIdx = 0; pIdx < platePool.Count; pIdx++)
                        {
                            int v = platePool[pIdx];
                            item.message = CustomMaterialCapCompat.SetTypeToMessage(0, ModCompatKeys.CAP_TYPE_PLATE);
                            item.message = CustomMaterialCapCompat.SetVariantToMessage(item.message, v);
                            CustomMaterialCapCyclingFixBridge.BeforeCapCurrentVariantSet(item, v);
                            // CAP's base setter only resets type to Leather (0) when v >= rawMat's tier array count
                            if (v >= rawTierArrayCount)
                                item.message = CustomMaterialCapCompat.SetTypeToMessage(item.message, ModCompatKeys.CAP_TYPE_LEATHER);
                            CustomMaterialCapCyclingFixBridge.AfterCapCurrentVariantSet(item);

                            if (CustomMaterialCapCompat.GetTypeFromMessage(item.message) != ModCompatKeys.CAP_TYPE_PLATE ||
                                CustomMaterialCapCompat.GetVariantFromMessage(item.message) != v)
                            {
                                issues.Add($"PlateCyclingSnapBack(mat={matType}, tpl={capTemplates[t]}, var={v}, msg={item.message})");
                                break;
                            }
                        }

                        // 4. Out-of-bounds variant wraps cleanly to pool[0] without leaving a blank slot (without clearing state cache first!)
                        List<int> leatherPool = CustomMaterialCapVariantIndex.GetValidVariantPoolForItem(item, ModCompatKeys.CAP_TYPE_LEATHER, recIdx);
                        int outOfBoundsVar = (leatherPool.Count > 0 ? leatherPool[leatherPool.Count - 1] : 9) + 5;
                        item.message = CustomMaterialCapCompat.SetTypeToMessage(0, ModCompatKeys.CAP_TYPE_LEATHER);
                        item.message = CustomMaterialCapCompat.SetVariantToMessage(item.message, outOfBoundsVar);
                        CustomMaterialCapCyclingFixBridge.BeforeCapCurrentVariantSet(item, outOfBoundsVar);
                        int expectedWrap = leatherPool.Count > 0 ? leatherPool[0] : 0;
                        if (CustomMaterialCapCompat.GetVariantFromMessage(item.message) != expectedWrap)
                            issues.Add($"OutOfBoundsVariantDidNotWrapToZero(mat={matType}, tpl={capTemplates[t]}, outVar={outOfBoundsVar}, got={CustomMaterialCapCompat.GetVariantFromMessage(item.message)}, expected={expectedWrap})");
                    }
                }
            }
            finally
            {
                CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection = prevInject;
                Cleanup();
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9P.6-Diag] All-materials cycling & tier-bound failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9P.6: All 12 vanilla materials x 7 CAP slots x 3 tiers cycle cleanly with zero blank gaps", ref passed, ref total, failures);
        }

        private static void VerifyPerMaterialDyeIsolationAndRaceArchives(
            ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            bool prevInject = CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection;
            try
            {
                CustomMaterialCapCompat.SetTestOverrides(isCapActive: true, textureArchive: 3, universalArmorTypes: true);
                CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection = true;

                // 1. Verify all 8 race/gender archives resolve accurately for ItemHelm (1305) vs body armor (1300)
                int[] playerArchives = { 245, 246, 247, 248, 249, 250, 251, 252 };
                int[] expectedHelmArchives = { 112357, 112355, 112354, 112356, 112353, 112351, 112350, 112352 };
                int[] expectedBodyArchives = { 112354, 112354, 112354, 112354, 112350, 112350, 112350, 112350 };
                for (int i = 0; i < playerArchives.Length; i++)
                {
                    DaggerfallUnityItem helm = Suite09_CapCompatTests.CreateMockCapItemForSubtests(ItemGroups.Armor, 1305);
                    helm.PlayerTextureArchive = playerArchives[i];
                    int resolvedHelm = CustomMaterialCapVisualBridge.ResolveEffectiveCapArchive(helm);
                    if (resolvedHelm != expectedHelmArchives[i])
                        issues.Add($"HelmArchiveMismatch(player={playerArchives[i]}, got={resolvedHelm}, expected={expectedHelmArchives[i]})");
                    DaggerfallUnityItem cuirass = Suite09_CapCompatTests.CreateMockCapItemForSubtests(ItemGroups.Armor, 1300);
                    cuirass.PlayerTextureArchive = playerArchives[i];
                    int resolvedBody = CustomMaterialCapVisualBridge.ResolveEffectiveCapArchive(cuirass);
                    if (resolvedBody != expectedBodyArchives[i])
                        issues.Add($"BodyArchiveMismatch(player={playerArchives[i]}, got={resolvedBody}, expected={expectedBodyArchives[i]})");
                }
                // 2. Verify Mithril (517) and Iron (512) on the same injected vanilla Plate variant keep isolated dyeColors
                if (DaggerfallUnity.Instance?.ItemHelper != null)
                {
                    DaggerfallUnityItem probeCuirass = Suite09_CapCompatTests.CreateMockCapItemForSubtests(ItemGroups.Armor, 1300, 112350, 201);
                    probeCuirass.PlayerTextureArchive = 249;
                    int injectedVar = CustomMaterialCapCompat.ResolveBaseCapOnlyVariantCount(probeCuirass, ModCompatKeys.CAP_TYPE_PLATE, ModCompatKeys.CAP_REC_CUIRASS);
                    int injectedRec = ModCompatKeys.CAP_REC_CUIRASS + 200 + (injectedVar * 1000);
                    int plateMsg = CustomMaterialCapMessageCodec.SetVariantToMessage(
                        CustomMaterialCapMessageCodec.SetTypeToMessage(0, ModCompatKeys.CAP_TYPE_PLATE), injectedVar);

                    DaggerfallUnityItem ironCuirass = Suite09_CapCompatTests.CreateMockCapItemForSubtests(ItemGroups.Armor, 1300, 112350, injectedRec);
                    ironCuirass.nativeMaterialValue = (int)ArmorMaterialTypes.Iron;
                    ironCuirass.PlayerTextureArchive = 249;
                    ironCuirass.message = plateMsg;
                    DaggerfallUnityItem mithrilCuirass = Suite09_CapCompatTests.CreateMockCapItemForSubtests(ItemGroups.Armor, 1300, 112350, injectedRec);
                    mithrilCuirass.nativeMaterialValue = (int)ArmorMaterialTypes.Mithril;
                    mithrilCuirass.PlayerTextureArchive = 249;
                    mithrilCuirass.message = plateMsg;
                    CustomMaterialCapDynamicSubclassBridge.OnCapInventoryTextureRecordRead(ironCuirass, (int)DyeColors.Chain, injectedRec);
                    CustomMaterialCapDynamicSubclassBridge.OnCapInventoryTextureRecordRead(mithrilCuirass, (int)DyeColors.Chain, injectedRec);
                    CustomMaterialCapDynamicSubclassBridge.OnCapInventoryTextureRecordRead(ironCuirass, (int)ironCuirass.dyeColor, injectedRec);
                    if (ironCuirass.dyeColor != DyeColors.Iron)
                        issues.Add($"IronDyeOverwrittenByMithril(got={ironCuirass.dyeColor}, expected=Iron, var={injectedVar}, rec={injectedRec})");
                    if (mithrilCuirass.dyeColor != DyeColors.Mithril)
                        issues.Add($"MithrilDyeMismatch(got={mithrilCuirass.dyeColor}, expected=Mithril, var={injectedVar}, rec={injectedRec})");
                    if (!CustomMaterialItemTintHelper.HasSeededImageKeyForTest((int)DyeColors.Iron, 112350, injectedRec, true) ||
                        !CustomMaterialItemTintHelper.HasSeededImageKeyForTest((int)DyeColors.Mithril, 112350, injectedRec, true))
                    {
                        issues.Add($"MissingIsolatedIronOrMithrilCacheKeys(var={injectedVar}, rec={injectedRec})");
                    }
                }
            }
            finally
            {
                CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection = prevInject;
                Cleanup();
            }
            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9P.7-Diag] Per-material dye isolation & race archive failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9P.7: All 8 race/gender archives & Mithril/Iron per-material dye isolation pass", ref passed, ref total, failures);
        }
        private static void VerifyCustomMaterialVanillaTokensAndDyedIsolation(
            ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            bool prevInject = CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection;
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_CAP_VANILLA_TOKENS,
                DisplayName = "CapVanillaGlass",
                ArmorRating = 14,
                MetalTintColor = "#4CE0A8",
                VisualArmorTypes = new List<string> { "Plate:vanilla:2", "Chain:vanilla:1" }
            });
            try
            {
                CustomMaterialCapCompat.SetTestOverrides(isCapActive: true, textureArchive: 3, universalArmorTypes: true);
                CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection = true;
                CustomMaterialDefinition def = CustomMaterialRegistry.GetById(MAT_CAP_VANILLA_TOKENS);
                DaggerfallUnityItem cuirass = Suite09_CapCompatTests.CreateMockCapItemForSubtests(ItemGroups.Armor, 1300, 112350, 4201);
                cuirass.PlayerTextureArchive = 249;
                List<int> plateVars = CustomMaterialCapCompat.ResolveAllowedCapVariants(cuirass, def, ModCompatKeys.CAP_TYPE_PLATE);
                int baseCapCount = CustomMaterialCapCompat.ResolveBaseCapOnlyVariantCount(cuirass, ModCompatKeys.CAP_TYPE_PLATE, 1);
                if (plateVars.Count != 1 || plateVars[0] < baseCapCount)
                    issues.Add($"VanillaTokenSlotMismatch(count={plateVars.Count}, first={(plateVars.Count > 0 ? plateVars[0] : -1)}, baseCap={baseCapCount})");
                CustomMaterialItemApplier.ApplyDefinitionToItem(cuirass, def);
                int expectedSlot = CustomMaterialItemTintHelper.ResolveCustomDyeSlot(def);
                int actualRec = 1 + 200 + (CustomMaterialCapCompat.GetVariantFromMessage(cuirass.message) * 1000);
                CustomMaterialCapDynamicSubclassBridge.OnCapInventoryTextureRecordRead(cuirass, (int)DyeColors.Chain, actualRec);
                if ((int)cuirass.dyeColor != expectedSlot)
                    issues.Add($"CustomMaterialVanillaSlotDyeMismatch(got={(int)cuirass.dyeColor}, expected={expectedSlot})");

                // Simulate LeftShift+Use switching an initially Leather-seeded custom material into Plate (type=2, var=0 -> rec 201)
                CustomMaterialItemTintHelper.ClearCache();
                cuirass.message = CustomMaterialCapCompat.SetTypeToMessage(0, ModCompatKeys.CAP_TYPE_PLATE);
                cuirass.message = CustomMaterialCapCompat.SetVariantToMessage(cuirass.message, 0);
                CustomMaterialCapDynamicSubclassBridge.OnCapInventoryTextureRecordRead(cuirass, (int)DyeColors.Chain, 201);
                if (CustomMaterialCapCompat.IsCapActive &&
                    !CustomMaterialItemTintHelper.HasSeededImageKeyForTest(expectedSlot, 112350, 201, true))
                {
                    issues.Add($"OnDemandPlateTierSeedingMissing(slot={expectedSlot}, rec=201)");
                }
            }
            finally
            {
                CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection = prevInject;
                Cleanup();
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9P.8-Diag] Custom material :vanilla token & dye isolation failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9P.8: Custom material :vanilla tokens, on-demand Plate seeding & customDyeSlot isolation pass", ref passed, ref total, failures);

        }
        private static void VerifyLegacyAndCustomEnchantmentsAcrossCapVariants(
            ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            bool prevInject = CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection;
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_CAP_ENCHANTED_GLASS,
                DisplayName = "CapEnchantedGlass",
                ArmorRating = 15,
                MetalTintColor = "#4CE0A8",
                WeightMultiplier = 0.50f,
                VisualArmorTypes = new List<string> { "Chain:CAP", "Plate:CAP" }
            });
            try
            {
                CustomMaterialCapCompat.SetTestOverrides(isCapActive: true, textureArchive: 3, universalArmorTypes: true);
                CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection = true;
                // 1. Custom material CAP item with BOTH legacy DFU enchantments and custom enchantments
                CustomMaterialDefinition def = CustomMaterialRegistry.GetById(MAT_CAP_ENCHANTED_GLASS);
                DaggerfallUnityItem customItem = Suite09_CapCompatTests.CreateMockCapItemForSubtests(ItemGroups.Armor, 1300, 112350, 4201);
                customItem.PlayerTextureArchive = 249;
                CustomMaterialItemApplier.ApplyDefinitionToItem(customItem, def);
                customItem.legacyMagic = new DaggerfallEnchantment[]
                {
new DaggerfallEnchantment { type = EnchantmentTypes.StrengthensArmor, param = 10 },
new DaggerfallEnchantment { type = EnchantmentTypes.ExtraSpellPts, param = 0 }
                };
                customItem.customMagic = new CustomEnchantment[]
                {
new CustomEnchantment { EffectKey = "CSF.SelfTest.EnchantCap", CustomParam = "Tier=2" }
                };
                // Cycle tier (Plate -> Chain) and variant (0 -> 4) while enchanted
                customItem.message = CustomMaterialCapCompat.SetTypeToMessage(customItem.message, ModCompatKeys.CAP_TYPE_CHAIN);
                customItem.message = CustomMaterialCapCompat.SetVariantToMessage(customItem.message, 4);
                CustomMaterialCapCompat.EnforceCapCyclingBoundaries(customItem, def);
                CustomMaterialCapCompat.ApplyCapItemSetup(customItem, def);
                int expectedCustomDye = CustomMaterialItemTintHelper.ResolveCustomDyeSlot(def);
                CustomMaterialCapDynamicSubclassBridge.OnCapInventoryTextureRecordRead(customItem, (int)DyeColors.Chain, 4101);
                if (customItem.legacyMagic == null || customItem.legacyMagic.Length != 2 ||
                customItem.legacyMagic[0].type != EnchantmentTypes.StrengthensArmor)
                {
                    issues.Add("LegacyEnchantmentsLostOnCustomCapCycling");
                }
                if (!customItem.HasCustomEnchantments || customItem.customMagic.Length != 1)
                    issues.Add("CustomEnchantmentsLostOnCustomCapCycling");
                if ((int)customItem.dyeColor != expectedCustomDye)
                    issues.Add($"CustomDyeLostOnEnchantedCapItem(got={(int)customItem.dyeColor}, expected={expectedCustomDye})");
                // 2. Vanilla Daedric CAP item with legacy enchantments cycled onto an injected vanilla Plate variant
                DaggerfallUnityItem daedricItem = Suite09_CapCompatTests.CreateMockCapItemForSubtests(ItemGroups.Armor, 1300, 112350, 201);
                daedricItem.nativeMaterialValue = (int)ArmorMaterialTypes.Daedric;
                daedricItem.PlayerTextureArchive = 249;
                int injectedVar = CustomMaterialCapCompat.ResolveBaseCapOnlyVariantCount(daedricItem, ModCompatKeys.CAP_TYPE_PLATE, ModCompatKeys.CAP_REC_CUIRASS);
                int injectedRec = ModCompatKeys.CAP_REC_CUIRASS + 200 + (injectedVar * 1000);
                daedricItem.legacyMagic = new DaggerfallEnchantment[]
                {
                    new DaggerfallEnchantment { type = EnchantmentTypes.CastWhenUsed, param = 15 }
                };
                daedricItem.message = CustomMaterialCapCompat.SetTypeToMessage(0, ModCompatKeys.CAP_TYPE_PLATE);
                daedricItem.message = CustomMaterialCapCompat.SetVariantToMessage(daedricItem.message, injectedVar);
                CustomMaterialCapCyclingFixBridge.BeforeCapCurrentVariantSet(daedricItem, injectedVar);
                CustomMaterialCapCyclingFixBridge.AfterCapCurrentVariantSet(daedricItem);
                CustomMaterialCapDynamicSubclassBridge.OnCapInventoryTextureRecordRead(daedricItem, (int)DyeColors.Chain, injectedRec);
                if (daedricItem.legacyMagic == null || daedricItem.legacyMagic.Length != 1 ||
                    daedricItem.legacyMagic[0].type != EnchantmentTypes.CastWhenUsed)
                {
                    issues.Add("LegacyEnchantmentsLostOnVanillaCapVariant");
                }
                if (daedricItem.dyeColor != DyeColors.Daedric)
                    issues.Add($"DaedricDyeLostOnEnchantedVanillaVariant(got={daedricItem.dyeColor}, expected=Daedric, var={injectedVar}, rec={injectedRec})");
            }
            finally
            {
                CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection = prevInject;
                Cleanup();
            }
            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9P.9-Diag] Enchanted CAP + vanilla variant failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9P.9: Legacy & custom enchantments + custom/vanilla dyes persist across CAP cycling", ref passed, ref total, failures);
        }
    }
}
