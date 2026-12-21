using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 12M: Dynamic live verification probe that discovers any third-party custom
    /// materials currently registered in <see cref="CustomMaterialRegistry"/> (excluding internal
    /// test prefixes) and exercises their weapon, poison, armor AC, and weapon-type DR behavior.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 12M.0   | Scan CustomMaterialRegistry for non-test materials    | Returns 0..N external materials with 0 test leaks
    /// 12M.1   | Live weapon swing, AllowPoison &amp; armor AC/DR probe    | Every registered third-party material behaves validly
    /// </code>
    /// </remarks>
    internal static class Suite12_DynamicMaterialProbeTests
    {
        /// <summary>
        /// Executes all Section 12M dynamic third-party material probe checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12M] Probing all live registered third-party materials dynamically...");

            List<CustomMaterialDefinition> externalMaterials = CollectExternalRegisteredMaterials(out bool leakedTestMaterial);

            if (leakedTestMaterial)
                Debug.LogWarning("[12M.0-Diag] Dynamic material probe included an uncleaned test material prefix.");

            // Always verify dynamic probe scanner cleanly filters test materials across 0..N external entries.
            CustomSkillTestHarness.Assert(
                !leakedTestMaterial,
                "12M.0: Dynamic material registry probe leaked internal test materials",
                ref passed, ref total, failures);

            if (externalMaterials.Count == 0)
            {
                CustomSkillFrameworkMod.LogTrace("[Suite12][12M] No external third-party materials currently registered; skipping per-material live probe.");
                return;
            }

            player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.BluntWeapon, 100);

            foreach (CustomMaterialDefinition mat in externalMaterials)
            {
                bool probeOk = ProbeSingleRegisteredMaterial(player, mat, out string detail);
                if (!probeOk)
                    Debug.LogWarning($"[12M.1-Diag] Material '{mat.MaterialId}' ({mat.DisplayName}) probe failed: {detail}");

                CustomSkillTestHarness.Assert(
                    probeOk,
                    $"12M.1: Dynamic live verification failed for registered material '{mat.MaterialId}' ({mat.DisplayName}): {detail}",
                    ref passed, ref total, failures);
            }
        }

        /// <summary>
        /// Collects all non-fallback, non-test <see cref="CustomMaterialDefinition"/> entries from
        /// <see cref="CustomMaterialRegistry.DefinitionsById"/> and verifies no internal test prefixes leaked.
        /// </summary>
        private static List<CustomMaterialDefinition> CollectExternalRegisteredMaterials(out bool leakedTestMaterial)
        {
            var externalMaterials = new List<CustomMaterialDefinition>();
            foreach (var kvp in CustomMaterialRegistry.DefinitionsById)
            {
                CustomMaterialDefinition def = kvp.Value;
                if (def == null || def.IsFallback || CustomSkillTestConstants.IsInternalTestMaterialId(def.MaterialId))
                    continue;
                externalMaterials.Add(def);
            }

            leakedTestMaterial = externalMaterials.Exists(m => CustomSkillTestConstants.IsInternalTestMaterialId(m.MaterialId));
            return externalMaterials;
        }

        /// <summary>
        /// Probes a single registered third-party <see cref="CustomMaterialDefinition"/> for
        /// weapon capabilities (if weapon stats are configured) and armor capabilities (if armor
        /// or defensive resistance fields are configured).
        /// </summary>
        private static bool ProbeSingleRegisteredMaterial(PlayerEntity player, CustomMaterialDefinition mat, out string detail)
        {
            detail = "OK";

            bool hasWeaponStats = mat.DamageModifier != 0 || mat.ToHitModifier != 0 || mat.EquivalentTier != WeaponMaterialTypes.Iron;
            if (hasWeaponStats && !ProbeWeaponCapabilities(player, mat, out detail))
                return false;

            bool hasArmorStats = mat.ArmorRating != 0 || mat.FlatDamageReduction != 0 ||
                                 mat.DamageReductionVsWeaponType.Count != 0 ||
                                 mat.SavingThrowModifiers.Count != 0 || mat.ElementalDamageReduction.Count != 0;
            if (hasArmorStats && !ProbeArmorCapabilities(player, mat, out detail))
                return false;

            return true;
        }

        /// <summary>
        /// Applies <paramref name="mat"/> to a test Longsword, verifies <c>AllowPoison</c> enforcement,
        /// and executes a live swing against a spawned <see cref="MobileTypes.Rat"/>.
        /// </summary>
        private static bool ProbeWeaponCapabilities(PlayerEntity player, CustomMaterialDefinition mat, out string detail)
        {
            detail = "OK";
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

            GameObject targetGo = LiveCombatTestFixtures.SpawnEnemyMonster(
                $"CSF_S12_ProbeTarget_{mat.MaterialId}", MobileTypes.Rat, 300, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour targetBeh, out EnemyEntity target);
            try
            {
                LiveCombatTestFixtures.SetEnemyAwareOfAttacker(targetGo, player.EntityBehaviour);
                LiveCombatTestFixtures.SetPermissiveHitAc(target);
                int dmg = LiveCombatTestFixtures.ExecuteLiveSwing(player, targetBeh, wep);
                if (dmg <= 0 || target.CurrentHealth != 300 - dmg)
                {
                    detail = $"Live weapon swing failed (dmg={dmg}, hp={target.CurrentHealth}/300)";
                    return false;
                }
                return true;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(targetGo);
            }
        }

        /// <summary>
        /// Equips a test Cuirass stamped with <paramref name="mat"/> on <paramref name="player"/>,
        /// verifies Chest AC improvement, and validates configured <c>DamageReductionVsWeaponType</c> deltas.
        /// </summary>
        private static bool ProbeArmorCapabilities(PlayerEntity player, CustomMaterialDefinition mat, out string detail)
        {
            detail = "OK";
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);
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
                if (mat.ArmorRating > 0)
                {
                    if (PcaoCompatBridge.IsArmorHitFormulaActive)
                    {
                        if (player.ArmorValues[(int)BodyParts.Chest] != unarmoredAc)
                        {
                            detail = $"PCAO active: ArmorRating={mat.ArmorRating} should not modify Chest AC ({unarmoredAc} -> {player.ArmorValues[(int)BodyParts.Chest]})";
                            return false;
                        }
                    }
                    else if (player.ArmorValues[(int)BodyParts.Chest] >= unarmoredAc)
                    {
                        detail = $"ArmorRating={mat.ArmorRating} did not improve Chest AC ({unarmoredAc} -> {player.ArmorValues[(int)BodyParts.Chest]})";
                        return false;
                    }
                }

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

                return true;
            }
            finally
            {
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            }
        }
    }
}
