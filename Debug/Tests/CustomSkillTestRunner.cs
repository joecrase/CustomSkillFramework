using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using UnityEngine;

namespace CustomSkillFramework
{
    public class CustomSkillTestRunner : MonoBehaviour
    {
        private static CustomSkillTestRunner instance;
        private static bool uiSuiteRunning = false;
        private static bool combatCoroutineRunning = false;

        public static string RunCommand(params string[] args)
        {
            string filter = (args != null && args.Length > 0 && !string.IsNullOrWhiteSpace(args[0]))
                ? args[0].Trim()
                : string.Empty;

            bool runUi = string.Equals(filter, "ui", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(filter, "10", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(filter, "all", StringComparison.OrdinalIgnoreCase);

            bool runCombatCoroutine = string.Equals(filter, "12", StringComparison.OrdinalIgnoreCase) ||
                                      string.Equals(filter, "all", StringComparison.OrdinalIgnoreCase) ||
                                      (!string.IsNullOrEmpty(filter) && "combat".IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0);

            var allSuites = new NamedSuite[]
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
                new NamedSuite { Number = 12, Key = "combat", Runner = Suite12_LiveCombatAndMagicTests.Run }
            };

            var report = new StringBuilder();
            var sw = Stopwatch.StartNew();
            int totalPassed = 0;
            int totalChecks = 0;
            int ranCount = 0;
            int failedSuites = 0;

            report.AppendLine("=== CustomSkillFramework Automated Regression Suite ===");

            bool filterMatchesSyncSuite = string.IsNullOrEmpty(filter) ||
                                          string.Equals(filter, "all", StringComparison.OrdinalIgnoreCase) ||
                                          string.Equals(filter, "ui", StringComparison.OrdinalIgnoreCase);

            for (int i = 0; i < allSuites.Length; i++)
            {
                NamedSuite s = allSuites[i];
                bool shouldRun = filterMatchesSyncSuite ||
                                 string.Equals(filter, s.Number.ToString(), StringComparison.OrdinalIgnoreCase) ||
                                 s.Key.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;

                if (!shouldRun)
                    continue;

                ranCount++;
                SuiteOutcome outcome = ExecuteSuiteSafely(s);
                totalPassed += outcome.Passed;
                totalChecks += outcome.Total;

                bool suitePassed = IsSuiteOutcomePassed(outcome);
                if (!suitePassed)
                    failedSuites++;

                string tag = suitePassed ? "[PASS]" : "[FAIL]";
                report.AppendLine($"{tag} {outcome.Name} ({outcome.Passed}/{outcome.Total} checks)");

                if (outcome.Failures != null)
                {
                    for (int f = 0; f < outcome.Failures.Count; f++)
                    {
                        report.AppendLine($"       -> {outcome.Failures[f]}");
                        UnityEngine.Debug.LogError($"[CustomSkillFramework][TEST FAIL] {outcome.Name}: {outcome.Failures[f]}");
                    }
                }
            }

            sw.Stop();

            if (ranCount == 0 && !runUi && !runCombatCoroutine)
            {
                return $"No test suite matched filter '{filter}'. Valid filters: all, ui, 1..12, registry, advancement, modifiers, triggers, hidden, guild, enchant, reflection, compat, material, combat.";
            }

            if (ranCount > 0)
            {
                report.AppendLine(FormatRunnerSummary(totalPassed, totalChecks, ranCount, failedSuites, sw.ElapsedMilliseconds));
            }

            if (runCombatCoroutine)
            {
                EnsureRunnerComponent();
                if (instance == null)
                {
                    report.AppendLine("[FAIL] 12I. Live 3D Physics & Projectile Coroutine: Could not attach CustomSkillTestRunner host.");
                }
                else if (combatCoroutineRunning)
                {
                    report.AppendLine("[WARN] 12I. Live 3D Physics & Projectile Coroutine is already running.");
                }
                else
                {
                    combatCoroutineRunning = true;
                    instance.StartCoroutine(Suite12_LivePhysicsCoroutineTests.Run(() => combatCoroutineRunning = false));
                    report.AppendLine("[RUNNING] 12I. Live 3D Physics, Projectiles & EnemyAttack Coroutine started (results will print to console in ~1-2s).");
                }
            }

            if (runUi)
            {
                EnsureRunnerComponent();
                if (instance == null)
                {
                    report.AppendLine("[FAIL] 10. End-to-End UI Suite: Could not attach CustomSkillTestRunner host.");
                }
                else if (uiSuiteRunning)
                {
                    report.AppendLine("[WARN] 10. End-to-End UI Suite is already running.");
                }
                else
                {
                    uiSuiteRunning = true;
                    instance.StartCoroutine(Suite10_EndToEndUiCoroutineTests.Run(() => uiSuiteRunning = false));
                    report.AppendLine("[RUNNING] 10. End-to-End UI Feature Suite started (results will print to console in ~2s).");
                }
            }

            return report.ToString();
        }

        internal static bool IsSuiteOutcomePassed(SuiteOutcome outcome)
        {
            return outcome.Passed == outcome.Total &&
                   (outcome.Failures == null || outcome.Failures.Count == 0);
        }

        internal static string FormatRunnerSummary(int totalPassed, int totalChecks, int ranCount, int failedSuites, long elapsedMs)
        {
            if (failedSuites > 0 || totalPassed != totalChecks)
            {
                int failedChecks = Mathf.Max(0, totalChecks - totalPassed);
                return $"Summary: {totalPassed}/{totalChecks} synchronous checks passed ({failedChecks} failed across {failedSuites}/{ranCount} suite(s)) in {elapsedMs}ms.";
            }
            return $"Summary: {totalPassed}/{totalChecks} synchronous checks passed across {ranCount} suite(s) in {elapsedMs}ms.";
        }

        private static SuiteOutcome ExecuteSuiteSafely(NamedSuite suite)
        {
            try
            {
                SuiteOutcome outcome = suite.Runner();
                if (outcome.Failures == null)
                    outcome.Failures = new List<string>();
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
        }

        private static void EnsureRunnerComponent()
        {
            if (instance != null)
                return;

            GameObject host = GameObject.Find("CustomSkillFrameworkHost");
            if (host != null)
                instance = host.AddComponent<CustomSkillTestRunner>();
        }
    }
}
