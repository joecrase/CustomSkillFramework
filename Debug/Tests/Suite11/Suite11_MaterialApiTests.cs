using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Runs Suite 11, which tests the Custom Material API end-to-end: registering custom
    /// weapon and armor materials, scaling item stats, evaluating combat damage and armor
    /// defenses, tinting armor/weapon sprites, populating UCC shop shelves, updating combat
    /// HUD overlays, and preserving custom materials across save/load cycles.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Before running any test, this suite snapshots the player's equipped chest, legs, and
    /// right-hand items, then restores them and unregisters all temporary materials in
    /// <c>finally</c> so the active game session is left completely unchanged.
    /// </para>
    /// <para>
    /// Test Matrix Overview:
    /// </para>
    /// <code>
    /// +-------------+------------------------------------------------+----------------------------------------+
    /// | Section     | What Is Tested                                 | Where to Find It                       |
    /// +-------------+------------------------------------------------+----------------------------------------+
    /// | 11A-C, K, P,| Registering, updating, querying, applying, and | Suite11_MaterialRegistryAndSchemaTests |
    /// | T, Y        | saving/loading custom material definitions     | .cs                                    |
    /// +-------------+------------------------------------------------+----------------------------------------+
    /// | 11D-G, I-J, | Tier penetration gates, target damage/evade    | Suite11_MaterialCombatDefenseTests.cs  |
    /// | M, Q, U     | bonuses, armor stacking, and weapon-type math  |                                        |
    /// +-------------+------------------------------------------------+----------------------------------------+
    /// | 11H, L, N-O | Enchantment power, durability wear, repair     | Suite11_MaterialItemsAndLootTests.cs   |
    /// |             | costs, loot/shop pools, and trade tooltips     |                                        |
    /// +-------------+------------------------------------------------+----------------------------------------+
    /// | 11R-S, V-W  | Custom item naming, frame-accurate equip sync, | Suite11_MaterialVisualsAndShopTests.cs |
    /// |             | 2x8 gender/race variants, and UCC shop shelves |                                        |
    /// +-------------+------------------------------------------------+----------------------------------------+
    /// | 11X, Z,     | On-hit poison/spells, outgoing/incoming Combat | Suite11_MaterialCombatHudAndOnHitTests |
    /// | 11AA-11AB   | HUD overlays, and third-party overhaul spies   | .cs                                    |
    /// +-------------+------------------------------------------------+----------------------------------------+
    /// | 11AC-11AF   | Save/load item tint restoration, Enemy vs.     | Suite11_MaterialPersistenceAndMatrix   |
    /// |             | Enemy combat matrix, and tooltip formatters    | Tests.cs                               |
    /// +-------------+------------------------------------------------+----------------------------------------+
    /// | 11AG        | RoleplayRealism-Items templates, AC, UI & loot | Suite11_MaterialRriCompatTests.cs      |
    /// +-------------+------------------------------------------------+----------------------------------------+
    /// | 11AH        | Split weapon/armor tags & two-tone leather dye | Suite11_MaterialTagsAndDyeingTests.cs  |
    /// +-------------+------------------------------------------------+----------------------------------------+
    /// | 11AI        | Incoming armor, type, material & bare hit evts | Suite11_ArmorAndUnarmoredHitEventTests |
    /// +-------------+------------------------------------------------+----------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite11_MaterialApiTests
    {
        internal static SuiteOutcome Run()
        {
            int passed = 0;
            int total = 0;
            var failures = new List<string>();
            CustomSkillFrameworkMod.LogTrace("[Suite11] Starting Custom Material API, Combat Formulas & Equipment Lifecycle tests...");

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
            {
                failures.Add("11.0: GameManager.Instance.PlayerEntity is null; cannot run Material API tests.");
                return new SuiteOutcome { Name = "11. Custom Material API & Combat Formulas", Passed = 0, Total = 1, Failures = failures };
            }

            DaggerfallUnityItem[] origEquipTable = player.ItemEquipTable.EquipTable != null
                ? (DaggerfallUnityItem[])player.ItemEquipTable.EquipTable.Clone()
                : Array.Empty<DaggerfallUnityItem>();
            DaggerfallUnityItem origChest = player.ItemEquipTable.GetItem(EquipSlots.ChestArmor);
            DaggerfallUnityItem origLegs = player.ItemEquipTable.GetItem(EquipSlots.LegsArmor);
            DaggerfallUnityItem origRightHand = player.ItemEquipTable.GetItem(EquipSlots.RightHand);
            CleanupTestMaterials();
            player.ItemEquipTable.Clear();
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            try
            {
                Suite11_MaterialRegistryAndSchemaTests.Run(player, null, ref passed, ref total, failures);
                Suite11_MaterialCombatDefenseTests.Run(player, null, null, null, ref passed, ref total, failures);
                Suite11_MaterialItemsAndLootTests.Run(player, ref passed, ref total, failures);
                Suite11_MaterialVisualsAndShopTests.Run(player, ref passed, ref total, failures);
                Suite11_MaterialCombatHudAndOnHitTests.Run(player, null, null, ref passed, ref total, failures);
                Suite11_MaterialPersistenceAndMatrixTests.Run(player, null, ref passed, ref total, failures);
                Suite11_MaterialRriCompatTests.Run(ref passed, ref total, failures);
                Suite11_MaterialTagsAndDyeingTests.Run(ref passed, ref total, failures);
                Suite11_ArmorAndUnarmoredHitEventTests.Run(ref passed, ref total, failures);
            }
            catch (Exception ex)
            {
                CustomSkillTestHarness.RecordException("Suite11", ex, ref total, failures);
            }
            finally
            {
                player.ItemEquipTable.Clear();
                for (int i = 0; i < origEquipTable.Length; i++)
                {
                    if (origEquipTable[i] != null)
                        player.ItemEquipTable.EquipItem(origEquipTable[i], alwaysEquip: true, playEquipSounds: false);
                }
                CleanupTestMaterials();
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                CustomSkillFrameworkMod.LogTrace($"[Suite11] Completed ({passed}/{total} checks passed).");
            }

            return new SuiteOutcome { Name = "11. Custom Material API & Combat Formulas", Passed = passed, Total = total, Failures = failures };
        }

        private static GameObject sharedTestMonsterGo;
        private static DaggerfallEntityBehaviour sharedTestMonsterBeh;

        /// <summary>
        /// Creates a headless <see cref="EnemyEntity"/> backed by a hidden, disabled test
        /// <see cref="GameObject"/> carrying standard DFU enemy components so third-party
        /// <c>CombatEventHandler</c> subscribers never encounter null component references.
        /// </summary>
        internal static EnemyEntity CreateTestMonsterEntity(MobileTypes mobileType, DFCareer.EnemyGroups group, WeaponMaterialTypes minMetal)
        {
            if (sharedTestMonsterGo == null || sharedTestMonsterBeh == null)
            {
                sharedTestMonsterGo = new GameObject("CSF_Suite11_SharedTestMonster");
                sharedTestMonsterGo.hideFlags = HideFlags.HideAndDontSave;
                sharedTestMonsterGo.SetActive(false);
                AttachStandardEnemyComponents(sharedTestMonsterGo, out sharedTestMonsterBeh);
            }

            var enemy = new EnemyEntity(sharedTestMonsterBeh);
            sharedTestMonsterBeh.Entity = enemy;
            var mobileEnemy = new MobileEnemy
            {
                ID = (int)mobileType,
                MinMetalToHit = minMetal,
                MinHealth = 10,
                MaxHealth = 10,
                Level = 1,
                LootTableKey = string.Empty
            };
            enemy.SetEnemyCareer(mobileEnemy, EntityTypes.EnemyMonster);
            enemy.MinMetalToHit = minMetal;
            return enemy;
        }

        /// <summary>
        /// Attaches disabled DFU enemy behaviour, motor, senses, and character controller
        /// components to a synthetic test <see cref="GameObject"/> so third-party combat mods
        /// (such as <c>WeaponFeaturesMod</c>) can safely read <c>GetComponent&lt;T&gt;().transform</c>.
        /// </summary>
        internal static void AttachStandardEnemyComponents(GameObject targetGo, out DaggerfallEntityBehaviour behaviour)
        {
            var controller = targetGo.AddComponent<CharacterController>();
            controller.enabled = false;

            behaviour = targetGo.AddComponent<DaggerfallEntityBehaviour>();
            behaviour.enabled = false;

            var senses = targetGo.AddComponent<EnemySenses>();
            senses.enabled = false;

            var motor = targetGo.AddComponent<EnemyMotor>();
            motor.enabled = false;
        }

        internal static void CleanupTestMaterials()
        {
            for (int i = 0; i < CustomSkillTestConstants.Suite11TestMaterialIds.Length; i++)
                CustomMaterialRegistry.UnregisterMaterial(CustomSkillTestConstants.Suite11TestMaterialIds[i]);
        }
    }
}
