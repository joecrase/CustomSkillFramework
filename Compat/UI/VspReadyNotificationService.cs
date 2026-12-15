using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Serialization;

namespace CustomSkillFramework
{
    /// <summary>
    /// Polls active custom skills on <c>FixedUpdate</c> intervals and dispatches
    /// <c>Viewable Skill Progress</c> HUD text and sound notifications when a custom
    /// skill reaches enough tallies to advance.
    /// </summary>
    internal static class VspReadyNotificationService
    {
        private static int fixedUpdateCounter;
        private static readonly HashSet<string> NotifiedReadyCustomSkills =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static readonly short[] ValidSoundClipIndexArray = new short[]
        {
            361, 74, 300, 316, 362, 363, 364, 383, 380, 449,
            450, 452, 304, 308, 18, 19, 94, 107, 69, 16,
            31, 348, 342, 26, 365, 28, 369, 370, 366, 32,
            33, 99, 100, 101, 102, 103, 129, 134, 158, 196,
            197, 320, 39, 321, 335, 251, 155, 156, 161, 162,
            164, 165, 167, 168, 200, 205, 202, 208, 455, 302,
            345, 456
        };

        /// <summary>
        /// Clears the set of already-notified custom skills and resets the fixed-update counter.
        /// </summary>
        internal static void Reset()
        {
            NotifiedReadyCustomSkills.Clear();
            fixedUpdateCounter = 0;
        }

        /// <summary>
        /// Evaluates custom skill readiness when VSP ready notifications are enabled and
        /// the configured check frequency interval elapses.
        /// </summary>
        internal static void Tick()
        {
            if (!CanEvaluateNotifications())
                return;

            int freq = Mathf.Max(1, CustomCharacterSheetVspCompat.GetNotificationCheckFrequency());
            if (++fixedUpdateCounter < 50 * freq)
                return;
            fixedUpdateCounter = 0;

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return;

            EvaluateAllCustomSkills(player);
        }

        private static bool CanEvaluateNotifications()
        {
            return CustomCharacterSheetVspCompat.IsViewableSkillProgressActive &&
                   CustomSkillRegistry.Definitions.Count > 0 &&
                   !SaveLoadManager.Instance.LoadInProgress &&
                   !GameManager.IsGamePaused &&
                   CustomCharacterSheetVspCompat.AreReadyNotificationsEnabled();
        }

        private static void EvaluateAllCustomSkills(PlayerEntity player)
        {
            bool anyMastered = SkillAdvancementFormulas.HasMasteredPrimarySkill(player);
            foreach (var kvp in CustomSkillRegistry.Definitions)
            {
                CustomSkillDefinition def = kvp.Value;
                if (!IsSkillEligibleForReadyCheck(def, anyMastered, out CustomSkillState state))
                    continue;

                int needed = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(def, state, player);
                int effectiveUses = SkillAdvancementFormulas.GetEffectiveSkillUses(state.Uses, player);
                if (effectiveUses < needed)
                {
                    NotifiedReadyCustomSkills.Remove(def.SkillId);
                    continue;
                }

                if (NotifiedReadyCustomSkills.Add(def.SkillId))
                    DispatchReadyNotification(def, effectiveUses, needed);
            }
        }

        private static bool IsSkillEligibleForReadyCheck(CustomSkillDefinition def, bool anyMastered, out CustomSkillState state)
        {
            if (!CustomSkillRegistry.ActiveStates.TryGetValue(def.SkillId, out state))
                return false;
            if (!state.IsUnlocked || state.Level >= 100)
                return false;
            return !(anyMastered && state.Level >= 95);
        }

        private static void DispatchReadyNotification(CustomSkillDefinition def, int effectiveUses, int needed)
        {
            bool allowHud = CustomCharacterSheetVspCompat.AllowHudTextNotification();
            bool allowSound = CustomCharacterSheetVspCompat.AllowSoundNotification();
            if (CustomSkillFrameworkMod.VerboseLogging)
            {
                CustomSkillFrameworkMod.LogTrace(
                    $"VspReadyNotificationService.DispatchReadyNotification: '{def.SkillId}' ready ({effectiveUses}/{needed}, allowHud={allowHud}, allowSound={allowSound}).");
            }

            if (allowHud)
                DaggerfallUI.AddHUDText(FormatReadyText(def.DisplayName, CustomCharacterSheetVspCompat.GetNotificationTextType()), 3f);

            if (allowSound && DaggerfallUI.Instance?.DaggerfallAudioSource != null && !DaggerfallUI.Instance.DaggerfallAudioSource.IsPlaying())
            {
                int clampedIdx = Mathf.Clamp(CustomCharacterSheetVspCompat.GetNotificationSoundClipIndex(), 0, ValidSoundClipIndexArray.Length - 1);
                float soundVol = CustomCharacterSheetVspCompat.GetSoundClipVolume();
                DaggerfallUI.Instance.DaggerfallAudioSource.PlayOneShot((SoundClips)ValidSoundClipIndexArray[clampedIdx], 0f, soundVol);
            }
        }

        private static string FormatReadyText(string skillName, int textType)
        {
            if (textType != 1)
                return skillName + " is ready.";

            switch (UnityEngine.Random.Range(0, 4))
            {
                case 0: return "You should meditate on what you have learned about " + skillName + ".";
                case 1: return "Perhaps it is time to reflect on what you have learned about " + skillName + ".";
                case 2: return "After much practice, you feel ready to advance further in " + skillName + ".";
                default: return "You should rest on what you have learned about " + skillName + ".";
            }
        }
    }
}
