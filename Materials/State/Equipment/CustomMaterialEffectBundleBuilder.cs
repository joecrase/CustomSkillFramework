using System;
using System.Reflection;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;

namespace CustomSkillFramework
{
    /// <summary>
    /// Constructs and assigns <see cref="BundleTypes.HeldMagicItem"/> effect bundles onto
    /// <see cref="EntityEffectManager"/> for <see cref="CustomMaterialDefinition.EquippedEffects"/>,
    /// checks hand-wielded equip slots, and refreshes DFU constant effect / stat modifiers.
    /// </summary>
    /// <seealso cref="CustomMaterialEquippedEffectSync"/>
    internal static class CustomMaterialEffectBundleBuilder
    {
        private const string BUNDLE_NAME_PREFIX = "CSF_MatEquip_";
        private const int DEFAULT_INFINITE_DURATION_ROUNDS = 9999;
        private const int GUARANTEED_EFFECT_CHANCE = 100;

        private static readonly MethodInfo doConstantEffectsMethod =
            typeof(EntityEffectManager).GetMethod(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS, BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly MethodInfo updateEntityModsMethod =
            typeof(EntityEffectManager).GetMethod(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>
        /// Instantiates a <see cref="BundleTypes.HeldMagicItem"/> <see cref="EntityEffectBundle"/> for
        /// <paramref name="entry"/> and assigns it onto <paramref name="targetMgr"/> bypassing chance
        /// and saving throws.
        /// </summary>
        /// <param name="target">Entity receiving the constant equipped effect.</param>
        /// <param name="targetMgr">Target entity's <see cref="EntityEffectManager"/>.</param>
        /// <param name="materialId">Owning custom material identifier for bundle naming and logs.</param>
        /// <param name="entry">Equipped effect definition entry.</param>
        /// <param name="liveBundle">Outputs the newly registered <see cref="LiveEffectBundle"/>, if found.</param>
        /// <returns><see langword="true"/> if the bundle was assigned cleanly; otherwise <see langword="false"/>.</returns>
        internal static bool TryCreateAndAssignBundle(
            DaggerfallEntity target,
            EntityEffectManager targetMgr,
            string materialId,
            CustomMaterialEquippedEffect entry,
            out LiveEffectBundle liveBundle)
        {
            liveBundle = null;
            try
            {
                EntityEffectBroker broker = GameManager.Instance?.EntityEffectBroker;
                if (broker == null || targetMgr == null)
                {
                    if (CustomSkillFrameworkMod.VerboseLogging)
                        CustomSkillFrameworkMod.LogTrace("CustomMaterialEffectBundleBuilder.TryCreateAndAssignBundle: early exit (broker or targetMgr is null).");
                    return false;
                }

                IEntityEffect template = broker.GetEffectTemplate(entry.EffectKey);
                if (template == null)
                {
                    Debug.LogWarning($"[CustomSkillFramework] EquippedEffects ignored: unknown DFU effect template '{entry.EffectKey}'.");
                    return false;
                }

                int duration = entry.Duration > 0 ? entry.Duration : DEFAULT_INFINITE_DURATION_ROUNDS;
                var settings = new EffectSettings
                {
                    MagnitudeBaseMin = Mathf.Max(1, entry.Magnitude),
                    MagnitudeBaseMax = Mathf.Max(1, entry.Magnitude),
                    MagnitudePlusMin = 0,
                    MagnitudePlusMax = 0,
                    MagnitudePerLevel = 1,
                    DurationBase = duration,
                    DurationPlus = 0,
                    DurationPerLevel = 1,
                    ChanceBase = GUARANTEED_EFFECT_CHANCE,
                    ChancePlus = 0,
                    ChancePerLevel = 1
                };
                var bundleSettings = new EffectBundleSettings
                {
                    Version = EntityEffectBroker.CurrentSpellVersion,
                    Name = $"{BUNDLE_NAME_PREFIX}{materialId}_{entry.EffectKey}",
                    BundleType = BundleTypes.HeldMagicItem,
                    TargetType = TargetTypes.CasterOnly,
                    ElementType = ElementTypes.Magic,
                    Effects = new EffectEntry[]
                    {
                        new EffectEntry(entry.EffectKey, settings)
                    }
                };
                var bundle = new EntityEffectBundle(bundleSettings, target?.EntityBehaviour);
                int countBefore = targetMgr.EffectBundles != null ? targetMgr.EffectBundles.Length : 0;
                targetMgr.AssignBundle(bundle, AssignBundleFlags.BypassChance | AssignBundleFlags.BypassSavingThrows);
                LiveEffectBundle[] afterBundles = targetMgr.EffectBundles;
                if (afterBundles != null && afterBundles.Length > countBefore)
                    liveBundle = afterBundles[afterBundles.Length - 1];
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CustomSkillFramework] EquippedEffects '{entry.EffectKey}' failed for '{materialId}': {ex.Message}");
                liveBundle = null;
                return false;
            }
        }

        /// <summary>
        /// Returns <see langword="true"/> when <paramref name="item"/> is currently equipped in
        /// <see cref="EquipSlots.RightHand"/> or <see cref="EquipSlots.LeftHand"/>.
        /// </summary>
        internal static bool IsItemWieldedInHand(DaggerfallUnityItem item)
        {
            return item != null && (item.EquipSlot == EquipSlots.RightHand || item.EquipSlot == EquipSlots.LeftHand);
        }

        /// <summary>
        /// Forces <paramref name="effMgr"/> to re-evaluate constant effects and recompute entity stat/skill modifiers.
        /// </summary>
        internal static void RefreshEntityEffectState(EntityEffectManager effMgr)
        {
            if (effMgr == null)
                return;

            effMgr.SendMessage(DfuReflectionKeys.MSG_ON_NEW_MAGIC_ROUND, SendMessageOptions.DontRequireReceiver);
            if (doConstantEffectsMethod != null)
                doConstantEffectsMethod.Invoke(effMgr, null);
            else
                effMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS, SendMessageOptions.DontRequireReceiver);

            if (updateEntityModsMethod != null)
                updateEntityModsMethod.Invoke(effMgr, null);
            else
                effMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
        }
    }
}
