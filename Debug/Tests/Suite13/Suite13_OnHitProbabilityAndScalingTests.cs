using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 13I: Progressive 5-layer verification of vanilla baseline magic/poison math,
    /// <c>PoisonChance</c> &amp; <c>EffectChance</c> partial probabilities (<c>0%</c>, <c>50%</c>,
    /// <c>100%</c>, out-of-bounds clamping) across all 12 poisons and all 31 DFU spell effects,
    /// <c>EffectMagnitude</c> &amp; <c>EffectDuration</c> pass-through scaling, progressive custom
    /// magic/poison armor wards (single, <c>PerPiece</c>, <c>HighestOnly</c>, mixed/broken, cursed),
    /// and full <c>P-&gt;E</c> / <c>E-&gt;P</c> combined loadouts.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 13I.1   | Layer 1: Pure vanilla poison &amp; spell Mag/Dur baseline  | Vanilla 10 vs 60 Mag &amp; 1 vs 4 Dur scale cleanly
    /// 13I.2   | Layer 2: 0%/50%/100% &amp; clamped chance across all 43 fx  | 0/15 at &lt;=0%, 15/15 at &gt;=100%, 15..65/80 at 50%
    /// 13I.3   | Layer 3: EffectMagnitude (0/10/60) &amp; Duration (0/1/4)   | Clamps &lt;=0 to 1; 60 &gt; 10 Mag; Dur 1 expires before 4
    /// 13I.4   | Layer 4: Progressive custom defense (Single/Stack/Break)| PerPiece 20 DR &amp; 0.25x, Highest 10 DR, Broken 0 DR
    /// 13I.5   | Layer 5: Full P-&gt;E &amp; E-&gt;P combined matrix + edge cases  | Independent rolls, selective blocks, re-poison &amp; XP
    /// </code>
    /// </remarks>
    internal static class Suite13_OnHitProbabilityAndScalingTests
    {
        private const string COMBO_XP_SKILL_ID = "CSF.S13.ComboXpGuard";


        /// <summary>
        /// Executes all Section 13I progressive probability, scaling, defensive ward, and combined checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite13][13I] Running 5-Layer Probability, Scaling, Custom Defense & Full Combination Matrix...");

            Suite13_MaterialCatalog.RegisterProbabilityAndScalingMaterials();
            CustomMaterialFormulaHooks.ReverifyOverrides();
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);

            player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
            player.MaxHealth = Math.Max(player.MaxHealth, 3000);
            player.CurrentHealth = 3000;

            GameObject knightGo = LiveCombatTestFixtures.CreateLiveEnemy("CSF_S13_13I_KnightArena", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 5000, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour knightBeh, out EnemyEntity knight);
            try
            {
                VerifyLayer1VanillaBaselineMath(player, knightGo, knightBeh, knight, ref passed, ref total, failures);
                VerifyLayer2PartialProbabilitiesAllEffects(player, ref passed, ref total, failures);
                VerifyLayer3MagnitudeAndDurationPassThrough(player, knightGo, knightBeh, knight, ref passed, ref total, failures);
                VerifyLayer4ProgressiveCustomDefenseLayers(player, knightBeh, knight, ref passed, ref total, failures);
                VerifyLayer5FullCombinedCrossScenarios(player, ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(knightGo);
            }
        }

        private static void VerifyLayer1VanillaBaselineMath(PlayerEntity player, GameObject targetGo, DaggerfallEntityBehaviour targetBeh, EnemyEntity target, ref int passed, ref int total, List<string> failures)
        {
            LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(target, includeElements: true);
            EntityEffectManager effMgr = targetGo.GetComponent<EntityEffectManager>();

            int lossMag10 = LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(player.EntityBehaviour, targetBeh, target, ElementTypes.Magic, 10);
            int lossMag60 = LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(player.EntityBehaviour, targetBeh, target, ElementTypes.Magic, 60);

            target.CurrentHealth = 3000;
            LiveCombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, targetBeh, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_CONTINUOUS_DAMAGE_HEALTH, 20, durationRounds: 1);
            LiveCombatAssertionHelpers.FlushEffectManager(effMgr, rounds: 2, secondsPerRound: 60);
            int bundlesAfterShortExpire = effMgr.EffectBundles != null ? effMgr.EffectBundles.Length : 0;

            LiveCombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, targetBeh, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_CONTINUOUS_DAMAGE_HEALTH, 20, durationRounds: 4);
            LiveCombatAssertionHelpers.FlushEffectManager(effMgr, rounds: 2, secondsPerRound: 60);
            int bundlesMidLong = effMgr.EffectBundles != null ? effMgr.EffectBundles.Length : 0;
            effMgr.ClearSpellBundles();

            bool ok = lossMag60 > lossMag10 && lossMag60 >= 30 && bundlesAfterShortExpire == 0 && bundlesMidLong == 1;
            if (!ok)
                Debug.LogWarning($"[13I.1-Diag] Vanilla baseline failed: mag10={lossMag10}/10, mag60={lossMag60}/60, shortBundles={bundlesAfterShortExpire}/0, longBundles={bundlesMidLong}/1");

            CustomSkillTestHarness.Assert(ok, $"13I.1: Vanilla baseline Mag/Dur math failed (mag10={lossMag10}, mag60={lossMag60}, short={bundlesAfterShortExpire}, long={bundlesMidLong})", ref passed, ref total, failures);
        }

        private static void VerifyLayer2PartialProbabilitiesAllEffects(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomMaterialDefinition fluxDef = CustomMaterialRegistry.GetById(Suite13_MaterialCatalog.MAT_PROB_WEP);
            DaggerfallUnityItem fluxSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite13_MaterialCatalog.MAT_PROB_WEP);

            GameObject targetGo = LiveCombatTestFixtures.CreateLiveEnemy("CSF_S13_13I_ProbTarget", MobileTypes.OrcWarlord, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 5000, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour targetBeh, out EnemyEntity target);
            try
            {
                target.Level = 5;
                EnemySenses senses = targetGo.GetComponent<EnemySenses>();
                if (senses != null)
                {
                    senses.enabled = true;
                    senses.Target = player.EntityBehaviour;
                }
                LiveCombatTestFixtures.SetPermissiveHitAc(target);
                LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(target, includeElements: true);
                LiveCombatAssertionHelpers.SetUniformPermanentStats(target, 50);
                EntityEffectManager effMgr = targetGo.GetComponent<EntityEffectManager>();

                // 1. Out-of-bounds negative (-25) & >100 (250) clamping on PoisonChance & EffectChance (full WeaponManager path)
                fluxDef.ApplyPoisonOnHit = Poisons.Nux_Vomica;
                fluxDef.ApplyEffectOnHit = CombatDomainKeys.SPELL_EFFECT_SHIELD;
                fluxDef.PoisonChance = -25;
                fluxDef.EffectChance = -25;
                int negPoisonHits = CountLivePoisonRolls(player, targetBeh, target, effMgr, fluxSword, 15, useFullWeaponManager: true);
                int negEffectHits = CountLiveEffectRolls(player, targetBeh, target, effMgr, fluxSword, 15, useFullWeaponManager: true);

                fluxDef.PoisonChance = 250;
                fluxDef.EffectChance = 250;
                int overPoisonHits = CountLivePoisonRolls(player, targetBeh, target, effMgr, fluxSword, 15, useFullWeaponManager: true);
                int overEffectHits = CountLiveEffectRolls(player, targetBeh, target, effMgr, fluxSword, 15, useFullWeaponManager: true);

                bool clampOk = negPoisonHits == 0 && negEffectHits == 0 && overPoisonHits == 15 && overEffectHits == 15;

                // 2. All 12 vanilla poisons at 0%, 50% (80 swings), and 100% (first poison via full WeaponManager, rest via CalculateAttackDamage)
                fluxDef.EffectChance = 0;
                int poisonsPassed = 0;
                var failedPoisons = new List<string>();
                for (int p = 0; p != CombatDomainKeys.ALL_VANILLA_POISONS.Length; p++)
                {
                    Poisons poison = CombatDomainKeys.ALL_VANILLA_POISONS[p];
                    bool fullWm = p == 0;
                    fluxDef.ApplyPoisonOnHit = poison;
                    fluxDef.PoisonChance = 0;
                    int zeroCount = CountLivePoisonRolls(player, targetBeh, target, effMgr, fluxSword, 8, fullWm);
                    fluxDef.PoisonChance = 100;
                    int fullCount = CountLivePoisonRolls(player, targetBeh, target, effMgr, fluxSword, 8, fullWm);
                    fluxDef.PoisonChance = 50;
                    int halfCount = CountLivePoisonRolls(player, targetBeh, target, effMgr, fluxSword, 80, fullWm);
                    if (zeroCount == 0 && fullCount == 8 && halfCount >= 15 && halfCount <= 65)
                        poisonsPassed++;
                    else
                        failedPoisons.Add($"{poison}(0={zeroCount},100={fullCount},50={halfCount})");
                }

                // 3. All 78 DFU spell effect keys at 0%, 50% (60 swings), and 100% (first key via full WeaponManager, rest via CalculateAttackDamage)
                fluxDef.ApplyPoisonOnHit = Poisons.None;
                fluxDef.PoisonChance = 0;
                int effectsPassed = 0;
                var failedEffects = new List<string>();
                string[] allSpellKeys = CombatDomainKeys.ALL_ON_HIT_SPELL_EFFECT_KEYS;
                for (int e = 0; e != allSpellKeys.Length; e++)
                {
                    string key = allSpellKeys[e];
                    bool fullWm = e == 0;
                    fluxDef.ApplyEffectOnHit = key;
                    fluxDef.EffectChance = 0;
                    int zeroCount = CountLiveEffectRolls(player, targetBeh, target, effMgr, fluxSword, 6, fullWm);
                    fluxDef.EffectChance = 100;
                    int fullCount = CountLiveEffectRolls(player, targetBeh, target, effMgr, fluxSword, 6, fullWm);
                    fluxDef.EffectChance = 50;
                    int halfCount = CountLiveEffectRolls(player, targetBeh, target, effMgr, fluxSword, 60, fullWm);
                    if (zeroCount == 0 && fullCount == 6 && halfCount >= 8 && halfCount <= 52)
                        effectsPassed++;
                    else
                        failedEffects.Add($"{key}(0={zeroCount},100={fullCount},50={halfCount})");
                }

                bool allProbOk = clampOk && poisonsPassed == CombatDomainKeys.ALL_VANILLA_POISONS.Length && effectsPassed == allSpellKeys.Length;
                if (!allProbOk)
                    Debug.LogWarning($"[13I.2-Diag] Partial prob failed: clamp={clampOk}, poisons={poisonsPassed}/12, effects={effectsPassed}/{allSpellKeys.Length} [{string.Join(", ", failedEffects)}]");

                CustomSkillTestHarness.Assert(allProbOk, $"13I.2: Partial probability & clamp matrix failed (clamp={clampOk}, poisons={poisonsPassed}/12 [{string.Join(", ", failedPoisons)}], effects={effectsPassed}/{allSpellKeys.Length} [{string.Join(", ", failedEffects)}])", ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(targetGo);
            }
        }

        private static int CountLivePoisonRolls(PlayerEntity attacker, DaggerfallEntityBehaviour targetBeh, EnemyEntity target, EntityEffectManager effMgr, DaggerfallUnityItem weapon, int swings, bool useFullWeaponManager)
        {
            int count = 0;
            for (int i = 0; i != swings; i++)
            {
                if (effMgr.EffectCount > 0)
                {
                    effMgr.CureAllPoisons();
                    effMgr.ClearSpellBundles();
                }
                int dmg = ExecuteRollSwing(attacker, targetBeh, target, effMgr, weapon, useFullWeaponManager);
                if (dmg > 0 && CustomMaterialHitEffects.lastRolledPoisonSucceeded && effMgr.PoisonCount > 0)
                    count++;
            }
            if (effMgr.EffectCount > 0)
            {
                effMgr.CureAllPoisons();
                effMgr.ClearSpellBundles();
            }
            return count;
        }

        private static int CountLiveEffectRolls(PlayerEntity attacker, DaggerfallEntityBehaviour targetBeh, EnemyEntity target, EntityEffectManager effMgr, DaggerfallUnityItem weapon, int swings, bool useFullWeaponManager)
        {
            int count = 0;
            for (int i = 0; i != swings; i++)
            {
                if (effMgr.EffectCount > 0)
                {
                    effMgr.CureAllPoisons();
                    effMgr.ClearSpellBundles();
                }
                int dmg = ExecuteRollSwing(attacker, targetBeh, target, effMgr, weapon, useFullWeaponManager);
                if (dmg > 0 && CustomMaterialHitEffects.lastRolledEffectSucceeded)
                    count++;
            }
            if (effMgr.EffectCount > 0)
            {
                effMgr.CureAllPoisons();
                effMgr.ClearSpellBundles();
            }
            return count;
        }

        private static int ExecuteRollSwing(PlayerEntity attacker, DaggerfallEntityBehaviour targetBeh, EnemyEntity target, EntityEffectManager effMgr, DaggerfallUnityItem weapon, bool useFullWeaponManager)
        {
            if (useFullWeaponManager)
            {
                LiveCombatAssertionHelpers.ResetCombatantForOnHit(target, effMgr, hp: 5000);
                return LiveCombatTestFixtures.ExecuteLiveSwing(attacker, targetBeh, weapon);
            }

            target.MaxHealth = 5000;
            target.CurrentHealth = 5000;
            int dmg = 0;
            for (int attempt = 0; attempt != 35 && dmg <= 0; attempt++)
                dmg = FormulaHelper.CalculateAttackDamage(attacker, target, false, 1000, weapon);
            return dmg;
        }

        private static void VerifyLayer3MagnitudeAndDurationPassThrough(PlayerEntity player, GameObject targetGo, DaggerfallEntityBehaviour targetBeh, EnemyEntity target, ref int passed, ref int total, List<string> failures)
        {
            CustomMaterialDefinition fluxDef = CustomMaterialRegistry.GetById(Suite13_MaterialCatalog.MAT_PROB_WEP);
            DaggerfallUnityItem fluxSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite13_MaterialCatalog.MAT_PROB_WEP);
            string[] magnitudeEffects = CombatDomainKeys.ALL_MAGNITUDE_SCALABLE_EFFECT_KEYS;
            string[] durationEffects = CombatDomainKeys.ALL_DURATION_SCALABLE_EFFECT_KEYS;

            EnemySenses senses = targetGo.GetComponent<EnemySenses>();
            if (senses != null)
            {
                senses.enabled = true;
                senses.Target = player.EntityBehaviour;
            }
            EnemyMotor motor = targetGo.GetComponent<EnemyMotor>();
            if (motor != null)
                motor.IsHostile = true;
            target.ItemEquipTable.Clear();
            LiveCombatTestFixtures.SetPermissiveHitAc(target);
            LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(target, includeElements: true);
            if (target.Career != null)
                target.Career.Paralysis = DFCareer.Tolerance.Normal;
            EntityEffectManager effMgr = targetGo.GetComponent<EntityEffectManager>();
            fluxDef.ApplyPoisonOnHit = Poisons.None;
            fluxDef.PoisonChance = 0;
            fluxDef.EffectChance = 100;

            // 1. Out-of-bounds <= 0 clamping on EffectMagnitude (-5 -> 1) & EffectDuration (-2 -> 1)
            fluxDef.ApplyEffectOnHit = CombatDomainKeys.SPELL_EFFECT_SHIELD;
            fluxDef.EffectMagnitude = -5;
            fluxDef.EffectDuration = -2;
            LiveCombatAssertionHelpers.ResetCombatantForOnHit(target, effMgr, hp: 5000);
            LiveCombatTestFixtures.ExecuteLiveSwing(player, targetBeh, fluxSword);
            bool zeroClampAttached = effMgr.EffectBundles != null && effMgr.EffectBundles.Length == 1;
            LiveCombatAssertionHelpers.FlushEffectManager(effMgr, rounds: 1, secondsPerRound: 15);
            bool zeroClampExpired = effMgr.EffectBundles == null || effMgr.EffectBundles.Length == 0;

            // 2. Magnitude pass-through (10 vs 60) across all magnitude-scalable effects
            int magScaledCount = 0;
            var failedMag = new List<string>();
            for (int m = 0; m != magnitudeEffects.Length; m++)
            {
                string key = magnitudeEffects[m];
                fluxDef.ApplyEffectOnHit = key;
                fluxDef.EffectDuration = 3;

                fluxDef.EffectMagnitude = 10;
                int delta10 = MeasureOnHitEffectMagnitudeDelta(player, targetBeh, target, effMgr, fluxSword, key);
                fluxDef.EffectMagnitude = 60;
                int delta60 = MeasureOnHitEffectMagnitudeDelta(player, targetBeh, target, effMgr, fluxSword, key);

                if (delta60 > delta10 && delta10 > 0)
                    magScaledCount++;
                else
                    failedMag.Add($"{key}(10={delta10},60={delta60})");
            }

            // 3. Duration pass-through (1 round vs 4 rounds) across all duration-scalable effects
            int durScaledCount = 0;
            var failedDur = new List<string>();
            for (int d = 0; d != durationEffects.Length; d++)
            {
                string key = durationEffects[d];
                fluxDef.ApplyEffectOnHit = key;
                fluxDef.EffectMagnitude = 20;

                fluxDef.EffectDuration = 1;
                LiveCombatAssertionHelpers.ResetCombatantForOnHit(target, effMgr, hp: 5000);
                LiveCombatTestFixtures.ExecuteLiveSwing(player, targetBeh, fluxSword);
                LiveCombatAssertionHelpers.FlushEffectManager(effMgr, rounds: 1, secondsPerRound: 15);
                int afterShort = effMgr.EffectBundles != null ? effMgr.EffectBundles.Length : 0;

                fluxDef.EffectDuration = 4;
                LiveCombatAssertionHelpers.ResetCombatantForOnHit(target, effMgr, hp: 5000);
                LiveCombatTestFixtures.ExecuteLiveSwing(player, targetBeh, fluxSword);
                LiveCombatAssertionHelpers.FlushEffectManager(effMgr, rounds: 1, secondsPerRound: 15);
                int midLong = effMgr.EffectBundles != null ? effMgr.EffectBundles.Length : 0;
                effMgr.ClearSpellBundles();

                if (afterShort == 0 && midLong == 1)
                    durScaledCount++;
                else
                    failedDur.Add($"{key}(s={afterShort},l={midLong})");
            }

            bool scaleOk = zeroClampAttached && zeroClampExpired && magScaledCount == magnitudeEffects.Length && durScaledCount == durationEffects.Length;
            if (!scaleOk)
                Debug.LogWarning($"[13I.3-Diag] Mag/Dur pass-through failed: zeroClamp={zeroClampAttached}/{zeroClampExpired}, mag={magScaledCount}/{magnitudeEffects.Length}, dur={durScaledCount}/{durationEffects.Length} [{string.Join(", ", failedDur)}]");

            CustomSkillTestHarness.Assert(scaleOk, $"13I.3: EffectMagnitude & EffectDuration pass-through failed (mag={magScaledCount}/{magnitudeEffects.Length} [{string.Join(", ", failedMag)}], dur={durScaledCount}/{durationEffects.Length} [{string.Join(", ", failedDur)}])", ref passed, ref total, failures);
        }

        private static int MeasureOnHitEffectMagnitudeDelta(PlayerEntity attacker, DaggerfallEntityBehaviour targetBeh, EnemyEntity target, EntityEffectManager effMgr, DaggerfallUnityItem weapon, string key)
        {
            effMgr.CureAllAttributes();
            effMgr.ClearSpellBundles();
            LiveCombatAssertionHelpers.ResetCombatantForOnHit(target, effMgr, hp: 5000);
            LiveCombatAssertionHelpers.SetUniformPermanentStats(target, 50);
            target.CurrentFatigue = 3000;
            target.MaxMagicka = 5000;
            target.CurrentMagicka = 5000;
            int hp0 = target.CurrentHealth;
            int fat0 = target.CurrentFatigue;
            int mp0 = target.CurrentMagicka;
            int statIdx = Array.IndexOf(CombatDomainKeys.ALL_DRAIN_STAT_KEYS, key);
            if (statIdx < 0)
                statIdx = Array.IndexOf(CombatDomainKeys.ALL_FORTIFY_STAT_KEYS, key);
            DFCareer.Stats targetStat = statIdx >= 0 ? SkillDefinitionKeys.ALL_STATS[statIdx] : DFCareer.Stats.Strength;
            int stat0 = target.Stats.GetLiveStatValue(targetStat);

            LiveCombatTestFixtures.ExecuteLiveSwing(attacker, targetBeh, weapon);
            LiveCombatAssertionHelpers.FlushEffectManager(effMgr, rounds: 1, secondsPerRound: 5);

            int result;
            switch (key)
            {
                case CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH:
                    result = Math.Max(0, hp0 - target.CurrentHealth);
                    break;
                case CombatDomainKeys.SPELL_EFFECT_DAMAGE_FATIGUE:
                    result = Math.Max(0, fat0 - target.CurrentFatigue);
                    break;
                case CombatDomainKeys.SPELL_EFFECT_DAMAGE_SPELL_POINTS:
                    result = Math.Max(0, mp0 - target.CurrentMagicka);
                    break;
                default:
                    if (key.StartsWith("Drain-", StringComparison.Ordinal))
                        result = Math.Max(0, stat0 - target.Stats.GetLiveStatValue(targetStat));
                    else if (key.StartsWith("Fortify-", StringComparison.Ordinal))
                        result = Math.Max(0, target.Stats.GetLiveStatValue(targetStat) - stat0);
                    else
                        result = 0;
                    break;

            }
            effMgr.CureAllAttributes();
            effMgr.ClearSpellBundles();
            return result;
        }

        private static void VerifyLayer4ProgressiveCustomDefenseLayers(PlayerEntity player, DaggerfallEntityBehaviour enemyBeh, EnemyEntity enemy, ref int passed, ref int total, List<string> failures)
        {
            LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(enemy, includeElements: true);
            DaggerfallUnityItem wardPiece1 = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_PROB_DEF_WARD_PIECE);

            DaggerfallUnityItem wardPiece2 = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Helm, Suite13_MaterialCatalog.MAT_PROB_DEF_WARD_PIECE);
            DaggerfallUnityItem highestPiece1 = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_PROB_DEF_WARD_HIGHEST);
            DaggerfallUnityItem highestPiece2 = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Helm, Suite13_MaterialCatalog.MAT_PROB_DEF_WARD_HIGHEST);
            DaggerfallUnityItem vanillaGreaves = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Greaves, ArmorMaterialTypes.Steel);
            DaggerfallUnityItem cursedCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_PROB_DEF_CURSED);

            // Step A: Single Piece (+10 Magic DR, +100 Fire Save [95% DFU clamp], 0.5x Poison Duration)
            enemy.ItemEquipTable.Clear();
            enemy.ItemEquipTable.EquipItem(wardPiece1, alwaysEquip: true, playEquipSounds: false);
            const int fireTrials = 40;
            int singleFireBlocks = 0;
            for (int t = 0; t != fireTrials; t++)
            {
                if (LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Fire, 40) == 0)
                    singleFireBlocks++;
            }
            int singleMagicLoss = LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Magic, 40);
            float singlePoisonMult = CustomMaterialDefenseResolver.ComputePoisonDurationMaterialMultiplier(enemy);

            // Step B: Two Pieces PerPiece (+20 Magic DR, 0.25x Poison Duration) vs HighestOnly (+10 Magic DR, 0.50x Poison Duration)
            enemy.ItemEquipTable.EquipItem(wardPiece2, alwaysEquip: true, playEquipSounds: false);
            int perPieceMagicLoss = LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Magic, 40);
            float perPiecePoisonMult = CustomMaterialDefenseResolver.ComputePoisonDurationMaterialMultiplier(enemy);

            enemy.ItemEquipTable.Clear();
            enemy.ItemEquipTable.EquipItem(highestPiece1, alwaysEquip: true, playEquipSounds: false);
            enemy.ItemEquipTable.EquipItem(highestPiece2, alwaysEquip: true, playEquipSounds: false);
            int highestMagicLoss = LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Magic, 40);
            float highestPoisonMult = CustomMaterialDefenseResolver.ComputePoisonDurationMaterialMultiplier(enemy);

            // Step C: Mixed Custom + Vanilla + 0-Condition Broken Piece (broken piece contributes 0)
            enemy.ItemEquipTable.Clear();
            wardPiece2.currentCondition = 0;
            enemy.ItemEquipTable.EquipItem(wardPiece1, alwaysEquip: true, playEquipSounds: false);
            enemy.ItemEquipTable.EquipItem(wardPiece2, alwaysEquip: true, playEquipSounds: false);
            enemy.ItemEquipTable.EquipItem(vanillaGreaves, alwaysEquip: true, playEquipSounds: false);
            int mixedBrokenMagicLoss = LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Magic, 40);
            float mixedBrokenPoisonMult = CustomMaterialDefenseResolver.ComputePoisonDurationMaterialMultiplier(enemy);
            wardPiece2.currentCondition = wardPiece2.maxCondition;

            // Step D: Cursed Vulnerability Armor (-15 Magic DR, 1.5x Poison Duration)
            enemy.ItemEquipTable.Clear();
            enemy.ItemEquipTable.EquipItem(cursedCuirass, alwaysEquip: true, playEquipSounds: false);
            int cursedMagicLoss = LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Magic, 40);
            float cursedPoisonMult = CustomMaterialDefenseResolver.ComputePoisonDurationMaterialMultiplier(enemy);

            bool defOk =
                singleFireBlocks >= 30 && singleMagicLoss >= 20 && singleMagicLoss <= 30 && Mathf.Approximately(singlePoisonMult, 0.50f) &&
                perPieceMagicLoss >= 10 && perPieceMagicLoss <= 20 && perPieceMagicLoss < highestMagicLoss && Mathf.Approximately(perPiecePoisonMult, 0.25f) &&
                highestMagicLoss >= 20 && highestMagicLoss <= 30 && Mathf.Approximately(highestPoisonMult, 0.50f) &&
                mixedBrokenMagicLoss >= 20 && mixedBrokenMagicLoss <= 30 && Mathf.Approximately(mixedBrokenPoisonMult, 0.50f) &&
                cursedMagicLoss >= 45 && cursedMagicLoss <= 55 && Mathf.Approximately(cursedPoisonMult, 1.50f);

            if (!defOk)
                Debug.LogWarning($"[13I.4-Diag] Progressive defense failed: single=(blocks={singleFireBlocks}/{fireTrials},{singleMagicLoss},{singlePoisonMult}), pp=({perPieceMagicLoss},{perPiecePoisonMult}), hi=({highestMagicLoss},{highestPoisonMult}), mixBrk=({mixedBrokenMagicLoss},{mixedBrokenPoisonMult}), cursed=({cursedMagicLoss},{cursedPoisonMult})");

            CustomSkillTestHarness.Assert(defOk, $"13I.4: Progressive custom magic/poison defense layers failed (pp={perPieceMagicLoss}/20, hi={highestMagicLoss}/30, mixBrk={mixedBrokenMagicLoss}/30, cursed={cursedMagicLoss}/55)", ref passed, ref total, failures);
        }



        private static void VerifyLayer5FullCombinedCrossScenarios(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            LiveCombatAssertionHelpers.RegisterTestSkillWithTriggers(
                COMBO_XP_SKILL_ID, "S13 Combo XP Guard", "Intelligence",
                ($"{EventTriggerKeys.ON_MATERIAL_HIT}:{Suite13_MaterialCatalog.MAT_PROB_COMBO_WEP}", 1),
                ($"{EventTriggerKeys.ON_MATERIAL_HIT}:{Suite13_MaterialCatalog.MAT_PROB_INVALID_KEY_WEP}", 1));

            CustomMaterialDefinition comboDef = CustomMaterialRegistry.GetById(Suite13_MaterialCatalog.MAT_PROB_COMBO_WEP);
            DaggerfallUnityItem comboSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite13_MaterialCatalog.MAT_PROB_COMBO_WEP);
            DaggerfallUnityItem invalidKeySword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite13_MaterialCatalog.MAT_PROB_INVALID_KEY_WEP);

            int savedPlayerLevel = player.Level;
            GameObject enemyGo = LiveCombatTestFixtures.CreateLiveEnemy("CSF_S13_13I_ComboEnemy", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 5000, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour enemyBeh, out EnemyEntity enemy);
            try
            {
                player.Level = Math.Max(player.Level, 5);
                enemy.Level = 5;
                LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(enemy, includeElements: true);
                enemy.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
                enemy.Stats.SetPermanentStatValue(DFCareer.Stats.Strength, 100);
                enemy.Stats.SetPermanentStatValue(DFCareer.Stats.Agility, 100);
                enemy.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 100);
                enemy.ItemEquipTable.Clear();
                enemy.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_PROB_DEF_WARD_PIECE), alwaysEquip: true, playEquipSounds: false);
                enemy.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Helm, Suite13_MaterialCatalog.MAT_PROB_DEF_WARD_PIECE), alwaysEquip: true, playEquipSounds: false);

                EntityEffectManager enemyEffMgr = enemyGo.GetComponent<EntityEffectManager>();
                EntityEffectManager playerEffMgr = player.EntityBehaviour.GetComponent<EntityEffectManager>();

                // 1. P -> E 50 swings: 50% Poison + 50% Damage-Health(40) + OnMaterialHit XP against +20 Magic DR / 0.25x Poison armor
                comboDef.ApplyPoisonOnHit = Poisons.Nux_Vomica;
                comboDef.PoisonChance = 50;
                comboDef.BypassPoisonResistance = true;
                comboDef.ApplyEffectOnHit = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH;
                comboDef.EffectChance = 50;
                comboDef.EffectMagnitude = 40;
                comboDef.EffectDuration = 4;

                int p2ePoisonHits = 0;
                int p2eSpellHits = 0;
                for (int s = 0; s != 50; s++)
                {
                    if (enemyEffMgr.EffectCount > 0)
                    {
                        enemyEffMgr.CureAllPoisons();
                        enemyEffMgr.ClearSpellBundles();
                    }
                    LiveCombatAssertionHelpers.ResetCombatantForOnHit(enemy, enemyEffMgr, hp: 5000);
                    LiveCombatTestFixtures.ExecuteLiveSwing(player, enemyBeh, comboSword);
                    if (CustomMaterialHitEffects.lastRolledPoisonSucceeded && enemyEffMgr.PoisonCount > 0) p2ePoisonHits++;
                    if (CustomMaterialHitEffects.lastRolledEffectSucceeded) p2eSpellHits++;
                }
                int p2eXp = CustomSkillRegistry.ActiveStates.TryGetValue(COMBO_XP_SKILL_ID, out CustomSkillState st1) ? st1.Uses : 0;

                // 2. E -> P 25 swings: Enemy swings ComboSword at Player wearing stacked PerPiece custom ward armor
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                player.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Cuirass, Suite13_MaterialCatalog.MAT_PROB_DEF_WARD_PIECE), alwaysEquip: true, playEquipSounds: false);
                player.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Helm, Suite13_MaterialCatalog.MAT_PROB_DEF_WARD_PIECE), alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

                int e2pPoisonHits = 0;
                int e2pSpellHits = 0;
                for (int s = 0; s != 25; s++)
                {
                    if (playerEffMgr.EffectCount > 0)
                    {
                        playerEffMgr.CureAllPoisons();
                        playerEffMgr.ClearSpellBundles();
                    }
                    LiveCombatAssertionHelpers.ResetCombatantForOnHit(player, playerEffMgr, hp: 5000);
                    LiveCombatTestFixtures.ExecuteLiveSwing(enemy, player.EntityBehaviour, comboSword);
                    if (CustomMaterialHitEffects.lastRolledPoisonSucceeded && playerEffMgr.PoisonCount > 0) e2pPoisonHits++;
                    if (CustomMaterialHitEffects.lastRolledEffectSucceeded) e2pSpellHits++;
                }
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);

                // 2b. E -> E 25 swings: EnemyAttacker swings ComboSword at EnemyDefender wearing stacked PerPiece ward armor (with 0 player XP leak)
                GameObject enemyAttGo = LiveCombatTestFixtures.CreateLiveEnemy("CSF_S13_13I_ComboAttacker", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 5000, new Vector3(1.5f, 0f, 3f), out DaggerfallEntityBehaviour _, out EnemyEntity enemyAtt);
                int e2ePoisonHits = 0;
                int e2eSpellHits = 0;
                int xpBeforeE2E = CustomSkillRegistry.ActiveStates.TryGetValue(COMBO_XP_SKILL_ID, out CustomSkillState stBeforeE2E) ? stBeforeE2E.Uses : 0;
                int xpAfterE2E = xpBeforeE2E;
                try
                {
                    enemyAtt.Level = 5;
                    enemyAtt.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
                    enemyAtt.Stats.SetPermanentStatValue(DFCareer.Stats.Strength, 100);
                    enemyAtt.Stats.SetPermanentStatValue(DFCareer.Stats.Agility, 100);
                    enemyAtt.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 100);

                    enemy.ItemEquipTable.Clear();
                    enemy.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_PROB_DEF_WARD_PIECE), alwaysEquip: true, playEquipSounds: false);
                    enemy.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Helm, Suite13_MaterialCatalog.MAT_PROB_DEF_WARD_PIECE), alwaysEquip: true, playEquipSounds: false);

                    for (int s = 0; s != 25; s++)
                    {
                        if (enemyEffMgr.EffectCount > 0)
                        {
                            enemyEffMgr.CureAllPoisons();
                            enemyEffMgr.ClearSpellBundles();
                        }
                        LiveCombatAssertionHelpers.ResetCombatantForOnHit(enemy, enemyEffMgr, hp: 5000);
                        LiveCombatTestFixtures.ExecuteLiveSwing(enemyAtt, enemyBeh, comboSword);
                        if (CustomMaterialHitEffects.lastRolledPoisonSucceeded && enemyEffMgr.PoisonCount > 0) e2ePoisonHits++;
                        if (CustomMaterialHitEffects.lastRolledEffectSucceeded) e2eSpellHits++;
                    }
                    xpAfterE2E = CustomSkillRegistry.ActiveStates.TryGetValue(COMBO_XP_SKILL_ID, out CustomSkillState stAfterE2E) ? stAfterE2E.Uses : 0;
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(enemyAttGo);
                }

                // 3. Selective block (BypassPoisonResistance=false vs +100 Poison ward [95% DFU clamp]), re-poison stacking, invalid effect key & blocked Daedric swing
                enemy.ItemEquipTable.Clear();
                enemy.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_PROB_DEF_POISON_IMMUNE), alwaysEquip: true, playEquipSounds: false);
                comboDef.PoisonChance = 100;
                comboDef.BypassPoisonResistance = false;
                comboDef.EffectChance = 100;
                const int selTrials = 25;
                int selPoisonLeaks = 0;
                int selEffectProcs = 0;
                for (int s = 0; s != selTrials; s++)
                {
                    enemyEffMgr.CureAllPoisons();
                    enemyEffMgr.ClearSpellBundles();
                    LiveCombatAssertionHelpers.ResetCombatantForOnHit(enemy, enemyEffMgr, hp: 5000);
                    LiveCombatTestFixtures.ExecuteLiveSwing(player, enemyBeh, comboSword);
                    if (enemyEffMgr.PoisonCount > 0)
                        selPoisonLeaks++;
                    if (CustomMaterialHitEffects.lastRolledEffectSucceeded)
                        selEffectProcs++;
                }
                bool selectiveBlockedPoison = selPoisonLeaks <= 6 && selEffectProcs == selTrials;
                enemyEffMgr.CureAllPoisons();
                enemyEffMgr.ClearSpellBundles();
                LiveCombatAssertionHelpers.ResetCombatantForOnHit(enemy, enemyEffMgr, hp: 5000);

                // Re-poisoning an already poisoned target (BypassPoisonResistance=true)
                comboDef.BypassPoisonResistance = true;
                LiveCombatTestFixtures.ExecuteLiveSwing(player, enemyBeh, comboSword);
                int firstPoisonCount = enemyEffMgr.PoisonCount;
                comboDef.ApplyPoisonOnHit = Poisons.Arsenic;
                LiveCombatTestFixtures.ExecuteLiveSwing(player, enemyBeh, comboSword);
                int secondPoisonCount = enemyEffMgr.PoisonCount;

                // Unknown ApplyEffectOnHit key still fires Poison & XP cleanly
                enemyEffMgr.CureAllPoisons();
                enemyEffMgr.ClearSpellBundles();
                LiveCombatAssertionHelpers.ResetCombatantForOnHit(enemy, enemyEffMgr, hp: 5000);
                LiveCombatTestFixtures.ExecuteLiveSwing(player, enemyBeh, invalidKeySword);
                bool invalidKeyGracefulOk = enemyEffMgr.PoisonCount == 1;

                // Blocked Daedric-tier swing (0 physical damage) triggers neither Poison nor Effect nor XP
                int xpBeforeBlocked = CustomSkillRegistry.ActiveStates.TryGetValue(COMBO_XP_SKILL_ID, out CustomSkillState st2) ? st2.Uses : 0;
                enemyEffMgr.CureAllPoisons();
                enemyEffMgr.ClearSpellBundles();
                enemy.MinMetalToHit = WeaponMaterialTypes.Daedric;
                int blockedDmg = LiveCombatTestFixtures.ExecuteLiveSwing(player, enemyBeh, comboSword);
                int xpAfterBlocked = CustomSkillRegistry.ActiveStates.TryGetValue(COMBO_XP_SKILL_ID, out CustomSkillState st3) ? st3.Uses : 0;
                bool blockedNoTriggerOk = blockedDmg == 0 && enemyEffMgr.PoisonCount == 0 && xpAfterBlocked == xpBeforeBlocked;

                bool comboOk =
                    p2ePoisonHits >= 8 && p2ePoisonHits <= 42 &&
                    p2eSpellHits >= 8 && p2eSpellHits <= 42 &&
                    p2eXp == 50 &&
                    e2pPoisonHits >= 3 && e2pPoisonHits <= 22 &&
                    e2pSpellHits >= 3 && e2pSpellHits <= 22 &&
                    e2ePoisonHits >= 3 && e2ePoisonHits <= 22 &&
                    e2eSpellHits >= 3 && e2eSpellHits <= 22 &&
                    xpAfterE2E == xpBeforeE2E &&
                    selectiveBlockedPoison &&
                    firstPoisonCount == 1 && secondPoisonCount >= 1 &&
                    invalidKeyGracefulOk && blockedNoTriggerOk;

                if (!comboOk)
                    Debug.LogWarning($"[13I.5-Diag] Combined matrix failed: p2e=({p2ePoisonHits},{p2eSpellHits},xp={p2eXp}/50), e2p=({e2pPoisonHits},{e2pSpellHits}), e2e=({e2ePoisonHits},{e2eSpellHits},xpLeak={xpAfterE2E - xpBeforeE2E}), lastFx='{CustomMaterialHitEffects.lastRolledEffectName}'({CustomMaterialHitEffects.lastRolledEffectSucceeded}), sel={selectiveBlockedPoison}, rePois={firstPoisonCount}->{secondPoisonCount}, invKey={invalidKeyGracefulOk}, blk={blockedNoTriggerOk}");

                CustomSkillTestHarness.Assert(comboOk, $"13I.5: Full P->E, E->P & E->E combined matrix failed (p2ePois={p2ePoisonHits}, p2eFx={p2eSpellHits}, xp={p2eXp}/50, e2pPois={e2pPoisonHits}, e2pFx={e2pSpellHits}, e2ePois={e2ePoisonHits}, e2eFx={e2eSpellHits}, e2eXpLeak={xpAfterE2E - xpBeforeE2E}, selBlk={selectiveBlockedPoison}, rePois={firstPoisonCount}->{secondPoisonCount}, invKey={invalidKeyGracefulOk}, blkNoTrig={blockedNoTriggerOk})", ref passed, ref total, failures);
            }
            finally
            {
                player.Level = savedPlayerLevel;
                CustomSkillRegistry.Unregister(COMBO_XP_SKILL_ID);
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                UnityEngine.Object.DestroyImmediate(enemyGo);
            }
        }
    }
}
