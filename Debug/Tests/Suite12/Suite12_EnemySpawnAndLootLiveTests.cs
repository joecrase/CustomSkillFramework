using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Utility;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 12D: Live spawned enemy equipment conversion verification confirming that
    /// instantiating an authentic DFU enemy via <see cref="GameObjectHelper.CreateEnemy"/>
    /// triggers <c>OnLootSpawned</c> and converts eligible equipped gear to custom materials.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 12D.1   | Natural DFU enemy spawn with high-weight custom mat   | OnLootSpawned converts spawned equipped gear
    /// </code>
    /// </remarks>
    internal static class Suite12_EnemySpawnAndLootLiveTests
    {
        /// <summary>
        /// Executes all Section 12D natural enemy spawn equipment conversion checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12D] Running natural DFU enemy spawn equipment conversion tests...");

            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = Suite12_MaterialCatalog.MAT_EVE_NATURAL_SPAWN,
                DisplayName = "Spawnforged",
                ArmorRating = 8,
                DamageModifier = 5,
                DropWeight = 100000f,
                AllowLoot = true,
                MinPlayerLevel = 1
            });
            CustomMaterialLootHook.ClearProcessedCache();

            GameObject naturalKnightGo = LiveCombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_NaturalSpawnKnight", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 400, new Vector3(0f, 0f, 8f),
                out DaggerfallEntityBehaviour _, out EnemyEntity naturalKnight);
            try
            {
                int naturalCustomEquippedCount = 0;
                DaggerfallUnityItem[] naturalEquip = naturalKnight.ItemEquipTable?.EquipTable;
                if (naturalEquip != null)
                {
                    for (int eqIdx = 0; eqIdx != naturalEquip.Length; eqIdx++)
                    {
                        DaggerfallUnityItem eq = naturalEquip[eqIdx];
                        if (eq != null && CustomMaterialRegistry.GetMaterialForItem(eq) != null)
                            naturalCustomEquippedCount++;
                    }
                }
                if (naturalCustomEquippedCount == 0)
                    Debug.LogWarning("[12D.1-Diag] Natural DFU enemy spawn equipped 0 custom items via OnLootSpawned.");

                CustomSkillTestHarness.Assert(
                    naturalCustomEquippedCount != 0,
                    $"12D.1: Natural DFU enemy spawn failed to convert spawned enemy equipment via OnLootSpawned (convertedEquipped={naturalCustomEquippedCount})",
                    ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(naturalKnightGo);
                CustomMaterialLootHook.ClearProcessedCache();
            }
        }
    }
}