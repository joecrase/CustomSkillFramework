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

                RunDfuCoreAndUiReflectionChecks(ref passed, ref total, failures);
                RunOptionalThirdPartyReflectionChecks(ref passed, ref total, failures);
                RunManifestAndCompiledTypeChecks(ref passed, ref total, failures);

                CustomSkillFrameworkMod.LogTrace($"Suite08: Completed ({passed}/{total} passed).");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CustomSkillFramework] Suite08 unexpected exception: {ex}");
                failures.Add("Exception: " + ex.Message);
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

            // PlayerEntity level-up & skill storage fields
            CustomSkillTestHarness.CheckField(typeof(PlayerEntity), "currentLevelUpSkillSum", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(PlayerEntity), "startingLevelUpSkillSum", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(PlayerEntity), "skills", instNonPub, ref passed, ref total, failures);

            // Character creation summary, bonus skills & SkillsRollout fields
            CustomSkillTestHarness.CheckField(typeof(CreateCharSummary), "skillsRollout", instNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(CreateCharAddBonusSkills), "skillsRollout", instNonPub, ref passed, ref total, failures);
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


    }
}