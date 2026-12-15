using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    /// <summary>
    /// Runs Suite 10, a multi-frame UI coroutine suite that opens live Daggerfall Unity windows
    /// (Character Sheet, Guild Training, Item Maker, Inventory, PaperDoll, and Custom Class Creation)
    /// to verify custom skill rendering, picker filtering, item tooltips, and class rollout flows.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Before running any UI steps, this suite snapshots save data, vanilla skills, gold, world time,
    /// fatigue, and guild training settings, then pops all open windows back to the HUD in
    /// <c>finally</c> so the active game session is left completely unchanged.
    /// </para>
    /// <para>
    /// Test Matrix Overview:
    /// </para>
    /// <code>
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | Section | What Is Tested                                     | Where to Find It                       |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 10A-10B | Opening Character Sheet tier popups, hiding locked | Suite10_CharacterSheetAndGuildUiTests  |
    /// |         | skills, and training skills in the Guild picker    | .cs                                    |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 10C-10D | Injecting custom skills into Item Maker pickers    | Suite10_ItemMakerAndInventoryUiTests.cs|
    /// |         | and showing enchantment tooltips in Inventory      |                                        |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 10E-10F | Building custom classes across 12 slots, swapping  | Suite10_CustomClassCreationUiTests.cs  |
    /// |         | skills back, and verifying character summary lists |                                        |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 10G     | Updating PaperDoll chest armor labels and info     | Suite10_ItemMakerAndInventoryUiTests.cs|
    /// |         | panels live when equipping custom material gear    |                                        |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// </code>
    /// </remarks>
    /// <seealso cref="Suite10_CharacterSheetAndGuildUiTests"/>
    /// <seealso cref="Suite10_ItemMakerAndInventoryUiTests"/>
    /// <seealso cref="Suite10_CustomClassCreationUiTests"/>
    internal static class Suite10_EndToEndUiCoroutineTests
    {
        /// <summary>
        /// Executes all Suite 10 UI coroutine sections (10A through 10G) sequentially and restores player state.
        /// </summary>
        internal static IEnumerator Run(Action onCompleted)
        {
            var suiteWatch = Stopwatch.StartNew();
            int passed = 0;
            int total = 0;
            var failures = new List<string>();
            ulong testAmuletUid = 0;

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            var suite10SaveInterface = new CustomSkillSaveData();
            object suite10PreTestSaveBlob = suite10SaveInterface.GetSaveData();
            short[] origAllSkills = CaptureAllVanillaSkills(player);
            int origGold = player != null ? player.GoldPieces : 0;
            uint origTime = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
            uint origLastTrain = player != null ? player.TimeOfLastSkillTraining : 0;
            int origFatigue = player != null ? player.CurrentFatigue : 0;
            int origTrainingHours = CustomGuildTrainingConfig.TrainingHours;

            try
            {
                CustomSkillFrameworkMod.LogTrace("[Suite10] Starting End-to-End UI Coroutine Suite...");
                if (CustomSkillRegistry.Definitions.ContainsKey(CustomSkillTestHarness.TestSkillA) ||
                    CustomSkillRegistry.Definitions.ContainsKey(Suite10_UiTestHelpers.GetStressSkillId(0)))
                {
                    CleanupAllSuite10Artifacts();
                }
                RegisterSuite10FixtureSkillsAndGuilds();

                DaggerfallUI.Instance.PopToHUD();
                yield return null;

                // Sections 10A-10B: Character Sheet popups & Guild Training picker
                yield return Suite10_CharacterSheetAndGuildUiTests.Run(
                    player, origGold, r => passed += r.passed, r => total += r.total, failures);

                // Sections 10C-10D: Item Maker secondary picker & Inventory item hover tooltips
                yield return Suite10_ItemMakerAndInventoryUiTests.RunItemMakerAndTooltipTests(
                    uid => testAmuletUid = uid, r => passed += r.passed, r => total += r.total, failures);

                // Sections 10E-10F: Custom Class Creation 12-slot stress matrix & OnStartGame finalization
                yield return Suite10_CustomClassCreationUiTests.Run(
                    r => passed += r.passed, r => total += r.total, failures);

                // Section 10G: Custom Material Armor PaperDoll label & Info Panel live update
                yield return Suite10_ItemMakerAndInventoryUiTests.RunPaperDollMaterialUiTest(
                    player, r => passed += r.passed, r => total += r.total, failures);
            }
            finally
            {
                RestoreSuite10SessionState(
                    player, suite10SaveInterface, suite10PreTestSaveBlob, origAllSkills,
                    origGold, origTime, origLastTrain, origFatigue, origTrainingHours, testAmuletUid);
                suiteWatch.Stop();
                onCompleted?.Invoke();
            }

            LogSuite10Summary(passed, total, failures, suiteWatch.ElapsedMilliseconds);
        }
        private static void RegisterSuite10FixtureSkillsAndGuilds()
        {
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillA,
                DisplayName = CustomSkillTestConstants.SKILL_NAME_UI_A,
                GoverningStat = DFCareer.Stats.Intelligence,
                StartingValuePrimary = 35
            });
            CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillA, CustomSkillTier.Primary);

            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillB,
                DisplayName = CustomSkillTestConstants.SKILL_NAME_UI_B,
                GoverningStat = DFCareer.Stats.Agility,
                StartingValueMisc = 22
            });
            CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillB, CustomSkillTier.Miscellaneous);
            CustomSkillModifierSystem.AddOrUpdateModifier(CustomSkillTestHarness.TestSkillB, CustomSkillTestConstants.MODIFIER_UI_BUFF, 10, 0);

            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestHiddenSkill,
                DisplayName = CustomSkillTestConstants.SKILL_NAME_HIDDEN,
                GoverningStat = DFCareer.Stats.Willpower,
                StartHidden = true,
                StartingValuePrimary = 40,
                ShowInGuildTrainingWhileHidden = false
            });
            CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestHiddenSkill, CustomSkillTier.Primary);

            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestChainedSkill,
                DisplayName = CustomSkillTestConstants.SKILL_NAME_LOCKED_TRAIN,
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
        }

        private static short[] CaptureAllVanillaSkills(PlayerEntity player)
        {
            if (player?.Skills == null)
                return null;

            var snapshot = new short[DaggerfallSkills.Count];
            for (int sIdx = 0; sIdx < DaggerfallSkills.Count; sIdx++)
                snapshot[sIdx] = player.Skills.GetPermanentSkillValue(sIdx);
            return snapshot;
        }

        private static void RestoreSuite10SessionState(
            PlayerEntity player,
            CustomSkillSaveData saveInterface,
            object preTestSaveBlob,
            short[] origAllSkills,
            int origGold,
            uint origTime,
            uint origLastTrain,
            int origFatigue,
            int origTrainingHours,
            ulong testAmuletUid)
        {
            while (DaggerfallUI.UIManager != null && DaggerfallUI.UIManager.WindowCount > 1)
                DaggerfallUI.UIManager.PopWindow();
            DaggerfallUI.Instance.PopToHUD();

            if (saveInterface != null && preTestSaveBlob != null)
                saveInterface.RestoreSaveData(preTestSaveBlob);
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
        }

        /// <summary>
        /// Cleans up temporary UI test skills, modifiers, and open message popups.
        /// </summary>
        internal static void CleanupAllSuite10Artifacts()
        {
            CustomSkillModifierSystem.RemoveModifier(CustomSkillTestHarness.TestSkillB, CustomSkillTestConstants.MODIFIER_UI_BUFF);
            for (int i = 0; i < CustomSkillTestConstants.STRESS_SLOT_COUNT; i++)
                CustomSkillRegistry.Unregister(Suite10_UiTestHelpers.GetStressSkillId(i));
            CustomSkillTestHarness.CleanupTestArtifacts();
            while (DaggerfallUI.UIManager.TopWindow is DaggerfallMessageBox)
                DaggerfallUI.UIManager.PopWindow();
        }

        private static void LogSuite10Summary(int passed, int total, List<string> failures, long elapsedMs)
        {
            CustomSkillFrameworkMod.LogTrace($"[Suite10] Completed ({passed}/{total} checks passed in {elapsedMs}ms).");
            bool suite10Passed = passed == total && failures.Count == 0;
            string tag = suite10Passed ? "[PASS]" : "[FAIL]";
            Wenzil.Console.Console.Log($"{tag} 10. End-to-End UI Feature Suite ({passed}/{total} checks, {elapsedMs}ms)");
            for (int i = 0; i < failures.Count; i++)
            {
                Wenzil.Console.Console.Log($"       -> {failures[i]}");
                UnityEngine.Debug.LogError($"[CustomSkillFramework][TEST FAIL] Suite 10: {failures[i]}");
            }
        }
    }
}
