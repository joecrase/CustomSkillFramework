using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests skill check dice rolls (<c>RollSkillCheck</c>) in Section 3E: verifying unknown skill
    /// handling, 5%-95% success chance clamping across extreme difficulties, fortified buff inclusion,
    /// optional stat omission (<c>IncludeStats = false</c>), default parameters, deterministic
    /// success/failure practice uses, and locked hidden skill tally suppression.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Section 3E):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 3E.1    | Rolling a check on an unknown skill ID     | Returns Success=false and 0 for all skill stats  |
    /// | 3E.2    | Rolling with extreme difficulty (+500/-500)| Success chance clamps cleanly to 5% and 95%      |
    /// | 3E.3    | Rolling with +25 buff &amp; difficulty +10     | Uses effective skill 50 (chance 40%) &amp; awards use|
    /// | 3E.4    | Rolling with IncludeStats = false          | Returns compact dictionary with only Success key |
    /// | 3E.5    | Rolling with only SkillId (default options)| Defaults to difficulty 0, 25% chance, and 0 uses |
    /// | 3E.6    | Guaranteed easy (-500) &amp; hard (+500) rolls | Awards +6 uses on pass and +3 uses on failure    |
    /// | 3E.7    | Rolling a locked hidden skill (level 45)   | Rolls at 45% chance while suppressing all uses   |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite03_SkillCheckRollTests
    {
        private const string SOURCE_ROLL_BUFF = "CSF.SelfTest.RollBuff";

        /// <summary>
        /// Runs Section 3E checks sequentially, assuming <see cref="CustomSkillTestHarness.TestSkillA"/>
        /// is registered at base level 25.
        /// </summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite03][3E] Testing RollSkillCheck chance clamping (5%..95%), IncludeStats, tallies, and locked/unregistered skills...");

            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestHiddenSkill,
                DisplayName = "CSF SelfTest LockedRoll",
                GoverningStat = DFCareer.Stats.Intelligence,
                StartHidden = true,
                StartingValueMisc = 45
            });

            // 3E.1–3E.5 & 3E.7: Chance clamping, fortified buff, IncludeStats, defaults & locked hidden skill (table-driven)
            SkillRollChanceCase[] rollCases = Suite03_ModifierAndRollTables.BuildRollChanceCases();
            for (int i = 0; i != rollCases.Length; i++)
                EvaluateSkillRollChanceCase(rollCases[i], ref passed, ref total, failures);

            // 3E.6: Deterministic TallyOnSuccess (+6) and TallyOnFail (+3) verification (table-driven)
            DeterministicRollTallyCase[] tallyCases = Suite03_ModifierAndRollTables.DeterministicTallyCases;
            var failedDeterminism = new List<string>();
            for (int i = 0; i != tallyCases.Length; i++)
            {
                if (!VerifyDeterministicRollTally(tallyCases[i]))
                    failedDeterminism.Add(tallyCases[i].Label);
            }
            if (failedDeterminism.Count != 0)
                Debug.LogWarning($"[3E.6-Diag] Deterministic tallies failed: [{string.Join(", ", failedDeterminism)}]");
            CustomSkillTestHarness.Assert(failedDeterminism.Count == 0,
                $"3E.6: Deterministic TallyOnSuccess/TallyOnFail failed: [{string.Join(", ", failedDeterminism)}]",
                ref passed, ref total, failures);
        }

        private static void EvaluateSkillRollChanceCase(SkillRollChanceCase c, ref int passed, ref int total, List<string> failures)
        {
            if (c.BuffAmount != 0)
                CustomSkillModifierSystem.AddOrUpdateModifier(c.SkillId, SOURCE_ROLL_BUFF, c.BuffAmount, 0);
            else
                CustomSkillModifierSystem.RemoveModifier(c.SkillId, SOURCE_ROLL_BUFF);

            if (CustomSkillRegistry.ActiveStates.TryGetValue(c.SkillId, out CustomSkillState preState))
                preState.Uses = 0;

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ROLL_SKILL_CHECK, BuildRollPayload(c), out Dictionary<string, object> res);
            short postUses = CustomSkillRegistry.ActiveStates.TryGetValue(c.SkillId, out CustomSkillState postState) ? postState.Uses : (short)0;

            bool ok = res != null && res.Count == c.ExpectedKeyCount && res.ContainsKey(ModPayloadKeys.SUCCESS)
                && (!c.IncludeStats || ValidateRollStatsPayload(c, res, postUses))
                && (!c.ExpectSuppressedUses || postUses == 0);

            if (!ok)
                Debug.LogWarning($"[{c.TestId}-Diag] {c.Label} failed: count={res?.Count ?? -1}/{c.ExpectedKeyCount}, postUses={postUses}");
            CustomSkillTestHarness.Assert(ok, $"{c.TestId}: {c.Label}", ref passed, ref total, failures);
        }

        private static Dictionary<string, object> BuildRollPayload(SkillRollChanceCase c)
        {
            if (c.UseDefaultOptions)
                return new Dictionary<string, object> { { SkillDefinitionKeys.SKILL_ID, c.SkillId } };

            return new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, c.SkillId },
                { ModPayloadKeys.DIFFICULTY, c.Difficulty },
                { ModPayloadKeys.TALLY_ON_SUCCESS, c.TallyOnSuccess },
                { ModPayloadKeys.TALLY_ON_FAIL, c.TallyOnFail },
                { ModPayloadKeys.INCLUDE_STATS, c.IncludeStats }
            };
        }

        private static bool ValidateRollStatsPayload(SkillRollChanceCase c, Dictionary<string, object> res, short postUses)
        {
            int roll = Convert.ToInt32(res[ModPayloadKeys.ROLL]);
            int chance = Convert.ToInt32(res[ModPayloadKeys.CHANCE]);
            bool success = (bool)res[ModPayloadKeys.SUCCESS];
            short eff = Convert.ToInt16(res[ModPayloadKeys.EFFECTIVE_SKILL]);
            short baseLvl = Convert.ToInt16(res[ModPayloadKeys.BASE_SKILL]);

            if (chance != c.ExpectedChance || eff != c.ExpectedEffective || baseLvl != c.ExpectedBase)
                return false;

            bool outcomeValid = c.SkillId == CustomSkillTestConstants.NON_EXISTENT_SKILL
                ? !success
                : roll >= 1 && roll <= 100 && success == (roll <= chance);
            if (!outcomeValid)
                return false;

            bool hasTallyExpectation = !c.ExpectSuppressedUses && (c.TallyOnSuccess != 0 || c.TallyOnFail != 0);
            return !hasTallyExpectation || postUses == (success ? c.TallyOnSuccess : c.TallyOnFail);
        }

        private static bool VerifyDeterministicRollTally(DeterministicRollTallyCase c)
        {
            for (int attempt = 0; attempt != 25; attempt++)
            {
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ROLL_SKILL_CHECK, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                    { ModPayloadKeys.DIFFICULTY, c.Difficulty },
                    { ModPayloadKeys.TALLY_ON_SUCCESS, c.TallyOnSuccess },
                    { ModPayloadKeys.TALLY_ON_FAIL, c.TallyOnFail },
                    { ModPayloadKeys.INCLUDE_STATS, false }
                }, out Dictionary<string, object> res);

                if (res != null && (bool)res[ModPayloadKeys.SUCCESS] == c.ExpectSuccess &&
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == c.ExpectedUses)
                {
                    return true;
                }
            }
            return false;
        }

    }
}
