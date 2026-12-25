using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Audits <see cref="FormulaHelper"/> overrides across CSF's lifecycle (<c>Init</c> -&gt; <c>Start</c>
    /// re-verification) to detect and log silent formula overwrites, unchained third-party wrappers,
    /// and blocked <c>LoadPriority</c> registrations under the <c>[CSF] [FormulaWatchdog]</c> tag.
    /// </summary>
    /// <seealso cref="CustomMaterialFormulaHooks"/>
    public static class FormulaOverrideWatchdog
    {
        private const string LOG_PREFIX = "[CSF] [FormulaWatchdog]";
        private const string FIELD_PROVIDER = "Provider";
        private const string FIELD_FORMULA = "Formula";

        private static readonly FieldInfo formulaOverridesField =
            typeof(FormulaHelper).GetField("overrides", BindingFlags.Static | BindingFlags.NonPublic);

        private static readonly string[] AuditedFormulaKeys = new[]
        {
            FormulaHookNames.CALCULATE_ATTACK_DAMAGE,
            FormulaHookNames.CALCULATE_SUCCESSFUL_HIT,
            FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE,
            FormulaHookNames.GET_ITEM_ENCHANTMENT_POWER,
            FormulaHookNames.APPLY_CONDITION_DAMAGE_THROUGH_PHYSICAL_HIT,
            FormulaHookNames.DAMAGE_EQUIPMENT,
            FormulaHookNames.CALCULATE_ITEM_REPAIR_COST,
            FormulaHookNames.SAVING_THROW,
            FormulaHookNames.SAVING_THROW_SPELL_EFFECT,
            FormulaHookNames.CALCULATE_TOTAL_EFFECT_COSTS
        };

        private static readonly Dictionary<string, string> lastLoggedSummaryByFormula =
            new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>
        /// Logs a warning when an external mod overwrote one of CSF's formulas after <c>Init()</c>
        /// without chaining to CSF's delegate, right before <see cref="CustomMaterialFormulaHooks"/> re-wraps it.
        /// </summary>
        public static void ReportSilentOverwriteBeforeRewrap(string formulaName, Delegate newOuterDel, string outerProviderTitle)
        {
            if (newOuterDel == null || newOuterDel.Method?.DeclaringType?.Assembly == typeof(FormulaOverrideWatchdog).Assembly)
                return;

            string owner = outerProviderTitle ?? newOuterDel.Method?.DeclaringType?.Assembly?.GetName().Name ?? "UnknownMod";
            string targetMethod = $"{newOuterDel.Method?.DeclaringType?.FullName}.{newOuterDel.Method?.Name}";
            Debug.LogWarning(
                $"{LOG_PREFIX} External mod '{owner}' replaced '{formulaName}' ({targetMethod}) after CSF installed its hook — re-chaining CSF around it.");
        }

        /// <summary>
        /// Audits all <see cref="FormulaHelper"/> entries (both CSF-managed and third-party) and logs
        /// every active delegate chain or collision under <c>[CSF] [FormulaWatchdog]</c> once per unique state.
        /// </summary>
        public static void AuditInstalledFormulaChains()
        {
            IDictionary dict = formulaOverridesField?.GetValue(null) as IDictionary;
            if (dict == null)
                return;

            var csfKeySet = new HashSet<string>(AuditedFormulaKeys, StringComparer.Ordinal);

            // 1. Audit all 9 CSF-managed formulas unconditionally (whether solo or chained)
            for (int i = 0; i < AuditedFormulaKeys.Length; i++)
            {
                string key = AuditedFormulaKeys[i];
                if (!dict.Contains(key) || dict[key] == null)
                    continue;

                AuditSingleEntry(key, dict[key], expectCsfInChain: true);
            }

            // 2. Also audit any third-party formulas in FormulaHelper.overrides (e.g. SVA, ToB, ClimbingOverhaul)
            foreach (DictionaryEntry kvp in dict)
            {
                if (!(kvp.Key is string key) || kvp.Value == null || csfKeySet.Contains(key))
                    continue;

                AuditSingleEntry(key, kvp.Value, expectCsfInChain: false);
            }
        }

        private static void AuditSingleEntry(string key, object entry, bool expectCsfInChain)
        {
            Type entryType = entry.GetType();
            var outerDel = entryType.GetField(FIELD_FORMULA, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(entry) as Delegate;
            var providerMod = entryType.GetField(FIELD_PROVIDER, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(entry) as Mod;

            List<string> chain = WalkDelegateChain(key, outerDel, providerMod?.Title);
            if (chain.Count == 0)
                return;

            string chainText = string.Join(" -> ", chain);
            if (lastLoggedSummaryByFormula.TryGetValue(key, out string prevSummary) &&
                string.Equals(prevSummary, chainText, StringComparison.Ordinal))
            {
                return;
            }

            lastLoggedSummaryByFormula[key] = chainText;
            if (expectCsfInChain && !chain.Contains(CustomSkillFrameworkMod.ModTitle))
            {
                Debug.LogWarning($"{LOG_PREFIX} WARNING: CSF is missing from '{key}' delegate chain! Active chain: {chainText}");
            }
            else if (expectCsfInChain)
            {
                string compatNote = key == FormulaHookNames.SAVING_THROW_SPELL_EFFECT && BattleOfWillsCompat.IsActive
                    ? (BattleOfWillsCompat.IsHybridModeActive ? " [Direct Pipeline: Hybrid BoW + MM]" : " [Direct Pipeline: Standalone BoW]")
                    : string.Empty;
                Debug.Log($"{LOG_PREFIX} CSF formula '{key}' active chain: {chainText}{compatNote}");
            }

            else
            {
                Debug.Log($"{LOG_PREFIX} External formula '{key}' active chain: {chainText}");
            }
        }

        /// <summary>Walks the delegate chain from outermost wrapper down to innermost base delegate.</summary>
        private static List<string> WalkDelegateChain(string key, Delegate outerDel, string providerHint)
        {
            var outerToInner = new List<string>();
            var visited = new HashSet<Delegate>();
            Delegate current = outerDel;
            string currentOwner = providerHint;

            while (current != null && visited.Add(current))
            {
                string owner = ResolveOwnerName(current, currentOwner);
                if (!string.IsNullOrEmpty(owner) &&
                    (outerToInner.Count == 0 || !string.Equals(outerToInner[outerToInner.Count - 1], owner, StringComparison.Ordinal)))
                {
                    outerToInner.Add(owner);
                }

                current = StepToInnerDelegate(key, current, out string nextHint);
                currentOwner = nextHint;
            }

            outerToInner.Reverse();
            return outerToInner;
        }

        private static string ResolveOwnerName(Delegate del, string providerHint)
        {
            Assembly asm = del?.Method?.DeclaringType?.Assembly;
            if (asm == typeof(FormulaOverrideWatchdog).Assembly)
                return CustomSkillFrameworkMod.ModTitle;

            if (asm != null && ModManager.Instance != null)
            {
                foreach (Mod mod in ModManager.Instance.Mods)
                {
                    if (mod != null && !string.IsNullOrEmpty(mod.Title) &&
                        string.Equals(mod.Title, providerHint, StringComparison.OrdinalIgnoreCase))
                    {
                        return mod.Title;
                    }
                }
            }

            return !string.IsNullOrEmpty(providerHint)
                ? providerHint
                : asm?.GetName().Name;
        }

        private static Delegate StepToInnerDelegate(string key, Delegate wrapper, out string ownerHint)
        {
            ownerHint = null;
            Type declaringType = wrapper?.Method?.DeclaringType;
            if (declaringType == null)
                return null;

            if (declaringType.Assembly == typeof(FormulaOverrideWatchdog).Assembly)
            {
                if (key == FormulaHookNames.CALCULATE_ATTACK_DAMAGE)
                {
                    ownerHint = CustomMaterialCombatHooks.chainedAttackDamageProviderTitle;
                    return CustomMaterialCombatHooks.prevCalculateAttackDamage;
                }
                if (key == FormulaHookNames.CALCULATE_SUCCESSFUL_HIT)
                {
                    ownerHint = CustomMaterialCombatHooks.chainedSuccessfulHitProviderTitle;
                    return CustomMaterialCombatHooks.prevCalculateSuccessfulHit;
                }
                if (key == FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE)
                {
                    ownerHint = CustomMaterialCombatHooks.chainedAdjustWeaponAttackDamageProviderTitle;
                    return CustomMaterialCombatHooks.prevAdjustWeaponAttackDamage;
                }
                if (key == FormulaHookNames.GET_ITEM_ENCHANTMENT_POWER)
                    return CustomMaterialItemHooks.prevGetItemEnchantmentPower;
                if (key == FormulaHookNames.APPLY_CONDITION_DAMAGE_THROUGH_PHYSICAL_HIT)
                    return CustomMaterialItemHooks.prevApplyConditionDamage;
                if (key == FormulaHookNames.DAMAGE_EQUIPMENT)
                    return CustomMaterialItemHooks.prevDamageEquipment;
                if (key == FormulaHookNames.CALCULATE_ITEM_REPAIR_COST)
                    return CustomMaterialItemHooks.prevCalculateItemRepairCost;
                if (key == FormulaHookNames.SAVING_THROW)
                    return CustomMaterialMagicHooks.prevSavingThrow;
                if (key == FormulaHookNames.SAVING_THROW_SPELL_EFFECT)
                    return CustomMaterialMagicHooks.prevSavingThrowSpellEffect;
                if (key == FormulaHookNames.CALCULATE_TOTAL_EFFECT_COSTS)
                    return CustomMaterialMagicHooks.prevCalculateTotalEffectCosts;
                return null;
            }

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
    }
}
