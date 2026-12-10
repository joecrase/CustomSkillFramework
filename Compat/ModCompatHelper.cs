using System;
using System.Reflection;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings;

namespace CustomSkillFramework
{
    public static class ModCompatHelper
    {
        public static Mod FindEnabledMod(string guid = null, params string[] titleCandidates)
        {
            if (ModManager.Instance == null)
                return null;

            if (!string.IsNullOrWhiteSpace(guid))
            {
                Mod byGuid = ModManager.Instance.GetModFromGUID(guid);
                if (byGuid != null && byGuid.Enabled)
                    return byGuid;
            }

            if (titleCandidates != null)
            {
                for (int i = 0; i < titleCandidates.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(titleCandidates[i]))
                        continue;

                    Mod exact = ModManager.Instance.GetMod(titleCandidates[i]);
                    if (exact != null && exact.Enabled)
                        return exact;
                }

                foreach (Mod m in ModManager.Instance.Mods)
                {
                    if (m == null || !m.Enabled || string.IsNullOrEmpty(m.Title))
                        continue;

                    for (int i = 0; i < titleCandidates.Length; i++)
                    {
                        if (!string.IsNullOrWhiteSpace(titleCandidates[i]) &&
                            m.Title.IndexOf(titleCandidates[i], StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return m;
                        }
                    }
                }
            }

            return null;
        }

        public static bool TryGetSettings(Mod mod, out ModSettings settings)
        {
            settings = null;
            if (mod == null || !mod.Enabled)
                return false;

            try
            {
                settings = mod.GetSettings();
                return settings != null;
            }
            catch
            {
                return false;
            }
        }

        public static Type FindLoadedType(string fullTypeName)
        {
            if (string.IsNullOrWhiteSpace(fullTypeName))
                return null;

            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type found = asm.GetType(fullTypeName, false);
                if (found != null)
                    return found;
            }

            return null;
        }
        public static bool TryGetBool(ModSettings settings, string section, string key, out bool value)
        {
            value = false;
            if (settings == null)
                return false;

            try
            {
                value = settings.GetBool(section, key);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool TryGetInt(ModSettings settings, string section, string key, out int value)
        {
            value = 0;
            if (settings == null)
                return false;

            try
            {
                value = settings.GetInt(section, key);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool TryGetFloat(ModSettings settings, string section, string key, out float value)
        {
            value = 0f;
            if (settings == null)
                return false;

            try
            {
                value = settings.GetFloat(section, key);
                return true;
            }
            catch
            {
                return false;
            }
        }


    }
}
