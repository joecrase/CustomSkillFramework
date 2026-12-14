using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests temporary skill modifiers (buffs and drains) across Sections 3A through 3D:
    /// rejecting invalid skill IDs, defaulting blank source IDs to <c>"GenericMod"</c>, replacing
    /// same-source buffs while stacking distinct sources, clamping modified skill levels between
    /// 1 and 200, and expiring or refreshing timed buffs over in-game time.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Sections 3A-3D):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 3A.1    | Querying live level of an unknown skill    | Returns 0 safely without throwing                |
    /// | 3A.2    | Adding modifier to unknown or blank skill  | Returns false without modifying state            |
    /// | 3A.3    | Removing modifier from an unknown skill    | Returns false safely                             |
    /// | 3A.4    | Adding +8 buff with whitespace SourceId    | Defaults source to "GenericMod"; level 25 -> 33  |
    /// | 3A.5    | Removing modifier with null SourceId       | Clears default "GenericMod"; level returns to 25 |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 3B.1    | Sending ModifySkill +10 via mod message    | Mod message succeeds and applies buff            |
    /// | 3B.2    | Updating same SourceId ("Potion") to +15   | Replaces +10 with +15 (level 40, not 50)         |
    /// | 3B.3    | Adding a second SourceId ("Blessing" +10)  | Stacks distinct sources (25 + 15 + 10 = 50)      |
    /// | 3B.4    | Sending ModifySkill with Amount = 0        | Removes only "Potion", leaving "Blessing" (35)   |
    /// | 3B.5    | Removing "Blessing" via object[] message   | Removes buff and restores base level 25          |
    /// | 3B.6    | Calling ClearAll() on active modifiers     | Wipes all active buffs across skills (level 25)  |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 3C.1    | Applying a severe -100 drain modifier      | Live level clamps at 1 while base stays 25       |
    /// | 3C.2    | Applying a massive +500 fortify modifier   | Live level clamps at 200 while base stays 25     |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 3D.1    | Adding a +15 buff for 5 game seconds       | Live level becomes 40 immediately                |
    /// | 3D.2    | Advancing game clock by 3s (of 5s)         | Buff stays active at 40                          |
    /// | 3D.3    | Refreshing buff (+20, +5s) &amp; advancing +3s | Old 5s passes; refreshed buff stays active (45)  |
    /// | 3D.4    | Advancing game clock past 8s total (to 9s) | Buff expires and level returns to base 25        |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite03_SkillModifierTests
    {
        private const string NON_EXISTENT_SKILL = CustomSkillTestConstants.NON_EXISTENT_SKILL;
        private const string SOURCE_POTION = "CSF.SelfTest.Potion";
        private const string SOURCE_BLESSING = "CSF.SelfTest.Blessing";
        private const string SOURCE_DRAIN = "CSF.SelfTest.Drain";
        private const string SOURCE_TIMED_MOD = "CSF.SelfTest.TimedMod";

        /// <summary>
        /// Runs sections 3A through 3D sequentially, leaving <see cref="CustomSkillTestHarness.TestSkillA"/>
        /// registered at base level 25 for Section 3E.
        /// </summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            RunSection3A(ref passed, ref total, failures);
            RunSection3B(ref passed, ref total, failures);
            RunSection3C(ref passed, ref total, failures);
            RunSection3D(ref passed, ref total, failures);
        }

        /// <summary>
        /// Section 3A: Verifies validation guards for unknown/blank skills and default <c>"GenericMod"</c> behavior.
        /// </summary>
        private static void RunSection3A(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite03][3A] Testing modifier validation guards and unregistered skill queries...");

            // 3A.1: Unregistered skill live level query returns 0
            short unregLive = CustomSkillModifierSystem.GetLiveSkillLevel(NON_EXISTENT_SKILL);
            if (unregLive != 0)
                Debug.LogWarning($"[3A.1-Diag] GetLiveSkillLevel(NON_EXISTENT_SKILL) returned {unregLive} (expected 0).");
            CustomSkillTestHarness.Assert(unregLive == 0,
                "3A.1: GetLiveSkillLevel for unregistered skill expected 0", ref passed, ref total, failures);

            // 3A.2: Adding modifier to unregistered or empty skill returns false
            bool addUnregOk = CustomSkillModifierSystem.AddOrUpdateModifier(NON_EXISTENT_SKILL, "Src1", 10, 0);
            bool addEmptyOk = CustomSkillModifierSystem.AddOrUpdateModifier("", "Src1", 10, 0);
            if (addUnregOk || addEmptyOk)
                Debug.LogWarning($"[3A.2-Diag] Invalid AddOrUpdateModifier unexpectedly succeeded: unreg={addUnregOk}, empty={addEmptyOk}.");
            CustomSkillTestHarness.Assert(!addUnregOk,
                "3A.2: AddOrUpdateModifier for unregistered skill should return false", ref passed, ref total, failures);
            CustomSkillTestHarness.Assert(!addEmptyOk,
                "3A.2: AddOrUpdateModifier for empty SkillId should return false", ref passed, ref total, failures);

            // 3A.3: Removing modifier from unregistered skill returns false
            bool remUnregOk = CustomSkillModifierSystem.RemoveModifier(NON_EXISTENT_SKILL, "Src1");
            if (remUnregOk)
                Debug.LogWarning("[3A.3-Diag] RemoveModifier for unregistered skill unexpectedly returned true.");
            CustomSkillTestHarness.Assert(!remUnregOk,
                "3A.3: RemoveModifier for unregistered skill should return false", ref passed, ref total, failures);

            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillA,
                DisplayName = "CSF SelfTest Modifiers",
                GoverningStat = DFCareer.Stats.Agility,
                StartingValueMisc = 25
            });

            // 3A.4: Whitespace SourceId defaults to "GenericMod" (25 + 8 = 33)
            bool genericAddOk = CustomSkillModifierSystem.AddOrUpdateModifier(CustomSkillTestHarness.TestSkillA, "   ", 8, 0);
            short liveAfterGeneric = CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA);
            if (!genericAddOk || liveAfterGeneric != 33)
                Debug.LogWarning($"[3A.4-Diag] GenericMod add failed: ok={genericAddOk}, live={liveAfterGeneric}/33.");
            CustomSkillTestHarness.Assert(genericAddOk && liveAfterGeneric == 33,
                $"3A.4: Null/whitespace SourceId expected LiveSkillLevel=33 (25+8), got {liveAfterGeneric}",
                ref passed, ref total, failures);

            // 3A.5: RemoveModifier(null) removes default "GenericMod" (returns to 25)
            bool genericRemOk = CustomSkillModifierSystem.RemoveModifier(CustomSkillTestHarness.TestSkillA, null);
            short liveAfterGenericRem = CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA);
            if (!genericRemOk || liveAfterGenericRem != 25)
                Debug.LogWarning($"[3A.5-Diag] GenericMod remove failed: ok={genericRemOk}, live={liveAfterGenericRem}/25.");
            CustomSkillTestHarness.Assert(genericRemOk && liveAfterGenericRem == 25,
                "3A.5: RemoveModifier(null) did not clear default 'GenericMod'", ref passed, ref total, failures);
        }
        /// <summary>
        /// Section 3B: Verifies same-source modifier replacement, multi-source stacking,
        /// <c>Amount = 0</c> removal, <c>RemoveSkillModifier</c>, and <c>ClearAll()</c>.
        /// </summary>
        private static void RunSection3B(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite03][3B] Testing same-SourceId replacement, multi-SourceId stacking, Amount=0 removal, and ClearAll...");

            // 3B.1: ModifySkill ModMessage (+10)
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.MODIFY_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                { ModPayloadKeys.SOURCE_ID, SOURCE_POTION },
                { ModPayloadKeys.AMOUNT, 10 }
            }, out bool mod1Ok);
            if (!mod1Ok)
                Debug.LogWarning("[3B.1-Diag] ModifySkill ModMessage (+10) failed.");
            CustomSkillTestHarness.Assert(mod1Ok, "3B.1: ModifySkill ModMessage failed", ref passed, ref total, failures);

            // 3B.2: Updating same SourceId replaces (+10 -> +15 => 40, not 50)
            CustomSkillModifierSystem.AddOrUpdateModifier(CustomSkillTestHarness.TestSkillA, SOURCE_POTION, 15, 0);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_LIVE_SKILL_LEVEL, CustomSkillTestHarness.TestSkillA, out short liveAfterReplace);
            if (liveAfterReplace != 40)
                Debug.LogWarning($"[3B.2-Diag] Same SourceId replacement yielded {liveAfterReplace} (expected 40).");
            CustomSkillTestHarness.Assert(liveAfterReplace == 40,
                $"3B.2: Same SourceId update expected LiveSkillLevel=40 (25+15), got {liveAfterReplace}",
                ref passed, ref total, failures);

            // 3B.3: Adding a distinct SourceId stacks (+15 + +10 = +25 => 50)
            CustomSkillModifierSystem.AddOrUpdateModifier(CustomSkillTestHarness.TestSkillA, SOURCE_BLESSING, 10, 0);
            short liveAfterStack = CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA);
            if (liveAfterStack != 50)
                Debug.LogWarning($"[3B.3-Diag] Multi-SourceId stacking yielded {liveAfterStack} (expected 50).");
            CustomSkillTestHarness.Assert(liveAfterStack == 50,
                $"3B.3: Multi-SourceId stacking expected LiveSkillLevel=50 (25+15+10), got {liveAfterStack}",
                ref passed, ref total, failures);

            // 3B.4: Amount == 0 removes only SOURCE_POTION, leaving SOURCE_BLESSING (+10 => 35)
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.MODIFY_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                { ModPayloadKeys.SOURCE_ID, SOURCE_POTION },
                { ModPayloadKeys.AMOUNT, 0 }
            }, out bool zeroRemoveOk);
            short liveAfterZeroRem = CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA);
            if (!zeroRemoveOk || liveAfterZeroRem != 35)
                Debug.LogWarning($"[3B.4-Diag] Amount=0 removal mismatch: ok={zeroRemoveOk}, live={liveAfterZeroRem}/35.");
            CustomSkillTestHarness.Assert(zeroRemoveOk && liveAfterZeroRem == 35,
                $"3B.4: ModifySkill with Amount=0 expected LiveSkillLevel=35 (25+10), got {liveAfterZeroRem}",
                ref passed, ref total, failures);

            // 3B.5: RemoveSkillModifier object[] overload restores base level 25
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REMOVE_SKILL_MODIFIER, new object[] { CustomSkillTestHarness.TestSkillA, SOURCE_BLESSING }, out bool remObjOk);
            short liveAfterRemObj = CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA);
            if (!remObjOk || liveAfterRemObj != 25)
                Debug.LogWarning($"[3B.5-Diag] RemoveSkillModifier object[] mismatch: ok={remObjOk}, live={liveAfterRemObj}/25.");
            CustomSkillTestHarness.Assert(remObjOk && liveAfterRemObj == 25,
                "3B.5: RemoveSkillModifier object[] did not restore LiveSkillLevel=25", ref passed, ref total, failures);

            // 3B.6: ClearAll() wipes all active modifiers
            CustomSkillModifierSystem.AddOrUpdateModifier(CustomSkillTestHarness.TestSkillA, "CSF.SelfTest.ClearMe", 12, 0);
            CustomSkillModifierSystem.ClearAll();
            short liveAfterClear = CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA);
            if (liveAfterClear != 25)
                Debug.LogWarning($"[3B.6-Diag] ClearAll() left LiveSkillLevel={liveAfterClear} (expected 25).");
            CustomSkillTestHarness.Assert(liveAfterClear == 25,
                "3B.6: ClearAll() did not clear active modifiers", ref passed, ref total, failures);
        }

        /// <summary>
        /// Section 3C: Verifies lower floor (<c>1</c>) and upper ceiling (<c>200</c>) clamping without mutating base skill.
        /// </summary>
        private static void RunSection3C(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite03][3C] Testing LiveSkillLevel clamping boundaries (1..200)...");

            // 3C.1: Drain below 1 -> clamped to 1, BaseSkill stays 25
            CustomSkillModifierSystem.AddOrUpdateModifier(CustomSkillTestHarness.TestSkillA, SOURCE_DRAIN, -100, 0);
            short drainedLive = CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA);
            short drainedBase = CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA);
            if (drainedLive != 1 || drainedBase != 25)
                Debug.LogWarning($"[3C.1-Diag] Drain clamp mismatch: live={drainedLive}/1, base={drainedBase}/25.");
            CustomSkillTestHarness.Assert(drainedLive == 1 && drainedBase == 25,
                $"3C.1: Drained LiveSkillLevel expected clamped to 1 (Base=25), got Live={drainedLive}",
                ref passed, ref total, failures);

            // 3C.2: Fortify above 200 -> clamped to 200, BaseSkill stays 25
            CustomSkillModifierSystem.AddOrUpdateModifier(CustomSkillTestHarness.TestSkillA, SOURCE_DRAIN, 500, 0);
            short fortifiedLive = CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA);
            short fortifiedBase = CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA);
            if (fortifiedLive != 200 || fortifiedBase != 25)
                Debug.LogWarning($"[3C.2-Diag] Fortify clamp mismatch: live={fortifiedLive}/200, base={fortifiedBase}/25.");
            CustomSkillTestHarness.Assert(fortifiedLive == 200 && fortifiedBase == 25,
                $"3C.2: Fortified LiveSkillLevel expected clamped to 200 (Base=25), got Live={fortifiedLive}",
                ref passed, ref total, failures);

            CustomSkillModifierSystem.RemoveModifier(CustomSkillTestHarness.TestSkillA, SOURCE_DRAIN);
        }

        /// <summary>
        /// Section 3D: Verifies timed modifier expiration and duration refresh across in-game clock advances.
        /// </summary>
        private static void RunSection3D(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite03][3D] Testing timed modifier expiration and duration refresh...");

            // 3D.1: Add +15 timed buff for 5 seconds -> LiveSkillLevel=40
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.MODIFY_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                { ModPayloadKeys.SOURCE_ID, SOURCE_TIMED_MOD },
                { ModPayloadKeys.AMOUNT, 15 },
                { ModPayloadKeys.DURATION_SECONDS, 5u }
            }, out bool timedOk);
            short liveAtStart = CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA);
            if (!timedOk || liveAtStart != 40)
                Debug.LogWarning($"[3D.1-Diag] Timed modifier start mismatch: ok={timedOk}, live={liveAtStart}/40.");
            CustomSkillTestHarness.Assert(timedOk && liveAtStart == 40,
                $"3D.1: Timed modifier expected LiveSkillLevel=40, got {liveAtStart}",
                ref passed, ref total, failures);

            var worldNow = DaggerfallUnity.Instance?.WorldTime?.Now;
            if (worldNow != null)
            {
                ulong origTimeSec = worldNow.ToSeconds();
                try
                {
                    // 3D.2: Advance 3s (still active at 3s < 5s)
                    worldNow.RaiseTime(3f);
                    short liveAt3s = CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA);
                    if (liveAt3s != 40)
                        Debug.LogWarning($"[3D.2-Diag] Timed modifier expired early at 3s: live={liveAt3s}/40.");
                    CustomSkillTestHarness.Assert(liveAt3s == 40,
                        "3D.2: Timed modifier expired prematurely at 3s of 5s duration", ref passed, ref total, failures);

                    // 3D.3: Refresh same SourceId with +20 for 5 more seconds (expires at t=8s), then advance to t=6s
                    CustomSkillModifierSystem.AddOrUpdateModifier(CustomSkillTestHarness.TestSkillA, SOURCE_TIMED_MOD, 20, 5u);
                    worldNow.RaiseTime(3f);
                    short liveAt6s = CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA);
                    if (liveAt6s != 45)
                        Debug.LogWarning($"[3D.3-Diag] Refreshed timed modifier mismatch at t=6s: live={liveAt6s}/45.");
                    CustomSkillTestHarness.Assert(liveAt6s == 45,
                        $"3D.3: Refreshed timed modifier expected LiveSkillLevel=45 at t=6s, got {liveAt6s}",
                        ref passed, ref total, failures);
                    // 3D.4: Advance past refreshed expiration (t=9s > 8s) -> returns to 25
                    worldNow.RaiseTime(3f);
                    short liveAt9s = CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA);
                    if (liveAt9s != 25)
                        Debug.LogWarning($"[3D.4-Diag] Timed modifier did not expire at t=9s: live={liveAt9s}/25.");
                    CustomSkillTestHarness.Assert(liveAt9s == 25,
                    $"3D.4: Timed modifier expected expired back to 25 at t=9s, got {liveAt9s}",
                    ref passed, ref total, failures);
                }
                finally
                {
                    worldNow.FromSeconds(origTimeSec);
                }
            }
            CustomSkillModifierSystem.RemoveModifier(CustomSkillTestHarness.TestSkillA, SOURCE_TIMED_MOD);
        }
    }
}