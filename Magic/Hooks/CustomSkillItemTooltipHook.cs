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
    public static class CustomSkillItemTooltipHook
    {
        private static readonly FieldInfo msgBoxLabelField =
            typeof(DaggerfallMessageBox).GetField("label", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo msgBoxNextMessageBoxField =
            typeof(DaggerfallMessageBox).GetField("nextMessageBox", BindingFlags.Instance | BindingFlags.NonPublic);

        private static bool isHooked = false;
        private static DaggerfallUnityItem lastHoveredInventoryItem = null;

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

        internal static void AttachInventoryHoverTracker(DaggerfallInventoryWindow invWindow)
        {
            if (invWindow == null)
                return;

            lastHoveredInventoryItem = null;
            invWindow.OnItemHover -= OnInventoryWindowItemHover;
            invWindow.OnItemHover += OnInventoryWindowItemHover;
        }

        internal static void AttachTradeHoverTracker(DaggerfallTradeWindow tradeWindow)
        {
            if (tradeWindow == null)
                return;

            lastHoveredInventoryItem = null;
            tradeWindow.OnItemHover -= OnInventoryWindowItemHover;
            tradeWindow.OnItemHover += OnInventoryWindowItemHover;
        }


        private static void OnInventoryWindowItemHover(DaggerfallUnityItem item, DaggerfallInventoryWindow.ItemHoverLocation loc)
        {
            if (item != null)
                lastHoveredInventoryItem = item;
        }

        internal static void InjectCustomEnchantmentsIntoInfoMessageBox(DaggerfallMessageBox msgBox)
        {
            DaggerfallUnityItem matchedItem = lastHoveredInventoryItem;
            if (matchedItem == null)
                return;

            CustomMaterialDefinition customMat = CustomMaterialRegistry.GetMaterialForItem(matchedItem);
            string materialTooltip = customMat != null ? CustomMaterialRegistry.BuildMaterialTooltipSummary(customMat) : string.Empty;
            bool hasMaterialTooltip = !string.IsNullOrWhiteSpace(materialTooltip);

            List<ItemCustomSkillEnchantment> customEnchants = CustomSkillEnchantmentRegistry.HasCustomEnchantments(matchedItem)
                ? CustomSkillEnchantmentRegistry.GetEnchantmentsForItem(matchedItem)
                : new List<ItemCustomSkillEnchantment>();

            if (customEnchants.Count == 0 && !hasMaterialTooltip)
                return;

            CustomSkillFrameworkMod.LogTrace($"CustomSkillItemTooltipHook.InjectCustomEnchantmentsIntoInfoMessageBox: enter (item='{matchedItem.LongName}', uid={matchedItem.UID}, enchantCount={customEnchants.Count}, hasMaterialTooltip={hasMaterialTooltip}).");

            List<string> positiveLines = new List<string>();
            List<string> negativeLines = new List<string>();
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

            DaggerfallMessageBox existingNextBox = msgBoxNextMessageBoxField?.GetValue(msgBox) as DaggerfallMessageBox;
            List<string> existingPowerLines = new List<string>();

            if (existingNextBox != null && matchedItem.legacyMagic != null && matchedItem.legacyMagic.Length > 0)
            {
                MultiFormatTextLabel existingPowerLabel = msgBoxLabelField?.GetValue(existingNextBox) as MultiFormatTextLabel;
                if (existingPowerLabel?.TextLabels != null)
                {
                    for (int i = 1; i < existingPowerLabel.TextLabels.Count; i++)
                    {
                        string rowText = existingPowerLabel.TextLabels[i].Text?.Trim();
                        if (!string.IsNullOrEmpty(rowText) && !rowText.Contains("%mpw"))
                            existingPowerLines.Add(rowText);
                    }
                }
            }

            List<string> orderedBodyLines = new List<string>();
            if (hasMaterialTooltip)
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

            List<TextFile.Token> finalTokens = new List<TextFile.Token>
            {
                TextFile.CreateTextToken("Item powers:"),
                TextFile.NewLineToken
            };

            for (int i = 0; i < orderedBodyLines.Count; i++)
            {
                finalTokens.Add(TextFile.CreateTextToken(orderedBodyLines[i]));
                finalTokens.Add(new TextFile.Token { formatting = TextFile.Formatting.JustifyCenter });
            }

            if (existingNextBox != null)
            {
                existingNextBox.SetTextTokens(finalTokens.ToArray(), matchedItem, false);
            }
            else
            {
                DaggerfallMessageBox powersBox = new DaggerfallMessageBox(DaggerfallUI.UIManager, msgBox);
                powersBox.SetTextTokens(finalTokens.ToArray(), matchedItem, false);
                powersBox.ClickAnywhereToClose = true;
                msgBox.AddNextMessageBox(powersBox);
            }
            CustomSkillFrameworkMod.LogTrace($"CustomSkillItemTooltipHook.InjectCustomEnchantmentsIntoInfoMessageBox: exit (uid={matchedItem.UID}, updatedExistingBox={existingNextBox != null}, totalLines={orderedBodyLines.Count}).");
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
