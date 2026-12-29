using System;
using System.Collections.Generic;
using System.Reflection;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Shared player-state snapshot, restoration, gear clearing, and material cleanup
    /// helpers for live combat, magic, and physics suites (<c>Suites 12–14</c>).
    /// </summary>
    internal static partial class LiveCombatTestFixtures
    {
        /// <summary>
        /// Stores a deep snapshot of the live <see cref="PlayerEntity"/> before live suites mutate
        /// health, magicka, skills, stats, equipment, or level-up accumulators.
        /// </summary>
        internal struct PlayerSnapshot
        {
            public int Health;
            public int MaxHealth;
            public int Magicka;
            public int MaxMagicka;
            public int Fatigue;
            public int MaxFatigue;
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
        /// Captures the live player's vitals, level, skill sums, permanent skills/stats, armor values,
        /// and equipped items, then cushions HP to 50,000 so live hits never trigger DFU's death screen.
        /// </summary>
        internal static PlayerSnapshot CapturePlayerSnapshot(PlayerEntity player)
        {
            (int curSkillSum, int startSkillSum) = SkillAdvancementFormulas.GetLevelUpSkillSums(player);
            var snap = new PlayerSnapshot
            {
                Health = player.CurrentHealth,
                MaxHealth = player.MaxHealth,
                Magicka = player.CurrentMagicka,
                MaxMagicka = player.MaxMagicka,
                Fatigue = player.CurrentFatigue,
                MaxFatigue = player.MaxFatigue,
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

            player.MaxHealth = 50000;
            player.CurrentHealth = 50000;
            return snap;
        }

        /// <summary>
        /// Restores the live player's equipment, permanent skills/stats, active effects,
        /// level-up accumulators, vitals, and armor values from <paramref name="snap"/>.
        /// </summary>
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

            // Destroy any lingering live spell/arrow projectiles before lowering MaxHealth from 50,000
            DaggerfallMissile[] activeMissiles = UnityEngine.Object.FindObjectsOfType<DaggerfallMissile>();
            for (int m = 0; m != activeMissiles.Length; m++)
            {
                if (activeMissiles[m] != null)
                    UnityEngine.Object.Destroy(activeMissiles[m].gameObject);
            }

            player.IsParalyzed = false;
            player.IsSilenced = false;
            player.MaxHealth = snap.MaxHealth;
            player.CurrentHealth = Mathf.Clamp(snap.Health, 1, snap.MaxHealth);
            player.MaxMagicka = snap.MaxMagicka;
            player.CurrentMagicka = Mathf.Clamp(snap.Magicka, 0, snap.MaxMagicka);
            player.CurrentFatigue = Mathf.Clamp(snap.Fatigue, 1, Mathf.Max(1, player.MaxFatigue));

            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            if (snap.ArmorValues != null)
                Array.Copy(snap.ArmorValues, player.ArmorValues, Mathf.Min(snap.ArmorValues.Length, player.ArmorValues.Length));
        }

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
                Array.Copy(snap.SkillUses, player.SkillUses, Mathf.Min(snap.SkillUses.Length, player.SkillUses.Length));
            if (snap.Stats != null)
            {
                for (int i = 0; i != snap.Stats.Length; i++)
                    player.Stats.SetPermanentStatValue(i, snap.Stats[i]);
            }
        }

        /// <summary>
        /// Clears all equipped items from <paramref name="player"/> and syncs equipped material state.
        /// </summary>
        internal static void UnequipAllPlayerGear(PlayerEntity player)
        {
            player.ItemEquipTable.Clear();
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
        }

        /// <summary>
        /// Unregisters all temporary custom materials whose ID starts with <paramref name="prefix"/>.
        /// </summary>
        internal static void CleanupTestMaterialsByPrefix(string prefix)
        {
            var toRemove = new List<string>();
            foreach (var kvp in CustomMaterialRegistry.DefinitionsById)
            {
                if (kvp.Key != null && kvp.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    toRemove.Add(kvp.Key);
            }
            foreach (string id in toRemove)
                CustomMaterialRegistry.UnregisterMaterial(id);
        }
    }
}
