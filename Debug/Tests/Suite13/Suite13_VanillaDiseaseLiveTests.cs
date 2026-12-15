using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 13B: Live classic disease infection verification covering all 17 vanilla
    /// Daggerfall disease templates via <see cref="EntityEffectManager.CreateDisease"/>
    /// and +100 <c>Disease</c> / <c>Paralysis</c> <c>SavingThrowModifiers</c> ward immunity.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 13B.1   | All 17 classic Diseases &amp; +100 Disease/Paralysis ward  | All 17 infect (DiseaseCount==1); ward save pct == 0
    /// </code>
    /// </remarks>
    internal static class Suite13_VanillaDiseaseLiveTests
    {
        /// <summary>
        /// Executes all Section 13B classic disease and ward saving-throw immunity checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite13][13B] Running All-17 Classic Diseases & Disease/Paralysis Ward Immunity live tests...");

            Suite13_MaterialCatalog.RegisterUtilityWardMaterial();
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            EntityEffectManager playerEffMgr = player.EntityBehaviour.GetComponent<EntityEffectManager>();
            int savedLevel = player.Level;

            try
            {
                player.Level = Math.Max(player.Level, 2);
                int diseasesVerified = 0;
                for (int i = 0; i != CombatDomainKeys.ALL_CLASSIC_DISEASE_KEYS.Length; i++)
                {
                    Diseases diseaseType = (Diseases)i;
                    EntityEffectBundle diseaseBundle = playerEffMgr.CreateDisease(diseaseType);
                    playerEffMgr.AssignBundle(diseaseBundle, AssignBundleFlags.BypassSavingThrows);
                    if (playerEffMgr.DiseaseCount == 1)
                        diseasesVerified++;
                    else
                        Debug.LogWarning($"[13B.1-Diag] {CombatDomainKeys.ALL_CLASSIC_DISEASE_KEYS[i]} ({diseaseType}) failed: diseaseCount={playerEffMgr.DiseaseCount}");
                    playerEffMgr.CureAllDiseases();
                    playerEffMgr.ClearSpellBundles();
                }

                DaggerfallUnityItem nullCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Cuirass, Suite13_MaterialCatalog.MAT_UTIL_WARD);
                player.ItemEquipTable.EquipItem(nullCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                int diseaseSavePct = FormulaHelper.SavingThrow(DFCareer.Elements.DiseaseOrPoison, DFCareer.EffectFlags.Disease, player, 0);
                int paralyzeSavePct = FormulaHelper.SavingThrow(DFCareer.Elements.Magic, DFCareer.EffectFlags.Paralysis, player, 0);
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);

                bool diseaseOk = diseasesVerified == CombatDomainKeys.ALL_CLASSIC_DISEASE_KEYS.Length && diseaseSavePct == 0 && paralyzeSavePct == 0;
                if (!diseaseOk)
                    Debug.LogWarning($"[13B.1-Diag] Classic diseases/ward check failed: verified={diseasesVerified}/{CombatDomainKeys.ALL_CLASSIC_DISEASE_KEYS.Length}, dPct={diseaseSavePct}, pPct={paralyzeSavePct}");

                CustomSkillTestHarness.Assert(
                    diseaseOk,
                    $"13B.1: Classic diseases & ward saving-throw immunity failed ({diseasesVerified}/{CombatDomainKeys.ALL_CLASSIC_DISEASE_KEYS.Length}, dPct={diseaseSavePct}, pPct={paralyzeSavePct})",
                    ref passed, ref total, failures);
            }
            finally
            {
                player.Level = savedLevel;
                playerEffMgr?.CureAllDiseases();
                playerEffMgr?.ClearSpellBundles();
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            }
        }
    }
}
