using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests guild skill training session execution in Section 6C: verifying 12-hour cooldown
    /// enforcement, gold checks, exact skill cap boundaries, per-binding cost/time/fatigue
    /// overrides, global price multipliers, and locked hidden skill click-blocking.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Section 6C):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 6C.1    | Training within 12-hour (720 min) cooldown | Rejected without charging gold or awarding uses  |
    /// | 6C.2    | Training with 1 gold less than guild price | Rejected without charging gold or awarding uses  |
    /// | 6C.3    | Training at exact skill cap (50 &lt;= 50)    | Succeeds, deducts gold, advances time, +12 uses  |
    /// | 6C.4    | Training 1 level above skill cap (51 &gt; 50) | Rejected without charging gold or awarding uses  |
    /// | 6C.5    | Training with free cost, 2h, &amp; 25 fatigue  | Spends 0 gold, advances 120m, drains 25 fatigue  |
    /// | 6C.6    | Training with 2.0x global price &amp; locked   | Charges 2.0x gold; blocks locked hidden skills   |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite06_GuildTrainingExecutionTests
    {
        private const string FIELD_BINDING = "Binding";
        private const string FIELD_DEFINITION = "Definition";
        private const string FIELD_GUILD = "Guild";
        private const string FIELD_TRAINING_WINDOW = "TrainingWindow";

        /// <summary>
        /// Runs Section 6C checks sequentially while snapshotting and restoring player gold, time, and fatigue.
        /// </summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite06][6C] Testing ExecuteCustomSkillTraining cooldown, gold, caps, overrides, and hidden locks...");
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            IGuild magesGuild = new MagesGuild();
            if (player == null || magesGuild == null)
                return;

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
                RunCooldownAndCapChecks(player, magesGuild, binding, entryType, execMethod, ref passed, ref total, failures);
                RunOverrideMultiplierAndHiddenChecks(player, magesGuild, binding, entryType, execMethod, ref passed, ref total, failures);
            }
            finally
            {
                player.GoldPieces = origGold;
                DaggerfallUnity.Instance.WorldTime.Now.FromClassicDaggerfallTime(origTime);
                player.TimeOfLastSkillTraining = origLastTrain;
                player.CurrentFatigue = origFatigue;
                while (DaggerfallUI.UIManager.TopWindow is DaggerfallMessageBox)
                    DaggerfallUI.UIManager.PopWindow();
                Suite06_GuildRegistryAndPromotionTests.CleanupAllSuite06Artifacts();
            }
        }
        private static object BuildTrainingEntry(Type entryType, GuildCustomSkillBinding binding, CustomSkillDefinition def, IGuild guild)
        {
            object e = Activator.CreateInstance(entryType);
            entryType.GetField(FIELD_BINDING).SetValue(e, binding);
            entryType.GetField(FIELD_DEFINITION).SetValue(e, def);
            entryType.GetField(FIELD_GUILD).SetValue(e, guild);
            entryType.GetField(FIELD_TRAINING_WINDOW).SetValue(e, null);
            return e;
        }

        private static void RunCooldownAndCapChecks(
            PlayerEntity player,
            IGuild magesGuild,
            GuildCustomSkillBinding binding,
            Type entryType,
            MethodInfo execMethod,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            CustomSkillDefinition skillDef = CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillA];

            // 6C.1: Cooldown rejection (< 720 classic minutes since last training)
            uint nowClassic = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
            player.TimeOfLastSkillTraining = nowClassic > 100 ? nowClassic - 100 : nowClassic;
            player.GoldPieces = 50000;
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
            execMethod.Invoke(null, new object[] { BuildTrainingEntry(entryType, binding, skillDef, magesGuild) });
            if (player.GoldPieces != 50000 || CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses != 0)
                Debug.LogWarning($"[6C.1-Diag] Cooldown rejection failed: gold={player.GoldPieces}/50000, uses={CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses}/0.");
            CustomSkillTestHarness.Assert(player.GoldPieces == 50000 && CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 0,
                "6C.1: Training within 720-minute cooldown should be rejected without deducting gold or awarding uses", ref passed, ref total, failures);

            // 6C.2: Insufficient gold rejection
            player.TimeOfLastSkillTraining = nowClassic > 1000 ? nowClassic - 1000 : 0;
            int expectedVanillaCost = magesGuild.GetTrainingPrice();
            player.GoldPieces = Mathf.Max(0, expectedVanillaCost - 1);
            execMethod.Invoke(null, new object[] { BuildTrainingEntry(entryType, binding, skillDef, magesGuild) });
            if (CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses != 0)
                Debug.LogWarning($"[6C.2-Diag] Insufficient gold training awarded Uses={CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses}.");
            CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 0,
                $"6C.2: Training with insufficient gold ({player.GoldPieces} < {expectedVanillaCost}) should be rejected", ref passed, ref total, failures);

            // 6C.3: Vanilla cap boundary: Level == MaxTrainingSkill (50 == 50) MUST succeed
            player.GoldPieces = expectedVanillaCost + 500;
            uint timeBeforeTrain = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
            execMethod.Invoke(null, new object[] { BuildTrainingEntry(entryType, binding, skillDef, magesGuild) });
            uint timeAfterTrain = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
            int goldSpent = (expectedVanillaCost + 500) - player.GoldPieces;
            short usesGained = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            uint minutesPassed = timeAfterTrain - timeBeforeTrain;
            bool exactCapTrainOk = goldSpent == expectedVanillaCost && usesGained == 12 && minutesPassed >= 180 && minutesPassed <= 240;
            if (!exactCapTrainOk)
                Debug.LogWarning($"[6C.3-Diag] Exact cap training failed: goldSpent={goldSpent}/{expectedVanillaCost}, uses={usesGained}/12, mins={minutesPassed}/180..240.");
            CustomSkillTestHarness.Assert(exactCapTrainOk,
                $"6C.3: Training at exact cap (50 <= 50) failed (goldSpent={goldSpent}/{expectedVanillaCost}, uses={usesGained}, mins={minutesPassed})",
                ref passed, ref total, failures);

            // 6C.4: Above cap boundary: Level == 51 (> 50) MUST be rejected
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 51;
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
            player.TimeOfLastSkillTraining = timeAfterTrain > 1000 ? timeAfterTrain - 1000 : 0;
            int goldBeforeOverCap = player.GoldPieces;
            execMethod.Invoke(null, new object[] { BuildTrainingEntry(entryType, binding, skillDef, magesGuild) });
            if (player.GoldPieces != goldBeforeOverCap || CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses != 0)
                Debug.LogWarning($"[6C.4-Diag] Over-cap training (51 > 50) was not rejected: gold={player.GoldPieces}/{goldBeforeOverCap}.");
            CustomSkillTestHarness.Assert(player.GoldPieces == goldBeforeOverCap && CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 0,
                "6C.4: Training above cap (51 > 50) should be rejected", ref passed, ref total, failures);
        }

        private static void RunOverrideMultiplierAndHiddenChecks(
            PlayerEntity player,
            IGuild magesGuild,
            GuildCustomSkillBinding binding,
            Type entryType,
            MethodInfo execMethod,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            CustomSkillDefinition skillDef = CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillA];

            // 6C.5: Per-binding overrides (TrainingPriceOverride = 0 free, HoursPassedOverride = 2, FatigueCostOverride = 25)
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 30;
            binding.TrainingPriceOverride = 0;
            binding.HoursPassedOverride = 2f;
            binding.FatigueCostOverride = 25;
            player.CurrentFatigue = player.MaxFatigue;
            int fatigueBeforeFree = player.CurrentFatigue;
            uint timeBeforeFree = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
            int goldBeforeFree = player.GoldPieces;
            execMethod.Invoke(null, new object[] { BuildTrainingEntry(entryType, binding, skillDef, magesGuild) });
            uint timeAfterFree = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
            int fatigueDelta = fatigueBeforeFree - player.CurrentFatigue;
            bool overrideOk = player.GoldPieces == goldBeforeFree &&
                (timeAfterFree - timeBeforeFree) == 120 &&
                fatigueDelta == 25 &&
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 12;
            if (!overrideOk)
                Debug.LogWarning($"[6C.5-Diag] Per-binding overrides mismatch: gold={goldBeforeFree}->{player.GoldPieces}, mins={timeAfterFree - timeBeforeFree}/120, fatigueDelta={fatigueDelta}/25.");
            CustomSkillTestHarness.Assert(overrideOk,
                $"6C.5: Per-binding TrainingPriceOverride=0, HoursPassedOverride=2, FatigueCostOverride=25 failed (gold={goldBeforeFree}->{player.GoldPieces}, mins={timeAfterFree - timeBeforeFree}, fatigueDelta={fatigueDelta}/25)",
                ref passed, ref total, failures);

            // 6C.6: VanillaPrice * GlobalPriceMultiplier(2.0f) + Locked hidden skill click rejection
            int expectedVanillaCost = magesGuild.GetTrainingPrice();
            binding.TrainingPriceOverride = -1;
            binding.FatigueCostOverride = 0;
            CustomGuildTrainingConfig.GlobalPriceMultiplier = 2.0f;
            player.TimeOfLastSkillTraining = timeAfterFree > 1000 ? timeAfterFree - 1000 : 0;
            player.GoldPieces = 5000;
            execMethod.Invoke(null, new object[] { BuildTrainingEntry(entryType, binding, skillDef, magesGuild) });
            int scaledGoldSpent = 5000 - player.GoldPieces;
            int expectedScaledGold = Mathf.CeilToInt(expectedVanillaCost * 2.0f);
            CustomGuildTrainingConfig.BaseGoldCostPerLevel = 0;
            CustomGuildTrainingConfig.GlobalPriceMultiplier = 1.0f;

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
            int goldBeforeLocked = player.GoldPieces;
            execMethod.Invoke(null, new object[] { BuildTrainingEntry(entryType, lockedBinding, CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestHiddenSkill], magesGuild) });

            bool multAndLockedOk = scaledGoldSpent == expectedScaledGold &&
                shownWhileHidden &&
                player.GoldPieces == goldBeforeLocked &&
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Uses == 0;
            if (!multAndLockedOk)
                Debug.LogWarning($"[6C.6-Diag] PriceMultiplier/LockedTrain mismatch: scaled={scaledGoldSpent}/{expectedScaledGold}, shown={shownWhileHidden}, gold={goldBeforeLocked}->{player.GoldPieces}, uses={CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Uses}.");
            CustomSkillTestHarness.Assert(multAndLockedOk,
            "6C.6: GlobalPriceMultiplier(2.0) or locked hidden skill training click-blocking failed",
            ref passed, ref total, failures);
        }
    }
}