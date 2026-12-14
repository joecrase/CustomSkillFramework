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
    public static class CustomMaterialFormulaHooks
    {
        private const string FIELD_PROVIDER = "Provider";

        private static readonly FieldInfo formulaOverridesField =
            typeof(FormulaHelper).GetField("overrides", BindingFlags.Static | BindingFlags.NonPublic);

        private static bool overridesInstalled = false;

        public static bool AreOverridesInstalled => overridesInstalled;

        public static void EnsureOverridesInstalledForHud()
        {
            if (!overridesInstalled)
                InstallOrWrapAll();
        }

        public static void EnsureOverridesInstalled()
        {
            if (overridesInstalled || !CustomMaterialRegistry.HasAnyMaterials)
                return;

            InstallOrWrapAll();
        }

        public static void ReverifyOverrides()
        {
            if (!CustomMaterialRegistry.HasAnyMaterials)
                return;

            InstallOrWrapAll();
            CombatToHitHudOverlay.InvalidateFormulaCache();
        }

        private static void InstallOrWrapAll()
        {
            var mod = CustomSkillFrameworkMod.ModInstance;
            if (mod == null)
                return;

            InstallOrChainFormula<Func<DaggerfallEntity, DaggerfallEntity, bool, int, DaggerfallUnityItem, int>>(
                mod, FormulaHookNames.CALCULATE_ATTACK_DAMAGE, CustomMaterialCombatHooks.OnCalculateAttackDamage, ref CustomMaterialCombatHooks.prevCalculateAttackDamage);

            InstallOrChainFormula<Func<DaggerfallEntity, DaggerfallEntity, int, int, bool>>(
                mod, FormulaHookNames.CALCULATE_SUCCESSFUL_HIT, CustomMaterialCombatHooks.OnCalculateSuccessfulHit, ref CustomMaterialCombatHooks.prevCalculateSuccessfulHit);

            InstallOrChainFormula<Func<DaggerfallUnityItem, int>>(
                mod, FormulaHookNames.GET_ITEM_ENCHANTMENT_POWER, CustomMaterialItemHooks.OnGetItemEnchantmentPower, ref CustomMaterialItemHooks.prevGetItemEnchantmentPower);

            InstallOrChainFormula<Func<DaggerfallUnityItem, DaggerfallEntity, int, bool>>(
                mod, FormulaHookNames.APPLY_CONDITION_DAMAGE_THROUGH_PHYSICAL_HIT, CustomMaterialItemHooks.OnApplyConditionDamageThroughPhysicalHit, ref CustomMaterialItemHooks.prevApplyConditionDamage);

            InstallOrChainFormula<Func<DFCareer.Elements, DFCareer.EffectFlags, DaggerfallEntity, int, int>>(
                mod, FormulaHookNames.SAVING_THROW, CustomMaterialMagicHooks.OnSavingThrow, ref CustomMaterialMagicHooks.prevSavingThrow);

            InstallOrChainFormula<Func<IEntityEffect, DaggerfallEntity, int>>(
                mod, FormulaHookNames.SAVING_THROW_SPELL_EFFECT, CustomMaterialMagicHooks.OnSavingThrowSpellEffect, ref CustomMaterialMagicHooks.prevSavingThrowSpellEffect);

            InstallOrChainFormula<Func<int, int, int, int, IGuild, int>>(
                mod, FormulaHookNames.CALCULATE_ITEM_REPAIR_COST, CustomMaterialItemHooks.OnCalculateItemRepairCost, ref CustomMaterialItemHooks.prevCalculateItemRepairCost);

            InstallOrChainFormula<Func<DaggerfallEntity, DaggerfallEntity, int, int, DaggerfallUnityItem, int>>(
                mod, FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE, CustomMaterialCombatHooks.OnAdjustWeaponAttackDamageSpy, ref CustomMaterialCombatHooks.prevAdjustWeaponAttackDamage);

            overridesInstalled = true;
            CustomSkillFrameworkMod.LogTrace("CustomMaterialFormulaHooks.InstallOrWrapAll: FormulaHelper overrides installed/verified.");
        }

        private static void InstallOrChainFormula<TDelegate>(
            DaggerfallWorkshop.Game.Utility.ModSupport.Mod mod,
            string formulaName,
            TDelegate ourDelegate,
            ref TDelegate prevDelegate) where TDelegate : class
        {
            Delegate ourDel = ourDelegate as Delegate;
            TDelegate current = GetCurrentOverride<TDelegate>(formulaName);
            Delegate currentDel = current as Delegate;

            if (currentDel != null && ourDel != null && currentDel.Method == ourDel.Method)
                return;

            if (currentDel != null && (ourDel == null || currentDel.Method != ourDel.Method))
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

                prevDelegate = current;
            }
            FormulaHelper.RegisterOverride(mod, formulaName, ourDelegate);


            // If a higher-LoadPriority mod already registered this formula, FormulaHelper.RegisterOverride
            // will leave its entry in place. Chain our delegate on top while preserving its Provider
            // so custom materials execute first and delegate non-custom items to prevDelegate.
            TDelegate afterRegister = GetCurrentOverride<TDelegate>(formulaName);
            if (!ReferenceEquals(afterRegister, ourDelegate) && formulaOverridesField != null)
            {
                if (formulaOverridesField.GetValue(null) is IDictionary dict && dict.Contains(formulaName))
                {
                    object existingEntry = dict[formulaName];
                    if (existingEntry != null)
                    {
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
                }
            }
        }

        private static TDelegate GetCurrentOverride<TDelegate>(string formulaName) where TDelegate : class
        {
            if (formulaOverridesField == null)
                return null;

            if (formulaOverridesField.GetValue(null) is IDictionary dict && dict.Contains(formulaName))
            {
                object entry = dict[formulaName];
                if (entry != null)
                {
                    FieldInfo formulaField = entry.GetType().GetField("Formula", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (formulaField?.GetValue(entry) is TDelegate typed)
                        return typed;
                }
            }
            return null;
        }

        private static string GetCurrentOverrideProviderTitle(string formulaName)
        {
            if (formulaOverridesField != null && formulaOverridesField.GetValue(null) is IDictionary dict && dict.Contains(formulaName))
            {
                object entry = dict[formulaName];
                if (entry != null)
                {
                    FieldInfo providerField = entry.GetType().GetField(FIELD_PROVIDER, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    var provider = providerField?.GetValue(entry) as DaggerfallWorkshop.Game.Utility.ModSupport.Mod;
                    return provider?.Title;
                }
            }
            return null;
        }
    }
}
