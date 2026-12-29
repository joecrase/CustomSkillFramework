using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Runs Suite 01, which tests the core lifecycle of custom skills: registering new skills,
    /// assigning starting tiers during character creation, saving and loading progress in save files,
    /// and reading skill settings from mod messages.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Before running any test, this suite takes a snapshot of the player's current save data,
    /// vanilla skills, and character creation slots, then restores everything afterward so the active
    /// game session is left completely unchanged.
    /// </para>
    /// <para>
    /// Test Matrix Overview:
    /// </para>
    /// <code>
    /// +---------+----------------------------------------------------+---------------------------------------+
    /// | Section | What Is Tested                                     | Where to Find It                      |
    /// +---------+----------------------------------------------------+---------------------------------------+
    /// | 1A      | Rejecting invalid skill registrations and          | Suite01_RegistrationAndTiersTests.cs  |
    /// |         | defaulting missing governing stats to Intelligence |                                       |
    /// +---------+----------------------------------------------------+---------------------------------------+
    /// | 1B      | Reading skill settings from mod messages, inline   | Suite01_RegistrationAndTiersTests.cs  |
    /// |         | triggers/guilds, and blocking duplicate skills     |                                       |
    /// +---------+----------------------------------------------------+---------------------------------------+
    /// | 1C      | Setting skill tiers (Misc, Minor, Major, Primary)  | Suite01_RegistrationAndTiersTests.cs  |
    /// |         | and adding or clamping skill practice uses         |                                       |
    /// +---------+----------------------------------------------------+---------------------------------------+
    /// | 1D      | Applying character creation skill tiers, starting  | Suite01_CreationAndSaveTests.cs       |
    /// |         | bonuses (clamped 1-100), and biography adjustments |                                       |
    /// +---------+----------------------------------------------------+---------------------------------------+
    /// | 1E      | Saving and loading custom skill data to JSON,      | Suite01_CreationAndSaveTests.cs       |
    /// |         | resetting on new game, and migrating old saves     |                                       |
    /// +---------+----------------------------------------------------+---------------------------------------+
    /// | 1F      | Mapping all skill, guild, and trigger fields from  | Suite01_SchemaAndHelpersTests.cs      |
    /// |         | dictionaries and querying/modifying skills via API |                                       |
    /// +---------+----------------------------------------------------+---------------------------------------+
    /// | 1G      | Parsing comma-separated lists, arrays, number      | Suite01_SchemaAndHelpersTests.cs      |
    /// |         | dictionaries, and enum names safely                |                                       |
    /// +---------+----------------------------------------------------+---------------------------------------+
    /// </code>
    /// </remarks>
    /// <seealso cref="Suite01_RegistrationAndTiersTests"/>
    /// <seealso cref="Suite01_CreationAndSaveTests"/>
    /// <seealso cref="Suite01_SchemaAndHelpersTests"/>
    internal static class Suite01_RegistryCreationAndSaveTests
    {
        /// <summary>
        /// Executes all Suite 01 sections (1A through 1G) sequentially and restores pre-test save and player state.
        /// </summary>
        /// <returns>
        /// A <see cref="SuiteOutcome"/> containing total checks executed, passed count, and failure descriptions.
        /// </returns>
        internal static SuiteOutcome Run()
        {
            int passed = 0;
            int total = 0;
            var failures = new List<string>();
            CustomSkillFrameworkMod.LogTrace("[Suite01] Starting exhaustive Registry, Creation & Save tests...");
            if (CustomSkillRegistry.Definitions.ContainsKey(CustomSkillTestHarness.TestSkillA) ||
                CustomSkillRegistry.Definitions.ContainsKey(CustomSkillTestHarness.TestSkillB))
            {
                CustomSkillTestHarness.CleanupTestArtifacts();
            }

            // Capture pre-test snapshots so live save state and vanilla player skills are untouched after the suite runs
            List<DFCareer.Skills> origPlaceholders = CharacterCreationStaging.ExportPlaceholderCareerSkills();
            List<DFCareer.Skills> origLegacyBackfills = CharacterCreationStaging.ExportLegacyBackfilledCareerSkills();
            PlayerEntity livePlayer = GameManager.Instance?.PlayerEntity;
            short[] origAllSkills = CapturePlayerPermanentSkills(livePlayer);
            var saveInterface = new CustomSkillSaveData();
            object exportedBlob = saveInterface.GetSaveData();
            ulong testItemUid = 0;

            try
            {
                // Sections 1A-1C: Registration guards, payload coercion, duplicate rollback, skill tiers, and TallySkill boundaries
                Suite01_RegistrationAndTiersTests.Run(ref passed, ref total, failures);

                // Sections 1D-1E: Character creation staging, biography deltas, save JSON round-trip, and legacy migration
                Suite01_CreationAndSaveTests.Run(saveInterface, ref testItemUid, ref passed, ref total, failures);

                // Sections 1F-1G: Single-source-of-truth DefinitionFieldMapper, query/modifier ModMessages, and collection helpers
                Suite01_SchemaAndHelpersTests.Run(ref passed, ref total, failures);
            }
            catch (Exception ex)
            {
                CustomSkillTestHarness.RecordException("Suite01", ex, ref total, failures);
            }
            finally
            {
                // Restore save state, vanilla skills, test item enchantments, and placeholder/legacy career skills unconditionally
                saveInterface.RestoreSaveData(exportedBlob);
                RestorePlayerPermanentSkills(livePlayer, origAllSkills);
                if (testItemUid != 0)
                    CustomSkillEnchantmentRegistry.RemoveItemEnchantments(testItemUid);
                CharacterCreationStaging.SetPlaceholderCareerSkills(origPlaceholders);
                CharacterCreationStaging.SetLegacyBackfilledCareerSkills(origLegacyBackfills);
                CustomSkillTestHarness.CleanupTestArtifacts();
                CustomSkillFrameworkMod.LogTrace($"[Suite01] Completed ({passed}/{total} checks passed).");
            }

            return new SuiteOutcome
            {
                Name = "1. Registry, Creation Bonuses & Save Round-Trip",
                Passed = passed,
                Total = total,
                Failures = failures
            };
        }
        /// <summary>
        /// Snapshots all permanent vanilla skill values from the active <see cref="PlayerEntity"/>.
        /// </summary>
        /// <param name="player">The live player entity, or <c>null</c> if unavailable.</param>
        /// <returns>An array of permanent skill values indexed by skill ID, or <c>null</c> if no player exists.</returns>
        private static short[] CapturePlayerPermanentSkills(PlayerEntity player)
        {
            if (player?.Skills == null)
                return null;

            short[] snapshot = new short[DaggerfallSkills.Count];
            for (int sIdx = 0; sIdx < DaggerfallSkills.Count; sIdx++)
                snapshot[sIdx] = player.Skills.GetPermanentSkillValue(sIdx);
            return snapshot;
        }

        /// <summary>
        /// Restores previously captured permanent vanilla skill values onto the active <see cref="PlayerEntity"/>.
        /// </summary>
        /// <param name="player">The live player entity to restore.</param>
        /// <param name="snapshot">The skill snapshot produced by <see cref="CapturePlayerPermanentSkills"/>.</param>
        private static void RestorePlayerPermanentSkills(PlayerEntity player, short[] snapshot)
        {
            if (player?.Skills == null || snapshot == null)
                return;

            for (int sIdx = 0; sIdx < DaggerfallSkills.Count; sIdx++)
                player.Skills.SetPermanentSkillValue(sIdx, snapshot[sIdx]);
        }
    }
}
