using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    internal static class CustomMaterialEntityArmorSync
    {
        private static readonly HashSet<int> syncedEnemyInstanceIds = new HashSet<int>();
        private static readonly HashSet<ulong> seenUids = new HashSet<ulong>();

        public static void ClearCache()
        {
            syncedEnemyInstanceIds.Clear();
        }

        public static void SyncActiveSceneEnemies()
        {
            if (!CustomMaterialRegistry.HasAnyMaterials)
                return;

            IEnumerable<GameObject> enemies = ActiveGameObjectDatabase.GetActiveEnemyObjects();
            if (enemies == null)
                return;

            foreach (GameObject go in enemies)
            {
                if (go == null)
                    continue;

                int instanceId = go.GetInstanceID();
                if (!syncedEnemyInstanceIds.Add(instanceId))
                    continue;

                DaggerfallEntityBehaviour beh = go.GetComponent<DaggerfallEntityBehaviour>();
                if (beh?.Entity is EnemyEntity enemy)
                    SyncEnemyArmorValues(enemy);
            }
        }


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
                DaggerfallUnityItem item = equipTable[i];
                if (item == null || item.currentCondition <= 0)
                    continue;
                if (item.ItemGroup != ItemGroups.Armor || item.IsShield)
                    continue;

                if (item.UID != 0)
                {
                    if (!seenUids.Add(item.UID))
                        continue;
                }

                CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
                if (mat == null || mat.ArmorRating == 0)
                    continue;

                int effectiveRating = mat.ArmorRating;
                if (item.IsArtifact)
                    effectiveRating /= 2;
                if (effectiveRating == 0)
                    continue;

                EquipSlots slot = item.EquipSlot != EquipSlots.None ? item.EquipSlot : item.GetEquipSlot();
                BodyParts part = DaggerfallUnityItem.GetBodyPartForEquipSlot(slot);
                int partIndex = (int)part;
                if (part == BodyParts.None || partIndex < 0 || partIndex >= enemy.ArmorValues.Length)
                    continue;

                int oldVal = enemy.ArmorValues[partIndex];
                int newVal = Mathf.Clamp(oldVal - (effectiveRating * 5), sbyte.MinValue, sbyte.MaxValue);
                if (newVal != oldVal)
                {
                    enemy.ArmorValues[partIndex] = (sbyte)newVal;
                    anyApplied = true;
                }
            }

            return anyApplied;
        }
    }
}
