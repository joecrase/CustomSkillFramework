using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests the Auto-Pacify system and combat attribution tracking across Section 5D:
    /// validating pacify rule inputs, suppressing pacification while skills are locked,
    /// matching all 38 monster types across 6 monster groups, respecting protected ally/watch teams,
    /// verifying skill thresholds, scaling chances, dice rolls, predicates, all 10 vanilla language
    /// skills, and <see cref="CombatAttributionTracker"/> lifecycle/pruning.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Section 5D):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 5D.1    | Sending null/blank/unknown pacify payloads | Register and Unregister return false safely      |
    /// | 5D.2    | Encountering bear while pacify skill locked| Blocked while locked; pacifies +5 uses when open |
    /// | 5D.3    | Testing all 38 monsters in 6 MonsterGroups | Matches all 38; rejects wrong group/EnemyId/Human|
    /// | 5D.4    | Encountering CityWatch or PlayerAlly teams | Never pacifies protected friendly or guard teams |
    /// | 5D.5    | Testing MinSkillLevel, scaling %, &amp; rolls  | Buffs unlock threshold; chance &amp; dice rolls work |
    /// | 5D.6    | Custom predicates, 10 vanilla languages &amp;  | Predicates, all 10 languages &amp; attribution pass  |
    /// |         | CombatAttributionTracker lifecycle/pruning |                                                  |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite05_AutoPacifyAndAttributionTests
    {
        /// <summary>
        /// Runs Section 5D checks sequentially while snapshotting and restoring active third-party pacify rules.
        /// </summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite05][5D] Testing Auto-Pacify rules, 38-monster group matrix, 10 vanilla languages, and CombatAttributionTracker...");
            Dictionary<string, AutoPacifyRule> savedRules = CustomSkillAutoPacifySystem.ExportRulesSnapshot();
            CustomSkillAutoPacifySystem.RestoreRulesSnapshot(null);

            try
            {
                RunRuleValidationAndMonsterMatrix(ref passed, ref total, failures);
                RunThresholdsPredicatesAndLanguages(savedRules, ref passed, ref total, failures);
                RunCombatAttributionLifecycleCheck(ref passed, ref total, failures);
            }
            finally
            {
                CustomSkillAutoPacifySystem.RestoreRulesSnapshot(savedRules);
                Suite05_HiddenSkillsAndAutoPacifyTests.CleanupAllSuite05Artifacts();
            }
        }

        /// <summary>
        /// Sections 5D.1 through 5D.3: Verifies invalid pacify rule rejection, locked-skill suppression,
        /// all 38 monsters across all 6 <see cref="MonsterGroupNames"/> categories, and target kind filters.
        /// </summary>
        private static void RunRuleValidationAndMonsterMatrix(ref int passed, ref int total, List<string> failures)
        {
            // 5D.1: Invalid AutoPacify registration / unregistration inputs
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_AUTO_PACIFY, null, out bool apNullReg);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_AUTO_PACIFY, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.RULE_ID, "" },
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA }
            }, out bool apEmptyRuleId);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_AUTO_PACIFY, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.RULE_ID, CustomSkillTestHarness.TestPacifyRuleId },
                { SkillDefinitionKeys.SKILL_ID, "" }
            }, out bool apEmptySkillId);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNREGISTER_AUTO_PACIFY, 12345, out bool apBadUnreg);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNREGISTER_AUTO_PACIFY, "CSF.SelfTest.NonExistentRule", out bool apMissingUnreg);

            bool invalidInputsOk = !apNullReg && !apEmptyRuleId && !apEmptySkillId && !apBadUnreg && !apMissingUnreg;
            if (!invalidInputsOk)
                Debug.LogWarning($"[5D.1-Diag] Invalid AutoPacify input check failed: null={apNullReg}, emptyRule={apEmptyRuleId}, emptySkill={apEmptySkillId}, badUnreg={apBadUnreg}, missingUnreg={apMissingUnreg}.");
            CustomSkillTestHarness.Assert(invalidInputsOk,
                "5D.1: Invalid RegisterAutoPacify/UnregisterAutoPacify payloads must return false", ref passed, ref total, failures);

            // 5D.2: Locked skill must NOT trigger AutoPacify until unlocked; MarkAutoPacified suppresses duplicate OnEnemyPacified
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestHiddenSkill,
                DisplayName = "CSF SelfTest PacifySkill",
                StartHidden = true,
                UnlockMessage = string.Empty
            });
            CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestHiddenSkill, CustomSkillTier.Primary);
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Level = 80;
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_AUTO_PACIFY, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.RULE_ID, CustomSkillTestHarness.TestPacifyRuleId },
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestHiddenSkill },
                { SkillDefinitionKeys.TARGET_KIND, AutoPacifyTargetKind.MonsterGroup },
                { SkillDefinitionKeys.MONSTER_GROUP_NAME, MonsterGroupNames.ANIMALS },
                { SkillDefinitionKeys.MIN_SKILL_LEVEL, 20 },
                { SkillDefinitionKeys.BASE_CHANCE, 100f },
                { SkillDefinitionKeys.USE_SKILL_CHECK_ROLL, false },
                { SkillDefinitionKeys.TALLY_ON_SUCCESS, (short)5 }
            }, out bool apRegOk);

            bool pacifiedWhileLocked = SimulateEnemyEncounter(
                (int)MonsterCareers.GrizzlyBear, EntityTypes.EnemyMonster, MobileTeams.Bears, out _, out _);

            SkillUnlockManager.UnlockSkill(CustomSkillTestHarness.TestHiddenSkill, showNotification: false);
            CustomSkillAutoPacifySystem.ClearCycleCache();
            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestHiddenSkill, CustomSkillTestConstants.EVENT_ON_ENEMY_PACIFIED, 10);
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Uses = 0;

            bool bearPacified = SimulateEnemyEncounter(
                (int)MonsterCareers.GrizzlyBear, EntityTypes.EnemyMonster, MobileTeams.Bears, out MobileTeams bearFinalTeam, out _);
            short pacifyEventTally = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Uses;
            SkillEventTriggerSystem.UnregisterTrigger(CustomSkillTestHarness.TestHiddenSkill, CustomSkillTestConstants.EVENT_ON_ENEMY_PACIFIED);

            bool lockedAndUnlockPacifyOk = apRegOk && !pacifiedWhileLocked && bearPacified &&
                bearFinalTeam == MobileTeams.PlayerAlly && pacifyEventTally == 5;
            if (!lockedAndUnlockPacifyOk)
                Debug.LogWarning($"[5D.2-Diag] Locked/unlock AutoPacify failed: reg={apRegOk}, lockedPac={pacifiedWhileLocked}, bearPac={bearPacified}, team={bearFinalTeam}, tally={pacifyEventTally}/5.");
            CustomSkillTestHarness.Assert(lockedAndUnlockPacifyOk,
                "5D.2: AutoPacify must suppress while locked, then pacify Animals (+5 tally, no duplicate OnEnemyPacified) when unlocked",
                ref passed, ref total, failures);

            // 5D.3: All 38/38 monsters across 6 MonsterGroups + group mismatch + EnemyId + HumanEnemy filters
            bool all38GroupMembersMatched = true;
            string failedGroupMember = string.Empty;
            for (int i = 0; i < CustomSkillTestConstants.AllMonsterGroupSamples.Length; i++)
            {
                var sample = CustomSkillTestConstants.AllMonsterGroupSamples[i];
                CustomSkillAutoPacifySystem.RegisterRule(new AutoPacifyRule
                {
                    RuleId = CustomSkillTestHarness.TestPacifyRuleId,
                    SkillId = CustomSkillTestHarness.TestHiddenSkill,
                    TargetKind = AutoPacifyTargetKind.MonsterGroup,
                    MonsterGroupName = sample.groupName,
                    MinSkillLevel = 10,
                    BaseChance = 100f,
                    UseSkillCheckRoll = false,
                    TallyOnSuccess = 0
                });
                CustomSkillAutoPacifySystem.ClearCycleCache();
                if (!SimulateEnemyEncounter((int)sample.career, EntityTypes.EnemyMonster, MobileTeams.Bears, out _, out _))
                {
                    all38GroupMembersMatched = false;
                    failedGroupMember = $"{sample.groupName}:{sample.career}";
                    break;
                }
            }

            CustomSkillAutoPacifySystem.ClearCycleCache();
            bool groupMismatchPacified = SimulateEnemyEncounter(
            (int)MonsterCareers.GrizzlyBear, EntityTypes.EnemyMonster, MobileTeams.Bears, out _, out _);
            CustomSkillAutoPacifySystem.RegisterRule(new AutoPacifyRule
            {
                RuleId = CustomSkillTestHarness.TestPacifyRuleId,
                SkillId = CustomSkillTestHarness.TestHiddenSkill,
                TargetKind = AutoPacifyTargetKind.EnemyId,
                EnemyId = (int)MonsterCareers.Imp,
                MinSkillLevel = 10,
                BaseChance = 100f,
                UseSkillCheckRoll = false,
                TallyOnSuccess = 0
            });
            CustomSkillAutoPacifySystem.ClearCycleCache();
            bool idMatch = SimulateEnemyEncounter((int)MonsterCareers.Imp, EntityTypes.EnemyMonster, MobileTeams.Orcs, out _, out _);
            CustomSkillAutoPacifySystem.ClearCycleCache();
            bool idMismatch = SimulateEnemyEncounter((int)MonsterCareers.Rat, EntityTypes.EnemyMonster, MobileTeams.Vermin, out _, out _);
            CustomSkillAutoPacifySystem.RegisterRule(new AutoPacifyRule
            {
                RuleId = CustomSkillTestHarness.TestPacifyRuleId,
                SkillId = CustomSkillTestHarness.TestHiddenSkill,
                TargetKind = AutoPacifyTargetKind.HumanEnemy,
                MinSkillLevel = 10,
                BaseChance = 100f,
                UseSkillCheckRoll = false,
                TallyOnSuccess = 0
            });
            CustomSkillAutoPacifySystem.ClearCycleCache();
            bool humanMatch = SimulateEnemyEncounter(128 + (int)ClassCareers.Rogue, EntityTypes.EnemyClass, MobileTeams.Criminals, out _, out _);
            CustomSkillAutoPacifySystem.ClearCycleCache();
            bool humanRejectMonster = SimulateEnemyEncounter((int)MonsterCareers.Orc, EntityTypes.EnemyMonster, MobileTeams.Orcs, out _, out _);
            bool targetFilterOk = all38GroupMembersMatched && !groupMismatchPacified && idMatch && !idMismatch && humanMatch && !humanRejectMonster;
            if (!targetFilterOk)
                Debug.LogWarning($"[5D.3-Diag] Target filter mismatch: all38={all38GroupMembersMatched} ({failedGroupMember}), groupMis={groupMismatchPacified}, id={idMatch}/{!idMismatch}, human={humanMatch}/{!humanRejectMonster}.");
            CustomSkillTestHarness.Assert(targetFilterOk,
            "5D.3: AutoPacify 38-monster group matrix, EnemyId, and HumanEnemy filters failed",
            ref passed, ref total, failures);
        }
        /// <summary>
        /// Sections 5D.4 through 5D.6 (Part A): Verifies protected ally/guard teams, skill threshold
        /// buffing, scaling chance, dice roll mode, attacked-enemy deduplication, custom predicates,
        /// and all 10 vanilla Daggerfall language skills.
        /// </summary>
        private static void RunThresholdsPredicatesAndLanguages(
            Dictionary<string, AutoPacifyRule> savedRules,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            // 5D.4: Protected Teams (CityWatch & PlayerAlly) are never pacified
            CustomSkillAutoPacifySystem.RegisterRule(new AutoPacifyRule
            {
                RuleId = CustomSkillTestHarness.TestPacifyRuleId,
                SkillId = CustomSkillTestHarness.TestHiddenSkill,
                TargetKind = AutoPacifyTargetKind.Any,
                MinSkillLevel = 50,
                BaseChance = 100f,
                UseSkillCheckRoll = false,
                TallyOnSuccess = 0
            });
            CustomSkillAutoPacifySystem.ClearCycleCache();
            bool cityWatchUntouched = !SimulateEnemyEncounter(
                128 + (int)ClassCareers.Knight, EntityTypes.EnemyClass, MobileTeams.CityWatch, out MobileTeams cwTeam, out _);
            CustomSkillAutoPacifySystem.ClearCycleCache();
            bool playerAllyUntouched = !SimulateEnemyEncounter(
                (int)MonsterCareers.Rat, EntityTypes.EnemyMonster, MobileTeams.PlayerAlly, out MobileTeams allyTeam, out _);
            if (!cityWatchUntouched || cwTeam != MobileTeams.CityWatch || !playerAllyUntouched || allyTeam != MobileTeams.PlayerAlly)
                Debug.LogWarning($"[5D.4-Diag] Protected team check failed: cwUntouched={cityWatchUntouched} ({cwTeam}), allyUntouched={playerAllyUntouched} ({allyTeam}).");
            CustomSkillTestHarness.Assert(cityWatchUntouched && cwTeam == MobileTeams.CityWatch && playerAllyUntouched && allyTeam == MobileTeams.PlayerAlly,
                "5D.4: CityWatch and PlayerAlly teams must never be auto-pacified", ref passed, ref total, failures);

            // 5D.5: MinSkillLevel + buff boundary, BaseChance/ChancePerSkillPoint scaling, UseSkillCheckRoll, & RequirePlayerNotAttacked
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Level = 49;
            CustomSkillAutoPacifySystem.ClearCycleCache();
            bool belowMinFailed = !SimulateEnemyEncounter((int)MonsterCareers.Rat, EntityTypes.EnemyMonster, MobileTeams.Vermin, out _, out _);
            CustomSkillModifierSystem.AddOrUpdateModifier(CustomSkillTestHarness.TestHiddenSkill, CustomSkillTestConstants.MODIFIER_SOURCE_1, 1, 0);
            CustomSkillAutoPacifySystem.ClearCycleCache();
            bool exactMinViaModSucceeded = SimulateEnemyEncounter((int)MonsterCareers.Rat, EntityTypes.EnemyMonster, MobileTeams.Vermin, out _, out _);
            CustomSkillModifierSystem.RemoveModifier(CustomSkillTestHarness.TestHiddenSkill, CustomSkillTestConstants.MODIFIER_SOURCE_1);

            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Level = 50;
            CustomSkillAutoPacifySystem.RegisterRule(new AutoPacifyRule
            {
                RuleId = CustomSkillTestHarness.TestPacifyRuleId,
                SkillId = CustomSkillTestHarness.TestHiddenSkill,
                TargetKind = AutoPacifyTargetKind.Any,
                MinSkillLevel = 50,
                BaseChance = 0f,
                ChancePerSkillPoint = 2.0f,
                UseSkillCheckRoll = false,
                TallyOnSuccess = 0
            });
            CustomSkillAutoPacifySystem.ClearCycleCache();
            bool zeroChanceFailed = !SimulateEnemyEncounter((int)MonsterCareers.Rat, EntityTypes.EnemyMonster, MobileTeams.Vermin, out _, out _);
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Level = 100;
            CustomSkillAutoPacifySystem.ClearCycleCache();
            bool scaledFullChanceSucceeded = SimulateEnemyEncounter((int)MonsterCareers.Rat, EntityTypes.EnemyMonster, MobileTeams.Vermin, out _, out _);

            CustomSkillAutoPacifySystem.RegisterRule(new AutoPacifyRule
            {
                RuleId = CustomSkillTestHarness.TestPacifyRuleId,
                SkillId = CustomSkillTestHarness.TestHiddenSkill,
                TargetKind = AutoPacifyTargetKind.Any,
                MinSkillLevel = 10,
                Difficulty = -50,
                UseSkillCheckRoll = true,
                TallyOnSuccess = 3,
                SuccessMessage = string.Empty
            });
            bool rollBranchTriggeredAtLeastOnce = false;
            for (int attempt = 0; attempt < 15; attempt++)
            {
                CustomSkillAutoPacifySystem.ClearCycleCache();
                if (SimulateEnemyEncounter((int)MonsterCareers.Rat, EntityTypes.EnemyMonster, MobileTeams.Vermin, out _, out _))
                {
                    rollBranchTriggeredAtLeastOnce = true;
                    break;
                }
            }

            CustomSkillAutoPacifySystem.RegisterRule(new AutoPacifyRule
            {
                RuleId = CustomSkillTestHarness.TestPacifyRuleId,
                SkillId = CustomSkillTestHarness.TestHiddenSkill,
                TargetKind = AutoPacifyTargetKind.Any,
                MinSkillLevel = 10,
                BaseChance = 100f,
                UseSkillCheckRoll = false,
                RequirePlayerNotAttacked = true,
                TallyOnSuccess = 0
            });
            CustomSkillAutoPacifySystem.ClearCycleCache();
            bool attackedEnemyBlocked = !SimulateEnemyEncounter(
                (int)MonsterCareers.Rat, EntityTypes.EnemyMonster, MobileTeams.Vermin, out _, out _, markAttackedByPlayer: true);
            CustomSkillAutoPacifySystem.RegisterRule(new AutoPacifyRule
            {
                RuleId = CustomSkillTestHarness.TestPacifyRuleId,
                SkillId = CustomSkillTestHarness.TestHiddenSkill,
                TargetKind = AutoPacifyTargetKind.Any,
                MinSkillLevel = 10,
                BaseChance = 100f,
                UseSkillCheckRoll = false,
                RequirePlayerNotAttacked = false,
                TallyOnSuccess = 0
            });
            bool overrideAttackedAllowed = SimulateEnemyEncounter(
                (int)MonsterCareers.Rat, EntityTypes.EnemyMonster, MobileTeams.Vermin, out _, out _, markAttackedByPlayer: true);

            bool thresholdsOk = belowMinFailed && exactMinViaModSucceeded && zeroChanceFailed &&
                scaledFullChanceSucceeded && rollBranchTriggeredAtLeastOnce && attackedEnemyBlocked && overrideAttackedAllowed;
            if (!thresholdsOk)
                Debug.LogWarning($"[5D.5-Diag] Threshold/chance/roll mismatch: min={belowMinFailed}/{exactMinViaModSucceeded}, scale={zeroChanceFailed}/{scaledFullChanceSucceeded}, roll={rollBranchTriggeredAtLeastOnce}, attacked={attackedEnemyBlocked}/{overrideAttackedAllowed}.");
            CustomSkillTestHarness.Assert(thresholdsOk,
                "5D.5: AutoPacify MinSkillLevel, scaling chance, UseSkillCheckRoll, and RequirePlayerNotAttacked checks failed",
                ref passed, ref total, failures);

            RunPredicatesLanguagesAndUnregister(savedRules, ref passed, ref total, failures);
        }
        /// <summary>
        /// Section 5D.6 (Part B): Verifies <c>CanPacifyPredicate</c>, <c>EnabledPredicate</c>,
        /// <c>CustomRollFormula</c>, <c>TallyOnFail</c>, all 10 vanilla language pacify skills,
        /// and <c>UnregisterAutoPacify</c>.
        /// </summary>
        private static void RunPredicatesLanguagesAndUnregister(
            Dictionary<string, AutoPacifyRule> savedRules,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            // CanPacifyPredicate + CareerIndices/EntityTypes schema arrays
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Level = 1;
            bool customPredicateInvoked = false;
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_AUTO_PACIFY, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.RULE_ID, CustomSkillTestConstants.TEST_PACIFY_RULE_ID_2 },
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestHiddenSkill },
                { SkillDefinitionKeys.CAREER_INDICES, new int[] { (int)MonsterCareers.GrizzlyBear } },
                { SkillDefinitionKeys.ENTITY_TYPES, new EntityTypes[] { EntityTypes.EnemyMonster } },
                { SkillDefinitionKeys.CAN_PACIFY_PREDICATE, (Func<PlayerEntity, EnemyEntity, bool>)((p, e) => { customPredicateInvoked = true; return true; }) },
                { SkillDefinitionKeys.TALLY_ON_SUCCESS, (short)0 }
            }, out bool schemaApOk);

            CustomSkillAutoPacifySystem.ClearCycleCache();
            bool bearMatchedSchemaRule = SimulateEnemyEncounter((int)MonsterCareers.GrizzlyBear, EntityTypes.EnemyMonster, MobileTeams.Bears, out _, out _);
            CustomSkillAutoPacifySystem.ClearCycleCache();
            bool ratRejectedByCareerArray = !SimulateEnemyEncounter((int)MonsterCareers.Rat, EntityTypes.EnemyMonster, MobileTeams.Vermin, out _, out _);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNREGISTER_AUTO_PACIFY, CustomSkillTestConstants.TEST_PACIFY_RULE_ID_2, out bool _);

            // EnabledPredicate, CustomRollFormula, TallyOnFail & EntityTypes mismatch
            bool gateEnabled = false;
            bool rollResult = false;
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Level = 60;
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Uses = 0;
            CustomSkillAutoPacifySystem.RegisterRule(new AutoPacifyRule
            {
                RuleId = CustomSkillTestHarness.TestPacifyRuleId,
                SkillId = CustomSkillTestHarness.TestHiddenSkill,
                TargetKind = AutoPacifyTargetKind.Any,
                EntityTypes = new EntityTypes[] { EntityTypes.EnemyMonster },
                MinSkillLevel = 10,
                TallyOnSuccess = 4,
                TallyOnFail = 3,
                SuccessMessage = "Calmed %s!",
                EnabledPredicate = () => gateEnabled,
                CustomRollFormula = (p, e, lvl) => rollResult
            });

            CustomSkillAutoPacifySystem.ClearCycleCache();
            bool disabledPacified = SimulateEnemyEncounter((int)MonsterCareers.Rat, EntityTypes.EnemyMonster, MobileTeams.Vermin, out _, out _);
            int usesWhileDisabled = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Uses;

            gateEnabled = true;
            CustomSkillAutoPacifySystem.ClearCycleCache();
            bool entityTypeMismatchPacified = SimulateEnemyEncounter(128 + (int)ClassCareers.Rogue, EntityTypes.EnemyClass, MobileTeams.Criminals, out _, out _);
            int usesAfterEntityMismatch = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Uses;

            CustomSkillAutoPacifySystem.ClearCycleCache();
            bool customFormulaFailPacified = SimulateEnemyEncounter((int)MonsterCareers.Rat, EntityTypes.EnemyMonster, MobileTeams.Vermin, out _, out _);
            int usesAfterFormulaFail = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Uses;

            rollResult = true;
            CustomSkillAutoPacifySystem.ClearCycleCache();
            bool customFormulaPassPacified = SimulateEnemyEncounter((int)MonsterCareers.Rat, EntityTypes.EnemyMonster, MobileTeams.Vermin, out _, out _);
            int usesAfterFormulaPass = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Uses;

            // All 10 Vanilla Language Skills + external rule integrity check
            bool allVanillaLanguagesOk = true;
            string failedVanillaLang = string.Empty;
            PlayerEntity livePlayer = GameManager.Instance?.PlayerEntity;
            if (livePlayer?.Skills != null && livePlayer.SkillUses != null)
            {
                for (int i = 0; i < CustomSkillTestConstants.VanillaLanguagePacifySamples.Length; i++)
                {
                    var entry = CustomSkillTestConstants.VanillaLanguagePacifySamples[i];
                    int skillIdx = (int)entry.langSkill;
                    short prevVal = livePlayer.Skills.GetPermanentSkillValue(skillIdx);
                    short prevUses = livePlayer.SkillUses[skillIdx];
                    try
                    {
                        livePlayer.Skills.SetPermanentSkillValue(skillIdx, 75);
                        CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_AUTO_PACIFY, new Dictionary<string, object>
                        {
                            { SkillDefinitionKeys.RULE_ID, CustomSkillTestHarness.TestPacifyRuleId },
                            { SkillDefinitionKeys.VANILLA_SKILL, entry.langSkill },
                            { SkillDefinitionKeys.TARGET_KIND, entry.entType == EntityTypes.EnemyClass ? AutoPacifyTargetKind.HumanEnemy : AutoPacifyTargetKind.EnemyId },
                            { SkillDefinitionKeys.ENEMY_ID, (int)entry.monsterCareer },
                            { SkillDefinitionKeys.MIN_SKILL_LEVEL, 50 },
                            { SkillDefinitionKeys.BASE_CHANCE, 100f },
                            { SkillDefinitionKeys.TALLY_ON_SUCCESS, (short)2 }
                        }, out bool vRegOk);
                        CustomSkillAutoPacifySystem.ClearCycleCache();
                        bool vPacified = SimulateEnemyEncounter((int)entry.monsterCareer, entry.entType, entry.team, out _, out _);
                        short newUses = livePlayer.SkillUses[skillIdx];
                        if (!vRegOk || !vPacified || newUses < prevUses + 2)
                        {
                            allVanillaLanguagesOk = false;
                            failedVanillaLang = $"{entry.langSkill}->{entry.monsterCareer}";
                            break;
                        }
                    }
                    finally
                    {
                        livePlayer.Skills.SetPermanentSkillValue(skillIdx, prevVal);
                        livePlayer.SkillUses[skillIdx] = prevUses;
                    }
                }
            }

            bool externalRulesIntact = true;
            if (savedRules != null)
            {
                foreach (var extKvp in savedRules)
                {
                    AutoPacifyRule extRule = extKvp.Value;
                    if (extRule == null || string.IsNullOrWhiteSpace(extRule.RuleId) ||
                        (string.IsNullOrWhiteSpace(extRule.SkillId) && extRule.VanillaSkill == DFCareer.Skills.None))
                    {
                        externalRulesIntact = false;
                        break;
                    }
                }
            }

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNREGISTER_AUTO_PACIFY, CustomSkillTestHarness.TestPacifyRuleId, out bool apUnregOk);

            bool predicatesAndLangsOk = schemaApOk && customPredicateInvoked && bearMatchedSchemaRule && ratRejectedByCareerArray &&
                !disabledPacified && usesWhileDisabled == 0 &&
                !entityTypeMismatchPacified && usesAfterEntityMismatch == 0 &&
                !customFormulaFailPacified && usesAfterFormulaFail == 3 &&
                customFormulaPassPacified && usesAfterFormulaPass == 7 &&
                allVanillaLanguagesOk && externalRulesIntact &&
                apUnregOk && !CustomSkillAutoPacifySystem.HasRules;
            if (!predicatesAndLangsOk)
                Debug.LogWarning($"[5D.6-Diag] Predicates/Languages/Unregister mismatch: schema={schemaApOk}/{customPredicateInvoked}/{bearMatchedSchemaRule}/{ratRejectedByCareerArray}, gateUses={usesWhileDisabled}/{usesAfterEntityMismatch}/{usesAfterFormulaFail}/{usesAfterFormulaPass}, langs={allVanillaLanguagesOk} ({failedVanillaLang}), ext={externalRulesIntact}, unreg={apUnregOk}.");
            CustomSkillTestHarness.Assert(predicatesAndLangsOk,
                "5D.6: AutoPacify predicates, 10 vanilla languages, or UnregisterAutoPacify failed",
                ref passed, ref total, failures);
        }

        /// <summary>
        /// Section 5D.6 (Part C): Verifies <see cref="CombatAttributionTracker"/> hit recording, pruning,
        /// <see cref="MobileTeams.PlayerAlly"/> exclusion, single-kill consumption, and <c>Clear()</c>.
        /// </summary>
        private static void RunCombatAttributionLifecycleCheck(ref int passed, ref int total, List<string> failures)
        {
            CombatAttributionTracker.Clear();
            bool nullGuardOk = !CombatAttributionTracker.IsPlayerAttributedKill(null, null);

            var attrGo = new GameObject("CSF_Suite05_AttrTest");
            attrGo.SetActive(false);
            try
            {
                var attrBeh = attrGo.AddComponent<DaggerfallEntityBehaviour>();
                attrGo.AddComponent<EnemySenses>();
                var attrEnemy = new EnemyEntity(attrBeh) { Team = MobileTeams.Vermin };
                attrBeh.Entity = attrEnemy;
                int attrId = attrBeh.GetInstanceID();
                bool unhitFalse = !CombatAttributionTracker.IsPlayerAttributedKill(attrBeh, attrEnemy);
                CombatAttributionTracker.RecordPlayerHitOnEnemy(attrBeh);
                bool trackedTrue = CombatAttributionTracker.HasPlayerAttackedEnemy(attrId);
                CombatAttributionTracker.RefreshActivePlayerTargetsAndPrune();
                bool stillTrackedAfterPrune = CombatAttributionTracker.HasPlayerAttackedEnemy(attrId);
                attrEnemy.Team = MobileTeams.PlayerAlly;
                bool allyRejected = !CombatAttributionTracker.IsPlayerAttributedKill(attrBeh, attrEnemy);
                attrEnemy.Team = MobileTeams.Vermin;
                bool attributedOnce = CombatAttributionTracker.IsPlayerAttributedKill(attrBeh, attrEnemy);
                bool consumedAfterKill = !CombatAttributionTracker.IsPlayerAttributedKill(attrBeh, attrEnemy) &&
                !CombatAttributionTracker.HasPlayerAttackedEnemy(attrId);
                CombatAttributionTracker.RecordPlayerHitOnEnemy(attrBeh);
                CombatAttributionTracker.Clear();
                bool clearedOk = !CombatAttributionTracker.HasPlayerAttackedEnemy(attrId);
                bool attrTrackerOk = nullGuardOk && unhitFalse && trackedTrue && stillTrackedAfterPrune &&
                allyRejected && attributedOnce && consumedAfterKill && clearedOk;
                if (!attrTrackerOk)
                    Debug.LogWarning($"[5D.6-Diag] CombatAttributionTracker mismatch: null={nullGuardOk}, unhit={unhitFalse}, tracked={trackedTrue}, prune={stillTrackedAfterPrune}, allyRej={allyRejected}, once={attributedOnce}, consumed={consumedAfterKill}, cleared={clearedOk}");
                CustomSkillTestHarness.Assert(
                attrTrackerOk,
                "5D.6: CombatAttributionTracker lifecycle, pruning, and PlayerAlly exclusion check failed",
                ref passed, ref total, failures);
            }
            finally
            {
                CombatAttributionTracker.Clear();
                UnityEngine.Object.DestroyImmediate(attrGo);
            }
        }
        private static bool SimulateEnemyEncounter(
        int mobileId,
        EntityTypes entityType,
        MobileTeams initialTeam,
        out MobileTeams finalTeam,
        out int instanceId,
        bool markAttackedByPlayer = false)
        {
            finalTeam = initialTeam;
            instanceId = 0;
            var tempEnemyGo = new GameObject("CSF_SelfTest_Enemy");
            tempEnemyGo.SetActive(false);
            try
            {
                var beh = tempEnemyGo.AddComponent<DaggerfallEntityBehaviour>();
                var motor = tempEnemyGo.AddComponent<EnemyMotor>();
                tempEnemyGo.AddComponent<EnemySenses>();
                var enemyEntity = new EnemyEntity(beh);
                var mobileEnemy = new MobileEnemy
                {
                    ID = mobileId,
                    Team = initialTeam,
                    MinHealth = 10,
                    MaxHealth = 10,
                    Level = 1
                };
                enemyEntity.SetEnemyCareer(mobileEnemy, entityType);
                enemyEntity.Team = initialTeam;
                beh.Entity = enemyEntity;
                motor.IsHostile = true;
                instanceId = motor.GetInstanceID();
                if (markAttackedByPlayer)
                    CombatAttributionTracker.RecordPlayerHitOnEnemy(beh);
                CustomSkillAutoPacifySystem.EvaluateNewlyAlertedEnemy(motor, enemyEntity, instanceId);
                finalTeam = enemyEntity.Team;
                return !motor.IsHostile && enemyEntity.Team == MobileTeams.PlayerAlly;
            }
            finally
            {
                CombatAttributionTracker.Clear();
                UnityEngine.Object.DestroyImmediate(tempEnemyGo);
            }
        }
    }
}