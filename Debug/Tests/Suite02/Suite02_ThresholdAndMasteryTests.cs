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
            RunSection2B(player, skillADef, ref passed, ref total, failures);
            RunSection2C(player, skillADef, ref passed, ref total, failures);
            RunSection2D(player, ref passed, ref total, failures);
            RunSection2E(player, ref passed, ref total, failures);
        }

        /// <summary>
        /// Section 2A: Verifies zero and negative <c>AdvancementMultiplier</c> values default to <c>1.0f</c>.
        /// </summary>
        private static void RunSection2A(out CustomSkillDefinition zeroMultDef, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite02][2A] Testing AdvancementMultiplier <= 0 validation fallback...");

            // 2A.1: Zero multiplier -> 1.0f
            zeroMultDef = new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillA,
                DisplayName = "CSF SelfTest ZeroMult",
                GoverningStat = DFCareer.Stats.Agility,
                AdvancementMultiplier = 0f,
                StartingValuePrimary = 30
            };
            CustomSkillRegistry.Register(zeroMultDef);
            float actualZeroMult = CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillA].AdvancementMultiplier;
            if (!Mathf.Approximately(actualZeroMult, 1.0f))
                Debug.LogWarning($"[2A.1-Diag] AdvancementMultiplier=0f defaulted to {actualZeroMult} (expected 1.0f).");
            CustomSkillTestHarness.Assert(Mathf.Approximately(actualZeroMult, 1.0f),
                $"2A.1: AdvancementMultiplier=0f expected defaulted to 1.0f, got {actualZeroMult}",
                ref passed, ref total, failures);

            // 2A.2: Negative multiplier -> 1.0f
            var negMultDef = new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillB,
                DisplayName = "CSF SelfTest NegMult",
                GoverningStat = DFCareer.Stats.Intelligence,
                AdvancementMultiplier = -2.5f,
                StartingValueMajor = 20
            };
            CustomSkillRegistry.Register(negMultDef);
            float actualNegMult = CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillB].AdvancementMultiplier;
            if (!Mathf.Approximately(actualNegMult, 1.0f))
                Debug.LogWarning($"[2A.2-Diag] AdvancementMultiplier=-2.5f defaulted to {actualNegMult} (expected 1.0f).");
            CustomSkillTestHarness.Assert(Mathf.Approximately(actualNegMult, 1.0f),
                $"2A.2: AdvancementMultiplier=-2.5f expected defaulted to 1.0f, got {actualNegMult}",
                ref passed, ref total, failures);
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

            // 2B.4: All 5 PlayerReflexes conversion formulas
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
            stateA.Level = 30;
            int neededAt30 = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(skillADef, stateA, player);

            // 2C.1: Zero uses -> MUST NOT advance
            stateA.Uses = 0;
            CustomSkillAdvancementSystem.EvaluateAllSkills(player);
            if (stateA.Level != 30 || stateA.Uses != 0)
                Debug.LogWarning($"[2C.1-Diag] Uses=0 altered level={stateA.Level}, uses={stateA.Uses}.");
            CustomSkillTestHarness.Assert(stateA.Level == 30 && stateA.Uses == 0,
                $"2C.1: Uses=0 should NOT advance skill (got level {stateA.Level})",
                ref passed, ref total, failures);

            // 2C.2: 1 short of threshold -> MUST NOT advance
            if (neededAt30 > 1)
            {
                stateA.Uses = (short)(neededAt30 - 1);
                CustomSkillAdvancementSystem.EvaluateAllSkills(player);
                if (stateA.Level != 30 || stateA.Uses != neededAt30 - 1)
                    Debug.LogWarning($"[2C.2-Diag] Uses={neededAt30 - 1}/{neededAt30} altered level={stateA.Level}, uses={stateA.Uses}.");
                CustomSkillTestHarness.Assert(stateA.Level == 30 && stateA.Uses == neededAt30 - 1,
                    $"2C.2: Uses={neededAt30 - 1} (needed={neededAt30}) should NOT advance skill (got level {stateA.Level})",
                    ref passed, ref total, failures);
            }

            // 2C.3: Exact threshold -> MUST advance by +1 and reset Uses to 0
            stateA.Uses = (short)neededAt30;
            CustomSkillAdvancementSystem.EvaluateAllSkills(player);
            if (stateA.Level != 31 || stateA.Uses != 0)
                Debug.LogWarning($"[2C.3-Diag] Exact Uses={neededAt30} yielded level={stateA.Level}/31, uses={stateA.Uses}/0.");
            CustomSkillTestHarness.Assert(stateA.Level == 31 && stateA.Uses == 0,
                $"2C.3: Exact Uses={neededAt30} expected level 31 & Uses=0, got level {stateA.Level} & Uses={stateA.Uses}",
                ref passed, ref total, failures);

            // 2C.4: Excess uses (needed + 50) -> MUST still advance by ONLY +1 and discard remainder (Uses=0)
            int neededAt31 = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(skillADef, stateA, player);
            stateA.Uses = (short)Mathf.Min(short.MaxValue, neededAt31 + 50);
            CustomSkillAdvancementSystem.EvaluateAllSkills(player);
            if (stateA.Level != 32 || stateA.Uses != 0)
                Debug.LogWarning($"[2C.4-Diag] Excess uses yielded level={stateA.Level}/32, uses={stateA.Uses}/0.");
            CustomSkillTestHarness.Assert(stateA.Level == 32 && stateA.Uses == 0,
                $"2C.4: Excess uses expected +1 level (32) and remainder reset to 0, got level {stateA.Level} & Uses={stateA.Uses}",
                ref passed, ref total, failures);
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

            CustomSkillState stateA = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA];
            CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillB, CustomSkillTier.Major);
            CustomSkillState stateB = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillB];

            // 2E.1: Before any Primary skill reaches 100, a Major skill at 95 advances to 96
            stateA.Level = 98;
            stateB.Level = 95;
            stateB.Uses = short.MaxValue;
            CustomSkillAdvancementSystem.EvaluateAllSkills(player);
            if (stateB.Level != 96 || stateB.Uses != 0)
                Debug.LogWarning($"[2E.1-Diag] Uncapped Major skill at 95 yielded level={stateB.Level}/96, uses={stateB.Uses}/0.");
            CustomSkillTestHarness.Assert(stateB.Level == 96 && stateB.Uses == 0,
                $"2E.1: With no Primary skill at 100, skill at 95 should advance to 96 (got {stateB.Level})",
                ref passed, ref total, failures);

            // 2E.2: Advance Primary TestSkillA from 99 -> 100 (becoming Master)
            stateA.Level = 99;
            stateA.Uses = short.MaxValue;
            CustomSkillAdvancementSystem.EvaluateAllSkills(player);
            bool hasMastered = SkillAdvancementFormulas.HasMasteredPrimarySkill(player);
            if (stateA.Level != 100 || !hasMastered)
                Debug.LogWarning($"[2E.2-Diag] Primary mastery check failed: level={stateA.Level}/100, mastered={hasMastered}.");
            CustomSkillTestHarness.Assert(stateA.Level == 100 && hasMastered,
                $"2E.2: Primary skill expected to reach 100 and set HasMasteredPrimarySkill=true (level={stateA.Level})",
                ref passed, ref total, failures);

            if (DaggerfallUI.UIManager?.TopWindow is DaggerfallMessageBox)
                DaggerfallUI.UIManager.PopWindow();

            // 2E.3: Once a Primary skill is 100, another skill at 95 stays capped at 95 while Uses resets to 0
            stateB.Level = 95;
            stateB.Uses = short.MaxValue;
            CustomSkillAdvancementSystem.EvaluateAllSkills(player);
            if (stateB.Level != 95 || stateB.Uses != 0)
                Debug.LogWarning($"[2E.3-Diag] Capped Major skill at 95 yielded level={stateB.Level}/95, uses={stateB.Uses}/0.");
            CustomSkillTestHarness.Assert(stateB.Level == 95 && stateB.Uses == 0,
                $"2E.3: Once a Primary skill is 100, skill at 95 must remain capped at 95 (got {stateB.Level})",
                ref passed, ref total, failures);

            // 2E.4: Skill already at 100 never exceeds 100
            stateA.Uses = short.MaxValue;
            CustomSkillAdvancementSystem.EvaluateAllSkills(player);
            if (stateA.Level != 100)
                Debug.LogWarning($"[2E.4-Diag] Mastered skill exceeded 100: level={stateA.Level}.");
            CustomSkillTestHarness.Assert(stateA.Level == 100,
                $"2E.4: Skill at 100 must never advance past 100 (got {stateA.Level})",
                ref passed, ref total, failures);
        }
    }
}
