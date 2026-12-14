using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    internal static class Suite08_ReflectionBindingsHealthTests
    {
        internal static SuiteOutcome Run()
        {
            int passed = 0, total = 0;
            var failures = new List<string>();

            try
            {
                CustomSkillFrameworkMod.LogTrace("Suite08: Starting DFU & Third-Party Reflection Bindings Health audit...");

                CustomSkillTestHarness.RunSection("Suite08.DfuCoreAndUiReflection",
                    () => RunDfuCoreAndUiReflectionChecks(ref passed, ref total, failures), ref total, failures);
                CustomSkillTestHarness.RunSection("Suite08.OptionalThirdPartyReflection",
                    () => RunOptionalThirdPartyReflectionChecks(ref passed, ref total, failures), ref total, failures);
                CustomSkillTestHarness.RunSection("Suite08.ManifestAndCompiledTypes",
                    () => RunManifestAndCompiledTypeChecks(ref passed, ref total, failures), ref total, failures);
                CustomSkillTestHarness.RunSection("Suite08.TestRunnerExceptionReporting",
                    () => RunTestRunnerExceptionReportingChecks(ref passed, ref total, failures), ref total, failures);

                CustomSkillFrameworkMod.LogTrace($"Suite08: Completed ({passed}/{total} passed).");
            }
            catch (Exception ex)
            {
                CustomSkillTestHarness.RecordException("Suite08", ex, ref total, failures);
            }

            return new SuiteOutcome
            {
                Name = "8. DFU Reflection Bindings Health",
                Passed = passed,
                Total = total,
                Failures = failures
            };
        }

        private static void RunDfuCoreAndUiReflectionChecks(ref int passed, ref int total, List<string> failures)
        {
            const BindingFlags instNonPub = BindingFlags.Instance | BindingFlags.NonPublic;
            const string FIELD_SKILLS_ROLLOUT = "skillsRollout";

            // PlayerEntity level-up & skill storage fields
            CustomSkillTestHarness.CheckField(typeof(PlayerEntity), "currentLevelUpSkillSum", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(PlayerEntity), "startingLevelUpSkillSum", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(PlayerEntity), "skills", instNonPub, ref passed, ref total, failures);

            // Character creation summary, bonus skills & SkillsRollout fields
            CustomSkillTestHarness.CheckField(typeof(CreateCharSummary), FIELD_SKILLS_ROLLOUT, instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(CreateCharAddBonusSkills), FIELD_SKILLS_ROLLOUT, instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(SkillsRollout), "primarySkills", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(SkillsRollout), "majorSkills", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(SkillsRollout), "minorSkills", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(SkillsRollout), "primarySkillLabels", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(SkillsRollout), "majorSkillLabels", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(SkillsRollout), "minorSkillLabels", instNonPub, ref passed, ref total, failures);

            // Custom class creation fields (including lastSkillButtonId used in CustomCreateCharCustomClassHook)
            CustomSkillTestHarness.CheckField(typeof(CreateCharCustomClass), "skillButtons", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(CreateCharCustomClass), "skillLabels", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(CreateCharCustomClass), "skillsDict", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(CreateCharCustomClass), "skillsList", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(CreateCharCustomClass), "lastSkillButtonId", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(CreateCharCustomClass), "skillPicker", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(CreateCharCustomClass), "exitButton", instNonPub, ref passed, ref total, failures);

            // Guild service popup & training window bindings
            CustomSkillTestHarness.CheckField(typeof(DaggerfallGuildServicePopupWindow), "guild", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckProperty(typeof(DaggerfallGuildServiceTraining), "Guild", instNonPub, ref passed, ref total, failures);

            // Item Maker, MessageBox & UI screen component bindings
            CustomSkillTestHarness.CheckField(typeof(DaggerfallItemMakerWindow), "powersList", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(DaggerfallItemMakerWindow), "enchantmentPrimaryPicker", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(DaggerfallItemMakerWindow), "enchantmentSecondaryPicker", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckMethod(typeof(DaggerfallItemMakerWindow), "AddEnchantmentSettings", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckMethod(typeof(DaggerfallItemMakerWindow), "Refresh", instNonPub, ref passed, ref total, failures);

            CustomSkillTestHarness.CheckField(typeof(DaggerfallMessageBox), "label", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(DaggerfallMessageBox), "nextMessageBox", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(ListBox), "OnUseSelectedItem", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(BaseScreenComponent), "OnMouseClick", instNonPub, ref passed, ref total, failures);

            // World, combat missile & guild cooldown reflection bindings
            CustomSkillTestHarness.CheckField(typeof(PlayerGPS), "discoveredLocations", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(DaggerfallMissile), "impactDetected", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(DaggerfallMissile), "impactAssigned", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(Guild), "lastRankChange", instNonPub, ref passed, ref total, failures);
        }


        private static void RunOptionalThirdPartyReflectionChecks(ref int passed, ref int total, List<string> failures)
        {
            const BindingFlags anyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            const BindingFlags anyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

            // 1. Roleplay Realism (when active: verify TryGetRoleplayRealismCap resolves cleanly without throwing)
            if (CustomGuildRrCompat.IsRoleplayRealismActive)
            {
                bool capResolved = CustomGuildRrCompat.TryGetRoleplayRealismCap(
                    DaggerfallConnect.DFCareer.Stats.Intelligence, out int rrCap) && rrCap > 0;
                CustomSkillTestHarness.Assert(capResolved,
                    $"RoleplayRealism is active but TryGetRoleplayRealismCap failed (cap={rrCap})",
                    ref passed, ref total, failures);
            }



            // 2. Viewable Skill Progress (when active)
            if (CustomCharacterSheetVspCompat.IsViewableSkillProgressActive)
            {
                Type vspType = ModCompatHelper.FindLoadedType("ViewableSkillProgress.ViewableSkillProgressMain");
                CustomSkillTestHarness.Assert(vspType != null,
                    "Viewable Skill Progress is active but ViewableSkillProgressMain could not be resolved",
                    ref passed, ref total, failures);

                if (vspType != null)
                {
                    string[] vspProps = new[]
                    {
                        "ProgressDisplayType", "GovernAttributeText", "ProgressTextType", "TextWithOrWithoutBrackets",
                        "ProgressTextScale", "ProgressTextColor", "ProgressBarPosX", "ProgressBarPosY",
                        "ProgressBarWidth", "ProgressBarOutlineColor", "ProgressBarColor", "ReadyToLevelBarColor",
                        "MasteredBarColor", "MaxedBarColor", "SkillReadyNotifications", "NotificationCheckFrequency",
                        "AllowHUDTextNotification", "AllowSoundNotification", "NotificationSoundClip",
                        "SoundClipVolume", "NotificationTextType"
                    };
                    for (int i = 0; i < vspProps.Length; i++)
                    {
                        CustomSkillTestHarness.CheckProperty(vspType, vspProps[i], anyStatic, ref passed, ref total, failures);
                    }
                }
            }

            // 3. Training Service Overhaul (when loaded)
            Type tsoWinType = ModCompatHelper.FindLoadedType("DaggerfallWorkshop.Game.UserInterfaceWindows.TrainingServiceOverhaulWindow");
            Type tsoMainType = ModCompatHelper.FindLoadedType("TrainingServiceOverhaul.TrainingServiceOverhaulMain");
            if (tsoWinType != null || tsoMainType != null)
            {
                CustomSkillTestHarness.Assert(tsoWinType != null && tsoMainType != null,
                "TrainingServiceOverhaul partially loaded (missing TrainingServiceOverhaulWindow or TrainingServiceOverhaulMain)",
                ref passed, ref total, failures);
                if (tsoWinType != null)
                {
                    CustomSkillTestHarness.CheckProperty(tsoWinType, "SkillToTrain", BindingFlags.Public | BindingFlags.Static, ref passed, ref total, failures);
                    CustomSkillTestHarness.CheckMethod(tsoWinType, "CalculateTrainingPrice", BindingFlags.Public | BindingFlags.Instance, ref passed, ref total, failures);
                    CustomSkillTestHarness.CheckMethod(tsoWinType, "CalculateTrainingMaximum", BindingFlags.Public | BindingFlags.Instance, ref passed, ref total, failures);
                    CustomSkillTestHarness.CheckMethod(tsoWinType, "CalculateTrainingAmount", BindingFlags.Public | BindingFlags.Instance, ref passed, ref total, failures);
                    CustomSkillTestHarness.CheckMethod(tsoWinType, "HealthDecreaseAmount", BindingFlags.Public | BindingFlags.Instance, ref passed, ref total, failures);
                    CustomSkillTestHarness.CheckMethod(tsoWinType, "MagickaDecreaseAmount", BindingFlags.Public | BindingFlags.Instance, ref passed, ref total, failures);
                    CustomSkillTestHarness.CheckMethod(tsoWinType, "GetTrainedSkillText", BindingFlags.Public | BindingFlags.Instance, ref passed, ref total, failures);
                }
                if (tsoMainType != null)
                {
                    CustomSkillTestHarness.CheckMethod(tsoMainType, "GetMaxPossibleTrain", BindingFlags.Public | BindingFlags.Static, ref passed, ref total, failures);
                    CustomSkillTestHarness.CheckMethod(tsoMainType, "GetHoursPassedTraining", BindingFlags.Public | BindingFlags.Static, ref passed, ref total, failures);
                    CustomSkillTestHarness.CheckMethod(tsoMainType, "GetAllowHPMPDamage", BindingFlags.Public | BindingFlags.Static, ref passed, ref total, failures);
                }
            }
        }
        private static void RunManifestAndCompiledTypeChecks(ref int passed, ref int total, List<string> failures)
        {
            Mod csfMod = CustomSkillFrameworkMod.ModInstance;
            CustomSkillTestHarness.Assert(csfMod != null && csfMod.ModInfo != null && csfMod.ModInfo.Files != null && csfMod.ModInfo.Files.Count > 0,
                "CustomSkillFrameworkMod.ModInstance or ModInfo.Files is missing/empty", ref passed, ref total, failures);

            if (csfMod == null)
                return;

            string[] coreCompiledTypes = new[]
            {
                "CustomSkillFramework.CustomSkillFrameworkMod",
                "CustomSkillFramework.CustomSkillRegistry",
                "CustomSkillFramework.SkillUnlockManager",
                "CustomSkillFramework.CustomGuildRegistry",
                "CustomSkillFramework.CustomSkillEnchantmentRegistry",
                "CustomSkillFramework.CustomSkillBookService",
                "CustomSkillFramework.CustomMaterialRegistry",
                "CustomSkillFramework.CustomMaterialCombatHooks",
                "CustomSkillFramework.CustomMaterialFormulaHooks",
                "CustomSkillFramework.CustomMaterialEquipmentTracker"
            };

            const string modRootDir = "Assets/Game/Mods/CustomSkillFramework";
            bool isSourceMode = Directory.Exists(modRootDir);

            // Resolve core CSF types via AppDomain in source mode, and via ModInstance.GetCompiledType in standalone .dfmod mode
            for (int i = 0; i < coreCompiledTypes.Length; i++)
            {
                Type resolved = isSourceMode
                    ? ModCompatHelper.FindLoadedType(coreCompiledTypes[i])
                    : csfMod.GetCompiledType(coreCompiledTypes[i]);
                CustomSkillTestHarness.Assert(resolved != null,
                    $"Failed to resolve core CSF type '{coreCompiledTypes[i]}' (sourceMode={isSourceMode})", ref passed, ref total, failures);
            }

            if (isSourceMode && csfMod.ModInfo?.Files != null)
            {
                var manifestSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < csfMod.ModInfo.Files.Count; i++)
                {
                    string relPath = csfMod.ModInfo.Files[i].Replace('\\', '/');
                    manifestSet.Add(relPath);
                    CustomSkillTestHarness.Assert(File.Exists(relPath),
                        $"Manifest file missing on disk (.dfmod.json mismatch): {relPath}", ref passed, ref total, failures);
                }

                string[] diskCsFiles = Directory.GetFiles(modRootDir, "*.cs", SearchOption.AllDirectories);
                for (int i = 0; i < diskCsFiles.Length; i++)
                {
                    string normDiskPath = diskCsFiles[i].Replace('\\', '/');
                    if (normDiskPath.StartsWith("Assets/Game/Mods/CustomSkillFramework/Docs/", StringComparison.OrdinalIgnoreCase))
                        continue;

                    CustomSkillTestHarness.Assert(manifestSet.Contains(normDiskPath),
                        $"Source file on disk missing from CustomSkillFramework.dfmod.json: {normDiskPath}", ref passed, ref total, failures);
                }
            }

        }

        private static void RunTestRunnerExceptionReportingChecks(ref int passed, ref int total, List<string> failures)
        {
            // 1. RecordException increments Total without incrementing Passed and unwraps TargetInvocationException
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

            // 2. RunSection catches an exception in section 1, increments Total, and still executes section 2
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

            // 3. IsSuiteOutcomePassed and FormatRunnerSummary never report all-passed when Failures.Count > 0 or Passed < Total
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

            CustomSkillTestHarness.Assert(
                exceptionRecorded && sectionIsolationOk && runnerAggregationOk,
                $"8D: TestRunner exception & failure aggregation regression check failed (rec={exceptionRecorded}, sec={sectionIsolationOk}, agg={runnerAggregationOk})",
                ref passed, ref total, failures);
        }
    }
}
