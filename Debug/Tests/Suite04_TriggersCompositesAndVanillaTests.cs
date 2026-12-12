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

                CustomSkillTestHarness.SendModMessageSync("RegisterTrigger", new Dictionary<string, object>
                {
                    { "SkillId", "CSF.Unregistered.Skill" },
                    { "EventKey", "CSF.SelfTest.Evt" },
                    { "FlatAmount", (short)2 }
                }, out bool unregTrigOk);
                CustomSkillTestHarness.Assert(!unregTrigOk,
                    "4A: RegisterTrigger for unregistered skill should fail", ref passed, ref total, failures);

                CustomSkillTestHarness.SendModMessageSync("RegisterTrigger", new Dictionary<string, object>
                {
                    { "SkillId", CustomSkillTestHarness.TestSkillA },
                    { "EventKey", "   " },
                    { "FlatAmount", (short)2 }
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
                SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "CSF.SelfTest.DupEvt", 2, 0f);
                SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "CSF.SelfTest.DupEvt", 5, 0f);
                SkillEventTriggerSystem.FireEvent("CSF.SelfTest.DupEvt", 1);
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

                SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "CSF.SelfTest.PayloadFmt", 1, 2.0f);

                // Format 1: plain string (defaults eventAmount = 1 -> 1 + 1*2 = 3)
                ModManager.Instance.SendModMessage(CustomSkillFrameworkMod.ModTitle, "FireEvent", "CSF.SelfTest.PayloadFmt");
                CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 3,
                    $"4C: FireEvent(string) expected Uses=3, got {CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses}",
                    ref passed, ref total, failures);

                // Format 2: object[] { eventKey, amount } (amount = 2 -> 1 + 2*2 = +5 -> 8)
                ModManager.Instance.SendModMessage(CustomSkillFrameworkMod.ModTitle, "FireEvent", new object[] { "CSF.SelfTest.PayloadFmt", (short)2 });
                CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 8,
                    $"4C: FireEvent(object[]) expected Uses=8, got {CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses}",
                    ref passed, ref total, failures);

                // Format 3: Dictionary { EventKey, Amount } (amount = 3 -> 1 + 3*2 = +7 -> 15)
                ModManager.Instance.SendModMessage(CustomSkillFrameworkMod.ModTitle, "FireEvent", new Dictionary<string, object>
                {
                    { "EventKey", "CSF.SelfTest.PayloadFmt" },
                    { "Amount", (short)3 }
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
                    CustomSkillTestHarness.Assert(CompositeEventEvaluator.EvaluateSingleCondition("LowHealth") &&
                    CompositeEventEvaluator.EvaluateSingleCondition("IsLowHealth") &&
                    !CompositeEventEvaluator.EvaluateSingleCondition("!LowHealth"),
                    "4D: LowHealth predicate did not evaluate true when CurrentHealth=1", ref passed, ref total, failures);
                    player.CurrentHealth = player.MaxHealth;
                    CustomSkillTestHarness.Assert(!CompositeEventEvaluator.EvaluateSingleCondition("LowHealth") &&
                    CompositeEventEvaluator.EvaluateSingleCondition("!LowHealth"),
                    "4D: LowHealth predicate did not evaluate false when CurrentHealth=MaxHealth", ref passed, ref total, failures);
                }
                bool inCombat = player?.EnemyAlertActive ?? false;
                bool isCrouching = GameManager.Instance?.PlayerMotor?.IsCrouching ?? false;
                string cond1 = inCombat ? "InCombat" : "!InCombat";
                string cond2 = isCrouching ? "Crouching" : "!Crouching";
                string multiCompExpr = $"CSF.SelfTest.MultiComp + {cond1} + {cond2}";
                SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, multiCompExpr, 2, 0f);
                SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, multiCompExpr, 4, 0f);
                SkillEventTriggerSystem.FireEvent("CSF.SelfTest.MultiComp", 1);
                CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 4,
                $"4D: Multi-condition composite expected +4 (after replacement), got {CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses}",
                ref passed, ref total, failures);
                SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "CSF.SelfTest.UnknownComp + BogusTokenXYZ", 10, 0f);
                SkillEventTriggerSystem.FireEvent("CSF.SelfTest.UnknownComp", 1);
                CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 4,
                "4D: Composite with unknown condition token should never fire", ref passed, ref total, failures);
                CustomSkillTestHarness.SendModMessageSync("UnregisterTrigger", new object[] { CustomSkillTestHarness.TestSkillA, multiCompExpr }, out bool unregCompOk);
                SkillEventTriggerSystem.FireEvent("CSF.SelfTest.MultiComp", 1);
                CustomSkillTestHarness.Assert(unregCompOk && CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 4,
                "4D: UnregisterTrigger did not remove composite trigger", ref passed, ref total, failures);
                CustomSkillTestHarness.SendModMessageSync("UnregisterAllTriggersForSkill", CustomSkillTestHarness.TestSkillA, out int removedAllCount);
                CustomSkillTestHarness.Assert(removedAllCount >= 5,
                $"4D: UnregisterAllTriggersForSkill expected >=5 removed, got {removedAllCount}", ref passed, ref total, failures);
                // -----------------------------------------------------------------
                // 4E. Vanilla Skill Coercion, Multi-Listener Fan-Out & Vanilla Unregister
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite04][4E] Testing vanilla skill coercion, multi-listener fan-out, and vanilla unregistration...");
                if (player?.SkillUses != null)
                {
                    CustomSkillTestHarness.SendModMessageSync("RegisterVanillaTrigger", new Dictionary<string, object>
{
{ "VanillaSkill", DFCareer.Skills.None },
{ "EventKey", "CSF.SelfTest.BadVanilla" }
}, out bool badVanillaNone);
                    CustomSkillTestHarness.SendModMessageSync("RegisterVanillaTrigger", new Dictionary<string, object>
{
{ "VanillaSkill", "NotAVanillaSkill" },
{ "EventKey", "CSF.SelfTest.BadVanilla" }
}, out bool badVanillaStr);
                    CustomSkillTestHarness.SendModMessageSync("RegisterVanillaTrigger", new Dictionary<string, object>
{
{ "VanillaSkill", 999 },
{ "EventKey", "CSF.SelfTest.BadVanilla" }
}, out bool badVanillaInt);
                    CustomSkillTestHarness.Assert(!badVanillaNone && !badVanillaStr && !badVanillaInt,
                    "4E: Invalid VanillaSkill inputs (None, unknown string, out-of-range int) should fail", ref passed, ref total, failures);
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillB].Uses = 0;
                    SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "CSF.SelfTest.FanOut", 3, 0f);
                    SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillB, "CSF.SelfTest.FanOut", 5, 0f);
                    CustomSkillTestHarness.SendModMessageSync("RegisterVanillaTrigger", new Dictionary<string, object>
{
{ "VanillaSkill", (int)DFCareer.Skills.Stealth },
{ "EventKey", "CSF.SelfTest.FanOut" },
{ "FlatAmount", (short)4 }
}, out bool vIntOk);
                    CustomSkillTestHarness.SendModMessageSync("RegisterVanillaTrigger", new Dictionary<string, object>
{
{ "VanillaSkill", "Short Blade" },
{ "EventKey", "CSF.SelfTest.FanOut" },
{ "FlatAmount", (short)6 }
}, out bool vStrOk);
                    CustomSkillTestHarness.SendModMessageSync("RegisterVanillaTrigger", new Dictionary<string, object>
{
{ "VanillaSkill", DFCareer.Skills.ShortBlade },
{ "EventKey", "CSF.SelfTest.FanOut" },
{ "FlatAmount", (short)7 }
}, out bool vDupReplaceOk);
                    CustomSkillTestHarness.Assert(vIntOk && vStrOk && vDupReplaceOk,
                    "4E: RegisterVanillaTrigger (int, spaced string, duplicate replace) failed", ref passed, ref total, failures);
                    SkillEventTriggerSystem.FireEvent("CSF.SelfTest.FanOut", 1);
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
                    CustomSkillTestHarness.SendModMessageSync("UnregisterVanillaTrigger", new object[] { DFCareer.Skills.Stealth, "CSF.SelfTest.FanOut" }, out bool vUnregOne);
                    CustomSkillTestHarness.SendModMessageSync("UnregisterAllTriggersForVanillaSkill", DFCareer.Skills.Stealth, out int vUnregAll);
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
                SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "OnEnemyPacified", 1, 0f);
                SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "OnEnemyPacified", 2, 0f); // update must not double-increment
                bool pacifyDuring = SkillEventTriggerSystem.HasAnyPacifyTriggers;

                CustomSkillTestHarness.SendModMessageSync("UnregisterTrigger", new Dictionary<string, object>
                {
                    { "SkillId", CustomSkillTestHarness.TestSkillA },
                    { "EventKey", "OnEnemyPacified" }
                }, out bool dictUnregOneOk);
                bool pacifyAfterUnreg = SkillEventTriggerSystem.HasAnyPacifyTriggers;

                CustomSkillTestHarness.SendModMessageSync("UnregisterAllTriggersForSkill", new Dictionary<string, object>
                {
                    { "SkillId", CustomSkillTestHarness.TestSkillA }
                }, out int dictUnregAllCustom);

                if (player?.SkillUses != null)
                {
                    SkillEventTriggerSystem.RegisterVanillaTrigger(DFCareer.Skills.Stealth, "CSF.SelfTest.DictV1", 1, 0f);
                    SkillEventTriggerSystem.RegisterVanillaTrigger(DFCareer.Skills.Stealth, "CSF.SelfTest.DictV2", 1, 0f);
                    CustomSkillTestHarness.SendModMessageSync("UnregisterVanillaTrigger", new Dictionary<string, object>
                    {
                        { "VanillaSkill", "Stealth" },
                        { "EventKey", "CSF.SelfTest.DictV1" }
                    }, out bool dictVUnregOneOk);
                    CustomSkillTestHarness.SendModMessageSync("UnregisterAllTriggersForVanillaSkill", new Dictionary<string, object>
                    {
                        { "VanillaSkill", "Stealth" }
                    }, out int dictVUnregAllCount);

                    CustomSkillTestHarness.Assert(
                        scaledCompUses == 6 &&
                        !pacifyBefore && pacifyDuring && !pacifyAfterUnreg &&
                        dictUnregOneOk && dictUnregAllCustom >= 1 &&
                        dictVUnregOneOk && dictVUnregAllCount == 1,
                        $"4F: Composite multiplier / Dictionary unregister / HasAnyPacifyTriggers mismatch (compUses={scaledCompUses}/6, pacify={pacifyBefore}->{pacifyDuring}->{pacifyAfterUnreg}, dictUnreg={dictUnregOneOk}/{dictUnregAllCustom}, vanillaDict={dictVUnregOneOk}/{dictVUnregAllCount})",
                        ref passed, ref total, failures);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[CustomSkillFramework][Suite04] Unexpected exception during test execution: " + ex);
                failures.Add("Exception: " + ex.Message);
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