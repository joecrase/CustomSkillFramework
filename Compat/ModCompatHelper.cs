using System;
using System.Reflection;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings;

namespace CustomSkillFramework
{
    public static class ModCompatHelper
    {
        /// <summary>
        /// Searches <see cref="ModManager"/> for an enabled mod matching the specified GUID or
        /// title candidates, prioritizing GUID lookup, then exact title match, then case-insensitive
        /// substring match.
        /// </summary>
        /// <param name="guid">
        /// Optional mod GUID checked first via <see cref="ModManager.GetModFromGUID"/>.
        /// </param>
        /// <param name="titleCandidates">
        /// Optional ordered list of mod titles or title substrings to match against active mods.
        /// </param>
        /// <returns>
        /// The first matching enabled <see cref="Mod"/> instance, or <see langword="null"/> if none is active.
        /// </returns>
        /// <seealso cref="FindEnabledModByExactTitle"/>
        /// <seealso cref="FindEnabledModByPartialTitle"/>
        public static Mod FindEnabledMod(string guid = null, params string[] titleCandidates)
        {
            if (ModManager.Instance == null)
                return null;

            // 1. Prefer exact GUID match when provided
            if (!string.IsNullOrWhiteSpace(guid))
            {
                Mod byGuid = ModManager.Instance.GetModFromGUID(guid);
                if (byGuid != null && byGuid.Enabled)
                    return byGuid;
            }

            if (titleCandidates == null || titleCandidates.Length == 0)
                return null;

            // 2. Check exact mod title matches before falling back to substring scans
            Mod exactMatch = FindEnabledModByExactTitle(titleCandidates);
            if (exactMatch != null)
                return exactMatch;

            return FindEnabledModByPartialTitle(titleCandidates);
        }

        /// <summary>
        /// Scans <paramref name="titleCandidates"/> in order for an enabled mod matching an exact
        /// title via <see cref="ModManager.GetMod"/>.
        /// </summary>
        /// <param name="titleCandidates">Non-empty array of candidate mod titles.</param>
        /// <returns>
        /// The first enabled <see cref="Mod"/> with an exact title match, or <see langword="null"/>.
        /// </returns>
        /// <seealso cref="FindEnabledMod"/>
        private static Mod FindEnabledModByExactTitle(string[] titleCandidates)
        {
            for (int i = 0; i < titleCandidates.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(titleCandidates[i]))
                    continue;

                Mod exact = ModManager.Instance.GetMod(titleCandidates[i]);
                if (exact != null && exact.Enabled)
                    return exact;
            }
            return null;
        }

        /// <summary>
        /// Scans all loaded mods in <see cref="ModManager.Mods"/> for an enabled mod whose
        /// <see cref="Mod.Title"/> contains any non-empty candidate substring (case-insensitive).
        /// </summary>
        /// <param name="titleCandidates">Non-empty array of candidate title substrings.</param>
        /// <returns>
        /// The first enabled <see cref="Mod"/> containing a matching substring, or <see langword="null"/>.
        /// </returns>
        /// <seealso cref="FindEnabledMod"/>
        private static Mod FindEnabledModByPartialTitle(string[] titleCandidates)
        {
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
            return null;
        }

        /// <summary>
        /// Safely retrieves the <see cref="ModSettings"/> instance for an enabled <see cref="Mod"/>,
        /// returning <see langword="false"/> if the mod is disabled, has no settings, or throws on load.
        /// </summary>
        /// <param name="mod">The target <see cref="Mod"/> instance to query.</param>
        /// <param name="settings">Receives the loaded <see cref="ModSettings"/> when available; otherwise <see langword="null"/>.</param>
        /// <returns><see langword="true"/> if non-null settings were retrieved; otherwise, <see langword="false"/>.</returns>
        /// <seealso cref="TryGetBool"/>
        /// <seealso cref="TryGetInt"/>
        /// <seealso cref="TryGetFloat"/>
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
            catch (Exception ex)
            {
                CustomSkillFrameworkMod.LogTrace($"ModCompatHelper.TryGetSettings: failed for mod '{mod.Title}' ({ex.GetType().Name}: {ex.Message}).");
                return false;
            }
        }

        /// <summary>
        /// Searches all assemblies currently loaded in <see cref="AppDomain.CurrentDomain"/> for a
        /// type matching <paramref name="fullTypeName"/> without throwing on missing types.
        /// </summary>
        /// <param name="fullTypeName">The namespace-qualified type name to locate.</param>
        /// <returns>The resolved <see cref="Type"/>, or <see langword="null"/> if not found.</returns>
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

        /// <summary>
        /// Safely reads a <see cref="bool"/> setting from <paramref name="settings"/> without throwing
        /// if the section or key is absent or malformed.
        /// </summary>
        /// <param name="settings">The <see cref="ModSettings"/> instance to query.</param>
        /// <param name="section">The INI section name.</param>
        /// <param name="key">The setting key name within <paramref name="section"/>.</param>
        /// <param name="value">Receives the parsed boolean value on success, or <see langword="false"/> on failure.</param>
        /// <returns><see langword="true"/> if the key was read successfully; otherwise, <see langword="false"/>.</returns>
        /// <seealso cref="TryGetSettings"/>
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
            catch (Exception ex)
            {
                CustomSkillFrameworkMod.LogTrace($"ModCompatHelper.TryGetBool: missing or invalid [{section}] '{key}' ({ex.GetType().Name}).");
                return false;
            }
        }

        /// <summary>
        /// Safely reads an <see cref="int"/> setting from <paramref name="settings"/> without throwing
        /// if the section or key is absent or malformed.
        /// </summary>
        /// <param name="settings">The <see cref="ModSettings"/> instance to query.</param>
        /// <param name="section">The INI section name.</param>
        /// <param name="key">The setting key name within <paramref name="section"/>.</param>
        /// <param name="value">Receives the parsed integer value on success, or <c>0</c> on failure.</param>
        /// <returns><see langword="true"/> if the key was read successfully; otherwise, <see langword="false"/>.</returns>
        /// <seealso cref="TryGetSettings"/>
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
            catch (Exception ex)
            {
                CustomSkillFrameworkMod.LogTrace($"ModCompatHelper.TryGetInt: missing or invalid [{section}] '{key}' ({ex.GetType().Name}).");
                return false;
            }
        }

        /// <summary>
        /// Safely reads a <see cref="float"/> setting from <paramref name="settings"/> without throwing
        /// if the section or key is absent or malformed.
        /// </summary>
        /// <param name="settings">The <see cref="ModSettings"/> instance to query.</param>
        /// <param name="section">The INI section name.</param>
        /// <param name="key">The setting key name within <paramref name="section"/>.</param>
        /// <param name="value">Receives the parsed single-precision float on success, or <c>0f</c> on failure.</param>
        /// <returns><see langword="true"/> if the key was read successfully; otherwise, <see langword="false"/>.</returns>
        /// <seealso cref="TryGetSettings"/>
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
            catch (Exception ex)
            {
                CustomSkillFrameworkMod.LogTrace($"ModCompatHelper.TryGetFloat: missing or invalid [{section}] '{key}' ({ex.GetType().Name}).");
                return false;
            }
        }


    }
}
