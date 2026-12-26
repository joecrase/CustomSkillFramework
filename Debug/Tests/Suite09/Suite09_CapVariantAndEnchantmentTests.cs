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
                VerifyCapVariantWatchdogAndConsoleCommand(ref passed, ref total, failures);
                VerifyCapArmorTagsAndUccShopPopulation(ref passed, ref total, failures);
                VerifyVanillaAndCapArmorTintColorOverrides(ref passed, ref total, failures);
                VerifyRriItemsInUccTargetedShelves(ref passed, ref total, failures);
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

                        // 3. Simulate LeftShift+Use into Plate (2) and stepping through every Plate variant without snapping back to Leather
                        int plateLimit = CustomMaterialCapCompat.ResolveItemTierVariantLimit(item, ModCompatKeys.CAP_TYPE_PLATE, recIdx);
                        int rawTier = matType == ArmorMaterialTypes.Leather ? ModCompatKeys.CAP_TYPE_LEATHER
                            : ((matType == ArmorMaterialTypes.Chain || matType == ArmorMaterialTypes.Chain2) ? ModCompatKeys.CAP_TYPE_CHAIN : ModCompatKeys.CAP_TYPE_PLATE);
                        int rawTierArrayCount = Mathf.Max(1, CustomMaterialCapCompat.ReadCapVariantArrayCount(rawTier, recIdx));
                        for (int v = 0; v < plateLimit; v++)
                        {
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

                        // 4. Out-of-bounds variant wraps cleanly to 0 without leaving a blank slot
                        item.message = CustomMaterialCapCompat.SetTypeToMessage(0, ModCompatKeys.CAP_TYPE_LEATHER);
                        item.message = CustomMaterialCapCompat.SetVariantToMessage(item.message, 9);
                        CustomMaterialCapCyclingFixBridge.BeforeCapCurrentVariantSet(item, 9);
                        if (CustomMaterialCapCompat.GetVariantFromMessage(item.message) != 0)
                            issues.Add($"OutOfBoundsVariantDidNotWrapToZero(mat={matType}, tpl={capTemplates[t]}, msg={item.message})");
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
                    DaggerfallUnityItem ironCuirass = Suite09_CapCompatTests.CreateMockCapItemForSubtests(ItemGroups.Armor, 1300, 112350, 4201);
                    ironCuirass.nativeMaterialValue = (int)ArmorMaterialTypes.Iron;
                    ironCuirass.PlayerTextureArchive = 249;
                    ironCuirass.message = 24; // Plate, variant 4
                    DaggerfallUnityItem mithrilCuirass = Suite09_CapCompatTests.CreateMockCapItemForSubtests(ItemGroups.Armor, 1300, 112350, 4201);
                    mithrilCuirass.nativeMaterialValue = (int)ArmorMaterialTypes.Mithril;
                    mithrilCuirass.PlayerTextureArchive = 249;
                    mithrilCuirass.message = 24; // Plate, variant 4
                    CustomMaterialCapDynamicSubclassBridge.OnCapInventoryTextureRecordRead(ironCuirass, (int)DyeColors.Chain, 4201);
                    CustomMaterialCapDynamicSubclassBridge.OnCapInventoryTextureRecordRead(mithrilCuirass, (int)DyeColors.Chain, 4201);
                    CustomMaterialCapDynamicSubclassBridge.OnCapInventoryTextureRecordRead(ironCuirass, (int)ironCuirass.dyeColor, 4201);
                    if (ironCuirass.dyeColor != DyeColors.Iron)
                        issues.Add($"IronDyeOverwrittenByMithril(got={ironCuirass.dyeColor}, expected=Iron)");
                    if (mithrilCuirass.dyeColor != DyeColors.Mithril)
                        issues.Add($"MithrilDyeMismatch(got={mithrilCuirass.dyeColor}, expected=Mithril)");
                    if (!CustomMaterialItemTintHelper.HasSeededImageKeyForTest((int)DyeColors.Iron, 112350, 4201, true) ||
                    !CustomMaterialItemTintHelper.HasSeededImageKeyForTest((int)DyeColors.Mithril, 112350, 4201, true))
                    {
                        issues.Add("MissingIsolatedIronOrMithrilCacheKeys");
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
                DaggerfallUnityItem daedricItem = Suite09_CapCompatTests.CreateMockCapItemForSubtests(ItemGroups.Armor, 1300, 112350, 4201);
                daedricItem.nativeMaterialValue = (int)ArmorMaterialTypes.Daedric;
                daedricItem.PlayerTextureArchive = 249;
                daedricItem.legacyMagic = new DaggerfallEnchantment[]
                {
new DaggerfallEnchantment { type = EnchantmentTypes.CastWhenUsed, param = 15 }
                };
                daedricItem.message = CustomMaterialCapCompat.SetTypeToMessage(0, ModCompatKeys.CAP_TYPE_PLATE);
                daedricItem.message = CustomMaterialCapCompat.SetVariantToMessage(daedricItem.message, 4);
                CustomMaterialCapCyclingFixBridge.BeforeCapCurrentVariantSet(daedricItem, 4);
                CustomMaterialCapCyclingFixBridge.AfterCapCurrentVariantSet(daedricItem);
                CustomMaterialCapDynamicSubclassBridge.OnCapInventoryTextureRecordRead(daedricItem, (int)DyeColors.Chain, 4201);
                if (daedricItem.legacyMagic == null || daedricItem.legacyMagic.Length != 1 ||
                daedricItem.legacyMagic[0].type != EnchantmentTypes.CastWhenUsed)
                {
                    issues.Add("LegacyEnchantmentsLostOnVanillaCapVariant");
                }
                if (daedricItem.dyeColor != DyeColors.Daedric)
                    issues.Add($"DaedricDyeLostOnEnchantedVanillaVariant(got={daedricItem.dyeColor}, expected=Daedric)");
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

        private static void VerifyCapVariantWatchdogAndConsoleCommand(
            ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            bool prevInject = CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection;
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_CAP_VANILLA_TOKENS,
                DisplayName = "WatchdogGlass",
                ArmorRating = 14,
                MetalTintColor = "#4CE0A8",
                VisualArmorTypes = new List<string> { "Plate:CAP" }
            });

            try
            {
                // 1. Inactive CAP guard
                CustomMaterialCapCompat.SetTestOverrides(isCapActive: false, textureArchive: 0, universalArmorTypes: false);
                string inactiveMsg = CapVariantWatchdog.HandleConsoleCommand();
                if (inactiveMsg.IndexOf("not active", StringComparison.OrdinalIgnoreCase) < 0)
                    issues.Add($"InactiveCapMessageMismatch(got='{inactiveMsg}')");

                // 2. Active CAP full & filtered diagnostic reports
                CustomMaterialCapCompat.SetTestOverrides(isCapActive: true, textureArchive: 3, universalArmorTypes: true);
                CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection = true;

                string summaryReport = CapVariantWatchdog.HandleConsoleCommand();
                if (summaryReport.IndexOf("1. CAP Runtime Array Counts", StringComparison.Ordinal) < 0 ||
                    summaryReport.IndexOf("2. Per-Material Active Variant Breakdown", StringComparison.Ordinal) >= 0)
                {
                    issues.Add("DefaultSummaryReportShouldOnlyShowTable1");
                }

                string fullReport = CapVariantWatchdog.HandleConsoleCommand("all");
                if (fullReport.IndexOf("1. CAP Runtime Array Counts", StringComparison.Ordinal) < 0 ||
                    fullReport.IndexOf("2. Per-Material Active Variant Breakdown", StringComparison.Ordinal) < 0 ||
                    fullReport.IndexOf("[Vanilla] Mithril", StringComparison.Ordinal) < 0 ||
                    fullReport.IndexOf("[Custom]  WatchdogGlass", StringComparison.Ordinal) < 0)
                {
                    issues.Add("FullWatchdogReportMissingExpectedSections");
                }

                string helmReport = CapVariantWatchdog.HandleConsoleCommand("helm");
                if (helmReport.IndexOf("Helm (1305)", StringComparison.Ordinal) < 0 ||
                    helmReport.IndexOf("2. Per-Material Active Variant Breakdown (Helm (1305))", StringComparison.Ordinal) < 0 ||
                    helmReport.IndexOf("Cuirass (1300)", StringComparison.Ordinal) >= 0)
                {
                    issues.Add("SlotFilterFailedOnHelmReport");
                }
            }
            finally
            {
                CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection = prevInject;
                Cleanup();
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9P.10-Diag] CapVariantWatchdog & csf_cap_variants failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9P.10: CapVariantWatchdog & csf_cap_variants per-material breakdown pass", ref passed, ref total, failures);
        }

        private static void VerifyCapArmorTagsAndUccShopPopulation(
            ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_CAP_VANILLA_TOKENS,
                DisplayName = "TaggedAdamant",
                ArmorRating = 15,
                DamageModifier = 3,
                ToHitModifier = 30,
                EquivalentTier = WeaponMaterialTypes.Adamantium,
                MetalTintColor = "#B47AA8",
                AllowShops = true,
                DropWeight = 1.0f,
                VisualArmorTypes = new List<string> { "Plate:CAP" },
                TargetWeaponTags = new List<string> { "Weapon" },
                TargetArmorTags = new List<string> { "Plate", "Mail", "Brigandine", "Shield" }
            });

            try
            {
                CustomMaterialCapCompat.SetTestOverrides(isCapActive: true, textureArchive: 3, universalArmorTypes: true);
                CustomMaterialDefinition def = CustomMaterialRegistry.GetById(MAT_CAP_VANILLA_TOKENS);

                // 1. Direct tag matching on CAP Cuirass (1300) across Plate vs. Leather/Chain filters
                DaggerfallUnityItem capCuirass = Suite09_CapCompatTests.CreateMockCapItemForSubtests(ItemGroups.Armor, 1300);
                capCuirass.nativeMaterialValue = (int)ArmorMaterialTypes.Iron;
                if (!CustomMaterialLootHook.ItemMatchesTargetTags(capCuirass, def.TargetArmorTags))
                    issues.Add("CapCuirassPlateFailedTargetArmorTags");
                if (!CustomMaterialLootHook.ItemMatchesTargetTags(capCuirass, new List<string> { "Cuirass" }))
                    issues.Add("CapCuirassFailedSlotEnumTag");

                // 2. Targeted UCC shop shelf ("openshop armor TaggedAdamant") must populate body armor + shields
                if (DaggerfallUnity.Instance?.ItemHelper != null)
                {
                    var targetedShelf = new ItemCollection();
                    int added = UccShopTargetedShelfBuilder.TryPopulateTargetedMaterialShelf(
                        targetedShelf,
                        new[] { "armor", "TaggedAdamant" });
                    if (added < 11)
                        issues.Add($"UccTargetedArmorShelfMissingPieces(added={added}, expected>=11)");
                }
            }
            finally
            {
                Cleanup();
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9P.11-Diag] CAP TargetArmorTags & UCC shelf failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9P.11: CAP templates match TargetArmorTags (Plate/Slot) & populate UCC armor shelves", ref passed, ref total, failures);
        }

        private static void VerifyVanillaAndCapArmorTintColorOverrides(
            ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_CAP_VANILLA_TOKENS,
                DisplayName = "SplitTintAdamant",
                ArmorRating = 15,
                MetalTintColor = "#B47AA8",
                VanillaArmorTintColor = "#E6A8DA",
                CapArmorTintColor = "#D998CD",
                VisualArmorTypes = new List<string> { "Plate:CAP" }
            });

            try
            {
                CustomMaterialDefinition def = CustomMaterialRegistry.GetById(MAT_CAP_VANILLA_TOKENS);
                CustomMaterialItemTintHelper.ResolveEffectiveSurfaceTints(def, out Color? baseTint, out _);
                Color? vanillaTint = CustomMaterialItemTintHelper.ResolveVanillaArmorMetalTint(def, baseTint);
                Color? capTint = CustomMaterialItemTintHelper.ResolveCapArmorMetalTint(def, baseTint);

                if (!baseTint.HasValue || !vanillaTint.HasValue || !capTint.HasValue)
                    issues.Add("MissingResolvedTintColors");
                else if (vanillaTint.Value == baseTint.Value || capTint.Value == baseTint.Value || vanillaTint.Value == capTint.Value)
                    issues.Add($"DistinctTintsCollapsed(base={baseTint.Value}, vanilla={vanillaTint.Value}, cap={capTint.Value})");

                // Fallback when VanillaArmorTintColor and CapArmorTintColor are omitted
                def.VanillaArmorTintColor = string.Empty;
                def.CapArmorTintColor = string.Empty;
                Color? fallbackVanilla = CustomMaterialItemTintHelper.ResolveVanillaArmorMetalTint(def, baseTint);
                Color? fallbackCap = CustomMaterialItemTintHelper.ResolveCapArmorMetalTint(def, baseTint);
                if (fallbackVanilla != baseTint || fallbackCap != baseTint)
                    issues.Add("EmptyOverridesDidNotFallbackToMetalTintColor");
            }
            finally
            {
                Cleanup();
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9P.12-Diag] VanillaArmorTintColor & CapArmorTintColor failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9P.12: VanillaArmorTintColor & CapArmorTintColor overrides and fallback pass", ref passed, ref total, failures);
        }

        private static void VerifyRriItemsInUccTargetedShelves(
            ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_CAP_VANILLA_TOKENS,
                DisplayName = "RriShopAdamant",
                ArmorRating = 15,
                DamageModifier = 3,
                ToHitModifier = 30,
                EquivalentTier = WeaponMaterialTypes.Adamantium,
                MetalTintColor = "#B47AA8",
                AllowShops = true,
                DropWeight = 1.0f,
                TargetWeaponTags = new List<string> { "Weapon" },
                TargetArmorTags = new List<string> { "Plate", "Mail", "Brigandine", "Shield" }
            });

            try
            {
                if (DaggerfallUnity.Instance?.ItemHelper != null)
                {
                    var shelf = new ItemCollection();
                    int added = UccShopTargetedShelfBuilder.TryPopulateTargetedMaterialShelf(
                        shelf,
                        new[] { "RriShopAdamant" });

                    bool rriActive = CustomMaterialRriClassifier.IsRoleplayRealismItemsActive();
                    if (rriActive)
                    {
                        bool foundRriArmor = false;
                        bool foundRriWeapon = false;
                        for (int i = 0; i < shelf.Count; i++)
                        {
                            DaggerfallUnityItem it = shelf.GetItem(i);
                            if (it != null && it.TemplateIndex >= 515 && it.TemplateIndex <= 526)
                                foundRriArmor = true;
                            if (it != null && (it.TemplateIndex == 513 || it.TemplateIndex == 514))
                                foundRriWeapon = true;
                        }
                        if (!foundRriArmor)
                            issues.Add("MissingRriArmorInUccTargetedShelf");
                        if (!foundRriWeapon)
                            issues.Add("MissingRriWeaponsInUccTargetedShelf");
                    }
                    else if (added < 28)
                    {
                        issues.Add($"VanillaUccShelfCountTooLow(added={added})");
                    }
                }
            }
            finally
            {
                Cleanup();
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9P.13-Diag] RRI items in UCC targeted shelf failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9P.13: UccShopTargetedShelfBuilder populates RRI Mail/Brigandine armor & weapons", ref passed, ref total, failures);
        }
    }
}
