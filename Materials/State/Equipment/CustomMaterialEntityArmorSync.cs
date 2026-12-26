using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Synchronizes equipped custom-material armor ratings onto active scene <see cref="EnemyEntity"/>
    /// <see cref="DaggerfallEntity.ArmorValues"/> arrays using DFU's <c>effectiveRating * 5</c> scale.
    /// </summary>
    /// <seealso cref="CustomMaterialEquipmentTracker"/>
    /// <seealso cref="CustomMaterialLootHook"/>
    internal static class CustomMaterialEntityArmorSync
    {
        private static readonly HashSet<int> syncedEnemyInstanceIds = new HashSet<int>();
        private static readonly HashSet<ulong> seenUids = new HashSet<ulong>();

        /// <summary>
        /// Clears the set of processed enemy <see cref="GameObject"/> instance IDs (on save load or test reset).
        /// </summary>
        public static void ClearCache()
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialEntityArmorSync.ClearCache: clearing {syncedEnemyInstanceIds.Count} tracked enemy IDs.");
            syncedEnemyInstanceIds.Clear();
        }

        /// <summary>
        /// Scans active scene enemies and synchronizes custom-material armor values once per spawned enemy instance.
        /// </summary>
        public static void SyncActiveSceneEnemies()
        {
            if (!CustomMaterialRegistry.HasAnyMaterials)
                return;

            IEnumerable<GameObject> enemies = ActiveGameObjectDatabase.GetActiveEnemyObjects();
            if (enemies == null)
                return;

            foreach (GameObject go in enemies)
            {
                if (go == null || !syncedEnemyInstanceIds.Add(go.GetInstanceID()))
                    continue;

                DaggerfallEntityBehaviour beh = go.GetComponent<DaggerfallEntityBehaviour>();
                if (beh?.Entity is EnemyEntity enemy)
                    SyncEnemyArmorValues(enemy);
            }
        }

        /// <summary>
        /// Applies equipped custom-material armor rating adjustments to <paramref name="enemy"/>'s
        /// body-part <see cref="DaggerfallEntity.ArmorValues"/> slots.
        /// </summary>
        /// <param name="enemy">The target <see cref="EnemyEntity"/>.</param>
        /// <returns><see langword="true"/> if at least one armor value slot was modified; otherwise, <see langword="false"/>.</returns>
        public static bool SyncEnemyArmorValues(EnemyEntity enemy)
        {
            if (enemy == null || enemy.ArmorValues == null || enemy.ItemEquipTable == null || !CustomMaterialRegistry.HasAnyMaterials)
                return false;

            DaggerfallUnityItem[] equipTable = enemy.ItemEquipTable.EquipTable;
            if (equipTable == null)
                return false;

            seenUids.Clear();
            bool anyApplied = false;

            for (int i = 0; i < equipTable.Length; i++)
            {
                if (TryApplyItemArmorValues(enemy.ArmorValues, equipTable[i]))
                    anyApplied = true;
            }

            CustomMaterialEquippedEffectSync.ApplyEnemyEquippedEffects(enemy);

            if (anyApplied && CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialEntityArmorSync.SyncEnemyArmorValues: updated armor values on '{enemy.Name}'.");

            return anyApplied;
        }

        private static bool TryApplyItemArmorValues(sbyte[] armorValues, DaggerfallUnityItem item)
        {
            if (item == null || item.currentCondition <= 0 || (item.UID != 0 && !seenUids.Add(item.UID)))
                return false;

            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (item.IsShield)
                return ApplyShieldArmorValues(armorValues, item, mat);

            if (!TryComputeSlotArmorDelta(item, mat, armorValues.Length, out int partIndex, out int armorValueDelta))
                return false;

            return ApplyPartArmorDelta(armorValues, partIndex, armorValueDelta) != 0;
        }

        private static bool ApplyShieldArmorValues(sbyte[] armorValues, DaggerfallUnityItem shield, CustomMaterialDefinition mat)
        {
            if (!TryComputeShieldArmorDelta(shield, mat, out BodyParts[] protectedParts, out int shieldDelta))
                return false;

            bool anyApplied = false;
            for (int p = 0; p < protectedParts.Length; p++)
            {
                int partIdx = (int)protectedParts[p];
                if (partIdx >= 0 && partIdx < armorValues.Length && ApplyPartArmorDelta(armorValues, partIdx, shieldDelta) != 0)
                    anyApplied = true;
            }
            return anyApplied;
        }

        /// <summary>
        /// Applies <paramref name="armorValueDelta"/> to <paramref name="armorValues"/>[<paramref name="partIndex"/>]
        /// with <see cref="sbyte"/> clamping and returns the signed change applied.
        /// </summary>
        internal static int ApplyPartArmorDelta(sbyte[] armorValues, int partIndex, int armorValueDelta)
        {
            int oldVal = armorValues[partIndex];
            int newVal = Mathf.Clamp(oldVal - armorValueDelta, sbyte.MinValue, sbyte.MaxValue);
            armorValues[partIndex] = (sbyte)newVal;
            return newVal - oldVal;
        }

        /// <summary>
        /// Resolves protected <see cref="BodyParts"/> and signed <see cref="DaggerfallEntity.ArmorValues"/>
        /// reduction (<c>effectiveRating * 5</c>, halved for artifacts) for a custom-material shield.
        /// Returns <see langword="false"/> when <see cref="CustomMaterialDefinition.ShieldArmorRating"/> is <c>0</c>,
        /// preserving vanilla DFU shield armor ratings (<c>+1..+4</c>).
        /// </summary>
        internal static bool TryComputeShieldArmorDelta(
            DaggerfallUnityItem item,
            CustomMaterialDefinition mat,
            out BodyParts[] protectedParts,
            out int armorValueDelta)
        {
            protectedParts = null;
            armorValueDelta = 0;

            if (item == null || mat == null || !item.IsShield)
                return false;

            int effectiveTotalAr = SvaImprovedShieldsHelper.ResolveEffectiveShieldArmorValue(item, mat);
            int netRatingDelta = effectiveTotalAr - item.GetShieldArmorValue();
            if (netRatingDelta == 0)
                return false;

            protectedParts = SvaImprovedShieldsHelper.ResolveEffectiveShieldBodyParts(item);
            if (protectedParts == null || protectedParts.Length == 0)
                return false;

            armorValueDelta = netRatingDelta * 5;
            return true;
        }

        /// <summary>
        /// Resolves the target <see cref="BodyParts"/> slot index and signed <see cref="DaggerfallEntity.ArmorValues"/>
        /// reduction (<c>effectiveRating * 5</c>, halved for artifacts) for a non-shield armor item.
        /// </summary>
        internal static bool TryComputeSlotArmorDelta(
            DaggerfallUnityItem item,
            CustomMaterialDefinition mat,
            int armorValuesLength,
            out int partIndex,
            out int armorValueDelta)
        {
            partIndex = -1;
            armorValueDelta = 0;

            if (item == null || mat == null || item.ItemGroup != ItemGroups.Armor || item.IsShield || mat.ArmorRating == 0)
                return false;

            int scaledBaseRating = CustomMaterialCapCompat.IsCapItem(item)
                ? CustomMaterialCapCompat.ResolveScaledCapArmorRating(item, mat.ArmorRating)
                : CustomMaterialRriCompat.ResolveEffectiveArmorRating(item, mat.ArmorRating);
            int effectiveRating = item.IsArtifact ? scaledBaseRating / 2 : scaledBaseRating;
            if (effectiveRating == 0)
                return false;

            EquipSlots slot = item.EquipSlot != EquipSlots.None ? item.EquipSlot : item.GetEquipSlot();
            BodyParts part = DaggerfallUnityItem.GetBodyPartForEquipSlot(slot);
            partIndex = (int)part;
            if (part == BodyParts.None || partIndex < 0 || partIndex >= armorValuesLength)
                return false;

            // DFU stores ArmorValues scaled by 5 per point of ArmorRating (lower values = stronger armor)
            armorValueDelta = effectiveRating * 5;
            return true;
        }
    }
}
