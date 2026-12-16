using System.Collections.Generic;
using DaggerfallConnect;

namespace CustomSkillFramework
{
    /// <summary>
    /// Declarative test case for invalid trigger registration rejection guards (Section 4A.1–4A.2).
    /// </summary>
    internal struct TriggerRegistrationGuardCase
    {
        public string TestId;
        public string Label;
        public string SkillId;
        public string EventKey;
    }

    /// <summary>
    /// Declarative test case for trigger practice-use calculation, rounding, and clamping (Section 4B.1–4B.4).
    /// </summary>
    internal struct TriggerFormulaClampCase
    {
        public string TestId;
        public string Label;
        public string EventKey;
        public short FlatAmount;
        public float Multiplier;
        public short FireAmount;
        public short ExpectedCumulativeUses;
    }

    /// <summary>
    /// Declarative test case for <c>FireEvent</c> mod message payload formats (Section 4C.1–4C.3).
    /// </summary>
    internal struct FireEventPayloadCase
    {
        public string TestId;
        public string Label;
        public object Payload;
        public short ExpectedCumulativeUses;
    }

    /// <summary>
    /// Declarative test case for invalid vanilla trigger rejection guards (Section 4E.1).
    /// </summary>
    internal struct InvalidVanillaTriggerCase
    {
        public string Label;
        public object VanillaSkillPayload;
    }

    /// <summary>
    /// Declarative test case for valid vanilla trigger registration and replacement (Section 4E.2).
    /// </summary>
    internal struct ValidVanillaTriggerCase
    {
        public string Label;
        public object VanillaSkillPayload;
        public short FlatAmount;
    }

    /// <summary>
    /// Centralized data-driven test tables for Suite 04 (<see cref="Suite04_TriggerFormulasAndPayloadsTests"/>
    /// and <see cref="Suite04_CompositeAndVanillaTriggersTests"/>).
    /// </summary>
    internal static class Suite04_TriggerAndCompositeTables
    {
        internal static TriggerRegistrationGuardCase[] BuildTriggerGuardCases()
        {
            return new[]
            {
                new TriggerRegistrationGuardCase
                {
                    TestId = "4A.1",
                    Label = "RegisterTrigger for unregistered skill",
                    SkillId = CustomSkillTestConstants.NON_EXISTENT_SKILL,
                    EventKey = "CSF.SelfTest.Evt"
                },
                new TriggerRegistrationGuardCase
                {
                    TestId = "4A.2",
                    Label = "RegisterTrigger with whitespace EventKey",
                    SkillId = CustomSkillTestHarness.TestSkillA,
                    EventKey = "   "
                }
            };
        }

        internal static readonly TriggerFormulaClampCase[] FormulaClampCases =
        {
            new TriggerFormulaClampCase { TestId = "4B.1", Label = "Flat-only trigger (+4)", EventKey = "CSF.SelfTest.FlatOnly", FlatAmount = 4, Multiplier = 0f, FireAmount = 99, ExpectedCumulativeUses = 4 },
            new TriggerFormulaClampCase { TestId = "4B.2", Label = "Mult-only trigger (0.5f * 3 -> +2)", EventKey = "CSF.SelfTest.MultOnly", FlatAmount = 0, Multiplier = 0.5f, FireAmount = 3, ExpectedCumulativeUses = 6 },
            new TriggerFormulaClampCase { TestId = "4B.3", Label = "Negative total clamped to 0 (stay 6)", EventKey = "CSF.SelfTest.NegClamp", FlatAmount = -10, Multiplier = 0.5f, FireAmount = 2, ExpectedCumulativeUses = 6 },
            new TriggerFormulaClampCase { TestId = "4B.4", Label = "Overflow clamped to short.MaxValue", EventKey = "CSF.SelfTest.Overflow", FlatAmount = short.MaxValue, Multiplier = 10.0f, FireAmount = 100, ExpectedCumulativeUses = short.MaxValue }
        };

        internal static FireEventPayloadCase[] BuildFireEventPayloadCases(string eventKey)
        {
            return new[]
            {
                new FireEventPayloadCase
                {
                    TestId = "4C.1",
                    Label = "FireEvent(string) defaults amount to 1",
                    Payload = eventKey,
                    ExpectedCumulativeUses = 3
                },
                new FireEventPayloadCase
                {
                    TestId = "4C.2",
                    Label = "FireEvent(object[]) uses amount 2",
                    Payload = new object[] { eventKey, (short)2 },
                    ExpectedCumulativeUses = 8
                },
                new FireEventPayloadCase
                {
                    TestId = "4C.3",
                    Label = "FireEvent(Dictionary) uses amount 3",
                    Payload = new Dictionary<string, object>
                    {
                        { SkillDefinitionKeys.EVENT_KEY, eventKey },
                        { ModPayloadKeys.AMOUNT, (short)3 }
                    },
                    ExpectedCumulativeUses = 15
                }
            };
        }

        internal static readonly InvalidVanillaTriggerCase[] InvalidVanillaCases =
        {
            new InvalidVanillaTriggerCase { Label = "DFCareer.Skills.None", VanillaSkillPayload = DFCareer.Skills.None },
            new InvalidVanillaTriggerCase { Label = "unknown string 'NotAVanillaSkill'", VanillaSkillPayload = "NotAVanillaSkill" },
            new InvalidVanillaTriggerCase { Label = "out-of-range int 999", VanillaSkillPayload = 999 }
        };

        internal static readonly ValidVanillaTriggerCase[] ValidVanillaCases =
        {
            new ValidVanillaTriggerCase { Label = "int Stealth", VanillaSkillPayload = (int)DFCareer.Skills.Stealth, FlatAmount = 4 },
            new ValidVanillaTriggerCase { Label = "spaced string 'Short Blade'", VanillaSkillPayload = "Short Blade", FlatAmount = 6 },
            new ValidVanillaTriggerCase { Label = "duplicate enum ShortBlade replace", VanillaSkillPayload = DFCareer.Skills.ShortBlade, FlatAmount = 7 }
        };
    }
}
