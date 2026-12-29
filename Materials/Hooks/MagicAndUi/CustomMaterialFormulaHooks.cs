using System;
using System.Collections;
using System.Reflection;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;

namespace CustomSkillFramework
{
    /// <summary>
    /// Installs and reverifies CSF's <see cref="FormulaHelper"/> overrides for combat, item, and
    /// magic formulas while chaining any upstream third-party mod delegates underneath CSF so
    /// vanilla items continue using upstream formulas without conflict.
    /// </summary>
    /// <seealso cref="CustomMaterialCombatHooks"/>
    /// <seealso cref="CustomMaterialItemHooks"/>
    /// <seealso cref="CustomMaterialMagicHooks"/>
    public static class CustomMaterialFormulaHooks
    {
        private const string FIELD_PROVIDER = "Provider";
        private const string FIELD_FORMULA = "Formula";

        private static readonly FieldInfo formulaOverridesField =
            typeof(FormulaHelper).GetField("overrides", BindingFlags.Static | BindingFlags.NonPublic);

        private static bool overridesInstalled = false;

        /// <summary>Gets whether CSF's <see cref="FormulaHelper"/> overrides have been installed.</summary>
        public static bool AreOverridesInstalled => overridesInstalled;

        /// <summary>
        /// Ensures formula overrides are installed so the Combat HUD can capture hit and damage telemetry.
        /// </summary>
        public static void EnsureOverridesInstalledForHud()
        {
            if (!overridesInstalled)
                InstallOrWrapAll();
        }

        /// <summary>
        /// Installs formula overrides once at least one custom material is registered.
        /// </summary>
        public static void EnsureOverridesInstalled()
        {
            if (overridesInstalled || !CustomMaterialRegistry.HasAnyMaterials)
                return;

            InstallOrWrapAll();
        }

        /// <summary>
        /// Re-checks and re-wraps formula overrides after all mods finish startup initialization
        /// (including wrapping Vanilla Combat Event Handler, SVA, PCAO, and MightyMagick when active
        /// even before custom materials load).
        /// </summary>
        public static void ReverifyOverrides()
        {
            if (!CustomMaterialRegistry.HasAnyMaterials &&
                !CustomCombatEventHandlerCompat.IsVanillaCombatEventHandlerActive() &&
                !SvaCompatBridge.IsActive &&
                !PcaoCompatBridge.IsActive &&
                !MightyMagickCompat.IsActive &&
                !BattleOfWillsCompat.IsActive)
            {
                return;
            }

            InstallOrWrapAll();
            CombatToHitHudOverlay.InvalidateFormulaCache();
        }

        /// <summary>
        /// Registers or chains all 8 CSF <see cref="FormulaHelper"/> delegates.
        /// </summary>
        private static void InstallOrWrapAll()
        {
            var mod = CustomSkillFrameworkMod.ModInstance;
            if (mod == null)
                return;

            CustomMaterialCombatHooks.prevCalculateAttackDamage = InstallOrChainFormula(
                mod, FormulaHookNames.CALCULATE_ATTACK_DAMAGE, CustomMaterialCombatHooks.OnCalculateAttackDamage, CustomMaterialCombatHooks.prevCalculateAttackDamage);

            CustomMaterialCombatHooks.prevCalculateSuccessfulHit = InstallOrChainFormula(
                mod, FormulaHookNames.CALCULATE_SUCCESSFUL_HIT, CustomMaterialCombatHooks.OnCalculateSuccessfulHit, CustomMaterialCombatHooks.prevCalculateSuccessfulHit);

            CustomMaterialItemHooks.prevGetItemEnchantmentPower = InstallOrChainFormula(
                mod, FormulaHookNames.GET_ITEM_ENCHANTMENT_POWER, CustomMaterialItemHooks.OnGetItemEnchantmentPower, CustomMaterialItemHooks.prevGetItemEnchantmentPower);

            CustomMaterialItemHooks.prevApplyConditionDamage = InstallOrChainFormula(
                mod, FormulaHookNames.APPLY_CONDITION_DAMAGE_THROUGH_PHYSICAL_HIT, CustomMaterialItemHooks.OnApplyConditionDamageThroughPhysicalHit, CustomMaterialItemHooks.prevApplyConditionDamage);

            CustomMaterialItemHooks.prevDamageEquipment = InstallOrChainFormula(
                mod, FormulaHookNames.DAMAGE_EQUIPMENT, CustomMaterialItemHooks.OnDamageEquipment, CustomMaterialItemHooks.prevDamageEquipment);

            CustomMaterialMagicHooks.prevSavingThrow = InstallOrChainFormula(
                mod, FormulaHookNames.SAVING_THROW, CustomMaterialMagicHooks.OnSavingThrow, CustomMaterialMagicHooks.prevSavingThrow);

            CustomMaterialMagicHooks.prevSavingThrowSpellEffect = InstallOrChainFormula(
                mod, FormulaHookNames.SAVING_THROW_SPELL_EFFECT, CustomMaterialMagicHooks.OnSavingThrowSpellEffect, CustomMaterialMagicHooks.prevSavingThrowSpellEffect);

            CustomMaterialMagicHooks.prevCalculateTotalEffectCosts = InstallOrChainFormula(
                mod, FormulaHookNames.CALCULATE_TOTAL_EFFECT_COSTS, CustomMaterialMagicHooks.OnCalculateTotalEffectCosts, CustomMaterialMagicHooks.prevCalculateTotalEffectCosts);

            CustomMaterialItemHooks.prevCalculateItemRepairCost = InstallOrChainFormula(
                mod, FormulaHookNames.CALCULATE_ITEM_REPAIR_COST, CustomMaterialItemHooks.OnCalculateItemRepairCost, CustomMaterialItemHooks.prevCalculateItemRepairCost);

            CustomMaterialCombatHooks.prevAdjustWeaponAttackDamage = InstallOrChainFormula(
                mod, FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE, CustomMaterialCombatHooks.OnAdjustWeaponAttackDamageSpy, CustomMaterialCombatHooks.prevAdjustWeaponAttackDamage);

            overridesInstalled = true;
            FormulaOverrideWatchdog.AuditInstalledFormulaChains();
            CustomSkillFrameworkMod.LogTrace("CustomMaterialFormulaHooks.InstallOrWrapAll: FormulaHelper overrides installed/verified.");
        }

        /// <summary>
        /// Registers <paramref name="ourDelegate"/> for <paramref name="formulaName"/> and returns
        /// the upstream delegate to chain into (preserving any existing <paramref name="existingPrevDelegate"/>).
        /// </summary>
        private static TDelegate InstallOrChainFormula<TDelegate>(
            DaggerfallWorkshop.Game.Utility.ModSupport.Mod mod,
            string formulaName,
            TDelegate ourDelegate,
            TDelegate existingPrevDelegate) where TDelegate : class
        {
            Delegate ourDel = ourDelegate as Delegate;
            TDelegate current = GetCurrentOverride<TDelegate>(formulaName);
            Delegate currentDel = current as Delegate;

            if (currentDel != null && ourDel != null && currentDel.Method == ourDel.Method)
                return existingPrevDelegate;

            TDelegate chainedPrev = existingPrevDelegate;
            if (currentDel != null)
            {
                if (overridesInstalled)
                    FormulaOverrideWatchdog.ReportSilentOverwriteBeforeRewrap(formulaName, currentDel, GetCurrentOverrideProviderTitle(formulaName));
                RecordUpstreamFormulaProvider(formulaName, currentDel);
                chainedPrev = current;
            }

            FormulaHelper.RegisterOverride(mod, formulaName, ourDelegate);

            // If a higher-LoadPriority mod already registered this formula, FormulaHelper.RegisterOverride
            // leaves its entry in place; replace the delegate while preserving the upstream Provider.
            TDelegate afterRegister = GetCurrentOverride<TDelegate>(formulaName);
            if (!ReferenceEquals(afterRegister, ourDelegate))
                ReplaceOverrideEntryWithChainedDelegate(mod, formulaName, ourDelegate);

            return chainedPrev;
        }

        /// <summary>
        /// Records the upstream provider title for HUD attribution and logs when chaining magic saving throws.
        /// </summary>
        private static void RecordUpstreamFormulaProvider(string formulaName, Delegate currentDel)
        {
            string upstreamTitle = GetCurrentOverrideProviderTitle(formulaName);
            if (formulaName == FormulaHookNames.CALCULATE_ATTACK_DAMAGE)
                CustomMaterialCombatHooks.chainedAttackDamageProviderTitle = upstreamTitle;
            else if (formulaName == FormulaHookNames.CALCULATE_SUCCESSFUL_HIT)
                CustomMaterialCombatHooks.chainedSuccessfulHitProviderTitle = upstreamTitle;
            else if (formulaName == FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE)
                CustomMaterialCombatHooks.chainedAdjustWeaponAttackDamageProviderTitle = upstreamTitle;
            else if (formulaName == FormulaHookNames.SAVING_THROW || formulaName == FormulaHookNames.SAVING_THROW_SPELL_EFFECT)
                UnityEngine.Debug.LogWarning($"[CSF-FormulaChain] Chaining '{formulaName}' onto upstream mod '{upstreamTitle ?? "unknown"}' ({currentDel.Method.DeclaringType?.FullName}.{currentDel.Method.Name})");
        }

        /// <summary>
        /// Replaces an existing override entry in <see cref="FormulaHelper"/>'s private dictionary
        /// with <paramref name="ourDelegate"/> while keeping the original mod <c>Provider</c> intact.
        /// </summary>
        private static void ReplaceOverrideEntryWithChainedDelegate<TDelegate>(
            DaggerfallWorkshop.Game.Utility.ModSupport.Mod mod,
            string formulaName,
            TDelegate ourDelegate) where TDelegate : class
        {
            if (!TryGetOverrideDictionaryAndEntry(formulaName, out IDictionary dict, out object existingEntry))
                return;

            Type entryType = existingEntry.GetType();
            FieldInfo providerField = entryType.GetField(FIELD_PROVIDER, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            object existingProvider = providerField?.GetValue(existingEntry);
            object wrappedEntry = Activator.CreateInstance(
                entryType,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null,
                new object[] { ourDelegate as Delegate, existingProvider ?? mod },
                null);
            if (wrappedEntry != null)
                dict[formulaName] = wrappedEntry;
        }

        /// <summary>
        /// Retrieves the active override delegate registered for <paramref name="formulaName"/>, if any.
        /// </summary>
        private static TDelegate GetCurrentOverride<TDelegate>(string formulaName) where TDelegate : class
        {
            return GetOverrideEntryFieldValue(formulaName, FIELD_FORMULA) as TDelegate;
        }

        /// <summary>
        /// Retrieves the owning mod's <c>Title</c> for <paramref name="formulaName"/>, if registered.
        /// </summary>
        private static string GetCurrentOverrideProviderTitle(string formulaName)
        {
            var provider = GetOverrideEntryFieldValue(formulaName, FIELD_PROVIDER) as DaggerfallWorkshop.Game.Utility.ModSupport.Mod;
            return provider?.Title;
        }

        /// <summary>
        /// Reads a reflected field value (<c>Formula</c> or <c>Provider</c>) from the active override entry for <paramref name="formulaName"/>.
        /// </summary>
        private static object GetOverrideEntryFieldValue(string formulaName, string fieldName)
        {
            if (!TryGetOverrideDictionaryAndEntry(formulaName, out _, out object entry))
                return null;

            FieldInfo field = entry.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return field?.GetValue(entry);
        }
        /// <summary>
        /// Reflects <see cref="FormulaHelper"/>'s private overrides dictionary and fetches the non-null entry for <paramref name="formulaName"/>.
        /// </summary>
        private static bool TryGetOverrideDictionaryAndEntry(
        string formulaName,
        out IDictionary dict,
        out object entry)
        {
            dict = formulaOverridesField?.GetValue(null) as IDictionary;
            entry = null;
            if (dict == null || !dict.Contains(formulaName))
                return false;
            entry = dict[formulaName];
            return entry != null;
        }
    }
}