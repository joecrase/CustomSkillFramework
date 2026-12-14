using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Host <see cref="MonoBehaviour"/> that watches the player's <see cref="ItemEquipTable"/>
    /// signature each frame and triggers <see cref="CustomSkillEnchantmentRegistry.ForceSyncEquippedModifiers"/>
    /// and <see cref="CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials"/> whenever equipped
    /// items, broken states, or native material values change.
    /// </summary>
    /// <seealso cref="CustomSkillEnchantmentRegistry"/>
    /// <seealso cref="CustomMaterialEquipmentTracker"/>
    public class CustomSkillEnchantmentSyncBehaviour : MonoBehaviour
    {
        private static CustomSkillEnchantmentSyncBehaviour instance;
        private int lastEquipSignature = 0;

        /// <summary>
        /// Attaches the singleton <see cref="CustomSkillEnchantmentSyncBehaviour"/> component to
        /// <paramref name="host"/> once per session.
        /// </summary>
        /// <param name="host">The persistent mod <see cref="GameObject"/>.</param>
        public static void Initialize(GameObject host)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillEnchantmentSyncBehaviour.Initialize: enter (alreadyInitialized={instance != null}, hasHost={host != null}).");
            if (instance != null || host == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillEnchantmentSyncBehaviour.Initialize: early exit (already initialized or null host).");
                return;
            }
            instance = host.AddComponent<CustomSkillEnchantmentSyncBehaviour>();
            CustomSkillFrameworkMod.LogTrace("CustomSkillEnchantmentSyncBehaviour.Initialize: exit (initialized=true).");
        }

        private void Update()
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player?.ItemEquipTable?.EquipTable == null)
                return;

            int sig = ComputeEquipSignature(player.ItemEquipTable.EquipTable);
            if (sig != lastEquipSignature)
            {
                lastEquipSignature = sig;
                CustomSkillEnchantmentRegistry.ForceSyncEquippedModifiers();
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials();
            }
        }

        /// <summary>
        /// Computes a deterministic hash across all equipped item UIDs, broken/unbroken flags,
        /// and <see cref="DaggerfallUnityItem.NativeMaterialValue"/> entries.
        /// </summary>
        private static int ComputeEquipSignature(DaggerfallUnityItem[] equipTable)
        {
            unchecked
            {
                int hash = 17;
                for (int i = 0; i < equipTable.Length; i++)
                {
                    DaggerfallUnityItem item = equipTable[i];
                    if (item != null)
                    {
                        hash = hash * 31 + item.UID.GetHashCode();
                        hash = hash * 31 + (item.currentCondition > 0 ? 1 : 0);
                        hash = hash * 31 + item.NativeMaterialValue;
                    }
                    else
                    {
                        hash = hash * 31;
                    }
                }
                return hash;
            }
        }
    }
}
