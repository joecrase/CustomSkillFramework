using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings;

namespace CustomSkillFramework
{
    /// <summary>
    /// Facade and reflection/settings manager for RedRoryOTheGlen's <b>Tome of Battle</b>
    /// (<c>GUID: a166c215-0a5a-4582-8bf3-8be8df80d5e5</c>), coordinating
    /// <see cref="TomeOfBattleCombatBridge"/>, <see cref="TomeOfBattleOffHandVisualSync"/>,
    /// <see cref="TomeOfBattlePoleWeaponSeeder"/>, and <see cref="TomeOfBattleLiveTestKit"/>.
    /// </summary>
    internal static class CustomTomeOfBattleCompat
    {
        /// <summary>Power Attack damage mode 1 (<c>Random Range With Scaling</c>) in Tome of Battle.</summary>
        internal const int POWER_DAMAGE_MODE_SCALED = 1;

        /// <summary>Power Attack damage mode 2 (<c>Deterministic</c>) in Tome of Battle.</summary>
        internal const int POWER_DAMAGE_MODE_DETERMINISTIC = 2;

        private static readonly string[] SuiteIsolationBoolFields =
        {
            ModCompatKeys.TOB_FIELD_POWER_ATTACKS,
            ModCompatKeys.TOB_FIELD_FEEDBACK_DODGE,
            ModCompatKeys.TOB_FIELD_FEEDBACK_PAUSE,
            ModCompatKeys.TOB_FIELD_FEEDBACK_HURT,
            ModCompatKeys.TOB_FIELD_FEEDBACK_KNOCKBACK
        };

        private static bool reflectionInitialized;
        private static bool tobActiveChecked;
        private static bool tobActiveCached;

        private static Type weaponFeaturesType;
        private static FieldInfo instanceField;
        private static PropertyInfo lastPowerProp;
        private static FieldInfo offHandRendererField;
        private static FieldInfo poleWeaponField;
        private static FieldInfo lineRendererField;
        private static FieldInfo standaloneSpecificWeaponField;
        private static PropertyInfo standaloneIsAttackingProp;

        private static Mod cachedTobMod;
        private static object cachedWfInstance;
        private static MonoBehaviour cachedOffHandRenderer;
        private static Func<bool> cachedIsAttackingGetter;
        private static Dictionary<string, bool> savedTobSuiteFlags;

        private static bool? testIsActiveOverride;
        private static bool? testPowerEnabledOverride;
        private static int? testPowerDamageModeOverride;
        private static float? testLastPowerOverride;

        /// <summary>Gets whether Tome of Battle's <c>onMissileHit</c>/<c>onSpellHit</c> events are subscribed.</summary>
        internal static bool AreMissileEventsSubscribed => TomeOfBattleCombatBridge.AreMissileEventsSubscribed;

        /// <summary>Returns <see langword="true"/> when Tome of Battle is enabled in <see cref="ModManager"/> (or overridden for self-tests).</summary>
        internal static bool IsTomeOfBattleActive()
        {
            if (testIsActiveOverride.HasValue)
                return testIsActiveOverride.Value;

            if (!tobActiveChecked)
            {
                tobActiveChecked = true;
                tobActiveCached = FindTomeOfBattleMod() != null;
            }
            return tobActiveCached;
        }

        /// <summary>Initializes Tome of Battle detection and subscribes to custom missile/spell impact callbacks.</summary>
        internal static void Initialize()
        {
            CustomSkillFrameworkMod.LogTrace("CustomTomeOfBattleCompat.Initialize: enter.");
            if (!IsTomeOfBattleActive())
            {
                CustomSkillFrameworkMod.LogTrace("CustomTomeOfBattleCompat.Initialize: early exit (Tome of Battle not active).");
                return;
            }

            EnsureReflectionInitialized();
            EnsureSubscribed();
            CustomSkillFrameworkMod.LogTrace("CustomTomeOfBattleCompat.Initialize: exit (TOB bridge active).");
        }

        /// <summary>Idempotently subscribes to Tome of Battle's <c>onMissileHit</c> and <c>onSpellHit</c> messages.</summary>
        internal static void EnsureSubscribed()
        {
            if (!IsTomeOfBattleActive())
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("CustomTomeOfBattleCompat.EnsureSubscribed: early exit (Tome of Battle not active).");
                return;
            }

            TomeOfBattleCombatBridge.EnsureSubscribed(FindTomeOfBattleMod());
        }

        /// <summary>Reads Tome of Battle's active <c>PowerAttacks</c>, <c>ImprovedArchery</c>, and <c>DualWielding</c> settings.</summary>
        internal static bool TryGetFeatureSettings(
            out bool powerAttacksEnabled,
            out int powerDamageMode,
            out int improvedArcheryMode,
            out bool dualWieldingEnabled)
        {
            powerAttacksEnabled = false;
            powerDamageMode = 0;
            improvedArcheryMode = 0;
            dualWieldingEnabled = false;

            if (testPowerEnabledOverride.HasValue || testPowerDamageModeOverride.HasValue)
            {
                powerAttacksEnabled = testPowerEnabledOverride ?? false;
                powerDamageMode = testPowerDamageModeOverride ?? 0;
                return true;
            }

            Mod tobMod = FindTomeOfBattleMod();
            if (tobMod == null || !ModCompatHelper.TryGetSettings(tobMod, out ModSettings settings))
                return false;

            ModCompatHelper.TryGetBool(settings, ModCompatKeys.TOB_SECTION_POWER_ATTACKS, ModCompatKeys.TOB_KEY_ENABLE, out powerAttacksEnabled);
            ModCompatHelper.TryGetInt(settings, ModCompatKeys.TOB_SECTION_POWER_ATTACKS, ModCompatKeys.TOB_KEY_DAMAGE, out powerDamageMode);
            ModCompatHelper.TryGetInt(settings, ModCompatKeys.TOB_SECTION_IMPROVED_ARCHERY, ModCompatKeys.TOB_KEY_MODE, out improvedArcheryMode);
            ModCompatHelper.TryGetBool(settings, ModCompatKeys.TOB_SECTION_DUAL_WIELDING, ModCompatKeys.TOB_KEY_ENABLE, out dualWieldingEnabled);
            return true;
        }

        /// <summary>Forwards scaled power-attack bonus calculation to <see cref="TomeOfBattleCombatBridge"/>.</summary>
        internal static int ApplyScaledPowerToCustomMaterialBonus(DaggerfallEntity attacker, int customMaterialBonus)
            => TomeOfBattleCombatBridge.ApplyScaledPowerToCustomMaterialBonus(attacker, customMaterialBonus);

        /// <summary>Forwards scaled power-attack multiplier query to <see cref="TomeOfBattleCombatBridge"/>.</summary>
        internal static bool TryGetScaledPowerMultiplier(DaggerfallEntity attacker, out float lastPower)
            => TomeOfBattleCombatBridge.TryGetScaledPowerMultiplier(attacker, out lastPower);

        /// <summary>Polls TOB's <c>OffHandRenderer.IsAttacking</c> state each frame via a zero-allocation delegate and dispatches swing edge events.</summary>
        internal static void TickOffHandAttackTracker()
        {
            if (!IsTomeOfBattleActive())
                return;

            MonoBehaviour renderer = ResolveOffHandRenderer();
            bool isAttackingNow = renderer != null &&
                                  renderer.enabled &&
                                  cachedIsAttackingGetter != null &&
                                  cachedIsAttackingGetter();

            TomeOfBattleCombatBridge.EvaluateOffHandAttackEdge(isAttackingNow);
        }

        /// <summary>Forwards off-hand edge evaluation to <see cref="TomeOfBattleCombatBridge"/>.</summary>
        internal static void EvaluateOffHandAttackEdge(bool isAttackingNow)
            => TomeOfBattleCombatBridge.EvaluateOffHandAttackEdge(isAttackingNow);

        /// <summary>Resets tracked off-hand attack edge state.</summary>
        internal static void ResetOffHandAttackTracker()
            => TomeOfBattleCombatBridge.ResetOffHandAttackTracker();

        /// <summary>Synchronizes TOB's pole weapon, trajectory shader, and off-hand standalone weapon atlas each frame.</summary>
        internal static void SyncOffHandWeaponVisuals()
        {
            if (!IsTomeOfBattleActive())
                return;

            object wfInstance = GetWeaponFeaturesInstance();
            if (wfInstance == null || offHandRendererField == null)
                return;

            TomeOfBattlePoleWeaponSeeder.EnsureSeeded(wfInstance, poleWeaponField);
            TomeOfBattleOffHandVisualSync.EnsureTrajectoryLineRendererShaderValid(wfInstance, lineRendererField);
            TomeOfBattleOffHandVisualSync.SyncOffHandRenderer(ResolveOffHandRenderer(), standaloneSpecificWeaponField);
        }

        /// <summary>Forwards TOB's <c>onMissileHit</c> callback to <see cref="TomeOfBattleCombatBridge"/>.</summary>
        internal static void HandleTobMissileHit(GameObject missileObject, DaggerfallUnityItem bowWeapon, GameObject hitObject, Vector3 hitPoint)
            => TomeOfBattleCombatBridge.HandleTobMissileHit(missileObject, bowWeapon, hitObject, hitPoint);

        /// <summary>Forwards TOB's <c>onSpellHit</c> callback to <see cref="TomeOfBattleCombatBridge"/>.</summary>
        internal static void HandleTobSpellHit(GameObject missileObject, EntityEffectBundle payload, GameObject hitObject, Vector3 hitPoint)
            => TomeOfBattleCombatBridge.HandleTobSpellHit(missileObject, payload, hitObject, hitPoint);

        /// <summary>Spawns the in-game QA test kit via <see cref="TomeOfBattleLiveTestKit"/>.</summary>
        internal static string SpawnLiveTestKit()
            => TomeOfBattleLiveTestKit.SpawnLiveTestKit();

        /// <summary>Installs deterministic self-test overrides for Suite 09 Section 9I.</summary>
        internal static void SetSelfTestOverrides(bool? isActive, bool? powerEnabled, int? powerDamageMode, float? lastPower)
        {
            testIsActiveOverride = isActive;
            testPowerEnabledOverride = powerEnabled;
            testPowerDamageModeOverride = powerDamageMode;
            testLastPowerOverride = lastPower;
        }
        /// <summary>Clears self-test overrides installed by <see cref="SetSelfTestOverrides"/>.</summary>
        internal static void ClearSelfTestOverrides()
        {
            testIsActiveOverride = null;
            testPowerEnabledOverride = null;
            testPowerDamageModeOverride = null;
            testLastPowerOverride = null;
        }

        /// <summary>
        /// Temporarily suspends TOB's uncharged <c>powerAttacks</c> scaling and enemy feedback coroutines
        /// during automated test suites so deterministic combat assertions are not perturbed.
        /// </summary>
        internal static void BeginTestSuiteIsolation()
        {
            if (!IsTomeOfBattleActive())
                return;
            object wfInstance = GetWeaponFeaturesInstance();
            if (wfInstance == null || weaponFeaturesType == null)
                return;
            savedTobSuiteFlags = new Dictionary<string, bool>(SuiteIsolationBoolFields.Length);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            for (int i = 0; i < SuiteIsolationBoolFields.Length; i++)
            {
                string fieldName = SuiteIsolationBoolFields[i];
                FieldInfo fi = weaponFeaturesType.GetField(fieldName, flags);
                if (fi != null && fi.FieldType == typeof(bool))
                {
                    savedTobSuiteFlags[fieldName] = (bool)fi.GetValue(wfInstance);
                    fi.SetValue(wfInstance, false);
                }
            }
            CustomSkillFrameworkMod.LogTrace("CustomTomeOfBattleCompat.BeginTestSuiteIsolation: suspended TOB powerAttacks and feedback coroutines.");
        }

        /// <summary>Restores Tome of Battle runtime flags saved by <see cref="BeginTestSuiteIsolation"/>.</summary>
        internal static void EndTestSuiteIsolation()
        {
            if (savedTobSuiteFlags == null)
                return;
            object wfInstance = GetWeaponFeaturesInstance();
            if (wfInstance != null && weaponFeaturesType != null)
            {
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                foreach (KeyValuePair<string, bool> kv in savedTobSuiteFlags)
                {
                    FieldInfo fi = weaponFeaturesType.GetField(kv.Key, flags);
                    if (fi != null && fi.FieldType == typeof(bool))
                        fi.SetValue(wfInstance, kv.Value);
                }
            }
            savedTobSuiteFlags = null;
            CustomSkillFrameworkMod.LogTrace("CustomTomeOfBattleCompat.EndTestSuiteIsolation: restored TOB runtime flags.");
        }

        /// <summary>Returns <see langword="true"/> when test suite isolation is suspending uncharged <c>LastPower</c> scaling.</summary>
        internal static bool IsSuiteIsolationBlockingPowerScaling()
            => savedTobSuiteFlags != null && !testLastPowerOverride.HasValue;

        /// <summary>Reads Tome of Battle's <c>WeaponFeatures.LastPower</c> multiplier (or active test override).</summary>
        internal static bool TryReadLastPower(out float lastPower)
        {
            if (testLastPowerOverride.HasValue)
            {
                lastPower = testLastPowerOverride.Value;
                return true;
            }
            lastPower = 1f;
            object wfInstance = GetWeaponFeaturesInstance();
            if (wfInstance == null || lastPowerProp == null)
                return false;
            if (lastPowerProp.GetValue(wfInstance, null) is float f)
            {
                lastPower = f;
                return true;
            }
            return false;
        }
        private static Mod FindTomeOfBattleMod()
        {
            if (cachedTobMod != null)
                return cachedTobMod;

            cachedTobMod = ModCompatHelper.FindEnabledMod(ModCompatKeys.GUID_TOME_OF_BATTLE, ModCompatKeys.MOD_TOME_OF_BATTLE);
            return cachedTobMod;
        }

        private static object GetWeaponFeaturesInstance()
        {
            EnsureReflectionInitialized();
            if (cachedWfInstance == null && instanceField != null)
                cachedWfInstance = instanceField.GetValue(null);
            return cachedWfInstance;
        }

        private static MonoBehaviour ResolveOffHandRenderer()
        {
            object wfInstance = GetWeaponFeaturesInstance();
            if (wfInstance == null || offHandRendererField == null)
                return null;

            if (cachedOffHandRenderer == null)
            {
                cachedOffHandRenderer = offHandRendererField.GetValue(wfInstance) as MonoBehaviour;
                MethodInfo getter = standaloneIsAttackingProp?.GetGetMethod(nonPublic: true);
                if (cachedOffHandRenderer != null && getter != null)
                    cachedIsAttackingGetter = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), cachedOffHandRenderer, getter);
            }
            return cachedOffHandRenderer;
        }

        private static void EnsureReflectionInitialized()
        {
            if (reflectionInitialized)
                return;
            reflectionInitialized = true;
            weaponFeaturesType = ModCompatHelper.FindLoadedType(ModCompatKeys.TOB_TYPE_WEAPON_FEATURES);
            if (weaponFeaturesType == null)
                return;
            instanceField = weaponFeaturesType.GetField(ModCompatKeys.TOB_FIELD_INSTANCE, BindingFlags.Public | BindingFlags.Static);
            lastPowerProp = weaponFeaturesType.GetProperty(ModCompatKeys.TOB_PROP_LAST_POWER, BindingFlags.Public | BindingFlags.Instance);
            offHandRendererField = weaponFeaturesType.GetField(ModCompatKeys.TOB_FIELD_OFF_HAND_RENDERER, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            poleWeaponField = weaponFeaturesType.GetField(ModCompatKeys.TOB_FIELD_POLE_WEAPON, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            lineRendererField = weaponFeaturesType.GetField(ModCompatKeys.TOB_FIELD_LINE_RENDERER, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            if (offHandRendererField != null)
            {
                Type standaloneType = offHandRendererField.FieldType;
                standaloneSpecificWeaponField = standaloneType.GetField(ModCompatKeys.TOB_FIELD_SPECIFIC_WEAPON, BindingFlags.Public | BindingFlags.Instance);
                standaloneIsAttackingProp = standaloneType.GetProperty(ModCompatKeys.TOB_PROP_IS_ATTACKING, BindingFlags.Public | BindingFlags.Instance);
            }
        }
    }
}
