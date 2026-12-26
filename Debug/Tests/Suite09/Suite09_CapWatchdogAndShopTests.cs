using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section <c>9P.10–9P.13</c>: Regression coverage for <see cref="CapVariantWatchdog"/> and
    /// <c>csf_cap_variants</c>, CAP <c>TargetArmorTags</c> and <c>UCCShopWindow</c> shelf population,
    /// <c>VanillaArmorTintColor</c>/<c>CapArmorTintColor</c> split overrides, and RRI items in targeted UCC shelves.
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | Test ID | Scenario / Input                                   | Expected Behavior                        |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9P.10   | CapVariantWatchdog &amp; csf_cap_variants summary,     | Prints Table 1 by default &amp; per-material |
    /// |         | slot filter ('helm'), and 'all' breakdowns         | breakdowns when filtered or 'all' passed |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9P.11   | CAP templates (1300..1306) with TargetArmorTags &amp;  | Matches Plate/slot tags &amp; populates body |
    /// |         | targeted UCC armor shelves                         | armor + shields on UCC targeted shelves  |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9P.12   | VanillaArmorTintColor &amp; CapArmorTintColor split    | Resolves distinct armor tints &amp; falls    |
    /// |         | overrides vs. MetalTintColor fallback              | back to MetalTintColor when omitted      |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9P.13   | RoleplayRealism-Items (513..526) on targeted UCC   | Populates RRI Mail/Brigandine armor and  |
    /// |         | material shelves                                   | weapons alongside vanilla pieces         |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// </code>
    /// </remarks>
    /// <seealso cref="Suite09_CapCompatTests"/>
    /// <seealso cref="Suite09_CapVariantAndEnchantmentTests"/>
    internal static class Suite09_CapWatchdogAndShopTests
    {
        private const string MAT_CAP_WATCHDOG_SHOP = "CSF.SelfTest.S09.CapWatchdogShop";

        /// <summary>Executes Section <c>9P.10–9P.13</c> tests.</summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            try
            {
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
            CustomMaterialRegistry.UnregisterMaterial(MAT_CAP_WATCHDOG_SHOP);
            CustomMaterialItemTintHelper.ClearCache();
        }

        private static void VerifyCapVariantWatchdogAndConsoleCommand(
            ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            bool prevInject = CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection;
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_CAP_WATCHDOG_SHOP,
                DisplayName = "WatchdogGlass",
                ArmorRating = 14,
                MetalTintColor = "#4CE0A8",
                VisualArmorTypes = new List<string> { "Plate:CAP" }
            });

            try
            {
                CustomMaterialCapCompat.SetTestOverrides(isCapActive: false, textureArchive: 0, universalArmorTypes: false);
                string inactiveMsg = CapVariantWatchdog.HandleConsoleCommand();
                if (inactiveMsg.IndexOf("not active", StringComparison.OrdinalIgnoreCase) < 0)
                    issues.Add($"InactiveCapMessageMismatch(got='{inactiveMsg}')");

                CustomMaterialCapCompat.SetTestOverrides(isCapActive: true, textureArchive: 3, universalArmorTypes: true);
                CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection = true;

                string summaryReport = CapVariantWatchdog.HandleConsoleCommand();
                if (summaryReport.IndexOf("1. CAP Runtime Array Counts", StringComparison.Ordinal) < 0 ||
                    summaryReport.IndexOf("2. Per-Material Active Variant Breakdown", StringComparison.Ordinal) >= 0)
                {
                    issues.Add("DefaultSummaryReportShouldOnlyShowTable1");
                }

                string fullReport = CapVariantWatchdog.HandleConsoleCommand(ConsoleCommandNames.UCC_OPT_ALL);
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
                MaterialId = MAT_CAP_WATCHDOG_SHOP,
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
                CustomMaterialDefinition def = CustomMaterialRegistry.GetById(MAT_CAP_WATCHDOG_SHOP);

                DaggerfallUnityItem capCuirass = Suite09_CapCompatTests.CreateMockCapItemForSubtests(ItemGroups.Armor, ModCompatKeys.CAP_TPL_CUIRASS);
                capCuirass.nativeMaterialValue = (int)ArmorMaterialTypes.Iron;
                if (!CustomMaterialLootHook.ItemMatchesTargetTags(capCuirass, def.TargetArmorTags))
                    issues.Add("CapCuirassPlateFailedTargetArmorTags");
                if (!CustomMaterialLootHook.ItemMatchesTargetTags(capCuirass, new List<string> { nameof(Armor.Cuirass) }))
                    issues.Add("CapCuirassFailedSlotEnumTag");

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
                MaterialId = MAT_CAP_WATCHDOG_SHOP,
                DisplayName = "SplitTintAdamant",
                ArmorRating = 15,
                MetalTintColor = "#B47AA8",
                VanillaArmorTintColor = "#E6A8DA",
                CapArmorTintColor = "#D998CD",
                VisualArmorTypes = new List<string> { "Plate:CAP" }
            });
            try
            {
                CustomMaterialDefinition def = CustomMaterialRegistry.GetById(MAT_CAP_WATCHDOG_SHOP);
                CustomMaterialItemTintHelper.ResolveEffectiveSurfaceTints(def, out Color? baseTint, out _);
                Color? vanillaTint = CustomMaterialItemTintHelper.ResolveVanillaArmorMetalTint(def, baseTint);
                Color? capTint = CustomMaterialItemTintHelper.ResolveCapArmorMetalTint(def, baseTint);
                if (!baseTint.HasValue || !vanillaTint.HasValue || !capTint.HasValue)
                    issues.Add("MissingResolvedTintColors");
                else if (vanillaTint.Value == baseTint.Value || capTint.Value == baseTint.Value || vanillaTint.Value == capTint.Value)
                    issues.Add($"DistinctTintsCollapsed(base={baseTint.Value}, vanilla={vanillaTint.Value}, cap={capTint.Value})");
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
                MaterialId = MAT_CAP_WATCHDOG_SHOP,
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
                    if (CustomMaterialRriClassifier.IsRoleplayRealismItemsActive())
                    {
                        bool foundRriArmor = false;
                        bool foundRriWeapon = false;
                        for (int i = 0; i < shelf.Count; i++)
                        {
                            DaggerfallUnityItem it = shelf.GetItem(i);
                            if (it != null && it.TemplateIndex >= ModCompatKeys.RRI_TEMPLATE_HAUBERK && it.TemplateIndex <= ModCompatKeys.RRI_TEMPLATE_RIGHT_VAMBRACE)
                                foundRriArmor = true;
                            if (it != null && (it.TemplateIndex == ModCompatKeys.RRI_TEMPLATE_ARCHERS_AXE || it.TemplateIndex == ModCompatKeys.RRI_TEMPLATE_LIGHT_FLAIL))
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