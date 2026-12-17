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
using DaggerfallConnect.Utility;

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
    /// | 11AG.7  | R&R Fur/Leather/Brigandine sub-variant &      | Resolves Fur (0..7), Brigandine (8..15), and  |
    /// |         | ItemHelmet (522) race/gender record offsets   | Leather (16..19) across 520..526 & 522        |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 11AG.8  | R&R metal-only pixel tinting & dual-archive   | Tints neutral metal studs/blades only; seeds  |
    /// |         | ItemHelper cache seeding + paperdoll offset   | both inventory (520) & paperdoll (249) keys   |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 11AG.9  | EnsureValidPlayerGenderRaceArchive gender &   | Adapts 245 default to active player gender &  |
    /// |         | race adaptation on R&R armor items            | race (245..252) without altering shortName    |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 11AG.10 | Exhaustive 8 Gender/Race x 7 Slots x 3 Sub-   | All variants/metal tiers resolve valid R&R    |
    /// |         | Variants x 10 Metal Tiers + AC & pixel matrix | textures/rects, stud-only dye & scaled AC     |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 11AG.11 | Off-hand (513_1-0/514_1-0) dual-record seed,  | Off-hand GetItemImage succeeds, FPSWeapon     |
    /// |         | FPSWeapon ItemTintColor fallback & 7-pc AC    | falls back to ItemTintColor, 7-pc AC = +98    |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 11AG.12 | Split TargetWeaponTags/TargetArmorTags &      | Honors "None"/"Vanilla"/"RRI" loot tags and   |
    /// |         | scoped VisualArmorTypes (:0, :Vanilla, :RRI)  | resolves inline/scoped variants cleanly       |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 11AG.13 | LeatherTintColor & LeatherDyeColor +          | Tints vanilla 0x40..0x5F & R&R brown leather/ |
    /// |         | two-tone metal/leather isolation              | fur without mutating metal or skin pixels     |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 11AG.14 | Incoming OnArmorHit, OnArmorMitigated,        | Emits per-slot armor/type/material/mitigation |
    /// |         | OnArmorMaterialHit & OnUnarmoredHit events    | and unarmored-slot tallies accurately         |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite11_MaterialRriCompatTests
    {
        private const string MAT_RRI_TEST_ID = Suite11_MaterialCatalog.MAT_RRI_TEST_ID;
        private const string MAT_RRI_NO_ENCH_ID = Suite11_MaterialCatalog.MAT_RRI_NO_ENCH_ID;
        private const string MAT_RRI_IRON_DAEDRIC_ID = Suite11_MaterialCatalog.MAT_RRI_IRON_DAEDRIC_ID;
        private const string ZERO_TO_ARMOR_TEXT = "0 to armor";

        /// <summary>Executes all <c>11AG</c> RoleplayRealism-Items compatibility checks.</summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            Suite11_MaterialCatalog.RegisterRriCompatMaterials();

            try
            {
                TestTemplateTableAndRawMaterialLookup(ref passed, ref total, failures);
                TestProportionalArmorRatingScaling(ref passed, ref total, failures);
                TestCanonicalNamingWithoutVariantDuplication(ref passed, ref total, failures);
                TestEnchantmentMultipliersOnRriItems(ref passed, ref total, failures);
                TestLootEligibilityAndTagMatching(ref passed, ref total, failures);
                TestInfoPopupAndSidePanelArmorSync(ref passed, ref total, failures);
                TestRriSubVariantAndRecordResolution(ref passed, ref total, failures);
                TestRriMetalOnlyTintAndDualArchiveSeeding(ref passed, ref total, failures);
                TestRriGenderAndRaceArchiveSync(ref passed, ref total, failures);
                TestExhaustiveGenderRaceVariantTierAndArmorValueMatrix(ref passed, ref total, failures);
                TestRriOffhandSeedingFpsFallbackAndFullSetAc(ref passed, ref total, failures);
                TestSplitTargetTagsAndScopedVisualVariants(ref passed, ref total, failures);
                TestLeatherTintAndTwoToneDyeing(ref passed, ref total, failures);
                TestIncomingArmorAndUnarmoredHitEvents(ref passed, ref total, failures);
            }
            finally

            {
                Suite11_MaterialCatalog.UnregisterRriCompatMaterials();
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
                    panelLabel.SetText(new[] { new TextFile.Token { formatting = TextFile.Formatting.Text, text = ZERO_TO_ARMOR_TEXT } });

                    var msgBox = new DaggerfallMessageBox(DaggerfallUI.UIManager, invWin);
                    lastHoveredField.SetValue(null, brigItem);
                    onInfoBoxMethod.Invoke(null, new object[] { msgBox });

                    var popupLabel = msgBoxLabelField.GetValue(msgBox) as MultiFormatTextLabel;
                    string popupJoined = JoinMultiFormatText(popupLabel);
                    if (popupJoined.IndexOf("+14 to armor", StringComparison.Ordinal) < 0 || popupJoined.IndexOf(ZERO_TO_ARMOR_TEXT, StringComparison.Ordinal) >= 0)
                        issues.Add($"PopupTextMismatch('{popupJoined}')");

                    // Push window first (OnPush resets panelLabel), then simulate DFU's post-click "0 to armor" reset.
                    DaggerfallUI.UIManager.PushWindow(invWin);
                    try
                    {
                        panelLabel.SetText(new[] { new TextFile.Token { formatting = TextFile.Formatting.Text, text = ZERO_TO_ARMOR_TEXT } });
                        CustomMaterialInventoryUiHook.TickInfoPanelSync();
                    }
                    finally
                    {
                        if (DaggerfallUI.UIManager.TopWindow == invWin)
                            DaggerfallUI.UIManager.PopWindow();
                    }

                    string panelJoined = JoinMultiFormatText(panelLabel);
                    if (panelJoined.IndexOf("+14 to armor", StringComparison.Ordinal) < 0 || panelJoined.IndexOf(ZERO_TO_ARMOR_TEXT, StringComparison.Ordinal) >= 0)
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

        /// <summary>11AG.7: Verifies Fur/Leather/Brigandine sub-variant resolution and record offsets across 520..526 and ItemHelmet (522).</summary>
        private static void TestRriSubVariantAndRecordResolution(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            RriTemplateSpec jerkinSpec = CustomMaterialRriClassifier.RriTemplateTable[520];
            RriTemplateSpec helmetSpec = CustomMaterialRriClassifier.RriTemplateTable[522];

            var furDef = new CustomMaterialDefinition { VisualArmorTypes = new List<string> { "Fur" } };
            var leatherDef = new CustomMaterialDefinition { VisualArmorTypes = new List<string> { "Leather" } };
            var brigDef = new CustomMaterialDefinition { VisualArmorTypes = new List<string> { "Brigandine" } };
            var explicitFurDef = new CustomMaterialDefinition { ArmorVariant = 0 };

            if (CustomMaterialRriClassifier.ResolveRriSubVariant(jerkinSpec, furDef) != RriSubVariant.Fur)
                issues.Add("FurKeywordSubVariantMismatch");
            if (CustomMaterialRriClassifier.ResolveRriSubVariant(jerkinSpec, leatherDef) != RriSubVariant.Leather)
                issues.Add("LeatherKeywordSubVariantMismatch");
            if (CustomMaterialRriClassifier.ResolveRriSubVariant(jerkinSpec, brigDef) != RriSubVariant.Brigandine)
                issues.Add("BrigandineKeywordSubVariantMismatch");
            if (CustomMaterialRriClassifier.ResolveRriSubVariant(jerkinSpec, explicitFurDef) != RriSubVariant.Fur)
                issues.Add("ExplicitArmorVariant0Mismatch");

            var maleJerkin = new SimulatedRriBrigandineItem(520) { PlayerTextureArchive = 249 };
            var femaleJerkin = new SimulatedRriBrigandineItem(520) { PlayerTextureArchive = 245 };
            if (CustomMaterialRriVisualBridge.ResolveSourceRecordForSubVariant(maleJerkin, jerkinSpec, RriSubVariant.Fur, 14) != 6)
                issues.Add("MaleJerkinFurRecord!=6");
            if (CustomMaterialRriVisualBridge.ResolveSourceRecordForSubVariant(maleJerkin, jerkinSpec, RriSubVariant.Brigandine, 14) != 14)
                issues.Add("MaleJerkinBrigRecord!=14");
            if (CustomMaterialRriVisualBridge.ResolveSourceRecordForSubVariant(maleJerkin, jerkinSpec, RriSubVariant.Leather, 14) != 17)
                issues.Add("MaleJerkinLeatherRecord!=17");
            if (CustomMaterialRriVisualBridge.ResolveSourceRecordForSubVariant(femaleJerkin, jerkinSpec, RriSubVariant.Fur, 10) != 2)
                issues.Add("FemaleJerkinFurRecord!=2");

            // ItemHelmet (522) maps race/gender archives across 1/2/5/6 and 16..19.
            var argonianMaleHelm = new SimulatedRriBrigandineItem(522) { PlayerTextureArchive = 252 };
            var bretonFemaleHelm = new SimulatedRriBrigandineItem(522) { PlayerTextureArchive = 245 };
            if (CustomMaterialRriVisualBridge.ResolveSourceRecordForSubVariant(argonianMaleHelm, helmetSpec, RriSubVariant.Fur, 13) != 5)
                issues.Add("ArgonianMaleHelmFur!=5");
            if (CustomMaterialRriVisualBridge.ResolveSourceRecordForSubVariant(argonianMaleHelm, helmetSpec, RriSubVariant.Leather, 13) != 19)
                issues.Add("ArgonianMaleHelmLeather!=19");
            if (CustomMaterialRriVisualBridge.ResolveSourceRecordForSubVariant(bretonFemaleHelm, helmetSpec, RriSubVariant.Fur, 9) != 1)
                issues.Add("BretonFemaleHelmFur!=1");
            if (CustomMaterialRriVisualBridge.ResolveSourceRecordForSubVariant(bretonFemaleHelm, helmetSpec, RriSubVariant.Leather, 9) != 18)
                issues.Add("BretonFemaleHelmLeather!=18");

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[11AG.7-Diag] R&R sub-variant / record offset failures: [{string.Join(", ", issues)}]");

            CustomSkillTestHarness.Assert(ok, "11AG.7: R&R Fur/Leather/Brigandine sub-variants and ItemHelmet (522) race/gender record offsets resolve accurately", ref passed, ref total, failures);
        }

        /// <summary>11AG.8: Verifies metal-only pixel tinting preserves warm brown leather/wood while tinting neutral metal studs/blades and seeding inventory + paperdoll keys.</summary>
        private static void TestRriMetalOnlyTintAndDualArchiveSeeding(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            var brownLeather = new Color32(128, 76, 38, 255);
            var neutralStud = new Color32(150, 150, 152, 255);
            var transparent = new Color32(0, 0, 0, 0);

            var pixels = new[] { brownLeather, neutralStud, transparent };
            var silverRef = new[] { new Color32(210, 210, 215, 255), new Color32(220, 220, 225, 255), transparent };
            CustomMaterialRriVisualBridge.ApplyMetalOnlyTint(pixels, silverRef, new Color(0.2f, 0.8f, 1.0f, 1.0f));

            if (pixels[0].r != brownLeather.r || pixels[0].g != brownLeather.g || pixels[0].b != brownLeather.b)
                issues.Add($"LeatherBodyModified({pixels[0]})");
            if (pixels[1].b <= pixels[1].r || pixels[1].b < 180)
                issues.Add($"MetalStudNotTintedBlue({pixels[1]})");
            if (pixels[2].a != 0)
                issues.Add("TransparentPixelModified");

            var brigItem = new SimulatedRriBrigandineItem(520) { PlayerTextureArchive = 249 };
            CustomMaterialDefinition mat = CustomMaterialRegistry.GetById(MAT_RRI_TEST_ID);
            var dummyTex = new Texture2D(4, 4, TextureFormat.ARGB32, false);
            try
            {
                var imgData = new ImageData
                {
                    type = ImageTypes.TEXTURE,
                    filename = "TEXTURE.520",
                    record = 14,
                    frame = 0,
                    texture = dummyTex,
                    width = 4,
                    height = 4,
                    offset = new DFPosition(215, 32)
                };
                CustomMaterialItemTintHelper.SeedCustomImageDataForItem(brigItem, mat, 520, 14, imgData);
                if (!CustomMaterialItemTintHelper.HasSeededTextureInItemHelperForTest(brigItem))
                    issues.Add("DualArchiveInventorySeedMissing");
            }
            finally
            {
                CustomMaterialItemTintHelper.EvictItemFromItemHelperCacheForTest(brigItem);
                UnityEngine.Object.Destroy(dummyTex);
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[11AG.8-Diag] R&R metal-only tint / dual-archive seeding failures: [{string.Join(", ", issues)}]");

            CustomSkillTestHarness.Assert(ok, "11AG.8: R&R metal-only tinting preserves brown leather/wood while tinting neutral metal pixels and seeding ItemHelper cache", ref passed, ref total, failures);
        }

        /// <summary>11AG.9: Verifies CustomMaterialRriCompat.AlignArmorGenderRaceArchive adapts 245 defaults to the active player's gender and race.</summary>
        private static void TestRriGenderAndRaceArchiveSync(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player != null)
            {
                var rriJerkin = new SimulatedRriBrigandineItem(520)
                {
                    PlayerTextureArchive = ItemBuilder.firstFemaleArchive,
                    shortName = "Jerkin"
                };

                CustomMaterialRriCompat.AlignArmorGenderRaceArchive(rriJerkin);

                bool isFemale = player.Gender == Genders.Female;
                bool inExpectedGenderBand = isFemale
                    ? (rriJerkin.PlayerTextureArchive >= 245 && rriJerkin.PlayerTextureArchive <= 248)
                    : (rriJerkin.PlayerTextureArchive >= 249 && rriJerkin.PlayerTextureArchive <= 252);

                if (!inExpectedGenderBand)
                    issues.Add($"ArchiveGenderMismatch(playerGender={player.Gender}, archive={rriJerkin.PlayerTextureArchive})");
                if (rriJerkin.shortName != "Jerkin")
                    issues.Add($"ShortNameMutated('{rriJerkin.shortName}')");
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[11AG.9-Diag] R&R gender/race archive sync failures: [{string.Join(", ", issues)}]");

            CustomSkillTestHarness.Assert(ok, "11AG.9: CustomMaterialRriCompat.AlignArmorGenderRaceArchive aligns R&R armor archives to active player gender and race without altering shortName", ref passed, ref total, failures);
        }

        /// <summary>
        /// 11AG.10: Exhaustive matrix across all 8 gender/race archives (245..252), 7 armor slots (520..526),
        /// 3 sub-variants (Brigandine/Leather/Fur), 10 metal tiers (Iron..Daedric), real-texture stud/leather
        /// pixel preservation, paperdoll XML rect placement, and live equipped PlayerEntity ArmorValues.
        /// </summary>
        private static void TestExhaustiveGenderRaceVariantTierAndArmorValueMatrix(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            Mod rriMod = ModCompatHelper.FindEnabledMod(ModCompatKeys.GUID_ROLEPLAY_REALISM_ITEMS, ModCompatKeys.MOD_ROLEPLAY_REALISM_ITEMS);

            VerifyArchiveVariantAndMetalTierAssets(rriMod, issues);
            VerifyRealRriTextureStudTinting(rriMod, issues);
            VerifyAllRriSlotsLiveArmorValues(issues);

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[11AG.10-Diag] R&R exhaustive gender/race/variant/tier/AC matrix failures ({issues.Count}): [{string.Join(", ", issues.GetRange(0, Math.Min(12, issues.Count)))}]");

            CustomSkillTestHarness.Assert(ok, "11AG.10: Exhaustive 8 Gender/Race x 7 Slots x 3 Sub-Variants x 10 Metal Tiers matrix, real-texture stud/leather tinting, paperdoll rects, and live equipped ArmorValues pass", ref passed, ref total, failures);
        }

        private static void VerifyArchiveVariantAndMetalTierAssets(Mod rriMod, List<string> issues)
        {
            RriSubVariant[] subVariants = CustomMaterialRriClassifier.ALL_RRI_SUB_VARIANTS;
            for (int archive = 245; archive <= 252; archive++)
            {
                for (int templateId = 520; templateId <= 526; templateId++)
                {
                    RriTemplateSpec spec = CustomMaterialRriClassifier.RriTemplateTable[templateId];
                    var probe = new SimulatedRriBrigandineItem(templateId) { PlayerTextureArchive = archive };
                    for (int sv = 0; sv < subVariants.Length; sv++)
                        VerifySingleArchiveSubVariantEntry(rriMod, spec, probe, subVariants[sv], issues);
                }
            }
        }

        private static void VerifySingleArchiveSubVariantEntry(
            Mod rriMod,
            RriTemplateSpec spec,
            SimulatedRriBrigandineItem probe,
            RriSubVariant subVar,
            List<string> issues)
        {
            int rec = CustomMaterialRriVisualBridge.ResolveSourceRecordForSubVariant(probe, spec, subVar, 10);
            if (rriMod == null)
                return;

            int templateId = probe.TemplateIndex;
            int archive = probe.PlayerTextureArchive;
            string baseAsset = $"{templateId}_{rec}-0";
            if (!rriMod.HasAsset(baseAsset))
            {
                issues.Add($"MissingRriAsset({baseAsset}, arch={archive}, subVar={subVar})");
                return;
            }

            if (!DaggerfallWorkshop.Utility.AssetInjection.XMLManager.TryReadXml(
                    DaggerfallWorkshop.Utility.AssetInjection.TextureReplacement.TexturesPath,
                    baseAsset,
                    out DaggerfallWorkshop.Utility.AssetInjection.XMLManager xml))
            {
                issues.Add($"MissingPaperdollXml({baseAsset})");
            }
            else
            {
                Rect rect = xml.GetRect("rect", Rect.zero, 1f);
                if (rect.width <= 0f || rect.height <= 0f)
                    issues.Add($"InvalidPaperdollRect({baseAsset}, rect={rect})");
            }

            if (subVar != RriSubVariant.Brigandine)
                return;

            MetalTypes[] allMetalTiers = CombatDomainKeys.ALL_VANILLA_METAL_TYPES;
            for (int m = 0; m < allMetalTiers.Length; m++)
            {
                string metalAsset = allMetalTiers[m] == MetalTypes.Silver ? baseAsset : $"{baseAsset}_{allMetalTiers[m]}";
                if (!rriMod.HasAsset(metalAsset))
                    issues.Add($"MissingMetalVariant({metalAsset})");
            }
        }

        private static void VerifyRealRriTextureStudTinting(Mod rriMod, List<string> issues)
        {
            if (rriMod == null)
                return;

            string[] sampleAssets = new[] { "520_14-0", "520_10-0", "513_0-0", "514_0-0" };
            for (int s = 0; s < sampleAssets.Length; s++)
            {
                string asset = sampleAssets[s];
                Texture2D raw = rriMod.HasAsset(asset) ? rriMod.GetAsset<Texture2D>(asset) : null;
                if (raw == null)
                    continue;

                Color32[] beforePixels = ReadTexturePixels32(raw);
                Color32[] afterPixels = (Color32[])beforePixels.Clone();
                CustomMaterialRriVisualBridge.ApplyMetalOnlyTint(afterPixels, null, new Color(0.2f, 0.8f, 1.0f, 1.0f));
                AuditTintedPixelArrays(asset, beforePixels, afterPixels, issues);
            }
        }

        private static Color32[] ReadTexturePixels32(Texture2D raw)
        {
            RenderTexture tmp = RenderTexture.GetTemporary(raw.width, raw.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture prev = RenderTexture.active;
            Graphics.Blit(raw, tmp);
            RenderTexture.active = tmp;
            var readable = new Texture2D(raw.width, raw.height, TextureFormat.ARGB32, false);
            readable.ReadPixels(new Rect(0, 0, raw.width, raw.height), 0, 0);
            readable.Apply(false, false);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(tmp);

            Color32[] pixels = readable.GetPixels32();
            UnityEngine.Object.Destroy(readable);
            return pixels;
        }

        private static void AuditTintedPixelArrays(string asset, Color32[] beforePixels, Color32[] afterPixels, List<string> issues)
        {
            int tintedMetalCount = 0;
            for (int p = 0; p < beforePixels.Length; p++)
            {
                Color32 b = beforePixels[p];
                Color32 a = afterPixels[p];
                if (b.a == 0)
                    continue;

                int spread = Mathf.Max(b.r, Mathf.Max(b.g, b.b)) - Mathf.Min(b.r, Mathf.Min(b.g, b.b));
                bool changed = b.r != a.r || b.g != a.g || b.b != a.b;
                if (spread > 28 && changed)
                {
                    issues.Add($"LeatherOrWoodModified({asset}, px={p}, before={b}, after={a})");
                    break;
                }
                if (spread <= 28 && changed)
                    tintedMetalCount++;
            }

            if (tintedMetalCount == 0)
                issues.Add($"NoMetalPixelsTinted({asset})");
        }

        private static void VerifyAllRriSlotsLiveArmorValues(List<string> issues)
        {
            var dummyPlayer = new PlayerEntity(null);
            sbyte[] baselineAc = (sbyte[])dummyPlayer.ArmorValues.Clone();
            for (int templateId = 515; templateId <= 526; templateId++)
            {
                RriTemplateSpec spec = CustomMaterialRriClassifier.RriTemplateTable[templateId];
                DaggerfallUnityItem piece = spec.ArmorTier == RriArmorTier.Mail
                    ? (DaggerfallUnityItem)new SimulatedRriMailItem(templateId)
                    : new SimulatedRriBrigandineItem(templateId);

                CustomMaterialRegistry.ApplyMaterial(piece, MAT_RRI_IRON_DAEDRIC_ID);
                dummyPlayer.ItemEquipTable.EquipItem(piece, alwaysEquip: true);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: dummyPlayer);

                int slotIdx = (int)MapEquipSlotToBodyPart(spec.EquipSlot);
                int expectedScaledAr = CustomMaterialRriArmorScaler.ResolveScaledArmorRating(piece, 10);
                int actualAcDelta = baselineAc[slotIdx] - dummyPlayer.ArmorValues[slotIdx];
                if (actualAcDelta != expectedScaledAr * 5)
                    issues.Add($"SlotAcDeltaMismatch(id={templateId}, slot={spec.EquipSlot}, delta={actualAcDelta}, expected={expectedScaledAr * 5})");

                dummyPlayer.ItemEquipTable.UnequipItem(piece);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: dummyPlayer);
            }
        }

        /// <summary>
        /// 11AG.11: Verifies off-hand (LeftHand record 1) weapon seeding on 513/514 without SetPixels32 errors,
        /// first-person FPSWeapon ItemTintColor fallback, and full 7-piece Brigandine combined equipped AC (+98).
        /// </summary>
        private static void TestRriOffhandSeedingFpsFallbackAndFullSetAc(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            const string itemTintOnlyMatId = "Suite11.RriItemTintOnlyMat";
            ModManager.Instance.SendModMessage(
                CustomSkillFrameworkMod.ModTitle,
                ModMessageNames.REGISTER_MATERIAL,
                new Dictionary<string, object>
                {
                    { MaterialDefinitionKeys.MATERIAL_ID, itemTintOnlyMatId },
                    { MaterialDefinitionKeys.DISPLAY_NAME, "Frost-Studded" },
                    { MaterialDefinitionKeys.EQUIVALENT_TIER, WeaponMaterialTypes.Ebony },
                    { MaterialDefinitionKeys.METAL_TINT_COLOR, "#33CCFF" },
                    { MaterialDefinitionKeys.ALLOW_LOOT, false },
                    { MaterialDefinitionKeys.ALLOW_SHOPS, false }
                });

            try
            {
                CustomMaterialDefinition tintMat = CustomMaterialRegistry.GetById(itemTintOnlyMatId);
                VerifyOffhandWeaponImageSeeding(itemTintOnlyMatId, issues);
                VerifyFpsWeaponItemTintFallback(itemTintOnlyMatId, tintMat, issues);
                VerifyFullBrigandineSetAc(issues);
            }
            finally
            {
                CustomMaterialRegistry.UnregisterMaterial(itemTintOnlyMatId);
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[11AG.11-Diag] R&R off-hand / FPS fallback / full-set AC failures: [{string.Join(", ", issues)}]");

            CustomSkillTestHarness.Assert(ok, "11AG.11: R&R off-hand (513_1-0/514_1-0) dual-record seeding, FPSWeapon ItemTintColor fallback, and 7-piece Brigandine combined AC (+98) pass", ref passed, ref total, failures);
        }

        private static void VerifyOffhandWeaponImageSeeding(string itemTintOnlyMatId, List<string> issues)
        {
            bool rriActive = CustomMaterialRriClassifier.IsRoleplayRealismItemsActive();
            int[] weaponTemplates = new[] { 513, 514 };
            for (int i = 0; i < weaponTemplates.Length; i++)
            {
                int tplId = weaponTemplates[i];
                var wep = new SimulatedRriWeaponItem(tplId);
                CustomMaterialRegistry.ApplyMaterial(wep, itemTintOnlyMatId);
                if (!rriActive || DaggerfallUnity.Instance?.ItemHelper == null)
                    continue;

                try
                {
                    wep.SimulatedInventoryRecord = 0;
                    ImageData rightImg = DaggerfallUnity.Instance.ItemHelper.GetItemImage(wep, true, true);
                    wep.SimulatedInventoryRecord = 1;
                    ImageData leftImg = DaggerfallUnity.Instance.ItemHelper.GetItemImage(wep, true, true);
                    if (rightImg.texture == null || leftImg.texture == null)
                        issues.Add($"NullWeaponTexture(id={tplId})");
                }
                catch (Exception ex)
                {
                    issues.Add($"OffhandGetItemImageThrew(id={tplId}, err={ex.GetType().Name})");
                }
                finally
                {
                    wep.SimulatedInventoryRecord = 0;
                    CustomMaterialItemTintHelper.EvictItemFromItemHelperCacheForTest(wep);
                    wep.SimulatedInventoryRecord = 1;
                    CustomMaterialItemTintHelper.EvictItemFromItemHelperCacheForTest(wep);
                }
            }
        }

        private static void VerifyFpsWeaponItemTintFallback(string itemTintOnlyMatId, CustomMaterialDefinition tintMat, List<string> issues)
        {
            var axeForFps = new SimulatedRriWeaponItem(513);
            CustomMaterialRegistry.ApplyMaterial(axeForFps, itemTintOnlyMatId);
            var go = new GameObject("Suite11_RriFpsWeaponProbe");
            try
            {
                var fpsWeapon = go.AddComponent<FPSWeapon>();
                MethodInfo applyFpsMethod = typeof(CustomMaterialWeaponVisualHook).GetMethod(
                    "ApplyCustomWeaponVisuals",
                    BindingFlags.Static | BindingFlags.NonPublic);
                if (applyFpsMethod != null && tintMat != null)
                {
                    applyFpsMethod.Invoke(null, new object[] { fpsWeapon, tintMat });
                    if (fpsWeapon.Tint.b <= fpsWeapon.Tint.r || fpsWeapon.Tint.b < 0.8f)
                        issues.Add($"FpsItemTintFallbackFailed(tint={fpsWeapon.Tint})");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void VerifyFullBrigandineSetAc(List<string> issues)
        {
            var dummyPlayer = new PlayerEntity(null);
            sbyte[] baselineAc = (sbyte[])dummyPlayer.ArmorValues.Clone();
            int totalScaledAr = 0;
            for (int tplId = 520; tplId <= 526; tplId++)
            {
                var piece = new SimulatedRriBrigandineItem(tplId);
                CustomMaterialRegistry.ApplyMaterial(piece, MAT_RRI_TEST_ID);
                totalScaledAr += CustomMaterialRriArmorScaler.ResolveScaledArmorRating(piece, 20);
                dummyPlayer.ItemEquipTable.EquipItem(piece, alwaysEquip: true);
            }
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: dummyPlayer);

            if (totalScaledAr != 98)
                issues.Add($"Combined7PieceAr={totalScaledAr} (expected 98)");

            for (int tplId = 520; tplId <= 526; tplId++)
            {
                RriTemplateSpec spec = CustomMaterialRriClassifier.RriTemplateTable[tplId];
                int slotIdx = (int)MapEquipSlotToBodyPart(spec.EquipSlot);
                int acDelta = baselineAc[slotIdx] - dummyPlayer.ArmorValues[slotIdx];
                if (acDelta != 70)
                    issues.Add($"FullSetSlotAcDelta(id={tplId}, slot={spec.EquipSlot}, delta={acDelta}, expected=70)");
            }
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

        private static BodyParts MapEquipSlotToBodyPart(EquipSlots slot)
        {
            switch (slot)
            {
                case EquipSlots.Head: return BodyParts.Head;
                case EquipSlots.LeftArm: return BodyParts.LeftArm;
                case EquipSlots.RightArm: return BodyParts.RightArm;
                case EquipSlots.ChestArmor: return BodyParts.Chest;
                case EquipSlots.Gloves: return BodyParts.Hands;
                case EquipSlots.LegsArmor: return BodyParts.Legs;
                case EquipSlots.Feet: return BodyParts.Feet;
                default: return BodyParts.Chest;
            }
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
            public override int InventoryTextureArchive => TemplateIndex;
            public override int InventoryTextureRecord => 14;
            public override int NativeMaterialValue => nativeMaterialValue >= (int)ArmorMaterialTypes.Iron ? nativeMaterialValue - 0x0200 : nativeMaterialValue;
            public override EquipSlots GetEquipSlot() => CustomMaterialRriClassifier.RriTemplateTable[TemplateIndex].EquipSlot;
            public override int GetMaterialArmorValue() => 0;
            public override int GetEnchantmentPower() => Mathf.Max(0, enchantmentPoints + Mathf.FloorToInt(enchantmentPoints * FormulaHelper.GetArmorEnchantmentMultiplier((ArmorMaterialTypes)nativeMaterialValue)));
        }

        private sealed class SimulatedRriWeaponItem : DaggerfallUnityItem
        {
            public int SimulatedInventoryRecord;
            public SimulatedRriWeaponItem(int templateIndex) : base(ItemGroups.Weapons, templateIndex) { }
            public override int InventoryTextureArchive => TemplateIndex;
            public override int InventoryTextureRecord => SimulatedInventoryRecord;
        }

        /// <summary>
        /// 11AG.12: Verifies split TargetWeaponTags + TargetArmorTags (including "None", "Vanilla", "RRI")
        /// and VisualArmorTypes inline variant/scope qualifiers ("Leather:0", "Leather:RRI", "Leather:Vanilla").
        /// </summary>
        private static void TestSplitTargetTagsAndScopedVisualVariants(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            RriTemplateSpec jerkinSpec = CustomMaterialRriClassifier.RriTemplateTable[520];

            var vanillaSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            var vanillaCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
            var rriBrigJerkin = new SimulatedRriBrigandineItem(520) { nativeMaterialValue = (int)ArmorMaterialTypes.Iron };

            // 1. Explicit "None" opt-out on TargetWeaponTags + RRI-only TargetArmorTags
            var armorOnlyRriMat = new CustomMaterialDefinition
            {
                TargetWeaponTags = new List<string> { "None" },
                TargetArmorTags = new List<string> { "Brigandine" }
            };
            if (CustomMaterialLootHook.ItemMatchesMaterialTargetTags(vanillaSword, armorOnlyRriMat))
                issues.Add("TargetWeaponTags_None_DidNotBlockSword");
            if (CustomMaterialLootHook.ItemMatchesMaterialTargetTags(vanillaCuirass, armorOnlyRriMat))
                issues.Add("TargetArmorTags_Brigandine_DidNotBlockVanillaCuirass");
            if (!CustomMaterialLootHook.ItemMatchesMaterialTargetTags(rriBrigJerkin, armorOnlyRriMat))
                issues.Add("TargetArmorTags_Brigandine_BlockedRriJerkin");

            // 2. "Vanilla" vs "RRI" scope tags in TargetArmorTags
            var vanillaOnlyArmorMat = new CustomMaterialDefinition
            {
                TargetWeaponTags = new List<string> { "None" },
                TargetArmorTags = new List<string> { "Vanilla" }
            };
            if (!CustomMaterialLootHook.ItemMatchesMaterialTargetTags(vanillaCuirass, vanillaOnlyArmorMat))
                issues.Add("TargetArmorTags_Vanilla_BlockedVanillaCuirass");
            if (CustomMaterialLootHook.ItemMatchesMaterialTargetTags(rriBrigJerkin, vanillaOnlyArmorMat))
                issues.Add("TargetArmorTags_Vanilla_DidNotBlockRriJerkin");

            // 3. Inline "Leather:0" + "Fur" -> Vanilla Leather gets variant 0; R&R rolls between Fur and Leather (never Brigandine)
            var hideAndFurDef = new CustomMaterialDefinition
            {
                VisualArmorTypes = new List<string> { "Leather:0", "Fur" }
            };
            RriSubVariant hideOrFurSubVar = CustomMaterialRriClassifier.ResolveRriSubVariant(jerkinSpec, hideAndFurDef);
            if (hideOrFurSubVar != RriSubVariant.Fur && hideOrFurSubVar != RriSubVariant.Leather)
                issues.Add($"InlineLeather0WithFur_UnexpectedSubVariant(got={hideOrFurSubVar})");

            // 4. "Leather:RRI" -> ignored by vanilla silhouette resolver (falls back to ArmorRating=14 -> Plate),
            // while R&R-Items resolves RriSubVariant.Leather
            var rriOnlyLeatherDef = new CustomMaterialDefinition
            {
                ArmorRating = 14,
                VisualArmorTypes = new List<string> { "Leather:RRI" }
            };
            ArmorMaterialTypes vanillaFromRriOnly = CustomMaterialArmorSilhouetteResolver.ResolveTargetArmorMaterialType(rriOnlyLeatherDef);
            if (vanillaFromRriOnly != ArmorMaterialTypes.Iron)
                issues.Add($"LeatherRri_VanillaSilhouetteNotSkipped(got={vanillaFromRriOnly})");
            if (CustomMaterialRriClassifier.ResolveRriSubVariant(jerkinSpec, rriOnlyLeatherDef) != RriSubVariant.Leather)
                issues.Add("LeatherRri_DidNotSelectRriLeather");

            // 5. "Leather:Vanilla" + "Fur" -> vanilla gets Leather; R&R skips Leather:Vanilla and picks Fur
            var vanillaOnlyLeatherDef = new CustomMaterialDefinition
            {
                VisualArmorTypes = new List<string> { "Leather:Vanilla", "Fur" }
            };
            if (CustomMaterialRriClassifier.ResolveRriSubVariant(jerkinSpec, vanillaOnlyLeatherDef) != RriSubVariant.Fur)
                issues.Add("LeatherVanilla_NotIgnoredByRri");

            // 6. MetalTintColor & MetalDyeColor primary keys + legacy ItemTintColor / ArmorTintColor / DyeColor aliases
            var primaryMapped = new CustomMaterialDefinition();
            DefinitionFieldMapper<CustomMaterialDefinition>.ApplyFromDictionary(primaryMapped, new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.METAL_TINT_COLOR, "#22AAFF" },
                { MaterialDefinitionKeys.METAL_DYE_COLOR, DyeColors.Aquamarine }
            }, isPartialUpdate: false);
            if (primaryMapped.MetalTintColor != "#22AAFF" || primaryMapped.MetalDyeColor != DyeColors.Aquamarine)
                issues.Add($"MetalTintOrDyePrimaryFailed(tint='{primaryMapped.MetalTintColor}', dye={primaryMapped.MetalDyeColor})");

            var legacyMapped = new CustomMaterialDefinition();
            DefinitionFieldMapper<CustomMaterialDefinition>.ApplyFromDictionary(legacyMapped, new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.ITEM_TINT_COLOR, "#FF6633" },
                { MaterialDefinitionKeys.DYE_COLOR, DyeColors.Red }
            }, isPartialUpdate: false);
            if (legacyMapped.MetalTintColor != "#FF6633" || legacyMapped.MetalDyeColor != DyeColors.Red)
                issues.Add($"ItemTintOrDyeAliasFailed(tint='{legacyMapped.MetalTintColor}', dye={legacyMapped.MetalDyeColor})");

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[11AG.12-Diag] Split target tags / scoped visual variant failures: [{string.Join(", ", issues)}]");

            CustomSkillTestHarness.Assert(ok, "11AG.12: Split TargetWeaponTags/TargetArmorTags ('None', 'Vanilla', 'RRI') and VisualArmorTypes inline qualifiers ('Leather:0', 'Leather:RRI', 'Leather:Vanilla') pass", ref passed, ref total, failures);
        }

        /// <summary>
        /// 11AG.13: Verifies LeatherTintColor and LeatherDyeColor schema mapping, preset dye composition,
        /// vanilla leather/skin/metal ramp isolation (including footwear 0x40..0x4F calf protection),
        /// real vanilla Leather textures, and real two-tone R&amp;R-Items textures.
        /// </summary>
        private static void TestLeatherTintAndTwoToneDyeing(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();

            VerifyLeatherSchemaAndPresetComposition(issues);
            VerifyVanillaRampAndFootwearIsolation(issues);
            VerifyRealVanillaAndRriDyedTextures(issues);

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[11AG.13-Diag] LeatherTintColor / two-tone dyeing failures: [{string.Join(", ", issues)}]");

            CustomSkillTestHarness.Assert(ok, "11AG.13: LeatherTintColor & LeatherDyeColor schema mapping, preset composition, footwear calf isolation, and real vanilla/R&R dyed textures pass", ref passed, ref total, failures);
        }

        private static void VerifyLeatherSchemaAndPresetComposition(List<string> issues)
        {
            var leatherMapped = new CustomMaterialDefinition();
            DefinitionFieldMapper<CustomMaterialDefinition>.ApplyFromDictionary(leatherMapped, new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.LEATHER_TINT_COLOR, "#2E8B57" },
                { MaterialDefinitionKeys.LEATHER_DYE_COLOR, DyeColors.Green }
            }, isPartialUpdate: false);
            if (leatherMapped.LeatherTintColor != "#2E8B57" || leatherMapped.LeatherDyeColor != DyeColors.Green)
                issues.Add($"LeatherSchemaMappingFailed(tint='{leatherMapped.LeatherTintColor}', dye={leatherMapped.LeatherDyeColor})");

            var twoTonePresetDef = new CustomMaterialDefinition
            {
                MetalDyeColor = DyeColors.Blue,
                LeatherDyeColor = DyeColors.Red
            };
            if (!CustomMaterialItemTintHelper.ResolveEffectiveSurfaceTints(twoTonePresetDef, out Color? metalCol, out Color? leatherCol) ||
                !metalCol.HasValue || !leatherCol.HasValue)
            {
                issues.Add("TwoToneDyePresetCompositionFailed");
            }
        }

        private static void VerifyVanillaRampAndFootwearIsolation(List<string> issues)
        {
            // Non-footwear: 0x00, 0x48, and 0x7A (warm brown) tint green; 0x65 (skin) and 0x75 (neutral grey) stay untouched
            byte[] rawIndices = new byte[] { 0x00, 0x48, 0x7A, 0x65, 0x75 };
            Color32[] vanillaPixels = new Color32[]
            {
                new Color32(50, 45, 34, 255),
                new Color32(140, 90, 50, 255),
                new Color32(123, 92, 60, 255),
                new Color32(210, 170, 140, 255),
                new Color32(160, 160, 165, 255)
            };
            CustomMaterialItemTintTextureBuilder.ApplyLeatherRampTint(rawIndices, vanillaPixels, Color.green, includeFleshBrownRamp: true);
            if (vanillaPixels[0].g <= vanillaPixels[0].r || vanillaPixels[1].g <= vanillaPixels[1].r || vanillaPixels[2].g <= vanillaPixels[2].r)
                issues.Add($"VanillaLeatherPixelsNotTintedGreen({vanillaPixels[0]}, {vanillaPixels[1]}, {vanillaPixels[2]})");
            if (vanillaPixels[3].r != 210 || vanillaPixels[3].g != 170 || vanillaPixels[3].b != 140)
                issues.Add($"VanillaSkinPixelMutated(got={vanillaPixels[3]})");
            if (vanillaPixels[4].r != 160 || vanillaPixels[4].g != 160 || vanillaPixels[4].b != 165)
                issues.Add($"VanillaMetalPixelMutatedByLeatherTint(got={vanillaPixels[4]})");

            // Footwear (includeFleshBrownRamp: false): 0x48 calf stays untouched while 0x7A leather shoe toe tints green
            Color32[] footwearPixels = new Color32[]
            {
                new Color32(134, 103, 65, 255), // 0x48 exposed calf skin
                new Color32(123, 92, 60, 255)   // 0x7A leather shoe toe
            };
            CustomMaterialItemTintTextureBuilder.ApplyLeatherRampTint(new byte[] { 0x48, 0x7A }, footwearPixels, Color.green, includeFleshBrownRamp: false);
            if (footwearPixels[0].r != 134 || footwearPixels[0].g != 103 || footwearPixels[0].b != 65)
                issues.Add($"FootwearCalfSkinMutated(got={footwearPixels[0]})");
            if (footwearPixels[1].g <= footwearPixels[1].r)
                issues.Add($"FootwearShoeToeNotTinted(got={footwearPixels[1]})");

            // R&R two-tone pixel test: neutral grey stud -> blue MetalTintColor; warm brown leather -> green LeatherTintColor
            Color32[] rriPixels = new Color32[]
            {
                new Color32(150, 150, 155, 255),
                new Color32(135, 85, 45, 255)
            };
            CustomMaterialRriVisualBridge.ApplyRriSurfaceTints(rriPixels, null, Color.blue, Color.green);
            if (rriPixels[0].b <= rriPixels[0].r || rriPixels[0].b <= rriPixels[0].g)
                issues.Add($"RriMetalStudNotBlue(got={rriPixels[0]})");
            if (rriPixels[1].g <= rriPixels[1].r || rriPixels[1].g <= rriPixels[1].b)
                issues.Add($"RriLeatherBodyNotGreen(got={rriPixels[1]})");
        }

        private static void VerifyRealVanillaAndRriDyedTextures(List<string> issues)
        {
            // Real DFU paperdoll texture build (Archive 251 Rec 0 = Leather Cuirass)
            if (CustomMaterialItemTintTextureBuilder.TryBuildTintedItemImageData(
                    251, 0, removeMask: true, metalTintColor: null, leatherTintColor: new Color(0.18f, 0.55f, 0.34f), out ImageData leatherImg) &&
                leatherImg.texture != null)
            {
                Color32[] texPixels = leatherImg.texture.GetPixels32();
                int greenDominant = 0;
                for (int i = 0; i < texPixels.Length; i++)
                {
                    if (texPixels[i].a > 0 && texPixels[i].g > texPixels[i].r + 10)
                        greenDominant++;
                }
                if (greenDominant == 0)
                    issues.Add("RealVanillaLeatherCuirassHadZeroGreenPixels");
            }

            // Real R&R-Items two-tone Brigandine texture (520_10-0: crimson leather + gold metal studs)
            if (CustomMaterialRriClassifier.IsRoleplayRealismItemsActive())
            {
                const string twoToneMatId = "Suite11.RriTwoToneTestMat";
                ModManager.Instance.SendModMessage(
                    CustomSkillFrameworkMod.ModTitle,
                    ModMessageNames.REGISTER_MATERIAL,
                    new Dictionary<string, object>
                    {
                        { MaterialDefinitionKeys.MATERIAL_ID, twoToneMatId },
                        { MaterialDefinitionKeys.DISPLAY_NAME, "Crimson-Gilt" },
                        { MaterialDefinitionKeys.EQUIVALENT_TIER, WeaponMaterialTypes.Ebony },
                        { MaterialDefinitionKeys.METAL_TINT_COLOR, "#FFD700" },
                        { MaterialDefinitionKeys.LEATHER_TINT_COLOR, "#9B111E" },
                        { MaterialDefinitionKeys.ALLOW_LOOT, false },
                        { MaterialDefinitionKeys.ALLOW_SHOPS, false }
                    });

                try
                {
                    var jerkin = new SimulatedRriBrigandineItem(520) { PlayerTextureArchive = 251 };
                    CustomMaterialRegistry.ApplyMaterial(jerkin, twoToneMatId);
                    if (DaggerfallUnity.Instance?.ItemHelper != null)
                    {
                        ImageData img = DaggerfallUnity.Instance.ItemHelper.GetItemImage(jerkin, true, true);
                        if (img.texture == null)
                            issues.Add("RealRriTwoToneJerkinNullTexture");
                        CustomMaterialItemTintHelper.EvictItemFromItemHelperCacheForTest(jerkin);
                    }
                }
                finally
                {
                    CustomMaterialRegistry.UnregisterMaterial(twoToneMatId);
                }
            }
        }
        private const string SKILL_EVT_UNARMORED_BASE = "CSF.SelfTest.ArmorEvt.UnarmoredBase";
        private const string SKILL_EVT_UNARMORED_SLOT = "CSF.SelfTest.ArmorEvt.UnarmoredSlot";
        private const string SKILL_EVT_ARMOR_BASE = "CSF.SelfTest.ArmorEvt.ArmorBase";
        private const string SKILL_EVT_ARMOR_SLOT = "CSF.SelfTest.ArmorEvt.ArmorSlot";
        private const string SKILL_EVT_ARMOR_MIT_BASE = "CSF.SelfTest.ArmorEvt.MitBase";
        private const string SKILL_EVT_ARMOR_MIT_TYPE = "CSF.SelfTest.ArmorEvt.MitType";
        private const string SKILL_EVT_MAT_HIT_ANY = "CSF.SelfTest.ArmorEvt.MatHitAny";
        private const string SKILL_EVT_MAT_HIT_SCOPED = "CSF.SelfTest.ArmorEvt.MatHitScoped";
        private const string SKILL_EVT_MAT_MIT_ANY = "CSF.SelfTest.ArmorEvt.MatMitAny";
        private const string SKILL_EVT_MAT_MIT_SCOPED = "CSF.SelfTest.ArmorEvt.MatMitScoped";
        private const string SKILL_EVT_RRI_TYPE = "CSF.SelfTest.ArmorEvt.RriType";
        private const string SKILL_EVT_SHIELD_TYPE = "CSF.SelfTest.ArmorEvt.ShieldType";

        private static readonly string[] ArmorEventProbeSkills = new[]
        {
            SKILL_EVT_UNARMORED_BASE, SKILL_EVT_UNARMORED_SLOT, SKILL_EVT_ARMOR_BASE, SKILL_EVT_ARMOR_SLOT,
            SKILL_EVT_ARMOR_MIT_BASE, SKILL_EVT_ARMOR_MIT_TYPE, SKILL_EVT_MAT_HIT_ANY, SKILL_EVT_MAT_HIT_SCOPED,
            SKILL_EVT_MAT_MIT_ANY, SKILL_EVT_MAT_MIT_SCOPED, SKILL_EVT_RRI_TYPE, SKILL_EVT_SHIELD_TYPE
        };

        /// <summary>
        /// 11AG.14: Verifies all 11 incoming armor, armor-type, armor-material, mitigation,
        /// shield, mixed-slot, zero-damage, and unarmored-slot hit events.
        /// </summary>
        private static void TestIncomingArmorAndUnarmoredHitEvents(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player != null)
            {
                DaggerfallUnityItem[] savedEquip = (DaggerfallUnityItem[])player.ItemEquipTable.EquipTable.Clone();
                sbyte[] savedAc = (sbyte[])player.ArmorValues.Clone();
                try
                {
                    RegisterArmorEventProbeSkills();
                    RunUnarmoredAndPlateHitChecks(player, issues);
                    RunRriShieldAndZeroMitigationChecks(player, issues);
                }
                finally
                {
                    Array.Copy(savedEquip, player.ItemEquipTable.EquipTable, savedEquip.Length);
                    Array.Copy(savedAc, player.ArmorValues, savedAc.Length);
                    CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                    for (int i = 0; i < ArmorEventProbeSkills.Length; i++)
                    {
                        SkillEventTriggerSystem.UnregisterAllTriggersForSkill(ArmorEventProbeSkills[i]);
                        CustomSkillRegistry.Unregister(ArmorEventProbeSkills[i]);
                    }
                }
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[11AG.14-Diag] Incoming armor/unarmored hit event failures: [{string.Join(", ", issues)}]");

            CustomSkillTestHarness.Assert(ok, "11AG.14: All 11 incoming armor/type/material/mitigation/shield and unarmored hit events pass", ref passed, ref total, failures);
        }

        private static void RegisterArmorEventProbeSkills()
        {
            for (int i = 0; i < ArmorEventProbeSkills.Length; i++)
                CustomSkillRegistry.Register(new CustomSkillDefinition { SkillId = ArmorEventProbeSkills[i], DisplayName = ArmorEventProbeSkills[i] });

            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_UNARMORED_BASE, EventTriggerKeys.ON_UNARMORED_HIT, flatAmount: 0, multiplier: 1.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_UNARMORED_SLOT, $"{EventTriggerKeys.ON_UNARMORED_HIT_SLOT}:Head", flatAmount: 0, multiplier: 1.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_ARMOR_BASE, EventTriggerKeys.ON_ARMOR_HIT, flatAmount: 0, multiplier: 1.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_ARMOR_SLOT, $"{EventTriggerKeys.ON_ARMOR_HIT_SLOT}:Chest", flatAmount: 0, multiplier: 1.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_ARMOR_MIT_BASE, EventTriggerKeys.ON_ARMOR_MITIGATED, flatAmount: 0, multiplier: 1.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_ARMOR_MIT_TYPE, $"{EventTriggerKeys.ON_ARMOR_MITIGATED_TYPE}:{CombatDomainKeys.ARMOR_VISUAL_PLATE}", flatAmount: 0, multiplier: 1.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_MAT_HIT_ANY, EventTriggerKeys.ON_ARMOR_MATERIAL_HIT, flatAmount: 1, multiplier: 0.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_MAT_HIT_SCOPED, $"{EventTriggerKeys.ON_ARMOR_MATERIAL_HIT}:{MAT_RRI_TEST_ID}", flatAmount: 2, multiplier: 0.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_MAT_MIT_ANY, EventTriggerKeys.ON_ARMOR_MATERIAL_MITIGATED, flatAmount: 0, multiplier: 1.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_MAT_MIT_SCOPED, $"{EventTriggerKeys.ON_ARMOR_MATERIAL_MITIGATED}:{MAT_RRI_TEST_ID}", flatAmount: 0, multiplier: 1.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_RRI_TYPE, $"{EventTriggerKeys.ON_ARMOR_HIT_TYPE}:{CombatDomainKeys.ARMOR_VISUAL_MAIL}", flatAmount: 3, multiplier: 0.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_SHIELD_TYPE, $"{EventTriggerKeys.ON_ARMOR_HIT_TYPE}:Shield", flatAmount: 4, multiplier: 0.0f);
        }

        private static void RunUnarmoredAndPlateHitChecks(PlayerEntity player, List<string> issues)
        {
            Array.Clear(player.ItemEquipTable.EquipTable, 0, player.ItemEquipTable.EquipTable.Length);

            // 0. Non-positive damage guard
            PlayerArmorHitEventEmitter.EmitPlayerStruckArmorEvents(player, null, null, (int)BodyParts.Head, finalDamageTaken: 0);
            if (GetRecordedSkillUses(SKILL_EVT_UNARMORED_BASE) != 0)
                issues.Add($"ZeroDamageFiredUnarmored({GetRecordedSkillUses(SKILL_EVT_UNARMORED_BASE)})");

            // 1. Unarmored Head hit -> OnUnarmoredHit + OnUnarmoredHitSlot:Head
            PlayerArmorHitEventEmitter.EmitPlayerStruckArmorEvents(player, null, null, (int)BodyParts.Head, finalDamageTaken: 10);
            if (GetRecordedSkillUses(SKILL_EVT_UNARMORED_BASE) != 10 || GetRecordedSkillUses(SKILL_EVT_UNARMORED_SLOT) != 10)
                issues.Add($"UnarmoredHeadMismatch(base={GetRecordedSkillUses(SKILL_EVT_UNARMORED_BASE)}/10, slot={GetRecordedSkillUses(SKILL_EVT_UNARMORED_SLOT)}/10)");
            if (GetRecordedSkillUses(SKILL_EVT_ARMOR_BASE) != 0 || GetRecordedSkillUses(SKILL_EVT_ARMOR_SLOT) != 0)
                issues.Add($"ArmorHitFiredOnUnarmoredHead(base={GetRecordedSkillUses(SKILL_EVT_ARMOR_BASE)}, slot={GetRecordedSkillUses(SKILL_EVT_ARMOR_SLOT)})");

            // 2. Custom-material Plate Cuirass on Chest -> base, slot, Plate type, scoped & unscoped material hit/mitigation
            DaggerfallUnityItem cuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(cuirass, MAT_RRI_TEST_ID);
            player.ItemEquipTable.EquipItem(cuirass, alwaysEquip: true);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            PlayerArmorHitEventEmitter.EmitPlayerStruckArmorEvents(player, null, null, (int)BodyParts.Chest, finalDamageTaken: 12);
            if (GetRecordedSkillUses(SKILL_EVT_ARMOR_BASE) != 12 || GetRecordedSkillUses(SKILL_EVT_ARMOR_SLOT) != 12)
                issues.Add($"ArmorHitChestMismatch(base={GetRecordedSkillUses(SKILL_EVT_ARMOR_BASE)}/12, slot={GetRecordedSkillUses(SKILL_EVT_ARMOR_SLOT)}/12)");
            if (GetRecordedSkillUses(SKILL_EVT_MAT_HIT_ANY) != 1 || GetRecordedSkillUses(SKILL_EVT_MAT_HIT_SCOPED) != 2)
                issues.Add($"ArmorMaterialHitMismatch(any={GetRecordedSkillUses(SKILL_EVT_MAT_HIT_ANY)}/1, scoped={GetRecordedSkillUses(SKILL_EVT_MAT_HIT_SCOPED)}/2)");
            if (GetRecordedSkillUses(SKILL_EVT_ARMOR_MIT_BASE) <= 0 || GetRecordedSkillUses(SKILL_EVT_ARMOR_MIT_TYPE) <= 0 ||
                GetRecordedSkillUses(SKILL_EVT_MAT_MIT_ANY) <= 0 || GetRecordedSkillUses(SKILL_EVT_MAT_MIT_SCOPED) <= 0)
            {
                issues.Add($"ArmorMitigationMissing(base={GetRecordedSkillUses(SKILL_EVT_ARMOR_MIT_BASE)}, plate={GetRecordedSkillUses(SKILL_EVT_ARMOR_MIT_TYPE)}, matAny={GetRecordedSkillUses(SKILL_EVT_MAT_MIT_ANY)}, matScoped={GetRecordedSkillUses(SKILL_EVT_MAT_MIT_SCOPED)})");
            }

            // 3. Mixed loadout: Chest armored, Head unarmored -> striking Head fires unarmored events
            PlayerArmorHitEventEmitter.EmitPlayerStruckArmorEvents(player, null, null, (int)BodyParts.Head, finalDamageTaken: 5);
            if (GetRecordedSkillUses(SKILL_EVT_UNARMORED_BASE) != 15 || GetRecordedSkillUses(SKILL_EVT_UNARMORED_SLOT) != 15)
                issues.Add($"MixedLoadoutUnarmoredHeadMismatch(base={GetRecordedSkillUses(SKILL_EVT_UNARMORED_BASE)}/15, slot={GetRecordedSkillUses(SKILL_EVT_UNARMORED_SLOT)}/15)");
        }

        private static void RunRriShieldAndZeroMitigationChecks(PlayerEntity player, List<string> issues)
        {
            // 4. R&R-Items Mail Hauberk on Chest + Tower Shield protecting LeftArm -> OnArmorHitType:Mail and OnArmorHitType:Shield
            Array.Clear(player.ItemEquipTable.EquipTable, 0, player.ItemEquipTable.EquipTable.Length);
            var rriHauberk = new SimulatedRriMailItem(515) { EquipSlot = EquipSlots.ChestArmor };
            DaggerfallUnityItem towerShield = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Tower_Shield, ArmorMaterialTypes.Iron);
            player.ItemEquipTable.EquipItem(rriHauberk, alwaysEquip: true);
            player.ItemEquipTable.EquipItem(towerShield, alwaysEquip: true);
            PlayerArmorHitEventEmitter.EmitPlayerStruckArmorEvents(player, null, null, (int)BodyParts.Chest, finalDamageTaken: 8);
            PlayerArmorHitEventEmitter.EmitPlayerStruckArmorEvents(player, null, null, (int)BodyParts.LeftArm, finalDamageTaken: 8);
            if (GetRecordedSkillUses(SKILL_EVT_RRI_TYPE) != 3 || GetRecordedSkillUses(SKILL_EVT_SHIELD_TYPE) != 4)
                issues.Add($"RriMailOrShieldTypeMismatch(mail={GetRecordedSkillUses(SKILL_EVT_RRI_TYPE)}/3, shield={GetRecordedSkillUses(SKILL_EVT_SHIELD_TYPE)}/4)");

            // 5. Zero-mitigation guard: 0 AC (ArmorValues = 100) + 0 DR -> OnArmorHit fires, OnArmorMitigated does not
            Array.Clear(player.ItemEquipTable.EquipTable, 0, player.ItemEquipTable.EquipTable.Length);
            DaggerfallUnityItem vanillaLeather = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Leather);
            player.ItemEquipTable.EquipItem(vanillaLeather, alwaysEquip: true);
            player.ArmorValues[(int)BodyParts.Chest] = 100;
            short mitBeforeZero = GetRecordedSkillUses(SKILL_EVT_ARMOR_MIT_BASE);
            short armorHitBeforeZero = GetRecordedSkillUses(SKILL_EVT_ARMOR_BASE);
            PlayerArmorHitEventEmitter.EmitPlayerStruckArmorEvents(player, null, null, (int)BodyParts.Chest, finalDamageTaken: 6);
            if (GetRecordedSkillUses(SKILL_EVT_ARMOR_BASE) != armorHitBeforeZero + 6 || GetRecordedSkillUses(SKILL_EVT_ARMOR_MIT_BASE) != mitBeforeZero)
                issues.Add($"ZeroMitigationGuardFailed(armorHit={GetRecordedSkillUses(SKILL_EVT_ARMOR_BASE)}/{armorHitBeforeZero + 6}, mit={GetRecordedSkillUses(SKILL_EVT_ARMOR_MIT_BASE)}/{mitBeforeZero})");
        }

        private static short GetRecordedSkillUses(string skillId)
        {
            return CustomSkillRegistry.ActiveStates.TryGetValue(skillId, out CustomSkillState state)
                ? state.Uses
                : (short)0;
        }


    }
}
