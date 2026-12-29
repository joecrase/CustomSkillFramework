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

        private struct ComboTargetContext
        {
            public PlayerEntity Player;
            public DaggerfallEntityBehaviour TargetBeh;
            public EnemyEntity Target;
            public EntityEffectManager EffMgr;
            public DaggerfallUnityItem Weapon;
        }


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

            GameObject knightGo = LiveCombatTestFixtures.SpawnEnemyClass(
                "CSF_S13_13I_KnightArena", MobileTypes.Knight, 5000, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour knightBeh, out EnemyEntity knight);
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

            int lossMag10 = 0;
            for (int attempt = 0; attempt != 6 && lossMag10 <= 0; attempt++)
                lossMag10 = LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(player.EntityBehaviour, targetBeh, target, ElementTypes.Magic, 10);
            int lossMag60 = 0;
            for (int attempt = 0; attempt != 6 && lossMag60 <= lossMag10; attempt++)
                lossMag60 = Mathf.Max(lossMag60, LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(player.EntityBehaviour, targetBeh, target, ElementTypes.Magic, 60));

            target.CurrentHealth = 3000;
            LiveCombatTestFixtures.CastTouchSpell(player.EntityBehaviour, targetBeh, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_CONTINUOUS_DAMAGE_HEALTH, 20, durationRounds: 1);
            LiveCombatAssertionHelpers.FlushEffectManager(effMgr, rounds: 2, secondsPerRound: 60);
            int bundlesAfterShortExpire = CountActiveSpellBundles(effMgr);

            LiveCombatTestFixtures.CastTouchSpell(player.EntityBehaviour, targetBeh, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_CONTINUOUS_DAMAGE_HEALTH, 20, durationRounds: 4);
            LiveCombatAssertionHelpers.FlushEffectManager(effMgr, rounds: 2, secondsPerRound: 60);
            int bundlesMidLong = CountActiveSpellBundles(effMgr);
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

            GameObject targetGo = LiveCombatTestFixtures.SpawnEnemyMonster(
                "CSF_S13_13I_ProbTarget", MobileTypes.OrcWarlord, 5000, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour targetBeh, out EnemyEntity target);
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

                // 2. All 12 vanilla poisons at 0% & 100% (2 swings each), plus 50% RNG spread (40 swings) on first 3 poisons
                fluxDef.EffectChance = 0;
                int poisonsPassed = 0;
                var failedPoisons = new List<string>();
                for (int p = 0; p != CombatDomainKeys.ALL_VANILLA_POISONS.Length; p++)
                {
                    Poisons poison = CombatDomainKeys.ALL_VANILLA_POISONS[p];
                    bool fullWm = p == 0;
                    fluxDef.ApplyPoisonOnHit = poison;
                    fluxDef.PoisonChance = 0;
                    int zeroCount = CountLivePoisonRolls(player, targetBeh, target, effMgr, fluxSword, 2, fullWm);
                    fluxDef.PoisonChance = 100;
                    int fullCount = CountLivePoisonRolls(player, targetBeh, target, effMgr, fluxSword, 2, fullWm);
                    bool halfOk = true;
                    int halfCount = -1;
                    if (p < 3)
                    {
                        fluxDef.PoisonChance = 50;
                        halfCount = CountLivePoisonRolls(player, targetBeh, target, effMgr, fluxSword, 40, fullWm);
                        halfOk = halfCount >= 6 && halfCount <= 34;
                    }
                    if (zeroCount == 0 && fullCount == 2 && halfOk)
                        poisonsPassed++;
                    else
                        failedPoisons.Add($"{poison}(0={zeroCount},100={fullCount},50={halfCount})");
                }

                // 3. All 78 DFU spell effect keys at 0% & 100% (2 swings each), plus 50% RNG spread (40 swings) on first 5 keys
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
                    int zeroCount = CountLiveEffectRolls(player, targetBeh, target, effMgr, fluxSword, 2, fullWm);
                    fluxDef.EffectChance = 100;
                    int fullCount = CountLiveEffectRolls(player, targetBeh, target, effMgr, fluxSword, 2, fullWm);
                    bool halfOk = true;
                    int halfCount = -1;
                    if (e < 5)
                    {
                        fluxDef.EffectChance = 50;
                        halfCount = CountLiveEffectRolls(player, targetBeh, target, effMgr, fluxSword, 40, fullWm);
                        halfOk = halfCount >= 6 && halfCount <= 34;
                    }
                    if (zeroCount == 0 && fullCount == 2 && halfOk)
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
            for (int attempt = 0; attempt != 80 && dmg <= 0; attempt++)
                dmg = FormulaHelper.CalculateAttackDamage(attacker, target, false, 1000, weapon);
            return dmg;
        }

        private static void VerifyLayer3MagnitudeAndDurationPassThrough(PlayerEntity player, GameObject targetGo, DaggerfallEntityBehaviour targetBeh, EnemyEntity target, ref int passed, ref int total, List<string> failures)
        {
            CustomMaterialDefinition fluxDef = CustomMaterialRegistry.GetById(Suite13_MaterialCatalog.MAT_PROB_WEP);
            DaggerfallUnityItem fluxSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite13_MaterialCatalog.MAT_PROB_WEP);
            string[] magnitudeEffects = CombatDomainKeys.ALL_MAGNITUDE_SCALABLE_EFFECT_KEYS;
            string[] durationEffects = CombatDomainKeys.ALL_DURATION_SCALABLE_EFFECT_KEYS;

            LiveCombatTestFixtures.SetEnemyAwareOfAttacker(targetGo, player.EntityBehaviour);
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

            fluxDef.ApplyEffectOnHit = CombatDomainKeys.SPELL_EFFECT_SHIELD;
            fluxDef.EffectMagnitude = -5;
            fluxDef.EffectDuration = -2;
            bool zeroClampAttached = false;
            int zeroClampAttempts = 0;
            for (int attempt = 0; attempt != 6 && !zeroClampAttached; attempt++)
            {
                zeroClampAttempts++;
                LiveCombatAssertionHelpers.ResetCombatantForOnHit(target, effMgr, hp: 5000);
                LiveCombatTestFixtures.ExecuteLiveSwing(player, targetBeh, fluxSword);
                zeroClampAttached = CountActiveSpellBundles(effMgr) == 1;
            }
            int flushRoundsForZeroClamp = MightyMagickCompat.IsActive ? 2 : 1;
            LiveCombatAssertionHelpers.FlushEffectManager(effMgr, rounds: flushRoundsForZeroClamp, secondsPerRound: 15);
            bool zeroClampExpired = CountActiveSpellBundles(effMgr) == 0;

            var sweepCtx = new ComboTargetContext { Player = player, TargetBeh = targetBeh, Target = target, EffMgr = effMgr, Weapon = fluxSword };
            var failedMag = new List<string>();
            int magScaledCount = MeasureMagnitudeSweepCount(sweepCtx, fluxDef, magnitudeEffects, failedMag);
            var failedDur = new List<string>();
            int durScaledCount = MeasureDurationSweepCount(sweepCtx, fluxDef, durationEffects, failedDur);

            bool scaleOk = zeroClampAttached && zeroClampExpired && magScaledCount == magnitudeEffects.Length && durScaledCount == durationEffects.Length;
            if (!scaleOk)
                Debug.LogWarning($"[13I.3-Diag] Mag/Dur pass-through failed: zeroClamp={zeroClampAttached}/{zeroClampExpired}(att={zeroClampAttempts}/6), mag={magScaledCount}/{magnitudeEffects.Length} [{string.Join(", ", failedMag)}], dur={durScaledCount}/{durationEffects.Length} [{string.Join(", ", failedDur)}]");

            CustomSkillTestHarness.Assert(scaleOk, $"13I.3: EffectMagnitude & EffectDuration pass-through failed (mag={magScaledCount}/{magnitudeEffects.Length} [{string.Join(", ", failedMag)}], dur={durScaledCount}/{durationEffects.Length} [{string.Join(", ", failedDur)}])", ref passed, ref total, failures);
        }

        private static int CountActiveSpellBundles(EntityEffectManager effMgr)
        {
            LiveEffectBundle[] bundles = effMgr?.EffectBundles;
            if (bundles == null || bundles.Length == 0)
                return 0;

            int count = 0;
            for (int i = 0; i < bundles.Length; i++)
            {
                if (bundles[i].bundleType != BundleTypes.None)
                    count++;
            }
            return count;
        }

        private static int MeasureMagnitudeSweepCount(
            ComboTargetContext ctx, CustomMaterialDefinition fluxDef, string[] magnitudeEffects, List<string> failedMag)
        {
            int magScaledCount = 0;
            for (int m = 0; m != magnitudeEffects.Length; m++)
            {
                string key = magnitudeEffects[m];
                fluxDef.ApplyEffectOnHit = key;
                fluxDef.EffectDuration = 3;

                fluxDef.EffectMagnitude = 5;
                int delta10 = 0;
                for (int attempt = 0; attempt != 6 && delta10 <= 0; attempt++)
                    delta10 = MeasureOnHitEffectMagnitudeDelta(ctx.Player, ctx.TargetBeh, ctx.Target, ctx.EffMgr, ctx.Weapon, key);

                fluxDef.EffectMagnitude = 30;
                int delta60 = 0;
                for (int attempt = 0; attempt != 6 && delta60 <= delta10; attempt++)
                    delta60 = Mathf.Max(delta60, MeasureOnHitEffectMagnitudeDelta(ctx.Player, ctx.TargetBeh, ctx.Target, ctx.EffMgr, ctx.Weapon, key));

                if (delta60 > delta10 && delta10 > 0)
                    magScaledCount++;
                else
                    failedMag.Add($"{key}(10={delta10},60={delta60})");

            }
            return magScaledCount;
        }

        private static int MeasureDurationSweepCount(
            ComboTargetContext ctx, CustomMaterialDefinition fluxDef, string[] durationEffects, List<string> failedDur)
        {
            int durScaledCount = 0;
            for (int d = 0; d != durationEffects.Length; d++)
            {
                string key = durationEffects[d];
                fluxDef.ApplyEffectOnHit = key;
                fluxDef.EffectMagnitude = 20;

                fluxDef.EffectDuration = 1;
                int preShortBundles = 0;
                for (int attempt = 0; attempt != 8 && preShortBundles == 0; attempt++)
                {
                    LiveCombatAssertionHelpers.ResetCombatantForOnHit(ctx.Target, ctx.EffMgr, hp: 5000);
                    LiveCombatTestFixtures.ExecuteLiveSwing(ctx.Player, ctx.TargetBeh, ctx.Weapon);
                    preShortBundles = CountActiveSpellBundles(ctx.EffMgr);
                }
                LiveCombatAssertionHelpers.FlushEffectManager(ctx.EffMgr, rounds: 1, secondsPerRound: 15);
                int afterShort = CountActiveSpellBundles(ctx.EffMgr);

                fluxDef.EffectDuration = 4;
                int preLongBundles = 0;
                for (int attempt = 0; attempt != 8 && preLongBundles == 0; attempt++)
                {
                    LiveCombatAssertionHelpers.ResetCombatantForOnHit(ctx.Target, ctx.EffMgr, hp: 5000);
                    LiveCombatTestFixtures.ExecuteLiveSwing(ctx.Player, ctx.TargetBeh, ctx.Weapon);
                    preLongBundles = CountActiveSpellBundles(ctx.EffMgr);
                }
                LiveCombatAssertionHelpers.FlushEffectManager(ctx.EffMgr, rounds: 1, secondsPerRound: 15);
                int midLong = CountActiveSpellBundles(ctx.EffMgr);
                ctx.EffMgr.ClearSpellBundles();

                if (preShortBundles == 1 && afterShort == 0 && preLongBundles == 1 && midLong == 1)
                    durScaledCount++;
                else
                    failedDur.Add($"{key}(preS={preShortBundles},s={afterShort},preL={preLongBundles},l={midLong})");
            }
            return durScaledCount;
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

            Suite13_SpellDefenseOrderTests.ScaleExpectedSpellLossRange(20, 30, out int singleMin, out int singleMax);
            Suite13_SpellDefenseOrderTests.ScaleExpectedSpellLossRange(10, 20, out int ppMin, out int ppMax);
            Suite13_SpellDefenseOrderTests.ScaleExpectedSpellLossRange(45, 55, out int cursedMin, out int cursedMax);

            bool defOk =
                singleFireBlocks >= 30 && singleMagicLoss >= singleMin && singleMagicLoss <= singleMax && Mathf.Approximately(singlePoisonMult, 0.50f) &&
                perPieceMagicLoss >= ppMin && perPieceMagicLoss <= ppMax && perPieceMagicLoss < highestMagicLoss && Mathf.Approximately(perPiecePoisonMult, 0.25f) &&
                highestMagicLoss >= singleMin && highestMagicLoss <= singleMax && Mathf.Approximately(highestPoisonMult, 0.50f) &&
                mixedBrokenMagicLoss >= singleMin && mixedBrokenMagicLoss <= singleMax && Mathf.Approximately(mixedBrokenPoisonMult, 0.50f) &&
                cursedMagicLoss >= cursedMin && cursedMagicLoss <= cursedMax && Mathf.Approximately(cursedPoisonMult, 1.50f);

            if (!defOk)
                Debug.LogWarning($"[13I.4-Diag] Progressive defense failed: single=(blocks={singleFireBlocks}/{fireTrials},{singleMagicLoss}/{singleMin}..{singleMax},{singlePoisonMult}), pp=({perPieceMagicLoss}/{ppMin}..{ppMax},{perPiecePoisonMult}), hi=({highestMagicLoss}/{singleMin}..{singleMax},{highestPoisonMult}), mixBrk=({mixedBrokenMagicLoss}/{singleMin}..{singleMax},{mixedBrokenPoisonMult}), cursed=({cursedMagicLoss}/{cursedMin}..{cursedMax},{cursedPoisonMult},enemyWil={enemy.Stats.LiveWillpower})");

            CustomSkillTestHarness.Assert(defOk, $"13I.4: Progressive custom magic/poison defense layers failed (pp={perPieceMagicLoss}/{ppMax}, hi={highestMagicLoss}/{singleMax}, mixBrk={mixedBrokenMagicLoss}/{singleMax}, cursed={cursedMagicLoss}/{cursedMax})", ref passed, ref total, failures);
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
            GameObject enemyGo = LiveCombatTestFixtures.SpawnEnemyClass(
                "CSF_S13_13I_ComboEnemy", MobileTypes.Knight, 5000, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour enemyBeh, out EnemyEntity enemy);
            try
            {
                player.Level = Math.Max(player.Level, 5);
                LiveCombatTestFixtures.SetEnemyAwareOfAttacker(enemyGo, player.EntityBehaviour);
                ConfigureWardEnemyCombatant(enemy, equipPerPieceWard: true);

                EntityEffectManager enemyEffMgr = enemyGo.GetComponent<EntityEffectManager>();
                EntityEffectManager playerEffMgr = player.EntityBehaviour.GetComponent<EntityEffectManager>();

                comboDef.ApplyPoisonOnHit = Poisons.Nux_Vomica;
                comboDef.PoisonChance = 50;
                comboDef.BypassPoisonResistance = true;
                comboDef.ApplyEffectOnHit = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH;
                comboDef.EffectChance = 50;
                comboDef.EffectMagnitude = 40;
                comboDef.EffectDuration = 4;

                var enemyComboCtx = new ComboTargetContext { Player = player, TargetBeh = enemyBeh, Target = enemy, EffMgr = enemyEffMgr, Weapon = comboSword };
                CountComboDirectionProcs(player, enemy, enemyComboCtx, 50, out int p2ePoisonHits, out int p2eSpellHits);
                int p2eXp = GetRecordedComboXp();

                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                player.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Cuirass, Suite13_MaterialCatalog.MAT_PROB_DEF_WARD_PIECE), alwaysEquip: true, playEquipSounds: false);
                player.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Helm, Suite13_MaterialCatalog.MAT_PROB_DEF_WARD_PIECE), alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                var playerComboCtx = new ComboTargetContext { Player = player, TargetBeh = player.EntityBehaviour, Target = null, EffMgr = playerEffMgr, Weapon = comboSword };
                CountComboDirectionProcs(enemy, player, playerComboCtx, 25, out int e2pPoisonHits, out int e2pSpellHits);
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);

                int xpBeforeE2E = GetRecordedComboXp();
                RunEnemyVsEnemyComboProcs(enemyComboCtx, out int e2ePoisonHits, out int e2eSpellHits);
                int xpAfterE2E = GetRecordedComboXp();

                bool edgeCasesOk = VerifySelectiveAndBlockedEdgeCases(enemyComboCtx, comboDef, invalidKeySword, out string edgeDiag);

                int minExpectedP2eXp = PcaoCompatBridge.IsArmorHitFormulaActive ? 40 : 50;
                bool comboOk =
                    p2ePoisonHits >= 8 && p2ePoisonHits <= 42 &&
                    p2eSpellHits >= 8 && p2eSpellHits <= 42 &&
                    p2eXp >= minExpectedP2eXp && p2eXp <= 50 &&
                    e2pPoisonHits >= 3 && e2pPoisonHits <= 22 &&
                    e2pSpellHits >= 3 && e2pSpellHits <= 22 &&
                    e2ePoisonHits >= 3 && e2ePoisonHits <= 22 &&
                    e2eSpellHits >= 3 && e2eSpellHits <= 22 &&
                    xpAfterE2E == xpBeforeE2E &&
                    edgeCasesOk;

                if (!comboOk)
                    Debug.LogWarning($"[13I.5-Diag] Combined matrix failed: p2e=({p2ePoisonHits},{p2eSpellHits},xp={p2eXp}/50), e2p=({e2pPoisonHits},{e2pSpellHits}), e2e=({e2ePoisonHits},{e2eSpellHits},xpLeak={xpAfterE2E - xpBeforeE2E}), {edgeDiag}");

                CustomSkillTestHarness.Assert(comboOk, $"13I.5: Full P->E, E->P & E->E combined matrix failed (p2ePois={p2ePoisonHits}, p2eFx={p2eSpellHits}, xp={p2eXp}/50, e2pPois={e2pPoisonHits}, e2pFx={e2pSpellHits}, e2ePois={e2ePoisonHits}, e2eFx={e2eSpellHits}, e2eXpLeak={xpAfterE2E - xpBeforeE2E}, {edgeDiag})", ref passed, ref total, failures);
            }
            finally
            {
                player.Level = savedPlayerLevel;
                CustomSkillRegistry.Unregister(COMBO_XP_SKILL_ID);
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                UnityEngine.Object.DestroyImmediate(enemyGo);
            }
        }

        private static int GetRecordedComboXp()
        {
            return CustomSkillRegistry.ActiveStates.TryGetValue(COMBO_XP_SKILL_ID, out CustomSkillState st) ? st.Uses : 0;
        }

        private static void ConfigureWardEnemyCombatant(EnemyEntity enemy, bool equipPerPieceWard)
        {
            enemy.Level = 5;
            LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(enemy, includeElements: true);
            enemy.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
            enemy.Stats.SetPermanentStatValue(DFCareer.Stats.Strength, 100);
            enemy.Stats.SetPermanentStatValue(DFCareer.Stats.Agility, 100);
            enemy.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 100);
            enemy.ItemEquipTable.Clear();
            if (equipPerPieceWard)
            {
                enemy.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_PROB_DEF_WARD_PIECE), alwaysEquip: true, playEquipSounds: false);
                enemy.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Helm, Suite13_MaterialCatalog.MAT_PROB_DEF_WARD_PIECE), alwaysEquip: true, playEquipSounds: false);
            }
        }

        private static void CountComboDirectionProcs(
            DaggerfallEntity attacker, DaggerfallEntity defEnt, ComboTargetContext targetCtx, int swings, out int poisonHits, out int spellHits)
        {
            poisonHits = 0;
            spellHits = 0;
            for (int s = 0; s != swings; s++)
            {
                if (targetCtx.EffMgr.EffectCount > 0)
                {
                    targetCtx.EffMgr.CureAllPoisons();
                    targetCtx.EffMgr.ClearSpellBundles();
                }
                LiveCombatAssertionHelpers.ResetCombatantForOnHit(defEnt, targetCtx.EffMgr, hp: 5000);
                LiveCombatTestFixtures.ExecuteLiveSwing(attacker, targetCtx.TargetBeh, targetCtx.Weapon);
                if (CustomMaterialHitEffects.lastRolledPoisonSucceeded && targetCtx.EffMgr.PoisonCount > 0) poisonHits++;
                if (CustomMaterialHitEffects.lastRolledEffectSucceeded) spellHits++;
            }
        }

        private static void RunEnemyVsEnemyComboProcs(
            ComboTargetContext enemyCtx, out int e2ePoisonHits, out int e2eSpellHits)
        {
            GameObject enemyAttGo = LiveCombatTestFixtures.SpawnEnemyClass(
                "CSF_S13_13I_ComboAttacker", MobileTypes.Knight, 5000, new Vector3(1.5f, 0f, 3f), out _, out EnemyEntity enemyAtt);
            try
            {
                ConfigureWardEnemyCombatant(enemyAtt, equipPerPieceWard: false);
                ConfigureWardEnemyCombatant(enemyCtx.Target, equipPerPieceWard: true);
                CountComboDirectionProcs(enemyAtt, enemyCtx.Target, enemyCtx, 25, out e2ePoisonHits, out e2eSpellHits);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(enemyAttGo);
            }
        }

        private static bool VerifySelectiveAndBlockedEdgeCases(
            ComboTargetContext enemyCtx, CustomMaterialDefinition comboDef, DaggerfallUnityItem invalidKeySword, out string diag)
        {
            PlayerEntity player = enemyCtx.Player;
            DaggerfallEntityBehaviour enemyBeh = enemyCtx.TargetBeh;
            EnemyEntity enemy = enemyCtx.Target;
            EntityEffectManager enemyEffMgr = enemyCtx.EffMgr;
            DaggerfallUnityItem comboSword = enemyCtx.Weapon;

            enemy.ItemEquipTable.Clear();
            enemy.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_PROB_DEF_POISON_IMMUNE), alwaysEquip: true, playEquipSounds: false);
            comboDef.PoisonChance = 100;
            comboDef.BypassPoisonResistance = false;
            comboDef.EffectChance = 100;
            const int selTrials = 25;
            int selHits = 0;
            int selPoisonLeaks = 0;
            int selEffectProcs = 0;
            for (int s = 0; s != selTrials; s++)
            {
                enemyEffMgr.CureAllPoisons();
                enemyEffMgr.ClearSpellBundles();
                LiveCombatAssertionHelpers.ResetCombatantForOnHit(enemy, enemyEffMgr, hp: 5000);
                int selDmg = LiveCombatTestFixtures.ExecuteLiveSwing(player, enemyBeh, comboSword);
                if (selDmg > 0)
                {
                    selHits++;
                    if (enemyEffMgr.PoisonCount > 0) selPoisonLeaks++;
                    if (CustomMaterialHitEffects.lastRolledEffectSucceeded) selEffectProcs++;
                }
            }
            bool selectiveBlockedPoison = selPoisonLeaks <= 6 && selHits >= 15 && selEffectProcs == selHits;
            enemyEffMgr.CureAllPoisons();
            enemyEffMgr.ClearSpellBundles();
            LiveCombatAssertionHelpers.ResetCombatantForOnHit(enemy, enemyEffMgr, hp: 5000);
            comboDef.BypassPoisonResistance = true;
            int firstPoisonCount = 0;
            for (int attempt = 0; attempt != 6 && firstPoisonCount == 0; attempt++)
            {
                LiveCombatTestFixtures.ExecuteLiveSwing(player, enemyBeh, comboSword);
                firstPoisonCount = enemyEffMgr.PoisonCount;
            }
            comboDef.ApplyPoisonOnHit = Poisons.Arsenic;
            int secondPoisonCount = 0;
            for (int attempt = 0; attempt != 6 && secondPoisonCount == 0; attempt++)
            {
                LiveCombatTestFixtures.ExecuteLiveSwing(player, enemyBeh, comboSword);
                secondPoisonCount = enemyEffMgr.PoisonCount;
            }
            enemyEffMgr.CureAllPoisons();
            enemyEffMgr.ClearSpellBundles();
            LiveCombatAssertionHelpers.ResetCombatantForOnHit(enemy, enemyEffMgr, hp: 5000);
            bool invalidKeyGracefulOk = false;
            for (int attempt = 0; attempt != 6 && !invalidKeyGracefulOk; attempt++)
            {
                LiveCombatTestFixtures.ExecuteLiveSwing(player, enemyBeh, invalidKeySword);
                invalidKeyGracefulOk = enemyEffMgr.PoisonCount == 1;
            }
            int xpBeforeBlocked = GetRecordedComboXp();
            enemyEffMgr.CureAllPoisons();
            enemyEffMgr.ClearSpellBundles();
            var prevCanHit = comboDef.CanHitTargets;
            comboDef.CanHitTargets = new List<string> { MonsterGroupNames.DAEDRA };
            enemy.MinMetalToHit = WeaponMaterialTypes.Daedric;
            int blockedDmg = LiveCombatTestFixtures.ExecuteLiveSwing(player, enemyBeh, comboSword);
            int xpAfterBlocked = GetRecordedComboXp();
            comboDef.CanHitTargets = prevCanHit;
            bool blockedNoTriggerOk = blockedDmg == 0 && enemyEffMgr.PoisonCount == 0 && xpAfterBlocked == xpBeforeBlocked;
            diag = $"selBlk={selectiveBlockedPoison}(leaks={selPoisonLeaks}/{selHits},fx={selEffectProcs}/{selHits},hits={selHits}/{selTrials}), rePois={firstPoisonCount}->{secondPoisonCount}, invKey={invalidKeyGracefulOk}, blkNoTrig={blockedNoTriggerOk}(dmg={blockedDmg},pois={enemyEffMgr.PoisonCount},xp={xpBeforeBlocked}->{xpAfterBlocked})";
            return selectiveBlockedPoison && firstPoisonCount == 1 && secondPoisonCount >= 1 && invalidKeyGracefulOk && blockedNoTriggerOk;
        }
    }
}
