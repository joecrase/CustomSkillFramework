using System;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    public static class CustomGuildRrCompat
    {
        private const string SETTINGS_SECTION_MODULES = "Modules";
        private const string SETTINGS_KEY_TRAINING_CAP = "trainingCap";
        private const string SETTINGS_KEY_CAP_BY_STAT = "capByStat";

        private static bool detectionDone = false;
        private static bool isRoleplayRealismActive = false;

        private static object rrSettingsInstance = null;
        private static FieldInfo rrTrainingCapField = null;
        private static FieldInfo rrCapByStatField = null;

        public static bool IsRoleplayRealismActive
        {
            get
            {
                if (!detectionDone)
                    DetectRoleplayRealism();
                return isRoleplayRealismActive;
            }
        }

        public static void DetectRoleplayRealism()
        {
            CustomSkillFrameworkMod.LogTrace("CustomGuildRrCompat.DetectRoleplayRealism: enter.");
            detectionDone = true;
            isRoleplayRealismActive = false;
            rrSettingsInstance = null;
            rrTrainingCapField = null;
            rrCapByStatField = null;

            Mod rrMod = ModCompatHelper.FindEnabledMod(null, ModCompatKeys.MOD_ROLEPLAY_REALISM, ModCompatKeys.MOD_ROLEPLAY_REALISM_ALT);
            if (rrMod == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomGuildRrCompat.DetectRoleplayRealism: early exit (Roleplay Realism mod not enabled).");
                return;
            }

            isRoleplayRealismActive = true;

            try
            {
                LogRoleplayRealismIniSettings(rrMod);
                BindRoleplayRealismSettingsReflection();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[CustomSkillFramework] Roleplay Realism reflection setup warning: " + ex.Message);
            }

            CustomSkillFrameworkMod.LogTrace($"CustomGuildRrCompat.DetectRoleplayRealism: exit (Active={isRoleplayRealismActive}, hasReflectionSettings={rrSettingsInstance != null}).");
        }

        private static void LogRoleplayRealismIniSettings(Mod rrMod)
        {
            if (ModCompatHelper.TryGetSettings(rrMod, out var settings) &&
                ModCompatHelper.TryGetInt(settings, SETTINGS_SECTION_MODULES, SETTINGS_KEY_TRAINING_CAP, out int iniCap) &&
                iniCap > 0)
            {
                ModCompatHelper.TryGetBool(settings, SETTINGS_SECTION_MODULES, SETTINGS_KEY_CAP_BY_STAT, out bool iniCapByStat);
                CustomSkillFrameworkMod.LogTrace($"CustomGuildRrCompat.DetectRoleplayRealism: ModSettings read (trainingCap={iniCap}, capByStat={iniCapByStat}).");
            }
        }

        private static void BindRoleplayRealismSettingsReflection()
        {
            Type rrType = ModCompatHelper.FindLoadedType("RoleplayRealism.RoleplayRealism");
            if (rrType == null)
                return;

            FieldInfo instanceField = rrType.GetField("instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            object modObj = instanceField?.GetValue(null);
            if (modObj == null)
                return;

            FieldInfo settingsField = rrType.GetField("settings", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            rrSettingsInstance = settingsField?.GetValue(modObj);
            if (rrSettingsInstance == null)
                return;

            Type settingsType = rrSettingsInstance.GetType();
            rrTrainingCapField = settingsType.GetField(SETTINGS_KEY_TRAINING_CAP, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            rrCapByStatField = settingsType.GetField(SETTINGS_KEY_CAP_BY_STAT, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        }


        public static void ResetCache()
        {
            CustomSkillFrameworkMod.LogTrace("CustomGuildRrCompat.ResetCache: enter.");
            detectionDone = false;
            isRoleplayRealismActive = false;
            rrSettingsInstance = null;
            rrTrainingCapField = null;
            rrCapByStatField = null;
            CustomSkillFrameworkMod.LogTrace("CustomGuildRrCompat.ResetCache: exit.");
        }

        public static bool TryGetRoleplayRealismCap(DFCareer.Stats governingStat, out int maxCap)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomGuildRrCompat.TryGetRoleplayRealismCap: enter (governingStat={governingStat}).");
            maxCap = 50;
            if (!IsRoleplayRealismActive)
            {
                CustomSkillFrameworkMod.LogTrace("CustomGuildRrCompat.TryGetRoleplayRealismCap: early exit (Roleplay Realism inactive).");
                return false;
            }

            ReadRoleplayRealismCapSettings(out int baseCap, out bool capByStat);
            if (baseCap <= 0)
                baseCap = 50;

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (capByStat && player != null && governingStat != DFCareer.Stats.None)
            {
                int statVal = player.Stats.GetPermanentStatValue(governingStat);
                maxCap = Mathf.Min(baseCap, statVal);
            }
            else
            {
                maxCap = baseCap;
            }

            CustomSkillFrameworkMod.LogTrace($"CustomGuildRrCompat.TryGetRoleplayRealismCap: exit (baseCap={baseCap}, capByStat={capByStat}, maxCap={maxCap}, result=true).");
            return true;
        }

        private static void ReadRoleplayRealismCapSettings(out int baseCap, out bool capByStat)
        {
            baseCap = 50;
            capByStat = false;

            try
            {
                if (rrSettingsInstance != null)
                {
                    if (rrTrainingCapField != null)
                        baseCap = Convert.ToInt32(rrTrainingCapField.GetValue(rrSettingsInstance));
                    if (rrCapByStatField != null)
                        capByStat = Convert.ToBoolean(rrCapByStatField.GetValue(rrSettingsInstance));
                    return;
                }

                Mod rrMod = ModCompatHelper.FindEnabledMod(null, ModCompatKeys.MOD_ROLEPLAY_REALISM, ModCompatKeys.MOD_ROLEPLAY_REALISM_ALT);
                if (ModCompatHelper.TryGetSettings(rrMod, out var settings))
                {
                    int parsedCap = settings.GetInt(SETTINGS_SECTION_MODULES, SETTINGS_KEY_TRAINING_CAP);
                    if (parsedCap > 0)
                        baseCap = parsedCap;
                    capByStat = settings.GetBool(SETTINGS_SECTION_MODULES, SETTINGS_KEY_CAP_BY_STAT);
                }
            }
            catch (Exception ex)
            {
                // Fall back to default training cap (50) if Roleplay Realism settings reflection or INI lookup fails.
                CustomSkillFrameworkMod.LogTrace($"CustomGuildRrCompat.ReadRoleplayRealismCapSettings: fallback to default cap due to {ex.GetType().Name}: {ex.Message}");
            }
        }

    }
}