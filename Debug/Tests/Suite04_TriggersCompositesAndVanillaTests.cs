using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace CustomSkillFramework
{
    internal static class Suite04_TriggersCompositesAndVanillaTests
    {
        private const string EVENT_DUP = "CSF.SelfTest.DupEvt";
        private const string EVENT_PAYLOAD_FMT = "CSF.SelfTest.PayloadFmt";
        private const string EVENT_MULTI_COMP = "CSF.SelfTest.MultiComp";
        private const string EVENT_BAD_VANILLA = "CSF.SelfTest.BadVanilla";
        private const string EVENT_FAN_OUT = "CSF.SelfTest.FanOut";
        private const string EVENT_DICT_V1 = "CSF.SelfTest.DictV1";
        private const string EVENT_ON_ENEMY_PACIFIED = "OnEnemyPacified";
        private const string COND_LOW_HEALTH = "LowHealth";
        private const string SKILL_STEALTH = "Stealth";

        internal static SuiteOutcome Run()

        {
            int passed = 0, total = 0;
            var failures = new List<string>();
            CustomSkillFrameworkMod.LogTrace("[Suite04] Starting exhaustive Triggers, Composites & Vanilla tests...");
            CustomSkillTestHarness.CleanupTestArtifacts();

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            short origStealthUses = player?.SkillUses != null ? player.SkillUses[(int)DFCareer.Skills.Stealth] : (short)0;
            short origShortBladeUses = player?.SkillUses != null ? player.SkillUses[(int)DFCareer.Skills.ShortBlade] : (short)0;
            int origHealth = player != null ? player.CurrentHealth : 0;

            try
            {
                // -----------------------------------------------------------------
                // 4A. Validation Guards & Duplicate Trigger Update/Replacement
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite04][4A] Testing trigger validation guards and duplicate update/replacement...");

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_TRIGGER, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, "CSF.Unregistered.Skill" },
                    { SkillDefinitionKeys.EVENT_KEY, "CSF.SelfTest.Evt" },
                    { SkillDefinitionKeys.FLAT_AMOUNT, (short)2 }
                }, out bool unregTrigOk);
                CustomSkillTestHarness.Assert(!unregTrigOk,
                    "4A: RegisterTrigger for unregistered skill should fail", ref passed, ref total, failures);

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_TRIGGER, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                    { SkillDefinitionKeys.EVENT_KEY, "   " },
                    { SkillDefinitionKeys.FLAT_AMOUNT, (short)2 }
                }, out bool emptyEvtOk);
                CustomSkillTestHarness.Assert(!emptyEvtOk,
                    "4A: RegisterTrigger with whitespace EventKey should fail", ref passed, ref total, failures);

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

                // Registering same (SkillId, EventKey) twice should replace (+2 -> +5), NOT stack (+7)
                SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, EVENT_DUP, 2, 0f);
                SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, EVENT_DUP, 5, 0f);
                SkillEventTriggerSystem.FireEvent(EVENT_DUP, 1);
                CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 5,
                    $"4A: Duplicate (SkillId, EventKey) expected replaced to +5, got Uses={CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses}",
                    ref passed, ref total, failures);
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;

                // -----------------------------------------------------------------
                // 4B. Formula Combinations (Flat-Only, Mult-Only, Rounding, <=0 & Overflow Clamps)
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite04][4B] Testing trigger formula combinations and clamping...");

                // Flat-only (Multiplier = 0)
                SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "CSF.SelfTest.FlatOnly", 4, 0f);
                SkillEventTriggerSystem.FireEvent("CSF.SelfTest.FlatOnly", 99);
                CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 4,
                    $"4B: Flat-only trigger expected +4, got {CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses}",
                    ref passed, ref total, failures);

                // Multiplier-only with rounding (Flat = 0, Mult = 0.5f, eventAmount = 3 -> Round(1.5) = 2 -> total 6)
                SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "CSF.SelfTest.MultOnly", 0, 0.5f);
                SkillEventTriggerSystem.FireEvent("CSF.SelfTest.MultOnly", 3);
                CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 6,
                    $"4B: Mult-only trigger expected +2 (total 6), got {CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses}",
                    ref passed, ref total, failures);

                // Negative/zero total clamped to 0 (must NOT subtract uses)
                SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "CSF.SelfTest.NegClamp", -10, 0.5f);
                SkillEventTriggerSystem.FireEvent("CSF.SelfTest.NegClamp", 2);
                CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 6,
                    $"4B: Negative total trigger must clamp to 0 (stay 6), got {CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses}",
                    ref passed, ref total, failures);

                // Overflow total clamped to short.MaxValue
                SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "CSF.SelfTest.Overflow", short.MaxValue, 10.0f);
                SkillEventTriggerSystem.FireEvent("CSF.SelfTest.Overflow", 100);
                CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == short.MaxValue,
                    $"4B: Overflow trigger expected clamped to {short.MaxValue}, got {CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses}",
                    ref passed, ref total, failures);
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;

                // -----------------------------------------------------------------
                // 4C. All 3 FireEvent Payload Formats (string, object[], Dictionary)
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite04][4C] Testing all 3 FireEvent payload formats...");

                SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, EVENT_PAYLOAD_FMT, 1, 2.0f);

                // Format 1: plain string (defaults eventAmount = 1 -> 1 + 1*2 = 3)
                ModManager.Instance.SendModMessage(CustomSkillFrameworkMod.ModTitle, ModMessageNames.FIRE_EVENT, EVENT_PAYLOAD_FMT);
                CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 3,
                    $"4C: FireEvent(string) expected Uses=3, got {CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses}",
                    ref passed, ref total, failures);

                // Format 2: object[] { eventKey, amount } (amount = 2 -> 1 + 2*2 = +5 -> 8)
                ModManager.Instance.SendModMessage(CustomSkillFrameworkMod.ModTitle, ModMessageNames.FIRE_EVENT, new object[] { EVENT_PAYLOAD_FMT, (short)2 });
                CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 8,
                    $"4C: FireEvent(object[]) expected Uses=8, got {CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses}",
                    ref passed, ref total, failures);

                // Format 3: Dictionary { EventKey, Amount } (amount = 3 -> 1 + 3*2 = +7 -> 15)
                ModManager.Instance.SendModMessage(CustomSkillFrameworkMod.ModTitle, ModMessageNames.FIRE_EVENT, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.EVENT_KEY, EVENT_PAYLOAD_FMT },
                    { ModPayloadKeys.AMOUNT, (short)3 }
                });

                CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 15,
                    $"4C: FireEvent(Dictionary) expected Uses=15, got {CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses}",
                    ref passed, ref total, failures);
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;

                // -----------------------------------------------------------------
                // 4D. Composite Predicates, Aliases, Negations & Unknown-Token Guard
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite04][4D] Testing composite predicates, aliases, negations, and unknown-token warning...");

                string[] allKnownTokens = new string[]
                {
                    "InCombat", "EnemyAlert", "!InCombat",
"Mounted", "IsMounted", "!Mounted",
"OnShip", "IsOnShip", "!OnShip",
"Wilderness", "InWilderness", "IsInWilderness", "!Wilderness",
"Dungeon", "InDungeon", "IsInDungeon", "!Dungeon",
"Town", "InTown", "IsInTown", "!Town",
"Night", "IsNight", "!Night",
"Winter", "IsWinter", "!Winter",
"FullMoon", "IsFullMoon", "!FullMoon",
"HarshWeather", "IsHarshWeather", "!HarshWeather",
"OffRoad", "IsOffRoad", "!OffRoad",
"Underwater", "IsUnderwater", "!Underwater",
"Crouching", "IsCrouching", "Sneaking", "!Crouching",
"LowHealth", "IsLowHealth", "!LowHealth",
"Unarmored", "IsUnarmored", "!Unarmored",
"NoLight", "HasNoLightSource", "InDarkness", "!NoLight"
};
                bool allTokensRecognized = true;
                for (int i = 0; i < allKnownTokens.Length; i++)
                {
                    if (!CompositeEventEvaluator.IsKnownConditionToken(allKnownTokens[i]))
                    {
                        allTokensRecognized = false;
                        break;
                    }
                }
                CustomSkillTestHarness.Assert(allTokensRecognized &&
                !CompositeEventEvaluator.IsKnownConditionToken("NotARealCondition") &&
                !CompositeEventEvaluator.IsKnownConditionToken("!NotARealCondition"),
                "4D: CompositeEventEvaluator token recognition mismatch", ref passed, ref total, failures);
                string[] basePredicates = new string[]
                {
"InCombat", "Mounted", "OnShip", "Wilderness", "Dungeon", "Town",
"Night", "Winter", "FullMoon", "HarshWeather", "OffRoad",
"Underwater", "Crouching", "LowHealth", "Unarmored", "NoLight"
                };
                bool allNegationsConsistent = true;
                for (int i = 0; i < basePredicates.Length; i++)
                {
                    bool pos = CompositeEventEvaluator.EvaluateSingleCondition(basePredicates[i]);
                    bool neg = CompositeEventEvaluator.EvaluateSingleCondition("!" + basePredicates[i]);
                    if (pos == neg)
                    {
                        allNegationsConsistent = false;
                        break;
                    }
                }
                CustomSkillTestHarness.Assert(allNegationsConsistent,
                "4D: One or more composite predicates failed P != !P consistency", ref passed, ref total, failures);
                if (player != null && player.MaxHealth >= 10)
                {
                    player.CurrentHealth = 1;
                    CustomSkillTestHarness.Assert(CompositeEventEvaluator.EvaluateSingleCondition(COND_LOW_HEALTH) &&
                    CompositeEventEvaluator.EvaluateSingleCondition("IsLowHealth") &&
                    !CompositeEventEvaluator.EvaluateSingleCondition($"!{COND_LOW_HEALTH}"),
                    "4D: LowHealth predicate did not evaluate true when CurrentHealth=1", ref passed, ref total, failures);
                    player.CurrentHealth = player.MaxHealth;
                    CustomSkillTestHarness.Assert(!CompositeEventEvaluator.EvaluateSingleCondition(COND_LOW_HEALTH) &&
                    CompositeEventEvaluator.EvaluateSingleCondition($"!{COND_LOW_HEALTH}"),
                    "4D: LowHealth predicate did not evaluate false when CurrentHealth=MaxHealth", ref passed, ref total, failures);
                }
                bool inCombat = player?.EnemyAlertActive ?? false;
                bool isCrouching = GameManager.Instance?.PlayerMotor?.IsCrouching ?? false;
                string cond1 = inCombat ? "InCombat" : "!InCombat";
                string cond2 = isCrouching ? "Crouching" : "!Crouching";
                string multiCompExpr = $"{EVENT_MULTI_COMP} + {cond1} + {cond2}";
                SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, multiCompExpr, 2, 0f);
                SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, multiCompExpr, 4, 0f);
                SkillEventTriggerSystem.FireEvent(EVENT_MULTI_COMP, 1);
                CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 4,
                $"4D: Multi-condition composite expected +4 (after replacement), got {CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses}",
                ref passed, ref total, failures);
                SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "CSF.SelfTest.UnknownComp + BogusTokenXYZ", 10, 0f);
                SkillEventTriggerSystem.FireEvent("CSF.SelfTest.UnknownComp", 1);
                CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 4,
                "4D: Composite with unknown condition token should never fire", ref passed, ref total, failures);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNREGISTER_TRIGGER, new object[] { CustomSkillTestHarness.TestSkillA, multiCompExpr }, out bool unregCompOk);
                SkillEventTriggerSystem.FireEvent(EVENT_MULTI_COMP, 1);
                CustomSkillTestHarness.Assert(unregCompOk && CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 4,
                "4D: UnregisterTrigger did not remove composite trigger", ref passed, ref total, failures);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNREGISTER_ALL_TRIGGERS_FOR_SKILL, CustomSkillTestHarness.TestSkillA, out int removedAllCount);
                CustomSkillTestHarness.Assert(removedAllCount >= 5,
                $"4D: UnregisterAllTriggersForSkill expected >=5 removed, got {removedAllCount}", ref passed, ref total, failures);
                // -----------------------------------------------------------------
                // 4E. Vanilla Skill Coercion, Multi-Listener Fan-Out & Vanilla Unregister
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite04][4E] Testing vanilla skill coercion, multi-listener fan-out, and vanilla unregistration...");
                if (player?.SkillUses != null)
                {
                    CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_VANILLA_TRIGGER, new Dictionary<string, object>
{
{ SkillDefinitionKeys.VANILLA_SKILL, DFCareer.Skills.None },
{ SkillDefinitionKeys.EVENT_KEY, EVENT_BAD_VANILLA }
}, out bool badVanillaNone);
                    CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_VANILLA_TRIGGER, new Dictionary<string, object>
{
{ SkillDefinitionKeys.VANILLA_SKILL, "NotAVanillaSkill" },
{ SkillDefinitionKeys.EVENT_KEY, EVENT_BAD_VANILLA }
}, out bool badVanillaStr);
                    CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_VANILLA_TRIGGER, new Dictionary<string, object>
{
{ SkillDefinitionKeys.VANILLA_SKILL, 999 },
{ SkillDefinitionKeys.EVENT_KEY, EVENT_BAD_VANILLA }
}, out bool badVanillaInt);
                    CustomSkillTestHarness.Assert(!badVanillaNone && !badVanillaStr && !badVanillaInt,
                    "4E: Invalid VanillaSkill inputs (None, unknown string, out-of-range int) should fail", ref passed, ref total, failures);
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillB].Uses = 0;
                    SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, EVENT_FAN_OUT, 3, 0f);
                    SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillB, EVENT_FAN_OUT, 5, 0f);
                    CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_VANILLA_TRIGGER, new Dictionary<string, object>
{
{ SkillDefinitionKeys.VANILLA_SKILL, (int)DFCareer.Skills.Stealth },
{ SkillDefinitionKeys.EVENT_KEY, EVENT_FAN_OUT },
{ SkillDefinitionKeys.FLAT_AMOUNT, (short)4 }
}, out bool vIntOk);
                    CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_VANILLA_TRIGGER, new Dictionary<string, object>
{
{ SkillDefinitionKeys.VANILLA_SKILL, "Short Blade" },
{ SkillDefinitionKeys.EVENT_KEY, EVENT_FAN_OUT },
{ SkillDefinitionKeys.FLAT_AMOUNT, (short)6 }
}, out bool vStrOk);
                    CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_VANILLA_TRIGGER, new Dictionary<string, object>
{
{ SkillDefinitionKeys.VANILLA_SKILL, DFCareer.Skills.ShortBlade },
{ SkillDefinitionKeys.EVENT_KEY, EVENT_FAN_OUT },
{ SkillDefinitionKeys.FLAT_AMOUNT, (short)7 }
}, out bool vDupReplaceOk);
                    CustomSkillTestHarness.Assert(vIntOk && vStrOk && vDupReplaceOk,
                    "4E: RegisterVanillaTrigger (int, spaced string, duplicate replace) failed", ref passed, ref total, failures);
                    SkillEventTriggerSystem.FireEvent(EVENT_FAN_OUT, 1);
                    short fanA = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
                    short fanB = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillB].Uses;
                    short fanStealth = player.SkillUses[(int)DFCareer.Skills.Stealth];
                    short fanShortBlade = player.SkillUses[(int)DFCareer.Skills.ShortBlade];
                    CustomSkillTestHarness.Assert(fanA == 3 && fanB == 5 &&
                    fanStealth == origStealthUses + 4 &&
                    fanShortBlade == origShortBladeUses + 7,
                    $"4E: Fan-out expected A=3, B=5, Stealth=+{4}, ShortBlade=+{7}; got A={fanA}, B={fanB}, Stealth={fanStealth - origStealthUses}, ShortBlade={fanShortBlade - origShortBladeUses}",
                    ref passed, ref total, failures);
                    SkillEventTriggerSystem.RegisterVanillaTrigger(DFCareer.Skills.Stealth, $"CSF.SelfTest.VanillaComp + {cond1}", 2, 0f);
                    CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNREGISTER_VANILLA_TRIGGER, new object[] { DFCareer.Skills.Stealth, EVENT_FAN_OUT }, out bool vUnregOne);
                    CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNREGISTER_ALL_TRIGGERS_FOR_VANILLA_SKILL, DFCareer.Skills.Stealth, out int vUnregAll);
                    CustomSkillTestHarness.Assert(vUnregOne && vUnregAll >= 1,
                    "4E: UnregisterVanillaTrigger / UnregisterAllTriggersForVanillaSkill failed", ref passed, ref total, failures);
                }

                // -----------------------------------------------------------------
                // 4F. Regression: Whitespace/Negation Composite Normalization & WorldTime UnregisterAll
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite04][4F] Testing whitespace composite normalization and WorldAndEconomyEventHooks.UnregisterAll clean detachment...");

                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
                string spacedNegCond1 = inCombat ? "  iNcOmBaT  " : "  !  iNcOmBaT  ";
                string spacedNegCond2 = isCrouching ? "  cRoUcHiNg  " : "  !  cRoUcHiNg  ";
                string messyExpr = $"  CSF.SelfTest.MessyComp  + {spacedNegCond1} + {spacedNegCond2} ";
                SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, messyExpr, 3, 0f);
                SkillEventTriggerSystem.FireEvent("CSF.SelfTest.MessyComp", 1);
                CustomSkillTestHarness.Assert(
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 3,
                    $"4F: Pre-normalized composite with extra spaces/negation expected +3, got {CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses}",
                    ref passed, ref total, failures);

                // Cycle WorldAndEconomyEventHooks.UnregisterAll -> RegisterAll and verify OnNewHour / OnNewDay
                // are not double-subscribed (regression for += typo in UnregisterAll).
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
                WorldAndEconomyEventHooks.UnregisterAll();
                WorldAndEconomyEventHooks.RegisterAll();
                SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "OnNewHour", 2, 0f);
                SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "OnNewDay", 5, 0f);

                FieldInfo onNewHourField = typeof(WorldTime).GetField("OnNewHour", BindingFlags.Static | BindingFlags.NonPublic);
                FieldInfo onNewDayField = typeof(WorldTime).GetField("OnNewDay", BindingFlags.Static | BindingFlags.NonPublic);
                (onNewHourField?.GetValue(null) as Delegate)?.DynamicInvoke();
                (onNewDayField?.GetValue(null) as Delegate)?.DynamicInvoke();

                CustomSkillTestHarness.Assert(
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 7,
                    $"4F: WorldAndEconomyEventHooks UnregisterAll->RegisterAll should fire OnNewHour(+2) and OnNewDay(+5) once each (=7), got {CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses}",
                    ref passed, ref total, failures);

                // Composite Multiplier scaling + Dictionary payloads for all 4 Unregister* ModMessages + HasAnyPacifyTriggers ref-count
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
                string scaledCompExpr = $"CSF.SelfTest.ScaledComp + {cond1}";
                SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, scaledCompExpr, 1, 2.5f);
                SkillEventTriggerSystem.FireEvent("CSF.SelfTest.ScaledComp", 2); // Flat 1 + Round(2 * 2.5 = 5) = 6 uses
                short scaledCompUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;

                bool pacifyBefore = SkillEventTriggerSystem.HasAnyPacifyTriggers;
                SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, EVENT_ON_ENEMY_PACIFIED, 1, 0f);
                SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, EVENT_ON_ENEMY_PACIFIED, 2, 0f); // update must not double-increment
                bool pacifyDuring = SkillEventTriggerSystem.HasAnyPacifyTriggers;

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNREGISTER_TRIGGER, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                    { SkillDefinitionKeys.EVENT_KEY, EVENT_ON_ENEMY_PACIFIED }
                }, out bool dictUnregOneOk);
                bool pacifyAfterUnreg = SkillEventTriggerSystem.HasAnyPacifyTriggers;

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNREGISTER_ALL_TRIGGERS_FOR_SKILL, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA }
                }, out int dictUnregAllCustom);

                if (player?.SkillUses != null)
                {
                    SkillEventTriggerSystem.RegisterVanillaTrigger(DFCareer.Skills.Stealth, EVENT_DICT_V1, 1, 0f);
                    SkillEventTriggerSystem.RegisterVanillaTrigger(DFCareer.Skills.Stealth, "CSF.SelfTest.DictV2", 1, 0f);
                    CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNREGISTER_VANILLA_TRIGGER, new Dictionary<string, object>
                    {
                        { SkillDefinitionKeys.VANILLA_SKILL, SKILL_STEALTH },
                        { SkillDefinitionKeys.EVENT_KEY, EVENT_DICT_V1 }
                    }, out bool dictVUnregOneOk);
                    CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNREGISTER_ALL_TRIGGERS_FOR_VANILLA_SKILL, new Dictionary<string, object>
                    {
                        { SkillDefinitionKeys.VANILLA_SKILL, SKILL_STEALTH }
                    }, out int dictVUnregAllCount);
                    CustomSkillTestHarness.Assert(
                        scaledCompUses == 6 &&
                        !pacifyBefore && pacifyDuring && !pacifyAfterUnreg &&
                        dictUnregOneOk && dictUnregAllCustom >= 1 &&
                        dictVUnregOneOk && dictVUnregAllCount == 1,
                        $"4F: Composite multiplier / Dictionary unregister / HasAnyPacifyTriggers mismatch (compUses={scaledCompUses}/6, pacify={pacifyBefore}->{pacifyDuring}->{pacifyAfterUnreg}, dictUnreg={dictUnregOneOk}/{dictUnregAllCustom}, vanillaDict={dictVUnregOneOk}/{dictVUnregAllCount})",
                        ref passed, ref total, failures);
                }

                // -----------------------------------------------------------------
                // 4G. Regression: PlayerActivityAndVitalsTicker & Subordinate Pollers
                // -----------------------------------------------------------------
                if (player?.ItemEquipTable != null)
                {
                    CustomSkillFrameworkMod.LogTrace("[Suite04][4G] Testing PlayerActivityAndVitalsTicker, PlayerEquipmentAndWorldStatePoller & PlayerMinuteActivityPoller...");
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;

                    SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "OnItemEquipped", 2, 0f);
                    SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "OnEquipSlotFilled:RightHand", 3, 0f);
                    SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "OnItemUnequipped", 4, 0f);
                    SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "OnTavernEatOrDrink", 5, 0f);
                    SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "OnRestCompleted", 6, 0f);
                    SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "OnLoiterCompleted", 7, 0f);

                    var origRightHand = player.ItemEquipTable.GetItem(DaggerfallWorkshop.Game.Items.EquipSlots.RightHand);
                    uint origTavernTime = player.LastTimePlayerAteOrDrankAtTavern;
                    bool origResting = player.IsResting;
                    bool origLoitering = player.IsLoitering;
                    var testDagger = DaggerfallWorkshop.Game.Items.ItemBuilder.CreateWeapon(
                        DaggerfallWorkshop.Game.Items.Weapons.Dagger,
                        DaggerfallWorkshop.Game.Items.WeaponMaterialTypes.Iron);

                    try
                    {
                        if (origRightHand != null)
                            player.ItemEquipTable.UnequipItem(origRightHand);
                        player.IsResting = false;
                        player.IsLoitering = false;

                        // Reset + first TickUpdate captures initial baseline without firing spurious events
                        PlayerActivityAndVitalsTicker.RegisterAll();
                        PlayerActivityAndVitalsTicker.TickUpdate();
                        short baselineUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;

                        // Equipping RightHand dagger fires OnItemEquipped (+2) + OnEquipSlotFilled:RightHand (+3) = +5
                        player.ItemEquipTable.EquipItem(testDagger, alwaysEquip: true, playEquipSounds: false);
                        PlayerActivityAndVitalsTicker.TickUpdate();
                        short afterEquipUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;

                        // Unequipping dagger + advancing tavern timestamp + starting rest/loiter fires OnItemUnequipped (+4) + OnTavernEatOrDrink (+5) = +9 (total 14)
                        player.ItemEquipTable.UnequipItem(testDagger);
                        player.LastTimePlayerAteOrDrankAtTavern = origTavernTime + 120;
                        player.IsResting = true;
                        player.IsLoitering = true;
                        PlayerActivityAndVitalsTicker.TickUpdate();
                        short midRestUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;

                        // Ending rest + loiter fires OnRestCompleted (+6) + OnLoiterCompleted (+7) = +13 (total 27)
                        player.IsResting = false;
                        player.IsLoitering = false;
                        PlayerActivityAndVitalsTicker.TickUpdate();
                        short finalTickerUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;

                        bool tickerOk = baselineUses == 0 && afterEquipUses == 5 && midRestUses == 14 && finalTickerUses == 27;
                        if (!tickerOk)
                        {
                            Debug.LogWarning($"[4G-Diag] PlayerActivityAndVitalsTicker mismatch: baseline={baselineUses}/0, afterEquip={afterEquipUses}/5, midRest={midRestUses}/14, final={finalTickerUses}/27");
                        }

                        CustomSkillTestHarness.Assert(
                            tickerOk,
                            $"4G: PlayerActivityAndVitalsTicker equipment/tavern/rest polling mismatch (baseline={baselineUses}/0, afterEquip={afterEquipUses}/5, midRest={midRestUses}/14, final={finalTickerUses}/27)",
                            ref passed, ref total, failures);
                    }
                    finally
                    {
                        player.ItemEquipTable.UnequipItem(testDagger);
                        if (origRightHand != null)
                            player.ItemEquipTable.EquipItem(origRightHand, alwaysEquip: true, playEquipSounds: false);
                        player.LastTimePlayerAteOrDrankAtTavern = origTavernTime;
                        player.IsResting = origResting;
                        player.IsLoitering = origLoitering;
                        PlayerActivityAndVitalsTicker.RegisterAll();
                    }
                }

                // -----------------------------------------------------------------
                // 4H. Regression: ProgressionAndInventoryTicker & InventoryGuildAndBuildingPoller
                // -----------------------------------------------------------------
                if (player?.SkillUses != null)
                {
                    CustomSkillFrameworkMod.LogTrace("[Suite04][4H] Testing ProgressionAndInventoryTicker & InventoryGuildAndBuildingPoller...");
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;

                    SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "OnVanillaSkill:Stealth", 1, 1.0f);
                    SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "OnGoldGained", 1, 1.0f);
                    SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "OnIngredientCollected", 2, 0f);
                    SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "OnWagonStored", 4, 0f);

                    short savedStealthUses = player.SkillUses[(int)DFCareer.Skills.Stealth];
                    int savedGold = player.GoldPieces;
                    var testIngredient = DaggerfallWorkshop.Game.Items.ItemBuilder.CreateRandomIngredient();
                    var testWagonItem = DaggerfallWorkshop.Game.Items.ItemBuilder.CreateWeapon(
                        DaggerfallWorkshop.Game.Items.Weapons.Dagger,
                        DaggerfallWorkshop.Game.Items.WeaponMaterialTypes.Iron);

                    try
                    {
                        // Reset + first TickFixedUpdate captures initial baseline without firing spurious events
                        ProgressionAndInventoryTicker.RegisterAll();
                        ProgressionAndInventoryTicker.TickFixedUpdate();
                        short initUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;

                        // NotifyProgrammaticVanillaTally suppresses redundant OnVanillaSkill event
                        player.SkillUses[(int)DFCareer.Skills.Stealth] = (short)(savedStealthUses + 3);
                        ProgressionAndInventoryTicker.NotifyProgrammaticVanillaTally(DFCareer.Skills.Stealth, 3);
                        ProgressionAndInventoryTicker.TickFixedUpdate();
                        short afterSuppressedUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;

                        // Organic +2 Stealth uses + +5 gold fires OnVanillaSkill:Stealth (+3) and OnGoldGained (+6) -> total 9
                        player.SkillUses[(int)DFCareer.Skills.Stealth] = (short)(savedStealthUses + 5);
                        player.GoldPieces = savedGold + 5;
                        ProgressionAndInventoryTicker.TickFixedUpdate();
                        short afterProgUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;

                        // Adding 1 ingredient to player.Items + 1 item to player.WagonItems and polling fires OnIngredientCollected (+2) + OnWagonStored (+4) -> total 15
                        player.Items?.AddItem(testIngredient);
                        player.WagonItems?.AddItem(testWagonItem);
                        InventoryGuildAndBuildingPoller.Poll(player, null);
                        short finalProgUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;

                        bool progTickerOk = initUses == 0 && afterSuppressedUses == 0 && afterProgUses == 9 && finalProgUses == 15;
                        if (!progTickerOk)
                        {
                            Debug.LogWarning($"[4H-Diag] ProgressionAndInventoryTicker/Poller mismatch: init={initUses}/0, suppressed={afterSuppressedUses}/0, afterProg={afterProgUses}/9, final={finalProgUses}/15");
                        }

                        CustomSkillTestHarness.Assert(
                            progTickerOk,
                            $"4H: ProgressionAndInventoryTicker / InventoryGuildAndBuildingPoller mismatch (init={initUses}/0, suppressed={afterSuppressedUses}/0, afterProg={afterProgUses}/9, final={finalProgUses}/15)",
                            ref passed, ref total, failures);
                    }
                    finally
                    {
                        player.Items?.RemoveItem(testIngredient);
                        player.WagonItems?.RemoveItem(testWagonItem);
                        player.SkillUses[(int)DFCareer.Skills.Stealth] = savedStealthUses;
                        player.GoldPieces = savedGold;
                        ProgressionAndInventoryTicker.RegisterAll();
                    }
                }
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
            return new SuiteOutcome { Name = "4. Triggers, Composites & Vanilla", Passed = passed, Total = total, Failures = failures };
        }
    }
}