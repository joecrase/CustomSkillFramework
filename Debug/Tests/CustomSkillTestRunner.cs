using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// <see cref="MonoBehaviour"/> host and console command entry point for CustomSkillFramework's
    /// automated regression test suites (<c>Suites 01–16</c>) via <c>csf_run_all_tests</c>,
    /// delegating synchronous suite registration/execution to <see cref="CustomSkillTestSuiteCatalog"/>
    /// and post-test vital monitoring to <see cref="PostTestHealthMonitor"/>.
    /// </summary>
    /// <seealso cref="CustomSkillTestSuiteCatalog"/>
    /// <seealso cref="PostTestHealthMonitor"/>
    /// <seealso cref="CustomSkillTestHarness"/>
    public class CustomSkillTestRunner : MonoBehaviour
    {
        internal const string FILTER_ALL = "all";
        internal const string FILTER_UI = "ui";
        private const string FILTER_SUITE_10 = "10";
        private const string FILTER_SUITE_14 = "14";
        private const string FILTER_PHYSICS = "physics";
        private const string HOST_GAMEOBJECT_NAME = "CustomSkillFrameworkHost";
        private const string SUITE_10_LABEL = "10. End-to-End UI Suite";
        private const string SUITE_14_LABEL = "14. Live 3D Physics & Projectile Coroutine";
        private const int UI_COROUTINE_PRNG_SEED = 10010;
        private const int PHYSICS_COROUTINE_PRNG_SEED = 10014;

        private static CustomSkillTestRunner instance;
        private static bool runnerActive = false;

        /// <summary>
        /// Executes all synchronous and/or coroutine regression suites matching <paramref name="args"/>
        /// one suite at a time across Unity frames, printing live per-suite results and a final summary.
        /// </summary>
        /// <param name="args">
        /// Optional filter argument (<c>all</c>, <c>ui</c>, suite number <c>1..17</c>, or suite keyword).
        /// </param>
        /// <returns>Initial status banner printed to the developer console.</returns>
        public static string RunCommand(params string[] args)
        {
            string filter = (args != null && args.Length > 0 && !string.IsNullOrWhiteSpace(args[0]))
                ? args[0].Trim()
                : string.Empty;

            CustomSkillFrameworkMod.LogTrace($"CustomSkillTestRunner.RunCommand: enter (filter='{filter}').");

            if (runnerActive)
                return "[WARN] A CustomSkillFramework test run is already in progress. Please wait for it to finish.";

            bool runUi = string.Equals(filter, FILTER_UI, StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(filter, FILTER_SUITE_10, StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(filter, FILTER_ALL, StringComparison.OrdinalIgnoreCase);

            bool runPhysicsCoroutine = string.Equals(filter, FILTER_SUITE_14, StringComparison.OrdinalIgnoreCase) ||
                                       string.Equals(filter, FILTER_ALL, StringComparison.OrdinalIgnoreCase) ||
                                       (!string.IsNullOrEmpty(filter) && FILTER_PHYSICS.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0);

            List<NamedSuite> matchingSync = CustomSkillTestSuiteCatalog.GetMatchingSyncSuites(filter);
            if (matchingSync.Count == 0 && !runUi && !runPhysicsCoroutine)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillTestRunner.RunCommand: early exit (no suite matched filter='{filter}').");
                return $"No test suite matched filter '{filter}'. Valid filters: all, ui, 1..17, registry, advancement, modifiers, triggers, hidden, guild, enchant, reflection, compat, material, combat, magic, physics, sva, pcao, vampire.";
            }

            EnsureRunnerComponent();
            if (instance == null)
            {
                UnityEngine.Debug.LogWarning("[CustomSkillFramework] Could not attach CustomSkillTestRunner host.");
                return "[FAIL] Could not attach CustomSkillTestRunner host.";
            }

            ArmPostTestHealthMonitor($"RunCommand({filter}):Start");
            runnerActive = true;
            instance.StartCoroutine(RunSequentialQueueCoroutine(filter, matchingSync, runPhysicsCoroutine, runUi));
            return $"=== CustomSkillFramework Automated Regression Suite ({(string.IsNullOrEmpty(filter) ? FILTER_ALL : filter)}) started — running sequentially ===";
        }

        private static IEnumerator RunSequentialQueueCoroutine(
            string filter,
            List<NamedSuite> matchingSync,
            bool runPhysicsCoroutine,
            bool runUi)
        {
            var totalWatch = Stopwatch.StartNew();
            int totalPassed = 0;
            int totalChecks = 0;
            int failedSuites = 0;
            int syncRanCount = 0;

            bool prevVerbose = CustomSkillFrameworkMod.VerboseLogging;
            CustomSkillFrameworkMod.VerboseLogging = false;
            CustomTomeOfBattleCompat.BeginTestSuiteIsolation();
            CustomCombatEventHandlerCompat.BeginTestSuiteIsolation();
            CustomMaterialLootHook.BeginTestSuiteIsolation();

            try
            {
                for (int i = 0; i < matchingSync.Count; i++)
                {
                    if (matchingSync[i].Number > 14)
                        continue;

                    string suiteReport = CustomSkillTestSuiteCatalog.ExecuteSingleSyncSuite(
                        matchingSync[i], ref totalPassed, ref totalChecks, ref failedSuites);
                    syncRanCount++;
                    Wenzil.Console.Console.Log(suiteReport);
                    yield return null;
                }

                if (runPhysicsCoroutine)
                {
                    yield return RunSingleCoroutineSuite(
                        SUITE_14_LABEL,
                        PHYSICS_COROUTINE_PRNG_SEED,
                        onDone => Suite14_LivePhysicsCoroutineTests.Run(onDone));
                    yield return null;
                }

                for (int i = 0; i < matchingSync.Count; i++)
                {
                    if (matchingSync[i].Number <= 14)
                        continue;

                    string suiteReport = CustomSkillTestSuiteCatalog.ExecuteSingleSyncSuite(
                        matchingSync[i], ref totalPassed, ref totalChecks, ref failedSuites);
                    syncRanCount++;
                    Wenzil.Console.Console.Log(suiteReport);
                    yield return null;
                }

                if (runUi)
                {
                    yield return RunSingleCoroutineSuite(
                        SUITE_10_LABEL,
                        UI_COROUTINE_PRNG_SEED,
                        onDone => Suite10_EndToEndUiCoroutineTests.Run(onDone));
                    yield return null;
                }
            }
            finally
            {
                CustomMaterialLootHook.EndTestSuiteIsolation();
                CustomCombatEventHandlerCompat.EndTestSuiteIsolation();
                CustomTomeOfBattleCompat.EndTestSuiteIsolation();
                CustomSkillFrameworkMod.VerboseLogging = prevVerbose;
                totalWatch.Stop();
                SetHealthMonitorPhase($"RunCommand({filter}):Complete");
                runnerActive = false;

                if (syncRanCount > 0)
                {
                    string summary = CustomSkillTestSuiteCatalog.FormatRunnerSummary(
                        totalPassed, totalChecks, syncRanCount, failedSuites, totalWatch.ElapsedMilliseconds);
                    Wenzil.Console.Console.Log(summary);
                }
            }
        }

        private static IEnumerator RunSingleCoroutineSuite(
            string suiteLabel,
            int prngSeed,
            Func<Action, IEnumerator> coroutineFactory)
        {
            SetHealthMonitorPhase($"Coroutine.{suiteLabel}:Start");
            UnityEngine.Random.State prevRng = CustomSkillTestHarness.BeginDeterministicRng(prngSeed);
            bool finished = false;
            try
            {
                yield return instance.StartCoroutine(coroutineFactory(() => finished = true));
                while (!finished)
                    yield return null;
            }
            finally
            {
                SetHealthMonitorPhase($"Coroutine.{suiteLabel}:End");
                CustomSkillTestHarness.RestoreRng(prevRng);
            }
        }


        internal static bool IsSuiteOutcomePassed(SuiteOutcome outcome)
        {
            return CustomSkillTestSuiteCatalog.IsSuiteOutcomePassed(outcome);
        }

        internal static string FormatRunnerSummary(int totalPassed, int totalChecks, int ranCount, int failedSuites, long elapsedMs)
        {
            return CustomSkillTestSuiteCatalog.FormatRunnerSummary(totalPassed, totalChecks, ranCount, failedSuites, elapsedMs);
        }

        private static void EnsureRunnerComponent()
        {
            if (instance != null)
                return;

            GameObject host = GameObject.Find(HOST_GAMEOBJECT_NAME);
            if (host != null)
                instance = host.AddComponent<CustomSkillTestRunner>();
            else
                UnityEngine.Debug.LogWarning($"[CustomSkillFramework] CustomSkillTestRunner.EnsureRunnerComponent: '{HOST_GAMEOBJECT_NAME}' GameObject not found.");
        }

        /// <summary>
        /// Arms the temporary post-test health &amp; death watchdog via <see cref="PostTestHealthMonitor"/>.
        /// </summary>
        internal static void ArmPostTestHealthMonitor(string initialPhase, float postRunWatchSeconds = PostTestHealthMonitor.DEFAULT_WATCH_SECONDS)
        {
            EnsureRunnerComponent();
            PostTestHealthMonitor.Arm(initialPhase, postRunWatchSeconds);
        }

        /// <summary>
        /// Updates the active phase label on <see cref="PostTestHealthMonitor"/>.
        /// </summary>
        internal static void SetHealthMonitorPhase(string phase, float extendSeconds = PostTestHealthMonitor.DEFAULT_WATCH_SECONDS)
        {
            PostTestHealthMonitor.SetPhase(phase, extendSeconds);
        }

        private void Update()
        {
            PostTestHealthMonitor.Tick(runnerActive);
        }
    }
}
