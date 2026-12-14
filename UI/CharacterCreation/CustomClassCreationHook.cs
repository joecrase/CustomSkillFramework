using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;

namespace CustomSkillFramework
{
    public static class CustomClassCreationHook
    {
        // Verified against CreateCharSummary.cs line 42 & CreateCharAddBonusSkills.cs line 34
        private static readonly FieldInfo summarySkillsRolloutField =
            typeof(CreateCharSummary).GetField(DfuReflectionKeys.FIELD_SKILLS_ROLLOUT, BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo bonusSkillsRolloutField =
            typeof(CreateCharAddBonusSkills).GetField(DfuReflectionKeys.FIELD_SKILLS_ROLLOUT, BindingFlags.Instance | BindingFlags.NonPublic);

        // Verified against SkillsRollout.cs lines 46-52
        private static readonly FieldInfo rolloutPrimarySkillsField =
            typeof(SkillsRollout).GetField("primarySkills", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo rolloutMajorSkillsField =
            typeof(SkillsRollout).GetField("majorSkills", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo rolloutMinorSkillsField =
            typeof(SkillsRollout).GetField("minorSkills", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo rolloutPrimaryLabelsField =
            typeof(SkillsRollout).GetField("primarySkillLabels", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo rolloutMajorLabelsField =
            typeof(SkillsRollout).GetField("majorSkillLabels", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo rolloutMinorLabelsField =
            typeof(SkillsRollout).GetField("minorSkillLabels", BindingFlags.Instance | BindingFlags.NonPublic);

        private static bool isHooked = false;

        private static CreateCharAddBonusSkills activeBonusSkillsWindow = null;
        private static bool bonusSkillsInjected = false;

        private static CreateCharSummary activeSummaryWindow = null;
        private static bool summaryInjectedForCurrentDoc = false;

        /// <summary>
        /// Subscribes to character creation window transitions and <see cref="StartGameBehaviour.OnStartGame"/>.
        /// </summary>
        public static void Initialize()
        {
            CustomSkillFrameworkMod.LogTrace($"CustomClassCreationHook.Initialize: enter (alreadyHooked={isHooked}).");
            if (isHooked)
            {
                CustomSkillFrameworkMod.LogTrace("CustomClassCreationHook.Initialize: early exit (already initialized).");
                return;
            }

            WindowRouter.OnWindowPushed<CreateCharCustomClass>(CustomCreateCharCustomClassHook.AttachToWindow);
            WindowRouter.OnAnyWindowChange(OnWindowChange);
            StartGameBehaviour.OnStartGame += OnStartGameHandler;
            isHooked = true;
            CustomSkillFrameworkMod.LogTrace("CustomClassCreationHook.Initialize: exit (initialized=true).");
        }

        /// <summary>
        /// Polls active <see cref="CreateCharAddBonusSkills"/> and <see cref="CreateCharSummary"/>
        /// windows so custom skill starting values and labels inject on the exact frame DFU populates
        /// <see cref="SkillsRollout"/>.
        /// </summary>
        internal static void TickSummaryScreenSync()
        {
            if (!CharacterCreationStaging.HasPendingCreationSlots)
                return;

            SyncBonusSkillsRollout();
            SyncSummaryWindowRollout();
        }

        /// <summary>
        /// Synchronizes <see cref="activeBonusSkillsWindow"/>'s <see cref="SkillsRollout"/> when valid.
        /// </summary>
        private static void SyncBonusSkillsRollout()
        {
            if (activeBonusSkillsWindow == null)
                return;

            SkillsRollout bonusRollout = bonusSkillsRolloutField?.GetValue(activeBonusSkillsWindow) as SkillsRollout;
            if (bonusRollout == null || !HasValidRolloutSkills(bonusRollout))
                return;

            if (!bonusSkillsInjected)
            {
                InjectCustomSkillsIntoRollout(bonusRollout, null);
                bonusSkillsInjected = true;
            }
            else
            {
                CaptureFinalLevelsFromRollout(bonusRollout);
            }
        }

        /// <summary>
        /// Synchronizes <see cref="activeSummaryWindow"/>'s <see cref="SkillsRollout"/> once its
        /// <see cref="CharacterDocument"/> career is assigned.
        /// </summary>
        private static void SyncSummaryWindowRollout()
        {
            CharacterDocument doc = activeSummaryWindow?.CharacterDocument;
            if (doc?.career == null)
                return;

            SkillsRollout summaryRollout = summarySkillsRolloutField?.GetValue(activeSummaryWindow) as SkillsRollout;
            if (summaryRollout == null)
                return;

            if (!summaryInjectedForCurrentDoc)
            {
                InjectCustomSkillsIntoRollout(summaryRollout, doc);
                summaryInjectedForCurrentDoc = true;
            }
            else
            {
                CaptureFinalLevelsFromRollout(summaryRollout);
            }
        }

        // Verified against StartGameBehaviour.cs lines 379, 425, 460:
        // OnStartGame fires AFTER playerEntity.AssignCharacter(characterDocument) and BiogFile.ApplyEffects(...)
        private static void OnStartGameHandler(object sender, EventArgs e)
        {
            CustomSkillFrameworkMod.LogTrace("StartGameBehaviour.OnStartGame fired — finalizing custom career skills and level-up pool...");
            if (CharacterCreationStaging.HasPendingCreationSlots)
            {
                FinalizeCustomSkillsOnCreatedCharacter();
            }
            NeutralizeAndRestorePlaceholderSkills();
            SkillAdvancementFormulas.MarkNewCharacterCreation();
            SkillAdvancementFormulas.SyncPlayerLevelUpSkillSum(GameManager.Instance?.PlayerEntity);
        }

        /// <summary>
        /// Tracks transitions across custom-class creation, bonus-skills, and summary windows.
        /// </summary>
        private static void OnWindowChange(IUserInterfaceWindow topWindow)
        {
            if (topWindow == null)
                return;

            if (topWindow is CreateCharCustomClass ccWin)
                CustomCreateCharCustomClassHook.AttachToWindow(ccWin);

            if (topWindow is DaggerfallListPickerWindow picker &&
                picker.PreviousWindow is CreateCharCustomClass parentCustomClass)
            {
                CustomCreateCharCustomClassHook.HandleSkillPickerOpened(parentCustomClass, picker);
            }

            UpdateBonusSkillsWindowTracking(topWindow as CreateCharAddBonusSkills);
            UpdateSummaryWindowTracking(topWindow as CreateCharSummary);
        }

        /// <summary>
        /// Updates <see cref="activeBonusSkillsWindow"/> tracking when entering or leaving <see cref="CreateCharAddBonusSkills"/>.
        /// </summary>
        private static void UpdateBonusSkillsWindowTracking(CreateCharAddBonusSkills bonusWindow)
        {
            if (bonusWindow != null)
            {
                if (!ReferenceEquals(activeBonusSkillsWindow, bonusWindow))
                {
                    activeBonusSkillsWindow = bonusWindow;
                    bonusSkillsInjected = false;
                }
                TickSummaryScreenSync();
            }
            else if (activeBonusSkillsWindow != null)
            {
                SkillsRollout bonusRollout = bonusSkillsRolloutField?.GetValue(activeBonusSkillsWindow) as SkillsRollout;
                if (bonusRollout != null)
                    CaptureFinalLevelsFromRollout(bonusRollout);

                activeBonusSkillsWindow = null;
                bonusSkillsInjected = false;
            }
        }

        /// <summary>
        /// Updates <see cref="activeSummaryWindow"/> tracking when entering or leaving <see cref="CreateCharSummary"/>.
        /// </summary>
        private static void UpdateSummaryWindowTracking(CreateCharSummary summaryWindow)
        {
            if (summaryWindow != null)
            {
                if (!ReferenceEquals(activeSummaryWindow, summaryWindow))
                {
                    activeSummaryWindow = summaryWindow;
                    summaryInjectedForCurrentDoc = false;
                }
                TickSummaryScreenSync();
            }
            else if (activeSummaryWindow != null)
            {
                SkillsRollout summaryRollout = summarySkillsRolloutField?.GetValue(activeSummaryWindow) as SkillsRollout;
                if (summaryRollout != null)
                    CaptureFinalLevelsFromRollout(summaryRollout);

                activeSummaryWindow = null;
                summaryInjectedForCurrentDoc = false;
            }
        }

        private static bool HasValidRolloutSkills(SkillsRollout rollout)
        {
            DFCareer.Skills[] prim = rolloutPrimarySkillsField?.GetValue(rollout) as DFCareer.Skills[];
            return prim != null && prim.Length > 0 && prim[0] != DFCareer.Skills.None;
        }

        private static DFCareer.Skills GetRolloutSlotSkill(SkillsRollout rollout, int slot)
        {
            if (slot >= 0 && slot <= 2)
            {
                DFCareer.Skills[] prim = rolloutPrimarySkillsField?.GetValue(rollout) as DFCareer.Skills[];
                return (prim != null && slot < prim.Length) ? prim[slot] : DFCareer.Skills.None;
            }
            if (slot >= 3 && slot <= 5)
            {
                DFCareer.Skills[] maj = rolloutMajorSkillsField?.GetValue(rollout) as DFCareer.Skills[];
                int idx = slot - 3;
                return (maj != null && idx < maj.Length) ? maj[idx] : DFCareer.Skills.None;
            }
            if (slot >= 6 && slot <= 11)
            {
                DFCareer.Skills[] min = rolloutMinorSkillsField?.GetValue(rollout) as DFCareer.Skills[];
                int idx = slot - 6;
                return (min != null && idx < min.Length) ? min[idx] : DFCareer.Skills.None;
            }
            return DFCareer.Skills.None;
        }

        private static void InjectCustomSkillsIntoRollout(SkillsRollout skillsRollout, CharacterDocument optionalDoc)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomClassCreationHook.InjectCustomSkillsIntoRollout: enter (hasRollout={skillsRollout != null}, hasDoc={optionalDoc != null}).");
            if (skillsRollout == null || !CharacterCreationStaging.HasPendingCreationSlots)
            {
                CustomSkillFrameworkMod.LogTrace("CustomClassCreationHook.InjectCustomSkillsIntoRollout: early exit (null rollout or no pending creation slots).");
                return;
            }


            DaggerfallSkills startSkills = skillsRollout.StartingSkills;
            DaggerfallSkills workSkills = skillsRollout.WorkingSkills;

            bool modified = false;
            for (int slot = 0; slot < 12; slot++)
            {
                DFCareer.Skills skill = optionalDoc?.career != null
                ? CustomCreateCharCustomClassHook.GetCareerSlotSkill(optionalDoc.career, slot)
                : GetRolloutSlotSkill(skillsRollout, slot);
                CustomSkillDefinition customDef = CharacterCreationStaging.GetPendingDefinitionForPlaceholder(skill);
                if (customDef == null)
                    continue;
                CustomSkillTier tier = CustomCreateCharCustomClassHook.GetTierForSlotIndex(slot);
                short customStartVal = GetStartingValueForTier(customDef, tier);
                short oldStartVal = startSkills.GetPermanentSkillValue(skill);
                int delta = customStartVal - oldStartVal;
                if (delta != 0)
                {
                    startSkills.SetPermanentSkillValue(skill, customStartVal);
                    short curWorking = workSkills.GetPermanentSkillValue(skill);
                    workSkills.SetPermanentSkillValue(skill, (short)Mathf.Clamp(curWorking + delta, 1, 100));
                    modified = true;
                }
            }
            if (modified)
            {
                skillsRollout.StartingSkills = startSkills;
                skillsRollout.WorkingSkills = workSkills;
                if (optionalDoc != null)
                {
                    optionalDoc.startingSkills.Copy(startSkills);
                    optionalDoc.workingSkills.Copy(workSkills);
                }
                CustomSkillFrameworkMod.LogTrace("Updated SkillsRollout with custom skill starting values.");
            }
            ReplaceRolloutPlaceholderLabels(skillsRollout, optionalDoc?.career);
            CaptureFinalLevelsFromRollout(skillsRollout);
            CustomSkillFrameworkMod.LogTrace($"CustomClassCreationHook.InjectCustomSkillsIntoRollout: exit (modified={modified}).");
        }

        private static void CaptureFinalLevelsFromRollout(SkillsRollout skillsRollout)
        {
            if (skillsRollout == null)
                return;
            DaggerfallSkills workSkills = skillsRollout.WorkingSkills;
            IEnumerable<int> bioBonuses = skillsRollout.SkillBonuses;
            for (int slot = 0; slot < 12; slot++)
            {
                DFCareer.Skills skill = GetRolloutSlotSkill(skillsRollout, slot);
                CustomSkillDefinition def = CharacterCreationStaging.GetPendingDefinitionForPlaceholder(skill);
                if (def != null)
                {
                    int workingVal = workSkills.GetPermanentSkillValue(skill);
                    if (bioBonuses != null && (int)skill >= 0)
                    {
                        workingVal += bioBonuses.ElementAtOrDefault((int)skill);
                    }
                    if (workingVal > 0)
                    {
                        CharacterCreationStaging.SetPendingCreationFinalLevel(def.SkillId, (short)Mathf.Clamp(workingVal, 1, 100));
                    }
                }
            }
        }
        // Verified against SkillsRollout.cs lines 50-56 (primarySkillLabels, majorSkillLabels, minorSkillLabels)
        private static void ReplaceRolloutPlaceholderLabels(SkillsRollout skillsRollout, DFCareer optionalCareer)
        {
            TextLabel[] primLabels = rolloutPrimaryLabelsField?.GetValue(skillsRollout) as TextLabel[];
            TextLabel[] majLabels = rolloutMajorLabelsField?.GetValue(skillsRollout) as TextLabel[];
            TextLabel[] minLabels = rolloutMinorLabelsField?.GetValue(skillsRollout) as TextLabel[];
            for (int slot = 0; slot < 12; slot++)
            {
                DFCareer.Skills skill = optionalCareer != null
                ? CustomCreateCharCustomClassHook.GetCareerSlotSkill(optionalCareer, slot)
                : GetRolloutSlotSkill(skillsRollout, slot);
                CustomSkillDefinition def = CharacterCreationStaging.GetPendingDefinitionForPlaceholder(skill);
                if (def == null)
                    continue;
                if (slot >= 0 && slot <= 2 && primLabels != null && slot < primLabels.Length && primLabels[slot] != null)
                    primLabels[slot].Text = def.DisplayName;
                else if (slot >= 3 && slot <= 5 && majLabels != null && (slot - 3) < majLabels.Length && majLabels[slot - 3] != null)
                    majLabels[slot - 3].Text = def.DisplayName;
                else if (slot >= 6 && slot <= 11 && minLabels != null && (slot - 6) < minLabels.Length && minLabels[slot - 6] != null)
                    minLabels[slot - 6].Text = def.DisplayName;
            }
        }
        /// <summary>
        /// Finalizes custom career skills on <paramref name="targetPlayer"/> via <see cref="PlaceholderSkillNeutralizer"/>.
        /// </summary>
        internal static void FinalizeCustomSkillsOnCreatedCharacter(PlayerEntity targetPlayer = null)
        {
            PlaceholderSkillNeutralizer.FinalizeCustomSkillsOnCreatedCharacter(targetPlayer);
        }

        /// <summary>
        /// Repairs empty career slots and zeroes out placeholder vanilla skills via <see cref="PlaceholderSkillNeutralizer"/>.
        /// </summary>
        public static void NeutralizeAndRestorePlaceholderSkills(PlayerEntity targetPlayer = null)
        {
            PlaceholderSkillNeutralizer.NeutralizeAndRestorePlaceholderSkills(targetPlayer);
        }

        /// <summary>
        /// Returns the pre-neutralization base value for a placeholder vanilla <paramref name="skill"/>.
        /// </summary>
        public static short GetOriginalPlaceholderBaseValue(DFCareer.Skills skill)
        {
            return PlaceholderSkillNeutralizer.GetOriginalPlaceholderBaseValue(skill);
        }
        private static short GetStartingValueForTier(CustomSkillDefinition def, CustomSkillTier tier)
        {
            switch (tier)
            {
                case CustomSkillTier.Primary:
                    return def.StartingValuePrimary;
                case CustomSkillTier.Major:
                    return def.StartingValueMajor;
                case CustomSkillTier.Minor:
                    return def.StartingValueMinor;
                default:
                    return def.StartingValueMisc;
            }
        }
    }
}