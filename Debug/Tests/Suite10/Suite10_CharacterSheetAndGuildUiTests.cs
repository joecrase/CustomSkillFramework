using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests Character Sheet skill tier popups and Guild Training picker UI flows across
    /// Sections 10A and 10B: verifying custom skill display, locked hidden skill exclusion,
    /// live popup appearance after unlock, alphabetical guild list sorting, and training clicks.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Sections 10A-10B):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 10A.1   | Opening Character Sheet window             | Opens CustomCharacterSheetWindow cleanly         |
    /// | 10A.2   | Clicking Primary, Major, Minor, Misc tabs  | Shows Primary/Misc skills; hides locked skills   |
    /// | 10A.3   | Unlocking hidden skill &amp; opening Primary   | Newly unlocked skill appears in Primary popup    |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 10B.1   | Opening Mages Guild training picker list   | Sorts alphabetically; hides strict hidden skill  |
    /// | 10B.2   | Clicking locked hidden skill in picker     | Shows locked warning without charging gold       |
    /// | 10B.3   | Clicking valid skill with 0 gold           | Rejects training cleanly without adding uses     |
    /// | 10B.4   | Clicking valid skill with enough gold      | Awards 10-20 practice uses or levels up skill    |
    /// | 10B.5   | Clicking skill above MaxTrainingSkill (56) | Rejects over-cap training without charging gold  |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite10_CharacterSheetAndGuildUiTests
    {
        internal static IEnumerator Run(
            PlayerEntity player,
            int origGold,
            Action<(int passed, int total)> addPassed,
            Action<(int passed, int total)> addTotal,
            List<string> failures)
        {
            yield return RunSection10A(addPassed, addTotal, failures);
            yield return RunSection10B(player, origGold, addPassed, addTotal, failures);
        }

        private static IEnumerator RunSection10A(
            Action<(int passed, int total)> addPassed,
            Action<(int passed, int total)> addTotal,
            List<string> failures)
        {
            int passed = 0;
            int total = 0;
            CustomSkillFrameworkMod.LogTrace("[Suite10][10A] Running Character Sheet & Tier Popups UI checks...");

            DaggerfallUI.PostMessage(DaggerfallUIMessages.dfuiOpenCharacterSheetWindow);
            yield return null;
            yield return null;

            IUserInterfaceWindow topSheet = DaggerfallUI.UIManager?.TopWindow;
            bool isCustomSheet = topSheet is CustomCharacterSheetWindow;
            if (!isCustomSheet)
                Debug.LogWarning($"[10A.1-Diag] Expected CustomCharacterSheetWindow, got {topSheet?.GetType().Name ?? "null"}.");
            CustomSkillTestHarness.Assert(isCustomSheet,
                $"10A.1: Expected CustomCharacterSheetWindow, got {topSheet?.GetType().Name ?? "null"}",
                ref passed, ref total, failures);

            if (topSheet is CustomCharacterSheetWindow sheetWin)
            {
                CharacterSheetTierTabCase[] tierTabs = Suite10_UiTablesAndContexts.BuildTierTabCases();
                for (int t = 0; t != tierTabs.Length; t++)
                    yield return VerifySingleTierTabPopup(sheetWin, tierTabs[t], r => passed += r.passed, r => total += r.total, failures);

                // 10A.3: Unlock hidden skill and verify it appears in Primary popup
                yield return VerifyUnlockedSkillAppearsInPrimaryPopup(sheetWin, r => passed += r.passed, r => total += r.total, failures);

                sheetWin.CloseWindow();
                yield return null;
            }

            Suite10_EndToEndUiCoroutineTests.ForceCloseAllNonHudWindows();
            yield return null;
            addPassed((passed, total));
            addTotal((passed, total));
        }

        private static IEnumerator VerifySingleTierTabPopup(
            CustomCharacterSheetWindow sheetWin,
            CharacterSheetTierTabCase tab,
            Action<(int passed, int total)> addPassed,
            Action<(int passed, int total)> addTotal,
            List<string> failures)
        {
            int passed = 0;
            int total = 0;

            Button tierBtn = Suite10_UiTestHelpers.FindButtonAtY(sheetWin, 11f, tab.ButtonY);
            if (tierBtn == null)
                Debug.LogWarning($"[10A.2-Diag] Missing {tab.TierName} Skills button on Character Sheet.");
            CustomSkillTestHarness.Assert(tierBtn != null,
                $"10A.2: Could not locate {tab.TierName} Skills button on Character Sheet",
                ref passed, ref total, failures);

            if (tierBtn != null)
            {
                tierBtn.TriggerMouseClick();
                yield return null;

                DaggerfallMessageBox popup = DaggerfallUI.UIManager?.TopWindow as DaggerfallMessageBox;
                if (popup == null)
                    Debug.LogWarning($"[10A.2-Diag] Clicking {tab.TierName} Skills button did not open popup.");
                CustomSkillTestHarness.Assert(popup != null,
                    $"10A.2: Clicking {tab.TierName} Skills button did not open DaggerfallMessageBox popup",
                    ref passed, ref total, failures);

                if (popup != null)
                {
                    ValidateTierPopupContents(popup, tab, ref passed, ref total, failures);
                    popup.CloseWindow();
                    yield return null;
                }
            }

            addPassed((passed, total));
            addTotal((passed, total));
        }

        private static void ValidateTierPopupContents(
            DaggerfallMessageBox popup,
            CharacterSheetTierTabCase tab,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            string popupText = Suite10_UiTestHelpers.ExtractMessageBoxText(popup);
            bool hiddenExcluded = popupText.IndexOf(CustomSkillTestConstants.SKILL_NAME_HIDDEN, StringComparison.Ordinal) < 0;
            if (!hiddenExcluded)
                Debug.LogWarning($"[10A.2-Diag] Locked hidden skill leaked into {tab.TierName} popup.");
            CustomSkillTestHarness.Assert(hiddenExcluded,
                $"10A.2: Locked hidden skill leaked into {tab.TierName} Skills popup",
                ref passed, ref total, failures);

            if (string.IsNullOrEmpty(tab.RequiredSkillDisplayName))
                return;

            bool expectedFound = popupText.IndexOf(tab.RequiredSkillDisplayName, StringComparison.Ordinal) >= 0;
            if (!expectedFound)
                Debug.LogWarning($"[10A.2-Diag] {tab.TierName} popup missing {tab.RequiredSkillDisplayName}.");
            CustomSkillTestHarness.Assert(expectedFound,
                $"10A.2: {tab.TierName} popup missing '{tab.RequiredSkillDisplayName}'",
                ref passed, ref total, failures);
        }

        private static IEnumerator VerifyUnlockedSkillAppearsInPrimaryPopup(
            CustomCharacterSheetWindow sheetWin,
            Action<(int passed, int total)> addPassed,
            Action<(int passed, int total)> addTotal,
            List<string> failures)
        {
            int passed = 0;
            int total = 0;

            SkillUnlockManager.UnlockSkill(CustomSkillTestHarness.TestHiddenSkill, showNotification: false);
            Button primaryBtnAfterUnlock = Suite10_UiTestHelpers.FindButtonAtY(sheetWin, 11f, 106f);
            if (primaryBtnAfterUnlock != null)
            {
                primaryBtnAfterUnlock.TriggerMouseClick();
                yield return null;
                if (DaggerfallUI.UIManager?.TopWindow is DaggerfallMessageBox unlockedPopup)
                {
                    string unlockedText = Suite10_UiTestHelpers.ExtractMessageBoxText(unlockedPopup);
                    bool unlockedVisible = unlockedText.IndexOf(CustomSkillTestConstants.SKILL_NAME_HIDDEN, StringComparison.Ordinal) >= 0;
                    if (!unlockedVisible)
                        Debug.LogWarning("[10A.3-Diag] Newly unlocked hidden skill missing from Primary popup.");
                    CustomSkillTestHarness.Assert(unlockedVisible,
                        $"10A.3: Newly unlocked skill '{CustomSkillTestConstants.SKILL_NAME_HIDDEN}' did not appear in Primary popup",
                        ref passed, ref total, failures);
                    unlockedPopup.CloseWindow();
                    yield return null;
                }
            }

            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].IsUnlocked = false;
            SkillUnlockManager.RecomputeLockedSkillCount();
            addPassed((passed, total));
            addTotal((passed, total));
        }

        private static IEnumerator RunSection10B(
            PlayerEntity player,
            int origGold,
            Action<(int passed, int total)> addPassed,
            Action<(int passed, int total)> addTotal,
            List<string> failures)
        {
            int passed = 0;
            int total = 0;
            CustomSkillFrameworkMod.LogTrace("[Suite10][10B] Running Guild Training Picker & Execution UI checks...");

            IGuild magesGuild = new MagesGuild();
            if (magesGuild != null && player != null)
            {
                var trainingService = new DaggerfallGuildServiceTraining(DaggerfallUI.UIManager, GuildNpcServices.MG_Training, magesGuild);
                if (DaggerfallUI.UIManager.TopWindow is DaggerfallMessageBox)
                    DaggerfallUI.UIManager.PopWindow();

                DaggerfallListPickerWindow trainPicker = PushGuildTrainingPicker(trainingService);
                yield return null;

                // 10B.1: Alphabetical ordering & hidden skill filtering
                int idxAaa = Suite10_UiTestHelpers.FindListBoxItemIndex(trainPicker.ListBox, CustomSkillTestConstants.SKILL_NAME_UI_A);
                int idxDestruction = Suite10_UiTestHelpers.FindListBoxItemIndex(trainPicker.ListBox, CustomSkillTestConstants.VANILLA_SKILL_DESTRUCTION);
                int idxHiddenExcluded = Suite10_UiTestHelpers.FindListBoxItemIndex(trainPicker.ListBox, CustomSkillTestConstants.SKILL_NAME_HIDDEN);
                int idxZzzLocked = Suite10_UiTestHelpers.FindListBoxItemIndex(trainPicker.ListBox, CustomSkillTestConstants.SKILL_NAME_LOCKED_TRAIN);
                bool pickerOrderOk = idxAaa == 0 && idxDestruction > idxAaa && idxHiddenExcluded < 0 && idxZzzLocked > idxDestruction;
                if (!pickerOrderOk)
                    Debug.LogWarning($"[10B.1-Diag] Guild picker ordering/filtering failed: Aaa={idxAaa}, Destr={idxDestruction}, Hidden={idxHiddenExcluded}, Zzz={idxZzzLocked}.");
                CustomSkillTestHarness.Assert(pickerOrderOk,
                    $"10B.1: Guild training picker ordering/filtering failed (Aaa={idxAaa}, Destr={idxDestruction}, Hidden={idxHiddenExcluded}, ZzzLocked={idxZzzLocked})",
                    ref passed, ref total, failures);

                if (DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime() < 800)
                    DaggerfallUnity.Instance.WorldTime.Now.RaiseTime(14 * 3600);
                CustomGuildTrainingConfig.TrainingHours = 0;

                trainPicker.CloseWindow();
                yield return null;

                // 10B.2–10B.5: Locked hidden skill, 0-gold rejection, valid training, and over-cap rejection (table-driven)
                int ampleGold = Math.Max(origGold, 500000);
                GuildTrainingClickCase[] clickCases = Suite10_UiTablesAndContexts.BuildGuildClickCases(ampleGold);
                for (int i = 0; i != clickCases.Length; i++)
                    yield return VerifyGuildTrainingClickCase(player, trainingService, clickCases[i], r => passed += r.passed, r => total += r.total, failures);

                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 35;
            }

            Suite10_EndToEndUiCoroutineTests.ForceCloseAllNonHudWindows();
            yield return null;
            addPassed((passed, total));
            addTotal((passed, total));
        }

        private static DaggerfallListPickerWindow PushGuildTrainingPicker(DaggerfallGuildServiceTraining trainingService)
        {
            var picker = new DaggerfallListPickerWindow(DaggerfallUI.UIManager, trainingService);
            picker.ListBox.AddItem(CustomSkillTestConstants.VANILLA_SKILL_DESTRUCTION);
            picker.ListBox.AddItem(CustomSkillTestConstants.VANILLA_SKILL_MYSTICISM);
            DaggerfallUI.UIManager.PushWindow(picker);
            return picker;
        }

        private static IEnumerator VerifyGuildTrainingClickCase(
            PlayerEntity player,
            DaggerfallGuildServiceTraining trainingService,
            GuildTrainingClickCase c,
            Action<(int passed, int total)> addPassed,
            Action<(int passed, int total)> addTotal,
            List<string> failures)
        {
            int passed = 0;
            int total = 0;
            DaggerfallListPickerWindow picker = PushGuildTrainingPicker(trainingService);
            yield return null;

            int idx = Suite10_UiTestHelpers.FindListBoxItemIndex(picker.ListBox, c.SkillDisplayName);
            if (idx >= 0)
            {
                CustomSkillState st = CustomSkillRegistry.ActiveStates[c.SkillId];
                st.Level = c.StagedLevel;
                st.Uses = 0;
                player.GoldPieces = c.StagedGold;
                player.TimeOfLastSkillTraining = 0;
                FieldInfo trainOnUseField = typeof(ListBox).GetField(CustomSkillTestConstants.FIELD_ON_USE_SELECTED_ITEM, BindingFlags.Instance | BindingFlags.NonPublic);
                picker.ListBox.SelectedIndex = idx;
                (trainOnUseField?.GetValue(picker.ListBox) as Delegate)?.DynamicInvoke();
                yield return null;
                bool ok = EvaluateGuildClickOutcome(player, st, c, out string diagMsg);
                if (!ok)
                    Debug.LogWarning($"[{c.TestId}-Diag] {c.Label} failed: {diagMsg}");
                CustomSkillTestHarness.Assert(ok,
                $"{c.TestId}: Selecting {c.Label} failed ({diagMsg})",
                ref passed, ref total, failures);
                while (DaggerfallUI.UIManager.TopWindow is DaggerfallMessageBox)
                    DaggerfallUI.UIManager.PopWindow();
                yield return null;
            }
            if (DaggerfallUI.UIManager?.TopWindow == picker)
                picker.CloseWindow();
            yield return null;
            addPassed((passed, total));
            addTotal((passed, total));
        }
        private static bool EvaluateGuildClickOutcome(PlayerEntity player, CustomSkillState st, GuildTrainingClickCase c, out string diagMsg)
        {
            if (c.ExpectLockedPopup)
            {
                DaggerfallMessageBox lockedBox = DaggerfallUI.UIManager?.TopWindow as DaggerfallMessageBox;
                string lockedMsg = lockedBox != null ? Suite10_UiTestHelpers.ExtractMessageBoxText(lockedBox) : string.Empty;
                diagMsg = $"msg='{lockedMsg}', gold={player.GoldPieces}/{c.StagedGold}, uses={st.Uses}";
                return lockedBox != null && lockedMsg.IndexOf("Cannot train ZzzLockedTrainSkill yet.", StringComparison.Ordinal) >= 0 &&
                player.GoldPieces == c.StagedGold && st.Uses == 0;
            }
            if (c.ExpectTrainingGain)
            {
                diagMsg = $"uses={st.Uses}, level={st.Level}/{c.StagedLevel}";
                return (st.Uses >= 10 && st.Uses <= 20) || st.Level > c.StagedLevel;
            }
            diagMsg = $"gold={player.GoldPieces}/{c.StagedGold}, uses={st.Uses}/0";
            return player.GoldPieces == c.StagedGold && st.Uses == 0;
        }
    }
}
