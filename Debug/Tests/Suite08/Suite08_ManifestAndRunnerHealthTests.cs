using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    /// <summary>
    /// Audits compiled framework type resolution, <c>.dfmod.json</c> file manifest parity,
    /// and test runner exception/failure reporting across Sections 8C and 8D.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Sections 8C-8D):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 8C.1    | Checking ModInstance &amp; ModInfo.Files list  | ModInstance is loaded with a non-empty file list |
    /// | 8C.2    | Resolving all 10 core compiled C# types    | All 10 core types resolve in source &amp; .dfmod mode|
    /// | 8C.3    | Comparing .dfmod.json files vs disk .cs    | Every manifest file exists; no .cs file omitted  |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 8D.1    | Unwrapping TargetInvocationException errors| Logs inner exception type, message &amp; stack frame |
    /// | 8D.2    | Running Section 2 after Section 1 throws   | Isolates failure and still executes Section 2    |
    /// | 8D.3    | Aggregating suite outcomes with failures   | Never reports all-passed when Failures.Count &gt; 0 |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite08_ManifestAndRunnerHealthTests
    {
        /// <summary>
        /// Runs sections 8C and 8D sequentially.
        /// </summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            RunSection8C(ref passed, ref total, failures);
            RunSection8D(ref passed, ref total, failures);
        }

        /// <summary>
        /// Section 8C: Verifies compiled core type loading and bidirectional <c>CustomSkillFramework.dfmod.json</c> parity.
        /// </summary>
        private static void RunSection8C(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite08][8C] Auditing compiled types and .dfmod.json file manifest parity...");

            // 8C.1: ModInstance & ModInfo.Files presence
            Mod csfMod = CustomSkillFrameworkMod.ModInstance;
            bool modInfoOk = csfMod != null && csfMod.ModInfo != null && csfMod.ModInfo.Files != null && csfMod.ModInfo.Files.Count > 0;
            if (!modInfoOk)
                Debug.LogWarning("[8C.1-Diag] CustomSkillFrameworkMod.ModInstance or ModInfo.Files is missing/empty.");
            CustomSkillTestHarness.Assert(modInfoOk,
                "8C.1: CustomSkillFrameworkMod.ModInstance or ModInfo.Files is missing/empty", ref passed, ref total, failures);

            if (csfMod == null)
                return;

            const string modRootDir = "Assets/Game/Mods/CustomSkillFramework";
            bool isSourceMode = Directory.Exists(modRootDir);

            // 8C.2: Resolve all 10 core compiled CSF types in source mode or standalone .dfmod mode
            string[] coreCompiledTypes = CustomSkillTestConstants.CoreCompiledFrameworkTypes;
            for (int i = 0; i < coreCompiledTypes.Length; i++)
            {
                Type resolved = isSourceMode
                    ? ModCompatHelper.FindLoadedType(coreCompiledTypes[i])
                    : csfMod.GetCompiledType(coreCompiledTypes[i]);
                if (resolved == null)
                    Debug.LogWarning($"[8C.2-Diag] Failed to resolve core type '{coreCompiledTypes[i]}' (sourceMode={isSourceMode}).");
                CustomSkillTestHarness.Assert(resolved != null,
                    $"8C.2: Failed to resolve core CSF type '{coreCompiledTypes[i]}' (sourceMode={isSourceMode})", ref passed, ref total, failures);
            }

            // 8C.3: Bidirectional manifest <-> disk .cs file parity when running in source mode
            if (isSourceMode && csfMod.ModInfo?.Files != null)
                VerifyManifestDiskParity(csfMod.ModInfo.Files, modRootDir, ref passed, ref total, failures);
        }

        private static void VerifyManifestDiskParity(List<string> manifestFiles, string modRootDir, ref int passed, ref int total, List<string> failures)
        {
            var manifestSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i != manifestFiles.Count; i++)
            {
                string relPath = manifestFiles[i].Replace('\\', '/');
                manifestSet.Add(relPath);
                if (!File.Exists(relPath))
                    Debug.LogWarning($"[8C.3-Diag] Manifest file missing on disk: {relPath}");
                CustomSkillTestHarness.Assert(File.Exists(relPath),
                    $"8C.3: Manifest file missing on disk (.dfmod.json mismatch): {relPath}", ref passed, ref total, failures);
            }

            string[] diskCsFiles = Directory.GetFiles(modRootDir, "*.cs", SearchOption.AllDirectories);
            for (int i = 0; i != diskCsFiles.Length; i++)
            {
                string normDiskPath = diskCsFiles[i].Replace('\\', '/');
                if (normDiskPath.StartsWith("Assets/Game/Mods/CustomSkillFramework/Docs/", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (!manifestSet.Contains(normDiskPath))
                    Debug.LogWarning($"[8C.3-Diag] Source file on disk missing from .dfmod.json: {normDiskPath}");
                CustomSkillTestHarness.Assert(manifestSet.Contains(normDiskPath),
                    $"8C.3: Source file on disk missing from CustomSkillFramework.dfmod.json: {normDiskPath}", ref passed, ref total, failures);
            }
        }
        /// <summary>
        /// Section 8D: Verifies <see cref="CustomSkillTestHarness.RecordException"/> unwrapping,
        /// <see cref="CustomSkillTestHarness.RunSection"/> fault isolation, and
        /// <see cref="CustomSkillTestRunner"/> failure summary aggregation.
        /// </summary>
        private static void RunSection8D(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite08][8D] Auditing test runner exception unwrapping and failure summary aggregation...");

            // 8D.1: RecordException increments Total without incrementing Passed and unwraps TargetInvocationException
            int simPassed = 3;
            int simTotal = 3;
            var simFailures = new List<string>();
            var innerEx = new InvalidOperationException("Simulated inner boom");
            var wrappedEx = new TargetInvocationException(innerEx);

            CustomSkillTestHarness.RecordException("SimSuite", wrappedEx, ref simTotal, simFailures);

            bool exceptionRecorded =
                simPassed == 3 &&
                simTotal == 4 &&
                simFailures.Count == 1 &&
                simFailures[0].IndexOf("[SimSuite] InvalidOperationException: Simulated inner boom", StringComparison.Ordinal) >= 0 &&
                simFailures[0].IndexOf("(@ ", StringComparison.Ordinal) >= 0;
            if (!exceptionRecorded)
                Debug.LogWarning("[8D.1-Diag] RecordException failed to unwrap TargetInvocationException or update counters.");
            CustomSkillTestHarness.Assert(exceptionRecorded,
                "8D.1: RecordException failed to unwrap TargetInvocationException or format stack location", ref passed, ref total, failures);

            // 8D.2: RunSection catches an exception in section 1, increments Total, and still executes section 2
            int secPassed = 0;
            int secTotal = 0;
            var secFailures = new List<string>();
            bool secondSectionRan = false;

            CustomSkillTestHarness.RunSection("Sec1", () => throw new ArgumentException("Sec1 failure"), ref secTotal, secFailures);
            CustomSkillTestHarness.RunSection("Sec2", () =>
            {
                secondSectionRan = true;
                CustomSkillTestHarness.Assert(true, "Sec2 check", ref secPassed, ref secTotal, secFailures);
            }, ref secTotal, secFailures);

            bool sectionIsolationOk =
                secondSectionRan &&
                secPassed == 1 &&
                secTotal == 2 &&
                secFailures.Count == 1 &&
                secFailures[0].IndexOf("[Sec1] ArgumentException: Sec1 failure", StringComparison.Ordinal) >= 0;
            if (!sectionIsolationOk)
                Debug.LogWarning($"[8D.2-Diag] RunSection isolation failed: sec2Ran={secondSectionRan}, passed={secPassed}/{secTotal}.");
            CustomSkillTestHarness.Assert(sectionIsolationOk,
                "8D.2: RunSection failed to isolate exception in Sec1 and execute Sec2", ref passed, ref total, failures);

            // 8D.3: IsSuiteOutcomePassed and FormatRunnerSummary never report all-passed when Failures.Count > 0 or Passed < Total
            var deceptiveOutcome = new SuiteOutcome
            {
                Name = "DeceptiveSuite",
                Passed = 5,
                Total = 5,
                Failures = new List<string> { "Exception: boom" }
            };
            var cleanOutcome = new SuiteOutcome
            {
                Name = "CleanSuite",
                Passed = 5,
                Total = 5,
                Failures = new List<string>()
            };

            string failSummary = CustomSkillTestRunner.FormatRunnerSummary(10, 11, 2, 1, 12);
            string passSummary = CustomSkillTestRunner.FormatRunnerSummary(10, 10, 2, 0, 12);

            bool runnerAggregationOk =
                !CustomSkillTestRunner.IsSuiteOutcomePassed(deceptiveOutcome) &&
                CustomSkillTestRunner.IsSuiteOutcomePassed(cleanOutcome) &&
                failSummary.IndexOf("1 failed across 1/2 suite(s)", StringComparison.Ordinal) >= 0 &&
                passSummary.IndexOf("10/10 synchronous checks passed across 2 suite(s)", StringComparison.Ordinal) >= 0;
            if (!runnerAggregationOk)
                Debug.LogWarning($"[8D.3-Diag] Runner aggregation failed: failSummary='{failSummary}', passSummary='{passSummary}'.");
            CustomSkillTestHarness.Assert(runnerAggregationOk,
                "8D.3: TestRunner outcome validation or summary formatting failed", ref passed, ref total, failures);
        }
    }
}

