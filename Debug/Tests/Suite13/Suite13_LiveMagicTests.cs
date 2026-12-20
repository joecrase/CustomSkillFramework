using System;
using System.Collections.Generic;
using System.Diagnostics;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Orchestrates Suite 13, which executes live Magic School, Poison, Disease, and
    /// <c>ApplyEffectOnHit</c> verification against active Daggerfall Unity entities while
    /// safeguarding and restoring player state.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Section | What Is Tested                                        | Where to Find It
    /// --------+-------------------------------------------------------+--------------------------------------------
    /// 13.0    | Player snapshot/restore &amp; shared magic fixtures       | LiveCombatTestFixtures.cs / AssertionHelpers
    /// 13A     | All 12 vanilla poisons, AllowPoison &amp; duration mult.  | Suite13_VanillaPoisonLiveTests.cs
    /// 13B     | All 17 classic diseases &amp; ward saving-throw immunity  | Suite13_VanillaDiseaseLiveTests.cs
    /// 13C     | ContinuousDamage-Health DoT &amp; multi-school on-hit fx  | Suite13_MaterialOnHitEffectLiveTests.cs
    /// 13D     | Destruction 4 targeting modes, elements, drains &amp; xfer| Suite13_MagicDestructionTests.cs
    /// 13E     | Restoration Fortify x8, Heal x11, Regen &amp; Cures       | Suite13_MagicRestorationTests.cs
    /// 13F     | Alteration incumbents &amp; Illusion concealment flags    | Suite13_MagicAlterationAndIllusionTests.cs
    /// 13G     | Mysticism &amp; Thaumaturgy incumbents &amp; Pacify/Charm     | Suite13_MagicMysticismAndThaumaturgyTests.cs
    /// 13H     | Exhaustive magic school/element x material matrix     | Suite13_MagicMaterialExhaustiveMatrixTests.cs
    /// 13I     | 5-layer probability, scaling &amp; defense combo matrix | Suite13_OnHitProbabilityAndScalingTests.cs
    /// 13J     | SavingThrowSpellEffect 34-fx, P/E/E &amp; chaining    | Suite13_SavingThrowSpellEffectTests.cs
    /// 13K     | 4-stage spell defense order &amp; 5-element cascades    | Suite13_SpellDefenseOrderTests.cs / CascadeTests
    /// 13L     | Multi-effect OnHitEffects &amp; constant EquippedEffects| Suite13_EquippedAndMultiEffectsLiveTests.cs
    /// </code>


    /// </remarks>
    internal static class Suite13_LiveMagicTests
    {
        internal static SuiteOutcome Run()
        {
            int passed = 0, total = 0;
            var failures = new List<string>();
            CustomSkillFrameworkMod.LogTrace("[Suite13] Starting Live Magic Schools, Poisons & Diseases Verification Suite...");

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null || player.EntityBehaviour == null)
            {
                const string missingPlayerMsg = "13.0: PlayerEntity or PlayerEntityBehaviour is null; cannot run live magic tests.";
                UnityEngine.Debug.LogWarning($"[13.0-Diag] {missingPlayerMsg}");
                failures.Add(missingPlayerMsg);
                return new SuiteOutcome { Name = "13. Live Magic, Poisons & Diseases", Passed = 0, Total = 1, Failures = failures };
            }

            LiveCombatTestFixtures.PlayerSnapshot snapshot = LiveCombatTestFixtures.CapturePlayerSnapshot(player);
            StackTraceLogType savedLogStackTrace = Application.GetStackTraceLogType(LogType.Log);
            if (CustomMaterialRegistry.DefinitionsById.ContainsKey(Suite13_MaterialCatalog.MAT_POISON_WEP))
                LiveCombatTestFixtures.CleanupTestMaterialsByPrefix(CustomSkillTestConstants.SUITE13_MATERIAL_PREFIX);

            try
            {
                Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
                RunSectionIsolated("Suite13.VanillaPoisons", () => Suite13_VanillaPoisonLiveTests.Run(player, ref passed, ref total, failures), ref total, failures);
                RunSectionIsolated("Suite13.VanillaDiseases", () => Suite13_VanillaDiseaseLiveTests.Run(player, ref passed, ref total, failures), ref total, failures);
                RunSectionIsolated("Suite13.MaterialOnHitEffects", () => Suite13_MaterialOnHitEffectLiveTests.Run(player, ref passed, ref total, failures), ref total, failures);
                RunSectionIsolated("Suite13.MagicDestruction", () => Suite13_MagicDestructionTests.Run(player, ref passed, ref total, failures), ref total, failures);
                RunSectionIsolated("Suite13.MagicRestoration", () => Suite13_MagicRestorationTests.Run(player, ref passed, ref total, failures), ref total, failures);
                RunSectionIsolated("Suite13.MagicAlterationAndIllusion", () => Suite13_MagicAlterationAndIllusionTests.Run(player, ref passed, ref total, failures), ref total, failures);
                RunSectionIsolated("Suite13.MagicMysticismAndThaumaturgy", () => Suite13_MagicMysticismAndThaumaturgyTests.Run(player, ref passed, ref total, failures), ref total, failures);
                RunSectionIsolated("Suite13.MagicMaterialExhaustiveMatrix", () => Suite13_MagicMaterialExhaustiveMatrixTests.Run(player, ref passed, ref total, failures), ref total, failures);
                RunSectionIsolated("Suite13.OnHitProbabilityAndScaling", () => Suite13_OnHitProbabilityAndScalingTests.Run(player, ref passed, ref total, failures), ref total, failures);
                RunSectionIsolated("Suite13.SavingThrowSpellEffect", () => Suite13_SavingThrowSpellEffectTests.Run(player, ref passed, ref total, failures), ref total, failures);
                RunSectionIsolated("Suite13.SpellDefenseOrder", () => Suite13_SpellDefenseOrderTests.Run(player, ref passed, ref total, failures), ref total, failures);
                RunSectionIsolated("Suite13.EquippedAndMultiEffects", () => Suite13_EquippedAndMultiEffectsLiveTests.Run(player, ref passed, ref total, failures), ref total, failures);
                CustomSkillFrameworkMod.LogTrace($"[Suite13] Completed ({passed}/{total} checks passed).");

            }
            catch (Exception ex)
            {
                CustomSkillTestHarness.RecordException("Suite13", ex, ref total, failures);
            }
            finally
            {
                Application.SetStackTraceLogType(LogType.Log, savedLogStackTrace);
                LiveCombatTestFixtures.CleanupTestMaterialsByPrefix(CustomSkillTestConstants.SUITE13_MATERIAL_PREFIX);
                LiveCombatTestFixtures.RestorePlayerSnapshot(player, snapshot);
            }

            return new SuiteOutcome { Name = "13. Live Magic, Poisons & Diseases", Passed = passed, Total = total, Failures = failures };
        }

        private static void RunSectionIsolated(string sectionName, Action body, ref int total, List<string> failures)
        {
            var secWatch = Stopwatch.StartNew();
            CustomSkillTestHarness.RunSection(sectionName, () =>
            {
                PlayerEntity p = GameManager.Instance?.PlayerEntity;
                bool deathBefore = GameManager.Instance?.PlayerDeath != null && GameManager.Instance.PlayerDeath.DeathInProgress;
                try
                {
                    if (p != null)
                    {
                        p.EntityBehaviour?.GetComponent<DaggerfallWorkshop.Game.MagicAndEffects.EntityEffectManager>()?.ClearSpellBundles();
                        p.MaxHealth = Mathf.Max(p.MaxHealth, 50000);
                        p.CurrentHealth = p.MaxHealth;
                    }
                    body();
                }
                finally
                {
                    bool deathAfter = GameManager.Instance?.PlayerDeath != null && GameManager.Instance.PlayerDeath.DeathInProgress;
                    if (!deathBefore && deathAfter)
                        UnityEngine.Debug.LogError($"[CustomSkillFramework][HealthDiag] {sectionName} triggered player death! hp={p?.CurrentHealth ?? -1}/{p?.MaxHealth ?? -1}");

                    LiveCombatTestFixtures.CleanupTestMaterialsByPrefix(CustomSkillTestConstants.SUITE13_MATERIAL_PREFIX);
                    secWatch.Stop();
                    if (secWatch.ElapsedMilliseconds > 250)
                        CustomSkillFrameworkMod.LogTrace($"[Suite13][{sectionName}] Completed in {secWatch.ElapsedMilliseconds}ms.");
                }
            }, ref total, failures);
        }
    }
}
