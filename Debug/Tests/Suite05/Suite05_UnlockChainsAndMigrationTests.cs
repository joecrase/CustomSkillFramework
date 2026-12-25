using System.Collections.Generic;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests multi-step unlock conditions, chained skill discoveries, mid-unlock save/load
    /// persistence, and legacy save migration in Section 5C.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Section 5C):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 5C.1    | Firing RepeatStep 1 of 2 times             | Skill stays locked until second step fires       |
    /// | 5C.2    | Exporting &amp; importing partial unlock state | Skill stays locked with 1/2 steps saved cleanly  |
    /// | 5C.3    | Firing RepeatStep 2 of 2 times after load  | Unlocks main skill + both chained hidden skills  |
    /// | 5C.4    | Firing StepA twice for (StepB + StepA)     | Does not double-count; unlocks once StepB fires  |
    /// | 5C.5    | Firing OR shortcut event (AltSingleUnlock) | Unlocks skill immediately via single-step OR path|
    /// | 5C.6    | Loading old save &amp; manual UnlockSkill msg  | Old save locks hidden skill; msg unlocks it      |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite05_UnlockChainsAndMigrationTests
    {
        private const string EVENT_STEP_A = "CSF.SelfTest.StepA";
        private const string EVENT_STEP_B = "CSF.SelfTest.StepB";
        private const string EVENT_STEP_B_AND_A = "CSF.SelfTest.StepB + CSF.SelfTest.StepA";
        private const string EVENT_ALT_SINGLE_UNLOCK = "CSF.SelfTest.AltSingleUnlock";
        private const string EVENT_REPEAT_STEP = "CSF.SelfTest.RepeatStep";

        /// <summary>
        /// Runs Section 5C checks sequentially and cleans up temporary skills afterward.
        /// </summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite05][5C] Testing multi-step unlock expressions, save round-trip, chained unlocks, and legacy migration...");

            // Register main hidden skill + skill-specific chained skill + global chained skill
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestHiddenSkill },
                { SkillDefinitionKeys.DISPLAY_NAME, "CSF SelfTest HiddenAndOr" },
                { SkillDefinitionKeys.START_HIDDEN, true },
                { SkillDefinitionKeys.UNLOCK_EVENT_KEY, EVENT_ALT_SINGLE_UNLOCK },
                { SkillDefinitionKeys.UNLOCK_EVENT_KEYS, new List<string> { EVENT_STEP_B_AND_A } },
                {
                    SkillDefinitionKeys.UNLOCK_CONDITION_GROUPS, new List<List<string>>
                    {
                        new List<string> { EVENT_REPEAT_STEP, EVENT_REPEAT_STEP }
                    }
                },
                { SkillDefinitionKeys.UNLOCK_MESSAGE, string.Empty }
            }, out bool regMainOk);

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestChainedSkill },
                { SkillDefinitionKeys.DISPLAY_NAME, "CSF SelfTest Chained" },
                { SkillDefinitionKeys.START_HIDDEN, true },
                { SkillDefinitionKeys.UNLOCK_EVENT_KEY, $"OnSkillUnlocked:{CustomSkillTestHarness.TestHiddenSkill}" },
                { SkillDefinitionKeys.UNLOCK_MESSAGE, string.Empty }
            }, out bool regChainOk);

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestConstants.TEST_EXTRA_HIDDEN_SKILL },
                { SkillDefinitionKeys.DISPLAY_NAME, "CSF SelfTest GlobalChain" },
                { SkillDefinitionKeys.START_HIDDEN, true },
                { SkillDefinitionKeys.UNLOCK_EVENT_KEY, "OnSkillUnlocked" },
                { SkillDefinitionKeys.UNLOCK_MESSAGE, string.Empty }
            }, out bool regGlobalChainOk);

            if (!regMainOk || !regChainOk || !regGlobalChainOk)
                Debug.LogWarning($"[5C.1-Diag] Failed registering hidden/chained skills: main={regMainOk}, chain={regChainOk}, global={regGlobalChainOk}.");
            CustomSkillTestHarness.Assert(regMainOk && regChainOk && regGlobalChainOk,
                "5C.1: Failed registering hidden and chained skills", ref passed, ref total, failures);

            // 5C.1: Repeated step group requires 2 distinct fires of RepeatStep
            SkillEventTriggerSystem.FireEvent(EVENT_REPEAT_STEP, 1);
            bool lockedAfterFirstStep = !SkillUnlockManager.IsSkillUnlocked(CustomSkillTestHarness.TestHiddenSkill);
            if (!lockedAfterFirstStep)
                Debug.LogWarning("[5C.1-Diag] Single fire of RepeatStep prematurely unlocked (RepeatStep + RepeatStep) group.");
            CustomSkillTestHarness.Assert(lockedAfterFirstStep,
                "5C.1: Single fire of RepeatStep must not unlock (RepeatStep + RepeatStep) group", ref passed, ref total, failures);

            // 5C.2: Save/Load round-trip mid-unlock preserves partial 1/2 step progress without unlocking
            List<CustomSkillState> exportedMidUnlock = CustomSkillRegistry.ExportActiveStates();
            CustomSkillRegistry.ImportActiveStates(exportedMidUnlock);
            bool lockedAfterRestore = !SkillUnlockManager.IsSkillUnlocked(CustomSkillTestHarness.TestHiddenSkill);
            if (!lockedAfterRestore)
                Debug.LogWarning("[5C.2-Diag] Skill unlocked prematurely after Save/Load round-trip with partial progress.");
            CustomSkillTestHarness.Assert(lockedAfterRestore,
                "5C.2: Skill should remain locked after Save/Load round-trip with partial unlock progress", ref passed, ref total, failures);

            // 5C.3: Firing 2nd RepeatStep after restore completes the AND group, triggers chained unlocks, and enables TallySkill
            SkillEventTriggerSystem.FireEvent(EVENT_REPEAT_STEP, 1);
            bool mainUnlocked = SkillUnlockManager.IsSkillUnlocked(CustomSkillTestHarness.TestHiddenSkill);
            bool specificChainUnlocked = SkillUnlockManager.IsSkillUnlocked(CustomSkillTestHarness.TestChainedSkill);
            bool globalChainUnlocked = SkillUnlockManager.IsSkillUnlocked(CustomSkillTestConstants.TEST_EXTRA_HIDDEN_SKILL);
            CustomSkillRegistry.TallySkill(CustomSkillTestHarness.TestHiddenSkill, 4);
            short usesAfterUnlock = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Uses;
            if (!mainUnlocked || !specificChainUnlocked || !globalChainUnlocked || usesAfterUnlock != 4)
                Debug.LogWarning($"[5C.3-Diag] Chained unlock or TallySkill failed: main={mainUnlocked}, specChain={specificChainUnlocked}, globChain={globalChainUnlocked}, uses={usesAfterUnlock}/4.");
            CustomSkillTestHarness.Assert(mainUnlocked && specificChainUnlocked && globalChainUnlocked && usesAfterUnlock == 4,
                "5C.3: Second RepeatStep fire should unlock main skill, trigger both chained skills, and allow TallySkill",
                ref passed, ref total, failures);

            VerifyOutOfOrderOrAndLegacyMigration(ref passed, ref total, failures);
            Suite05_HiddenSkillsAndAutoPacifyTests.CleanupAllSuite05Artifacts();
        }

        /// <summary>
        /// Sections 5C.4–5C.6 helper: Verifies out-of-order AND group deduplication, OR shortcut unlocks,
        /// and legacy save migration (<c>UnlockStateInitialized = false</c>).
        /// </summary>
        private static void VerifyOutOfOrderOrAndLegacyMigration(ref int passed, ref int total, List<string> failures)
        {
            // 5C.4: Out-of-order AND group (StepA twice must not unlock StepB + StepA; StepB completes it)
            CustomSkillRegistry.Unregister(CustomSkillTestHarness.TestHiddenSkill);
            CustomSkillTestHarness.SendModMessageSync<bool>(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestHiddenSkill },
                { SkillDefinitionKeys.DISPLAY_NAME, "CSF SelfTest HiddenOutOfOrder" },
                { SkillDefinitionKeys.START_HIDDEN, true },
                { SkillDefinitionKeys.UNLOCK_EVENT_KEYS, new List<string> { EVENT_STEP_B_AND_A } },
                { SkillDefinitionKeys.UNLOCK_MESSAGE, string.Empty }
            }, out bool _);
            SkillEventTriggerSystem.FireEvent(EVENT_STEP_A, 1);
            SkillEventTriggerSystem.FireEvent(EVENT_STEP_A, 1);
            bool notDoubleCounted = !SkillUnlockManager.IsSkillUnlocked(CustomSkillTestHarness.TestHiddenSkill);
            SkillEventTriggerSystem.FireEvent(EVENT_STEP_B, 1);
            bool completedOutOfOrder = SkillUnlockManager.IsSkillUnlocked(CustomSkillTestHarness.TestHiddenSkill);
            if (!notDoubleCounted || !completedOutOfOrder)
                Debug.LogWarning($"[5C.4-Diag] Out-of-order AND group mismatch: notDoubleCounted={notDoubleCounted}, completed={completedOutOfOrder}.");
            CustomSkillTestHarness.Assert(notDoubleCounted && completedOutOfOrder,
                "5C.4: Out-of-order AND group (StepA then StepB) must not double-count StepA and must unlock on StepB",
                ref passed, ref total, failures);

            // 5C.5: OR alternative UnlockEventKey unlocks immediately
            CustomSkillRegistry.Unregister(CustomSkillTestHarness.TestHiddenSkill);
            CustomSkillTestHarness.SendModMessageSync<bool>(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestHiddenSkill },
                { SkillDefinitionKeys.DISPLAY_NAME, "CSF SelfTest HiddenOrAlt" },
                { SkillDefinitionKeys.START_HIDDEN, true },
                { SkillDefinitionKeys.UNLOCK_EVENT_KEY, EVENT_ALT_SINGLE_UNLOCK },
                { SkillDefinitionKeys.UNLOCK_EVENT_KEYS, new List<string> { $"{EVENT_STEP_A} + {EVENT_STEP_B}" } },
                { SkillDefinitionKeys.UNLOCK_MESSAGE, string.Empty }
            }, out bool _);
            SkillEventTriggerSystem.FireEvent(EVENT_ALT_SINGLE_UNLOCK, 1);
            bool orUnlocked = SkillUnlockManager.IsSkillUnlocked(CustomSkillTestHarness.TestHiddenSkill);
            if (!orUnlocked)
                Debug.LogWarning("[5C.5-Diag] OR alternative UnlockEventKey failed to unlock skill.");
            CustomSkillTestHarness.Assert(orUnlocked,
                "5C.5: OR alternative UnlockEventKey failed to unlock skill", ref passed, ref total, failures);

            // 5C.6: Legacy save migration (UnlockStateInitialized=false) & manual UnlockSkill ModMessage
            var legacyState = new CustomSkillState
            {
                SkillId = CustomSkillTestHarness.TestHiddenSkill,
                IsUnlocked = true,
                UnlockStateInitialized = false
            };
            CustomSkillRegistry.ImportActiveStates(new List<CustomSkillState> { legacyState });
            bool legacyLocked = !SkillUnlockManager.IsSkillUnlocked(CustomSkillTestHarness.TestHiddenSkill);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNLOCK_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestHiddenSkill },
                { ModPayloadKeys.SHOW_NOTIFICATION, false }
            }, out bool manualUnlockOk);
            bool manualUnlocked = manualUnlockOk && SkillUnlockManager.IsSkillUnlocked(CustomSkillTestHarness.TestHiddenSkill);
            if (!legacyLocked || !manualUnlocked)
                Debug.LogWarning($"[5C.6-Diag] Legacy migration / manual unlock mismatch: legacyLocked={legacyLocked}, manualUnlocked={manualUnlocked}.");
            CustomSkillTestHarness.Assert(legacyLocked && manualUnlocked,
                "5C.6: Legacy save migration must lock StartHidden=true skill and manual UnlockSkill ModMessage must unlock it",
                ref passed, ref total, failures);
        }
    }
}