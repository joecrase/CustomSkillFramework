using System;
using System.Collections.Generic;
using System.Reflection;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tracks hovered items in <see cref="DaggerfallInventoryWindow"/> and
    /// <see cref="DaggerfallTradeWindow"/> and injects custom material summaries plus custom
    /// skill enchantment lines into the item inspection <see cref="DaggerfallMessageBox"/> chain.
    /// </summary>
    /// <seealso cref="CustomSkillEnchantmentRegistry"/>
    /// <seealso cref="CustomMaterialExporter"/>
    public static class CustomSkillItemTooltipHook
    {
        private static readonly FieldInfo msgBoxLabelField =
            typeof(DaggerfallMessageBox).GetField("label", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo msgBoxNextMessageBoxField =
            typeof(DaggerfallMessageBox).GetField("nextMessageBox", BindingFlags.Instance | BindingFlags.NonPublic);

        private static bool isHooked = false;
        private static DaggerfallUnityItem lastHoveredInventoryItem = null;

        /// <summary>
        /// Subscribes to inventory and trade window push/message-box events once per session.
        /// </summary>
        public static void Initialize()
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillItemTooltipHook.Initialize: enter (alreadyHooked={isHooked}).");
            if (isHooked)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillItemTooltipHook.Initialize: early exit (already initialized).");
                return;
            }

            WindowRouter.OnWindowPushed<DaggerfallInventoryWindow>(AttachInventoryHoverTracker);
            WindowRouter.OnMessageBoxOver<DaggerfallInventoryWindow>(InjectCustomEnchantmentsIntoInfoMessageBox);
            WindowRouter.OnWindowPushed<DaggerfallTradeWindow>(AttachTradeHoverTracker);
            WindowRouter.OnMessageBoxOver<DaggerfallTradeWindow>(InjectCustomEnchantmentsIntoInfoMessageBox);
            isHooked = true;
            CustomSkillFrameworkMod.LogTrace("CustomSkillItemTooltipHook.Initialize: exit (initialized=true).");
        }

        /// <summary>
        /// Attaches the item-hover listener to <paramref name="invWindow"/> and resets the tracked hover item.
        /// </summary>
        internal static void AttachInventoryHoverTracker(DaggerfallInventoryWindow invWindow)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillItemTooltipHook.AttachInventoryHoverTracker: enter (hasWindow={invWindow != null}).");
            if (invWindow == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillItemTooltipHook.AttachInventoryHoverTracker: early exit (invWindow is null).");
                return;
            }

            lastHoveredInventoryItem = null;
            invWindow.OnItemHover -= OnInventoryWindowItemHover;
            invWindow.OnItemHover += OnInventoryWindowItemHover;
            CustomSkillFrameworkMod.LogTrace("CustomSkillItemTooltipHook.AttachInventoryHoverTracker: exit.");
        }

        /// <summary>
        /// Attaches the item-hover listener to <paramref name="tradeWindow"/> and resets the tracked hover item.
        /// </summary>
        internal static void AttachTradeHoverTracker(DaggerfallTradeWindow tradeWindow)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillItemTooltipHook.AttachTradeHoverTracker: enter (hasWindow={tradeWindow != null}).");
            if (tradeWindow == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillItemTooltipHook.AttachTradeHoverTracker: early exit (tradeWindow is null).");
                return;
            }

            lastHoveredInventoryItem = null;
            tradeWindow.OnItemHover -= OnInventoryWindowItemHover;
            tradeWindow.OnItemHover += OnInventoryWindowItemHover;
            CustomSkillFrameworkMod.LogTrace("CustomSkillItemTooltipHook.AttachTradeHoverTracker: exit.");
        }


        private static void OnInventoryWindowItemHover(DaggerfallUnityItem item, DaggerfallInventoryWindow.ItemHoverLocation loc)
        {
            if (item != null)
                lastHoveredInventoryItem = item;
        }

        /// <summary>
        /// Builds or updates the secondary "Item powers:" <see cref="DaggerfallMessageBox"/> attached
        /// to <paramref name="msgBox"/> with custom material properties and custom skill enchantments.
        /// </summary>
        internal static void InjectCustomEnchantmentsIntoInfoMessageBox(DaggerfallMessageBox msgBox)
        {
            DaggerfallUnityItem matchedItem = lastHoveredInventoryItem ?? CustomMaterialInventoryUiHook.LastHoveredItem;
            if (matchedItem == null)
                return;

            CustomMaterialDefinition customMat = CustomMaterialRegistry.GetMaterialForItem(matchedItem);
            string materialTooltip = customMat != null ? CustomMaterialExporter.BuildMaterialTooltipSummary(customMat, matchedItem) : string.Empty;
            bool hasMaterialTooltip = !string.IsNullOrWhiteSpace(materialTooltip);

            List<ItemCustomSkillEnchantment> customEnchants = CustomSkillEnchantmentRegistry.HasCustomEnchantments(matchedItem)
                ? CustomSkillEnchantmentRegistry.GetEnchantmentsForItem(matchedItem)
                : new List<ItemCustomSkillEnchantment>();

            if (customEnchants.Count == 0 && !hasMaterialTooltip)
                return;

            CustomSkillFrameworkMod.LogTrace($"CustomSkillItemTooltipHook.InjectCustomEnchantmentsIntoInfoMessageBox: enter (item='{matchedItem.LongName}', uid={matchedItem.UID}, enchantCount={customEnchants.Count}, hasMaterialTooltip={hasMaterialTooltip}).");

            PartitionCustomEnchantmentLines(customEnchants, out List<string> positiveLines, out List<string> negativeLines);

            DaggerfallMessageBox existingNextBox = msgBoxNextMessageBoxField?.GetValue(msgBox) as DaggerfallMessageBox;
            List<string> existingPowerLines = ExtractExistingVanillaPowerLines(existingNextBox, matchedItem);
            List<string> orderedBodyLines = AssembleOrderedTooltipLines(materialTooltip, existingPowerLines, positiveLines, negativeLines);
            TextFile.Token[] finalTokens = BuildItemPowersTokens(orderedBodyLines);

            ApplyOrAttachItemPowersBox(msgBox, existingNextBox, matchedItem, finalTokens);
            CustomSkillFrameworkMod.LogTrace($"CustomSkillItemTooltipHook.InjectCustomEnchantmentsIntoInfoMessageBox: exit (uid={matchedItem.UID}, updatedExistingBox={existingNextBox != null}, totalLines={orderedBodyLines.Count}).");
        }

        /// <summary>
        /// Splits custom skill enchantments into positive enhancement lines and negative drain lines.
        /// </summary>
        private static void PartitionCustomEnchantmentLines(
            List<ItemCustomSkillEnchantment> customEnchants,
            out List<string> positiveLines,
            out List<string> negativeLines)
        {
            positiveLines = new List<string>();
            negativeLines = new List<string>();

            for (int i = 0; i < customEnchants.Count; i++)
            {
                ItemCustomSkillEnchantment ench = customEnchants[i];
                string skillName = CustomSkillRegistry.Definitions.TryGetValue(ench.SkillId, out CustomSkillDefinition def)
                    ? def.DisplayName
                    : ench.SkillId;

                if (ench.FortifyAmount >= 0)
                    positiveLines.Add($"Enhances skill {skillName}");
                else
                    negativeLines.Add($"Drains skill {skillName}");
            }
        }

        /// <summary>
        /// Reads existing vanilla enchantment lines from <paramref name="existingNextBox"/> when
        /// <paramref name="matchedItem"/> carries <see cref="DaggerfallUnityItem.legacyMagic"/>,
        /// skipping the header row and unresolved <c>%mpw</c> placeholders.
        /// </summary>
        private static List<string> ExtractExistingVanillaPowerLines(
            DaggerfallMessageBox existingNextBox,
            DaggerfallUnityItem matchedItem)
        {
            var existingPowerLines = new List<string>();
            if (existingNextBox == null || matchedItem.legacyMagic == null || matchedItem.legacyMagic.Length == 0)
                return existingPowerLines;

            MultiFormatTextLabel existingPowerLabel = msgBoxLabelField?.GetValue(existingNextBox) as MultiFormatTextLabel;
            if (existingPowerLabel?.TextLabels == null)
                return existingPowerLines;

            // Index 0 is the "Item powers:" header line; body lines start at index 1
            for (int i = 1; i < existingPowerLabel.TextLabels.Count; i++)
            {
                string rowText = existingPowerLabel.TextLabels[i].Text?.Trim();
                if (!string.IsNullOrEmpty(rowText) && !rowText.Contains("%mpw"))
                    existingPowerLines.Add(rowText);
            }
            return existingPowerLines;
        }

        /// <summary>
        /// Orders tooltip rows so material properties appear first, followed by vanilla positive
        /// powers, custom positive skill enhancements, vanilla side effects, and custom skill drains.
        /// </summary>
        private static List<string> AssembleOrderedTooltipLines(
            string materialTooltip,
            List<string> existingPowerLines,
            List<string> positiveLines,
            List<string> negativeLines)
        {
            var orderedBodyLines = new List<string>();
            if (!string.IsNullOrWhiteSpace(materialTooltip))
                orderedBodyLines.Add(materialTooltip);

            int sideEffectStart = existingPowerLines.Count;
            for (int i = 0; i < existingPowerLines.Count; i++)
            {
                if (IsVanillaSideEffectLine(existingPowerLines[i]))
                {
                    sideEffectStart = i;
                    break;
                }
            }

            for (int i = 0; i < sideEffectStart; i++)
                orderedBodyLines.Add(existingPowerLines[i]);

            orderedBodyLines.AddRange(positiveLines);

            for (int i = sideEffectStart; i < existingPowerLines.Count; i++)
                orderedBodyLines.Add(existingPowerLines[i]);

            orderedBodyLines.AddRange(negativeLines);
            return orderedBodyLines;
        }

        private const int MAX_POPUP_LINE_CHARS = 46;

        /// <summary>
        /// Converts ordered tooltip text rows into word-wrapped, centered <see cref="TextFile.Token"/> entries
        /// beneath the <c>"Item powers:"</c> heading so long descriptions fit cleanly inside <see cref="DaggerfallMessageBox"/>.
        /// </summary>
        internal static TextFile.Token[] BuildItemPowersTokens(List<string> orderedBodyLines)
        {
            var finalTokens = new List<TextFile.Token>(2 + orderedBodyLines.Count * 4)
            {
                TextFile.CreateTextToken("Item powers:"),
                TextFile.NewLineToken
            };

            for (int i = 0; i < orderedBodyLines.Count; i++)
            {
                List<string> wrapped = WrapTooltipLine(orderedBodyLines[i], MAX_POPUP_LINE_CHARS);
                for (int w = 0; w < wrapped.Count; w++)
                {
                    finalTokens.Add(TextFile.CreateTextToken(wrapped[w]));
                    finalTokens.Add(new TextFile.Token { formatting = TextFile.Formatting.JustifyCenter });
                }
            }

            return finalTokens.ToArray();
        }

        /// <summary>
        /// Word-wraps <paramref name="line"/> onto multiple segments of at most <paramref name="maxChars"/> characters
        /// so DFU's non-wrapping <see cref="MultiFormatTextLabel"/> never stretches off-screen.
        /// </summary>
        internal static List<string> WrapTooltipLine(string line, int maxChars)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(line))
                return result;

            string trimmed = line.Trim();
            if (trimmed.Length <= maxChars)
            {
                result.Add(trimmed);
                return result;
            }

            int start = 0;
            while (start < trimmed.Length)
            {
                while (start < trimmed.Length && trimmed[start] == ' ')
                    start++;
                if (start >= trimmed.Length)
                    break;

                int remaining = trimmed.Length - start;
                if (remaining <= maxChars)
                {
                    result.Add(trimmed.Substring(start));
                    break;
                }

                int breakAt = trimmed.LastIndexOf(' ', start + maxChars, maxChars);
                if (breakAt <= start)
                    breakAt = start + maxChars;

                result.Add(trimmed.Substring(start, breakAt - start).TrimEnd());
                start = breakAt;
            }
            return result;
        }

        /// <summary>
        /// Updates <paramref name="existingNextBox"/> in place or attaches a new secondary
        /// <see cref="DaggerfallMessageBox"/> to <paramref name="msgBox"/>.
        /// </summary>
        private static void ApplyOrAttachItemPowersBox(
            DaggerfallMessageBox msgBox,
            DaggerfallMessageBox existingNextBox,
            DaggerfallUnityItem matchedItem,
            TextFile.Token[] finalTokens)
        {
            if (existingNextBox != null)
            {
                existingNextBox.SetTextTokens(finalTokens, matchedItem, false);
            }
            else
            {
                DaggerfallMessageBox powersBox = new DaggerfallMessageBox(DaggerfallUI.UIManager, msgBox);
                powersBox.SetTextTokens(finalTokens, matchedItem, false);
                powersBox.ClickAnywhereToClose = true;
                msgBox.AddNextMessageBox(powersBox);
            }
        }


        private static bool IsVanillaSideEffectLine(string line)
        {
            if (string.IsNullOrEmpty(line))
                return false;

            return line.StartsWith("Item deteriorates", StringComparison.OrdinalIgnoreCase) ||
                   line.StartsWith("Lowers", StringComparison.OrdinalIgnoreCase) ||
                   line.StartsWith("Weakness", StringComparison.OrdinalIgnoreCase) ||
                   line.StartsWith("User takes", StringComparison.OrdinalIgnoreCase) ||
                   line.StartsWith("Extra weight", StringComparison.OrdinalIgnoreCase) ||
                   line.StartsWith("Damage", StringComparison.OrdinalIgnoreCase);
        }
    }
}
