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
    /// Regression tests for <c>RoleplayRealism-Items</c> (<c>513..526</c>) and
    /// <c>Roleplay and Realism Items Armor Adds</c> (<c>7580..7581</c>) compatibility (<c>Section 11AG</c>),
    /// covering the single-source-of-truth template lookup table, raw
    /// <see cref="DaggerfallUnityItem.nativeMaterialValue"/> lookup, proportional Mail (<c>0.85x</c>)
    /// and Brigandine (<c>0.70x</c>) AC scaling, canonical naming without <c>CurrentVariant</c>
    /// prefix duplication, enchantment multipliers, and loot deduplication.
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | Test ID | Scenario / Input                              | Expected Behavior                             |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 11AG.1  | RriTemplateTable completeness & raw lookup   | All 16 IDs (513..526, 7580..7581) classify &  |
    /// |         | on Mail (-0x0100) & Brigandine (-0x0200) items| resolve custom material despite getter        |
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
    /// | 11AG.12 | Split TargetWeaponTags / TargetArmorTags &    | Scoped ":Vanilla" / ":RRI" tokens isolate     |
    /// |         | inline VisualArmorTypes scope qualifiers      | sub-variants cleanly across vanilla & RRI     |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 11AG.13 | Two-tone LeatherTintColor & MetalTintColor    | Dyes leather/fur & metal studs independently  |
    /// |         | dyeing across vanilla & RRI textures          | while isolating calf/boot skin regions        |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 11AG.14 | Roleplay and Realism Items Armor Adds         | 7580 Coif & 7581 Mitts resolve -256 raw IDs,  |
    /// |         | (7580 Coif & 7581 Mitts) Mail compat          | 0.85x Mail AC, canonical names & archive cache|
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
                TestRriArmorAddsCoifAndMittsCompat(ref passed, ref total, failures);
            }
            finally

            {
                Suite11_MaterialCatalog.UnregisterRriCompatMaterials();
            }
        }
        /// <summary>11AG.1: Verifies RriTemplateTable completeness (513..526 &amp; 7580..7581) and raw nativeMaterialValue resolution.</summary>
        private static void TestTemplateTableAndRawMaterialLookup(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            if (CustomMaterialRriClassifier.RriTemplateTable.Count != 16)
                issues.Add($"TableCount={CustomMaterialRriClassifier.RriTemplateTable.Count} (expected 16)");

            for (int id = 513; id <= 526; id++)
            {
                if (!CustomMaterialRriClassifier.RriTemplateTable.TryGetValue(id, out RriTemplateSpec spec) || string.IsNullOrEmpty(spec.CanonicalName))
                    issues.Add($"MissingOrInvalidSpec(id={id})");
            }
            if (!CustomMaterialRriClassifier.RriTemplateTable.TryGetValue(ModCompatKeys.RRI_TEMPLATE_COIF, out RriTemplateSpec coifSpec) || string.IsNullOrEmpty(coifSpec.CanonicalName))
                issues.Add($"MissingOrInvalidSpec(id={ModCompatKeys.RRI_TEMPLATE_COIF})");
            if (!CustomMaterialRriClassifier.RriTemplateTable.TryGetValue(ModCompatKeys.RRI_TEMPLATE_MITTS, out RriTemplateSpec mittsSpec) || string.IsNullOrEmpty(mittsSpec.CanonicalName))
                issues.Add($"MissingOrInvalidSpec(id={ModCompatKeys.RRI_TEMPLATE_MITTS})");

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
            int expectedPlayerMailDelta = PcaoCompatBridge.IsArmorHitFormulaActive ? 0 : 85;
            int expectedPlayerBrigDelta = PcaoCompatBridge.IsArmorHitFormulaActive ? 0 : 70;
            if (chestDelta != expectedPlayerMailDelta)
                issues.Add($"PlayerMailChestDelta={chestDelta} (expected {expectedPlayerMailDelta})");
            if (legsDelta != expectedPlayerBrigDelta)
                issues.Add($"PlayerBrigLegsDelta={legsDelta} (expected {expectedPlayerBrigDelta})");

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
                int expectedSlotDelta = PcaoCompatBridge.IsArmorHitFormulaActive ? 0 : (expectedScaledAr * 5);
                int actualAcDelta = baselineAc[slotIdx] - dummyPlayer.ArmorValues[slotIdx];
                if (actualAcDelta != expectedSlotDelta)
                    issues.Add($"SlotAcDeltaMismatch(id={templateId}, slot={spec.EquipSlot}, delta={actualAcDelta}, expected={expectedSlotDelta})");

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
                    applyFpsMethod.Invoke(null, new object[] { fpsWeapon, axeForFps, tintMat });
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

            int expectedFullSetDelta = PcaoCompatBridge.IsArmorHitFormulaActive ? 0 : 70;
            for (int tplId = 520; tplId <= 526; tplId++)
            {
                RriTemplateSpec spec = CustomMaterialRriClassifier.RriTemplateTable[tplId];
                int slotIdx = (int)MapEquipSlotToBodyPart(spec.EquipSlot);
                int acDelta = baselineAc[slotIdx] - dummyPlayer.ArmorValues[slotIdx];
                if (acDelta != expectedFullSetDelta)
                    issues.Add($"FullSetSlotAcDelta(id={tplId}, slot={spec.EquipSlot}, delta={acDelta}, expected={expectedFullSetDelta})");
            }
        }

        /// <summary>
        /// 11AG.14: Verifies <c>Roleplay and Realism Items Armor Adds</c> (<c>7580</c> Coif &amp; <c>7581</c> Mitts)
        /// classification, <c>-256</c> <see cref="DaggerfallUnityItem.NativeMaterialValue"/> bypass, canonical naming
        /// without <c>"Mail "</c> prefix compounding, <c>0.85x</c> Mail AC scaling on <c>Head</c> &amp; <c>Gloves</c>,
        /// tag keyword matching, and live asset/archive seeding when the addon is enabled.
        /// </summary>
        private static void TestRriArmorAddsCoifAndMittsCompat(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            var coif = new SimulatedRriAddonMailItem(ModCompatKeys.RRI_TEMPLATE_COIF, EquipSlots.Head) { shortName = ModCompatKeys.RRI_NAME_COIF };
            var mitts = new SimulatedRriAddonMailItem(ModCompatKeys.RRI_TEMPLATE_MITTS, EquipSlots.Gloves) { shortName = ModCompatKeys.RRI_NAME_MITTS };

            if (!CustomMaterialRriClassifier.TryGetRriTemplate(coif, out RriTemplateSpec coifSpec) || coifSpec.ArmorTier != RriArmorTier.Mail)
                issues.Add("Coif7580NotClassifiedAsMail");
            if (!CustomMaterialRriClassifier.TryGetRriTemplate(mitts, out RriTemplateSpec mittsSpec) || mittsSpec.ArmorTier != RriArmorTier.Mail)
                issues.Add("Mitts7581NotClassifiedAsMail");

            if (!CustomMaterialLootHook.ItemMatchesTargetTags(coif, new List<string> { "Coif" }))
                issues.Add("TagMatchFailed('Coif' on 7580)");
            if (!CustomMaterialLootHook.ItemMatchesTargetTags(mitts, new List<string> { "Mitts" }))
                issues.Add("TagMatchFailed('Mitts' on 7581)");

            CustomMaterialRegistry.ApplyMaterial(coif, MAT_RRI_TEST_ID);
            CustomMaterialRegistry.ApplyMaterial(coif, MAT_RRI_TEST_ID);
            CustomMaterialRegistry.ApplyMaterial(mitts, MAT_RRI_TEST_ID);
            CustomMaterialRegistry.ApplyMaterial(mitts, MAT_RRI_TEST_ID);

            if (CustomMaterialRegistry.GetMaterialForItem(coif)?.MaterialId != MAT_RRI_TEST_ID)
                issues.Add($"CoifRawMaterialLookupFailed(raw={coif.nativeMaterialValue}, getter={coif.NativeMaterialValue})");
            if (CustomMaterialRegistry.GetMaterialForItem(mitts)?.MaterialId != MAT_RRI_TEST_ID)
                issues.Add($"MittsRawMaterialLookupFailed(raw={mitts.nativeMaterialValue}, getter={mitts.NativeMaterialValue})");

            if (coif.shortName != "Coif")
                issues.Add($"CoifShortName='{coif.shortName}' (expected 'Coif')");
            if (mitts.shortName != "Mitts")
                issues.Add($"MittsShortName='{mitts.shortName}' (expected 'Mitts')");

            int scaledCoifAr = CustomMaterialRriArmorScaler.ResolveScaledArmorRating(coif, 20);
            int scaledMittsAr = CustomMaterialRriArmorScaler.ResolveScaledArmorRating(mitts, 20);
            if (scaledCoifAr != 17 || scaledMittsAr != 17)
                issues.Add($"MailScaledArMismatch(coif={scaledCoifAr}/17, mitts={scaledMittsAr}/17)");

            var dummyPlayer = new PlayerEntity(null);
            sbyte baseHeadAc = dummyPlayer.ArmorValues[(int)BodyParts.Head];
            sbyte baseHandsAc = dummyPlayer.ArmorValues[(int)BodyParts.Hands];
            dummyPlayer.ItemEquipTable.EquipItem(coif, alwaysEquip: true);
            dummyPlayer.ItemEquipTable.EquipItem(mitts, alwaysEquip: true);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: dummyPlayer);

            int expectedAddonDelta = PcaoCompatBridge.IsArmorHitFormulaActive ? 0 : 85;
            int headDelta = baseHeadAc - dummyPlayer.ArmorValues[(int)BodyParts.Head];
            int handsDelta = baseHandsAc - dummyPlayer.ArmorValues[(int)BodyParts.Hands];
            if (headDelta != expectedAddonDelta)
                issues.Add($"PlayerCoifHeadDelta={headDelta}/{expectedAddonDelta}");
            if (handsDelta != expectedAddonDelta)
                issues.Add($"PlayerMittsHandsDelta={handsDelta}/{expectedAddonDelta}");

            if (CustomMaterialRriClassifier.IsRoleplayRealismItemsAddonActive() && DaggerfallUnity.Instance?.ItemHelper != null)
            {
                DaggerfallUnityItem liveCoif = null;
                ModManager.Instance.SendModMessage(
                    CustomSkillFrameworkMod.ModTitle,
                    ModMessageNames.CREATE_CUSTOM_MATERIAL_ITEM,
                    new Dictionary<string, object>
                    {
                        { ModPayloadKeys.ITEM_GROUP, ItemGroups.Armor },
                        { ModPayloadKeys.TEMPLATE_INDEX, ModCompatKeys.RRI_TEMPLATE_COIF },
                        { ModPayloadKeys.MATERIAL_ID, MAT_RRI_TEST_ID }
                    },
                    (_, data) => { liveCoif = data as DaggerfallUnityItem; });

                if (liveCoif == null || liveCoif.shortName != "Coif")
                    issues.Add($"LiveCreateCoifFailed(item={liveCoif?.shortName ?? "null"})");
                else
                {
                    try
                    {
                        ImageData img = DaggerfallUnity.Instance.ItemHelper.GetItemImage(liveCoif, true, true);
                        if (img.texture == null)
                            issues.Add("LiveCoifGetItemImageNullTexture");
                    }
                    finally
                    {
                        CustomMaterialItemTintHelper.EvictItemFromItemHelperCacheForTest(liveCoif);
                    }
                }
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[11AG.14-Diag] R&R Armor Adds (Coif 7580 / Mitts 7581) failures: [{string.Join(", ", issues)}]");

            CustomSkillTestHarness.Assert(ok, "11AG.14: Roleplay and Realism Items Armor Adds (7580 Coif & 7581 Mitts) raw material lookup, 0.85x Mail AC scaling, canonical naming & texture seeding pass", ref passed, ref total, failures);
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
        /// Simulates <c>RRIArmor0</c> (<c>7580</c> Coif) and <c>RRIArmor1</c> (<c>7581</c> Mitts) from
        /// <c>Roleplay and Realism Items Armor Adds</c>, including their <c>-256</c> <c>NativeMaterialValue</c>
        /// getter offset and <c>"Mail "</c> <c>CurrentVariant</c> prefix behavior.
        /// </summary>
        private sealed class SimulatedRriAddonMailItem : DaggerfallUnityItem
        {
            private readonly EquipSlots slot;
            public SimulatedRriAddonMailItem(int templateIndex, EquipSlots equipSlot) : base(ItemGroups.Armor, templateIndex)
            {
                slot = equipSlot;
            }
            public override int CurrentVariant
            {
                set
                {
                    base.CurrentVariant = value;
                    if (nativeMaterialValue >= 512)
                        shortName = ModCompatKeys.RRI_PREFIX_MAIL + shortName;
                }
            }
            public override int InventoryTextureArchive => TemplateIndex;
            public override int InventoryTextureRecord => nativeMaterialValue >= 512 ? 0 : 8;
            public override int NativeMaterialValue => nativeMaterialValue < 512 ? nativeMaterialValue : nativeMaterialValue - 256;
            public override EquipSlots GetEquipSlot() => slot;
            public override int GetMaterialArmorValue() => 0;
            public override int GetEnchantmentPower() => Mathf.Max(0, enchantmentPoints + Mathf.FloorToInt(enchantmentPoints * FormulaHelper.GetArmorEnchantmentMultiplier((ArmorMaterialTypes)nativeMaterialValue)));
        }
    }
}
