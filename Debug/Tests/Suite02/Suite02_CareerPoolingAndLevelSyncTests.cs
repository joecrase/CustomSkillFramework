using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests how custom skills count toward character level-ups (Section 2F): verifying which
    /// tiers contribute to character level, pooling the highest 3 Primary, 2 Major, and 1 Minor
    /// skills across custom and vanilla pools, incrementing level-up sums by +1 per skill gain,
    /// and reconciling baseline sums when a new skill is registered mid-save.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Section 2F):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 2F.1    | Checking which skill tiers count to level  | Primary, Major, Minor count; Misc is ignored     |
    /// | 2F.2    | Pooling 4 Primary skills (80, 70, 60, 50)  | Takes top 3 (210) + Major(20) + Minor(10) = 240  |
    /// | 2F.3    | Pooling 3 Major, 2 Minor, and a Misc skill | Takes top 2 Major (90) + top 1 Minor (25) = 145  |
    /// | 2F.4    | Leveling up a Major skill by +1            | Current level-up sum rises +1; starting sum stays|
    /// | 2F.5    | Leveling up a Minor skill (25 -> 26)       | Minor skill advances +1 and resets uses to 0     |
    /// | 2F.6    | Registering a new Primary skill mid-save   | Starting level-up sum shifts up to match delta   |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite02_CareerPoolingAndLevelSyncTests
    {
        internal const string TestSkillC = CustomSkillTestConstants.TEST_SKILL_C;
        internal const string TestSkillD = CustomSkillTestConstants.TEST_SKILL_D;
        internal const string TestMidSavePrim = CustomSkillTestConstants.TEST_MID_SAVE_PRIM;


        /// <summary>
        /// Runs section 2F on an isolated <see cref="PlayerEntity"/> while temporarily masking external mod skills.
        /// </summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite02][2F] Testing 6-skill career pooling and level-up sum sync...");

            // 2F.1: Verify which skill tiers count toward character level-up (table-driven)
            TierLevelCountCase[] tierFlagCases = Suite02_AdvancementTables.TierLevelCountCases;
            var failedTierFlags = new List<string>();
            for (int i = 0; i != tierFlagCases.Length; i++)
            {
                TierLevelCountCase tc = tierFlagCases[i];
                bool actualCounts = SkillAdvancementFormulas.CountsTowardCharacterLevel(tc.Tier);
                if (actualCounts != tc.ExpectedCountsTowardLevel)
                    failedTierFlags.Add($"{tc.Tier}={actualCounts}/{tc.ExpectedCountsTowardLevel}");
            }
            if (failedTierFlags.Count != 0)
                Debug.LogWarning($"[2F.1-Diag] CountsTowardCharacterLevel mismatches: [{string.Join(", ", failedTierFlags)}]");
            CustomSkillTestHarness.Assert(failedTierFlags.Count == 0,
                $"2F.1: CountsTowardCharacterLevel tier flags incorrect: [{string.Join(", ", failedTierFlags)}]", ref passed, ref total, failures);

            // Temporarily set non-test custom skills to Misc so external mods do not skew pooling sums
            var savedExternalTiers = new Dictionary<string, CustomSkillTier>(StringComparer.OrdinalIgnoreCase);
            foreach (var kvp in CustomSkillRegistry.ActiveStates)
            {
                if (!kvp.Key.StartsWith("CSF.SelfTest.", StringComparison.OrdinalIgnoreCase) && kvp.Value != null)
                {
                    savedExternalTiers[kvp.Key] = kvp.Value.Tier;
                    kvp.Value.Tier = CustomSkillTier.Miscellaneous;
                }
            }
            CharacterCreationStaging.SetPlaceholderCareerSkills(null);

            try
            {
                PlayerEntity isoPlayer = CreateIsolatedPoolingPlayer();
                RunPoolingAndSyncAssertions(isoPlayer, ref passed, ref total, failures);
            }
            finally
            {
                foreach (var kvp in savedExternalTiers)
                {
                    if (CustomSkillRegistry.ActiveStates.TryGetValue(kvp.Key, out CustomSkillState extState))
                        extState.Tier = kvp.Value;
                }
            }
        }

        /// <summary>
        /// Creates a self-contained <see cref="PlayerEntity"/> with all vanilla skills initialized to 10.
        /// </summary>
        private static PlayerEntity CreateIsolatedPoolingPlayer()
        {
            var isoPlayer = new PlayerEntity(null);
            isoPlayer.Level = 1;
            isoPlayer.Reflexes = PlayerReflexes.Average;
            isoPlayer.Stats.SetDefaults();
            isoPlayer.Career = new DFCareer
            {
                AdvancementMultiplier = 1.0f,
                PrimarySkill1 = DFCareer.Skills.LongBlade,
                PrimarySkill2 = DFCareer.Skills.ShortBlade,
                PrimarySkill3 = DFCareer.Skills.CriticalStrike,
                MajorSkill1 = DFCareer.Skills.Dodging,
                MajorSkill2 = DFCareer.Skills.Stealth,
                MajorSkill3 = DFCareer.Skills.Archery,
                MinorSkill1 = DFCareer.Skills.Swimming,
                MinorSkill2 = DFCareer.Skills.Climbing,
                MinorSkill3 = DFCareer.Skills.Running,
                MinorSkill4 = DFCareer.Skills.Jumping,
                MinorSkill5 = DFCareer.Skills.Medical,
                MinorSkill6 = DFCareer.Skills.Etiquette
            };
            for (int i = 0; i < DaggerfallSkills.Count; i++)
                isoPlayer.Skills.SetPermanentSkillValue(i, 10);
            return isoPlayer;
        }
        /// <summary>
        /// Executes assertions 2F.2 through 2F.6 on <paramref name="isoPlayer"/>.
        /// </summary>
        private static void RunPoolingAndSyncAssertions(PlayerEntity isoPlayer, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillRegistry.Register(new CustomSkillDefinition { SkillId = TestSkillC, DisplayName = "CSF SelfTest PoolC", GoverningStat = DFCareer.Stats.Speed });
            CustomSkillRegistry.Register(new CustomSkillDefinition { SkillId = TestSkillD, DisplayName = "CSF SelfTest PoolD", GoverningStat = DFCareer.Stats.Luck });

            // 2F.2: 4 Primary skills (80, 70, 60, 50) -> Top 3 = 210 + vanilla Major(20) + vanilla Minor(10) = 240
            CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillA, CustomSkillTier.Primary);
            CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillB, CustomSkillTier.Primary);
            CustomSkillRegistry.SetSkillTier(TestSkillC, CustomSkillTier.Primary);
            CustomSkillRegistry.SetSkillTier(TestSkillD, CustomSkillTier.Primary);
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 80;
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillB].Level = 70;
            CustomSkillRegistry.ActiveStates[TestSkillC].Level = 60;
            CustomSkillRegistry.ActiveStates[TestSkillD].Level = 50;

            int pooledPrimarySum = SkillAdvancementFormulas.ComputeCombinedLevelUpSkillSum(isoPlayer);
            if (pooledPrimarySum != 240)
                Debug.LogWarning($"[2F.2-Diag] Primary pooling expected sum=240, got {pooledPrimarySum}.");
            CustomSkillTestHarness.Assert(pooledPrimarySum == 240,
                $"2F.2: Pooling 4 Primary skills (80,70,60,50) + Major(10,10) + Minor(10) expected sum=240, got {pooledPrimarySum}",
                ref passed, ref total, failures);

            // 2F.3: 3 Major (50, 40, 30) + 2 Minor (25, 15) + Misc (99 ignored) + vanilla Primary(30) = 145
            CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillA, CustomSkillTier.Major);
            CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillB, CustomSkillTier.Major);
            CustomSkillRegistry.SetSkillTier(TestSkillC, CustomSkillTier.Major);
            CustomSkillRegistry.SetSkillTier(TestSkillD, CustomSkillTier.Minor);
            CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestHiddenSkill, CustomSkillTier.Minor);
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 50;
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillB].Level = 40;
            CustomSkillRegistry.ActiveStates[TestSkillC].Level = 30;
            CustomSkillRegistry.ActiveStates[TestSkillD].Level = 25;
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Level = 15;

            int pooledMajorMinorSum = SkillAdvancementFormulas.ComputeCombinedLevelUpSkillSum(isoPlayer);
            if (pooledMajorMinorSum != 145)
                Debug.LogWarning($"[2F.3-Diag] Major/Minor pooling expected sum=145, got {pooledMajorMinorSum}.");
            CustomSkillTestHarness.Assert(pooledMajorMinorSum == 145,
                $"2F.3: Pooling Major(50,40,30) + Minor(25,15) + vanilla Primary(10,10,10) expected sum=145, got {pooledMajorMinorSum}",
                ref passed, ref total, failures);

            // 2F.4: Normal skill-up increments CurrentLevelUpSkillSum by +1 while StartingLevelUpSkillSum stays unchanged
            SkillAdvancementFormulas.SyncPlayerLevelUpSkillSum(isoPlayer);
            (int baseCur, int baseStart) = SkillAdvancementFormulas.GetLevelUpSkillSums(isoPlayer);
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = short.MaxValue;
            CustomSkillAdvancementSystem.EvaluateAllSkills(isoPlayer);

            (int postCur, int postStart) = SkillAdvancementFormulas.GetLevelUpSkillSums(isoPlayer);
            if (postCur != baseCur + 1 || postStart != baseStart)
                Debug.LogWarning($"[2F.4-Diag] Level-up sum sync mismatch: cur={baseCur}->{postCur}, start={baseStart}->{postStart}.");
            CustomSkillTestHarness.Assert(postCur == baseCur + 1 && postStart == baseStart,
                $"2F.4: Normal skill-up expected CurrentSum {baseCur}->{baseCur + 1} and StartingSum unchanged ({baseStart}), got cur={postCur}, start={postStart}",
                ref passed, ref total, failures);

            // 2F.5: Minor tier advances normally (25 -> 26) and resets Uses to 0
            CustomSkillRegistry.ActiveStates[TestSkillD].Uses = short.MaxValue;
            CustomSkillAdvancementSystem.EvaluateAllSkills(isoPlayer);
            short minorLvl = CustomSkillRegistry.ActiveStates[TestSkillD].Level;
            short minorUses = CustomSkillRegistry.ActiveStates[TestSkillD].Uses;
            if (minorLvl != 26 || minorUses != 0)
                Debug.LogWarning($"[2F.5-Diag] Minor skill advancement yielded level={minorLvl}/26, uses={minorUses}/0.");
            CustomSkillTestHarness.Assert(minorLvl == 26 && minorUses == 0,
                $"2F.5: Minor skill expected to advance 25->26, got {minorLvl}",
                ref passed, ref total, failures);

            // 2F.6: Mid-save skill registration reconciles StartingLevelUpSkillSum so unearned character levels are not granted
            (int preRegCur, int preRegStart) = SkillAdvancementFormulas.GetLevelUpSkillSums(isoPlayer);
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = TestMidSavePrim,
                DisplayName = "CSF SelfTest MidSavePrim",
                GoverningStat = DFCareer.Stats.Intelligence,
                StartingValuePrimary = 90
            });
            try
            {
                CustomSkillRegistry.SetSkillTier(TestMidSavePrim, CustomSkillTier.Primary);
                SkillAdvancementFormulas.SyncPlayerLevelUpSkillSum(isoPlayer, isSkillAdvancement: false);
                (int postRegCur, int postRegStart) = SkillAdvancementFormulas.GetLevelUpSkillSums(isoPlayer);
                int regDelta = postRegCur - preRegCur;
                if (regDelta <= 0 || postRegStart != preRegStart + regDelta)
                    Debug.LogWarning($"[2F.6-Diag] Mid-save registration delta={regDelta}, start={preRegStart}->{postRegStart}.");
                CustomSkillTestHarness.Assert(regDelta > 0 && postRegStart == preRegStart + regDelta,
                    $"2F.6: Mid-save skill registration expected StartingSum to shift by +{regDelta} ({preRegStart}->{preRegStart + regDelta}), got {postRegStart}",
                    ref passed, ref total, failures);
            }
            finally
            {
                CustomSkillRegistry.Unregister(TestMidSavePrim);
                SkillAdvancementFormulas.SyncPlayerLevelUpSkillSum(isoPlayer, isSkillAdvancement: false);
            }
        }
    }
}
