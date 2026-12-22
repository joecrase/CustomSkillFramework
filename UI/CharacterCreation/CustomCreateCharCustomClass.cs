using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    /// <summary>
    /// Hooks <see cref="CreateCharCustomClass"/> to present a merged vanilla and custom skill
    /// picker for all 12 primary/major/minor class slots, allocates temporary vanilla placeholder
    /// skills under the hood, and stages selected custom skills into <see cref="CharacterCreationStaging"/>.
    /// </summary>
    /// <seealso cref="CustomClassCreationHook"/>
    /// <seealso cref="CharacterCreationStaging"/>
    public static class CustomCreateCharCustomClassHook
    {
        private const int CAREER_SLOT_COUNT = 12;

        // Verified against DFU CreateCharCustomClass.cs private fields
        private static readonly FieldInfo skillButtonsField =
            typeof(CreateCharCustomClass).GetField("skillButtons", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo skillLabelsField =
            typeof(CreateCharCustomClass).GetField("skillLabels", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo skillsDictField =
            typeof(CreateCharCustomClass).GetField("skillsDict", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo skillsListField =
            typeof(CreateCharCustomClass).GetField("skillsList", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo lastSkillButtonIdField =
            typeof(CreateCharCustomClass).GetField("lastSkillButtonId", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo exitButtonField =
            typeof(CreateCharCustomClass).GetField("exitButton", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo onMouseClickField =
            typeof(BaseScreenComponent).GetField("OnMouseClick", BindingFlags.Instance | BindingFlags.NonPublic);

        private static bool isOpeningCustomPicker = false;

        private sealed class SkillChoiceEntry
        {
            public bool IsCustom;
            public DFCareer.Skills VanillaSkill;
            public CustomSkillDefinition CustomDef;
            public string DisplayName;
        }

        private static readonly HashSet<int> hookedWindowIds = new HashSet<int>();
        private static readonly List<SkillChoiceEntry> customSkillChoices = new List<SkillChoiceEntry>();
        private static readonly Dictionary<int, SkillChoiceEntry> assignedCustomSlots = new Dictionary<int, SkillChoiceEntry>();
        private static int activeSelectingSlotIndex = -1;

        public static void AttachToWindow(CreateCharCustomClass window)
        {
            if (window == null || hookedWindowIds.Contains(window.GetHashCode()))
                return;

            CustomSkillFrameworkMod.LogTrace($"CustomCreateCharCustomClassHook.AttachToWindow: enter (windowId={window.GetHashCode()}).");

            // Only proceed after CreateCharCustomClass.Setup() has instantiated skillButtons
            Button[] buttons = skillButtonsField?.GetValue(window) as Button[];
            if (buttons == null || buttons.Length == 0 || buttons[0] == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomCreateCharCustomClassHook.AttachToWindow: early exit (skillButtons not yet instantiated).");
                return;
            }

            hookedWindowIds.Add(window.GetHashCode());

            BuildCustomSkillChoices();
            if (customSkillChoices.Count == 0)
            {
                CustomSkillFrameworkMod.LogTrace("CustomCreateCharCustomClassHook.AttachToWindow: early exit (0 visible custom skill choices).");
                return;
            }

            WireCustomSkillPickers(buttons);
            WireExitButtonStaging(window);
            CustomSkillFrameworkMod.LogTrace($"CustomCreateCharCustomClassHook.AttachToWindow: exit (customChoices={customSkillChoices.Count}).");
        }

        /// <summary>
        /// Populates and alphabetically sorts <see cref="customSkillChoices"/> from non-hidden registered skills.
        /// </summary>
        private static void BuildCustomSkillChoices()
        {
            customSkillChoices.Clear();
            assignedCustomSlots.Clear();

            foreach (var kvp in CustomSkillRegistry.Definitions)
            {
                CustomSkillDefinition def = kvp.Value;
                if (def.StartHidden)
                    continue;

                customSkillChoices.Add(new SkillChoiceEntry
                {
                    IsCustom = true,
                    VanillaSkill = DFCareer.Skills.None,
                    CustomDef = def,
                    DisplayName = def.DisplayName
                });
            }

            customSkillChoices.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Attaches click listeners to the 12 skill slot buttons so <see cref="activeSelectingSlotIndex"/>
        /// tracks whichever slot the player clicked.
        /// </summary>
        private static void WireCustomSkillPickers(Button[] buttons)
        {
            for (int i = 0; i < buttons.Length; i++)

            {
                int slotIdx = i;
                Button btn = buttons[slotIdx];
                if (btn == null)
                    continue;

                btn.OnMouseClick += (sender, pos) =>
                {
                    activeSelectingSlotIndex = slotIdx;
                };
            }
        }


        private static void WireExitButtonStaging(CreateCharCustomClass window)
        {
            Button exitBtn = exitButtonField?.GetValue(window) as Button;
            if (exitBtn == null)
                return;

            if (onMouseClickField?.GetValue(exitBtn) is BaseScreenComponent.OnMouseClickHandler baseExitHandler)
            {
                onMouseClickField.SetValue(exitBtn, null);
                exitBtn.OnMouseClick += (sender, pos) =>
                {
                    CommitPendingCreationTiers(window.CreatedClass);
                    baseExitHandler.Invoke(sender, pos);
                };
            }
        }

        private static void CommitPendingCreationTiers(DFCareer createdClass)
        {
            CharacterCreationStaging.ClearPendingCreationTiers();

            foreach (var kvp in assignedCustomSlots)
            {
                int slot = kvp.Key;
                SkillChoiceEntry entry = kvp.Value;
                if (entry == null || !entry.IsCustom || entry.CustomDef == null)
                    continue;

                CustomSkillTier tier = GetTierForSlotIndex(slot);
                DFCareer.Skills placeholder = GetCareerSlotSkill(createdClass, slot);
                CharacterCreationStaging.SetPendingCreationSkill(entry.CustomDef.SkillId, tier, placeholder);
            }
        }

        /// <summary>
        /// Replaces DFU's vanilla <see cref="DaggerfallListPickerWindow"/> with an alphabetically sorted
        /// picker containing both available vanilla skills and unassigned custom skills.
        /// </summary>
        private static void PopulateMergedSkillPicker(CreateCharCustomClass window, DaggerfallListPickerWindow basePicker)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomCreateCharCustomClassHook.PopulateMergedSkillPicker: enter (slot={activeSelectingSlotIndex}).");
            var skillsList = skillsListField?.GetValue(window) as List<string>;
            var skillsDict = skillsDictField?.GetValue(window) as Dictionary<string, DFCareer.Skills>;
            if (skillsList == null || skillsDict == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomCreateCharCustomClassHook.PopulateMergedSkillPicker: early exit (skillsList or skillsDict is null).");
                return;
            }

            List<SkillChoiceEntry> mergedEntries = BuildMergedSkillEntries(skillsList, skillsDict);
            DaggerfallListPickerWindow customPicker = new DaggerfallListPickerWindow(DaggerfallUI.UIManager, window);
            customPicker.OnItemPicked += (index, itemName) =>
            {
                if (index < 0 || index >= mergedEntries.Count)
                    return;

                HandleMergedSkillPicked(window, mergedEntries[index]);
                customPicker.CloseWindow();
            };

            for (int i = 0; i < mergedEntries.Count; i++)
                customPicker.ListBox.AddItem(mergedEntries[i].DisplayName);

            isOpeningCustomPicker = true;
            try
            {
                basePicker.CloseWindow();
                DaggerfallUI.UIManager.PushWindow(customPicker);
            }
            finally
            {
                isOpeningCustomPicker = false;
            }
            CustomSkillFrameworkMod.LogTrace($"CustomCreateCharCustomClassHook.PopulateMergedSkillPicker: exit (slot={activeSelectingSlotIndex}, mergedEntries={mergedEntries.Count}).");
        }

        /// <summary>
        /// Combines available vanilla skills and unassigned custom skills into a sorted <see cref="SkillChoiceEntry"/> list.
        /// </summary>
        private static List<SkillChoiceEntry> BuildMergedSkillEntries(
            List<string> skillsList,
            Dictionary<string, DFCareer.Skills> skillsDict)
        {
            var assignedCustomIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kvp in assignedCustomSlots)
            {
                if (kvp.Key != activeSelectingSlotIndex && kvp.Value?.CustomDef != null)
                    assignedCustomIds.Add(kvp.Value.CustomDef.SkillId);
            }

            var mergedEntries = new List<SkillChoiceEntry>(skillsList.Count + customSkillChoices.Count);
            for (int i = 0; i < skillsList.Count; i++)
            {
                string vanillaName = skillsList[i];
                if (skillsDict.TryGetValue(vanillaName, out DFCareer.Skills vanillaSkill))
                {
                    mergedEntries.Add(new SkillChoiceEntry
                    {
                        IsCustom = false,
                        VanillaSkill = vanillaSkill,
                        CustomDef = null,
                        DisplayName = vanillaName
                    });
                }
            }

            for (int i = 0; i < customSkillChoices.Count; i++)
            {
                SkillChoiceEntry custom = customSkillChoices[i];
                if (!assignedCustomIds.Contains(custom.CustomDef.SkillId))
                    mergedEntries.Add(custom);
            }

            mergedEntries.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase));
            return mergedEntries;
        }

        /// <summary>
        /// Assigns the picked vanilla or custom <see cref="SkillChoiceEntry"/> to <see cref="activeSelectingSlotIndex"/>
        /// and updates the class career slots and UI button label.
        /// </summary>
        private static void HandleMergedSkillPicked(CreateCharCustomClass window, SkillChoiceEntry chosen)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomCreateCharCustomClassHook.HandleMergedSkillPicked: enter (slot={activeSelectingSlotIndex}, chosen='{chosen?.DisplayName ?? "null"}', isCustom={chosen?.IsCustom ?? false}).");

            TextLabel[] labels = skillLabelsField?.GetValue(window) as TextLabel[];
            var skillsList = skillsListField?.GetValue(window) as List<string>;
            DFCareer createdClass = window.CreatedClass;
            if (labels == null || skillsList == null || createdClass == null ||
                activeSelectingSlotIndex < 0 || activeSelectingSlotIndex >= labels.Length)
            {
                CustomSkillFrameworkMod.LogTrace("CustomCreateCharCustomClassHook.HandleMergedSkillPicked: early exit (invalid window state or slot index).");
                return;
            }

            int slot = activeSelectingSlotIndex;
            lastSkillButtonIdField?.SetValue(window, slot);

            if (!assignedCustomSlots.ContainsKey(slot) &&
                !string.IsNullOrEmpty(labels[slot].Text) &&
                !skillsList.Contains(labels[slot].Text))
            {
                skillsList.Add(labels[slot].Text);
            }

            if (!chosen.IsCustom)
            {
                AssignVanillaSkillToSlot(createdClass, labels, skillsList, slot, chosen);
                return;
            }

            DFCareer.Skills placeholder = FindUnusedVanillaPlaceholder(createdClass);
            if (placeholder == DFCareer.Skills.None)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomCreateCharCustomClassHook.HandleMergedSkillPicked: early exit (no unused vanilla placeholder available for '{chosen.CustomDef.SkillId}').");
                DaggerfallUI.MessageBox("Unable to allocate placeholder slot for custom skill.");
                return;
            }

            SetCareerSlotSkill(createdClass, slot, placeholder);
            assignedCustomSlots[slot] = chosen;
            labels[slot].Text = chosen.DisplayName;
            labels[slot].TextColor = DaggerfallUI.DaggerfallDefaultTextColor;
            CustomSkillFrameworkMod.LogTrace($"CustomCreateCharCustomClassHook.HandleMergedSkillPicked: exit (slot={slot} assigned custom '{chosen.DisplayName}' ({chosen.CustomDef.SkillId}) via placeholder {placeholder}).");
        }

        /// <summary>
        /// Assigns a vanilla skill to <paramref name="slot"/>, migrating any custom slot that was
        /// borrowing <paramref name="chosen"/>'s vanilla skill as its placeholder.
        /// </summary>
        private static void AssignVanillaSkillToSlot(
            DFCareer createdClass,
            TextLabel[] labels,
            List<string> skillsList,
            int slot,
            SkillChoiceEntry chosen)
        {
            ReleaseBorrowedPlaceholderSlot(createdClass, slot, chosen.VanillaSkill);
            assignedCustomSlots.Remove(slot);
            SetCareerSlotSkill(createdClass, slot, chosen.VanillaSkill);
            skillsList.Remove(chosen.DisplayName);
            skillsList.Sort();
            labels[slot].Text = chosen.DisplayName;
            labels[slot].TextColor = DaggerfallUI.DaggerfallDefaultTextColor;
            CustomSkillFrameworkMod.LogTrace($"CustomCreateCharCustomClassHook.AssignVanillaSkillToSlot: exit (slot={slot} assigned vanilla '{chosen.DisplayName}').");
        }

        /// <summary>
        /// Reassigns any other custom career slot currently using <paramref name="vanillaSkill"/> as its
        /// placeholder to another unused vanilla skill so the player can pick <paramref name="vanillaSkill"/> directly.
        /// </summary>
        private static void ReleaseBorrowedPlaceholderSlot(DFCareer createdClass, int targetSlot, DFCareer.Skills vanillaSkill)
        {
            foreach (var kvp in assignedCustomSlots)
            {
                int otherSlot = kvp.Key;
                if (otherSlot == targetSlot || GetCareerSlotSkill(createdClass, otherSlot) != vanillaSkill)
                    continue;

                SetCareerSlotSkill(createdClass, targetSlot, vanillaSkill);
                DFCareer.Skills replacementPlaceholder = FindUnusedVanillaPlaceholder(createdClass);
                if (replacementPlaceholder != DFCareer.Skills.None)
                {
                    SetCareerSlotSkill(createdClass, otherSlot, replacementPlaceholder);
                    CustomSkillFrameworkMod.LogTrace($"CustomCreateCharCustomClassHook.ReleaseBorrowedPlaceholderSlot: reassigned custom slot {otherSlot} placeholder from {vanillaSkill} to {replacementPlaceholder}.");
                }
                break;
            }
        }

        private static DFCareer.Skills FindUnusedVanillaPlaceholder(DFCareer career)
        {
            var used = new HashSet<DFCareer.Skills>();
            if (career != null)
            {
                for (int i = 0; i < CAREER_SLOT_COUNT; i++)
                    used.Add(GetCareerSlotSkill(career, i));
            }

            // Pass 1: Prefer non-magic vanilla skills so MightyMagick spell-casting/buying gates
            // never block a magic school that was neutralized as a hidden placeholder.
            foreach (DFCareer.Skills candidate in Enum.GetValues(typeof(DFCareer.Skills)))
            {
                if (candidate == DFCareer.Skills.None || candidate == DFCareer.Skills.Count)
                    continue;
                if (MightyMagickCompat.IsMagicSchoolSkill(candidate))
                    continue;

                if (!used.Contains(candidate))
                    return candidate;
            }

            // Pass 2: Fallback to magic schools only if all non-magic vanilla skills are occupied.
            foreach (DFCareer.Skills candidate in Enum.GetValues(typeof(DFCareer.Skills)))
            {
                if (candidate == DFCareer.Skills.None || candidate == DFCareer.Skills.Count)
                    continue;

                if (!used.Contains(candidate))
                    return candidate;
            }
            return DFCareer.Skills.None;
        }
        // Verified against DFU DFCareer.cs individual skill fields
        internal static DFCareer.Skills GetCareerSlotSkill(DFCareer career, int slot)
        {
            if (career == null)
                return DFCareer.Skills.None;
            switch (slot)
            {
                case 0: return career.PrimarySkill1;
                case 1: return career.PrimarySkill2;
                case 2: return career.PrimarySkill3;
                case 3: return career.MajorSkill1;
                case 4: return career.MajorSkill2;
                case 5: return career.MajorSkill3;
                case 6: return career.MinorSkill1;
                case 7: return career.MinorSkill2;
                case 8: return career.MinorSkill3;
                case 9: return career.MinorSkill4;
                case 10: return career.MinorSkill5;
                case 11: return career.MinorSkill6;
                default: return DFCareer.Skills.None;
            }
        }
        internal static void SetCareerSlotSkill(DFCareer career, int slot, DFCareer.Skills skill)
        {
            if (career == null)
                return;
            switch (slot)
            {
                case 0: career.PrimarySkill1 = skill; break;
                case 1: career.PrimarySkill2 = skill; break;
                case 2: career.PrimarySkill3 = skill; break;
                case 3: career.MajorSkill1 = skill; break;
                case 4: career.MajorSkill2 = skill; break;
                case 5: career.MajorSkill3 = skill; break;
                case 6: career.MinorSkill1 = skill; break;
                case 7: career.MinorSkill2 = skill; break;
                case 8: career.MinorSkill3 = skill; break;
                case 9: career.MinorSkill4 = skill; break;
                case 10: career.MinorSkill5 = skill; break;
                case 11: career.MinorSkill6 = skill; break;
            }
        }
        internal static CustomSkillTier GetTierForSlotIndex(int slot)
        {
            if (slot >= 0 && slot <= 2)
                return CustomSkillTier.Primary;
            if (slot >= 3 && slot <= 5)
                return CustomSkillTier.Major;
            return CustomSkillTier.Minor;
        }
        // Verified against CreateCharCustomClass.cs line 48 (int lastSkillButtonId) & line 284 (lastSkillButtonId = (int)sender.Tag)
        public static void HandleSkillPickerOpened(CreateCharCustomClass window, DaggerfallListPickerWindow basePicker)
        {
            if (isOpeningCustomPicker || window == null || basePicker == null)
                return;

            CustomSkillFrameworkMod.LogTrace("CustomCreateCharCustomClassHook.HandleSkillPickerOpened: enter.");

            AttachToWindow(window);
            if (customSkillChoices.Count == 0)
            {
                CustomSkillFrameworkMod.LogTrace("CustomCreateCharCustomClassHook.HandleSkillPickerOpened: early exit (0 customSkillChoices).");
                return;
            }

            int slotIdx = lastSkillButtonIdField != null
                ? Convert.ToInt32(lastSkillButtonIdField.GetValue(window))
                : activeSelectingSlotIndex;

            if (slotIdx < 0 || slotIdx >= 12)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomCreateCharCustomClassHook.HandleSkillPickerOpened: early exit (slotIdx {slotIdx} out of 0..11).");
                return;
            }

            activeSelectingSlotIndex = slotIdx;
            PopulateMergedSkillPicker(window, basePicker);
            CustomSkillFrameworkMod.LogTrace($"CustomCreateCharCustomClassHook.HandleSkillPickerOpened: exit (slotIdx={slotIdx}).");
        }


    }
}