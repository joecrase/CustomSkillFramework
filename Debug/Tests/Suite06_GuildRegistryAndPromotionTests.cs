using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    internal static class Suite06_GuildRegistryAndPromotionTests
    {
        private const string TEST_EXTRA_GUILD_SKILL = "CSF.SelfTest.ExtraGuildSkill";
        private const string FIELD_BINDING = "Binding";
        private const string FIELD_DEFINITION = "Definition";
        private const string FIELD_GUILD = "Guild";
        private const string FIELD_TRAINING_WINDOW = "TrainingWindow";

        internal static SuiteOutcome Run()
        {
            int passed = 0, total = 0;
            var failures = new List<string>();
            CleanupAllSuite06Artifacts();

            int origHours = CustomGuildTrainingConfig.TrainingHours;
            int origCost = CustomGuildTrainingConfig.BaseGoldCostPerLevel;
            int origMinTally = CustomGuildTrainingConfig.MinTallyAmount;
            int origMaxTally = CustomGuildTrainingConfig.MaxTallyAmount;
            float origPriceMult = CustomGuildTrainingConfig.GlobalPriceMultiplier;
            int? origGlobalMax = CustomGuildTrainingConfig.GlobalTrainingMax;

            try
            {
                CustomSkillFrameworkMod.LogTrace("Suite06: Starting Guild Registry, Training Config & Promotion exhaustive tests...");

                CustomSkillTestHarness.RunSection("Suite06.RegistrationAndMatching", () =>
                {
                    try { RunRegistrationAndMatchingTests(ref passed, ref total, failures); }
                    finally { CleanupAllSuite06Artifacts(); }
                }, ref total, failures);

                CustomSkillTestHarness.RunSection("Suite06.TrainingConfigAndCapPrecedence", () =>
                {
                    try { RunTrainingConfigAndCapPrecedenceTests(ref passed, ref total, failures); }
                    finally { CleanupAllSuite06Artifacts(); }
                }, ref total, failures);

                CustomSkillTestHarness.RunSection("Suite06.ExecuteCustomSkillTraining", () =>
                {
                    try { RunExecuteCustomSkillTrainingTests(ref passed, ref total, failures); }
                    finally { CleanupAllSuite06Artifacts(); }
                }, ref total, failures);

                CustomSkillTestHarness.RunSection("Suite06.GuildProgressionAndPromotion", () =>
                {
                    try { RunGuildProgressionAndPromotionTests(ref passed, ref total, failures); }
                    finally { CleanupAllSuite06Artifacts(); }
                }, ref total, failures);

                CustomSkillFrameworkMod.LogTrace($"Suite06: Completed ({passed}/{total} passed).");
            }
            catch (Exception ex)
            {
                CustomSkillTestHarness.RecordException("Suite06", ex, ref total, failures);
            }
            finally
            {
                CustomGuildTrainingConfig.TrainingHours = origHours;
                CustomGuildTrainingConfig.BaseGoldCostPerLevel = origCost;
                CustomGuildTrainingConfig.MinTallyAmount = origMinTally;
                CustomGuildTrainingConfig.MaxTallyAmount = origMaxTally;
                CustomGuildTrainingConfig.GlobalPriceMultiplier = origPriceMult;
                CustomGuildTrainingConfig.GlobalTrainingMax = origGlobalMax;
                CleanupAllSuite06Artifacts();
            }

            return new SuiteOutcome
            {
                Name = "6. Guild Registry, Training & Promotion",
                Passed = passed,
                Total = total,
                Failures = failures
            };
        }

        private static void CleanupAllSuite06Artifacts()
        {
            CustomSkillTestHarness.CleanupTestArtifacts();
            CustomGuildRegistry.UnregisterAllForSkill(TEST_EXTRA_GUILD_SKILL);
            SkillEventTriggerSystem.UnregisterAllTriggersForSkill(TEST_EXTRA_GUILD_SKILL);
            CustomSkillRegistry.Unregister(TEST_EXTRA_GUILD_SKILL);
        }

        private static void RunRegistrationAndMatchingTests(ref int passed, ref int total, List<string> failures)
        {
            // 1. Invalid RegisterGuildSkill payloads
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_GUILD_SKILL, null, out bool nullRegOk);
            CustomSkillTestHarness.Assert(!nullRegOk, "RegisterGuildSkill(null) should return false", ref passed, ref total, failures);

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_GUILD_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, "" },
                { SkillDefinitionKeys.GUILD_GROUP, FactionFile.GuildGroups.MagesGuild }
            }, out bool emptySkillOk);
            CustomSkillTestHarness.Assert(!emptySkillOk, "RegisterGuildSkill(empty SkillId) should return false", ref passed, ref total, failures);

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_GUILD_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, "CSF.SelfTest.UnregisteredGuildSkill" },
                { SkillDefinitionKeys.GUILD_GROUP, FactionFile.GuildGroups.MagesGuild }
            }, out bool unregSkillOk);
            CustomSkillTestHarness.Assert(!unregSkillOk, "RegisterGuildSkill(unregistered SkillId) should return false", ref passed, ref total, failures);

            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillA,
                DisplayName = "CSF SelfTest GuildSkillA",
                GoverningStat = DFCareer.Stats.Intelligence,
                StartingValueMisc = 65
            });

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_GUILD_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                { SkillDefinitionKeys.GUILD_GROUP, FactionFile.GuildGroups.None },
                { SkillDefinitionKeys.GUILD_NAME, "" }
            }, out bool noGuildOk);
            CustomSkillTestHarness.Assert(!noGuildOk, "RegisterGuildSkill(no GuildGroup or GuildName) should return false", ref passed, ref total, failures);

            // 2. Duplicate (SkillId, Guild) binding replaces in-place without duplicating
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_GUILD_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                { SkillDefinitionKeys.GUILD_GROUP, FactionFile.GuildGroups.MagesGuild },
                { SkillDefinitionKeys.AVAILABLE_FOR_TRAINING, true },
                { SkillDefinitionKeys.COUNTS_FOR_RANK, false },
                { SkillDefinitionKeys.MAX_TRAINING_SKILL, 40 }
            }, out bool bind1Ok);

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_GUILD_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                { SkillDefinitionKeys.GUILD_GROUP, FactionFile.GuildGroups.MagesGuild },
                { SkillDefinitionKeys.AVAILABLE_FOR_TRAINING, true },
                { SkillDefinitionKeys.COUNTS_FOR_RANK, true },
                { SkillDefinitionKeys.MAX_TRAINING_SKILL, 55 }
            }, out bool bind2Ok);

            IGuild magesGuild = new MagesGuild();
            if (magesGuild != null)
            {
                var magesTrain = CustomGuildRegistry.GetTrainingSkillsForGuild(magesGuild);
                int matchCount = magesTrain.FindAll(b => b.SkillId == CustomSkillTestHarness.TestSkillA).Count;
                CustomSkillTestHarness.Assert(bind1Ok && bind2Ok && matchCount == 1 && magesTrain[0].MaxTrainingSkill == 55 && magesTrain[0].CountsForRank,
                    $"Duplicate RegisterGuildSkill should replace in-place (count={matchCount})", ref passed, ref total, failures);
            }

            // 3. GuildName string matching variants ("Mages Guild", "The Mages Guild", "MagesGuild") + AvailableForTraining=false vs CountsForRank=false
            string[] guildNameVariants = new[] { "Mages Guild", "The Mages Guild", "MagesGuild" };
            for (int i = 0; i < guildNameVariants.Length; i++)
            {
                CustomGuildRegistry.UnregisterAllForSkill(CustomSkillTestHarness.TestSkillA);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_GUILD_SKILL, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                    { SkillDefinitionKeys.GUILD_GROUP, FactionFile.GuildGroups.None },
                    { SkillDefinitionKeys.GUILD_NAME, guildNameVariants[i] },
                    { SkillDefinitionKeys.AVAILABLE_FOR_TRAINING, false },
                    { SkillDefinitionKeys.COUNTS_FOR_RANK, true }
                }, out bool variantOk);

                if (magesGuild != null)
                {
                    var varTrain = CustomGuildRegistry.GetTrainingSkillsForGuild(magesGuild);
                    var varRank = CustomGuildRegistry.GetRankSkillsForGuild(magesGuild);
                    CustomSkillTestHarness.Assert(variantOk &&
                        !varTrain.Exists(b => b.SkillId == CustomSkillTestHarness.TestSkillA) &&
                        varRank.Exists(b => b.SkillId == CustomSkillTestHarness.TestSkillA),
                        $"GuildName='{guildNameVariants[i]}' matching or AvailableForTraining=false filtering failed",
                        ref passed, ref total, failures);
                }
            }

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_GUILD_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                { SkillDefinitionKeys.GUILD_GROUP, FactionFile.GuildGroups.None },
                { SkillDefinitionKeys.GUILD_NAME, "The Fighters Guild" },
                { SkillDefinitionKeys.AVAILABLE_FOR_TRAINING, true },
                { SkillDefinitionKeys.COUNTS_FOR_RANK, false }
            }, out bool fightersNameOk);

            IGuild fightersGuild = new FightersGuild();
            if (fightersGuild != null)
            {
                var fightersTrain = CustomGuildRegistry.GetTrainingSkillsForGuild(fightersGuild);
                var fightersRank = CustomGuildRegistry.GetRankSkillsForGuild(fightersGuild);
                CustomSkillTestHarness.Assert(fightersNameOk &&
                    fightersTrain.Exists(b => b.SkillId == CustomSkillTestHarness.TestSkillA) &&
                    !fightersRank.Exists(b => b.SkillId == CustomSkillTestHarness.TestSkillA),
                    "GuildName='The Fighters Guild' matching or CountsForRank=false filtering failed", ref passed, ref total, failures);
            }


            CleanupAllSuite06Artifacts();
        }

        private static void RunTrainingConfigAndCapPrecedenceTests(ref int passed, ref int total, List<string> failures)
        {
            // 1. SetTrainingConfig validation & clamping of negative / inverted values
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.SET_TRAINING_CONFIG, null, out bool nullCfgOk);
            CustomSkillTestHarness.Assert(!nullCfgOk, "SetTrainingConfig(null) should return false", ref passed, ref total, failures);

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.SET_TRAINING_CONFIG, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.TRAINING_HOURS, -5 },
                { SkillDefinitionKeys.BASE_GOLD_COST_PER_LEVEL, -20 },
                { SkillDefinitionKeys.MIN_TALLY_AMOUNT, -10 },
                { SkillDefinitionKeys.MAX_TALLY_AMOUNT, -25 },
                { SkillDefinitionKeys.GLOBAL_PRICE_MULTIPLIER, -1.5f },
                { SkillDefinitionKeys.GLOBAL_TRAINING_MAX, -50 }
            }, out bool clampCfgOk);


            CustomSkillTestHarness.Assert(clampCfgOk &&
                CustomGuildTrainingConfig.TrainingHours == 0 &&
                CustomGuildTrainingConfig.BaseGoldCostPerLevel == 0 &&
                CustomGuildTrainingConfig.MinTallyAmount == 0 &&
                CustomGuildTrainingConfig.MaxTallyAmount == 0 &&
                CustomGuildTrainingConfig.GlobalPriceMultiplier == 0f &&
                !CustomGuildTrainingConfig.GlobalTrainingMax.HasValue,
                "SetTrainingConfig failed to clamp negative/invalid values safely", ref passed, ref total, failures);

            // 2. Cap precedence: TrainingMaxOverride > GlobalTrainingMax > RR Cap (if active) > MaxTrainingSkill
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillA,
                DisplayName = "CSF SelfTest CapSkill",
                GoverningStat = DFCareer.Stats.Intelligence,
                StartingValueMisc = 20
            });
            var binding = new GuildCustomSkillBinding
            {
                SkillId = CustomSkillTestHarness.TestSkillA,
                GuildGroup = FactionFile.GuildGroups.MagesGuild,
                MaxTrainingSkill = 45,
                TrainingMaxOverride = 75
            };
            CustomGuildRegistry.RegisterGuildSkill(binding);
            IGuild magesGuild = new MagesGuild();
            CustomGuildTrainingConfig.GlobalTrainingMax = 60;
            int cap1 = CustomGuildRegistry.GetEffectiveMaxTrainingSkill(binding, magesGuild);
            CustomSkillTestHarness.Assert(cap1 == 75,
            $"TrainingMaxOverride (75) should beat GlobalTrainingMax (60), got {cap1}", ref passed, ref total, failures);
            binding.TrainingMaxOverride = -1;
            int cap2 = CustomGuildRegistry.GetEffectiveMaxTrainingSkill(binding, magesGuild);
            CustomSkillTestHarness.Assert(cap2 == 60,
            $"GlobalTrainingMax (60) should beat MaxTrainingSkill (45), got {cap2}", ref passed, ref total, failures);
            CustomGuildTrainingConfig.GlobalTrainingMax = null;
            int cap3 = CustomGuildRegistry.GetEffectiveMaxTrainingSkill(binding, magesGuild);
            if (CustomGuildRrCompat.IsRoleplayRealismActive &&
            CustomGuildRrCompat.TryGetRoleplayRealismCap(DFCareer.Stats.Intelligence, out int expectedRrCap))
            {
                CustomSkillTestHarness.Assert(cap3 == expectedRrCap,
                $"RoleplayRealism cap expected {expectedRrCap}, got {cap3}", ref passed, ref total, failures);
            }
            else
            {
                CustomSkillTestHarness.Assert(cap3 == 45,
                $"Base MaxTrainingSkill expected 45, got {cap3}", ref passed, ref total, failures);
            }
            CleanupAllSuite06Artifacts();
        }
        private static void RunExecuteCustomSkillTrainingTests(ref int passed, ref int total, List<string> failures)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            IGuild magesGuild = new MagesGuild();
            if (player == null || magesGuild == null)
                return;
            // Snapshot player gold, time, last-training timestamp, and fatigue
            int origGold = player.GoldPieces;
            uint origTime = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
            uint origLastTrain = player.TimeOfLastSkillTraining;
            int origFatigue = player.CurrentFatigue;
            try
            {
                CustomSkillRegistry.Register(new CustomSkillDefinition
                {
                    SkillId = CustomSkillTestHarness.TestSkillA,
                    DisplayName = "CSF SelfTest TrainExec",
                    GoverningStat = DFCareer.Stats.Intelligence,
                    StartingValueMisc = 50
                });
                var binding = new GuildCustomSkillBinding
                {
                    SkillId = CustomSkillTestHarness.TestSkillA,
                    GuildGroup = FactionFile.GuildGroups.MagesGuild,
                    AvailableForTraining = true,
                    MaxTrainingSkill = 50,
                    TrainingPriceOverride = -1,
                    HoursPassedOverride = -1f,
                    FatigueCostOverride = -1
                };
                CustomGuildRegistry.RegisterGuildSkill(binding);
                CustomGuildTrainingConfig.TrainingHours = 3;
                CustomGuildTrainingConfig.MinTallyAmount = 12;
                CustomGuildTrainingConfig.MaxTallyAmount = 12;
                CustomGuildTrainingConfig.GlobalPriceMultiplier = 1.0f;
                CustomGuildTrainingConfig.GlobalTrainingMax = null;
                Type entryType = typeof(CustomGuildTrainingHook).GetNestedType("CustomTrainingEntry", BindingFlags.NonPublic);
                MethodInfo execMethod = typeof(CustomGuildTrainingHook).GetMethod("ExecuteCustomSkillTraining", BindingFlags.Static | BindingFlags.NonPublic);
                object BuildEntry()
                {
                    object e = Activator.CreateInstance(entryType);
                    entryType.GetField(FIELD_BINDING).SetValue(e, binding);
                    entryType.GetField(FIELD_DEFINITION).SetValue(e, CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillA]);
                    entryType.GetField(FIELD_GUILD).SetValue(e, magesGuild);
                    entryType.GetField(FIELD_TRAINING_WINDOW).SetValue(e, null);
                    return e;
                }
                // 1. Cooldown rejection (< 720 classic minutes since last training)
                uint nowClassic = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
                player.TimeOfLastSkillTraining = nowClassic > 100 ? nowClassic - 100 : nowClassic;
                player.GoldPieces = 50000;
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
                execMethod.Invoke(null, new object[] { BuildEntry() });
                CustomSkillTestHarness.Assert(player.GoldPieces == 50000 && CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 0,
                "Training within 720-minute cooldown should be rejected without deducting gold or awarding uses", ref passed, ref total, failures);
                // Clear cooldown
                player.TimeOfLastSkillTraining = nowClassic > 1000 ? nowClassic - 1000 : 0;
                // 2. Insufficient gold rejection
                int expectedVanillaCost = magesGuild.GetTrainingPrice();
                player.GoldPieces = Mathf.Max(0, expectedVanillaCost - 1);
                execMethod.Invoke(null, new object[] { BuildEntry() });
                CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 0,
                $"Training with insufficient gold ({player.GoldPieces} < {expectedVanillaCost}) should be rejected", ref passed, ref total, failures);
                // 3. Vanilla cap boundary: Level == MaxTrainingSkill (50 == 50) MUST succeed, matching DFU '>' check
                player.GoldPieces = expectedVanillaCost + 500;
                uint timeBeforeTrain = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
                execMethod.Invoke(null, new object[] { BuildEntry() });
                uint timeAfterTrain = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
                int goldSpent = (expectedVanillaCost + 500) - player.GoldPieces;
                short usesGained = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
                uint minutesPassed = timeAfterTrain - timeBeforeTrain;
                bool exactCapTrainOk = goldSpent == expectedVanillaCost && usesGained == 12 && minutesPassed >= 180 && minutesPassed <= 240;
                if (!exactCapTrainOk)
                    Debug.LogWarning($"[Suite06-Diag] Exact cap training failed: goldSpent={goldSpent}/{expectedVanillaCost}, uses={usesGained}/12, mins={minutesPassed}/180..240");
                CustomSkillTestHarness.Assert(exactCapTrainOk,
                    $"Training at exact cap (50 <= 50) failed (goldSpent={goldSpent}/{expectedVanillaCost}, uses={usesGained}, mins={minutesPassed})",
                    ref passed, ref total, failures);
                // 4. Above cap boundary: Level == 51 (> 50) MUST be rejected
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 51;
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
                player.TimeOfLastSkillTraining = timeAfterTrain > 1000 ? timeAfterTrain - 1000 : 0;
                int goldBeforeOverCap = player.GoldPieces;
                execMethod.Invoke(null, new object[] { BuildEntry() });
                CustomSkillTestHarness.Assert(player.GoldPieces == goldBeforeOverCap && CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 0,
                "Training above cap (51 > 50) should be rejected", ref passed, ref total, failures);
                // 5. Per-binding overrides (TrainingPriceOverride = 0 free, HoursPassedOverride = 2, FatigueCostOverride = 25)
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 30;
                binding.TrainingPriceOverride = 0;
                binding.HoursPassedOverride = 2f;
                binding.FatigueCostOverride = 25;
                player.CurrentFatigue = player.MaxFatigue;
                int fatigueBeforeFree = player.CurrentFatigue;
                uint timeBeforeFree = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
                int goldBeforeFree = player.GoldPieces;
                execMethod.Invoke(null, new object[] { BuildEntry() });
                uint timeAfterFree = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
                int fatigueDelta = fatigueBeforeFree - player.CurrentFatigue;
                CustomSkillTestHarness.Assert(player.GoldPieces == goldBeforeFree &&
                (timeAfterFree - timeBeforeFree) == 120 &&
                fatigueDelta == 25 &&
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 12,
                $"Per-binding TrainingPriceOverride=0, HoursPassedOverride=2, FatigueCostOverride=25 failed (gold={goldBeforeFree}->{player.GoldPieces}, mins={timeAfterFree - timeBeforeFree}, fatigueDelta={fatigueDelta}/25)",
                ref passed, ref total, failures);

                // 5b. VanillaPrice * GlobalPriceMultiplier(2.0f)
                binding.TrainingPriceOverride = -1;
                binding.FatigueCostOverride = 0;
                CustomGuildTrainingConfig.GlobalPriceMultiplier = 2.0f;
                player.TimeOfLastSkillTraining = timeAfterFree > 1000 ? timeAfterFree - 1000 : 0;
                player.GoldPieces = 5000;
                execMethod.Invoke(null, new object[] { BuildEntry() });
                int scaledGoldSpent = 5000 - player.GoldPieces;
                int expectedScaledGold = Mathf.CeilToInt(expectedVanillaCost * 2.0f);
                CustomSkillTestHarness.Assert(scaledGoldSpent == expectedScaledGold,
                    $"VanillaPrice({expectedVanillaCost}) * GlobalPriceMultiplier(2.0) expected {expectedScaledGold} gold spent, got {scaledGoldSpent}",
                    ref passed, ref total, failures);
                CustomGuildTrainingConfig.BaseGoldCostPerLevel = 0;
                CustomGuildTrainingConfig.GlobalPriceMultiplier = 1.0f;

                // 6. Locked hidden skill with ShowInGuildTrainingWhileHidden=true appears in training list but blocks execution on click
                CustomSkillRegistry.Register(new CustomSkillDefinition
                {
                    SkillId = CustomSkillTestHarness.TestHiddenSkill,
                    DisplayName = "CSF SelfTest LockedTrain",
                    StartHidden = true,
                    ShowInGuildTrainingWhileHidden = true,
                    LockedGuildTrainingMessage = "Cannot train %s yet."
                });
                var lockedBinding = new GuildCustomSkillBinding
                {
                    SkillId = CustomSkillTestHarness.TestHiddenSkill,
                    GuildGroup = FactionFile.GuildGroups.MagesGuild,
                    AvailableForTraining = true
                };
                CustomGuildRegistry.RegisterGuildSkill(lockedBinding);

                bool shownWhileHidden = CustomGuildRegistry.GetTrainingSkillsForGuild(magesGuild)
                    .Exists(b => b.SkillId == CustomSkillTestHarness.TestHiddenSkill);

                object lockedEntry = Activator.CreateInstance(entryType);
                entryType.GetField(FIELD_BINDING).SetValue(lockedEntry, lockedBinding);
                entryType.GetField(FIELD_DEFINITION).SetValue(lockedEntry, CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestHiddenSkill]);
                entryType.GetField(FIELD_GUILD).SetValue(lockedEntry, magesGuild);
                entryType.GetField(FIELD_TRAINING_WINDOW).SetValue(lockedEntry, null);

                int goldBeforeLocked = player.GoldPieces;
                execMethod.Invoke(null, new object[] { lockedEntry });
                CustomSkillTestHarness.Assert(shownWhileHidden &&
                    player.GoldPieces == goldBeforeLocked &&
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Uses == 0,
                    "Locked hidden skill with ShowInGuildTrainingWhileHidden=true should show in list but block training on click",
                    ref passed, ref total, failures);
            }

            finally
            {
                player.GoldPieces = origGold;
                DaggerfallUnity.Instance.WorldTime.Now.FromClassicDaggerfallTime(origTime);
                player.TimeOfLastSkillTraining = origLastTrain;
                player.CurrentFatigue = origFatigue;
                while (DaggerfallUI.UIManager.TopWindow is DaggerfallMessageBox)
                    DaggerfallUI.UIManager.PopWindow();
            }
            CleanupAllSuite06Artifacts();
        }
        private static void RunGuildProgressionAndPromotionTests(ref int passed, ref int total, List<string> failures)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            IGuild magesGuild = new MagesGuild();
            if (player == null || magesGuild.GuildSkills == null || magesGuild.GuildSkills.Count < 2)
                return;
            // Register 2 custom skills for Mages Guild: TestSkillA (CountsForRank=true, Level=75) and TEST_EXTRA_GUILD_SKILL (CountsForRank=true, Level=42)
            // Plus TestSkillB (CountsForRank=false, Level=95 -> must NOT be used for promotion!)
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillA,
                DisplayName = "CSF SelfTest RankHigh",
                GoverningStat = DFCareer.Stats.Intelligence,
                StartingValueMisc = 75
            });
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = TEST_EXTRA_GUILD_SKILL,
                DisplayName = "CSF SelfTest RankLow",
                GoverningStat = DFCareer.Stats.Willpower,
                StartingValueMisc = 42
            });
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillB,
                DisplayName = "CSF SelfTest NonRank",
                GoverningStat = DFCareer.Stats.Intelligence,
                StartingValueMisc = 95
            });
            CustomGuildRegistry.RegisterGuildSkill(new GuildCustomSkillBinding
            {
                SkillId = CustomSkillTestHarness.TestSkillA,
                GuildGroup = FactionFile.GuildGroups.MagesGuild,
                CountsForRank = true
            });
            CustomGuildRegistry.RegisterGuildSkill(new GuildCustomSkillBinding
            {
                SkillId = TEST_EXTRA_GUILD_SKILL,
                GuildGroup = FactionFile.GuildGroups.MagesGuild,
                CountsForRank = true
            });
            CustomGuildRegistry.RegisterGuildSkill(new GuildCustomSkillBinding
            {
                SkillId = CustomSkillTestHarness.TestSkillB,
                GuildGroup = FactionFile.GuildGroups.MagesGuild,
                CountsForRank = false
            });
            // Snapshot vanilla Mages Guild skill values: set first slot to 85 (stronger than both 75 & 42) and remaining slots to 10
            var origVanillaSkills = new Dictionary<DFCareer.Skills, short>();
            DFCareer.Skills strongVanillaSkill = DFCareer.Skills.None;
            for (int i = 0; i < magesGuild.GuildSkills.Count; i++)
            {
                DFCareer.Skills gs = magesGuild.GuildSkills[i];
                if (gs == DFCareer.Skills.None || gs == DFCareer.Skills.Count)
                    continue;
                origVanillaSkills[gs] = player.Skills.GetPermanentSkillValue(gs);
                if (strongVanillaSkill == DFCareer.Skills.None)
                {
                    strongVanillaSkill = gs;
                    player.Skills.SetPermanentSkillValue(gs, 85);
                }
                else
                {
                    player.Skills.SetPermanentSkillValue(gs, 10);
                }
            }
            try
            {
                var popup = (DaggerfallGuildServicePopupWindow)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(DaggerfallGuildServicePopupWindow));
                FieldInfo guildField = typeof(DaggerfallGuildServicePopupWindow).GetField("guild", BindingFlags.Instance | BindingFlags.NonPublic);
                guildField?.SetValue(popup, magesGuild);
                MethodInfo applyMethod = typeof(CustomGuildProgressionHook).GetMethod("ApplyCustomGuildSkillOverrides", BindingFlags.Static | BindingFlags.NonPublic);
                MethodInfo restoreMethod = typeof(CustomGuildProgressionHook).GetMethod("RestoreTemporarySkillOverrides", BindingFlags.Static | BindingFlags.NonPublic);
                try
                {
                    applyMethod?.Invoke(null, new object[] { popup });
                    int countAt75 = 0;
                    int countAt42 = 0;
                    int countAt95 = 0;
                    foreach (DFCareer.Skills gs in origVanillaSkills.Keys)
                    {
                        short v = player.Skills.GetPermanentSkillValue(gs);
                        if (v == 75) countAt75++;
                        else if (v == 42) countAt42++;
                        else if (v == 95) countAt95++;
                    }
                    short strongValAfter = player.Skills.GetPermanentSkillValue(strongVanillaSkill);
                    CustomSkillTestHarness.Assert(countAt75 == 1 && countAt42 == 1 && countAt95 == 0 && strongValAfter == 85,
                    $"Multi-slot guild progression expected 1 slot=75, 1 slot=42, 0 slots=95, strong=85 (got 75:{countAt75}, 42:{countAt42}, 95:{countAt95}, strong:{strongValAfter})",
                    ref passed, ref total, failures);
                    // Verify vanilla Guild.IsEligibleToJoin now evaluates true (high>=22 and high+low>=2) when rep >= 0
                    int origRep = player.FactionData.GetReputation(magesGuild.GetFactionId());
                    if (origRep >= 0)
                    {
                        CustomSkillTestHarness.Assert(magesGuild.IsEligibleToJoin(player),
                        "Elevated custom rank skills (75 & 42) should satisfy Mages Guild IsEligibleToJoin", ref passed, ref total, failures);
                    }
                }
                finally
                {
                    restoreMethod?.Invoke(null, null);
                }
                // Verify all temporarily elevated vanilla guild skills were restored to their pre-popup values
                bool allRestored = true;
                foreach (DFCareer.Skills gs in origVanillaSkills.Keys)
                {
                    short expectedPrePopup = (gs == strongVanillaSkill) ? (short)85 : (short)10;
                    if (player.Skills.GetPermanentSkillValue(gs) != expectedPrePopup)
                    {
                        allRestored = false;
                        break;
                    }
                }
                CustomSkillTestHarness.Assert(allRestored,
                "RestoreTemporarySkillOverrides failed to restore all elevated vanilla guild skills", ref passed, ref total, failures);

                // Regression: NonMemberGuild (returned by GuildManager when player is not a member) throws
                // NotImplementedException on .GuildSkills; ApplyCustomGuildSkillOverrides must handle it cleanly without throwing.
                IGuild liveMaybeNonMember = GameManager.Instance?.GuildManager?.GetGuild(FactionFile.GuildGroups.MagesGuild);
                if (liveMaybeNonMember != null)
                {
                    guildField?.SetValue(popup, liveMaybeNonMember);
                    bool nonMemberSafe = true;
                    try
                    {
                        applyMethod?.Invoke(null, new object[] { popup });
                    }
                    catch
                    {
                        nonMemberSafe = false;
                    }
                    finally
                    {
                        restoreMethod?.Invoke(null, null);
                    }
                    CustomSkillTestHarness.Assert(nonMemberSafe,
                        "ApplyCustomGuildSkillOverrides should not throw NotImplementedException when guild is NonMemberGuild",
                        ref passed, ref total, failures);
                }
            }
            finally
            {
                foreach (var kvp in origVanillaSkills)
                {
                    player.Skills.SetPermanentSkillValue(kvp.Key, kvp.Value);
                }
                CleanupAllSuite06Artifacts();
            }
        }
    }
}