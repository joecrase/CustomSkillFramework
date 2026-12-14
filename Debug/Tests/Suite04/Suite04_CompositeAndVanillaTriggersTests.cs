using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests composite event triggers (combining an event with world conditions like <c>Night</c>
    /// or <c>!InCombat</c>) and vanilla Daggerfall skill triggers across Sections 4D and 4E.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Sections 4D-4E):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 4D.1    | Checking all 16 condition tokens &amp; aliases | Recognizes valid tokens; rejects unknown names   |
    /// | 4D.2    | Comparing each condition P against !P      | Positive and negated results always differ       |
    /// | 4D.3    | Setting player health to 1 vs MaxHealth    | LowHealth evaluates true at 1 HP and false at max|
    /// | 4D.4    | Replacing and firing multi-condition event | Replaces +2 with +4 and awards +4 uses on match  |
    /// | 4D.5    | Firing trigger with unknown condition token| Never fires and awards 0 practice uses           |
    /// | 4D.6    | Unregistering single &amp; all skill triggers  | Removes composite trigger and clears >= 5 rules  |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 4E.1    | Registering vanilla trigger on None/bad ID | Mod messages fail safely without mutating state  |
    /// | 4E.2    | Registering vanilla trigger via int &amp; name | Accepts int ID, spaced name, and updates value   |
    /// | 4E.3    | Fanning out one event to 2 custom + 2 van. | Awards +3, +5, +4 Stealth, and +7 ShortBlade     |
    /// | 4E.4    | Unregistering single &amp; all vanilla triggers| Removes specific event and clears remaining rules|
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite04_CompositeAndVanillaTriggersTests
    {
        private const string EVENT_MULTI_COMP = "CSF.SelfTest.MultiComp";
        private const string EVENT_BAD_VANILLA = "CSF.SelfTest.BadVanilla";
        private const string EVENT_FAN_OUT = "CSF.SelfTest.FanOut";
        private const string COND_LOW_HEALTH = "LowHealth";

        /// <summary>
        /// Runs sections 4D and 4E sequentially against <paramref name="player"/>.
        /// </summary>
        internal static void Run(
            PlayerEntity player,
            short origStealthUses,
            short origShortBladeUses,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            RunSection4D(player, ref passed, ref total, failures);
            RunSection4E(player, origStealthUses, origShortBladeUses, ref passed, ref total, failures);
        }

        /// <summary>
        /// Section 4D: Verifies all 16 composite condition tokens, aliases, negations, <c>LowHealth</c>
        /// state transitions, multi-condition expressions, unknown-token rejection, and unregistration.
        /// </summary>
        private static void RunSection4D(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite04][4D] Testing composite predicates, aliases, negations, and unknown-token warning...");

            // 4D.1: All 16 condition tokens + aliases recognized; unknown tokens rejected
            string[] allKnownTokens = CustomSkillTestConstants.AllKnownCompositeTokens;
            bool allTokensRecognized = true;
            string failedToken = null;
            for (int i = 0; i < allKnownTokens.Length; i++)
            {
                if (!CompositeEventEvaluator.IsKnownConditionToken(allKnownTokens[i]))
                {
                    allTokensRecognized = false;
                    failedToken = allKnownTokens[i];
                    break;
                }
            }
            bool unknownRejected = !CompositeEventEvaluator.IsKnownConditionToken("NotARealCondition") &&
                !CompositeEventEvaluator.IsKnownConditionToken("!NotARealCondition");
            if (!allTokensRecognized || !unknownRejected)
                Debug.LogWarning($"[4D.1-Diag] Token recognition failed: failedToken='{failedToken ?? "none"}', unknownRejected={unknownRejected}");
            CustomSkillTestHarness.Assert(allTokensRecognized && unknownRejected,
                "4D.1: CompositeEventEvaluator token recognition mismatch", ref passed, ref total, failures);

            // 4D.2: Every base predicate satisfies P != !P consistency
            string[] basePredicates = CustomSkillTestConstants.BaseCompositePredicates;
            bool allNegationsConsistent = true;
            string failedNegPredicate = null;
            for (int i = 0; i < basePredicates.Length; i++)
            {
                bool pos = CompositeEventEvaluator.EvaluateSingleCondition(basePredicates[i]);
                bool neg = CompositeEventEvaluator.EvaluateSingleCondition("!" + basePredicates[i]);
                if (pos == neg)
                {
                    allNegationsConsistent = false;
                    failedNegPredicate = basePredicates[i];
                    break;
                }
            }
            if (!allNegationsConsistent)
                Debug.LogWarning($"[4D.2-Diag] Predicate '{failedNegPredicate}' failed P != !P consistency.");
            CustomSkillTestHarness.Assert(allNegationsConsistent,
                "4D.2: One or more composite predicates failed P != !P consistency", ref passed, ref total, failures);

            // 4D.3: LowHealth predicate reacts dynamically to player.CurrentHealth
            if (player != null && player.MaxHealth >= 10)
            {
                player.CurrentHealth = 1;
                bool lowTrue = CompositeEventEvaluator.EvaluateSingleCondition(CustomSkillTestConstants.COND_LOW_HEALTH) &&
                    CompositeEventEvaluator.EvaluateSingleCondition(CustomSkillTestConstants.COND_IS_LOW_HEALTH) &&
                    !CompositeEventEvaluator.EvaluateSingleCondition(CustomSkillTestConstants.COND_NOT_LOW_HEALTH);
                player.CurrentHealth = player.MaxHealth;
                bool lowFalse = !CompositeEventEvaluator.EvaluateSingleCondition(CustomSkillTestConstants.COND_LOW_HEALTH) &&
                    CompositeEventEvaluator.EvaluateSingleCondition(CustomSkillTestConstants.COND_NOT_LOW_HEALTH);
                if (!lowTrue || !lowFalse)
                    Debug.LogWarning($"[4D.3-Diag] LowHealth evaluation mismatch: lowTrue={lowTrue}, lowFalse={lowFalse}.");
                CustomSkillTestHarness.Assert(lowTrue,
                    "4D.3: LowHealth predicate did not evaluate true when CurrentHealth=1", ref passed, ref total, failures);
                CustomSkillTestHarness.Assert(lowFalse,
                    "4D.3: LowHealth predicate did not evaluate false when CurrentHealth=MaxHealth", ref passed, ref total, failures);
            }

            RunCompositeExpressionAndUnregisterChecks(ref passed, ref total, failures);
        }
        /// <summary>
        /// Executes checks 4D.4 through 4D.6 covering multi-condition composite expressions,
        /// unknown-token suppression, and trigger unregistration.
        /// </summary>
        private static void RunCompositeExpressionAndUnregisterChecks(ref int passed, ref int total, List<string> failures)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            bool inCombat = player?.EnemyAlertActive ?? false;
            bool isCrouching = GameManager.Instance?.PlayerMotor?.IsCrouching ?? false;
            string cond1 = inCombat ? "InCombat" : "!InCombat";
            string cond2 = isCrouching ? "Crouching" : "!Crouching";
            string multiCompExpr = $"{EVENT_MULTI_COMP} + {cond1} + {cond2}";

            // 4D.4: Multi-condition composite replacement (+2 -> +4) and firing
            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, multiCompExpr, 2, 0f);
            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, multiCompExpr, 4, 0f);
            SkillEventTriggerSystem.FireEvent(EVENT_MULTI_COMP, 1);
            short compUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            if (compUses != 4)
                Debug.LogWarning($"[4D.4-Diag] Multi-condition composite yielded Uses={compUses} (expected 4).");
            CustomSkillTestHarness.Assert(compUses == 4,
                $"4D.4: Multi-condition composite expected +4 (after replacement), got {compUses}",
                ref passed, ref total, failures);

            // 4D.5: Unknown condition token never fires
            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, "CSF.SelfTest.UnknownComp + BogusTokenXYZ", 10, 0f);
            SkillEventTriggerSystem.FireEvent("CSF.SelfTest.UnknownComp", 1);
            short afterUnknownUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            if (afterUnknownUses != 4)
                Debug.LogWarning($"[4D.5-Diag] Unknown condition token fired unexpectedly: Uses={afterUnknownUses} (expected 4).");
            CustomSkillTestHarness.Assert(afterUnknownUses == 4,
                "4D.5: Composite with unknown condition token should never fire", ref passed, ref total, failures);

            // 4D.6: Unregister single trigger & UnregisterAllTriggersForSkill
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNREGISTER_TRIGGER, new object[] { CustomSkillTestHarness.TestSkillA, multiCompExpr }, out bool unregCompOk);
            SkillEventTriggerSystem.FireEvent(EVENT_MULTI_COMP, 1);
            short afterUnregUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            if (!unregCompOk || afterUnregUses != 4)
                Debug.LogWarning($"[4D.6-Diag] UnregisterTrigger failed: ok={unregCompOk}, uses={afterUnregUses}/4.");
            CustomSkillTestHarness.Assert(unregCompOk && afterUnregUses == 4,
                "4D.6: UnregisterTrigger did not remove composite trigger", ref passed, ref total, failures);

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNREGISTER_ALL_TRIGGERS_FOR_SKILL, CustomSkillTestHarness.TestSkillA, out int removedAllCount);
            if (removedAllCount < 5)
                Debug.LogWarning($"[4D.6-Diag] UnregisterAllTriggersForSkill removed {removedAllCount} (expected >= 5).");
            CustomSkillTestHarness.Assert(removedAllCount >= 5,
                $"4D.6: UnregisterAllTriggersForSkill expected >=5 removed, got {removedAllCount}", ref passed, ref total, failures);
        }

        /// <summary>
        /// Section 4E: Verifies vanilla skill coercion, multi-listener fan-out across custom and vanilla
        /// skills, and vanilla trigger unregistration.
        /// </summary>
        private static void RunSection4E(
            PlayerEntity player,
            short origStealthUses,
            short origShortBladeUses,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite04][4E] Testing vanilla skill coercion, multi-listener fan-out, and vanilla unregistration...");
            if (player?.SkillUses == null)
                return;

            // 4E.1: Reject None, unknown string, and out-of-range integer vanilla skills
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
            if (badVanillaNone || badVanillaStr || badVanillaInt)
                Debug.LogWarning($"[4E.1-Diag] Invalid VanillaSkill unexpectedly succeeded: none={badVanillaNone}, str={badVanillaStr}, int={badVanillaInt}.");
            CustomSkillTestHarness.Assert(!badVanillaNone && !badVanillaStr && !badVanillaInt,
                "4E.1: Invalid VanillaSkill inputs (None, unknown string, out-of-range int) should fail", ref passed, ref total, failures);

            // 4E.2: Register vanilla triggers via int, spaced string, and duplicate enum replacement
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
            if (!vIntOk || !vStrOk || !vDupReplaceOk)
                Debug.LogWarning($"[4E.2-Diag] RegisterVanillaTrigger failed: int={vIntOk}, str={vStrOk}, dupReplace={vDupReplaceOk}.");
            CustomSkillTestHarness.Assert(vIntOk && vStrOk && vDupReplaceOk,
                "4E.2: RegisterVanillaTrigger (int, spaced string, duplicate replace) failed", ref passed, ref total, failures);

            // 4E.3: Multi-listener fan-out awards uses to all 4 listeners simultaneously
            SkillEventTriggerSystem.FireEvent(EVENT_FAN_OUT, 1);
            short fanA = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            short fanB = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillB].Uses;
            short fanStealth = player.SkillUses[(int)DFCareer.Skills.Stealth];
            short fanShortBlade = player.SkillUses[(int)DFCareer.Skills.ShortBlade];
            bool fanOutOk = fanA == 3 && fanB == 5 &&
                fanStealth == origStealthUses + 4 &&
                fanShortBlade == origShortBladeUses + 7;
            if (!fanOutOk)
                Debug.LogWarning($"[4E.3-Diag] Fan-out mismatch: A={fanA}/3, B={fanB}/5, Stealth=+{fanStealth - origStealthUses}/4, ShortBlade=+{fanShortBlade - origShortBladeUses}/7.");
            CustomSkillTestHarness.Assert(fanOutOk,
                $"4E.3: Fan-out expected A=3, B=5, Stealth=+4, ShortBlade=+7; got A={fanA}, B={fanB}, Stealth={fanStealth - origStealthUses}, ShortBlade={fanShortBlade - origShortBladeUses}",
                ref passed, ref total, failures);

            // 4E.4: Unregister single vanilla trigger and all vanilla triggers for Stealth
            bool inCombat = player.EnemyAlertActive;
            string cond1 = inCombat ? "InCombat" : "!InCombat";
            SkillEventTriggerSystem.RegisterVanillaTrigger(DFCareer.Skills.Stealth, $"CSF.SelfTest.VanillaComp + {cond1}", 2, 0f);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNREGISTER_VANILLA_TRIGGER, new object[] { DFCareer.Skills.Stealth, EVENT_FAN_OUT }, out bool vUnregOne);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNREGISTER_ALL_TRIGGERS_FOR_VANILLA_SKILL, DFCareer.Skills.Stealth, out int vUnregAll);
            if (!vUnregOne || vUnregAll < 1)
                Debug.LogWarning($"[4E.4-Diag] Vanilla unregister failed: one={vUnregOne}, allCount={vUnregAll}.");
            CustomSkillTestHarness.Assert(vUnregOne && vUnregAll >= 1,
            "4E.4: UnregisterVanillaTrigger / UnregisterAllTriggersForVanillaSkill failed", ref passed, ref total, failures);
        }
    }
}
