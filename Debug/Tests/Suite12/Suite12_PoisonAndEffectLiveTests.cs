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
    /// Section 12D: Live poison and on-hit spell effect verification covering all 12 vanilla
    /// Daggerfall poisons (infection + physiological stat/vital changes), <c>AllowPoison = false</c>
    /// stripping, <c>ContinuousDamage-Health</c> magic-round ticks, <c>PoisonDurationMultiplier</c>,
    /// and multi-school <c>ApplyEffectOnHit</c> across Player and Enemy combatants.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 12D.1   | Live strikes applying each of all 12 vanilla poisons  | PoisonCount == 1 &amp; exact vital/stat changes occur
    /// 12D.2   | ApplyMaterial with AllowPoison = false on poisoned item| Pre-coated poisonType strips to Poisons.None
    /// 12D.3   | ContinuousDamage-Health DoT &amp; 0.5x PoisonDurationMult | DoT ticks HP on magic round; duration pct halves
    /// 12D.4   | 7 multi-school on-hit effects across P-&gt;E, E-&gt;E, E-&gt;P | Every effect activates on defender across all 3 pairs
    /// </code>
    /// </remarks>
    internal static class Suite12_PoisonAndEffectLiveTests
    {
        private const string MAT_POISON_WEP = "csf_s12_poison_wep";
        private const string MAT_NOPOISON_WEP = "csf_s12_nopoison_wep";
        private const string MAT_ANTIVENOM_ARMOR = "csf_s12_antivenom_armor";
        private const string MAT_SPELLBLADE_WEP = "csf_s12_spellblade_wep";

        /// <summary>
        /// Executes all Section 12D live poison and on-hit effect checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12D] Running exhaustive Poison (all 12 vanilla poisons + live physiological effects) & On-Hit Spell Effect live tests...");

            player.Skills.SetPermanentSkillValue(DFCareer.Skills.ShortBlade, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);

            RegisterPoisonAndEffectMaterials();

            DaggerfallUnityItem viperDagger = ItemBuilder.CreateWeapon(Weapons.Dagger, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(viperDagger, MAT_POISON_WEP);

            VerifyAllTwelvePoisonsLive(player, viperDagger, ref passed, ref total, failures);
            VerifyAllowPoisonStripping(ref passed, ref total, failures);
            VerifyContinuousDamageAndPoisonDuration(player, viperDagger, ref passed, ref total, failures);
            VerifyMultiSchoolOnHitWeaponMatrix(player, ref passed, ref total, failures);
        }

        /// <summary>
        /// Registers the temporary poison, anti-poison, and anti-venom materials used in Section 12D.
        /// </summary>
        private static void RegisterPoisonAndEffectMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_POISON_WEP,
                DisplayName = "Viperfang",
                DamageModifier = 4,
                ToHitModifier = 100,
                ApplyPoisonOnHit = Poisons.Nux_Vomica,
                PoisonChance = 100,
                BypassPoisonResistance = true,
                ApplyEffectOnHit = CombatDomainKeys.SPELL_EFFECT_CONTINUOUS_DAMAGE_HEALTH,
                EffectChance = 100,
                EffectMagnitude = 10,
                EffectDuration = 3
            });

            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_NOPOISON_WEP,
                DisplayName = "Purelight",
                DamageModifier = 4,
                AllowPoison = false
            });

            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_ANTIVENOM_ARMOR,
                DisplayName = "Venomward",
                ArmorRating = 10,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_POISON, -100 }
                },
                PoisonDurationMultiplier = 0.5f
            });
        }

        /// <summary>
        /// Test 12D.1: Strikes live enemies with each of the 12 vanilla Daggerfall poisons,
        /// advances world time by 15 game minutes so incubation elapses, and verifies both
        /// infection (<c>PoisonCount == 1</c>) and exact physiological stat/vital changes.
        /// </summary>
        private static void VerifyAllTwelvePoisonsLive(
            PlayerEntity player,
            DaggerfallUnityItem viperDagger,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            int poisonsVerified = 0;
            var failedPoisons = new List<string>();
            CustomMaterialDefinition poisonWepDef = CustomMaterialRegistry.GetById(MAT_POISON_WEP);

            uint savedClassicTime = DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.ToClassicDaggerfallTime();
            try
            {
                for (int pIdx = 0; pIdx != CombatDomainKeys.ALL_VANILLA_POISONS.Length; pIdx++)
                {
                    Poisons poison = CombatDomainKeys.ALL_VANILLA_POISONS[pIdx];
                    poisonWepDef.ApplyPoisonOnHit = poison;

                    GameObject targetGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                        $"CSF_S12_PoisonTarget_{poison}", MobileTypes.OrcWarlord, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 500, new Vector3(0f, 0f, 3f),
                        out DaggerfallEntityBehaviour targetBeh, out EnemyEntity target);
                    try
                    {
                        Suite12_CombatTestFixtures.SetPermissiveHitAc(target);
                        for (int s = 0; s != DaggerfallStats.Count; s++)
                            target.Stats.SetPermanentStatValue(s, 50);

                        target.MaxHealth = 500;
                        target.CurrentHealth = 500;
                        target.CurrentFatigue = 250;
                        target.MaxMagicka = 500;
                        target.CurrentMagicka = 250;

                        EntityEffectManager effMgr = targetGo.GetComponent<EntityEffectManager>();
                        int dmg = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, targetBeh, viperDagger);
                        int hpAfterHit = target.CurrentHealth;

                        // Advance 15 game minutes so minutesToStart (max 12) elapses and poison ticks active rounds.
                        DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.RaiseTime(15 * 60);
                        effMgr.SendMessage(DfuReflectionKeys.MSG_ON_NEW_MAGIC_ROUND, SendMessageOptions.DontRequireReceiver);
                        effMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);

                        bool infected = dmg > 0 && effMgr != null && effMgr.PoisonCount == 1;
                        bool effectApplied = VerifyPoisonPhysiologicalEffect(poison, target, hpAfterHit, 250, 250);
                        if (infected && effectApplied)
                            poisonsVerified++;
                        else
                            failedPoisons.Add($"{poison}(inf={infected},fx={effectApplied})");
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(targetGo);
                    }
                }
            }
            finally
            {
                DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.FromClassicDaggerfallTime(savedClassicTime);
            }

            bool allPoisonsOk = poisonsVerified == CombatDomainKeys.ALL_VANILLA_POISONS.Length;
            if (!allPoisonsOk)
                Debug.LogWarning($"[12D.1-Diag] Vanilla poison matrix failed ({poisonsVerified}/{CombatDomainKeys.ALL_VANILLA_POISONS.Length}): [{string.Join(", ", failedPoisons)}]");

            CustomSkillTestHarness.Assert(
                allPoisonsOk,
                $"12D.1: All-12 vanilla poisons live check failed ({poisonsVerified}/{CombatDomainKeys.ALL_VANILLA_POISONS.Length}: [{string.Join(", ", failedPoisons)}])",
                ref passed, ref total, failures);
        }

        /// <summary>
        /// Test 12D.2: Verifies that applying a material with <c>AllowPoison = false</c>
        /// immediately strips pre-coated vanilla poison (<see cref="Poisons.None"/>).
        /// </summary>
        private static void VerifyAllowPoisonStripping(ref int passed, ref int total, List<string> failures)
        {
            DaggerfallUnityItem pureSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            pureSword.poisonType = Poisons.Nux_Vomica;
            CustomMaterialRegistry.ApplyMaterial(pureSword, MAT_NOPOISON_WEP);
            bool allowPoisonBlocked = pureSword.poisonType == Poisons.None;

            if (!allowPoisonBlocked)
                Debug.LogWarning($"[12D.2-Diag] AllowPoison=false failed to strip poison: poisonType={pureSword.poisonType}");

            CustomSkillTestHarness.Assert(
                allowPoisonBlocked,
                $"12D.2: AllowPoison=false failed to strip pre-coated poison (poisonType={pureSword.poisonType})",
                ref passed, ref total, failures);
        }

        /// <summary>
        /// Test 12D.3: Verifies live <c>ContinuousDamage-Health</c> magic-round HP ticks on hit
        /// and <c>PoisonDurationMultiplier = 0.5f</c> halving poison saving-throw duration percentage.
        /// </summary>
        private static void VerifyContinuousDamageAndPoisonDuration(
            PlayerEntity player,
            DaggerfallUnityItem viperDagger,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            GameObject dotTargetGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_DotTarget", MobileTypes.OrcWarlord, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 400, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour dotTargetBeh, out EnemyEntity dotTarget);
            try
            {
                Suite12_CombatTestFixtures.SetPermissiveHitAc(dotTarget);
                dotTarget.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 1);
                dotTarget.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 1);
                if (dotTarget.Career != null)
                    dotTarget.Career.Magic = DFCareer.Tolerance.CriticalWeakness;

                EntityEffectManager dotEffMgr = dotTargetGo.GetComponent<EntityEffectManager>();
                int hitDmg = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, dotTargetBeh, viperDagger);
                int hpAfterImpact = dotTarget.CurrentHealth;

                uint beforeDotTime = DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.ToClassicDaggerfallTime();
                try
                {
                    // Round 1 flushes pendingBundles into active instancedBundles; Round 2 executes ContinuousDamage-Health MagicRound tick.
                    DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.RaiseTime(60);
                    dotEffMgr.SendMessage(DfuReflectionKeys.MSG_ON_NEW_MAGIC_ROUND, SendMessageOptions.DontRequireReceiver);
                    DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.RaiseTime(60);
                    dotEffMgr.SendMessage(DfuReflectionKeys.MSG_ON_NEW_MAGIC_ROUND, SendMessageOptions.DontRequireReceiver);
                }
                finally
                {
                    DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.FromClassicDaggerfallTime(beforeDotTime);
                }

                int hpAfterRound = dotTarget.CurrentHealth;
                bool dotTickedHp = hitDmg > 0 && hpAfterImpact == 400 - hitDmg && hpAfterRound != hpAfterImpact;
                if (!dotTickedHp)
                    Debug.LogWarning($"[12D-DotDiag] hitDmg={hitDmg}, hpAfterImpact={hpAfterImpact} (expected {400 - hitDmg}), hpAfterRound={hpAfterRound}, effectCount={dotEffMgr?.EffectCount}, magicTol={dotTarget.Career?.Magic}");

                Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
                DaggerfallUnityItem venomCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(venomCuirass, MAT_ANTIVENOM_ARMOR);
                player.ItemEquipTable.EquipItem(venomCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

                int savedWil = player.Stats.GetPermanentStatValue(DFCareer.Stats.Willpower);
                int savedLck = player.Stats.GetPermanentStatValue(DFCareer.Stats.Luck);
                DFCareer.Tolerance savedPoisonTol = player.Career != null ? player.Career.Poison : DFCareer.Tolerance.Normal;
                DFCareer.Tolerance savedMagicTol = player.Career != null ? player.Career.Magic : DFCareer.Tolerance.Normal;
                int poisonPctWithHalfMult;
                try
                {
                    player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 1);
                    player.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 1);
                    if (player.Career != null)
                    {
                        player.Career.Poison = DFCareer.Tolerance.CriticalWeakness;
                        player.Career.Magic = DFCareer.Tolerance.CriticalWeakness;
                    }
                    poisonPctWithHalfMult = FormulaHelper.SavingThrow(DFCareer.Elements.DiseaseOrPoison, DFCareer.EffectFlags.Poison, player, -500);
                }
                finally
                {
                    player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, savedWil);
                    player.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, savedLck);
                    if (player.Career != null)
                    {
                        player.Career.Poison = savedPoisonTol;
                        player.Career.Magic = savedMagicTol;
                    }
                    Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
                }

                // 100% * 0.5 = 50 (or 38..48 if the 5% minimum-save roll lands on savingThrow=5).
                bool poisonDurationHalved = poisonPctWithHalfMult >= 38 && poisonPctWithHalfMult <= 50;
                bool dotAndDurationOk = dotTickedHp && poisonDurationHalved;
                if (!dotAndDurationOk)
                    Debug.LogWarning($"[12D.3-Diag] DoT/Duration check failed: dotTick={dotTickedHp} ({hpAfterImpact}->{hpAfterRound}), durationPct={poisonPctWithHalfMult}/50");

                CustomSkillTestHarness.Assert(
                    dotAndDurationOk,
                    $"12D.3: ContinuousDamage-Health tick or PoisonDurationMultiplier failed (dotTick={dotTickedHp} [{hpAfterImpact}->{hpAfterRound}], durationPct={poisonPctWithHalfMult}/50)",
                    ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(dotTargetGo);
            }
        }

        /// <summary>
        /// Test 12D.4: Verifies multi-school <c>ApplyEffectOnHit</c> payloads across
        /// <c>Player -&gt; Enemy</c>, <c>Enemy -&gt; Enemy</c>, and <c>Enemy -&gt; Player</c>.
        /// </summary>
        private static void VerifyMultiSchoolOnHitWeaponMatrix(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            string detail = "OK";
            // SoulTrap is excluded because DFU restricts SoulTrap targets strictly to EnemyMonster.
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
                MaterialId = MAT_SPELLBLADE_WEP,
                DisplayName = "Spellblade",
                DamageModifier = 4,
                ToHitModifier = 100,
                ApplyEffectOnHit = CombatDomainKeys.HIT_EFFECT_PARALYZE,
                EffectChance = 100,
                EffectMagnitude = 100,
                EffectDuration = 3
            });

            CustomMaterialDefinition def = CustomMaterialRegistry.GetById(MAT_SPELLBLADE_WEP);
            DaggerfallUnityItem spellSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(spellSword, MAT_SPELLBLADE_WEP);

            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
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

            GameObject enemyAttGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_OnHitAttacker", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 500, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour _, out EnemyEntity enemyAtt);

            GameObject enemyDefGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_OnHitDefender", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 1000, new Vector3(0f, 0f, 4f),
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
                Debug.LogWarning($"[12D.4-Diag] Multi-school on-hit matrix failed: {detail}");

            CustomSkillTestHarness.Assert(
                matrixOk,
                $"12D.4: Multi-school ApplyEffectOnHit matrix failed ({detail})",
                ref passed, ref total, failures);
        }

        private struct OnHitDefenderTarget
        {
            public DaggerfallEntityBehaviour Behaviour;
            public DaggerfallEntity Entity;
            public EntityEffectManager EffectMgr;
        }

        /// <summary>
        /// Resets <paramref name="target"/>, executes a single live swing with <paramref name="weapon"/>,
        /// flushes magic round updates, and verifies that <paramref name="effectKey"/> activated.
        /// </summary>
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
            ResetCombatantForOnHitCheck(defender, defenderEffMgr);

            int dmg = Suite12_CombatTestFixtures.ExecuteLiveSwing(attacker, target.Behaviour, weapon);
            defenderEffMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS, SendMessageOptions.DontRequireReceiver);
            defenderEffMgr.SendMessage(DfuReflectionKeys.MSG_ON_NEW_MAGIC_ROUND, SendMessageOptions.DontRequireReceiver);
            defenderEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);

            if ((requiresHpLoss && dmg <= 0) || !VerifyOnHitApplied(effectKey, defender, defenderEffMgr))
            {
                detail = $"{directionLabel} failed for {effectKey} (dmg={dmg})";
                Debug.LogWarning($"[12D-OnHitDiag] {detail}, effectCount={defenderEffMgr?.EffectCount}, isParalyzed={defender.IsParalyzed}, isSilenced={defender.IsSilenced}, liveStr={defender.Stats.GetLiveStatValue(DFCareer.Stats.Strength)}");
                return false;
            }

            defenderEffMgr.CureAllAttributes();
            defenderEffMgr.ClearSpellBundles();
            return true;
        }

        /// <summary>
        /// Clears active spell bundles, attribute drains, and status flags on
        ///  between on-hit effect checks.
        /// </summary>
        private static void ResetCombatantForOnHitCheck(DaggerfallEntity entity, EntityEffectManager effMgr)
        {
            effMgr.CureAllAttributes();
            effMgr.ClearSpellBundles();
            entity.IsParalyzed = false;
            entity.IsSilenced = false;
            entity.MagicalConcealmentFlags = MagicalConcealmentFlags.None;
            if (entity is EnemyEntity enemy)
                enemy.SoulTrapActive = false;
            entity.Stats.SetPermanentStatValue(DFCareer.Stats.Strength, 50);
            entity.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 1);
            entity.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 1);
            entity.CurrentHealth = Math.Max(entity.CurrentHealth, 500);
            entity.CurrentFatigue = 300;
            entity.CurrentMagicka = 300;
            Suite12_CombatTestFixtures.SetPermissiveHitAc(entity);
        }

        /// <summary>
        /// Evaluates whether <paramref name="effectKey"/> produced its expected live status flag,
        /// stat/vital delta, or active spell bundle on <paramref name="target"/>.
        /// </summary>
        private static bool VerifyOnHitApplied(string effectKey, DaggerfallEntity target, EntityEffectManager targetEffMgr)
        {
            switch (effectKey)
            {
                case CombatDomainKeys.HIT_EFFECT_PARALYZE:
                    return target.IsParalyzed;
                case CombatDomainKeys.HIT_EFFECT_SILENCE:
                    return target.IsSilenced;
                case CombatDomainKeys.SPELL_EFFECT_SOUL_TRAP:
                    return target is EnemyEntity enemy && enemy.SoulTrapActive;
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

        /// <summary>
        /// Verifies that <paramref name="poison"/> inflicted its exact expected physiological stat
        /// and/or vital change on <paramref name="target"/> after incubation elapsed.
        /// </summary>
        private static bool VerifyPoisonPhysiologicalEffect(Poisons poison, EnemyEntity target, int hpBeforeTick, int baseFatigue, int baseMagicka)
        {
            switch (poison)
            {
                case Poisons.Nux_Vomica:
                case Poisons.Moonseed:
                case Poisons.Pyrrhic_Acid:
                    return target.CurrentHealth != hpBeforeTick;

                case Poisons.Arsenic:
                    return target.CurrentHealth != hpBeforeTick &&
                           target.Stats.GetLiveStatValue(DFCareer.Stats.Endurance) != 50;

                case Poisons.Drothweed:
                    return target.Stats.GetLiveStatValue(DFCareer.Stats.Strength) != 50 &&
                    target.Stats.GetLiveStatValue(DFCareer.Stats.Agility) != 50 &&
                    target.Stats.GetLiveStatValue(DFCareer.Stats.Speed) != 50;
                case Poisons.Somnalius:
                    return target.CurrentFatigue != baseFatigue;
                case Poisons.Magebane:
                    return target.Stats.GetLiveStatValue(DFCareer.Stats.Willpower) != 50 &&
                    target.CurrentMagicka != baseMagicka;
                case Poisons.Thyrwort:
                    return target.Stats.GetLiveStatValue(DFCareer.Stats.Willpower) != 50 &&
                    target.Stats.GetLiveStatValue(DFCareer.Stats.Personality) != 50;
                case Poisons.Indulcet:
                    return target.CurrentFatigue != baseFatigue &&
                    target.Stats.GetLiveStatValue(DFCareer.Stats.Luck) > 50;
                case Poisons.Sursum:
                    return target.Stats.GetLiveStatValue(DFCareer.Stats.Intelligence) != 50 &&
                    target.Stats.GetLiveStatValue(DFCareer.Stats.Strength) > 50;
                case Poisons.Quaesto_Vil:
                    return target.Stats.GetLiveStatValue(DFCareer.Stats.Willpower) != 50 &&
                    target.CurrentFatigue > baseFatigue;
                case Poisons.Aegrotat:
                    return target.Stats.GetLiveStatValue(DFCareer.Stats.Endurance) != 50 &&
                    target.CurrentMagicka > baseMagicka;
                default:
                    return false;
            }
        }
    }
}