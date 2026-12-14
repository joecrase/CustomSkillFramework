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
                float[] tierButtonYs = new float[] { 106f, 116f, 126f, 136f };
                string[] tierNames = new string[] { "Primary", "Major", "Minor", "Miscellaneous" };

                for (int t = 0; t < tierButtonYs.Length; t++)
                {
                    Button tierBtn = Suite10_UiTestHelpers.FindButtonAtY(sheetWin, 11f, tierButtonYs[t]);
                    if (tierBtn == null)
                        Debug.LogWarning($"[10A.2-Diag] Missing {tierNames[t]} Skills button on Character Sheet.");
                    CustomSkillTestHarness.Assert(tierBtn != null,
                        $"10A.2: Could not locate {tierNames[t]} Skills button on Character Sheet",
                        ref passed, ref total, failures);

                    if (tierBtn != null)
                    {
                        tierBtn.TriggerMouseClick();
                        yield return null;

                        DaggerfallMessageBox popup = DaggerfallUI.UIManager?.TopWindow as DaggerfallMessageBox;
                        if (popup == null)
                            Debug.LogWarning($"[10A.2-Diag] Clicking {tierNames[t]} Skills button did not open popup.");
                        CustomSkillTestHarness.Assert(popup != null,
                            $"10A.2: Clicking {tierNames[t]} Skills button did not open DaggerfallMessageBox popup",
                            ref passed, ref total, failures);

                        if (popup != null)
                        {
                            string popupText = Suite10_UiTestHelpers.ExtractMessageBoxText(popup);
                            bool hiddenExcluded = popupText.IndexOf(CustomSkillTestConstants.SKILL_NAME_HIDDEN, StringComparison.Ordinal) < 0;
                            if (!hiddenExcluded)
                                Debug.LogWarning($"[10A.2-Diag] Locked hidden skill leaked into {tierNames[t]} popup.");
                            CustomSkillTestHarness.Assert(hiddenExcluded,
                                $"10A.2: Locked hidden skill leaked into {tierNames[t]} Skills popup",
                                ref passed, ref total, failures);

                            if (t == 0)
                            {
                                bool primFound = popupText.IndexOf(CustomSkillTestConstants.SKILL_NAME_UI_A, StringComparison.Ordinal) >= 0;
                                if (!primFound)
                                    Debug.LogWarning($"[10A.2-Diag] Primary popup missing {CustomSkillTestConstants.SKILL_NAME_UI_A}.");
                                CustomSkillTestHarness.Assert(primFound,
                                    $"10A.2: Primary popup missing '{CustomSkillTestConstants.SKILL_NAME_UI_A}'",
                                    ref passed, ref total, failures);
                            }
                            else if (t == 3)
                            {
                                bool miscFound = popupText.IndexOf(CustomSkillTestConstants.SKILL_NAME_UI_B, StringComparison.Ordinal) >= 0;
                                if (!miscFound)
                                    Debug.LogWarning($"[10A.2-Diag] Misc popup missing {CustomSkillTestConstants.SKILL_NAME_UI_B}.");
                                CustomSkillTestHarness.Assert(miscFound,
                                    $"10A.2: Miscellaneous popup missing '{CustomSkillTestConstants.SKILL_NAME_UI_B}'",
                                    ref passed, ref total, failures);
                            }

                            popup.CloseWindow();
                            yield return null;
                        }
                    }
                }

                // 10A.3: Unlock hidden skill and verify it appears in Primary popup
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
            }

            DaggerfallUI.Instance.PopToHUD();
            yield return null;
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

                var trainPicker = new DaggerfallListPickerWindow(DaggerfallUI.UIManager, trainingService);
                trainPicker.ListBox.AddItem(CustomSkillTestConstants.VANILLA_SKILL_DESTRUCTION);
                trainPicker.ListBox.AddItem(CustomSkillTestConstants.VANILLA_SKILL_MYSTICISM);
                DaggerfallUI.UIManager.PushWindow(trainPicker);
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

                FieldInfo trainOnUseField = typeof(ListBox).GetField(CustomSkillTestConstants.FIELD_ON_USE_SELECTED_ITEM, BindingFlags.Instance | BindingFlags.NonPublic);
                if (DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime() < 800)
                    DaggerfallUnity.Instance.WorldTime.Now.RaiseTime(14 * 3600);
                player.GoldPieces = Math.Max(origGold, 500000);
                player.TimeOfLastSkillTraining = 0;
                CustomGuildTrainingConfig.TrainingHours = 0;

                // 10B.2: Clicking locked hidden skill shows locked message without charging gold
                if (idxZzzLocked >= 0)
                {
                    int goldBeforeLocked = player.GoldPieces;
                    trainPicker.ListBox.SelectedIndex = idxZzzLocked;
                    (trainOnUseField?.GetValue(trainPicker.ListBox) as Delegate)?.DynamicInvoke();
                    yield return null;

                    DaggerfallMessageBox lockedBox = DaggerfallUI.UIManager?.TopWindow as DaggerfallMessageBox;
                    string lockedMsg = lockedBox != null ? Suite10_UiTestHelpers.ExtractMessageBoxText(lockedBox) : string.Empty;
                    bool lockedBlocked = lockedBox != null &&
                        lockedMsg.IndexOf("Cannot train ZzzLockedTrainSkill yet.", StringComparison.Ordinal) >= 0 &&
                        player.GoldPieces == goldBeforeLocked &&
                        CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestChainedSkill].Uses == 0;
                    if (!lockedBlocked)
                        Debug.LogWarning($"[10B.2-Diag] Locked training click check failed: msg='{lockedMsg}'.");
                    CustomSkillTestHarness.Assert(lockedBlocked,
                        $"10B.2: Clicking locked hidden skill should show locked message without charging gold (msg='{lockedMsg}')",
                        ref passed, ref total, failures);
                    while (DaggerfallUI.UIManager.TopWindow is DaggerfallMessageBox)
                        DaggerfallUI.UIManager.PopWindow();
                    yield return null;
                }

                // 10B.3: Insufficient gold rejection (GoldPieces = 0)
                var trainPicker2 = new DaggerfallListPickerWindow(DaggerfallUI.UIManager, trainingService);
                trainPicker2.ListBox.AddItem(CustomSkillTestConstants.VANILLA_SKILL_DESTRUCTION);
                trainPicker2.ListBox.AddItem(CustomSkillTestConstants.VANILLA_SKILL_MYSTICISM);
                DaggerfallUI.UIManager.PushWindow(trainPicker2);
                yield return null;
                int idxAaa2 = Suite10_UiTestHelpers.FindListBoxItemIndex(trainPicker2.ListBox, CustomSkillTestConstants.SKILL_NAME_UI_A);
                if (idxAaa2 >= 0)
                {
                    player.GoldPieces = 0;
                    trainPicker2.ListBox.SelectedIndex = idxAaa2;
                    (trainOnUseField?.GetValue(trainPicker2.ListBox) as Delegate)?.DynamicInvoke();
                    yield return null;
                    bool zeroGoldBlocked = player.GoldPieces == 0 && CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 0;
                    if (!zeroGoldBlocked)
                        Debug.LogWarning("[10B.3-Diag] Training with 0 gold was not rejected.");
                    CustomSkillTestHarness.Assert(zeroGoldBlocked,
                        "10B.3: Selecting custom training skill with 0 gold should reject training",
                        ref passed, ref total, failures);
                    while (DaggerfallUI.UIManager.TopWindow is DaggerfallMessageBox)
                        DaggerfallUI.UIManager.PopWindow();
                    yield return null;
                    player.GoldPieces = Math.Max(origGold, 500000);
                }

                // 10B.4 & 10B.5: Valid training execution & over-cap rejection (56 > 55)
                var trainPicker3 = new DaggerfallListPickerWindow(DaggerfallUI.UIManager, trainingService);
                trainPicker3.ListBox.AddItem(CustomSkillTestConstants.VANILLA_SKILL_DESTRUCTION);
                trainPicker3.ListBox.AddItem(CustomSkillTestConstants.VANILLA_SKILL_MYSTICISM);
                DaggerfallUI.UIManager.PushWindow(trainPicker3);
                yield return null;
                int idxAaa3 = Suite10_UiTestHelpers.FindListBoxItemIndex(trainPicker3.ListBox, CustomSkillTestConstants.SKILL_NAME_UI_A);
                if (idxAaa3 >= 0)
                {
                    short levelBeforeTrain = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level;
                    trainPicker3.ListBox.SelectedIndex = idxAaa3;
                    (trainOnUseField?.GetValue(trainPicker3.ListBox) as Delegate)?.DynamicInvoke();
                    yield return null;

                    short trainedUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
                    short levelAfterTrain = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level;
                    bool trainingSucceeded = (trainedUses >= 10 && trainedUses <= 20) || (levelAfterTrain > levelBeforeTrain);
                    if (!trainingSucceeded)
                        Debug.LogWarning($"[10B.4-Diag] Valid training failed: uses={trainedUses}, lvl {levelBeforeTrain}->{levelAfterTrain}.");
                    CustomSkillTestHarness.Assert(trainingSucceeded,
                        $"10B.4: Selecting custom training skill expected 10-20 uses or level-up (uses={trainedUses}, level {levelBeforeTrain}->{levelAfterTrain})",
                        ref passed, ref total, failures);
                    while (DaggerfallUI.UIManager.TopWindow is DaggerfallMessageBox)
                        DaggerfallUI.UIManager.PopWindow();
                    yield return null;
                }

                if (idxAaa >= 0)
                {
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 56;
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
                    player.TimeOfLastSkillTraining = 0;
                    int goldBeforeOverCap = player.GoldPieces;
                    trainPicker.ListBox.SelectedIndex = idxAaa;
                    (trainOnUseField?.GetValue(trainPicker.ListBox) as Delegate)?.DynamicInvoke();
                    yield return null;

                    bool overCapBlocked = player.GoldPieces == goldBeforeOverCap && CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 0;
                    if (!overCapBlocked)
                        Debug.LogWarning("[10B.5-Diag] Over-cap training (56 > 55) was not rejected.");
                    CustomSkillTestHarness.Assert(overCapBlocked,
                        "10B.5: Selecting custom skill above MaxTrainingSkill (56 > 55) should reject training",
                        ref passed, ref total, failures);
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 35;
                }
            }

            DaggerfallUI.Instance.PopToHUD();
            yield return null;
            addPassed((passed, total));
            addTotal((passed, total));
        }
    }
}

