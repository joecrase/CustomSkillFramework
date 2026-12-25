using System;
using System.Collections.Generic;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Audits Daggerfall Unity private reflection bindings and optional third-party mod hooks
    /// across Sections 8A and 8B so any upstream DFU or mod update that renames an internal
    /// field, property, or method is caught immediately.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Sections 8A-8B):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 8A.1    | Inspecting PlayerEntity private fields     | Finds currentLevelUpSkillSum, startingSum, skills|
    /// | 8A.2    | Inspecting Character Creation UI fields    | Finds SkillsRollout &amp; CreateCharCustomClass slots|
    /// | 8A.3    | Inspecting Guild popup &amp; training bindings | Finds guild field and Guild property cleanly     |
    /// | 8A.4    | Inspecting Item Maker &amp; MessageBox fields  | Finds powersList, pickers, labels, click events  |
    /// | 8A.5    | Inspecting GPS, Missile &amp; Guild cooldowns  | Finds discoveredLocations, impact flags, rank    |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 8B.1    | Auditing Roleplay Realism (when active)    | TryGetRoleplayRealismCap returns positive cap    |
    /// | 8B.2    | Auditing Viewable Skill Progress (active)  | Resolves main type and all 21 display properties |
    /// | 8B.3    | Auditing Training Service Overhaul (active)| Resolves window/main types and 10 pricing hooks  |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite08_DfuAndThirdPartyReflectionTests
    {
        /// <summary>
        /// Runs sections 8A and 8B sequentially.
        /// </summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            RunSection8A(ref passed, ref total, failures);
            RunSection8B(ref passed, ref total, failures);
        }

        /// <summary>
        /// Section 8A: Verifies all private Daggerfall Unity fields, properties, and methods via <see cref="Suite08_ReflectionTables.DfuReflectionBindings"/>.
        /// </summary>
        private static void RunSection8A(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite08][8A] Auditing Daggerfall Unity private reflection bindings...");
            int before8A = failures.Count;
            Suite08_ReflectionTables.VerifySpecs(Suite08_ReflectionTables.DfuReflectionBindings, ref passed, ref total, failures);
            if (failures.Count > before8A)
                Debug.LogWarning($"[8A.1-Diag] {failures.Count - before8A} DFU reflection binding(s) failed.");
        }

        /// <summary>
        /// Section 8B: Verifies optional third-party mod reflection bindings when those mods are active
        /// (Roleplay Realism, Viewable Skill Progress, and Training Service Overhaul).
        /// </summary>
        private static void RunSection8B(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite08][8B] Auditing optional third-party mod reflection bindings...");

            // 8B.1: Roleplay Realism (when active: verify TryGetRoleplayRealismCap resolves cleanly)
            if (CustomGuildRrCompat.IsRoleplayRealismActive)
            {
                bool capResolved = CustomGuildRrCompat.TryGetRoleplayRealismCap(
                    DaggerfallConnect.DFCareer.Stats.Intelligence, out int rrCap) && rrCap > 0;
                if (!capResolved)
                    Debug.LogWarning($"[8B.1-Diag] RoleplayRealism active but TryGetRoleplayRealismCap returned cap={rrCap}.");
                CustomSkillTestHarness.Assert(capResolved,
                    $"8B.1: RoleplayRealism is active but TryGetRoleplayRealismCap failed (cap={rrCap})",
                    ref passed, ref total, failures);
            }

            // 8B.2: Viewable Skill Progress (when active)
            VerifyViewableSkillProgressBindings(ref passed, ref total, failures);

            // 8B.3: Training Service Overhaul (when loaded)
            VerifyTrainingServiceOverhaulBindings(ref passed, ref total, failures);
        }

        private static void VerifyViewableSkillProgressBindings(ref int passed, ref int total, List<string> failures)
        {
            if (!CustomCharacterSheetVspCompat.IsViewableSkillProgressActive)
                return;

            Type vspType = ModCompatHelper.FindLoadedType("ViewableSkillProgress.ViewableSkillProgressMain");
            if (vspType == null)
            {
                Debug.LogWarning("[8B.2-Diag] Viewable Skill Progress active but ViewableSkillProgressMain missing.");
                CustomSkillTestHarness.Assert(false,
                    "8B.2: Viewable Skill Progress is active but ViewableSkillProgressMain could not be resolved",
                    ref passed, ref total, failures);
                return;
            }

            CustomSkillTestHarness.Assert(true,
                "8B.2: Viewable Skill Progress main type resolved",
                ref passed, ref total, failures);
            int beforeVsp = failures.Count;
            string[] vspProps = CustomSkillTestConstants.ViewableSkillProgressProperties;
            for (int i = 0; i != vspProps.Length; i++)
                CustomSkillTestHarness.CheckProperty(vspType, vspProps[i], Suite08_ReflectionTables.AnyStatic, ref passed, ref total, failures);
            if (failures.Count > beforeVsp)
                Debug.LogWarning($"[8B.2-Diag] {failures.Count - beforeVsp} ViewableSkillProgress property binding(s) failed.");
        }

        private static void VerifyTrainingServiceOverhaulBindings(ref int passed, ref int total, List<string> failures)
        {
            Type tsoWinType = ModCompatHelper.FindLoadedType("DaggerfallWorkshop.Game.UserInterfaceWindows.TrainingServiceOverhaulWindow");
            Type tsoMainType = ModCompatHelper.FindLoadedType("TrainingServiceOverhaul.TrainingServiceOverhaulMain");
            if (tsoWinType == null && tsoMainType == null)
                return;

            if (tsoWinType == null || tsoMainType == null)
                Debug.LogWarning($"[8B.3-Diag] TrainingServiceOverhaul partial load: win={tsoWinType != null}, main={tsoMainType != null}.");
            CustomSkillTestHarness.Assert(tsoWinType != null && tsoMainType != null,
                "8B.3: TrainingServiceOverhaul partially loaded (missing TrainingServiceOverhaulWindow or TrainingServiceOverhaulMain)",
                ref passed, ref total, failures);

            int beforeTso = failures.Count;
            ReflectionMemberSpec[] specs = Suite08_ReflectionTables.BuildTrainingServiceOverhaulSpecs(tsoWinType, tsoMainType);
            Suite08_ReflectionTables.VerifySpecs(specs, ref passed, ref total, failures);
            if (failures.Count > beforeTso)
                Debug.LogWarning($"[8B.3-Diag] {failures.Count - beforeTso} TrainingServiceOverhaul reflection binding(s) failed.");
        }
    }
}
