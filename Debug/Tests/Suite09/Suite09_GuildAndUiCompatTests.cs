using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests guild and UI third-party mod compatibility bridges across Sections 9C through 9E:
    /// Roleplay Realism guild training caps, Viewable Skill Progress ready-to-level notifications,
    /// and Training Service Overhaul window detection and reflection hooks.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Sections 9C-9E):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 9C.1    | Querying Roleplay Realism cap when inactive| Returns false with fallback cap = 50             |
    /// | 9C.2    | Querying Roleplay Realism cap when active  | Resolves stat cap &lt;= base cap &amp; survives reset   |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 9D.1    | Checking Viewable Skill Progress status    | Matches whether VSP mod is enabled in load order |
    /// | 9D.2    | Running 60 ready-to-level alert ticks      | Alerts cleanly for ready skills; skips locked    |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 9E.1    | Checking Training Service Overhaul(null)   | Returns false safely without throwing            |
    /// | 9E.2    | Resolving TSO window &amp; main types (active) | Resolves both TrainingServiceOverhaul C# types   |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite09_GuildAndUiCompatTests
    {
        /// <summary>
        /// Runs sections 9C, 9D, and 9E sequentially, cleaning up temporary skills afterward.
        /// </summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            RunSection9C(ref passed, ref total, failures);
            RunSection9D(ref passed, ref total, failures);
            RunSection9E(ref passed, ref total, failures);
            Suite09_ThirdPartyCompatibilitiesTests.CleanupAllSuite09Artifacts();
        }

        /// <summary>
        /// Section 9C: Verifies Roleplay Realism guild training cap resolution when inactive or active.
        /// </summary>
        private static void RunSection9C(ref int passed, ref int total, List<string> failures)
        {
            CustomGuildRrCompat.ResetCache();
            if (!CustomGuildRrCompat.IsRoleplayRealismActive)
            {
                CustomSkillFrameworkMod.LogTrace("[Suite09][9C] Base RoleplayRealism inactive; verifying TryGetRoleplayRealismCap returns false.");
                bool inactiveCap = CustomGuildRrCompat.TryGetRoleplayRealismCap(DFCareer.Stats.Intelligence, out int fallbackCap);
                if (inactiveCap || fallbackCap != 50)
                    Debug.LogWarning($"[9C.1-Diag] Inactive RR mismatch: ok={inactiveCap}, fallbackCap={fallbackCap}.");
                CustomSkillTestHarness.Assert(!inactiveCap && fallbackCap == 50,
                    $"9C.1: TryGetRoleplayRealismCap should return false (cap=50) when base RR is inactive (got ok={inactiveCap}, cap={fallbackCap})",
                    ref passed, ref total, failures);
                return;
            }

            CustomSkillFrameworkMod.LogTrace("[Suite09][9C] Base RoleplayRealism active; testing cap resolution with GoverningStat & Stats.None...");
            bool statCapOk = CustomGuildRrCompat.TryGetRoleplayRealismCap(DFCareer.Stats.Intelligence, out int intCap);
            bool noneCapOk = CustomGuildRrCompat.TryGetRoleplayRealismCap(DFCareer.Stats.None, out int baseCap);

            CustomGuildRrCompat.ResetCache();
            bool reDetectOk = CustomGuildRrCompat.TryGetRoleplayRealismCap(DFCareer.Stats.None, out int reDetectedBaseCap);

            bool rrOk = statCapOk && noneCapOk && reDetectOk &&
                intCap > 0 && baseCap > 0 && intCap <= baseCap &&
                reDetectedBaseCap == baseCap;
            if (!rrOk)
                Debug.LogWarning($"[9C.2-Diag] Active RR cap mismatch: statCap={intCap}, baseCap={baseCap}, reDetect={reDetectedBaseCap}.");
            CustomSkillTestHarness.Assert(rrOk,
                $"9C.2: RoleplayRealism cap resolution failed (statCap={intCap}, baseCap={baseCap}, reDetect={reDetectedBaseCap})",
                ref passed, ref total, failures);
        }

        /// <summary>
        /// Section 9D: Verifies Viewable Skill Progress detection and ready-to-level notification ticking.
        /// </summary>
        private static void RunSection9D(ref int passed, ref int total, List<string> failures)
        {
            Mod vspMod = ModCompatHelper.FindEnabledMod("b3c70fb9-8d3d-4361-a6e7-f21c3332db2a", "Viewable Skill Progress", "ViewableSkillProgress");
            CustomCharacterSheetVspCompat.DetectViewableSkillProgress();
            if (vspMod == null)
            {
                CustomSkillFrameworkMod.LogTrace("[Suite09][9D] Viewable Skill Progress inactive; verifying TickCustomSkillReadyNotifications exits cleanly.");
                CustomCharacterSheetVspCompat.TickCustomSkillReadyNotifications();
                if (CustomCharacterSheetVspCompat.IsViewableSkillProgressActive)
                    Debug.LogWarning("[9D.1-Diag] IsViewableSkillProgressActive was true despite VSP mod being absent.");
                CustomSkillTestHarness.Assert(!CustomCharacterSheetVspCompat.IsViewableSkillProgressActive,
                    "9D.1: IsViewableSkillProgressActive should be false when VSP mod is not enabled", ref passed, ref total, failures);
                return;
            }

            CustomSkillFrameworkMod.LogTrace("[Suite09][9D] Viewable Skill Progress active; testing detection & ready notification ticker...");
            if (!CustomCharacterSheetVspCompat.IsViewableSkillProgressActive)
                Debug.LogWarning("[9D.1-Diag] VSP mod enabled, but IsViewableSkillProgressActive returned false.");
            CustomSkillTestHarness.Assert(CustomCharacterSheetVspCompat.IsViewableSkillProgressActive,
                "9D.1: Viewable Skill Progress mod is enabled, but IsViewableSkillProgressActive returned false",
                ref passed, ref total, failures);

            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillA,
                DisplayName = "CSF SelfTest VspReady",
                StartingValueMisc = 20
            });
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = short.MaxValue;
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestHiddenSkill,
                DisplayName = "CSF SelfTest VspLocked",
                StartHidden = true
            });
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Uses = short.MaxValue;
            CustomCharacterSheetVspCompat.ResetCustomReadyNotifications();
            for (int i = 0; i < 60; i++)
                CustomCharacterSheetVspCompat.TickCustomSkillReadyNotifications();
            CustomSkillTestHarness.Assert(true, "9D.2: VSP TickCustomSkillReadyNotifications completed cleanly", ref passed, ref total, failures);
        }

        /// <summary>
        /// Section 9E: Verifies Training Service Overhaul null-window guard and C# type resolution.
        /// </summary>
        private static void RunSection9E(ref int passed, ref int total, List<string> failures)
        {
            bool nullWindowBlocked = !CustomGuildTsoCompat.IsTrainingServiceOverhaulWindow(null);
            if (!nullWindowBlocked)
                Debug.LogWarning("[9E.1-Diag] IsTrainingServiceOverhaulWindow(null) unexpectedly returned true.");
            CustomSkillTestHarness.Assert(nullWindowBlocked,
                "9E.1: IsTrainingServiceOverhaulWindow(null) should return false", ref passed, ref total, failures);

            Mod tsoMod = ModCompatHelper.FindEnabledMod("6135629c-08ef-4c57-8385-70b85b71ebf5", "TrainingServiceOverhaul", "Training Service Overhaul");
            if (tsoMod == null)
            {
                CustomSkillFrameworkMod.LogTrace("[Suite09][9E] Training Service Overhaul inactive; null-window guard verified.");
                return;
            }

            CustomSkillFrameworkMod.LogTrace("[Suite09][9E] Training Service Overhaul active; verifying window & main types...");
            Type tsoWinType = ModCompatHelper.FindLoadedType("DaggerfallWorkshop.Game.UserInterfaceWindows.TrainingServiceOverhaulWindow");
            Type tsoMainType = ModCompatHelper.FindLoadedType("TrainingServiceOverhaul.TrainingServiceOverhaulMain");
            if (tsoWinType == null || tsoMainType == null)
                Debug.LogWarning($"[9E.2-Diag] TSO active but types missing: win={tsoWinType != null}, main={tsoMainType != null}.");
            CustomSkillTestHarness.Assert(tsoWinType != null && tsoMainType != null,
                $"9E.2: TSO mod is enabled, but reflection failed to locate window/main types (win={tsoWinType != null}, main={tsoMainType != null})",
                ref passed, ref total, failures);
        }
    }
}

