using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section <c>9P</c>: Exhaustive regression tests for <see cref="CustomMaterialCapCompat"/>,
    /// <see cref="CustomMaterialCapVisualBridge"/>, and <see cref="CustomMaterialCapLootSync"/>
    /// (<c>Configurable Armor Progression</c> / <c>VanillaArmorReplacer</c> + community add-ons).
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | Test ID | Scenario / Input                                   | Expected Behavior                        |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9P.1    | CAP 1300..1306, future add-on templates (&gt;= 1310), | Dynamically classifies CAP &amp; add-on items|
    /// |         | TOBA/RRI exclusions &amp; item.message round-trip      | without hardcoding IDs; preserves digits |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9P.2    | :CAP / :CAP,4 / unqualified VisualArmorTypes,      | Enforces allowed tiers/variants, clamps  |
    /// |         | UniversalArmorTypes cycling &amp; 1.0x/0.85x/0.70x scale| disallowed cycling &amp; scales stats/weight |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9P.3    | Two-tone MetalTintColor + LeatherTintColor across  | Seeds tinted textures &amp; custom dye slots |
    /// |         | vanilla (245..252) &amp; CAP (112350..112357) archives | across both CAP archive modes            |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9P.4    | Loot/shop coexistence, post-CAP-replacement        | Restores full custom material &amp; legacy/  |
    /// |         | restoration &amp; custom enchantments preservation     | custom enchantments after CAP conversion |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9P.5    | SVA, PCAO, MightyMagick &amp; OnArmorHitType parity on | Resolves active CAP tier (Leather/Chain/ |
    /// |         | spoofed CAP items (nativeMaterialValue 512..521)   | Plate) &amp; raw material without masking    |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9P.6    | All 12 vanilla materials x 7 CAP slots x 3 tiers   | Omits vanilla Leather on Iron+; wraps &amp;  |
    /// |         | cycling (CustomMaterialCapCyclingFixBridge)        | preserves LeftShift+Use without gaps     |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9P.7    | All 8 race/gender archives (112350..112357) &amp;      | Resolves ItemHelm vs body archives &amp;     |
    /// |         | Mithril vs Iron per-material dye isolation         | keeps per-material dye slots isolated    |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9P.8    | Custom material :vanilla tokens &amp; on-demand Plate  | Resolves injected vanilla slots &amp; seeds  |
    /// |         | tier seeding on LeftShift+Use cycling              | customDyeSlot on demand without blanks   |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9P.9    | Legacy DFU &amp; custom enchantments across CAP &amp;      | Preserves legacyMagic, customMagic &amp;     |
    /// |         | injected vanilla variant cycling                   | custom/vanilla dyes across cycling       |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9P.10–13| Watchdog console command, TargetArmorTags, split   | Audits variant pools, populates UCC      |
    /// |         | armor tint overrides &amp; RRI targeted shelves        | shelves &amp; resolves split tint colors     |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// </code>
    /// </remarks>
    /// <seealso cref="CustomMaterialCapCompat"/>
    /// <seealso cref="CustomMaterialCapVisualBridge"/>
    /// <seealso cref="CustomMaterialCapLootSync"/>
    internal static class Suite09_CapCompatTests
    {
        private const string MAT_CAP_PLATE_ONLY = "CSF.SelfTest.S09.CapPlateOnly";
        private const string MAT_CAP_MULTI_TIER = "CSF.SelfTest.S09.CapMultiTier";
        private const string MAT_CAP_PINNED_VAR = "CSF.SelfTest.S09.CapPinnedVariant";
        private const string MAT_CAP_TWO_TONE = "CSF.SelfTest.S09.CapTwoTone";

        private sealed class TestCapItem : DaggerfallUnityItem
        {
            private readonly int mockTemplateIndex;
            private readonly int mockInvArchive;
            private readonly int mockInvRecord;

            public TestCapItem(ItemGroups group, int templateIndex, int invArchive = -1, int invRecord = -1)
                : base(group, 0)
            {
                mockTemplateIndex = templateIndex;
                mockInvArchive = invArchive;
                mockInvRecord = invRecord;
            }

            public new int TemplateIndex => mockTemplateIndex;
            public override int NativeMaterialValue => nativeMaterialValue;
            public override int InventoryTextureArchive => mockInvArchive >= 0 ? mockInvArchive : base.InventoryTextureArchive;
            public override int InventoryTextureRecord => mockInvRecord >= 0 ? mockInvRecord : base.InventoryTextureRecord;

            public override EquipSlots GetEquipSlot()
            {
                switch (mockTemplateIndex)
                {
                    case 1300: return EquipSlots.ChestArmor;
                    case 1301: return EquipSlots.Gloves;
                    case 1302: return EquipSlots.LegsArmor;
                    case 1303: return EquipSlots.LeftArm;
                    case 1304: return EquipSlots.RightArm;
                    case 1305: return EquipSlots.Head;
                    case 1306: return EquipSlots.Feet;
                    default: return base.GetEquipSlot();
                }
            }
        }

        internal static DaggerfallUnityItem CreateMockCapItemForSubtests(ItemGroups group, int templateIndex, int invArchive = -1, int invRecord = -1)
        {
            return CreateMockCapItem(group, templateIndex, invArchive, invRecord);
        }

        private static DaggerfallUnityItem CreateMockCapItem(ItemGroups group, int templateIndex, int invArchive = -1, int invRecord = -1)
        {
            var item = new TestCapItem(group, templateIndex, invArchive, invRecord);
            ItemTemplate tpl = DaggerfallUnity.Instance?.ItemHelper != null
                ? DaggerfallUnity.Instance.ItemHelper.GetItemTemplate(templateIndex)
                : default;

            if (tpl.index != templateIndex)
            {
                tpl = new ItemTemplate
                {
                    index = templateIndex,
                    name = "%it",
                    playerTextureArchive = invArchive >= 0 ? invArchive : 0,
                    baseWeight = 10f,
                    hitPoints = 100
                };
            }

            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(DaggerfallUnityItem).GetField("groupIndex", flags)?.SetValue(item, templateIndex);
            typeof(DaggerfallUnityItem).GetField("cachedItemGroup", flags)?.SetValue(item, group);
            typeof(DaggerfallUnityItem).GetField("cachedGroupIndex", flags)?.SetValue(item, templateIndex);
            typeof(DaggerfallUnityItem).GetField("cachedItemTemplate", flags)?.SetValue(item, tpl);
            return item;
        }

        /// <summary>Executes all Section <c>9P</c> CAP compatibility checks (<c>9P.1–9P.9</c>).</summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            try
            {
                VerifyDynamicDetectionAndMessageRoundTrip(ref passed, ref total, failures);
                VerifyQualifiersCyclingBoundariesAndScaling(ref passed, ref total, failures);
                VerifyTwoToneTintingAcrossArchives(ref passed, ref total, failures);
                VerifyLootReplacementAndEnchantmentPreservation(ref passed, ref total, failures);
                VerifyCrossOverhaulAndArmorEventParity(ref passed, ref total, failures);
                Suite09_CapVariantAndEnchantmentTests.Run(ref passed, ref total, failures);
                Suite09_CapExtendedVariantTests.Run(ref passed, ref total, failures);
            }

            finally
            {
                CleanupTestState();
            }
        }


        private static void CleanupTestState()
        {
            CustomMaterialCapCompat.SetTestOverrides(null, null, null);
            CustomMaterialRegistry.UnregisterMaterial(MAT_CAP_PLATE_ONLY);
            CustomMaterialRegistry.UnregisterMaterial(MAT_CAP_MULTI_TIER);
            CustomMaterialRegistry.UnregisterMaterial(MAT_CAP_PINNED_VAR);
            CustomMaterialRegistry.UnregisterMaterial(MAT_CAP_TWO_TONE);
            CustomMaterialItemTintHelper.ClearCache();
        }

        private static void VerifyDynamicDetectionAndMessageRoundTrip(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            try
            {
                CustomMaterialCapCompat.SetTestOverrides(isCapActive: true, textureArchive: 3, universalArmorTypes: true);

                // 1. Standard CAP templates (1300..1306) & equip-slot record mapping
                int[] capTemplates = { 1300, 1301, 1302, 1303, 1304, 1305, 1306 };
                int[] expectedRecords = { 1, 2, 3, 5, 6, 4, 0 };
                for (int i = 0; i < capTemplates.Length; i++)
                {
                    DaggerfallUnityItem item = CreateMockCapItem(ItemGroups.Armor, capTemplates[i]);
                    if (!CustomMaterialCapCompat.IsCapItem(item))
                        issues.Add($"CapTemplateNotDetected({capTemplates[i]})");
                    int rec = CustomMaterialCapCompat.ResolveCapBaseTextureRecord(item);
                    if (rec != expectedRecords[i])
                        issues.Add($"CapBaseRecordMismatch(tpl={capTemplates[i]}, got={rec}, expected={expectedRecords[i]})");
                }

                // 2. Future community CAP armor add-on template (>= 1310) with CAP archive signature
                DaggerfallUnityItem futureAddon = CreateMockCapItem(ItemGroups.Armor, 1325, ModCompatKeys.CAP_ARCHIVE_MIN + 4);
                if (!CustomMaterialCapCompat.IsCapItem(futureAddon))
                    issues.Add("FutureCapAddonTemplate1325NotDetected");

                // 3. Non-CAP exclusions (TOBA weapons 1307..1309, RRI 515 & 7580, shields, vanilla 102)
                DaggerfallUnityItem tobaSpear = CreateMockCapItem(ItemGroups.Weapons, ModCompatKeys.TOBA_TEMPLATE_SPEAR);
                DaggerfallUnityItem vanillaCuirass = CreateMockCapItem(ItemGroups.Armor, (int)Armor.Cuirass);
                DaggerfallUnityItem vanillaShield = CreateMockCapItem(ItemGroups.Armor, (int)Armor.Tower_Shield);
                if (CustomMaterialCapCompat.IsCapItem(tobaSpear))
                    issues.Add("TobaSpearMisclassifiedAsCap");
                if (CustomMaterialCapCompat.IsCapItem(vanillaCuirass))
                    issues.Add("VanillaCuirassMisclassifiedAsCap");
                if (CustomMaterialCapCompat.IsCapItem(vanillaShield))
                    issues.Add("ShieldMisclassifiedAsCap");

                // 4. item.message round-trip encoding/decoding (multi-digit variant codec: tens=type, ones+hundreds=variant)
                int msg = 0;
                msg = CustomMaterialCapCompat.SetTypeToMessage(msg, ModCompatKeys.CAP_TYPE_CHAIN);
                msg = CustomMaterialCapCompat.SetVariantToMessage(msg, 6);
                if (msg != 16 ||
                    CustomMaterialCapCompat.GetTypeFromMessage(msg) != ModCompatKeys.CAP_TYPE_CHAIN ||
                    CustomMaterialCapCompat.GetVariantFromMessage(msg) != 6)
                {
                    issues.Add($"MessageRoundTripMismatch(msg={msg}, type={CustomMaterialCapCompat.GetTypeFromMessage(msg)}, var={CustomMaterialCapCompat.GetVariantFromMessage(msg)})");
                }
            }
            finally
            {
                CustomMaterialCapCompat.SetTestOverrides(null, null, null);
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9P.1-Diag] CAP dynamic detection & message failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9P.1: CAP 1300..1306, future add-on templates, exclusions & message round-trip pass", ref passed, ref total, failures);
        }

        private static void VerifyQualifiersCyclingBoundariesAndScaling(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_CAP_PLATE_ONLY,
                DisplayName = "CapGlass",
                ArmorRating = 14,
                WeightMultiplier = 0.60f,
                VisualArmorTypes = new List<string> { "Plate" }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_CAP_MULTI_TIER,
                DisplayName = "CapAdaptive",
                ArmorRating = 10,
                WeightMultiplier = 1.0f,
                VisualArmorTypes = new List<string> { "Chain:CAP", "Plate:CAP" }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_CAP_PINNED_VAR,
                DisplayName = "CapPinned",
                ArmorRating = 12,
                VisualArmorTypes = new List<string> { "Plate:CAP,4" }
            });

            try
            {
                CustomMaterialCapCompat.SetTestOverrides(isCapActive: true, textureArchive: 3, universalArmorTypes: true);

                // 1. Plate-only material blocks cycling into Leather (0) or Chain (1)
                CustomMaterialDefinition glassDef = CustomMaterialRegistry.GetById(MAT_CAP_PLATE_ONLY);
                DaggerfallUnityItem capCuirass = CreateMockCapItem(ItemGroups.Armor, 1300);
                CustomMaterialItemApplier.ApplyDefinitionToItem(capCuirass, glassDef);
                if (CustomMaterialCapCompat.GetTypeFromMessage(capCuirass.message) != ModCompatKeys.CAP_TYPE_PLATE)
                    issues.Add($"PlateOnlyInitialTypeMismatch(got={CustomMaterialCapCompat.GetTypeFromMessage(capCuirass.message)})");
                capCuirass.message = CustomMaterialCapCompat.SetTypeToMessage(capCuirass.message, ModCompatKeys.CAP_TYPE_LEATHER);
                CustomMaterialCapCompat.EnforceCapCyclingBoundaries(capCuirass, glassDef);
                if (CustomMaterialCapCompat.GetTypeFromMessage(capCuirass.message) != ModCompatKeys.CAP_TYPE_PLATE)
                    issues.Add($"PlateOnlyBoundarySnapFailed(got={CustomMaterialCapCompat.GetTypeFromMessage(capCuirass.message)})");
                // 2. Multi-tier material (Chain + Plate) allows cycling between Chain & Plate, blocks Leather, and scales stats
                CustomMaterialDefinition multiDef = CustomMaterialRegistry.GetById(MAT_CAP_MULTI_TIER);
                DaggerfallUnityItem adaptiveCuirass = CreateMockCapItem(ItemGroups.Armor, 1300);
                adaptiveCuirass.message = CustomMaterialCapCompat.SetTypeToMessage(0, ModCompatKeys.CAP_TYPE_PLATE);
                CustomMaterialItemApplier.ApplyDefinitionToItem(adaptiveCuirass, multiDef);
                int plateAr = CustomMaterialCapCompat.ResolveScaledCapArmorRating(adaptiveCuirass, multiDef.ArmorRating);
                if (plateAr != 10)
                    issues.Add($"MultiTierPlateArMismatch(got={plateAr}, expected=10)");
                adaptiveCuirass.message = CustomMaterialCapCompat.SetTypeToMessage(adaptiveCuirass.message, ModCompatKeys.CAP_TYPE_CHAIN);
                CustomMaterialCapCompat.EnforceCapCyclingBoundaries(adaptiveCuirass, multiDef);
                int chainAr = CustomMaterialCapCompat.ResolveScaledCapArmorRating(adaptiveCuirass, multiDef.ArmorRating);
                if (CustomMaterialCapCompat.GetTypeFromMessage(adaptiveCuirass.message) != ModCompatKeys.CAP_TYPE_CHAIN || chainAr != 8)
                    issues.Add($"MultiTierChainCyclingMismatch(type={CustomMaterialCapCompat.GetTypeFromMessage(adaptiveCuirass.message)}, ar={chainAr}, expectedAr=8)");
                // 3. Pinned future variant (:CAP,4) falls back gracefully when variant 4 asset is absent
                CustomMaterialDefinition pinnedDef = CustomMaterialRegistry.GetById(MAT_CAP_PINNED_VAR);
                List<int> allowedVars = CustomMaterialCapCompat.ResolveAllowedCapVariants(adaptiveCuirass, pinnedDef, ModCompatKeys.CAP_TYPE_PLATE);
                if (allowedVars.Count == 0)
                    issues.Add("PinnedVariantFallbackEmpty");
            }
            finally
            {
                CleanupTestState();
            }
            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9P.2-Diag] CAP qualifiers, cycling & scaling failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9P.2: :CAP qualifiers, cycling boundaries & 1.0x/0.85x/0.70x scaling pass", ref passed, ref total, failures);
        }
        private static void VerifyTwoToneTintingAcrossArchives(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_CAP_TWO_TONE,
                DisplayName = "CapTwoTone",
                ArmorRating = 12,
                MetalTintColor = "#33CC99",
                LeatherTintColor = "#7A4A28",
                VisualArmorTypes = new List<string> { "Plate" }
            });
            try
            {
                CustomMaterialDefinition twoToneDef = CustomMaterialRegistry.GetById(MAT_CAP_TWO_TONE);
                DaggerfallUnityItem capHelm = CreateMockCapItem(ItemGroups.Armor, 1305, ItemBuilder.firstMaleArchive, 27);
                capHelm.PlayerTextureArchive = ItemBuilder.firstMaleArchive;
                // Vanilla-archive mode (textureArchive = 1)
                CustomMaterialCapCompat.SetTestOverrides(isCapActive: true, textureArchive: 1, universalArmorTypes: false);
                CustomMaterialItemApplier.ApplyDefinitionToItem(capHelm, twoToneDef);
                if ((int)capHelm.dyeColor < 26 || (int)capHelm.dyeColor > 31)
                    issues.Add($"VanillaModeDyeSlotOutOfRange(dyeColor={(int)capHelm.dyeColor})");
                // Custom-typed archive mode (textureArchive = 3): verify initial setup pre-seeds all allowed variants
                // in ItemHelper so cycling variants inside an open inventory window renders tinted on the first click.
                DaggerfallUnityItem capCuirass3 = CreateMockCapItem(ItemGroups.Armor, 1300, ModCompatKeys.CAP_ARCHIVE_MIN, 201);
                capCuirass3.PlayerTextureArchive = ItemBuilder.firstMaleArchive;
                CustomMaterialCapCompat.SetTestOverrides(isCapActive: true, textureArchive: 3, universalArmorTypes: true);
                CustomMaterialItemApplier.ApplyDefinitionToItem(capCuirass3, twoToneDef);
                if (CustomMaterialCapCompat.GetTypeFromMessage(capCuirass3.message) != ModCompatKeys.CAP_TYPE_PLATE)
                    issues.Add($"CustomModeTypeMismatch(msg={capCuirass3.message})");

                int dyeSlot = CustomMaterialItemTintHelper.ResolveCustomDyeSlot(twoToneDef);
                int testActiveRec = 1 + 200 + (CustomMaterialCapCompat.GetVariantFromMessage(capCuirass3.message) * 1000);
                capCuirass3.dyeColor = DyeColors.Chain;
                CustomMaterialCapDynamicSubclassBridge.OnCapInventoryTextureRecordRead(capCuirass3, dyeSlot, testActiveRec);
                if ((int)capCuirass3.dyeColor != dyeSlot)
                    issues.Add($"DynamicProxyDyeRestoreMismatch(got={(int)capCuirass3.dyeColor}, expected={dyeSlot})");

                if (CustomMaterialCapCompat.IsCapActive && DaggerfallUnity.Instance?.ItemHelper != null)
                {
                    int activeRec = 1 + 200 + (CustomMaterialCapCompat.GetVariantFromMessage(capCuirass3.message) * 1000);
                    DaggerfallUnityItem probeItem = CreateMockCapItem(ItemGroups.Armor, 1300, ModCompatKeys.CAP_ARCHIVE_MIN, activeRec);
                    probeItem.dyeColor = (DyeColors)dyeSlot;
                    ImageData img = DaggerfallUnity.Instance.ItemHelper.GetItemImage(probeItem, removeMask: false);
                    if (img.texture == null)
                        issues.Add($"CustomCapDyeSlotTextureMissing(slot={dyeSlot}, record={activeRec})");
                }
            }
            finally
            {
                CleanupTestState();
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9P.3-Diag] CAP two-tone tinting & variant pre-seeding failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9P.3: Two-tone MetalTintColor + LeatherTintColor & all-variant pre-seeding across archives pass", ref passed, ref total, failures);

        }
        private static void VerifyLootReplacementAndEnchantmentPreservation(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_CAP_TWO_TONE,
                DisplayName = "CapLootGlass",
                ArmorRating = 14,
                ValueMultiplier = 3.0f,
                WeightMultiplier = 0.50f,
                ConditionMultiplier = 1.50f,
                ArmorEnchantmentMultiplier = 2.0f,
                VisualArmorTypes = new List<string> { "Plate" },
                DropWeight = 100f
            });

            try
            {
                CustomMaterialTextProviderWrapper.EnsureInstalled();
                CustomMaterialCapCompat.SetTestOverrides(isCapActive: true, textureArchive: 3, universalArmorTypes: true);
                CustomMaterialDefinition lootDef = CustomMaterialRegistry.GetById(MAT_CAP_TWO_TONE);

                // 1. Simulate CAP replacing a 102 Cuirass with a 1300 CAP Cuirass while retaining custom nativeMaterialValue & enchantments
                DaggerfallUnityItem replacedCapCuirass = CreateMockCapItem(ItemGroups.Armor, 1300);
                replacedCapCuirass.shortName = "%mat Cuirass";
                replacedCapCuirass.weightInKg = 10f;
                replacedCapCuirass.nativeMaterialValue = lootDef.MaterialValue;
                replacedCapCuirass.enchantmentPoints = 300;
                replacedCapCuirass.customMagic = new CustomEnchantment[]
                {
                    new CustomEnchantment { EffectKey = "CSF.SelfTest.CapEnchant", CustomParam = "Bonus=5" }
                };
                replacedCapCuirass.IdentifyItem();
                var collection = new ItemCollection();
                collection.AddItem(replacedCapCuirass);

                int restored = CustomMaterialCapLootSync.RestoreCustomMaterialsOnCapItems(collection);
                if (restored != 1)
                    issues.Add($"RestoreCustomMaterialsCountMismatch(got={restored}, expected=1)");

                if (replacedCapCuirass.LongName.IndexOf("CapLootGlass", StringComparison.OrdinalIgnoreCase) < 0)
                    issues.Add($"RestoredNameMissingMaterialPrefix(longName='{replacedCapCuirass.LongName}')");

                if (!replacedCapCuirass.HasCustomEnchantments || replacedCapCuirass.customMagic.Length != 1)
                    issues.Add("CustomEnchantmentsLostAfterCapRestoration");

                // 2. Verify custom ArmorEnchantmentMultiplier resolves cleanly on CAP armor
                CustomMaterialDefinition resolvedMat = CustomMaterialRegistry.GetMaterialForItem(replacedCapCuirass);
                float mult = resolvedMat != null ? resolvedMat.ArmorEnchantmentMultiplier : 0f;
                if (!Mathf.Approximately(mult, 2.0f))
                    issues.Add($"CapArmorEnchantmentMultiplierMismatch(got={mult}, expected=2.0)");
            }
            finally
            {
                CleanupTestState();
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9P.4-Diag] CAP loot restoration & enchantment failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9P.4: CAP loot replacement restoration & custom material enchantments pass", ref passed, ref total, failures);
        }

        private static void VerifyCrossOverhaulAndArmorEventParity(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player != null)
            {
                DaggerfallUnityItem[] savedEquip = (DaggerfallUnityItem[])player.ItemEquipTable.EquipTable.Clone();
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_CAP_MULTI_TIER,
                    DisplayName = "CapHybridMail",
                    ArmorRating = 10,
                    EquivalentTier = WeaponMaterialTypes.Ebony,
                    VisualArmorTypes = new List<string> { "Chain:CAP", "Plate:CAP" },
                    Tags = new List<string> { CombatDomainKeys.MATERIAL_SILVER }
                });

                GameObject attackerGo = LiveCombatTestFixtures.SpawnEnemyClass(
                    "CSF_S09_CapParityAttacker", MobileTypes.Orc, 200, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour _, out EnemyEntity attacker);

                try
                {
                    Array.Clear(player.ItemEquipTable.EquipTable, 0, player.ItemEquipTable.EquipTable.Length);
                    CustomMaterialCapCompat.SetTestOverrides(isCapActive: true, textureArchive: 3, universalArmorTypes: true);
                    CustomMaterialDefinition hybridDef = CustomMaterialRegistry.GetById(MAT_CAP_MULTI_TIER);

                    DaggerfallUnityItem capCuirass = CreateMockCapItem(ItemGroups.Armor, 1300);
                    CustomMaterialItemApplier.ApplyDefinitionToItem(capCuirass, hybridDef);
                    capCuirass.message = CustomMaterialCapCompat.SetTypeToMessage(capCuirass.message, ModCompatKeys.CAP_TYPE_CHAIN);
                    player.ItemEquipTable.EquipItem(capCuirass, alwaysEquip: true, playEquipSounds: false);
                    CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

                    // 1. SVA active armor type (Chain -> 2) & Silver armor bonus (+6)
                    SvaDefenseAndSkillHelper.SvaArmorHitResult svaRes =
                        SvaDefenseAndSkillHelper.EvaluateArmorAndShield(player, (int)BodyParts.Chest, player);
                    if (svaRes.ArmorTypeMod != 2 || svaRes.SilverArmorMod != 6)
                        issues.Add($"SvaCapChainOrSilverMismatch(typeMod={svaRes.ArmorTypeMod}, silverMod={svaRes.SilverArmorMod})");

                    // 2. PCAO hardness tier (Ebony -> 8) & scaled armor tier (Chain 0.85x of 10 -> 8 -> tier 4)
                    int pcaoHardness = PcaoArmorTierTable.ResolveArmorHardnessMod(capCuirass);
                    int pcaoTier = PcaoArmorTierTable.ResolvePcaoArmorTier(capCuirass);
                    if (pcaoHardness != 8 || pcaoTier != 4)
                        issues.Add($"PcaoCapHardnessOrTierMismatch(hardness={pcaoHardness}, tier={pcaoTier})");

                    // 3. MightyMagick equipment penalty (Chain chest slot = 10.20%)
                    float mmPenalty = MightyMagickEquipmentPenaltyBridge.ComputeTotalEquipmentPenaltyPercent(player.ItemEquipTable.EquipTable);
                    if (!Mathf.Approximately(mmPenalty, 10.20f))
                        issues.Add($"MightyMagickCapChainPenaltyMismatch(got={mmPenalty:F2}%, expected=10.20%)");

                    // 4. CAP hit type label ("Chain")
                    if (!CustomMaterialCapCompat.TryResolveArmorHitTypeLabel(capCuirass, out string hitLabel) ||
                        hitLabel != CombatDomainKeys.ARMOR_VISUAL_CHAIN)
                    {
                        issues.Add($"CapHitTypeLabelMismatch(got='{hitLabel ?? "null"}', expected='Chain')");
                    }
                }
                finally
                {
                    Array.Copy(savedEquip, player.ItemEquipTable.EquipTable, savedEquip.Length);
                    CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                    UnityEngine.Object.DestroyImmediate(attackerGo);
                    CleanupTestState();
                }
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9P.5-Diag] CAP cross-overhaul parity failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9P.5: SVA, PCAO, MightyMagick & OnArmorHitType parity on CAP items pass", ref passed, ref total, failures);
        }
    }
}
