using System;
using System.Collections;
using System.Diagnostics;
using System.Text;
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
        private static bool uiSuiteRunning = false;
        private static bool combatCoroutineRunning = false;

        /// <summary>
        /// Executes all synchronous and/or coroutine regression suites matching <paramref name="args"/>
        /// and returns a formatted console report with per-suite pass/fail counts and failure details.
        /// </summary>
        /// <param name="args">
        /// Optional filter argument (<c>all</c>, <c>ui</c>, suite number <c>1..16</c>, or suite keyword).
        /// </param>
        /// <returns>Formatted test execution report string printed to the developer console.</returns>
        public static string RunCommand(params string[] args)
        {
            string filter = (args != null && args.Length > 0 && !string.IsNullOrWhiteSpace(args[0]))
                ? args[0].Trim()
                : string.Empty;

            CustomSkillFrameworkMod.LogTrace($"CustomSkillTestRunner.RunCommand: enter (filter='{filter}').");

            bool runUi = string.Equals(filter, FILTER_UI, StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(filter, FILTER_SUITE_10, StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(filter, FILTER_ALL, StringComparison.OrdinalIgnoreCase);

            bool runPhysicsCoroutine = string.Equals(filter, FILTER_SUITE_14, StringComparison.OrdinalIgnoreCase) ||
                                       string.Equals(filter, FILTER_ALL, StringComparison.OrdinalIgnoreCase) ||
                                       (!string.IsNullOrEmpty(filter) && FILTER_PHYSICS.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0);

            ArmPostTestHealthMonitor($"RunCommand({filter}):SyncStart");

            var report = new StringBuilder();
            report.AppendLine("=== CustomSkillFramework Automated Regression Suite ===");

            var sw = Stopwatch.StartNew();
            int ranCount = CustomSkillTestSuiteCatalog.RunFilteredSyncSuites(filter, report, out int totalPassed, out int totalChecks, out int failedSuites);
            sw.Stop();
            SetHealthMonitorPhase($"RunCommand({filter}):AfterSync");

            if (ranCount == 0 && !runUi && !runPhysicsCoroutine)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillTestRunner.RunCommand: early exit (no suite matched filter='{filter}').");
                return $"No test suite matched filter '{filter}'. Valid filters: all, ui, 1..17, registry, advancement, modifiers, triggers, hidden, guild, enchant, reflection, compat, material, combat, magic, physics, sva, pcao, vampire.";
            }

            if (ranCount > 0)
                report.AppendLine(CustomSkillTestSuiteCatalog.FormatRunnerSummary(totalPassed, totalChecks, ranCount, failedSuites, sw.ElapsedMilliseconds));

            ScheduleCoroutineSuites(report, runPhysicsCoroutine, runUi);

            CustomSkillFrameworkMod.LogTrace($"CustomSkillTestRunner.RunCommand: exit (ranCount={ranCount}, totalPassed={totalPassed}/{totalChecks}, failedSuites={failedSuites}, elapsedMs={sw.ElapsedMilliseconds}).");
            return report.ToString();
        }

        private static void ScheduleCoroutineSuites(StringBuilder report, bool runPhysicsCoroutine, bool runUi)
        {
            if (runPhysicsCoroutine && runUi)
            {
                TryStartCoroutineSuite(
                    report,
                    SUITE_14_LABEL,
                    "14. Live 3D Physics & 10. End-to-End UI Suites queued sequentially (results will print to console in ~3-4s).",
                    ref combatCoroutineRunning,
                    onDone => Suite14_LivePhysicsCoroutineTests.Run(() =>
                    {
                        onDone?.Invoke();
                        var chainedReport = new StringBuilder();
                        TryStartCoroutineSuite(
                            chainedReport,
                            SUITE_10_LABEL,
                            "10. End-to-End UI Feature Suite started.",
                            ref uiSuiteRunning,
                            onUiDone => Suite10_EndToEndUiCoroutineTests.Run(onUiDone));
                    }));
            }
            else if (runPhysicsCoroutine)
            {
                TryStartCoroutineSuite(
                    report,
                    SUITE_14_LABEL,
                    "14. Live 3D Physics, Projectiles & EnemyAttack Coroutine started (results will print to console in ~1-2s).",
                    ref combatCoroutineRunning,
                    onDone => Suite14_LivePhysicsCoroutineTests.Run(onDone));
            }
            else if (runUi)
            {
                TryStartCoroutineSuite(
                    report,
                    SUITE_10_LABEL,
                    "10. End-to-End UI Feature Suite started (results will print to console in ~2s).",
                    ref uiSuiteRunning,
                    onDone => Suite10_EndToEndUiCoroutineTests.Run(onDone));
            }
        }

        private static void TryStartCoroutineSuite(
            StringBuilder report,
            string suiteLabel,
            string startedMessage,
            ref bool isRunningFlag,
            Func<Action, IEnumerator> coroutineFactory)
        {
            EnsureRunnerComponent();
            if (instance == null)
            {
                UnityEngine.Debug.LogWarning($"[CustomSkillFramework] {suiteLabel}: Could not attach CustomSkillTestRunner host.");
                CustomSkillFrameworkMod.LogTrace($"CustomSkillTestRunner.TryStartCoroutineSuite: early exit ({suiteLabel}, host instance null).");
                report.AppendLine($"[FAIL] {suiteLabel}: Could not attach CustomSkillTestRunner host.");
                return;
            }

            if (isRunningFlag)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillTestRunner.TryStartCoroutineSuite: early exit ({suiteLabel} already running).");
                report.AppendLine($"[WARN] {suiteLabel} is already running.");
                return;
            }

            isRunningFlag = true;
            bool isUiSuite = string.Equals(suiteLabel, SUITE_10_LABEL, StringComparison.Ordinal);
            SetHealthMonitorPhase($"Coroutine.{suiteLabel}:Start");
            // Seed deterministic PRNG and isolate external VCEH subscribers for coroutine suites
            UnityEngine.Random.State prevRng = CustomSkillTestHarness.BeginDeterministicRng(isUiSuite ? UI_COROUTINE_PRNG_SEED : PHYSICS_COROUTINE_PRNG_SEED);
            CustomCombatEventHandlerCompat.BeginTestSuiteIsolation();
            instance.StartCoroutine(coroutineFactory(() =>
            {
                SetHealthMonitorPhase($"Coroutine.{suiteLabel}:End");
                CustomCombatEventHandlerCompat.EndTestSuiteIsolation();
                CustomSkillTestHarness.RestoreRng(prevRng);
                if (isUiSuite)
                    uiSuiteRunning = false;
                else
                    combatCoroutineRunning = false;
            }));
            report.AppendLine($"[RUNNING] {startedMessage}");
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
            PostTestHealthMonitor.Tick(uiSuiteRunning || combatCoroutineRunning);
        }
    }
}
