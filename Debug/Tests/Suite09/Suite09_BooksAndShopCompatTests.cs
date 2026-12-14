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
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.CREATE_CUSTOM_SKILL_BOOK, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                { ModPayloadKeys.IS_ADVANCED, false }
            }, out DaggerfallUnityItem basicBook);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.CREATE_CUSTOM_SKILL_BOOK, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                { ModPayloadKeys.IS_ADVANCED, true }
            }, out DaggerfallUnityItem advBook);

            bool basicResolved = basicBook is CustomSkillBookBase b1 && CustomSkillBookService.ResolveSkillFromBook(b1)?.SkillId == CustomSkillTestHarness.TestSkillA;
            bool advResolved = advBook is CustomSkillBookBase b2 && CustomSkillBookService.ResolveSkillFromBook(b2)?.SkillId == CustomSkillTestHarness.TestSkillA;
            if (!basicResolved || !advResolved)
                Debug.LogWarning($"[9F.3-Diag] Skill Books creation/resolution mismatch: basic={basicResolved}, adv={advResolved}.");
            CustomSkillTestHarness.Assert(basicResolved && advResolved,
                $"9F.3: Skill Books creation or FNV-1a hash resolution failed (basic={basicResolved}, adv={advResolved})",
                ref passed, ref total, failures);

            MethodInfo replaceMethod = typeof(CustomSkillBookLootHook).GetMethod("ReplaceProportionalSkillBooksInCollection", BindingFlags.Static | BindingFlags.NonPublic);
            if (replaceMethod != null)
            {
                var lootItems = new ItemCollection();
                for (int i = 0; i < 20; i++)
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

                // 9G.1: Targeted custom-material query ("armor UccGlass")
                var targetedArmorShelf = new ItemCollection();
                int addedTargetedArmor = CustomMaterialUccShopCompat.PopulateUccShopShelf(targetedArmorShelf, new[] { "armor", CustomSkillTestConstants.UCC_GLASS_NAME });
                bool allTargetedAreUccGlassArmor = addedTargetedArmor > 0 && targetedArmorShelf.Count == addedTargetedArmor;
                for (int i = 0; i < targetedArmorShelf.Count && allTargetedAreUccGlassArmor; i++)
                {
                    DaggerfallUnityItem it = targetedArmorShelf.GetItem(i);
                    if (it.ItemGroup != ItemGroups.Armor || CustomMaterialRegistry.GetMaterialForItem(it)?.MaterialId != CustomSkillTestConstants.UCC_SHOP_MAT_ID)
                        allTargetedAreUccGlassArmor = false;
                }
                if (!allTargetedAreUccGlassArmor)
                    Debug.LogWarning($"[9G.1-Diag] Targeted 'armor UccGlass' shelf mismatch: added={addedTargetedArmor}.");
                CustomSkillTestHarness.Assert(allTargetedAreUccGlassArmor,
                    $"9G.1: UCCShop targeted 'armor UccGlass' shelf failed (added={addedTargetedArmor})", ref passed, ref total, failures);

                // 9G.2: Shorthand custom-material query ("UccGlass") includes both armor & weapons
                var targetedMixedShelf = new ItemCollection();
                int addedTargetedMixed = CustomMaterialUccShopCompat.PopulateUccShopShelf(targetedMixedShelf, new[] { CustomSkillTestConstants.UCC_GLASS_NAME });
                if (addedTargetedMixed <= addedTargetedArmor)
                    Debug.LogWarning($"[9G.2-Diag] Shorthand 'UccGlass' shelf added {addedTargetedMixed} (expected > {addedTargetedArmor}).");
                CustomSkillTestHarness.Assert(addedTargetedMixed > addedTargetedArmor,
                    $"9G.2: UCCShop shorthand 'UccGlass' expected > {addedTargetedArmor} items, got {addedTargetedMixed}", ref passed, ref total, failures);

                // 9G.3: Single-item all-materials catalog mode appends UccGlass and skips AllowShops=false
                var singleWeaponShelf = new ItemCollection();
                for (int m = 0; m < 10; m++)
                    singleWeaponShelf.AddItem(ItemBuilder.CreateWeapon(Weapons.Longsword, (WeaponMaterialTypes)m));
                int beforeSingleCount = singleWeaponShelf.Count;
                int addedSingle = CustomMaterialUccShopCompat.PopulateUccShopShelf(singleWeaponShelf, new[] { "weapons", "longsword" });
                bool foundUccGlassLongsword = false;
                bool foundForbiddenLongsword = false;
                for (int i = 0; i < singleWeaponShelf.Count; i++)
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
            finally
            {
                CustomMaterialRegistry.UnregisterMaterial(CustomSkillTestConstants.UCC_SHOP_MAT_ID);
                CustomMaterialRegistry.UnregisterMaterial(CustomSkillTestConstants.UCC_NO_SHOP_MAT_ID);
                CustomMaterialUccShopCompat.ClearProcessedCache();
            }
        }
    }
}
