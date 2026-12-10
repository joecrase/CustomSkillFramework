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
        private const string RoleplayRealismModTitle = "RoleplayRealism";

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

            Mod rrMod = null;
            if (ModManager.Instance != null)
            {
                Mod exact1 = ModManager.Instance.GetMod(RoleplayRealismModTitle);
                Mod exact2 = ModManager.Instance.GetMod("Roleplay Realism");
                if (exact1 != null && exact1.Enabled)
                    rrMod = exact1;
                else if (exact2 != null && exact2.Enabled)
                    rrMod = exact2;
            }
            if (rrMod == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomGuildRrCompat.DetectRoleplayRealism: early exit (Roleplay Realism mod not enabled).");
                return;
            }

            isRoleplayRealismActive = true;

            try
            {
                if (ModCompatHelper.TryGetSettings(rrMod, out var settings) &&
                    ModCompatHelper.TryGetInt(settings, "Modules", "trainingCap", out int iniCap) &&
                    iniCap > 0)
                {
                    ModCompatHelper.TryGetBool(settings, "Modules", "capByStat", out bool iniCapByStat);
                    CustomSkillFrameworkMod.LogTrace($"CustomGuildRrCompat.DetectRoleplayRealism: ModSettings read (trainingCap={iniCap}, capByStat={iniCapByStat}).");
                }
                Type rrType = ModCompatHelper.FindLoadedType("RoleplayRealism.RoleplayRealism");
                if (rrType != null)
                {
                    FieldInfo instanceField = rrType.GetField("instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                    object modObj = instanceField?.GetValue(null);
                    if (modObj != null)
                    {
                        FieldInfo settingsField = rrType.GetField("settings", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        rrSettingsInstance = settingsField?.GetValue(modObj);
                        if (rrSettingsInstance != null)
                        {
                            Type settingsType = rrSettingsInstance.GetType();
                            rrTrainingCapField = settingsType.GetField("trainingCap", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                            rrCapByStatField = settingsType.GetField("capByStat", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[CustomSkillFramework] Roleplay Realism reflection setup warning: " + ex.Message);
            }

            CustomSkillFrameworkMod.LogTrace($"CustomGuildRrCompat.DetectRoleplayRealism: exit (Active={isRoleplayRealismActive}, hasReflectionSettings={rrSettingsInstance != null}).");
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

            int baseCap = 50;
            bool capByStat = false;

            try
            {
                if (rrSettingsInstance != null)
                {
                    if (rrTrainingCapField != null)
                        baseCap = Convert.ToInt32(rrTrainingCapField.GetValue(rrSettingsInstance));
                    if (rrCapByStatField != null)
                        capByStat = Convert.ToBoolean(rrCapByStatField.GetValue(rrSettingsInstance));
                }
                else
                {
                    Mod rrMod = ModCompatHelper.FindEnabledMod(null, RoleplayRealismModTitle, "Roleplay Realism");
                    if (ModCompatHelper.TryGetSettings(rrMod, out var settings))
                    {
                        int parsedCap = settings.GetInt("Modules", "trainingCap");
                        if (parsedCap > 0)
                            baseCap = parsedCap;
                        capByStat = settings.GetBool("Modules", "capByStat");
                    }
                }
            }
            catch
            {
            }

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

    }
}