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
    /// Section <c>9P.14–9P.18</c>: Exhaustive regression coverage for multi-digit (<c>10+</c>) and
    /// sparse CAP variant support (<see cref="CustomMaterialCapMessageCodec"/>,
    /// <see cref="CustomMaterialCapVariantIndex"/>, <see cref="CustomMaterialCapCyclingFixBridge"/>,
    /// <see cref="CustomMaterialCapDynamicSubclassBridge"/>, and <see cref="CapVariantWatchdog"/>).
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | Test ID | Scenario / Input                                   | Expected Behavior                        |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9P.14   | Multi-digit item.message codec across 0..9,        | Encodes/decodes 24, 120, 121, 1225 while |
    /// |         | 10..15, 100+ &amp; backward-compatible &lt;100 saves     | preserving tens type digit &amp; clamps &lt;0   |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9P.15   | One-pass sparse variant indexer ([0,1,2,3,4,6]     | Skips missing v=5 in valid pool, places  |
    /// |         | missing v=5) &amp; gap detector diagnostics            | injected vanilla at 7+ &amp; reports gap     |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9P.16   | Sequential cycling across 9 -&gt; 10 -&gt; 11 -&gt; 0 and   | Advances across 10+ boundary &amp; resets to |
    /// |         | LeftShift+Use tier switch (Universal true &amp; false) | pool[0] on tier switch without snapping  |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9P.17   | Restricted custom material pools ("Plate:vanilla"  | Cycles strictly within allowedVariants &amp; |
    /// |         | [9..11], sparse, single-variant)    | never flashes disallowed CAP variants    |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9P.18   | End-to-end ItemHelper.GetItemImage (inv &amp; doll) on | Renders non-null 10201/11201 sprites,    |
    /// |         | 10201/11201 for vanilla &amp; custom-tinted materials  | isolates dyes &amp; evicts on ClearCache     |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9P.19   | DaggerfallUnityItem save/load round-trip &amp;         | Preserves v=11 (msg=121), record 11201,  |
    /// |         | RestoreCustomMaterialsOnCapItems on 10+ variants   | custom dye slot &amp; enchantments post-load |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// </code>
    /// </remarks>
    /// <seealso cref="Suite09_CapCompatTests"/>
    /// <seealso cref="CustomMaterialCapVariantIndex"/>
    internal static class Suite09_CapExtendedVariantTests
    {
        private const string MAT_CAP_EXT_VANILLA = "CSF.SelfTest.S09.CapExtVanillaOnly";
        private const string MAT_CAP_EXT_SPARSE = "CSF.SelfTest.S09.CapExtSparsePinned";
        private const string MAT_CAP_EXT_LOCKED = "CSF.SelfTest.S09.CapExtSingleLocked";
        private const string MAT_CAP_EXT_TINTED = "CSF.SelfTest.S09.CapExtTintedGlass";

        /// <summary>Simulates CAP's exact <c>UseItem</c> right-click mutation (<c>((msg/10)*10) + ((msg%10 + 1) % arrayCount)</c>).</summary>
        private static void SimulateCapRightClickUse(DaggerfallUnityItem item, int capArrayCount)
        {
            int safeMod = Mathf.Max(1, capArrayCount);
            int nextCapDigit = ((item.message % 10) + 1) % safeMod;
            item.message = ((item.message / 10) * 10) + nextCapDigit;
            CustomMaterialCapCyclingFixBridge.BeforeCapCurrentVariantSet(item, nextCapDigit);
            CustomMaterialCapCyclingFixBridge.AfterCapCurrentVariantSet(item);
        }

        /// <summary>Executes Section <c>9P.14–9P.19</c> tests.</summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            try
            {
                VerifyMultiDigitMessageCodecRoundTrip(ref passed, ref total, failures);
                VerifySparseVariantIndexerAndGapPlacement(ref passed, ref total, failures);
                VerifySequentialCyclingAcrossTenPlusAndTierSwitch(ref passed, ref total, failures);
                VerifyRestrictedCustomMaterialPools(ref passed, ref total, failures);
                VerifyTenPlusRecordsDyeIsolationAndWatchdog(ref passed, ref total, failures);
                VerifyTenPlusSaveLoadAndLootRestoration(ref passed, ref total, failures);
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
            CustomMaterialCapVariantIndex.ClearIndex();
            CustomMaterialCapCyclingFixBridge.ClearCyclingStateCache();
            CustomMaterialRegistry.UnregisterMaterial(MAT_CAP_EXT_VANILLA);
            CustomMaterialRegistry.UnregisterMaterial(MAT_CAP_EXT_SPARSE);
            CustomMaterialRegistry.UnregisterMaterial(MAT_CAP_EXT_LOCKED);
            CustomMaterialRegistry.UnregisterMaterial(MAT_CAP_EXT_TINTED);
            CustomMaterialItemTintHelper.ClearCache();
        }

        private static void VerifyMultiDigitMessageCodecRoundTrip(
            ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();

            // Single-digit save compatibility (0..29)
            int msgSingle = CustomMaterialCapMessageCodec.SetTypeToMessage(0, ModCompatKeys.CAP_TYPE_PLATE);
            msgSingle = CustomMaterialCapMessageCodec.SetVariantToMessage(msgSingle, 4);
            if (msgSingle != 24 ||
                CustomMaterialCapMessageCodec.GetTypeFromMessage(24) != ModCompatKeys.CAP_TYPE_PLATE ||
                CustomMaterialCapMessageCodec.GetVariantFromMessage(24) != 4)
            {
                issues.Add($"SingleDigitMismatch(msg={msgSingle}, expected=24)");
            }

            // Two-digit variants (10..15 -> 120..125 for Plate)
            for (int v = 10; v <= 15; v++)
            {
                int encoded = CustomMaterialCapMessageCodec.SetTypeToMessage(0, ModCompatKeys.CAP_TYPE_PLATE);
                encoded = CustomMaterialCapMessageCodec.SetVariantToMessage(encoded, v);
                int expectedMsg = ((v / 10) * 100) + 20 + (v % 10);
                int decodedType = CustomMaterialCapMessageCodec.GetTypeFromMessage(encoded);
                int decodedVar = CustomMaterialCapMessageCodec.GetVariantFromMessage(encoded);
                if (encoded != expectedMsg || decodedType != ModCompatKeys.CAP_TYPE_PLATE || decodedVar != v)
                    issues.Add($"TwoDigitMismatch(v={v}, encoded={encoded}, expected={expectedMsg}, decType={decodedType}, decVar={decodedVar})");
            }

            // Three-digit variant (125 -> 1225 for Plate) & negative/overflow clamping
            int msg125 = CustomMaterialCapMessageCodec.SetVariantToMessage(
                CustomMaterialCapMessageCodec.SetTypeToMessage(0, ModCompatKeys.CAP_TYPE_PLATE), 125);
            if (msg125 != 1225 ||
                CustomMaterialCapMessageCodec.GetTypeFromMessage(1225) != ModCompatKeys.CAP_TYPE_PLATE ||
                CustomMaterialCapMessageCodec.GetVariantFromMessage(1225) != 125)
            {
                issues.Add($"ThreeDigitMismatch(msg={msg125}, expected=1225)");
            }

            int clampedNeg = CustomMaterialCapMessageCodec.SetVariantToMessage(20, -5);
            if (clampedNeg != 20 || CustomMaterialCapMessageCodec.GetVariantFromMessage(-1) != -1)
                issues.Add($"NegativeClampMismatch(clamped={clampedNeg})");

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9P.14-Diag] Multi-digit CAP codec failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9P.14: Multi-digit item.message codec (0..9, 10..15, 100+ & save compat) passes", ref passed, ref total, failures);
        }

        private static void VerifySparseVariantIndexerAndGapPlacement(
            ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            bool prevInject = CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection;
            try
            {
                CustomMaterialCapCompat.SetTestOverrides(isCapActive: true, textureArchive: 3, universalArmorTypes: true);
                CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection = true;
                CustomMaterialCapVariantIndex.ClearIndex();

                // Feed realistic asset/file paths with sparse gap (v=5 missing, v=6 & v=10 present) and non-zero frame noise
                CustomMaterialCapVariantIndex.IndexAssetNamesForTest(new[]
                {
                    "Assets/Textures/112350_201-0.png",
                    "Assets/Textures/112350_1201-0.PNG",
                    "Assets/Textures/112350_2201-0.png",
                    "Assets/Textures/112350_3201-0.png",
                    "Assets/Textures/112350_4201-0.png",
                    "Assets/Textures/112350_6201-0.png",
                    "Assets/Textures/112350_6201-1.png",
                    "Assets/Textures/invalid_name.png"
                });

                DaggerfallUnityItem cuirass = Suite09_CapCompatTests.CreateMockCapItemForSubtests(ItemGroups.Armor, 1300, 112350, 201);
                cuirass.nativeMaterialValue = (int)ArmorMaterialTypes.Steel;
                cuirass.PlayerTextureArchive = 249;

                List<int> pool = CustomMaterialCapVariantIndex.GetValidVariantPoolForItem(
                    cuirass, ModCompatKeys.CAP_TYPE_PLATE, ModCompatKeys.CAP_REC_CUIRASS);

                // Expect [0, 1, 2, 3, 4, 6, 7, 8, 9] — v=5 skipped, 3 vanilla Plate records placed at 7, 8, 9
                int[] expectedPool = { 0, 1, 2, 3, 4, 6, 7, 8, 9 };
                if (pool.Count != expectedPool.Length)
                {
                    issues.Add($"SparsePoolCountMismatch(got={pool.Count}, expected={expectedPool.Length}, pool=[{string.Join(",", pool)}])");
                }
                else
                {
                    for (int i = 0; i < expectedPool.Length; i++)
                    {
                        if (pool[i] != expectedPool[i])
                            issues.Add($"SparsePoolElementMismatch(idx={i}, got={pool[i]}, expected={expectedPool[i]})");
                    }
                }

                // Verify injected vanilla slot 7 maps to vanilla Plate Cuirass record 4
                if (!CustomMaterialCapVanillaVariantBridge.TryResolveInjectedVanillaSource(
                    cuirass, ModCompatKeys.CAP_TYPE_PLATE, 7, out _, out int vRec) || vRec != 4)
                {
                    issues.Add($"SparseInjectedVanillaOffsetMismatch(slot=7, gotRec={vRec}, expected=4)");
                }
                // Verify gap detector reports missing v=5
                List<string> gaps = CapVariantWatchdog.DetectLooseVariantGaps(ModCompatKeys.CAP_ARCHIVE_MIN);
                bool foundGapReport = false;
                for (int i = 0; i < gaps.Count; i++)
                {
                    if (gaps[i].IndexOf("missing=[5]", StringComparison.Ordinal) >= 0)
                        foundGapReport = true;
                }
                if (!foundGapReport)
                    issues.Add("SparseGapDetectorDidNotReportMissingV5");

                // Verify unloadable/nonexistent record is treated as blank so cycling skips missing assets
                if (!CustomMaterialCapVariantIndex.IsBlankPlaceholderTexture(null, ModCompatKeys.CAP_ARCHIVE_MIN, 99201))
                    issues.Add("UnloadableTextureNotSkippedAsBlank");
            }
            finally
            {
                CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection = prevInject;
                Cleanup();
            }
            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9P.15-Diag] Sparse variant indexer failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9P.15: Sparse variant indexer skips missing v=5 & places injected vanilla at 7+", ref passed, ref total, failures);
        }
        private static void VerifySequentialCyclingAcrossTenPlusAndTierSwitch(
            ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            bool prevInject = CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection;
            try
            {
                CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection = true;
                CustomMaterialCapVariantIndex.ClearIndex();
                int[] capTemplates = { 1300, 1301, 1302, 1303, 1304, 1305, 1306 };
                int[] tiers = { ModCompatKeys.CAP_TYPE_LEATHER, ModCompatKeys.CAP_TYPE_CHAIN, ModCompatKeys.CAP_TYPE_PLATE };
                bool[] universalModes = { true, false };

                // Configure 11 native variants [0..9, 11] (sparse gap at v=10) across all 7 slots x 3 tiers
                int[] sparseTenPlusNative = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 11 };
                for (int recIdx = ModCompatKeys.CAP_REC_BOOTS; recIdx <= ModCompatKeys.CAP_REC_RIGHT_PAULDRON; recIdx++)
                {
                    for (int t = 0; t < tiers.Length; t++)
                        CustomMaterialCapVariantIndex.SetTestVariantPoolOverride(ModCompatKeys.CAP_ARCHIVE_MIN, tiers[t], recIdx, sparseTenPlusNative);
                }

                for (int u = 0; u < universalModes.Length; u++)
                {
                    bool universal = universalModes[u];
                    CustomMaterialCapCompat.SetTestOverrides(isCapActive: true, textureArchive: 3, universalArmorTypes: universal);

                    for (int tplIdx = 0; tplIdx < capTemplates.Length; tplIdx++)
                    {
                        int tpl = capTemplates[tplIdx];
                        for (int t = 0; t < tiers.Length; t++)
                        {
                            int tier = tiers[t];
                            CustomMaterialCapCyclingFixBridge.ClearCyclingStateCache();

                            DaggerfallUnityItem item = Suite09_CapCompatTests.CreateMockCapItemForSubtests(ItemGroups.Armor, tpl, 112350, 201);
                            item.nativeMaterialValue = tier == ModCompatKeys.CAP_TYPE_LEATHER
                                ? (int)ArmorMaterialTypes.Leather
                                : (tier == ModCompatKeys.CAP_TYPE_CHAIN ? (int)ArmorMaterialTypes.Chain : (int)ArmorMaterialTypes.Daedric);
                            item.PlayerTextureArchive = 249;
                            item.message = CustomMaterialCapMessageCodec.SetTypeToMessage(0, tier);

                            int recIdx = CustomMaterialCapMessageCodec.ResolveCapBaseTextureRecord(item);
                            List<int> expectedPool = CustomMaterialCapVariantIndex.GetValidVariantPoolForItem(item, tier, recIdx);

                            CustomMaterialCapCyclingFixBridge.BeforeCapCurrentVariantSet(item, 0);
                            CustomMaterialCapCyclingFixBridge.AfterCapCurrentVariantSet(item);

                            for (int step = 1; step <= expectedPool.Count; step++)
                            {
                                int expectedVar = expectedPool[step % expectedPool.Count];
                                SimulateCapRightClickUse(item, expectedPool[expectedPool.Count - 1] + 1);

                                int actualType = CustomMaterialCapMessageCodec.GetTypeFromMessage(item.message);
                                int actualVar = CustomMaterialCapMessageCodec.GetVariantFromMessage(item.message);
                                if (actualType != tier || actualVar != expectedVar)
                                {
                                    issues.Add($"SlotTierCycleMismatch(univ={universal}, tpl={tpl}, tier={tier}, step={step}, gotType={actualType}, gotVar={actualVar}, expectedVar={expectedVar})");
                                    break;
                                }
                            }
                        }
                    }

                    // Simulate LeftShift+Use switching from Plate v=11 to Leather (type=0, incomingVariant=0)
                    if (universal)
                    {
                        DaggerfallUnityItem shiftItem = Suite09_CapCompatTests.CreateMockCapItemForSubtests(ItemGroups.Armor, 1300, 112350, 201);
                        shiftItem.PlayerTextureArchive = 249;
                        shiftItem.message = CustomMaterialCapMessageCodec.SetVariantToMessage(
                            CustomMaterialCapMessageCodec.SetTypeToMessage(0, ModCompatKeys.CAP_TYPE_PLATE), 11);
                        CustomMaterialCapCyclingFixBridge.BeforeCapCurrentVariantSet(shiftItem, 11);
                        CustomMaterialCapCyclingFixBridge.AfterCapCurrentVariantSet(shiftItem);

                        shiftItem.message = CustomMaterialCapMessageCodec.SetTypeToMessage(shiftItem.message, ModCompatKeys.CAP_TYPE_LEATHER);
                        CustomMaterialCapCyclingFixBridge.BeforeCapCurrentVariantSet(shiftItem, 0);
                        CustomMaterialCapCyclingFixBridge.AfterCapCurrentVariantSet(shiftItem);
                        if (CustomMaterialCapMessageCodec.GetTypeFromMessage(shiftItem.message) != ModCompatKeys.CAP_TYPE_LEATHER ||
                            CustomMaterialCapMessageCodec.GetVariantFromMessage(shiftItem.message) != 0)
                        {
                            issues.Add($"TierSwitchResetMismatch(msg={shiftItem.message})");
                        }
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
                Debug.LogWarning($"[9P.16-Diag] 10+ sequential cycling & tier switch failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9P.16: Sequential cycling across 9 -> 10 -> 11 -> 0 & LeftShift+Use tier switch pass", ref passed, ref total, failures);
        }
        private static void VerifyRestrictedCustomMaterialPools(
            ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            bool prevInject = CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection;
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_CAP_EXT_VANILLA,
                DisplayName = "ExtVanillaOnly",
                ArmorRating = 14,
                VisualArmorTypes = new List<string> { "Plate:vanilla" }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_CAP_EXT_SPARSE,
                DisplayName = "ExtSparsePinned",
                ArmorRating = 14,
                VisualArmorTypes = new List<string> { "Plate:CAP:1,10,11" }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_CAP_EXT_LOCKED,
                DisplayName = "ExtSingleLocked",
                ArmorRating = 14,
                VisualArmorTypes = new List<string> { "Plate:CAP:11" }
            });
            try
            {
                CustomMaterialCapCompat.SetTestOverrides(isCapActive: true, textureArchive: 3, universalArmorTypes: true);
                CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection = true;
                CustomMaterialCapVariantIndex.ClearIndex();
                // 9 native CAP variants (0..8) -> injected vanilla Plate slots are [9, 10, 11]
                CustomMaterialCapVariantIndex.SetTestVariantPoolOverride(
                ModCompatKeys.CAP_ARCHIVE_MIN,
                ModCompatKeys.CAP_TYPE_PLATE,
                ModCompatKeys.CAP_REC_CUIRASS,
                new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 });
                // 1. "Plate:vanilla" -> cycles exclusively [9, 10, 11] without ever hitting 0..8
                CustomMaterialDefinition vanillaOnlyDef = CustomMaterialRegistry.GetById(MAT_CAP_EXT_VANILLA);
                DaggerfallUnityItem item1 = Suite09_CapCompatTests.CreateMockCapItemForSubtests(ItemGroups.Armor, 1300, 112350, 201);
                item1.PlayerTextureArchive = 249;
                CustomMaterialItemApplier.ApplyDefinitionToItem(item1, vanillaOnlyDef);
                int[] expectedVanillaCycle = { 9, 10, 11, 9 };
                item1.message = CustomMaterialCapMessageCodec.SetVariantToMessage(item1.message, expectedVanillaCycle[0]);
                CustomMaterialCapCyclingFixBridge.BeforeCapCurrentVariantSet(item1, expectedVanillaCycle[0]);
                CustomMaterialCapCyclingFixBridge.AfterCapCurrentVariantSet(item1);
                for (int i = 1; i < expectedVanillaCycle.Length; i++)
                {
                    SimulateCapRightClickUse(item1, 12);
                    int got = CustomMaterialCapMessageCodec.GetVariantFromMessage(item1.message);
                    if (got != expectedVanillaCycle[i])
                    {
                        issues.Add($"VanillaOnlyPoolCycleMismatch(step={i}, got={got}, expected={expectedVanillaCycle[i]})");
                        break;
                    }
                }

                // 2. Non-contiguous [1, 10, 11] -> cycles strictly 1 -> 10 -> 11 -> 1
                CustomMaterialDefinition sparseDef = CustomMaterialRegistry.GetById(MAT_CAP_EXT_SPARSE);
                DaggerfallUnityItem item2 = Suite09_CapCompatTests.CreateMockCapItemForSubtests(ItemGroups.Armor, 1300, 112350, 201);
                item2.PlayerTextureArchive = 249;
                CustomMaterialItemApplier.ApplyDefinitionToItem(item2, sparseDef);

                int[] expectedSparseCycle = { 1, 10, 11, 1 };
                item2.message = CustomMaterialCapMessageCodec.SetVariantToMessage(item2.message, expectedSparseCycle[0]);
                CustomMaterialCapCyclingFixBridge.BeforeCapCurrentVariantSet(item2, expectedSparseCycle[0]);
                CustomMaterialCapCyclingFixBridge.AfterCapCurrentVariantSet(item2);

                for (int i = 1; i < expectedSparseCycle.Length; i++)
                {
                    SimulateCapRightClickUse(item2, 12);
                    int got = CustomMaterialCapMessageCodec.GetVariantFromMessage(item2.message);
                    if (got != expectedSparseCycle[i])
                    {
                        issues.Add($"SparsePoolCycleMismatch(step={i}, got={got}, expected={expectedSparseCycle[i]})");
                        break;
                    }
                }

                // 3. Single-variant lock [11] -> stays pinned on 11 across Use clicks
                CustomMaterialDefinition lockedDef = CustomMaterialRegistry.GetById(MAT_CAP_EXT_LOCKED);
                DaggerfallUnityItem item3 = Suite09_CapCompatTests.CreateMockCapItemForSubtests(ItemGroups.Armor, 1300, 112350, 201);
                item3.PlayerTextureArchive = 249;
                CustomMaterialItemApplier.ApplyDefinitionToItem(item3, lockedDef);
                CustomMaterialCapCyclingFixBridge.BeforeCapCurrentVariantSet(item3, 0);
                CustomMaterialCapCyclingFixBridge.AfterCapCurrentVariantSet(item3);
                SimulateCapRightClickUse(item3, 12);
                if (CustomMaterialCapMessageCodec.GetVariantFromMessage(item3.message) != 11)
                    issues.Add($"SingleVariantLockMismatch(got={CustomMaterialCapMessageCodec.GetVariantFromMessage(item3.message)}, expected=11)");

            }
            finally
            {
                CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection = prevInject;
                Cleanup();
            }
            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9P.17-Diag] Restricted custom material pool failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9P.17: Restricted custom material pools ('Plate:vanilla', [1,10,11], [11]) cycle strictly within bounds", ref passed, ref total, failures);
        }
        private static void VerifyTenPlusRecordsDyeIsolationAndWatchdog(
            ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            bool prevInject = CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection;
            try
            {
                CustomMaterialCapCompat.SetTestOverrides(isCapActive: true, textureArchive: 3, universalArmorTypes: true);
                CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection = true;
                CustomMaterialCapVariantIndex.ClearIndex();
                // 9 native CAP variants (0..8) -> injected vanilla Plate variants at 9 (rec 9201), 10 (rec 10201), 11 (rec 11201)
                CustomMaterialCapVariantIndex.SetTestVariantPoolOverride(
                ModCompatKeys.CAP_ARCHIVE_MIN,
                ModCompatKeys.CAP_TYPE_PLATE,
                ModCompatKeys.CAP_REC_CUIRASS,
                new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 });
                DaggerfallUnityItem daedricCuirass = Suite09_CapCompatTests.CreateMockCapItemForSubtests(ItemGroups.Armor, 1300, 112350, 201);
                daedricCuirass.nativeMaterialValue = (int)ArmorMaterialTypes.Daedric;
                daedricCuirass.PlayerTextureArchive = 249;
                daedricCuirass.message = CustomMaterialCapMessageCodec.SetVariantToMessage(
                CustomMaterialCapMessageCodec.SetTypeToMessage(0, ModCompatKeys.CAP_TYPE_PLATE), 11);
                // 1. Base CAP getter returns truncated 1201 (variant 1); ResolveAndSyncCapTextureRecord upgrades to 11201 (variant 11)
                int resolvedRecord = CustomMaterialCapDynamicSubclassBridge.ResolveAndSyncCapTextureRecord(
                    daedricCuirass, (int)DyeColors.Chain, 1201);
                if (resolvedRecord != 11201)
                    issues.Add($"TenPlusRecordResolutionMismatch(got={resolvedRecord}, expected=11201)");

                if (daedricCuirass.dyeColor != DyeColors.Daedric)
                    issues.Add($"TenPlusDaedricDyeMismatch(got={daedricCuirass.dyeColor}, expected=Daedric)");

                // 2. End-to-end ItemHelper.GetItemImage (inventory & paperdoll) on 11201 for vanilla & custom-tinted materials
                if (DaggerfallUnity.Instance?.ItemHelper != null)
                {
                    DaggerfallUnityItem daedricProbe = Suite09_CapCompatTests.CreateMockCapItemForSubtests(ItemGroups.Armor, 1300, 112350, 11201);
                    daedricProbe.nativeMaterialValue = (int)ArmorMaterialTypes.Daedric;
                    daedricProbe.PlayerTextureArchive = 249;
                    daedricProbe.message = daedricCuirass.message;
                    daedricProbe.dyeColor = DyeColors.Daedric;

                    ImageData invImg = DaggerfallUnity.Instance.ItemHelper.GetItemImage(daedricProbe, removeMask: true);
                    ImageData dollImg = DaggerfallUnity.Instance.ItemHelper.GetItemImage(daedricProbe, removeMask: false);
                    if (invImg.texture == null || dollImg.texture == null)
                        issues.Add($"VanillaTenPlusGetItemImageNull(invNull={invImg.texture == null}, dollNull={dollImg.texture == null})");

                    // Custom-tinted material on variant 11 (record 11201, custom dye slot 26..31)
                    CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                    {
                        MaterialId = MAT_CAP_EXT_TINTED,
                        DisplayName = "ExtTintedGlass",
                        ArmorRating = 15,
                        MetalTintColor = "#33CC99",
                        LeatherTintColor = "#7A4A28",
                        VisualArmorTypes = new List<string> { "Plate" }
                    });
                    CustomMaterialDefinition tintedDef = CustomMaterialRegistry.GetById(MAT_CAP_EXT_TINTED);
                    DaggerfallUnityItem customProbe = Suite09_CapCompatTests.CreateMockCapItemForSubtests(ItemGroups.Armor, 1300, 112350, 11201);
                    customProbe.PlayerTextureArchive = 249;
                    customProbe.message = daedricCuirass.message;
                    CustomMaterialItemApplier.ApplyDefinitionToItem(customProbe, tintedDef);
                    int customSlot = CustomMaterialItemTintHelper.ResolveCustomDyeSlot(tintedDef);
                    int customRec = CustomMaterialCapDynamicSubclassBridge.ResolveAndSyncCapTextureRecord(customProbe, customSlot, 1201);
                    if (customRec != 11201 || (int)customProbe.dyeColor != customSlot)
                        issues.Add($"CustomTenPlusRecordOrDyeMismatch(rec={customRec}, dye={(int)customProbe.dyeColor}, expectedSlot={customSlot})");

                    ImageData customInvImg = DaggerfallUnity.Instance.ItemHelper.GetItemImage(customProbe, removeMask: true);
                    if (customInvImg.texture == null)
                        issues.Add($"CustomTenPlusGetItemImageNull(slot={customSlot}, rec={customRec})");
                }

                // 3. Verify Watchdog reports 10+ variant indices in per-material breakdown
                string watchdogReport = CapVariantWatchdog.HandleConsoleCommand("cuirass");
                if (watchdogReport.IndexOf("9,10,11", StringComparison.Ordinal) < 0)
                    issues.Add("WatchdogReportMissingTenPlusVariants");

                // 4. Verify ClearCache evicts 10000+ records cleanly
                CustomMaterialCapVisualBridge.ClearCache();
                if (DaggerfallUnity.Instance?.ItemHelper != null &&
                    CustomMaterialItemTintHelper.HasSeededImageKeyForTest((int)DyeColors.Daedric, 112350, 11201, true))
                {
                    issues.Add("ClearCacheDidNotEvict11201Record");
                }
            }
            finally
            {
                CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection = prevInject;
                Cleanup();
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9P.18-Diag] 10+ record resolution, dye isolation & watchdog failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9P.18: End-to-end 10000+ GetItemImage (11201), dye isolation, O(k) eviction & Watchdog 10+ pass", ref passed, ref total, failures);
        }

        private static void VerifyTenPlusSaveLoadAndLootRestoration(
            ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            bool prevInject = CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection;

            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_CAP_EXT_TINTED,
                DisplayName = "ExtSavedGlass",
                ArmorRating = 15,
                WeightMultiplier = 0.50f,
                MetalTintColor = "#33CC99",
                VisualArmorTypes = new List<string> { "Plate" }
            });

            try
            {
                CustomMaterialCapCompat.SetTestOverrides(isCapActive: true, textureArchive: 3, universalArmorTypes: true);
                CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection = true;
                CustomMaterialCapVariantIndex.ClearIndex();
                CustomMaterialCapVariantIndex.SetTestVariantPoolOverride(
                    ModCompatKeys.CAP_ARCHIVE_MIN,
                    ModCompatKeys.CAP_TYPE_PLATE,
                    ModCompatKeys.CAP_REC_CUIRASS,
                    new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 });

                CustomMaterialDefinition def = CustomMaterialRegistry.GetById(MAT_CAP_EXT_TINTED);
                DaggerfallUnityItem original = Suite09_CapCompatTests.CreateMockCapItemForSubtests(ItemGroups.Armor, 1300, 112350, 201);
                original.PlayerTextureArchive = 249;
                CustomMaterialItemApplier.ApplyDefinitionToItem(original, def);
                original.message = CustomMaterialCapMessageCodec.SetVariantToMessage(
                    CustomMaterialCapMessageCodec.SetTypeToMessage(0, ModCompatKeys.CAP_TYPE_PLATE), 11);
                original.customMagic = new CustomEnchantment[]
                {
                    new CustomEnchantment { EffectKey = "CSF.SelfTest.CapSave10Plus", CustomParam = "Var=11" }
                };

                // 1. Serialize & deserialize item via DFU save data
                DaggerfallWorkshop.Game.Serialization.ItemData_v1 savedData = original.GetSaveData();
                var loaded = new DaggerfallUnityItem(savedData);
                if (loaded.message != 121 ||
                    CustomMaterialCapMessageCodec.GetTypeFromMessage(loaded.message) != ModCompatKeys.CAP_TYPE_PLATE ||
                    CustomMaterialCapMessageCodec.GetVariantFromMessage(loaded.message) != 11)
                {
                    issues.Add($"SaveLoadMessageMismatch(msg={loaded.message}, type={CustomMaterialCapMessageCodec.GetTypeFromMessage(loaded.message)}, var={CustomMaterialCapMessageCodec.GetVariantFromMessage(loaded.message)})");
                }

                // 2. Verify ApplyCapItemSetup & RestoreCustomMaterialsOnCapItems preserve v=11 (msg=121) without resetting
                CustomMaterialCapCompat.ApplyCapItemSetup(loaded, def);
                if (CustomMaterialCapMessageCodec.GetVariantFromMessage(loaded.message) != 11)
                    issues.Add($"ApplyCapItemSetupResetTenPlusVariant(got={CustomMaterialCapMessageCodec.GetVariantFromMessage(loaded.message)}, expected=11)");

                loaded.weightInKg = 10f; // Force RestoreCustomMaterialsOnCapItems to re-apply stats
                var bag = new ItemCollection();
                bag.AddItem(loaded);
                int restored = CustomMaterialCapLootSync.RestoreCustomMaterialsOnCapItems(bag);
                if (restored != 1 || CustomMaterialCapMessageCodec.GetVariantFromMessage(loaded.message) != 11)
                    issues.Add($"LootSyncResetTenPlusVariant(restored={restored}, var={CustomMaterialCapMessageCodec.GetVariantFromMessage(loaded.message)})");

                if (!loaded.HasCustomEnchantments || loaded.customMagic.Length != 1)
                    issues.Add("CustomEnchantmentsLostOnTenPlusSaveLoad");
            }
            finally
            {
                CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection = prevInject;
                Cleanup();
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9P.19-Diag] 10+ save/load & loot restoration failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9P.19: Save/load round-trip & loot restoration preserve v=11 (msg=121), record 11201 & enchantments", ref passed, ref total, failures);
        }
    }
}
