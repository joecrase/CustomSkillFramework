using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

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
        private const BindingFlags InstNonPub = BindingFlags.Instance | BindingFlags.NonPublic;
        private const string FIELD_SKILLS_ROLLOUT = "skillsRollout";

        /// <summary>
        /// Runs sections 8A and 8B sequentially.
        /// </summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            RunSection8A(ref passed, ref total, failures);
            RunSection8B(ref passed, ref total, failures);
        }

        /// <summary>
        /// Section 8A: Verifies all private Daggerfall Unity fields, properties, and methods used by the framework.
        /// </summary>
        private static void RunSection8A(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite08][8A] Auditing Daggerfall Unity private reflection bindings...");
            int before8A = failures.Count;

            // 8A.1: PlayerEntity level-up & skill storage fields
            CustomSkillTestHarness.CheckField(typeof(PlayerEntity), "currentLevelUpSkillSum", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(PlayerEntity), "startingLevelUpSkillSum", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(PlayerEntity), "skills", InstNonPub, ref passed, ref total, failures);

            // 8A.2: Character creation summary, bonus skills, SkillsRollout & custom class creation fields
            CustomSkillTestHarness.CheckField(typeof(CreateCharSummary), FIELD_SKILLS_ROLLOUT, InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(CreateCharAddBonusSkills), FIELD_SKILLS_ROLLOUT, InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(SkillsRollout), "primarySkills", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(SkillsRollout), "majorSkills", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(SkillsRollout), "minorSkills", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(SkillsRollout), "primarySkillLabels", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(SkillsRollout), "majorSkillLabels", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(SkillsRollout), "minorSkillLabels", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(CreateCharCustomClass), "skillButtons", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(CreateCharCustomClass), "skillLabels", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(CreateCharCustomClass), "skillsDict", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(CreateCharCustomClass), "skillsList", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(CreateCharCustomClass), "lastSkillButtonId", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(CreateCharCustomClass), "skillPicker", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(CreateCharCustomClass), "exitButton", InstNonPub, ref passed, ref total, failures);

            // 8A.3 - 8A.5: Guild, Item Maker, UI components, GPS, Missile & Guild cooldown bindings
            CustomSkillTestHarness.CheckField(typeof(DaggerfallGuildServicePopupWindow), "guild", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckProperty(typeof(DaggerfallGuildServiceTraining), "Guild", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(DaggerfallItemMakerWindow), "powersList", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(DaggerfallItemMakerWindow), "enchantmentPrimaryPicker", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(DaggerfallItemMakerWindow), "enchantmentSecondaryPicker", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckMethod(typeof(DaggerfallItemMakerWindow), "AddEnchantmentSettings", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckMethod(typeof(DaggerfallItemMakerWindow), "Refresh", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(DaggerfallMessageBox), "label", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(DaggerfallMessageBox), "nextMessageBox", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(ListBox), "OnUseSelectedItem", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(BaseScreenComponent), "OnMouseClick", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(PlayerGPS), "discoveredLocations", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(DaggerfallMissile), "impactDetected", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(DaggerfallMissile), "impactAssigned", InstNonPub, ref passed, ref total, failures);
            CustomSkillTestHarness.CheckField(typeof(Guild), "lastRankChange", InstNonPub, ref passed, ref total, failures);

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
            const BindingFlags anyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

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
            if (CustomCharacterSheetVspCompat.IsViewableSkillProgressActive)
            {
                Type vspType = ModCompatHelper.FindLoadedType("ViewableSkillProgress.ViewableSkillProgressMain");
                if (vspType == null)
                    Debug.LogWarning("[8B.2-Diag] Viewable Skill Progress active but ViewableSkillProgressMain missing.");
                CustomSkillTestHarness.Assert(vspType != null,
                    "8B.2: Viewable Skill Progress is active but ViewableSkillProgressMain could not be resolved",
                    ref passed, ref total, failures);

                if (vspType != null)
                {
                    int beforeVsp = failures.Count;
                    string[] vspProps = CustomSkillTestConstants.ViewableSkillProgressProperties;
                    for (int i = 0; i < vspProps.Length; i++)
                    {
                        CustomSkillTestHarness.CheckProperty(vspType, vspProps[i], anyStatic, ref passed, ref total, failures);
                    }
                    if (failures.Count > beforeVsp)
                        Debug.LogWarning($"[8B.2-Diag] {failures.Count - beforeVsp} ViewableSkillProgress property binding(s) failed.");
                }
            }

            // 8B.3: Training Service Overhaul (when loaded)
            Type tsoWinType = ModCompatHelper.FindLoadedType("DaggerfallWorkshop.Game.UserInterfaceWindows.TrainingServiceOverhaulWindow");
            Type tsoMainType = ModCompatHelper.FindLoadedType("TrainingServiceOverhaul.TrainingServiceOverhaulMain");
            if (tsoWinType != null || tsoMainType != null)
            {
                if (tsoWinType == null || tsoMainType == null)
                    Debug.LogWarning($"[8B.3-Diag] TrainingServiceOverhaul partial load: win={tsoWinType != null}, main={tsoMainType != null}.");
                CustomSkillTestHarness.Assert(tsoWinType != null && tsoMainType != null,
                    "8B.3: TrainingServiceOverhaul partially loaded (missing TrainingServiceOverhaulWindow or TrainingServiceOverhaulMain)",
                    ref passed, ref total, failures);

                int beforeTso = failures.Count;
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
                if (failures.Count > beforeTso)
                    Debug.LogWarning($"[8B.3-Diag] {failures.Count - beforeTso} TrainingServiceOverhaul reflection binding(s) failed.");
            }
        }
    }
}
