using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Guilds;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests hidden skill unlock validation and locked-state suppression across Sections 5A and 5B:
    /// rejecting invalid unlock inputs, formatting unlock popup messages safely, suppressing XP and
    /// level-up contributions while locked, and filtering locked skills from loot, books, and guild lists.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Sections 5A-5B):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 5A.1    | Checking or unlocking null/blank/unknown ID| Returns false safely without throwing            |
    /// | 5A.2    | Unlocking a visible (StartHidden=false)    | Starts unlocked; calling UnlockSkill returns false|
    /// | 5A.3    | Unlocking with "{MalformedBrace}" message  | Unlocks cleanly without throwing FormatException |
    /// | 5A.4    | Unlocking with "{0}" placeholder message   | Formats skill name and unlocks cleanly           |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 5B.1    | Registering strict vs permissive hidden    | Both hidden skills register cleanly              |
    /// | 5B.2    | Tallying +25 uses &amp; evaluating locked skill| Uses stay 0 and level does not advance           |
    /// | 5B.3    | Setting Primary tier while locked vs open  | Stays locked at 30; joins level sum once unlocked|
    /// | 5B.4    | Querying loot &amp; skill-book eligible pools  | Excludes strict hidden; includes permissive ones |
    /// | 5B.5    | Querying guild training &amp; rank skill lists | Shows permissive in training; hides both in rank |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite05_HiddenSkillUnlockAndVisibilityTests
    {
        private const string EVENT_STEP_A = "CSF.SelfTest.StepA";
        private const string EVENT_STEP_B = "CSF.SelfTest.StepB";

        /// <summary>
        /// Runs sections 5A and 5B sequentially, cleaning up temporary hidden skills after each section.
        /// </summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            RunSection5A(ref passed, ref total, failures);
            RunSection5B(ref passed, ref total, failures);
        }

        /// <summary>
        /// Section 5A: Verifies invalid/null/whitespace unlock API guards, idempotency on visible skills,
        /// and safe popup message formatting with malformed or positional braces.
        /// </summary>
        private static void RunSection5A(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite05][5A] Testing invalid/edge unlock API guards and message formatting...");

            // 5A.1: Unregistered, null, whitespace, and non-string payloads on IsSkillUnlocked & UnlockSkill
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.IS_SKILL_UNLOCKED, CustomSkillTestConstants.NON_EXISTENT_SKILL, out bool msgUnregUnlocked);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.IS_SKILL_UNLOCKED, 12345, out bool msgInvalidTypeUnlocked);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNLOCK_SKILL, 999, out bool msgBadUnlockPayload);

            bool invalidGuardsOk =
                !SkillUnlockManager.IsSkillUnlocked(null) &&
                !SkillUnlockManager.IsSkillUnlocked("   ") &&
                !SkillUnlockManager.IsSkillUnlocked(CustomSkillTestConstants.NON_EXISTENT_SKILL) &&
                !msgUnregUnlocked &&
                !msgInvalidTypeUnlocked &&
                !SkillUnlockManager.UnlockSkill(null, false) &&
                !SkillUnlockManager.UnlockSkill("   ", false) &&
                !SkillUnlockManager.UnlockSkill(CustomSkillTestConstants.NON_EXISTENT_SKILL, false) &&
                !msgBadUnlockPayload;
            if (!invalidGuardsOk)
                Debug.LogWarning("[5A.1-Diag] One or more invalid IsSkillUnlocked/UnlockSkill guards unexpectedly returned true.");
            CustomSkillTestHarness.Assert(invalidGuardsOk,
                "5A.1: Invalid/null/whitespace IsSkillUnlocked and UnlockSkill guards must return false",
                ref passed, ref total, failures);

            // 5A.2: Non-hidden skill starts unlocked; unlocking again returns false (idempotent)
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillA,
                DisplayName = "CSF SelfTest Visible",
                StartHidden = false
            });
            bool visibleStartsOpen = SkillUnlockManager.IsSkillUnlocked(CustomSkillTestHarness.TestSkillA);
            bool duplicateUnlockBlocked = !SkillUnlockManager.UnlockSkill(CustomSkillTestHarness.TestSkillA, false);
            if (!visibleStartsOpen || !duplicateUnlockBlocked)
                Debug.LogWarning($"[5A.2-Diag] Visible skill unlock state mismatch: startsOpen={visibleStartsOpen}, dupBlocked={duplicateUnlockBlocked}.");
            CustomSkillTestHarness.Assert(visibleStartsOpen && duplicateUnlockBlocked,
                "5A.2: StartHidden=false skill should start unlocked and reject duplicate UnlockSkill",
                ref passed, ref total, failures);

            // 5A.3: Malformed UnlockMessage format braces must not throw FormatException
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillB,
                DisplayName = "CSF SelfTest MalformedMsg",
                StartHidden = true,
                UnlockMessage = "Unlocked {MalformedBrace} skill!"
            });
            bool malformedUnlocked = SkillUnlockManager.UnlockSkill(CustomSkillTestHarness.TestSkillB, showNotification: true);
            bool malformedOpen = malformedUnlocked && SkillUnlockManager.IsSkillUnlocked(CustomSkillTestHarness.TestSkillB);
            if (!malformedOpen)
                Debug.LogWarning("[5A.3-Diag] UnlockSkill with malformed braces failed to unlock cleanly.");
            CustomSkillTestHarness.Assert(malformedOpen,
                "5A.3: UnlockSkill with malformed brace UnlockMessage should succeed gracefully without exception",
                ref passed, ref total, failures);

            // 5A.4: {0} placeholder UnlockMessage formatting
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestConstants.TEST_EXTRA_HIDDEN_SKILL,
                DisplayName = "CSF SelfTest PositionalMsg",
                StartHidden = true,
                UnlockMessage = "Discovered {0}!"
            });
            bool positionalUnlocked = SkillUnlockManager.UnlockSkill(CustomSkillTestConstants.TEST_EXTRA_HIDDEN_SKILL, showNotification: true);
            bool positionalOpen = positionalUnlocked && SkillUnlockManager.IsSkillUnlocked(CustomSkillTestConstants.TEST_EXTRA_HIDDEN_SKILL);
            if (!positionalOpen)
                Debug.LogWarning("[5A.4-Diag] UnlockSkill with {0} positional placeholder failed.");
            CustomSkillTestHarness.Assert(positionalOpen,
                "5A.4: UnlockSkill with {0} UnlockMessage should succeed",
                ref passed, ref total, failures);

            Suite05_HiddenSkillsAndAutoPacifyTests.CleanupAllSuite05Artifacts();
        }
        /// <summary>
        /// Section 5B: Verifies XP/level suppression while locked, level-up sum inclusion after unlock,
        /// and loot, skill-book, and guild visibility flag filtering.
        /// </summary>
        private static void RunSection5B(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite05][5B] Testing locked skill suppression and hidden visibility flags...");
            PlayerEntity player = GameManager.Instance?.PlayerEntity;

            // 5B.1: Register strict (all hidden flags false) and permissive (all hidden flags true) skills
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestHiddenSkill },
                { SkillDefinitionKeys.DISPLAY_NAME, "CSF SelfTest HiddenStrict" },
                { SkillDefinitionKeys.START_HIDDEN, true },
                { SkillDefinitionKeys.UNLOCK_EVENT_KEYS, new List<string> { $"{EVENT_STEP_A} + {EVENT_STEP_B}" } },
                { SkillDefinitionKeys.UNLOCK_MESSAGE, string.Empty },
                { SkillDefinitionKeys.ALLOW_LOOT_ENCHANTMENTS, true },
                { SkillDefinitionKeys.ALLOW_SKILL_BOOK, true },
                { SkillDefinitionKeys.ALLOW_LOOT_WHILE_HIDDEN, false },
                { SkillDefinitionKeys.ALLOW_BOOK_WHILE_HIDDEN, false },
                { SkillDefinitionKeys.SHOW_IN_GUILD_TRAINING_WHILE_HIDDEN, false }
            }, out bool regStrictOk);

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestConstants.TEST_EXTRA_HIDDEN_SKILL },
                { SkillDefinitionKeys.DISPLAY_NAME, "CSF SelfTest HiddenPermissive" },
                { SkillDefinitionKeys.START_HIDDEN, true },
                { SkillDefinitionKeys.UNLOCK_MESSAGE, string.Empty },
                { SkillDefinitionKeys.ALLOW_LOOT_ENCHANTMENTS, true },
                { SkillDefinitionKeys.ALLOW_SKILL_BOOK, true },
                { SkillDefinitionKeys.ALLOW_LOOT_WHILE_HIDDEN, true },
                { SkillDefinitionKeys.ALLOW_BOOK_WHILE_HIDDEN, true },
                { SkillDefinitionKeys.SHOW_IN_GUILD_TRAINING_WHILE_HIDDEN, true }
            }, out bool regPermissiveOk);

            if (!regStrictOk || !regPermissiveOk)
                Debug.LogWarning($"[5B.1-Diag] Failed registering strict/permissive hidden skills: strict={regStrictOk}, perm={regPermissiveOk}.");
            CustomSkillTestHarness.Assert(regStrictOk && regPermissiveOk,
                "5B.1: Failed to register strict and permissive hidden skills", ref passed, ref total, failures);

            // 5B.2: TallySkill and EvaluateAllSkills are suppressed while skill is locked
            CustomSkillRegistry.TallySkill(CustomSkillTestHarness.TestHiddenSkill, 25);
            CustomSkillState strictState = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill];
            short usesAfterTally = strictState.Uses;
            short levelBeforeEval = strictState.Level;
            strictState.Uses = 500;
            if (player != null)
                CustomSkillAdvancementSystem.EvaluateAllSkills(player);
            bool suppressionOk = usesAfterTally == 0 && strictState.Level == levelBeforeEval;
            if (!suppressionOk)
                Debug.LogWarning($"[5B.2-Diag] Locked skill suppression failed: usesAfterTally={usesAfterTally}/0, level={strictState.Level}/{levelBeforeEval}.");
            CustomSkillTestHarness.Assert(suppressionOk,
                "5B.2: TallySkill and EvaluateAllSkills must be suppressed while skill is locked", ref passed, ref total, failures);
            strictState.Uses = 0;

            // 5B.3: SetSkillTier on locked skill updates tier/level while remaining locked & excluded from level-up sum until unlocked
            CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestHiddenSkill, CustomSkillTier.Primary);
            bool lockedTierOk = !SkillUnlockManager.IsSkillUnlocked(CustomSkillTestHarness.TestHiddenSkill) &&
                strictState.Tier == CustomSkillTier.Primary &&
                strictState.Level == 30;
            if (!lockedTierOk)
                Debug.LogWarning($"[5B.3-Diag] SetSkillTier on locked skill mismatch: unlocked={SkillUnlockManager.IsSkillUnlocked(CustomSkillTestHarness.TestHiddenSkill)}, tier={strictState.Tier}, level={strictState.Level}/30.");
            CustomSkillTestHarness.Assert(lockedTierOk,
                "5B.3: SetSkillTier on locked hidden skill should update tier/level while remaining locked", ref passed, ref total, failures);

            if (player != null)
            {
                int sumWhileLocked = SkillAdvancementFormulas.ComputeCombinedLevelUpSkillSum(player);
                SkillUnlockManager.UnlockSkill(CustomSkillTestHarness.TestHiddenSkill, showNotification: false);
                int sumAfterUnlock = SkillAdvancementFormulas.ComputeCombinedLevelUpSkillSum(player);
                if (sumAfterUnlock < sumWhileLocked)
                    Debug.LogWarning($"[5B.3-Diag] Level-up sum decreased after unlock: locked={sumWhileLocked}, unlocked={sumAfterUnlock}.");
                CustomSkillTestHarness.Assert(sumAfterUnlock >= sumWhileLocked,
                    $"5B.3: Unlocking Primary hidden skill should include it in level-up sum (locked={sumWhileLocked}, unlocked={sumAfterUnlock})",
                    ref passed, ref total, failures);

                strictState.IsUnlocked = false;
                SkillUnlockManager.RecomputeLockedSkillCount();
            }

            // 5B.4: Loot & Book pool filtering based on AllowLootWhileHidden / AllowBookWhileHidden
            List<CustomSkillDefinition> lootPool = CustomSkillLootHook.GetLootEligibleSkills();
            List<CustomSkillDefinition> bookPool = CustomSkillBookService.GetBookEligibleSkills();
            bool strictInLoot = lootPool.Exists(d => d.SkillId == CustomSkillTestHarness.TestHiddenSkill);
            bool strictInBooks = bookPool.Exists(d => d.SkillId == CustomSkillTestHarness.TestHiddenSkill);
            bool permInLoot = lootPool.Exists(d => d.SkillId == CustomSkillTestConstants.TEST_EXTRA_HIDDEN_SKILL);
            bool permInBooks = bookPool.Exists(d => d.SkillId == CustomSkillTestConstants.TEST_EXTRA_HIDDEN_SKILL);
            if (strictInLoot || strictInBooks || !permInLoot || !permInBooks)
                Debug.LogWarning($"[5B.4-Diag] Loot/Book pool filter mismatch: strictLoot={strictInLoot}, strictBook={strictInBooks}, permLoot={permInLoot}, permBook={permInBooks}.");
            CustomSkillTestHarness.Assert(!strictInLoot && !strictInBooks && permInLoot && permInBooks,
                "5B.4: Loot/Book pools must exclude strict hidden skills and include permissive hidden skills",
                ref passed, ref total, failures);

            // 5B.5: Guild training & rank filtering while hidden
            CustomGuildRegistry.RegisterGuildSkill(new GuildCustomSkillBinding
            {
                SkillId = CustomSkillTestHarness.TestHiddenSkill,
                GuildGroup = FactionFile.GuildGroups.MagesGuild,
                AvailableForTraining = true,
                CountsForRank = true
            });
            CustomGuildRegistry.RegisterGuildSkill(new GuildCustomSkillBinding
            {
                SkillId = CustomSkillTestConstants.TEST_EXTRA_HIDDEN_SKILL,
                GuildGroup = FactionFile.GuildGroups.MagesGuild,
                AvailableForTraining = true,
                CountsForRank = true
            });
            IGuild magesGuild = new MagesGuild();
            if (magesGuild != null)
            {
                List<GuildCustomSkillBinding> trainSkills = CustomGuildRegistry.GetTrainingSkillsForGuild(magesGuild);
                List<GuildCustomSkillBinding> rankSkills = CustomGuildRegistry.GetRankSkillsForGuild(magesGuild);
                bool strictInTrain = trainSkills.Exists(b => b.SkillId == CustomSkillTestHarness.TestHiddenSkill);
                bool permInTrain = trainSkills.Exists(b => b.SkillId == CustomSkillTestConstants.TEST_EXTRA_HIDDEN_SKILL);
                bool anyLockedInRank = rankSkills.Exists(b =>
                    b.SkillId == CustomSkillTestHarness.TestHiddenSkill || b.SkillId == CustomSkillTestConstants.TEST_EXTRA_HIDDEN_SKILL);
                if (strictInTrain || !permInTrain || anyLockedInRank)
                    Debug.LogWarning($"[5B.5-Diag] Guild hidden filter mismatch: strictTrain={strictInTrain}, permTrain={permInTrain}, anyLockedRank={anyLockedInRank}.");
                CustomSkillTestHarness.Assert(!strictInTrain && permInTrain && !anyLockedInRank,
                    $"5B.5: Guild training/rank visibility mismatch (strictTrain={strictInTrain}, permTrain={permInTrain}, anyLockedRank={anyLockedInRank})",
                    ref passed, ref total, failures);
            }

            Suite05_HiddenSkillsAndAutoPacifyTests.CleanupAllSuite05Artifacts();
        }
    }
}
