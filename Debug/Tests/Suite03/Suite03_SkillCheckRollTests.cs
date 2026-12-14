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

            // 3E.1: Unregistered SkillId returns Success=false, Chance=0, EffectiveSkill=0, BaseSkill=0
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ROLL_SKILL_CHECK, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, "CSF.Unregistered.Check" },
                { ModPayloadKeys.DIFFICULTY, 0 },
                { ModPayloadKeys.INCLUDE_STATS, true }
            }, out Dictionary<string, object> unregRoll);
            bool unregOk = unregRoll != null &&
                !(bool)unregRoll[ModPayloadKeys.SUCCESS] &&
                Convert.ToInt32(unregRoll[ModPayloadKeys.CHANCE]) == 0 &&
                Convert.ToInt32(unregRoll[ModPayloadKeys.EFFECTIVE_SKILL]) == 0 &&
                Convert.ToInt32(unregRoll[ModPayloadKeys.BASE_SKILL]) == 0;
            if (!unregOk)
                Debug.LogWarning($"[3E.1-Diag] Unregistered RollSkillCheck returned unexpected payload (null={unregRoll == null}).");
            CustomSkillTestHarness.Assert(unregOk,
                "3E.1: RollSkillCheck on unregistered skill expected Success=false and 0 stats", ref passed, ref total, failures);

            // 3E.2: Extreme difficulties (+500 and -500) clamp Chance to [5%..95%] without adding uses when tally=0
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ROLL_SKILL_CHECK, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                { ModPayloadKeys.DIFFICULTY, 500 },
                { ModPayloadKeys.TALLY_ON_SUCCESS, (short)0 },
                { ModPayloadKeys.TALLY_ON_FAIL, (short)0 },
                { ModPayloadKeys.INCLUDE_STATS, true }
            }, out Dictionary<string, object> minChanceRoll);
            int minChance = minChanceRoll != null ? Convert.ToInt32(minChanceRoll[ModPayloadKeys.CHANCE]) : -1;
            if (minChance != 5)
                Debug.LogWarning($"[3E.2-Diag] Difficulty=+500 yielded Chance={minChance}% (expected 5%).");
            CustomSkillTestHarness.Assert(minChance == 5,
                $"3E.2: Difficulty=+500 expected Chance clamped to 5%, got {minChance}",
                ref passed, ref total, failures);

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ROLL_SKILL_CHECK, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                { ModPayloadKeys.DIFFICULTY, -500 },
                { ModPayloadKeys.TALLY_ON_SUCCESS, (short)0 },
                { ModPayloadKeys.TALLY_ON_FAIL, (short)0 },
                { ModPayloadKeys.INCLUDE_STATS, true }
            }, out Dictionary<string, object> maxChanceRoll);
            int maxChance = maxChanceRoll != null ? Convert.ToInt32(maxChanceRoll[ModPayloadKeys.CHANCE]) : -1;
            short usesAfterZeroTally = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            if (maxChance != 95 || usesAfterZeroTally != 0)
                Debug.LogWarning($"[3E.2-Diag] Difficulty=-500 yielded Chance={maxChance}%/95%, Uses={usesAfterZeroTally}/0.");
            CustomSkillTestHarness.Assert(maxChance == 95 && usesAfterZeroTally == 0,
                $"3E.2: Difficulty=-500 expected Chance clamped to 95% and Uses=0, got Chance={maxChance}%, Uses={usesAfterZeroTally}",
                ref passed, ref total, failures);

            // 3E.3: Fortified skill feeds into RollSkillCheck (Base=25 + Mod=25 -> EffectiveSkill=50, Difficulty=10 -> Chance=40%)
            CustomSkillModifierSystem.AddOrUpdateModifier(CustomSkillTestHarness.TestSkillA, SOURCE_ROLL_BUFF, 25, 0);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ROLL_SKILL_CHECK, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                { ModPayloadKeys.DIFFICULTY, 10 },
                { ModPayloadKeys.TALLY_ON_SUCCESS, (short)4 },
                { ModPayloadKeys.TALLY_ON_FAIL, (short)2 },
                { ModPayloadKeys.INCLUDE_STATS, true }
            }, out Dictionary<string, object> fortifiedRoll);
            int rollVal = Convert.ToInt32(fortifiedRoll[ModPayloadKeys.ROLL]);
            int chanceVal = Convert.ToInt32(fortifiedRoll[ModPayloadKeys.CHANCE]);
            bool rollSuccess = (bool)fortifiedRoll[ModPayloadKeys.SUCCESS];
            short usesAfterRoll = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            bool fortifiedOk = fortifiedRoll != null &&
                fortifiedRoll.Count == 5 &&
                Convert.ToInt16(fortifiedRoll[ModPayloadKeys.BASE_SKILL]) == 25 &&
                Convert.ToInt16(fortifiedRoll[ModPayloadKeys.EFFECTIVE_SKILL]) == 50 &&
                chanceVal == 40 &&
                rollVal >= 1 && rollVal <= 100 &&
                rollSuccess == (rollVal <= chanceVal) &&
                usesAfterRoll == (rollSuccess ? 4 : 2);
            if (!fortifiedOk)
                Debug.LogWarning($"[3E.3-Diag] Fortified RollSkillCheck mismatch: roll={rollVal}, chance={chanceVal}/40, success={rollSuccess}, uses={usesAfterRoll}.");
            CustomSkillTestHarness.Assert(fortifiedOk,
                $"3E.3: Fortified RollSkillCheck mismatch (roll={rollVal}, chance={chanceVal}, success={rollSuccess}, uses={usesAfterRoll})",
                ref passed, ref total, failures);

            RunRemainingRollChecks(ref passed, ref total, failures);
        }
        /// <summary>
        /// Executes checks 3E.4 through 3E.7 covering compact <c>IncludeStats = false</c> responses,
        /// omitted optional parameters, deterministic tally awards, and locked hidden skill rolls.
        /// </summary>
        private static void RunRemainingRollChecks(ref int passed, ref int total, List<string> failures)
        {
            // 3E.4: IncludeStats = false returns ONLY "Success" (1 key)
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ROLL_SKILL_CHECK, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                { ModPayloadKeys.DIFFICULTY, 0 },
                { ModPayloadKeys.INCLUDE_STATS, false }
            }, out Dictionary<string, object> leanRoll);
            bool leanOk = leanRoll != null && leanRoll.Count == 1 && leanRoll.ContainsKey(ModPayloadKeys.SUCCESS);
            if (!leanOk)
                Debug.LogWarning($"[3E.4-Diag] IncludeStats=false returned keyCount={leanRoll?.Count ?? -1} (expected 1).");
            CustomSkillTestHarness.Assert(leanOk,
                $"3E.4: IncludeStats=false expected dictionary with only 'Success' (1 key), got count={leanRoll?.Count ?? -1}",
                ref passed, ref total, failures);

            // 3E.5: Default omitted options (Difficulty=0, TallyOnSuccess=0, TallyOnFail=0, IncludeStats=true)
            CustomSkillModifierSystem.RemoveModifier(CustomSkillTestHarness.TestSkillA, SOURCE_ROLL_BUFF);
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ROLL_SKILL_CHECK, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA }
            }, out Dictionary<string, object> defaultRoll);
            short usesAfterDefault = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            bool defaultOk = defaultRoll != null &&
                defaultRoll.Count == 5 &&
                Convert.ToInt32(defaultRoll[ModPayloadKeys.CHANCE]) == 25 &&
                Convert.ToInt16(defaultRoll[ModPayloadKeys.EFFECTIVE_SKILL]) == 25 &&
                Convert.ToInt16(defaultRoll[ModPayloadKeys.BASE_SKILL]) == 25 &&
                usesAfterDefault == 0;
            if (!defaultOk)
                Debug.LogWarning($"[3E.5-Diag] Default RollSkillCheck mismatch: count={defaultRoll?.Count ?? -1}, chance={defaultRoll?[ModPayloadKeys.CHANCE]}, uses={usesAfterDefault}.");
            CustomSkillTestHarness.Assert(defaultOk,
                $"3E.5: Default RollSkillCheck options mismatch (count={defaultRoll?.Count ?? -1}, chance={defaultRoll?[ModPayloadKeys.CHANCE]}, uses={usesAfterDefault})",
                ref passed, ref total, failures);

            // 3E.6: Deterministic TallyOnSuccess (+6) and TallyOnFail (+3) verification
            bool sawDeterministicSuccess = false;
            for (int attempt = 0; attempt < 25; attempt++)
            {
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ROLL_SKILL_CHECK, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                    { ModPayloadKeys.DIFFICULTY, -500 },
                    { ModPayloadKeys.TALLY_ON_SUCCESS, (short)6 },
                    { ModPayloadKeys.TALLY_ON_FAIL, (short)3 },
                    { ModPayloadKeys.INCLUDE_STATS, false }
                }, out Dictionary<string, object> easyRoll);
                if (easyRoll != null && (bool)easyRoll[ModPayloadKeys.SUCCESS] &&
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 6)
                {
                    sawDeterministicSuccess = true;
                    break;
                }
            }

            bool sawDeterministicFail = false;
            for (int attempt = 0; attempt < 25; attempt++)
            {
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ROLL_SKILL_CHECK, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                    { ModPayloadKeys.DIFFICULTY, 500 },
                    { ModPayloadKeys.TALLY_ON_SUCCESS, (short)6 },
                    { ModPayloadKeys.TALLY_ON_FAIL, (short)3 },
                    { ModPayloadKeys.INCLUDE_STATS, false }
                }, out Dictionary<string, object> hardRoll);
                if (hardRoll != null && !(bool)hardRoll[ModPayloadKeys.SUCCESS] &&
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 3)
                {
                    sawDeterministicFail = true;
                    break;
                }
            }
            if (!sawDeterministicSuccess || !sawDeterministicFail)
                Debug.LogWarning($"[3E.6-Diag] Deterministic tallies failed: success={sawDeterministicSuccess}, fail={sawDeterministicFail}.");
            CustomSkillTestHarness.Assert(sawDeterministicSuccess && sawDeterministicFail,
                $"3E.6: Deterministic TallyOnSuccess/TallyOnFail failed (success={sawDeterministicSuccess}, fail={sawDeterministicFail})",
                ref passed, ref total, failures);

            // 3E.7: Locked StartHidden skill rolls against live level (45%) while suppressing tallies
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestHiddenSkill,
                DisplayName = "CSF SelfTest LockedRoll",
                GoverningStat = DFCareer.Stats.Intelligence,
                StartHidden = true,
                StartingValueMisc = 45
            });
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ROLL_SKILL_CHECK, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestHiddenSkill },
                { ModPayloadKeys.DIFFICULTY, 0 },
                { ModPayloadKeys.TALLY_ON_SUCCESS, (short)5 },
                { ModPayloadKeys.TALLY_ON_FAIL, (short)5 },
                { ModPayloadKeys.INCLUDE_STATS, true }
            }, out Dictionary<string, object> lockedRoll);
            int lockedChance = lockedRoll != null ? Convert.ToInt32(lockedRoll[ModPayloadKeys.CHANCE]) : -1;
            short lockedEff = lockedRoll != null ? Convert.ToInt16(lockedRoll[ModPayloadKeys.EFFECTIVE_SKILL]) : (short)-1;
            short lockedUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Uses;
            if (lockedChance != 45 || lockedEff != 45 || lockedUses != 0)
                Debug.LogWarning($"[3E.7-Diag] Locked skill RollSkillCheck mismatch: chance={lockedChance}/45, eff={lockedEff}/45, uses={lockedUses}/0.");
            CustomSkillTestHarness.Assert(lockedChance == 45 && lockedEff == 45 && lockedUses == 0,
                $"3E.7: Locked skill RollSkillCheck expected Chance=45% and Uses=0 (suppressed), got Chance={lockedChance}, Uses={lockedUses}",
                ref passed, ref total, failures);
        }
    }
}
