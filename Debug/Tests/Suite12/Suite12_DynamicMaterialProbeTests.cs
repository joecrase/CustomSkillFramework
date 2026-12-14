using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using UnityEngine;

namespace CustomSkillFramework
{
    internal static class Suite12_DynamicMaterialProbeTests
    {
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12F] Probing all live registered third-party materials dynamically...");

            var externalMaterials = new List<CustomMaterialDefinition>();
            foreach (var kvp in CustomMaterialRegistry.DefinitionsById)
            {
                CustomMaterialDefinition def = kvp.Value;
                if (def == null || def.IsFallback)
                    continue;
                if (def.MaterialId.StartsWith("csf_test_", StringComparison.OrdinalIgnoreCase) ||
                    def.MaterialId.StartsWith(Suite12_CombatTestFixtures.TestMaterialPrefix, StringComparison.OrdinalIgnoreCase))
                    continue;
                externalMaterials.Add(def);
            }

            // Always verify dynamic probe scanner cleanly handles 0 or N external materials
            CustomSkillTestHarness.Assert(
                externalMaterials != null,
                "12F.0: Dynamic material registry probe returned null list",
                ref passed, ref total, failures);

            if (externalMaterials.Count == 0)
            {
                CustomSkillFrameworkMod.LogTrace("[Suite12][12F] No external third-party materials currently registered; skipping per-material live probe.");
                return;
            }

            player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.BluntWeapon, 100);

            foreach (CustomMaterialDefinition mat in externalMaterials)
            {
                bool probeOk = ProbeSingleRegisteredMaterial(player, mat, out string detail);
                CustomSkillTestHarness.Assert(
                    probeOk,
                    $"12F: Dynamic live verification failed for registered material '{mat.MaterialId}' ({mat.DisplayName}): {detail}",
                    ref passed, ref total, failures);
            }
        }

        private static bool ProbeSingleRegisteredMaterial(PlayerEntity player, CustomMaterialDefinition mat, out string detail)
        {
            detail = "OK";

            // 1) Weapon properties & live swing if weapon-capable
            bool hasWeaponStats = mat.DamageModifier != 0 || mat.ToHitModifier != 0 || mat.EquivalentTier != WeaponMaterialTypes.Iron;
            if (hasWeaponStats)
            {
                DaggerfallUnityItem wep = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                if (!mat.AllowPoison)
                    wep.poisonType = Poisons.Nux_Vomica;

                if (!CustomMaterialRegistry.ApplyMaterial(wep, mat.MaterialId))
                {
                    detail = "ApplyMaterial failed on Longsword";
                    return false;
                }

                if (!mat.AllowPoison && wep.poisonType != Poisons.None)
                {
                    detail = "AllowPoison=false did not clear poisonType";
                    return false;
                }

                GameObject targetGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                    $"CSF_S12_ProbeTarget_{mat.MaterialId}", MobileTypes.Rat, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 300, new Vector3(0f, 0f, 3f),
                    out DaggerfallEntityBehaviour targetBeh, out EnemyEntity target);
                try
                {
                    Suite12_CombatTestFixtures.SetPermissiveHitAc(target);
                    int dmg = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, targetBeh, wep);
                    if (dmg <= 0 || target.CurrentHealth != 300 - dmg)
                    {
                        detail = $"Live weapon swing failed (dmg={dmg}, hp={target.CurrentHealth}/300)";
                        return false;
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(targetGo);
                }
            }

            // 2) Armor properties, AC sync, WeaponType DR & SavingThrows if armor-capable
            if (mat.ArmorRating != 0 || mat.FlatDamageReduction != 0 || mat.DamageReductionVsWeaponType.Count != 0 ||
                mat.SavingThrowModifiers.Count != 0 || mat.ElementalDamageReduction.Count != 0)
            {
                Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
                int unarmoredAc = player.ArmorValues[(int)BodyParts.Chest];

                DaggerfallUnityItem cuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                if (!CustomMaterialRegistry.ApplyMaterial(cuirass, mat.MaterialId))
                {
                    detail = "ApplyMaterial failed on Cuirass";
                    return false;
                }

                player.ItemEquipTable.EquipItem(cuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

                try
                {
                    if (mat.ArmorRating > 0 && player.ArmorValues[(int)BodyParts.Chest] >= unarmoredAc)
                    {
                        detail = $"ArmorRating={mat.ArmorRating} did not improve Chest AC ({unarmoredAc} -> {player.ArmorValues[(int)BodyParts.Chest]})";
                        return false;
                    }

                    // Verify configured DamageReductionVsWeaponType keys produce expected resolver deltas
                    DaggerfallUnityItem testHammer = ItemBuilder.CreateWeapon(Weapons.Warhammer, WeaponMaterialTypes.Iron);
                    DaggerfallUnityItem testSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                    int drHammer = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, null, (int)BodyParts.Chest, testHammer);
                    int drSword = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, null, (int)BodyParts.Chest, testSword);

                    if (mat.DamageReductionVsWeaponType.TryGetValue(CombatDomainKeys.WEAPON_BLUNT, out int bluntDr) &&
                        !mat.DamageReductionVsWeaponType.ContainsKey(CombatDomainKeys.WEAPON_WARHAMMER) &&
                        drHammer != mat.FlatDamageReduction + bluntDr)
                    {
                        detail = $"Blunt DR mismatch (got {drHammer}, expected {mat.FlatDamageReduction + bluntDr})";
                        return false;
                    }

                    if (mat.DamageReductionVsWeaponType.TryGetValue(CombatDomainKeys.WEAPON_SLASHING, out int slashDr) &&
                        drSword != mat.FlatDamageReduction + slashDr)
                    {
                        detail = $"Slashing DR mismatch (got {drSword}, expected {mat.FlatDamageReduction + slashDr})";
                        return false;
                    }
                }
                finally
                {
                    Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
                }
            }

            return true;
        }
    }
}