using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests Item Maker enchantment pickers, Inventory item hover/info tooltips, and live PaperDoll
    /// armor label updates across Sections 10C, 10D, and 10G.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Sections 10C, 10D &amp; 10G):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 10C.1   | Opening Item Maker Enhance Skill picker    | Shows visible custom skills; hides locked ones   |
    /// | 10C.2   | Selecting custom skill in Item Maker list  | Adds CustomSkill enchantment to powersList       |
    /// | 10C.3   | Re-opening Item Maker Enhance Skill picker | Excludes custom skill already added to item      |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 10D.1   | Inspecting +15 / -5 enchanted amulet info  | Lists "Enhances skill" before "Drains skill"     |
    /// | 10D.2   | Inspecting plain non-enchanted longsword   | Does not attach custom powers popup              |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 10G.1   | Equipping &amp; hovering custom armor/weapon   | Updates PaperDoll chest label &amp; info panel live  |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite10_ItemMakerAndInventoryUiTests
    {
        internal static IEnumerator RunItemMakerAndTooltipTests(
            Action<ulong> setTestAmuletUid,
            Action<(int passed, int total)> addPassed,
            Action<(int passed, int total)> addTotal,
            List<string> failures)
        {
            int passed = 0;
            int total = 0;

            // 10C: Item Maker Enhance Skill Secondary Picker Injection & Selection
            CustomSkillFrameworkMod.LogTrace("[Suite10][10C] Running Item Maker Picker Injection & Selection checks...");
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
                    secPicker.ListBox.AddItem(CustomSkillTestConstants.VANILLA_SKILL_SHORT_BLADE, out ListBox.ListItem sampleItem);
                    sampleItem.tag = new EnchantmentSettings
                    {
                        EffectKey = "EnhancesSkill",
                        PrimaryDisplayName = "Enhance Skill",
                        SecondaryDisplayName = CustomSkillTestConstants.VANILLA_SKILL_SHORT_BLADE,
                        EnchantCost = 900
                    };
                    DaggerfallUI.UIManager.PushWindow(secPicker);
                    yield return null;

                    int makerAaaIdx = Suite10_UiTestHelpers.FindListBoxItemIndex(secPicker.ListBox, CustomSkillTestConstants.SKILL_NAME_UI_A);
                    int makerHiddenIdx = Suite10_UiTestHelpers.FindListBoxItemIndex(secPicker.ListBox, CustomSkillTestConstants.SKILL_NAME_HIDDEN);
                    if (makerAaaIdx < 0 || makerHiddenIdx >= 0)
                        Debug.LogWarning($"[10C.1-Diag] Item Maker picker mismatch: visibleIdx={makerAaaIdx}, hiddenIdx={makerHiddenIdx}.");
                    CustomSkillTestHarness.Assert(makerAaaIdx >= 0 && makerHiddenIdx < 0,
                        $"10C.1: Item Maker picker expected AaaSelfTestUiSkill present ({makerAaaIdx}) and locked skill excluded ({makerHiddenIdx})",
                        ref passed, ref total, failures);

                    if (makerAaaIdx >= 0 && powersList != null)
                        yield return VerifyItemMakerSelectionAndDupFilter(secPicker, powersList, makerAaaIdx, r => passed += r.passed, r => total += r.total, failures);
                }
            }

            DaggerfallUI.Instance.PopToHUD();
            yield return null;
            yield return RunInventoryTooltipChecks(setTestAmuletUid, r => passed += r.passed, r => total += r.total, failures);
            addPassed((passed, total));
            addTotal((passed, total));
        }

        private static IEnumerator VerifyItemMakerSelectionAndDupFilter(
            DaggerfallListPickerWindow secPicker,
            ListBox powersList,
            int makerAaaIdx,
            Action<(int passed, int total)> addPassed,
            Action<(int passed, int total)> addTotal,
            List<string> failures)
        {
            int passed = 0;
            int total = 0;

            powersList.ClearItems();
            secPicker.ListBox.SelectedIndex = makerAaaIdx;
            secPicker.ListBox.UseSelectedItem();
            yield return null;

            bool addedToPowers = HasCustomSkillEnchantmentInPowers(powersList, CustomSkillTestHarness.TestSkillA);
            if (!addedToPowers)
                Debug.LogWarning("[10C.2-Diag] Selecting custom skill in Item Maker failed to add enchantment to powersList.");
            CustomSkillTestHarness.Assert(addedToPowers,
                "10C.2: Selecting custom skill in Item Maker secondary picker failed to add CustomSkill enchantment to powersList",
                ref passed, ref total, failures);

            secPicker.ListBox.ClearItems();
            secPicker.ListBox.AddItem(CustomSkillTestConstants.VANILLA_SKILL_SHORT_BLADE, out ListBox.ListItem sampleItem2);
            sampleItem2.tag = new EnchantmentSettings
            {
                EffectKey = "EnhancesSkill",
                PrimaryDisplayName = "Enhance Skill",
                SecondaryDisplayName = CustomSkillTestConstants.VANILLA_SKILL_SHORT_BLADE,
                EnchantCost = 900
            };
            DaggerfallUI.UIManager.PushWindow(secPicker);
            yield return null;

            int dupCheckIdx = Suite10_UiTestHelpers.FindListBoxItemIndex(secPicker.ListBox, CustomSkillTestConstants.SKILL_NAME_UI_A);
            if (dupCheckIdx >= 0)
                Debug.LogWarning($"[10C.3-Diag] Item Maker secondary picker offered already-added skill at idx={dupCheckIdx}.");
            CustomSkillTestHarness.Assert(dupCheckIdx < 0,
                $"10C.3: Item Maker secondary picker must not offer already-added custom skill (idx={dupCheckIdx})",
                ref passed, ref total, failures);
            powersList.ClearItems();

            addPassed((passed, total));
            addTotal((passed, total));
        }

        private static bool HasCustomSkillEnchantmentInPowers(ListBox powersList, string skillId)
        {
            string expectedParam = CustomSkillEnchantmentRegistry.CustomSkillTagPrefix + skillId;
            for (int i = 0; i < powersList.ListItems.Count; i++)
            {
                if (powersList.ListItems[i].tag is EnchantmentSettings es && es.CustomParam == expectedParam)
                    return true;
            }
            return false;
        }

        private static IEnumerator RunInventoryTooltipChecks(
            Action<ulong> setTestAmuletUid,
            Action<(int passed, int total)> addPassed,
            Action<(int passed, int total)> addTotal,
            List<string> failures)
        {
            int passed = 0;
            int total = 0;
            CustomSkillFrameworkMod.LogTrace("[Suite10][10D] Running Inventory Item Info Tooltip Injection checks...");

            DaggerfallInventoryWindow invWindow = DaggerfallUI.Instance.InventoryWindow;
            if (invWindow != null)
            {
                DaggerfallUnityItem amulet = ItemBuilder.CreateItem(ItemGroups.Jewellery, (int)Jewellery.Amulet);
                DaggerfallUnityItem plainSword = ItemBuilder.CreateItem(ItemGroups.Weapons, (int)Weapons.Longsword);
                setTestAmuletUid?.Invoke(amulet.UID);
                CustomSkillEnchantmentRegistry.EnchantItem(amulet, CustomSkillTestHarness.TestSkillA, 15);
                CustomSkillEnchantmentRegistry.EnchantItem(amulet, CustomSkillTestHarness.TestSkillB, -5);

                DaggerfallUI.UIManager.PushWindow(invWindow);
                yield return null;

                MethodInfo raiseHover = typeof(DaggerfallInventoryWindow).GetMethod(CustomSkillTestConstants.METHOD_RAISE_ITEM_HOVER, BindingFlags.Instance | BindingFlags.NonPublic);
                MethodInfo showInfo = typeof(DaggerfallInventoryWindow).GetMethod("ShowInfoPopup", BindingFlags.Instance | BindingFlags.NonPublic);
                FieldInfo nextBoxField = typeof(DaggerfallMessageBox).GetField("nextMessageBox", BindingFlags.Instance | BindingFlags.NonPublic);

                // 10D.1: Enchanted item orders Enhances before Drains
                raiseHover?.Invoke(invWindow, new object[] { amulet, DaggerfallInventoryWindow.ItemHoverLocation.LocalList });
                showInfo?.Invoke(invWindow, new object[] { amulet });
                yield return null;

                DaggerfallMessageBox infoBox = DaggerfallUI.UIManager?.TopWindow as DaggerfallMessageBox;
                DaggerfallMessageBox powersBox = infoBox != null ? nextBoxField?.GetValue(infoBox) as DaggerfallMessageBox : null;
                string powersText = powersBox != null ? Suite10_UiTestHelpers.ExtractMessageBoxText(powersBox) : string.Empty;
                int enhancePos = powersText.IndexOf("Enhances skill AaaSelfTestUiSkill", StringComparison.Ordinal);
                int drainPos = powersText.IndexOf("Drains skill BbbSelfTestMiscSkill", StringComparison.Ordinal);
                bool tooltipOrderOk = powersBox != null && enhancePos >= 0 && drainPos > enhancePos;
                if (!tooltipOrderOk)
                    Debug.LogWarning($"[10D.1-Diag] Enchanted item tooltip ordering mismatch: text='{powersText}'.");
                CustomSkillTestHarness.Assert(tooltipOrderOk,
                    $"10D.1: Expected 'Enhances skill AaaSelfTestUiSkill' before 'Drains skill BbbSelfTestMiscSkill' (got '{powersText}')",
                    ref passed, ref total, failures);

                while (DaggerfallUI.UIManager.TopWindow is DaggerfallMessageBox)
                    DaggerfallUI.UIManager.PopWindow();
                yield return null;

                // 10D.2: Plain non-enchanted item does not attach custom powers popup
                raiseHover?.Invoke(invWindow, new object[] { plainSword, DaggerfallInventoryWindow.ItemHoverLocation.LocalList });
                showInfo?.Invoke(invWindow, new object[] { plainSword });
                yield return null;

                DaggerfallMessageBox plainInfoBox = DaggerfallUI.UIManager?.TopWindow as DaggerfallMessageBox;
                DaggerfallMessageBox plainPowersBox = plainInfoBox != null ? nextBoxField?.GetValue(plainInfoBox) as DaggerfallMessageBox : null;
                if (plainPowersBox != null)
                    Debug.LogWarning("[10D.2-Diag] Non-enchanted item unexpectedly attached custom powers nextMessageBox.");
                CustomSkillTestHarness.Assert(plainPowersBox == null,
                    "10D.2: Non-enchanted item should not attach Item Powers nextMessageBox",
                    ref passed, ref total, failures);
            }

            DaggerfallUI.Instance.PopToHUD();
            yield return null;
            addPassed((passed, total));
            addTotal((passed, total));
        }

        internal static IEnumerator RunPaperDollMaterialUiTest(
            PlayerEntity player,
            Action<(int passed, int total)> addPassed,
            Action<(int passed, int total)> addTotal,
            List<string> failures)
        {
            int passed = 0;
            int total = 0;
            CustomSkillFrameworkMod.LogTrace("[Suite10][10G] Running Custom Material Armor PaperDoll Label & Info Panel Live Update...");

            if (player != null && DaggerfallUI.Instance.InventoryWindow != null)
            {
                DaggerfallUnityItem origChest10G = player.ItemEquipTable.GetItem(EquipSlots.ChestArmor);
                DaggerfallUnityItem testAstralCuirass = null;
                DaggerfallUnityItem testAstralSword = null;
                try
                {
                    CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                    {
                        MaterialId = CustomSkillTestConstants.MAT_UI_PAPERDOLL_ARMOR,
                        DisplayName = "Astral Steel",
                        ArmorRating = 14,
                        DamageModifier = 4,
                        ToHitModifier = 10
                    });

                    if (origChest10G != null)
                    {
                        player.ItemEquipTable.UnequipItem(origChest10G);
                        player.UpdateEquippedArmorValues(origChest10G, false);
                    }

                    DaggerfallUI.UIManager.PushWindow(DaggerfallUI.Instance.InventoryWindow);
                    DaggerfallUI.Instance.InventoryWindow.Refresh(false);
                    yield return null;

                    FieldInfo paperDollField = typeof(DaggerfallInventoryWindow).GetField("paperDoll", BindingFlags.Instance | BindingFlags.NonPublic);
                    FieldInfo armourLabelsField = typeof(PaperDoll).GetField("armourLabels", BindingFlags.Instance | BindingFlags.NonPublic);
                    FieldInfo infoLabelField = typeof(DaggerfallInventoryWindow).GetField("itemInfoPanelLabel", BindingFlags.Instance | BindingFlags.NonPublic);
                    MethodInfo raiseHover10G = typeof(DaggerfallInventoryWindow).GetMethod(CustomSkillTestConstants.METHOD_RAISE_ITEM_HOVER, BindingFlags.Instance | BindingFlags.NonPublic);

                    PaperDoll doll = paperDollField?.GetValue(DaggerfallUI.Instance.InventoryWindow) as PaperDoll;
                    doll?.Refresh();
                    TextLabel[] dollLabels = doll != null ? armourLabelsField?.GetValue(doll) as TextLabel[] : null;
                    MultiFormatTextLabel infoPanelLabel = infoLabelField?.GetValue(DaggerfallUI.Instance.InventoryWindow) as MultiFormatTextLabel;

                    string chestBeforeEquip = dollLabels?[(int)BodyParts.Chest]?.Text ?? "null";

                    testAstralCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Steel);
                    CustomMaterialRegistry.ApplyMaterial(testAstralCuirass, CustomSkillTestConstants.MAT_UI_PAPERDOLL_ARMOR);
                    player.ItemEquipTable.EquipItem(testAstralCuirass, alwaysEquip: true);
                    yield return null;

                    string chestAfterEquip = dollLabels?[(int)BodyParts.Chest]?.Text ?? "null";

                    raiseHover10G?.Invoke(DaggerfallUI.Instance.InventoryWindow, new object[] { testAstralCuirass, DaggerfallInventoryWindow.ItemHoverLocation.LocalList });
                    yield return null;

                    string infoPanelText = ExtractMultiFormatText(infoPanelLabel);

                    testAstralSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(testAstralSword, CustomSkillTestConstants.MAT_UI_PAPERDOLL_ARMOR);
                    player.Items.AddItem(testAstralSword);
                    DaggerfallUI.Instance.InventoryWindow.Refresh(false);
                    raiseHover10G?.Invoke(DaggerfallUI.Instance.InventoryWindow, new object[] { testAstralSword, DaggerfallInventoryWindow.ItemHoverLocation.LocalList });
                    yield return null;

                    string weaponInfoPanelText = ExtractMultiFormatText(infoPanelLabel);

                    player.ItemEquipTable.UnequipItem(testAstralCuirass);
                    testAstralCuirass = null;
                    yield return null;

                    string chestAfterUnequip = dollLabels?[(int)BodyParts.Chest]?.Text ?? "null";

                    bool parsedBefore = int.TryParse(chestBeforeEquip, out int chestValBefore);
                    bool parsedAfterEquip = int.TryParse(chestAfterEquip, out int chestValAfterEquip);
                    bool parsedAfterUnequip = int.TryParse(chestAfterUnequip, out int chestValAfterUnequip);
                    bool pcaoAcSkipped = PcaoCompatBridge.IsArmorHitFormulaActive;
                    bool chestAcBehaviorOk = pcaoAcSkipped
                        ? (chestValAfterEquip == chestValBefore && chestValAfterUnequip == chestValBefore)
                        : (chestValAfterEquip != chestValBefore && chestValAfterUnequip == chestValBefore);

                    bool uiPaperDollOk =
                        parsedBefore && parsedAfterEquip && parsedAfterUnequip &&
                        chestAcBehaviorOk &&
                        infoPanelText.IndexOf("+14 to armor", StringComparison.Ordinal) >= 0 &&
                        infoPanelText.IndexOf("Astral Steel Cuirass", StringComparison.Ordinal) >= 0 &&
                        weaponInfoPanelText.IndexOf("Astral Steel Longsword", StringComparison.Ordinal) >= 0;
                    if (!uiPaperDollOk)
                        Debug.LogWarning($"[10G.1-Diag] chest={chestBeforeEquip}->{chestAfterEquip}->{chestAfterUnequip}, pcaoAcSkipped={pcaoAcSkipped}, armorInfo='{infoPanelText.Trim()}', weaponInfo='{weaponInfoPanelText.Trim()}'.");
                    CustomSkillTestHarness.Assert(
                    uiPaperDollOk,
                    $"10G.1: PaperDoll or InfoPanel custom armor/weapon UI mismatch (chest: {chestBeforeEquip}->{chestAfterEquip}->{chestAfterUnequip}, armorInfo='{infoPanelText.Trim()}', weaponInfo='{weaponInfoPanelText.Trim()}')",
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
                    CustomMaterialRegistry.UnregisterMaterial(CustomSkillTestConstants.MAT_UI_PAPERDOLL_ARMOR);
                    CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                    DaggerfallUI.Instance.PopToHUD();
                }
            }
            yield return null;
            addPassed((passed, total));
            addTotal((passed, total));
        }
        private static string ExtractMultiFormatText(MultiFormatTextLabel label)
        {
            if (label?.TextLabels == null)
                return string.Empty;
            var sb = new System.Text.StringBuilder();
            for (int idx = 0; idx < label.TextLabels.Count; idx++)
                sb.Append(label.TextLabels[idx]?.Text ?? string.Empty).Append(' ');
            return sb.ToString();
        }
    }
}