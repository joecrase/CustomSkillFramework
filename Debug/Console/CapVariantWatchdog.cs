using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility.AssetInjection;

namespace CustomSkillFramework
{
    /// <summary>
    /// Diagnostic watchdog and console report builder for <c>Configurable Armor Progression</c>
    /// (<c>112350..112357</c>), auditing CAP's runtime <c>variants*</c> array counts, loose PNG
    /// gaps on disk, CSF-injected vanilla <c>245..252</c> slots, and per-material resolved variant
    /// pools across all 12 vanilla armor materials and all registered custom materials.
    /// </summary>
    /// <seealso cref="CustomMaterialCapCompat"/>
    /// <seealso cref="CustomMaterialCapVanillaVariantBridge"/>
    internal static class CapVariantWatchdog
    {
        private static readonly string[] SlotDisplayNames =
        {
            "Boots (1306)",
            "Cuirass (1300)",
            "Gauntlets (1301)",
            "Greaves (1302)",
            "Helm (1305)",
            "L. Pauldron (1303)",
            "R. Pauldron (1304)"
        };

        private static readonly int[] SlotTemplateIndices =
        {
            1306, 1300, 1301, 1302, 1305, 1303, 1304
        };

        private static readonly ArmorMaterialTypes[] VanillaMaterials =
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

        private static bool startupAuditCompleted;

        /// <summary>
        /// Runs a one-time startup audit when CAP is active, logging a concise trace summary and
        /// warning if any loose PNG variant on disk is unreachable due to a sequential gap.
        /// </summary>
        public static void RunStartupAuditIfNeeded()
        {
            if (startupAuditCompleted)
                return;

            startupAuditCompleted = true;
            if (!CustomMaterialCapCompat.IsCapActive)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("CapVariantWatchdog.RunStartupAuditIfNeeded: early exit (CAP inactive).");
                return;
            }

            List<string> gapWarnings = DetectLooseVariantGaps(ModCompatKeys.CAP_ARCHIVE_MIN);
            for (int i = 0; i < gapWarnings.Count; i++)
                Debug.LogWarning($"[CustomSkillFramework][CapVariantWatchdog] {gapWarnings[i]}");

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace(BuildDiagnosticReport());
        }

        /// <summary>
        /// Handles <c>csf_cap_variants [optionalSlotOrArchiveOrMaterial]</c>, printing CAP's runtime
        /// array counts followed by per-material resolved variant breakdowns to both the DFU console
        /// and <c>Player.log</c> / Unity Console.
        /// </summary>
        public static string HandleConsoleCommand(params string[] rawArgs)
        {
            string[] args = CustomSkillConsoleCommands.NormalizeArgs(rawArgs);
            string filter = args.Length > 0 ? CustomSkillConsoleCommands.JoinSlice(args, 0, args.Length) : string.Empty;
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CapVariantWatchdog.HandleConsoleCommand: enter (filter='{filter}').");

            if (!CustomMaterialCapCompat.IsCapActive)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("CapVariantWatchdog.HandleConsoleCommand: early exit (CAP inactive).");
                return "Configurable Armor Progression (CAP) is not active.";
            }

            string report = BuildDiagnosticReport(filter);
            Debug.Log("[CustomSkillFramework]\n" + report);
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CapVariantWatchdog.HandleConsoleCommand: exit (chars={report.Length}).");
            return report;
        }

        /// <summary>
        /// Scans <paramref name="archive"/> (<c>112350..112357</c>) via <see cref="CustomMaterialCapVariantIndex"/>
        /// for sparse variant gaps (e.g. <c>v=6</c> present while <c>v=5</c> is absent) that CSF bridges seamlessly.
        /// </summary>
        internal static List<string> DetectLooseVariantGaps(int archive)
        {
            return CustomMaterialCapVariantIndex.DetectSparseVariantGaps(archive, SlotDisplayNames);
        }

        /// <summary>
        /// Builds the plain-text diagnostic report: defaults to Table 1 (<c>CAP Runtime Array Counts</c>)
        /// when <paramref name="filter"/> is empty, appends Table 2 (<c>Per-Material Active Variant Breakdown</c>)
        /// when a slot or material is specified, or prints all 7 slots when <c>"all"</c> is passed.
        /// </summary>
        internal static string BuildDiagnosticReport(string filter = "")
        {
            int archive = ResolveArchiveFilter(filter, out int slotFilterIdx, out string materialFilter, out bool showAll);

            var sb = new StringBuilder();
            sb.AppendLine($"=== CAP Variant Watchdog (Archive={archive}, Mode={CustomMaterialCapCompat.TextureArchiveMode}, Universal={CustomMaterialCapCompat.IsUniversalArmorTypesActive}, InjectVanilla={CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection}) ===");

            List<string> gaps = DetectLooseVariantGaps(archive);
            for (int i = 0; i < gaps.Count; i++)
                sb.AppendLine($"  [INFO] {gaps[i]}");

            sb.AppendLine();
            sb.AppendLine("1. CAP Runtime Array Counts & Slot Sources:");
            for (int recIdx = 0; recIdx <= 6; recIdx++)
            {
                if (slotFilterIdx >= 0 && recIdx != slotFilterIdx)
                    continue;

                int cL = CustomMaterialCapCompat.ReadCapVariantArrayCount(ModCompatKeys.CAP_TYPE_LEATHER, recIdx);
                int cC = CustomMaterialCapCompat.ReadCapVariantArrayCount(ModCompatKeys.CAP_TYPE_CHAIN, recIdx);
                int cP = CustomMaterialCapCompat.ReadCapVariantArrayCount(ModCompatKeys.CAP_TYPE_PLATE, recIdx);
                int bL = CustomMaterialCapCompat.ResolveBaseCapOnlyVariantCount(null, ModCompatKeys.CAP_TYPE_LEATHER, recIdx);
                int bC = CustomMaterialCapCompat.ResolveBaseCapOnlyVariantCount(null, ModCompatKeys.CAP_TYPE_CHAIN, recIdx);
                int bP = CustomMaterialCapCompat.ResolveBaseCapOnlyVariantCount(null, ModCompatKeys.CAP_TYPE_PLATE, recIdx);
                int vL = CustomMaterialCapCompat.GetVanillaRecordsForCapSlot(recIdx, ModCompatKeys.CAP_TYPE_LEATHER).Length;
                int vC = CustomMaterialCapCompat.GetVanillaRecordsForCapSlot(recIdx, ModCompatKeys.CAP_TYPE_CHAIN).Length;
                int vP = CustomMaterialCapCompat.GetVanillaRecordsForCapSlot(recIdx, ModCompatKeys.CAP_TYPE_PLATE).Length;

                sb.AppendLine(
                    $"  - {SlotDisplayNames[recIdx],-18} | CAP Arrays (L/C/P): {cL}/{cC}/{cP} | Native CAP: {bL}/{bC}/{bP} | Injected Vanilla: +{vL}/+{vC}/+{vP}");
            }

            if (showAll)
            {
                for (int recIdx = 0; recIdx <= 6; recIdx++)
                {
                    sb.AppendLine();
                    sb.AppendLine($"2. Per-Material Active Variant Breakdown ({SlotDisplayNames[recIdx]}):");
                    AppendVanillaMaterialsBreakdown(sb, recIdx, string.Empty);
                    AppendCustomMaterialsBreakdown(sb, recIdx, string.Empty);
                }
            }
            else if (slotFilterIdx >= 0 || !string.IsNullOrEmpty(materialFilter))
            {
                int focusRecIdx = slotFilterIdx >= 0 ? slotFilterIdx : 1; // Default Cuirass (1300) when filtering by material
                sb.AppendLine();
                sb.AppendLine($"2. Per-Material Active Variant Breakdown ({SlotDisplayNames[focusRecIdx]}):");
                AppendVanillaMaterialsBreakdown(sb, focusRecIdx, materialFilter);
                AppendCustomMaterialsBreakdown(sb, focusRecIdx, materialFilter);
            }
            else
            {
                sb.AppendLine("  (Run 'csf_cap_variants <slot|material|all>' for per-material variant breakdowns.)");
            }

            return sb.ToString().TrimEnd();
        }

        private static void AppendVanillaMaterialsBreakdown(StringBuilder sb, int recIdx, string materialFilter)
        {
            int tpl = SlotTemplateIndices[recIdx];
            DaggerfallUnityItem probe = ItemBuilder.CreateItem(ItemGroups.Armor, tpl) ?? new DaggerfallUnityItem(ItemGroups.Armor, 0);
            for (int i = 0; i < VanillaMaterials.Length; i++)
            {
                ArmorMaterialTypes matType = VanillaMaterials[i];
                string matName = matType.ToString();
                if (!string.IsNullOrEmpty(materialFilter) &&
                matName.IndexOf(materialFilter, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }
                probe.nativeMaterialValue = (int)matType;
                List<int> poolL = CustomMaterialCapVariantIndex.GetValidVariantPoolForItem(probe, ModCompatKeys.CAP_TYPE_LEATHER, recIdx);
                List<int> poolC = CustomMaterialCapVariantIndex.GetValidVariantPoolForItem(probe, ModCompatKeys.CAP_TYPE_CHAIN, recIdx);
                List<int> poolP = CustomMaterialCapVariantIndex.GetValidVariantPoolForItem(probe, ModCompatKeys.CAP_TYPE_PLATE, recIdx);
                sb.AppendLine(
                $"  - [Vanilla] {matName,-11} | Leather ({poolL.Count}): [{string.Join(",", poolL)}] | Chain ({poolC.Count}): [{string.Join(",", poolC)}] | Plate ({poolP.Count}): [{string.Join(",", poolP)}]");
            }
        }
        private static void AppendCustomMaterialsBreakdown(StringBuilder sb, int recIdx, string materialFilter)
        {
            if (!CustomMaterialRegistry.HasAnyMaterials)
            {
                sb.AppendLine("  - [Custom] None registered.");
                return;
            }
            int tpl = SlotTemplateIndices[recIdx];
            DaggerfallUnityItem probe = ItemBuilder.CreateItem(ItemGroups.Armor, tpl) ?? new DaggerfallUnityItem(ItemGroups.Armor, 0);
            foreach (var kvp in CustomMaterialRegistry.DefinitionsById)
            {
                CustomMaterialDefinition def = kvp.Value;
                if (!string.IsNullOrEmpty(materialFilter) &&
                def.DisplayName.IndexOf(materialFilter, StringComparison.OrdinalIgnoreCase) < 0 &&
                def.MaterialId.IndexOf(materialFilter, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }
                probe.nativeMaterialValue = def.MaterialValue;
                int dyeSlot = CustomMaterialItemTintHelper.ResolveCustomDyeSlot(def);
                List<int> allowedTiers = CustomMaterialCapCompat.ResolveAllowedCapArmorTypes(def);
                var tierSummaries = new List<string>(3);
                for (int t = ModCompatKeys.CAP_TYPE_LEATHER; t <= ModCompatKeys.CAP_TYPE_PLATE; t++)
                {
                    if (!allowedTiers.Contains(t))
                    {
                        tierSummaries.Add($"{FormatTierName(t)}: blocked");
                        continue;
                    }
                    List<int> vars = CustomMaterialCapCompat.ResolveAllowedCapVariants(probe, def, t);
                    tierSummaries.Add($"{FormatTierName(t)}: [{string.Join(",", vars)}]");
                }
                sb.AppendLine(
                $"  - [Custom]  {def.DisplayName} ({def.MaterialId}, DyeSlot={dyeSlot}) | {string.Join(" | ", tierSummaries)}");
            }
        }
        private static int ResolveArchiveFilter(string filter, out int slotFilterIdx, out string materialFilter, out bool showAll)
        {
            slotFilterIdx = -1;
            materialFilter = string.Empty;
            showAll = false;
            if (string.IsNullOrWhiteSpace(filter))
                return ModCompatKeys.CAP_ARCHIVE_MIN;

            string trimmed = filter.Trim();
            if (string.Equals(trimmed, ConsoleCommandNames.UCC_OPT_ALL, StringComparison.OrdinalIgnoreCase))
            {
                showAll = true;
                return ModCompatKeys.CAP_ARCHIVE_MIN;
            }

            if (int.TryParse(trimmed, out int parsedArch) &&
                parsedArch >= ModCompatKeys.CAP_ARCHIVE_MIN &&
                parsedArch <= ModCompatKeys.CAP_ARCHIVE_MAX)
            {
                return parsedArch;
            }

            string lower = trimmed.ToLowerInvariant();
            if (lower.Contains("boot")) { slotFilterIdx = 0; return ModCompatKeys.CAP_ARCHIVE_MIN; }
            if (lower.Contains("cuirass") || lower.Contains("chest")) { slotFilterIdx = 1; return ModCompatKeys.CAP_ARCHIVE_MIN; }
            if (lower.Contains("gauntlet") || lower.Contains("glove")) { slotFilterIdx = 2; return ModCompatKeys.CAP_ARCHIVE_MIN; }
            if (lower.Contains("greave") || lower.Contains("leg")) { slotFilterIdx = 3; return ModCompatKeys.CAP_ARCHIVE_MIN; }
            if (lower.Contains("helm")) { slotFilterIdx = 4; return ModCompatKeys.CAP_ARCHIVE_MIN; }
            if (lower.Contains("left") || lower.Contains("lpauldron")) { slotFilterIdx = 5; return ModCompatKeys.CAP_ARCHIVE_MIN; }
            if (lower.Contains("right") || lower.Contains("rpauldron")) { slotFilterIdx = 6; return ModCompatKeys.CAP_ARCHIVE_MIN; }

            materialFilter = trimmed;
            return ModCompatKeys.CAP_ARCHIVE_MIN;
        }

        private static string FormatTierName(int capType)
        {
            switch (capType)
            {
                case ModCompatKeys.CAP_TYPE_LEATHER: return "Leather";
                case ModCompatKeys.CAP_TYPE_CHAIN: return "Chain";
                default: return "Plate";
            }
        }
    }
}
