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
        private const string MAT_PVE_WEP = "csf_s12_pve_wep";
        private const string MAT_PVE_ARMOR = "csf_s12_pve_armor";
        private const string MAT_PVE_BRITTLE = "csf_s12_pve_brittle";
        private const string MAT_PVE_ETERNAL = "csf_s12_pve_eternal";

        /// <summary>
        /// Executes all Section 12A live Player-versus-Enemy combat checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12A] Running Player -> Enemy live combat matrix (Melee, Ranged, Unarmed, Backstab, Condition, Kills)...");

            // Set player combat skills to 100 so live swings hit reliably without random miss streaks.
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.BluntWeapon, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.ShortBlade, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.Archery, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.Backstabbing, 100);

            RegisterPlayerVsEnemyMaterials();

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
            DaggerfallUnityItem customSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(customSword, MAT_PVE_WEP);
            DaggerfallUnityItem vanillaIronSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);

            GameObject daedrothGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_Daedroth", MobileTypes.Daedroth, EntityTypes.EnemyMonster, WeaponMaterialTypes.Daedric, 400, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour daedrothBeh, out EnemyEntity daedroth);
            try
            {
                Suite12_CombatTestFixtures.SetPermissiveHitAc(daedroth);
                int ironBlocked = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, daedrothBeh, vanillaIronSword);
                int customPenetrated = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, daedrothBeh, customSword);
                bool tierBypassOk = ironBlocked == 0 && customPenetrated > 0 && daedroth.CurrentHealth == 400 - customPenetrated;

                if (!tierBypassOk)
                    Debug.LogWarning($"[12A.1-Diag] Daedroth tier penetration failed: ironBlocked={ironBlocked}, customPenetrated={customPenetrated}, hp={daedroth.CurrentHealth}");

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
            DaggerfallUnityItem customSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(customSword, MAT_PVE_WEP);
            DaggerfallUnityItem customBow = ItemBuilder.CreateWeapon(Weapons.Long_Bow, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(customBow, MAT_PVE_WEP);
            DaggerfallUnityItem vanillaIronSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            DaggerfallUnityItem vanillaSilverHammer = ItemBuilder.CreateWeapon(Weapons.Warhammer, WeaponMaterialTypes.Silver);
            vanillaSilverHammer.flags |= 0x10;
            DaggerfallUnityItem vanillaDaedricDagger = ItemBuilder.CreateWeapon(Weapons.Dagger, WeaponMaterialTypes.Daedric);
            DaggerfallUnityItem vanillaBow = ItemBuilder.CreateWeapon(Weapons.Long_Bow, WeaponMaterialTypes.Iron);

            GameObject knightGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_Knight", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 1000, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour knightBeh, out EnemyEntity knight);
            try
            {
                DaggerfallUnityItem enemyCustomCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(enemyCustomCuirass, MAT_PVE_ARMOR);
                knight.ItemEquipTable.Clear();
                knight.ItemEquipTable.EquipItem(enemyCustomCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(knight);
                Suite12_CombatTestFixtures.SetPermissiveHitAc(knight);

                int strMod = FormulaHelper.DamageModifier(player.Stats.LiveStrength);

                // Combo A & B: Custom Melee Sword & Custom Bow vs Custom Armor
                int hp0 = knight.CurrentHealth;
                int customVsCustomMelee = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, knightBeh, customSword);
                bool comboAOk = customVsCustomMelee > 0 && knight.CurrentHealth == hp0 - customVsCustomMelee;

                int hp1 = knight.CurrentHealth;
                int customVsCustomBow = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, knightBeh, customBow);
                bool comboBOk = customVsCustomBow > 0 && knight.CurrentHealth == hp1 - customVsCustomBow;

                // Combo C: Vanilla Weapons & Unarmed vs Custom Armor (Vulnerabilities & Resistances)
                int hammerVsCustom = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, knightBeh, vanillaSilverHammer);
                int minHammerDmg = 3 + strMod + vanillaSilverHammer.GetWeaponMaterialModifier() + 10;

                int daggerVsCustom = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, knightBeh, vanillaDaedricDagger);
                int maxDaggerDmg = Math.Max(1, 6 + strMod + vanillaDaedricDagger.GetWeaponMaterialModifier() - 41);

                int hp4 = knight.CurrentHealth;
                int unarmedVsCustom = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, knightBeh, null);
                bool comboCOk = hammerVsCustom >= minHammerDmg &&
                                knight.CurrentHealth == hp4 - unarmedVsCustom &&
                                daggerVsCustom <= maxDaggerDmg;

                // Combo D: Live Backstab against Custom Armor + HUD Backstab Flag Verification
                bool prevHudOut = CombatToHitHudOverlay.IsOutgoingVisible;
                if (!prevHudOut)
                    CombatToHitHudOverlay.SetPanelsVisible(true, CombatToHitHudOverlay.IsFormulasVisible);
                int hp5 = knight.CurrentHealth;
                int backstabDmg = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, knightBeh, customSword, isBackstab: true);
                LastPlayerAttackSnapshot backstabSnap = CombatToHitHudOverlay.GetLastAttackSnapshotForTest();
                if (!prevHudOut)
                    CombatToHitHudOverlay.SetPanelsVisible(false, CombatToHitHudOverlay.IsFormulasVisible);
                int minBackstabDmg = (1 + strMod + 14) * 3 - 13;
                bool backstabOk = backstabDmg >= minBackstabDmg &&
                                  backstabSnap.BackstabTriggered &&
                                  knight.CurrentHealth == hp5 - backstabDmg;

                // Combo E: Breaking enemy custom armor mid-fight (currentCondition = 0) suspends all custom DR
                enemyCustomCuirass.currentCondition = 0;
                int drAfterBreak = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(knight, player, (int)BodyParts.Chest, vanillaSilverHammer);
                bool brokenSuspendsOk = drAfterBreak == 0;

                // Combo F & G: Custom & Pure Vanilla Weapons vs Pure Vanilla Enemy
                knight.ItemEquipTable.UnequipItem(enemyCustomCuirass);
                DaggerfallUnityItem vanillaCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Steel);
                knight.ItemEquipTable.EquipItem(vanillaCuirass, alwaysEquip: true, playEquipSounds: false);
                Suite12_CombatTestFixtures.SetPermissiveHitAc(knight);

                int hp6 = knight.CurrentHealth;
                int customVsVanilla = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, knightBeh, customSword);
                int vanillaVsVanillaMelee = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, knightBeh, vanillaIronSword);
                int vanillaVsVanillaBow = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, knightBeh, vanillaBow);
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
            CustomSkillRegistry.Unregister(KILL_SKILL_ID);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, KILL_SKILL_ID },
                { SkillDefinitionKeys.DISPLAY_NAME, "S12 Kill Listener" },
                { SkillDefinitionKeys.GOVERNING_STAT, "Strength" },
                {
                    SkillDefinitionKeys.TRIGGERS, new List<Dictionary<string, object>>
                    {
                        new Dictionary<string, object> { { SkillDefinitionKeys.EVENT_KEY, $"{EventTriggerKeys.ON_MATERIAL_HIT}:{MAT_PVE_BRITTLE}" }, { SkillDefinitionKeys.FLAT_AMOUNT, 2 } },
                        new Dictionary<string, object> { { SkillDefinitionKeys.EVENT_KEY, $"{EventTriggerKeys.ON_MATERIAL_KILL}:{MAT_PVE_BRITTLE}" }, { SkillDefinitionKeys.FLAT_AMOUNT, 5 } }
                    }
                }
            }, out bool _);

            DaggerfallUnityItem brittleSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(brittleSword, MAT_PVE_BRITTLE);
            DaggerfallUnityItem eternalSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(eternalSword, MAT_PVE_ETERNAL);

            GameObject ratGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_FragileRat", MobileTypes.Rat, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 1, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour ratBeh, out EnemyEntity rat);
            try
            {
                Suite12_CombatTestFixtures.SetPermissiveHitAc(rat);
                int startBrittleCond = brittleSword.currentCondition;
                int startEternalCond = eternalSword.currentCondition;
                FormulaHelper.ApplyConditionDamageThroughPhysicalHit(brittleSword, player, 40);
                FormulaHelper.ApplyConditionDamageThroughPhysicalHit(eternalSword, player, 40);
                bool wearOk = (startBrittleCond - brittleSword.currentCondition) == 12 &&
                              eternalSword.currentCondition == startEternalCond;

                ratGo.SendMessage(DfuReflectionKeys.MSG_START, SendMessageOptions.DontRequireReceiver);
                int lethalDmg = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, ratBeh, brittleSword);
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

        /// <summary>
        /// Registers the four temporary custom materials (<c>Aetherblade</c>, <c>Prismplate</c>,
        /// <c>Glassedge</c>, and <c>Stariron</c>) exercised across Section 12A.
        /// </summary>
        private static void RegisterPlayerVsEnemyMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_PVE_WEP,
                DisplayName = "Aetherblade",
                EquivalentTier = WeaponMaterialTypes.Silver,
                CanHitTargets = new List<string> { MonsterGroupNames.DAEDRA },
                DamageModifier = 6,
                ToHitModifier = 100,
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { MonsterGroupNames.DAEDRA, 8 },
                    { CombatDomainKeys.TARGET_HUMANOID, 8 }
                }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_PVE_ARMOR,
                DisplayName = "Prismplate",
                ArmorRating = 10,
                FlatDamageReduction = 3,
                DefenseStackMode = DefenseStackMode.PerPiece,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.TARGET_HUMANOID, 4 }
                },
                DamageReductionVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.WEAPON_WARHAMMER, -12 },
                    { CombatDomainKeys.WEAPON_BLUNT, -6 },
                    { CombatDomainKeys.WEAPON_SLASHING, 6 },
                    { CombatDomainKeys.WEAPON_PIERCING, 4 },
                    { CombatDomainKeys.WEAPON_UNARMED, 5 }
                },
                DamageReductionVsMaterial = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.MATERIAL_SILVER, -5 },
                    { CombatDomainKeys.MATERIAL_DAEDRIC, 30 }
                }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_PVE_BRITTLE,
                DisplayName = "Glassedge",
                DamageModifier = 12,
                ToHitModifier = 100,
                ConditionLossMultiplier = 3.0f
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_PVE_ETERNAL,
                DisplayName = "Stariron",
                ConditionLossMultiplier = 0.0f
            });
        }
    }
}