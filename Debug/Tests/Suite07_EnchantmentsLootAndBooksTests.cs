using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    internal static class Suite07_EnchantmentsLootAndBooksTests
    {
        private const string BOOK_TITLE_PRIMER = "SelfTest Primer";

        internal static SuiteOutcome Run()

        {
            int passed = 0, total = 0;
            var failures = new List<string>();
            CleanupAllSuite07Artifacts();

            try
            {
                CustomSkillFrameworkMod.LogTrace("Suite07: Starting Enchantments, Equip Sync, Loot & Skill Books exhaustive tests...");

                CustomSkillTestHarness.RunSection("Suite07.EnchantmentApiAndEquipSync", () =>
                {
                    try { RunEnchantmentApiAndEquipSyncTests(ref passed, ref total, failures); }
                    finally { CleanupAllSuite07Artifacts(); }
                }, ref total, failures);

                CustomSkillTestHarness.RunSection("Suite07.LootHookAndProbability", () =>
                {
                    try { RunLootHookAndProbabilityTests(ref passed, ref total, failures); }
                    finally { CleanupAllSuite07Artifacts(); }
                }, ref total, failures);

                CustomSkillTestHarness.RunSection("Suite07.SkillBookServiceAndReading", () =>
                {
                    try { RunSkillBookServiceAndReadingTests(ref passed, ref total, failures); }
                    finally { CleanupAllSuite07Artifacts(); }
                }, ref total, failures);

                CustomSkillFrameworkMod.LogTrace($"Suite07: Completed ({passed}/{total} passed).");
            }
            catch (Exception ex)
            {
                CustomSkillTestHarness.RecordException("Suite07", ex, ref total, failures);
            }
            finally
            {
                CleanupAllSuite07Artifacts();
            }

            return new SuiteOutcome
            {
                Name = "7. Enchantments, Equip Sync, Loot & Books",
                Passed = passed,
                Total = total,
                Failures = failures
            };
        }

        private static void CleanupAllSuite07Artifacts()
        {
            CustomSkillLootHook.ClearProcessedCache();
            CustomSkillTestHarness.CleanupTestArtifacts();
            while (DaggerfallUI.UIManager.TopWindow is DaggerfallMessageBox)
                DaggerfallUI.UIManager.PopWindow();
        }

        private static void RunEnchantmentApiAndEquipSyncTests(ref int passed, ref int total, List<string> failures)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            DaggerfallUnityItem prevRightRing = null;
            DaggerfallUnityItem prevLeftRing = null;
            DaggerfallUnityItem ringA = null;
            DaggerfallUnityItem itemMakerAmulet = null;

            try
            {
                CustomSkillRegistry.Register(new CustomSkillDefinition
                {
                    SkillId = CustomSkillTestHarness.TestSkillA,
                    DisplayName = "CSF SelfTest EnchantA",
                    StartingValueMisc = 20,
                    AllowLootEnchantments = true,
                    AllowSkillBook = true
                });
                CustomSkillRegistry.Register(new CustomSkillDefinition
                {
                    SkillId = CustomSkillTestHarness.TestSkillB,
                    DisplayName = "CSF SelfTest EnchantB",
                    StartingValueMisc = 30,
                    AllowLootEnchantments = false,
                    AllowSkillBook = false
                });

                ringA = ItemBuilder.CreateItem(ItemGroups.Jewellery, (int)Jewellery.Ring);

                // 1. Invalid EnchantItem & GetItemEnchantments payloads
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ENCHANT_ITEM, null, out bool nullEnchOk);
                CustomSkillTestHarness.Assert(!nullEnchOk, "EnchantItem(null) should return false", ref passed, ref total, failures);

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ENCHANT_ITEM, new Dictionary<string, object>
                {
                    { ModPayloadKeys.ITEM, ringA },
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                    { ModPayloadKeys.AMOUNT, 0 }
                }, out bool zeroAmtOk);
                CustomSkillTestHarness.Assert(!zeroAmtOk, "EnchantItem(Amount=0) should return false", ref passed, ref total, failures);

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ENCHANT_ITEM, new Dictionary<string, object>
                {
                    { ModPayloadKeys.ITEM, ringA },
                    { SkillDefinitionKeys.SKILL_ID, "CSF.SelfTest.UnregisteredEnchantSkill" },
                    { ModPayloadKeys.AMOUNT, 10 }
                }, out bool unregEnchOk);
                CustomSkillTestHarness.Assert(!unregEnchOk, "EnchantItem(unregistered SkillId) should return false", ref passed, ref total, failures);

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_ITEM_ENCHANTMENTS, "InvalidPayload", out List<Dictionary<string, object>> badQuery);
                CustomSkillTestHarness.Assert(badQuery == null, "GetItemEnchantments(invalid payload) should return null", ref passed, ref total, failures);

                // 2. Multi-skill enchantment on same item (+15 SkillA, -8 SkillB) & in-place update (+15 -> +25)
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ENCHANT_ITEM, new Dictionary<string, object>
                {
                    { ModPayloadKeys.ITEM, ringA },
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                    { ModPayloadKeys.AMOUNT, 15 }
                }, out bool enchA1);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ENCHANT_ITEM, new Dictionary<string, object>
                {
                    { ModPayloadKeys.ITEM, ringA },
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillB },
                    { ModPayloadKeys.AMOUNT, -8 }
                }, out bool enchB1);
                // Update SkillA in-place to +25
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ENCHANT_ITEM, new Dictionary<string, object>
                {
                    { ModPayloadKeys.ITEM, ringA },
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                    { ModPayloadKeys.AMOUNT, 25 }
                }, out bool enchA2);

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_ITEM_ENCHANTMENTS, ringA, out List<Dictionary<string, object>> enchList);
                bool foundUpdatedA = enchList != null && enchList.Exists(e =>
                    (string)e[SkillDefinitionKeys.SKILL_ID] == CustomSkillTestHarness.TestSkillA && Convert.ToInt32(e[ModPayloadKeys.AMOUNT]) == 25);
                bool foundDrainB = enchList != null && enchList.Exists(e =>
                    (string)e[SkillDefinitionKeys.SKILL_ID] == CustomSkillTestHarness.TestSkillB && Convert.ToInt32(e[ModPayloadKeys.AMOUNT]) == -8);

                CustomSkillTestHarness.Assert(enchA1 && enchB1 && enchA2 && ringA.IsEnchanted && enchList != null && enchList.Count == 2 && foundUpdatedA && foundDrainB,
                    "Multi-skill enchantment (+25 SkillA, -8 SkillB) and in-place update failed", ref passed, ref total, failures);

                // 3. ExportAll / ImportAll round-trip persistence
                List<ItemCustomSkillEnchantment> exported = CustomSkillEnchantmentRegistry.ExportAll();
                CustomSkillEnchantmentRegistry.ImportAll(null);
                CustomSkillTestHarness.Assert(!CustomSkillEnchantmentRegistry.HasCustomEnchantments(ringA),
                    "ImportAll(null) should clear item enchantments", ref passed, ref total, failures);
                CustomSkillEnchantmentRegistry.ImportAll(exported);
                CustomSkillTestHarness.Assert(CustomSkillEnchantmentRegistry.HasCustomEnchantments(ringA),
                    "ImportAll(exported) failed to restore item enchantments", ref passed, ref total, failures);

                // 4. Equip sync, broken item condition=0 removal, and ItemMaker customMagic ("CustomSkill:<SkillId>") sync
                if (player?.ItemEquipTable != null)
                {
                    prevRightRing = player.ItemEquipTable.GetItem(EquipSlots.Ring0);
                    prevLeftRing = player.ItemEquipTable.GetItem(EquipSlots.Ring1);

                    player.Items.AddItem(ringA);
                    player.ItemEquipTable.EquipItem(ringA, true, false);
                    CustomSkillEnchantmentRegistry.ForceSyncEquippedModifiers();

                    short liveAEquipped = CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA);
                    short liveBEquipped = CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillB);
                    CustomSkillTestHarness.Assert(liveAEquipped == 45 && liveBEquipped == 22,
                        $"Equipped multi-enchant ring expected SkillA=45 (20+25), SkillB=22 (30-8), got {liveAEquipped}/{liveBEquipped}",
                        ref passed, ref total, failures);

                    // Broken item (currentCondition = 0) must suspend its equipped modifier
                    int origCond = ringA.currentCondition;
                    ringA.currentCondition = 0;
                    CustomSkillEnchantmentRegistry.ForceSyncEquippedModifiers();
                    short liveABroken = CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA);
                    CustomSkillTestHarness.Assert(liveABroken == 20,
                        $"Broken enchanted item (condition=0) should suspend modifier (expected 20, got {liveABroken})",
                        ref passed, ref total, failures);
                    ringA.currentCondition = origCond;

                    // ItemMaker customMagic item ("CustomSkill:<SkillId>") adds +15
                    itemMakerAmulet = ItemBuilder.CreateItem(ItemGroups.Jewellery, (int)Jewellery.Amulet);
                    itemMakerAmulet.customMagic = new CustomEnchantment[]
                    {
                        new CustomEnchantment
                        {
                            EffectKey = "EnhancesSkill",
                            CustomParam = CustomSkillEnchantmentRegistry.CustomSkillTagPrefix + CustomSkillTestHarness.TestSkillA
                        }
                    };
                    player.Items.AddItem(itemMakerAmulet);
                    player.ItemEquipTable.EquipItem(itemMakerAmulet, true, false);
                    CustomSkillEnchantmentRegistry.ForceSyncEquippedModifiers();
                    short liveAStacked = CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA);
                    CustomSkillTestHarness.Assert(liveAStacked == 60,
                    $"Stacking sidecar (+25) + ItemMaker customMagic (+15) expected 60, got {liveAStacked}",
                    ref passed, ref total, failures);

                    // RemoveItemEnchantments on equipped ringA immediately drops its +25 buff while keeping amulet's +15
                    bool removedRingEnch = CustomSkillEnchantmentRegistry.RemoveItemEnchantments(ringA.UID);
                    short liveAfterRemove = CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA);
                    CustomSkillTestHarness.Assert(removedRingEnch && !CustomSkillEnchantmentRegistry.HasCustomEnchantments(ringA) && liveAfterRemove == 35,
                    $"RemoveItemEnchantments on equipped item expected live=35 (20+15), got {liveAfterRemove}",
                    ref passed, ref total, failures);
                }
            }

            finally
            {
                if (player?.ItemEquipTable != null)
                {
                    if (ringA != null)
                    {
                        if (player.ItemEquipTable.IsEquipped(ringA))
                            player.ItemEquipTable.UnequipItem(ringA);
                        if (player.Items.Contains(ringA))
                            player.Items.RemoveItem(ringA);
                    }
                    if (itemMakerAmulet != null)
                    {
                        if (player.ItemEquipTable.IsEquipped(itemMakerAmulet))
                            player.ItemEquipTable.UnequipItem(itemMakerAmulet);
                        if (player.Items.Contains(itemMakerAmulet))
                            player.Items.RemoveItem(itemMakerAmulet);
                    }
                    if (prevRightRing != null && !player.ItemEquipTable.IsEquipped(prevRightRing))
                        player.ItemEquipTable.EquipItem(prevRightRing, true, false);
                    if (prevLeftRing != null && !player.ItemEquipTable.IsEquipped(prevLeftRing))
                        player.ItemEquipTable.EquipItem(prevLeftRing, true, false);
                    CustomSkillEnchantmentRegistry.ForceSyncEquippedModifiers();
                }
                if (ringA != null && ringA.UID != 0)
                    CustomSkillEnchantmentRegistry.RemoveItemEnchantments(ringA.UID);
                CleanupAllSuite07Artifacts();
            }
        }
        private static void RunLootHookAndProbabilityTests(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillA,
                DisplayName = "CSF SelfTest LootEligible",
                AllowLootEnchantments = true
            });
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillB,
                DisplayName = "CSF SelfTest LootDisabled",
                AllowLootEnchantments = false,
                AllowSkillBook = false
            });
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestHiddenSkill,
                DisplayName = "CSF SelfTest HiddenLootBook",
                StartHidden = true,
                AllowLootEnchantments = true,
                AllowSkillBook = true,
                AllowLootWhileHidden = true,
                AllowBookWhileHidden = true
            });

            // 1. Pool filtering (AllowLootEnchantments=false excluded, AllowLoot/BookWhileHidden=true included) & probability math
            var lootEligible = CustomSkillLootHook.GetLootEligibleSkills();
            var bookEligible = CustomSkillBookService.GetBookEligibleSkills();
            CustomSkillTestHarness.Assert(!lootEligible.Exists(d => d.SkillId == CustomSkillTestHarness.TestSkillB) &&
                !bookEligible.Exists(d => d.SkillId == CustomSkillTestHarness.TestSkillB) &&
                lootEligible.Exists(d => d.SkillId == CustomSkillTestHarness.TestHiddenSkill) &&
                bookEligible.Exists(d => d.SkillId == CustomSkillTestHarness.TestHiddenSkill),
                "Loot/Book pool filtering for disabled vs AllowWhileHidden skills failed", ref passed, ref total, failures);

            float pZero = CustomSkillLootHook.ComputeVanillaParityConversionProbability(0);
            float pOne = CustomSkillLootHook.ComputeVanillaParityConversionProbability(1);
            CustomSkillTestHarness.Assert(pZero == 0f && pOne > 0f && pOne < 1f,
            $"ComputeVanillaParityConversionProbability bounds failed (p0={pZero}, p1={pOne})", ref passed, ref total, failures);
            // 2. CreateCustomSkillMagicItem: explicit SkillId (even if AllowLootEnchantments=false), invalid SkillId, and random eligible
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.CREATE_CUSTOM_SKILL_MAGIC_ITEM, new Dictionary<string, object>
{
{ SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillB },
{ ModPayloadKeys.AMOUNT, 18 }
}, out DaggerfallUnityItem explicitItem);
            bool explicitValid = explicitItem != null &&
            CustomSkillEnchantmentRegistry.GetEnchantmentsForItem(explicitItem)
            .Exists(e => e.SkillId == CustomSkillTestHarness.TestSkillB && e.FortifyAmount == 18);
            CustomSkillTestHarness.Assert(explicitValid,
            "CreateCustomSkillMagicItem with explicit SkillId and Amount=18 failed", ref passed, ref total, failures);
            if (explicitItem != null)
                CustomSkillEnchantmentRegistry.RemoveItemEnchantments(explicitItem.UID);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.CREATE_CUSTOM_SKILL_MAGIC_ITEM, CustomSkillTestHarness.TestSkillA, out DaggerfallUnityItem stringSkillItem);
            bool stringSkillValid = stringSkillItem != null &&
                CustomSkillEnchantmentRegistry.GetEnchantmentsForItem(stringSkillItem)
                .Exists(e => e.SkillId == CustomSkillTestHarness.TestSkillA && e.FortifyAmount == CustomSkillLootHook.DefaultLootFortifyAmount);
            if (stringSkillItem != null)
                CustomSkillEnchantmentRegistry.RemoveItemEnchantments(stringSkillItem.UID);

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.CREATE_CUSTOM_SKILL_MAGIC_ITEM, null, out DaggerfallUnityItem randomLootItem);
            bool randomLootValid = randomLootItem != null && CustomSkillEnchantmentRegistry.HasCustomEnchantments(randomLootItem);
            if (randomLootItem != null)
                CustomSkillEnchantmentRegistry.RemoveItemEnchantments(randomLootItem.UID);

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.CREATE_CUSTOM_SKILL_MAGIC_ITEM, "CSF.SelfTest.DoesNotExist", out DaggerfallUnityItem badLootItem);
            CustomSkillTestHarness.Assert(stringSkillValid && randomLootValid && badLootItem == null,
            $"CreateCustomSkillMagicItem string/null/unknown overloads failed (str={stringSkillValid}, rnd={randomLootValid}, badNull={badLootItem == null})", ref passed, ref total, failures);
            // 3. RollCustomSkillLoot: ConversionChance=0.0f, protection of non-magic items, artifacts, already-custom-enchanted items, and UID deduplication
            var collection = new ItemCollection();
            DaggerfallUnityItem plainIronSword = ItemBuilder.CreateItem(ItemGroups.Weapons, (int)Weapons.Longsword);
            DaggerfallUnityItem artifactItem = new DaggerfallUnityItem(ItemGroups.Artifacts, (int)ArtifactsSubTypes.Ebony_Mail);
            DaggerfallUnityItem regMagic1 = ItemBuilder.CreateRandomMagicItem(1, Genders.Male, Races.Breton);
            DaggerfallUnityItem regMagic2 = ItemBuilder.CreateRandomMagicItem(1, Genders.Male, Races.Breton);
            // Pre-enchant regMagic2 so RollCustomSkillLoot must NOT overwrite it
            CustomSkillEnchantmentRegistry.EnchantItem(regMagic2, CustomSkillTestHarness.TestSkillB, 10);
            collection.AddItem(plainIronSword);
            collection.AddItem(artifactItem);
            collection.AddItem(regMagic1);
            collection.AddItem(regMagic2);

            CustomSkillLootHook.ClearProcessedCache();
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ROLL_CUSTOM_SKILL_LOOT, new Dictionary<string, object>
            {
                { ModPayloadKeys.ITEMS, collection },
                { ModPayloadKeys.CONVERSION_CHANCE, 0.0f }
            }, out int convertedZeroChance);

            CustomSkillLootHook.ClearProcessedCache();
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ROLL_CUSTOM_SKILL_LOOT, new Dictionary<string, object>
            {
                { ModPayloadKeys.ITEMS, collection },
                { ModPayloadKeys.CONVERSION_CHANCE, 1.0f }
            }, out int convertedFirstPass);

            // Second pass on same collection must convert 0 due to processedItemUids deduplication
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ROLL_CUSTOM_SKILL_LOOT, collection, out int convertedSecondPass);
            CustomSkillTestHarness.Assert(convertedZeroChance == 0 &&
            convertedFirstPass == 1 &&
            convertedSecondPass == 0 &&
            !CustomSkillEnchantmentRegistry.HasCustomEnchantments(plainIronSword) &&
            !CustomSkillEnchantmentRegistry.HasCustomEnchantments(artifactItem) &&
            CustomSkillEnchantmentRegistry.HasCustomEnchantments(regMagic1) &&
            CustomSkillEnchantmentRegistry.GetEnchantmentsForItem(regMagic2)[0].SkillId == CustomSkillTestHarness.TestSkillB,
            $"RollCustomSkillLoot filtering/dedup failed (zero={convertedZeroChance}, pass1={convertedFirstPass}, pass2={convertedSecondPass})",
            ref passed, ref total, failures);
            if (regMagic1 != null) CustomSkillEnchantmentRegistry.RemoveItemEnchantments(regMagic1.UID);
            if (regMagic2 != null) CustomSkillEnchantmentRegistry.RemoveItemEnchantments(regMagic2.UID);
            CleanupAllSuite07Artifacts();
        }
        private static void RunSkillBookServiceAndReadingTests(ref int passed, ref int total, List<string> failures)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            uint origTime = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
            int origFatigue = player != null ? player.CurrentFatigue : 0;
            int origMagicka = player != null ? player.CurrentMagicka : 0;
            try
            {
                // 1. RegisterSkillBook validation & custom vs default titles
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL_BOOK, null, out bool nullSbOk);
                CustomSkillTestHarness.Assert(!nullSbOk, "RegisterSkillBook(null) should return false", ref passed, ref total, failures);
                CustomSkillRegistry.Register(new CustomSkillDefinition
                {
                    SkillId = CustomSkillTestHarness.TestSkillA,
                    DisplayName = "CSF SelfTest BookSkill",
                    StartingValueMisc = 15,
                    IsMagicSkill = true,
                    AllowSkillBook = false
                });
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL_BOOK, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                    { SkillDefinitionKeys.ALLOW_SKILL_BOOK, "true" },
                    { SkillDefinitionKeys.ALLOW_BOOK_WHILE_HIDDEN, "false" },
                    { SkillDefinitionKeys.BASIC_BOOK_TITLE, BOOK_TITLE_PRIMER },
                    { SkillDefinitionKeys.ADVANCED_BOOK_TITLE, "SelfTest Treatise" }
                }, out bool sbRegOk);
                CustomSkillDefinition defA = CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillA];
                string basicTitle = CustomSkillBookService.GetBookTitle(defA, isAdvanced: false);
                string advTitle = CustomSkillBookService.GetBookTitle(defA, isAdvanced: true);
                CustomSkillTestHarness.Assert(sbRegOk &&
                    defA.AllowSkillBook &&
                    !defA.AllowBookWhileHidden &&
                    basicTitle == BOOK_TITLE_PRIMER &&
                    advTitle == "SelfTest Treatise",
                    $"RegisterSkillBook / GetBookTitle failed (basic='{basicTitle}', adv='{advTitle}')",
                    ref passed, ref total, failures);
                // 2. GetSkillCapForTier across all 4 tiers & deterministic hash lookup
                bool tierCapsOk =
                CustomSkillBookService.GetSkillCapForTier(CustomSkillTier.Primary) == 70 &&
                CustomSkillBookService.GetSkillCapForTier(CustomSkillTier.Major) == 60 &&
                CustomSkillBookService.GetSkillCapForTier(CustomSkillTier.Minor) == 50 &&
                CustomSkillBookService.GetSkillCapForTier(CustomSkillTier.Miscellaneous) == 40;
                CustomSkillTestHarness.Assert(tierCapsOk, "GetSkillCapForTier tier caps mismatch", ref passed, ref total, failures);
                int hashA = CustomSkillBookService.ComputeDeterministicSkillHash(CustomSkillTestHarness.TestSkillA);
                int hashCaseInsensitive = CustomSkillBookService.ComputeDeterministicSkillHash("  " + CustomSkillTestHarness.TestSkillA.ToUpperInvariant() + "  ");
                CustomSkillTestHarness.Assert(hashA != 0 && hashA == hashCaseInsensitive,
                "ComputeDeterministicSkillHash should be non-zero and case/whitespace-insensitive", ref passed, ref total, failures);
                // 3. CreateCustomSkillBook ModMessage (respects whether Skill Books mod is active in load order)
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.CREATE_CUSTOM_SKILL_BOOK, new Dictionary<string, object>
{
{ SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
{ ModPayloadKeys.IS_ADVANCED, false }
}, out DaggerfallUnityItem createdBook);
                if (CustomSkillBookService.IsSkillBooksActive)
                {
                    CustomSkillTestHarness.Assert(createdBook is CustomBasicSkillBook && createdBook.shortName == BOOK_TITLE_PRIMER,
                    "CreateCustomSkillBook should return CustomBasicSkillBook when Skill Books mod is active",
                    ref passed, ref total, failures);
                }
                else
                {
                    CustomSkillTestHarness.Assert(createdBook == null,
                    "CreateCustomSkillBook should safely return null when Skill Books mod is inactive",
                    ref passed, ref total, failures);
                }
                // 4. ReadCustomSkillBook state transitions (too advanced -> eligible -> too skilled -> magic book shatter on condition=0)
                if (player != null)
                {
                    var advBook = new CustomAdvancedSkillBook();
                    advBook.BindToSkill(CustomSkillTestHarness.TestSkillA);
                    advBook.currentCondition = 2;
                    CustomSkillDefinition resolved = CustomSkillBookService.ResolveSkillFromBook(advBook);
                    CustomSkillTestHarness.Assert(resolved != null && resolved.SkillId == CustomSkillTestHarness.TestSkillA,
                    "ResolveSkillFromBook failed to resolve bound skill", ref passed, ref total, failures);
                    // 4a. Too advanced: Advanced book requires liveSkill >= 40; at 15 it must reject without advancing time or condition
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 15;
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
                    uint tBeforeTooAdv = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
                    CustomSkillBookService.ReadCustomSkillBook(advBook, defA);
                    uint tAfterTooAdv = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
                    CustomSkillTestHarness.Assert(advBook.currentCondition == 2 && tAfterTooAdv == tBeforeTooAdv &&
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 0,
                    "Reading Advanced book below minReq (15 < 40) must reject without time/condition loss",
                    ref passed, ref total, failures);
                    // 4b. Eligible study: Misc cap (40) + Advanced (+20) = 60 max; at 45 it advances 1 hour, drains magic skill magicka, tallies uses, and wears condition
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 45;
                    player.CurrentMagicka = player.MaxMagicka;
                    uint tBeforeStudy = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
                    CustomSkillBookService.ReadCustomSkillBook(advBook, defA);
                    uint tAfterStudy = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
                    short usesAfterStudy = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
                    CustomSkillTestHarness.Assert(advBook.currentCondition == 1 && (tAfterStudy - tBeforeStudy) == 60 && usesAfterStudy > 0,
                    $"Eligible Advanced book study failed (cond={advBook.currentCondition}, mins={tAfterStudy - tBeforeStudy}, uses={usesAfterStudy})",
                    ref passed, ref total, failures);
                    // 4c. Too skilled (70 > 60) + final condition wear (1 -> 0): advances 1 hour, awards 0 extra uses, and shatters book
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 70;
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
                    CustomSkillBookService.ReadCustomSkillBook(advBook, defA);
                    CustomSkillTestHarness.Assert(advBook.currentCondition == 0 &&
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 0,
                    "Too-skilled reading on final condition should wear book to 0 without awarding uses",
                    ref passed, ref total, failures);

                    // 4d. Basic book works from low skill (15 <= Misc cap 40) and rejects above Misc cap (41 > 40)
                    var basicBookObj = new CustomBasicSkillBook();
                    basicBookObj.BindToSkill(CustomSkillTestHarness.TestSkillA);
                    basicBookObj.currentCondition = 2;
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 15;
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
                    CustomSkillBookService.ReadCustomSkillBook(basicBookObj, defA);
                    short basicStudyUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;

                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 41;
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
                    CustomSkillBookService.ReadCustomSkillBook(basicBookObj, defA);
                    CustomSkillTestHarness.Assert(basicStudyUses > 0 && basicBookObj.currentCondition == 0 &&
                        CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 0,
                        $"CustomBasicSkillBook study/cap mismatch (studyUses={basicStudyUses}, cond={basicBookObj.currentCondition})",
                        ref passed, ref total, failures);
                }
            }
            finally
            {
                DaggerfallUnity.Instance.WorldTime.Now.FromClassicDaggerfallTime(origTime);
                if (player != null)
                {
                    player.CurrentFatigue = origFatigue;
                    player.CurrentMagicka = origMagicka;
                }
                CleanupAllSuite07Artifacts();
            }
        }
    }
}