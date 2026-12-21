using System;
using System.Reflection;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Detects <c>SphincterVision Attacks!</c> (<c>CombatTweaksMod.CombatTweaks</c>), caches live
    /// setting field handles and strongly-typed helper delegates once on startup/load, and supports
    /// deterministic test overrides for <c>Suite 15</c>.
    /// </summary>
    internal static class SvaReflectionCache
    {
        private static bool initialized;
        private static bool modPresent;
        private static bool shortBowModulePresent;
        private static bool improvedShieldsPresent;
        private static Type combatTweaksType;

        private static FieldInfo instanceField;
        private static FieldInfo playerDamageField;
        private static FieldInfo enemyDamageField;
        private static FieldInfo enemySkillField;
        private static FieldInfo monsterCriticalsField;
        private static FieldInfo alwaysHitField;
        private static FieldInfo maxDmgCritField;
        private static FieldInfo materialsAccuracyField;
        private static FieldInfo skilledPoisonField;
        private static FieldInfo combatHandlerField;
        private static FieldInfo enemyExpansionField;
        private static FieldInfo onAttackDamageCalculatedField;

        internal static Func<int> StruckBodyPartDelegate { get; private set; }
        internal static Func<DaggerfallEntity, DaggerfallEntity, int> AdrenalineToHitDelegate { get; private set; }
        internal static Func<DaggerfallEntity, DaggerfallEntity, int> StatsToHitDelegate { get; private set; }
        internal static Func<DaggerfallEntity, DaggerfallEntity, int> AdjustmentsToHitDelegate { get; private set; }
        internal static Func<int, int> HandToHandMinDmgDelegate { get; private set; }
        internal static Func<int, int> HandToHandMaxDmgDelegate { get; private set; }
        internal static Func<DaggerfallEntity, DaggerfallEntity, int> EnemyTypeBonusDelegate { get; private set; }
        internal static Func<PlayerEntity, DaggerfallEntity, bool, int> BackstabChanceDelegate { get; private set; }
        internal static Func<int, int, short, int> BackstabDamageDelegate { get; private set; }
        internal static Action<DaggerfallEntity, DaggerfallEntity, Poisons, bool> InflictPoisonDelegate { get; private set; }
        internal static Func<DaggerfallUnityItem, bool> IsRingOfNamiraDelegate { get; private set; }

        // Test override state so Suite 15 can deterministically exercise SVA rules even when SVA is disabled
        internal static bool TestOverrideActive { get; set; }
        internal static float TestPlayerDamage { get; set; } = 1f;
        internal static float TestEnemyDamage { get; set; } = 1f;
        internal static int TestEnemySkill { get; set; } = 18;
        internal static bool TestMonsterCriticals { get; set; }
        internal static bool TestAlwaysHit { get; set; }
        internal static bool TestMaxDmgCrit { get; set; } = true;
        internal static bool TestMaterialsAccuracy { get; set; }
        internal static bool TestSkilledPoison { get; set; } = true;
        internal static bool TestEnemyExpansion { get; set; }
        internal static bool? TestShortBowModuleOverride { get; set; }
        internal static bool? TestImprovedShieldsOverride { get; set; }

        /// <summary>Gets whether <c>SphincterVision Attacks! Short Bow</c> is installed or simulated in tests.</summary>
        internal static bool IsShortBowModuleActive
        {
            get
            {
                if (TestShortBowModuleOverride.HasValue)
                    return TestShortBowModuleOverride.Value;
                if (!initialized)
                    Refresh();
                return shortBowModulePresent;
            }
        }

        /// <summary>Gets whether <c>SphincterVision Improved Shields</c> is installed or simulated in tests.</summary>
        internal static bool IsImprovedShieldsActive
        {
            get
            {
                if (TestImprovedShieldsOverride.HasValue)
                    return TestImprovedShieldsOverride.Value;
                if (!initialized)
                    Refresh();
                return improvedShieldsPresent;
            }
        }

        /// <summary>Gets whether SVA is installed and enabled (or simulated via <see cref="TestOverrideActive"/>).</summary>
        internal static bool IsActive
        {
            get
            {
                if (TestOverrideActive)
                    return true;
                if (!initialized)
                    Refresh();
                return modPresent;
            }
        }

        internal static bool HasLiveMod
        {
            get
            {
                if (!initialized)
                    Refresh();
                return modPresent;
            }
        }

        internal static float PlayerDamage => TestOverrideActive ? TestPlayerDamage : ReadFloat(playerDamageField, 1f);
        internal static float EnemyDamage => TestOverrideActive ? TestEnemyDamage : ReadFloat(enemyDamageField, 1f);
        internal static int EnemySkill => TestOverrideActive ? TestEnemySkill : ReadInt(enemySkillField, 18);
        internal static bool MonsterCriticals => TestOverrideActive ? TestMonsterCriticals : ReadBool(monsterCriticalsField, false);
        internal static bool AlwaysHit => TestOverrideActive ? TestAlwaysHit : ReadBool(alwaysHitField, false);
        internal static bool MaxDmgCrit => TestOverrideActive ? TestMaxDmgCrit : ReadBool(maxDmgCritField, true);
        internal static bool MaterialsAccuracy => TestOverrideActive ? TestMaterialsAccuracy : ReadBool(materialsAccuracyField, false);
        internal static bool SkilledPoison => TestOverrideActive ? TestSkilledPoison : ReadBool(skilledPoisonField, true);
        internal static bool EnemyExpansion => TestOverrideActive ? TestEnemyExpansion : ReadBool(enemyExpansionField, false);

        /// <summary>
        /// Detects <c>SphincterVision Attacks!</c> and its optional companion modules
        /// (<c>Short Bow</c> and <c>Improved Shields</c>), caching all <c>CombatTweaks</c>
        /// field handles and static helper delegates.
        /// </summary>
        internal static void Refresh()
        {
            initialized = true;
            shortBowModulePresent = ModCompatHelper.FindEnabledMod(
                ModCompatKeys.GUID_SVA_SHORT_BOW, ModCompatKeys.MOD_SVA_SHORT_BOW) != null;
            improvedShieldsPresent = ModCompatHelper.FindEnabledMod(
                ModCompatKeys.GUID_SVA_IMPROVED_SHIELDS, ModCompatKeys.MOD_SVA_IMPROVED_SHIELDS) != null;

            Mod svaMod = ModCompatHelper.FindEnabledMod(ModCompatKeys.GUID_SVA, ModCompatKeys.MOD_SVA);
            if (svaMod == null)
            {
                modPresent = false;
                return;
            }

            combatTweaksType = svaMod.GetCompiledType(ModCompatKeys.SVA_TYPE_COMBAT_TWEAKS)
                ?? ModCompatHelper.FindLoadedType(ModCompatKeys.SVA_TYPE_COMBAT_TWEAKS);
            if (combatTweaksType == null)
            {
                modPresent = false;
                Debug.LogWarning("[CustomSkillFramework] SVA detected in ModManager, but CombatTweaksMod.CombatTweaks type could not be resolved.");
                return;
            }

            const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            instanceField = combatTweaksType.GetField(ModCompatKeys.SVA_FIELD_INSTANCE, flags);
            playerDamageField = combatTweaksType.GetField(ModCompatKeys.SVA_FIELD_PLAYER_DAMAGE, flags);
            enemyDamageField = combatTweaksType.GetField(ModCompatKeys.SVA_FIELD_ENEMY_DAMAGE, flags);
            enemySkillField = combatTweaksType.GetField(ModCompatKeys.SVA_FIELD_ENEMY_SKILL, flags);
            monsterCriticalsField = combatTweaksType.GetField(ModCompatKeys.SVA_FIELD_MONSTER_CRITICALS, flags);
            alwaysHitField = combatTweaksType.GetField(ModCompatKeys.SVA_FIELD_ALWAYS_HIT, flags);
            maxDmgCritField = combatTweaksType.GetField(ModCompatKeys.SVA_FIELD_MAX_DMG_CRIT, flags);
            materialsAccuracyField = combatTweaksType.GetField(ModCompatKeys.SVA_FIELD_MATERIALS_ACCURACY, flags);
            skilledPoisonField = combatTweaksType.GetField(ModCompatKeys.SVA_FIELD_SKILLED_POISON, flags);
            combatHandlerField = combatTweaksType.GetField(ModCompatKeys.SVA_FIELD_COMBAT_HANDLER, flags);
            enemyExpansionField = combatTweaksType.GetField(ModCompatKeys.SVA_FIELD_ENEMY_EXPANSION, flags);
            onAttackDamageCalculatedField = combatTweaksType.GetField(
                ModCompatKeys.SVA_EVENT_ON_ATTACK_DAMAGE_CALCULATED,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            StruckBodyPartDelegate = BindStaticDelegate<Func<int>>(ModCompatKeys.SVA_METHOD_STRUCK_BODY_PART);
            AdrenalineToHitDelegate = BindStaticDelegate<Func<DaggerfallEntity, DaggerfallEntity, int>>(ModCompatKeys.SVA_METHOD_ADRENALINE_TO_HIT);
            StatsToHitDelegate = BindStaticDelegate<Func<DaggerfallEntity, DaggerfallEntity, int>>(ModCompatKeys.SVA_METHOD_STATS_TO_HIT);
            AdjustmentsToHitDelegate = BindStaticDelegate<Func<DaggerfallEntity, DaggerfallEntity, int>>(ModCompatKeys.SVA_METHOD_ADJUSTMENTS_TO_HIT);
            HandToHandMinDmgDelegate = BindStaticDelegate<Func<int, int>>(ModCompatKeys.SVA_METHOD_H2H_MIN_DMG);
            HandToHandMaxDmgDelegate = BindStaticDelegate<Func<int, int>>(ModCompatKeys.SVA_METHOD_H2H_MAX_DMG);
            EnemyTypeBonusDelegate = BindStaticDelegate<Func<DaggerfallEntity, DaggerfallEntity, int>>(ModCompatKeys.SVA_METHOD_ENEMY_TYPE_BONUS);
            BackstabChanceDelegate = BindStaticDelegate<Func<PlayerEntity, DaggerfallEntity, bool, int>>(ModCompatKeys.SVA_METHOD_BACKSTAB_CHANCE);
            BackstabDamageDelegate = BindStaticDelegate<Func<int, int, short, int>>(ModCompatKeys.SVA_METHOD_BACKSTAB_DAMAGE);
            InflictPoisonDelegate = BindStaticDelegate<Action<DaggerfallEntity, DaggerfallEntity, Poisons, bool>>(ModCompatKeys.SVA_METHOD_INFLICT_POISON);
            IsRingOfNamiraDelegate = BindStaticDelegate<Func<DaggerfallUnityItem, bool>>(ModCompatKeys.SVA_METHOD_IS_RING_OF_NAMIRA);

            modPresent = true;
            AdaptSvaToHitAndDamageOverrides(svaMod);
            CustomSkillFrameworkMod.LogTrace("SvaReflectionCache.Refresh: cached SphincterVision Attacks! settings and delegates.");
        }

        /// <summary>
        /// Wraps SVA's <c>CalculateProficiencyModifiers</c> and <c>CalculateRacialModifiers</c>
        /// overrides when SVA registered them with its duplicate <c>CombatTweaks.ToHitAndDamageMods</c>
        /// return type, preventing DFU's <c>FormulaHelper.TryGetOverride</c> signature-mismatch error
        /// while preserving SVA's proficiency and racial bonuses.
        /// </summary>
        private static void AdaptSvaToHitAndDamageOverrides(Mod svaMod)
        {
            FieldInfo overridesField = typeof(FormulaHelper).GetField("overrides", BindingFlags.Static | BindingFlags.NonPublic);
            if (!(overridesField?.GetValue(null) is System.Collections.IDictionary dict))
                return;

            AdaptSingleModTupleOverride(dict, svaMod, FormulaHookNames.CALCULATE_PROFICIENCY_MODIFIERS, isRacial: false);
            AdaptSingleModTupleOverride(dict, svaMod, FormulaHookNames.CALCULATE_RACIAL_MODIFIERS, isRacial: true);
        }

        private static void AdaptSingleModTupleOverride(
            System.Collections.IDictionary dict,
            Mod svaMod,
            string formulaKey,
            bool isRacial)
        {
            if (!dict.Contains(formulaKey))
                return;

            object entry = dict[formulaKey];
            if (entry == null)
                return;

            Type entryType = entry.GetType();
            const BindingFlags instFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.IgnoreCase;
            object rawProvider = entryType.GetField("Provider", instFlags)?.GetValue(entry)
                ?? entryType.GetProperty("Provider", instFlags)?.GetValue(entry, null);
            var provider = rawProvider as Mod;
            if (provider == null || !string.Equals(provider.Title, svaMod.Title, StringComparison.OrdinalIgnoreCase))
                return;

            object rawFormula = entryType.GetField("Formula", instFlags)?.GetValue(entry)
                ?? entryType.GetProperty("Formula", instFlags)?.GetValue(entry, null);
            if (!(rawFormula is Delegate rawDel))
                return;

            Type retType = rawDel.Method.ReturnType;
            if (retType == typeof(FormulaHelper.ToHitAndDamageMods))
                return;

            FieldInfo dmgField = retType.GetField("damageMod", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            FieldInfo hitField = retType.GetField("toHitMod", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (dmgField == null || hitField == null)
                return;

            if (isRacial)
            {
                Func<DaggerfallEntity, DaggerfallUnityItem, PlayerEntity, FormulaHelper.ToHitAndDamageMods> adapted =
                    (attacker, weapon, player) =>
                    {
                        object boxed = rawDel.DynamicInvoke(attacker, weapon, player);
                        return new FormulaHelper.ToHitAndDamageMods
                        {
                            damageMod = (int)dmgField.GetValue(boxed),
                            toHitMod = (int)hitField.GetValue(boxed)
                        };
                    };
                dict[formulaKey] = Activator.CreateInstance(entryType, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new object[] { adapted, svaMod }, null);
            }
            else
            {
                Func<DaggerfallEntity, DaggerfallUnityItem, FormulaHelper.ToHitAndDamageMods> adapted =
                    (attacker, weapon) =>
                    {
                        object boxed = rawDel.DynamicInvoke(attacker, weapon);
                        return new FormulaHelper.ToHitAndDamageMods
                        {
                            damageMod = (int)dmgField.GetValue(boxed),
                            toHitMod = (int)hitField.GetValue(boxed)
                        };
                    };
                dict[formulaKey] = Activator.CreateInstance(entryType, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new object[] { adapted, svaMod }, null);
            }
        }

        /// <summary>Fires SVA's <c>OnAttackDamageCalculated</c> multicast event once when active.</summary>
        internal static void InvokeSvaAttackDamageCalculated(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            DaggerfallUnityItem weapon,
            int struckBodyPart,
            int damage)
        {
            if (TestOverrideActive || !modPresent || instanceField == null || onAttackDamageCalculatedField == null)
                return;
            if (combatHandlerField != null && !(combatHandlerField.GetValue(null) is bool ch && ch))
                return;

            object instance = instanceField.GetValue(null);
            if (instance == null)
                return;

            var handler = onAttackDamageCalculatedField.GetValue(instance) as Action<DaggerfallEntity, DaggerfallEntity, DaggerfallUnityItem, int, int>;
            handler?.Invoke(attacker, target, weapon, struckBodyPart, damage);
        }

        private static TDelegate BindStaticDelegate<TDelegate>(string methodName) where TDelegate : class
        {
            MethodInfo method = combatTweaksType?.GetMethod(methodName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            return method != null ? Delegate.CreateDelegate(typeof(TDelegate), method, false) as TDelegate : null;
        }
        internal static float ReadLiveFloat(string fieldName, float fallback)
            => ReadFloat(combatTweaksType?.GetField(fieldName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic), fallback);

        internal static int ReadLiveInt(string fieldName, int fallback)
            => ReadInt(combatTweaksType?.GetField(fieldName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic), fallback);

        internal static bool ReadLiveBool(string fieldName, bool fallback)
            => ReadBool(combatTweaksType?.GetField(fieldName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic), fallback);

        internal static void WriteLiveSetting(string fieldName, object value)
        {
            FieldInfo field = combatTweaksType?.GetField(fieldName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (field != null)
                field.SetValue(null, value);
        }

        private static float ReadFloat(FieldInfo field, float fallback) => field != null && field.GetValue(null) is float v ? v : fallback;
        private static int ReadInt(FieldInfo field, int fallback) => field != null && field.GetValue(null) is int v ? v : fallback;
        private static bool ReadBool(FieldInfo field, bool fallback) => field != null && field.GetValue(null) is bool v ? v : fallback;
    }
}
