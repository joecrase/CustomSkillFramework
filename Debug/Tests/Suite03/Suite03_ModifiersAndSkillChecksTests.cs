using System;
using System.Collections.Generic;

namespace CustomSkillFramework
{
    /// <summary>
    /// Runs Suite 03, which tests temporary skill buffs and drains (modifiers) as well as
    /// skill check dice rolls (<c>RollSkillCheck</c>), verifying how buffs stack or replace
    /// one another, expire over game time, clamp skill levels, and award practice uses on rolls.
    /// </summary>
    /// <remarks>
    /// <para>
    /// All temporary test skills and modifiers created during Suite 03 are cleaned up
    /// unconditionally in <c>finally</c> so the active game session is left unchanged.
    /// </para>
    /// <para>
    /// Test Matrix Overview:
    /// </para>
    /// <code>
    /// +---------+----------------------------------------------------+---------------------------------------+
    /// | Section | What Is Tested                                     | Where to Find It                      |
    /// +---------+----------------------------------------------------+---------------------------------------+
    /// | 3A      | Rejecting modifiers on unknown/blank skills and    | Suite03_SkillModifierTests.cs         |
    /// |         | defaulting blank source IDs to "GenericMod"        |                                       |
    /// +---------+----------------------------------------------------+---------------------------------------+
    /// | 3B      | Replacing same-source buffs, stacking distinct     | Suite03_SkillModifierTests.cs         |
    /// |         | sources, removing on 0, and clearing all buffs     |                                       |
    /// +---------+----------------------------------------------------+---------------------------------------+
    /// | 3C      | Clamping modified skill levels between 1 and 200   | Suite03_SkillModifierTests.cs         |
    /// |         | without changing the underlying base skill         |                                       |
    /// +---------+----------------------------------------------------+---------------------------------------+
    /// | 3D      | Expiring timed buffs after their duration ends and | Suite03_SkillModifierTests.cs         |
    /// |         | extending duration when refreshed                  |                                       |
    /// +---------+----------------------------------------------------+---------------------------------------+
    /// | 3E      | Rolling skill checks with 5%-95% chance bounds,    | Suite03_SkillCheckRollTests.cs        |
    /// |         | fortified bonuses, and success/fail practice uses  |                                       |
    /// +---------+----------------------------------------------------+---------------------------------------+
    /// </code>
    /// </remarks>
    /// <seealso cref="Suite03_SkillModifierTests"/>
    /// <seealso cref="Suite03_SkillCheckRollTests"/>
    internal static class Suite03_ModifiersAndSkillChecksTests
    {
        /// <summary>
        /// Executes all Suite 03 sections (3A through 3E) sequentially and cleans up test artifacts.
        /// </summary>
        /// <returns>
        /// A <see cref="SuiteOutcome"/> containing total checks executed, passed count, and failure descriptions.
        /// </returns>
        internal static SuiteOutcome Run()
        {
            int passed = 0;
            int total = 0;
            var failures = new List<string>();
            CustomSkillFrameworkMod.LogTrace("[Suite03] Starting exhaustive Modifiers & RollSkillCheck tests...");
            CustomSkillTestHarness.CleanupTestArtifacts();

            try
            {
                // Sections 3A-3D: Validation guards, stacking/replacement, 1..200 clamping, and timed expiration
                Suite03_SkillModifierTests.Run(ref passed, ref total, failures);

                // Section 3E: RollSkillCheck chance clamping, fortified stats, IncludeStats, and practice tallies
                Suite03_SkillCheckRollTests.Run(ref passed, ref total, failures);
            }
            catch (Exception ex)
            {
                CustomSkillTestHarness.RecordException("Suite03", ex, ref total, failures);
            }
            finally
            {
                CustomSkillTestHarness.CleanupTestArtifacts();
                CustomSkillFrameworkMod.LogTrace($"[Suite03] Completed ({passed}/{total} checks passed).");
            }

            return new SuiteOutcome
            {
                Name = "3. Modifiers & RollSkillCheck",
                Passed = passed,
                Total = total,
                Failures = failures
            };
        }
    }
}
