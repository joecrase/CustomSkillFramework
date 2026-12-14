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
    internal static class Suite12_PlayerVsEnemyLiveTests
    {
        private const string KILL_SKILL_ID = "CSF.S12.KillListener";
        private const string MAT_PVE_WEP = "csf_s12_pve_wep";
        private const string MAT_PVE_ARMOR = "csf_s12_pve_armor";
        private const string MAT_PVE_BRITTLE = "csf_s12_pve_brittle";
        private const string MAT_PVE_ETERNAL = "csf_s12_pve_eternal";

        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12A] Running Player -> Enemy live combat matrix (Melee, Ranged, Unarmed, Backstab, Condition, Kills)...");

            player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.BluntWeapon, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.ShortBlade, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.Archery, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.Backstabbing, 100);

            RegisterPlayerVsEnemyMaterials();

            DaggerfallUnityItem customSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(customSword, MAT_PVE_WEP);

            DaggerfallUnityItem customBow = ItemBuilder.CreateWeapon(Weapons.Long_Bow, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(customBow, MAT_PVE_WEP);

            DaggerfallUnityItem vanillaIronSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            DaggerfallUnityItem vanillaSilverHammer = ItemBuilder.CreateWeapon(Weapons.Warhammer, WeaponMaterialTypes.Silver);
            vanillaSilverHammer.flags |= 0x10;
            DaggerfallUnityItem vanillaDaedricDagger = ItemBuilder.CreateWeapon(Weapons.Dagger, WeaponMaterialTypes.Daedric);
            DaggerfallUnityItem vanillaBow = ItemBuilder.CreateWeapon(Weapons.Long_Bow, WeaponMaterialTypes.Iron);

            // 1) Tier Penetration Gates: Daedroth (MinMetalToHit = Daedric)
            GameObject daedrothGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_Daedroth", MobileTypes.Daedroth, EntityTypes.EnemyMonster, WeaponMaterialTypes.Daedric, 400, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour daedrothBeh, out EnemyEntity daedroth);
            try
            {
                Suite12_CombatTestFixtures.SetPermissiveHitAc(daedroth);
                int ironBlocked = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, daedrothBeh, vanillaIronSword);
                int customPenetrated = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, daedrothBeh, customSword);
                bool tierBypassOk = ironBlocked == 0 && customPenetrated > 0 && daedroth.CurrentHealth == 400 - customPenetrated;

                CustomSkillTestHarness.Assert(
                    tierBypassOk,
                    $"12A.1: Live Daedroth tier penetration failed (iron={ironBlocked}, custom={customPenetrated}, hp={daedroth.CurrentHealth})",
                    ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(daedrothGo);
            }

            // 2) Full Matrix: Custom vs Custom, Vanilla vs Custom, Custom vs Vanilla, Vanilla vs Vanilla across Melee, Ranged, Unarmed, Backstab & Broken Armor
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

                // Combo A: Custom Weapon vs Custom Armor (Flat 3 + Humanoid 4 + Slashing 6 = +13 DR)
                int hp0 = knight.CurrentHealth;
                int customVsCustomMelee = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, knightBeh, customSword);
                bool comboAOk = customVsCustomMelee > 0 && knight.CurrentHealth == hp0 - customVsCustomMelee;

                // Combo B: Custom Ranged Bow vs Custom Armor (Flat 3 + Humanoid 4 + Piercing 4 = +11 DR)
                int hp1 = knight.CurrentHealth;
                int customVsCustomBow = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, knightBeh, customBow);
                bool comboBOk = customVsCustomBow > 0 && knight.CurrentHealth == hp1 - customVsCustomBow;

                // Combo C: Vanilla Weapons vs Custom Armor (Vulnerabilities & Resistances)
                // Silver Warhammer: Flat 3 + Humanoid 4 + Warhammer (-12) + Silver (-5) = -10 net DR (+10 extra damage!)
                int hp2 = knight.CurrentHealth;
                int hammerVsCustom = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, knightBeh, vanillaSilverHammer);
                int minHammerDmg = 3 + strMod + vanillaSilverHammer.GetWeaponMaterialModifier() + 10;

                // Daedric Dagger: Flat 3 + Humanoid 4 + Piercing 4 + Daedric 30 = +41 net DR
                int hp3 = knight.CurrentHealth;
                int daggerVsCustom = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, knightBeh, vanillaDaedricDagger);
                int maxDaggerDmg = Math.Max(1, 6 + strMod + vanillaDaedricDagger.GetWeaponMaterialModifier() - 41);

                // Unarmed Hand-to-Hand: Flat 3 + Humanoid 4 + Unarmed 5 = +12 net DR
                int hp4 = knight.CurrentHealth;
                int unarmedVsCustom = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, knightBeh, null);
                bool comboCOk = hammerVsCustom >= minHammerDmg &&
                                knight.CurrentHealth == hp4 - unarmedVsCustom &&
                                daggerVsCustom <= maxDaggerDmg;

                // Combo D: Live Backstab (isEnemyFacingAwayFromPlayer = true) against Custom Armor + HUD Backstab Flag Verification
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

                // Combo E: Breaking enemy custom armor mid-fight (currentCondition = 0) suspends all custom DR immediately
                enemyCustomCuirass.currentCondition = 0;
                int drAfterBreak = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(knight, player, (int)BodyParts.Chest, vanillaSilverHammer);
                bool brokenSuspendsOk = drAfterBreak == 0;

                // Combo F: Custom Weapon vs Pure Vanilla Enemy (unequip custom cuirass -> equip vanilla steel)
                knight.ItemEquipTable.UnequipItem(enemyCustomCuirass);
                DaggerfallUnityItem vanillaCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Steel);
                knight.ItemEquipTable.EquipItem(vanillaCuirass, alwaysEquip: true, playEquipSounds: false);
                Suite12_CombatTestFixtures.SetPermissiveHitAc(knight);

                int hp6 = knight.CurrentHealth;
                int customVsVanilla = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, knightBeh, customSword);

                // Combo G: Pure Vanilla Weapon & Bow vs Pure Vanilla Enemy
                int hp7 = knight.CurrentHealth;
                int vanillaVsVanillaMelee = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, knightBeh, vanillaIronSword);
                int hp8 = knight.CurrentHealth;
                int vanillaVsVanillaBow = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, knightBeh, vanillaBow);
                bool vanillaCombosOk = customVsVanilla > 0 &&
                                       vanillaVsVanillaMelee > 0 &&
                                       vanillaVsVanillaBow > 0 &&
                                       knight.CurrentHealth == hp6 - customVsVanilla - vanillaVsVanillaMelee - vanillaVsVanillaBow;

                CustomSkillTestHarness.Assert(
                    comboAOk && comboBOk && comboCOk && backstabOk && brokenSuspendsOk && vanillaCombosOk,
$"12A.2: Player->Enemy matrix failed (cA={comboAOk}, cB={comboBOk}, cC={comboCOk} [wh={hammerVsCustom}/{minHammerDmg}, dag={daggerVsCustom}/{maxDaggerDmg}], bs={backstabOk} [dmg={backstabDmg}/{minBackstabDmg}, flag={backstabSnap.BackstabTriggered}], brk={brokenSuspendsOk}, van={vanillaCombosOk})",
ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(knightGo);
            }
            // 3) ConditionLossMultiplier (Brittle 3x vs Eternal 0x) & OnMaterialHit / OnMaterialKill Live Attribution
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
                ratGo.SendMessage("Start", SendMessageOptions.DontRequireReceiver);
                int lethalDmg = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, ratBeh, brittleSword);
                ratGo.SendMessage("Update", SendMessageOptions.DontRequireReceiver);
                int recordedUses = CustomSkillRegistry.ActiveStates.TryGetValue(KILL_SKILL_ID, out CustomSkillState st) ? st.Uses : 0;

                CustomSkillTestHarness.Assert(
                    wearOk && lethalDmg > 0 && rat.CurrentHealth <= 0 && recordedUses == 7,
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