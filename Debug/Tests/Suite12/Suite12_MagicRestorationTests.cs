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
    /// Section 12F: Live Restoration magic verification covering all 8 <c>Fortify-*</c>
    /// attribute buffs, all 8 <c>Heal-&lt;Stat&gt;</c> attribute restorations, core vital heals
    /// (<c>Heal-Health</c>, <c>Heal-Fatigue</c>, <c>Heal-SpellPoints</c>, <c>Regenerate</c>),
    /// and protective/curative effects (<c>FreeAction</c>, <c>Cure-Paralyzation</c>,
    /// <c>Cure-Poison</c>, and <c>SpellAbsorption</c>).
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 12F.1   | Cast all 8 Fortify-&lt;Stat&gt; effects (+15 magnitude)    | Each live attribute rises from 50 to 65
    /// 12F.2   | Drain all 8 stats to 35 then cast Heal-&lt;Stat&gt;        | Each drained attribute restores cleanly to 50
    /// 12F.3   | Cast Heal-Health, Heal-Fatigue, Heal-MP &amp; Regenerate  | HP-&gt;450-&gt;470, Fatigue-&gt;3600 (64x scale), MP-&gt;20
    /// 12F.4   | Cast FreeAction, Cure-Para, Cure-Poison &amp; SpellAbsorb | Flags/poisons clear and SpellAbsorption attaches
    /// </code>
    /// </remarks>
    internal static class Suite12_MagicRestorationTests
    {
        /// <summary>
        /// Executes all Section 12F live Restoration magic checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12F-Restoration] Running exhaustive Restoration effects (Fortify x8, Heal x11, Regenerate, Cures, FreeAction, SpellAbsorption) live tests...");

            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
            DFCareer.Tolerance savedPlayerMagicTol = player.Career != null ? player.Career.Magic : DFCareer.Tolerance.Normal;
            if (player.Career != null)
                player.Career.Magic = DFCareer.Tolerance.CriticalWeakness;

            player.MaxHealth = Math.Max(player.MaxHealth, 1000);
            player.CurrentHealth = 400;
            player.CurrentFatigue = 400;
            player.MaxMagicka = Math.Max(player.MaxMagicka, 1000);
            player.CurrentMagicka = 400;
            for (int s = 0; s != SkillDefinitionKeys.ALL_STATS.Length; s++)
                player.Stats.SetPermanentStatValue(SkillDefinitionKeys.ALL_STATS[s], 50);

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
                for (int s = 0; s != SkillDefinitionKeys.ALL_STATS.Length; s++)
                    player.Stats.SetPermanentStatValue(SkillDefinitionKeys.ALL_STATS[s], 50);
                player.IsParalyzed = false;
                player.IsImmuneToParalysis = false;
                playerEffMgr?.CureAllPoisons();
                playerEffMgr?.CureAllAttributes();
                playerEffMgr?.ClearSpellBundles();
            }
        }

        /// <summary>
        /// Test 12F.1: Verifies all 8 <c>Fortify-&lt;Stat&gt;</c> effects raise the player's
        /// live attribute from 50 to 65 when cast with <see cref="TargetTypes.CasterOnly"/>.
        /// </summary>
        private static void VerifyAllEightFortifyStats(
            PlayerEntity player,
            EntityEffectManager playerEffMgr,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            int fortifiesVerified = 0;
            for (int i = 0; i != CombatDomainKeys.ALL_FORTIFY_STAT_KEYS.Length; i++)
            {
                DFCareer.Stats stat = SkillDefinitionKeys.ALL_STATS[i];
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, CombatDomainKeys.ALL_FORTIFY_STAT_KEYS[i], 15, durationRounds: 2);
                playerEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
                int liveStat = player.Stats.GetLiveStatValue(stat);
                if (liveStat == 65)
                    fortifiesVerified++;
                else
                    Debug.LogWarning($"[12F-FortDiag] {CombatDomainKeys.ALL_FORTIFY_STAT_KEYS[i]} failed: liveStat={liveStat}/65");
                playerEffMgr.ClearSpellBundles();
            }

            bool allFortifiesOk = fortifiesVerified == 8;
            if (!allFortifiesOk)
                Debug.LogWarning($"[12F.1-Diag] Fortify-Stat matrix failed: {fortifiesVerified}/8 stats reached 65.");

            CustomSkillTestHarness.Assert(
                allFortifiesOk,
                $"12F.1: Fortify-<Stat> effects failed ({fortifiesVerified}/8)",
                ref passed, ref total, failures);
        }

        /// <summary>
        /// Test 12F.2: Drains each of the 8 attributes from 50 to 35 and verifies that its
        /// corresponding <c>Heal-&lt;Stat&gt;</c> effect restores the live attribute to 50.
        /// </summary>
        private static void VerifyAllEightHealStats(
            PlayerEntity player,
            EntityEffectManager playerEffMgr,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            int healStatsVerified = 0;
            for (int i = 0; i != CombatDomainKeys.ALL_HEAL_STAT_KEYS.Length; i++)
            {
                DFCareer.Stats stat = SkillDefinitionKeys.ALL_STATS[i];
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, CombatDomainKeys.ALL_DRAIN_STAT_KEYS[i], 15, durationRounds: 2);
                playerEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
                int drainedVal = player.Stats.GetLiveStatValue(stat);

                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, CombatDomainKeys.ALL_HEAL_STAT_KEYS[i], 25);
                playerEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
                int healedVal = player.Stats.GetLiveStatValue(stat);

                if (drainedVal == 35 && healedVal == 50)
                    healStatsVerified++;
                else
                    Debug.LogWarning($"[12F-HealStatDiag] {CombatDomainKeys.ALL_HEAL_STAT_KEYS[i]} failed: drainedVal={drainedVal}/35, healedVal={healedVal}/50");
                playerEffMgr.CureAllAttributes();
                playerEffMgr.ClearSpellBundles();
            }

            bool allHealStatsOk = healStatsVerified == 8;
            if (!allHealStatsOk)
                Debug.LogWarning($"[12F.2-Diag] Heal-Stat matrix failed: {healStatsVerified}/8 stats restored to 50.");

            CustomSkillTestHarness.Assert(
                allHealStatsOk,
                $"12F.2: Heal-<Stat> effects failed ({healStatsVerified}/8)",
                ref passed, ref total, failures);
        }

        /// <summary>
        /// Test 12F.3: Verifies <c>Heal-Health</c>, <c>Heal-Fatigue</c> (64x DFU fatigue scaling),
        /// <c>Heal-SpellPoints</c>, and <c>Regenerate</c> on the live player.
        /// </summary>
        private static void VerifyVitalsHealAndRegenerate(
            PlayerEntity player,
            EntityEffectManager playerEffMgr,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            player.MaxHealth = 1000;
            player.CurrentHealth = 400;
            player.CurrentFatigue = 400;
            player.CurrentMagicka = 5;

            Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_HEAL_HEALTH, 50);
            Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_HEAL_FATIGUE, 50);
            Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_HEAL_SPELL_POINTS, 15);
            bool coreHealsOk = player.CurrentHealth == 450 && player.CurrentFatigue == 3600 && player.CurrentMagicka == 20;
            if (!coreHealsOk)
                Debug.LogWarning($"[12F-CoreHealDiag] hp={player.CurrentHealth}/450, fat={player.CurrentFatigue}/3600 (max={player.MaxFatigue}), mp={player.CurrentMagicka}/20 (max={player.MaxMagicka})");

            Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_REGENERATE, 20, durationRounds: 2);
            bool regenOk = player.CurrentHealth == 470;
            if (!regenOk)
                Debug.LogWarning($"[12F-RegenDiag] hp={player.CurrentHealth}/470");
            playerEffMgr.ClearSpellBundles();

            bool vitalsOk = coreHealsOk && regenOk;
            if (!vitalsOk)
                Debug.LogWarning($"[12F.3-Diag] Vitals heal/regenerate failed: coreHeal={coreHealsOk}, regen={regenOk}");

            CustomSkillTestHarness.Assert(
                vitalsOk,
                $"12F.3: Vitals Heal & Regenerate failed (coreHeal={coreHealsOk}, regen={regenOk})",
                ref passed, ref total, failures);
        }

        /// <summary>
        /// Test 12F.4: Verifies <c>FreeAction</c>, <c>Cure-Paralyzation</c>, <c>Cure-Poison</c>,
        /// and <see cref="SpellAbsorption"/> incumbent attachment on the live player.
        /// </summary>
        private static void VerifyCuresFreeActionAndSpellAbsorption(
            PlayerEntity player,
            EntityEffectManager playerEffMgr,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_FREE_ACTION, 10, durationRounds: 3);
            bool freeActionOk = player.IsImmuneToParalysis;
            if (!freeActionOk)
                Debug.LogWarning($"[12F-FreeActDiag] IsImmuneToParalysis={player.IsImmuneToParalysis}");
            playerEffMgr.ClearSpellBundles();
            player.IsImmuneToParalysis = false;

            Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.HIT_EFFECT_PARALYZE, 10, durationRounds: 3);
            playerEffMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS, SendMessageOptions.DontRequireReceiver);
            playerEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
            bool wasParalyzed = player.IsParalyzed;

            Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_CURE_PARALYZATION, 10);
            playerEffMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS, SendMessageOptions.DontRequireReceiver);
            playerEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
            bool cureParalyzeOk = wasParalyzed && !player.IsParalyzed;
            if (!cureParalyzeOk)
                Debug.LogWarning($"[12F-CureParaDiag] wasParalyzed={wasParalyzed}, nowParalyzed={player.IsParalyzed}");
            playerEffMgr.ClearSpellBundles();

            EntityEffectBundle poisonBundle = playerEffMgr.CreatePoison(Poisons.Nux_Vomica);
            playerEffMgr.AssignBundle(poisonBundle, AssignBundleFlags.BypassSavingThrows);
            bool hadPoison = playerEffMgr.PoisonCount == 1;
            Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_CURE_POISON, 10);
            bool curePoisonOk = hadPoison && playerEffMgr.PoisonCount == 0;
            if (!curePoisonOk)
                Debug.LogWarning($"[12F-CurePoisDiag] hadPoison={hadPoison}, poisonCountAfter={playerEffMgr.PoisonCount}");

            Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_SPELL_ABSORPTION, 10, durationRounds: 3);
            bool spellAbsorbAttached = playerEffMgr.FindIncumbentEffect<SpellAbsorption>() != null;
            if (!spellAbsorbAttached)
                Debug.LogWarning("[12F-AbsorbDiag] SpellAbsorption incumbent not found");
            playerEffMgr.ClearSpellBundles();
            bool protectiveOk = freeActionOk && cureParalyzeOk && curePoisonOk && spellAbsorbAttached;
            if (!protectiveOk)
                Debug.LogWarning($"[12F.4-Diag] Cures/FreeAction/SpellAbsorption failed: freeAct={freeActionOk}, curePara={cureParalyzeOk}, curePois={curePoisonOk}, absorb={spellAbsorbAttached}");
            CustomSkillTestHarness.Assert(
            protectiveOk,
            $"12F.4: FreeAction, Cures & SpellAbsorption failed (freeAct={freeActionOk}, curePara={cureParalyzeOk}, curePois={curePoisonOk}, absorb={spellAbsorbAttached})",
            ref passed, ref total, failures);
        }
    }
}