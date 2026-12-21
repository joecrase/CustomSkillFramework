using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallWorkshop.Game.Formulas;

namespace CustomSkillFramework
{
    /// <summary>
    /// Inspects <see cref="FormulaHelper"/> override registrations via reflection and renders the
    /// right-hand "Active Combat Formulas" diagnostic panel alongside the combat HUD overlays.
    /// </summary>
    /// <seealso cref="CombatToHitHudOverlay"/>
    /// <seealso cref="CustomMaterialFormulaHooks"/>
    internal static class CombatFormulaPanelRenderer
    {
        private static readonly FieldInfo formulaOverridesField =
            typeof(FormulaHelper).GetField("overrides", BindingFlags.Static | BindingFlags.NonPublic);

        private static readonly List<string> cachedFormulaLines = new List<string>(12);
        private static float nextFormulaRefreshTime = 0f;
        private static bool lastKnownHasAnyMaterials = false;
        private static bool lastKnownSvaActive = false;
        private static bool lastKnownPcaoActive = false;
        private static bool loggedMissingOverridesField = false;

        private static readonly string[] CombatFormulaKeys =
        {
            FormulaHookNames.CALCULATE_ATTACK_DAMAGE,
            FormulaHookNames.CALCULATE_SUCCESSFUL_HIT,
            FormulaHookNames.CALCULATE_WEAPON_TO_HIT,
            FormulaHookNames.ADJUST_WEAPON_HIT_CHANCE_MOD,
            FormulaHookNames.CALCULATE_ARMOR_TO_HIT,
            FormulaHookNames.CALCULATE_STAT_DIFFS_TO_HIT,
            FormulaHookNames.CALCULATE_SKILLS_TO_HIT,
            FormulaHookNames.CALCULATE_ADJUSTMENTS_TO_HIT,
            FormulaHookNames.CALCULATE_SWING_MODIFIERS,
            FormulaHookNames.CALCULATE_PROFICIENCY_MODIFIERS,
            FormulaHookNames.CALCULATE_RACIAL_MODIFIERS,
            FormulaHookNames.CALCULATE_ADRENALINE_RUSH_TO_HIT
        };

        /// <summary>
        /// Forces the cached formula-provider display lines to rebuild on the next HUD render frame.
        /// </summary>
        /// <seealso cref="RefreshFormulaPanelCache"/>
        public static void InvalidateFormulaCache()
        {
            nextFormulaRefreshTime = 0f;
            CustomSkillFrameworkMod.LogTrace("CombatFormulaPanelRenderer.InvalidateFormulaCache: cache invalidated.");
        }

        /// <summary>
        /// Looks up the third-party mod title currently overriding <paramref name="formulaKey"/>
        /// in <see cref="FormulaHelper"/>, returning <see langword="null"/> if vanilla or owned by CSF.
        /// </summary>
        /// <param name="formulaKey">The <see cref="FormulaHookNames"/> formula key to inspect.</param>
        /// <returns>
        /// The external mod's <see cref="DaggerfallWorkshop.Game.Utility.ModSupport.Mod.Title"/>, or
        /// <see langword="null"/> if unoverridden or registered by CustomSkillFramework.
        /// </returns>
        internal static string GetFormulaOverrideProviderTitle(string formulaKey)
        {
            if (formulaOverridesField == null || string.IsNullOrEmpty(formulaKey))
                return null;

            if (!(formulaOverridesField.GetValue(null) is IDictionary dict) || !dict.Contains(formulaKey))
                return null;

            object entry = dict[formulaKey];
            if (entry == null)
                return null;

            FieldInfo providerField = entry.GetType().GetField("Provider", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            var provider = providerField?.GetValue(entry) as DaggerfallWorkshop.Game.Utility.ModSupport.Mod;
            if (provider != null && !string.IsNullOrEmpty(provider.Title) &&
                !string.Equals(provider.Title, CustomSkillFrameworkMod.ModTitle, StringComparison.OrdinalIgnoreCase))
            {
                return provider.Title;
            }

            return null;
        }

        /// <summary>
        /// Rebuilds <see cref="cachedFormulaLines"/> by inspecting active <see cref="FormulaHelper"/>
        /// override providers across all 12 tracked combat formulas.
        /// </summary>
        /// <seealso cref="ResolveChainedCsfProviderLabel"/>
        internal static void RefreshFormulaPanelCache()
        {
            cachedFormulaLines.Clear();
            if (formulaOverridesField == null && !loggedMissingOverridesField)
            {
                loggedMissingOverridesField = true;
                Debug.LogWarning("[CustomSkillFramework] CombatFormulaPanelRenderer: FormulaHelper.overrides field not found; displaying Vanilla (DFU) fallback labels.");
            }

            IDictionary dict = formulaOverridesField?.GetValue(null) as IDictionary;
            FieldInfo cachedProviderField = null;

            bool svaActive = SvaCompatBridge.IsActive;
            bool pcaoActive = PcaoCompatBridge.IsArmorHitFormulaActive;
            for (int i = 0; i < CombatFormulaKeys.Length; i++)
            {
                string key = CombatFormulaKeys[i];
                string title = ResolveProviderTitleFromDict(dict, key, ref cachedProviderField);
                string compatTag = (svaActive && IsSvaInlinedSubFormula(key))
                    ? " <color=#4EC9B0>[SVA Inlined]</color>"
                    : (pcaoActive ? " <color=#FFAA55>[PCAO Inlined]</color>" : string.Empty);
                if (string.IsNullOrEmpty(title))
                {
                    cachedFormulaLines.Add($"<color=#B8DBFF>{key}:</color> <color=#CCCCCC>Vanilla (DFU)</color>{compatTag}");
                }
                else if (string.Equals(title, CustomSkillFrameworkMod.ModTitle, StringComparison.OrdinalIgnoreCase))
                {
                    cachedFormulaLines.Add(ResolveChainedCsfProviderLabel(key, title) + compatTag);
                }
                else
                {
                    cachedFormulaLines.Add($"<color=#B8DBFF>{key}:</color> {FormatModDisplayName(title)}{compatTag}");
                }
            }

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CombatFormulaPanelRenderer.RefreshFormulaPanelCache: refreshed {cachedFormulaLines.Count} formula lines.");
        }

        /// <summary>
        /// Draws the right-hand "Active Combat Formulas (All 12)" panel inside <c>OnGUI</c>,
        /// refreshing the cached provider lines at most once per second or when custom material state changes.
        /// </summary>
        internal static void DrawRightMiddleFormulaPanel()
        {
            float now = Time.unscaledTime;
            bool hasAnyMats = CustomMaterialRegistry.HasAnyMaterials;
            bool svaActive = SvaCompatBridge.IsActive;
            bool pcaoActive = PcaoCompatBridge.IsArmorHitFormulaActive;
            if (cachedFormulaLines.Count == 0 || now >= nextFormulaRefreshTime ||
                hasAnyMats != lastKnownHasAnyMaterials || svaActive != lastKnownSvaActive || pcaoActive != lastKnownPcaoActive)
            {
                lastKnownHasAnyMaterials = hasAnyMats;
                lastKnownSvaActive = svaActive;
                lastKnownPcaoActive = pcaoActive;
                nextFormulaRefreshTime = now + 1.0f;
                RefreshFormulaPanelCache();
            }

            float panelWidth = Mathf.Min(450f, Screen.width * 0.34f);
            float panelHeight = Mathf.Min(Screen.height - 24f, 44f + cachedFormulaLines.Count * 24f);
            float panelX = Screen.width - panelWidth - 10f;
            float panelY = Mathf.Max(12f, (Screen.height - panelHeight) * 0.5f);

            GUI.Box(new Rect(panelX - 6f, y: panelY - 4f, width: panelWidth + 12f, height: panelHeight + 8f), GUIContent.none);
            GUILayout.BeginArea(new Rect(panelX, panelY, panelWidth, panelHeight));
            GUILayout.Label("<b>Active Combat Formulas (All 12)</b>", DebugGuiStyleCache.GetRichLabel(13, wordWrap: false));
            for (int i = 0; i < cachedFormulaLines.Count; i++)
            {
                GUILayout.Label(cachedFormulaLines[i], DebugGuiStyleCache.GetRichLabel(12, wordWrap: false));
            }
            GUILayout.EndArea();
        }

        /// <summary>
        /// Extracts the <c>Provider.Title</c> string from <paramref name="dict"/> for <paramref name="key"/>,
        /// caching the <c>Provider</c> <see cref="FieldInfo"/> across loop iterations.
        /// </summary>
        private static string ResolveProviderTitleFromDict(IDictionary dict, string key, ref FieldInfo cachedProviderField)
        {
            if (dict == null || !dict.Contains(key))
                return null;

            object entry = dict[key];
            if (entry == null)
                return null;

            if (cachedProviderField == null)
                cachedProviderField = entry.GetType().GetField("Provider", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            var provider = cachedProviderField?.GetValue(entry) as DaggerfallWorkshop.Game.Utility.ModSupport.Mod;
            return provider != null && !string.IsNullOrEmpty(provider.Title) ? provider.Title : "Unknown";
        }

        /// <summary>
        /// Formats the display line for formulas registered under CustomSkillFramework's title,
        /// distinguishing HUD-only spy hooks from active material formula chains.
        /// </summary>
        private static string ResolveChainedCsfProviderLabel(string key, string csfTitle)
        {
            string underlying = GetUnderlyingChainedProviderTitle(key);
            string baseOwner = !string.IsNullOrEmpty(underlying) ? underlying : "Vanilla (DFU)";

            bool isHudSpyOnly = key == FormulaHookNames.CALCULATE_SUCCESSFUL_HIT ||
                                key == FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE ||
                                !CustomMaterialRegistry.HasAnyMaterials;
            string coloredBase = string.Equals(baseOwner, "Vanilla (DFU)", StringComparison.Ordinal)
                ? $"<color=#CCCCCC>{baseOwner}</color>"
                : FormatModDisplayName(baseOwner);

            if (isHudSpyOnly)
                return $"<color=#B8DBFF>{key}:</color> {coloredBase} <color=#88FF88>[HUD spy]</color>";

            return $"<color=#B8DBFF>{key}:</color> <color=#569CD6>{csfTitle}</color> -> {coloredBase}";
        }

        /// <summary>Formats a third-party mod title into a short, color-coded display label.</summary>
        internal static string FormatModDisplayName(string rawTitle)
        {
            if (string.IsNullOrEmpty(rawTitle))
                return string.Empty;
            if (string.Equals(rawTitle, ModCompatKeys.MOD_PCAO, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(rawTitle, "PCAO", StringComparison.OrdinalIgnoreCase))
                return "<color=#FFAA55>PCAO</color>";
            if (string.Equals(rawTitle, "Tome of Battle", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(rawTitle, "ToB", StringComparison.OrdinalIgnoreCase))
                return "<color=#C586C0>ToB</color>";
            if (string.Equals(rawTitle, ModCompatKeys.MOD_SVA, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(rawTitle, "SVA", StringComparison.OrdinalIgnoreCase))
                return "<color=#4EC9B0>SVA</color>";
            return $"<color=#FFD27F>{rawTitle}</color>";
        }

        /// <summary>Formats a third-party mod title into a bracketed, color-coded HUD badge (e.g. <c>[PCAO]</c>, <c>[ToB]</c>).</summary>
        internal static string FormatModBadge(string rawTitle)
        {
            string formatted = FormatModDisplayName(rawTitle);
            return !string.IsNullOrEmpty(formatted) ? $" [{formatted}]" : string.Empty;
        }

        /// <summary>
        /// Returns the chained third-party provider title wrapped beneath CSF for <paramref name="key"/>, if any.
        /// </summary>
        private static bool IsSvaInlinedSubFormula(string key)
        {
            return key == FormulaHookNames.CALCULATE_SUCCESSFUL_HIT ||
                   key == FormulaHookNames.CALCULATE_WEAPON_TO_HIT ||
                   key == FormulaHookNames.CALCULATE_ARMOR_TO_HIT ||
                   key == FormulaHookNames.CALCULATE_STAT_DIFFS_TO_HIT ||
                   key == FormulaHookNames.CALCULATE_SKILLS_TO_HIT ||
                   key == FormulaHookNames.CALCULATE_ADJUSTMENTS_TO_HIT;
        }

        private static string GetUnderlyingChainedProviderTitle(string key)
        {
            if (key == FormulaHookNames.CALCULATE_ATTACK_DAMAGE)
                return CustomMaterialCombatHooks.chainedAttackDamageProviderTitle;
            if (key == FormulaHookNames.CALCULATE_SUCCESSFUL_HIT)
                return CustomMaterialCombatHooks.chainedSuccessfulHitProviderTitle;
            if (key == FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE)
                return CustomMaterialCombatHooks.chainedAdjustWeaponAttackDamageProviderTitle;
            return null;
        }
    }
}
