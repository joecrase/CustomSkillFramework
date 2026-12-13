using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    internal static class Suite12_MagicRestorationTests
    {
        private static readonly string[] AllFortifyKeys =
        {
            "Fortify-Strength", "Fortify-Intelligence", "Fortify-Willpower", "Fortify-Agility",
            "Fortify-Endurance", "Fortify-Personality", "Fortify-Speed", "Fortify-Luck"
        };

        private static readonly string[] AllDrainKeys =
        {
            "Drain-Strength", "Drain-Intelligence", "Drain-Willpower", "Drain-Agility",
            "Drain-Endurance", "Drain-Personality", "Drain-Speed", "Drain-Luck"
        };

        private static readonly string[] AllHealStatKeys =
        {
            "Heal-Strength", "Heal-Intelligence", "Heal-Willpower", "Heal-Agility",
            "Heal-Endurance", "Heal-Personality", "Heal-Speed", "Heal-Luck"
        };

        private static readonly DFCareer.Stats[] AllStats =
        {
            DFCareer.Stats.Strength, DFCareer.Stats.Intelligence, DFCareer.Stats.Willpower, DFCareer.Stats.Agility,
            DFCareer.Stats.Endurance, DFCareer.Stats.Personality, DFCareer.Stats.Speed, DFCareer.Stats.Luck
        };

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
            for (int s = 0; s != AllStats.Length; s++)
                player.Stats.SetPermanentStatValue(AllStats[s], 50);

            EntityEffectManager playerEffMgr = player.EntityBehaviour.GetComponent<EntityEffectManager>();

            try
            {
                // 1) All 8 Fortify-* effects increase live attribute above 50 (CasterOnly avoids self saving throw)
                int fortifiesVerified = 0;
                for (int i = 0; i != AllFortifyKeys.Length; i++)
                {
                    DFCareer.Stats stat = AllStats[i];
                    Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, AllFortifyKeys[i], 15, durationRounds: 2);
                    playerEffMgr.SendMessage("UpdateEntityMods", SendMessageOptions.DontRequireReceiver);
                    int liveStat = player.Stats.GetLiveStatValue(stat);
                    if (liveStat == 65)
                        fortifiesVerified++;
                    else
                        Debug.LogWarning($"[12F-FortDiag] {AllFortifyKeys[i]} failed: liveStat={liveStat}/65");
                    playerEffMgr.ClearSpellBundles();
                }

                // 2) All 8 Heal-<Stat> effects restore drained attributes
                int healStatsVerified = 0;
                for (int i = 0; i != AllHealStatKeys.Length; i++)
                {
                    DFCareer.Stats stat = AllStats[i];
                    Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, AllDrainKeys[i], 15, durationRounds: 2);
                    playerEffMgr.SendMessage("UpdateEntityMods", SendMessageOptions.DontRequireReceiver);
                    int drainedVal = player.Stats.GetLiveStatValue(stat);
                    Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, AllHealStatKeys[i], 25);
                    playerEffMgr.SendMessage("UpdateEntityMods", SendMessageOptions.DontRequireReceiver);
                    int healedVal = player.Stats.GetLiveStatValue(stat);
                    if (drainedVal == 35 && healedVal == 50)
                        healStatsVerified++;
                    else
                        Debug.LogWarning($"[12F-HealStatDiag] {AllHealStatKeys[i]} failed: drainedVal={drainedVal}/35, healedVal={healedVal}/50");
                    playerEffMgr.CureAllAttributes();
                    playerEffMgr.ClearSpellBundles();
                }

                // 3) Heal-Health, Heal-Fatigue (DFU scales fatigue by 64x: 400 + 50*64 = 3600), Heal-SpellPoints & Regenerate
                player.MaxHealth = 1000;
                player.CurrentHealth = 400;
                player.CurrentFatigue = 400;
                player.CurrentMagicka = 5;
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, "Heal-Health", 50);
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, "Heal-Fatigue", 50);
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, "Heal-SpellPoints", 15);
                bool coreHealsOk = player.CurrentHealth == 450 && player.CurrentFatigue == 3600 && player.CurrentMagicka == 20;
                if (!coreHealsOk)
                    Debug.LogWarning($"[12F-CoreHealDiag] hp={player.CurrentHealth}/450, fat={player.CurrentFatigue}/3600 (max={player.MaxFatigue}), mp={player.CurrentMagicka}/20 (max={player.MaxMagicka})");

                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, "Regenerate", 20, durationRounds: 2);
                bool regenOk = player.CurrentHealth == 470;
                if (!regenOk)
                    Debug.LogWarning($"[12F-RegenDiag] hp={player.CurrentHealth}/470");
                playerEffMgr.ClearSpellBundles();

                // 4) FreeAction (IsImmuneToParalysis) + Cure-Paralyzation + Cure-Poison + SpellAbsorption
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, "FreeAction", 10, durationRounds: 3);
                bool freeActionOk = player.IsImmuneToParalysis;
                if (!freeActionOk)
                    Debug.LogWarning($"[12F-FreeActDiag] IsImmuneToParalysis={player.IsImmuneToParalysis}");
                playerEffMgr.ClearSpellBundles();
                player.IsImmuneToParalysis = false;

                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, "Paralyze", 10, durationRounds: 3);
                playerEffMgr.SendMessage("DoConstantEffects", SendMessageOptions.DontRequireReceiver);
                playerEffMgr.SendMessage("UpdateEntityMods", SendMessageOptions.DontRequireReceiver);
                bool wasParalyzed = player.IsParalyzed;
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, "Cure-Paralyzation", 10);
                playerEffMgr.SendMessage("DoConstantEffects", SendMessageOptions.DontRequireReceiver);
                playerEffMgr.SendMessage("UpdateEntityMods", SendMessageOptions.DontRequireReceiver);
                bool cureParalyzeOk = wasParalyzed && !player.IsParalyzed;
                if (!cureParalyzeOk)
                    Debug.LogWarning($"[12F-CureParaDiag] wasParalyzed={wasParalyzed}, nowParalyzed={player.IsParalyzed}");
                playerEffMgr.ClearSpellBundles();

                EntityEffectBundle poisonBundle = playerEffMgr.CreatePoison(Poisons.Nux_Vomica);
                playerEffMgr.AssignBundle(poisonBundle, AssignBundleFlags.BypassSavingThrows);
                bool hadPoison = playerEffMgr.PoisonCount == 1;
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, "Cure-Poison", 10);
                bool curePoisonOk = hadPoison && playerEffMgr.PoisonCount == 0;
                if (!curePoisonOk)
                    Debug.LogWarning($"[12F-CurePoisDiag] hadPoison={hadPoison}, poisonCountAfter={playerEffMgr.PoisonCount}");

                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.CasterOnly, ElementTypes.Magic, "SpellAbsorption", 10, durationRounds: 3);
                bool spellAbsorbAttached = playerEffMgr.FindIncumbentEffect<DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects.SpellAbsorption>() != null;
                if (!spellAbsorbAttached)
                    Debug.LogWarning($"[12F-AbsorbDiag] SpellAbsorption incumbent not found");
                playerEffMgr.ClearSpellBundles();

                CustomSkillTestHarness.Assert(
                    fortifiesVerified == 8 && healStatsVerified == 8 && coreHealsOk && regenOk &&
                    freeActionOk && cureParalyzeOk && curePoisonOk && spellAbsorbAttached,
                    $"12F-Restoration failed (fort={fortifiesVerified}/8, healStat={healStatsVerified}/8, coreHeal={coreHealsOk}, regen={regenOk}, freeAct={freeActionOk}, curePara={cureParalyzeOk}, curePois={curePoisonOk}, absorb={spellAbsorbAttached})",
                    ref passed, ref total, failures);
            }
            finally
            {
                if (player.Career != null)
                    player.Career.Magic = savedPlayerMagicTol;
                for (int s = 0; s != AllStats.Length; s++)
                    player.Stats.SetPermanentStatValue(AllStats[s], 50);
                player.IsParalyzed = false;
                player.IsImmuneToParalysis = false;
                playerEffMgr?.CureAllPoisons();
                playerEffMgr?.CureAllAttributes();
                playerEffMgr?.ClearSpellBundles();
            }
        }
    }
}