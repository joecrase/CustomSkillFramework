using System;
using System.Diagnostics;
using System.Text;
using UnityEngine;

namespace CustomSkillFramework
{
    public class CustomSkillTestRunner : MonoBehaviour
    {
        private static CustomSkillTestRunner instance;
        private static bool uiSuiteRunning = false;

        public static string RunCommand(params string[] args)
        {
            string filter = (args != null && args.Length > 0 && !string.IsNullOrWhiteSpace(args[0]))
                ? args[0].Trim()
                : string.Empty;

            bool runUi = string.Equals(filter, "ui", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(filter, "10", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(filter, "all", StringComparison.OrdinalIgnoreCase);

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
                new NamedSuite { Number = 11, Key = "material", Runner = Suite11_MaterialApiTests.Run }
            };

            var report = new StringBuilder();
            var sw = Stopwatch.StartNew();
            int totalPassed = 0;
            int totalChecks = 0;
            int ranCount = 0;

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
                SuiteOutcome outcome = s.Runner();
                totalPassed += outcome.Passed;
                totalChecks += outcome.Total;

                bool suitePassed = outcome.Passed == outcome.Total && (outcome.Failures == null || outcome.Failures.Count == 0);
                string tag = suitePassed ? "[PASS]" : "[FAIL]";
                report.AppendLine($"{tag} {outcome.Name} ({outcome.Passed}/{outcome.Total} checks)");

                for (int f = 0; f < outcome.Failures.Count; f++)
                {
                    report.AppendLine($"       -> {outcome.Failures[f]}");
                    UnityEngine.Debug.LogError($"[CustomSkillFramework][TEST FAIL] {outcome.Name}: {outcome.Failures[f]}");
                }
            }

            sw.Stop();

            if (ranCount == 0 && !runUi)
            {
                return $"No test suite matched filter '{filter}'. Valid filters: all, ui, 1..11, registry, advancement, modifiers, triggers, hidden, guild, enchant, reflection, compat, material.";
            }

            if (ranCount > 0)
            {
                report.AppendLine($"Summary: {totalPassed}/{totalChecks} synchronous checks passed in {sw.ElapsedMilliseconds}ms.");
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
