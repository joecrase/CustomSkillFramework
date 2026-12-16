using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{

    /// <summary>
    /// Regression tests for <c>RoleplayRealism-Items</c> compatibility (<c>Section 11AG</c>),
    /// covering the single-source-of-truth template lookup table (<c>513..526</c>), raw
    /// <see cref="DaggerfallUnityItem.nativeMaterialValue"/> lookup, proportional Mail (<c>0.85x</c>)
    /// and Brigandine (<c>0.70x</c>) AC scaling, canonical naming without <c>CurrentVariant</c>
    /// prefix duplication, enchantment multipliers, and loot deduplication.
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | Test ID | Scenario / Input                              | Expected Behavior                             |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 11AG.1  | RriTemplateTable completeness & raw lookup   | All 14 IDs (513..526) classify & resolve      |
    /// |         | on Mail (-0x0100) & Brigandine (-0x0200) items| custom material despite overridden getter     |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 11AG.2  | Equip custom-material R&R Mail & Brigandine   | Player & Enemy ArmorValues scale by 0.85x     |
    /// |         | armors on PlayerEntity and EnemyEntity        | (Mail) and 0.70x (Brigandine) vs 1.0x Plate   |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 11AG.3  | ApplyMaterial on R&R Mail/Brigandine items    | ShortName uses canonical name cleanly with    |
    /// |         | (including repeated re-application)           | zero "mail " or "brig " prefix duplication    |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 11AG.4  | GetArmorEnchantmentMultiplier &               | Scales enchantment capacity on R&R custom     |
    /// |         | GetWeaponEnchantmentMultiplier on R&R items   | armors; returns 0 when CanBeEnchanted=false   |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 11AG.5  | Loot/shop conversion & target tag matching    | Converts R&R templates (513..526), matches    |
    /// |         | on R&R weapon/armor templates                 | Mail/Brigandine/Axe tags, never double-rolls  |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 11AG.6  | Info-mode DaggerfallMessageBox popup & side   | Both popup and side info panel display        |
    /// |         | info panel post-click sync on R&R armor       | scaled "+14 to armor" with zero "0 to armor"  |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite11_MaterialRriCompatTests
    {
        private const string MAT_RRI_TEST_ID = "Suite11.RriCompatTestMat";
        private const string MAT_RRI_NO_ENCH_ID = "Suite11.RriCompatNoEnchMat";

        /// <summary>Executes all <c>11AG</c> RoleplayRealism-Items compatibility checks.</summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            ModManager.Instance.SendModMessage(
                CustomSkillFrameworkMod.ModTitle,
                ModMessageNames.REGISTER_MATERIAL,
                new Dictionary<string, object>
                {
                    { MaterialDefinitionKeys.MATERIAL_ID, MAT_RRI_TEST_ID },
                    { MaterialDefinitionKeys.DISPLAY_NAME, "Starlight Alloy" },
                    { MaterialDefinitionKeys.EQUIVALENT_TIER, WeaponMaterialTypes.Ebony },
                    { MaterialDefinitionKeys.ARMOR_RATING, 20 },
                    { MaterialDefinitionKeys.ARMOR_ENCHANTMENT_MULTIPLIER, 0.80f },
                    { MaterialDefinitionKeys.WEAPON_ENCHANTMENT_MULTIPLIER, 0.60f },
                    { MaterialDefinitionKeys.CAN_BE_ENCHANTED, true },
                    { MaterialDefinitionKeys.DROP_WEIGHT, 10f },
                    { MaterialDefinitionKeys.ALLOW_LOOT, true },
                    { MaterialDefinitionKeys.ALLOW_SHOPS, true }
                });

            ModManager.Instance.SendModMessage(
                CustomSkillFrameworkMod.ModTitle,
                ModMessageNames.REGISTER_MATERIAL,
                new Dictionary<string, object>
                {
                    { MaterialDefinitionKeys.MATERIAL_ID, MAT_RRI_NO_ENCH_ID },
                    { MaterialDefinitionKeys.DISPLAY_NAME, "Nullstone" },
                    { MaterialDefinitionKeys.EQUIVALENT_TIER, WeaponMaterialTypes.Iron },
                    { MaterialDefinitionKeys.ARMOR_RATING, 10 },
                    { MaterialDefinitionKeys.CAN_BE_ENCHANTED, false },
                    { MaterialDefinitionKeys.DROP_WEIGHT, 0f },
                    { MaterialDefinitionKeys.ALLOW_LOOT, false },
                    { MaterialDefinitionKeys.ALLOW_SHOPS, false }
                });

            try
            {
                TestTemplateTableAndRawMaterialLookup(ref passed, ref total, failures);
                TestProportionalArmorRatingScaling(ref passed, ref total, failures);
                TestCanonicalNamingWithoutVariantDuplication(ref passed, ref total, failures);
                TestEnchantmentMultipliersOnRriItems(ref passed, ref total, failures);
                TestLootEligibilityAndTagMatching(ref passed, ref total, failures);
                TestInfoPopupAndSidePanelArmorSync(ref passed, ref total, failures);
            }
            finally
            {
                CustomMaterialRegistry.UnregisterMaterial(MAT_RRI_TEST_ID);
                CustomMaterialRegistry.UnregisterMaterial(MAT_RRI_NO_ENCH_ID);
            }
        }
        /// <summary>11AG.1: Verifies RriTemplateTable completeness (513..526) and raw nativeMaterialValue resolution.</summary>
        private static void TestTemplateTableAndRawMaterialLookup(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            if (CustomMaterialRriClassifier.RriTemplateTable.Count != 14)
                issues.Add($"TableCount={CustomMaterialRriClassifier.RriTemplateTable.Count} (expected 14)");

            for (int id = 513; id <= 526; id++)
            {
                if (!CustomMaterialRriClassifier.RriTemplateTable.TryGetValue(id, out RriTemplateSpec spec) || string.IsNullOrEmpty(spec.CanonicalName))
                    issues.Add($"MissingOrInvalidSpec(id={id})");
            }

            var mailItem = new SimulatedRriMailItem(515);
            var brigItem = new SimulatedRriBrigandineItem(520);
            CustomMaterialRegistry.ApplyMaterial(mailItem, MAT_RRI_TEST_ID);
            CustomMaterialRegistry.ApplyMaterial(brigItem, MAT_RRI_TEST_ID);

            CustomMaterialDefinition resolvedMail = CustomMaterialRegistry.GetMaterialForItem(mailItem);
            CustomMaterialDefinition resolvedBrig = CustomMaterialRegistry.GetMaterialForItem(brigItem);

            if (resolvedMail == null || resolvedMail.MaterialId != MAT_RRI_TEST_ID)
                issues.Add($"MailLookupFailed(raw={mailItem.nativeMaterialValue}, getter={mailItem.NativeMaterialValue}, resolved={resolvedMail?.MaterialId ?? "null"})");
            if (resolvedBrig == null || resolvedBrig.MaterialId != MAT_RRI_TEST_ID)
                issues.Add($"BrigLookupFailed(raw={brigItem.nativeMaterialValue}, getter={brigItem.NativeMaterialValue}, resolved={resolvedBrig?.MaterialId ?? "null"})");

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[11AG.1-Diag] R&R template table / raw lookup failures: [{string.Join(", ", issues)}]");

            CustomSkillTestHarness.Assert(ok, "11AG.1: RriTemplateTable (513..526) and raw nativeMaterialValue lookup resolve custom materials despite overridden NativeMaterialValue getters", ref passed, ref total, failures);
        }

        /// <summary>11AG.2: Verifies 0.85x (Mail) and 0.70x (Brigandine) proportional AC scaling on PlayerEntity and EnemyEntity.</summary>
        private static void TestProportionalArmorRatingScaling(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            var mailChest = new SimulatedRriMailItem(515);
            var brigLegs = new SimulatedRriBrigandineItem(521);
            CustomMaterialRegistry.ApplyMaterial(mailChest, MAT_RRI_TEST_ID);
            CustomMaterialRegistry.ApplyMaterial(brigLegs, MAT_RRI_TEST_ID);

            int scaledMail = CustomMaterialRriArmorScaler.ResolveScaledArmorRating(mailChest, 20);
            int scaledBrig = CustomMaterialRriArmorScaler.ResolveScaledArmorRating(brigLegs, 20);
            if (scaledMail != 17)
                issues.Add($"MailScaledAR={scaledMail} (expected 17)");
            if (scaledBrig != 14)
                issues.Add($"BrigScaledAR={scaledBrig} (expected 14)");

            var dummyPlayer = new PlayerEntity(null);
            sbyte basePlayerChest = dummyPlayer.ArmorValues[(int)BodyParts.Chest];
            sbyte basePlayerLegs = dummyPlayer.ArmorValues[(int)BodyParts.Legs];
            dummyPlayer.ItemEquipTable.EquipItem(mailChest, alwaysEquip: true);
            dummyPlayer.ItemEquipTable.EquipItem(brigLegs, alwaysEquip: true);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: dummyPlayer);

            int chestDelta = basePlayerChest - dummyPlayer.ArmorValues[(int)BodyParts.Chest];
            int legsDelta = basePlayerLegs - dummyPlayer.ArmorValues[(int)BodyParts.Legs];
            if (chestDelta != 85)
                issues.Add($"PlayerMailChestDelta={chestDelta} (expected 85)");
            if (legsDelta != 70)
                issues.Add($"PlayerBrigLegsDelta={legsDelta} (expected 70)");

            EnemyEntity dummyEnemy = Suite11_MaterialApiTests.CreateTestMonsterEntity(MobileTypes.SkeletalWarrior, DFCareer.EnemyGroups.Undead, WeaponMaterialTypes.Iron);
            sbyte baseEnemyChest = dummyEnemy.ArmorValues[(int)BodyParts.Chest];
            dummyEnemy.ItemEquipTable.EquipItem(mailChest, alwaysEquip: true);
            CustomMaterialEntityArmorSync.SyncEnemyArmorValues(dummyEnemy);
            int enemyChestDelta = baseEnemyChest - dummyEnemy.ArmorValues[(int)BodyParts.Chest];
            if (enemyChestDelta != 85)
                issues.Add($"EnemyMailChestDelta={enemyChestDelta} (expected 85)");

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[11AG.2-Diag] R&R proportional AC scaling failures: [{string.Join(", ", issues)}]");

            CustomSkillTestHarness.Assert(ok, "11AG.2: R&R Mail (0.85x) and Brigandine (0.70x) scale Player and Enemy ArmorValues proportionally", ref passed, ref total, failures);
        }

        /// <summary>11AG.3: Verifies canonical naming on ApplyMaterial and repeated re-application without "mail " or "brig " prefix compounding.</summary>
        private static void TestCanonicalNamingWithoutVariantDuplication(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            var hauberk = new SimulatedRriMailItem(515) { shortName = "mail Hauberk" };
            var jerkin = new SimulatedRriBrigandineItem(520) { shortName = "brig Jerkin" };

            CustomMaterialRegistry.ApplyMaterial(hauberk, MAT_RRI_TEST_ID);
            CustomMaterialRegistry.ApplyMaterial(hauberk, MAT_RRI_TEST_ID);
            CustomMaterialRegistry.ApplyMaterial(jerkin, MAT_RRI_TEST_ID);
            CustomMaterialRegistry.ApplyMaterial(jerkin, MAT_RRI_TEST_ID);

            if (hauberk.shortName != "Hauberk")
                issues.Add($"HauberkShortName='{hauberk.shortName}' (expected 'Hauberk')");
            if (jerkin.shortName != "Jerkin")
                issues.Add($"JerkinShortName='{jerkin.shortName}' (expected 'Jerkin')");

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[11AG.3-Diag] R&R canonical naming failures: [{string.Join(", ", issues)}]");

            CustomSkillTestHarness.Assert(ok, "11AG.3: ApplyMaterial preserves clean canonical R&R item names without mail/brig prefix duplication", ref passed, ref total, failures);
        }
        /// <summary>11AG.4: Verifies FormulaHelper.GetItemEnchantmentPower scales R&R items and blocks unenchantable materials.</summary>
        private static void TestEnchantmentMultipliersOnRriItems(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            var mailChest = new SimulatedRriMailItem(515);
            CustomMaterialRegistry.ApplyMaterial(mailChest, MAT_RRI_TEST_ID);

            int power = FormulaHelper.GetItemEnchantmentPower(mailChest);
            int expectedPower = mailChest.enchantmentPoints + Mathf.FloorToInt(mailChest.enchantmentPoints * 0.80f);
            if (power != expectedPower)
                issues.Add($"MailEnchPower={power} (expected {expectedPower})");

            CustomMaterialRegistry.ApplyMaterial(mailChest, MAT_RRI_NO_ENCH_ID);
            int blockedPower = FormulaHelper.GetItemEnchantmentPower(mailChest);
            if (blockedPower != 0)
                issues.Add($"BlockedEnchPower={blockedPower} (expected 0)");

            var rriAxe = new SimulatedRriWeaponItem(513);
            CustomMaterialRegistry.ApplyMaterial(rriAxe, MAT_RRI_TEST_ID);
            int weaponPower = FormulaHelper.GetItemEnchantmentPower(rriAxe);
            int expectedWeaponPower = rriAxe.enchantmentPoints + Mathf.FloorToInt(rriAxe.enchantmentPoints * 0.60f);
            if (weaponPower != expectedWeaponPower)
                issues.Add($"WeaponEnchPower={weaponPower} (expected {expectedWeaponPower})");

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[11AG.4-Diag] R&R enchantment power failures: [{string.Join(", ", issues)}]");

            CustomSkillTestHarness.Assert(ok, "11AG.4: FormulaHelper.GetItemEnchantmentPower scales R&R items and blocks unenchantable materials", ref passed, ref total, failures);
        }

        /// <summary>11AG.5: Verifies loot/shop conversion, R&R tag keyword matching, and non-duplication on already-custom R&R items.</summary>
        private static void TestLootEligibilityAndTagMatching(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            var brigItem = new SimulatedRriBrigandineItem(520) { nativeMaterialValue = (int)ArmorMaterialTypes.Iron };
            var weaponItem = new SimulatedRriWeaponItem(513) { nativeMaterialValue = (int)WeaponMaterialTypes.Steel };

            if (!CustomMaterialLootHook.ItemMatchesTargetTags(brigItem, new List<string> { "Brigandine" }))
                issues.Add("TagMatchFailed('Brigandine' on 520)");
            if (!CustomMaterialLootHook.ItemMatchesTargetTags(weaponItem, new List<string> { "Axe" }))
                issues.Add("TagMatchFailed('Axe' on 513)");

            var collection = new ItemCollection();
            collection.AddItem(brigItem);
            int converted = CustomMaterialLootHook.ProcessItemCollection(collection, forShop: false, overrideConversionChance: 1.0f, overridePlayerLevel: 10);
            if (converted != 1 || CustomMaterialRegistry.GetMaterialForItem(brigItem) == null)
                issues.Add($"InitialConversionFailed(converted={converted}, mat={CustomMaterialRegistry.GetMaterialForItem(brigItem)?.MaterialId ?? "null"})");

            // Re-running on a fresh collection with the same already-custom R&R item must never re-roll it.
            CustomMaterialLootHook.ClearProcessedCache();
            var secondCollection = new ItemCollection();
            secondCollection.AddItem(brigItem);
            int reConverted = CustomMaterialLootHook.ProcessItemCollection(secondCollection, forShop: false, overrideConversionChance: 1.0f, overridePlayerLevel: 10);
            if (reConverted != 0)
                issues.Add($"DoubleConversionOccurred(reConverted={reConverted})");

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[11AG.5-Diag] R&R loot/tag failures: [{string.Join(", ", issues)}]");

            CustomSkillTestHarness.Assert(ok, "11AG.5: CustomMaterialLootHook converts eligible R&R items, matches R&R tags, and skips already-custom R&R items", ref passed, ref total, failures);
        }

        /// <summary>11AG.6: Verifies Info-mode DaggerfallMessageBox popup and side info panel post-click recovery display scaled AR.</summary>
        private static void TestInfoPopupAndSidePanelArmorSync(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            var brigItem = new SimulatedRriBrigandineItem(520);
            CustomMaterialRegistry.ApplyMaterial(brigItem, MAT_RRI_TEST_ID);

            FieldInfo lastHoveredField = typeof(CustomMaterialInventoryUiHook).GetField("lastHoveredItem", BindingFlags.Static | BindingFlags.NonPublic);
            MethodInfo onInfoBoxMethod = typeof(CustomMaterialInventoryUiHook).GetMethod("OnItemInfoMessageBoxOpened", BindingFlags.Static | BindingFlags.NonPublic);
            FieldInfo invPanelLabelField = typeof(DaggerfallInventoryWindow).GetField("itemInfoPanelLabel", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo msgBoxLabelField = typeof(DaggerfallMessageBox).GetField("label", BindingFlags.Instance | BindingFlags.NonPublic);

            if (lastHoveredField == null || onInfoBoxMethod == null || invPanelLabelField == null || msgBoxLabelField == null)
            {
                issues.Add("MissingReflectionMember");
            }
            else if (DaggerfallUI.UIManager != null && DaggerfallUnity.Instance != null)
            {
                try
                {
                    var invWin = new DaggerfallInventoryWindow(DaggerfallUI.UIManager);
                    var panelLabel = new MultiFormatTextLabel();
                    invPanelLabelField.SetValue(invWin, panelLabel);

                    // Simulate DFU resetting the side info panel to "0 to armor" on click.
                    panelLabel.SetText(new[] { new TextFile.Token { formatting = TextFile.Formatting.Text, text = "0 to armor" } });

                    var msgBox = new DaggerfallMessageBox(DaggerfallUI.UIManager, invWin);
                    lastHoveredField.SetValue(null, brigItem);
                    onInfoBoxMethod.Invoke(null, new object[] { msgBox });

                    var popupLabel = msgBoxLabelField.GetValue(msgBox) as MultiFormatTextLabel;
                    string popupJoined = JoinMultiFormatText(popupLabel);
                    if (popupJoined.IndexOf("+14 to armor", StringComparison.Ordinal) < 0 || popupJoined.IndexOf("0 to armor", StringComparison.Ordinal) >= 0)
                        issues.Add($"PopupTextMismatch('{popupJoined}')");

                    // Push window first (OnPush resets panelLabel), then simulate DFU's post-click "0 to armor" reset.
                    DaggerfallUI.UIManager.PushWindow(invWin);
                    try
                    {
                        panelLabel.SetText(new[] { new TextFile.Token { formatting = TextFile.Formatting.Text, text = "0 to armor" } });
                        CustomMaterialInventoryUiHook.TickInfoPanelSync();
                    }
                    finally
                    {
                        if (DaggerfallUI.UIManager.TopWindow == invWin)
                            DaggerfallUI.UIManager.PopWindow();
                    }

                    string panelJoined = JoinMultiFormatText(panelLabel);
                    if (panelJoined.IndexOf("+14 to armor", StringComparison.Ordinal) < 0 || panelJoined.IndexOf("0 to armor", StringComparison.Ordinal) >= 0)
                        issues.Add($"SidePanelTextMismatch('{panelJoined}')");
                }
                finally
                {
                    lastHoveredField.SetValue(null, null);
                }
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[11AG.6-Diag] Info popup / side panel armor sync failures: [{string.Join(", ", issues)}]");

            CustomSkillTestHarness.Assert(ok, "11AG.6: Info-mode DaggerfallMessageBox popup and side info panel stay synced with scaled R&R armor rating", ref passed, ref total, failures);
        }

        private static string JoinMultiFormatText(MultiFormatTextLabel label)
        {
            if (label?.TextLabels == null)
                return string.Empty;

            var parts = new List<string>(label.TextLabels.Count);
            for (int i = 0; i < label.TextLabels.Count; i++)
            {
                if (!string.IsNullOrEmpty(label.TextLabels[i]?.Text))
                    parts.Add(label.TextLabels[i].Text);
            }
            return string.Join(" | ", parts);
        }

        private sealed class SimulatedRriMailItem : DaggerfallUnityItem

        {
            public SimulatedRriMailItem(int templateIndex) : base(ItemGroups.Armor, templateIndex) { }
            public override int NativeMaterialValue => nativeMaterialValue >= (int)ArmorMaterialTypes.Iron ? nativeMaterialValue - 0x0100 : nativeMaterialValue;
            public override EquipSlots GetEquipSlot() => CustomMaterialRriClassifier.RriTemplateTable[TemplateIndex].EquipSlot;
            public override int GetMaterialArmorValue() => 0;
            public override int GetEnchantmentPower() => Mathf.Max(0, enchantmentPoints + Mathf.FloorToInt(enchantmentPoints * FormulaHelper.GetArmorEnchantmentMultiplier((ArmorMaterialTypes)nativeMaterialValue)));
        }

        private sealed class SimulatedRriBrigandineItem : DaggerfallUnityItem
        {
            public SimulatedRriBrigandineItem(int templateIndex) : base(ItemGroups.Armor, templateIndex) { }
            public override int NativeMaterialValue => nativeMaterialValue >= (int)ArmorMaterialTypes.Iron ? nativeMaterialValue - 0x0200 : nativeMaterialValue;
            public override EquipSlots GetEquipSlot() => CustomMaterialRriClassifier.RriTemplateTable[TemplateIndex].EquipSlot;
            public override int GetMaterialArmorValue() => 0;
            public override int GetEnchantmentPower() => Mathf.Max(0, enchantmentPoints + Mathf.FloorToInt(enchantmentPoints * FormulaHelper.GetArmorEnchantmentMultiplier((ArmorMaterialTypes)nativeMaterialValue)));
        }

        private sealed class SimulatedRriWeaponItem : DaggerfallUnityItem
        {
            public SimulatedRriWeaponItem(int templateIndex) : base(ItemGroups.Weapons, templateIndex) { }
        }
    }
}
