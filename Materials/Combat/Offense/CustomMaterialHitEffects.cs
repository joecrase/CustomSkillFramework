using System;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;


namespace CustomSkillFramework
{
    /// <summary>
    /// Evaluates custom material on-hit poison and touch-spell triggers during melee/ranged
    /// weapon strikes, captures per-hit roll telemetry for the Combat HUD, and tracks the last
    /// player-wielded custom material that struck each target for <c>OnMaterialKill</c> attribution.
    /// </summary>
    /// <seealso cref="CustomMaterialCombatHooks"/>
    /// <seealso cref="CombatAttackTelemetryStore"/>
    internal static class CustomMaterialHitEffects
    {
        private static string lastHitCustomMaterialId = null;
        private static int lastHitTargetInstanceId = 0;

        /// <summary>Gets or sets the display name of the poison rolled on the most recent custom material hit.</summary>
        internal static string lastRolledPoisonName { get; set; } = null;

        /// <summary>Gets or sets whether the poison chance roll succeeded on the most recent custom material hit.</summary>
        internal static bool lastRolledPoisonSucceeded { get; set; } = false;

        /// <summary>Gets or sets the DFU effect key rolled on the most recent custom material hit.</summary>
        internal static string lastRolledEffectName { get; set; } = null;

        /// <summary>Gets or sets whether the on-hit spell effect chance roll succeeded on the most recent custom material hit.</summary>
        internal static bool lastRolledEffectSucceeded { get; set; } = false;

        /// <summary>Gets the most recent custom material ID used by the player to strike an enemy.</summary>
        public static string LastHitCustomMaterialId => lastHitCustomMaterialId;

        /// <summary>
        /// Clears the per-hit poison and spell-effect roll telemetry fields before a new strike is evaluated.
        /// </summary>
        internal static void ResetLastRollState()
        {
            lastRolledPoisonName = null;
            lastRolledPoisonSucceeded = false;
            lastRolledEffectName = null;
            lastRolledEffectSucceeded = false;
        }

        /// <summary>
        /// Atomically consumes and returns the custom material ID that last struck
        /// <paramref name="enemyInstanceId"/> when attributing a lethal blow.
        /// </summary>
        /// <param name="enemyInstanceId">The <see cref="UnityEngine.Object.GetInstanceID"/> of the dying enemy.</param>
        /// <returns>The matching <see cref="CustomMaterialDefinition.MaterialId"/>, or <see langword="null"/> if none matched.</returns>
        public static string ConsumeKillingMaterialIdForEnemy(int enemyInstanceId)
        {
            if (lastHitTargetInstanceId == enemyInstanceId && !string.IsNullOrEmpty(lastHitCustomMaterialId))
            {
                string matId = lastHitCustomMaterialId;
                lastHitCustomMaterialId = null;
                lastHitTargetInstanceId = 0;
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"CustomMaterialHitEffects.ConsumeKillingMaterialIdForEnemy: consumed '{matId}' for enemyInstanceId={enemyInstanceId}.");
                return matId;
            }
            return null;
        }

        /// <summary>
        /// Rolls on-hit poison and spell-effect chances for <paramref name="weaponMat"/> on a
        /// confirmed physical hit against <paramref name="target"/>, and records player material-hit
        /// attribution and <c>OnMaterialHit</c> events.
        /// </summary>
        /// <param name="attacker">The attacking <see cref="DaggerfallEntity"/>.</param>
        /// <param name="target">The defending <see cref="DaggerfallEntity"/>.</param>
        /// <param name="weaponMat">The custom material definition on the striking weapon.</param>
        public static void HandleCustomMaterialWeaponHitEffects(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            CustomMaterialDefinition weaponMat)
        {
            ResetLastRollState();
            if (weaponMat == null)
                return;

            if (weaponMat.ApplyPoisonOnHit != Poisons.None && weaponMat.PoisonChance > 0)
            {
                lastRolledPoisonName = weaponMat.ApplyPoisonOnHit.ToString().Replace('_', ' ');
                lastRolledPoisonSucceeded = UnityEngine.Random.Range(1, 101) <= weaponMat.PoisonChance;
                if (lastRolledPoisonSucceeded)
                    FormulaHelper.InflictPoison(attacker, target, weaponMat.ApplyPoisonOnHit, weaponMat.BypassPoisonResistance);
            }

            if (!string.IsNullOrWhiteSpace(weaponMat.ApplyEffectOnHit) && weaponMat.EffectChance > 0)
            {
                lastRolledEffectName = weaponMat.ApplyEffectOnHit;
                lastRolledEffectSucceeded = UnityEngine.Random.Range(1, 101) <= weaponMat.EffectChance;
                if (lastRolledEffectSucceeded)
                    ApplyOnHitSpellEffect(attacker, target, weaponMat.ApplyEffectOnHit, weaponMat.EffectMagnitude, weaponMat.EffectDuration, bypassSavingThrows: true);
            }

            if (weaponMat.OnHitEffects != null && weaponMat.OnHitEffects.Count > 0)
                EvaluateMultiOnHitEffects(attacker, target, weaponMat.OnHitEffects);

            if (attacker == GameManager.Instance?.PlayerEntity)
            {
                if (target?.EntityBehaviour != null)
                {
                    lastHitCustomMaterialId = weaponMat.MaterialId;
                    lastHitTargetInstanceId = target.EntityBehaviour.GetInstanceID();
                }
                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_MATERIAL_HIT, 1);
                SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_MATERIAL_HIT}:{weaponMat.MaterialId}", 1);
            }

            if (CustomSkillFrameworkMod.VerboseLogging)
            {
                CustomSkillFrameworkMod.LogTrace(
                    $"CustomMaterialHitEffects.HandleCustomMaterialWeaponHitEffects: mat='{weaponMat.MaterialId}', poison='{lastRolledPoisonName ?? "none"}'({lastRolledPoisonSucceeded}), effect='{lastRolledEffectName ?? "none"}'({lastRolledEffectSucceeded}).");
            }
        }

        /// <summary>
        /// Evaluates each declarative <see cref="CustomMaterialOnHitEffect"/> entry independently on a
        /// confirmed physical hit and updates HUD roll telemetry when any entry triggers.
        /// </summary>
        private static void EvaluateMultiOnHitEffects(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            System.Collections.Generic.List<CustomMaterialOnHitEffect> entries)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                CustomMaterialOnHitEffect entry = entries[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.EffectKey) || entry.Chance <= 0)
                    continue;

                if (string.IsNullOrEmpty(lastRolledEffectName))
                    lastRolledEffectName = entry.EffectKey;

                bool triggered = UnityEngine.Random.Range(1, 101) <= entry.Chance;
                if (!triggered)
                    continue;

                lastRolledEffectName = entry.EffectKey;
                lastRolledEffectSucceeded = true;
                ApplyOnHitSpellEffect(attacker, target, entry.EffectKey, entry.Magnitude, entry.Duration, entry.BypassSavingThrows);
            }
        }

        /// <summary>
        /// Instantiates a single-entry <see cref="TargetTypes.ByTouch"/> magic spell bundle for
        /// <paramref name="effectKey"/> and assigns it directly to <paramref name="target"/>.
        /// </summary>
        private static void ApplyOnHitSpellEffect(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            string effectKey,
            int magnitude,
            int duration,
            bool bypassSavingThrows = true)
        {
            try
            {
                EntityEffectBroker broker = GameManager.Instance?.EntityEffectBroker;
                EntityEffectManager targetMgr = target?.EntityBehaviour?.GetComponent<EntityEffectManager>();
                if (broker == null || targetMgr == null)
                {
                    if (CustomSkillFrameworkMod.VerboseLogging)
                        CustomSkillFrameworkMod.LogTrace($"CustomMaterialHitEffects.ApplyOnHitSpellEffect: early exit (missing broker or target EntityEffectManager for '{effectKey}').");
                    return;
                }

                IEntityEffect template = broker.GetEffectTemplate(effectKey);
                if (template == null)
                {
                    Debug.LogWarning($"[CustomSkillFramework] ApplyEffectOnHit ignored: unknown DFU effect template '{effectKey}'.");
                    return;
                }
                var settings = new EffectSettings
                {
                    MagnitudeBaseMin = Mathf.Max(1, magnitude),
                    MagnitudeBaseMax = Mathf.Max(1, magnitude),
                    MagnitudePlusMin = 0,
                    MagnitudePlusMax = 0,
                    MagnitudePerLevel = 1,
                    DurationBase = Mathf.Max(1, duration),
                    DurationPlus = 0,
                    DurationPerLevel = 1,
                    ChanceBase = 100,
                    ChancePlus = 0,
                    ChancePerLevel = 1
                };
                var bundleSettings = new EffectBundleSettings
                {
                    Version = EntityEffectBroker.CurrentSpellVersion,
                    Name = effectKey,
                    BundleType = BundleTypes.Spell,
                    TargetType = TargetTypes.ByTouch,
                    ElementType = ElementTypes.Magic,
                    Effects = new EffectEntry[]
                    {
                        new EffectEntry(effectKey, settings)
                    }
                };
                var bundle = new EntityEffectBundle(bundleSettings, attacker?.EntityBehaviour);
                AssignBundleFlags flags = bypassSavingThrows
                    ? (AssignBundleFlags.BypassChance | AssignBundleFlags.BypassSavingThrows)
                    : AssignBundleFlags.BypassChance;
                targetMgr.AssignBundle(bundle, flags);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CustomSkillFramework] ApplyEffectOnHit '{effectKey}' failed: {ex.Message}");
            }
        }
    }
}
