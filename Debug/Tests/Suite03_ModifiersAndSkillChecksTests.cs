using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;

namespace CustomSkillFramework
{
    internal static class Suite03_ModifiersAndSkillChecksTests
    {
        private const string NON_EXISTENT_SKILL = "CSF.NonExistent";
        private const string SOURCE_POTION = "CSF.SelfTest.Potion";
        private const string SOURCE_BLESSING = "CSF.SelfTest.Blessing";
        private const string SOURCE_DRAIN = "CSF.SelfTest.Drain";
        private const string SOURCE_TIMED_MOD = "CSF.SelfTest.TimedMod";
        private const string SOURCE_ROLL_BUFF = "CSF.SelfTest.RollBuff";

        internal static SuiteOutcome Run()

        {
            int passed = 0, total = 0;
            var failures = new List<string>();
            CustomSkillFrameworkMod.LogTrace("[Suite03] Starting exhaustive Modifiers & RollSkillCheck tests...");
            CustomSkillTestHarness.CleanupTestArtifacts();

            try
            {
                // -----------------------------------------------------------------
                // 3A. Validation Guards & Unregistered Skill Bounds
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite03][3A] Testing modifier validation guards and unregistered skill queries...");

                CustomSkillTestHarness.Assert(CustomSkillModifierSystem.GetLiveSkillLevel(NON_EXISTENT_SKILL) == 0,
                    "3A: GetLiveSkillLevel for unregistered skill expected 0", ref passed, ref total, failures);

                CustomSkillTestHarness.Assert(!CustomSkillModifierSystem.AddOrUpdateModifier(NON_EXISTENT_SKILL, "Src1", 10, 0),
                    "3A: AddOrUpdateModifier for unregistered skill should return false", ref passed, ref total, failures);

                CustomSkillTestHarness.Assert(!CustomSkillModifierSystem.AddOrUpdateModifier("", "Src1", 10, 0),
                    "3A: AddOrUpdateModifier for empty SkillId should return false", ref passed, ref total, failures);

                CustomSkillTestHarness.Assert(!CustomSkillModifierSystem.RemoveModifier(NON_EXISTENT_SKILL, "Src1"),
                    "3A: RemoveModifier for unregistered skill should return false", ref passed, ref total, failures);

                CustomSkillRegistry.Register(new CustomSkillDefinition
                {
                    SkillId = CustomSkillTestHarness.TestSkillA,
                    DisplayName = "CSF SelfTest Modifiers",
                    GoverningStat = DFCareer.Stats.Agility,
                    StartingValueMisc = 25
                });

                // Null / whitespace SourceId defaults to "GenericMod" and can be removed via null/whitespace
                bool genericAddOk = CustomSkillModifierSystem.AddOrUpdateModifier(CustomSkillTestHarness.TestSkillA, "   ", 8, 0);
                CustomSkillTestHarness.Assert(genericAddOk && CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA) == 33,
                    $"3A: Null/whitespace SourceId expected LiveSkillLevel=33 (25+8), got {CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA)}",
                    ref passed, ref total, failures);

                bool genericRemOk = CustomSkillModifierSystem.RemoveModifier(CustomSkillTestHarness.TestSkillA, null);
                CustomSkillTestHarness.Assert(genericRemOk && CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA) == 25,
                    "3A: RemoveModifier(null) did not clear default 'GenericMod'", ref passed, ref total, failures);

                // -----------------------------------------------------------------
                // 3B. Same-SourceId Replacement vs. Multi-SourceId Stacking & Amount=0 Removal
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite03][3B] Testing same-SourceId replacement, multi-SourceId stacking, Amount=0 removal, and ClearAll...");

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.MODIFY_SKILL, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                    { ModPayloadKeys.SOURCE_ID, SOURCE_POTION },
                    { ModPayloadKeys.AMOUNT, 10 }
                }, out bool mod1Ok);
                CustomSkillTestHarness.Assert(mod1Ok, "3B: ModifySkill ModMessage failed", ref passed, ref total, failures);

                // Updating the SAME SourceId replaces (+10 -> +15) instead of stacking (+10 + +15)
                CustomSkillModifierSystem.AddOrUpdateModifier(CustomSkillTestHarness.TestSkillA, SOURCE_POTION, 15, 0);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_LIVE_SKILL_LEVEL, CustomSkillTestHarness.TestSkillA, out short liveAfterReplace);
                CustomSkillTestHarness.Assert(liveAfterReplace == 40,
                    $"3B: Same SourceId update expected LiveSkillLevel=40 (25+15), got {liveAfterReplace}",
                    ref passed, ref total, failures);

                // Adding a DISTINCT SourceId stacks (+15 + +10 = +25 -> 50)
                CustomSkillModifierSystem.AddOrUpdateModifier(CustomSkillTestHarness.TestSkillA, SOURCE_BLESSING, 10, 0);
                CustomSkillTestHarness.Assert(CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA) == 50,
                    $"3B: Multi-SourceId stacking expected LiveSkillLevel=50 (25+15+10), got {CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA)}",
                    ref passed, ref total, failures);

                // Amount == 0 removes only that SourceId ("CSF.SelfTest.Potion"), leaving "CSF.SelfTest.Blessing" (+10 -> 35)
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.MODIFY_SKILL, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                    { ModPayloadKeys.SOURCE_ID, SOURCE_POTION },
                    { ModPayloadKeys.AMOUNT, 0 }
                }, out bool zeroRemoveOk);
                CustomSkillTestHarness.Assert(zeroRemoveOk && CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA) == 35,
                    $"3B: ModifySkill with Amount=0 expected LiveSkillLevel=35 (25+10), got {CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA)}",
                    ref passed, ref total, failures);

                // RemoveSkillModifier via object[] overload
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REMOVE_SKILL_MODIFIER, new object[] { CustomSkillTestHarness.TestSkillA, SOURCE_BLESSING }, out bool remObjOk);
                CustomSkillTestHarness.Assert(remObjOk && CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA) == 25,
                    "3B: RemoveSkillModifier object[] did not restore LiveSkillLevel=25", ref passed, ref total, failures);

                // ClearAll() wipes all modifiers across skills
                CustomSkillModifierSystem.AddOrUpdateModifier(CustomSkillTestHarness.TestSkillA, "CSF.SelfTest.ClearMe", 12, 0);
                CustomSkillModifierSystem.ClearAll();
                CustomSkillTestHarness.Assert(CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA) == 25,
                    "3B: ClearAll() did not clear active modifiers", ref passed, ref total, failures);

                // -----------------------------------------------------------------
                // 3C. Lower Floor (1) & Upper Ceiling (200) Clamping
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite03][3C] Testing LiveSkillLevel clamping boundaries (1..200)...");

                // Drain below 1 -> clamped to 1, BaseSkill stays 25
                CustomSkillModifierSystem.AddOrUpdateModifier(CustomSkillTestHarness.TestSkillA, SOURCE_DRAIN, -100, 0);
                CustomSkillTestHarness.Assert(CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA) == 1 &&
                    CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA) == 25,
                    $"3C: Drained LiveSkillLevel expected clamped to 1 (Base=25), got Live={CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA)}",
                    ref passed, ref total, failures);

                // Fortify above 200 -> clamped to 200, BaseSkill stays 25
                CustomSkillModifierSystem.AddOrUpdateModifier(CustomSkillTestHarness.TestSkillA, SOURCE_DRAIN, 500, 0);
                CustomSkillTestHarness.Assert(CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA) == 200 &&
                    CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA) == 25,
                    $"3C: Fortified LiveSkillLevel expected clamped to 200 (Base=25), got Live={CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA)}",
                    ref passed, ref total, failures);

                CustomSkillModifierSystem.RemoveModifier(CustomSkillTestHarness.TestSkillA, SOURCE_DRAIN);

                // -----------------------------------------------------------------
                // 3D. Timed Modifier Expiration & Duration Refresh
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite03][3D] Testing timed modifier expiration and duration refresh...");

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.MODIFY_SKILL, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                    { ModPayloadKeys.SOURCE_ID, SOURCE_TIMED_MOD },
                    { ModPayloadKeys.AMOUNT, 15 },
                    { ModPayloadKeys.DURATION_SECONDS, 5u }
                }, out bool timedOk);
                CustomSkillTestHarness.Assert(timedOk && CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA) == 40,
                    $"3D: Timed modifier expected LiveSkillLevel=40, got {CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA)}",
ref passed, ref total, failures);
                var worldNow = DaggerfallUnity.Instance?.WorldTime?.Now;
                if (worldNow != null)
                {
                    ulong origTimeSec = worldNow.ToSeconds();
                    try
                    {
                        // Advance 3s (still active at 3s < 5s)
                        worldNow.RaiseTime(3f);
                        CustomSkillTestHarness.Assert(CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA) == 40,
                        "3D: Timed modifier expired prematurely at 3s of 5s duration", ref passed, ref total, failures);
                        // Refresh same SourceId with +20 for 5 more seconds (expires at t=8s)
                        CustomSkillModifierSystem.AddOrUpdateModifier(CustomSkillTestHarness.TestSkillA, SOURCE_TIMED_MOD, 20, 5u);
                        worldNow.RaiseTime(3f); // now at t=6s (past original 5s, before refreshed 8s)
                        CustomSkillTestHarness.Assert(CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA) == 45,
                        $"3D: Refreshed timed modifier expected LiveSkillLevel=45 at t=6s, got {CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA)}",
                        ref passed, ref total, failures);
                        // Advance past refreshed expiration (t=9s > 8s)
                        worldNow.RaiseTime(3f);
                        CustomSkillTestHarness.Assert(CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA) == 25,
                        $"3D: Timed modifier expected expired back to 25 at t=9s, got {CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA)}",
                        ref passed, ref total, failures);
                    }
                    finally
                    {
                        worldNow.FromSeconds(origTimeSec);
                    }
                }
                CustomSkillModifierSystem.RemoveModifier(CustomSkillTestHarness.TestSkillA, SOURCE_TIMED_MOD);
                // -----------------------------------------------------------------
                // 3E. RollSkillCheck Vanilla Parity, Clamping (5%..95%), IncludeStats & Tallies
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite03][3E] Testing RollSkillCheck chance clamping (5%..95%), IncludeStats, tallies, and locked/unregistered skills...");
                // Unregistered SkillId returns Success=false, Chance=0, EffectiveSkill=0, BaseSkill=0
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ROLL_SKILL_CHECK, new Dictionary<string, object>
{
{ SkillDefinitionKeys.SKILL_ID, "CSF.Unregistered.Check" },
{ ModPayloadKeys.DIFFICULTY, 0 },
{ ModPayloadKeys.INCLUDE_STATS, true }
}, out Dictionary<string, object> unregRoll);
                CustomSkillTestHarness.Assert(unregRoll != null &&
                !(bool)unregRoll[ModPayloadKeys.SUCCESS] &&
                Convert.ToInt32(unregRoll[ModPayloadKeys.CHANCE]) == 0 &&
                Convert.ToInt32(unregRoll[ModPayloadKeys.EFFECTIVE_SKILL]) == 0 &&
                Convert.ToInt32(unregRoll[ModPayloadKeys.BASE_SKILL]) == 0,
                "3E: RollSkillCheck on unregistered skill expected Success=false and 0 stats", ref passed, ref total, failures);
                // Extreme positive Difficulty (+500) clamps Chance to minimum 5%
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ROLL_SKILL_CHECK, new Dictionary<string, object>
{
{ SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
{ ModPayloadKeys.DIFFICULTY, 500 },
{ ModPayloadKeys.TALLY_ON_SUCCESS, (short)0 },
{ ModPayloadKeys.TALLY_ON_FAIL, (short)0 },
{ ModPayloadKeys.INCLUDE_STATS, true }
}, out Dictionary<string, object> minChanceRoll);
                CustomSkillTestHarness.Assert(minChanceRoll != null && Convert.ToInt32(minChanceRoll[ModPayloadKeys.CHANCE]) == 5,
                $"3E: Difficulty=+500 expected Chance clamped to 5%, got {minChanceRoll?[ModPayloadKeys.CHANCE]}",
                ref passed, ref total, failures);
                // Extreme negative Difficulty (-500) clamps Chance to maximum 95%
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ROLL_SKILL_CHECK, new Dictionary<string, object>
{
{ SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
{ ModPayloadKeys.DIFFICULTY, -500 },
{ ModPayloadKeys.TALLY_ON_SUCCESS, (short)0 },
{ ModPayloadKeys.TALLY_ON_FAIL, (short)0 },
{ ModPayloadKeys.INCLUDE_STATS, true }
}, out Dictionary<string, object> maxChanceRoll);
                CustomSkillTestHarness.Assert(maxChanceRoll != null && Convert.ToInt32(maxChanceRoll[ModPayloadKeys.CHANCE]) == 95,
                $"3E: Difficulty=-500 expected Chance clamped to 95%, got {maxChanceRoll?[ModPayloadKeys.CHANCE]}",
                ref passed, ref total, failures);
                // TallyOnSuccess=0 and TallyOnFail=0 must leave Uses at 0
                CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 0,
                "3E: TallyOnSuccess=0 and TallyOnFail=0 should not add uses", ref passed, ref total, failures);
                // Fortified skill feeds into RollSkillCheck (Base=25 + Mod=25 -> EffectiveSkill=50, Difficulty=10 -> Chance=40%)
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
                CustomSkillTestHarness.Assert(fortifiedRoll != null &&
                fortifiedRoll.Count == 5 &&
                Convert.ToInt16(fortifiedRoll[ModPayloadKeys.BASE_SKILL]) == 25 &&
                Convert.ToInt16(fortifiedRoll[ModPayloadKeys.EFFECTIVE_SKILL]) == 50 &&
                chanceVal == 40 &&
                rollVal >= 1 && rollVal <= 100 &&
                rollSuccess == (rollVal <= chanceVal) &&
                usesAfterRoll == (rollSuccess ? 4 : 2),
                $"3E: Fortified RollSkillCheck mismatch (roll={rollVal}, chance={chanceVal}, success={rollSuccess}, uses={usesAfterRoll})",
                ref passed, ref total, failures);
                // IncludeStats = false returns ONLY "Success" (1 key)
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ROLL_SKILL_CHECK, new Dictionary<string, object>
{
{ SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
{ ModPayloadKeys.DIFFICULTY, 0 },
{ ModPayloadKeys.INCLUDE_STATS, false }
}, out Dictionary<string, object> leanRoll);
                CustomSkillTestHarness.Assert(leanRoll != null && leanRoll.Count == 1 && leanRoll.ContainsKey(ModPayloadKeys.SUCCESS),
                $"3E: IncludeStats=false expected dictionary with only 'Success' (1 key), got count={leanRoll?.Count ?? -1}",
                ref passed, ref total, failures);
                // Default omitted options (Difficulty=0, TallyOnSuccess=0, TallyOnFail=0, IncludeStats=true)
                CustomSkillModifierSystem.RemoveModifier(CustomSkillTestHarness.TestSkillA, SOURCE_ROLL_BUFF);
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ROLL_SKILL_CHECK, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA }
                }, out Dictionary<string, object> defaultRoll);
                CustomSkillTestHarness.Assert(defaultRoll != null &&
                    defaultRoll.Count == 5 &&
                    Convert.ToInt32(defaultRoll[ModPayloadKeys.CHANCE]) == 25 &&
                    Convert.ToInt16(defaultRoll[ModPayloadKeys.EFFECTIVE_SKILL]) == 25 &&
                    Convert.ToInt16(defaultRoll[ModPayloadKeys.BASE_SKILL]) == 25 &&
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 0,
                    $"3E: Default RollSkillCheck options mismatch (count={defaultRoll?.Count ?? -1}, chance={defaultRoll?[ModPayloadKeys.CHANCE]}, uses={CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses})",
                    ref passed, ref total, failures);

                // Deterministic TallyOnSuccess (+6) and TallyOnFail (+3) verification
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
                CustomSkillTestHarness.Assert(sawDeterministicSuccess && sawDeterministicFail,
                    $"3E: Deterministic TallyOnSuccess/TallyOnFail failed (success={sawDeterministicSuccess}, fail={sawDeterministicFail})",
                    ref passed, ref total, failures);

                // Locked StartHidden skill still rolls against its live skill level (not auto-fail) while suppressing tallies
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
                CustomSkillTestHarness.Assert(lockedRoll != null &&
                Convert.ToInt32(lockedRoll[ModPayloadKeys.CHANCE]) == 45 &&
                Convert.ToInt16(lockedRoll[ModPayloadKeys.EFFECTIVE_SKILL]) == 45 &&
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Uses == 0,
                $"3E: Locked skill RollSkillCheck expected Chance=45% and Uses=0 (suppressed), got Chance={lockedRoll?[ModPayloadKeys.CHANCE]}, Uses={CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Uses}",
                ref passed, ref total, failures);
            }
            catch (Exception ex)
            {
                CustomSkillTestHarness.RecordException("Suite03", ex, ref total, failures);
            }
            finally
            {
                CustomSkillTestHarness.CleanupTestArtifacts();
                CustomSkillFrameworkMod.LogTrace($"[Suite03] Completed ({passed}/{total} checks passed).");
            }
            return new SuiteOutcome { Name = "3. Modifiers & RollSkillCheck", Passed = passed, Total = total, Failures = failures };
        }
    }
}