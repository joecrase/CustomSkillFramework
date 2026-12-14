using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    internal static class Suite02_AdvancementAndLevelSyncTests
    {
        private const string TEST_SKILL_C = "CSF.SelfTest.SkillC";
        private const string TEST_SKILL_D = "CSF.SelfTest.SkillD";
        private const string TEST_MID_SAVE_PRIM = "CSF.SelfTest.MidSavePrim";
        private const string TEST_MATRIX_SKILL = "CSF.SelfTest.MatrixSkill";

        internal static SuiteOutcome Run()
        {
            int passed = 0, total = 0;
            var failures = new List<string>();
            CustomSkillFrameworkMod.LogTrace("[Suite02] Starting exhaustive Advancement Math, Mastery Cap & Level Sync tests...");
            CleanupLocalTestSkills();

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            bool wasReadyToLevel = player != null && player.ReadyToLevelUp;
            List<DFCareer.Skills> origPlaceholders = CharacterCreationStaging.ExportPlaceholderCareerSkills();
            (int origCurSum, int origStartSum) = player != null
                ? SkillAdvancementFormulas.GetLevelUpSkillSums(player)
                : (0, 0);
            PlayerReflexes origReflexes = player != null ? player.Reflexes : PlayerReflexes.Average;
            short[] origVanillaSkills = new short[DaggerfallSkills.Count];


            if (player?.Skills != null)
            {
                for (int i = 0; i < DaggerfallSkills.Count; i++)
                    origVanillaSkills[i] = player.Skills.GetPermanentSkillValue(i);
            }

            try
            {
                // -----------------------------------------------------------------
                // 2A. AdvancementMultiplier Validation Guard (0, Negative -> 1.0f)
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite02][2A] Testing AdvancementMultiplier <= 0 validation fallback...");

                var zeroMultDef = new CustomSkillDefinition
                {
                    SkillId = CustomSkillTestHarness.TestSkillA,
                    DisplayName = "CSF SelfTest ZeroMult",
                    GoverningStat = DFCareer.Stats.Agility,
                    AdvancementMultiplier = 0f,
                    StartingValuePrimary = 30
                };
                CustomSkillRegistry.Register(zeroMultDef);
                CustomSkillTestHarness.Assert(Mathf.Approximately(CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillA].AdvancementMultiplier, 1.0f),
                    $"2A: AdvancementMultiplier=0f expected defaulted to 1.0f, got {CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillA].AdvancementMultiplier}",
                    ref passed, ref total, failures);

                var negMultDef = new CustomSkillDefinition
                {
                    SkillId = CustomSkillTestHarness.TestSkillB,
                    DisplayName = "CSF SelfTest NegMult",
                    GoverningStat = DFCareer.Stats.Intelligence,
                    AdvancementMultiplier = -2.5f,
                    StartingValueMajor = 20
                };
                CustomSkillRegistry.Register(negMultDef);
                CustomSkillTestHarness.Assert(Mathf.Approximately(CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillB].AdvancementMultiplier, 1.0f),
                    $"2A: AdvancementMultiplier=-2.5f expected defaulted to 1.0f, got {CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillB].AdvancementMultiplier}",
                    ref passed, ref total, failures);

                // -----------------------------------------------------------------
                // 2B. Vanilla Formula Parity & All 5 PlayerReflexes Scaling Modes
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite02][2B] Testing vanilla advancement formula parity and all 5 PlayerReflexes tiers...");

                CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillA, CustomSkillTier.Primary);
                CustomSkillState stateA = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA];

                if (player != null)
                {
                    // Exact parity with FormulaHelper.CalculateSkillUsesForAdvancement for whole multiplier
                    int expectedVanilla = FormulaHelper.CalculateSkillUsesForAdvancement(
                        stateA.Level, 1, player.Career.AdvancementMultiplier, player.Level);
                    int actualNeeded = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(zeroMultDef, stateA, player);
                    if (!CustomSkillPenwickCompat.IsGoverningAttributesActive)
                    {
                        CustomSkillTestHarness.Assert(actualNeeded == expectedVanilla,
                            $"2B: GetTalliesNeededForAdvancement ({actualNeeded}) did not match vanilla FormulaHelper ({expectedVanilla})",
                            ref passed, ref total, failures);
                    }
                    else
                    {
                        CustomSkillTestHarness.Assert(actualNeeded >= 1,
                            $"2B: Penwick-active GetTalliesNeededForAdvancement returned invalid {actualNeeded}",
                            ref passed, ref total, failures);
                    }

                    // Higher AdvancementMultiplier (2.5f) should require proportionally more tallies than 1.0f
                    zeroMultDef.AdvancementMultiplier = 2.5f;
                    int scaledNeeded = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(zeroMultDef, stateA, player);
                    CustomSkillTestHarness.Assert(scaledNeeded >= actualNeeded,
                        $"2B: AdvancementMultiplier=2.5f ({scaledNeeded}) should be >= 1.0f ({actualNeeded})",
                        ref passed, ref total, failures);
                    zeroMultDef.AdvancementMultiplier = 1.0f;

                    // Test all 5 PlayerReflexes values + 0 / negative rawUses
                    CustomSkillTestHarness.Assert(SkillAdvancementFormulas.GetEffectiveSkillUses(0, player) == 0 &&
                        SkillAdvancementFormulas.GetEffectiveSkillUses(-15, player) == 0,
                        "2B: GetEffectiveSkillUses with <= 0 rawUses must return 0", ref passed, ref total, failures);

                    PlayerReflexes[] allReflexes = new[]
                    {
                        PlayerReflexes.VeryHigh,
                        PlayerReflexes.High,
                        PlayerReflexes.Average,
                        PlayerReflexes.Low,
                        PlayerReflexes.VeryLow
                    };

                    for (int i = 0; i < allReflexes.Length; i++)
                    {
                        player.Reflexes = allReflexes[i];
                        int expectedEff = (100 * (0x10000 - (((int)allReflexes[i] - 2) << 13))) >> 16;
                        int actualEff = SkillAdvancementFormulas.GetEffectiveSkillUses(100, player);
                        CustomSkillTestHarness.Assert(actualEff == expectedEff,
                            $"2B: Reflexes.{allReflexes[i]} expected {expectedEff} effective uses from 100 raw, got {actualEff}",
                            ref passed, ref total, failures);
                    }
                    player.Reflexes = PlayerReflexes.Average;
                }

                // -----------------------------------------------------------------
                // 2C. Threshold Boundaries (needed - 1, exact needed, excess uses)
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite02][2C] Testing advancement threshold boundaries (needed-1, exact needed, excess uses)...");

                if (player != null)
                {
                    player.Reflexes = PlayerReflexes.Average;
                    stateA.Level = 30;
                    int neededAt30 = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(zeroMultDef, stateA, player);

                    // Zero uses -> MUST NOT advance
                    stateA.Uses = 0;
                    CustomSkillAdvancementSystem.EvaluateAllSkills(player);
                    CustomSkillTestHarness.Assert(stateA.Level == 30 && stateA.Uses == 0,
                        $"2C: Uses=0 should NOT advance skill (got level {stateA.Level})",
                        ref passed, ref total, failures);

                    // 1 short of threshold -> MUST NOT advance
                    if (neededAt30 > 1)
                    {
                        stateA.Uses = (short)(neededAt30 - 1);
                        CustomSkillAdvancementSystem.EvaluateAllSkills(player);
                        CustomSkillTestHarness.Assert(stateA.Level == 30 && stateA.Uses == neededAt30 - 1,
                            $"2C: Uses={neededAt30 - 1} (needed={neededAt30}) should NOT advance skill (got level {stateA.Level})",
                            ref passed, ref total, failures);
                    }


                    // Exact threshold -> MUST advance by +1 and reset Uses to 0
                    stateA.Uses = (short)neededAt30;
                    CustomSkillAdvancementSystem.EvaluateAllSkills(player);
                    CustomSkillTestHarness.Assert(stateA.Level == 31 && stateA.Uses == 0,
                        $"2C: Exact Uses={neededAt30} expected level 31 & Uses=0, got level {stateA.Level} & Uses={stateA.Uses}",
                        ref passed, ref total, failures);

                    // Excess uses (needed + 50) -> MUST still advance by ONLY +1 and discard remainder (Uses=0)
                    int neededAt31 = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(zeroMultDef, stateA, player);
                    stateA.Uses = (short)Mathf.Min(short.MaxValue, neededAt31 + 50);
                    CustomSkillAdvancementSystem.EvaluateAllSkills(player);
                    CustomSkillTestHarness.Assert(stateA.Level == 32 && stateA.Uses == 0,
                        $"2C: Excess uses expected +1 level (32) and remainder reset to 0, got level {stateA.Level} & Uses={stateA.Uses}",
                        ref passed, ref total, failures);
                }

                // -----------------------------------------------------------------
                // 2D. Locked Hidden Skill Advancement Suppression
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite02][2D] Testing locked skill advancement suppression...");
                if (player != null)
                {
                    CustomSkillRegistry.Register(new CustomSkillDefinition
                    {
                        SkillId = CustomSkillTestHarness.TestHiddenSkill,
                        DisplayName = "CSF SelfTest LockedAdv",
                        GoverningStat = DFCareer.Stats.Willpower,
                        StartHidden = true,
                        StartingValueMisc = 10,
                        UnlockMessage = string.Empty
                    });
                    CustomSkillState hiddenState = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill];
                    hiddenState.Uses = short.MaxValue;
                    CustomSkillAdvancementSystem.EvaluateAllSkills(player);
                    CustomSkillTestHarness.Assert(hiddenState.Level == 10,
                    $"2D: Locked skill with Uses={short.MaxValue} must NOT advance (got level {hiddenState.Level})",
                    ref passed, ref total, failures);
                    // Unlocking resets stale pre-unlock uses to 0; adding uses afterward advances normally
                    SkillUnlockManager.UnlockSkill(CustomSkillTestHarness.TestHiddenSkill, false);
                    CustomSkillTestHarness.Assert(hiddenState.Uses == 0,
                        $"2D: UnlockSkill should reset pre-unlock Uses to 0 (got {hiddenState.Uses})",
                        ref passed, ref total, failures);

                    hiddenState.Uses = short.MaxValue;
                    CustomSkillAdvancementSystem.EvaluateAllSkills(player);
                    CustomSkillTestHarness.Assert(hiddenState.Level == 11 && hiddenState.Uses == 0,
                        $"2D: Unlocked skill expected level 11 & Uses=0, got level {hiddenState.Level} & Uses={hiddenState.Uses}",
                        ref passed, ref total, failures);

                }
                // -----------------------------------------------------------------
                // 2E. Vanilla 95 / 100 Mastery Cap Mechanics
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite02][2E] Testing vanilla 95 / 100 Mastery cap mechanics...");
                if (player != null)
                {
                    // Ensure no vanilla Primary skill is currently at 100 during this test
                    List<DFCareer.Skills> vanillaPrimary = player.GetPrimarySkills();
                    if (vanillaPrimary != null)
                    {
                        for (int i = 0; i < vanillaPrimary.Count; i++)
                        {
                            if (player.Skills.GetPermanentSkillValue(vanillaPrimary[i]) >= 100)
                                player.Skills.SetPermanentSkillValue(vanillaPrimary[i], 90);
                        }
                    }
                    CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillB, CustomSkillTier.Major);
                    CustomSkillState stateB = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillB];
                    // Before any Primary skill reaches 100, a Major skill at 95 CAN advance to 96
                    stateA.Level = 98;
                    stateB.Level = 95;
                    stateB.Uses = short.MaxValue;
                    CustomSkillAdvancementSystem.EvaluateAllSkills(player);
                    CustomSkillTestHarness.Assert(stateB.Level == 96 && stateB.Uses == 0,
                    $"2E: With no Primary skill at 100, skill at 95 should advance to 96 (got {stateB.Level})",
                    ref passed, ref total, failures);
                    // Advance Primary TestSkillA from 99 -> 100 (becoming Master)
                    stateA.Level = 99;
                    stateA.Uses = short.MaxValue;
                    CustomSkillAdvancementSystem.EvaluateAllSkills(player);
                    CustomSkillTestHarness.Assert(stateA.Level == 100 && SkillAdvancementFormulas.HasMasteredPrimarySkill(player),
                    $"2E: Primary skill expected to reach 100 and set HasMasteredPrimarySkill=true (level={stateA.Level})",
                    ref passed, ref total, failures);
                    // Close any Master popup pushed onto UIManager
                    if (DaggerfallUI.UIManager?.TopWindow is DaggerfallMessageBox)
                        DaggerfallUI.UIManager.PopWindow();
                    // Now that a Primary skill is 100, another skill at 95 MUST be capped at 95 (while Uses resets to 0)
                    stateB.Level = 95;
                    stateB.Uses = short.MaxValue;
                    CustomSkillAdvancementSystem.EvaluateAllSkills(player);
                    CustomSkillTestHarness.Assert(stateB.Level == 95 && stateB.Uses == 0,
                    $"2E: Once a Primary skill is 100, skill at 95 must remain capped at 95 (got {stateB.Level})",
                    ref passed, ref total, failures);
                    // Skill already at 100 must never exceed 100
                    stateA.Uses = short.MaxValue;
                    CustomSkillAdvancementSystem.EvaluateAllSkills(player);
                    CustomSkillTestHarness.Assert(stateA.Level == 100,
                    $"2E: Skill at 100 must never advance past 100 (got {stateA.Level})",
                    ref passed, ref total, failures);
                }
                // -----------------------------------------------------------------
                // 2F. 6-Skill Career Pooling (Top 3 Primary, Top 2 Major, Top 1 Minor, Ignore Misc)
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite02][2F] Testing 6-skill career pooling and level-up sum sync...");
                CustomSkillTestHarness.Assert(SkillAdvancementFormulas.CountsTowardCharacterLevel(CustomSkillTier.Primary) &&
                SkillAdvancementFormulas.CountsTowardCharacterLevel(CustomSkillTier.Major) &&
                SkillAdvancementFormulas.CountsTowardCharacterLevel(CustomSkillTier.Minor) &&
                !SkillAdvancementFormulas.CountsTowardCharacterLevel(CustomSkillTier.Miscellaneous),
                "2F: CountsTowardCharacterLevel tier flags incorrect", ref passed, ref total, failures);
                // Run 2F on an isolated disposable PlayerEntity and temporarily set non-test custom skills to Misc
                // so real mod skills (e.g. LSO) and the active player's career/skills are completely untouched!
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

                    CustomSkillRegistry.Register(new CustomSkillDefinition { SkillId = TEST_SKILL_C, DisplayName = "CSF SelfTest PoolC", GoverningStat = DFCareer.Stats.Speed });
                    CustomSkillRegistry.Register(new CustomSkillDefinition { SkillId = TEST_SKILL_D, DisplayName = "CSF SelfTest PoolD", GoverningStat = DFCareer.Stats.Luck });

                    // 4 Primary skills at 80, 70, 60, 50 -> Top 3 = 80 + 70 + 60 = 210 (50 excluded)
                    // Plus 3 vanilla Major skills at 10 -> Top 2 Major = 10 + 10 = 20
                    // Plus 6 vanilla Minor skills at 10 -> Top 1 Minor = 10
                    // Expected total = 210 + 20 + 10 = 240
                    CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillA, CustomSkillTier.Primary);
                    CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillB, CustomSkillTier.Primary);
                    CustomSkillRegistry.SetSkillTier(TEST_SKILL_C, CustomSkillTier.Primary);
                    CustomSkillRegistry.SetSkillTier(TEST_SKILL_D, CustomSkillTier.Primary);
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 80;
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillB].Level = 70;
                    CustomSkillRegistry.ActiveStates[TEST_SKILL_C].Level = 60;
                    CustomSkillRegistry.ActiveStates[TEST_SKILL_D].Level = 50;
                    int pooledPrimarySum = SkillAdvancementFormulas.ComputeCombinedLevelUpSkillSum(isoPlayer);
                    CustomSkillTestHarness.Assert(pooledPrimarySum == 240,
                        $"2F: Pooling 4 Primary skills (80,70,60,50) + Major(10,10) + Minor(10) expected sum=240, got {pooledPrimarySum}",
                        ref passed, ref total, failures);

                    // Pool 3 Major skills (50, 40, 30) + 2 Minor skills (25, 15) + Misc (99)
                    // Top 3 Primary (vanilla 10*3 = 30) + Top 2 Major (50+40 = 90, 30 excluded) + Top 1 Minor (25, 15 excluded) + Misc(99 ignored) = 145
                    CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillA, CustomSkillTier.Major);
                    CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillB, CustomSkillTier.Major);
                    CustomSkillRegistry.SetSkillTier(TEST_SKILL_C, CustomSkillTier.Major);
                    CustomSkillRegistry.SetSkillTier(TEST_SKILL_D, CustomSkillTier.Minor);
                    CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestHiddenSkill, CustomSkillTier.Minor);
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 50;
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillB].Level = 40;
                    CustomSkillRegistry.ActiveStates[TEST_SKILL_C].Level = 30;
                    CustomSkillRegistry.ActiveStates[TEST_SKILL_D].Level = 25;
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill].Level = 15;
                    int pooledMajorMinorSum = SkillAdvancementFormulas.ComputeCombinedLevelUpSkillSum(isoPlayer);
                    CustomSkillTestHarness.Assert(pooledMajorMinorSum == 145,
                        $"2F: Pooling Major(50,40,30) + Minor(25,15) + vanilla Primary(10,10,10) expected sum=145, got {pooledMajorMinorSum}",
                        ref passed, ref total, failures);

                    // Verify normal skill advancement increments CurrentLevelUpSkillSum by +1 while StartingLevelUpSkillSum stays constant
                    SkillAdvancementFormulas.SyncPlayerLevelUpSkillSum(isoPlayer);
                    (int baseCur, int baseStart) = SkillAdvancementFormulas.GetLevelUpSkillSums(isoPlayer);
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = short.MaxValue;
                    CustomSkillAdvancementSystem.EvaluateAllSkills(isoPlayer);

                    (int postCur, int postStart) = SkillAdvancementFormulas.GetLevelUpSkillSums(isoPlayer);
                    CustomSkillTestHarness.Assert(postCur == baseCur + 1 && postStart == baseStart,
                        $"2F: Normal skill-up expected CurrentSum {baseCur}->{baseCur + 1} and StartingSum unchanged ({baseStart}), got cur={postCur}, start={postStart}",
                        ref passed, ref total, failures);

                    // Verify Minor tier also advances via EvaluateAllSkills (completing all 4 tiers: Primary, Major, Minor, Misc)
                    CustomSkillRegistry.ActiveStates[TEST_SKILL_D].Uses = short.MaxValue;
                    CustomSkillAdvancementSystem.EvaluateAllSkills(isoPlayer);
                    CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[TEST_SKILL_D].Level == 26 &&
                        CustomSkillRegistry.ActiveStates[TEST_SKILL_D].Uses == 0,
                        $"2F: Minor skill expected to advance 25->26, got {CustomSkillRegistry.ActiveStates[TEST_SKILL_D].Level}",
                        ref passed, ref total, failures);

                    // Verify mid-save skill registration reconciles StartingLevelUpSkillSum so unearned levels are not granted
                    (int preRegCur, int preRegStart) = SkillAdvancementFormulas.GetLevelUpSkillSums(isoPlayer);
                    CustomSkillRegistry.Register(new CustomSkillDefinition
                    {
                        SkillId = TEST_MID_SAVE_PRIM,
                        DisplayName = "CSF SelfTest MidSavePrim",
                        GoverningStat = DFCareer.Stats.Intelligence,
                        StartingValuePrimary = 90
                    });
                    try
                    {
                        CustomSkillRegistry.SetSkillTier(TEST_MID_SAVE_PRIM, CustomSkillTier.Primary);
                        SkillAdvancementFormulas.SyncPlayerLevelUpSkillSum(isoPlayer, isSkillAdvancement: false);
                        (int postRegCur, int postRegStart) = SkillAdvancementFormulas.GetLevelUpSkillSums(isoPlayer);
                        int regDelta = postRegCur - preRegCur;
                        CustomSkillTestHarness.Assert(regDelta > 0 && postRegStart == preRegStart + regDelta,
                            $"2F: Mid-save skill registration expected StartingSum to shift by +{regDelta} ({preRegStart}->{preRegStart + regDelta}), got {postRegStart}",
                            ref passed, ref total, failures);
                    }
                    finally
                    {
                        CustomSkillRegistry.Unregister(TEST_MID_SAVE_PRIM);
                        SkillAdvancementFormulas.SyncPlayerLevelUpSkillSum(isoPlayer, isSkillAdvancement: false);
                    }
                }
                finally
                {
                    foreach (var kvp in savedExternalTiers)
                    {
                        if (CustomSkillRegistry.ActiveStates.TryGetValue(kvp.Key, out CustomSkillState extState))
                            extState.Tier = kvp.Value;
                    }
                    CharacterCreationStaging.SetPlaceholderCareerSkills(origPlaceholders);
                }

                // -----------------------------------------------------------------
                // 2G. Exhaustive Matrix: Penwick Governing Attributes, Multipliers,
                //     Skill/Stat 5-Point Sampling & All 5 PlayerReflexes Thresholds
                // -----------------------------------------------------------------
                RunExhaustiveFormulaAndReflexesMatrix(ref passed, ref total, failures);

            }
            catch (Exception ex)
            {
                CustomSkillTestHarness.RecordException("Suite02", ex, ref total, failures);
            }
            finally
            {
                CleanupLocalTestSkills();
                CharacterCreationStaging.SetPlaceholderCareerSkills(origPlaceholders);
                if (player != null)
                {
                    player.Reflexes = origReflexes;
                    if (player.Skills != null)
                    {
                        for (int i = 0; i < DaggerfallSkills.Count; i++)
                            player.Skills.SetPermanentSkillValue(i, origVanillaSkills[i]);
                    }
                    var curSumField = typeof(PlayerEntity).GetField("currentLevelUpSkillSum", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    var startSumField = typeof(PlayerEntity).GetField("startingLevelUpSkillSum", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    curSumField?.SetValue(player, origCurSum);
                    startSumField?.SetValue(player, origStartSum);
                    if (!wasReadyToLevel)
                    {
                        player.ReadyToLevelUp = false;
                        DaggerfallUI.Instance.PopToHUD();
                    }

                }
                CustomSkillFrameworkMod.LogTrace($"[Suite02] Completed ({passed}/{total} checks passed).");
            }

            return new SuiteOutcome { Name = "2. Advancement Math, Mastery Cap & Level Sync", Passed = passed, Total = total, Failures = failures };
        }
        private static void RunExhaustiveFormulaAndReflexesMatrix(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite02][2G] Starting exhaustive Penwick/Standard 5-point Stat/Skill/Level/Multiplier & Reflexes matrix...");
            bool? prevForcePenwick = CustomSkillPenwickCompat.ForceGoverningAttributesForTest;

            try
            {
                var isoPlayer = new PlayerEntity(null);
                isoPlayer.Level = 1;
                isoPlayer.Reflexes = PlayerReflexes.Average;
                isoPlayer.Stats.SetDefaults();
                isoPlayer.Career = new DFCareer { AdvancementMultiplier = 1.0f };

                var matrixDef = new CustomSkillDefinition
                {
                    SkillId = TEST_MATRIX_SKILL,
                    DisplayName = "CSF SelfTest MatrixSkill",
                    GoverningStat = DFCareer.Stats.Agility,
                    AdvancementMultiplier = 1.0f,
                    StartingValuePrimary = 1
                };
                CustomSkillRegistry.Register(matrixDef);
                CustomSkillRegistry.SetSkillTier(matrixDef.SkillId, CustomSkillTier.Primary);
                CustomSkillState matrixState = CustomSkillRegistry.ActiveStates[matrixDef.SkillId];

                // 5-point sampling: min, (min+avg)/2, avg(neutral), (avg+max)/2, max
                short[] skillLevels = new short[] { 1, 30, 59, 80, 100 };
                int[] statValues = new int[] { 10, 35, 59, 80, 100 };
                int[] playerLevels = new int[] { 1, 10, 25, 50 };
                float[] skillMults = new float[] { 0f, 0.5f, 1.0f, 1.5f, 3.0f };
                float[] careerMults = new float[] { 0.5f, 1.0f, 2.5f };

                // 1) Standard (non-Penwick) full matrix (5 x 5 x 4 x 5 x 3 = 1,500 combinations)
                CustomSkillPenwickCompat.ForceGoverningAttributesForTest = false;
                int stdMismatches = 0;
                string firstStdErr = null;
                for (int si = 0; si < skillLevels.Length; si++)
                {
                    matrixState.Level = skillLevels[si];
                    for (int st = 0; st < statValues.Length; st++)
                    {
                        isoPlayer.Stats.SetPermanentStatValue(DFCareer.Stats.Agility, statValues[st]);
                        for (int pl = 0; pl < playerLevels.Length; pl++)
                        {
                            isoPlayer.Level = playerLevels[pl];
                            for (int sm = 0; sm < skillMults.Length; sm++)
                            {
                                matrixDef.AdvancementMultiplier = skillMults[sm];
                                float effSkillMult = skillMults[sm] > 0f ? skillMults[sm] : 1.0f;
                                for (int cm = 0; cm < careerMults.Length; cm++)
                                {
                                    isoPlayer.Career.AdvancementMultiplier = careerMults[cm];
                                    int wholeMult = Mathf.RoundToInt(effSkillMult);
                                    int expected;
                                    if (Mathf.Approximately(effSkillMult, wholeMult))
                                    {
                                        expected = Mathf.Max(1, FormulaHelper.CalculateSkillUsesForAdvancement(skillLevels[si], wholeMult, careerMults[cm], playerLevels[pl]));
                                    }
                                    else
                                    {
                                        double levelMod = Math.Pow(1.04, playerLevels[pl]);
                                        expected = Mathf.Max(1, (int)Math.Floor((skillLevels[si] * effSkillMult * careerMults[cm] * levelMod * 2.0 / 5.0) + 1.0));
                                    }
                                    int actual = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(matrixDef, matrixState, isoPlayer);
                                    if (actual != expected)
                                    {
                                        stdMismatches++;
                                        if (firstStdErr == null)
                                            firstStdErr = $"skill={skillLevels[si]}, stat={statValues[st]}, pLvl={playerLevels[pl]}, sMult={skillMults[sm]}, cMult={careerMults[cm]} -> expected={expected}, actual={actual}";
                                    }
                                }

                            }
                        }
                    }
                }
                CustomSkillTestHarness.Assert(stdMismatches == 0,
                    $"2G: Standard formula matrix (1,500 cases) had {stdMismatches} mismatch(es): {firstStdErr}",
                    ref passed, ref total, failures);

                // 2) Penwick Governing Attributes full matrix (5 x 5 x 4 x 5 x 3 = 1,500 combinations)
                CustomSkillPenwickCompat.ForceGoverningAttributesForTest = true;
                int penwickMismatches = 0;
                string firstPenwickErr = null;
                for (int si = 0; si < skillLevels.Length; si++)
                {
                    matrixState.Level = skillLevels[si];
                    for (int st = 0; st < statValues.Length; st++)
                    {
                        isoPlayer.Stats.SetPermanentStatValue(DFCareer.Stats.Agility, statValues[st]);
                        double govMult = 1.0 / Math.Sqrt((statValues[st] - 9.0f) / 50.0f);
                        double exceedMult = skillLevels[si] >= statValues[st] ? 2.0 : 1.0;

                        for (int pl = 0; pl < playerLevels.Length; pl++)
                        {
                            isoPlayer.Level = playerLevels[pl];
                            double levelMod = Math.Pow(1.04, playerLevels[pl]);
                            for (int sm = 0; sm < skillMults.Length; sm++)
                            {
                                matrixDef.AdvancementMultiplier = skillMults[sm];
                                float effSkillMult = skillMults[sm] > 0f ? skillMults[sm] : 1.0f;
                                for (int cm = 0; cm < careerMults.Length; cm++)
                                {
                                    isoPlayer.Career.AdvancementMultiplier = careerMults[cm];
                                    double basic = (skillLevels[si] * effSkillMult * careerMults[cm] * levelMod * 2.0 / 5.0) + 1.0;
                                    int expected = Mathf.Max(1, (int)Math.Floor(basic * govMult * exceedMult));
                                    int actual = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(matrixDef, matrixState, isoPlayer);
                                    if (actual != expected)
                                    {
                                        penwickMismatches++;
                                        if (firstPenwickErr == null)
                                            firstPenwickErr = $"skill={skillLevels[si]}, stat={statValues[st]}, pLvl={playerLevels[pl]}, sMult={skillMults[sm]}, cMult={careerMults[cm]} -> expected={expected}, actual={actual}";
                                    }
                                }
                            }
                        }
                    }
                }
                CustomSkillTestHarness.Assert(penwickMismatches == 0,
                    $"2G: Penwick GoverningAttributes matrix (1,500 cases) had {penwickMismatches} mismatch(es): {firstPenwickErr}",
                    ref passed, ref total, failures);

                // 3) Penwick exact threshold boundary: skill = stat - 1 (no 2x penalty) vs skill = stat (2x penalty), plus GoverningStat.None
                isoPlayer.Level = 10;
                isoPlayer.Career.AdvancementMultiplier = 1.0f;
                matrixDef.AdvancementMultiplier = 1.0f;
                isoPlayer.Stats.SetPermanentStatValue(DFCareer.Stats.Agility, 50);

                matrixState.Level = 49;
                int belowStatNeeded = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(matrixDef, matrixState, isoPlayer);
                matrixState.Level = 50;
                int atOrAboveStatNeeded = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(matrixDef, matrixState, isoPlayer);
                CustomSkillTestHarness.Assert(atOrAboveStatNeeded > belowStatNeeded * 1.8f,
                    $"2G: Penwick exceeding-stat 2.0x penalty failed at boundary (level 49 needed={belowStatNeeded}, level 50 needed={atOrAboveStatNeeded})",
                    ref passed, ref total, failures);

                matrixDef.GoverningStat = DFCareer.Stats.None;
                int noneStatPenwick = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(matrixDef, matrixState, isoPlayer);
                int expectedUnmodifiedVanilla = Mathf.Max(1, (int)Math.Floor((50 * 1.0 * 1.0 * Math.Pow(1.04, 10) * 2.0 / 5.0) + 1.0));
                CustomSkillTestHarness.Assert(noneStatPenwick == expectedUnmodifiedVanilla,
                    $"2G: GoverningStat.None under Penwick ({noneStatPenwick}) must equal unmodified vanilla equation ({expectedUnmodifiedVanilla})",
                    ref passed, ref total, failures);
                CustomSkillPenwickCompat.ForceGoverningAttributesForTest = false;


                // 4) All 5 PlayerReflexes exact threshold progression in EvaluateAllSkills (minRaw - 1 stays, minRaw advances + resets Uses=0)
                matrixDef.GoverningStat = DFCareer.Stats.Agility;
                isoPlayer.Stats.SetPermanentStatValue(DFCareer.Stats.Agility, 59);
                isoPlayer.Level = 15;
                matrixDef.AdvancementMultiplier = 2.0f;
                isoPlayer.Career.AdvancementMultiplier = 1.5f;

                PlayerReflexes[] allReflexes = new[]
                {
                    PlayerReflexes.VeryHigh,
                    PlayerReflexes.High,
                    PlayerReflexes.Average,
                    PlayerReflexes.Low,
                    PlayerReflexes.VeryLow
                };

                for (int r = 0; r < allReflexes.Length; r++)
                {
                    isoPlayer.Reflexes = allReflexes[r];
                    matrixState.Level = 40;
                    matrixState.Uses = 0;

                    int needed = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(matrixDef, matrixState, isoPlayer);
                    short minRawToAdvance = 1;
                    while (minRawToAdvance < short.MaxValue &&
SkillAdvancementFormulas.GetEffectiveSkillUses(minRawToAdvance, isoPlayer) < needed)
                    {
                        minRawToAdvance++;
                    }
                    // 1 raw tally short of effective threshold -> MUST NOT advance
                    matrixState.Uses = (short)(minRawToAdvance - 1);
                    CustomSkillAdvancementSystem.EvaluateAllSkills(isoPlayer);
                    bool stayedAt40 = matrixState.Level == 40 && matrixState.Uses == minRawToAdvance - 1;
                    // Exact minRawToAdvance -> MUST advance 40 -> 41 and reset Uses to 0
                    matrixState.Uses = minRawToAdvance;
                    CustomSkillAdvancementSystem.EvaluateAllSkills(isoPlayer);
                    bool advancedTo41 = matrixState.Level == 41 && matrixState.Uses == 0;
                    CustomSkillTestHarness.Assert(stayedAt40 && advancedTo41,
                    $"2G: Reflexes.{allReflexes[r]} threshold check failed (needed={needed}, minRaw={minRawToAdvance}, stayedAt40={stayedAt40}, advancedTo41={advancedTo41})",
                    ref passed, ref total, failures);
                }
            }
            finally
            {
                CustomSkillRegistry.Unregister(TEST_MATRIX_SKILL);
                CustomSkillPenwickCompat.ForceGoverningAttributesForTest = prevForcePenwick;
            }
        }
        private static void CleanupLocalTestSkills()
        {
            CustomSkillTestHarness.CleanupTestArtifacts();
            CustomSkillRegistry.Unregister(TEST_SKILL_C);
            CustomSkillRegistry.Unregister(TEST_SKILL_D);
        }
    }
}