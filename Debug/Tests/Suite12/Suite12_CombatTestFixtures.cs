using System;
using System.Collections.Generic;
using System.Reflection;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Shared test fixtures for Suite 12 live combat and magic tests.
    /// Split across two partial files:
    /// <list type="bullet">
    /// <item><description><c>Suite12_CombatTestFixtures.cs</c>: Player state capture/restoration, equipment clearing, and temporary material cleanup.</description></item>
    /// <item><description><c>Suite12_LiveActionFixtures.cs</c>: Live enemy instantiation, attack swing execution, and multi-target spell casting.</description></item>
    /// </list>
    /// </summary>
    internal static partial class Suite12_CombatTestFixtures
    {
        /// <summary>
        /// Prefix applied to all temporary custom materials registered during Suite 12 execution.
        /// </summary>
        internal const string TestMaterialPrefix = CustomSkillTestConstants.SUITE12_MATERIAL_PREFIX;

        /// <summary>
        /// Stores a deep snapshot of the live <see cref="PlayerEntity"/> before Suite 12 mutates
        /// health, magicka, skills, stats, equipment, or level-up accumulators.
        /// </summary>
        internal struct PlayerSnapshot
        {
            public int Health;
            public int MaxHealth;
            public int Magicka;
            public int MaxMagicka;
            public int Level;
            public bool WasReadyToLevelUp;
            public int CurrentLevelUpSkillSum;
            public int StartingLevelUpSkillSum;
            public sbyte[] ArmorValues;
            public DaggerfallUnityItem[] EquippedItems;
            public short[] Skills;
            public short[] SkillUses;
            public int[] Stats;
        }

        /// <summary>
        /// Captures the live player's health, magicka, level, skill sums, permanent skills,
        /// skill uses, permanent stats, armor values, and equipped items, then cushions
        /// <see cref="PlayerEntity.MaxHealth"/> and <see cref="PlayerEntity.CurrentHealth"/>
        /// to 50,000 so live combat hits never trigger DFU's death screen.
        /// </summary>
        /// <param name="player">The active <see cref="PlayerEntity"/> to snapshot and cushion.</param>
        /// <returns>A <see cref="PlayerSnapshot"/> containing cloned pre-test state.</returns>
        internal static PlayerSnapshot CapturePlayerSnapshot(PlayerEntity player)
        {
            (int curSkillSum, int startSkillSum) = SkillAdvancementFormulas.GetLevelUpSkillSums(player);
            var snap = new PlayerSnapshot
            {
                Health = player.CurrentHealth,
                MaxHealth = player.MaxHealth,
                Magicka = player.CurrentMagicka,
                MaxMagicka = player.MaxMagicka,
                Level = player.Level,
                WasReadyToLevelUp = player.ReadyToLevelUp,
                CurrentLevelUpSkillSum = curSkillSum,
                StartingLevelUpSkillSum = startSkillSum,
                ArmorValues = (sbyte[])player.ArmorValues.Clone(),
                EquippedItems = (DaggerfallUnityItem[])player.ItemEquipTable.EquipTable.Clone(),
                Skills = new short[DaggerfallSkills.Count],
                SkillUses = player.SkillUses != null ? (short[])player.SkillUses.Clone() : null,
                Stats = new int[DaggerfallStats.Count]
            };
            for (int i = 0; i != DaggerfallSkills.Count; i++)
                snap.Skills[i] = player.Skills.GetPermanentSkillValue(i);
            for (int i = 0; i != DaggerfallStats.Count; i++)
                snap.Stats[i] = player.Stats.GetPermanentStatValue(i);

            // Keep live player safely cushioned against fatal damage during live combat tests.
            player.MaxHealth = 50000;
            player.CurrentHealth = 50000;
            return snap;
        }

        /// <summary>
        /// Restores the live player's equipped items, permanent skills, skill uses, permanent stats,
        /// active spell/poison/disease effects, level-up accumulators, vitals, and armor values
        /// from <paramref name="snap"/>.
        /// </summary>
        /// <param name="player">The <see cref="PlayerEntity"/> to restore.</param>
        /// <param name="snap">The <see cref="PlayerSnapshot"/> captured prior to test execution.</param>
        internal static void RestorePlayerSnapshot(PlayerEntity player, PlayerSnapshot snap)
        {
            if (player == null)
                return;

            RestorePlayerEquipmentAndStats(player, snap);

            EntityEffectManager effMgr = player.EntityBehaviour?.GetComponent<EntityEffectManager>();
            if (effMgr != null)
            {
                effMgr.CureAllPoisons();
                effMgr.CureAllDiseases();
                effMgr.CureAllAttributes();
                effMgr.CureAllSkills();
                effMgr.ClearSpellBundles();
            }

            player.Level = snap.Level;
            FieldInfo curSumField = typeof(PlayerEntity).GetField(DfuReflectionKeys.FIELD_CURRENT_LEVEL_UP_SKILL_SUM, BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo startSumField = typeof(PlayerEntity).GetField(DfuReflectionKeys.FIELD_STARTING_LEVEL_UP_SKILL_SUM, BindingFlags.Instance | BindingFlags.NonPublic);
            curSumField?.SetValue(player, snap.CurrentLevelUpSkillSum);
            startSumField?.SetValue(player, snap.StartingLevelUpSkillSum);
            if (!snap.WasReadyToLevelUp)
                player.ReadyToLevelUp = false;

            player.MaxHealth = snap.MaxHealth;
            player.CurrentHealth = Mathf.Clamp(snap.Health, 1, snap.MaxHealth);
            player.MaxMagicka = snap.MaxMagicka;
            player.CurrentMagicka = Mathf.Clamp(snap.Magicka, 0, snap.MaxMagicka);

            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            if (snap.ArmorValues != null)
                Array.Copy(snap.ArmorValues, player.ArmorValues, Mathf.Min(snap.ArmorValues.Length, player.ArmorValues.Length));
        }

        /// <summary>
        /// Restores equipped items, permanent skill values, skill-use counters, and permanent stats
        /// onto <paramref name="player"/> from <paramref name="snap"/>.
        /// </summary>
        private static void RestorePlayerEquipmentAndStats(PlayerEntity player, PlayerSnapshot snap)
        {
            player.ItemEquipTable.Clear();
            if (snap.EquippedItems != null)
            {
                foreach (DaggerfallUnityItem eq in snap.EquippedItems)
                {
                    if (eq != null)
                        player.ItemEquipTable.EquipItem(eq, alwaysEquip: true, playEquipSounds: false);
                }
            }

            if (snap.Skills != null)
            {
                for (int i = 0; i != snap.Skills.Length; i++)
                    player.Skills.SetPermanentSkillValue(i, snap.Skills[i]);
            }
            if (snap.SkillUses != null && player.SkillUses != null)
            {
                Array.Copy(snap.SkillUses, player.SkillUses, Mathf.Min(snap.SkillUses.Length, player.SkillUses.Length));
            }
            if (snap.Stats != null)
            {
                for (int i = 0; i != snap.Stats.Length; i++)
                    player.Stats.SetPermanentStatValue(i, snap.Stats[i]);
            }
        }

        /// <summary>
        /// Clears all equipped items from the live player's equip table and forces
        /// <see cref="CustomMaterialEquipmentTracker"/> to re-sync equipped material state.
        /// </summary>
        /// <param name="player">The <see cref="PlayerEntity"/> whose equipment should be cleared.</param>
        internal static void UnequipAllPlayerGear(PlayerEntity player)
        {
            player.ItemEquipTable.Clear();
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
        }

        /// <summary>
        /// Unregisters all temporary custom materials prefixed with <see cref="TestMaterialPrefix"/>
        /// so test sections never leak definitions into subsequent tests or gameplay.
        /// </summary>
        internal static void CleanupSuite12Materials()
        {
            var toRemove = new List<string>();
            foreach (var kvp in CustomMaterialRegistry.DefinitionsById)
            {
                if (kvp.Key != null && kvp.Key.StartsWith(TestMaterialPrefix, StringComparison.OrdinalIgnoreCase))
                    toRemove.Add(kvp.Key);
            }
            foreach (string id in toRemove)
                CustomMaterialRegistry.UnregisterMaterial(id);
        }
    }
}