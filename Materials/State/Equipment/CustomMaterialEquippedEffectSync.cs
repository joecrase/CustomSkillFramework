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
    /// Reconciles constant/equipped magic effect bundles (<see cref="CustomMaterialDefinition.EquippedEffects"/>)
    /// for unbroken equipped or wielded custom-material items on <see cref="PlayerEntity"/> and
    /// <see cref="EnemyEntity"/>, delegating bundle construction and state refreshes to
    /// <see cref="CustomMaterialEffectBundleBuilder"/>.
    /// </summary>
    /// <seealso cref="CustomMaterialEffectBundleBuilder"/>
    /// <seealso cref="CustomMaterialEquipmentTracker"/>
    /// <seealso cref="CustomMaterialEntityArmorSync"/>
    internal static class CustomMaterialEquippedEffectSync
    {
        private const string FIELD_ENTITY_BEHAVIOUR = "entityBehaviour";
        private const string METHOD_ENTITY_EFFECT_START = "Start";
        private const int HASH_MULTIPLIER = 397;

        private static readonly System.Reflection.FieldInfo entityBehaviourField =
            typeof(EntityEffectManager).GetField(FIELD_ENTITY_BEHAVIOUR, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        private static readonly System.Reflection.MethodInfo entityEffectStartMethod =
            typeof(EntityEffectManager).GetMethod(METHOD_ENTITY_EFFECT_START, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);

        private struct EquippedEffectSlotKey : IEquatable<EquippedEffectSlotKey>
        {
            public ulong ItemUid;
            public int EffectIndex;

            public bool Equals(EquippedEffectSlotKey other) => ItemUid == other.ItemUid && EffectIndex == other.EffectIndex;
            public override bool Equals(object obj) => obj is EquippedEffectSlotKey other && Equals(other);
            public override int GetHashCode() => (ItemUid.GetHashCode() * HASH_MULTIPLIER) ^ EffectIndex;
        }

        private static readonly Dictionary<EquippedEffectSlotKey, LiveEffectBundle> activePlayerBundlesByEffectSlot =
            new Dictionary<EquippedEffectSlotKey, LiveEffectBundle>();

        private static readonly HashSet<string> activeNonStackingKeys =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Removes all tracked player equipped-material bundles and clears internal caches.
        /// </summary>
        /// <param name="overridePlayer">Optional explicit <see cref="PlayerEntity"/> target.</param>
        public static void ClearCache(PlayerEntity overridePlayer = null)
        {
            PlayerEntity player = overridePlayer ?? GameManager.Instance?.PlayerEntity;
            EntityEffectManager effMgr = player?.EntityBehaviour?.GetComponent<EntityEffectManager>();
            int removedCount = activePlayerBundlesByEffectSlot.Count;
            if (effMgr != null && removedCount > 0)
            {
                foreach (var kvp in activePlayerBundlesByEffectSlot)
                {
                    if (kvp.Value != null)
                        effMgr.RemoveBundle(kvp.Value);
                }
                CustomMaterialEffectBundleBuilder.RefreshEntityEffectState(effMgr);
            }
            activePlayerBundlesByEffectSlot.Clear();
            activeNonStackingKeys.Clear();

            if (CustomSkillFrameworkMod.VerboseLogging && removedCount > 0)
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialEquippedEffectSync.ClearCache: removed {removedCount} active bundle(s).");
        }

        /// <summary>
        /// Reconciles active equipped-material effect bundles against <paramref name="player"/>'s
        /// current unbroken equipped items, removing stale bundles and activating new ones.
        /// </summary>
        /// <param name="player">Active player entity.</param>
        public static void SyncPlayerEquippedEffects(PlayerEntity player)
        {
            if (player == null || player.ItemEquipTable == null)
                return;

            EntityEffectManager effMgr = player.EntityBehaviour?.GetComponent<EntityEffectManager>();
            if (effMgr == null)
                return;

            var currentEligibleItems = CollectEligibleEquippedItems(player.ItemEquipTable.EquipTable);
            bool removedAny = RemoveStalePlayerBundles(effMgr, currentEligibleItems);
            RebuildActiveNonStackingKeys(currentEligibleItems);
            bool addedAny = ActivateMissingPlayerBundles(player, effMgr, currentEligibleItems);

            if (removedAny || addedAny)
            {
                CustomMaterialEffectBundleBuilder.RefreshEntityEffectState(effMgr);
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"CustomMaterialEquippedEffectSync.SyncPlayerEquippedEffects: reconciled bundles (activeCount={activePlayerBundlesByEffectSlot.Count}).");
            }
        }

        private static Dictionary<ulong, (DaggerfallUnityItem item, CustomMaterialDefinition mat)> CollectEligibleEquippedItems(
            DaggerfallUnityItem[] equipTable)
        {
            var eligible = new Dictionary<ulong, (DaggerfallUnityItem item, CustomMaterialDefinition mat)>();
            if (equipTable == null || !CustomMaterialRegistry.HasAnyMaterials)
                return eligible;

            for (int i = 0; i < equipTable.Length; i++)
            {
                DaggerfallUnityItem item = equipTable[i];
                if (item == null || item.UID == 0 || item.currentCondition <= 0 || eligible.ContainsKey(item.UID))
                    continue;

                CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
                if (mat != null && mat.EquippedEffects != null && mat.EquippedEffects.Count > 0)
                    eligible[item.UID] = (item, mat);
            }
            return eligible;
        }

        private static bool RemoveStalePlayerBundles(
            EntityEffectManager effMgr,
            Dictionary<ulong, (DaggerfallUnityItem item, CustomMaterialDefinition mat)> currentEligibleItems)
        {
            var staleSlots = new List<EquippedEffectSlotKey>();
            foreach (var kvp in activePlayerBundlesByEffectSlot)
            {
                if (!IsEquippedEffectSlotStillValid(kvp.Key, currentEligibleItems))
                    staleSlots.Add(kvp.Key);
            }

            if (staleSlots.Count == 0)
                return false;

            for (int s = 0; s < staleSlots.Count; s++)
            {
                EquippedEffectSlotKey staleKey = staleSlots[s];
                if (activePlayerBundlesByEffectSlot.TryGetValue(staleKey, out LiveEffectBundle staleBundle) && staleBundle != null)
                    effMgr.RemoveBundle(staleBundle);
                activePlayerBundlesByEffectSlot.Remove(staleKey);
            }
            return true;
        }

        private static void RebuildActiveNonStackingKeys(
            Dictionary<ulong, (DaggerfallUnityItem item, CustomMaterialDefinition mat)> currentEligibleItems)
        {
            activeNonStackingKeys.Clear();
            foreach (var kvp in activePlayerBundlesByEffectSlot)
            {
                if (!currentEligibleItems.TryGetValue(kvp.Key.ItemUid, out var retained))
                    continue;
                if (kvp.Key.EffectIndex < 0 || kvp.Key.EffectIndex >= retained.mat.EquippedEffects.Count)
                    continue;

                CustomMaterialEquippedEffect activeEntry = retained.mat.EquippedEffects[kvp.Key.EffectIndex];
                if (activeEntry != null && !activeEntry.StackAcrossPieces && !string.IsNullOrWhiteSpace(activeEntry.EffectKey))
                    activeNonStackingKeys.Add($"{retained.mat.MaterialId}:{activeEntry.EffectKey}");
            }
        }

        private static bool ActivateMissingPlayerBundles(
            PlayerEntity player,
            EntityEffectManager effMgr,
            Dictionary<ulong, (DaggerfallUnityItem item, CustomMaterialDefinition mat)> currentEligibleItems)
        {
            bool anyAdded = false;
            foreach (var kvp in currentEligibleItems)
            {
                if (ActivateMissingItemBundles(player, effMgr, kvp.Key, kvp.Value.item, kvp.Value.mat))
                    anyAdded = true;
            }
            return anyAdded;
        }

        private static bool ActivateMissingItemBundles(
            PlayerEntity player,
            EntityEffectManager effMgr,
            ulong itemUid,
            DaggerfallUnityItem item,
            CustomMaterialDefinition mat)
        {
            bool anyAdded = false;
            for (int e = 0; e < mat.EquippedEffects.Count; e++)
            {
                CustomMaterialEquippedEffect entry = mat.EquippedEffects[e];
                if (entry == null || string.IsNullOrWhiteSpace(entry.EffectKey))
                    continue;
                if (entry.RequireWielded && !CustomMaterialEffectBundleBuilder.IsItemWieldedInHand(item))
                    continue;

                var slotKey = new EquippedEffectSlotKey { ItemUid = itemUid, EffectIndex = e };
                if (activePlayerBundlesByEffectSlot.ContainsKey(slotKey))
                    continue;

                string dedupeKey = $"{mat.MaterialId}:{entry.EffectKey}";
                if (!entry.StackAcrossPieces && !activeNonStackingKeys.Add(dedupeKey))
                    continue;

                if (CustomMaterialEffectBundleBuilder.TryCreateAndAssignBundle(player, effMgr, mat.MaterialId, entry, out LiveEffectBundle bundle) && bundle != null)
                {
                    activePlayerBundlesByEffectSlot[slotKey] = bundle;
                    anyAdded = true;
                }
            }
            return anyAdded;
        }

        private static bool IsEquippedEffectSlotStillValid(
            EquippedEffectSlotKey slotKey,
            Dictionary<ulong, (DaggerfallUnityItem item, CustomMaterialDefinition mat)> currentEligibleItems)
        {
            if (!currentEligibleItems.TryGetValue(slotKey.ItemUid, out var entryPair))
                return false;
            if (slotKey.EffectIndex < 0 || slotKey.EffectIndex >= entryPair.mat.EquippedEffects.Count)
                return false;

            CustomMaterialEquippedEffect entry = entryPair.mat.EquippedEffects[slotKey.EffectIndex];
            if (entry == null || string.IsNullOrWhiteSpace(entry.EffectKey))
                return false;
            if (entry.RequireWielded && !CustomMaterialEffectBundleBuilder.IsItemWieldedInHand(entryPair.item))
                return false;

            return true;
        }

        /// <summary>
        /// Applies equipped constant effects from unbroken custom-material gear onto an <see cref="EnemyEntity"/>.
        /// </summary>
        /// <param name="enemy">Target enemy entity.</param>
        public static void ApplyEnemyEquippedEffects(EnemyEntity enemy)
        {
            if (enemy == null || enemy.ItemEquipTable == null || !CustomMaterialRegistry.HasAnyMaterials)
                return;

            EntityEffectManager effMgr = enemy.EntityBehaviour?.GetComponent<EntityEffectManager>();
            if (effMgr == null)
                return;

            EnsureEnemyEffectManagerInitialized(enemy, effMgr);

            DaggerfallUnityItem[] equipTable = enemy.ItemEquipTable.EquipTable;
            if (equipTable == null)
                return;

            var enemySeenUids = new HashSet<ulong>();
            var enemyNonStackingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool anyAssigned = false;

            for (int i = 0; i < equipTable.Length; i++)
            {
                DaggerfallUnityItem item = equipTable[i];
                if (TryGetEligibleEnemyItemMaterial(item, enemySeenUids, out CustomMaterialDefinition mat) &&
                    ApplySingleEnemyItemEffects(enemy, effMgr, item, mat, enemyNonStackingKeys))
                {
                    anyAssigned = true;
                }
            }

            if (anyAssigned)
            {
                CustomMaterialEffectBundleBuilder.RefreshEntityEffectState(effMgr);
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"CustomMaterialEquippedEffectSync.ApplyEnemyEquippedEffects: applied equipped effects on '{enemy.Name}'.");
            }
        }

        private static bool TryGetEligibleEnemyItemMaterial(
            DaggerfallUnityItem item,
            HashSet<ulong> seenUids,
            out CustomMaterialDefinition mat)
        {
            mat = null;
            if (item == null || item.currentCondition <= 0)
                return false;
            if (item.UID != 0 && !seenUids.Add(item.UID))
                return false;

            mat = CustomMaterialRegistry.GetMaterialForItem(item);
            return mat != null && mat.EquippedEffects != null && mat.EquippedEffects.Count > 0;
        }

        /// <summary>
        /// Ensures <paramref name="effMgr"/> has its peered <see cref="DaggerfallEntityBehaviour"/> wired up
        /// and invokes <see cref="EntityEffectManager"/>'s own <c>Start</c> method directly via reflection
        /// without calling <c>GameObject.SendMessage("Start")</c>, which would broadcast <c>Start</c> to
        /// unrelated sibling components on the enemy (such as <c>Blood N' Dirt</c>'s <c>BloodOverlay</c>).
        /// </summary>
        /// <param name="enemy">The target <see cref="EnemyEntity"/>.</param>
        /// <param name="effMgr">The <see cref="EntityEffectManager"/> attached to <paramref name="enemy"/>.</param>
        private static void EnsureEnemyEffectManagerInitialized(EnemyEntity enemy, EntityEffectManager effMgr)
        {
            if (enemy == null || effMgr == null)
                return;

            if (enemy.EntityBehaviour != null &&
                entityBehaviourField != null &&
                entityBehaviourField.GetValue(effMgr) == null)
            {
                entityBehaviourField.SetValue(effMgr, enemy.EntityBehaviour);
            }

            // Invoke EntityEffectManager.Start() directly rather than SendMessage("Start") so sibling
            // MonoBehaviours on the enemy GameObject are never re-initialized.
            entityEffectStartMethod?.Invoke(effMgr, null);
        }

        private static bool ApplySingleEnemyItemEffects(
            EnemyEntity enemy,
            EntityEffectManager effMgr,
            DaggerfallUnityItem item,
            CustomMaterialDefinition mat,
            HashSet<string> enemyNonStackingKeys)
        {
            bool anyAssigned = false;
            for (int e = 0; e < mat.EquippedEffects.Count; e++)
            {
                CustomMaterialEquippedEffect entry = mat.EquippedEffects[e];
                if (entry == null || string.IsNullOrWhiteSpace(entry.EffectKey))
                    continue;
                if (entry.RequireWielded && !CustomMaterialEffectBundleBuilder.IsItemWieldedInHand(item))
                    continue;

                string dedupeKey = $"{mat.MaterialId}:{entry.EffectKey}";
                if (!entry.StackAcrossPieces && !enemyNonStackingKeys.Add(dedupeKey))
                    continue;

                if (CustomMaterialEffectBundleBuilder.TryCreateAndAssignBundle(enemy, effMgr, mat.MaterialId, entry, out _))
                    anyAssigned = true;
            }
            return anyAssigned;
        }
    }
}