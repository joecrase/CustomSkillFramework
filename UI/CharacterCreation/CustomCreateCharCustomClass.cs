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
    public static class CustomCreateCharCustomClassHook
    {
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
        private static readonly FieldInfo skillPickerField =
            typeof(CreateCharCustomClass).GetField("skillPicker", BindingFlags.Instance | BindingFlags.NonPublic);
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

            WireCustomSkillPickers(window, buttons);
            WireExitButtonStaging(window);
            CustomSkillFrameworkMod.LogTrace($"CustomCreateCharCustomClassHook.AttachToWindow: exit (customChoices={customSkillChoices.Count}).");
        }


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

        private static void WireCustomSkillPickers(CreateCharCustomClass window, Button[] buttons)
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


            var assignedCustomIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kvp in assignedCustomSlots)
            {
                if (kvp.Key != activeSelectingSlotIndex && kvp.Value?.CustomDef != null)
                    assignedCustomIds.Add(kvp.Value.CustomDef.SkillId);
            }

            var mergedEntries = new List<SkillChoiceEntry>();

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
                {
                    mergedEntries.Add(custom);
                }
            }

            mergedEntries.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase));

            DaggerfallListPickerWindow customPicker = new DaggerfallListPickerWindow(DaggerfallUI.UIManager, window);
            customPicker.OnItemPicked += (index, itemName) =>
            {
                if (index < 0 || index >= mergedEntries.Count)
                    return;

                SkillChoiceEntry chosen = mergedEntries[index];
                HandleMergedSkillPicked(window, chosen);
                customPicker.CloseWindow();
            };

            for (int i = 0; i < mergedEntries.Count; i++)
            {
                customPicker.ListBox.AddItem(mergedEntries[i].DisplayName);
            }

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


        private static void HandleMergedSkillPicked(CreateCharCustomClass window, SkillChoiceEntry chosen)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomCreateCharCustomClassHook.HandleMergedSkillPicked: enter (slot={activeSelectingSlotIndex}, chosen='{chosen?.DisplayName ?? "null"}', isCustom={chosen?.IsCustom ?? false}).");

            TextLabel[] labels = skillLabelsField?.GetValue(window) as TextLabel[];
            var skillsList = skillsListField?.GetValue(window) as List<string>;
            DFCareer createdClass = window.CreatedClass;
            if (labels == null || skillsList == null || createdClass == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomCreateCharCustomClassHook.HandleMergedSkillPicked: early exit (labels, skillsList, or createdClass is null).");
                return;
            }

            if (activeSelectingSlotIndex < 0 || activeSelectingSlotIndex >= labels.Length)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomCreateCharCustomClassHook.HandleMergedSkillPicked: early exit (slot {activeSelectingSlotIndex} out of range).");
                return;
            }

            int slot = activeSelectingSlotIndex;
            lastSkillButtonIdField?.SetValue(window, slot);

            if (!assignedCustomSlots.ContainsKey(slot) && !string.IsNullOrEmpty(labels[slot].Text))
            {
                if (!skillsList.Contains(labels[slot].Text))
                    skillsList.Add(labels[slot].Text);
            }
            if (!chosen.IsCustom)
            {
                // If another custom slot was borrowing chosen.VanillaSkill as its placeholder,
                // move that custom slot to a different unused vanilla skill so the player can freely pick chosen.VanillaSkill
                foreach (var kvp in assignedCustomSlots)
                {
                    int otherSlot = kvp.Key;
                    if (otherSlot == slot)
                        continue;

                    if (GetCareerSlotSkill(createdClass, otherSlot) == chosen.VanillaSkill)
                    {
                        SetCareerSlotSkill(createdClass, slot, chosen.VanillaSkill);
                        DFCareer.Skills replacementPlaceholder = FindUnusedVanillaPlaceholder(createdClass);
                        if (replacementPlaceholder != DFCareer.Skills.None)
                        {
                            SetCareerSlotSkill(createdClass, otherSlot, replacementPlaceholder);
                            CustomSkillFrameworkMod.LogTrace($"CustomCreateCharCustomClassHook.HandleMergedSkillPicked: reassigned custom slot {otherSlot} placeholder from {chosen.VanillaSkill} to {replacementPlaceholder}.");
                        }
                        break;
                    }
                }

                assignedCustomSlots.Remove(slot);
                SetCareerSlotSkill(createdClass, slot, chosen.VanillaSkill);
                skillsList.Remove(chosen.DisplayName);
                skillsList.Sort();
                labels[slot].Text = chosen.DisplayName;
                labels[slot].TextColor = DaggerfallUI.DaggerfallDefaultTextColor;
                CustomSkillFrameworkMod.LogTrace($"CustomCreateCharCustomClassHook.HandleMergedSkillPicked: exit (slot={slot} assigned vanilla '{chosen.DisplayName}').");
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

        private static DFCareer.Skills FindUnusedVanillaPlaceholder(DFCareer career)
        {
            var used = new HashSet<DFCareer.Skills>();
            if (career != null)
            {
                for (int i = 0; i < 12; i++)
                    used.Add(GetCareerSlotSkill(career, i));
            }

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