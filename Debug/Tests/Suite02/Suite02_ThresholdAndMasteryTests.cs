using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests core skill advancement rules (Sections 2A-2E): defaulting invalid advancement speeds
    /// to 1.0x, matching Daggerfall's vanilla advancement formula and Reflexes scaling, requiring
    /// exact practice thresholds to level up, blocking locked hidden skills from leveling, and
    /// enforcing Daggerfall's 95/100 skill mastery cap.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Sections 2A-2E):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 2A.1    | Registering a skill with 0.0x speed        | Advancement speed defaults safely to 1.0x        |
    /// | 2A.2    | Registering a skill with -2.5x speed       | Advancement speed defaults safely to 1.0x        |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 2B.1    | Comparing tallies needed to vanilla math   | Matches Daggerfall's FormulaHelper exactly       |
    /// | 2B.2    | Raising advancement speed to 2.5x          | Requires more practice uses than 1.0x            |
    /// | 2B.3    | Converting 0 or negative raw uses          | Returns 0 effective practice uses                |
    /// | 2B.4    | Converting 100 uses across all 5 Reflexes  | Matches VeryHigh through VeryLow scaling math    |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 2C.1    | Evaluating a skill with 0 practice uses    | Skill stays at level 30 with 0 uses              |
    /// | 2C.2    | Evaluating 1 use short of the threshold    | Skill stays at level 30 without leveling up      |
    /// | 2C.3    | Evaluating exact threshold practice uses   | Skill advances +1 (30->31) and uses reset to 0   |
    /// | 2C.4    | Evaluating excess uses (threshold + 50)    | Skill advances by only +1 (31->32); uses reset 0 |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 2D.1    | Evaluating a locked hidden skill at max use| Locked skill stays at level 10 and never advances|
    /// | 2D.2    | Unlocking a hidden skill with stale uses   | Pre-unlock uses are wiped to 0 upon unlock       |
    /// | 2D.3    | Adding max uses after unlocking            | Skill advances normally (10->11) and uses reset  |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 2E.1    | Advancing a Major skill from 95 -> 96      | Allowed when no Primary skill has reached 100    |
    /// | 2E.2    | Advancing a Primary skill from 99 -> 100   | Reaches 100 and marks player as having a Master  |
    /// | 2E.3    | Advancing a Major skill at 95 after Master | Blocked at 95 cap while practice uses reset to 0 |
    /// | 2E.4    | Evaluating a skill already at level 100    | Never exceeds the hard ceiling of 100            |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite02_ThresholdAndMasteryTests
    {
        /// <summary>
        /// Runs sections 2A through 2E sequentially against <paramref name="player"/>.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            RunSection2A(out CustomSkillDefinition skillADef, ref passed, ref total, failures);

            // Evaluate advancement thresholds & mastery caps on an isolated PlayerEntity so
            // EvaluateAllSkills never sets ReadyToLevelUp=true on the live player or queues a
            // stray level-up Character Sheet popup via DFU or Control Skill and Levelup.
            PlayerEntity isoPlayer = CreateIsolatedAdvancementPlayer(player);
            RunSection2B(isoPlayer, skillADef, ref passed, ref total, failures);
            RunSection2C(isoPlayer, skillADef, ref passed, ref total, failures);
            RunSection2D(isoPlayer, ref passed, ref total, failures);
            RunSection2E(isoPlayer, ref passed, ref total, failures);
        }

        /// <summary>
        /// Builds a detached <see cref="PlayerEntity"/> for threshold/mastery verification so
        /// skill-ups never mutate live player level-up flags or trigger level-up UI popups.
        /// </summary>
        private static PlayerEntity CreateIsolatedAdvancementPlayer(PlayerEntity livePlayer)
        {
            var iso = new PlayerEntity(null);
            iso.Level = livePlayer != null ? livePlayer.Level : 1;
            iso.Reflexes = PlayerReflexes.Average;
            iso.Stats.SetDefaults();
            iso.Career = new DFCareer
            {
                AdvancementMultiplier = livePlayer?.Career != null ? livePlayer.Career.AdvancementMultiplier : 1.0f,
                PrimarySkill1 = DFCareer.Skills.LongBlade,
                PrimarySkill2 = DFCareer.Skills.ShortBlade,
                PrimarySkill3 = DFCareer.Skills.CriticalStrike
            };
            for (int i = 0; i < DaggerfallSkills.Count; i++)
                iso.Skills.SetPermanentSkillValue(i, 10);
            return iso;
        }

        /// <summary>
        /// Section 2A: Verifies zero and negative <c>AdvancementMultiplier</c> values default to <c>1.0f</c>.
        /// </summary>
        private static void RunSection2A(out CustomSkillDefinition zeroMultDef, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite02][2A] Testing AdvancementMultiplier <= 0 validation fallback...");
            zeroMultDef = null;

            MultiplierFallbackCase[] cases = Suite02_AdvancementTables.BuildMultiplierFallbackCases();
            for (int i = 0; i != cases.Length; i++)
            {
                MultiplierFallbackCase c = cases[i];
                var def = new CustomSkillDefinition
                {
                    SkillId = c.SkillId,
                    DisplayName = c.DisplayName,
                    GoverningStat = c.GoverningStat,
                    AdvancementMultiplier = c.RawMultiplier,
                    StartingValuePrimary = 30,
                    StartingValueMajor = 20
                };
                CustomSkillRegistry.Register(def);
                if (i == 0)
                    zeroMultDef = def;

                float actualMult = CustomSkillRegistry.Definitions[c.SkillId].AdvancementMultiplier;
                if (!Mathf.Approximately(actualMult, c.ExpectedMultiplier))
                    Debug.LogWarning($"[{c.TestId}-Diag] AdvancementMultiplier={c.RawMultiplier}f defaulted to {actualMult}/{c.ExpectedMultiplier}.");
                CustomSkillTestHarness.Assert(Mathf.Approximately(actualMult, c.ExpectedMultiplier),
                    $"{c.TestId}: AdvancementMultiplier={c.RawMultiplier}f expected defaulted to {c.ExpectedMultiplier}, got {actualMult}",
                    ref passed, ref total, failures);
            }
        }
        /// <summary>
        /// Section 2B: Verifies parity with Daggerfall's vanilla advancement formula, higher multiplier
        /// scaling, zero/negative raw use clamping, and all five <see cref="PlayerReflexes"/> conversion rates.
        /// </summary>
        private static void RunSection2B(PlayerEntity player, CustomSkillDefinition skillADef, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite02][2B] Testing vanilla advancement formula parity and all 5 PlayerReflexes tiers...");

            CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillA, CustomSkillTier.Primary);
            CustomSkillState stateA = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA];
            if (player == null)
                return;

            // 2B.1: Exact parity with FormulaHelper.CalculateSkillUsesForAdvancement for whole multiplier
            int expectedVanilla = FormulaHelper.CalculateSkillUsesForAdvancement(
                stateA.Level, 1, player.Career.AdvancementMultiplier, player.Level);
            int actualNeeded = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(skillADef, stateA, player);
            if (!CustomSkillPenwickCompat.IsGoverningAttributesActive)
            {
                if (actualNeeded != expectedVanilla)
                    Debug.LogWarning($"[2B.1-Diag] GetTalliesNeededForAdvancement ({actualNeeded}) != vanilla ({expectedVanilla}).");
                CustomSkillTestHarness.Assert(actualNeeded == expectedVanilla,
                    $"2B.1: GetTalliesNeededForAdvancement ({actualNeeded}) did not match vanilla FormulaHelper ({expectedVanilla})",
                    ref passed, ref total, failures);
            }
            else
            {
                if (actualNeeded < 1)
                    Debug.LogWarning($"[2B.1-Diag] Penwick-active GetTalliesNeededForAdvancement returned {actualNeeded}.");
                CustomSkillTestHarness.Assert(actualNeeded >= 1,
                    $"2B.1: Penwick-active GetTalliesNeededForAdvancement returned invalid {actualNeeded}",
                    ref passed, ref total, failures);
            }

            // 2B.2: Higher AdvancementMultiplier (2.5f) requires proportionally more tallies than 1.0f
            skillADef.AdvancementMultiplier = 2.5f;
            int scaledNeeded = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(skillADef, stateA, player);
            if (scaledNeeded < actualNeeded)
                Debug.LogWarning($"[2B.2-Diag] AdvancementMultiplier=2.5f ({scaledNeeded}) < 1.0f ({actualNeeded}).");
            CustomSkillTestHarness.Assert(scaledNeeded >= actualNeeded,
                $"2B.2: AdvancementMultiplier=2.5f ({scaledNeeded}) should be >= 1.0f ({actualNeeded})",
                ref passed, ref total, failures);
            skillADef.AdvancementMultiplier = 1.0f;

            // 2B.3: Zero or negative raw uses must return 0 effective uses
            int zeroEff = SkillAdvancementFormulas.GetEffectiveSkillUses(0, player);
            int negEff = SkillAdvancementFormulas.GetEffectiveSkillUses(-15, player);
            if (zeroEff != 0 || negEff != 0)
                Debug.LogWarning($"[2B.3-Diag] GetEffectiveSkillUses(<=0) returned zero={zeroEff}, neg={negEff}.");
            CustomSkillTestHarness.Assert(zeroEff == 0 && negEff == 0,
                "2B.3: GetEffectiveSkillUses with <= 0 rawUses must return 0", ref passed, ref total, failures);

            // 2B.4: All 5 PlayerReflexes conversion formulas (table-driven)
            PlayerReflexes[] allReflexes = Suite02_AdvancementTables.AllPlayerReflexes;
            for (int i = 0; i < allReflexes.Length; i++)
            {
                player.Reflexes = allReflexes[i];
                int expectedEff = (100 * (0x10000 - (((int)allReflexes[i] - 2) << 13))) >> 16;
                int actualEff = SkillAdvancementFormulas.GetEffectiveSkillUses(100, player);
                if (actualEff != expectedEff)
                    Debug.LogWarning($"[2B.4-Diag] Reflexes.{allReflexes[i]} expected {expectedEff}, got {actualEff}.");
                CustomSkillTestHarness.Assert(actualEff == expectedEff,
                    $"2B.4: Reflexes.{allReflexes[i]} expected {expectedEff} effective uses from 100 raw, got {actualEff}",
                    ref passed, ref total, failures);
            }
            player.Reflexes = PlayerReflexes.Average;
        }

        /// <summary>
        /// Section 2C: Verifies advancement threshold boundaries (<c>0</c>, <c>needed - 1</c>, exact <c>needed</c>,
        /// and excess uses resetting to <c>0</c> after a single <c>+1</c> level gain).
        /// </summary>
        private static void RunSection2C(PlayerEntity player, CustomSkillDefinition skillADef, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite02][2C] Testing advancement threshold boundaries (needed-1, exact needed, excess uses)...");
            if (player == null)
                return;

            CustomSkillState stateA = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA];
            player.Reflexes = PlayerReflexes.Average;

            AdvancementThresholdCase[] cases = Suite02_AdvancementTables.ThresholdCases;
            for (int i = 0; i != cases.Length; i++)
            {
                AdvancementThresholdCase c = cases[i];
                stateA.Level = c.StartLevel;
                int needed = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(skillADef, stateA, player);
                if (!c.UseZeroUses && c.OffsetFromNeeded < 0 && needed <= 1)
                    continue;

                short stagedUses = c.UseZeroUses
                    ? (short)0
                    : (short)Mathf.Min(short.MaxValue, needed + c.OffsetFromNeeded);
                short expectedUses = c.ExpectUsesReset ? (short)0 : stagedUses;

                stateA.Uses = stagedUses;
                CustomSkillAdvancementSystem.EvaluateAllSkills(player);
                bool ok = stateA.Level == c.ExpectedEndLevel && stateA.Uses == expectedUses;
                if (!ok)
                    Debug.LogWarning($"[{c.TestId}-Diag] {c.Label} yielded level={stateA.Level}/{c.ExpectedEndLevel}, uses={stateA.Uses}/{expectedUses}.");
                CustomSkillTestHarness.Assert(ok,
                    $"{c.TestId}: {c.Label} expected level {c.ExpectedEndLevel} & Uses={expectedUses}, got level {stateA.Level} & Uses={stateA.Uses}",
                    ref passed, ref total, failures);
            }
        }
        /// <summary>
        /// Section 2D: Verifies locked hidden skills never advance regardless of practice uses,
        /// unlocking wipes pre-unlock uses to <c>0</c>, and post-unlock uses advance normally.
        /// </summary>
        private static void RunSection2D(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite02][2D] Testing locked skill advancement suppression...");
            if (player == null)
                return;

            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestHiddenSkill,
                DisplayName = "CSF SelfTest LockedAdv",
                GoverningStat = DFCareer.Stats.Willpower,
                StartHidden = true,
                StartingValueMisc = 10,
                UnlockMessage = string.Empty
            });

            // 2D.1: Locked hidden skill with max uses must not advance
            CustomSkillState hiddenState = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill];
            hiddenState.Uses = short.MaxValue;
            CustomSkillAdvancementSystem.EvaluateAllSkills(player);
            if (hiddenState.Level != 10)
                Debug.LogWarning($"[2D.1-Diag] Locked skill advanced to level {hiddenState.Level} (expected 10).");
            CustomSkillTestHarness.Assert(hiddenState.Level == 10,
                $"2D.1: Locked skill with Uses={short.MaxValue} must NOT advance (got level {hiddenState.Level})",
                ref passed, ref total, failures);

            // 2D.2: Unlocking wipes stale pre-unlock uses to 0
            SkillUnlockManager.UnlockSkill(CustomSkillTestHarness.TestHiddenSkill, false);
            if (hiddenState.Uses != 0)
                Debug.LogWarning($"[2D.2-Diag] UnlockSkill left pre-unlock Uses={hiddenState.Uses} (expected 0).");
            CustomSkillTestHarness.Assert(hiddenState.Uses == 0,
                $"2D.2: UnlockSkill should reset pre-unlock Uses to 0 (got {hiddenState.Uses})",
                ref passed, ref total, failures);

            // 2D.3: Adding max uses after unlocking advances normally (10 -> 11)
            hiddenState.Uses = short.MaxValue;
            CustomSkillAdvancementSystem.EvaluateAllSkills(player);
            if (hiddenState.Level != 11 || hiddenState.Uses != 0)
                Debug.LogWarning($"[2D.3-Diag] Unlocked skill yielded level={hiddenState.Level}/11, uses={hiddenState.Uses}/0.");
            CustomSkillTestHarness.Assert(hiddenState.Level == 11 && hiddenState.Uses == 0,
                $"2D.3: Unlocked skill expected level 11 & Uses=0, got level {hiddenState.Level} & Uses={hiddenState.Uses}",
                ref passed, ref total, failures);
        }

        /// <summary>
        /// Section 2E: Verifies Daggerfall's 95/100 skill cap before and after a Primary skill reaches 100 mastery.
        /// </summary>
        private static void RunSection2E(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite02][2E] Testing vanilla 95 / 100 Mastery cap mechanics...");
            if (player == null)
                return;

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

            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 98;
            CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillB, CustomSkillTier.Major);

            MasteryCapStepCase[] capCases = Suite02_AdvancementTables.BuildMasteryCapStepCases();
            for (int i = 0; i != capCases.Length; i++)
            {
                MasteryCapStepCase c = capCases[i];
                CustomSkillState targetState = CustomSkillRegistry.ActiveStates[c.TargetSkillId];
                targetState.Level = c.StartLevel;
                targetState.Uses = short.MaxValue;
                CustomSkillAdvancementSystem.EvaluateAllSkills(player);

                bool mastered = SkillAdvancementFormulas.HasMasteredPrimarySkill(player);
                bool ok = targetState.Level == c.ExpectedEndLevel && targetState.Uses == 0 && mastered == c.ExpectMasteredFlag;
                if (!ok)
                    Debug.LogWarning($"[{c.TestId}-Diag] {c.Label} failed: level={targetState.Level}/{c.ExpectedEndLevel}, uses={targetState.Uses}/0, mastered={mastered}/{c.ExpectMasteredFlag}.");
                CustomSkillTestHarness.Assert(ok,
                    $"{c.TestId}: {c.Label} failed (level={targetState.Level}/{c.ExpectedEndLevel}, mastered={mastered}/{c.ExpectMasteredFlag})",
                    ref passed, ref total, failures);

                if (DaggerfallUI.UIManager?.TopWindow is DaggerfallMessageBox)
                    DaggerfallUI.UIManager.PopWindow();
            }
        }
    }
}
