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
    /// Section 12E: Live physical hit-chance modifier and material tier bypass verification
    /// covering <c>ToHitVsTarget</c>, <c>DefenseToHitVsTarget</c>/<c>WeaponType</c>/<c>Material</c>,
    /// <c>CanHitTiers</c>, and <c>IgnoreMaterialCheck</c>.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 12E.1   | 60 swings comparing ToHitVsTarget &amp; DefenseToHitVs*   | Hit rates shift higher with ToHit &amp; lower vs Evasion
    /// 12E.2   | CanHitTiers=[Daedric] &amp; IgnoreMaterialCheck vs Daedroth | Both Iron-base custom swords deal live HP damage
    /// </code>
    /// </remarks>
    internal static class Suite12_HitChanceAndTierBypassTests
    {
        /// <summary>
        /// Executes all Section 12E hit-chance and tier-bypass checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12E] Running HitChance (ToHitVsTarget / DefenseToHitVs*), CanHitTiers & IgnoreMaterialCheck tests...");

            Suite12_MaterialCatalog.RegisterRemainingFieldMaterials();
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 50);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.BluntWeapon, 50);

            VerifyToHitAndDefenseEvasion(player, ref passed, ref total, failures);
            VerifyTierAndIgnoreMaterialBypass(player, ref passed, ref total, failures);
        }

        private static void VerifyToHitAndDefenseEvasion(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            DaggerfallUnityItem accSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite12_MaterialCatalog.MAT_HIT_ACC_WEP);
            DaggerfallUnityItem vanillaSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            DaggerfallUnityItem vanillaSilverHammer = ItemBuilder.CreateWeapon(Weapons.Warhammer, WeaponMaterialTypes.Silver);
            vanillaSilverHammer.flags |= 0x10;

            GameObject knightGo = LiveCombatTestFixtures.SpawnEnemyClass(
                "CSF_S12_HitKnight", MobileTypes.Knight, 5000, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour _, out EnemyEntity knight);

            DFCareer.Skills[] wepSkills =
            {
                DFCareer.Skills.LongBlade, DFCareer.Skills.ShortBlade, DFCareer.Skills.BluntWeapon,
                DFCareer.Skills.Axe, DFCareer.Skills.Archery, DFCareer.Skills.HandToHand
            };
            int[] savedSkills = new int[wepSkills.Length];
            for (int i = 0; i < wepSkills.Length; i++)
            {
                savedSkills[i] = player.Skills.GetPermanentSkillValue(wepSkills[i]);
                player.Skills.SetPermanentSkillValue(wepSkills[i], 5);
            }

            try
            {
                // Use 200 simulated swings per comparison (>5 sigma separation across DFU's 5%..95% hit clamp)
                const int swings = 200;
                knight.ItemEquipTable.Clear();
                LiveCombatTestFixtures.SetUniformArmorValues(knight, 40);
                int vanillaHits = LiveCombatAssertionHelpers.CountSimulatedHits(player, knight, vanillaSword, swings);
                int accHits = LiveCombatAssertionHelpers.CountSimulatedHits(player, knight, accSword, swings);

                DaggerfallUnityItem evadeCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite12_MaterialCatalog.MAT_HIT_EVADE_ARMOR);
                knight.ItemEquipTable.EquipItem(evadeCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(knight);

                int accHitsVsEvade = LiveCombatAssertionHelpers.CountSimulatedHits(player, knight, accSword, swings);
                player.Skills.SetPermanentSkillValue(DFCareer.Skills.BluntWeapon, 55);
                int silverHammerHitsVsEvade = LiveCombatAssertionHelpers.CountSimulatedHits(player, knight, vanillaSilverHammer, swings);

                knight.ItemEquipTable.UnequipItem(evadeCuirass);
                LiveCombatTestFixtures.SetUniformArmorValues(knight, 40);
                int silverHammerHitsUnarmored = LiveCombatAssertionHelpers.CountSimulatedHits(player, knight, vanillaSilverHammer, swings);

                bool hitChanceOk = accHits > vanillaHits &&
                                   accHitsVsEvade < accHits &&
                                   silverHammerHitsVsEvade < silverHammerHitsUnarmored;
                if (!hitChanceOk)
                    Debug.LogWarning($"[12E.1-Diag] van={vanillaHits}/{swings}, acc={accHits}/{swings}, accVsEvade={accHitsVsEvade}/{swings}, agHammer={silverHammerHitsUnarmored}/{swings} -> vsEvade={silverHammerHitsVsEvade}/{swings}");

                CustomSkillTestHarness.Assert(
                    hitChanceOk,
                    $"12E.1: Live ToHitVsTarget / DefenseToHitVs* statistical verification failed (van={vanillaHits}/{swings}, acc={accHits}/{swings}, accVsEvade={accHitsVsEvade}/{swings}, agHammer={silverHammerHitsUnarmored}/{swings} -> vsEvade={silverHammerHitsVsEvade}/{swings})",
                    ref passed, ref total, failures);
            }
            finally
            {
                for (int i = 0; i < wepSkills.Length; i++)
                    player.Skills.SetPermanentSkillValue(wepSkills[i], (short)savedSkills[i]);
                UnityEngine.Object.DestroyImmediate(knightGo);
            }
        }

        private static void VerifyTierAndIgnoreMaterialBypass(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            DaggerfallUnityItem tierBypassSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite12_MaterialCatalog.MAT_HIT_TIER_WEP);
            DaggerfallUnityItem ignoreCheckSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite12_MaterialCatalog.MAT_HIT_IGNORE_WEP);

            GameObject daedrothGo = LiveCombatTestFixtures.SpawnEnemyMonster(
                "CSF_S12_TierDaedroth", MobileTypes.Daedroth, 500, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour daedrothBeh, out EnemyEntity daedroth, WeaponMaterialTypes.Daedric);
            try
            {
                LiveCombatTestFixtures.SetPermissiveHitAc(daedroth);
                int hp0 = daedroth.CurrentHealth;
                int dmgCanHitTier = LiveCombatTestFixtures.ExecuteLiveSwing(player, daedrothBeh, tierBypassSword);
                int hp1 = daedroth.CurrentHealth;
                int dmgIgnoreCheck = LiveCombatTestFixtures.ExecuteLiveSwing(player, daedrothBeh, ignoreCheckSword);
                bool tierOk = dmgCanHitTier > 0 && hp1 == hp0 - dmgCanHitTier &&
                              dmgIgnoreCheck > 0 && daedroth.CurrentHealth == hp1 - dmgIgnoreCheck;
                if (!tierOk)
                    Debug.LogWarning($"[12E.2-Diag] tierDmg={dmgCanHitTier}, ignoreDmg={dmgIgnoreCheck}, daedrothHp={daedroth.CurrentHealth}/{hp0}, minMetal={daedroth.MinMetalToHit}");

                CustomSkillTestHarness.Assert(
                    tierOk,
                    $"12E.2: CanHitTiers / IgnoreMaterialCheck live Daedroth check failed (tierDmg={dmgCanHitTier}, ignoreDmg={dmgIgnoreCheck})",
                    ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(daedrothGo);
            }
        }
    }
}
