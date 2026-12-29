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
            FormulaHookNames.CALCULATE_ADRENALINE_RUSH_TO_HIT,
            FormulaHookNames.SAVING_THROW,
            FormulaHookNames.SAVING_THROW_SPELL_EFFECT,
            FormulaHookNames.CALCULATE_TOTAL_EFFECT_COSTS,
            FormulaHookNames.APPLY_CONDITION_DAMAGE_THROUGH_PHYSICAL_HIT,
            FormulaHookNames.DAMAGE_EQUIPMENT,
            FormulaHookNames.GET_ITEM_ENCHANTMENT_POWER,
            FormulaHookNames.CALCULATE_ITEM_REPAIR_COST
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
            string pcaoInlinedTag = PcaoCombatHudTelemetry.GetFormulaInlinedTag();
            for (int i = 0; i < CombatFormulaKeys.Length; i++)
            {
                string key = CombatFormulaKeys[i];
                string title = ResolveProviderTitleFromDict(dict, key, ref cachedProviderField);
                string compatTag = ResolveFormulaCompatTag(key, svaActive, pcaoInlinedTag);

                if (string.IsNullOrEmpty(title))
                {
                    cachedFormulaLines.Add($"<color=#B8DBFF>{key}:</color> <color=#CCCCCC>Vanilla (DFU)</color>{compatTag}");
                    continue;
                }

                // Walk the full runtime delegate chain (innermost -> outermost) so multi-mod chains
                // such as "SVA -> CustomSkillFramework -> Notice Boards" display every active layer.
                List<string> chain = BuildFullDelegateChain(dict, key, title);
                if (chain.Count > 1)
                {
                    cachedFormulaLines.Add($"<color=#B8DBFF>{key}:</color> {string.Join(" -> ", chain)}{compatTag}");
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
            float panelHeight = Mathf.Min(Screen.height - 24f, 46f + cachedFormulaLines.Count * 21.5f);
            float panelX = Screen.width - panelWidth - 10f;
            float panelY = Mathf.Max(12f, (Screen.height - panelHeight) * 0.5f);

            GUI.Box(new Rect(panelX - 6f, y: panelY - 4f, width: panelWidth + 12f, height: panelHeight + 8f), GUIContent.none);
            GUILayout.BeginArea(new Rect(panelX, panelY, panelWidth, panelHeight));
            GUILayout.Label($"<b>Active Formula Overrides (All {CombatFormulaKeys.Length})</b>", DebugGuiStyleCache.GetRichLabel(13, wordWrap: false));
            for (int i = 0; i < cachedFormulaLines.Count; i++)
            {
                GUILayout.Label(cachedFormulaLines[i], DebugGuiStyleCache.GetRichLabel(11, wordWrap: false));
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
            if (string.Equals(rawTitle, "Vanilla Combat Event Handler", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(rawTitle, "VCEH", StringComparison.OrdinalIgnoreCase))
                return "<color=#FFD27F>VCEH</color>";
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
        private static string ResolveFormulaCompatTag(string key, bool svaActive, string pcaoInlinedTag)
        {
            if (key == FormulaHookNames.CALCULATE_TOTAL_EFFECT_COSTS)
                return MightyMagickCompat.IsEquipmentPenaltyActive ? " <color=#88FF88>[MightyMagick Bridge]</color>" : string.Empty;
            if (key == FormulaHookNames.SAVING_THROW_SPELL_EFFECT)
                return MightyMagickCompat.IsSavingThrowActive ? " <color=#88FF88>[MightyMagick]</color>" : string.Empty;
            if (svaActive && IsSvaInlinedSubFormula(key))
                return " <color=#4EC9B0>[SVA Inlined]</color>";
            return IsPhysicalCombatFormula(key) ? pcaoInlinedTag : string.Empty;
        }

        private static bool IsPhysicalCombatFormula(string key)
        {
            return key == FormulaHookNames.CALCULATE_ATTACK_DAMAGE ||
                   key == FormulaHookNames.CALCULATE_SUCCESSFUL_HIT ||
                   key == FormulaHookNames.CALCULATE_WEAPON_TO_HIT ||
                   key == FormulaHookNames.ADJUST_WEAPON_HIT_CHANCE_MOD ||
                   key == FormulaHookNames.CALCULATE_ARMOR_TO_HIT ||
                   key == FormulaHookNames.CALCULATE_STAT_DIFFS_TO_HIT ||
                   key == FormulaHookNames.CALCULATE_SKILLS_TO_HIT ||
                   key == FormulaHookNames.CALCULATE_ADJUSTMENTS_TO_HIT ||
                   key == FormulaHookNames.CALCULATE_SWING_MODIFIERS ||
                   key == FormulaHookNames.CALCULATE_PROFICIENCY_MODIFIERS ||
                   key == FormulaHookNames.CALCULATE_RACIAL_MODIFIERS ||
                   key == FormulaHookNames.CALCULATE_ADRENALINE_RUSH_TO_HIT;
        }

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

        private static readonly FieldInfo cachedFormulaField =
            typeof(FormulaHelper).GetNestedType("OverrideEntry", BindingFlags.NonPublic | BindingFlags.Public)
                ?.GetField("Formula", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        /// <summary>
        /// Walks the active <see cref="Delegate"/> chain for <paramref name="key"/> from innermost
        /// upstream delegate to outermost wrapper and returns formatted, deduplicated mod labels.
        /// </summary>
        private static List<string> BuildFullDelegateChain(IDictionary dict, string key, string outerProviderTitle)
        {
            var outerToInner = new List<string>();
            var visited = new HashSet<Delegate>();

            Delegate current = ExtractEntryFormulaDelegate(dict, key);
            string currentOwner = outerProviderTitle;

            while (current != null && visited.Add(current))
            {
                string label = ResolveDelegateOwnerLabel(current, currentOwner);
                if (!string.IsNullOrEmpty(label) &&
                    (outerToInner.Count == 0 || !string.Equals(outerToInner[outerToInner.Count - 1], label, StringComparison.Ordinal)))
                {
                    outerToInner.Add(label);
                }

                // Step to the next inner delegate (either CSF's stored prev* field or a third-party wrapper's delegate field)
                current = FindNextInnerDelegate(key, current, out string nextOwnerHint);
                currentOwner = nextOwnerHint;
            }

            // If CSF is in the chain and SVA is active via SvaAttackPipeline without an explicit SVA
            // delegate node (e.g., if SVA was bypassed or inlined), surface SVA at the base of the chain.
            if (key == FormulaHookNames.CALCULATE_ATTACK_DAMAGE &&
                SvaCompatBridge.IsActive &&
                !outerToInner.Exists(s => s.IndexOf("SVA", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                outerToInner.Add(FormatModDisplayName("SVA"));
            }

            // Reverse so execution reads Innermost (base) -> ... -> Outermost (top wrapper)
            outerToInner.Reverse();

            // Surface Notice Boards at the outer end when CSF's NoticeBoardsCompat bridge handles EliteFoe scaling
            if (key == FormulaHookNames.CALCULATE_ATTACK_DAMAGE &&
                NoticeBoardsCompat.IsActive &&
                !outerToInner.Exists(s => s.IndexOf("Notice Boards", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                outerToInner.Add($"{FormatModDisplayName("Notice Boards")} <color=#88FF88>[CSF Bridge]</color>");
            }

            return outerToInner;
        }

        /// <summary>Extracts the <c>Formula</c> <see cref="Delegate"/> from <paramref name="dict"/> for <paramref name="key"/>.</summary>
        private static Delegate ExtractEntryFormulaDelegate(IDictionary dict, string key)
        {
            if (dict == null || !dict.Contains(key))
                return null;
            object entry = dict[key];
            if (entry == null)
                return null;

            FieldInfo field = cachedFormulaField ??
                entry.GetType().GetField("Formula", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return field?.GetValue(entry) as Delegate;
        }

        /// <summary>Resolves a formatted display badge for a delegate's owning mod.</summary>
        private static string ResolveDelegateOwnerLabel(Delegate del, string providerHint)
        {
            Type declaringType = del?.Method?.DeclaringType;
            if (declaringType != null && declaringType.Assembly == typeof(CombatFormulaPanelRenderer).Assembly)
                return $"<color=#569CD6>{CustomSkillFrameworkMod.ModTitle}</color>";

            string modTitle = ResolveModTitleFromAssembly(declaringType?.Assembly) ?? providerHint;
            if (string.IsNullOrEmpty(modTitle))
                return null;

            if (string.Equals(modTitle, CustomSkillFrameworkMod.ModTitle, StringComparison.OrdinalIgnoreCase))
                return $"<color=#569CD6>{CustomSkillFrameworkMod.ModTitle}</color>";

            return FormatModDisplayName(modTitle);
        }

        /// <summary>Finds the next wrapped inner <see cref="Delegate"/> held by CSF or a third-party wrapper mod.</summary>
        private static Delegate FindNextInnerDelegate(string key, Delegate wrapper, out string ownerHint)
        {
            ownerHint = null;
            Type declaringType = wrapper?.Method?.DeclaringType;
            if (declaringType == null)
                return null;

            // 1. If this node is CSF's own hook, return CSF's stored prev* delegate and recorded provider title
            if (declaringType.Assembly == typeof(CombatFormulaPanelRenderer).Assembly)
            {
                ownerHint = GetUnderlyingChainedProviderTitle(key);
                if (key == FormulaHookNames.CALCULATE_ATTACK_DAMAGE)
                    return CustomMaterialCombatHooks.prevCalculateAttackDamage;
                if (key == FormulaHookNames.CALCULATE_SUCCESSFUL_HIT)
                    return CustomMaterialCombatHooks.prevCalculateSuccessfulHit;
                if (key == FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE)
                    return CustomMaterialCombatHooks.prevAdjustWeaponAttackDamage;
                if (key == FormulaHookNames.SAVING_THROW)
                    return CustomMaterialMagicHooks.prevSavingThrow;
                if (key == FormulaHookNames.SAVING_THROW_SPELL_EFFECT)
                    return CustomMaterialMagicHooks.prevSavingThrowSpellEffect;
                if (key == FormulaHookNames.CALCULATE_TOTAL_EFFECT_COSTS)
                    return CustomMaterialMagicHooks.prevCalculateTotalEffectCosts;
                if (key == FormulaHookNames.APPLY_CONDITION_DAMAGE_THROUGH_PHYSICAL_HIT)
                    return CustomMaterialItemHooks.prevApplyConditionDamage;
                if (key == FormulaHookNames.DAMAGE_EQUIPMENT)
                    return CustomMaterialItemHooks.prevDamageEquipment;
                if (key == FormulaHookNames.GET_ITEM_ENCHANTMENT_POWER)
                    return CustomMaterialItemHooks.prevGetItemEnchantmentPower;
                if (key == FormulaHookNames.CALCULATE_ITEM_REPAIR_COST)
                    return CustomMaterialItemHooks.prevCalculateItemRepairCost;
                return null;
            }

            // 2. Otherwise inspect static/instance fields on the third-party wrapper type (e.g. Notice Boards' `previousDamage`)
            const BindingFlags flags = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            foreach (FieldInfo f in declaringType.GetFields(flags))
            {
                if (!typeof(Delegate).IsAssignableFrom(f.FieldType))
                    continue;
                if (f.IsStatic || wrapper.Target != null)
                {
                    var inner = f.GetValue(f.IsStatic ? null : wrapper.Target) as Delegate;
                    if (inner != null && inner != wrapper)
                        return inner;
                }
            }
            return null;
        }

        private static readonly FieldInfo modAssembliesField =
            typeof(DaggerfallWorkshop.Game.Utility.ModSupport.Mod).GetField("assemblies", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo modEditorTypesField =
            typeof(DaggerfallWorkshop.Game.Utility.ModSupport.Mod).GetField("types", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>Matches a compiled mod assembly back to its registered <see cref="DaggerfallWorkshop.Game.Utility.ModSupport.Mod.Title"/>.</summary>
        internal static string ResolveModTitleFromAssembly(Assembly asm)
        {
            if (asm == null || DaggerfallWorkshop.Game.Utility.ModSupport.ModManager.Instance == null)
                return null;

            foreach (var mod in DaggerfallWorkshop.Game.Utility.ModSupport.ModManager.Instance.Mods)
            {
                if (mod == null || !ModOwnsAssembly(mod, asm))
                    continue;
                if (!string.IsNullOrEmpty(mod.Title))
                    return mod.Title;
            }
            return null;
        }

        /// <summary>Resolves a delegate's owning mod title across compiled <c>assemblies</c> and Unity Editor virtual <c>types</c>.</summary>
        internal static string ResolveModTitleFromDelegate(Delegate del)
        {
            Type declaringType = del?.Method?.DeclaringType;
            if (declaringType == null)
                return null;

            string fromAssembly = ResolveModTitleFromAssembly(declaringType.Assembly);
            if (!string.IsNullOrEmpty(fromAssembly))
                return fromAssembly;

            if (modEditorTypesField != null && DaggerfallWorkshop.Game.Utility.ModSupport.ModManager.Instance != null)
            {
                foreach (var mod in DaggerfallWorkshop.Game.Utility.ModSupport.ModManager.Instance.Mods)
                {
                    if (mod != null && modEditorTypesField.GetValue(mod) is Type[] editorTypes)
                    {
                        for (int i = 0; i < editorTypes.Length; i++)
                        {
                            if (editorTypes[i] == declaringType && !string.IsNullOrEmpty(mod.Title))
                                return mod.Title;
                        }
                    }
                }
            }

            return null;
        }

        /// <summary>Checks whether <paramref name="mod"/> owns <paramref name="asm"/> via <c>assemblies</c>.</summary>
        private static bool ModOwnsAssembly(DaggerfallWorkshop.Game.Utility.ModSupport.Mod mod, Assembly asm)
        {
            if (modAssembliesField?.GetValue(mod) is IEnumerable<Assembly> assemblies)
            {
                foreach (Assembly candidate in assemblies)
                {
                    if (candidate == asm)
                        return true;
                }
            }

            return false;
        }
    }
}