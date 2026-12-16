using System.Collections.Generic;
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
        private struct GuildTrainingContext
        {
            public PlayerEntity Player;
            public IGuild Guild;
            public GuildCustomSkillBinding Binding;
            public CustomSkillDefinition SkillDef;
            public int ExpectedVanillaCost;
        }

        /// <summary>
        /// Runs Section 6C checks sequentially while snapshotting and restoring player gold, time, and fatigue.
        /// </summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite06][6C] Testing GuildTrainingSessionExecutor cooldown, gold, caps, overrides, and hidden locks...");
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

                RunCooldownAndCapChecks(player, magesGuild, binding, ref passed, ref total, failures);
                RunOverrideMultiplierAndHiddenChecks(player, magesGuild, binding, ref passed, ref total, failures);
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

        private static CustomTrainingEntry BuildTrainingEntry(GuildCustomSkillBinding binding, CustomSkillDefinition def, IGuild guild)
        {
            return new CustomTrainingEntry
            {
                Binding = binding,
                Definition = def,
                Guild = guild,
                TrainingWindow = null
            };
        }

        private static void RunCooldownAndCapChecks(
            PlayerEntity player,
            IGuild magesGuild,
            GuildCustomSkillBinding binding,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            var ctx = new GuildTrainingContext
            {
                Player = player,
                Guild = magesGuild,
                Binding = binding,
                SkillDef = CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillA],
                ExpectedVanillaCost = magesGuild.GetTrainingPrice()
            };
            TrainingRejectionCase[] rejCases = Suite06_GuildTables.TrainingRejectionCases;

            // 6C.1 & 6C.2: Cooldown and insufficient gold rejections (table-driven)
            for (int i = 0; i != 2; i++)
                EvaluateTrainingRejectionCase(rejCases[i], ctx, ref passed, ref total, failures);

            // 6C.3: Vanilla cap boundary: Level == MaxTrainingSkill (50 == 50) MUST succeed
            uint nowClassic = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
            player.TimeOfLastSkillTraining = nowClassic > 1000 ? nowClassic - 1000 : 0;
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 50;
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
            player.GoldPieces = ctx.ExpectedVanillaCost + 500;
            uint timeBeforeTrain = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
            GuildTrainingSessionExecutor.Execute(BuildTrainingEntry(binding, ctx.SkillDef, magesGuild));
            uint timeAfterTrain = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
            int goldSpent = (ctx.ExpectedVanillaCost + 500) - player.GoldPieces;
            short usesGained = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            uint minutesPassed = timeAfterTrain - timeBeforeTrain;
            bool exactCapTrainOk = goldSpent == ctx.ExpectedVanillaCost && usesGained == 12 && minutesPassed >= 180 && minutesPassed <= 240;
            if (!exactCapTrainOk)
                Debug.LogWarning($"[6C.3-Diag] Exact cap training failed: goldSpent={goldSpent}/{ctx.ExpectedVanillaCost}, uses={usesGained}/12, mins={minutesPassed}/180..240.");
            CustomSkillTestHarness.Assert(exactCapTrainOk,
                $"6C.3: Training at exact cap (50 <= 50) failed (goldSpent={goldSpent}/{ctx.ExpectedVanillaCost}, uses={usesGained}, mins={minutesPassed})",
                ref passed, ref total, failures);

            // 6C.4: Above cap boundary: Level == 51 (> 50) MUST be rejected
            EvaluateTrainingRejectionCase(rejCases[2], ctx, ref passed, ref total, failures);
        }

        private static void EvaluateTrainingRejectionCase(
            TrainingRejectionCase c,
            GuildTrainingContext ctx,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            uint nowClassic = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
            ctx.Player.TimeOfLastSkillTraining = nowClassic > c.MinutesSinceLastTrain ? nowClassic - c.MinutesSinceLastTrain : 0;
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = c.SkillLevel;
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
            int stagedGold = Mathf.Max(0, ctx.ExpectedVanillaCost + c.GoldOffsetFromCost);
            ctx.Player.GoldPieces = stagedGold;

            GuildTrainingSessionExecutor.Execute(BuildTrainingEntry(ctx.Binding, ctx.SkillDef, ctx.Guild));
            short actualUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            bool rejected = ctx.Player.GoldPieces == stagedGold && actualUses == 0;
            if (!rejected)
                Debug.LogWarning($"[{c.TestId}-Diag] {c.Label} was not rejected: gold={ctx.Player.GoldPieces}/{stagedGold}, uses={actualUses}/0.");
            CustomSkillTestHarness.Assert(rejected,
                $"{c.TestId}: {c.Label} should be rejected without deducting gold or awarding uses", ref passed, ref total, failures);
        }

        private static void RunOverrideMultiplierAndHiddenChecks(
            PlayerEntity player,
            IGuild magesGuild,
            GuildCustomSkillBinding binding,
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
            GuildTrainingSessionExecutor.Execute(BuildTrainingEntry(binding, skillDef, magesGuild));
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
            GuildTrainingSessionExecutor.Execute(BuildTrainingEntry(binding, skillDef, magesGuild));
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
            GuildTrainingSessionExecutor.Execute(BuildTrainingEntry(lockedBinding, CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestHiddenSkill], magesGuild));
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