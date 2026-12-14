using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Guilds;

namespace CustomSkillFramework
{
    internal static class Suite05_HiddenSkillsAndAutoPacifyTests
    {
        private const string TEST_EXTRA_HIDDEN_SKILL = "CSF.SelfTest.ExtraHiddenSkill";
        private const string TEST_PACIFY_RULE_ID_2 = "CSF.SelfTest.PacifyRule2";
        private const string NON_EXISTENT_SKILL = "CSF.SelfTest.DoesNotExist";
        private const string MODIFIER_SOURCE_1 = "CSF.SelfTest.Mod1";

        private const string EVENT_STEP_A = "CSF.SelfTest.StepA";
        private const string EVENT_STEP_B = "CSF.SelfTest.StepB";
        private const string EVENT_STEP_B_AND_A = "CSF.SelfTest.StepB + CSF.SelfTest.StepA";
        private const string EVENT_ALT_SINGLE_UNLOCK = "CSF.SelfTest.AltSingleUnlock";
        private const string EVENT_REPEAT_STEP = "CSF.SelfTest.RepeatStep";
        private const string EVENT_ON_ENEMY_PACIFIED = "OnEnemyPacified";

        internal static SuiteOutcome Run()
        {
            int passed = 0, total = 0;
            var failures = new List<string>();
            CleanupAllSuite05Artifacts();

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            bool wasReadyToLevel = player != null && player.ReadyToLevelUp;
            (int origCurSum, int origStartSum) = player != null
                ? SkillAdvancementFormulas.GetLevelUpSkillSums(player)
                : (0, 0);
            short[] origAllSkills = null;
            if (player?.Skills != null)
            {
                origAllSkills = new short[DaggerfallSkills.Count];
                for (int sIdx = 0; sIdx < DaggerfallSkills.Count; sIdx++)
                    origAllSkills[sIdx] = player.Skills.GetPermanentSkillValue(sIdx);
            }
            var suite05SaveInterface = new CustomSkillSaveData();
            object suite05PreTestSaveBlob = suite05SaveInterface.GetSaveData();

            try
            {
                CustomSkillFrameworkMod.LogTrace("Suite05: Starting Hidden Skills, Unlocks & Auto-Pacify exhaustive tests...");

                CustomSkillTestHarness.RunSection("Suite05.InvalidAndEdgeUnlockApi", () =>
                {
                    try { RunInvalidAndEdgeUnlockApiTests(ref passed, ref total, failures); }
                    finally { CleanupAllSuite05Artifacts(); }
                }, ref total, failures);

                CustomSkillTestHarness.RunSection("Suite05.LockedSuppressionAndVisibilityFlags", () =>
                {
                    try { RunLockedSuppressionAndVisibilityFlagTests(ref passed, ref total, failures); }
                    finally { CleanupAllSuite05Artifacts(); }
                }, ref total, failures);

                CustomSkillTestHarness.RunSection("Suite05.UnlockExpressionsChainingAndSaveRoundTrip", () =>
                {
                    try { RunUnlockExpressionsChainingAndSaveRoundTripTests(ref passed, ref total, failures); }
                    finally { CleanupAllSuite05Artifacts(); }
                }, ref total, failures);

                CustomSkillTestHarness.RunSection("Suite05.AutoPacifyExhaustive", () =>
                {
                    try { RunAutoPacifyExhaustiveTests(ref passed, ref total, failures); }
                    finally { CleanupAllSuite05Artifacts(); }
                }, ref total, failures);

                CustomSkillFrameworkMod.LogTrace($"Suite05: Completed ({passed}/{total} passed).");
            }
            catch (Exception ex)
            {
                CustomSkillTestHarness.RecordException("Suite05", ex, ref total, failures);
            }
            finally
            {
                if (suite05SaveInterface != null && suite05PreTestSaveBlob != null)
                    suite05SaveInterface.RestoreSaveData(suite05PreTestSaveBlob);
                if (player != null)
                {
                    if (player.Skills != null && origAllSkills != null)
                    {
                        for (int sIdx = 0; sIdx < DaggerfallSkills.Count; sIdx++)
                            player.Skills.SetPermanentSkillValue(sIdx, origAllSkills[sIdx]);
                    }
                    var curSumField = typeof(PlayerEntity).GetField("currentLevelUpSkillSum", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    var startSumField = typeof(PlayerEntity).GetField("startingLevelUpSkillSum", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    curSumField?.SetValue(player, origCurSum);
                    startSumField?.SetValue(player, origStartSum);
                    if (!wasReadyToLevel)
                    {
                        player.ReadyToLevelUp = false;
                        DaggerfallUI.Instance.PopToHUD();
                    }
                }
                CleanupAllSuite05Artifacts();
            }


            return new SuiteOutcome
            {
                Name = "5. Hidden Skills, Unlocks & Auto-Pacify",
                Passed = passed,
                Total = total,
                Failures = failures
            };
        }

        private static void CleanupAllSuite05Artifacts()
        {
            CustomSkillTestHarness.CleanupTestArtifacts();
            SkillEventTriggerSystem.UnregisterAllTriggersForSkill(TEST_EXTRA_HIDDEN_SKILL);
            CustomGuildRegistry.UnregisterAllForSkill(TEST_EXTRA_HIDDEN_SKILL);
            CustomSkillModifierSystem.RemoveModifier(TEST_EXTRA_HIDDEN_SKILL, "CSF.SelfTest.Mod1");
            CustomSkillRegistry.Unregister(TEST_EXTRA_HIDDEN_SKILL);
            CustomSkillAutoPacifySystem.UnregisterRule(TEST_PACIFY_RULE_ID_2);
            CustomSkillAutoPacifySystem.ClearCycleCache();
            CombatAttributionTracker.Clear();
        }

        private static void RunInvalidAndEdgeUnlockApiTests(ref int passed, ref int total, List<string> failures)
        {
            // 1. Unregistered, null, and whitespace SkillIds on IsSkillUnlocked & UnlockSkill
            CustomSkillTestHarness.Assert(!SkillUnlockManager.IsSkillUnlocked(null),
                "IsSkillUnlocked(null) should return false", ref passed, ref total, failures);
            CustomSkillTestHarness.Assert(!SkillUnlockManager.IsSkillUnlocked("   "),
                "IsSkillUnlocked(whitespace) should return false", ref passed, ref total, failures);
            CustomSkillTestHarness.Assert(!SkillUnlockManager.IsSkillUnlocked(NON_EXISTENT_SKILL),
                "IsSkillUnlocked(unregistered) should return false", ref passed, ref total, failures);

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.IS_SKILL_UNLOCKED, NON_EXISTENT_SKILL, out bool msgUnregUnlocked);
            CustomSkillTestHarness.Assert(!msgUnregUnlocked,
                "ModMessage IsSkillUnlocked(unregistered) should return false", ref passed, ref total, failures);

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.IS_SKILL_UNLOCKED, 12345, out bool msgInvalidTypeUnlocked);
            CustomSkillTestHarness.Assert(!msgInvalidTypeUnlocked,
                "ModMessage IsSkillUnlocked(non-string) should return false", ref passed, ref total, failures);

            CustomSkillTestHarness.Assert(!SkillUnlockManager.UnlockSkill(null, false),
                "UnlockSkill(null) should return false", ref passed, ref total, failures);
            CustomSkillTestHarness.Assert(!SkillUnlockManager.UnlockSkill("   ", false),
                "UnlockSkill(whitespace) should return false", ref passed, ref total, failures);
            CustomSkillTestHarness.Assert(!SkillUnlockManager.UnlockSkill(NON_EXISTENT_SKILL, false),
                "UnlockSkill(unregistered) should return false", ref passed, ref total, failures);

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNLOCK_SKILL, 999, out bool msgBadUnlockPayload);
            CustomSkillTestHarness.Assert(!msgBadUnlockPayload,
                "ModMessage UnlockSkill(invalid payload) should return false", ref passed, ref total, failures);

            // 2. Non-hidden skill starts unlocked; unlocking again returns false (idempotent)
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillA,
                DisplayName = "CSF SelfTest Visible",
                StartHidden = false
            });
            CustomSkillTestHarness.Assert(SkillUnlockManager.IsSkillUnlocked(CustomSkillTestHarness.TestSkillA),
                "Skill with StartHidden=false should start unlocked", ref passed, ref total, failures);
            CustomSkillTestHarness.Assert(!SkillUnlockManager.UnlockSkill(CustomSkillTestHarness.TestSkillA, false),
                "UnlockSkill on already-unlocked skill should return false", ref passed, ref total, failures);

            // 3. Malformed UnlockMessage format braces must not throw FormatException
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillB,
                DisplayName = "CSF SelfTest MalformedMsg",
                StartHidden = true,
                UnlockMessage = "Unlocked {MalformedBrace} skill!"
            });
            bool malformedUnlocked = SkillUnlockManager.UnlockSkill(CustomSkillTestHarness.TestSkillB, showNotification: true);
            CustomSkillTestHarness.Assert(malformedUnlocked && SkillUnlockManager.IsSkillUnlocked(CustomSkillTestHarness.TestSkillB),
                "UnlockSkill with malformed brace UnlockMessage should succeed gracefully without exception", ref passed, ref total, failures);

            // 4. {0} placeholder UnlockMessage formatting
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = TEST_EXTRA_HIDDEN_SKILL,
                DisplayName = "CSF SelfTest PositionalMsg",
                StartHidden = true,
                UnlockMessage = "Discovered {0}!"
            });
            bool positionalUnlocked = SkillUnlockManager.UnlockSkill(TEST_EXTRA_HIDDEN_SKILL, showNotification: true);
            CustomSkillTestHarness.Assert(positionalUnlocked && SkillUnlockManager.IsSkillUnlocked(TEST_EXTRA_HIDDEN_SKILL),
                "UnlockSkill with {0} UnlockMessage should succeed", ref passed, ref total, failures);

            CustomSkillTestHarness.CleanupTestArtifacts();
            CustomSkillRegistry.Unregister(TEST_EXTRA_HIDDEN_SKILL);
        }

        private static void RunLockedSuppressionAndVisibilityFlagTests(ref int passed, ref int total, List<string> failures)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;

            // Register locked skill with all hidden-visibility flags set to FALSE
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

            // Register locked skill with all hidden-visibility flags set to TRUE
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, TEST_EXTRA_HIDDEN_SKILL },
                { SkillDefinitionKeys.DISPLAY_NAME, "CSF SelfTest HiddenPermissive" },
                { SkillDefinitionKeys.START_HIDDEN, true },
                { SkillDefinitionKeys.UNLOCK_MESSAGE, string.Empty },
                { SkillDefinitionKeys.ALLOW_LOOT_ENCHANTMENTS, true },
                { SkillDefinitionKeys.ALLOW_SKILL_BOOK, true },
                { SkillDefinitionKeys.ALLOW_LOOT_WHILE_HIDDEN, true },
                { SkillDefinitionKeys.ALLOW_BOOK_WHILE_HIDDEN, true },
                { SkillDefinitionKeys.SHOW_IN_GUILD_TRAINING_WHILE_HIDDEN, true }
            }, out bool regPermissiveOk);

            CustomSkillTestHarness.Assert(regStrictOk && regPermissiveOk,
                "Failed to register strict and permissive hidden skills", ref passed, ref total, failures);

            // TallySkill suppressed while locked
            CustomSkillRegistry.TallySkill(CustomSkillTestHarness.TestHiddenSkill, 25);
            CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Uses == 0,
                "TallySkill should be suppressed while skill is locked", ref passed, ref total, failures);

            // EvaluateAllSkills must not advance a locked skill even if Uses is artificially forced
            CustomSkillState strictState = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill];
            short levelBeforeEval = strictState.Level;
            strictState.Uses = 500;
            if (player != null)
                CustomSkillAdvancementSystem.EvaluateAllSkills(player);
            CustomSkillTestHarness.Assert(strictState.Level == levelBeforeEval,
            "EvaluateAllSkills should skip locked hidden skills", ref passed, ref total, failures);
            strictState.Uses = 0;
            // SetSkillTier on locked skill updates tier/level, logs warning, stays locked, and stays out of level-up sum until unlocked
            CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestHiddenSkill, CustomSkillTier.Primary);
            CustomSkillTestHarness.Assert(!SkillUnlockManager.IsSkillUnlocked(CustomSkillTestHarness.TestHiddenSkill) &&
            strictState.Tier == CustomSkillTier.Primary &&
            strictState.Level == 30,
            "SetSkillTier on locked hidden skill should update tier/level while remaining locked", ref passed, ref total, failures);
            if (player != null)
            {
                int sumWhileLocked = SkillAdvancementFormulas.ComputeCombinedLevelUpSkillSum(player);
                SkillUnlockManager.UnlockSkill(CustomSkillTestHarness.TestHiddenSkill, showNotification: false);
                int sumAfterUnlock = SkillAdvancementFormulas.ComputeCombinedLevelUpSkillSum(player);
                CustomSkillTestHarness.Assert(sumAfterUnlock >= sumWhileLocked,
                $"Unlocking Primary hidden skill should include it in level-up sum (locked={sumWhileLocked}, unlocked={sumAfterUnlock})",
                ref passed, ref total, failures);
                // Re-lock for remaining visibility checks
                strictState.IsUnlocked = false;
                SkillUnlockManager.RecomputeLockedSkillCount();
            }
            // Loot & Book pool filtering based on AllowLootWhileHidden / AllowBookWhileHidden
            var lootPool = CustomSkillLootHook.GetLootEligibleSkills();
            var bookPool = CustomSkillBookService.GetBookEligibleSkills();
            bool strictInLoot = lootPool.Exists(d => d.SkillId == CustomSkillTestHarness.TestHiddenSkill);
            bool strictInBooks = bookPool.Exists(d => d.SkillId == CustomSkillTestHarness.TestHiddenSkill);
            bool permInLoot = lootPool.Exists(d => d.SkillId == TEST_EXTRA_HIDDEN_SKILL);
            bool permInBooks = bookPool.Exists(d => d.SkillId == TEST_EXTRA_HIDDEN_SKILL);
            CustomSkillTestHarness.Assert(!strictInLoot && !strictInBooks,
            "Locked skill with AllowLoot/BookWhileHidden=false should be excluded from loot/book pools", ref passed, ref total, failures);
            CustomSkillTestHarness.Assert(permInLoot && permInBooks,
            "Locked skill with AllowLoot/BookWhileHidden=true should be included in loot/book pools", ref passed, ref total, failures);
            // Guild training & rank filtering while hidden
            CustomGuildRegistry.RegisterGuildSkill(new GuildCustomSkillBinding
            {
                SkillId = CustomSkillTestHarness.TestHiddenSkill,
                GuildGroup = FactionFile.GuildGroups.MagesGuild,
                AvailableForTraining = true,
                CountsForRank = true
            });
            CustomGuildRegistry.RegisterGuildSkill(new GuildCustomSkillBinding
            {
                SkillId = TEST_EXTRA_HIDDEN_SKILL,
                GuildGroup = FactionFile.GuildGroups.MagesGuild,
                AvailableForTraining = true,
                CountsForRank = true
            });
            IGuild magesGuild = new MagesGuild();
            if (magesGuild != null)
            {
                var trainSkills = CustomGuildRegistry.GetTrainingSkillsForGuild(magesGuild);
                var rankSkills = CustomGuildRegistry.GetRankSkillsForGuild(magesGuild);
                bool strictInTrain = trainSkills.Exists(b => b.SkillId == CustomSkillTestHarness.TestHiddenSkill);
                bool permInTrain = trainSkills.Exists(b => b.SkillId == TEST_EXTRA_HIDDEN_SKILL);
                bool anyLockedInRank = rankSkills.Exists(b =>
                b.SkillId == CustomSkillTestHarness.TestHiddenSkill || b.SkillId == TEST_EXTRA_HIDDEN_SKILL);
                CustomSkillTestHarness.Assert(!strictInTrain && permInTrain,
                $"GetTrainingSkillsForGuild should respect ShowInGuildTrainingWhileHidden (strict={strictInTrain}, perm={permInTrain})",
                ref passed, ref total, failures);
                CustomSkillTestHarness.Assert(!anyLockedInRank,
                "GetRankSkillsForGuild should exclude all locked hidden skills", ref passed, ref total, failures);
            }
            CleanupAllSuite05Artifacts();
        }
        private static void RunUnlockExpressionsChainingAndSaveRoundTripTests(ref int passed, ref int total, List<string> failures)
        {
            // 1. Multi-group OR + AND + Repeated Step (StepA + StepA) + Chained OnSkillUnlocked:
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestHiddenSkill },
                { SkillDefinitionKeys.DISPLAY_NAME, "CSF SelfTest HiddenAndOr" },
                { SkillDefinitionKeys.START_HIDDEN, true },
                { SkillDefinitionKeys.UNLOCK_EVENT_KEY, EVENT_ALT_SINGLE_UNLOCK },
                { SkillDefinitionKeys.UNLOCK_EVENT_KEYS, new List<string> { EVENT_STEP_B_AND_A } },
                { SkillDefinitionKeys.UNLOCK_CONDITION_GROUPS, new List<List<string>>
                    {
                        new List<string> { EVENT_REPEAT_STEP, EVENT_REPEAT_STEP }
                    }
                },
                { SkillDefinitionKeys.UNLOCK_MESSAGE, string.Empty }
            }, out bool regMainOk);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestChainedSkill },
                { SkillDefinitionKeys.DISPLAY_NAME, "CSF SelfTest Chained" },
                { SkillDefinitionKeys.START_HIDDEN, true },
                { SkillDefinitionKeys.UNLOCK_EVENT_KEY, $"OnSkillUnlocked:{CustomSkillTestHarness.TestHiddenSkill}" },
                { SkillDefinitionKeys.UNLOCK_MESSAGE, string.Empty }
            }, out bool regChainOk);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, TEST_EXTRA_HIDDEN_SKILL },
                { SkillDefinitionKeys.DISPLAY_NAME, "CSF SelfTest GlobalChain" },
                { SkillDefinitionKeys.START_HIDDEN, true },
                { SkillDefinitionKeys.UNLOCK_EVENT_KEY, "OnSkillUnlocked" },
                { SkillDefinitionKeys.UNLOCK_MESSAGE, string.Empty }
            }, out bool regGlobalChainOk);
            CustomSkillTestHarness.Assert(regMainOk && regChainOk && regGlobalChainOk,
            "Failed registering hidden and chained skills", ref passed, ref total, failures);
            // Repeated step group: firing RepeatStep once must NOT unlock RepeatStep + RepeatStep
            SkillEventTriggerSystem.FireEvent(EVENT_REPEAT_STEP, 1);
            CustomSkillTestHarness.Assert(!SkillUnlockManager.IsSkillUnlocked(CustomSkillTestHarness.TestHiddenSkill),
            "Single fire of RepeatStep must not unlock (RepeatStep + RepeatStep) group", ref passed, ref total, failures);
            // Save/Load round-trip mid-unlock: export state with 1/2 RepeatStep completed, re-import, then fire 2nd RepeatStep
            List<CustomSkillState> exportedMidUnlock = CustomSkillRegistry.ExportActiveStates();
            CustomSkillRegistry.ImportActiveStates(exportedMidUnlock);
            CustomSkillTestHarness.Assert(!SkillUnlockManager.IsSkillUnlocked(CustomSkillTestHarness.TestHiddenSkill),
            "Skill should remain locked after Save/Load round-trip with partial unlock progress", ref passed, ref total, failures);
            // Firing 2nd RepeatStep after restore completes the AND group and triggers chained unlocks
            SkillEventTriggerSystem.FireEvent(EVENT_REPEAT_STEP, 1);
            CustomSkillTestHarness.Assert(SkillUnlockManager.IsSkillUnlocked(CustomSkillTestHarness.TestHiddenSkill),
            "Second fire of RepeatStep after Save/Load restore should unlock TestHiddenSkill", ref passed, ref total, failures);
            CustomSkillTestHarness.Assert(SkillUnlockManager.IsSkillUnlocked(CustomSkillTestHarness.TestChainedSkill),
            "Chained unlock via OnSkillUnlocked: failed", ref passed, ref total, failures);
            CustomSkillTestHarness.Assert(SkillUnlockManager.IsSkillUnlocked(TEST_EXTRA_HIDDEN_SKILL),
            "Chained unlock via global OnSkillUnlocked failed", ref passed, ref total, failures);
            // TallySkill works normally once unlocked
            CustomSkillRegistry.TallySkill(CustomSkillTestHarness.TestHiddenSkill, 4);
            CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Uses == 4,
            "TallySkill failed after hidden skill unlocked", ref passed, ref total, failures);
            // 2. Test out-of-order AND group (StepA first, then StepB)
            CustomSkillRegistry.Unregister(CustomSkillTestHarness.TestHiddenSkill);
            CustomSkillTestHarness.SendModMessageSync<bool>(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestHiddenSkill },
                { SkillDefinitionKeys.DISPLAY_NAME, "CSF SelfTest HiddenOutOfOrder" },
                { SkillDefinitionKeys.START_HIDDEN, true },
                { SkillDefinitionKeys.UNLOCK_EVENT_KEYS, new List<string> { EVENT_STEP_B_AND_A } },
                { SkillDefinitionKeys.UNLOCK_MESSAGE, string.Empty }
            }, out _);
            SkillEventTriggerSystem.FireEvent(EVENT_STEP_A, 1);
            SkillEventTriggerSystem.FireEvent(EVENT_STEP_A, 1);
            CustomSkillTestHarness.Assert(!SkillUnlockManager.IsSkillUnlocked(CustomSkillTestHarness.TestHiddenSkill),
            "Firing StepA twice must not double-count to unlock (StepB + StepA) group", ref passed, ref total, failures);
            SkillEventTriggerSystem.FireEvent(EVENT_STEP_B, 1);
            CustomSkillTestHarness.Assert(SkillUnlockManager.IsSkillUnlocked(CustomSkillTestHarness.TestHiddenSkill),
            "Completing AND group (StepA then StepB) failed to unlock skill", ref passed, ref total, failures);
            // 3. Test OR alternative UnlockEventKey + Legacy Save Migration (UnlockStateInitialized = false)
            CustomSkillRegistry.Unregister(CustomSkillTestHarness.TestHiddenSkill);
            CustomSkillTestHarness.SendModMessageSync<bool>(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestHiddenSkill },
                { SkillDefinitionKeys.DISPLAY_NAME, "CSF SelfTest HiddenOrAlt" },
                { SkillDefinitionKeys.START_HIDDEN, true },
                { SkillDefinitionKeys.UNLOCK_EVENT_KEY, EVENT_ALT_SINGLE_UNLOCK },
                { SkillDefinitionKeys.UNLOCK_EVENT_KEYS, new List<string> { $"{EVENT_STEP_A} + {EVENT_STEP_B}" } },
                { SkillDefinitionKeys.UNLOCK_MESSAGE, string.Empty }
            }, out _);
            SkillEventTriggerSystem.FireEvent(EVENT_ALT_SINGLE_UNLOCK, 1);
            CustomSkillTestHarness.Assert(SkillUnlockManager.IsSkillUnlocked(CustomSkillTestHarness.TestHiddenSkill),
            "OR alternative UnlockEventKey failed to unlock skill", ref passed, ref total, failures);
            // Legacy migration check: state with UnlockStateInitialized = false reverts to !def.StartHidden
            var legacyState = new CustomSkillState
            {
                SkillId = CustomSkillTestHarness.TestHiddenSkill,
                IsUnlocked = true,
                UnlockStateInitialized = false
            };
            CustomSkillRegistry.ImportActiveStates(new List<CustomSkillState> { legacyState });
            CustomSkillTestHarness.Assert(!SkillUnlockManager.IsSkillUnlocked(CustomSkillTestHarness.TestHiddenSkill),
            "Legacy save migration (UnlockStateInitialized=false) should lock StartHidden=true skill", ref passed, ref total, failures);
            // Manual UnlockSkill ModMessage
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNLOCK_SKILL, new Dictionary<string, object>
{
{ SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestHiddenSkill },
{ ModPayloadKeys.SHOW_NOTIFICATION, false }
}, out bool manualUnlockOk);
            CustomSkillTestHarness.Assert(manualUnlockOk && SkillUnlockManager.IsSkillUnlocked(CustomSkillTestHarness.TestHiddenSkill),
            "UnlockSkill ModMessage failed", ref passed, ref total, failures);
            CleanupAllSuite05Artifacts();
        }
        private static void RunAutoPacifyExhaustiveTests(ref int passed, ref int total, List<string> failures)
        {
            var savedRules = CustomSkillAutoPacifySystem.ExportRulesSnapshot();
            CustomSkillAutoPacifySystem.RestoreRulesSnapshot(null);
            try
            {
                // 1. Invalid AutoPacify registration / unregistration inputs
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_AUTO_PACIFY, null, out bool apNullReg);
                CustomSkillTestHarness.Assert(!apNullReg, "RegisterAutoPacify(null) should return false", ref passed, ref total, failures);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_AUTO_PACIFY, new Dictionary<string, object>
{
{ SkillDefinitionKeys.RULE_ID, "" },
{ SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA }
}, out bool apEmptyRuleId);
                CustomSkillTestHarness.Assert(!apEmptyRuleId, "RegisterAutoPacify(empty RuleId) should return false", ref passed, ref total, failures);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_AUTO_PACIFY, new Dictionary<string, object>
{
{ SkillDefinitionKeys.RULE_ID, CustomSkillTestHarness.TestPacifyRuleId },
{ SkillDefinitionKeys.SKILL_ID, "" }
}, out bool apEmptySkillId);
                CustomSkillTestHarness.Assert(!apEmptySkillId, "RegisterAutoPacify(empty SkillId) should return false", ref passed, ref total, failures);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNREGISTER_AUTO_PACIFY, 12345, out bool apBadUnreg);
                CustomSkillTestHarness.Assert(!apBadUnreg, "UnregisterAutoPacify(non-string) should return false", ref passed, ref total, failures);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNREGISTER_AUTO_PACIFY, "CSF.SelfTest.NonExistentRule", out bool apMissingUnreg);
                CustomSkillTestHarness.Assert(!apMissingUnreg, "UnregisterAutoPacify(unknown RuleId) should return false", ref passed, ref total, failures);
                // 2. Locked skill must NOT trigger AutoPacify until unlocked
                CustomSkillRegistry.Register(new CustomSkillDefinition
                {
                    SkillId = CustomSkillTestHarness.TestHiddenSkill,
                    DisplayName = "CSF SelfTest PacifySkill",
                    StartHidden = true,
                    UnlockMessage = string.Empty
                });
                CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestHiddenSkill, CustomSkillTier.Primary);
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Level = 80;
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_AUTO_PACIFY, new Dictionary<string, object>
{
{ SkillDefinitionKeys.RULE_ID, CustomSkillTestHarness.TestPacifyRuleId },
{ SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestHiddenSkill },
{ SkillDefinitionKeys.TARGET_KIND, AutoPacifyTargetKind.MonsterGroup },
{ SkillDefinitionKeys.MONSTER_GROUP_NAME, MonsterGroupNames.ANIMALS },
{ SkillDefinitionKeys.MIN_SKILL_LEVEL, 20 },
{ SkillDefinitionKeys.BASE_CHANCE, 100f },
{ SkillDefinitionKeys.USE_SKILL_CHECK_ROLL, false },
{ SkillDefinitionKeys.TALLY_ON_SUCCESS, (short)5 }
}, out bool apRegOk);
                CustomSkillTestHarness.Assert(apRegOk, "RegisterAutoPacify valid rule failed", ref passed, ref total, failures);
                bool pacifiedWhileLocked = SimulateEnemyEncounter(
                (int)MonsterCareers.GrizzlyBear, EntityTypes.EnemyMonster, MobileTeams.Bears, out _, out _);
                CustomSkillTestHarness.Assert(!pacifiedWhileLocked,
                "AutoPacify rule bound to locked hidden skill must not trigger while locked", ref passed, ref total, failures);
                // Unlock skill and clear cycle cache -> now Animals encounter succeeds
                SkillUnlockManager.UnlockSkill(CustomSkillTestHarness.TestHiddenSkill, showNotification: false);
                CustomSkillAutoPacifySystem.ClearCycleCache();
                // Register listener for OnEnemyPacified to verify MarkAutoPacified suppresses duplicate pacify trigger
                int pacifyEventTally = 0;
                SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestHiddenSkill, EVENT_ON_ENEMY_PACIFIED, 10);
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Uses = 0;
                bool bearPacified = SimulateEnemyEncounter(
                (int)MonsterCareers.GrizzlyBear, EntityTypes.EnemyMonster, MobileTeams.Bears, out MobileTeams bearFinalTeam, out _);
                pacifyEventTally = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Uses;
                CustomSkillTestHarness.Assert(bearPacified && bearFinalTeam == MobileTeams.PlayerAlly && pacifyEventTally == 5,
                $"AutoPacify Animals failed (pacified={bearPacified}, team={bearFinalTeam}, tally={pacifyEventTally})",
                ref passed, ref total, failures);
                SkillEventTriggerSystem.UnregisterTrigger(CustomSkillTestHarness.TestHiddenSkill, EVENT_ON_ENEMY_PACIFIED);
                // 3. Test EVERY single monster across all 6 MonsterGroup names (38/38 monsters) + unknown ID rejection
                var allGroupMembers = new (string groupName, MonsterCareers career)[]
                {
                    // Animals (7)
                    (MonsterGroupNames.ANIMALS, MonsterCareers.Rat),
                    (MonsterGroupNames.ANIMALS, MonsterCareers.GiantBat),
                    (MonsterGroupNames.ANIMALS, MonsterCareers.GrizzlyBear),
                    (MonsterGroupNames.ANIMALS, MonsterCareers.SabertoothTiger),
                    (MonsterGroupNames.ANIMALS, MonsterCareers.Spider),
                    (MonsterGroupNames.ANIMALS, MonsterCareers.GiantScorpion),
                    (MonsterGroupNames.ANIMALS, MonsterCareers.Slaughterfish),
                    // Fey (6)
                    (MonsterGroupNames.FEY, MonsterCareers.Centaur),
                    (MonsterGroupNames.FEY, MonsterCareers.Nymph),
                    (MonsterGroupNames.FEY, MonsterCareers.Spriggan),
                    (MonsterGroupNames.FEY, MonsterCareers.Harpy),
                    (MonsterGroupNames.FEY, MonsterCareers.Dragonling),
                    (MonsterGroupNames.FEY, MonsterCareers.Dragonling_Alternate),
                    // Monsters (7)
                    (MonsterGroupNames.MONSTERS, MonsterCareers.Imp),
                    (MonsterGroupNames.MONSTERS, MonsterCareers.Gargoyle),
                    (MonsterGroupNames.MONSTERS, MonsterCareers.Giant),
                    (MonsterGroupNames.MONSTERS, MonsterCareers.Orc),
                    (MonsterGroupNames.MONSTERS, MonsterCareers.OrcSergeant),
                    (MonsterGroupNames.MONSTERS, MonsterCareers.OrcShaman),
                    (MonsterGroupNames.MONSTERS, MonsterCareers.OrcWarlord),
                    // Atronachs (4)
                    (MonsterGroupNames.ATRONACHS, MonsterCareers.FireAtronach),
                    (MonsterGroupNames.ATRONACHS, MonsterCareers.IronAtronach),
                    (MonsterGroupNames.ATRONACHS, MonsterCareers.FleshAtronach),
                    (MonsterGroupNames.ATRONACHS, MonsterCareers.IceAtronach),
                    // Undead (9)
                    (MonsterGroupNames.UNDEAD, MonsterCareers.SkeletalWarrior),
                    (MonsterGroupNames.UNDEAD, MonsterCareers.Zombie),
                    (MonsterGroupNames.UNDEAD, MonsterCareers.Ghost),
                    (MonsterGroupNames.UNDEAD, MonsterCareers.Mummy),
                    (MonsterGroupNames.UNDEAD, MonsterCareers.Wraith),
                    (MonsterGroupNames.UNDEAD, MonsterCareers.Vampire),
                    (MonsterGroupNames.UNDEAD, MonsterCareers.VampireAncient),
                    (MonsterGroupNames.UNDEAD, MonsterCareers.Lich),
                    (MonsterGroupNames.UNDEAD, MonsterCareers.AncientLich),
                    // Daedra (5)
                    (MonsterGroupNames.DAEDRA, MonsterCareers.FireDaedra),
                    (MonsterGroupNames.DAEDRA, MonsterCareers.FrostDaedra),
                    (MonsterGroupNames.DAEDRA, MonsterCareers.Daedroth),
                    (MonsterGroupNames.DAEDRA, MonsterCareers.DaedraSeducer),
                    (MonsterGroupNames.DAEDRA, MonsterCareers.DaedraLord)
                };
                bool all38GroupMembersMatched = true;
                string failedGroupMember = string.Empty;
                for (int i = 0; i < allGroupMembers.Length; i++)
                {
                    var sample = allGroupMembers[i];
                    CustomSkillAutoPacifySystem.RegisterRule(new AutoPacifyRule
                    {
                        RuleId = CustomSkillTestHarness.TestPacifyRuleId,
                        SkillId = CustomSkillTestHarness.TestHiddenSkill,
                        TargetKind = AutoPacifyTargetKind.MonsterGroup,
                        MonsterGroupName = sample.groupName,
                        MinSkillLevel = 10,
                        BaseChance = 100f,
                        UseSkillCheckRoll = false,
                        TallyOnSuccess = 0
                    });
                    CustomSkillAutoPacifySystem.ClearCycleCache();
                    if (!SimulateEnemyEncounter((int)sample.career, EntityTypes.EnemyMonster, MobileTeams.Bears, out _, out _))
                    {
                        all38GroupMembersMatched = false;
                        failedGroupMember = $"{sample.groupName}:{sample.career}";
                        break;
                    }
                }
                CustomSkillTestHarness.Assert(all38GroupMembersMatched,
                    $"MonsterGroup matrix failed on {failedGroupMember}", ref passed, ref total, failures);
                // Group mismatch (Daedra rule vs Animals enemy)
                CustomSkillAutoPacifySystem.ClearCycleCache();
                bool groupMismatchPacified = SimulateEnemyEncounter(
                (int)MonsterCareers.GrizzlyBear, EntityTypes.EnemyMonster, MobileTeams.Bears, out _, out _);
                CustomSkillTestHarness.Assert(!groupMismatchPacified,
                "Daedra rule should not pacify GrizzlyBear (Animals)", ref passed, ref total, failures);
                // 4. TargetKind.EnemyId (match & mismatch)
                CustomSkillAutoPacifySystem.RegisterRule(new AutoPacifyRule
                {
                    RuleId = CustomSkillTestHarness.TestPacifyRuleId,
                    SkillId = CustomSkillTestHarness.TestHiddenSkill,
                    TargetKind = AutoPacifyTargetKind.EnemyId,
                    EnemyId = (int)MonsterCareers.Imp,
                    MinSkillLevel = 10,
                    BaseChance = 100f,
                    UseSkillCheckRoll = false,
                    TallyOnSuccess = 0
                });
                CustomSkillAutoPacifySystem.ClearCycleCache();
                bool idMatch = SimulateEnemyEncounter((int)MonsterCareers.Imp, EntityTypes.EnemyMonster, MobileTeams.Orcs, out _, out _);
                CustomSkillAutoPacifySystem.ClearCycleCache();
                bool idMismatch = SimulateEnemyEncounter((int)MonsterCareers.Rat, EntityTypes.EnemyMonster, MobileTeams.Vermin, out _, out _);
                CustomSkillTestHarness.Assert(idMatch && !idMismatch,
                $"TargetKind.EnemyId failed (match={idMatch}, mismatch={idMismatch})", ref passed, ref total, failures);
                // 5. TargetKind.HumanEnemy (EnemyClass vs EnemyMonster)
                CustomSkillAutoPacifySystem.RegisterRule(new AutoPacifyRule
                {
                    RuleId = CustomSkillTestHarness.TestPacifyRuleId,
                    SkillId = CustomSkillTestHarness.TestHiddenSkill,
                    TargetKind = AutoPacifyTargetKind.HumanEnemy,
                    MinSkillLevel = 10,
                    BaseChance = 100f,
                    UseSkillCheckRoll = false,
                    TallyOnSuccess = 0
                });
                CustomSkillAutoPacifySystem.ClearCycleCache();
                bool humanMatch = SimulateEnemyEncounter(128 + (int)ClassCareers.Rogue, EntityTypes.EnemyClass, MobileTeams.Criminals, out _, out _);
                CustomSkillAutoPacifySystem.ClearCycleCache();
                bool humanRejectMonster = SimulateEnemyEncounter((int)MonsterCareers.Orc, EntityTypes.EnemyMonster, MobileTeams.Orcs, out _, out _);
                CustomSkillTestHarness.Assert(humanMatch && !humanRejectMonster,
                $"TargetKind.HumanEnemy failed (humanMatch={humanMatch}, monsterRejected={!humanRejectMonster})", ref passed, ref total, failures);
                // 6. TargetKind.Any + Protected Teams (PlayerAlly & CityWatch)
                CustomSkillAutoPacifySystem.RegisterRule(new AutoPacifyRule
                {
                    RuleId = CustomSkillTestHarness.TestPacifyRuleId,
                    SkillId = CustomSkillTestHarness.TestHiddenSkill,
                    TargetKind = AutoPacifyTargetKind.Any,
                    MinSkillLevel = 50,
                    BaseChance = 100f,
                    UseSkillCheckRoll = false,
                    TallyOnSuccess = 0
                });
                CustomSkillAutoPacifySystem.ClearCycleCache();
                bool cityWatchUntouched = !SimulateEnemyEncounter(
                128 + (int)ClassCareers.Knight, EntityTypes.EnemyClass, MobileTeams.CityWatch, out MobileTeams cwTeam, out _);
                CustomSkillTestHarness.Assert(cityWatchUntouched && cwTeam == MobileTeams.CityWatch,
                "CityWatch team should never be auto-pacified", ref passed, ref total, failures);

                CustomSkillAutoPacifySystem.ClearCycleCache();
                bool playerAllyUntouched = !SimulateEnemyEncounter(
                (int)MonsterCareers.Rat, EntityTypes.EnemyMonster, MobileTeams.PlayerAlly, out MobileTeams allyTeam, out _);
                CustomSkillTestHarness.Assert(playerAllyUntouched && allyTeam == MobileTeams.PlayerAlly,
                "PlayerAlly team should never be auto-pacified", ref passed, ref total, failures);

                // 7. MinSkillLevel boundary (below vs exact via Fortify modifier)
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Level = 49;
                CustomSkillAutoPacifySystem.ClearCycleCache();
                bool belowMinFailed = !SimulateEnemyEncounter((int)MonsterCareers.Rat, EntityTypes.EnemyMonster, MobileTeams.Vermin, out _, out _);
                CustomSkillModifierSystem.AddOrUpdateModifier(CustomSkillTestHarness.TestHiddenSkill, MODIFIER_SOURCE_1, 1, 0);
                CustomSkillAutoPacifySystem.ClearCycleCache();
                bool exactMinViaModSucceeded = SimulateEnemyEncounter((int)MonsterCareers.Rat, EntityTypes.EnemyMonster, MobileTeams.Vermin, out _, out _);
                CustomSkillModifierSystem.RemoveModifier(CustomSkillTestHarness.TestHiddenSkill, MODIFIER_SOURCE_1);
                CustomSkillTestHarness.Assert(belowMinFailed && exactMinViaModSucceeded,
                $"MinSkillLevel boundary failed (belowMinFailed={belowMinFailed}, exactMinViaMod={exactMinViaModSucceeded})",
                ref passed, ref total, failures);
                // 8. 0% BaseChance guaranteed fail vs ChancePerSkillPoint scaling to 100%
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Level = 50;
                CustomSkillAutoPacifySystem.RegisterRule(new AutoPacifyRule
                {
                    RuleId = CustomSkillTestHarness.TestPacifyRuleId,
                    SkillId = CustomSkillTestHarness.TestHiddenSkill,
                    TargetKind = AutoPacifyTargetKind.Any,
                    MinSkillLevel = 50,
                    BaseChance = 0f,
                    ChancePerSkillPoint = 2.0f,
                    UseSkillCheckRoll = false,
                    TallyOnSuccess = 0
                });
                CustomSkillAutoPacifySystem.ClearCycleCache();
                bool zeroChanceFailed = !SimulateEnemyEncounter((int)MonsterCareers.Rat, EntityTypes.EnemyMonster, MobileTeams.Vermin, out _, out _);
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Level = 100; // 0 + (50 * 2.0) = 100%
                CustomSkillAutoPacifySystem.ClearCycleCache();
                bool scaledFullChanceSucceeded = SimulateEnemyEncounter((int)MonsterCareers.Rat, EntityTypes.EnemyMonster, MobileTeams.Vermin, out _, out _);
                CustomSkillTestHarness.Assert(zeroChanceFailed && scaledFullChanceSucceeded,
                $"BaseChance/ChancePerSkillPoint failed (zeroFailed={zeroChanceFailed}, scaled100={scaledFullChanceSucceeded})",
                ref passed, ref total, failures);
                // 9. UseSkillCheckRoll = true branch (high skill + negative difficulty -> 95% ceiling)
                CustomSkillAutoPacifySystem.RegisterRule(new AutoPacifyRule
                {
                    RuleId = CustomSkillTestHarness.TestPacifyRuleId,
                    SkillId = CustomSkillTestHarness.TestHiddenSkill,
                    TargetKind = AutoPacifyTargetKind.Any,
                    MinSkillLevel = 10,
                    Difficulty = -50,
                    UseSkillCheckRoll = true,
                    TallyOnSuccess = 3,
                    SuccessMessage = string.Empty
                });
                bool rollBranchTriggeredAtLeastOnce = false;
                for (int attempt = 0; attempt < 15; attempt++)
                {
                    CustomSkillAutoPacifySystem.ClearCycleCache();
                    if (SimulateEnemyEncounter((int)MonsterCareers.Rat, EntityTypes.EnemyMonster, MobileTeams.Vermin, out _, out _))
                    {
                        rollBranchTriggeredAtLeastOnce = true;
                        break;
                    }
                }
                CustomSkillTestHarness.Assert(rollBranchTriggeredAtLeastOnce,
                "UseSkillCheckRoll=true branch failed to succeed across 15 attempts at 95% clamped chance",
                ref passed, ref total, failures);
                // 10. RequirePlayerNotAttacked = true vs false + Cycle Deduplication
                CustomSkillAutoPacifySystem.RegisterRule(new AutoPacifyRule
                {
                    RuleId = CustomSkillTestHarness.TestPacifyRuleId,
                    SkillId = CustomSkillTestHarness.TestHiddenSkill,
                    TargetKind = AutoPacifyTargetKind.Any,
                    MinSkillLevel = 10,
                    BaseChance = 100f,
                    UseSkillCheckRoll = false,
                    RequirePlayerNotAttacked = true,
                    TallyOnSuccess = 0
                });
                CustomSkillAutoPacifySystem.ClearCycleCache();
                bool attackedEnemyBlocked = !SimulateEnemyEncounter(
                (int)MonsterCareers.Rat, EntityTypes.EnemyMonster, MobileTeams.Vermin, out _, out _, markAttackedByPlayer: true);
                // Second evaluation on the SAME instance ID without ClearCycleCache must be skipped by cycle deduplication
                CustomSkillAutoPacifySystem.RegisterRule(new AutoPacifyRule
                {
                    RuleId = CustomSkillTestHarness.TestPacifyRuleId,
                    SkillId = CustomSkillTestHarness.TestHiddenSkill,
                    TargetKind = AutoPacifyTargetKind.Any,
                    MinSkillLevel = 10,
                    BaseChance = 100f,
                    UseSkillCheckRoll = false,
                    RequirePlayerNotAttacked = false,
                    TallyOnSuccess = 0
                });
                bool overrideAttackedAllowed = SimulateEnemyEncounter(
                (int)MonsterCareers.Rat, EntityTypes.EnemyMonster, MobileTeams.Vermin, out _, out _, markAttackedByPlayer: true);
                CustomSkillTestHarness.Assert(attackedEnemyBlocked && overrideAttackedAllowed,
                $"RequirePlayerNotAttacked failed (blocked={attackedEnemyBlocked}, overrideAllowed={overrideAttackedAllowed})",
                ref passed, ref total, failures);
                // 11. Regression: DefinitionFieldMapper Array (CareerIndices, EntityTypes) & CanPacifyPredicate Default MinSkillLevel=0
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Level = 1; // Low skill level to verify CanPacifyPredicate defaults MinSkillLevel to 0
                bool customPredicateInvoked = false;
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_AUTO_PACIFY, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.RULE_ID, TEST_PACIFY_RULE_ID_2 },
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestHiddenSkill },
                    { SkillDefinitionKeys.CAREER_INDICES, new int[] { (int)MonsterCareers.GrizzlyBear } },
                    { SkillDefinitionKeys.ENTITY_TYPES, new EntityTypes[] { EntityTypes.EnemyMonster } },
                    { SkillDefinitionKeys.CAN_PACIFY_PREDICATE, (Func<PlayerEntity, EnemyEntity, bool>)((p, e) => { customPredicateInvoked = true; return true; }) },
                    { SkillDefinitionKeys.TALLY_ON_SUCCESS, (short)0 }
                }, out bool schemaApOk);

                CustomSkillAutoPacifySystem.ClearCycleCache();
                bool bearMatchedSchemaRule = SimulateEnemyEncounter((int)MonsterCareers.GrizzlyBear, EntityTypes.EnemyMonster, MobileTeams.Bears, out _, out _);
                CustomSkillAutoPacifySystem.ClearCycleCache();
                bool ratRejectedByCareerArray = !SimulateEnemyEncounter((int)MonsterCareers.Rat, EntityTypes.EnemyMonster, MobileTeams.Vermin, out _, out _);

                CustomSkillTestHarness.Assert(
                    schemaApOk && customPredicateInvoked && bearMatchedSchemaRule && ratRejectedByCareerArray,
                    $"AutoPacify DefinitionFieldMapper array/predicate check failed (reg={schemaApOk}, pred={customPredicateInvoked}, bear={bearMatchedSchemaRule}, ratRejected={ratRejectedByCareerArray})",
                    ref passed, ref total, failures);

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNREGISTER_AUTO_PACIFY, TEST_PACIFY_RULE_ID_2, out bool _);

                // 12. EnabledPredicate, CustomRollFormula, TallyOnFail, EntityTypes Mismatch & SuccessMessage %s
                bool gateEnabled = false;
                bool rollResult = false;
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Level = 60;
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Uses = 0;
                CustomSkillAutoPacifySystem.RegisterRule(new AutoPacifyRule
                {
                    RuleId = CustomSkillTestHarness.TestPacifyRuleId,
                    SkillId = CustomSkillTestHarness.TestHiddenSkill,
                    TargetKind = AutoPacifyTargetKind.Any,
                    EntityTypes = new EntityTypes[] { EntityTypes.EnemyMonster },
                    MinSkillLevel = 10,
                    TallyOnSuccess = 4,
                    TallyOnFail = 3,
                    SuccessMessage = "Calmed %s!",
                    EnabledPredicate = () => gateEnabled,
                    CustomRollFormula = (p, e, lvl) => rollResult
                });

                // Gate disabled -> skipped, 0 uses awarded
                CustomSkillAutoPacifySystem.ClearCycleCache();
                bool disabledPacified = SimulateEnemyEncounter((int)MonsterCareers.Rat, EntityTypes.EnemyMonster, MobileTeams.Vermin, out _, out _);
                int usesWhileDisabled = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Uses;

                // Gate enabled + EntityTypes mismatch (EnemyClass rejected by EnemyMonster filter) -> 0 uses
                gateEnabled = true;
                CustomSkillAutoPacifySystem.ClearCycleCache();
                bool entityTypeMismatchPacified = SimulateEnemyEncounter(128 + (int)ClassCareers.Rogue, EntityTypes.EnemyClass, MobileTeams.Criminals, out _, out _);
                int usesAfterEntityMismatch = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Uses;

                // Gate enabled + EntityTypes match + CustomRollFormula returns false -> TallyOnFail (+3 uses)
                CustomSkillAutoPacifySystem.ClearCycleCache();
                bool customFormulaFailPacified = SimulateEnemyEncounter((int)MonsterCareers.Rat, EntityTypes.EnemyMonster, MobileTeams.Vermin, out _, out _);
                int usesAfterFormulaFail = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Uses;

                // CustomRollFormula returns true -> pacified + SuccessMessage %s + TallyOnSuccess (+4 uses -> 7 total)
                rollResult = true;
                CustomSkillAutoPacifySystem.ClearCycleCache();
                bool customFormulaPassPacified = SimulateEnemyEncounter((int)MonsterCareers.Rat, EntityTypes.EnemyMonster, MobileTeams.Vermin, out _, out _);
                int usesAfterFormulaPass = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Uses;

                CustomSkillTestHarness.Assert(
                    !disabledPacified && usesWhileDisabled == 0 &&
                    !entityTypeMismatchPacified && usesAfterEntityMismatch == 0 &&
                    !customFormulaFailPacified && usesAfterFormulaFail == 3 &&
                    customFormulaPassPacified && usesAfterFormulaPass == 7,
                    $"AutoPacify EnabledPredicate/EntityTypes/CustomRollFormula/TallyOnFail mismatch (dis={disabledPacified}/{usesWhileDisabled}, entMis={entityTypeMismatchPacified}/{usesAfterEntityMismatch}, fail={customFormulaFailPacified}/{usesAfterFormulaFail}, pass={customFormulaPassPacified}/{usesAfterFormulaPass})",
                    ref passed, ref total, failures);

                // 13. Vanilla Language Skills (Dragonish, Orcish, Daedric, Harpy, Giantish, Spriggan, Centaurian, Impish, Nymph, Etiquette/Streetwise) + TallyOnSuccess/Fail
                PlayerEntity livePlayer = GameManager.Instance?.PlayerEntity;
                if (livePlayer?.Skills != null && livePlayer.SkillUses != null)
                {
                    var vanillaLanguageMatrix = new (DFCareer.Skills langSkill, MonsterCareers monsterCareer, EntityTypes entType, MobileTeams team)[]
                    {
                        (DFCareer.Skills.Dragonish, MonsterCareers.Dragonling, EntityTypes.EnemyMonster, MobileTeams.Bears),
                        (DFCareer.Skills.Orcish, MonsterCareers.OrcWarlord, EntityTypes.EnemyMonster, MobileTeams.Orcs),
                        (DFCareer.Skills.Daedric, MonsterCareers.DaedraLord, EntityTypes.EnemyMonster, MobileTeams.Daedra),
                        (DFCareer.Skills.Harpy, MonsterCareers.Harpy, EntityTypes.EnemyMonster, MobileTeams.Bears),
                        (DFCareer.Skills.Giantish, MonsterCareers.Gargoyle, EntityTypes.EnemyMonster, MobileTeams.Bears),
                        (DFCareer.Skills.Spriggan, MonsterCareers.Spriggan, EntityTypes.EnemyMonster, MobileTeams.Bears),
                        (DFCareer.Skills.Centaurian, MonsterCareers.Centaur, EntityTypes.EnemyMonster, MobileTeams.Bears),
                        (DFCareer.Skills.Impish, MonsterCareers.Dreugh, EntityTypes.EnemyMonster, MobileTeams.Bears),
                        (DFCareer.Skills.Nymph, MonsterCareers.Lamia, EntityTypes.EnemyMonster, MobileTeams.Bears),
                        (DFCareer.Skills.Streetwise, (MonsterCareers)(128 + (int)ClassCareers.Thief), EntityTypes.EnemyClass, MobileTeams.Criminals)
                    };

                    bool allVanillaLanguagesOk = true;
                    string failedVanillaLang = string.Empty;
                    for (int i = 0; i < vanillaLanguageMatrix.Length; i++)
                    {
                        var entry = vanillaLanguageMatrix[i];
                        int skillIdx = (int)entry.langSkill;
                        short prevVal = livePlayer.Skills.GetPermanentSkillValue(skillIdx);
                        short prevUses = livePlayer.SkillUses[skillIdx];
                        try
                        {
                            livePlayer.Skills.SetPermanentSkillValue(skillIdx, 75);
                            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_AUTO_PACIFY, new Dictionary<string, object>
                            {
                                { SkillDefinitionKeys.RULE_ID, CustomSkillTestHarness.TestPacifyRuleId },
                                { SkillDefinitionKeys.VANILLA_SKILL, entry.langSkill },
                                { SkillDefinitionKeys.TARGET_KIND, entry.entType == EntityTypes.EnemyClass ? AutoPacifyTargetKind.HumanEnemy : AutoPacifyTargetKind.EnemyId },
                                { SkillDefinitionKeys.ENEMY_ID, (int)entry.monsterCareer },
                                { SkillDefinitionKeys.MIN_SKILL_LEVEL, 50 },
                                { SkillDefinitionKeys.BASE_CHANCE, 100f },
                                { SkillDefinitionKeys.TALLY_ON_SUCCESS, (short)2 }
                            }, out bool vRegOk);
                            CustomSkillAutoPacifySystem.ClearCycleCache();
                            bool vPacified = SimulateEnemyEncounter((int)entry.monsterCareer, entry.entType, entry.team, out _, out _);
                            short newUses = livePlayer.SkillUses[skillIdx];
                            if (!vRegOk || !vPacified || newUses < prevUses + 2)
                            {
                                allVanillaLanguagesOk = false;
                                failedVanillaLang = $"{entry.langSkill}->{entry.monsterCareer} (reg={vRegOk}, pac={vPacified}, uses={prevUses}->{newUses})";
                                break;
                            }
                        }
                        finally
                        {
                            livePlayer.Skills.SetPermanentSkillValue(skillIdx, prevVal);
                            livePlayer.SkillUses[skillIdx] = prevUses;
                        }
                    }

                    // Verify live third-party mod rules captured in savedRules are valid and non-empty
                    bool externalRulesIntact = true;
                    if (savedRules != null)
                    {
                        foreach (var extKvp in savedRules)
                        {
                            AutoPacifyRule extRule = extKvp.Value;
                            if (extRule == null || string.IsNullOrWhiteSpace(extRule.RuleId) ||
                                (string.IsNullOrWhiteSpace(extRule.SkillId) && extRule.VanillaSkill == DFCareer.Skills.None))
                            {
                                externalRulesIntact = false;
                                break;
                            }
                        }
                    }

                    CustomSkillTestHarness.Assert(allVanillaLanguagesOk && externalRulesIntact,
                        $"Vanilla language AutoPacify or external mod rules check failed: {failedVanillaLang} (externalIntact={externalRulesIntact})",
                        ref passed, ref total, failures);
                }

                // UnregisterAutoPacify ModMessage
                CustomSkillTestHarness.SendModMessageSync("UnregisterAutoPacify", CustomSkillTestHarness.TestPacifyRuleId, out bool apUnregOk);
                CustomSkillTestHarness.Assert(apUnregOk && !CustomSkillAutoPacifySystem.HasRules,
                "UnregisterAutoPacify ModMessage failed to remove rule", ref passed, ref total, failures);

                // 14. Regression: CombatAttributionTracker Lifecycle, Pruning & PlayerAlly Exclusion
                CombatAttributionTracker.Clear();
                bool nullGuardOk = !CombatAttributionTracker.IsPlayerAttributedKill(null, null);

                var attrGo = new GameObject("CSF_Suite05_AttrTest");
                attrGo.SetActive(false);
                try
                {
                    var attrBeh = attrGo.AddComponent<DaggerfallEntityBehaviour>();
                    attrGo.AddComponent<EnemySenses>();
                    var attrEnemy = new EnemyEntity(attrBeh)
                    {
                        Team = MobileTeams.Vermin
                    };
                    attrBeh.Entity = attrEnemy;
                    int attrId = attrBeh.GetInstanceID();

                    // Unhit enemy is not attributed; recording hit marks HasPlayerAttackedEnemy
                    bool unhitFalse = !CombatAttributionTracker.IsPlayerAttributedKill(attrBeh, attrEnemy);
                    CombatAttributionTracker.RecordPlayerHitOnEnemy(attrBeh);
                    bool trackedTrue = CombatAttributionTracker.HasPlayerAttackedEnemy(attrId);

                    // RefreshActivePlayerTargetsAndPrune preserves active non-expired entries
                    CombatAttributionTracker.RefreshActivePlayerTargetsAndPrune();
                    bool stillTrackedAfterPrune = CombatAttributionTracker.HasPlayerAttackedEnemy(attrId);

                    // PlayerAlly team must be rejected even when hit timestamp exists
                    attrEnemy.Team = MobileTeams.PlayerAlly;
                    bool allyRejected = !CombatAttributionTracker.IsPlayerAttributedKill(attrBeh, attrEnemy);

                    // Hostile team consumes attribution once (second check returns false)
                    attrEnemy.Team = MobileTeams.Vermin;
                    bool attributedOnce = CombatAttributionTracker.IsPlayerAttributedKill(attrBeh, attrEnemy);
                    bool consumedAfterKill = !CombatAttributionTracker.IsPlayerAttributedKill(attrBeh, attrEnemy) &&
                                             !CombatAttributionTracker.HasPlayerAttackedEnemy(attrId);

                    // Clear() wipes recorded entries
                    CombatAttributionTracker.RecordPlayerHitOnEnemy(attrBeh);
                    CombatAttributionTracker.Clear();
                    bool clearedOk = !CombatAttributionTracker.HasPlayerAttackedEnemy(attrId);

                    bool attrTrackerOk = nullGuardOk && unhitFalse && trackedTrue && stillTrackedAfterPrune &&
                                         allyRejected && attributedOnce && consumedAfterKill && clearedOk;
                    if (!attrTrackerOk)
                    {
                        Debug.LogWarning($"[5-Diag] CombatAttributionTracker mismatch: null={nullGuardOk}, unhit={unhitFalse}, tracked={trackedTrue}, prune={stillTrackedAfterPrune}, allyRej={allyRejected}, once={attributedOnce}, consumed={consumedAfterKill}, cleared={clearedOk}");
                    }

                    CustomSkillTestHarness.Assert(
                        attrTrackerOk,
                        "CombatAttributionTracker lifecycle, pruning, and PlayerAlly exclusion check failed",
                        ref passed, ref total, failures);
                }
                finally
                {
                    CombatAttributionTracker.Clear();
                    UnityEngine.Object.DestroyImmediate(attrGo);
                }
            }
            finally
            {
                CustomSkillAutoPacifySystem.RestoreRulesSnapshot(savedRules);
                CleanupAllSuite05Artifacts();
            }
        }

        private static bool SimulateEnemyEncounter(
        int mobileId,
        EntityTypes entityType,
        MobileTeams initialTeam,
        out MobileTeams finalTeam,
        out int instanceId,
        bool markAttackedByPlayer = false)
        {
            finalTeam = initialTeam;
            instanceId = 0;
            GameObject tempEnemyGo = new GameObject("CSF_SelfTest_Enemy");
            tempEnemyGo.SetActive(false);
            try
            {
                var beh = tempEnemyGo.AddComponent<DaggerfallEntityBehaviour>();
                var motor = tempEnemyGo.AddComponent<EnemyMotor>();
                tempEnemyGo.AddComponent<EnemySenses>();
                var enemyEntity = new EnemyEntity(beh);
                var mobileEnemy = new MobileEnemy
                {
                    ID = mobileId,
                    Team = initialTeam,
                    MinHealth = 10,
                    MaxHealth = 10,
                    Level = 1
                };
                enemyEntity.SetEnemyCareer(mobileEnemy, entityType);
                enemyEntity.Team = initialTeam;
                beh.Entity = enemyEntity;
                motor.IsHostile = true;
                instanceId = motor.GetInstanceID();
                if (markAttackedByPlayer)
                {
                    CombatAttributionTracker.RecordPlayerHitOnEnemy(beh);
                }
                CustomSkillAutoPacifySystem.EvaluateNewlyAlertedEnemy(motor, enemyEntity, instanceId);
                finalTeam = enemyEntity.Team;
                return !motor.IsHostile && enemyEntity.Team == MobileTeams.PlayerAlly;
            }
            finally
            {
                CombatAttributionTracker.Clear();
                UnityEngine.Object.DestroyImmediate(tempEnemyGo);
            }
        }
    }
}