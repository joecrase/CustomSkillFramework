using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 13C: Live custom material <c>ApplyEffectOnHit</c> verification covering
    /// <c>ContinuousDamage-Health</c> magic-round HP ticks and 7 multi-school on-hit payloads
    /// across <c>Player -&gt; Enemy</c>, <c>Enemy -&gt; Enemy</c>, and <c>Enemy -&gt; Player</c>.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 13C.1   | ContinuousDamage-Health DoT on hit across magic rounds| DoT ticks target HP down on subsequent magic round
    /// 13C.2   | 7 multi-school on-hit effects across P-&gt;E, E-&gt;E, E-&gt;P | Every effect activates on defender across all 3 pairs
    /// </code>
    /// </remarks>
    internal static class Suite13_MaterialOnHitEffectLiveTests
    {
        /// <summary>
        /// Executes all Section 13C live custom material on-hit effect checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite13][13C] Running ContinuousDamage-Health DoT & Multi-School ApplyEffectOnHit live tests...");

            player.Skills.SetPermanentSkillValue(DFCareer.Skills.ShortBlade, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
            Suite13_MaterialCatalog.RegisterPoisonAndEffectMaterials();

            VerifyContinuousDamageOnHit(player, ref passed, ref total, failures);
            VerifyMultiSchoolOnHitWeaponMatrix(player, ref passed, ref total, failures);
        }

        private static void VerifyContinuousDamageOnHit(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            DaggerfallUnityItem viperDagger = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Dagger, Suite13_MaterialCatalog.MAT_POISON_WEP);
            GameObject dotTargetGo = LiveCombatTestFixtures.CreateLiveEnemy(
                "CSF_S13_DotTarget", MobileTypes.OrcWarlord, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 400, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour dotTargetBeh, out EnemyEntity dotTarget);
            try
            {
                LiveCombatTestFixtures.SetPermissiveHitAc(dotTarget);
                LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(dotTarget);

                EntityEffectManager dotEffMgr = dotTargetGo.GetComponent<EntityEffectManager>();
                int hitDmg = LiveCombatTestFixtures.ExecuteLiveSwing(player, dotTargetBeh, viperDagger);
                int hpAfterImpact = dotTarget.CurrentHealth;

                LiveCombatAssertionHelpers.FlushEffectManager(dotEffMgr, rounds: 2, secondsPerRound: 60);

                int hpAfterRound = dotTarget.CurrentHealth;
                bool dotTickedHp = hitDmg > 0 && hpAfterImpact == 400 - hitDmg && hpAfterRound != hpAfterImpact;
                if (!dotTickedHp)
                    Debug.LogWarning($"[13C.1-Diag] hitDmg={hitDmg}, hpAfterImpact={hpAfterImpact}/{400 - hitDmg}, hpAfterRound={hpAfterRound}");

                CustomSkillTestHarness.Assert(
                    dotTickedHp,
                    $"13C.1: ContinuousDamage-Health DoT tick failed ({hpAfterImpact}->{hpAfterRound})",
                    ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(dotTargetGo);
            }
        }

        private static void VerifyMultiSchoolOnHitWeaponMatrix(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            string detail = "OK";
            string[] schoolEffectKeys =
            {
                CombatDomainKeys.HIT_EFFECT_PARALYZE,
                CombatDomainKeys.HIT_EFFECT_SILENCE,
                CombatDomainKeys.SPELL_EFFECT_DRAIN_STRENGTH,
                CombatDomainKeys.SPELL_EFFECT_DAMAGE_FATIGUE,
                CombatDomainKeys.SPELL_EFFECT_DAMAGE_SPELL_POINTS,
                CombatDomainKeys.SPELL_EFFECT_CHAMELEON_TRUE,
                CombatDomainKeys.SPELL_EFFECT_SHIELD
            };

            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = Suite13_MaterialCatalog.MAT_SPELLBLADE_WEP,
                DisplayName = "Spellblade",
                DamageModifier = 4,
                ToHitModifier = 100,
                ApplyEffectOnHit = CombatDomainKeys.HIT_EFFECT_PARALYZE,
                EffectChance = 100,
                EffectMagnitude = 100,
                EffectDuration = 3
            });

            CustomMaterialDefinition def = CustomMaterialRegistry.GetById(Suite13_MaterialCatalog.MAT_SPELLBLADE_WEP);
            DaggerfallUnityItem spellSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite13_MaterialCatalog.MAT_SPELLBLADE_WEP);

            LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            EntityEffectManager playerEffMgr = player.EntityBehaviour.GetComponent<EntityEffectManager>();
            int savedPlayerStr = player.Stats.GetPermanentStatValue(DFCareer.Stats.Strength);
            int savedPlayerWil = player.Stats.GetPermanentStatValue(DFCareer.Stats.Willpower);
            int savedPlayerLck = player.Stats.GetPermanentStatValue(DFCareer.Stats.Luck);
            DFCareer.Tolerance savedPlayerMagicTol = player.Career != null ? player.Career.Magic : DFCareer.Tolerance.Normal;
            if (player.Career != null)
                player.Career.Magic = DFCareer.Tolerance.CriticalWeakness;
            player.Stats.SetPermanentStatValue(DFCareer.Stats.Strength, 50);
            player.MaxHealth = Math.Max(player.MaxHealth, 1000);
            player.MaxMagicka = Math.Max(player.MaxMagicka, 1000);

            GameObject enemyAttGo = LiveCombatTestFixtures.CreateLiveEnemy(
                "CSF_S13_OnHitAttacker", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 500, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour _, out EnemyEntity enemyAtt);
            GameObject enemyDefGo = LiveCombatTestFixtures.CreateLiveEnemy(
                "CSF_S13_OnHitDefender", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 1000, new Vector3(0f, 0f, 4f),
                out DaggerfallEntityBehaviour enemyDefBeh, out EnemyEntity enemyDef);

            bool matrixOk = true;
            try
            {
                enemyAtt.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
                if (enemyDef.Career != null)
                {
                    enemyDef.Career.Paralysis = DFCareer.Tolerance.Normal;
                    enemyDef.Career.Magic = DFCareer.Tolerance.CriticalWeakness;
                }
                EntityEffectManager enemyDefEffMgr = enemyDefGo.GetComponent<EntityEffectManager>();
                var enemyTarget = new OnHitDefenderTarget { Behaviour = enemyDefBeh, Entity = enemyDef, EffectMgr = enemyDefEffMgr };
                var playerTarget = new OnHitDefenderTarget { Behaviour = player.EntityBehaviour, Entity = player, EffectMgr = playerEffMgr };

                for (int i = 0; i != schoolEffectKeys.Length; i++)
                {
                    string key = schoolEffectKeys[i];
                    def.ApplyEffectOnHit = key;
                    if (!ExecuteAndVerifySingleOnHitSwing("P->E", key, player, enemyTarget, spellSword, out detail) ||
                        !ExecuteAndVerifySingleOnHitSwing("E->E", key, enemyAtt, enemyTarget, spellSword, out detail) ||
                        !ExecuteAndVerifySingleOnHitSwing("E->P", key, enemyAtt, playerTarget, spellSword, out detail))
                    {
                        matrixOk = false;
                        break;
                    }
                }
            }
            finally
            {
                if (player.Career != null)
                    player.Career.Magic = savedPlayerMagicTol;
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Strength, savedPlayerStr);
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, savedPlayerWil);
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, savedPlayerLck);
                player.IsParalyzed = false;
                player.IsSilenced = false;
                player.MagicalConcealmentFlags = MagicalConcealmentFlags.None;
                playerEffMgr?.CureAllAttributes();
                playerEffMgr?.ClearSpellBundles();
                UnityEngine.Object.DestroyImmediate(enemyAttGo);
                UnityEngine.Object.DestroyImmediate(enemyDefGo);
            }

            if (!matrixOk)
                Debug.LogWarning($"[13C.2-Diag] Multi-school on-hit matrix failed: {detail}");

            CustomSkillTestHarness.Assert(
                matrixOk,
                $"13C.2: Multi-school ApplyEffectOnHit matrix failed ({detail})",
                ref passed, ref total, failures);
        }

        private static bool ExecuteAndVerifySingleOnHitSwing(
            string directionLabel,
            string effectKey,
            DaggerfallEntity attacker,
            OnHitDefenderTarget target,
            DaggerfallUnityItem weapon,
            out string detail)
        {
            detail = "OK";
            DaggerfallEntity defender = target.Entity;
            EntityEffectManager defenderEffMgr = target.EffectMgr;
            bool requiresHpLoss = effectKey != CombatDomainKeys.SPELL_EFFECT_SHIELD;
            int dmg = 0;

            // DFU's BypassSavingThrows does not bypass the 5% minimum SavingThrow floor inside GetMagnitude()
            // for SupportMagnitude effects (Drain-Strength, Damage-Fatigue, Damage-SpellPoints); allow up to 4 swings.
            for (int attempt = 0; attempt != 4; attempt++)
            {
                LiveCombatAssertionHelpers.ResetCombatantForOnHit(defender, defenderEffMgr, hp: 500);
                dmg = LiveCombatTestFixtures.ExecuteLiveSwing(attacker, target.Behaviour, weapon);
                LiveCombatAssertionHelpers.FlushEffectManager(defenderEffMgr, rounds: 1, secondsPerRound: 5);
                if ((!requiresHpLoss || dmg > 0) && VerifyOnHitApplied(effectKey, defender, defenderEffMgr))
                {
                    defenderEffMgr.CureAllAttributes();
                    defenderEffMgr.ClearSpellBundles();
                    return true;
                }
            }

            detail = $"{directionLabel} failed for {effectKey} after 4 attempts (dmg={dmg})";
            return false;
        }
        private static bool VerifyOnHitApplied(string effectKey, DaggerfallEntity target, EntityEffectManager targetEffMgr)
        {
            switch (effectKey)
            {
                case CombatDomainKeys.HIT_EFFECT_PARALYZE:
                    return target.IsParalyzed;
                case CombatDomainKeys.HIT_EFFECT_SILENCE:
                    return target.IsSilenced;
                case CombatDomainKeys.SPELL_EFFECT_DRAIN_STRENGTH:
                    return target.Stats.GetLiveStatValue(DFCareer.Stats.Strength) != 50;
                case CombatDomainKeys.SPELL_EFFECT_DAMAGE_FATIGUE:
                    return target.CurrentFatigue != 300;
                case CombatDomainKeys.SPELL_EFFECT_DAMAGE_SPELL_POINTS:
                    return target.CurrentMagicka != 300;
                case CombatDomainKeys.SPELL_EFFECT_CHAMELEON_TRUE:
                case CombatDomainKeys.SPELL_EFFECT_SHIELD:
                    return targetEffMgr.EffectBundles != null && targetEffMgr.EffectBundles.Length != 0;
                default:
                    return false;
            }
        }
    }
}