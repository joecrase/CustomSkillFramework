using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Orchestrates Suite 17 (Opt-In Only): Live Vampiric (<c>"Undead"</c>) player transformation
    /// target-group verification across all 4 target-keyed modifiers (<c>DamageVsTarget</c>,
    /// <c>ToHitVsTarget</c>, <c>DamageReductionVsTarget</c>, <c>DefenseToHitVsTarget</c>).
    /// Excluded from default <c>csf_run_all_tests</c> runs unless explicitly filtered via
    /// <c>vamp</c>, <c>vampire</c>, or <c>17</c> to avoid triggering third-party vampire overhauls.
    /// </summary>
    /// <seealso cref="Suite12_PlayerTransformationTargetTests"/>
    internal static class Suite17_VampireTransformationTests
    {
        private const string SUITE_NAME = "17. Vampire Transformation (Opt-In)";

        /// <summary>
        /// Executes all Suite 17 live player vampirism target-group checks.
        /// </summary>
        internal static SuiteOutcome Run()
        {
            int passed = 0;
            int total = 0;
            var failures = new List<string>();
            CustomSkillFrameworkMod.LogTrace("[Suite17] Starting Opt-In Live Player Vampirism Target-Group Suite...");

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            EntityEffectManager playerEffMgr = GameManager.Instance?.PlayerEffectManager;
            if (player == null || player.EntityBehaviour == null || playerEffMgr == null)
            {
                const string missingMsg = "17.0: PlayerEntity or PlayerEffectManager is null; cannot run vampire transformation tests.";
                Debug.LogWarning($"[17.0-Diag] {missingMsg}");
                failures.Add(missingMsg);
                return new SuiteOutcome { Name = SUITE_NAME, Passed = 0, Total = 1, Failures = failures };
            }

            if (playerEffMgr.HasVampirism() || playerEffMgr.HasLycanthropy())
            {
                string activeGroup = EntityTargetClassificationHelper.ResolvePlayerTargetGroupKey();
                string expected = playerEffMgr.HasVampirism() ? MonsterGroupNames.UNDEAD : CombatDomainKeys.TARGET_HUMANOID;
                CustomSkillTestHarness.Assert(
                    string.Equals(activeGroup, expected, StringComparison.OrdinalIgnoreCase),
                    $"17.0: Pre-existing transformed save resolved '{activeGroup}' instead of '{expected}'",
                    ref passed, ref total, failures);
                return new SuiteOutcome { Name = SUITE_NAME, Passed = passed, Total = total, Failures = failures };
            }

            LiveCombatTestFixtures.PlayerSnapshot snapshot = LiveCombatTestFixtures.CapturePlayerSnapshot(player);
            if (CustomMaterialRegistry.DefinitionsById.ContainsKey(Suite12_MaterialCatalog.MAT_XFORM_HUM_SLAYER))
                LiveCombatTestFixtures.CleanupTestMaterialsByPrefix(CustomSkillTestConstants.SUITE12_MATERIAL_PREFIX);

            Suite12_PlayerTransformationTargetTests.TransformationLoadout loadout = default;
            bool loadoutCreated = false;
            try
            {
                Suite12_MaterialCatalog.RegisterTransformationMaterials();
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
                player.MaxHealth = Math.Max(player.MaxHealth, 50000);
                player.CurrentHealth = player.MaxHealth;

                loadout = Suite12_PlayerTransformationTargetTests.CreateTransformationLoadout(player);
                loadoutCreated = true;

                VerifyVampireBackAndForthAndCrossGear(player, playerEffMgr, loadout, ref passed, ref total, failures);
            }
            catch (Exception ex)
            {
                CustomSkillTestHarness.RecordException("Suite17", ex, ref total, failures);
            }
            finally
            {
                if (playerEffMgr.HasVampirism())
                    playerEffMgr.EndVampirism();
                LiveCombatAssertionHelpers.FlushEffectManager(playerEffMgr, rounds: 2, secondsPerRound: 60);
                playerEffMgr.ClearSpellBundles();
                player.IsImmuneToDisease = false;
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                if (loadoutCreated)
                    Suite12_PlayerTransformationTargetTests.DestroyTransformationLoadout(loadout);
                LiveCombatTestFixtures.CleanupTestMaterialsByPrefix(CustomSkillTestConstants.SUITE12_MATERIAL_PREFIX);
                LiveCombatTestFixtures.RestorePlayerSnapshot(player, snapshot);
            }

            CustomSkillFrameworkMod.LogTrace($"[Suite17] Completed ({passed}/{total} checks passed).");
            return new SuiteOutcome { Name = SUITE_NAME, Passed = passed, Total = total, Failures = failures };
        }

        private static void VerifyVampireBackAndForthAndCrossGear(
            PlayerEntity player,
            EntityEffectManager playerEffMgr,
            Suite12_PlayerTransformationTargetTests.TransformationLoadout loadout,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            var vampBundle = new EntityEffectBundle(new EffectBundleSettings
            {
                Version = EntityEffectBroker.CurrentSpellVersion,
                Name = "CSF_VampirismTest",
                BundleType = BundleTypes.Spell,
                TargetType = TargetTypes.CasterOnly,
                ElementType = ElementTypes.Magic,
                Effects = new EffectEntry[] { new EffectEntry(VampirismEffect.VampirismCurseKey, new EffectSettings()) }
            }, player.EntityBehaviour);
            playerEffMgr.AssignBundle(vampBundle, AssignBundleFlags.BypassSavingThrows);
            LiveCombatAssertionHelpers.FlushEffectManager(playerEffMgr, rounds: 1, secondsPerRound: 5);

            string detail = string.Empty;
            bool ok = playerEffMgr.HasVampirism() &&
                      Suite12_PlayerTransformationTargetTests.VerifyFullStateMatrix(player, loadout, expectPlayerUndead: true, out detail);
            if (!ok)
                Debug.LogWarning($"[17A.1-Diag] Vampire ('Undead') back-and-forth matrix failed (hasVamp={playerEffMgr.HasVampirism()}): {detail}");

            CustomSkillTestHarness.Assert(
                ok,
                $"17A.1: Vampire ('Undead') transformation matrix failed (hasVamp={playerEffMgr.HasVampirism()}, {detail})",
                ref passed, ref total, failures);

            playerEffMgr.EndVampirism();
            playerEffMgr.ClearSpellBundles();
        }
    }
}
