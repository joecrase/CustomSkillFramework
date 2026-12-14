using System;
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
    internal static class Suite09_ThirdPartyCompatibilitiesTests
    {
        private const string TEST_MAGIC_BOOK_SKILL = "CSF.SelfTest.MagicBookSkill";
        private const string UCC_GLASS_NAME = "UccGlass";

        internal static SuiteOutcome Run()
        {
            int passed = 0, total = 0;
            var failures = new List<string>();
            CleanupAllSuite09Artifacts();

            try
            {
                CustomSkillFrameworkMod.LogTrace("Suite09: Starting Third-Party Mod Compatibilities exhaustive tests...");

                CustomSkillTestHarness.RunSection("Suite09.ModCompatHelper", () =>
                {
                    try { RunModCompatHelperTests(ref passed, ref total, failures); }
                    finally { CleanupAllSuite09Artifacts(); }
                }, ref total, failures);

                CustomSkillTestHarness.RunSection("Suite09.PenwickPapersCompat", () =>
                {
                    try { RunPenwickPapersCompatTests(ref passed, ref total, failures); }
                    finally { CleanupAllSuite09Artifacts(); }
                }, ref total, failures);

                CustomSkillTestHarness.RunSection("Suite09.RoleplayRealismCompat", () =>
                {
                    try { RunRoleplayRealismCompatTests(ref passed, ref total, failures); }
                    finally { CleanupAllSuite09Artifacts(); }
                }, ref total, failures);

                CustomSkillTestHarness.RunSection("Suite09.ViewableSkillProgressCompat", () =>
                {
                    try { RunViewableSkillProgressCompatTests(ref passed, ref total, failures); }
                    finally { CleanupAllSuite09Artifacts(); }
                }, ref total, failures);

                CustomSkillTestHarness.RunSection("Suite09.TrainingServiceOverhaulCompat", () =>
                {
                    try { RunTrainingServiceOverhaulCompatTests(ref passed, ref total, failures); }
                    finally { CleanupAllSuite09Artifacts(); }
                }, ref total, failures);

                CustomSkillTestHarness.RunSection("Suite09.SkillBooksAndLootHookCompat", () =>
                {
                    try { RunSkillBooksAndLootHookCompatTests(ref passed, ref total, failures); }
                    finally { CleanupAllSuite09Artifacts(); }
                }, ref total, failures);

                CustomSkillTestHarness.RunSection("Suite09.UccShopCompat", () =>
                {
                    try { RunUccShopCompatTests(ref passed, ref total, failures); }
                    finally { CleanupAllSuite09Artifacts(); }
                }, ref total, failures);

                CustomSkillFrameworkMod.LogTrace($"Suite09: Completed ({passed}/{total} passed).");
            }
            catch (Exception ex)
            {
                CustomSkillTestHarness.RecordException("Suite09", ex, ref total, failures);
            }
            finally
            {
                CleanupAllSuite09Artifacts();
            }

            return new SuiteOutcome
            {
                Name = "9. Third-Party Mod Compatibilities",
                Passed = passed,
                Total = total,
                Failures = failures
            };
        }

        private static void CleanupAllSuite09Artifacts()
        {
            CustomSkillTestHarness.CleanupTestArtifacts();
            SkillEventTriggerSystem.UnregisterAllTriggersForSkill(TEST_MAGIC_BOOK_SKILL);
            CustomSkillRegistry.Unregister(TEST_MAGIC_BOOK_SKILL);
            CustomCharacterSheetVspCompat.ResetCustomReadyNotifications();
        }

        private static void RunModCompatHelperTests(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("Suite09: Testing ModCompatHelper lookups, settings wrappers & type resolution...");

            // 1. FindEnabledMod: missing/null/empty vs exact & substring title match
            Mod missingMod = ModCompatHelper.FindEnabledMod("00000000-0000-0000-0000-000000000000", "CSF.NonExistentModTitle", "", null);
            CustomSkillTestHarness.Assert(missingMod == null,
                "FindEnabledMod should return null for non-existent GUID/title", ref passed, ref total, failures);

            Mod exactCsf = ModCompatHelper.FindEnabledMod(null, CustomSkillFrameworkMod.ModTitle);
            Mod substrCsf = ModCompatHelper.FindEnabledMod(null, "SkillFramework");
            CustomSkillTestHarness.Assert(exactCsf != null && substrCsf != null && ReferenceEquals(exactCsf, substrCsf),
                "FindEnabledMod should resolve CustomSkillFramework by exact and substring title", ref passed, ref total, failures);

            // 2. Null ModSettings safe guards
            CustomSkillTestHarness.Assert(!ModCompatHelper.TryGetSettings(null, out _),
                "TryGetSettings(null) should return false", ref passed, ref total, failures);
            CustomSkillTestHarness.Assert(!ModCompatHelper.TryGetBool(null, "Sec", "Key", out _),
                "TryGetBool(null) should return false", ref passed, ref total, failures);
            CustomSkillTestHarness.Assert(!ModCompatHelper.TryGetInt(null, "Sec", "Key", out _),
                "TryGetInt(null) should return false", ref passed, ref total, failures);
            CustomSkillTestHarness.Assert(!ModCompatHelper.TryGetFloat(null, "Sec", "Key", out _),
                "TryGetFloat(null) should return false", ref passed, ref total, failures);

            // 3. FindLoadedType valid vs null/whitespace/unknown
            CustomSkillTestHarness.Assert(ModCompatHelper.FindLoadedType(null) == null &&
                ModCompatHelper.FindLoadedType("   ") == null &&
                ModCompatHelper.FindLoadedType("CSF.NonExistentNamespace.FakeType") == null &&
                ModCompatHelper.FindLoadedType("CustomSkillFramework.CustomSkillRegistry") != null,
                "FindLoadedType failed valid/invalid type resolution checks", ref passed, ref total, failures);
        }

        private static void RunPenwickPapersCompatTests(ref int passed, ref int total, List<string> failures)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            CustomSkillPenwickCompat.ResetCache();
            CustomSkillPenwickCompat.DetectPenwickPapers();

            var def = new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillA,
                DisplayName = "CSF SelfTest Penwick",
                GoverningStat = DFCareer.Stats.Intelligence,
                AdvancementMultiplier = 1.0f,
                StartingValueMisc = 15
            };
            CustomSkillRegistry.Register(def);
            CustomSkillState state = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA];

            Mod penwickMod = ModCompatHelper.FindEnabledMod(null, "The-Penwick-Papers", "Penwick");
            if (penwickMod == null || !CustomSkillPenwickCompat.IsGoverningAttributesActive || player == null)
            {
                CustomSkillFrameworkMod.LogTrace("Suite09: Penwick Papers GoverningAttributes inactive; verifying clean false fallback.");
                bool inactiveResult = CustomSkillPenwickCompat.TryCalculateTalliesNeeded(def, state, player, out int fallbackTallies);
                CustomSkillTestHarness.Assert(!inactiveResult && fallbackTallies == 1,
                    $"Penwick TryCalculateTalliesNeeded should return false (tallies=1) when inactive (got ok={inactiveResult}, tallies={fallbackTallies})",
                    ref passed, ref total, failures);
                return;
            }

            CustomSkillFrameworkMod.LogTrace($"Suite09: Penwick Papers GoverningAttributes active (SkillPerLevel={CustomSkillPenwickCompat.SkillPerLevel}); testing min/mid/max stat & level math...");
            CustomSkillTestHarness.Assert(CustomSkillPenwickCompat.SkillPerLevel > 0,
                $"Penwick Papers active but SkillPerLevel={CustomSkillPenwickCompat.SkillPerLevel}", ref passed, ref total, failures);

            int origInt = player.Stats.GetPermanentStatValue(DFCareer.Stats.Intelligence);
            try
            {
                // 1. Minimum floor boundary: Level=1, GoverningStat=100 (max stat -> lowest multiplier, clamped >= 1)
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Intelligence, 100);
                state.Level = 1;
                bool minOk = CustomSkillPenwickCompat.TryCalculateTalliesNeeded(def, state, player, out int minTallies);
                CustomSkillTestHarness.Assert(minOk && minTallies >= 1,
                    $"Penwick min boundary (Level=1, Stat=100) expected >=1, got {minTallies}", ref passed, ref total, failures);

                // 2. Mid-range comparison: higher GoverningStat (100 vs 50 vs 10) must strictly reduce required tallies at fixed Level=30
                state.Level = 30;
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Intelligence, 100);
                CustomSkillPenwickCompat.TryCalculateTalliesNeeded(def, state, player, out int tStat100);

                player.Stats.SetPermanentStatValue(DFCareer.Stats.Intelligence, 50);
                CustomSkillPenwickCompat.TryCalculateTalliesNeeded(def, state, player, out int tStat50);

                player.Stats.SetPermanentStatValue(DFCareer.Stats.Intelligence, 10);
                CustomSkillPenwickCompat.TryCalculateTalliesNeeded(def, state, player, out int tStat10);

                CustomSkillTestHarness.Assert(tStat100 < tStat50 && tStat50 < tStat10,
                    $"Penwick governing stat scaling failed at Level=30: Stat100({tStat100}) < Stat50({tStat50}) < Stat10({tStat10})",
                    ref passed, ref total, failures);

                // 3. Exceeding-governing-attribute 2x penalty boundary: Level=49 (< Stat=50) vs Level=50 (>= Stat=50)
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Intelligence, 50);
                state.Level = 49;
                CustomSkillPenwickCompat.TryCalculateTalliesNeeded(def, state, player, out int belowStatTallies);
                state.Level = 50;
                CustomSkillPenwickCompat.TryCalculateTalliesNeeded(def, state, player, out int atOrAboveStatTallies);

                CustomSkillTestHarness.Assert(atOrAboveStatTallies >= Mathf.FloorToInt(belowStatTallies * 1.9f),
                    $"Penwick 2x penalty at Level >= GoverningStat failed (Level49={belowStatTallies}, Level50={atOrAboveStatTallies})",
                    ref passed, ref total, failures);

                // 4. Max level (Level=100, Stat=10) & GoverningStat == None branch
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Intelligence, 10);
                state.Level = 100;
                bool maxOk = CustomSkillPenwickCompat.TryCalculateTalliesNeeded(def, state, player, out int maxTallies);
                CustomSkillTestHarness.Assert(maxOk && maxTallies > atOrAboveStatTallies,
                    $"Penwick max boundary (Level=100, Stat=10) failed (max={maxTallies}, prev={atOrAboveStatTallies})",
                    ref passed, ref total, failures);
                def.GoverningStat = DFCareer.Stats.None;
                bool noneStatOk = CustomSkillPenwickCompat.TryCalculateTalliesNeeded(def, state, player, out int noneStatTallies);
                CustomSkillTestHarness.Assert(noneStatOk && noneStatTallies >= 1,
                $"Penwick GoverningStat=None failed (ok={noneStatOk}, tallies={noneStatTallies})",
                ref passed, ref total, failures);
            }
            finally
            {
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Intelligence, origInt);
            }
        }
        private static void RunRoleplayRealismCompatTests(ref int passed, ref int total, List<string> failures)
        {
            CustomGuildRrCompat.ResetCache();
            if (!CustomGuildRrCompat.IsRoleplayRealismActive)
            {
                CustomSkillFrameworkMod.LogTrace("Suite09: Base RoleplayRealism inactive; verifying TryGetRoleplayRealismCap returns false.");
                bool inactiveCap = CustomGuildRrCompat.TryGetRoleplayRealismCap(DFCareer.Stats.Intelligence, out int fallbackCap);
                if (inactiveCap || fallbackCap != 50)
                    Debug.LogWarning($"[Suite09-RR-Diag] Inactive RR mismatch: ok={inactiveCap}, fallbackCap={fallbackCap}");
                CustomSkillTestHarness.Assert(!inactiveCap && fallbackCap == 50,
                    $"TryGetRoleplayRealismCap should return false (cap=50) when base RR is inactive (got ok={inactiveCap}, cap={fallbackCap})",
                    ref passed, ref total, failures);
                return;
            }

            CustomSkillFrameworkMod.LogTrace("Suite09: Base RoleplayRealism active; testing cap resolution with GoverningStat & Stats.None...");
            bool statCapOk = CustomGuildRrCompat.TryGetRoleplayRealismCap(DFCareer.Stats.Intelligence, out int intCap);
            bool noneCapOk = CustomGuildRrCompat.TryGetRoleplayRealismCap(DFCareer.Stats.None, out int baseCap);

            CustomGuildRrCompat.ResetCache();
            bool reDetectOk = CustomGuildRrCompat.TryGetRoleplayRealismCap(DFCareer.Stats.None, out int reDetectedBaseCap);

            bool rrOk = statCapOk && noneCapOk && reDetectOk &&
                        intCap > 0 && baseCap > 0 && intCap <= baseCap &&
                        reDetectedBaseCap == baseCap;
            if (!rrOk)
                Debug.LogWarning($"[Suite09-RR-Diag] Active RR cap mismatch: statCapOk={statCapOk}, noneCapOk={noneCapOk}, reDetectOk={reDetectOk}, intCap={intCap}, baseCap={baseCap}, reDetectedBaseCap={reDetectedBaseCap}");

            CustomSkillTestHarness.Assert(rrOk,
                $"RoleplayRealism cap resolution failed (statCap={intCap}, baseCap={baseCap}, reDetect={reDetectedBaseCap})", ref passed, ref total, failures);
        }
        private static void RunViewableSkillProgressCompatTests(ref int passed, ref int total, List<string> failures)
        {
            Mod vspMod = ModCompatHelper.FindEnabledMod("b3c70fb9-8d3d-4361-a6e7-f21c3332db2a", "Viewable Skill Progress", "ViewableSkillProgress");
            CustomCharacterSheetVspCompat.DetectViewableSkillProgress();
            if (vspMod == null)
            {
                CustomSkillFrameworkMod.LogTrace("Suite09: Viewable Skill Progress inactive; verifying TickCustomSkillReadyNotifications exits cleanly.");
                CustomCharacterSheetVspCompat.TickCustomSkillReadyNotifications();
                CustomSkillTestHarness.Assert(!CustomCharacterSheetVspCompat.IsViewableSkillProgressActive,
                "IsViewableSkillProgressActive should be false when VSP mod is not enabled", ref passed, ref total, failures);
                return;
            }
            CustomSkillFrameworkMod.LogTrace("Suite09: Viewable Skill Progress active; testing detection & ready notification ticker...");
            CustomSkillTestHarness.Assert(CustomCharacterSheetVspCompat.IsViewableSkillProgressActive,
            "Viewable Skill Progress mod is enabled, but IsViewableSkillProgressActive returned false",
            ref passed, ref total, failures);
            // Exercise ready-notification tick with a ready skill and a locked skill without throwing
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillA,
                DisplayName = "CSF SelfTest VspReady",
                StartingValueMisc = 20
            });
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = short.MaxValue;
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestHiddenSkill,
                DisplayName = "CSF SelfTest VspLocked",
                StartHidden = true
            });
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Uses = short.MaxValue;
            CustomCharacterSheetVspCompat.ResetCustomReadyNotifications();
            for (int i = 0; i < 60; i++)
                CustomCharacterSheetVspCompat.TickCustomSkillReadyNotifications();
            CustomSkillTestHarness.Assert(true, "VSP TickCustomSkillReadyNotifications completed cleanly", ref passed, ref total, failures);
        }
        private static void RunTrainingServiceOverhaulCompatTests(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillTestHarness.Assert(!CustomGuildTsoCompat.IsTrainingServiceOverhaulWindow(null),
            "IsTrainingServiceOverhaulWindow(null) should return false", ref passed, ref total, failures);
            Mod tsoMod = ModCompatHelper.FindEnabledMod("6135629c-08ef-4c57-8385-70b85b71ebf5", "TrainingServiceOverhaul", "Training Service Overhaul");
            if (tsoMod == null)
            {
                CustomSkillFrameworkMod.LogTrace("Suite09: Training Service Overhaul inactive; null-window guard verified.");
                return;
            }
            CustomSkillFrameworkMod.LogTrace("Suite09: Training Service Overhaul active; verifying window & main types...");
            Type tsoWinType = ModCompatHelper.FindLoadedType("DaggerfallWorkshop.Game.UserInterfaceWindows.TrainingServiceOverhaulWindow");
            Type tsoMainType = ModCompatHelper.FindLoadedType("TrainingServiceOverhaul.TrainingServiceOverhaulMain");
            CustomSkillTestHarness.Assert(tsoWinType != null && tsoMainType != null,
            $"TSO mod is enabled, but reflection failed to locate window/main types (win={tsoWinType != null}, main={tsoMainType != null})",
            ref passed, ref total, failures);
        }
        private static void RunSkillBooksAndLootHookCompatTests(ref int passed, ref int total, List<string> failures)
        {
            // 1. Unconditional FNV-1a hash determinism, case/whitespace normalization & distinct-skill separation
            int hashLower = CustomSkillBookService.ComputeDeterministicSkillHash("testmod.foraging");
            int hashUpperPadded = CustomSkillBookService.ComputeDeterministicSkillHash("  TESTMOD.FORAGING  ");
            int hashDistinct = CustomSkillBookService.ComputeDeterministicSkillHash("testmod.runecrafting");
            int hashNull = CustomSkillBookService.ComputeDeterministicSkillHash(null);
            CustomSkillTestHarness.Assert(hashLower != 0 && hashLower == hashUpperPadded && hashLower != hashDistinct && hashNull == 0,
                $"CustomSkillBookService FNV-1a hash invariants failed (lower={hashLower}, upper={hashUpperPadded}, distinct={hashDistinct}, null={hashNull})",
                ref passed, ref total, failures);

            // 2. Verify CustomSkillBookLootHook constants & vanilla magic book snapshot/study detection (works even without Skill Books mod)
            CustomSkillTestHarness.Assert(CustomSkillBookLootHook.VanillaSkillBookCategoryCount == 13 &&
            CustomSkillBookLootHook.VanillaMagicSchoolCount == 6,
            "CustomSkillBookLootHook vanilla category/magic counts mismatch", ref passed, ref total, failures);
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            DaggerfallUnityItem fakeMagicBook = null;
            if (player != null)
            {
                CustomSkillRegistry.Register(new CustomSkillDefinition
                {
                    SkillId = TEST_MAGIC_BOOK_SKILL,
                    DisplayName = "CSF SelfTest MagicBook",
                    StartingValueMisc = 20,
                    IsMagicSkill = true,
                    AllowSkillBook = true
                });
                // Create a vanilla Mysticism/Destruction magic skill book template (553) in player inventory, snapshot, decrement condition, and check
                fakeMagicBook = ItemBuilder.CreateItem(ItemGroups.UselessItems2, 553);
                if (fakeMagicBook != null)
                {
                    fakeMagicBook.maxCondition = 5;
                    fakeMagicBook.currentCondition = 5;
                    player.Items.AddItem(fakeMagicBook);
                    CustomSkillBookLootHook.CaptureMagicBookSnapshots();
                    fakeMagicBook.currentCondition = 4; // Simulates reading 1 charge of vanilla magic skill book
                    CustomSkillBookLootHook.CheckForConsumedMagicBookStudy();
                    CustomSkillTestHarness.Assert(true,
                    "CustomSkillBookLootHook vanilla magic book snapshot & study check executed cleanly",
                    ref passed, ref total, failures);
                    player.Items.RemoveItem(fakeMagicBook);
                }
            }
            // 2. When Skill Books mod is active: test CreateCustomSkillBook, FNV-1a hash resolution & proportional loot swap
            Mod sbMod = ModCompatHelper.FindEnabledMod(CustomSkillBookService.SkillBooksGuid, "Skill Books", "SkillBooks");
            if (sbMod == null)
            {
                CustomSkillFrameworkMod.LogTrace("Suite09: Skill Books mod inactive; verifying IsSkillBooksActive == false.");
                CustomSkillTestHarness.Assert(!CustomSkillBookService.IsSkillBooksActive,
                "IsSkillBooksActive should be false when Skill Books mod is not enabled", ref passed, ref total, failures);
                return;
            }
            CustomSkillFrameworkMod.LogTrace("Suite09: Skill Books mod active; testing book creation, FNV-1a resolution & proportional loot replacement...");
            CustomSkillTestHarness.Assert(CustomSkillBookService.IsSkillBooksActive,
            "Skill Books mod is enabled, but CustomSkillBookService.IsSkillBooksActive is false",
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
            CustomSkillTestHarness.Assert(basicResolved && advResolved,
            $"Skill Books creation or FNV-1a hash resolution failed (basic={basicResolved}, adv={advResolved})",
            ref passed, ref total, failures);
            // Test ReplaceProportionalSkillBooksInCollection via reflection on a collection seeded with vanilla 551/552 books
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
                CustomSkillTestHarness.Assert(lootItems.Count == 20,
                $"ReplaceProportionalSkillBooksInCollection preserved collection count (expected 20, got {lootItems.Count})",
                ref passed, ref total, failures);
            }
        }

        private static void RunUccShopCompatTests(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("Suite09: Testing CustomMaterialUccShopCompat shelf population modes...");
            const string UCC_SHOP_MAT_ID = "csf_test_ucc_shop_mat";
            const string UCC_NO_SHOP_MAT_ID = "csf_test_ucc_noshop_mat";

            try
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = UCC_SHOP_MAT_ID,
                    DisplayName = UCC_GLASS_NAME,
                    ArmorRating = 8,
                    DamageModifier = 3,
                    EquivalentTier = WeaponMaterialTypes.Mithril,
                    AllowShops = true,
                    DropWeight = 1.0f
                });
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = UCC_NO_SHOP_MAT_ID,
                    DisplayName = "UccForbidden",
                    ArmorRating = 10,
                    DamageModifier = 5,
                    EquivalentTier = WeaponMaterialTypes.Daedric,
                    AllowShops = false,
                    DropWeight = 1.0f
                });

                // 1. Targeted custom-material query ("armor UccGlass", "weapons UccGlass", shorthand "UccGlass")
                var targetedArmorShelf = new ItemCollection();
                int addedTargetedArmor = CustomMaterialUccShopCompat.PopulateUccShopShelf(targetedArmorShelf, new[] { "armor", UCC_GLASS_NAME });
                bool allTargetedAreUccGlassArmor = addedTargetedArmor > 0 && targetedArmorShelf.Count == addedTargetedArmor;
                for (int i = 0; i < targetedArmorShelf.Count && allTargetedAreUccGlassArmor; i++)
                {
                    DaggerfallUnityItem it = targetedArmorShelf.GetItem(i);
                    if (it.ItemGroup != ItemGroups.Armor || CustomMaterialRegistry.GetMaterialForItem(it)?.MaterialId != UCC_SHOP_MAT_ID)
                        allTargetedAreUccGlassArmor = false;
                }

                var targetedMixedShelf = new ItemCollection();
                int addedTargetedMixed = CustomMaterialUccShopCompat.PopulateUccShopShelf(targetedMixedShelf, new[] { UCC_GLASS_NAME });

                // 2. Single-item all-materials catalog mode (10 distinct materials of Weapons.Longsword -> appends UccGlass, skips AllowShops=false)
                var singleWeaponShelf = new ItemCollection();
                for (int m = 0; m < 10; m++)
                {
                    singleWeaponShelf.AddItem(ItemBuilder.CreateWeapon(Weapons.Longsword, (WeaponMaterialTypes)m));
                }
                int beforeSingleCount = singleWeaponShelf.Count;
                int addedSingle = CustomMaterialUccShopCompat.PopulateUccShopShelf(singleWeaponShelf, new[] { "weapons", "longsword" });
                bool foundUccGlassLongsword = false;
                bool foundForbiddenLongsword = false;
                for (int i = 0; i < singleWeaponShelf.Count; i++)
                {
                    string mId = CustomMaterialRegistry.GetMaterialForItem(singleWeaponShelf.GetItem(i))?.MaterialId;
                    if (mId == UCC_SHOP_MAT_ID) foundUccGlassLongsword = true;
                    if (mId == UCC_NO_SHOP_MAT_ID) foundForbiddenLongsword = true;
                }

                CustomSkillTestHarness.Assert(
                    allTargetedAreUccGlassArmor &&
                    addedTargetedMixed > addedTargetedArmor &&
                    addedSingle >= 1 &&
                    singleWeaponShelf.Count == beforeSingleCount + addedSingle &&
                    foundUccGlassLongsword &&
                    !foundForbiddenLongsword,
                    $"UCCShopCompat failed (targetedArmor={addedTargetedArmor}/{allTargetedAreUccGlassArmor}, targetedMixed={addedTargetedMixed}, singleAdded={addedSingle}, glassFound={foundUccGlassLongsword}, forbiddenFound={foundForbiddenLongsword})",
                    ref passed, ref total, failures);
            }
            finally
            {
                CustomMaterialRegistry.UnregisterMaterial(UCC_SHOP_MAT_ID);
                CustomMaterialRegistry.UnregisterMaterial(UCC_NO_SHOP_MAT_ID);
                CustomMaterialUccShopCompat.ClearProcessedCache();
            }
        }
    }
}
