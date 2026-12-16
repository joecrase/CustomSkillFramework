using System;
using System.Collections.Generic;
using System.Reflection;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Runs Suite 05, which tests hidden (discoverable) skills, multi-step unlock conditions,
    /// chained skill discoveries, and the Auto-Pacify system (calming hostile monsters, animals,
    /// and human enemies using custom skills or vanilla Daggerfall language skills).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Before running any test, this suite takes a snapshot of the player's save data, vanilla
    /// skills, and level-up skill sums, then restores everything in <c>finally</c> so the active
    /// game session is left completely unchanged.
    /// </para>
    /// <para>
    /// Test Matrix Overview:
    /// </para>
    /// <code>
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | Section | What Is Tested                                     | Where to Find It                       |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 5A      | Rejecting invalid unlock calls, blocking duplicate | Suite05_HiddenSkillUnlockAndVisibility |
    /// |         | unlocks, and formatting unlock popup messages      | Tests.cs                               |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 5B      | Hiding locked skills from XP gains, level-up sums, | Suite05_HiddenSkillUnlockAndVisibility |
    /// |         | loot/book drops, and guild training/rank lists     | Tests.cs                               |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 5C      | Unlocking skills via AND/OR event sequences, save  | Suite05_UnlockChainsAndMigrationTests  |
    /// |         | round-trip progress, chained unlocks, &amp; old saves  | .cs                                    |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 5D      | Auto-pacifying all 38 monster types and 10 vanilla | Suite05_AutoPacifyAndAttributionTests  |
    /// |         | language skills while respecting protected allies  | .cs                                    |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// </code>
    /// </remarks>
    /// <seealso cref="Suite05_HiddenSkillUnlockAndVisibilityTests"/>
    /// <seealso cref="Suite05_UnlockChainsAndMigrationTests"/>
    /// <seealso cref="Suite05_AutoPacifyAndAttributionTests"/>
    internal static class Suite05_HiddenSkillsAndAutoPacifyTests
    {
        /// <summary>
        /// Executes all Suite 05 sections (5A through 5D) sequentially and restores pre-test player state.
        /// </summary>
        /// <returns>
        /// A <see cref="SuiteOutcome"/> containing total checks executed, passed count, and failure descriptions.
        /// </returns>
        internal static SuiteOutcome Run()
        {
            int passed = 0;
            int total = 0;
            var failures = new List<string>();
            CleanupAllSuite05Artifacts();

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            bool wasReadyToLevel = player != null && player.ReadyToLevelUp;
            (int origCurSum, int origStartSum) = player != null
                ? SkillAdvancementFormulas.GetLevelUpSkillSums(player)
                : (0, 0);
            short[] origAllSkills = CaptureVanillaSkills(player);
            var suite05SaveInterface = new CustomSkillSaveData();
            object suite05PreTestSaveBlob = suite05SaveInterface.GetSaveData();

            try
            {
                CustomSkillFrameworkMod.LogTrace("[Suite05] Starting Hidden Skills, Unlocks & Auto-Pacify exhaustive tests...");

                // Sections 5A-5B: Unlock API validation, message formatting, locked suppression, and hidden visibility flags
                Suite05_HiddenSkillUnlockAndVisibilityTests.Run(ref passed, ref total, failures);

                // Section 5C: Multi-step AND/OR unlock expressions, mid-unlock save/load round-trips, chained unlocks, and legacy migration
                Suite05_UnlockChainsAndMigrationTests.Run(ref passed, ref total, failures);

                // Section 5D: Auto-Pacify rule validation, 38-monster group matrix, 10 vanilla languages, and CombatAttributionTracker
                Suite05_AutoPacifyAndAttributionTests.Run(ref passed, ref total, failures);

                CustomSkillFrameworkMod.LogTrace($"[Suite05] Completed ({passed}/{total} checks passed).");
            }
            catch (Exception ex)
            {
                CustomSkillTestHarness.RecordException("Suite05", ex, ref total, failures);
            }
            finally
            {
                suite05SaveInterface.RestoreSaveData(suite05PreTestSaveBlob);
                RestorePlayerState(player, origAllSkills, origCurSum, origStartSum, wasReadyToLevel);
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

        /// <summary>
        /// Unregisters all temporary hidden skills, guild bindings, modifiers, pacify rules, and attribution tracking data.
        /// </summary>
        internal static void CleanupAllSuite05Artifacts()
        {
            CustomSkillTestHarness.CleanupTestArtifacts();
            SkillEventTriggerSystem.UnregisterAllTriggersForSkill(CustomSkillTestConstants.TEST_EXTRA_HIDDEN_SKILL);
            CustomGuildRegistry.UnregisterAllForSkill(CustomSkillTestConstants.TEST_EXTRA_HIDDEN_SKILL);
            CustomSkillModifierSystem.RemoveModifier(CustomSkillTestConstants.TEST_EXTRA_HIDDEN_SKILL, CustomSkillTestConstants.MODIFIER_SOURCE_1);
            CustomSkillRegistry.Unregister(CustomSkillTestConstants.TEST_EXTRA_HIDDEN_SKILL);
            CustomSkillAutoPacifySystem.UnregisterRule(CustomSkillTestConstants.TEST_PACIFY_RULE_ID_2);
            CustomSkillAutoPacifySystem.ClearCycleCache();
            CombatAttributionTracker.Clear();
        }

        private static short[] CaptureVanillaSkills(PlayerEntity player)
        {
            if (player?.Skills == null)
                return null;

            var snapshot = new short[DaggerfallSkills.Count];
            for (int sIdx = 0; sIdx < DaggerfallSkills.Count; sIdx++)
                snapshot[sIdx] = player.Skills.GetPermanentSkillValue(sIdx);
            return snapshot;
        }

        private static void RestorePlayerState(
            PlayerEntity player,
            short[] origAllSkills,
            int origCurSum,
            int origStartSum,
            bool wasReadyToLevel)
        {
            if (player == null)
                return;

            if (player.Skills != null && origAllSkills != null)
            {
                for (int sIdx = 0; sIdx < DaggerfallSkills.Count; sIdx++)
                    player.Skills.SetPermanentSkillValue(sIdx, origAllSkills[sIdx]);
            }

            FieldInfo curSumField = typeof(PlayerEntity).GetField(DfuReflectionKeys.FIELD_CURRENT_LEVEL_UP_SKILL_SUM, BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo startSumField = typeof(PlayerEntity).GetField(DfuReflectionKeys.FIELD_STARTING_LEVEL_UP_SKILL_SUM, BindingFlags.Instance | BindingFlags.NonPublic);
            curSumField?.SetValue(player, origCurSum);
            startSumField?.SetValue(player, origStartSum);

            if (!wasReadyToLevel)
            {
                player.ReadyToLevelUp = false;
                DaggerfallUI.Instance.PopToHUD();
            }
        }
    }
}
