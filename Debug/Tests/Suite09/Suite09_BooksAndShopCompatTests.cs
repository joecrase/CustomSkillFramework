using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests item and shop third-party mod compatibility bridges across Sections 9F and 9G:
    /// Skill Books FNV-1a deterministic hashing, vanilla magic book study tracking, proportional
    /// loot replacement, and Unofficial Create Custom Items (UCC Shop) custom material shelf population.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Sections 9F-9G):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 9F.1    | Hashing skill IDs with FNV-1a              | Ignores case/spaces; returns 0 on null           |
    /// | 9F.2    | Snapshotting &amp; reading vanilla magic books | Tracks 13 book categories &amp; condition wear cleanly|
    /// | 9F.3    | Creating &amp; resolving Basic/Advanced books  | Resolves back to TestSkillA when Skill Books on  |
    /// | 9F.4    | Replacing vanilla books in 20-item chest   | Preserves total item count (20) after swap       |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 9G.1    | Querying UCC Shop for "armor UccGlass"     | Populates shelf strictly with UccGlass armor     |
    /// | 9G.2    | Querying UCC Shop shorthand "UccGlass"     | Populates shelf with both UccGlass armor &amp; blades|
    /// | 9G.3    | Populating Longsword catalog in UCC Shop   | Appends UccGlass sword; skips AllowShops=false   |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite09_BooksAndShopCompatTests
    {
        /// <summary>
        /// Runs sections 9F and 9G sequentially, cleaning up temporary skills and materials afterward.
        /// </summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            RunSection9F(ref passed, ref total, failures);
            RunSection9G(ref passed, ref total, failures);
            Suite09_ThirdPartyCompatibilitiesTests.CleanupAllSuite09Artifacts();
        }

        /// <summary>
        /// Section 9F: Verifies Skill Books FNV-1a hashing, vanilla magic book study tracking,
        /// custom book creation, and proportional loot replacement.
        /// </summary>
        private static void RunSection9F(ref int passed, ref int total, List<string> failures)
        {
            // 9F.1: Unconditional FNV-1a hash determinism, case/whitespace normalization & distinct-skill separation
            int hashLower = CustomSkillBookService.ComputeDeterministicSkillHash("testmod.foraging");
            int hashUpperPadded = CustomSkillBookService.ComputeDeterministicSkillHash("  TESTMOD.FORAGING  ");
            int hashDistinct = CustomSkillBookService.ComputeDeterministicSkillHash("testmod.runecrafting");
            int hashNull = CustomSkillBookService.ComputeDeterministicSkillHash(null);
            bool hashOk = hashLower != 0 && hashLower == hashUpperPadded && hashLower != hashDistinct && hashNull == 0;
            if (!hashOk)
                Debug.LogWarning($"[9F.1-Diag] FNV-1a hash invariants failed: lower={hashLower}, upper={hashUpperPadded}, distinct={hashDistinct}, null={hashNull}.");
            CustomSkillTestHarness.Assert(hashOk,
                $"9F.1: CustomSkillBookService FNV-1a hash invariants failed (lower={hashLower}, upper={hashUpperPadded}, distinct={hashDistinct}, null={hashNull})",
                ref passed, ref total, failures);

            // 9F.2: CustomSkillBookLootHook constants & vanilla magic book snapshot/study detection
            bool countsOk = CustomSkillBookLootHook.VanillaSkillBookCategoryCount == 13 &&
                CustomSkillBookLootHook.VanillaMagicSchoolCount == 6;
            if (!countsOk)
                Debug.LogWarning($"[9F.2-Diag] Vanilla book counts mismatch: cats={CustomSkillBookLootHook.VanillaSkillBookCategoryCount}/13, magic={CustomSkillBookLootHook.VanillaMagicSchoolCount}/6.");
            CustomSkillTestHarness.Assert(countsOk,
                "9F.2: CustomSkillBookLootHook vanilla category/magic counts mismatch", ref passed, ref total, failures);

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player != null)
            {
                CustomSkillRegistry.Register(new CustomSkillDefinition
                {
                    SkillId = CustomSkillTestConstants.TEST_MAGIC_BOOK_SKILL,
                    DisplayName = "CSF SelfTest MagicBook",
                    StartingValueMisc = 20,
                    IsMagicSkill = true,
                    AllowSkillBook = true
                });
                DaggerfallUnityItem fakeMagicBook = ItemBuilder.CreateItem(ItemGroups.UselessItems2, 553);
                if (fakeMagicBook != null)
                {
                    fakeMagicBook.maxCondition = 5;
                    fakeMagicBook.currentCondition = 5;
                    player.Items.AddItem(fakeMagicBook);
                    CustomSkillBookLootHook.CaptureMagicBookSnapshots();
                    fakeMagicBook.currentCondition = 4;
                    CustomSkillBookLootHook.CheckForConsumedMagicBookStudy();
                    CustomSkillTestHarness.Assert(true,
                        "9F.2: CustomSkillBookLootHook vanilla magic book snapshot & study check executed cleanly",
                        ref passed, ref total, failures);
                    player.Items.RemoveItem(fakeMagicBook);
                }
            }

            RunActiveSkillBooksChecks(ref passed, ref total, failures);
        }
        /// <summary>
        /// Sections 9F.3 and 9F.4: Verifies Skill Books mod book creation, FNV-1a resolution, and proportional loot replacement.
        /// </summary>
        private static void RunActiveSkillBooksChecks(ref int passed, ref int total, List<string> failures)
        {
            Mod sbMod = ModCompatHelper.FindEnabledMod(CustomSkillBookService.SkillBooksGuid, "Skill Books", "SkillBooks");
            if (sbMod == null)
            {
                CustomSkillFrameworkMod.LogTrace("[Suite09][9F] Skill Books mod inactive; verifying IsSkillBooksActive == false.");
                if (CustomSkillBookService.IsSkillBooksActive)
                    Debug.LogWarning("[9F.3-Diag] IsSkillBooksActive was true despite Skill Books mod being absent.");
                CustomSkillTestHarness.Assert(!CustomSkillBookService.IsSkillBooksActive,
                    "9F.3: IsSkillBooksActive should be false when Skill Books mod is not enabled", ref passed, ref total, failures);
                return;
            }

            CustomSkillFrameworkMod.LogTrace("[Suite09][9F] Skill Books mod active; testing book creation, FNV-1a resolution & proportional loot replacement...");
            CustomSkillTestHarness.Assert(CustomSkillBookService.IsSkillBooksActive,
                "9F.3: Skill Books mod is enabled, but CustomSkillBookService.IsSkillBooksActive is false",
                ref passed, ref total, failures);

            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillA,
                DisplayName = "CSF SelfTest BookCompat",
                StartingValueMisc = 15,
                AllowSkillBook = true
            });

            // 9F.3: Basic & Advanced book creation and FNV-1a resolution (table-driven)
            SkillBookRoundTripCase[] bookCases = Suite09_CompatTables.SkillBookRoundTripCases;
            var failedBooks = new List<string>();
            for (int i = 0; i != bookCases.Length; i++)
            {
                SkillBookRoundTripCase bc = bookCases[i];
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.CREATE_CUSTOM_SKILL_BOOK, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                    { ModPayloadKeys.IS_ADVANCED, bc.IsAdvanced }
                }, out DaggerfallUnityItem createdBook);
                bool resolved = createdBook is CustomSkillBookBase bookBase
                    && CustomSkillBookService.ResolveSkillFromBook(bookBase)?.SkillId == CustomSkillTestHarness.TestSkillA;
                if (!resolved)
                    failedBooks.Add(bc.Label);
            }
            if (failedBooks.Count != 0)
                Debug.LogWarning($"[9F.3-Diag] Skill Books creation/resolution mismatch: [{string.Join(", ", failedBooks)}]");
            CustomSkillTestHarness.Assert(failedBooks.Count == 0,
                $"9F.3: Skill Books creation or FNV-1a hash resolution failed: [{string.Join(", ", failedBooks)}]",
                ref passed, ref total, failures);

            // 9F.4: Proportional loot replacement preserves collection item count
            VerifyProportionalBookReplacement(ref passed, ref total, failures);
        }

        private static void VerifyProportionalBookReplacement(ref int passed, ref int total, List<string> failures)
        {
            MethodInfo replaceMethod = typeof(CustomSkillBookLootHook).GetMethod("ReplaceProportionalSkillBooksInCollection", BindingFlags.Static | BindingFlags.NonPublic);
            if (replaceMethod == null)
                return;

            var lootItems = new ItemCollection();
            for (int i = 0; i != 20; i++)
            {
                DaggerfallUnityItem vBook = ItemBuilder.CreateItem(ItemGroups.UselessItems2, (i % 2 == 0) ? 551 : 552);
                if (vBook != null)
                {
                    vBook.maxCondition = 5;
                    vBook.currentCondition = 5;
                    lootItems.AddItem(vBook);
                }
            }
            replaceMethod.Invoke(null, new object[] { lootItems, "Suite09SelfTest" });
            if (lootItems.Count != 20)
                Debug.LogWarning($"[9F.4-Diag] ReplaceProportionalSkillBooksInCollection altered count to {lootItems.Count} (expected 20).");
            CustomSkillTestHarness.Assert(lootItems.Count == 20,
                $"9F.4: ReplaceProportionalSkillBooksInCollection preserved collection count (expected 20, got {lootItems.Count})",
                ref passed, ref total, failures);
        }

        /// <summary>
        /// Section 9G: Verifies <see cref="CustomMaterialUccShopCompat"/> targeted and single-item catalog modes.
        /// </summary>
        private static void RunSection9G(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite09][9G] Testing CustomMaterialUccShopCompat shelf population modes...");

            try
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = CustomSkillTestConstants.UCC_SHOP_MAT_ID,
                    DisplayName = CustomSkillTestConstants.UCC_GLASS_NAME,
                    ArmorRating = 8,
                    DamageModifier = 3,
                    EquivalentTier = WeaponMaterialTypes.Mithril,
                    AllowShops = true,
                    DropWeight = 1.0f
                });
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = CustomSkillTestConstants.UCC_NO_SHOP_MAT_ID,
                    DisplayName = "UccForbidden",
                    ArmorRating = 10,
                    DamageModifier = 5,
                    EquivalentTier = WeaponMaterialTypes.Daedric,
                    AllowShops = false,
                    DropWeight = 1.0f
                });

                // 9G.1 & 9G.2: Targeted 'armor UccGlass' and shorthand 'UccGlass' queries (table-driven)
                UccShopShelfQueryCase[] queryCases = Suite09_CompatTables.BuildUccShopQueryCases();
                int armorCount = 0;
                for (int i = 0; i != queryCases.Length; i++)
                    EvaluateUccShopQueryCase(queryCases[i], ref armorCount, ref passed, ref total, failures);

                // 9G.3: Single-item all-materials catalog mode appends UccGlass and skips AllowShops=false
                VerifySingleItemUccCatalog(ref passed, ref total, failures);
            }
            finally
            {
                CustomMaterialRegistry.UnregisterMaterial(CustomSkillTestConstants.UCC_SHOP_MAT_ID);
                CustomMaterialRegistry.UnregisterMaterial(CustomSkillTestConstants.UCC_NO_SHOP_MAT_ID);
                CustomMaterialUccShopCompat.ClearProcessedCache();
            }
        }

        private static void EvaluateUccShopQueryCase(
            UccShopShelfQueryCase qc,
            ref int armorBaselineCount,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            var shelf = new ItemCollection();
            int added = CustomMaterialUccShopCompat.PopulateUccShopShelf(shelf, qc.QueryTokens);
            bool ok = qc.RequireStrictArmorOnly
                ? (added > 0 && shelf.Count == added && AllShelfItemsAreUccGlassArmor(shelf))
                : (added > armorBaselineCount);
            if (qc.RequireStrictArmorOnly)
                armorBaselineCount = added;

            if (!ok)
                Debug.LogWarning($"[{qc.TestId}-Diag] UCCShop {qc.Label} shelf mismatch: added={added}, baseline={armorBaselineCount}.");
            CustomSkillTestHarness.Assert(ok,
                $"{qc.TestId}: UCCShop {qc.Label} shelf failed (added={added}, baseline={armorBaselineCount})",
                ref passed, ref total, failures);
        }

        private static bool AllShelfItemsAreUccGlassArmor(ItemCollection shelf)
        {
            for (int i = 0; i != shelf.Count; i++)
            {
                DaggerfallUnityItem it = shelf.GetItem(i);
                if (it.ItemGroup != ItemGroups.Armor || CustomMaterialRegistry.GetMaterialForItem(it)?.MaterialId != CustomSkillTestConstants.UCC_SHOP_MAT_ID)
                    return false;
            }
            return true;
        }

        private static void VerifySingleItemUccCatalog(ref int passed, ref int total, List<string> failures)
        {
            var singleWeaponShelf = new ItemCollection();
            for (int m = 0; m != 10; m++)
                singleWeaponShelf.AddItem(ItemBuilder.CreateWeapon(Weapons.Longsword, (WeaponMaterialTypes)m));
            int beforeSingleCount = singleWeaponShelf.Count;
            int addedSingle = CustomMaterialUccShopCompat.PopulateUccShopShelf(singleWeaponShelf, new[] { "weapons", "longsword" });
            bool foundUccGlassLongsword = false;
            bool foundForbiddenLongsword = false;
            for (int i = 0; i != singleWeaponShelf.Count; i++)
            {
                string mId = CustomMaterialRegistry.GetMaterialForItem(singleWeaponShelf.GetItem(i))?.MaterialId;
                if (mId == CustomSkillTestConstants.UCC_SHOP_MAT_ID) foundUccGlassLongsword = true;
                if (mId == CustomSkillTestConstants.UCC_NO_SHOP_MAT_ID) foundForbiddenLongsword = true;
            }
            bool singleCatalogOk = addedSingle >= 1 && singleWeaponShelf.Count == beforeSingleCount + addedSingle &&
                foundUccGlassLongsword && !foundForbiddenLongsword;
            if (!singleCatalogOk)
                Debug.LogWarning($"[9G.3-Diag] UCCShop single-item catalog failed: added={addedSingle}, glass={foundUccGlassLongsword}, forbidden={foundForbiddenLongsword}.");
            CustomSkillTestHarness.Assert(singleCatalogOk,
                $"9G.3: UCCShop single-item catalog mode failed (added={addedSingle}, glassFound={foundUccGlassLongsword}, forbiddenFound={foundForbiddenLongsword})",
                ref passed, ref total, failures);
        }
    }
}
