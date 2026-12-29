using System;
using System.Collections.Generic;
using System.Reflection;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    /// <summary>
    /// Intercepts secondary Fortify Skill pickers opened from <see cref="DaggerfallItemMakerWindow"/>,
    /// injects unlocked custom skills alongside vanilla skills sorted alphabetically, and wires
    /// selection handling through <see cref="ItemMakerPickerSelectionBridge"/>.
    /// </summary>
    /// <seealso cref="ItemMakerPickerSelectionBridge"/>
    /// <seealso cref="CustomSkillEnchantmentRegistry"/>
    public static class CustomSkillItemMakerHook
    {
        private const int CustomFortifyEnchantmentCost = 600;

        private static readonly FieldInfo itemMakerPowersListField =
            typeof(DaggerfallItemMakerWindow).GetField("powersList", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo itemMakerSecondaryPickerField =
            typeof(DaggerfallItemMakerWindow).GetField("enchantmentSecondaryPicker", BindingFlags.Instance | BindingFlags.NonPublic);

        private static bool isHooked = false;

        /// <summary>
        /// Subscribes to <see cref="WindowRouter.OnListPickerOver{T}"/> for
        /// <see cref="DaggerfallItemMakerWindow"/> once per session.
        /// </summary>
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

        /// <summary>
        /// Populates <paramref name="picker"/> with unlocked custom skills if it is the Item Maker's
        /// secondary Enhance Skill picker, then attaches <see cref="ItemMakerPickerSelectionBridge"/>.
        /// </summary>
        internal static void TryInjectCustomSkillsIntoFortifyPicker(
            DaggerfallListPickerWindow picker,
            DaggerfallItemMakerWindow parentItemMaker)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillItemMakerHook.TryInjectCustomSkillsIntoFortifyPicker: enter (items={picker?.ListBox?.ListItems.Count ?? -1}, customDefs={CustomSkillRegistry.Definitions.Count}).");

            if (!TryGetEnhanceSkillTemplate(picker, parentItemMaker, out EnchantmentSettings firstSettings))
                return;

            HashSet<string> alreadyAddedCustomParams = CollectAlreadyAddedCustomParams(parentItemMaker);
            List<KeyValuePair<string, object>> combinedEntries = BuildSortedPickerEntries(
                picker.ListBox,
                firstSettings,
                alreadyAddedCustomParams,
                out int addedCustomCount);

            if (addedCustomCount == 0)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillItemMakerHook.TryInjectCustomSkillsIntoFortifyPicker: early exit (0 unlocked/unadded custom skills eligible).");
                return;
            }

            picker.ListBox.ClearItems();
            for (int i = 0; i < combinedEntries.Count; i++)
            {
                picker.ListBox.AddItem(combinedEntries[i].Key, out ListBox.ListItem addedItem);
                addedItem.tag = combinedEntries[i].Value;
            }

            ItemMakerPickerSelectionBridge.WrapPickerSelectionHandler(picker, parentItemMaker);
            CustomSkillFrameworkMod.LogTrace($"CustomSkillItemMakerHook.TryInjectCustomSkillsIntoFortifyPicker: exit (addedCustomCount={addedCustomCount}, totalItems={combinedEntries.Count}).");
        }

        /// <summary>
        /// Validates that <paramref name="picker"/> is a non-empty secondary Enhance Skill picker
        /// and extracts its first <see cref="EnchantmentSettings"/> entry as a template.
        /// </summary>
        private static bool TryGetEnhanceSkillTemplate(
            DaggerfallListPickerWindow picker,
            DaggerfallItemMakerWindow parentItemMaker,
            out EnchantmentSettings template)
        {
            template = default;
            if (picker?.ListBox == null || picker.ListBox.ListItems.Count == 0 || CustomSkillRegistry.Definitions.Count == 0)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillItemMakerHook.TryGetEnhanceSkillTemplate: early exit (empty picker or 0 registered custom skills).");
                return false;
            }

            DaggerfallListPickerWindow secondaryPicker = itemMakerSecondaryPickerField?.GetValue(parentItemMaker) as DaggerfallListPickerWindow;
            if (secondaryPicker != null && picker != secondaryPicker)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillItemMakerHook.TryGetEnhanceSkillTemplate: early exit (picker is not secondaryPicker).");
                return false;
            }

            ListBox.ListItem firstItem = picker.ListBox.ListItems[0];
            if (!(firstItem.tag is EnchantmentSettings firstSettings))
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillItemMakerHook.TryGetEnhanceSkillTemplate: early exit (first item tag is not EnchantmentSettings).");
                return false;
            }

            bool isEnhanceSkillPicker =
                (!string.IsNullOrEmpty(firstSettings.PrimaryDisplayName) &&
                 firstSettings.PrimaryDisplayName.IndexOf("Skill", StringComparison.OrdinalIgnoreCase) >= 0) ||
                (!string.IsNullOrEmpty(firstSettings.EffectKey) &&
                 firstSettings.EffectKey.IndexOf("Skill", StringComparison.OrdinalIgnoreCase) >= 0);

            if (!isEnhanceSkillPicker)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillItemMakerHook.TryGetEnhanceSkillTemplate: early exit (not Enhance Skill picker: Primary='{firstSettings.PrimaryDisplayName}').");
                return false;
            }

            template = firstSettings;
            return true;
        }

        /// <summary>
        /// Collects all <see cref="EnchantmentSettings.CustomParam"/> values already added to
        /// <paramref name="parentItemMaker"/>'s active enchantment list to prevent duplicate entries.
        /// </summary>
        private static HashSet<string> CollectAlreadyAddedCustomParams(DaggerfallItemMakerWindow parentItemMaker)
        {
            var alreadyAdded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            EnchantmentListPicker powersList = itemMakerPowersListField?.GetValue(parentItemMaker) as EnchantmentListPicker;
            EnchantmentSettings[] currentPowers = powersList?.GetEnchantments();
            if (currentPowers == null)
                return alreadyAdded;

            for (int i = 0; i < currentPowers.Length; i++)
            {
                if (!string.IsNullOrEmpty(currentPowers[i].CustomParam))
                    alreadyAdded.Add(currentPowers[i].CustomParam);
            }
            return alreadyAdded;
        }

        /// <summary>
        /// Combines existing <paramref name="listBox"/> items with unlocked, unadded custom skill
        /// entries cloned from <paramref name="template"/> and returns the merged list sorted alphabetically.
        /// </summary>
        private static List<KeyValuePair<string, object>> BuildSortedPickerEntries(
            ListBox listBox,
            EnchantmentSettings template,
            HashSet<string> alreadyAddedCustomParams,
            out int addedCustomCount)
        {
            var combinedEntries = new List<KeyValuePair<string, object>>(listBox.ListItems.Count + CustomSkillRegistry.Definitions.Count);
            for (int i = 0; i < listBox.ListItems.Count; i++)
            {
                ListBox.ListItem existing = listBox.ListItems[i];
                combinedEntries.Add(new KeyValuePair<string, object>(existing.textLabel.Text, existing.tag));
            }

            addedCustomCount = 0;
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
                    Version = template.Version,
                    EffectKey = template.EffectKey,
                    CustomParam = customParam,
                    PrimaryDisplayName = template.PrimaryDisplayName,
                    SecondaryDisplayName = def.DisplayName,
                    EnchantCost = template.EnchantCost > 0 ? template.EnchantCost : CustomFortifyEnchantmentCost
                };
                combinedEntries.Add(new KeyValuePair<string, object>(def.DisplayName, customTag));
                addedCustomCount++;
            }

            combinedEntries.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase));
            return combinedEntries;
        }
    }
}
