using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 13E: Live Restoration magic verification covering all 8 <c>Fortify-*</c>
    /// attribute buffs, all 8 <c>Heal-&lt;Stat&gt;</c> attribute restorations, core vital heals
    /// (<c>Heal-Health</c>, <c>Heal-Fatigue</c>, <c>Heal-SpellPoints</c>, <c>Regenerate</c>),
    /// and protective/curative effects (<c>FreeAction</c>, <c>Cure-Paralyzation</c>,
    /// <c>Cure-Poison</c>, and <c>SpellAbsorption</c>).
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 13E.1   | Cast all 8 Fortify-&lt;Stat&gt; effects (+15 magnitude)    | Each live attribute rises from 50 to 65
    /// 13E.2   | Drain all 8 stats to 35 then cast Heal-&lt;Stat&gt;        | Each drained attribute restores cleanly to 50
    /// 13E.3   | Cast Heal-Health, Heal-Fatigue, Heal-MP &amp; Regenerate  | HP-&gt;450-&gt;470, Fatigue-&gt;3600 (64x scale), MP-&gt;20
    /// 13E.4   | Cast FreeAction, Cure-Para, Cure-Poison &amp; SpellAbsorb | Flags/poisons clear and SpellAbsorption attaches
    /// </code>
    /// </remarks>
    internal static class Suite13_MagicRestorationTests
    {
        /// <summary>
        /// Executes all Section 13E live Restoration magic checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite13][13E] Running Restoration effects (Fortify x8, Heal x11, Regenerate, Cures, FreeAction, SpellAbsorption) live tests...");

            LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            DFCareer.Tolerance savedPlayerMagicTol = player.Career != null ? player.Career.Magic : DFCareer.Tolerance.Normal;
            if (player.Career != null)
                player.Career.Magic = DFCareer.Tolerance.CriticalWeakness;

            player.MaxHealth = Math.Max(player.MaxHealth, 1000);
            player.CurrentHealth = 400;
            player.CurrentFatigue = 400;
            player.MaxMagicka = Math.Max(player.MaxMagicka, 1000);
            player.CurrentMagicka = 400;
            LiveCombatAssertionHelpers.SetUniformPermanentStats(player, 50);

            EntityEffectManager playerEffMgr = player.EntityBehaviour.GetComponent<EntityEffectManager>();
            try
            {
                VerifyAllEightFortifyStats(player, playerEffMgr, ref passed, ref total, failures);
                VerifyAllEightHealStats(player, playerEffMgr, ref passed, ref total, failures);
                VerifyVitalsHealAndRegenerate(player, playerEffMgr, ref passed, ref total, failures);
                VerifyCuresFreeActionAndSpellAbsorption(player, playerEffMgr, ref passed, ref total, failures);
            }
            finally
            {
                if (player.Career != null)
                    player.Career.Magic = savedPlayerMagicTol;
                LiveCombatAssertionHelpers.SetUniformPermanentStats(player, 50);
                player.IsParalyzed = false;
                player.IsImmuneToParalysis = false;
                playerEffMgr?.CureAllPoisons();
                playerEffMgr?.CureAllAttributes();
                playerEffMgr?.ClearSpellBundles();
            }
        }

        private static void VerifyAllEightFortifyStats(PlayerEntity player, EntityEffectManager playerEffMgr, ref int passed, ref int total, List<string> failures)
        {
            int fortifiesVerified = 0;
            var failedFortifies = new List<string>();
            for (int i = 0; i != CombatDomainKeys.ALL_FORTIFY_STAT_KEYS.Length; i++)
            {
                DFCareer.Stats stat = SkillDefinitionKeys.ALL_STATS[i];
                string key = CombatDomainKeys.ALL_FORTIFY_STAT_KEYS[i];
                LiveCombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, key, 15, durationRounds: 2);
                playerEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
                int liveVal = player.Stats.GetLiveStatValue(stat);
                if (liveVal == 65)
                    fortifiesVerified++;
                else
                    failedFortifies.Add($"{key}={liveVal}/65");
                playerEffMgr.ClearSpellBundles();
            }

            bool allFortifiesOk = fortifiesVerified == 8;
            if (!allFortifiesOk)
                Debug.LogWarning($"[13E.1-Diag] Fortify-Stat matrix failed ({fortifiesVerified}/8): [{string.Join(", ", failedFortifies)}]");
            CustomSkillTestHarness.Assert(allFortifiesOk, $"13E.1: Fortify-<Stat> effects failed ({fortifiesVerified}/8 [{string.Join(", ", failedFortifies)}])", ref passed, ref total, failures);
        }

        private static void VerifyAllEightHealStats(PlayerEntity player, EntityEffectManager playerEffMgr, ref int passed, ref int total, List<string> failures)
        {
            int healStatsVerified = 0;
            var failedHeals = new List<string>();
            for (int i = 0; i != CombatDomainKeys.ALL_HEAL_STAT_KEYS.Length; i++)
            {
                DFCareer.Stats stat = SkillDefinitionKeys.ALL_STATS[i];
                string healKey = CombatDomainKeys.ALL_HEAL_STAT_KEYS[i];
                LiveCombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, CombatDomainKeys.ALL_DRAIN_STAT_KEYS[i], 15, durationRounds: 2);
                playerEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
                int drainedVal = player.Stats.GetLiveStatValue(stat);

                LiveCombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, healKey, 25);
                playerEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
                int healedVal = player.Stats.GetLiveStatValue(stat);

                if (drainedVal == 35 && healedVal == 50)
                    healStatsVerified++;
                else
                    failedHeals.Add($"{healKey}(drained={drainedVal}/35,healed={healedVal}/50)");
                playerEffMgr.CureAllAttributes();
                playerEffMgr.ClearSpellBundles();
            }

            bool allHealStatsOk = healStatsVerified == 8;
            if (!allHealStatsOk)
                Debug.LogWarning($"[13E.2-Diag] Heal-Stat matrix failed ({healStatsVerified}/8): [{string.Join(", ", failedHeals)}]");
            CustomSkillTestHarness.Assert(allHealStatsOk, $"13E.2: Heal-<Stat> effects failed ({healStatsVerified}/8 [{string.Join(", ", failedHeals)}])", ref passed, ref total, failures);
        }

        private static void VerifyVitalsHealAndRegenerate(PlayerEntity player, EntityEffectManager playerEffMgr, ref int passed, ref int total, List<string> failures)
        {
            player.MaxHealth = 1000;
            player.CurrentHealth = 400;
            player.CurrentFatigue = 400;
            player.CurrentMagicka = 5;

            LiveCombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_HEAL_HEALTH, 50);
            LiveCombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_HEAL_FATIGUE, 50);
            LiveCombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_HEAL_SPELL_POINTS, 15);
            int hpAfterHeal = player.CurrentHealth;
            int fatAfterHeal = player.CurrentFatigue;
            int mpAfterHeal = player.CurrentMagicka;
            bool coreHealsOk = hpAfterHeal == 450 && fatAfterHeal == 3600 && mpAfterHeal == 20;

            LiveCombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_REGENERATE, 20, durationRounds: 2);
            int hpAfterRegen = player.CurrentHealth;
            bool regenOk = hpAfterRegen == 470;
            playerEffMgr.ClearSpellBundles();

            bool vitalsOk = coreHealsOk && regenOk;
            if (!vitalsOk)
                Debug.LogWarning($"[13E.3-Diag] Vitals heal/regenerate failed: hp={hpAfterHeal}/450->{hpAfterRegen}/470, fat={fatAfterHeal}/3600, mp={mpAfterHeal}/20");
            CustomSkillTestHarness.Assert(vitalsOk, $"13E.3: Vitals Heal & Regenerate failed (hp={hpAfterHeal}/450->{hpAfterRegen}/470, fat={fatAfterHeal}/3600, mp={mpAfterHeal}/20)", ref passed, ref total, failures);
        }

        private static void VerifyCuresFreeActionAndSpellAbsorption(PlayerEntity player, EntityEffectManager playerEffMgr, ref int passed, ref int total, List<string> failures)
        {
            LiveCombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_FREE_ACTION, 10, durationRounds: 3);
            bool freeActionOk = player.IsImmuneToParalysis;
            playerEffMgr.ClearSpellBundles();
            player.IsImmuneToParalysis = false;

            LiveCombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.HIT_EFFECT_PARALYZE, 10, durationRounds: 3);
            playerEffMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS, SendMessageOptions.DontRequireReceiver);
            playerEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
            bool wasParalyzed = player.IsParalyzed;

            LiveCombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_CURE_PARALYZATION, 10);
            playerEffMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS, SendMessageOptions.DontRequireReceiver);
            playerEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
            bool cureParalyzeOk = wasParalyzed && !player.IsParalyzed;
            playerEffMgr.ClearSpellBundles();
            EntityEffectBundle poisonBundle = playerEffMgr.CreatePoison(Poisons.Nux_Vomica);
            playerEffMgr.AssignBundle(poisonBundle, AssignBundleFlags.BypassSavingThrows);
            bool hadPoison = playerEffMgr.PoisonCount == 1;
            LiveCombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_CURE_POISON, 10);
            bool curePoisonOk = hadPoison && playerEffMgr.PoisonCount == 0;
            LiveCombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_SPELL_ABSORPTION, 10, durationRounds: 3);
            bool spellAbsorbAttached = playerEffMgr.FindIncumbentEffect<SpellAbsorption>() != null;
            playerEffMgr.ClearSpellBundles();
            bool protectiveOk = freeActionOk && cureParalyzeOk && curePoisonOk && spellAbsorbAttached;
            if (!protectiveOk)
                Debug.LogWarning($"[13E.4-Diag] Cures/FreeAction/SpellAbsorption failed: freeAct={freeActionOk}, curePara={cureParalyzeOk}, curePois={curePoisonOk}, absorb={spellAbsorbAttached}");
            CustomSkillTestHarness.Assert(protectiveOk, $"13E.4: FreeAction, Cures & SpellAbsorption failed (freeAct={freeActionOk}, curePara={cureParalyzeOk}, curePois={curePoisonOk}, absorb={spellAbsorbAttached})", ref passed, ref total, failures);
        }
    }
}