using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 12H: Exhaustive live 6-group enemy arena verification across <c>Undead</c>,
    /// <c>Daedra</c>, <c>Humanoid</c>, <c>Animal/Animals</c>, <c>Atronachs</c>, and <c>Fey</c>,
    /// confirming offensive bonuses, <c>CanHitTargets</c> tier bypass, and defensive wards never bleed across groups.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 12H.1   | Live offense, CanHitTargets &amp; defense across 6 groups | Bonuses, tier bypass &amp; wards apply only to own group
    /// </code>
    /// </remarks>
    internal static class Suite12_AllEnemyGroupsMatrixTests
    {
        /// <summary>
        /// Executes all Section 12H 6-group live enemy matrix checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12H] Running exhaustive 6-group live enemy offense/tier/defense isolation matrix...");

            bool allGroupsOk = VerifyAllEnemyGroupsLiveMatrix(player, out string groupDetail);
            if (!allGroupsOk)
                Debug.LogWarning($"[12H.1-Diag] All-enemy-groups live matrix failed: {groupDetail}");

            CustomSkillTestHarness.Assert(
                allGroupsOk,
                $"12H.1: All-enemy-groups live matrix failed: {groupDetail}",
                ref passed, ref total, failures);
        }

        private static bool VerifyAllEnemyGroupsLiveMatrix(PlayerEntity player, out string detail)
        {
            detail = "OK";
            string[] groupNames =
            {
                MonsterGroupNames.UNDEAD, MonsterGroupNames.DAEDRA, CombatDomainKeys.TARGET_HUMANOID,
                CombatDomainKeys.TARGET_HUMANOID, MonsterGroupNames.ANIMAL, MonsterGroupNames.ANIMALS,
                MonsterGroupNames.ATRONACHS, MonsterGroupNames.FEY
            };
            MobileTypes[] groupMobiles =
            {
                MobileTypes.SkeletalWarrior, MobileTypes.Daedroth, MobileTypes.Knight,
                MobileTypes.OrcWarlord, MobileTypes.Rat, MobileTypes.GrizzlyBear,
                MobileTypes.FireAtronach, MobileTypes.Spriggan
            };
            EntityTypes[] groupEntityTypes =
            {
                EntityTypes.EnemyMonster, EntityTypes.EnemyMonster, EntityTypes.EnemyClass,
                EntityTypes.EnemyMonster, EntityTypes.EnemyMonster, EntityTypes.EnemyMonster,
                EntityTypes.EnemyMonster, EntityTypes.EnemyMonster
            };

            int count = groupNames.Length;
            var arena = new EnemyGroupArena
            {
                GroupNames = groupNames,
                GroupMobiles = groupMobiles,
                GroupEntityTypes = groupEntityTypes,
                Objects = new GameObject[count],
                Behaviours = new DaggerfallEntityBehaviour[count],
                Enemies = new EnemyEntity[count]
            };

            player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 50);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.BluntWeapon, 50);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, 100);
            player.MaxHealth = Math.Max(player.MaxHealth, 2000);
            player.CurrentHealth = 2000;
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);

            try
            {
                for (int i = 0; i != count; i++)
                {
                    arena.Objects[i] = LiveCombatTestFixtures.CreateLiveEnemy(
                        new LiveCombatTestFixtures.LiveEnemySpawnRequest
                        {
                            Name = $"CSF_S12_Grp_{groupNames[i]}_{groupMobiles[i]}",
                            MobileType = groupMobiles[i],
                            EntityType = groupEntityTypes[i],
                            MinMetal = WeaponMaterialTypes.Iron,
                            MaxHealth = 2000,
                            Position = new Vector3(i * 2f, 0f, 4f)
                        },
                        out arena.Behaviours[i], out arena.Enemies[i]);

                    if (groupEntityTypes[i] == EntityTypes.EnemyMonster)
                    {
                        MobileEnemy mobCfg = arena.Enemies[i].MobileEnemy;
                        mobCfg.ID = (int)groupMobiles[i];
                        mobCfg.MinMetalToHit = WeaponMaterialTypes.Iron;
                        mobCfg.MinHealth = 2000;
                        mobCfg.MaxHealth = 2000;
                        mobCfg.MinDamage = 18;
                        mobCfg.MaxDamage = 24;
                        mobCfg.Level = 5;
                        mobCfg.LootTableKey = string.Empty;
                        arena.Enemies[i].SetEnemyCareer(mobCfg, EntityTypes.EnemyMonster);
                    }
                    else
                    {
                        arena.Enemies[i].ItemEquipTable.Clear();
                        arena.Enemies[i].Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, 100);
                    }
                }

                for (int i = 0; i != count; i++)
                    LiveCombatTestFixtures.SetEnemyAwareOfAttacker(arena.Objects[i], player.EntityBehaviour);

                for (int g = 0; g != count; g++)
                {
                    string targetGroup = groupNames[g];
                    string wepId = $"csf_s12_iso_grp_wep_{g}";
                    string armId = $"csf_s12_iso_grp_arm_{g}";
                    Suite12_MaterialCatalog.RegisterEnemyGroupPair(wepId, armId, targetGroup);

                    DaggerfallUnityItem groupSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Mace, wepId);
                    int nonMatchIdx = FindNonMatchingGroupIndex(groupNames, g);
                    if (!VerifyGroupOffenseNonBleed(player, arena, g, groupSword, out detail) ||
                        !VerifyGroupTierBypassIsolation(player, arena, g, nonMatchIdx, groupSword, out detail) ||
                        !VerifyGroupDefenseWardIsolation(player, arena, g, nonMatchIdx, armId, out detail))
                    {
                        return false;
                    }
                }
                return true;
            }
            finally
            {
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                for (int i = 0; i != count; i++)
                {
                    if (arena.Objects[i] != null)
                        UnityEngine.Object.DestroyImmediate(arena.Objects[i]);
                }
            }
        }

        private static bool IsSameTargetGroupFamily(string targetGroup, string candidateGroup)
        {
            return string.Equals(candidateGroup, targetGroup, StringComparison.OrdinalIgnoreCase) ||
                   (targetGroup.StartsWith("Animal", StringComparison.OrdinalIgnoreCase) &&
                    candidateGroup.StartsWith("Animal", StringComparison.OrdinalIgnoreCase));
        }

        private static int FindNonMatchingGroupIndex(string[] groupNames, int matchIdx)
        {
            string targetGroup = groupNames[matchIdx];
            int idx = (matchIdx + 2) % groupNames.Length;
            while (IsSameTargetGroupFamily(targetGroup, groupNames[idx]))
                idx = (idx + 1) % groupNames.Length;
            return idx;
        }

        private static bool VerifyGroupOffenseNonBleed(PlayerEntity player, EnemyGroupArena arena, int matchIdx, DaggerfallUnityItem groupSword, out string detail)
        {
            detail = "OK";
            int strMod = FormulaHelper.DamageModifier(player.Stats.LiveStrength);
            string targetGroup = arena.GroupNames[matchIdx];
            var groupPeaks = new int[arena.GroupNames.Length];

            for (int t = 0; t != arena.GroupNames.Length; t++)
            {
                int swings = t == matchIdx ? 8 : 4;
                groupPeaks[t] = LiveCombatAssertionHelpers.MeasurePeakLiveSwing(player, arena.Behaviours[t], arena.Enemies[t], groupSword, swings);
            }

            int matchingPeak = groupPeaks[matchIdx];
            int rawExpectedPeak = 1 + strMod - 5 + 50;
            bool isSprigganWithOverhaulDr = (SvaCompatBridge.IsActive || PcaoCompatBridge.IsArmorHitFormulaActive) &&
                                            arena.GroupMobiles[matchIdx] == MobileTypes.Spriggan;
            int minExpectedPeak = arena.GroupMobiles[matchIdx] == MobileTypes.SkeletalWarrior
                ? Mathf.Max(1, rawExpectedPeak / 2)
                : (isSprigganWithOverhaulDr
                    ? Mathf.Max(1, rawExpectedPeak / 3)
                    : rawExpectedPeak);

            if (matchingPeak < minExpectedPeak)
            {
                LastPlayerAttackSnapshot snap = CombatToHitHudOverlay.GetLastAttackSnapshotForTest();
                string wepCalcProv = CombatToHitHudOverlay.GetFormulaOverrideProviderTitle("CalculateWeaponAttackDamage") ?? "none";
                detail = $"{targetGroup} ({arena.GroupMobiles[matchIdx]}) weapon failed +50 bonus damage (peak={matchingPeak}, minExpected={minExpectedPeak}, strMod={strMod}, vsDmg={snap.CustomMaterialVsDamage}, extDelta={snap.ExternalDamageDelta}, extProv='{snap.ExternalDamageProvider ?? "none"}', wepCalcProv='{wepCalcProv}', raw={snap.DamageDealt})";
                return false;
            }

            int effectiveMatchPeak = isSprigganWithOverhaulDr
                ? matchingPeak * 3
                : matchingPeak;
            CustomMaterialDefinition wepDef = CustomMaterialRegistry.GetMaterialForItem(groupSword);
            for (int t = 0; t != arena.GroupNames.Length; t++)
            {
                if (IsSameTargetGroupFamily(targetGroup, arena.GroupNames[t]))
                    continue;
                int resolvedBleed = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(wepDef?.DamageVsTarget, arena.Enemies[t]);
                if (resolvedBleed != 0 || groupPeaks[t] >= effectiveMatchPeak)
                {
                    detail = $"{targetGroup} weapon bled onto {arena.GroupNames[t]} (resolved={resolvedBleed}, nonMatchPeak={groupPeaks[t]} vs matchingPeak={effectiveMatchPeak})";
                    return false;
                }
            }
            return true;
        }

        private static bool VerifyGroupTierBypassIsolation(PlayerEntity player, EnemyGroupArena arena, int matchIdx, int nonMatchIdx, DaggerfallUnityItem groupSword, out string detail)
        {
            detail = "OK";
            string targetGroup = arena.GroupNames[matchIdx];
            MobileEnemy origMatchMob = arena.Enemies[matchIdx].MobileEnemy;
            MobileEnemy origOtherMob = arena.Enemies[nonMatchIdx].MobileEnemy;
            try
            {
                player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
                MobileEnemy daedMatch = origMatchMob;
                daedMatch.MinMetalToHit = WeaponMaterialTypes.Daedric;
                arena.Enemies[matchIdx].SetEnemyCareer(daedMatch, arena.GroupEntityTypes[matchIdx]);
                MobileEnemy daedOther = origOtherMob;
                daedOther.MinMetalToHit = WeaponMaterialTypes.Daedric;
                arena.Enemies[nonMatchIdx].SetEnemyCareer(daedOther, arena.GroupEntityTypes[nonMatchIdx]);
                int canHitMatchDmg = LiveCombatAssertionHelpers.MeasurePeakLiveSwing(player, arena.Behaviours[matchIdx], arena.Enemies[matchIdx], groupSword, 4);
                int canHitOtherDmg = LiveCombatAssertionHelpers.MeasurePeakLiveSwing(player, arena.Behaviours[nonMatchIdx], arena.Enemies[nonMatchIdx], groupSword, 3);

                if (canHitMatchDmg <= 0 || canHitOtherDmg != 0)
                {
                    detail = $"{targetGroup} CanHitTargets failed Daedric tier isolation (match={canHitMatchDmg}, other={canHitOtherDmg})";
                    return false;
                }
                return true;
            }
            finally
            {
                player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 50);
                arena.Enemies[matchIdx].SetEnemyCareer(origMatchMob, arena.GroupEntityTypes[matchIdx]);
                arena.Enemies[nonMatchIdx].SetEnemyCareer(origOtherMob, arena.GroupEntityTypes[nonMatchIdx]);
            }
        }
        private static bool VerifyGroupDefenseWardIsolation(PlayerEntity player, EnemyGroupArena arena, int matchIdx, int nonMatchIdx, string armId, out string detail)
        {
            detail = "OK";
            string targetGroup = arena.GroupNames[matchIdx];
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            DaggerfallUnityItem groupCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Cuirass, armId);
            player.ItemEquipTable.EquipItem(groupCuirass, alwaysEquip: true, playEquipSounds: false);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            int wardedToHitMod = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, arena.Enemies[matchIdx], (int)BodyParts.Chest);
            int wardedDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, arena.Enemies[matchIdx], (int)BodyParts.Chest);
            int nonMatchToHitMod = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, arena.Enemies[nonMatchIdx], (int)BodyParts.Chest);
            int nonMatchDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, arena.Enemies[nonMatchIdx], (int)BodyParts.Chest);
            const int swings = 200;
            bool isEnemyClass = arena.GroupEntityTypes[matchIdx] == EntityTypes.EnemyClass;
            DaggerfallUnityItem attackerWep = isEnemyClass ? ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron) : null;
            short attackerSkill = PcaoCompatBridge.IsArmorHitFormulaActive ? (short)35 : (short)100;
            arena.Enemies[matchIdx].Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, attackerSkill);
            arena.Enemies[matchIdx].Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, attackerSkill);
            LiveCombatTestFixtures.SetUniformArmorValues(player, 15);
            int matchingGroupHits = LiveCombatAssertionHelpers.CountSimulatedHits(arena.Enemies[matchIdx], player, attackerWep, swings);
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            int unwardedToHitMod = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, arena.Enemies[matchIdx], (int)BodyParts.Chest);
            LiveCombatTestFixtures.SetUniformArmorValues(player, 15);
            int unwardedGroupHits = LiveCombatAssertionHelpers.CountSimulatedHits(arena.Enemies[matchIdx], player, attackerWep, swings);
            if (wardedToHitMod != -50 || wardedDr != 15 || nonMatchToHitMod != 0 || nonMatchDr != 0 || unwardedToHitMod != 0 || matchingGroupHits >= unwardedGroupHits)
            {
                detail = $"{targetGroup} ({arena.GroupMobiles[matchIdx]}) armor ward check failed (toHit={wardedToHitMod}/{unwardedToHitMod}, dr={wardedDr}/15, nonMatch=[{nonMatchToHitMod},{nonMatchDr}], hits={matchingGroupHits}/{swings} vs {unwardedGroupHits}/{swings}, wep='{attackerWep?.shortName ?? "null"}', pcao={PcaoCompatBridge.IsArmorHitFormulaActive})";
                return false;
            }


            return true;
        }
    }
}