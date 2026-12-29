using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Registers all synchronous regression test suites (<c>Suites 01–09, 11–13, 15–16</c>),
    /// filters them by console keyword or suite number, and executes each suite inside a
    /// deterministic PRNG and exception-isolated harness.
    /// </summary>
    /// <seealso cref="CustomSkillTestRunner"/>
    /// <seealso cref="PostTestHealthMonitor"/>
    internal static class CustomSkillTestSuiteCatalog
    {
        private const int SYNC_SUITE_PRNG_SEED_BASE = 10000;

        /// <summary>
        /// Returns the ordered catalog of synchronous automated regression suites.
        /// </summary>
        /// <returns>Array of <see cref="NamedSuite"/> descriptors.</returns>
        internal static NamedSuite[] GetRegisteredSyncSuites()
        {
            return new NamedSuite[]
            {
                new NamedSuite { Number = 1, Key = "registry", Runner = Suite01_RegistryCreationAndSaveTests.Run },
                new NamedSuite { Number = 2, Key = "advancement", Runner = Suite02_AdvancementAndLevelSyncTests.Run },
                new NamedSuite { Number = 3, Key = "modifiers", Runner = Suite03_ModifiersAndSkillChecksTests.Run },
                new NamedSuite { Number = 4, Key = "triggers", Runner = Suite04_TriggersCompositesAndVanillaTests.Run },
                new NamedSuite { Number = 5, Key = "hidden", Runner = Suite05_HiddenSkillsAndAutoPacifyTests.Run },
                new NamedSuite { Number = 6, Key = "guild", Runner = Suite06_GuildRegistryAndPromotionTests.Run },
                new NamedSuite { Number = 7, Key = "enchant", Runner = Suite07_EnchantmentsLootAndBooksTests.Run },
                new NamedSuite { Number = 8, Key = "reflection", Runner = Suite08_ReflectionBindingsHealthTests.Run },
                new NamedSuite { Number = 9, Key = "compat", Runner = Suite09_ThirdPartyCompatibilitiesTests.Run },
                new NamedSuite { Number = 11, Key = "material", Runner = Suite11_MaterialApiTests.Run },
                new NamedSuite { Number = 12, Key = "combat", Runner = Suite12_LivePhysicalCombatTests.Run },
                new NamedSuite { Number = 13, Key = "magic", Runner = Suite13_LiveMagicTests.Run },
                new NamedSuite { Number = 15, Key = "sva", Runner = Suite15_SvaCompatTests.Run },
                new NamedSuite { Number = 16, Key = "pcao", Runner = Suite16_PcaoCompatTests.Run },
                new NamedSuite { Number = 17, Key = "vampire", Runner = Suite17_VampireTransformationTests.Run, OptInOnly = true }
            };
        }

        /// <summary>
        /// Executes all synchronous suites matching <paramref name="filter"/>, appends formatted
        /// pass/fail lines to <paramref name="report"/>, and logs errors for any failed assertions.
        /// </summary>
        /// <param name="filter">Normalized filter string (empty, <c>"all"</c>, <c>"ui"</c>, suite number, or keyword).</param>
        /// <param name="report">Output <see cref="StringBuilder"/> receiving per-suite results.</param>
        /// <param name="totalPassed">Cumulative passing check count across executed suites.</param>
        /// <param name="totalChecks">Cumulative total check count across executed suites.</param>
        /// <param name="failedSuites">Number of executed suites with at least one failed assertion or exception.</param>
        /// <returns>The count of synchronous suites executed.</returns>
        /// <summary>
        /// Returns all registered synchronous suites matching <paramref name="filter"/>,
        /// respecting <see cref="NamedSuite.OptInOnly"/> exclusions on default <c>all</c>/<c>ui</c> runs.
        /// </summary>
        internal static List<NamedSuite> GetMatchingSyncSuites(string filter)
        {
            bool filterMatchesAllSync = string.IsNullOrEmpty(filter) ||
                                        string.Equals(filter, CustomSkillTestRunner.FILTER_ALL, StringComparison.OrdinalIgnoreCase) ||
                                        string.Equals(filter, CustomSkillTestRunner.FILTER_UI, StringComparison.OrdinalIgnoreCase);

            NamedSuite[] allSuites = GetRegisteredSyncSuites();
            var matching = new List<NamedSuite>(allSuites.Length);
            for (int i = 0; i < allSuites.Length; i++)
            {
                NamedSuite s = allSuites[i];
                bool explicitMatch = !string.IsNullOrEmpty(filter) &&
                                     (string.Equals(filter, s.Number.ToString(), StringComparison.OrdinalIgnoreCase) ||
                                      s.Key.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0);
                bool shouldRun = s.OptInOnly ? explicitMatch : (filterMatchesAllSync || explicitMatch);
                if (shouldRun)
                    matching.Add(s);
            }
            return matching;
        }

        /// <summary>
        /// Executes a single synchronous <see cref="NamedSuite"/>, formats its pass/fail lines,
        /// logs any failures, and accumulates totals.
        /// </summary>
        internal static string ExecuteSingleSyncSuite(
            NamedSuite suite,
            ref int totalPassed,
            ref int totalChecks,
            ref int failedSuites)
        {
            var sb = new StringBuilder();
            var suiteWatch = Stopwatch.StartNew();
            SuiteOutcome outcome = ExecuteSuiteSafely(suite);
            suiteWatch.Stop();

            totalPassed += outcome.Passed;
            totalChecks += outcome.Total;

            bool suitePassed = IsSuiteOutcomePassed(outcome);
            if (!suitePassed)
                failedSuites++;

            string tag = suitePassed ? "[PASS]" : "[FAIL]";
            sb.Append($"{tag} {outcome.Name} ({outcome.Passed}/{outcome.Total} checks, {suiteWatch.ElapsedMilliseconds}ms)");

            if (outcome.Failures != null)
            {
                for (int f = 0; f < outcome.Failures.Count; f++)
                {
                    sb.AppendLine();
                    sb.Append($"       -> {outcome.Failures[f]}");
                    UnityEngine.Debug.LogError($"[CustomSkillFramework][TEST FAIL] {outcome.Name}: {outcome.Failures[f]}");
                }
            }

            return sb.ToString();
        }

        internal static int RunFilteredSyncSuites(
            string filter,
            StringBuilder report,
            out int totalPassed,
            out int totalChecks,
            out int failedSuites)
        {
            totalPassed = 0;
            totalChecks = 0;
            failedSuites = 0;

            List<NamedSuite> matching = GetMatchingSyncSuites(filter);
            bool prevVerbose = CustomSkillFrameworkMod.VerboseLogging;
            CustomSkillFrameworkMod.VerboseLogging = false;
            CustomTomeOfBattleCompat.BeginTestSuiteIsolation();
            CustomCombatEventHandlerCompat.BeginTestSuiteIsolation();
            CustomMaterialLootHook.BeginTestSuiteIsolation();

            try
            {
                for (int i = 0; i < matching.Count; i++)
                {
                    string suiteLine = ExecuteSingleSyncSuite(matching[i], ref totalPassed, ref totalChecks, ref failedSuites);
                    report.AppendLine(suiteLine);
                }
            }
            finally
            {
                CustomMaterialLootHook.EndTestSuiteIsolation();
                CustomCombatEventHandlerCompat.EndTestSuiteIsolation();
                CustomTomeOfBattleCompat.EndTestSuiteIsolation();
                CustomSkillFrameworkMod.VerboseLogging = prevVerbose;
            }


            return matching.Count;
        }

        /// <summary>
        /// Determines whether a <see cref="SuiteOutcome"/> represents a clean pass (all checks passed
        /// and zero recorded failure messages).
        /// </summary>
        internal static bool IsSuiteOutcomePassed(SuiteOutcome outcome)
        {
            return outcome.Passed == outcome.Total &&
                   (outcome.Failures == null || outcome.Failures.Count == 0);
        }

        /// <summary>
        /// Formats the final summary line reporting cumulative pass/check totals, failed suites,
        /// and elapsed wall-clock milliseconds.
        /// </summary>
        internal static string FormatRunnerSummary(int totalPassed, int totalChecks, int ranCount, int failedSuites, long elapsedMs)
        {
            if (failedSuites > 0 || totalPassed != totalChecks)
            {
                int failedChecks = Mathf.Max(0, totalChecks - totalPassed);
                return $"Summary: {totalPassed}/{totalChecks} synchronous checks passed ({failedChecks} failed across {failedSuites}/{ranCount} suite(s)) in {elapsedMs}ms.";
            }
            return $"Summary: {totalPassed}/{totalChecks} synchronous checks passed across {ranCount} suite(s) in {elapsedMs}ms.";
        }

        /// <summary>
        /// Invokes a synchronous <see cref="NamedSuite"/> delegate inside a <see langword="try"/>/<see langword="catch"/>
        /// guard with a deterministic per-suite PRNG seed so unhandled exceptions are recorded cleanly.
        /// </summary>
        private static SuiteOutcome ExecuteSuiteSafely(NamedSuite suite)
        {
            PostTestHealthMonitor.SetPhase($"SyncSuite.{suite.Number}.{suite.Key}");
            PlayerEntity livePlayer = GameManager.Instance?.PlayerEntity;
            bool deathBefore = GameManager.Instance?.PlayerDeath != null &&
                               GameManager.Instance.PlayerDeath.DeathInProgress;
            UnityEngine.Random.State prevRng = CustomSkillTestHarness.BeginDeterministicRng(SYNC_SUITE_PRNG_SEED_BASE + suite.Number);

            try
            {
                SuiteOutcome outcome = suite.Runner();
                if (outcome.Failures == null)
                    outcome.Failures = new List<string>();

                bool deathAfter = GameManager.Instance?.PlayerDeath != null &&
                                  GameManager.Instance.PlayerDeath.DeathInProgress;
                int hpAfter = livePlayer != null ? livePlayer.CurrentHealth : -1;
                if ((!deathBefore && deathAfter) || (livePlayer != null && hpAfter <= 0))
                {
                    UnityEngine.Debug.LogError(
                        $"[CustomSkillFramework][HealthDiag] SyncSuite.{suite.Number}.{suite.Key} triggered player death! " +
                        $"deathInProgress={deathBefore}->{deathAfter}, hpAfter={hpAfter}/{livePlayer?.MaxHealth ?? -1}");
                }
                return outcome;
            }
            catch (Exception ex)
            {
                int total = 0;
                var failures = new List<string>();
                CustomSkillTestHarness.RecordException($"{suite.Number}. {suite.Key}", ex, ref total, failures);
                return new SuiteOutcome
                {
                    Name = $"{suite.Number}. {suite.Key}",
                    Passed = 0,
                    Total = total,
                    Failures = failures
                };
            }
            finally
            {
                CustomSkillTestHarness.RestoreRng(prevRng);
            }
        }
    }
}