using System;
using System.Collections.Generic;
using System.Reflection;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Shared probe-skill registration, player inventory snapshot/cleanup, and live
    /// <c>WeaponFeatures</c> reflection helpers used across Section <c>9I</c> Tome of Battle tests.
    /// </summary>
    /// <seealso cref="Suite09_TomeOfBattleCompatTests"/>
    internal static class Suite09_TomeOfBattleTestHelpers
    {
        internal const string MAT_TOB_MAIN_ID = "CSF.SelfTest.S09.TobMainMat";
        internal const string MAT_TOB_OFFHAND_ID = "CSF.SelfTest.S09.TobOffHandMat";
        internal const string MAT_TOB_POLE_ID = "CSF.SelfTest.S09.TobPoleMat";
        internal const string MAT_TOB_CLEAVE_ID = "CSF.SelfTest.S09.TobCleaveMat";
        internal const string MAT_TOB_BOW_ID = "CSF.SelfTest.S09.TobBowMat";
        internal const string MAT_TOB_INEFFECTIVE_ID = "CSF.SelfTest.S09.TobIneffectiveMat";

        internal const string SKILL_TOB_MISSILE_ID = "CSF.SelfTest.S09.TobMissileSkill";
        internal const string SKILL_TOB_ATTACK_ID = "CSF.SelfTest.S09.TobAttackSkill";
        internal const string SKILL_TOB_HIT_ID = "CSF.SelfTest.S09.TobHitSkill";
        internal const string SKILL_TOB_KILL_ID = "CSF.SelfTest.S09.TobKillSkill";
        internal const string SKILL_TOB_MAT_HIT_ID = "CSF.SelfTest.S09.TobMatHitSkill";
        internal const string SKILL_TOB_MAT_KILL_ID = "CSF.SelfTest.S09.TobMatKillSkill";

        /// <summary>Returns TOB's live <c>WeaponFeatures.PoleWeapon</c> or a custom-material <see cref="Weapons.Staff"/> fallback when TOB is absent.</summary>
        internal static DaggerfallUnityItem ResolveLiveTobPoleWeaponOrFallback(string materialId)
        {
            Type wfType = ModCompatHelper.FindLoadedType(ModCompatKeys.TOB_TYPE_WEAPON_FEATURES);
            object wfInstance = wfType?.GetField(ModCompatKeys.TOB_FIELD_INSTANCE, BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
            FieldInfo poleField = wfType?.GetField(ModCompatKeys.TOB_FIELD_POLE_WEAPON, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            if (wfInstance != null && poleField?.GetValue(wfInstance) is DaggerfallUnityItem livePole)
                return livePole;

            DaggerfallUnityItem fallbackStaff = ItemBuilder.CreateWeapon(Weapons.Staff, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(fallbackStaff, materialId);
            return fallbackStaff;
        }

        /// <summary>Verifies that TOB's bow trajectory <see cref="LineRenderer"/> does not use <c>Hidden/InternalErrorShader</c>.</summary>
        internal static void VerifyLiveTobLineRendererShader(List<string> issues)
        {
            Type wfType = ModCompatHelper.FindLoadedType(ModCompatKeys.TOB_TYPE_WEAPON_FEATURES);
            object wfInstance = wfType?.GetField(ModCompatKeys.TOB_FIELD_INSTANCE, BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
            FieldInfo lrField = wfType?.GetField(ModCompatKeys.TOB_FIELD_LINE_RENDERER, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            if (wfInstance == null || !(lrField?.GetValue(wfInstance) is LineRenderer lr))
                return;

            Material mat = lr.sharedMaterial;
            if (mat == null || mat.shader == null || mat.shader.name == ModCompatKeys.UNITY_SHADER_INTERNAL_ERROR)
                issues.Add($"LineRendererShaderInvalid(shader='{mat?.shader?.name ?? "null"}')");
        }

        /// <summary>Captures all item <see cref="DaggerfallUnityItem.UID"/> values currently in <paramref name="player"/>'s inventory.</summary>
        internal static HashSet<ulong> SnapshotPlayerItemUids(PlayerEntity player)
        {
            var uids = new HashSet<ulong>();
            if (player?.Items == null)
                return uids;

            for (int i = 0; i < player.Items.Count; i++)
            {
                DaggerfallUnityItem item = player.Items.GetItem(i);
                if (item != null)
                    uids.Add(item.UID);
            }
            return uids;
        }

        /// <summary>Counts inventory items whose <see cref="DaggerfallUnityItem.UID"/> was not present in <paramref name="preExistingItemUids"/>.</summary>
        internal static int CountNewlySpawnedItems(PlayerEntity player, HashSet<ulong> preExistingItemUids)
        {
            int count = 0;
            for (int i = 0; i < player.Items.Count; i++)
            {
                DaggerfallUnityItem item = player.Items.GetItem(i);
                if (item != null && !preExistingItemUids.Contains(item.UID))
                    count++;
            }
            return count;
        }

        /// <summary>Removes all items whose <see cref="DaggerfallUnityItem.UID"/> was not present in <paramref name="preExistingItemUids"/>.</summary>
        internal static void RemoveSpawnedTestItems(PlayerEntity player, HashSet<ulong> preExistingItemUids)
        {
            if (player?.Items == null)
                return;

            var toRemove = new List<DaggerfallUnityItem>();
            for (int i = 0; i < player.Items.Count; i++)
            {
                DaggerfallUnityItem item = player.Items.GetItem(i);
                if (item != null && !preExistingItemUids.Contains(item.UID))
                    toRemove.Add(item);
            }
            for (int i = 0; i < toRemove.Count; i++)
                player.Items.RemoveItem(toRemove[i]);
        }

        /// <summary>Sums stacked arrow quantities across <paramref name="player"/>'s inventory.</summary>
        internal static int CountPlayerArrows(PlayerEntity player)
        {
            if (player?.Items == null)
                return 0;

            int totalArrows = 0;
            for (int i = 0; i < player.Items.Count; i++)
            {
                DaggerfallUnityItem item = player.Items.GetItem(i);
                if (item != null && item.IsOfTemplate(ItemGroups.Weapons, (int)Weapons.Arrow))
                    totalArrows += item.stackCount;
            }
            return totalArrows;
        }

        /// <summary>Trims excess arrows added during a live test kit spawn back down to <paramref name="targetArrowCount"/>.</summary>
        internal static void TrimAddedArrows(PlayerEntity player, int targetArrowCount)
        {
            int excess = CountPlayerArrows(player) - targetArrowCount;
            if (excess <= 0 || player?.Items == null)
                return;

            for (int i = player.Items.Count - 1; i >= 0 && excess > 0; i--)
            {
                DaggerfallUnityItem item = player.Items.GetItem(i);
                if (item == null || !item.IsOfTemplate(ItemGroups.Weapons, (int)Weapons.Arrow))
                    continue;

                if (item.stackCount <= excess)
                {
                    excess -= item.stackCount;
                    player.Items.RemoveItem(item);
                }
                else
                {
                    item.stackCount -= excess;
                    excess = 0;
                }
            }
        }

        /// <summary>Registers a temporary probe skill bound to <paramref name="eventKey"/>.</summary>
        internal static void RegisterProbeSkill(string skillId, string eventKey)
        {
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = skillId,
                DisplayName = skillId,
                StartingValueMisc = 10,
                AdvancementMultiplier = 1f
            });
            SkillEventTriggerSystem.RegisterTrigger(skillId, eventKey, 1);
        }

        /// <summary>Unregisters a temporary probe skill and all of its event triggers.</summary>
        internal static void UnregisterProbeSkill(string skillId)
        {
            SkillEventTriggerSystem.UnregisterAllTriggersForSkill(skillId);
            CustomSkillRegistry.Unregister(skillId);
        }

        /// <summary>Reads the current <see cref="CustomSkillState.Uses"/> tally for <paramref name="skillId"/>.</summary>
        internal static short GetRegisteredSkillUses(string skillId)
        {
            return CustomSkillRegistry.ActiveStates.TryGetValue(skillId, out CustomSkillState state) && state != null
                ? state.Uses
                : (short)0;
        }
    }
}
