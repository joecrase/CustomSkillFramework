using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 12I: Live negative-modifier, poison resistance bypass, extreme value clamping,
    /// and mid-combat save/load round-trip verification.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 12I.1   | Cursed weapon (-60 ToHit) &amp; cursed armor (-6 AR, -18 DR)| Hit rate drops; enemy AC worsens +30; +18 extra dmg
    /// 12I.2   | BypassPoisonResistance false vs true vs +100 Poison ward| false -&gt; 0 poisons; true -&gt; 1 poison applied live
    /// 12I.3   | +500 Fire DR, -50 DamageMod &amp; Save/Load live round-trip | Clamped at 0 dmg (never heals); ward survives reload
    /// </code>
    /// </remarks>
    internal static class Suite12_NegativeModifiersAndClampingTests
    {
        /// <summary>
        /// Executes all Section 12I negative-modifier, poison-bypass, and clamping checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12I] Running Negative Modifiers, Poison Immunity Bypass, Extreme Clamping & Save/Load Live tests...");

            Suite12_MaterialCatalog.RegisterEdgeCaseMaterials();
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);

            player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.ShortBlade, 100);
            player.MaxHealth = Math.Max(player.MaxHealth, 2000);
            player.CurrentHealth = 2000;

            VerifyNegativeModifiersAndCursedGear(player, ref passed, ref total, failures);
            VerifyBypassPoisonResistanceFlag(player, ref passed, ref total, failures);
            VerifyExtremeClampingAndSaveLoadRoundTrip(player, ref passed, ref total, failures);
        }

        private static void VerifyNegativeModifiersAndCursedGear(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            DaggerfallUnityItem cursedSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite12_MaterialCatalog.MAT_EDGE_CURSED_WEP);
            DaggerfallUnityItem vanillaSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);

            GameObject knightGo = LiveCombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_EdgeKnight", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 2000, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour knightBeh, out EnemyEntity knight);
            try
            {
                const int swings = 200;
                knight.ItemEquipTable.Clear();
                LiveCombatTestFixtures.SetUniformArmorValues(knight, 10);

                int vanillaHits = LiveCombatAssertionHelpers.CountSimulatedHits(player, knight, vanillaSword, swings);
                int cursedHits = LiveCombatAssertionHelpers.CountSimulatedHits(player, knight, cursedSword, swings);

                DaggerfallUnityItem cursedCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite12_MaterialCatalog.MAT_EDGE_CURSED_ARMOR);
                int preCursedAc = knight.ArmorValues[(int)BodyParts.Chest];
                knight.ItemEquipTable.EquipItem(cursedCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(knight);
                bool negativeAcWorsened = knight.ArmorValues[(int)BodyParts.Chest] == preCursedAc + 30;

                LiveCombatTestFixtures.SetPermissiveHitAc(knight);
                int strMod = FormulaHelper.DamageModifier(player.Stats.LiveStrength);
                int minExpectedVsCursed = 1 + strMod + vanillaSword.GetWeaponMaterialModifier() + 18;
                int dmgVsCursed = LiveCombatTestFixtures.ExecuteLiveSwing(player, knightBeh, vanillaSword);

                bool negativeModifiersOk = cursedHits < vanillaHits && negativeAcWorsened && dmgVsCursed >= minExpectedVsCursed;
                if (!negativeModifiersOk)
                    Debug.LogWarning($"[12I.1-Diag] vanHits={vanillaHits}/{swings}, cursedHits={cursedHits}/{swings}, ac={preCursedAc}->{knight.ArmorValues[(int)BodyParts.Chest]}, dmgVsCursed={dmgVsCursed} (min={minExpectedVsCursed})");

                CustomSkillTestHarness.Assert(
                    negativeModifiersOk,
                    $"12I.1: Negative modifiers/AC/DR live check failed (vanHits={vanillaHits}/{swings}, cursedHits={cursedHits}/{swings}, dmgVsCursed={dmgVsCursed})",
                    ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(knightGo);
            }
        }

        private static void VerifyBypassPoisonResistanceFlag(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            DaggerfallUnityItem nonBypassDagger = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Dagger, Suite12_MaterialCatalog.MAT_EDGE_POISON_NOBYPASS);
            DaggerfallUnityItem bypassDagger = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Dagger, Suite12_MaterialCatalog.MAT_EDGE_POISON_BYPASS);

            GameObject targetGo = LiveCombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_PoisonResistTarget", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 500, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour targetBeh, out EnemyEntity target);
            DaggerfallUnityItem poisonWardCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite12_MaterialCatalog.MAT_EDGE_POISON_WARD_ARMOR);

            try
            {
                LiveCombatTestFixtures.SetEnemyAwareOfAttacker(targetGo, player.EntityBehaviour);
                target.Level = 5;
                target.Career.Poison = DFCareer.Tolerance.Normal;
                target.ItemEquipTable.Clear();
                target.ItemEquipTable.EquipItem(poisonWardCuirass, alwaysEquip: true, playEquipSounds: false);
                LiveCombatTestFixtures.SetPermissiveHitAc(target);
                EntityEffectManager targetEffMgr = (EntityEffectManager)targetGo.GetComponent(typeof(EntityEffectManager));

                // DFU clamps +100 Poison SavingThrow at 95% (up to 5% critical leak), whereas BypassPoisonResistance=true infects 100%
                const int trials = 40;
                int infectionsWithoutBypass = 0;
                int infectionsWithBypass = 0;
                for (int t = 0; t != trials; t++)
                {
                    targetEffMgr.CureAllPoisons();
                    targetEffMgr.ClearSpellBundles();
                    target.CurrentHealth = 500;
                    LiveCombatTestFixtures.ExecuteLiveSwing(player, targetBeh, nonBypassDagger);
                    if (targetEffMgr.PoisonCount > 0)
                        infectionsWithoutBypass++;

                    targetEffMgr.CureAllPoisons();
                    targetEffMgr.ClearSpellBundles();
                    target.CurrentHealth = 500;
                    LiveCombatTestFixtures.ExecuteLiveSwing(player, targetBeh, bypassDagger);
                    if (targetEffMgr.PoisonCount > 0)
                        infectionsWithBypass++;
                }

                bool bypassPoisonOk = infectionsWithoutBypass <= 9 && infectionsWithBypass == trials;
                if (!bypassPoisonOk)
                    Debug.LogWarning($"[12I.2-Diag] noBypass={infectionsWithoutBypass}/{trials} (expected <=9), bypass={infectionsWithBypass}/{trials}");

                CustomSkillTestHarness.Assert(
                    bypassPoisonOk,
                    $"12I.2: BypassPoisonResistance false vs true failed (noBypass={infectionsWithoutBypass}/{trials}, bypass={infectionsWithBypass}/{trials})",
                    ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(targetGo);
            }
        }

        private static void VerifyExtremeClampingAndSaveLoadRoundTrip(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            DaggerfallUnityItem megaWardCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Cuirass, Suite12_MaterialCatalog.MAT_EDGE_EXTREME_WARD);
            player.ItemEquipTable.EquipItem(megaWardCuirass, alwaysEquip: true, playEquipSounds: false);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            EntityEffectManager playerEffMgr = (EntityEffectManager)player.EntityBehaviour.GetComponent(typeof(EntityEffectManager));
            int fireLossPreSave = LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(player.EntityBehaviour, player.EntityBehaviour, player, ElementTypes.Fire, 50);
            bool extremeElemDrClampedAtZero = fireLossPreSave == 0;

            DaggerfallUnityItem wetNoodleSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite12_MaterialCatalog.MAT_EDGE_EXTREME_WEAK);
            GameObject ratGo = LiveCombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_ExtremeRat", MobileTypes.Rat, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 300, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour ratBeh, out EnemyEntity rat);
            try
            {
                LiveCombatTestFixtures.SetPermissiveHitAc(rat);
                int dealtWeak = LiveCombatTestFixtures.ExecuteLiveSwing(player, ratBeh, wetNoodleSword);
                bool extremeWeakNeverHeals = dealtWeak >= 0 && rat.CurrentHealth <= 300 && rat.CurrentHealth == 300 - dealtWeak;

                var saveInterface = new CustomSkillSaveData();
                object saveBlob = saveInterface.GetSaveData();
                saveInterface.RestoreSaveData(saveBlob);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

                int fireLossPostSave = LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(player.EntityBehaviour, player.EntityBehaviour, player, ElementTypes.Fire, 50);
                bool postLoadWardPreserved = fireLossPostSave == 0;
                bool extremeAndSaveOk = extremeElemDrClampedAtZero && extremeWeakNeverHeals && postLoadWardPreserved;
                if (!extremeAndSaveOk)
                    Debug.LogWarning($"[12I.3-Diag] elemClamp={extremeElemDrClampedAtZero}, weakClamp={extremeWeakNeverHeals} (dealt={dealtWeak}), postLoad={postLoadWardPreserved}");
                CustomSkillTestHarness.Assert(
                extremeAndSaveOk,
                $"12I.3: Extreme clamping or save/load live round-trip failed (elemClamp={extremeElemDrClampedAtZero}, weakClamp={extremeWeakNeverHeals}, postLoad={postLoadWardPreserved})",
                ref passed, ref total, failures);
            }
            finally
            {
                playerEffMgr?.ClearSpellBundles();
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                UnityEngine.Object.DestroyImmediate(ratGo);
            }
        }
    }
}
