using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Runs Suite 04, which tests event-driven skill progression: registering triggers that
    /// award practice uses when game events occur, combining events with world conditions
    /// (such as <c>Night</c> or <c>InCombat</c>) and all 29 named composite aliases, attaching
    /// triggers to vanilla Daggerfall skills, and verifying end-to-end event dispatch across
    /// combat, world, economy, vitals, progression, quests, and UI window hooks.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Before running any test, this suite snapshots the player's current health and vanilla
    /// Stealth/ShortBlade practice uses, then restores everything in <c>finally</c> so the
    /// active game session is left completely unchanged.
    /// </para>
    /// <para>
    /// Test Matrix Overview:
    /// </para>
    /// <code>
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | Section | What Is Tested                                     | Where to Find It                       |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 4A      | Rejecting triggers on unknown/blank skills and     | Suite04_TriggerFormulasAndPayloadsTests|
    /// |         | replacing duplicate (skill, event) triggers        | .cs                                    |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 4B      | Calculating flat + multiplied practice uses with   | Suite04_TriggerFormulasAndPayloadsTests|
    /// |         | rounding, zero floor clamping, and overflow limits | .cs                                    |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 4C      | Firing events via string, object[], and Dictionary | Suite04_TriggerFormulasAndPayloadsTests|
    /// |         | mod message payloads                               | .cs                                    |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 4D      | Evaluating all 16 condition tokens, aliases, and   | Suite04_CompositeAndVanillaTriggers    |
    /// |         | negations (e.g., !InCombat) in composite triggers  | Tests.cs                               |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 4E      | Attaching triggers to vanilla Daggerfall skills    | Suite04_CompositeAndVanillaTriggers    |
    /// |         | and fanning out one event across multiple skills   | Tests.cs                               |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 4F      | Normalizing messy whitespace in conditions, clean  | Suite04_EventHooksAndPollersTests.cs   |
    /// |         | hook unregistration, and pacify trigger counting   |                                        |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 4G      | Polling equipment changes, tavern meals, and rest  | Suite04_EventHooksAndPollersTests.cs   |
    /// |         | or loiter completion events                        |                                        |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 4H      | Polling vanilla skill gains, gold earned, gathered | Suite04_EventHooksAndPollersTests.cs   |
    /// |         | ingredients, and wagon item storage                |                                        |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 4I      | Expanding, registering, unregistering &amp; live-gating| Suite04_NamedCompositeAliasesTests.cs  |
    /// |         | all 29 named composite event aliases               |                                        |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 4J      | End-to-end dispatch across combat, enemy scopes,   | Suite04_CombatAndWorldEventDispatch    |
    /// |         | world/time, weather, banking, and trade hooks      | Tests.cs                               |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 4K      | End-to-end dispatch across vitals/cures, gear,     | Suite04_VitalsAndProgressionEvent      |
    /// |         | travel minutes, progression, quests &amp; UI windows   | DispatchTests.cs / RemainingEventsSweep|
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// </code>
    /// </remarks>
    /// <seealso cref="Suite04_TriggerFormulasAndPayloadsTests"/>
    /// <seealso cref="Suite04_CompositeAndVanillaTriggersTests"/>
    /// <seealso cref="Suite04_EventHooksAndPollersTests"/>
    /// <seealso cref="Suite04_NamedCompositeAliasesTests"/>
    /// <seealso cref="Suite04_CombatAndWorldEventDispatchTests"/>
    /// <seealso cref="Suite04_VitalsAndProgressionEventDispatchTests"/>
    /// <seealso cref="Suite04_RemainingEventsSweepTests"/>
    internal static class Suite04_TriggersCompositesAndVanillaTests
    {
        /// <summary>
        /// Executes all Suite 04 sections (4A through 4K) sequentially and restores pre-test player state.
        /// </summary>
        /// <returns>
        /// A <see cref="SuiteOutcome"/> containing total checks executed, passed count, and failure descriptions.
        /// </returns>
        internal static SuiteOutcome Run()
        {
            int passed = 0;
            int total = 0;
            var failures = new List<string>();
            CustomSkillFrameworkMod.LogTrace("[Suite04] Starting exhaustive Triggers, Composites & Vanilla tests...");
            CustomSkillTestHarness.CleanupTestArtifacts();

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            short origStealthUses = player?.SkillUses != null ? player.SkillUses[(int)DFCareer.Skills.Stealth] : (short)0;
            short origShortBladeUses = player?.SkillUses != null ? player.SkillUses[(int)DFCareer.Skills.ShortBlade] : (short)0;
            int origHealth = player != null ? player.CurrentHealth : 0;

            try
            {
                // Sections 4A-4C: Validation guards, duplicate replacement, formula math/clamping, and FireEvent payloads
                Suite04_TriggerFormulasAndPayloadsTests.Run(ref passed, ref total, failures);

                // Sections 4D-4E: Composite condition tokens/negations and vanilla skill triggers + multi-listener fan-out
                Suite04_CompositeAndVanillaTriggersTests.Run(player, origStealthUses, origShortBladeUses, ref passed, ref total, failures);

                // Sections 4F-4H: Whitespace normalization, hook detachment, and activity/progression/inventory pollers
                Suite04_EventHooksAndPollersTests.Run(player, ref passed, ref total, failures);

                // Section 4I: All 29 named composite event aliases & live condition gating
                Suite04_NamedCompositeAliasesTests.Run(ref passed, ref total, failures);

                // Sections 4J-4K: End-to-end dispatch across combat, enemy scopes, world, bank, trade, vitals, progression, quests & UI windows
                Suite04_CombatAndWorldEventDispatchTests.Run(player, ref passed, ref total, failures);
                Suite04_VitalsAndProgressionEventDispatchTests.Run(player, ref passed, ref total, failures);
                Suite04_RemainingEventsSweepTests.Run(player, ref passed, ref total, failures);
            }


            catch (Exception ex)
            {
                CustomSkillTestHarness.RecordException("Suite04", ex, ref total, failures);
            }
            finally
            {
                CustomSkillTestHarness.CleanupTestArtifacts();
                if (player != null)
                {
                    if (origHealth > 0)
                        player.CurrentHealth = origHealth;
                    if (player.SkillUses != null)
                    {
                        player.SkillUses[(int)DFCareer.Skills.Stealth] = origStealthUses;
                        player.SkillUses[(int)DFCareer.Skills.ShortBlade] = origShortBladeUses;
                    }
                }
                CustomSkillFrameworkMod.LogTrace($"[Suite04] Completed ({passed}/{total} checks passed).");
            }

            return new SuiteOutcome
            {
                Name = "4. Triggers, Composites & Vanilla",
                Passed = passed,
                Total = total,
                Failures = failures
            };
        }
    }
}
