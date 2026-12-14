using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests custom skill book registration, tier skill caps, deterministic skill hashing,
    /// book item creation, and book study/shattering mechanics across Section 7C.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Section 7C):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 7C.1    | Registering custom skill book titles/flags | Rejects null; saves Primer &amp; Treatise titles     |
    /// | 7C.2    | Checking tier caps &amp; deterministic hash    | Caps=70/60/50/40; hash ignores spaces &amp; case     |
    /// | 7C.3    | Creating a custom skill book via API       | Returns book if Skill Books active, null if not  |
    /// | 7C.4    | Reading Advanced book at 15, 45, &amp; 70 skill| Rejects &lt;40, trains &amp; wears at 45, shatters &gt;60  |
    /// | 7C.5    | Reading Basic book at 15 vs 41 skill       | Trains at 15 (&lt;=40 cap); rejects &amp; wears at 41   |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite07_SkillBookServiceAndReadingTests
    {
        /// <summary>
        /// Runs Section 7C checks sequentially while snapshotting and restoring player time, fatigue, and magicka.
        /// </summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite07][7C] Testing skill book registration, tier caps, deterministic hashing, creation, and reading lifecycle...");
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            uint origTime = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
            int origFatigue = player != null ? player.CurrentFatigue : 0;
            int origMagicka = player != null ? player.CurrentMagicka : 0;

            try
            {
                // 7C.1: RegisterSkillBook validation & custom vs default titles
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL_BOOK, null, out bool nullSbOk);
                CustomSkillRegistry.Register(new CustomSkillDefinition
                {
                    SkillId = CustomSkillTestHarness.TestSkillA,
                    DisplayName = "CSF SelfTest BookSkill",
                    StartingValueMisc = 15,
                    IsMagicSkill = true,
                    AllowSkillBook = false
                });
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL_BOOK, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                    { SkillDefinitionKeys.ALLOW_SKILL_BOOK, "true" },
                    { SkillDefinitionKeys.ALLOW_BOOK_WHILE_HIDDEN, "false" },
                    { SkillDefinitionKeys.BASIC_BOOK_TITLE, CustomSkillTestConstants.BOOK_TITLE_PRIMER },
                    { SkillDefinitionKeys.ADVANCED_BOOK_TITLE, CustomSkillTestConstants.BOOK_TITLE_TREATISE }
                }, out bool sbRegOk);

                CustomSkillDefinition defA = CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillA];
                string basicTitle = CustomSkillBookService.GetBookTitle(defA, isAdvanced: false);
                string advTitle = CustomSkillBookService.GetBookTitle(defA, isAdvanced: true);
                bool sbRegAndTitleOk = !nullSbOk && sbRegOk &&
                    defA.AllowSkillBook &&
                    !defA.AllowBookWhileHidden &&
                    basicTitle == CustomSkillTestConstants.BOOK_TITLE_PRIMER &&
                    advTitle == CustomSkillTestConstants.BOOK_TITLE_TREATISE;
                if (!sbRegAndTitleOk)
                    Debug.LogWarning($"[7C.1-Diag] RegisterSkillBook / GetBookTitle failed: nullOk={nullSbOk}, regOk={sbRegOk}, basic='{basicTitle}', adv='{advTitle}'.");
                CustomSkillTestHarness.Assert(sbRegAndTitleOk,
                    $"7C.1: RegisterSkillBook / GetBookTitle failed (basic='{basicTitle}', adv='{advTitle}')",
                    ref passed, ref total, failures);

                // 7C.2: GetSkillCapForTier across all 4 tiers & deterministic hash lookup
                bool tierCapsOk =
                    CustomSkillBookService.GetSkillCapForTier(CustomSkillTier.Primary) == 70 &&
                    CustomSkillBookService.GetSkillCapForTier(CustomSkillTier.Major) == 60 &&
                    CustomSkillBookService.GetSkillCapForTier(CustomSkillTier.Minor) == 50 &&
                    CustomSkillBookService.GetSkillCapForTier(CustomSkillTier.Miscellaneous) == 40;
                int hashA = CustomSkillBookService.ComputeDeterministicSkillHash(CustomSkillTestHarness.TestSkillA);
                int hashCaseInsensitive = CustomSkillBookService.ComputeDeterministicSkillHash("  " + CustomSkillTestHarness.TestSkillA.ToUpperInvariant() + "  ");
                bool capsAndHashOk = tierCapsOk && hashA != 0 && hashA == hashCaseInsensitive;
                if (!capsAndHashOk)
                    Debug.LogWarning($"[7C.2-Diag] Tier caps or hash mismatch: capsOk={tierCapsOk}, hashA={hashA}, hashCI={hashCaseInsensitive}.");
                CustomSkillTestHarness.Assert(capsAndHashOk,
                    "7C.2: GetSkillCapForTier or ComputeDeterministicSkillHash mismatch", ref passed, ref total, failures);

                // 7C.3: CreateCustomSkillBook ModMessage
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.CREATE_CUSTOM_SKILL_BOOK, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                    { ModPayloadKeys.IS_ADVANCED, false }
                }, out DaggerfallUnityItem createdBook);
                bool createBookOk = CustomSkillBookService.IsSkillBooksActive
                    ? (createdBook is CustomBasicSkillBook && createdBook.shortName == CustomSkillTestConstants.BOOK_TITLE_PRIMER)
                    : (createdBook == null);
                if (!createBookOk)
                    Debug.LogWarning($"[7C.3-Diag] CreateCustomSkillBook mismatch: active={CustomSkillBookService.IsSkillBooksActive}, itemNull={createdBook == null}.");
                CustomSkillTestHarness.Assert(createBookOk,
                    "7C.3: CreateCustomSkillBook did not match active Skill Books mod state", ref passed, ref total, failures);

                RunBookReadingLifecycleChecks(player, defA, ref passed, ref total, failures);
            }
            finally
            {
                DaggerfallUnity.Instance.WorldTime.Now.FromClassicDaggerfallTime(origTime);
                if (player != null)
                {
                    player.CurrentFatigue = origFatigue;
                    player.CurrentMagicka = origMagicka;
                }
                Suite07_EnchantmentsLootAndBooksTests.CleanupAllSuite07Artifacts();
            }
        }
        /// <summary>
        /// Sections 7C.4 and 7C.5: Verifies Advanced and Basic skill book study eligibility,
        /// time advancement, condition wear, and shattering on final condition.
        /// </summary>
        private static void RunBookReadingLifecycleChecks(
            PlayerEntity player,
            CustomSkillDefinition defA,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            if (player == null)
                return;

            // 7C.4: ReadCustomSkillBook state transitions on Advanced book (too low -> eligible study -> too skilled shatter)
            var advBook = new CustomAdvancedSkillBook();
            advBook.BindToSkill(CustomSkillTestHarness.TestSkillA);
            advBook.currentCondition = 2;
            CustomSkillDefinition resolved = CustomSkillBookService.ResolveSkillFromBook(advBook);

            // 7C.4a: Below minReq (15 < 40) -> rejects without advancing time or wearing condition
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 15;
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
            uint tBeforeTooAdv = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
            CustomSkillBookService.ReadCustomSkillBook(advBook, defA);
            uint tAfterTooAdv = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
            bool tooLowRejected = resolved != null && resolved.SkillId == CustomSkillTestHarness.TestSkillA &&
                advBook.currentCondition == 2 && tAfterTooAdv == tBeforeTooAdv &&
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 0;

            // 7C.4b: Eligible study (45 <= 60) -> advances 60 classic minutes, wears condition to 1, tallies uses
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 45;
            player.CurrentMagicka = player.MaxMagicka;
            uint tBeforeStudy = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
            CustomSkillBookService.ReadCustomSkillBook(advBook, defA);
            uint tAfterStudy = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
            short usesAfterStudy = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            bool eligibleStudyOk = advBook.currentCondition == 1 && (tAfterStudy - tBeforeStudy) == 60 && usesAfterStudy > 0;

            // 7C.4c: Too skilled (70 > 60) on final condition (1 -> 0) -> awards 0 uses and shatters book
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 70;
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
            CustomSkillBookService.ReadCustomSkillBook(advBook, defA);
            bool shatterOk = advBook.currentCondition == 0 && CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 0;

            if (!tooLowRejected || !eligibleStudyOk || !shatterOk)
                Debug.LogWarning($"[7C.4-Diag] Advanced book lifecycle mismatch: tooLow={tooLowRejected}, study={eligibleStudyOk} (mins={tAfterStudy - tBeforeStudy}, uses={usesAfterStudy}), shatter={shatterOk} (cond={advBook.currentCondition}).");
            CustomSkillTestHarness.Assert(tooLowRejected && eligibleStudyOk && shatterOk,
                "7C.4: Advanced skill book study/cap/shatter lifecycle failed", ref passed, ref total, failures);

            // 7C.5: Basic book works at low skill (15 <= Misc cap 40) and rejects above cap (41 > 40)
            var basicBookObj = new CustomBasicSkillBook();
            basicBookObj.BindToSkill(CustomSkillTestHarness.TestSkillA);
            basicBookObj.currentCondition = 2;
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 15;
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
            CustomSkillBookService.ReadCustomSkillBook(basicBookObj, defA);
            short basicStudyUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;

            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 41;
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
            CustomSkillBookService.ReadCustomSkillBook(basicBookObj, defA);
            bool basicBookOk = basicStudyUses > 0 && basicBookObj.currentCondition == 0 &&
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 0;
            if (!basicBookOk)
                Debug.LogWarning($"[7C.5-Diag] Basic book study/cap mismatch: studyUses={basicStudyUses}, cond={basicBookObj.currentCondition}.");
            CustomSkillTestHarness.Assert(basicBookOk,
                $"7C.5: CustomBasicSkillBook study/cap mismatch (studyUses={basicStudyUses}, cond={basicBookObj.currentCondition})",
                ref passed, ref total, failures);
        }
    }
}
