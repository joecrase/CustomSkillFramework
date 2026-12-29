using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests trigger registration guards, duplicate trigger replacement, practice-use math
    /// formulas, and <c>FireEvent</c> mod message payload formats across Sections 4A through 4C.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Sections 4A-4C):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 4A.1    | Registering a trigger on an unknown skill  | Mod message fails safely                         |
    /// | 4A.2    | Registering a trigger with a blank event   | Mod message fails safely                         |
    /// | 4A.3    | Registering same (skill, event) twice      | Replaces +2 with +5 instead of stacking to +7    |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 4B.1    | Flat-only trigger (+4 flat, 0.0x mult)     | Awards +4 practice uses regardless of event count|
    /// | 4B.2    | Multiplied trigger (0 flat, 0.5x * 3)      | Rounds 1.5 up to +2 practice uses (total 6)      |
    /// | 4B.3    | Negative trigger total (-10 flat + 1)      | Clamps safely to 0 without subtracting uses      |
    /// | 4B.4    | Extreme overflow trigger (32767 * 10.0x)   | Clamps safely at short.MaxValue (32767)          |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 4C.1    | Firing event via plain string ("EvtName")  | Defaults event amount to 1 (1 + 1*2 = 3 uses)    |
    /// | 4C.2    | Firing event via object[] { name, 2 }      | Uses amount 2 (1 + 2*2 = +5 uses -> total 8)     |
    /// | 4C.3    | Firing event via Dictionary { key, 3 }     | Uses amount 3 (1 + 3*2 = +7 uses -> total 15)    |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite04_TriggerFormulasAndPayloadsTests
    {
        private const string EVENT_DUP = "CSF.SelfTest.DupEvt";
        private const string EVENT_PAYLOAD_FMT = "CSF.SelfTest.PayloadFmt";

        /// <summary>
        /// Runs sections 4A through 4C sequentially, leaving <see cref="CustomSkillTestHarness.TestSkillA"/>
        /// and <see cref="CustomSkillTestHarness.TestSkillB"/> registered at 0 uses for Sections 4D-4H.
        /// </summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            RunSection4A(ref passed, ref total, failures);
            RunSection4B(ref passed, ref total, failures);
            RunSection4C(ref passed, ref total, failures);
        }

        /// <summary>
        /// Section 4A: Verifies validation guards for unknown/blank triggers and duplicate replacement.
        /// </summary>
        private static void RunSection4A(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite04][4A] Testing trigger validation guards and duplicate update/replacement...");

            // 4A.1–4A.2: Reject triggers targeting unregistered skills or blank EventKeys (table-driven)
            TriggerRegistrationGuardCase[] guardCases = Suite04_TriggerAndCompositeTables.BuildTriggerGuardCases();
            for (int i = 0; i != guardCases.Length; i++)
            {
                TriggerRegistrationGuardCase gc = guardCases[i];
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_TRIGGER, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, gc.SkillId },
                    { SkillDefinitionKeys.EVENT_KEY, gc.EventKey },
                    { SkillDefinitionKeys.FLAT_AMOUNT, (short)2 }
                }, out bool regOk);
                if (regOk)
                    Debug.LogWarning($"[{gc.TestId}-Diag] {gc.Label} unexpectedly succeeded.");
                CustomSkillTestHarness.Assert(!regOk,
                    $"{gc.TestId}: {gc.Label} should fail", ref passed, ref total, failures);
            }

            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillA,
                DisplayName = "CSF SelfTest TriggersA",
                GoverningStat = DFCareer.Stats.Agility
            });
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillB,
                DisplayName = "CSF SelfTest TriggersB",
                GoverningStat = DFCareer.Stats.Intelligence
            });

            // 4A.3: Registering same (SkillId, EventKey) twice replaces (+2 -> +5), not stacks (+7)
            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, EVENT_DUP, 2, 0f);
            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, EVENT_DUP, 5, 0f);
            SkillEventTriggerSystem.FireEvent(EVENT_DUP, 1);
            short dupUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            if (dupUses != 5)
                Debug.LogWarning($"[4A.3-Diag] Duplicate trigger replacement yielded Uses={dupUses} (expected 5).");
            CustomSkillTestHarness.Assert(dupUses == 5,
                $"4A.3: Duplicate (SkillId, EventKey) expected replaced to +5, got Uses={dupUses}",
                ref passed, ref total, failures);
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
        }
        /// <summary>
        /// Section 4B: Verifies flat-only, multiplier-only rounding, zero-floor clamping, and overflow clamping.
        /// </summary>
        private static void RunSection4B(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite04][4B] Testing trigger formula combinations and clamping...");

            // 4B.1–4B.4: Flat-only, rounded multiplier, zero-floor clamp, and short.MaxValue overflow clamp (table-driven)
            TriggerFormulaClampCase[] formulaCases = Suite04_TriggerAndCompositeTables.FormulaClampCases;
            for (int i = 0; i != formulaCases.Length; i++)
            {
                TriggerFormulaClampCase fc = formulaCases[i];
                SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, fc.EventKey, fc.FlatAmount, fc.Multiplier);
                SkillEventTriggerSystem.FireEvent(fc.EventKey, fc.FireAmount);
                short actualUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
                if (actualUses != fc.ExpectedCumulativeUses)
                    Debug.LogWarning($"[{fc.TestId}-Diag] {fc.Label} yielded Uses={actualUses}/{fc.ExpectedCumulativeUses}.");
                CustomSkillTestHarness.Assert(actualUses == fc.ExpectedCumulativeUses,
                    $"{fc.TestId}: {fc.Label} expected Uses={fc.ExpectedCumulativeUses}, got {actualUses}",
                    ref passed, ref total, failures);
            }
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
        }

        /// <summary>
        /// Section 4C: Verifies <c>FireEvent</c> mod messages using plain string, <c>object[]</c>, and <c>Dictionary</c> payloads.
        /// </summary>
        private static void RunSection4C(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite04][4C] Testing all 3 FireEvent payload formats...");

            // Register a base +1 flat + 2.0x multiplier trigger so each payload format scales predictably
            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, EVENT_PAYLOAD_FMT, 1, 2.0f);

            FireEventPayloadCase[] payloadCases = Suite04_TriggerAndCompositeTables.BuildFireEventPayloadCases(EVENT_PAYLOAD_FMT);
            for (int i = 0; i != payloadCases.Length; i++)
            {
                FireEventPayloadCase pc = payloadCases[i];
                ModManager.Instance.SendModMessage(CustomSkillFrameworkMod.ModTitle, ModMessageNames.FIRE_EVENT, pc.Payload);
                short actualUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
                if (actualUses != pc.ExpectedCumulativeUses)
                    Debug.LogWarning($"[{pc.TestId}-Diag] {pc.Label} yielded Uses={actualUses}/{pc.ExpectedCumulativeUses}.");
                CustomSkillTestHarness.Assert(actualUses == pc.ExpectedCumulativeUses,
                    $"{pc.TestId}: {pc.Label} expected Uses={pc.ExpectedCumulativeUses}, got {actualUses}",
                    ref passed, ref total, failures);
            }
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
        }
    }
}
