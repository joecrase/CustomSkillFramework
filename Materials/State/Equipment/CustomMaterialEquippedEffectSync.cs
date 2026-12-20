using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;

namespace CustomSkillFramework
{
    /// <summary>
    /// Manages constant/equipped magic effect bundles (<see cref="CustomMaterialDefinition.EquippedEffects"/>)
    /// for unbroken equipped or wielded custom-material items on <see cref="PlayerEntity"/> and
    /// <see cref="EnemyEntity"/>, supporting all vanilla DFU <c>IEntityEffect</c> keys and future
    /// custom magic school effects.
    /// </summary>
    /// <seealso cref="CustomMaterialEquipmentTracker"/>
    /// <seealso cref="CustomMaterialEntityArmorSync"/>
    internal static class CustomMaterialEquippedEffectSync
    {
        private const string BUNDLE_NAME_PREFIX = "CSF_MatEquip_";

        private static readonly Dictionary<ulong, List<LiveEffectBundle>> activePlayerBundlesByItemUid =
            new Dictionary<ulong, List<LiveEffectBundle>>();

        private static readonly HashSet<string> activeNonStackingKeys =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Removes all tracked player equipped-material bundles and clears internal caches.
        /// </summary>
        public static void ClearCache(PlayerEntity overridePlayer = null)
        {
            PlayerEntity player = overridePlayer ?? GameManager.Instance?.PlayerEntity;
            EntityEffectManager effMgr = player?.EntityBehaviour?.GetComponent<EntityEffectManager>();
            if (effMgr != null && activePlayerBundlesByItemUid.Count > 0)
            {
                foreach (var kvp in activePlayerBundlesByItemUid)
                    RemoveBundleListFromManager(effMgr, kvp.Value);
                RefreshEntityEffectState(effMgr);
            }
            activePlayerBundlesByItemUid.Clear();
            activeNonStackingKeys.Clear();
        }

        /// <summary>
        /// Reconciles active equipped-material effect bundles against <paramref name="player"/>'s
        /// current unbroken equipped items, removing stale bundles and activating new ones.
        /// </summary>
        public static void SyncPlayerEquippedEffects(PlayerEntity player)
        {
            if (player == null || player.ItemEquipTable == null)
                return;

            EntityEffectManager effMgr = player.EntityBehaviour?.GetComponent<EntityEffectManager>();
            if (effMgr == null)
                return;

            DaggerfallUnityItem[] equipTable = player.ItemEquipTable.EquipTable;
            var currentEligibleItems = new Dictionary<ulong, (DaggerfallUnityItem item, CustomMaterialDefinition mat)>();

            if (equipTable != null && CustomMaterialRegistry.HasAnyMaterials)
            {
                for (int i = 0; i < equipTable.Length; i++)
                {
                    DaggerfallUnityItem item = equipTable[i];
                    if (item == null || item.UID == 0 || item.currentCondition <= 0 || currentEligibleItems.ContainsKey(item.UID))
                        continue;

                    CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
                    if (mat != null && mat.EquippedEffects != null && mat.EquippedEffects.Count > 0)
                        currentEligibleItems[item.UID] = (item, mat);
                }
            }

            bool anyChanged = false;
            var staleUids = new List<ulong>();
            foreach (var kvp in activePlayerBundlesByItemUid)
            {
                if (!currentEligibleItems.ContainsKey(kvp.Key))
                    staleUids.Add(kvp.Key);
            }

            for (int s = 0; s < staleUids.Count; s++)
            {
                ulong staleUid = staleUids[s];
                RemoveBundleListFromManager(effMgr, activePlayerBundlesByItemUid[staleUid]);
                activePlayerBundlesByItemUid.Remove(staleUid);
                anyChanged = true;
            }

            // Rebuild active non-stacking keys from currently retained items
            activeNonStackingKeys.Clear();
            foreach (var kvp in activePlayerBundlesByItemUid)
            {
                if (currentEligibleItems.TryGetValue(kvp.Key, out var retained))
                    RecordNonStackingKeys(retained.mat);
            }

            foreach (var kvp in currentEligibleItems)
            {
                if (activePlayerBundlesByItemUid.ContainsKey(kvp.Key))
                    continue;

                List<LiveEffectBundle> created = ActivateBundlesForItem(player, effMgr, kvp.Value.item, kvp.Value.mat);
                if (created != null && created.Count > 0)
                {
                    activePlayerBundlesByItemUid[kvp.Key] = created;
                    anyChanged = true;
                }
            }

            if (anyChanged)
                RefreshEntityEffectState(effMgr);
        }

        /// <summary>
        /// Applies equipped constant effects from unbroken custom-material gear onto an <see cref="EnemyEntity"/>.
        /// </summary>
        public static void ApplyEnemyEquippedEffects(EnemyEntity enemy)
        {
            if (enemy == null || enemy.ItemEquipTable == null || !CustomMaterialRegistry.HasAnyMaterials)
                return;

            EntityEffectManager effMgr = enemy.EntityBehaviour?.GetComponent<EntityEffectManager>();
            if (effMgr == null)
                return;

            effMgr.SendMessage("Start", SendMessageOptions.DontRequireReceiver);

            DaggerfallUnityItem[] equipTable = enemy.ItemEquipTable.EquipTable;
            if (equipTable == null)
                return;

            var enemySeenUids = new HashSet<ulong>();
            var enemyNonStackingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool anyAssigned = false;

            for (int i = 0; i < equipTable.Length; i++)
            {
                DaggerfallUnityItem item = equipTable[i];
                if (item == null || item.currentCondition <= 0 || (item.UID != 0 && !enemySeenUids.Add(item.UID)))
                    continue;

                CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
                if (mat == null || mat.EquippedEffects == null || mat.EquippedEffects.Count == 0)
                    continue;

                for (int e = 0; e < mat.EquippedEffects.Count; e++)
                {
                    CustomMaterialEquippedEffect entry = mat.EquippedEffects[e];
                    if (entry == null || string.IsNullOrWhiteSpace(entry.EffectKey))
                        continue;
                    if (entry.RequireWielded && !IsItemWieldedInHand(item))
                        continue;

                    string dedupeKey = $"{mat.MaterialId}:{entry.EffectKey}";
                    if (!entry.StackAcrossPieces && !enemyNonStackingKeys.Add(dedupeKey))
                        continue;

                    if (TryCreateAndAssignBundle(enemy, effMgr, mat.MaterialId, entry, out _))
                        anyAssigned = true;
                }
            }

            if (anyAssigned)
                RefreshEntityEffectState(effMgr);
        }

        private static List<LiveEffectBundle> ActivateBundlesForItem(
            PlayerEntity player,
            EntityEffectManager effMgr,
            DaggerfallUnityItem item,
            CustomMaterialDefinition mat)
        {
            var created = new List<LiveEffectBundle>(mat.EquippedEffects.Count);
            for (int i = 0; i < mat.EquippedEffects.Count; i++)
            {
                CustomMaterialEquippedEffect entry = mat.EquippedEffects[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.EffectKey))
                    continue;
                if (entry.RequireWielded && !IsItemWieldedInHand(item))
                    continue;

                string dedupeKey = $"{mat.MaterialId}:{entry.EffectKey}";
                if (!entry.StackAcrossPieces && !activeNonStackingKeys.Add(dedupeKey))
                    continue;

                if (TryCreateAndAssignBundle(player, effMgr, mat.MaterialId, entry, out LiveEffectBundle bundle) && bundle != null)
                    created.Add(bundle);
            }
            return created;
        }

        private static bool TryCreateAndAssignBundle(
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
                    return false;

                IEntityEffect template = broker.GetEffectTemplate(entry.EffectKey);
                if (template == null)
                {
                    Debug.LogWarning($"[CustomSkillFramework] EquippedEffects ignored: unknown DFU effect template '{entry.EffectKey}'.");
                    return false;
                }

                int duration = entry.Duration > 0 ? entry.Duration : 9999;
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
                    ChanceBase = 100,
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
        private static void RecordNonStackingKeys(CustomMaterialDefinition mat)
        {
            if (mat?.EquippedEffects == null)
                return;
            for (int i = 0; i < mat.EquippedEffects.Count; i++)
            {
                CustomMaterialEquippedEffect entry = mat.EquippedEffects[i];
                if (entry != null && !entry.StackAcrossPieces && !string.IsNullOrWhiteSpace(entry.EffectKey))
                    activeNonStackingKeys.Add($"{mat.MaterialId}:{entry.EffectKey}");
            }
        }
        private static bool IsItemWieldedInHand(DaggerfallUnityItem item)
        {
            return item != null && (item.EquipSlot == EquipSlots.RightHand || item.EquipSlot == EquipSlots.LeftHand);
        }
        private static void RemoveBundleListFromManager(EntityEffectManager effMgr, List<LiveEffectBundle> bundles)
        {
            if (effMgr == null || bundles == null)
                return;
            for (int i = 0; i < bundles.Count; i++)
            {
                if (bundles[i] != null)
                    effMgr.RemoveBundle(bundles[i]);
            }
        }
        private static void RefreshEntityEffectState(EntityEffectManager effMgr)
        {
            if (effMgr == null)
                return;

            effMgr.SendMessage(DfuReflectionKeys.MSG_ON_NEW_MAGIC_ROUND, SendMessageOptions.DontRequireReceiver);
            effMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS, SendMessageOptions.DontRequireReceiver);
            effMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
        }

    }
}