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
        private static readonly FieldInfo formulaOverridesField =
            typeof(FormulaHelper).GetField("overrides", BindingFlags.Static | BindingFlags.NonPublic);

        private static bool overridesInstalled = false;

        public static bool AreOverridesInstalled => overridesInstalled;

        // Backward-compatible forwarding properties -> CustomMaterialCombatHooks
        public static string LastHitCustomMaterialId => CustomMaterialCombatHooks.LastHitCustomMaterialId;
        public static string ChainedAttackDamageProviderTitle => CustomMaterialCombatHooks.chainedAttackDamageProviderTitle;
        public static string ChainedSuccessfulHitProviderTitle => CustomMaterialCombatHooks.chainedSuccessfulHitProviderTitle;

        public static void EnsureOverridesInstalledForHud()
        {
            if (!overridesInstalled)
                InstallOrWrapAll();
        }

        // Backward-compatible forwarding wrapper -> CustomMaterialItemHooks.InitializeRepairWindowTracker
        public static void InitializeRepairWindowTracker()
        {
            CustomMaterialItemHooks.InitializeRepairWindowTracker();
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
                mod, "CalculateAttackDamage", CustomMaterialCombatHooks.OnCalculateAttackDamage, ref CustomMaterialCombatHooks.prevCalculateAttackDamage);

            InstallOrChainFormula<Func<DaggerfallEntity, DaggerfallEntity, int, int, bool>>(
                mod, "CalculateSuccessfulHit", CustomMaterialCombatHooks.OnCalculateSuccessfulHit, ref CustomMaterialCombatHooks.prevCalculateSuccessfulHit);

            InstallOrChainFormula<Func<DaggerfallUnityItem, int>>(
                mod, "GetItemEnchantmentPower", CustomMaterialItemHooks.OnGetItemEnchantmentPower, ref CustomMaterialItemHooks.prevGetItemEnchantmentPower);

            InstallOrChainFormula<Func<DaggerfallUnityItem, DaggerfallEntity, int, bool>>(
                mod, "ApplyConditionDamageThroughPhysicalHit", CustomMaterialItemHooks.OnApplyConditionDamageThroughPhysicalHit, ref CustomMaterialItemHooks.prevApplyConditionDamage);

            InstallOrChainFormula<Func<DFCareer.Elements, DFCareer.EffectFlags, DaggerfallEntity, int, int>>(
                mod, "SavingThrow", CustomMaterialMagicHooks.OnSavingThrow, ref CustomMaterialMagicHooks.prevSavingThrow);

            InstallOrChainFormula<Func<IEntityEffect, DaggerfallEntity, int>>(
                mod, "SavingThrowSpellEffect", CustomMaterialMagicHooks.OnSavingThrowSpellEffect, ref CustomMaterialMagicHooks.prevSavingThrowSpellEffect);

            InstallOrChainFormula<Func<int, int, int, int, IGuild, int>>(
                mod, "CalculateItemRepairCost", CustomMaterialItemHooks.OnCalculateItemRepairCost, ref CustomMaterialItemHooks.prevCalculateItemRepairCost);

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
                if (formulaName == "CalculateAttackDamage")
                    CustomMaterialCombatHooks.chainedAttackDamageProviderTitle = GetCurrentOverrideProviderTitle(formulaName);
                else if (formulaName == "CalculateSuccessfulHit")
                    CustomMaterialCombatHooks.chainedSuccessfulHitProviderTitle = GetCurrentOverrideProviderTitle(formulaName);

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
                        FieldInfo providerField = entryType.GetField("Provider", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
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
                    FieldInfo providerField = entry.GetType().GetField("Provider", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    var provider = providerField?.GetValue(entry) as DaggerfallWorkshop.Game.Utility.ModSupport.Mod;
                    return provider?.Title;
                }
            }
            return null;
        }

        // Backward-compatible forwarding wrapper -> CustomMaterialCombatHooks.ConsumeKillingMaterialIdForEnemy
        public static string ConsumeKillingMaterialIdForEnemy(int enemyInstanceId)
        {
            return CustomMaterialCombatHooks.ConsumeKillingMaterialIdForEnemy(enemyInstanceId);
        }

        // Backward-compatible forwarding wrapper -> CustomMaterialCombatResolver.ComputeDefenderPhysicalToHitMod
        public static int ComputeDefenderPhysicalToHitMod(DaggerfallEntity defender, DaggerfallEntity attacker, int struckBodyPart)
        {
            return CustomMaterialCombatResolver.ComputeDefenderPhysicalToHitMod(defender, attacker, struckBodyPart, null);
        }

        public static int ComputeDefenderPhysicalToHitMod(DaggerfallEntity defender, DaggerfallEntity attacker, int struckBodyPart, DaggerfallUnityItem weapon)
        {
            return CustomMaterialCombatResolver.ComputeDefenderPhysicalToHitMod(defender, attacker, struckBodyPart, weapon);
        }

        // Backward-compatible forwarding wrapper -> CustomMaterialCombatResolver.ComputeDefenderPhysicalDamageReduction
        public static int ComputeDefenderPhysicalDamageReduction(DaggerfallEntity defender, DaggerfallEntity attacker, int struckBodyPart)
        {
            return CustomMaterialCombatResolver.ComputeDefenderPhysicalDamageReduction(defender, attacker, struckBodyPart, null);
        }

        public static int ComputeDefenderPhysicalDamageReduction(DaggerfallEntity defender, DaggerfallEntity attacker, int struckBodyPart, DaggerfallUnityItem weapon)
        {
            return CustomMaterialCombatResolver.ComputeDefenderPhysicalDamageReduction(defender, attacker, struckBodyPart, weapon);
        }


        // Backward-compatible forwarding wrapper -> CustomMaterialCombatResolver.ComputeSavingThrowMaterialBonus
        public static int ComputeSavingThrowMaterialBonus(DaggerfallEntity target, DFCareer.Elements elementType, DFCareer.EffectFlags effectFlags)
        {
            return CustomMaterialCombatResolver.ComputeSavingThrowMaterialBonus(target, elementType, effectFlags);
        }
        // Backward-compatible forwarding wrapper -> CustomMaterialCombatResolver.ComputeElementalDamageReduction
        public static int ComputeElementalDamageReduction(DaggerfallEntity target, DFCareer.Elements elementType, DFCareer.EffectFlags effectFlags)
        {
            return CustomMaterialCombatResolver.ComputeElementalDamageReduction(target, elementType, effectFlags);
        }
        // Backward-compatible forwarding wrapper -> CustomMaterialCombatResolver.ComputePoisonDurationMaterialMultiplier
        public static float ComputePoisonDurationMaterialMultiplier(DaggerfallEntity target)
        {
            return CustomMaterialCombatResolver.ComputePoisonDurationMaterialMultiplier(target);
        }
        // Backward-compatible forwarding wrapper -> CustomMaterialItemHooks.GetEffectiveRepairCost
        public static int GetEffectiveRepairCost(DaggerfallUnityItem item, int shopQuality, IGuild guild = null)
        {
            return CustomMaterialItemHooks.GetEffectiveRepairCost(item, shopQuality, guild);
        }

    }
}