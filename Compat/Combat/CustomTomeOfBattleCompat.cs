using System;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings;
using DaggerfallWorkshop;
using DaggerfallConnect.FallExe;
using System.Collections.Generic;

namespace CustomSkillFramework
{
    /// <summary>
    /// Compatibility bridge for RedRoryOTheGlen's <b>Tome of Battle</b>
    /// (<c>GUID: a166c215-0a5a-4582-8bf3-8be8df80d5e5</c>), synchronizing custom material power-attack
    /// bonus scaling, <c>WeaponFeaturesMissile</c> <see cref="EventTriggerKeys.ON_MISSILE_IMPACT"/>
    /// event forwarding, and dual-wield <c>FPSWeaponStandalone</c> custom material visuals.
    /// </summary>
    /// <seealso cref="MaterialWeaponCombatResolver"/>
    /// <seealso cref="CustomMaterialWeaponVisualHook"/>
    /// <seealso cref="CustomMaterialFpsWeaponAtlasHelper"/>
    internal static class CustomTomeOfBattleCompat
    {
        /// <summary>Power Attack damage mode 1 (<c>Random Range With Scaling</c>) in Tome of Battle.</summary>
        internal const int POWER_DAMAGE_MODE_SCALED = 1;

        /// <summary>Power Attack damage mode 2 (<c>Deterministic</c>) in Tome of Battle.</summary>
        internal const int POWER_DAMAGE_MODE_DETERMINISTIC = 2;

        private static bool reflectionInitialized;
        private static bool tobActiveChecked;
        private static bool tobActiveCached;
        private static bool missileEventsSubscribed;
        private static bool offHandCustomAtlasApplied;
        private static bool wasOffHandAttacking;
        private static bool trajectoryShaderChecked;

        private static Type weaponFeaturesType;
        private static FieldInfo instanceField;
        private static PropertyInfo lastPowerProp;
        private static FieldInfo offHandRendererField;
        private static FieldInfo poleWeaponField;
        private static FieldInfo lineRendererField;
        private static FieldInfo standaloneSpecificWeaponField;
        private static PropertyInfo standaloneIsAttackingProp;

        private static object cachedWfInstance;
        private static MonoBehaviour cachedOffHandRenderer;
        private static DaggerfallUnityItem lastPoleSourceWeapon;
        private static string lastPoleSourceMaterialId;
        private static bool lastPoleSourceEnchanted;

        private static bool? testIsActiveOverride;
        private static bool? testPowerEnabledOverride;
        private static int? testPowerDamageModeOverride;
        private static float? testLastPowerOverride;

        /// <summary>Gets whether Tome of Battle's <c>onMissileHit</c>/<c>onSpellHit</c> events are subscribed.</summary>
        internal static bool AreMissileEventsSubscribed => missileEventsSubscribed;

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
            if (missileEventsSubscribed || !IsTomeOfBattleActive() || ModManager.Instance == null)
                return;

            Mod tobMod = FindTomeOfBattleMod();
            if (tobMod == null)
                return;

            ModManager.Instance.SendModMessage(
                tobMod.Title,
                ModCompatKeys.TOB_MSG_ON_MISSILE_HIT,
                (Action<GameObject, DaggerfallUnityItem, GameObject, Vector3>)HandleTobMissileHit);
            ModManager.Instance.SendModMessage(
                tobMod.Title,
                ModCompatKeys.TOB_MSG_ON_SPELL_HIT,
                (Action<GameObject, EntityEffectBundle, GameObject, Vector3>)HandleTobSpellHit);

            missileEventsSubscribed = true;
            CustomSkillFrameworkMod.LogTrace("CustomTomeOfBattleCompat.EnsureSubscribed: subscribed to TOB onMissileHit and onSpellHit.");
        }

        /// <summary>
        /// Reads Tome of Battle's active <c>PowerAttacks</c>, <c>ImprovedArchery</c>, and <c>DualWielding</c> settings.
        /// </summary>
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

        /// <summary>
        /// Scales <paramref name="customMaterialBonus"/> by Tome of Battle's <c>LastPower</c> when
        /// <paramref name="attacker"/> is the player and Tome of Battle Power Attacks Mode 1
        /// (<c>Random Range With Scaling</c>) is active; returns <paramref name="customMaterialBonus"/> unchanged otherwise.
        /// </summary>
        internal static int ApplyScaledPowerToCustomMaterialBonus(DaggerfallEntity attacker, int customMaterialBonus)
        {
            if (customMaterialBonus == 0 || !TryGetScaledPowerMultiplier(attacker, out float lastPower))
                return customMaterialBonus;

            if (lastPower <= 0f)
                return 0;

            return Mathf.CeilToInt(customMaterialBonus * lastPower);
        }

        /// <summary>
        /// Outputs Tome of Battle's <c>LastPower</c> multiplier when <paramref name="attacker"/> is the player
        /// and Power Attacks Mode 1 (<c>Damage == 1</c>) is enabled.
        /// </summary>
        internal static bool TryGetScaledPowerMultiplier(DaggerfallEntity attacker, out float lastPower)
        {
            lastPower = 1f;
            if (!IsTomeOfBattleActive())
                return false;

            // During test suite isolation, TOB power attacks are suspended so LastPower is uncharged (0f)
            if (savedTobSuiteFlags != null && !testLastPowerOverride.HasValue)
                return false;

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null || attacker != player)
                return false;

            if (!TryGetFeatureSettings(out bool powerEnabled, out int powerDamageMode, out _, out _) ||
                !powerEnabled ||
                powerDamageMode != POWER_DAMAGE_MODE_SCALED)
            {
                return false;
            }

            return TryReadLastPower(out lastPower);
        }

        /// <summary>
        /// Polls Tome of Battle's <c>OffHandRenderer.IsAttacking</c> state each frame and dispatches
        /// <see cref="EventTriggerKeys.ON_WEAPON_ATTACK"/> on the rising edge of every off-hand dual-wield
        /// swing or 2H polearm follow-up haft strike.
        /// </summary>
        internal static void TickOffHandAttackTracker()
        {
            if (!IsTomeOfBattleActive())
                return;

            object wfInstance = GetWeaponFeaturesInstance();
            if (wfInstance == null || offHandRendererField == null || standaloneIsAttackingProp == null)
                return;

            if (cachedOffHandRenderer == null)
                cachedOffHandRenderer = offHandRendererField.GetValue(wfInstance) as MonoBehaviour;

            bool isAttackingNow = cachedOffHandRenderer != null &&
                                  cachedOffHandRenderer.enabled &&
                                  standaloneIsAttackingProp.GetValue(cachedOffHandRenderer, null) is bool b &&
                                  b;

            EvaluateOffHandAttackEdge(isAttackingNow);
        }

        /// <summary>
        /// Evaluates a rising-edge transition in off-hand attack state, firing
        /// <see cref="EventTriggerKeys.ON_WEAPON_ATTACK"/> once per swing.
        /// </summary>
        internal static void EvaluateOffHandAttackEdge(bool isAttackingNow)
        {
            if (isAttackingNow && !wasOffHandAttacking)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("CustomTomeOfBattleCompat.EvaluateOffHandAttackEdge: firing OnWeaponAttack for off-hand/polearm swing.");

                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_WEAPON_ATTACK, 1);
                CombatAttributionTracker.RecordAimedEnemyHit();
            }
            wasOffHandAttacking = isAttackingNow;
        }

        /// <summary>Resets tracked off-hand attack edge state (used on player reset or self-tests).</summary>
        internal static void ResetOffHandAttackTracker()
        {
            wasOffHandAttacking = false;
        }

        /// <summary>
        /// Synchronizes Tome of Battle's off-hand <c>FPSWeaponStandalone</c> renderer with any custom
        /// material equipped in the off-hand slot so dual-wielded custom weapons render with their
        /// custom metal dye and blade-only RGB tint.
        /// </summary>
        internal static void SyncOffHandWeaponVisuals()
        {
            if (!IsTomeOfBattleActive())
                return;

            object wfInstance = GetWeaponFeaturesInstance();
            if (wfInstance == null || offHandRendererField == null)
                return;

            // Pre-seed TOB's PoleWeapon when holding a custom-material 2H polearm/warhammer so
            // WeaponFeatures.GetPoleWeapon() never calls ItemBuilder.CreateWeapon(Staff, (WeaponMaterialTypes)>=10).
            EnsureCustomPoleWeaponSeeded(wfInstance);
            EnsureTrajectoryLineRendererShaderValid(wfInstance);

            if (cachedOffHandRenderer == null)
                cachedOffHandRenderer = offHandRendererField.GetValue(wfInstance) as MonoBehaviour;

            MonoBehaviour offHandRenderer = cachedOffHandRenderer;
            if (offHandRenderer == null || !offHandRenderer.enabled)
            {
                ResetOffHandRendererState(offHandRenderer);
                return;
            }

            DaggerfallUnityItem offHandWeapon = standaloneSpecificWeaponField?.GetValue(offHandRenderer) as DaggerfallUnityItem;
            CustomMaterialDefinition mat = offHandWeapon != null
                ? CustomMaterialRegistry.GetMaterialForItem(offHandWeapon)
                : null;

            if (mat == null)
            {
                ResetOffHandRendererState(offHandRenderer);
                return;
            }

            ApplyCustomVisualsToOffHandRenderer(offHandRenderer, offHandWeapon, mat);
        }

        /// <summary>Forwards Tome of Battle's <c>onMissileHit</c> callback into <see cref="EventTriggerKeys.ON_MISSILE_IMPACT"/>.</summary>
        internal static void HandleTobMissileHit(
            GameObject missileObject,
            DaggerfallUnityItem bowWeapon,
            GameObject hitObject,
            Vector3 hitPoint)
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("CustomTomeOfBattleCompat.HandleTobMissileHit: firing OnMissileImpact.");

            SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_MISSILE_IMPACT, 1);
        }

        /// <summary>
        /// Forwards Tome of Battle's <c>onSpellHit</c> callback into <see cref="EventTriggerKeys.ON_MISSILE_IMPACT"/>
        /// when the player is the spell's caster.
        /// </summary>
        internal static void HandleTobSpellHit(
            GameObject missileObject,
            EntityEffectBundle payload,
            GameObject hitObject,
            Vector3 hitPoint)
        {
            DaggerfallEntityBehaviour playerBeh = GameManager.Instance?.PlayerEntityBehaviour;
            if (playerBeh == null || payload?.CasterEntityBehaviour != playerBeh)
                return;
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("CustomTomeOfBattleCompat.HandleTobSpellHit: firing OnMissileImpact for player spell.");
            SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_MISSILE_IMPACT, 1);
        }

        /// <summary>Installs deterministic self-test overrides for Suite 09 Section 9I.</summary>
        internal static void SetSelfTestOverrides(
            bool? isActive,
            bool? powerEnabled,
            int? powerDamageMode,
            float? lastPower)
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

        private static readonly string[] SuiteIsolationBoolFields =
        {
            "powerAttacks",
            "feedbackDodge",
            "feedbackPause",
            "feedbackHurt",
            "feedbackKnockback"
        };

        private static Dictionary<string, bool> savedTobSuiteFlags;

        /// <summary>
        /// Temporarily suspends Tome of Battle's uncharged <c>powerAttacks</c> formula scaling and
        /// async enemy dodge/pause/knockback coroutines during automated test suite execution so
        /// live combat suites (<c>Suites 11–13</c>) run deterministically without coroutines outliving
        /// destroyed test enemy prefabs.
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
        }
        private static Mod FindTomeOfBattleMod()
        {
            return ModCompatHelper.FindEnabledMod(
            ModCompatKeys.GUID_TOME_OF_BATTLE,
            ModCompatKeys.MOD_TOME_OF_BATTLE);
        }
        private static bool TryReadLastPower(out float lastPower)
        {
            if (testLastPowerOverride.HasValue)
            {
                lastPower = testLastPowerOverride.Value;
                return true;
            }
            lastPower = 1f;
            EnsureReflectionInitialized();
            object wfInstance = instanceField?.GetValue(null);
            if (wfInstance == null || lastPowerProp == null)
                return false;
            object rawVal = lastPowerProp.GetValue(wfInstance, null);
            if (rawVal is float f)
            {
                lastPower = f;
                return true;
            }
            return false;
        }
        private static void ApplyCustomVisualsToOffHandRenderer(
            MonoBehaviour offHandRenderer,
            DaggerfallUnityItem offHandWeapon,
            CustomMaterialDefinition mat)
        {
            // Leave OffHandRenderer.currentMetalType untouched so WeaponFeatures.LateUpdate() does not
            // see a mismatch against ItemHelper.ConvertItemMaterialToAPIMetalType(offHandWeapon) and
            // rebuild a 2048x2048 atlas every frame; swap OffHandRenderer.weaponAtlas directly instead.
            string effectiveTintHex = !string.IsNullOrWhiteSpace(mat.WeaponTintColor)
                ? mat.WeaponTintColor
                : mat.MetalTintColor;

            if (CustomMaterialWeaponVisualHook.TryResolveWeaponTintColor(effectiveTintHex, out Color parsedTint) &&
                CustomMaterialFpsWeaponAtlasHelper.TryApplyBladeOnlyTintToStandaloneRenderer(offHandRenderer, offHandWeapon, mat, parsedTint))
            {
                offHandCustomAtlasApplied = true;
            }
            else if (offHandCustomAtlasApplied)
            {
                CustomMaterialFpsWeaponAtlasHelper.ClearStandaloneRendererAtlas(offHandRenderer);
                offHandCustomAtlasApplied = false;
            }
        }

        private static void ResetOffHandRendererState(MonoBehaviour offHandRenderer)
        {
            if (!offHandCustomAtlasApplied)
                return;

            CustomMaterialFpsWeaponAtlasHelper.ClearStandaloneRendererAtlas(offHandRenderer);
            offHandCustomAtlasApplied = false;
        }
        private static object GetWeaponFeaturesInstance()
        {
            EnsureReflectionInitialized();
            if (cachedWfInstance == null && instanceField != null)
                cachedWfInstance = instanceField.GetValue(null);
            return cachedWfInstance;
        }

        private static void EnsureCustomPoleWeaponSeeded(object wfInstance)
        {
            if (poleWeaponField == null)
                return;

            DaggerfallUnityItem mainWeapon = GameManager.Instance?.WeaponManager?.ScreenWeapon?.SpecificWeapon;
            if (mainWeapon == null)
            {
                lastPoleSourceWeapon = null;
                lastPoleSourceMaterialId = null;
                return;
            }

            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(mainWeapon);
            if (mat == null)
            {
                lastPoleSourceWeapon = null;
                lastPoleSourceMaterialId = null;
                return;
            }

            if (ReferenceEquals(lastPoleSourceWeapon, mainWeapon) &&
                string.Equals(lastPoleSourceMaterialId, mat.MaterialId, StringComparison.OrdinalIgnoreCase) &&
                lastPoleSourceEnchanted == mainWeapon.IsEnchanted &&
                poleWeaponField.GetValue(wfInstance) != null)
            {
                return;
            }

            DaggerfallUnityItem staff = ItemBuilder.CreateWeapon(Weapons.Staff, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(staff, mat.MaterialId);
            if (mainWeapon.IsEnchanted)
            {
                EnchantmentSettings[] combined = mainWeapon.GetCombinedEnchantmentSettings();
                if (combined != null && combined.Length > 0)
                {
                    var strikes = new System.Collections.Generic.List<EnchantmentSettings>();
                    for (int i = 0; i < combined.Length; i++)
                    {
                        if (combined[i].ClassicType == EnchantmentTypes.CastWhenStrikes ||
                            combined[i].EffectKey == EnchantmentTypes.CastWhenStrikes.ToString())
                        {
                            strikes.Add(combined[i]);
                        }
                    }
                    if (strikes.Count > 0)
                        staff.SetEnchantments(strikes.ToArray());
                }
            }

            poleWeaponField.SetValue(wfInstance, staff);
            lastPoleSourceWeapon = mainWeapon;
            lastPoleSourceMaterialId = mat.MaterialId;
            lastPoleSourceEnchanted = mainWeapon.IsEnchanted;
        }

        /// <summary>
        /// Registers two high-visibility Tome of Battle test custom materials (with obvious on-hit
        /// spell/poison effects and distinct blade tints) and spawns a 2H Warhammer, dual-wield
        /// Broadsword + Dagger, Claymore, Long Bow, and 100 Arrows into the player's inventory.
        /// </summary>
        internal static string SpawnLiveTestKit()
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return "No active PlayerEntity found.";

            const string crimsonId = "CSF.LiveTest.TobCrimson";
            const string azureId = "CSF.LiveTest.TobAzure";

            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = crimsonId,
                DisplayName = "Infernal Crimson",
                TooltipDescription = "Blazing crimson alloy that unleashes an immediate touch spell burst and venom on hit.",
                EquivalentTier = WeaponMaterialTypes.Ebony,
                VisualMetalType = MetalTypes.Silver,
                MetalTintColor = "#E02424",
                WeaponTintColor = "#E02424",
                DamageModifier = 6,
                ToHitModifier = 15,
                ApplyEffectOnHit = "Damage-Health",
                EffectChance = 100,
                EffectMagnitude = 12,
                EffectDuration = 1,
                ApplyPoisonOnHit = Poisons.Nux_Vomica,
                PoisonChance = 100,
                BypassPoisonResistance = true
            });

            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = azureId,
                DisplayName = "Tempest Azure",
                TooltipDescription = "Crackling azure off-hand alloy that paralyzes foes on hit.",
                EquivalentTier = WeaponMaterialTypes.Ebony,
                VisualMetalType = MetalTypes.Mithril,
                MetalTintColor = "#2488E0",
                WeaponTintColor = "#2488E0",
                DamageModifier = 4,
                ToHitModifier = 20,
                ApplyEffectOnHit = "Paralyze",
                EffectChance = 100,
                EffectMagnitude = 1,
                EffectDuration = 2
            });

            SpawnKitWeapon(player, Weapons.Warhammer, crimsonId);
            SpawnKitWeapon(player, Weapons.Broadsword, crimsonId);
            SpawnKitWeapon(player, Weapons.Dagger, azureId);
            SpawnKitWeapon(player, Weapons.Claymore, crimsonId);
            SpawnKitWeapon(player, Weapons.Long_Bow, crimsonId);

            DaggerfallUnityItem arrows = ItemBuilder.CreateWeapon(Weapons.Arrow, WeaponMaterialTypes.Iron);
            arrows.stackCount = 100;
            player.Items.AddItem(arrows);

            bool drawbackOn = DaggerfallUnity.Settings != null && DaggerfallUnity.Settings.BowDrawback;
            return $"Spawned TOB test kit (Infernal Crimson Warhammer/Broadsword/Claymore/Long Bow + Tempest Azure Dagger + 100 Arrows). Note: TOB trajectory requires DFU BowDrawback={drawbackOn} (must be ON) + TOB ShowTrajectory=ON + Gravity>0.";
        }

        private static void SpawnKitWeapon(PlayerEntity player, Weapons weaponType, string materialId)
        {
            DaggerfallUnityItem item = ItemBuilder.CreateWeapon(weaponType, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(item, materialId);
            player.Items.AddItem(item);
        }

        private static void EnsureTrajectoryLineRendererShaderValid(object wfInstance)
        {
            if (trajectoryShaderChecked || lineRendererField == null)
                return;

            var lr = lineRendererField.GetValue(wfInstance) as LineRenderer;
            if (lr == null)
                return;

            trajectoryShaderChecked = true;
            Material mat = lr.sharedMaterial;
            if (mat == null || mat.shader == null || mat.shader.name == "Hidden/InternalErrorShader")
            {
                Shader fallbackShader = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
                if (fallbackShader != null)
                {
                    lr.material = new Material(fallbackShader);
                    lr.startColor = new Color(1f, 0.85f, 0.25f, 0.35f);
                    lr.endColor = new Color(1f, 0.35f, 0.15f, 1f);
                }
            }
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
