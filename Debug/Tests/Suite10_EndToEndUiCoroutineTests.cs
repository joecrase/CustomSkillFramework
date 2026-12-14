using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    internal static class Suite10_EndToEndUiCoroutineTests
    {
        private const int STRESS_SLOT_COUNT = 12;
        private const string SKILL_NAME_UI_A = "AaaSelfTestUiSkill";
        private const string SKILL_NAME_UI_B = "BbbSelfTestMiscSkill";
        private const string SKILL_NAME_HIDDEN = "EeeSelfTestHiddenSkill";
        private const string SKILL_NAME_LOCKED_TRAIN = "ZzzLockedTrainSkill";
        private const string MODIFIER_UI_BUFF = "CSF.SelfTest.UiBuff";
        private const string MAT_UI_PAPERDOLL_ARMOR = "csf_test_ui_paperdoll_armor";
        private const string VANILLA_SKILL_DESTRUCTION = "Destruction";
        private const string VANILLA_SKILL_MYSTICISM = "Mysticism";
        private const string VANILLA_SKILL_SHORT_BLADE = "Short Blade";
        private const string FIELD_ON_USE_SELECTED_ITEM = "OnUseSelectedItem";
        private const string FIELD_SKILLS_ROLLOUT = "skillsRollout";
        private const string METHOD_RAISE_ITEM_HOVER = "RaiseOnItemHoverEvent";

        private static string GetStressSkillId(int idx) => $"CSF.SelfTest.ClassSlot{idx:D2}";
        private static string GetStressSkillName(int idx) => $"AaaClassSlot{idx:D2}";

        internal static IEnumerator Run(Action onCompleted)
        {
            int passed = 0, total = 0;
            var failures = new List<string>();
            ulong testAmuletUid = 0;

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            var suite10SaveInterface = new CustomSkillSaveData();
            object suite10PreTestSaveBlob = suite10SaveInterface.GetSaveData();
            short[] origAllSkills = null;
            if (player?.Skills != null)
            {
                origAllSkills = new short[DaggerfallSkills.Count];
                for (int sIdx = 0; sIdx < DaggerfallSkills.Count; sIdx++)
                    origAllSkills[sIdx] = player.Skills.GetPermanentSkillValue(sIdx);
            }
            int origGold = player != null ? player.GoldPieces : 0;
            uint origTime = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
            uint origLastTrain = player != null ? player.TimeOfLastSkillTraining : 0;
            int origFatigue = player != null ? player.CurrentFatigue : 0;
            int origTrainingHours = CustomGuildTrainingConfig.TrainingHours;

            try
            {
                CustomSkillFrameworkMod.LogTrace("Suite10: Starting End-to-End UI Coroutine Suite...");
                CleanupAllSuite10Artifacts();

                CustomSkillRegistry.Register(new CustomSkillDefinition
                {
                    SkillId = CustomSkillTestHarness.TestSkillA,
                    DisplayName = SKILL_NAME_UI_A,
                    GoverningStat = DFCareer.Stats.Intelligence,
                    StartingValuePrimary = 35
                });
                CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillA, CustomSkillTier.Primary);

                CustomSkillRegistry.Register(new CustomSkillDefinition
                {
                    SkillId = CustomSkillTestHarness.TestSkillB,
                    DisplayName = SKILL_NAME_UI_B,
                    GoverningStat = DFCareer.Stats.Agility,
                    StartingValueMisc = 22
                });
                CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillB, CustomSkillTier.Miscellaneous);
                CustomSkillModifierSystem.AddOrUpdateModifier(CustomSkillTestHarness.TestSkillB, MODIFIER_UI_BUFF, 10, 0);

                CustomSkillRegistry.Register(new CustomSkillDefinition
                {
                    SkillId = CustomSkillTestHarness.TestHiddenSkill,
                    DisplayName = SKILL_NAME_HIDDEN,
                    GoverningStat = DFCareer.Stats.Willpower,
                    StartHidden = true,
                    StartingValuePrimary = 40,
                    ShowInGuildTrainingWhileHidden = false
                });
                CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestHiddenSkill, CustomSkillTier.Primary);

                CustomSkillRegistry.Register(new CustomSkillDefinition
                {
                    SkillId = CustomSkillTestHarness.TestChainedSkill,
                    DisplayName = SKILL_NAME_LOCKED_TRAIN,
                    GoverningStat = DFCareer.Stats.Intelligence,
                    StartHidden = true,
                    ShowInGuildTrainingWhileHidden = true,
                    LockedGuildTrainingMessage = "Cannot train %s yet."
                });

                CustomGuildRegistry.RegisterGuildSkill(new GuildCustomSkillBinding
                {
                    SkillId = CustomSkillTestHarness.TestSkillA,
                    GuildGroup = FactionFile.GuildGroups.MagesGuild,
                    AvailableForTraining = true,
                    CountsForRank = true,
                    MaxTrainingSkill = 55
                });
                CustomGuildRegistry.RegisterGuildSkill(new GuildCustomSkillBinding
                {
                    SkillId = CustomSkillTestHarness.TestHiddenSkill,
                    GuildGroup = FactionFile.GuildGroups.MagesGuild,
                    AvailableForTraining = true
                });
                CustomGuildRegistry.RegisterGuildSkill(new GuildCustomSkillBinding
                {
                    SkillId = CustomSkillTestHarness.TestChainedSkill,
                    GuildGroup = FactionFile.GuildGroups.MagesGuild,
                    AvailableForTraining = true
                });

                DaggerfallUI.Instance.PopToHUD();
                yield return null;

                // =========================================================
                // 10A. Character Sheet & All 4 Skill Tier Popups + Hidden Exclusion
                // =========================================================
                CustomSkillFrameworkMod.LogTrace("Suite10: Running 10A (Character Sheet & Tier Popups)...");
                DaggerfallUI.PostMessage(DaggerfallUIMessages.dfuiOpenCharacterSheetWindow);
                yield return null;
                yield return null;

                IUserInterfaceWindow topSheet = DaggerfallUI.UIManager?.TopWindow;
                CustomSkillTestHarness.Assert(topSheet is CustomCharacterSheetWindow,
                    $"10A: Expected CustomCharacterSheetWindow, got {topSheet?.GetType().Name ?? "null"}",
                    ref passed, ref total, failures);

                if (topSheet is CustomCharacterSheetWindow sheetWin)
                {
                    float[] tierButtonYs = new float[] { 106f, 116f, 126f, 136f };
                    string[] tierNames = new string[] { "Primary", "Major", "Minor", "Miscellaneous" };

                    for (int t = 0; t < tierButtonYs.Length; t++)
                    {
                        Button tierBtn = FindButtonAtY(sheetWin, 11f, tierButtonYs[t]);
                        CustomSkillTestHarness.Assert(tierBtn != null,
                            $"10A: Could not locate {tierNames[t]} Skills button on Character Sheet",
                            ref passed, ref total, failures);

                        if (tierBtn != null)
                        {
                            tierBtn.TriggerMouseClick();
                            yield return null;

                            DaggerfallMessageBox popup = DaggerfallUI.UIManager?.TopWindow as DaggerfallMessageBox;
                            CustomSkillTestHarness.Assert(popup != null,
                                $"10A: Clicking {tierNames[t]} Skills button did not open DaggerfallMessageBox popup",
                                ref passed, ref total, failures);

                            if (popup != null)
                            {
                                string popupText = ExtractMessageBoxText(popup);
                                // Locked hidden skill must NEVER appear in any tier popup while locked
                                CustomSkillTestHarness.Assert(popupText.IndexOf(SKILL_NAME_HIDDEN, StringComparison.Ordinal) < 0,
                                    $"10A: Locked hidden skill leaked into {tierNames[t]} Skills popup",
                                    ref passed, ref total, failures);

                                if (t == 0) // Primary
                                {
                                    CustomSkillTestHarness.Assert(popupText.IndexOf(SKILL_NAME_UI_A, StringComparison.Ordinal) >= 0,
                                        $"10A: Primary popup missing 'AaaSelfTestUiSkill' (text='{popupText}')",
                                        ref passed, ref total, failures);
                                }
                                else if (t == 3) // Miscellaneous (2-column layout + fortified +10 modifier)
                                {
                                    CustomSkillTestHarness.Assert(popupText.IndexOf(SKILL_NAME_UI_B, StringComparison.Ordinal) >= 0,
                                        $"10A: Miscellaneous popup missing 'BbbSelfTestMiscSkill' (text='{popupText}')",
                                        ref passed, ref total, failures);
                                }

                                popup.CloseWindow();
                                yield return null;
                            }
                        }
                    }

                    // Unlock EeeSelfTestHiddenSkill and verify it now appears in Primary popup
                    SkillUnlockManager.UnlockSkill(CustomSkillTestHarness.TestHiddenSkill, showNotification: false);
                    Button primaryBtnAfterUnlock = FindButtonAtY(sheetWin, 11f, 106f);
                    if (primaryBtnAfterUnlock != null)
                    {
                        primaryBtnAfterUnlock.TriggerMouseClick();
                        yield return null;
                        if (DaggerfallUI.UIManager?.TopWindow is DaggerfallMessageBox unlockedPopup)
                        {
                            string unlockedText = ExtractMessageBoxText(unlockedPopup);
                            CustomSkillTestHarness.Assert(unlockedText.IndexOf(SKILL_NAME_HIDDEN, StringComparison.Ordinal) >= 0,
                                "10A: Newly unlocked skill 'EeeSelfTestHiddenSkill' did not appear in Primary popup",
                                ref passed, ref total, failures);
                            unlockedPopup.CloseWindow();
                            yield return null;
                        }
                    }
                    // Re-lock for remaining UI tests (Item Maker / Class Creation)
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].IsUnlocked = false;
                    SkillUnlockManager.RecomputeLockedSkillCount();
                }
                DaggerfallUI.Instance.PopToHUD();
                yield return null;
                // =========================================================
                // 10B. Guild Training Picker: Alphabetical Order, Hidden Filtering, Locked Rejection & Over-Cap Rejection
                // =========================================================
                CustomSkillFrameworkMod.LogTrace("Suite10: Running 10B (Guild Training Picker & Execution)...");
                IGuild magesGuild = new MagesGuild();
                if (magesGuild != null && player != null)
                {
                    var trainingService = new DaggerfallGuildServiceTraining(DaggerfallUI.UIManager, GuildNpcServices.MG_Training, magesGuild);
                    if (DaggerfallUI.UIManager.TopWindow is DaggerfallMessageBox)
                        DaggerfallUI.UIManager.PopWindow();
                    var trainPicker = new DaggerfallListPickerWindow(DaggerfallUI.UIManager, trainingService);
                    trainPicker.ListBox.AddItem(VANILLA_SKILL_DESTRUCTION);
                    trainPicker.ListBox.AddItem(VANILLA_SKILL_MYSTICISM);
                    DaggerfallUI.UIManager.PushWindow(trainPicker);
                    yield return null;
                    int idxAaa = FindListBoxItemIndex(trainPicker.ListBox, SKILL_NAME_UI_A);
                    int idxDestruction = FindListBoxItemIndex(trainPicker.ListBox, VANILLA_SKILL_DESTRUCTION);
                    int idxHiddenExcluded = FindListBoxItemIndex(trainPicker.ListBox, SKILL_NAME_HIDDEN);
                    int idxZzzLocked = FindListBoxItemIndex(trainPicker.ListBox, SKILL_NAME_LOCKED_TRAIN);
                    CustomSkillTestHarness.Assert(idxAaa == 0 && idxDestruction > idxAaa && idxHiddenExcluded < 0 && idxZzzLocked > idxDestruction,
                    $"10B: Guild training picker ordering/filtering failed (Aaa={idxAaa}, Destr={idxDestruction}, Hidden={idxHiddenExcluded}, ZzzLocked={idxZzzLocked})",
                    ref passed, ref total, failures);
                    FieldInfo trainOnUseField = typeof(ListBox).GetField(FIELD_ON_USE_SELECTED_ITEM, BindingFlags.Instance | BindingFlags.NonPublic);
                    if (DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime() < 800)
                        DaggerfallUnity.Instance.WorldTime.Now.RaiseTime(14 * 3600);
                    player.GoldPieces = Math.Max(origGold, 500000);
                    player.TimeOfLastSkillTraining = 0;
                    CustomGuildTrainingConfig.TrainingHours = 0;
                    // Clicking locked ZzzLockedTrainSkill must show LockedGuildTrainingMessage without charging gold or awarding uses
                    if (idxZzzLocked >= 0)
                    {
                        int goldBeforeLocked = player.GoldPieces;
                        trainPicker.ListBox.SelectedIndex = idxZzzLocked;
                        (trainOnUseField?.GetValue(trainPicker.ListBox) as Delegate)?.DynamicInvoke();
                        yield return null;

                        DaggerfallMessageBox lockedBox = DaggerfallUI.UIManager?.TopWindow as DaggerfallMessageBox;
                        string lockedMsg = lockedBox != null ? ExtractMessageBoxText(lockedBox) : string.Empty;
                        bool lockedBlocked = lockedBox != null &&
                            lockedMsg.IndexOf("Cannot train ZzzLockedTrainSkill yet.", StringComparison.Ordinal) >= 0 &&
                            player.GoldPieces == goldBeforeLocked &&
                            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestChainedSkill].Uses == 0;
                        CustomSkillTestHarness.Assert(lockedBlocked,
                        $"10B: Clicking locked hidden skill should show locked message without charging gold (msg='{lockedMsg}')",
                        ref passed, ref total, failures);
                        while (DaggerfallUI.UIManager.TopWindow is DaggerfallMessageBox)
                            DaggerfallUI.UIManager.PopWindow();
                        yield return null;
                    }

                    // Re-open a fresh training picker (since selecting ZzzLockedTrainSkill closed the previous picker)
                    var trainPicker2 = new DaggerfallListPickerWindow(DaggerfallUI.UIManager, trainingService);
                    trainPicker2.ListBox.AddItem(VANILLA_SKILL_DESTRUCTION);
                    trainPicker2.ListBox.AddItem(VANILLA_SKILL_MYSTICISM);
                    DaggerfallUI.UIManager.PushWindow(trainPicker2);
                    yield return null;
                    int idxAaa2 = FindListBoxItemIndex(trainPicker2.ListBox, SKILL_NAME_UI_A);

                    // Insufficient gold rejection (GoldPieces = 0)
                    if (idxAaa2 >= 0)
                    {
                        player.GoldPieces = 0;
                        trainPicker2.ListBox.SelectedIndex = idxAaa2;
                        (trainOnUseField?.GetValue(trainPicker2.ListBox) as Delegate)?.DynamicInvoke();
                        yield return null;
                        CustomSkillTestHarness.Assert(player.GoldPieces == 0 &&
                            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 0,
                            "10B: Selecting custom training skill with 0 gold should reject training",
                            ref passed, ref total, failures);
                        while (DaggerfallUI.UIManager.TopWindow is DaggerfallMessageBox)
                            DaggerfallUI.UIManager.PopWindow();
                        yield return null;
                        player.GoldPieces = Math.Max(origGold, 500000);
                    }

                    // Re-open a fresh training picker for valid training execution
                    var trainPicker3 = new DaggerfallListPickerWindow(DaggerfallUI.UIManager, trainingService);
                    trainPicker3.ListBox.AddItem(VANILLA_SKILL_DESTRUCTION);
                    trainPicker3.ListBox.AddItem(VANILLA_SKILL_MYSTICISM);
                    DaggerfallUI.UIManager.PushWindow(trainPicker3);
                    yield return null;
                    int idxAaa3 = FindListBoxItemIndex(trainPicker3.ListBox, SKILL_NAME_UI_A);

                    // Clicking valid AaaSelfTestUiSkill awards 10-20 uses (which may immediately advance the skill level and reset Uses to 0)
                    if (idxAaa3 >= 0)
                    {
                        short levelBeforeTrain = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level;
                        trainPicker3.ListBox.SelectedIndex = idxAaa3;
                        (trainOnUseField?.GetValue(trainPicker3.ListBox) as Delegate)?.DynamicInvoke();
                        yield return null;


                        short trainedUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
                        short levelAfterTrain = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level;
                        bool trainingSucceeded = (trainedUses >= 10 && trainedUses <= 20) || (levelAfterTrain > levelBeforeTrain);
                        CustomSkillTestHarness.Assert(trainingSucceeded,
                            $"10B: Selecting custom training skill expected 10-20 uses or level-up (uses={trainedUses}, level {levelBeforeTrain}->{levelAfterTrain})",
                            ref passed, ref total, failures);

                        while (DaggerfallUI.UIManager.TopWindow is DaggerfallMessageBox)
                            DaggerfallUI.UIManager.PopWindow();
                        yield return null;
                    }

                    // Clicking AaaSelfTestUiSkill when above MaxTrainingSkill (56 > 55) rejects training
                    if (idxAaa >= 0)
                    {
                        CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 56;
                        CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
                        player.TimeOfLastSkillTraining = 0;
                        int goldBeforeOverCap = player.GoldPieces;
                        trainPicker.ListBox.SelectedIndex = idxAaa;
                        (trainOnUseField?.GetValue(trainPicker.ListBox) as Delegate)?.DynamicInvoke();
                        yield return null;

                        CustomSkillTestHarness.Assert(player.GoldPieces == goldBeforeOverCap &&
                        CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 0,
                        "10B: Selecting custom skill above MaxTrainingSkill (56 > 55) should reject training",
                        ref passed, ref total, failures);
                        CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 35;
                    }
                }
                DaggerfallUI.Instance.PopToHUD();
                yield return null;
                // =========================================================
                // 10C. Item Maker Enhance Skill Secondary Picker Injection & Selection
                // =========================================================
                CustomSkillFrameworkMod.LogTrace("Suite10: Running 10C (Item Maker Picker Injection & Selection)...");
                DaggerfallItemMakerWindow itemMaker = DaggerfallUI.Instance.DfItemMakerWindow;
                if (itemMaker != null)
                {
                    DaggerfallUI.UIManager.PushWindow(itemMaker);
                    yield return null;
                    FieldInfo secPickerField = typeof(DaggerfallItemMakerWindow).GetField("enchantmentSecondaryPicker", BindingFlags.Instance | BindingFlags.NonPublic);
                    FieldInfo powersListField = typeof(DaggerfallItemMakerWindow).GetField("powersList", BindingFlags.Instance | BindingFlags.NonPublic);
                    DaggerfallListPickerWindow secPicker = secPickerField?.GetValue(itemMaker) as DaggerfallListPickerWindow;
                    ListBox powersList = powersListField?.GetValue(itemMaker) as ListBox;
                    if (secPicker != null)
                    {
                        secPicker.ListBox.ClearItems();
                        secPicker.ListBox.AddItem(VANILLA_SKILL_SHORT_BLADE, out ListBox.ListItem sampleItem);
                        sampleItem.tag = new EnchantmentSettings
                        {
                            EffectKey = "EnhancesSkill",
                            PrimaryDisplayName = "Enhance Skill",
                            SecondaryDisplayName = VANILLA_SKILL_SHORT_BLADE,
                            EnchantCost = 900
                        };
                        DaggerfallUI.UIManager.PushWindow(secPicker);
                        yield return null;
                        int makerAaaIdx = FindListBoxItemIndex(secPicker.ListBox, SKILL_NAME_UI_A);
                        int makerHiddenIdx = FindListBoxItemIndex(secPicker.ListBox, SKILL_NAME_HIDDEN);
                        CustomSkillTestHarness.Assert(makerAaaIdx >= 0 && makerHiddenIdx < 0,
                        $"10C: Item Maker picker expected AaaSelfTestUiSkill present ({makerAaaIdx}) and locked skill excluded ({makerHiddenIdx})",
                        ref passed, ref total, failures);
                        if (makerAaaIdx >= 0 && powersList != null)
                        {
                            powersList.ClearItems();
                            secPicker.ListBox.SelectedIndex = makerAaaIdx;
                            secPicker.ListBox.UseSelectedItem();
                            yield return null;
                            bool addedToPowers = false;
                            for (int i = 0; i < powersList.ListItems.Count; i++)
                            {
                                if (powersList.ListItems[i].tag is EnchantmentSettings es &&
                                es.CustomParam == CustomSkillEnchantmentRegistry.CustomSkillTagPrefix + CustomSkillTestHarness.TestSkillA)
                                {
                                    addedToPowers = true;
                                    break;
                                }
                            }
                            CustomSkillTestHarness.Assert(addedToPowers,
                            "10C: Selecting custom skill in Item Maker secondary picker failed to add CustomSkill enchantment to powersList",
                            ref passed, ref total, failures);

                            // Re-opening secondary picker while 'Enhance Skill - AaaSelfTestUiSkill' is already in powersList must exclude duplicate
                            secPicker.ListBox.ClearItems();
                            secPicker.ListBox.AddItem(VANILLA_SKILL_SHORT_BLADE, out ListBox.ListItem sampleItem2);
                            sampleItem2.tag = new EnchantmentSettings
                            {
                                EffectKey = "EnhancesSkill",
                                PrimaryDisplayName = "Enhance Skill",
                                SecondaryDisplayName = VANILLA_SKILL_SHORT_BLADE,
                                EnchantCost = 900
                            };
                            DaggerfallUI.UIManager.PushWindow(secPicker);
                            yield return null;

                            int dupCheckIdx = FindListBoxItemIndex(secPicker.ListBox, SKILL_NAME_UI_A);
                            CustomSkillTestHarness.Assert(dupCheckIdx < 0,
                            $"10C: Item Maker secondary picker must not offer already-added custom skill (idx={dupCheckIdx})",
                            ref passed, ref total, failures);

                            powersList.ClearItems();
                        }
                    }
                }

                DaggerfallUI.Instance.PopToHUD();
                yield return null;
                // =========================================================
                // 10D. Inventory Item Hover & Item Info Tooltip Injection (Enchanted vs Plain)
                // =========================================================
                CustomSkillFrameworkMod.LogTrace("Suite10: Running 10D (Inventory Item Info Tooltip Injection)...");
                DaggerfallInventoryWindow invWindow = DaggerfallUI.Instance.InventoryWindow;
                if (invWindow != null)
                {
                    DaggerfallUnityItem amulet = ItemBuilder.CreateItem(ItemGroups.Jewellery, (int)Jewellery.Amulet);
                    DaggerfallUnityItem plainSword = ItemBuilder.CreateItem(ItemGroups.Weapons, (int)Weapons.Longsword);
                    testAmuletUid = amulet.UID;
                    CustomSkillEnchantmentRegistry.EnchantItem(amulet, CustomSkillTestHarness.TestSkillA, 15);
                    CustomSkillEnchantmentRegistry.EnchantItem(amulet, CustomSkillTestHarness.TestSkillB, -5);
                    DaggerfallUI.UIManager.PushWindow(invWindow);
                    yield return null;
                    MethodInfo raiseHover = typeof(DaggerfallInventoryWindow).GetMethod(METHOD_RAISE_ITEM_HOVER, BindingFlags.Instance | BindingFlags.NonPublic);
                    MethodInfo showInfo = typeof(DaggerfallInventoryWindow).GetMethod("ShowInfoPopup", BindingFlags.Instance | BindingFlags.NonPublic);
                    FieldInfo nextBoxField = typeof(DaggerfallMessageBox).GetField("nextMessageBox", BindingFlags.Instance | BindingFlags.NonPublic);
                    // 1. Enchanted item with both +15 (Enhances) and -5 (Drains) orders Enhances before Drains
                    raiseHover?.Invoke(invWindow, new object[] { amulet, DaggerfallInventoryWindow.ItemHoverLocation.LocalList });
                    showInfo?.Invoke(invWindow, new object[] { amulet });
                    yield return null;
                    DaggerfallMessageBox infoBox = DaggerfallUI.UIManager?.TopWindow as DaggerfallMessageBox;
                    DaggerfallMessageBox powersBox = infoBox != null ? nextBoxField?.GetValue(infoBox) as DaggerfallMessageBox : null;
                    string powersText = powersBox != null ? ExtractMessageBoxText(powersBox) : string.Empty;
                    int enhancePos = powersText.IndexOf("Enhances skill AaaSelfTestUiSkill", StringComparison.Ordinal);
                    int drainPos = powersText.IndexOf("Drains skill BbbSelfTestMiscSkill", StringComparison.Ordinal);
                    CustomSkillTestHarness.Assert(powersBox != null && enhancePos >= 0 && drainPos > enhancePos,
                    $"10D: Expected 'Enhances skill AaaSelfTestUiSkill' before 'Drains skill BbbSelfTestMiscSkill' (got '{powersText}')",
                    ref passed, ref total, failures);

                    while (DaggerfallUI.UIManager.TopWindow is DaggerfallMessageBox)
                        DaggerfallUI.UIManager.PopWindow();
                    yield return null;
                    // 2. Plain non-enchanted item must NOT attach custom powers nextMessageBox
                    raiseHover?.Invoke(invWindow, new object[] { plainSword, DaggerfallInventoryWindow.ItemHoverLocation.LocalList });
                    showInfo?.Invoke(invWindow, new object[] { plainSword });
                    yield return null;
                    DaggerfallMessageBox plainInfoBox = DaggerfallUI.UIManager?.TopWindow as DaggerfallMessageBox;
                    DaggerfallMessageBox plainPowersBox = plainInfoBox != null ? nextBoxField?.GetValue(plainInfoBox) as DaggerfallMessageBox : null;
                    CustomSkillTestHarness.Assert(plainPowersBox == null,
                    "10D: Non-enchanted item should not attach Item Powers nextMessageBox",
                    ref passed, ref total, failures);
                }
                DaggerfallUI.Instance.PopToHUD();
                yield return null;
                // =========================================================
                // 10E & 10F. Custom Class Creation Stress Matrix (All 12 Custom, Category-Only, Interspersed, Swap-Back & OnStartGame)
                // =========================================================
                CustomSkillFrameworkMod.LogTrace("Suite10: Running 10E/10F (Custom Class Creation Stress Matrix & Bonus Rollout)...");
                for (int i = 0; i < STRESS_SLOT_COUNT; i++)
                {
                    CustomSkillRegistry.Register(new CustomSkillDefinition
                    {
                        SkillId = GetStressSkillId(i),
                        DisplayName = GetStressSkillName(i),
                        GoverningStat = DFCareer.Stats.Intelligence,
                        StartingValuePrimary = 32,
                        StartingValueMajor = 24,
                        StartingValueMinor = 16
                    });
                }
                // Stress Case 1: ALL 12 SLOTS CUSTOM (3 Primary + 3 Major + 6 Minor) + Hidden Skill Exclusion
                bool[] allCustomMask = new bool[] { true, true, true, true, true, true, true, true, true, true, true, true };
                yield return RunCustomClassLayoutScenario(
                "All12Custom",
                allCustomMask,
                testSwapBackOnSlot0: false,
                verifyFinalizationOnTempPlayer: false,
                r => passed += r.passed,
                r => total += r.total,
                failures);
                // Stress Case 2: CATEGORY-BY-CATEGORY (Primary-only custom, Major-only custom, Minor-only custom)
                bool[] primaryOnlyMask = new bool[] { true, true, true, false, false, false, false, false, false, false, false, false };
                yield return RunCustomClassLayoutScenario(
                "PrimaryOnlyCustom",
                primaryOnlyMask,
                testSwapBackOnSlot0: false,
                verifyFinalizationOnTempPlayer: false,
                r => passed += r.passed,
                r => total += r.total,
                failures);
                bool[] majorOnlyMask = new bool[] { false, false, false, true, true, true, false, false, false, false, false, false };
                yield return RunCustomClassLayoutScenario(
                "MajorOnlyCustom",
                majorOnlyMask,
                testSwapBackOnSlot0: false,
                verifyFinalizationOnTempPlayer: false,
                r => passed += r.passed,
                r => total += r.total,
                failures);
                bool[] minorOnlyMask = new bool[] { false, false, false, false, false, false, true, true, true, true, true, true };
                yield return RunCustomClassLayoutScenario(
                "MinorOnlyCustom",
                minorOnlyMask,
                testSwapBackOnSlot0: false,
                verifyFinalizationOnTempPlayer: false,
                r => passed += r.passed,
                r => total += r.total,
                failures);
                // Stress Case 3: INTERSPERSED CUSTOM & VANILLA IN EVERY CATEGORY + VANILLA SWAP-BACK + ONSTARTGAME FINALIZATION
                bool[] interspersedMask = new bool[] { true, false, true, false, true, false, true, false, true, false, true, false };
                yield return RunCustomClassLayoutScenario(
                "InterspersedAllCategories",
                interspersedMask,
                testSwapBackOnSlot0: true,
                verifyFinalizationOnTempPlayer: true,
                r => passed += r.passed,
                r => total += r.total,
                failures);
                DaggerfallUI.Instance.PopToHUD();
                yield return null;

                // =========================================================
                // 10G. Regression: Custom Material Armor PaperDoll Label & Info Panel Live Update
                // =========================================================
                CustomSkillFrameworkMod.LogTrace("Suite10: Running 10G (Custom Material Armor PaperDoll Label & Info Panel Live Update)...");
                if (player != null && DaggerfallUI.Instance.InventoryWindow != null)
                {
                    DaggerfallUnityItem origChest10G = player.ItemEquipTable.GetItem(EquipSlots.ChestArmor);
                    DaggerfallUnityItem testAstralCuirass = null;
                    DaggerfallUnityItem testAstralSword = null;
                    try
                    {
                        CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                        {
                            MaterialId = MAT_UI_PAPERDOLL_ARMOR,
                            DisplayName = "Astral Steel",
                            ArmorRating = 14,
                            DamageModifier = 4,
                            ToHitModifier = 10
                        });

                        if (origChest10G != null)
                            player.ItemEquipTable.UnequipItem(origChest10G);

                        DaggerfallUI.UIManager.PushWindow(DaggerfallUI.Instance.InventoryWindow);
                        yield return null;

                        FieldInfo paperDollField = typeof(DaggerfallInventoryWindow).GetField("paperDoll", BindingFlags.Instance | BindingFlags.NonPublic);
                        FieldInfo armourLabelsField = typeof(PaperDoll).GetField("armourLabels", BindingFlags.Instance | BindingFlags.NonPublic);
                        FieldInfo infoLabelField = typeof(DaggerfallInventoryWindow).GetField("itemInfoPanelLabel", BindingFlags.Instance | BindingFlags.NonPublic);
                        MethodInfo raiseHover10G = typeof(DaggerfallInventoryWindow).GetMethod(METHOD_RAISE_ITEM_HOVER, BindingFlags.Instance | BindingFlags.NonPublic);

                        PaperDoll doll = paperDollField?.GetValue(DaggerfallUI.Instance.InventoryWindow) as PaperDoll;
                        TextLabel[] dollLabels = doll != null ? armourLabelsField?.GetValue(doll) as TextLabel[] : null;
                        MultiFormatTextLabel infoPanelLabel = infoLabelField?.GetValue(DaggerfallUI.Instance.InventoryWindow) as MultiFormatTextLabel;

                        string chestBeforeEquip = dollLabels?[(int)BodyParts.Chest]?.Text ?? "null";

                        testAstralCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Steel);
                        CustomMaterialRegistry.ApplyMaterial(testAstralCuirass, MAT_UI_PAPERDOLL_ARMOR);
                        player.ItemEquipTable.EquipItem(testAstralCuirass, alwaysEquip: true);
                        yield return null;

                        string chestAfterEquip = dollLabels?[(int)BodyParts.Chest]?.Text ?? "null";

                        raiseHover10G?.Invoke(DaggerfallUI.Instance.InventoryWindow, new object[] { testAstralCuirass, DaggerfallInventoryWindow.ItemHoverLocation.LocalList });
                        yield return null;

                        string infoPanelText = string.Empty;
                        if (infoPanelLabel?.TextLabels != null)
                        {
                            for (int idx = 0; idx < infoPanelLabel.TextLabels.Count; idx++)
                                infoPanelText += (infoPanelLabel.TextLabels[idx]?.Text ?? string.Empty) + " ";
                        }

                        testAstralSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                        CustomMaterialRegistry.ApplyMaterial(testAstralSword, MAT_UI_PAPERDOLL_ARMOR);
                        player.Items.AddItem(testAstralSword);
                        DaggerfallUI.Instance.InventoryWindow.Refresh(false);
                        raiseHover10G?.Invoke(DaggerfallUI.Instance.InventoryWindow, new object[] { testAstralSword, DaggerfallInventoryWindow.ItemHoverLocation.LocalList });
                        yield return null;

                        string weaponInfoPanelText = string.Empty;
                        if (infoPanelLabel?.TextLabels != null)
                        {
                            for (int idx = 0; idx < infoPanelLabel.TextLabels.Count; idx++)
                                weaponInfoPanelText += (infoPanelLabel.TextLabels[idx]?.Text ?? string.Empty) + " ";
                        }

                        player.ItemEquipTable.UnequipItem(testAstralCuirass);
                        testAstralCuirass = null;
                        yield return null;

                        string chestAfterUnequip = dollLabels?[(int)BodyParts.Chest]?.Text ?? "null";

                        bool parsedBefore = int.TryParse(chestBeforeEquip, out int chestValBefore);
                        bool parsedAfterEquip = int.TryParse(chestAfterEquip, out int chestValAfterEquip);
                        bool parsedAfterUnequip = int.TryParse(chestAfterUnequip, out int chestValAfterUnequip);

                        bool uiPaperDollOk =
                            parsedBefore && parsedAfterEquip && parsedAfterUnequip &&
                            chestValAfterEquip == chestValBefore + 14 &&
                            chestValAfterUnequip == chestValBefore &&
                            infoPanelText.IndexOf("+14 to armor", StringComparison.Ordinal) >= 0 &&
                            infoPanelText.IndexOf("Astral Steel Cuirass", StringComparison.Ordinal) >= 0 &&
                            weaponInfoPanelText.IndexOf("Astral Steel Longsword", StringComparison.Ordinal) >= 0;
                        if (!uiPaperDollOk)
                            Debug.LogWarning($"[10G-Diag] chest={chestBeforeEquip}->{chestAfterEquip}->{chestAfterUnequip}, armorInfo='{infoPanelText.Trim()}', weaponInfo='{weaponInfoPanelText.Trim()}'");
                        CustomSkillTestHarness.Assert(
                            uiPaperDollOk,
                            $"10G: PaperDoll or InfoPanel custom armor/weapon UI mismatch (chest: {chestBeforeEquip}->{chestAfterEquip}->{chestAfterUnequip}, armorInfo='{infoPanelText.Trim()}', weaponInfo='{weaponInfoPanelText.Trim()}')",
                            ref passed, ref total, failures);
                    }
                    finally
                    {
                        if (testAstralSword != null)
                            player.Items.RemoveItem(testAstralSword);
                        if (testAstralCuirass != null)
                            player.ItemEquipTable.UnequipItem(testAstralCuirass);
                        if (origChest10G != null)
                            player.ItemEquipTable.EquipItem(origChest10G, alwaysEquip: true);
                        CustomMaterialRegistry.UnregisterMaterial(MAT_UI_PAPERDOLL_ARMOR);
                        CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                        DaggerfallUI.Instance.PopToHUD();
                    }
                }
                yield return null;
            }
            finally
            {
                while (DaggerfallUI.UIManager != null && DaggerfallUI.UIManager.WindowCount > 1)
                {
                    DaggerfallUI.UIManager.PopWindow();
                }
                DaggerfallUI.Instance.PopToHUD();

                if (suite10SaveInterface != null && suite10PreTestSaveBlob != null)
                    suite10SaveInterface.RestoreSaveData(suite10PreTestSaveBlob);
                DaggerfallUnity.Instance.WorldTime.Now.FromClassicDaggerfallTime(origTime);
                if (player != null)
                {
                    player.GoldPieces = origGold;
                    player.TimeOfLastSkillTraining = origLastTrain;
                    player.CurrentFatigue = origFatigue;
                    if (player.Skills != null && origAllSkills != null)
                    {
                        for (int sIdx = 0; sIdx < DaggerfallSkills.Count; sIdx++)
                            player.Skills.SetPermanentSkillValue(sIdx, origAllSkills[sIdx]);
                    }
                }

                CustomGuildTrainingConfig.TrainingHours = origTrainingHours;
                if (testAmuletUid != 0)
                    CustomSkillEnchantmentRegistry.RemoveItemEnchantments(testAmuletUid);
                CleanupAllSuite10Artifacts();
                onCompleted?.Invoke();
            }

            CustomSkillFrameworkMod.LogTrace($"Suite10: Completed ({passed}/{total} passed).");
            bool suite10Passed = passed == total && failures.Count == 0;
            string tag = suite10Passed ? "[PASS]" : "[FAIL]";
            Wenzil.Console.Console.Log($"{tag} 10. End-to-End UI Feature Suite ({passed}/{total} checks)");
            for (int i = 0; i < failures.Count; i++)
            {
                Wenzil.Console.Console.Log($"       -> {failures[i]}");
                UnityEngine.Debug.LogError($"[CustomSkillFramework][TEST FAIL] Suite 10: {failures[i]}");
            }
        }
        private static IEnumerator RunCustomClassLayoutScenario(
        string scenarioName,
        bool[] customSlotMask,
        bool testSwapBackOnSlot0,
        bool verifyFinalizationOnTempPlayer,
        Action<(int passed, int total)> addCounts,
        Action<(int passed, int total)> addTotals,
        List<string> failures)
        {
            int localPassed = 0, localTotal = 0;
            var customClassWin = new CreateCharCustomClass(DaggerfallUI.UIManager);
            DaggerfallUI.UIManager.PushWindow(customClassWin);
            yield return null;
            FieldInfo skillButtonsField = typeof(CreateCharCustomClass).GetField("skillButtons", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo onUseField = typeof(ListBox).GetField(FIELD_ON_USE_SELECTED_ITEM, BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo exitBtnField = typeof(CreateCharCustomClass).GetField("exitButton", BindingFlags.Instance | BindingFlags.NonPublic);
            Button[] slotButtons = skillButtonsField?.GetValue(customClassWin) as Button[];
            if (slotButtons == null || slotButtons.Length < STRESS_SLOT_COUNT)
            {
                CustomSkillTestHarness.Assert(false, $"10E [{scenarioName}]: skillButtons missing", ref localPassed, ref localTotal, failures);
                addCounts((localPassed, localTotal));
                addTotals((localPassed, localTotal));
                yield break;
            }
            // Optional swap-back test: assign custom skill to slot 0, then re-open slot 0 and pick a true vanilla skill instead
            if (testSwapBackOnSlot0)
            {
                slotButtons[0].TriggerMouseClick();
                yield return null;
                if (DaggerfallUI.UIManager?.TopWindow is DaggerfallListPickerWindow p0)
                {
                    int cIdx = FindListBoxItemIndex(p0.ListBox, GetStressSkillName(0));
                    if (cIdx >= 0)
                    {
                        p0.ListBox.SelectedIndex = cIdx;
                        (onUseField?.GetValue(p0.ListBox) as Delegate)?.DynamicInvoke();
                        yield return null;
                    }
                }
                // Now click slot 0 again and pick a vanilla skill ("Archery" or first non-custom entry)
                slotButtons[0].TriggerMouseClick();
                yield return null;
                if (DaggerfallUI.UIManager?.TopWindow is DaggerfallListPickerWindow p0Swap)
                {
                    int vanillaIdx = -1;
                    for (int k = 0; k < p0Swap.ListBox.ListItems.Count; k++)
                    {
                        string itemTxt = p0Swap.ListBox.ListItems[k].textLabel.Text;
                        if (!CustomSkillRegistry.Definitions.ContainsKey(itemTxt) && CustomSkillRegistry.FindDefinition(itemTxt) == null)
                        {
                            vanillaIdx = k;
                            break;
                        }
                    }
                    if (vanillaIdx >= 0)
                    {
                        p0Swap.ListBox.SelectedIndex = vanillaIdx;
                        (onUseField?.GetValue(p0Swap.ListBox) as Delegate)?.DynamicInvoke();
                        yield return null;
                    }
                }
            }
            // Apply desired customSlotMask across slots 0..11
            var expectedSlotText = new string[STRESS_SLOT_COUNT];
            for (int slot = 0; slot < STRESS_SLOT_COUNT; slot++)
            {
                slotButtons[slot].TriggerMouseClick();
                yield return null;
                DaggerfallListPickerWindow picker = DaggerfallUI.UIManager?.TopWindow as DaggerfallListPickerWindow;
                if (picker == null)
                    continue;
                if (slot == 0)
                {
                    int hiddenInClassPicker = FindListBoxItemIndex(picker.ListBox, SKILL_NAME_HIDDEN);
                    CustomSkillTestHarness.Assert(hiddenInClassPicker < 0,
                    $"10E [{scenarioName}]: Locked hidden skill must not appear in Custom Class skill picker",
                    ref localPassed, ref localTotal, failures);
                }
                if (customSlotMask[slot])
                {
                    string targetCustomName = GetStressSkillName(slot);
                    int foundIdx = FindListBoxItemIndex(picker.ListBox, targetCustomName);
                    if (foundIdx >= 0)
                    {
                        expectedSlotText[slot] = targetCustomName;
                        picker.ListBox.SelectedIndex = foundIdx;
                        (onUseField?.GetValue(picker.ListBox) as Delegate)?.DynamicInvoke();
                        yield return null;
                    }
                }
                else
                {
                    int vanillaIdx = -1;
                    for (int k = 0; k < picker.ListBox.ListItems.Count; k++)
                    {
                        string txt = picker.ListBox.ListItems[k].textLabel.Text;
                        if (!CustomSkillRegistry.Definitions.ContainsKey(txt) && CustomSkillRegistry.FindDefinition(txt) == null)
                        {
                            vanillaIdx = k;
                            expectedSlotText[slot] = txt;
                            break;
                        }
                    }

                    if (vanillaIdx >= 0)
                    {
                        picker.ListBox.SelectedIndex = vanillaIdx;
                        (onUseField?.GetValue(picker.ListBox) as Delegate)?.DynamicInvoke();
                        yield return null;
                    }
                }
            }
            // Click Exit to commit CharacterCreationStaging
            Button exitBtn = exitBtnField?.GetValue(customClassWin) as Button;
            exitBtn?.TriggerMouseClick();
            yield return null;
            // Verify CreateCharSummary rollout across Primary (0..2), Major (3..5), and Minor (6..11)
            var summaryWin = new CreateCharSummary(DaggerfallUI.UIManager);
            DaggerfallUI.UIManager.PushWindow(summaryWin);
            yield return null;
            summaryWin.CharacterDocument = new CharacterDocument { career = customClassWin.CreatedClass };
            yield return null;
            yield return null;
            FieldInfo sumRolloutField = typeof(CreateCharSummary).GetField(FIELD_SKILLS_ROLLOUT, BindingFlags.Instance | BindingFlags.NonPublic);
            SkillsRollout sumRollout = sumRolloutField?.GetValue(summaryWin) as SkillsRollout;
            bool summaryAllMatched = VerifyRolloutLabels(sumRollout, expectedSlotText, out string sumMismatchDetail);
            CustomSkillTestHarness.Assert(summaryAllMatched,
            $"10E [{scenarioName}]: CreateCharSummary rollout mismatch: {sumMismatchDetail}",
            ref localPassed, ref localTotal, failures);
            // Verify CreateCharAddBonusSkills rollout across all 12 slots
            var bonusWin = new CreateCharAddBonusSkills(DaggerfallUI.UIManager);
            DaggerfallUI.UIManager.PushWindow(bonusWin);
            yield return null;
            bonusWin.SetCharacterDocument(new CharacterDocument { career = customClassWin.CreatedClass }, false);
            yield return null;
            yield return null;
            FieldInfo bonusRolloutField = typeof(CreateCharAddBonusSkills).GetField(FIELD_SKILLS_ROLLOUT, BindingFlags.Instance | BindingFlags.NonPublic);
            SkillsRollout bonusRollout = bonusRolloutField?.GetValue(bonusWin) as SkillsRollout;
            bool bonusAllMatched = VerifyRolloutLabels(bonusRollout, expectedSlotText, out string bonusMismatchDetail);
            CustomSkillTestHarness.Assert(bonusAllMatched,
            $"10F [{scenarioName}]: CreateCharAddBonusSkills rollout mismatch: {bonusMismatchDetail}",
            ref localPassed, ref localTotal, failures);
            // Optional end-to-end OnStartGame finalization check on an isolated temporary PlayerEntity
            if (verifyFinalizationOnTempPlayer)
            {
                List<DFCareer.Skills> origPlaceholders = CharacterCreationStaging.ExportPlaceholderCareerSkills();
                FieldInfo lastIdField = typeof(CustomClassCreationHook).GetField("lastNeutralizedPlayerInstanceId", BindingFlags.Static | BindingFlags.NonPublic);
                FieldInfo origBaseMapField = typeof(CustomClassCreationHook).GetField("originalPlaceholderBaseValues", BindingFlags.Static | BindingFlags.NonPublic);
                int prevNeutralizedId = lastIdField != null ? (int)lastIdField.GetValue(null) : 0;
                var origBaseMap = origBaseMapField?.GetValue(null) as Dictionary<DFCareer.Skills, short>;
                var savedBaseMap = origBaseMap != null ? new Dictionary<DFCareer.Skills, short>(origBaseMap) : new Dictionary<DFCareer.Skills, short>();

                try
                {
                    var tempPlayer = new PlayerEntity(null);
                    tempPlayer.Career = customClassWin.CreatedClass;

                    // Record placeholder vanilla skills for custom slots:
                    // - Slot 0 gets summary value 0 (must clamp to 1)
                    // - Slot 2 gets summary value 28 + ApplyCreationSkillBonus(+5) = 33
                    // - Remaining custom slots get (30 - slot)
                    var customPlaceholders = new List<DFCareer.Skills>();
                    for (int slot = 0; slot < STRESS_SLOT_COUNT; slot++)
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

                    string bonusSlotId = GetStressSkillId(2);
                    CharacterCreationStaging.ApplyCreationSkillBonus(bonusSlotId, 5);

                    CustomClassCreationHook.FinalizeCustomSkillsOnCreatedCharacter(tempPlayer);
                    // Simulate save/load restore calling NeutralizeAndRestorePlaceholderSkills a second time (idempotency check)
                    CustomClassCreationHook.NeutralizeAndRestorePlaceholderSkills(tempPlayer);

                    bool tiersAndLevelsOk = true;
                    for (int slot = 0; slot < STRESS_SLOT_COUNT; slot++)
                    {
                        if (!customSlotMask[slot])
                            continue;
                        string sid = GetStressSkillId(slot);
                        CustomSkillTier expectedTier = CustomCreateCharCustomClassHook.GetTierForSlotIndex(slot);
                        short expectedLevel = slot == 0 ? (short)1 : (slot == 2 ? (short)33 : (short)(30 - slot));
                        if (!CustomSkillRegistry.ActiveStates.TryGetValue(sid, out CustomSkillState st) ||
                            st.Tier != expectedTier ||
                            st.Level != expectedLevel)
                        {
                            tiersAndLevelsOk = false;
                            break;
                        }
                    }

                    bool careerAndPlaceholdersZeroed = true;
                    for (int slot = 0; slot < STRESS_SLOT_COUNT; slot++)
                    {
                        if (!customSlotMask[slot])
                            continue;
                        DFCareer.Skills slotSkill = CustomCreateCharCustomClassHook.GetCareerSlotSkill(tempPlayer.Career, slot);
                        if (slotSkill == DFCareer.Skills.None || !CharacterCreationStaging.IsPlaceholderSkill(slotSkill))
                        {
                            careerAndPlaceholdersZeroed = false;
                            break;
                        }
                    }

                    for (int i = 0; i < customPlaceholders.Count; i++)
                    {
                        DFCareer.Skills ph = customPlaceholders[i];
                        if (tempPlayer.Skills.GetPermanentSkillValue(ph) != 0 ||
                            !CharacterCreationStaging.IsPlaceholderSkill(ph))
                        {
                            careerAndPlaceholdersZeroed = false;
                            break;
                        }
                    }

                    int combinedSum = SkillAdvancementFormulas.ComputeCombinedLevelUpSkillSum(tempPlayer);
                    CustomSkillTestHarness.Assert(
                        tiersAndLevelsOk &&
                        careerAndPlaceholdersZeroed &&
                        !CharacterCreationStaging.HasPendingCreationSlots &&
                        combinedSum > 0,
                        $"10E [{scenarioName}]: OnStartGame finalization failed (tiersAndLevels={tiersAndLevelsOk}, placeholdersZeroed={careerAndPlaceholdersZeroed}, sum={combinedSum})",
                        ref localPassed, ref localTotal, failures);
                }
                finally
                {
                    CharacterCreationStaging.SetPlaceholderCareerSkills(origPlaceholders);
                    lastIdField?.SetValue(null, prevNeutralizedId);
                    if (origBaseMap != null)
                    {
                        origBaseMap.Clear();
                        foreach (var kvp in savedBaseMap)
                            origBaseMap[kvp.Key] = kvp.Value;
                    }
                }
            }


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
            yield return null;

            addCounts((localPassed, localTotal));
            addTotals((localPassed, localTotal));
        }
        private static bool VerifyRolloutLabels(SkillsRollout rollout, string[] expectedSlotText, out string mismatchDetail)
        {
            mismatchDetail = string.Empty;
            if (rollout == null)
            {
                mismatchDetail = "SkillsRollout was null";
                return false;
            }
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            TextLabel[] primLabels = typeof(SkillsRollout).GetField("primarySkillLabels", flags)?.GetValue(rollout) as TextLabel[];
            TextLabel[] majLabels = typeof(SkillsRollout).GetField("majorSkillLabels", flags)?.GetValue(rollout) as TextLabel[];
            TextLabel[] minLabels = typeof(SkillsRollout).GetField("minorSkillLabels", flags)?.GetValue(rollout) as TextLabel[];
            if (primLabels == null || majLabels == null || minLabels == null ||
            primLabels.Length < 3 || majLabels.Length < 3 || minLabels.Length < 6)
            {
                mismatchDetail = "Missing primary/major/minor TextLabel arrays";
                return false;
            }
            for (int slot = 0; slot < STRESS_SLOT_COUNT; slot++)
            {
                if (string.IsNullOrEmpty(expectedSlotText[slot]))
                    continue;
                TextLabel lbl = slot < 3 ? primLabels[slot]
                : (slot < 6 ? majLabels[slot - 3] : minLabels[slot - 6]);
                string actual = lbl?.Text ?? "";
                if (!string.Equals(actual, expectedSlotText[slot], StringComparison.Ordinal))
                {
                    mismatchDetail = $"slot {slot} expected '{expectedSlotText[slot]}', got '{actual}'";
                    return false;
                }
            }
            return true;
        }
        private static Button FindButtonAtY(CustomCharacterSheetWindow sheetWin, float targetX, float targetY)
        {
            if (sheetWin?.NativePanel?.Components == null)
                return null;
            for (int i = 0; i < sheetWin.NativePanel.Components.Count; i++)
            {
                if (sheetWin.NativePanel.Components[i] is Button b &&
                Mathf.Approximately(b.Position.x, targetX) &&
                Mathf.Approximately(b.Position.y, targetY))
                {
                    return b;
                }
            }
            return null;
        }
        private static int FindListBoxItemIndex(ListBox listBox, string exactText)
        {
            if (listBox?.ListItems == null)
                return -1;
            for (int i = 0; i < listBox.ListItems.Count; i++)
            {
                if (string.Equals(listBox.ListItems[i].textLabel?.Text, exactText, StringComparison.Ordinal))
                    return i;
            }
            return -1;
        }
        private static string ExtractMessageBoxText(DaggerfallMessageBox box)
        {
            if (box == null)
                return string.Empty;

            var sb = new System.Text.StringBuilder();
            FieldInfo labelField = typeof(DaggerfallMessageBox).GetField("label", BindingFlags.Instance | BindingFlags.NonPublic);
            object rawLabel = labelField?.GetValue(box);
            if (rawLabel is MultiFormatTextLabel mftl && mftl.TextLabels != null)
            {
                for (int i = 0; i < mftl.TextLabels.Count; i++)
                {
                    if (!string.IsNullOrEmpty(mftl.TextLabels[i]?.Text))
                        sb.AppendLine(mftl.TextLabels[i].Text);
                }
            }
            else if (rawLabel is TextLabel lbl && !string.IsNullOrEmpty(lbl.Text))
            {
                sb.AppendLine(lbl.Text);
            }

            if (box.NativePanel?.Components != null)
            {
                CollectPanelLabels(box.NativePanel, sb);
            }
            return sb.ToString();
        }

        private static void CollectPanelLabels(Panel panel, System.Text.StringBuilder sb)
        {
            if (panel?.Components == null)
                return;
            for (int i = 0; i < panel.Components.Count; i++)
            {
                BaseScreenComponent comp = panel.Components[i];
                if (comp is TextLabel tl && !string.IsNullOrEmpty(tl.Text))
                    sb.AppendLine(tl.Text);
                else if (comp is MultiFormatTextLabel mftl && mftl.TextLabels != null)
                {
                    for (int j = 0; j < mftl.TextLabels.Count; j++)
                    {
                        if (!string.IsNullOrEmpty(mftl.TextLabels[j]?.Text))
                            sb.AppendLine(mftl.TextLabels[j].Text);
                    }
                }
                else if (comp is Panel subPanel)
                    CollectPanelLabels(subPanel, sb);
            }
        }

        private static void CleanupAllSuite10Artifacts()
        {
            CustomSkillModifierSystem.RemoveModifier(CustomSkillTestHarness.TestSkillB, MODIFIER_UI_BUFF);
            for (int i = 0; i < STRESS_SLOT_COUNT; i++)
            {
                CustomSkillRegistry.Unregister(GetStressSkillId(i));
            }
            CustomSkillTestHarness.CleanupTestArtifacts();
            while (DaggerfallUI.UIManager.TopWindow is DaggerfallMessageBox)
                DaggerfallUI.UIManager.PopWindow();
        }
    }
}