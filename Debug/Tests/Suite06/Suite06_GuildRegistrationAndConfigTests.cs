using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallConnect.Arena2;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests guild skill binding registration, guild name matching, training configuration
    /// clamping, and training skill cap priority order across Sections 6A and 6B.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Sections 6A-6B):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 6A.1    | Sending null, blank, or unknown guild link | Mod message fails safely without registering     |
    /// | 6A.2    | Registering same (skill, guild) link twice | Replaces settings in-place instead of duplicating|
    /// | 6A.3    | Matching Mages Guild by 3 name spellings   | Recognizes all 3 names; hides if training=false  |
    /// | 6A.4    | Binding "The Fighters Guild" rank=false    | Appears in training list; hidden from rank list  |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 6B.1    | Sending negative SetTrainingConfig values  | Clamps hours, cost, tallies, and multiplier >= 0 |
    /// | 6B.2    | Testing training skill cap priority order  | Override (75) > Global (60) > RR/Base Cap (45)   |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite06_GuildRegistrationAndConfigTests
    {
        /// <summary>
        /// Runs sections 6A and 6B sequentially, cleaning up temporary bindings after each section.
        /// </summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            RunSection6A(ref passed, ref total, failures);
            RunSection6B(ref passed, ref total, failures);
        }

        /// <summary>
        /// Section 6A: Verifies invalid guild link rejection, duplicate replacement, guild name
        /// matching variants, and <c>AvailableForTraining</c> vs. <c>CountsForRank</c> filtering.
        /// </summary>
        private static void RunSection6A(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite06][6A] Testing guild registration guards, duplicate replacement, and guild name matching...");

            // 6A.1: Invalid RegisterGuildSkill payloads
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_GUILD_SKILL, null, out bool nullRegOk);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_GUILD_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, "" },
                { SkillDefinitionKeys.GUILD_GROUP, FactionFile.GuildGroups.MagesGuild }
            }, out bool emptySkillOk);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_GUILD_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, "CSF.SelfTest.UnregisteredGuildSkill" },
                { SkillDefinitionKeys.GUILD_GROUP, FactionFile.GuildGroups.MagesGuild }
            }, out bool unregSkillOk);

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

            bool invalidGuardsOk = !nullRegOk && !emptySkillOk && !unregSkillOk && !noGuildOk;
            if (!invalidGuardsOk)
                Debug.LogWarning($"[6A.1-Diag] Invalid RegisterGuildSkill guards failed: null={nullRegOk}, empty={emptySkillOk}, unreg={unregSkillOk}, noGuild={noGuildOk}.");
            CustomSkillTestHarness.Assert(invalidGuardsOk,
                "6A.1: Invalid RegisterGuildSkill payloads (null, empty, unregistered, no guild) must fail",
                ref passed, ref total, failures);

            // 6A.2: Duplicate (SkillId, Guild) binding replaces in-place without duplicating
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
                List<GuildCustomSkillBinding> magesTrain = CustomGuildRegistry.GetTrainingSkillsForGuild(magesGuild);
                int matchCount = magesTrain.FindAll(b => b.SkillId == CustomSkillTestHarness.TestSkillA).Count;
                bool replaceOk = bind1Ok && bind2Ok && matchCount == 1 && magesTrain[0].MaxTrainingSkill == 55 && magesTrain[0].CountsForRank;
                if (!replaceOk)
                    Debug.LogWarning($"[6A.2-Diag] Duplicate guild binding replace failed: count={matchCount}, max={magesTrain[0].MaxTrainingSkill}, rank={magesTrain[0].CountsForRank}.");
                CustomSkillTestHarness.Assert(replaceOk,
                    $"6A.2: Duplicate RegisterGuildSkill should replace in-place (count={matchCount})", ref passed, ref total, failures);
            }

            RunGuildNameMatchingChecks(magesGuild, ref passed, ref total, failures);
        }
        /// <summary>
        /// Sections 6A.3 and 6A.4: Verifies Mages Guild and Fighters Guild string name matching
        /// alongside <c>AvailableForTraining</c> and <c>CountsForRank</c> list filtering.
        /// </summary>
        private static void RunGuildNameMatchingChecks(IGuild magesGuild, ref int passed, ref int total, List<string> failures)
        {
            // 6A.3: Mages Guild name variants + AvailableForTraining=false filtering
            for (int i = 0; i < CustomSkillTestConstants.MagesGuildNameVariants.Length; i++)
            {
                string variant = CustomSkillTestConstants.MagesGuildNameVariants[i];
                CustomGuildRegistry.UnregisterAllForSkill(CustomSkillTestHarness.TestSkillA);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_GUILD_SKILL, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                    { SkillDefinitionKeys.GUILD_GROUP, FactionFile.GuildGroups.None },
                    { SkillDefinitionKeys.GUILD_NAME, variant },
                    { SkillDefinitionKeys.AVAILABLE_FOR_TRAINING, false },
                    { SkillDefinitionKeys.COUNTS_FOR_RANK, true }
                }, out bool variantOk);

                if (magesGuild != null)
                {
                    List<GuildCustomSkillBinding> varTrain = CustomGuildRegistry.GetTrainingSkillsForGuild(magesGuild);
                    List<GuildCustomSkillBinding> varRank = CustomGuildRegistry.GetRankSkillsForGuild(magesGuild);
                    bool variantMatchOk = variantOk &&
                        !varTrain.Exists(b => b.SkillId == CustomSkillTestHarness.TestSkillA) &&
                        varRank.Exists(b => b.SkillId == CustomSkillTestHarness.TestSkillA);
                    if (!variantMatchOk)
                        Debug.LogWarning($"[6A.3-Diag] GuildName='{variant}' matching/filtering failed: ok={variantOk}.");
                    CustomSkillTestHarness.Assert(variantMatchOk,
                        $"6A.3: GuildName='{variant}' matching or AvailableForTraining=false filtering failed",
                        ref passed, ref total, failures);
                }
            }

            // 6A.4: "The Fighters Guild" matching + CountsForRank=false filtering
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
                List<GuildCustomSkillBinding> fightersTrain = CustomGuildRegistry.GetTrainingSkillsForGuild(fightersGuild);
                List<GuildCustomSkillBinding> fightersRank = CustomGuildRegistry.GetRankSkillsForGuild(fightersGuild);
                bool fightersMatchOk = fightersNameOk &&
                    fightersTrain.Exists(b => b.SkillId == CustomSkillTestHarness.TestSkillA) &&
                    !fightersRank.Exists(b => b.SkillId == CustomSkillTestHarness.TestSkillA);
                if (!fightersMatchOk)
                    Debug.LogWarning($"[6A.4-Diag] 'The Fighters Guild' matching/filtering failed: ok={fightersNameOk}.");
                CustomSkillTestHarness.Assert(fightersMatchOk,
                    "6A.4: GuildName='The Fighters Guild' matching or CountsForRank=false filtering failed", ref passed, ref total, failures);
            }

            Suite06_GuildRegistryAndPromotionTests.CleanupAllSuite06Artifacts();
        }

        /// <summary>
        /// Section 6B: Verifies negative training configuration clamping and training cap priority order.
        /// </summary>
        private static void RunSection6B(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite06][6B] Testing SetTrainingConfig clamping and training cap precedence...");

            // 6B.1: SetTrainingConfig clamps negative values safely
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.SET_TRAINING_CONFIG, null, out bool nullCfgOk);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.SET_TRAINING_CONFIG, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.TRAINING_HOURS, -5 },
                { SkillDefinitionKeys.BASE_GOLD_COST_PER_LEVEL, -20 },
                { SkillDefinitionKeys.MIN_TALLY_AMOUNT, -10 },
                { SkillDefinitionKeys.MAX_TALLY_AMOUNT, -25 },
                { SkillDefinitionKeys.GLOBAL_PRICE_MULTIPLIER, -1.5f },
                { SkillDefinitionKeys.GLOBAL_TRAINING_MAX, -50 }
            }, out bool clampCfgOk);

            bool clampOk = !nullCfgOk && clampCfgOk &&
                CustomGuildTrainingConfig.TrainingHours == 0 &&
                CustomGuildTrainingConfig.BaseGoldCostPerLevel == 0 &&
                CustomGuildTrainingConfig.MinTallyAmount == 0 &&
                CustomGuildTrainingConfig.MaxTallyAmount == 0 &&
                CustomGuildTrainingConfig.GlobalPriceMultiplier == 0f &&
                !CustomGuildTrainingConfig.GlobalTrainingMax.HasValue;
            if (!clampOk)
                Debug.LogWarning($"[6B.1-Diag] SetTrainingConfig clamping failed: nullOk={nullCfgOk}, clampOk={clampCfgOk}.");
            CustomSkillTestHarness.Assert(clampOk,
                "6B.1: SetTrainingConfig failed to reject null or clamp negative values safely", ref passed, ref total, failures);

            // 6B.2: Cap precedence: TrainingMaxOverride > GlobalTrainingMax > RoleplayRealism Cap > MaxTrainingSkill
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
            binding.TrainingMaxOverride = -1;
            int cap2 = CustomGuildRegistry.GetEffectiveMaxTrainingSkill(binding, magesGuild);
            CustomGuildTrainingConfig.GlobalTrainingMax = null;
            int cap3 = CustomGuildRegistry.GetEffectiveMaxTrainingSkill(binding, magesGuild);

            int expectedCap3 = (CustomGuildRrCompat.IsRoleplayRealismActive &&
                CustomGuildRrCompat.TryGetRoleplayRealismCap(DFCareer.Stats.Intelligence, out int expectedRrCap))
                ? expectedRrCap
                : 45;
            bool precedenceOk = cap1 == 75 && cap2 == 60 && cap3 == expectedCap3;
            if (!precedenceOk)
                Debug.LogWarning($"[6B.2-Diag] Training cap precedence mismatch: cap1={cap1}/75, cap2={cap2}/60, cap3={cap3}/{expectedCap3}.");
            CustomSkillTestHarness.Assert(precedenceOk,
                $"6B.2: Training cap precedence expected 75 > 60 > {expectedCap3}, got {cap1} > {cap2} > {cap3}",
                ref passed, ref total, failures);

            Suite06_GuildRegistryAndPromotionTests.CleanupAllSuite06Artifacts();
        }
    }
}
