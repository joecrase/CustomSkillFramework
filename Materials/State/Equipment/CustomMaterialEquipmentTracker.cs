using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tracks equipped custom-material items on the active player, applies and reverts
    /// <see cref="DaggerfallEntity.ArmorValues"/> rating deltas, strips disallowed weapon poison,
    /// fires <c>OnMaterialEquip</c> / <c>OnMaterialUnequip</c> trigger events, and invokes
    /// material lifecycle callbacks.
    /// </summary>
    /// <seealso cref="CustomMaterialEntityArmorSync"/>
    /// <seealso cref="CustomMaterialInventoryUiHook"/>
    internal static class CustomMaterialEquipmentTracker
    {
        private struct EquippedMaterialRecord
        {
            public ulong ItemUid;
            public string MaterialId;
            public int MaterialValue;
            public DaggerfallUnityItem Item;
            public int[] AppliedArmorDeltas;
        }

        private static readonly Dictionary<ulong, EquippedMaterialRecord> equippedCustomMaterials =
            new Dictionary<ulong, EquippedMaterialRecord>();

        private static readonly Dictionary<ulong, EquippedMaterialRecord> reusableActiveRecords =
            new Dictionary<ulong, EquippedMaterialRecord>(16);

        private static readonly List<ulong> reusableStaleUids =
            new List<ulong>(16);

        /// <summary>
        /// Clears all cached equipped material records (on save load or test reset).
        /// </summary>
        public static void ClearCache()
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialEquipmentTracker.ClearCache: clearing {equippedCustomMaterials.Count} tracked records.");
            CustomMaterialEquippedEffectSync.ClearCache();
            equippedCustomMaterials.Clear();
            reusableActiveRecords.Clear();
            reusableStaleUids.Clear();
        }


        /// <summary>
        /// Returns a case-insensitive map of equipped custom <c>MaterialId</c> values to distinct piece counts.
        /// </summary>
        public static Dictionary<string, int> GetEquippedCustomMaterials(PlayerEntity player = null)
        {
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (player == null)
                player = GameManager.Instance?.PlayerEntity;

            DaggerfallUnityItem[] equipTable = player?.ItemEquipTable?.EquipTable;
            if (equipTable == null)
                return counts;

            var seenUids = new HashSet<ulong>();
            for (int i = 0; i < equipTable.Length; i++)
            {
                DaggerfallUnityItem item = equipTable[i];
                if (item == null || item.UID == 0 || item.currentCondition <= 0 || !seenUids.Add(item.UID))
                    continue;

                CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
                if (mat != null)
                {
                    counts[mat.MaterialId] = counts.TryGetValue(mat.MaterialId, out int c) ? c + 1 : 1;
                }
            }
            return counts;
        }

        /// <summary>
        /// Reconciles <see cref="equippedCustomMaterials"/> with <paramref name="overridePlayer"/>'s
        /// current equip table, applying armor ratings and equip events for newly equipped items and
        /// reverting armor ratings and firing unequip events for removed or broken items.
        /// </summary>
        public static void ForceSyncEquippedMaterials(PlayerEntity overridePlayer = null)
        {
            if (!CustomMaterialRegistry.HasAnyMaterials && equippedCustomMaterials.Count == 0)
                return;

            PlayerEntity player = overridePlayer ?? GameManager.Instance?.PlayerEntity;
            if (player == null || player.ItemEquipTable == null)
                return;

            reusableActiveRecords.Clear();
            CollectActiveEquippedMaterials(player, player.ItemEquipTable.EquipTable);
            RevertUnequippedMaterials(player);

            equippedCustomMaterials.Clear();
            foreach (var kvp in reusableActiveRecords)
                equippedCustomMaterials[kvp.Key] = kvp.Value;

            CustomMaterialEquippedEffectSync.SyncPlayerEquippedEffects(player);
            SyncFirstPersonWeaponVisuals(player);
        }

        /// <summary>
        /// Scans <paramref name="equipTable"/> for unbroken custom-material items, retains existing
        /// records unchanged, and activates newly equipped records into <see cref="reusableActiveRecords"/>.
        /// </summary>
        private static void CollectActiveEquippedMaterials(PlayerEntity player, DaggerfallUnityItem[] equipTable)
        {
            if (equipTable == null || !CustomMaterialRegistry.HasAnyMaterials)
                return;

            for (int i = 0; i < equipTable.Length; i++)
            {
                TryRegisterActiveEquippedSlot(player, equipTable[i]);
            }
        }

        /// <summary>
        /// Evaluates a single equip slot <paramref name="item"/>, enforcing poison suppression and
        /// populating <see cref="reusableActiveRecords"/> if the item carries a custom material.
        /// </summary>
        private static void TryRegisterActiveEquippedSlot(PlayerEntity player, DaggerfallUnityItem item)
        {
            if (item == null || item.UID == 0 || item.currentCondition <= 0)
                return;

            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (mat == null)
                return;

            if (!mat.AllowPoison && item.poisonType != Poisons.None)
                item.poisonType = Poisons.None;

            if (reusableActiveRecords.ContainsKey(item.UID))
                return;

            if (equippedCustomMaterials.TryGetValue(item.UID, out EquippedMaterialRecord existing) &&
                string.Equals(existing.MaterialId, mat.MaterialId, StringComparison.OrdinalIgnoreCase))
            {
                reusableActiveRecords[item.UID] = existing;
                return;
            }

            reusableActiveRecords[item.UID] = ActivateEquippedMaterialItem(player, item, mat);
        }

        /// <summary>
        /// Applies armor rating deltas, fires <c>OnMaterialEquip</c> events, and invokes
        /// <see cref="CustomMaterialDefinition.OnEquipCallback"/> for a newly equipped item.
        /// </summary>
        private static EquippedMaterialRecord ActivateEquippedMaterialItem(
            PlayerEntity player,
            DaggerfallUnityItem item,
            CustomMaterialDefinition mat)
        {
            int[] armorDeltas = ApplyCustomArmorRating(player, item, mat);
            var record = new EquippedMaterialRecord
            {
                ItemUid = item.UID,
                MaterialId = mat.MaterialId,
                MaterialValue = mat.MaterialValue,
                Item = item,
                AppliedArmorDeltas = armorDeltas
            };

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialEquipmentTracker.ActivateEquippedMaterialItem: equipped '{item.shortName}' (uid={item.UID}, mat='{mat.MaterialId}').");

            SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_MATERIAL_EQUIP, 1);
            SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_MATERIAL_EQUIP}:{mat.MaterialId}", 1);
            InvokeMaterialLifecycleCallback(mat.OnEquipCallback, player, item, mat.MaterialId, mat.MaterialValue, "OnEquipCallback");
            return record;
        }

        /// <summary>
        /// Reverts armor deltas, fires <c>OnMaterialUnequip</c> events, and invokes
        /// <see cref="CustomMaterialDefinition.OnUnequipCallback"/> for any items no longer active.
        /// </summary>
        private static void RevertUnequippedMaterials(PlayerEntity player)
        {
            if (equippedCustomMaterials.Count == 0)
                return;

            reusableStaleUids.Clear();
            foreach (var oldKvp in equippedCustomMaterials)
            {
                if (!reusableActiveRecords.ContainsKey(oldKvp.Key))
                    reusableStaleUids.Add(oldKvp.Key);
            }

            for (int i = 0; i < reusableStaleUids.Count; i++)
            {
                ulong staleUid = reusableStaleUids[i];
                EquippedMaterialRecord oldRec = equippedCustomMaterials[staleUid];
                RevertCustomArmorRating(player, oldRec.AppliedArmorDeltas);

                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"CustomMaterialEquipmentTracker.RevertUnequippedMaterials: unequipped uid={staleUid} (mat='{oldRec.MaterialId}').");

                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_MATERIAL_UNEQUIP, 1);
                SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_MATERIAL_UNEQUIP}:{oldRec.MaterialId}", 1);

                CustomMaterialDefinition oldMat = CustomMaterialRegistry.GetById(oldRec.MaterialId);
                InvokeMaterialLifecycleCallback(oldMat?.OnUnequipCallback, player, oldRec.Item, oldRec.MaterialId, oldRec.MaterialValue, "OnUnequipCallback");
            }
        }

        /// <summary>
        /// Invokes an optional <see cref="CustomMaterialDefinition"/> equip or unequip callback with
        /// standard payload keys while catching and logging any third-party mod exceptions.
        /// </summary>
        private static void InvokeMaterialLifecycleCallback(
            Action<Dictionary<string, object>> callback,
            PlayerEntity player,
            DaggerfallUnityItem item,
            string materialId,
            int materialValue,
            string callbackName)
        {
            if (callback == null)
                return;

            try
            {
                callback(new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
                {
                    { "Player", player },
                    { ModPayloadKeys.ITEM, item },
                    { ModPayloadKeys.MATERIAL_ID, materialId },
                    { ModPayloadKeys.MATERIAL_VALUE, materialValue }
                });
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CustomSkillFramework] {callbackName} threw for material '{materialId}': {ex.Message}");
            }
        }


        /// <summary>
        /// Synchronizes the active first-person <see cref="FPSWeapon.MetalType"/> with the
        /// equipped right-hand custom material weapon's <see cref="CustomMaterialDefinition.VisualMetalType"/>.
        /// </summary>
        private static void SyncFirstPersonWeaponVisuals(PlayerEntity player)
        {
            FPSWeapon screenWeapon = GameManager.Instance?.WeaponManager?.ScreenWeapon;
            if (screenWeapon == null)
                return;

            DaggerfallUnityItem activeItem = screenWeapon.SpecificWeapon;
            if (activeItem == null && player?.ItemEquipTable != null)
                activeItem = player.ItemEquipTable.GetItem(EquipSlots.RightHand);

            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(activeItem);
            if (mat != null && mat.VisualMetalType != MetalTypes.None && screenWeapon.MetalType != mat.VisualMetalType)
            {
                screenWeapon.MetalType = mat.VisualMetalType;
            }
        }

        /// <summary>
        /// Applies <paramref name="mat"/>'s <see cref="CustomMaterialDefinition.ArmorRating"/>
        /// (halved for artifacts, scaled by <c>5</c> per DFU armor convention) onto
        /// <paramref name="player"/>'s body-part <see cref="DaggerfallEntity.ArmorValues"/> slot and
        /// returns the per-slot applied delta array for later reversion.
        /// </summary>
        private static int[] ApplyCustomArmorRating(PlayerEntity player, DaggerfallUnityItem item, CustomMaterialDefinition mat)
        {
            if (player?.ArmorValues == null || item == null || PcaoCompatBridge.IsArmorHitFormulaActive)
                return null;

            if (item.IsShield)
                return ApplyCustomShieldArmorRating(player.ArmorValues, item, mat);

            if (!CustomMaterialEntityArmorSync.TryComputeSlotArmorDelta(item, mat, player.ArmorValues.Length, out int partIndex, out int armorValueDelta))
                return null;

            // PaperDoll displays (100 - ArmorValues[part]) / 5, so 14 AR -> -70 ArmorValues -> 14 on PaperDoll.
            int appliedDelta = CustomMaterialEntityArmorSync.ApplyPartArmorDelta(player.ArmorValues, partIndex, armorValueDelta);
            if (appliedDelta == 0)
                return null;

            var deltas = new int[player.ArmorValues.Length];
            deltas[partIndex] = appliedDelta;
            return deltas;
        }

        private static int[] ApplyCustomShieldArmorRating(sbyte[] armorValues, DaggerfallUnityItem shield, CustomMaterialDefinition mat)
        {
            if (!CustomMaterialEntityArmorSync.TryComputeShieldArmorDelta(shield, mat, out BodyParts[] protectedParts, out int shieldDelta))
                return null;

            var shieldDeltas = new int[armorValues.Length];
            bool anyChanged = false;
            for (int i = 0; i < protectedParts.Length; i++)
            {
                int partIdx = (int)protectedParts[i];
                if (partIdx < 0 || partIdx >= armorValues.Length)
                    continue;

                int applied = CustomMaterialEntityArmorSync.ApplyPartArmorDelta(armorValues, partIdx, shieldDelta);
                if (applied != 0)
                {
                    shieldDeltas[partIdx] = applied;
                    anyChanged = true;
                }
            }
            return anyChanged ? shieldDeltas : null;
        }

        /// <summary>
        /// Reverts previously recorded per-slot <paramref name="appliedDeltas"/> from
        /// <paramref name="player"/>'s <see cref="DaggerfallEntity.ArmorValues"/> array when an item is unequipped or broken.
        /// </summary>
        private static void RevertCustomArmorRating(PlayerEntity player, int[] appliedDeltas)
        {
            if (player?.ArmorValues == null || appliedDeltas == null)
                return;

            int len = Mathf.Min(player.ArmorValues.Length, appliedDeltas.Length);
            for (int i = 0; i < len; i++)
            {
                if (appliedDeltas[i] != 0)
                {
                    int restored = Mathf.Clamp(player.ArmorValues[i] - appliedDeltas[i], sbyte.MinValue, sbyte.MaxValue);
                    player.ArmorValues[i] = (sbyte)restored;
                }
            }
        }
    }
}