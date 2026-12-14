using System;
using System.Collections.Generic;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    /// <summary>
    /// Runs Suite 07, which tests custom skill item enchantments, equipped gear bonus syncing,
    /// magic loot generation, and readable skill books that train custom skills when studied.
    /// </summary>
    /// <remarks>
    /// <para>
    /// All temporary rings, amulets, skill books, loot caches, and UI message boxes created
    /// during Suite 07 are cleaned up unconditionally in <c>finally</c> so the active game
    /// session is left completely unchanged.
    /// </para>
    /// <para>
    /// Test Matrix Overview:
    /// </para>
    /// <code>
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | Section | What Is Tested                                     | Where to Find It                       |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 7A      | Enchanting items with custom skill bonuses,        | Suite07_EnchantmentApiAndEquipSyncTests|
    /// |         | equipping/breaking gear, and ItemMaker stacking    | .cs                                    |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 7B      | Filtering loot pools, generating magic items, and  | Suite07_LootHookAndProbabilityTests.cs |
    /// |         | converting loot collections without duplicates     |                                        |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 7C      | Registering custom skill books, checking tier caps,| Suite07_SkillBookServiceAndReadingTests|
    /// |         | creating books, and reading/shattering books       | .cs                                    |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// </code>
    /// </remarks>
    /// <seealso cref="Suite07_EnchantmentApiAndEquipSyncTests"/>
    /// <seealso cref="Suite07_LootHookAndProbabilityTests"/>
    /// <seealso cref="Suite07_SkillBookServiceAndReadingTests"/>
    internal static class Suite07_EnchantmentsLootAndBooksTests
    {
        /// <summary>
        /// Executes all Suite 07 sections (7A through 7C) sequentially and cleans up test artifacts.
        /// </summary>
        /// <returns>
        /// A <see cref="SuiteOutcome"/> containing total checks executed, passed count, and failure descriptions.
        /// </returns>
        internal static SuiteOutcome Run()
        {
            int passed = 0;
            int total = 0;
            var failures = new List<string>();
            CleanupAllSuite07Artifacts();

            try
            {
                CustomSkillFrameworkMod.LogTrace("[Suite07] Starting Enchantments, Equip Sync, Loot & Skill Books exhaustive tests...");

                // Section 7A: Item enchantments, save export/import, equip sync, broken gear suspension, and ItemMaker stacking
                Suite07_EnchantmentApiAndEquipSyncTests.Run(ref passed, ref total, failures);

                // Section 7B: Loot & book pool filtering, conversion probability, magic item creation, and loot deduplication
                Suite07_LootHookAndProbabilityTests.Run(ref passed, ref total, failures);

                // Section 7C: Skill book registration, tier caps, deterministic hashing, creation, and reading lifecycle
                Suite07_SkillBookServiceAndReadingTests.Run(ref passed, ref total, failures);

                CustomSkillFrameworkMod.LogTrace($"[Suite07] Completed ({passed}/{total} checks passed).");
            }
            catch (Exception ex)
            {
                CustomSkillTestHarness.RecordException("Suite07", ex, ref total, failures);
            }
            finally
            {
                CleanupAllSuite07Artifacts();
            }

            return new SuiteOutcome
            {
                Name = "7. Enchantments, Equip Sync, Loot & Books",
                Passed = passed,
                Total = total,
                Failures = failures
            };
        }

        /// <summary>
        /// Clears processed loot caches, temporary test skills/enchantments, and open message popups.
        /// </summary>
        internal static void CleanupAllSuite07Artifacts()
        {
            CustomSkillLootHook.ClearProcessedCache();
            CustomSkillTestHarness.CleanupTestArtifacts();
            while (DaggerfallUI.UIManager.TopWindow is DaggerfallMessageBox)
                DaggerfallUI.UIManager.PopWindow();
        }
    }
}
