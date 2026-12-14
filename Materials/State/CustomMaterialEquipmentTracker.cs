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

        public static void ClearCache()
        {
            equippedCustomMaterials.Clear();
            reusableActiveRecords.Clear();
            reusableStaleUids.Clear();
        }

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
                if (item == null || item.UID == 0 || item.currentCondition <= 0)
                    continue;
                if (!seenUids.Add(item.UID))
                    continue;

                CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
                if (mat != null)
                {
                    counts[mat.MaterialId] = counts.TryGetValue(mat.MaterialId, out int c) ? c + 1 : 1;
                }
            }
            return counts;
        }

        public static void ForceSyncEquippedMaterials(PlayerEntity overridePlayer = null)
        {
            if (!CustomMaterialRegistry.HasAnyMaterials && equippedCustomMaterials.Count == 0)
                return;

            PlayerEntity player = overridePlayer ?? GameManager.Instance?.PlayerEntity;
            if (player == null || player.ItemEquipTable == null)
                return;

            DaggerfallUnityItem[] equipTable = player.ItemEquipTable.EquipTable;
            reusableActiveRecords.Clear();

            if (equipTable != null && CustomMaterialRegistry.HasAnyMaterials)
            {
                for (int i = 0; i < equipTable.Length; i++)
                {
                    DaggerfallUnityItem item = equipTable[i];
                    if (item == null || item.UID == 0 || item.currentCondition <= 0)
                        continue;

                    CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
                    if (mat == null)
                        continue;

                    if (!mat.AllowPoison && item.poisonType != Poisons.None)
                        item.poisonType = Poisons.None;

                    if (reusableActiveRecords.ContainsKey(item.UID))
                        continue;

                    if (equippedCustomMaterials.TryGetValue(item.UID, out EquippedMaterialRecord existing) &&
                        string.Equals(existing.MaterialId, mat.MaterialId, StringComparison.OrdinalIgnoreCase))
                    {
                        reusableActiveRecords[item.UID] = existing;
                        continue;
                    }

                    int[] armorDeltas = ApplyCustomArmorRating(player, item, mat);
                    var record = new EquippedMaterialRecord
                    {
                        ItemUid = item.UID,
                        MaterialId = mat.MaterialId,
                        MaterialValue = mat.MaterialValue,
                        Item = item,
                        AppliedArmorDeltas = armorDeltas
                    };
                    reusableActiveRecords[item.UID] = record;

                    SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_MATERIAL_EQUIP, 1);
                    SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_MATERIAL_EQUIP}:{mat.MaterialId}", 1);

                    if (mat.OnEquipCallback != null)
                    {
                        try
                        {
                            mat.OnEquipCallback(new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
                            {
                                { "Player", player },
                                { ModPayloadKeys.ITEM, item },
                                { ModPayloadKeys.MATERIAL_ID, mat.MaterialId },
                                { ModPayloadKeys.MATERIAL_VALUE, mat.MaterialValue }
                            });
                        }
                        catch (Exception ex)
                        {
                            Debug.LogWarning($"[CustomSkillFramework] OnEquipCallback threw for material '{mat.MaterialId}': {ex.Message}");
                        }
                    }
                }
            }

            if (equippedCustomMaterials.Count > 0)
            {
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
                    SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_MATERIAL_UNEQUIP, 1);
                    SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_MATERIAL_UNEQUIP}:{oldRec.MaterialId}", 1);

                    CustomMaterialDefinition oldMat = CustomMaterialRegistry.GetById(oldRec.MaterialId);
                    if (oldMat?.OnUnequipCallback != null)
                    {
                        try
                        {
                            oldMat.OnUnequipCallback(new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
                            {
                                { "Player", player },
                                { ModPayloadKeys.ITEM, oldRec.Item },
                                { ModPayloadKeys.MATERIAL_ID, oldRec.MaterialId },
                                { ModPayloadKeys.MATERIAL_VALUE, oldRec.MaterialValue }
                            });
                        }
                        catch (Exception ex)
                        {
                            Debug.LogWarning($"[CustomSkillFramework] OnUnequipCallback threw for material '{oldRec.MaterialId}': {ex.Message}");
                        }
                    }
                }
            }

            equippedCustomMaterials.Clear();
            foreach (var kvp in reusableActiveRecords)
                equippedCustomMaterials[kvp.Key] = kvp.Value;

            SyncFirstPersonWeaponVisuals(player);
        }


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

        private static int[] ApplyCustomArmorRating(PlayerEntity player, DaggerfallUnityItem item, CustomMaterialDefinition mat)
        {
            if (player?.ArmorValues == null || item == null || mat == null)
                return null;
            if (item.ItemGroup != ItemGroups.Armor || item.IsShield || mat.ArmorRating == 0)
                return null;

            int effectiveRating = mat.ArmorRating;
            if (item.IsArtifact)
                effectiveRating /= 2;
            if (effectiveRating == 0)
                return null;

            EquipSlots slot = item.EquipSlot != EquipSlots.None ? item.EquipSlot : item.GetEquipSlot();
            BodyParts part = DaggerfallUnityItem.GetBodyPartForEquipSlot(slot);
            int partIndex = (int)part;
            if (part == BodyParts.None || partIndex < 0 || partIndex >= player.ArmorValues.Length)
                return null;

            // In DFU, UpdateEquippedArmorValues scales material armor rating by 5 per body part
            // (PaperDoll displays (100 - ArmorValues[part]) / 5, so 14 AR -> -70 ArmorValues -> 14 on PaperDoll).
            int oldVal = player.ArmorValues[partIndex];
            int newVal = Mathf.Clamp(oldVal - (effectiveRating * 5), sbyte.MinValue, sbyte.MaxValue);
            int appliedDelta = newVal - oldVal;
            if (appliedDelta == 0)
                return null;

            player.ArmorValues[partIndex] = (sbyte)newVal;
            var deltas = new int[player.ArmorValues.Length];
            deltas[partIndex] = appliedDelta;
            return deltas;
        }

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