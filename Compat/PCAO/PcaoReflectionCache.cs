using System;
using System.Collections;
using System.Reflection;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Detects <c>PhysicalCombatAndArmorOverhaul</c> (<c>PCAO v1.44</c>), caches static module
    /// flag properties and strongly-typed helper delegates once on startup/load, adapts PCAO's
    /// <c>ToHitAndDamageMods</c> overrides, and provides deterministic test overrides for <c>Suite 16</c>.
    /// </summary>
    internal static class PcaoReflectionCache
    {
        private static bool initialized;
        private static bool modPresent;
        private static bool equipmentDamageEnhancedPresent;
        private static Type pcaoMainType;

        private static FieldInfo instanceField;
        private static FieldInfo onAttackDamageCalculatedField;
        private static PropertyInfo archeryModuleProp;
        private static PropertyInfo critStrikeModuleProp;
        private static PropertyInfo fadingEnchantedModuleProp;
        private static PropertyInfo armorHitFormulaModuleProp;
        private static PropertyInfo condBasedEffectModuleProp;
        private static PropertyInfo softMatRequireModuleProp;
        private static PropertyInfo shieldBlockSuccessProp;

        internal static Func<DaggerfallUnityItem, int> WeaponToHitDelegate { get; private set; }
        internal static Func<DaggerfallEntity, int, int> ArmorToHitDelegate { get; private set; }
        internal static Func<DaggerfallEntity, DaggerfallEntity, int> AdrenalineToHitDelegate { get; private set; }
        internal static Func<DaggerfallEntity, DaggerfallEntity, int> StatDiffsToHitDelegate { get; private set; }
        internal static Func<DaggerfallEntity, DaggerfallEntity, int> SkillsToHitDelegate { get; private set; }
        internal static Func<DaggerfallEntity, DaggerfallEntity, int> AdjustmentsToHitDelegate { get; private set; }
        internal static Func<int> StruckBodyPartDelegate { get; private set; }
        internal static Func<PlayerEntity, DaggerfallEntity, bool, int> BackstabChanceDelegate { get; private set; }
        internal static Func<int, int, int> BackstabDamageDelegate { get; private set; }
        internal static Func<DaggerfallEntity, bool> CriticalStrikeHandlerDelegate { get; private set; }
        internal static Func<int, bool, DaggerfallUnityItem, int> AlterDamageWepCondDelegate { get; private set; }
        internal static Func<DaggerfallUnityItem, int, int, int, bool, int, bool, float, int> PctReducWeaponDelegate { get; private set; }
        internal static Func<DaggerfallUnityItem, int, int, int, bool, float, int> PctReducUnarmedDelegate { get; private set; }
        internal static Func<DaggerfallEntity, DaggerfallEntity, int, bool, float, int> PctReducMonstersDelegate { get; private set; }
        internal static Func<DaggerfallEntity, bool, DaggerfallUnityItem, bool> ShieldBlockChanceDelegate { get; private set; }
        internal static Func<DaggerfallEntity, bool> SpecialWeaponMonstersDelegate { get; private set; }
        internal static Func<DaggerfallEntity, DaggerfallUnityItem> MonsterWeaponAssignDelegate { get; private set; }
        internal static Func<DaggerfallEntity, DaggerfallEntity, int> EnemyTypeBonusDelegate { get; private set; }
        internal static Func<DaggerfallUnityItem, int, int, int, bool, int, bool, int> MatDiffDamageCalcDelegate { get; private set; }
        internal static Action<DaggerfallUnityItem, int> WarnPlayerEquipCondDelegate { get; private set; }

        // Test override state so Suite 16 can deterministically exercise PCAO rules
        internal static bool TestSuppressLiveMod { get; set; }
        internal static bool TestOverrideActive { get; set; }
        internal static bool TestArmorHitFormulaRedone { get; set; } = true;
        internal static bool TestEquipmentDamageEnhanced { get; set; } = true;
        internal static bool TestCritStrikeModule { get; set; } = true;
        internal static bool TestCondBasedEffectModule { get; set; } = true;
        internal static bool TestSoftMatRequireModule { get; set; } = true;
        internal static bool TestFadingEnchantedItemsModule { get; set; } = true;
        internal static bool TestArcheryModule { get; set; }

        internal static bool IsActive { get { if (TestSuppressLiveMod) return false; if (TestOverrideActive) return true; if (!initialized) Refresh(); return modPresent; } }
        internal static bool HasLiveMod { get { if (TestSuppressLiveMod) return false; if (!initialized) Refresh(); return modPresent; } }
        internal static bool ArmorHitFormulaRedone => TestOverrideActive ? TestArmorHitFormulaRedone : ReadBoolProp(armorHitFormulaModuleProp, false);
        internal static bool EquipmentDamageEnhanced => TestOverrideActive ? TestEquipmentDamageEnhanced : equipmentDamageEnhancedPresent;
        internal static bool CritStrikeModule => TestOverrideActive ? TestCritStrikeModule : ReadBoolProp(critStrikeModuleProp, false);
        internal static bool CondBasedEffectModule => TestOverrideActive ? TestCondBasedEffectModule : ReadBoolProp(condBasedEffectModuleProp, false);
        internal static bool SoftMatRequireModule => TestOverrideActive ? TestSoftMatRequireModule : ReadBoolProp(softMatRequireModuleProp, false);
        internal static bool FadingEnchantedItemsModule => TestOverrideActive ? TestFadingEnchantedItemsModule : ReadBoolProp(fadingEnchantedModuleProp, false);
        internal static bool ArcheryModule => TestOverrideActive ? TestArcheryModule : ReadBoolProp(archeryModuleProp, false);
        /// <summary>
        /// Detects <c>PhysicalCombatAndArmorOverhaul</c> in <see cref="ModManager"/>, caches all
        /// static module flag properties and helper delegates, and adapts PCAO's duplicate
        /// <c>ToHitAndDamageMods</c> overrides in <see cref="FormulaHelper"/>.
        /// </summary>
        internal static void Refresh()
        {
            initialized = true;
            Mod pcaoMod = ModCompatHelper.FindEnabledMod(ModCompatKeys.GUID_PCAO, ModCompatKeys.MOD_PCAO);
            if (pcaoMod == null)
            {
                modPresent = false;
                equipmentDamageEnhancedPresent = false;
                return;
            }

            pcaoMainType = pcaoMod.GetCompiledType(ModCompatKeys.PCAO_TYPE_MAIN)
                ?? ModCompatHelper.FindLoadedType(ModCompatKeys.PCAO_TYPE_MAIN);
            if (pcaoMainType == null)
            {
                modPresent = false;
                equipmentDamageEnhancedPresent = false;
                Debug.LogWarning("[CustomSkillFramework] PCAO detected in ModManager, but PhysicalCombatAndArmorOverhaul type could not be resolved.");
                return;
            }

            const BindingFlags staticFlags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            instanceField = pcaoMainType.GetField(ModCompatKeys.PCAO_FIELD_INSTANCE, staticFlags);
            onAttackDamageCalculatedField = pcaoMainType.GetField(
                ModCompatKeys.PCAO_EVENT_ON_ATTACK_DAMAGE_CALCULATED,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            archeryModuleProp = pcaoMainType.GetProperty(ModCompatKeys.PCAO_PROP_ARCHERY_MODULE, staticFlags);
            critStrikeModuleProp = pcaoMainType.GetProperty(ModCompatKeys.PCAO_PROP_CRIT_STRIKE_MODULE, staticFlags);
            fadingEnchantedModuleProp = pcaoMainType.GetProperty(ModCompatKeys.PCAO_PROP_FADING_ENCHANTED_MODULE, staticFlags);
            armorHitFormulaModuleProp = pcaoMainType.GetProperty(ModCompatKeys.PCAO_PROP_ARMOR_HIT_FORMULA_MODULE, staticFlags);
            condBasedEffectModuleProp = pcaoMainType.GetProperty(ModCompatKeys.PCAO_PROP_COND_BASED_EFFECT_MODULE, staticFlags);
            softMatRequireModuleProp = pcaoMainType.GetProperty(ModCompatKeys.PCAO_PROP_SOFT_MAT_REQUIRE_MODULE, staticFlags);
            shieldBlockSuccessProp = pcaoMainType.GetProperty(ModCompatKeys.PCAO_PROP_SHIELD_BLOCK_SUCCESS, staticFlags);

            BindAllDelegates();
            modPresent = true;
            equipmentDamageEnhancedPresent = IsFormulaOwnedByPcao(pcaoMod, FormulaHookNames.DAMAGE_EQUIPMENT);
            AdaptPcaoToHitAndDamageOverrides(pcaoMod);
            CustomSkillFrameworkMod.LogTrace("PcaoReflectionCache.Refresh: cached PhysicalCombatAndArmorOverhaul flags and delegates.");
        }

        private static void BindAllDelegates()
        {
            WeaponToHitDelegate = BindStaticDelegate<Func<DaggerfallUnityItem, int>>(ModCompatKeys.PCAO_METHOD_WEAPON_TO_HIT);
            ArmorToHitDelegate = BindStaticDelegate<Func<DaggerfallEntity, int, int>>(ModCompatKeys.PCAO_METHOD_ARMOR_TO_HIT);
            AdrenalineToHitDelegate = BindStaticDelegate<Func<DaggerfallEntity, DaggerfallEntity, int>>(ModCompatKeys.PCAO_METHOD_ADRENALINE_TO_HIT);
            StatDiffsToHitDelegate = BindStaticDelegate<Func<DaggerfallEntity, DaggerfallEntity, int>>(ModCompatKeys.PCAO_METHOD_STAT_DIFFS_TO_HIT);
            SkillsToHitDelegate = BindStaticDelegate<Func<DaggerfallEntity, DaggerfallEntity, int>>(ModCompatKeys.PCAO_METHOD_SKILLS_TO_HIT);
            AdjustmentsToHitDelegate = BindStaticDelegate<Func<DaggerfallEntity, DaggerfallEntity, int>>(ModCompatKeys.PCAO_METHOD_ADJUSTMENTS_TO_HIT);
            StruckBodyPartDelegate = BindStaticDelegate<Func<int>>(ModCompatKeys.PCAO_METHOD_STRUCK_BODY_PART);
            BackstabChanceDelegate = BindStaticDelegate<Func<PlayerEntity, DaggerfallEntity, bool, int>>(ModCompatKeys.PCAO_METHOD_BACKSTAB_CHANCE);
            BackstabDamageDelegate = BindStaticDelegate<Func<int, int, int>>(ModCompatKeys.PCAO_METHOD_BACKSTAB_DAMAGE);
            CriticalStrikeHandlerDelegate = BindStaticDelegate<Func<DaggerfallEntity, bool>>(ModCompatKeys.PCAO_METHOD_CRIT_STRIKE_HANDLER);
            AlterDamageWepCondDelegate = BindStaticDelegate<Func<int, bool, DaggerfallUnityItem, int>>(ModCompatKeys.PCAO_METHOD_ALTER_DMG_WEP_COND);
            PctReducWeaponDelegate = BindStaticDelegate<Func<DaggerfallUnityItem, int, int, int, bool, int, bool, float, int>>(ModCompatKeys.PCAO_METHOD_PCT_REDUC_WEAPON);
            PctReducUnarmedDelegate = BindStaticDelegate<Func<DaggerfallUnityItem, int, int, int, bool, float, int>>(ModCompatKeys.PCAO_METHOD_PCT_REDUC_UNARMED);
            PctReducMonstersDelegate = BindStaticDelegate<Func<DaggerfallEntity, DaggerfallEntity, int, bool, float, int>>(ModCompatKeys.PCAO_METHOD_PCT_REDUC_MONSTERS);
            ShieldBlockChanceDelegate = BindStaticDelegate<Func<DaggerfallEntity, bool, DaggerfallUnityItem, bool>>(ModCompatKeys.PCAO_METHOD_SHIELD_BLOCK_CHANCE);
            SpecialWeaponMonstersDelegate = BindStaticDelegate<Func<DaggerfallEntity, bool>>(ModCompatKeys.PCAO_METHOD_SPECIAL_WEP_MONSTERS);
            MonsterWeaponAssignDelegate = BindStaticDelegate<Func<DaggerfallEntity, DaggerfallUnityItem>>(ModCompatKeys.PCAO_METHOD_MONSTER_WEP_ASSIGN);
            EnemyTypeBonusDelegate = BindStaticDelegate<Func<DaggerfallEntity, DaggerfallEntity, int>>(ModCompatKeys.PCAO_METHOD_ENEMY_TYPE_BONUS);
            MatDiffDamageCalcDelegate = BindStaticDelegate<Func<DaggerfallUnityItem, int, int, int, bool, int, bool, int>>(ModCompatKeys.PCAO_METHOD_MAT_DIFF_DMG_CALC);
            WarnPlayerEquipCondDelegate = BindStaticDelegate<Action<DaggerfallUnityItem, int>>(ModCompatKeys.PCAO_METHOD_WARN_PLAYER_EQUIP_COND);
        }
        private static bool IsFormulaOwnedByPcao(Mod pcaoMod, string formulaKey)
        {
            FieldInfo overridesField = typeof(FormulaHelper).GetField(DfuReflectionKeys.FIELD_OVERRIDES, BindingFlags.Static | BindingFlags.NonPublic);
            if (!(overridesField?.GetValue(null) is IDictionary dict) || !dict.Contains(formulaKey))
                return false;

            object entry = dict[formulaKey];
            if (entry == null)
                return false;

            const BindingFlags instFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.IgnoreCase;
            Type entryType = entry.GetType();
            object rawProvider = entryType.GetField(DfuReflectionKeys.MEMBER_PROVIDER, instFlags)?.GetValue(entry)
                ?? entryType.GetProperty(DfuReflectionKeys.MEMBER_PROVIDER, instFlags)?.GetValue(entry, null);
            return rawProvider is Mod provider && string.Equals(provider.Title, pcaoMod.Title, StringComparison.OrdinalIgnoreCase);
        }

        private static void AdaptPcaoToHitAndDamageOverrides(Mod pcaoMod)
        {
            FieldInfo overridesField = typeof(FormulaHelper).GetField(DfuReflectionKeys.FIELD_OVERRIDES, BindingFlags.Static | BindingFlags.NonPublic);
            if (!(overridesField?.GetValue(null) is IDictionary dict))
                return;

            AdaptSingleModTupleOverride(dict, pcaoMod, FormulaHookNames.CALCULATE_PROFICIENCY_MODIFIERS, isRacial: false);
            AdaptSingleModTupleOverride(dict, pcaoMod, FormulaHookNames.CALCULATE_RACIAL_MODIFIERS, isRacial: true);
        }

        private static void AdaptSingleModTupleOverride(IDictionary dict, Mod pcaoMod, string formulaKey, bool isRacial)
        {
            if (!IsFormulaOwnedByPcao(pcaoMod, formulaKey))
                return;

            object entry = dict[formulaKey];
            Type entryType = entry.GetType();
            const BindingFlags instFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.IgnoreCase;
            object rawFormula = entryType.GetField(DfuReflectionKeys.MEMBER_FORMULA, instFlags)?.GetValue(entry)
                ?? entryType.GetProperty(DfuReflectionKeys.MEMBER_FORMULA, instFlags)?.GetValue(entry, null);
            if (!(rawFormula is Delegate rawDel) || rawDel.Method.ReturnType == typeof(FormulaHelper.ToHitAndDamageMods))
                return;

            Type retType = rawDel.Method.ReturnType;
            FieldInfo dmgField = retType.GetField(DfuReflectionKeys.FIELD_DAMAGE_MOD, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            FieldInfo hitField = retType.GetField(DfuReflectionKeys.FIELD_TO_HIT_MOD, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (dmgField == null || hitField == null)
                return;

            if (isRacial)
            {
                Func<DaggerfallEntity, DaggerfallUnityItem, PlayerEntity, FormulaHelper.ToHitAndDamageMods> adapted =
                    (attacker, weapon, player) =>
                    {
                        object boxed = rawDel.DynamicInvoke(attacker, weapon, player);
                        return new FormulaHelper.ToHitAndDamageMods { damageMod = (int)dmgField.GetValue(boxed), toHitMod = (int)hitField.GetValue(boxed) };
                    };
                dict[formulaKey] = Activator.CreateInstance(entryType, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new object[] { adapted, pcaoMod }, null);
            }
            else
            {
                Func<DaggerfallEntity, DaggerfallUnityItem, FormulaHelper.ToHitAndDamageMods> adapted =
                    (attacker, weapon) =>
                    {
                        object boxed = rawDel.DynamicInvoke(attacker, weapon);
                        return new FormulaHelper.ToHitAndDamageMods { damageMod = (int)dmgField.GetValue(boxed), toHitMod = (int)hitField.GetValue(boxed) };
                    };
                dict[formulaKey] = Activator.CreateInstance(entryType, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new object[] { adapted, pcaoMod }, null);
            }
        }

        /// <summary>Synchronizes PCAO's static <c>shieldBlockSuccess</c> property so PCAO helpers read the resolved block state.</summary>
        internal static void SetShieldBlockSuccess(bool value)
        {
            if (!TestOverrideActive && modPresent && shieldBlockSuccessProp != null && shieldBlockSuccessProp.CanWrite)
                shieldBlockSuccessProp.SetValue(null, value, null);
        }

        /// <summary>Fires PCAO's mirrored VCEH <c>OnAttackDamageCalculated</c> multicast event once when active.</summary>
        internal static void InvokePcaoAttackDamageCalculated(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            DaggerfallUnityItem weapon,
            int struckBodyPart,
            int damage)
        {
            if (TestOverrideActive || !modPresent || instanceField == null || onAttackDamageCalculatedField == null)
                return;

            object instance = instanceField.GetValue(null);
            if (instance == null)
                return;

            var handler = onAttackDamageCalculatedField.GetValue(instance) as Action<DaggerfallEntity, DaggerfallEntity, DaggerfallUnityItem, int, int>;
            handler?.Invoke(attacker, target, weapon, struckBodyPart, damage);
        }

        internal static bool ReadLiveBoolProp(string propName, bool fallback)
            => ReadBoolProp(pcaoMainType?.GetProperty(propName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic), fallback);

        internal static void WriteLiveBoolProp(string propName, bool value)
        {
            PropertyInfo prop = pcaoMainType?.GetProperty(propName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (prop != null && prop.CanWrite)
                prop.SetValue(null, value, null);
        }

        private static TDelegate BindStaticDelegate<TDelegate>(string methodName) where TDelegate : class
        {
            MethodInfo method = pcaoMainType?.GetMethod(methodName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            return method != null ? Delegate.CreateDelegate(typeof(TDelegate), method, false) as TDelegate : null;
        }

        private static bool ReadBoolProp(PropertyInfo prop, bool fallback) => prop != null && prop.GetValue(null, null) is bool v ? v : fallback;
    }
}
