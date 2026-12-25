using System;
using System.Collections.Generic;

namespace CustomSkillFramework
{
    /// <summary>
    /// Runs Suite 08, which audits the internal health of the framework's reflection hooks,
    /// third-party mod bindings, compiled type loading, `.dfmod.json` file manifest parity,
    /// and test runner exception reporting.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This suite is read-only and does not mutate player save data, skills, or inventory.
    /// </para>
    /// <para>
    /// Test Matrix Overview:
    /// </para>
    /// <code>
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | Section | What Is Tested                                     | Where to Find It                       |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 8A      | Verifying private Daggerfall Unity fields and      | Suite08_DfuAndThirdPartyReflection     |
    /// |         | methods used by our UI, guild, and combat hooks    | Tests.cs                               |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 8B      | Verifying reflection bindings for optional mods    | Suite08_DfuAndThirdPartyReflection     |
    /// |         | (Roleplay Realism, Viewable Skill Progress, TSO)   | Tests.cs                               |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 8C      | Checking that all 10 core framework types compile  | Suite08_ManifestAndRunnerHealthTests   |
    /// |         | and every .cs file matches the .dfmod.json manifest| .cs                                    |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 8D      | Confirming the test runner catches exceptions,     | Suite08_ManifestAndRunnerHealthTests   |
    /// |         | isolates failing sections, and summarizes failures | .cs                                    |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// </code>
    /// </remarks>
    /// <seealso cref="Suite08_DfuAndThirdPartyReflectionTests"/>
    /// <seealso cref="Suite08_ManifestAndRunnerHealthTests"/>
    internal static class Suite08_ReflectionBindingsHealthTests
    {
        /// <summary>
        /// Executes all Suite 08 sections (8A through 8D) sequentially.
        /// </summary>
        /// <returns>
        /// A <see cref="SuiteOutcome"/> containing total checks executed, passed count, and failure descriptions.
        /// </returns>
        internal static SuiteOutcome Run()
        {
            int passed = 0;
            int total = 0;
            var failures = new List<string>();

            try
            {
                CustomSkillFrameworkMod.LogTrace("[Suite08] Starting DFU & Third-Party Reflection Bindings Health audit...");

                // Sections 8A-8B: Private Daggerfall Unity fields/methods & optional third-party mod bindings
                Suite08_DfuAndThirdPartyReflectionTests.Run(ref passed, ref total, failures);

                // Sections 8C-8D: Compiled core types, .dfmod.json manifest parity, and test runner exception handling
                Suite08_ManifestAndRunnerHealthTests.Run(ref passed, ref total, failures);

                CustomSkillFrameworkMod.LogTrace($"[Suite08] Completed ({passed}/{total} checks passed).");
            }
            catch (Exception ex)
            {
                CustomSkillTestHarness.RecordException("Suite08", ex, ref total, failures);
            }

            return new SuiteOutcome
            {
                Name = "8. DFU Reflection Bindings Health",
                Passed = passed,
                Total = total,
                Failures = failures
            };
        }
    }
}
