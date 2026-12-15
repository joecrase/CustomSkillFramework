using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    /// <summary>
    /// Unity component attached to the mod host <see cref="GameObject"/> to poll
    /// custom skill advancement readiness on <c>FixedUpdate</c> for
    /// <c>Viewable Skill Progress</c> notifications.
    /// </summary>
    public class CustomCharacterSheetVspTicker : MonoBehaviour
    {
        private void FixedUpdate()
        {
            CustomCharacterSheetVspCompat.TickCustomSkillReadyNotifications();
        }
    }

    /// <summary>
    /// Detects <c>Viewable Skill Progress</c>, caches its static configuration properties,
    /// and delegates skill-ready notifications and progress bar dialog rendering to
    /// <see cref="VspReadyNotificationService"/> and <see cref="VspSkillDialogRenderer"/>.
    /// </summary>
    public static class CustomCharacterSheetVspCompat
    {
        private static bool detectionDone;
        private static bool isVspActive;
        private static Type vspMainType;
        private static PropertyInfo vspReadyNotificationsProp;
        private static PropertyInfo vspNotificationFreqProp;
        private static PropertyInfo vspAllowHudProp;
        private static PropertyInfo vspAllowSoundProp;
        private static PropertyInfo vspSoundClipProp;
        private static PropertyInfo vspSoundVolProp;
        private static PropertyInfo vspTextTypeProp;
        private static bool tickerAttached;

        /// <summary>
        /// Gets a value indicating whether <c>Viewable Skill Progress</c> is installed,
        /// enabled, and resolved in the active AppDomain.
        /// </summary>
        public static bool IsViewableSkillProgressActive
        {
            get
            {
                if (!detectionDone)
                    DetectViewableSkillProgress();
                return isVspActive;
            }
        }

        /// <summary>
        /// Detects <c>Viewable Skill Progress</c> and attaches <see cref="CustomCharacterSheetVspTicker"/>
        /// to the given host <see cref="GameObject"/> once.
        /// </summary>
        /// <param name="host">The mod host <see cref="GameObject"/>.</param>
        public static void Initialize(GameObject host)
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomCharacterSheetVspCompat.Initialize: enter (hasHost={host != null}, tickerAttached={tickerAttached}).");

            DetectViewableSkillProgress();
            if (!tickerAttached && host != null)
            {
                host.AddComponent<CustomCharacterSheetVspTicker>();
                tickerAttached = true;
            }

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomCharacterSheetVspCompat.Initialize: exit (tickerAttached={tickerAttached}).");
        }

        /// <summary>
        /// Locates <c>ViewableSkillProgressMain</c> and caches its static notification properties.
        /// </summary>
        public static void DetectViewableSkillProgress()
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("CustomCharacterSheetVspCompat.DetectViewableSkillProgress: enter.");

            detectionDone = true;
            isVspActive = false;
            vspMainType = null;

            Mod vspMod = ModCompatHelper.FindEnabledMod(
                ModCompatKeys.GUID_VIEWABLE_SKILL_PROGRESS,
                ModCompatKeys.MOD_VIEWABLE_SKILL_PROGRESS,
                VspReflectionKeys.MOD_NAME_COMPACT);

            if (vspMod == null)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("CustomCharacterSheetVspCompat.DetectViewableSkillProgress: early exit (Viewable Skill Progress mod not enabled).");
                return;
            }

            vspMainType = ModCompatHelper.FindLoadedType(VspReflectionKeys.MAIN_TYPE_FULL_NAME);
            isVspActive = vspMainType != null;
            if (isVspActive)
            {
                const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                vspReadyNotificationsProp = vspMainType.GetProperty(VspReflectionKeys.PROP_SKILL_READY_NOTIFICATIONS, flags);
                vspNotificationFreqProp = vspMainType.GetProperty(VspReflectionKeys.PROP_NOTIFICATION_CHECK_FREQUENCY, flags);
                vspAllowHudProp = vspMainType.GetProperty(VspReflectionKeys.PROP_ALLOW_HUD_TEXT_NOTIFICATION, flags);
                vspAllowSoundProp = vspMainType.GetProperty(VspReflectionKeys.PROP_ALLOW_SOUND_NOTIFICATION, flags);
                vspSoundClipProp = vspMainType.GetProperty(VspReflectionKeys.PROP_NOTIFICATION_SOUND_CLIP, flags);
                vspSoundVolProp = vspMainType.GetProperty(VspReflectionKeys.PROP_SOUND_CLIP_VOLUME, flags);
                vspTextTypeProp = vspMainType.GetProperty(VspReflectionKeys.PROP_NOTIFICATION_TEXT_TYPE, flags);
            }

            if (CustomSkillFrameworkMod.VerboseLogging)
            {
                CustomSkillFrameworkMod.LogTrace(
                    $"CustomCharacterSheetVspCompat.DetectViewableSkillProgress: exit (Active={isVspActive}, TypeFound={vspMainType != null}).");
            }
        }

        /// <summary>
        /// Resets cached custom skill ready-notification tracking (e.g., on save load or new game).
        /// </summary>
        public static void ResetCustomReadyNotifications()
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("CustomCharacterSheetVspCompat.ResetCustomReadyNotifications: enter.");

            VspReadyNotificationService.Reset();

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("CustomCharacterSheetVspCompat.ResetCustomReadyNotifications: exit.");
        }

        /// <summary>
        /// Displays the <c>Viewable Skill Progress</c> skill progress dialog for the given
        /// vanilla and custom skills.
        /// </summary>
        /// <param name="uiManager">The active Daggerfall UI manager.</param>
        /// <param name="parentWindow">The parent character sheet window.</param>
        /// <param name="playerEntity">The player whose skill levels and tallies are displayed.</param>
        /// <param name="visibleVanillaSkills">Visible vanilla skills belonging to the clicked group.</param>
        /// <param name="matchingCustomSkills">Visible custom skills belonging to the clicked group.</param>
        /// <param name="twoColumn">Whether to render skills in two columns (used for Misc skills).</param>
        public static void ShowVspSkillsDialog(
            IUserInterfaceManager uiManager,
            IUserInterfaceWindow parentWindow,
            PlayerEntity playerEntity,
            List<DFCareer.Skills> visibleVanillaSkills,
            List<(CustomSkillDefinition def, CustomSkillState state)> matchingCustomSkills,
            bool twoColumn)
        {
            VspSkillDialogRenderer.ShowDialog(
                uiManager, parentWindow, playerEntity, visibleVanillaSkills, matchingCustomSkills, twoColumn);
        }

        /// <summary>
        /// Polls custom skill readiness on <c>FixedUpdate</c> intervals and dispatches VSP notifications.
        /// </summary>
        public static void TickCustomSkillReadyNotifications()
        {
            VspReadyNotificationService.Tick();
        }

        /// <summary>
        /// Reads a static property by name from <c>ViewableSkillProgressMain</c>, returning
        /// <paramref name="fallback"/> if VSP is unavailable or the property cannot be read.
        /// </summary>
        internal static T GetVspProp<T>(string propName, T fallback)
        {
            if (vspMainType == null)
                return fallback;

            try
            {
                PropertyInfo prop = vspMainType.GetProperty(propName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (prop != null)
                {
                    object val = prop.GetValue(null, null);
                    if (val is T typed)
                        return typed;
                }
            }
            catch (Exception ex)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"CustomCharacterSheetVspCompat.GetVspProp('{propName}'): fallback used ({ex.GetType().Name}: {ex.Message}).");
            }
            return fallback;
        }

        internal static bool AreReadyNotificationsEnabled() => ReadCachedVspProp(vspReadyNotificationsProp, false);
        internal static int GetNotificationCheckFrequency() => ReadCachedVspProp(vspNotificationFreqProp, 1);
        internal static bool AllowHudTextNotification() => ReadCachedVspProp(vspAllowHudProp, true);
        internal static bool AllowSoundNotification() => ReadCachedVspProp(vspAllowSoundProp, false);
        internal static int GetNotificationSoundClipIndex() => ReadCachedVspProp(vspSoundClipProp, 0);
        internal static float GetSoundClipVolume() => ReadCachedVspProp(vspSoundVolProp, 1f);
        internal static int GetNotificationTextType() => ReadCachedVspProp(vspTextTypeProp, 0);

        private static T ReadCachedVspProp<T>(PropertyInfo prop, T fallback)
        {
            if (prop == null)
                return fallback;

            try
            {
                object val = prop.GetValue(null, null);
                if (val is T typed)
                    return typed;
            }
            catch (Exception ex)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"CustomCharacterSheetVspCompat.ReadCachedVspProp('{prop.Name}'): fallback used ({ex.GetType().Name}: {ex.Message}).");
            }
            return fallback;
        }
    }
}