using System;
using System.Reflection;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    /// <summary>
    /// Wraps <see cref="ListBox.OnUseSelectedItem"/> on the Item Maker's secondary Fortify Skill
    /// picker so selecting a custom-skill <see cref="EnchantmentSettings"/> entry invokes
    /// <c>DaggerfallItemMakerWindow.AddEnchantmentSettings</c>, refreshes the window, and closes
    /// both pickers while delegating vanilla entries to DFU's original handler.
    /// </summary>
    /// <seealso cref="CustomSkillItemMakerHook"/>
    /// <seealso cref="CustomSkillEnchantmentRegistry"/>
    internal static class ItemMakerPickerSelectionBridge
    {
        private static readonly FieldInfo itemMakerPrimaryPickerField =
            typeof(DaggerfallItemMakerWindow).GetField("enchantmentPrimaryPicker", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly MethodInfo itemMakerAddEnchantmentSettingsMethod =
            typeof(DaggerfallItemMakerWindow).GetMethod("AddEnchantmentSettings", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo itemMakerRefreshMethod =
            typeof(DaggerfallItemMakerWindow).GetMethod("Refresh", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo listBoxOnUseSelectedField =
            typeof(ListBox).GetField(DfuReflectionKeys.FIELD_ON_USE_SELECTED_ITEM, BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>
        /// Replaces <see cref="ListBox.OnUseSelectedItem"/> on <paramref name="picker"/> once per
        /// picker instance so custom skill selections apply cleanly to <paramref name="parentItemMaker"/>.
        /// </summary>
        /// <param name="picker">The secondary <see cref="DaggerfallListPickerWindow"/> displaying fortify skills.</param>
        /// <param name="parentItemMaker">The owning <see cref="DaggerfallItemMakerWindow"/>.</param>
        internal static void WrapPickerSelectionHandler(
            DaggerfallListPickerWindow picker,
            DaggerfallItemMakerWindow parentItemMaker)
        {
            CustomSkillFrameworkMod.LogTrace($"ItemMakerPickerSelectionBridge.WrapPickerSelectionHandler: enter (hasPicker={picker != null}, hasParent={parentItemMaker != null}).");
            if (picker?.ListBox == null || parentItemMaker == null)
            {
                CustomSkillFrameworkMod.LogTrace("ItemMakerPickerSelectionBridge.WrapPickerSelectionHandler: early exit (null picker, ListBox, or parentItemMaker).");
                return;
            }

            Delegate currentDelegate = listBoxOnUseSelectedField?.GetValue(picker.ListBox) as Delegate;
            if (currentDelegate == null || currentDelegate.Method.DeclaringType == typeof(ItemMakerPickerSelectionBridge))
            {
                CustomSkillFrameworkMod.LogTrace("ItemMakerPickerSelectionBridge.WrapPickerSelectionHandler: early exit (delegate null or already wrapped).");
                return;
            }

            Delegate originalUseSelected = currentDelegate;
            listBoxOnUseSelectedField.SetValue(picker.ListBox, null);
            picker.ListBox.OnUseSelectedItem += () => HandlePickerItemSelected(picker, parentItemMaker, originalUseSelected);
            CustomSkillFrameworkMod.LogTrace("ItemMakerPickerSelectionBridge.WrapPickerSelectionHandler: exit (wrapped OnUseSelectedItem).");
        }

        /// <summary>
        /// Inspects the currently selected <see cref="ListBox.ListItem"/> when activated; applies
        /// custom skill enchantments directly or falls back to <paramref name="originalUseSelected"/>.
        /// </summary>
        private static void HandlePickerItemSelected(
            DaggerfallListPickerWindow picker,
            DaggerfallItemMakerWindow parentItemMaker,
            Delegate originalUseSelected)
        {
            int selIdx = picker.ListBox.SelectedIndex;
            ListBox.ListItem selected = (selIdx >= 0 && selIdx < picker.ListBox.ListItems.Count)
                ? picker.ListBox.ListItems[selIdx]
                : null;

            if (selected != null &&
                selected.tag is EnchantmentSettings settings &&
                !string.IsNullOrEmpty(settings.CustomParam) &&
                settings.CustomParam.StartsWith(CustomSkillEnchantmentRegistry.CustomSkillTagPrefix, StringComparison.Ordinal))
            {
                CustomSkillFrameworkMod.LogTrace($"ItemMakerPickerSelectionBridge.HandlePickerItemSelected: applying '{settings.SecondaryDisplayName}' ({settings.CustomParam}).");
                itemMakerAddEnchantmentSettingsMethod?.Invoke(parentItemMaker, new object[] { settings });
                itemMakerRefreshMethod?.Invoke(parentItemMaker, null);

                DaggerfallListPickerWindow primaryPicker = itemMakerPrimaryPickerField?.GetValue(parentItemMaker) as DaggerfallListPickerWindow;
                primaryPicker?.CloseWindow();
                picker.CloseWindow();
                return;
            }

            originalUseSelected?.DynamicInvoke();
        }
    }
}
