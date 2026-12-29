using System;
using System.Collections.Generic;

namespace CustomSkillFramework
{
    /// <summary>
    /// Runs Suite 06, which tests guild integration for custom skills: binding skills to
    /// Daggerfall guilds, configuring guild training costs, cooldowns, and skill caps,
    /// executing guild training sessions, and counting custom skills toward guild rank promotions.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Before running any test, this suite snapshots global guild training settings (hours, gold
    /// cost, practice gains, price multiplier, and max skill cap), then restores everything in
    /// <c>finally</c> so the active game session is left completely unchanged.
    /// </para>
    /// <para>
    /// Test Matrix Overview:
    /// </para>
    /// <code>
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | Section | What Is Tested                                     | Where to Find It                       |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 6A      | Rejecting invalid guild links, replacing duplicate | Suite06_GuildRegistrationAndConfigTests|
    /// |         | links, and matching guild name spellings           | .cs                                    |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 6B      | Clamping negative training settings and enforcing  | Suite06_GuildRegistrationAndConfigTests|
    /// |         | training skill cap priority order                  | .cs                                    |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 6C      | Enforcing 12-hour training cooldowns, gold costs,  | Suite06_GuildTrainingExecutionTests.cs |
    /// |         | exact skill caps, overrides, and hidden skill locks|                                        |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 6D      | Using custom skills for guild rank promotions,     | Suite06_GuildProgressionPromotionTests |
    /// |         | restoring vanilla skills, and non-member safety    | .cs                                    |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// </code>
    /// </remarks>
    /// <seealso cref="Suite06_GuildRegistrationAndConfigTests"/>
    /// <seealso cref="Suite06_GuildTrainingExecutionTests"/>
    /// <seealso cref="Suite06_GuildProgressionPromotionTests"/>
    internal static class Suite06_GuildRegistryAndPromotionTests
    {
        /// <summary>
        /// Executes all Suite 06 sections (6A through 6D) sequentially and restores pre-test guild config.
        /// </summary>
        /// <returns>
        /// A <see cref="SuiteOutcome"/> containing total checks executed, passed count, and failure descriptions.
        /// </returns>
        internal static SuiteOutcome Run()
        {
            int passed = 0;
            int total = 0;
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
                CustomSkillFrameworkMod.LogTrace("[Suite06] Starting Guild Registry, Training Config & Promotion exhaustive tests...");

                // Sections 6A-6B: Guild registration guards, name matching, config clamping, and cap precedence
                Suite06_GuildRegistrationAndConfigTests.Run(ref passed, ref total, failures);

                // Section 6C: Training cooldowns, gold checks, cap boundaries, per-binding overrides, and hidden locks
                Suite06_GuildTrainingExecutionTests.Run(ref passed, ref total, failures);

                // Section 6D: Multi-slot guild rank promotion, vanilla skill restoration, and NonMemberGuild safety
                Suite06_GuildProgressionPromotionTests.Run(ref passed, ref total, failures);

                CustomSkillFrameworkMod.LogTrace($"[Suite06] Completed ({passed}/{total} checks passed).");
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

        /// <summary>
        /// Unregisters all temporary custom skills, guild bindings, and triggers created by Suite 06.
        /// </summary>
        internal static void CleanupAllSuite06Artifacts()
        {
            CustomSkillTestHarness.CleanupTestArtifacts();
            CustomGuildRegistry.UnregisterAllForSkill(CustomSkillTestConstants.TEST_EXTRA_GUILD_SKILL);
            SkillEventTriggerSystem.UnregisterAllTriggersForSkill(CustomSkillTestConstants.TEST_EXTRA_GUILD_SKILL);
            CustomSkillRegistry.Unregister(CustomSkillTestConstants.TEST_EXTRA_GUILD_SKILL);
        }
    }
}
