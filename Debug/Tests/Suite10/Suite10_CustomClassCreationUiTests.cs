using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests Custom Class Creation across all 12 skill slots, vanilla skill swap-backs,
    /// summary/bonus rollout screens, and character finalization across Sections 10E and 10F.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Sections 10E-10F):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 10E.1   | Opening Custom Class skill picker          | Excludes locked hidden skills from slot choices  |
    /// | 10E.2   | Assigning All12, Primary/Major/Minor-Only  | CreateCharSummary displays all 12 chosen skills  |
    /// | 10E.3   | Mixing custom &amp; vanilla + swapping slot 0  | Swaps cleanly back to vanilla without stale data |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 10F.1   | Checking CreateCharAddBonusSkills &amp; start  | Shows 12 slots, applies +5 bonus, zeroes dummies |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite10_CustomClassCreationUiTests
    {
        private static readonly FieldInfo SkillButtonsField =
            typeof(CreateCharCustomClass).GetField("skillButtons", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo ExitBtnField =
            typeof(CreateCharCustomClass).GetField("exitButton", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo ListBoxOnUseField =
            typeof(ListBox).GetField(CustomSkillTestConstants.FIELD_ON_USE_SELECTED_ITEM, BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo SummaryRolloutField =
            typeof(CreateCharSummary).GetField(CustomSkillTestConstants.FIELD_SKILLS_ROLLOUT, BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo BonusRolloutField =
            typeof(CreateCharAddBonusSkills).GetField(CustomSkillTestConstants.FIELD_SKILLS_ROLLOUT, BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo LastNeutralizedIdField =
            typeof(CustomClassCreationHook).GetField("lastNeutralizedPlayerInstanceId", BindingFlags.Static | BindingFlags.NonPublic);
        private static readonly FieldInfo OriginalPlaceholderBaseMapField =
            typeof(CustomClassCreationHook).GetField("originalPlaceholderBaseValues", BindingFlags.Static | BindingFlags.NonPublic);

        internal static IEnumerator Run(

            Action<(int passed, int total)> addPassed,
            Action<(int passed, int total)> addTotal,
            List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite10][10E/10F] Running Custom Class Creation Stress Matrix & Bonus Rollout...");
            for (int i = 0; i < CustomSkillTestConstants.STRESS_SLOT_COUNT; i++)
            {
                CustomSkillRegistry.Register(new CustomSkillDefinition
                {
                    SkillId = Suite10_UiTestHelpers.GetStressSkillId(i),
                    DisplayName = Suite10_UiTestHelpers.GetStressSkillName(i),
                    GoverningStat = DFCareer.Stats.Intelligence,
                    StartingValuePrimary = 32,
                    StartingValueMajor = 24,
                    StartingValueMinor = 16
                });
            }

            bool[] allCustomMask = new bool[] { true, true, true, true, true, true, true, true, true, true, true, true };
            yield return RunCustomClassLayoutScenario("All12Custom", allCustomMask, false, false, addPassed, addTotal, failures);

            bool[] primaryOnlyMask = new bool[] { true, true, true, false, false, false, false, false, false, false, false, false };
            yield return RunCustomClassLayoutScenario("PrimaryOnlyCustom", primaryOnlyMask, false, false, addPassed, addTotal, failures);

            bool[] majorOnlyMask = new bool[] { false, false, false, true, true, true, false, false, false, false, false, false };
            yield return RunCustomClassLayoutScenario("MajorOnlyCustom", majorOnlyMask, false, false, addPassed, addTotal, failures);

            bool[] minorOnlyMask = new bool[] { false, false, false, false, false, false, true, true, true, true, true, true };
            yield return RunCustomClassLayoutScenario("MinorOnlyCustom", minorOnlyMask, false, false, addPassed, addTotal, failures);

            bool[] interspersedMask = new bool[] { true, false, true, false, true, false, true, false, true, false, true, false };
            yield return RunCustomClassLayoutScenario("InterspersedAllCategories", interspersedMask, true, true, addPassed, addTotal, failures);

            DaggerfallUI.Instance.PopToHUD();
            yield return null;
        }

        private static IEnumerator RunCustomClassLayoutScenario(
            string scenarioName,
            bool[] customSlotMask,
            bool testSwapBackOnSlot0,
            bool verifyFinalizationOnTempPlayer,
            Action<(int passed, int total)> addPassed,
            Action<(int passed, int total)> addTotal,
            List<string> failures)
        {
            int localPassed = 0;
            int localTotal = 0;
            var customClassWin = new CreateCharCustomClass(DaggerfallUI.UIManager);
            DaggerfallUI.UIManager.PushWindow(customClassWin);
            yield return null;

            Button[] slotButtons = SkillButtonsField?.GetValue(customClassWin) as Button[];
            if (slotButtons == null || slotButtons.Length < CustomSkillTestConstants.STRESS_SLOT_COUNT)
            {
                Debug.LogWarning($"[10E.1-Diag] [{scenarioName}] skillButtons missing on CreateCharCustomClass (count={slotButtons?.Length ?? -1}).");
                CustomSkillTestHarness.Assert(false, $"10E.1 [{scenarioName}]: skillButtons missing", ref localPassed, ref localTotal, failures);
                addPassed((localPassed, localTotal));
                addTotal((localPassed, localTotal));
                yield break;
            }

            if (testSwapBackOnSlot0)
                yield return ExecuteSlot0SwapBack(slotButtons[0], ListBoxOnUseField);

            var expectedSlotText = new string[CustomSkillTestConstants.STRESS_SLOT_COUNT];
            for (int slot = 0; slot < CustomSkillTestConstants.STRESS_SLOT_COUNT; slot++)
            {
                slotButtons[slot].TriggerMouseClick();
                yield return null;
                DaggerfallListPickerWindow picker = DaggerfallUI.UIManager?.TopWindow as DaggerfallListPickerWindow;
                if (picker == null)
                    continue;

                if (slot == 0)
                {
                    int hiddenInClassPicker = Suite10_UiTestHelpers.FindListBoxItemIndex(picker.ListBox, CustomSkillTestConstants.SKILL_NAME_HIDDEN);
                    if (hiddenInClassPicker >= 0)
                        Debug.LogWarning($"[10E.1-Diag] [{scenarioName}] Locked hidden skill appeared in Custom Class picker at index {hiddenInClassPicker}.");
                    CustomSkillTestHarness.Assert(hiddenInClassPicker < 0,
                        $"10E.1 [{scenarioName}]: Locked hidden skill must not appear in Custom Class skill picker",
                        ref localPassed, ref localTotal, failures);
                }

                SelectSlotEntry(picker, slot, customSlotMask[slot], expectedSlotText, ListBoxOnUseField);
                yield return null;
            }

            Button exitBtn = ExitBtnField?.GetValue(customClassWin) as Button;
            exitBtn?.TriggerMouseClick();
            yield return null;

            yield return VerifySummaryBonusAndFinalization(
                scenarioName, customClassWin, customSlotMask, expectedSlotText, verifyFinalizationOnTempPlayer,
                r => localPassed += r.passed, r => localTotal += r.total, failures);

            CleanupCustomClassWindows();
            yield return null;
            addPassed((localPassed, localTotal));
            addTotal((localPassed, localTotal));
        }
        private static IEnumerator ExecuteSlot0SwapBack(Button slot0Btn, FieldInfo onUseField)
        {
            slot0Btn.TriggerMouseClick();
            yield return null;
            if (DaggerfallUI.UIManager?.TopWindow is DaggerfallListPickerWindow p0)
            {
                int cIdx = Suite10_UiTestHelpers.FindListBoxItemIndex(p0.ListBox, Suite10_UiTestHelpers.GetStressSkillName(0));
                if (cIdx >= 0)
                {
                    p0.ListBox.SelectedIndex = cIdx;
                    (onUseField?.GetValue(p0.ListBox) as Delegate)?.DynamicInvoke();
                    yield return null;
                }
            }

            slot0Btn.TriggerMouseClick();
            yield return null;
            if (DaggerfallUI.UIManager?.TopWindow is DaggerfallListPickerWindow p0Swap)
            {
                int vanillaIdx = FindFirstVanillaPickerIndex(p0Swap.ListBox);
                if (vanillaIdx >= 0)
                {
                    p0Swap.ListBox.SelectedIndex = vanillaIdx;
                    (onUseField?.GetValue(p0Swap.ListBox) as Delegate)?.DynamicInvoke();
                    yield return null;
                }
            }
        }

        private static void SelectSlotEntry(
            DaggerfallListPickerWindow picker,
            int slot,
            bool useCustom,
            string[] expectedSlotText,
            FieldInfo onUseField)
        {
            if (useCustom)
            {
                string targetCustomName = Suite10_UiTestHelpers.GetStressSkillName(slot);
                int foundIdx = Suite10_UiTestHelpers.FindListBoxItemIndex(picker.ListBox, targetCustomName);
                if (foundIdx >= 0)
                {
                    expectedSlotText[slot] = targetCustomName;
                    picker.ListBox.SelectedIndex = foundIdx;
                    (onUseField?.GetValue(picker.ListBox) as Delegate)?.DynamicInvoke();
                }
            }
            else
            {
                int vanillaIdx = FindFirstVanillaPickerIndex(picker.ListBox);
                if (vanillaIdx >= 0)
                {
                    expectedSlotText[slot] = picker.ListBox.ListItems[vanillaIdx].textLabel.Text;
                    picker.ListBox.SelectedIndex = vanillaIdx;
                    (onUseField?.GetValue(picker.ListBox) as Delegate)?.DynamicInvoke();
                }
            }
        }

        private static int FindFirstVanillaPickerIndex(ListBox listBox)
        {
            for (int k = 0; k < listBox.ListItems.Count; k++)
            {
                string txt = listBox.ListItems[k].textLabel.Text;
                if (!CustomSkillRegistry.Definitions.ContainsKey(txt) && CustomSkillRegistry.FindDefinition(txt) == null)
                    return k;
            }
            return -1;
        }

        private static IEnumerator VerifySummaryBonusAndFinalization(
            string scenarioName,
            CreateCharCustomClass customClassWin,
            bool[] customSlotMask,
            string[] expectedSlotText,
            bool verifyFinalizationOnTempPlayer,
            Action<(int passed, int total)> addPassed,
            Action<(int passed, int total)> addTotal,
            List<string> failures)
        {
            int passed = 0;
            int total = 0;

            var summaryWin = new CreateCharSummary(DaggerfallUI.UIManager);
            DaggerfallUI.UIManager.PushWindow(summaryWin);
            yield return null;
            summaryWin.CharacterDocument = new CharacterDocument { career = customClassWin.CreatedClass };
            yield return null;
            yield return null;

            SkillsRollout sumRollout = SummaryRolloutField?.GetValue(summaryWin) as SkillsRollout;
            bool summaryAllMatched = Suite10_UiTestHelpers.VerifyRolloutLabels(sumRollout, expectedSlotText, out string sumMismatchDetail);
            if (!summaryAllMatched)
                Debug.LogWarning($"[10E.2-Diag] [{scenarioName}] CreateCharSummary rollout mismatch: {sumMismatchDetail}");
            CustomSkillTestHarness.Assert(summaryAllMatched,
                $"10E.2 [{scenarioName}]: CreateCharSummary rollout mismatch: {sumMismatchDetail}",
                ref passed, ref total, failures);

            var bonusWin = new CreateCharAddBonusSkills(DaggerfallUI.UIManager);
            DaggerfallUI.UIManager.PushWindow(bonusWin);
            yield return null;
            bonusWin.SetCharacterDocument(new CharacterDocument { career = customClassWin.CreatedClass }, false);
            yield return null;
            yield return null;

            SkillsRollout bonusRollout = BonusRolloutField?.GetValue(bonusWin) as SkillsRollout;
            bool bonusAllMatched = Suite10_UiTestHelpers.VerifyRolloutLabels(bonusRollout, expectedSlotText, out string bonusMismatchDetail);
            if (!bonusAllMatched)
                Debug.LogWarning($"[10F.1-Diag] [{scenarioName}] CreateCharAddBonusSkills rollout mismatch: {bonusMismatchDetail}");
            CustomSkillTestHarness.Assert(bonusAllMatched,
                $"10F.1 [{scenarioName}]: CreateCharAddBonusSkills rollout mismatch: {bonusMismatchDetail}",
                ref passed, ref total, failures);

            if (verifyFinalizationOnTempPlayer)
                VerifyOnStartGameFinalization(scenarioName, customClassWin, customSlotMask, ref passed, ref total, failures);

            addPassed((passed, total));
            addTotal((passed, total));
        }
        private static void VerifyOnStartGameFinalization(
            string scenarioName,
            CreateCharCustomClass customClassWin,
            bool[] customSlotMask,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            List<DFCareer.Skills> origPlaceholders = CharacterCreationStaging.ExportPlaceholderCareerSkills();
            int prevNeutralizedId = LastNeutralizedIdField != null ? (int)LastNeutralizedIdField.GetValue(null) : 0;
            var origBaseMap = OriginalPlaceholderBaseMapField?.GetValue(null) as Dictionary<DFCareer.Skills, short>;
            var savedBaseMap = origBaseMap != null ? new Dictionary<DFCareer.Skills, short>(origBaseMap) : new Dictionary<DFCareer.Skills, short>();

            try
            {
                var tempPlayer = new PlayerEntity(null);
                tempPlayer.Career = customClassWin.CreatedClass;

                var customPlaceholders = new List<DFCareer.Skills>();
                for (int slot = 0; slot < CustomSkillTestConstants.STRESS_SLOT_COUNT; slot++)
                {
                    if (!customSlotMask[slot])
                        continue;
                    DFCareer.Skills phSkill = CustomCreateCharCustomClassHook.GetCareerSlotSkill(tempPlayer.Career, slot);
                    if (phSkill != DFCareer.Skills.None)
                    {
                        customPlaceholders.Add(phSkill);
                        short simVal = slot == 0 ? (short)0 : (short)(30 - slot);
                        tempPlayer.Skills.SetPermanentSkillValue(phSkill, simVal);
                    }
                }

                string bonusSlotId = Suite10_UiTestHelpers.GetStressSkillId(2);
                CharacterCreationStaging.ApplyCreationSkillBonus(bonusSlotId, 5);
                CustomClassCreationHook.FinalizeCustomSkillsOnCreatedCharacter(tempPlayer);
                CustomClassCreationHook.NeutralizeAndRestorePlaceholderSkills(tempPlayer);

                var finalizationIssues = new List<string>();
                for (int slot = 0; slot < CustomSkillTestConstants.STRESS_SLOT_COUNT; slot++)
                {
                    if (!customSlotMask[slot])
                        continue;
                    string sid = Suite10_UiTestHelpers.GetStressSkillId(slot);
                    CustomSkillTier expectedTier = CustomCreateCharCustomClassHook.GetTierForSlotIndex(slot);
                    short expectedLevel = slot == 0 ? (short)1 : (slot == 2 ? (short)33 : (short)(30 - slot));
                    if (!CustomSkillRegistry.ActiveStates.TryGetValue(sid, out CustomSkillState st))
                        finalizationIssues.Add($"slot{slot}({sid}) missing state");
                    else if (st.Tier != expectedTier || st.Level != expectedLevel)
                        finalizationIssues.Add($"slot{slot}({sid}) tier={st.Tier}/{expectedTier} lvl={st.Level}/{expectedLevel}");
                }

                for (int slot = 0; slot < CustomSkillTestConstants.STRESS_SLOT_COUNT; slot++)
                {
                    if (!customSlotMask[slot])
                        continue;
                    DFCareer.Skills slotSkill = CustomCreateCharCustomClassHook.GetCareerSlotSkill(tempPlayer.Career, slot);
                    if (slotSkill == DFCareer.Skills.None || !CharacterCreationStaging.IsPlaceholderSkill(slotSkill))
                        finalizationIssues.Add($"slot{slot} careerSkill={slotSkill} not placeholder");
                }

                for (int i = 0; i < customPlaceholders.Count; i++)
                {
                    DFCareer.Skills ph = customPlaceholders[i];
                    short phVal = tempPlayer.Skills.GetPermanentSkillValue(ph);
                    if (phVal != 0 || !CharacterCreationStaging.IsPlaceholderSkill(ph))
                        finalizationIssues.Add($"placeholder {ph} val={phVal}/0 isPh={CharacterCreationStaging.IsPlaceholderSkill(ph)}");
                }

                if (CharacterCreationStaging.HasPendingCreationSlots)
                    finalizationIssues.Add("HasPendingCreationSlots=true");

                int combinedSum = SkillAdvancementFormulas.ComputeCombinedLevelUpSkillSum(tempPlayer);
                if (combinedSum <= 0)
                    finalizationIssues.Add($"combinedSum={combinedSum}/<=0");

                bool finalizationOk = finalizationIssues.Count == 0;
                if (!finalizationOk)
                    Debug.LogWarning($"[10E.3-Diag] [{scenarioName}] OnStartGame finalization failed: [{string.Join(", ", finalizationIssues)}]");
                CustomSkillTestHarness.Assert(finalizationOk,
                    $"10E.3 [{scenarioName}]: OnStartGame finalization failed: [{string.Join(", ", finalizationIssues)}]",
                    ref passed, ref total, failures);
            }
            finally
            {
                CharacterCreationStaging.SetPlaceholderCareerSkills(origPlaceholders);
                LastNeutralizedIdField?.SetValue(null, prevNeutralizedId);

                if (origBaseMap != null)
                {
                    origBaseMap.Clear();
                    foreach (var kvp in savedBaseMap)
                        origBaseMap[kvp.Key] = kvp.Value;
                }
            }
        }

        private static void CleanupCustomClassWindows()
        {
            CharacterCreationStaging.ClearPendingCreationTiers();
            while (DaggerfallUI.UIManager != null &&
                   (DaggerfallUI.UIManager.TopWindow is CreateCharCustomClass ||
                    DaggerfallUI.UIManager.TopWindow is CreateCharSummary ||
                    DaggerfallUI.UIManager.TopWindow is CreateCharAddBonusSkills ||
                    DaggerfallUI.UIManager.TopWindow is DaggerfallListPickerWindow ||
                    DaggerfallUI.UIManager.TopWindow is DaggerfallMessageBox))
            {
                DaggerfallUI.UIManager.PopWindow();
            }
            DaggerfallUI.Instance.PopToHUD();
        }
    }
}
