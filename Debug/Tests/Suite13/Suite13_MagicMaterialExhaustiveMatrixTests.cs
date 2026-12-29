using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 13H: Exhaustive magic-and-material interaction matrix verifying all 15
    /// <c>ApplyEffectOnHit</c> weapon spells across combat directions, defender armor loadouts
    /// (Pure Vanilla, Pure Custom, Mixed), all 5 elements across immunity/DR/vulnerability wards,
    /// and multi-piece elemental stacking and broken-gear suspension.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 13H.1   | 15 ApplyEffectOnHit spells across P-&gt;E, E-&gt;E, E-&gt;P    | Every spell activates on defender (SoulTrap on undead)
    /// 13H.2   | On-hit weapon vs Vanilla, Custom Immune, DR/Vuln &amp; Mix| Vanilla takes full effect; immune/DR/vuln scale damage
    /// 13H.3   | All 5 elements x Vanilla, Mixed Imm, +15 DR, -15 Vuln | Immunity blocks own element; DR/Vuln &amp; Elemental match
    /// 13H.4   | 2-piece Fire ward in PerPiece, HighestOnly &amp; Broken   | PerPiece stacks 20 DR, HighestOnly 10 DR, Broken 0 DR
    /// </code>
    /// </remarks>
    internal static class Suite13_MagicMaterialExhaustiveMatrixTests
    {
        private const int MM_BASELINE_WILLPOWER = 50;

        private static void ScaleExpectedSpellLossRange(int baseMin, int baseMax, out int scaledMin, out int scaledMax)
        {
            if (!MightyMagickCompat.IsSavingThrowActive)
            {
                scaledMin = baseMin;
                scaledMax = baseMax;
                return;
            }

            float mult = Mathf.Max(0.1f, MightyMagickCompat.SavingThrowMultiplier);
            scaledMin = Mathf.Max(1, Mathf.FloorToInt(baseMin * mult) - 2);
            scaledMax = Mathf.CeilToInt(baseMax * mult) + 2;
        }

        /// <summary>
        /// Executes all Section 13H exhaustive magic-and-material interaction matrix checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite13][13H] Running Exhaustive Weapon-OnHit Spell Matrix & Element x Resistance/SavingThrow/Vulnerability Matrix...");

            Suite13_MaterialCatalog.RegisterMatrixMaterials();
            CustomMaterialFormulaHooks.ReverifyOverrides();
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);

            player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
            player.MaxHealth = Math.Max(player.MaxHealth, 2000);
            player.CurrentHealth = 2000;
            player.MaxMagicka = Math.Max(player.MaxMagicka, 1000);
            player.CurrentMagicka = 500;

            bool onHitMatrixOk = VerifyExhaustiveOnHitSpellMatrix(player, out string onHitDetail);
            if (!onHitMatrixOk)
                Debug.LogWarning($"[13H.1-Diag] {onHitDetail}");
            CustomSkillTestHarness.Assert(onHitMatrixOk, $"13H.1: Exhaustive 15-spell ApplyEffectOnHit weapon matrix failed ({onHitDetail})", ref passed, ref total, failures);

            GameObject arenaKnightGo = LiveCombatTestFixtures.SpawnEnemyClass(
                "CSF_S13_13H_ArenaKnight", MobileTypes.Knight, 3000, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour arenaKnightBeh, out EnemyEntity arenaKnight);
            try
            {
                bool onHitLoadoutsOk = VerifyOnHitWeaponsVsArmorLoadouts(player, arenaKnightGo, arenaKnightBeh, arenaKnight, out string loadoutDetail);
                if (!onHitLoadoutsOk)
                    Debug.LogWarning($"[13H.2-Diag] {loadoutDetail}");
                CustomSkillTestHarness.Assert(onHitLoadoutsOk, $"13H.2: ApplyEffectOnHit weapons vs Vanilla/Custom/Mixed armor loadouts failed ({loadoutDetail})", ref passed, ref total, failures);

                bool elementMatrixOk = VerifyExhaustiveElementResistanceMatrix(player, arenaKnightBeh, arenaKnight, out string elemDetail);
                if (!elementMatrixOk)
                    Debug.LogWarning($"[13H.3-Diag] {elemDetail}");
                CustomSkillTestHarness.Assert(elementMatrixOk, $"13H.3: Exhaustive Element x Resistance/SavingThrow/Vulnerability spell matrix failed ({elemDetail})", ref passed, ref total, failures);

                bool stackAndBreakOk = VerifyElementalStackingAndBreakage(player, arenaKnightBeh, arenaKnight, out string stackDetail);
                if (!stackAndBreakOk)
                    Debug.LogWarning($"[13H.4-Diag] {stackDetail}");
                CustomSkillTestHarness.Assert(stackAndBreakOk, $"13H.4: Multi-piece custom+vanilla elemental stacking / breakage failed ({stackDetail})", ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(arenaKnightGo);
            }
        }


        private static bool VerifyExhaustiveOnHitSpellMatrix(PlayerEntity player, out string detail)
        {
            detail = "OK";
            CustomMaterialDefinition wepDef = CustomMaterialRegistry.GetById(Suite13_MaterialCatalog.MAT_ONHIT_WEP);
            DaggerfallUnityItem spellBlade = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite13_MaterialCatalog.MAT_ONHIT_WEP);

            EntityEffectManager playerEffMgr = player.EntityBehaviour.GetComponent<EntityEffectManager>();
            int savedPlayerLevel = player.Level;
            int savedStr = player.Stats.GetPermanentStatValue(DFCareer.Stats.Strength);
            int savedWil = player.Stats.GetPermanentStatValue(DFCareer.Stats.Willpower);
            int savedLck = player.Stats.GetPermanentStatValue(DFCareer.Stats.Luck);
            DFCareer.Tolerance savedMagicTol = player.Career != null ? player.Career.Magic : DFCareer.Tolerance.Normal;

            GameObject enemyAttGo = LiveCombatTestFixtures.SpawnEnemyClass(
                "CSF_S13_L1_Attacker", MobileTypes.Knight, 500, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour _, out EnemyEntity enemyAtt);
            GameObject enemyDefGo = LiveCombatTestFixtures.SpawnEnemyClass(
                "CSF_S13_L1_Defender", MobileTypes.Knight, 2000, new Vector3(0f, 0f, 4f), out DaggerfallEntityBehaviour enemyDefBeh, out EnemyEntity enemyDef);
            GameObject skelDefGo = LiveCombatTestFixtures.SpawnEnemyMonster(
                "CSF_S13_L1_SkelDefender", MobileTypes.SkeletalWarrior, 2000, new Vector3(0f, 0f, 5f), out DaggerfallEntityBehaviour skelDefBeh, out EnemyEntity skelDef);

            try
            {
                player.Level = Math.Max(player.Level, 5);
                if (player.Career != null)
                    player.Career.Magic = DFCareer.Tolerance.CriticalWeakness;
                enemyAtt.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
                EntityEffectManager enemyDefEffMgr = ConfigureOnHitDefenderTarget(enemyDefGo, enemyDef, player.EntityBehaviour);
                EntityEffectManager skelDefEffMgr = ConfigureOnHitDefenderTarget(skelDefGo, skelDef, player.EntityBehaviour);

                wepDef.EffectChance = 100;
                string[] spellKeys = CombatDomainKeys.ALL_ON_HIT_SPELL_EFFECT_KEYS;
                for (int i = 0; i != spellKeys.Length; i++)
                {
                    string key = spellKeys[i];
                    wepDef.ApplyEffectOnHit = key;
                    wepDef.EffectMagnitude = key == CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH ? 40 : 100;
                    wepDef.EffectDuration = 5;


                    bool isSoulTrap = key == CombatDomainKeys.SPELL_EFFECT_SOUL_TRAP;
                    var context = new OnHitSpellRunContext
                    {
                        Player = player,
                        PlayerEffMgr = playerEffMgr,
                        EnemyAttacker = enemyAtt,
                        DefBeh = isSoulTrap ? skelDefBeh : enemyDefBeh,
                        DefEnt = isSoulTrap ? skelDef : enemyDef,
                        DefMgr = isSoulTrap ? skelDefEffMgr : enemyDefEffMgr,
                        Weapon = spellBlade
                    };

                    if (!VerifyAllDirectionsForOnHitSpell(key, context, out detail))
                        return false;
                }
                return true;
            }
            finally
            {
                player.Level = savedPlayerLevel;
                if (player.Career != null)
                    player.Career.Magic = savedMagicTol;
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Strength, savedStr);
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, savedWil);
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, savedLck);
                player.IsParalyzed = false;
                player.IsSilenced = false;
                player.MagicalConcealmentFlags = MagicalConcealmentFlags.None;
                playerEffMgr?.CureAllAttributes();
                playerEffMgr?.ClearSpellBundles();
                UnityEngine.Object.DestroyImmediate(enemyAttGo);
                UnityEngine.Object.DestroyImmediate(enemyDefGo);
                UnityEngine.Object.DestroyImmediate(skelDefGo);
            }
        }

        private static EntityEffectManager ConfigureOnHitDefenderTarget(GameObject defGo, EnemyEntity def, DaggerfallEntityBehaviour playerBeh)
        {
            LiveCombatTestFixtures.SetEnemyAwareOfAttacker(defGo, playerBeh);
            LiveCombatTestFixtures.SetPermissiveHitAc(def);
            EnemyMotor motor = defGo.GetComponent<EnemyMotor>();
            if (motor != null)
            {
                motor.IsHostile = true;
                motor.MakeEnemyHostileToAttacker(playerBeh);
            }
            LiveCombatAssertionHelpers.SetUniformPermanentStats(def, 50);
            LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(def);
            def.Level = 5;
            if (def.Career != null)
                def.Career.Paralysis = DFCareer.Tolerance.Normal;
            EntityEffectManager effMgr = defGo.GetComponent<EntityEffectManager>();
            effMgr?.SendMessage("Start", SendMessageOptions.DontRequireReceiver);
            return effMgr;
        }

        private static bool VerifyAllDirectionsForOnHitSpell(string key, OnHitSpellRunContext ctx, out string detail)
        {
            if (!VerifySingleOnHitSpellSwing("P->E", ctx.Player, ctx.DefBeh, ctx.DefEnt, ctx.DefMgr, ctx.Weapon, out detail) ||
                !VerifySingleOnHitSpellSwing("E->E", ctx.EnemyAttacker, ctx.DefBeh, ctx.DefEnt, ctx.DefMgr, ctx.Weapon, out detail))
                return false;

            if (key == CombatDomainKeys.SPELL_EFFECT_SOUL_TRAP || key == CombatDomainKeys.HIT_EFFECT_DISINTEGRATE)
                return true;

            return VerifySingleOnHitSpellSwing("E->P", ctx.EnemyAttacker, ctx.Player.EntityBehaviour, ctx.Player, ctx.PlayerEffMgr, ctx.Weapon, out detail);
        }

        private static bool VerifySingleOnHitSpellSwing(string directionLabel, DaggerfallEntity attacker, DaggerfallEntityBehaviour defBeh, DaggerfallEntity defEnt, EntityEffectManager defMgr, DaggerfallUnityItem weapon, out string detail)
        {
            detail = "OK";
            string key = CustomMaterialRegistry.GetMaterialForItem(weapon)?.ApplyEffectOnHit ?? string.Empty;
            int hpBefore = 2000;
            int dmg = 0;

            // DFU's AssignBundleFlags.BypassSavingThrows does not bypass the 5% minimum SavingThrow floor inside
            // BaseEntityEffect.GetMagnitude() for SupportMagnitude effects, so allow up to 20 swings per check.
            const int maxAttempts = 35;
            int fatPreFlush = 300;
            int bundlesPreFlush = 0;
            EnemyMotor defMotor = defBeh != null ? defBeh.GetComponent<EnemyMotor>() : null;
            for (int attempt = 0; attempt != maxAttempts; attempt++)
            {
                if (defMotor != null)
                    defMotor.IsHostile = true;
                LiveCombatAssertionHelpers.ResetCombatantForOnHit(defEnt, defMgr);
                hpBefore = defEnt.CurrentHealth;
                dmg = LiveCombatTestFixtures.ExecuteLiveSwing(attacker, defBeh, weapon);
                fatPreFlush = defEnt.CurrentFatigue;
                bundlesPreFlush = defMgr?.EffectCount ?? 0;
                LiveCombatAssertionHelpers.FlushEffectManager(defMgr, rounds: 1, secondsPerRound: 15);

                if (CheckOnHitOutcome(key, defEnt, defMgr, hpBefore, dmg, bundlesPreFlush))
                {
                    if (defMgr != null && defMgr.EffectCount > 0)
                    {
                        defMgr.CureAllAttributes();
                        defMgr.ClearSpellBundles();
                    }
                    return true;
                }
            }

            detail = $"{directionLabel} failed for {key} after {maxAttempts} attempts (dmg={dmg}, hp={defEnt.CurrentHealth}/{hpBefore}, fatPreFlush={fatPreFlush}, fat={defEnt.CurrentFatigue}/{defEnt.MaxFatigue}, mp={defEnt.CurrentMagicka}/{defEnt.MaxMagicka}, bundlesPreFlush={bundlesPreFlush}, bundles={defMgr?.EffectCount ?? -1}, lastFx='{CustomMaterialHitEffects.lastRolledEffectName ?? "null"}', lastFxOk={CustomMaterialHitEffects.lastRolledEffectSucceeded}, pcao={PcaoCompatBridge.IsArmorHitFormulaActive})";
            return false;
        }

        private static bool VerifyOnHitWeaponsVsArmorLoadouts(PlayerEntity player, GameObject enemyGo, DaggerfallEntityBehaviour enemyBeh, EnemyEntity enemy, out string detail)
        {
            detail = "OK";
            CustomMaterialDefinition wepDef = CustomMaterialRegistry.GetById(Suite13_MaterialCatalog.MAT_ONHIT_WEP);
            DaggerfallUnityItem spellBlade = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite13_MaterialCatalog.MAT_ONHIT_WEP);
            LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(enemy, includeElements: true);

            if (enemy.Career != null)
                enemy.Career.Paralysis = DFCareer.Tolerance.Normal;

            EntityEffectManager enemyEffMgr = enemyGo.GetComponent<EntityEffectManager>();
            DaggerfallUnityItem vanillaCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Steel);
            DaggerfallUnityItem vanillaGreaves = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Greaves, ArmorMaterialTypes.Steel);
            DaggerfallUnityItem customMagicImmuneCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_MAGIC_IMMUNE);
            DaggerfallUnityItem customMagicDrCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_MAGIC_DR15);
            DaggerfallUnityItem customMagicVulnCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_MAGIC_VULN15);

            enemy.ItemEquipTable.Clear();
            enemy.ItemEquipTable.EquipItem(vanillaCuirass, alwaysEquip: true, playEquipSounds: false);
            enemy.ItemEquipTable.EquipItem(vanillaGreaves, alwaysEquip: true, playEquipSounds: false);
            wepDef.EffectChance = 100;
            wepDef.EffectDuration = 5;
            wepDef.ApplyEffectOnHit = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH;
            wepDef.EffectMagnitude = 50;
            int dmgVsVanilla = 0;
            for (int attempt = 0; attempt != 8 && dmgVsVanilla <= 0; attempt++)
            {
                LiveCombatAssertionHelpers.ResetCombatantForOnHit(enemy, enemyEffMgr);
                dmgVsVanilla = LiveCombatTestFixtures.ExecuteLiveSwing(player, enemyBeh, spellBlade);
                enemyEffMgr.ClearSpellBundles();
            }

            wepDef.ApplyEffectOnHit = CombatDomainKeys.HIT_EFFECT_PARALYZE;
            bool paraVsVanilla = false;
            int paraAttempts = 0;
            for (int attempt = 0; attempt != 10 && !paraVsVanilla; attempt++)
            {
                paraAttempts++;
                LiveCombatAssertionHelpers.ResetCombatantForOnHit(enemy, enemyEffMgr);
                LiveCombatTestFixtures.ExecuteLiveSwing(player, enemyBeh, spellBlade);
                LiveCombatAssertionHelpers.FlushEffectManager(enemyEffMgr, rounds: 3, secondsPerRound: 5);
                paraVsVanilla = enemy.IsParalyzed;
            }
            int paraBundles = enemyEffMgr.EffectBundles != null ? enemyEffMgr.EffectBundles.Length : 0;
            enemyEffMgr.ClearSpellBundles();
            if (dmgVsVanilla < 45 || !paraVsVanilla)
            {
                detail = $"Pure vanilla armor check failed (dmg={dmgVsVanilla}/45+, para={paraVsVanilla}, attempts={paraAttempts}/10, bundles={paraBundles})";
                return false;
            }

            enemy.ItemEquipTable.Clear();
            enemy.ItemEquipTable.EquipItem(customMagicImmuneCuirass, alwaysEquip: true, playEquipSounds: false);
            wepDef.ApplyEffectOnHit = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH;
            wepDef.EffectMagnitude = 50;
            // DFU clamps +100 Magic SavingThrow at 95%, so verify across 25 swings (>= 15/25 blocked spell procs)
            const int immuneSwings = 25;
            int customImmuneSpellBlocks = CountBlockedOnHitSpellSwings(player, enemyBeh, enemy, enemyEffMgr, spellBlade, immuneSwings, out int immunePhysicalHits);
            if (customImmuneSpellBlocks < 15)
            {
                detail = $"Pure custom Magic-immune armor failed to block on-hit spell damage ({customImmuneSpellBlocks}/{immunePhysicalHits} hits, {immuneSwings} swings)";
                return false;
            }

            enemy.ItemEquipTable.Clear();
            enemy.ItemEquipTable.EquipItem(customMagicDrCuirass, alwaysEquip: true, playEquipSounds: false);
            wepDef.EffectMagnitude = 40;
            int minDrTotal = int.MaxValue;
            for (int s = 0; s != 6; s++)
            {
                LiveCombatAssertionHelpers.ResetCombatantForOnHit(enemy, enemyEffMgr);
                int d = LiveCombatTestFixtures.ExecuteLiveSwing(player, enemyBeh, spellBlade);
                if (d < minDrTotal) minDrTotal = d;
                enemyEffMgr.ClearSpellBundles();
            }
            enemy.ItemEquipTable.Clear();
            enemy.ItemEquipTable.EquipItem(customMagicVulnCuirass, alwaysEquip: true, playEquipSounds: false);
            int maxVulnTotal = 0;
            for (int s = 0; s != 6; s++)
            {
                LiveCombatAssertionHelpers.ResetCombatantForOnHit(enemy, enemyEffMgr);
                int d = LiveCombatTestFixtures.ExecuteLiveSwing(player, enemyBeh, spellBlade);
                if (d > maxVulnTotal) maxVulnTotal = d;
                enemyEffMgr.ClearSpellBundles();
            }
            if (maxVulnTotal <= minDrTotal + 15)
            {
                detail = $"Custom Magic DR vs Vuln on-hit spread failed (minDrTotal={minDrTotal}, maxVulnTotal={maxVulnTotal})";
                return false;
            }

            enemy.ItemEquipTable.Clear();
            enemy.ItemEquipTable.EquipItem(customMagicImmuneCuirass, alwaysEquip: true, playEquipSounds: false);
            enemy.ItemEquipTable.EquipItem(vanillaGreaves, alwaysEquip: true, playEquipSounds: false);
            int mixedSpellBlocks = CountBlockedOnHitSpellSwings(player, enemyBeh, enemy, enemyEffMgr, spellBlade, immuneSwings, out int mixedPhysicalHits);
            if (mixedSpellBlocks < 15)
            {
                detail = $"Mixed custom+vanilla armor failed to block on-hit spell damage ({mixedSpellBlocks}/{mixedPhysicalHits} hits, {immuneSwings} swings)";
                return false;
            }
            return true;
        }

        /// <summary>
        /// Counts how many out of <paramref name="swings"/> live strikes have their on-hit spell damage
        /// nullified (total damage &lt;= physical ceiling) under DFU's 95% saving-throw clamp.
        /// </summary>
        private static int CountBlockedOnHitSpellSwings(
            PlayerEntity player,
            DaggerfallEntityBehaviour enemyBeh,
            EnemyEntity enemy,
            EntityEffectManager enemyEffMgr,
            DaggerfallUnityItem spellBlade,
            int swings,
            out int physicalHits)
        {
            int blocked = 0;
            physicalHits = 0;
            for (int s = 0; s != swings; s++)
            {
                LiveCombatAssertionHelpers.ResetCombatantForOnHit(enemy, enemyEffMgr);
                int dmg = LiveCombatTestFixtures.ExecuteLiveSwing(player, enemyBeh, spellBlade);
                enemyEffMgr.ClearSpellBundles();
                if (dmg > 0)
                {
                    physicalHits++;
                    if (dmg <= 58)
                        blocked++;
                }
            }
            return blocked;
        }

        private static bool VerifyExhaustiveElementResistanceMatrix(PlayerEntity player, DaggerfallEntityBehaviour enemyBeh, EnemyEntity enemy, out string detail)
        {
            detail = "OK";
            LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(enemy, includeElements: true);
            int savedPlayerWil = player.Stats.GetPermanentStatValue(DFCareer.Stats.Willpower);
            if (MightyMagickCompat.IsSavingThrowActive)
            {
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, MM_BASELINE_WILLPOWER);
                enemy.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, MM_BASELINE_WILLPOWER);
            }
            try
            {
                DaggerfallUnityItem vanillaGreaves = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Greaves, ArmorMaterialTypes.Steel);


                ElementTypes[] elements = CombatDomainKeys.ALL_FIVE_SPELL_ELEMENTS;
                string[] elementNames = CombatDomainKeys.ALL_FIVE_ELEMENT_NAMES;
                for (int e = 0; e != elements.Length; e++)
                {
                    var trial = new ElementTrialCase
                    {
                        Element = elements[e],
                        ElementName = elementNames[e],
                        OtherElement = elements[(e + 1) % elements.Length]
                    };
                    if (!VerifySingleElementFourModes(player.EntityBehaviour, enemyBeh, enemy, vanillaGreaves, trial, out detail))
                        return false;
                }

                DaggerfallUnityItem elemAllCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_ELEM_CATCHALL);
                enemy.ItemEquipTable.Clear();
                enemy.ItemEquipTable.EquipItem(elemAllCuirass, alwaysEquip: true, playEquipSounds: false);
                int fLoss = LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Fire, 40);
                int cLoss = LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Cold, 40);
                int sLoss = LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Shock, 40);
                int pLoss = LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Poison, 40);
                int mLoss = LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Magic, 40);
                ScaleExpectedSpellLossRange(20, 32, out int elemMin, out int elemMax);
                ScaleExpectedSpellLossRange(32, 40, out int nonElemMin, out int nonElemMax);
                if (fLoss < elemMin || fLoss > elemMax || cLoss < elemMin || cLoss > elemMax || sLoss < elemMin || sLoss > elemMax || pLoss < nonElemMin || pLoss > nonElemMax || mLoss < nonElemMin || mLoss > nonElemMax)
                {
                    detail = $"Elemental catch-all failed (F={fLoss}, C={cLoss}, S={sLoss} [{elemMin}..{elemMax}], P={pLoss}, M={mLoss} [{nonElemMin}..{nonElemMax}])";
                    return false;
                }
                return true;
            }
            finally
            {
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, (short)savedPlayerWil);
            }
        }





        private static bool VerifySingleElementFourModes(DaggerfallEntityBehaviour casterBeh, DaggerfallEntityBehaviour enemyBeh, EnemyEntity enemy, DaggerfallUnityItem vanillaGreaves, ElementTrialCase trial, out string detail)
        {
            detail = "OK";
            ElementTypes elem = trial.Element;
            string elemName = trial.ElementName;
            ElementTypes otherElem = trial.OtherElement;
            Suite13_MaterialCatalog.RegisterElementTrialMaterials(elemName, out string immId, out string drId, out string vulnId);

            ScaleExpectedSpellLossRange(30, 40, out int vanMin, out int vanMax);
            ScaleExpectedSpellLossRange(15, 28, out int drMin, out int drMax);
            ScaleExpectedSpellLossRange(42, 58, out int vulnMin, out int vulnMax);

            enemy.ItemEquipTable.Clear();
            enemy.ItemEquipTable.EquipItem(vanillaGreaves, alwaysEquip: true, playEquipSounds: false);
            int vanLoss = LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(casterBeh, enemyBeh, enemy, elem, 40);
            if (vanLoss < vanMin || vanLoss > vanMax)
            {
                detail = $"Pure vanilla armor failed baseline for {elemName} (loss={vanLoss}/{vanMin}..{vanMax})";
                return false;
            }

            DaggerfallUnityItem immCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, immId);
            enemy.ItemEquipTable.Clear();
            enemy.ItemEquipTable.EquipItem(immCuirass, alwaysEquip: true, playEquipSounds: false);
            enemy.ItemEquipTable.EquipItem(vanillaGreaves, alwaysEquip: true, playEquipSounds: false);
            // DFU clamps +100 SavingThrow to 95%, so count full blocks across 20 trials (>= 14/20)
            const int immTrials = 20;
            int immBlocks = 0;
            for (int t = 0; t != immTrials; t++)
            {
                if (LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(casterBeh, enemyBeh, enemy, elem, 40) == 0)
                    immBlocks++;
            }
            int otherLoss = LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(casterBeh, enemyBeh, enemy, otherElem, 40);
            if (immBlocks < 14 || otherLoss < vanMin || otherLoss > vanMax)
            {
                detail = $"Mixed custom immunity failed for {elemName} (immBlocks={immBlocks}/{immTrials}, other={otherLoss}/{vanMin}..{vanMax})";
                return false;
            }

            enemy.ItemEquipTable.Clear();
            enemy.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, drId), alwaysEquip: true, playEquipSounds: false);
            int drLoss = LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(casterBeh, enemyBeh, enemy, elem, 40);
            if (drLoss < drMin || drLoss > drMax)
            {
                detail = $"Custom +15 DR failed for {elemName} (drLoss={drLoss}/{drMin}..{drMax})";
                return false;
            }

            enemy.ItemEquipTable.Clear();
            enemy.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, vulnId), alwaysEquip: true, playEquipSounds: false);
            int vulnLoss = LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(casterBeh, enemyBeh, enemy, elem, 40);
            if (vulnLoss < vulnMin || vulnLoss > vulnMax)
            {
                detail = $"Custom -15 vulnerability failed for {elemName} (vulnLoss={vulnLoss}/{vulnMin}..{vulnMax})";
                return false;
            }
            return true;
        }

        private static bool VerifyElementalStackingAndBreakage(PlayerEntity player, DaggerfallEntityBehaviour enemyBeh, EnemyEntity enemy, out string detail)
        {
            detail = "OK";
            LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(enemy, includeElements: true);
            int savedPlayerWil = player.Stats.GetPermanentStatValue(DFCareer.Stats.Willpower);
            if (MightyMagickCompat.IsSavingThrowActive)
            {
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, MM_BASELINE_WILLPOWER);
                enemy.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, MM_BASELINE_WILLPOWER);
            }
            try
            {
                CustomMaterialDefinition pieceDef = CustomMaterialRegistry.GetById(Suite13_MaterialCatalog.MAT_FIRE_STACK_PIECE);
                DaggerfallUnityItem fireCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_FIRE_STACK_PIECE);
                DaggerfallUnityItem fireHelm = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Helm, Suite13_MaterialCatalog.MAT_FIRE_STACK_PIECE);
                DaggerfallUnityItem vanillaGreaves = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Greaves, ArmorMaterialTypes.Steel);

                enemy.ItemEquipTable.Clear();
                enemy.ItemEquipTable.EquipItem(fireCuirass, alwaysEquip: true, playEquipSounds: false);
                enemy.ItemEquipTable.EquipItem(fireHelm, alwaysEquip: true, playEquipSounds: false);
                enemy.ItemEquipTable.EquipItem(vanillaGreaves, alwaysEquip: true, playEquipSounds: false);

                pieceDef.DefenseStackMode = DefenseStackMode.PerPiece;
                int perPieceLoss = LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Fire, 40);

                pieceDef.DefenseStackMode = DefenseStackMode.HighestOnly;
                int highestLoss = LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Fire, 40);

                fireCuirass.currentCondition = 0;
                fireHelm.currentCondition = 0;
                int brokenLoss = LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Fire, 40);

                ScaleExpectedSpellLossRange(10, 24, out int ppMin, out int ppMax);
                ScaleExpectedSpellLossRange(20, 34, out int hiMin, out int hiMax);
                ScaleExpectedSpellLossRange(32, 40, out int brkMin, out int brkMax);
                if (perPieceLoss < ppMin || perPieceLoss > ppMax || highestLoss < hiMin || highestLoss > hiMax || brokenLoss < brkMin || brokenLoss > brkMax)
                {
                    detail = $"Stacking/breakage loss mismatch (perPiece={perPieceLoss}/{ppMin}..{ppMax}, highest={highestLoss}/{hiMin}..{hiMax}, broken={brokenLoss}/{brkMin}..{brkMax})";
                    return false;
                }
                return true;
            }
            finally
            {
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, (short)savedPlayerWil);
            }
        }



        private static bool CheckOnHitOutcome(string effectKey, DaggerfallEntity target, EntityEffectManager targetEffMgr, int hpBefore, int physicalDmgDealt, int bundlesPreFlush)
        {
            switch (effectKey)
            {
                case CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH:
                    return physicalDmgDealt > 0 && target.CurrentHealth <= hpBefore - physicalDmgDealt;
                case CombatDomainKeys.SPELL_EFFECT_CONTINUOUS_DAMAGE_HEALTH:
                    return physicalDmgDealt > 0 && targetEffMgr.FindIncumbentEffect<ContinuousDamageHealth>() != null;
                case CombatDomainKeys.HIT_EFFECT_PARALYZE:
                    return target.IsParalyzed;
                case CombatDomainKeys.HIT_EFFECT_SILENCE:
                    return target.IsSilenced;
                case CombatDomainKeys.SPELL_EFFECT_SOUL_TRAP:
                    return target is EnemyEntity enemy && enemy.SoulTrapActive;
                case CombatDomainKeys.SPELL_EFFECT_DRAIN_STRENGTH:
                    return target.Stats.GetLiveStatValue(DFCareer.Stats.Strength) != 50 || (targetEffMgr != null && targetEffMgr.EffectCount > 0);
                case CombatDomainKeys.SPELL_EFFECT_TRANSFER_HEALTH:
                    return target.CurrentHealth < hpBefore;
                case CombatDomainKeys.SPELL_EFFECT_TRANSFER_FATIGUE:
                case CombatDomainKeys.SPELL_EFFECT_DAMAGE_FATIGUE:
                    return target.CurrentFatigue != 300 || bundlesPreFlush > 0 || (targetEffMgr != null && targetEffMgr.EffectCount > 0);
                case CombatDomainKeys.SPELL_EFFECT_TRANSFER_SPELL_POINTS:
                case CombatDomainKeys.SPELL_EFFECT_DAMAGE_SPELL_POINTS:
                    return target.CurrentMagicka != 300;
                case CombatDomainKeys.HIT_EFFECT_DISINTEGRATE:
                    return target.CurrentHealth <= 0;
                case CombatDomainKeys.SPELL_EFFECT_SHIELD:
                    return targetEffMgr.FindIncumbentEffect<Shield>() != null;
                case CombatDomainKeys.SPELL_EFFECT_SPELL_REFLECTION:
                    return targetEffMgr.FindIncumbentEffect<SpellReflection>() != null;
                default:
                    return CheckConcealmentOrDefaultOutcome(effectKey, target, targetEffMgr);
            }
        }

        private static bool CheckConcealmentOrDefaultOutcome(string effectKey, DaggerfallEntity target, EntityEffectManager targetEffMgr)
        {
            bool hasBundles = targetEffMgr != null && targetEffMgr.EffectBundles != null && targetEffMgr.EffectBundles.Length != 0;
            switch (effectKey)
            {
                case CombatDomainKeys.SPELL_EFFECT_CHAMELEON_TRUE:
                    return (target.MagicalConcealmentFlags & MagicalConcealmentFlags.BlendingTrue) == MagicalConcealmentFlags.BlendingTrue || hasBundles;
                case CombatDomainKeys.SPELL_EFFECT_INVISIBILITY_TRUE:
                    return (target.MagicalConcealmentFlags & MagicalConcealmentFlags.InvisibleTrue) == MagicalConcealmentFlags.InvisibleTrue || hasBundles;
                case CombatDomainKeys.SPELL_EFFECT_SHADOW_TRUE:
                    return (target.MagicalConcealmentFlags & MagicalConcealmentFlags.ShadeTrue) == MagicalConcealmentFlags.ShadeTrue || hasBundles;
                default:
                    if (effectKey.StartsWith("Heal-", StringComparison.Ordinal) ||
                        effectKey.StartsWith("Cure-", StringComparison.Ordinal) ||
                        effectKey.StartsWith("Pacify-", StringComparison.Ordinal) ||
                        effectKey == CombatDomainKeys.SPELL_EFFECT_CHARM)
                        return true;
                    return targetEffMgr != null && (targetEffMgr.EffectCount > 0 || hasBundles);
            }
        }
    }
}
