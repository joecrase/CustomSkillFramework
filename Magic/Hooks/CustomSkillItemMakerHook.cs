using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    public static class CustomSkillItemMakerHook
    {
        private const int CustomFortifyEnchantmentCost = 600;

        private static readonly FieldInfo itemMakerPowersListField =
            typeof(DaggerfallItemMakerWindow).GetField("powersList", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo itemMakerPrimaryPickerField =
            typeof(DaggerfallItemMakerWindow).GetField("enchantmentPrimaryPicker", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo itemMakerSecondaryPickerField =
            typeof(DaggerfallItemMakerWindow).GetField("enchantmentSecondaryPicker", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly MethodInfo itemMakerAddEnchantmentSettingsMethod =
            typeof(DaggerfallItemMakerWindow).GetMethod("AddEnchantmentSettings", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo itemMakerRefreshMethod =
            typeof(DaggerfallItemMakerWindow).GetMethod("Refresh", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo listBoxOnUseSelectedField =
            typeof(ListBox).GetField(DfuReflectionKeys.FIELD_ON_USE_SELECTED_ITEM, BindingFlags.Instance | BindingFlags.NonPublic);

        private static bool isHooked = false;

        public static void Initialize()
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillItemMakerHook.Initialize: enter (alreadyHooked={isHooked}).");
            if (isHooked)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillItemMakerHook.Initialize: early exit (already initialized).");
                return;
            }

            WindowRouter.OnListPickerOver<DaggerfallItemMakerWindow>(picker =>
            {
                if (picker.PreviousWindow is DaggerfallItemMakerWindow parentItemMaker)
                    TryInjectCustomSkillsIntoFortifyPicker(picker, parentItemMaker);
            });

            isHooked = true;
            CustomSkillFrameworkMod.LogTrace("CustomSkillItemMakerHook.Initialize: exit (initialized=true).");
        }


        internal static void TryInjectCustomSkillsIntoFortifyPicker(
            DaggerfallListPickerWindow picker,
            DaggerfallItemMakerWindow parentItemMaker)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillItemMakerHook.TryInjectCustomSkillsIntoFortifyPicker: enter (items={picker?.ListBox?.ListItems.Count ?? -1}, customDefs={CustomSkillRegistry.Definitions.Count}).");

            if (picker.ListBox == null || picker.ListBox.ListItems.Count == 0 || CustomSkillRegistry.Definitions.Count == 0)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillItemMakerHook.TryInjectCustomSkillsIntoFortifyPicker: early exit (empty picker or 0 registered custom skills).");
                return;
            }

            DaggerfallListPickerWindow secondaryPicker = itemMakerSecondaryPickerField?.GetValue(parentItemMaker) as DaggerfallListPickerWindow;
            if (secondaryPicker != null && picker != secondaryPicker)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillItemMakerHook.TryInjectCustomSkillsIntoFortifyPicker: early exit (picker is not secondaryPicker).");
                return;
            }

            ListBox.ListItem firstItem = picker.ListBox.ListItems.First();
            if (!(firstItem.tag is EnchantmentSettings firstSettings))
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillItemMakerHook.TryInjectCustomSkillsIntoFortifyPicker: early exit (first item tag is not EnchantmentSettings).");
                return;
            }

            bool isEnhanceSkillPicker =
                (!string.IsNullOrEmpty(firstSettings.PrimaryDisplayName) &&
                 firstSettings.PrimaryDisplayName.IndexOf("Skill", StringComparison.OrdinalIgnoreCase) >= 0) ||
                (!string.IsNullOrEmpty(firstSettings.EffectKey) &&
                 firstSettings.EffectKey.IndexOf("Skill", StringComparison.OrdinalIgnoreCase) >= 0);
            if (!isEnhanceSkillPicker)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillItemMakerHook.TryInjectCustomSkillsIntoFortifyPicker: early exit (not Enhance Skill picker: Primary='{firstSettings.PrimaryDisplayName}').");
                return;
            }


            HashSet<string> alreadyAddedCustomParams = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            EnchantmentListPicker powersList = itemMakerPowersListField?.GetValue(parentItemMaker) as EnchantmentListPicker;
            if (powersList != null)
            {
                EnchantmentSettings[] currentPowers = powersList.GetEnchantments();
                if (currentPowers != null)
                {
                    for (int i = 0; i < currentPowers.Length; i++)
                    {
                        if (!string.IsNullOrEmpty(currentPowers[i].CustomParam))
                            alreadyAddedCustomParams.Add(currentPowers[i].CustomParam);
                    }
                }
            }

            List<KeyValuePair<string, object>> combinedEntries = new List<KeyValuePair<string, object>>();
            for (int i = 0; i < picker.ListBox.ListItems.Count; i++)
            {
                ListBox.ListItem existing = picker.ListBox.ListItems[i];
                combinedEntries.Add(new KeyValuePair<string, object>(existing.textLabel.Text, existing.tag));
            }

            int addedCustomCount = 0;
            foreach (KeyValuePair<string, CustomSkillDefinition> kvp in CustomSkillRegistry.Definitions)
            {
                CustomSkillDefinition def = kvp.Value;
                if (!SkillUnlockManager.IsSkillUnlocked(def.SkillId))
                    continue;

                string customParam = CustomSkillEnchantmentRegistry.CustomSkillTagPrefix + def.SkillId;
                if (alreadyAddedCustomParams.Contains(customParam))
                    continue;

                EnchantmentSettings customTag = new EnchantmentSettings
                {
                    Version = firstSettings.Version,
                    EffectKey = firstSettings.EffectKey,
                    CustomParam = customParam,
                    PrimaryDisplayName = firstSettings.PrimaryDisplayName,
                    SecondaryDisplayName = def.DisplayName,
                    EnchantCost = firstSettings.EnchantCost > 0 ? firstSettings.EnchantCost : CustomFortifyEnchantmentCost
                };
                combinedEntries.Add(new KeyValuePair<string, object>(def.DisplayName, customTag));
                addedCustomCount++;
            }

            if (addedCustomCount == 0)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillItemMakerHook.TryInjectCustomSkillsIntoFortifyPicker: early exit (0 unlocked/unadded custom skills eligible).");
                return;
            }

            combinedEntries.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase));
            picker.ListBox.ClearItems();
            for (int i = 0; i < combinedEntries.Count; i++)
            {
                picker.ListBox.AddItem(combinedEntries[i].Key, out ListBox.ListItem addedItem);
                addedItem.tag = combinedEntries[i].Value;
            }

            Delegate currentDelegate = listBoxOnUseSelectedField?.GetValue(picker.ListBox) as Delegate;
            if (currentDelegate != null && currentDelegate.Method.DeclaringType != typeof(CustomSkillItemMakerHook))
            {
                Delegate originalUseSelected = currentDelegate;
                listBoxOnUseSelectedField.SetValue(picker.ListBox, null);
                picker.ListBox.OnUseSelectedItem += () =>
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
                        CustomSkillFrameworkMod.LogTrace($"CustomSkillItemMakerHook (OnUseSelectedItem): selected '{settings.SecondaryDisplayName}' ({settings.CustomParam}).");
                        itemMakerAddEnchantmentSettingsMethod?.Invoke(parentItemMaker, new object[] { settings });
                        itemMakerRefreshMethod?.Invoke(parentItemMaker, null);
                        DaggerfallListPickerWindow primaryPicker = itemMakerPrimaryPickerField?.GetValue(parentItemMaker) as DaggerfallListPickerWindow;
                        primaryPicker?.CloseWindow();
                        picker.CloseWindow();
                        return;
                    }
                    originalUseSelected?.DynamicInvoke();
                };
            }
            CustomSkillFrameworkMod.LogTrace($"CustomSkillItemMakerHook.TryInjectCustomSkillsIntoFortifyPicker: exit (addedCustomCount={addedCustomCount}, totalItems={combinedEntries.Count}).");
        }

    }
}
