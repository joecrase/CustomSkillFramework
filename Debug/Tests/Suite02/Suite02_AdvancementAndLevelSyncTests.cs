using System;
using System.Collections.Generic;
using System.Reflection;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Runs Suite 02, which tests how custom skills gain experience and level up, how skill
    /// levels respect Daggerfall's 95/100 mastery cap, how custom skills count toward character
    /// level-ups, and how player reflexes and Governing Attributes scaling affect progression.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Before running any test, this suite snapshots the player's reflexes, vanilla skills,
    /// level-up skill sums, and character creation slots, then restores everything afterward so
    /// the active game session is left completely unchanged.
    /// </para>
    /// <para>
    /// Test Matrix Overview:
    /// </para>
    /// <code>
    /// +---------+----------------------------------------------------+---------------------------------------+
    /// | Section | What Is Tested                                     | Where to Find It                      |
    /// +---------+----------------------------------------------------+---------------------------------------+
    /// | 2A      | Defaulting zero or negative advancement speeds     | Suite02_ThresholdAndMasteryTests.cs   |
    /// |         | safely back to 1.0x                                |                                       |
    /// +---------+----------------------------------------------------+---------------------------------------+
    /// | 2B      | Matching vanilla Daggerfall level-up math and      | Suite02_ThresholdAndMasteryTests.cs   |
    /// |         | scaling practice uses across all 5 Reflex tiers    |                                       |
    /// +---------+----------------------------------------------------+---------------------------------------+
    /// | 2C      | Advancing by +1 level only when practice uses meet | Suite02_ThresholdAndMasteryTests.cs   |
    /// |         | the threshold and resetting leftover uses to 0     |                                       |
    /// +---------+----------------------------------------------------+---------------------------------------+
    /// | 2D      | Blocking hidden skills from leveling up until they | Suite02_ThresholdAndMasteryTests.cs   |
    /// |         | are unlocked and wiping pre-unlock practice uses   |                                       |
    /// +---------+----------------------------------------------------+---------------------------------------+
    /// | 2E      | Enforcing Daggerfall's 95/100 skill cap until a    | Suite02_ThresholdAndMasteryTests.cs   |
    /// |         | Primary skill reaches 100 mastery                  |                                       |
    /// +---------+----------------------------------------------------+---------------------------------------+
    /// | 2F      | Pooling top skills (3 Primary, 2 Major, 1 Minor)   | Suite02_CareerPoolingAndLevelSyncTests|
    /// |         | toward character level-up and mid-save registration| .cs                                   |
    /// +---------+----------------------------------------------------+---------------------------------------+
    /// | 2G      | Verifying 3,000 formula combinations across        | Suite02_FormulaMatrixAndReflexesTests |
    /// |         | Standard and Penwick Governing Attributes math     | .cs                                   |
    /// +---------+----------------------------------------------------+---------------------------------------+
    /// </code>
    /// </remarks>
    /// <seealso cref="Suite02_ThresholdAndMasteryTests"/>
    /// <seealso cref="Suite02_CareerPoolingAndLevelSyncTests"/>
    /// <seealso cref="Suite02_FormulaMatrixAndReflexesTests"/>
    internal static class Suite02_AdvancementAndLevelSyncTests
    {
        /// <summary>
        /// Executes all Suite 02 sections (2A through 2G) sequentially and restores pre-test player state.
        /// </summary>
        /// <returns>
        /// A <see cref="SuiteOutcome"/> containing total checks executed, passed count, and failure descriptions.
        /// </returns>
        internal static SuiteOutcome Run()
        {
            int passed = 0;
            int total = 0;
            var failures = new List<string>();
            CustomSkillFrameworkMod.LogTrace("[Suite02] Starting exhaustive Advancement Math, Mastery Cap & Level Sync tests...");
            CleanupSuite02Artifacts();

            // Snapshot active player state so reflexes, vanilla skills, and level-up sums are restored afterward
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            bool wasReadyToLevel = player != null && player.ReadyToLevelUp;
            List<DFCareer.Skills> origPlaceholders = CharacterCreationStaging.ExportPlaceholderCareerSkills();
            (int origCurSum, int origStartSum) = player != null
                ? SkillAdvancementFormulas.GetLevelUpSkillSums(player)
                : (0, 0);
            PlayerReflexes origReflexes = player != null ? player.Reflexes : PlayerReflexes.Average;
            short[] origVanillaSkills = CaptureVanillaSkills(player);

            try
            {
                // Sections 2A-2E: Advancement multipliers, vanilla formula parity, thresholds, hidden suppression, and 95/100 mastery cap
                Suite02_ThresholdAndMasteryTests.Run(player, ref passed, ref total, failures);

                // Section 2F: 6-skill career pooling (Top 3 Primary, Top 2 Major, Top 1 Minor) and level-up sum sync
                Suite02_CareerPoolingAndLevelSyncTests.Run(ref passed, ref total, failures);

                // Section 2G: 3,000-case Standard & Penwick Governing Attributes matrix + all 5 PlayerReflexes thresholds
                Suite02_FormulaMatrixAndReflexesTests.Run(ref passed, ref total, failures);
            }
            catch (Exception ex)
            {
                CustomSkillTestHarness.RecordException("Suite02", ex, ref total, failures);
            }
            finally
            {
                CleanupSuite02Artifacts();
                CharacterCreationStaging.SetPlaceholderCareerSkills(origPlaceholders);
                RestorePlayerState(player, origReflexes, origVanillaSkills, origCurSum, origStartSum, wasReadyToLevel);
                CustomSkillFrameworkMod.LogTrace($"[Suite02] Completed ({passed}/{total} checks passed).");
            }

            return new SuiteOutcome
            {
                Name = "2. Advancement Math, Mastery Cap & Level Sync",
                Passed = passed,
                Total = total,
                Failures = failures
            };
        }

        /// <summary>
        /// Unregisters all temporary test skills used across Suite 02.
        /// </summary>
        internal static void CleanupSuite02Artifacts()
        {
            CustomSkillTestHarness.CleanupTestArtifacts();
            CustomSkillRegistry.Unregister(Suite02_CareerPoolingAndLevelSyncTests.TestSkillC);
            CustomSkillRegistry.Unregister(Suite02_CareerPoolingAndLevelSyncTests.TestSkillD);
            CustomSkillRegistry.Unregister(Suite02_CareerPoolingAndLevelSyncTests.TestMidSavePrim);
            CustomSkillRegistry.Unregister(Suite02_FormulaMatrixAndReflexesTests.TestMatrixSkill);
        }

        /// <summary>
        /// Snapshots all permanent vanilla skill values from <paramref name="player"/>.
        /// </summary>
        private static short[] CaptureVanillaSkills(PlayerEntity player)
        {
            var snapshot = new short[DaggerfallSkills.Count];
            if (player?.Skills == null)
                return snapshot;

            for (int i = 0; i < DaggerfallSkills.Count; i++)
                snapshot[i] = player.Skills.GetPermanentSkillValue(i);
            return snapshot;
        }

        /// <summary>
        /// Restores reflexes, permanent vanilla skills, level-up sums, and level-up popup state onto <paramref name="player"/>.
        /// </summary>
        private static void RestorePlayerState(
            PlayerEntity player,
            PlayerReflexes origReflexes,
            short[] origVanillaSkills,
            int origCurSum,
            int origStartSum,
            bool wasReadyToLevel)
        {
            if (player == null)
                return;

            player.Reflexes = origReflexes;
            if (player.Skills != null && origVanillaSkills != null)
            {
                for (int i = 0; i < DaggerfallSkills.Count; i++)
                    player.Skills.SetPermanentSkillValue(i, origVanillaSkills[i]);
            }

            FieldInfo curSumField = typeof(PlayerEntity).GetField(DfuReflectionKeys.FIELD_CURRENT_LEVEL_UP_SKILL_SUM, BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo startSumField = typeof(PlayerEntity).GetField(DfuReflectionKeys.FIELD_STARTING_LEVEL_UP_SKILL_SUM, BindingFlags.Instance | BindingFlags.NonPublic);
            curSumField?.SetValue(player, origCurSum);
            startSumField?.SetValue(player, origStartSum);

            if (!wasReadyToLevel)
            {
                player.ReadyToLevelUp = false;
                Suite10_EndToEndUiCoroutineTests.ForceCloseAllNonHudWindows();
            }
        }
    }
}
