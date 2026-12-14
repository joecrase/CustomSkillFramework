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

            // 4A.1: Unregistered skill rejection
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_TRIGGER, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, "CSF.Unregistered.Skill" },
                { SkillDefinitionKeys.EVENT_KEY, "CSF.SelfTest.Evt" },
                { SkillDefinitionKeys.FLAT_AMOUNT, (short)2 }
            }, out bool unregTrigOk);
            if (unregTrigOk)
                Debug.LogWarning("[4A.1-Diag] RegisterTrigger for unregistered skill unexpectedly succeeded.");
            CustomSkillTestHarness.Assert(!unregTrigOk,
                "4A.1: RegisterTrigger for unregistered skill should fail", ref passed, ref total, failures);

            // 4A.2: Whitespace EventKey rejection
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_TRIGGER, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                { SkillDefinitionKeys.EVENT_KEY, "   " },
                { SkillDefinitionKeys.FLAT_AMOUNT, (short)2 }
            }, out bool emptyEvtOk);
            if (emptyEvtOk)
                Debug.LogWarning("[4A.2-Diag] RegisterTrigger with whitespace EventKey unexpectedly succeeded.");
            CustomSkillTestHarness.Assert(!emptyEvtOk,
                "4A.2: RegisterTrigger with whitespace EventKey should fail", ref passed, ref total, failures);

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

            // 4B.1: Flat-only (Multiplier = 0)
            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "CSF.SelfTest.FlatOnly", 4, 0f);
            SkillEventTriggerSystem.FireEvent("CSF.SelfTest.FlatOnly", 99);
            short flatUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            if (flatUses != 4)
                Debug.LogWarning($"[4B.1-Diag] Flat-only trigger yielded Uses={flatUses} (expected 4).");
            CustomSkillTestHarness.Assert(flatUses == 4,
                $"4B.1: Flat-only trigger expected +4, got {flatUses}",
                ref passed, ref total, failures);

            // 4B.2: Multiplier-only with rounding (Flat = 0, Mult = 0.5f, eventAmount = 3 -> Round(1.5) = 2 -> total 6)
            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "CSF.SelfTest.MultOnly", 0, 0.5f);
            SkillEventTriggerSystem.FireEvent("CSF.SelfTest.MultOnly", 3);
            short multUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            if (multUses != 6)
                Debug.LogWarning($"[4B.2-Diag] Mult-only trigger yielded Uses={multUses} (expected 6).");
            CustomSkillTestHarness.Assert(multUses == 6,
                $"4B.2: Mult-only trigger expected +2 (total 6), got {multUses}",
                ref passed, ref total, failures);

            // 4B.3: Negative/zero total clamped to 0 (must NOT subtract uses)
            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "CSF.SelfTest.NegClamp", -10, 0.5f);
            SkillEventTriggerSystem.FireEvent("CSF.SelfTest.NegClamp", 2);
            short negClampUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            if (negClampUses != 6)
                Debug.LogWarning($"[4B.3-Diag] Negative total trigger yielded Uses={negClampUses} (expected 6).");
            CustomSkillTestHarness.Assert(negClampUses == 6,
                $"4B.3: Negative total trigger must clamp to 0 (stay 6), got {negClampUses}",
                ref passed, ref total, failures);

            // 4B.4: Overflow total clamped to short.MaxValue
            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "CSF.SelfTest.Overflow", short.MaxValue, 10.0f);
            SkillEventTriggerSystem.FireEvent("CSF.SelfTest.Overflow", 100);
            short overflowUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            if (overflowUses != short.MaxValue)
                Debug.LogWarning($"[4B.4-Diag] Overflow trigger yielded Uses={overflowUses} (expected {short.MaxValue}).");
            CustomSkillTestHarness.Assert(overflowUses == short.MaxValue,
                $"4B.4: Overflow trigger expected clamped to {short.MaxValue}, got {overflowUses}",
                ref passed, ref total, failures);
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
        }

        /// <summary>
        /// Section 4C: Verifies <c>FireEvent</c> mod messages using plain string, <c>object[]</c>, and <c>Dictionary</c> payloads.
        /// </summary>
        private static void RunSection4C(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite04][4C] Testing all 3 FireEvent payload formats...");

            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, EVENT_PAYLOAD_FMT, 1, 2.0f);

            // 4C.1: Plain string (defaults eventAmount = 1 -> 1 + 1*2 = 3)
            ModManager.Instance.SendModMessage(CustomSkillFrameworkMod.ModTitle, ModMessageNames.FIRE_EVENT, EVENT_PAYLOAD_FMT);
            short strUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            if (strUses != 3)
                Debug.LogWarning($"[4C.1-Diag] FireEvent(string) yielded Uses={strUses} (expected 3).");
            CustomSkillTestHarness.Assert(strUses == 3,
                $"4C.1: FireEvent(string) expected Uses=3, got {strUses}",
                ref passed, ref total, failures);

            // 4C.2: object[] { eventKey, amount } (amount = 2 -> 1 + 2*2 = +5 -> 8)
            ModManager.Instance.SendModMessage(CustomSkillFrameworkMod.ModTitle, ModMessageNames.FIRE_EVENT, new object[] { EVENT_PAYLOAD_FMT, (short)2 });
            short arrUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            if (arrUses != 8)
                Debug.LogWarning($"[4C.2-Diag] FireEvent(object[]) yielded Uses={arrUses} (expected 8).");
            CustomSkillTestHarness.Assert(arrUses == 8,
                $"4C.2: FireEvent(object[]) expected Uses=8, got {arrUses}",
                ref passed, ref total, failures);

            // 4C.3: Dictionary { EventKey, Amount } (amount = 3 -> 1 + 3*2 = +7 -> 15)
            ModManager.Instance.SendModMessage(CustomSkillFrameworkMod.ModTitle, ModMessageNames.FIRE_EVENT, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.EVENT_KEY, EVENT_PAYLOAD_FMT },
                { ModPayloadKeys.AMOUNT, (short)3 }
            });
            short dictUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            if (dictUses != 15)
                Debug.LogWarning($"[4C.3-Diag] FireEvent(Dictionary) yielded Uses={dictUses} (expected 15).");
            CustomSkillTestHarness.Assert(dictUses == 15,
                $"4C.3: FireEvent(Dictionary) expected Uses=15, got {dictUses}",
                ref passed, ref total, failures);
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
        }
    }
}
