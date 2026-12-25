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
    /// <summary>
    /// Section 12A: Live Player-versus-Enemy physical combat verification covering
    /// material tier penetration gates, melee/ranged/unarmed/backstab damage matrices,
    /// mid-fight armor breakage, condition loss multipliers, and live kill attribution.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 12A.1   | Iron sword vs. Silver-tier Daedra-bypass custom sword | Iron deals 0 damage to Daedroth; custom sword hits
    /// 12A.2   | Melee, bow, unarmed, backstab &amp; broken custom armor | Custom DR, vulnerabilities &amp; backstab apply cleanly
    /// 12A.3   | 3x brittle vs. 0x eternal wear &amp; lethal rat swing     | Condition scales 3x/0x; Hit (+2) &amp; Kill (+5) fire
    /// </code>
    /// </remarks>
    internal static class Suite12_PlayerVsEnemyLiveTests
    {
        private const string KILL_SKILL_ID = "CSF.S12.KillListener";

        /// <summary>
        /// Executes all Section 12A live Player-versus-Enemy combat checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12A] Running Player -> Enemy live combat matrix...");

            player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.BluntWeapon, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.ShortBlade, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.Archery, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.Backstabbing, 100);

            Suite12_MaterialCatalog.RegisterPlayerVsEnemyMaterials();

            VerifyDaedrothTierPenetration(player, ref passed, ref total, failures);
            VerifyKnightCombatAndDefenseMatrix(player, ref passed, ref total, failures);
            VerifyConditionWearAndKillAttribution(player, ref passed, ref total, failures);
        }

        /// <summary>
        /// Test 12A.1: Verifies that a vanilla Iron sword deals 0 damage to a Daedric-gated
        /// <see cref="MobileTypes.Daedroth"/> while a custom Silver-tier weapon with <c>CanHitTargets = Daedra</c>
        /// penetrates and deals live HP damage.
        /// </summary>
        private static void VerifyDaedrothTierPenetration(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            DaggerfallUnityItem customSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite12_MaterialCatalog.MAT_PVE_WEP);
            DaggerfallUnityItem vanillaIronSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);

            GameObject daedrothGo = LiveCombatTestFixtures.SpawnEnemyMonster(
                "CSF_S12_Daedroth", MobileTypes.Daedroth, 400, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour daedrothBeh, out EnemyEntity daedroth, WeaponMaterialTypes.Daedric);
            try
            {
                LiveCombatTestFixtures.SetPermissiveHitAc(daedroth);
                int ironBlocked = LiveCombatTestFixtures.ExecuteLiveSwing(player, daedrothBeh, vanillaIronSword);
                int customPenetrated = LiveCombatTestFixtures.ExecuteLiveSwing(player, daedrothBeh, customSword);
                bool softMatActive = PcaoCompatBridge.IsArmorHitFormulaActive && PcaoReflectionCache.SoftMatRequireModule;
                bool ironExpectedOk = softMatActive ? (ironBlocked < customPenetrated / 3) : (ironBlocked == 0);
                int expectedHp = 400 - ironBlocked - customPenetrated;
                bool tierBypassOk = ironExpectedOk && customPenetrated > 0 && daedroth.CurrentHealth == expectedHp;

                if (!tierBypassOk)
                    Debug.LogWarning($"[12A.1-Diag] Daedroth tier penetration failed: ironBlocked={ironBlocked}, customPenetrated={customPenetrated}, hp={daedroth.CurrentHealth}/{expectedHp}, softMat={softMatActive}");

                CustomSkillTestHarness.Assert(
                    tierBypassOk,
                    $"12A.1: Live Daedroth tier penetration failed (iron={ironBlocked}, custom={customPenetrated}, hp={daedroth.CurrentHealth})",
                    ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(daedrothGo);
            }
        }

        /// <summary>
        /// Test 12A.2: Verifies custom-vs-custom, vanilla-vs-custom, custom-vs-vanilla, and
        /// vanilla-vs-vanilla damage across melee, bow, unarmed, backstab, and broken-armor states.
        /// </summary>
        private static void VerifyKnightCombatAndDefenseMatrix(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            DaggerfallUnityItem customSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite12_MaterialCatalog.MAT_PVE_WEP);
            DaggerfallUnityItem customBow = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Long_Bow, Suite12_MaterialCatalog.MAT_PVE_WEP);
            DaggerfallUnityItem vanillaIronSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            DaggerfallUnityItem vanillaSilverHammer = ItemBuilder.CreateWeapon(Weapons.Warhammer, WeaponMaterialTypes.Silver);
            vanillaSilverHammer.flags |= 0x10;
            DaggerfallUnityItem vanillaDaedricDagger = ItemBuilder.CreateWeapon(Weapons.Dagger, WeaponMaterialTypes.Daedric);
            DaggerfallUnityItem vanillaBow = ItemBuilder.CreateWeapon(Weapons.Long_Bow, WeaponMaterialTypes.Iron);

            GameObject knightGo = LiveCombatTestFixtures.SpawnEnemyClass(
                "CSF_S12_Knight", MobileTypes.Knight, 1000, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour knightBeh, out EnemyEntity knight);
            try
            {
                LiveCombatTestFixtures.SetEnemyAwareOfAttacker(knightGo, player.EntityBehaviour);
                DaggerfallUnityItem enemyCustomCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite12_MaterialCatalog.MAT_PVE_ARMOR);
                knight.ItemEquipTable.Clear();
                knight.ItemEquipTable.EquipItem(enemyCustomCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(knight);
                LiveCombatTestFixtures.SetPermissiveHitAc(knight);

                int strMod = FormulaHelper.DamageModifier(player.Stats.LiveStrength);

                int hp0 = knight.CurrentHealth;
                int customVsCustomMelee = LiveCombatTestFixtures.ExecuteLiveSwing(player, knightBeh, customSword);
                bool comboAOk = customVsCustomMelee > 0 && knight.CurrentHealth == hp0 - customVsCustomMelee;

                int hp1 = knight.CurrentHealth;
                int customVsCustomBow = LiveCombatTestFixtures.ExecuteLiveSwing(player, knightBeh, customBow);
                bool comboBOk = customVsCustomBow > 0 && knight.CurrentHealth == hp1 - customVsCustomBow;

                bool overhaulActive = SvaCompatBridge.IsActive || PcaoCompatBridge.IsArmorHitFormulaActive;
                int hammerVsCustom = LiveCombatTestFixtures.ExecuteLiveSwing(player, knightBeh, vanillaSilverHammer);
                int minHammerDmg = overhaulActive
                    ? 1
                    : (3 + strMod + vanillaSilverHammer.GetWeaponMaterialModifier() + 10);

                int daggerVsCustom = LiveCombatTestFixtures.ExecuteLiveSwing(player, knightBeh, vanillaDaedricDagger);
                // Allow modest headroom when third-party combat mods (e.g. Tome of Battle / RoleplayRealism / SVA / PCAO)
                // add skill/stance damage bonuses on top of vanilla dagger base damage
                int baseDaggerCap = Math.Max(1, 6 + strMod + vanillaDaedricDagger.GetWeaponMaterialModifier() - 41);
                int maxDaggerDmg = overhaulActive ? Math.Max(baseDaggerCap, 35) : Math.Max(baseDaggerCap, 8);

                int hp4 = knight.CurrentHealth;
                int unarmedVsCustom = LiveCombatTestFixtures.ExecuteLiveSwing(player, knightBeh, null);
                bool hammerBeatsDagger = overhaulActive || hammerVsCustom > daggerVsCustom;
                bool comboCOk = hammerVsCustom >= minHammerDmg &&
                                hammerBeatsDagger &&
                                knight.CurrentHealth == hp4 - unarmedVsCustom &&
                                daggerVsCustom <= maxDaggerDmg;

                bool prevHudOut = CombatToHitHudOverlay.IsOutgoingVisible;
                if (!prevHudOut)
                    CombatToHitHudOverlay.SetPanelsVisible(true, CombatToHitHudOverlay.IsFormulasVisible);
                int hp5 = knight.CurrentHealth;
                int backstabDmg = 0;
                LastPlayerAttackSnapshot backstabSnap = default;
                for (int b = 0; b < 25; b++)
                {
                    knight.CurrentHealth = hp5;
                    backstabDmg = LiveCombatTestFixtures.ExecuteLiveSwing(player, knightBeh, customSword, isBackstab: true);
                    backstabSnap = CombatToHitHudOverlay.GetLastAttackSnapshotForTest();
                    if (backstabSnap.BackstabTriggered)
                        break;
                }
                if (!prevHudOut)
                    CombatToHitHudOverlay.SetPanelsVisible(false, CombatToHitHudOverlay.IsFormulasVisible);
                int minBackstabDmg = SvaCompatBridge.IsActive
                    ? 1
                    : Math.Max(1, (1 + strMod - 2 + 14) * 2 - 14);
                bool backstabOk = backstabDmg >= minBackstabDmg &&
                                  backstabSnap.BackstabTriggered &&
                                  knight.CurrentHealth == hp5 - backstabDmg;

                enemyCustomCuirass.currentCondition = 0;
                int drAfterBreak = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(knight, player, (int)BodyParts.Chest, vanillaSilverHammer);
                bool brokenSuspendsOk = drAfterBreak == 0;

                knight.ItemEquipTable.UnequipItem(enemyCustomCuirass);
                DaggerfallUnityItem vanillaCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Steel);
                knight.ItemEquipTable.EquipItem(vanillaCuirass, alwaysEquip: true, playEquipSounds: false);
                LiveCombatTestFixtures.SetPermissiveHitAc(knight);

                int hp6 = knight.CurrentHealth;
                int customVsVanilla = LiveCombatTestFixtures.ExecuteLiveSwing(player, knightBeh, customSword);
                int vanillaVsVanillaMelee = LiveCombatTestFixtures.ExecuteLiveSwing(player, knightBeh, vanillaIronSword);
                int vanillaVsVanillaBow = LiveCombatTestFixtures.ExecuteLiveSwing(player, knightBeh, vanillaBow);
                bool vanillaCombosOk = customVsVanilla > 0 &&
                                       vanillaVsVanillaMelee > 0 &&
                                       vanillaVsVanillaBow > 0 &&
                                       knight.CurrentHealth == hp6 - customVsVanilla - vanillaVsVanillaMelee - vanillaVsVanillaBow;

                bool allOk = comboAOk && comboBOk && comboCOk && backstabOk && brokenSuspendsOk && vanillaCombosOk;
                if (!allOk)
                    Debug.LogWarning($"[12A.2-Diag] Knight matrix failed: cA={comboAOk}, cB={comboBOk}, cC={comboCOk}, bs={backstabOk}, brk={brokenSuspendsOk} (dr={drAfterBreak}), van={vanillaCombosOk}");

                CustomSkillTestHarness.Assert(
                    allOk,
                    $"12A.2: Player->Enemy matrix failed (cA={comboAOk}, cB={comboBOk}, cC={comboCOk} [wh={hammerVsCustom}/{minHammerDmg}, dag={daggerVsCustom}/{maxDaggerDmg}], bs={backstabOk} [dmg={backstabDmg}/{minBackstabDmg}, flag={backstabSnap.BackstabTriggered}], brk={brokenSuspendsOk}, van={vanillaCombosOk})",
                    ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(knightGo);
            }
        }
        /// <summary>
        /// Test 12A.3: Verifies <see cref="CustomMaterialDefinition.ConditionLossMultiplier"/>
        /// (3.0x brittle wear vs. 0.0x indestructible wear) and live <c>OnMaterialHit</c> /
        /// <c>OnMaterialKill</c> skill attribution on a lethal strike.
        /// </summary>
        private static void VerifyConditionWearAndKillAttribution(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            LiveCombatAssertionHelpers.RegisterTestSkillWithTriggers(
                KILL_SKILL_ID,
                "S12 Kill Listener",
                "Strength",
                ($"{EventTriggerKeys.ON_MATERIAL_HIT}:{Suite12_MaterialCatalog.MAT_PVE_BRITTLE}", 2),
                ($"{EventTriggerKeys.ON_MATERIAL_KILL}:{Suite12_MaterialCatalog.MAT_PVE_BRITTLE}", 5));

            DaggerfallUnityItem brittleSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite12_MaterialCatalog.MAT_PVE_BRITTLE);
            DaggerfallUnityItem eternalSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite12_MaterialCatalog.MAT_PVE_ETERNAL);

            GameObject ratGo = LiveCombatTestFixtures.SpawnEnemyMonster(
                "CSF_S12_FragileRat", MobileTypes.Rat, 1, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour ratBeh, out EnemyEntity rat);
            try
            {
                LiveCombatTestFixtures.SetPermissiveHitAc(rat);
                int startBrittleCond = brittleSword.currentCondition;
                int startEternalCond = eternalSword.currentCondition;
                FormulaHelper.ApplyConditionDamageThroughPhysicalHit(brittleSword, player, 40);
                FormulaHelper.ApplyConditionDamageThroughPhysicalHit(eternalSword, player, 40);
                bool wearOk = (startBrittleCond - brittleSword.currentCondition) == 12 &&
                              eternalSword.currentCondition == startEternalCond;

                ratGo.SendMessage(DfuReflectionKeys.MSG_START, SendMessageOptions.DontRequireReceiver);
                int lethalDmg = LiveCombatTestFixtures.ExecuteLiveSwing(player, ratBeh, brittleSword);
                ratGo.SendMessage(DfuReflectionKeys.MSG_UPDATE, SendMessageOptions.DontRequireReceiver);
                int recordedUses = CustomSkillRegistry.ActiveStates.TryGetValue(KILL_SKILL_ID, out CustomSkillState st) ? st.Uses : 0;

                bool allOk = wearOk && lethalDmg > 0 && rat.CurrentHealth <= 0 && recordedUses == 7;
                if (!allOk)
                    Debug.LogWarning($"[12A.3-Diag] Wear/Kill attribution failed: wearOk={wearOk} (brittleDelta={startBrittleCond - brittleSword.currentCondition}, eternalDelta={startEternalCond - eternalSword.currentCondition}), lethal={lethalDmg}, hp={rat.CurrentHealth}, uses={recordedUses}/7");

                CustomSkillTestHarness.Assert(
                    allOk,
                    $"12A.3: Condition wear or OnMaterialHit/Kill attribution failed (wearOk={wearOk}, lethal={lethalDmg}, hp={rat.CurrentHealth}, uses={recordedUses}/7)",
                    ref passed, ref total, failures);
            }
            finally
            {
                CustomSkillRegistry.Unregister(KILL_SKILL_ID);
                if (ratBeh != null && ratBeh.CorpseLootContainer != null)
                    UnityEngine.Object.DestroyImmediate(ratBeh.CorpseLootContainer.gameObject);
                UnityEngine.Object.DestroyImmediate(ratGo);
            }
        }
    }
}
