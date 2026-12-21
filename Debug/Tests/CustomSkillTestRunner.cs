using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Orchestrates execution of CustomSkillFramework's automated synchronous and coroutine-based
    /// regression test suites (<c>Suites 01–12</c>) via the <c>csf_run_all_tests</c> console command.
    /// </summary>
    /// <seealso cref="CustomSkillTestHarness"/>
    /// <seealso cref="SuiteOutcome"/>
    public class CustomSkillTestRunner : MonoBehaviour
    {
        private static CustomSkillTestRunner instance;
        private static bool uiSuiteRunning = false;
        private static bool combatCoroutineRunning = false;
        private static bool healthMonitorActive = false;
        private static string healthMonitorPhase = "Idle";
        private static int healthMonitorBaselineHp = 0;
        private static int healthMonitorLastLoggedHp = 0;
        private static float healthMonitorEndRealtime = 0f;

        /// <summary>
        /// Executes all synchronous and/or coroutine regression suites matching <paramref name="args"/>
        /// and returns a formatted console report with per-suite pass/fail counts and failure details.
        /// </summary>
        /// <param name="args">
        /// Optional filter argument (<c>all</c>, <c>ui</c>, suite number <c>1..12</c>, or suite keyword).
        /// </param>
        /// <returns>Formatted test execution report string printed to the developer console.</returns>
        /// <seealso cref="RunFilteredSyncSuites"/>
        /// <seealso cref="TryStartCoroutineSuite"/>
        public static string RunCommand(params string[] args)
        {
            string filter = (args != null && args.Length > 0 && !string.IsNullOrWhiteSpace(args[0]))
                ? args[0].Trim()
                : string.Empty;

            CustomSkillFrameworkMod.LogTrace($"CustomSkillTestRunner.RunCommand: enter (filter='{filter}').");

            bool runUi = string.Equals(filter, "ui", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(filter, "10", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(filter, "all", StringComparison.OrdinalIgnoreCase);

            bool runPhysicsCoroutine = string.Equals(filter, "14", StringComparison.OrdinalIgnoreCase) ||
                                       string.Equals(filter, "all", StringComparison.OrdinalIgnoreCase) ||
                                       (!string.IsNullOrEmpty(filter) && "physics".IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0);

            ArmPostTestHealthMonitor($"RunCommand({filter}):SyncStart");

            var report = new StringBuilder();
            report.AppendLine("=== CustomSkillFramework Automated Regression Suite ===");

            var sw = Stopwatch.StartNew();
            int ranCount = RunFilteredSyncSuites(filter, report, out int totalPassed, out int totalChecks, out int failedSuites);
            sw.Stop();
            SetHealthMonitorPhase($"RunCommand({filter}):AfterSync");

            if (ranCount == 0 && !runUi && !runPhysicsCoroutine)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillTestRunner.RunCommand: early exit (no suite matched filter='{filter}').");
                return $"No test suite matched filter '{filter}'. Valid filters: all, ui, 1..16, registry, advancement, modifiers, triggers, hidden, guild, enchant, reflection, compat, material, combat, magic, physics, sva, pcao.";
            }

            if (ranCount > 0)
                report.AppendLine(FormatRunnerSummary(totalPassed, totalChecks, ranCount, failedSuites, sw.ElapsedMilliseconds));

            if (runPhysicsCoroutine && runUi)
            {
                TryStartCoroutineSuite(
                    report,
                    "14. Live 3D Physics & Projectile Coroutine",
                    "14. Live 3D Physics & 10. End-to-End UI Suites queued sequentially (results will print to console in ~3-4s).",
                    ref combatCoroutineRunning,
                    onDone => Suite14_LivePhysicsCoroutineTests.Run(() =>
                    {
                        onDone?.Invoke();
                        var chainedReport = new StringBuilder();
                        TryStartCoroutineSuite(
                            chainedReport,
                            "10. End-to-End UI Suite",
                            "10. End-to-End UI Feature Suite started.",
                            ref uiSuiteRunning,
                            onUiDone => Suite10_EndToEndUiCoroutineTests.Run(onUiDone));
                    }));
            }
            else if (runPhysicsCoroutine)
            {
                TryStartCoroutineSuite(
                    report,
                    "14. Live 3D Physics & Projectile Coroutine",
                    "14. Live 3D Physics, Projectiles & EnemyAttack Coroutine started (results will print to console in ~1-2s).",
                    ref combatCoroutineRunning,
                    onDone => Suite14_LivePhysicsCoroutineTests.Run(onDone));
            }
            else if (runUi)
            {
                TryStartCoroutineSuite(
                    report,
                    "10. End-to-End UI Suite",
                    "10. End-to-End UI Feature Suite started (results will print to console in ~2s).",
                    ref uiSuiteRunning,
                    onDone => Suite10_EndToEndUiCoroutineTests.Run(onDone));
            }

            CustomSkillFrameworkMod.LogTrace($"CustomSkillTestRunner.RunCommand: exit (ranCount={ranCount}, totalPassed={totalPassed}/{totalChecks}, failedSuites={failedSuites}, elapsedMs={sw.ElapsedMilliseconds}).");
            return report.ToString();
        }

        /// <summary>
        /// Returns the ordered catalog of synchronous automated regression suites (<c>01–09, 11–12</c>).
        /// </summary>
        /// <returns>Array of <see cref="NamedSuite"/> descriptors.</returns>
        /// <seealso cref="RunFilteredSyncSuites"/>
        private static NamedSuite[] GetRegisteredSyncSuites()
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
                new NamedSuite { Number = 16, Key = "pcao", Runner = Suite16_PcaoCompatTests.Run }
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
        /// <seealso cref="ExecuteSuiteSafely"/>
        private static int RunFilteredSyncSuites(
            string filter,
            StringBuilder report,
            out int totalPassed,
            out int totalChecks,
            out int failedSuites)
        {
            totalPassed = 0;
            totalChecks = 0;
            failedSuites = 0;
            int ranCount = 0;

            bool filterMatchesAllSync = string.IsNullOrEmpty(filter) ||
                                        string.Equals(filter, "all", StringComparison.OrdinalIgnoreCase) ||
                                        string.Equals(filter, "ui", StringComparison.OrdinalIgnoreCase);

            bool prevVerbose = CustomSkillFrameworkMod.VerboseLogging;
            CustomSkillFrameworkMod.VerboseLogging = false;
            CustomTomeOfBattleCompat.BeginTestSuiteIsolation();
            CustomCombatEventHandlerCompat.BeginTestSuiteIsolation();

            try
            {
                NamedSuite[] allSuites = GetRegisteredSyncSuites();
                var suiteWatch = new Stopwatch();
                for (int i = 0; i < allSuites.Length; i++)
                {
                    NamedSuite s = allSuites[i];
                    bool shouldRun = filterMatchesAllSync ||
                                     string.Equals(filter, s.Number.ToString(), StringComparison.OrdinalIgnoreCase) ||
                                     s.Key.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;

                    if (!shouldRun)
                        continue;

                    ranCount++;
                    suiteWatch.Restart();
                    SuiteOutcome outcome = ExecuteSuiteSafely(s);
                    suiteWatch.Stop();
                    totalPassed += outcome.Passed;
                    totalChecks += outcome.Total;

                    bool suitePassed = IsSuiteOutcomePassed(outcome);
                    if (!suitePassed)
                        failedSuites++;

                    string tag = suitePassed ? "[PASS]" : "[FAIL]";
                    report.AppendLine($"{tag} {outcome.Name} ({outcome.Passed}/{outcome.Total} checks, {suiteWatch.ElapsedMilliseconds}ms)");

                    if (outcome.Failures != null)
                    {
                        for (int f = 0; f < outcome.Failures.Count; f++)
                        {
                            report.AppendLine($"       -> {outcome.Failures[f]}");
                            UnityEngine.Debug.LogError($"[CustomSkillFramework][TEST FAIL] {outcome.Name}: {outcome.Failures[f]}");
                        }
                    }
                }
            }
            finally
            {
                CustomCombatEventHandlerCompat.EndTestSuiteIsolation();
                CustomTomeOfBattleCompat.EndTestSuiteIsolation();
                CustomSkillFrameworkMod.VerboseLogging = prevVerbose;
            }

            return ranCount;
        }

        /// <summary>
        /// Ensures the <see cref="CustomSkillTestRunner"/> <see cref="MonoBehaviour"/> host is attached
        /// and starts a single-instance coroutine test suite if not already running.
        /// </summary>
        /// <param name="report">Output <see cref="StringBuilder"/> receiving status feedback.</param>
        /// <param name="suiteLabel">Display label used in failure/warning report lines.</param>
        /// <param name="startedMessage">Report line appended when the coroutine starts successfully.</param>
        /// <param name="isRunningFlag">Static re-entrancy guard flag cleared when the coroutine completes.</param>
        /// <param name="coroutineFactory">Factory accepting a completion callback and returning the suite enumerator.</param>
        private static void TryStartCoroutineSuite(
            StringBuilder report,
            string suiteLabel,
            string startedMessage,
            ref bool isRunningFlag,
            Func<Action, System.Collections.IEnumerator> coroutineFactory)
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
            bool isUiSuite = string.Equals(suiteLabel, "10. End-to-End UI Suite", StringComparison.Ordinal);
            SetHealthMonitorPhase($"Coroutine.{suiteLabel}:Start");
            // Seed deterministic PRNG and isolate external VCEH subscribers for coroutine suites
            UnityEngine.Random.State prevRng = CustomSkillTestHarness.BeginDeterministicRng(isUiSuite ? 10010 : 10014);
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

        /// <summary>
        /// Determines whether a <see cref="SuiteOutcome"/> represents a clean pass (all checks passed
        /// and zero recorded failure messages).
        /// </summary>
        /// <param name="outcome">The suite execution result to evaluate.</param>
        /// <returns><see langword="true"/> if the suite passed with zero failures; otherwise, <see langword="false"/>.</returns>
        internal static bool IsSuiteOutcomePassed(SuiteOutcome outcome)
        {
            return outcome.Passed == outcome.Total &&
                   (outcome.Failures == null || outcome.Failures.Count == 0);
        }

        /// <summary>
        /// Formats the final summary line reporting cumulative pass/check totals, failed suites,
        /// and elapsed wall-clock milliseconds.
        /// </summary>
        /// <param name="totalPassed">Total passing assertions across executed suites.</param>
        /// <param name="totalChecks">Total assertions executed across suites.</param>
        /// <param name="ranCount">Number of suites executed.</param>
        /// <param name="failedSuites">Number of suites with failures.</param>
        /// <param name="elapsedMs">Elapsed execution time in milliseconds.</param>
        /// <returns>Formatted summary line string.</returns>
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
        /// guard so unhandled exceptions are recorded as structured failures without aborting subsequent suites.
        /// </summary>
        /// <param name="suite">The suite descriptor to run.</param>
        /// <returns>The populated <see cref="SuiteOutcome"/> for <paramref name="suite"/>.</returns>
        /// <seealso cref="CustomSkillTestHarness.RecordException"/>
        private static SuiteOutcome ExecuteSuiteSafely(NamedSuite suite)
        {
            // Seed a per-suite deterministic PRNG state and restore live Random.state unconditionally
            SetHealthMonitorPhase($"SyncSuite.{suite.Number}.{suite.Key}");
            DaggerfallWorkshop.Game.Entity.PlayerEntity livePlayer = DaggerfallWorkshop.Game.GameManager.Instance?.PlayerEntity;
            bool deathBefore = DaggerfallWorkshop.Game.GameManager.Instance?.PlayerDeath != null &&
                               DaggerfallWorkshop.Game.GameManager.Instance.PlayerDeath.DeathInProgress;
            UnityEngine.Random.State prevRng = CustomSkillTestHarness.BeginDeterministicRng(10000 + suite.Number);
            try
            {
                SuiteOutcome outcome = suite.Runner();
                if (outcome.Failures == null)
                    outcome.Failures = new List<string>();

                bool deathAfter = DaggerfallWorkshop.Game.GameManager.Instance?.PlayerDeath != null &&
                                  DaggerfallWorkshop.Game.GameManager.Instance.PlayerDeath.DeathInProgress;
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

        /// <summary>
        /// Lazily locates <c>CustomSkillFrameworkHost</c> and attaches a <see cref="CustomSkillTestRunner"/>
        /// <see cref="MonoBehaviour"/> component for starting coroutine test suites.
        /// </summary>
        private static void EnsureRunnerComponent()
        {
            if (instance != null)
                return;

            GameObject host = GameObject.Find("CustomSkillFrameworkHost");
            if (host != null)
                instance = host.AddComponent<CustomSkillTestRunner>();
            else
                UnityEngine.Debug.LogWarning("[CustomSkillFramework] CustomSkillTestRunner.EnsureRunnerComponent: 'CustomSkillFrameworkHost' GameObject not found.");
        }
        /// <summary>
        /// Arms a temporary per-frame health &amp; death monitor across all test phases and for 5 seconds
        /// after completion so any post-test HP drop or death logs exact phase, active bundles, and stack details.
        /// </summary>
        internal static void ArmPostTestHealthMonitor(string initialPhase, float postRunWatchSeconds = 5.0f)
        {
            EnsureRunnerComponent();
            DaggerfallWorkshop.Game.Entity.PlayerEntity player = DaggerfallWorkshop.Game.GameManager.Instance?.PlayerEntity;
            if (player == null)
                return;

            healthMonitorPhase = initialPhase;
            healthMonitorBaselineHp = player.CurrentHealth;
            healthMonitorLastLoggedHp = player.CurrentHealth;
            healthMonitorEndRealtime = Time.realtimeSinceStartup + postRunWatchSeconds;
            healthMonitorActive = true;
            UnityEngine.Debug.LogWarning($"[CustomSkillFramework][HealthDiag] Armed monitor at phase='{healthMonitorPhase}', hp={player.CurrentHealth}/{player.MaxHealth}, fatigue={player.CurrentFatigue}/{player.MaxFatigue}.");
        }

        /// <summary>Updates the active phase label on the post-test health diagnostic monitor.</summary>
        internal static void SetHealthMonitorPhase(string phase, float extendSeconds = 5.0f)
        {
            healthMonitorPhase = phase;
            healthMonitorEndRealtime = Math.Max(healthMonitorEndRealtime, Time.realtimeSinceStartup + extendSeconds);
        }

        private void Update()
        {
            if (!healthMonitorActive)
                return;

            DaggerfallWorkshop.Game.Entity.PlayerEntity player = DaggerfallWorkshop.Game.GameManager.Instance?.PlayerEntity;
            if (player == null)
            {
                healthMonitorActive = false;
                return;
            }

            bool deathInProgress = DaggerfallWorkshop.Game.GameManager.Instance.PlayerDeath != null &&
                                   DaggerfallWorkshop.Game.GameManager.Instance.PlayerDeath.DeathInProgress;
            int curHp = player.CurrentHealth;
            if (curHp < healthMonitorLastLoggedHp || curHp <= 0 || deathInProgress)
            {
                DaggerfallWorkshop.Game.MagicAndEffects.EntityEffectManager effMgr =
                    player.EntityBehaviour?.GetComponent<DaggerfallWorkshop.Game.MagicAndEffects.EntityEffectManager>();
                int bundleCount = effMgr != null && effMgr.EffectBundles != null ? effMgr.EffectBundles.Length : -1;
                int poisonCount = effMgr != null ? effMgr.PoisonCount : -1;
                int diseaseCount = effMgr != null ? effMgr.DiseaseCount : -1;
                UnityEngine.Debug.LogError(
                    $"[CustomSkillFramework][HealthDiag] HP drop/death detected! phase='{healthMonitorPhase}', " +
                    $"hp={healthMonitorLastLoggedHp}->{curHp}/{player.MaxHealth} (baseline={healthMonitorBaselineHp}), " +
                    $"fatigue={player.CurrentFatigue}/{player.MaxFatigue}, deathInProgress={deathInProgress}, " +
                    $"poisons={poisonCount}, diseases={diseaseCount}, activeBundles={bundleCount}");
                healthMonitorLastLoggedHp = curHp;
            }
            else if (curHp > healthMonitorLastLoggedHp && curHp <= healthMonitorBaselineHp)
            {
                healthMonitorLastLoggedHp = curHp;
            }

            if (!uiSuiteRunning && !combatCoroutineRunning && Time.realtimeSinceStartup >= healthMonitorEndRealtime)
            {
                UnityEngine.Debug.LogWarning($"[CustomSkillFramework][HealthDiag] Monitor finished cleanly (finalHp={player.CurrentHealth}/{player.MaxHealth}).");
                healthMonitorActive = false;
            }
        }

    }
}
