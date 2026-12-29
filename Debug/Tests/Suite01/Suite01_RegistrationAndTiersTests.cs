using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallConnect.Arena2;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests how custom skills are registered in the framework (Sections 1A-1C), including
    /// rejecting invalid or duplicate skills, defaulting missing governing stats to Intelligence,
    /// reading inline triggers and guild bindings, and setting starting skill tiers and practice uses.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Sections 1A-1C):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 1A.1    | Registering a null skill definition        | Rejected without changing registered skills      |
    /// | 1A.2    | Registering a blank or spaces-only ID      | Rejected without changing registered skills      |
    /// | 1A.3    | Sending a number instead of skill data     | Mod message fails safely                         |
    /// | 1A.4    | Using GoverningStat.None or an unknown stat| Defaults governing stat to Intelligence &amp; passes |
    /// | 1A.5    | Leaving GoverningStat out of the payload   | Defaults governing stat to Intelligence &amp; passes |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 1B.1    | Passing "agility" as a lowercase string    | Parses to Agility regardless of letter case      |
    /// | 1B.2    | Defining a trigger inside a skill payload  | Trigger registers and adds +3 uses when fired    |
    /// | 1B.3    | Defining a guild binding inside a payload  | Registers and unregisters 1 Mages Guild binding  |
    /// | 1B.4    | Passing stat as an int &amp; omitting name     | Reads Endurance stat; DisplayName defaults to ID |
    /// | 1B.5    | Passing guilds as a list of guild names    | Registers and unregisters 1 Fighters Guild link  |
    /// | 1B.6    | Registering a duplicate skill ID           | Rejected; nested triggers/guilds are not added   |
    /// | 1B.7    | Registering a duplicate display name       | Rejected even if letter case differs             |
    /// | 1B.8    | Looking up a skill by ID, name, or unknown | Finds match case-insensitively; null if missing  |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 1C.1    | Setting skill tier to Miscellaneous        | Starting skill level becomes 7                   |
    /// | 1C.2    | Setting skill tier to Minor                | Starting skill level becomes 16                  |
    /// | 1C.3    | Setting skill tier to Major                | Starting skill level becomes 24                  |
    /// | 1C.4    | Setting skill tier to Primary              | Starting skill level becomes 33; uses reset to 0 |
    /// | 1C.5    | Tallying 0 or -10 skill practice uses      | Ignored; practice uses stay at 0                 |
    /// | 1C.6    | Tallying +12 skill practice uses           | Practice uses increase to 12                     |
    /// | 1C.7    | Tallying an extreme overflow (32767)       | Practice uses clamp safely at 32767              |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite01_RegistrationAndTiersTests
    {
        /// <summary>

        /// Runs sections 1A, 1B, and 1C sequentially, leaving <see cref="CustomSkillTestHarness.TestSkillA"/>
        /// registered at Primary tier (level 33) with 12 uses as setup for section 1D.
        /// </summary>
        /// <param name="passed">Running count of passed assertions.</param>
        /// <param name="total">Running count of total assertions executed.</param>
        /// <param name="failures">Mutable list collecting failure messages.</param>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            RunSection1A(ref passed, ref total, failures);
            RunSection1B(ref passed, ref total, failures);
            RunSection1C(ref passed, ref total, failures);
        }
        /// <summary>
        /// Section 1A: Verifies null, empty, whitespace, and malformed payloads are rejected,
        /// while <see cref="DFCareer.Stats.None"/>, invalid stat names, or omitted governing stats
        /// default cleanly to <see cref="DFCareer.Stats.Intelligence"/>.
        /// </summary>
        /// <param name="passed">Running count of passed assertions.</param>
        /// <param name="total">Running count of total assertions executed.</param>
        /// <param name="failures">Mutable list collecting failure messages.</param>
        private static void RunSection1A(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite01][1A] Testing registration rejection guards and default GoverningStat behavior...");

            // 1A.1–1A.3: Invalid registration rejection guards (table-driven)
            RegistrationRejectionCase[] rejections = Suite01_RegistrationTables.RejectionCases;
            for (int i = 0; i != rejections.Length; i++)
            {
                RegistrationRejectionCase c = rejections[i];
                bool accepted = SubmitRegistrationPayload(c.UseModMessage, c.Payload);
                if (accepted)
                    Debug.LogWarning($"[{c.TestId}-Diag] Registration with {c.Label} unexpectedly returned true.");
                CustomSkillTestHarness.Assert(!accepted,
                    $"{c.TestId}: Registration with {c.Label} should fail", ref passed, ref total, failures);
            }

            // 1A.4–1A.5: Missing or invalid GoverningStat fallback to Intelligence (table-driven)
            StatFallbackCase[] fallbacks = Suite01_RegistrationTables.BuildStatFallbackCases();
            for (int i = 0; i != fallbacks.Length; i++)
            {
                StatFallbackCase c = fallbacks[i];
                bool regOk = SubmitRegistrationPayload(c.UseModMessage, c.Payload);
                DFCareer.Stats resolvedStat = regOk && CustomSkillRegistry.Definitions.TryGetValue(CustomSkillTestHarness.TestSkillA, out CustomSkillDefinition def)
                    ? def.GoverningStat : DFCareer.Stats.None;
                bool ok = regOk && resolvedStat == DFCareer.Stats.Intelligence;
                if (!ok)
                    Debug.LogWarning($"[{c.TestId}-Diag] {c.Label} fallback mismatch: ok={regOk}, stat={resolvedStat}/Intelligence");
                CustomSkillTestHarness.Assert(ok,
                    $"{c.TestId}: {c.Label} should default GoverningStat to Intelligence and succeed", ref passed, ref total, failures);
                CustomSkillRegistry.Unregister(CustomSkillTestHarness.TestSkillA);
            }
        }

        private static bool SubmitRegistrationPayload(bool useModMessage, object payload)
        {
            if (!useModMessage)
                return CustomSkillRegistry.Register(payload as CustomSkillDefinition);

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, payload, out bool modOk);
            return modOk;
        }
        /// <summary>
        /// Section 1B: Verifies case-insensitive string and integer <see cref="DFCareer.Stats"/> coercion,
        /// omitted <c>DisplayName</c> fallback to <c>SkillId</c>, inline trigger/guild registration,
        /// and atomic non-registration of nested children when duplicate IDs or DisplayNames are rejected.
        /// </summary>
        /// <param name="passed">Running count of passed assertions.</param>
        /// <param name="total">Running count of total assertions executed.</param>
        /// <param name="failures">Mutable list collecting failure messages.</param>
        private static void RunSection1B(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite01][1B] Testing payload coercion, DisplayName fallback, and atomic inline Triggers/Guilds...");

            // 1B.1–1B.5: Payload coercion, inline triggers, and inline guild bindings (table-driven)
            SkillPayloadTestCase[] payloadCases = Suite01_RegistrationTables.BuildSkillPayloadCases();
            for (int i = 0; i != payloadCases.Length; i++)
                EvaluateSkillPayloadCase(payloadCases[i], ref passed, ref total, failures);

            // 1B.6–1B.7: Duplicate SkillId & DisplayName rejection + child rollback (table-driven)
            DuplicateRejectionCase[] dupCases = Suite01_RegistrationTables.BuildDuplicateCases();
            for (int i = 0; i != dupCases.Length; i++)
                EvaluateDuplicateCase(dupCases[i], ref passed, ref total, failures);

            // 1B.8: Case-insensitive FindDefinition lookup by SkillId, DisplayName, and unknown key (table-driven)
            DefinitionLookupCase[] lookupCases = Suite01_RegistrationTables.BuildLookupCases();
            var failedLookups = new List<string>();
            for (int i = 0; i != lookupCases.Length; i++)
            {
                DefinitionLookupCase lc = lookupCases[i];
                bool found = CustomSkillRegistry.FindDefinition(lc.LookupKey) != null;
                if (found != lc.ExpectFound)
                    failedLookups.Add($"{lc.Label}(found={found}/{lc.ExpectFound})");
            }
            if (failedLookups.Count != 0)
                Debug.LogWarning($"[1B.8-Diag] FindDefinition lookup mismatches: [{string.Join(", ", failedLookups)}]");
            CustomSkillTestHarness.Assert(failedLookups.Count == 0,
                $"1B.8: FindDefinition lookup failed: [{string.Join(", ", failedLookups)}]", ref passed, ref total, failures);
        }

        private static void EvaluateSkillPayloadCase(SkillPayloadTestCase c, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, c.Payload, out bool regOk);
            CustomSkillDefinition def = regOk && CustomSkillRegistry.Definitions.TryGetValue(c.SkillId, out CustomSkillDefinition d) ? d : null;
            bool payloadValid = regOk && def != null && def.GoverningStat == c.ExpectedStat && def.DisplayName == c.ExpectedDisplayName;
            if (!payloadValid)
                Debug.LogWarning($"[{c.TestId}-Diag] {c.Label} mismatch: ok={regOk}, stat={def?.GoverningStat}/{c.ExpectedStat}, name='{def?.DisplayName ?? "null"}'/'{c.ExpectedDisplayName}'");
            CustomSkillTestHarness.Assert(payloadValid, $"{c.TestId}: {c.Label} failed", ref passed, ref total, failures);

            if (!string.IsNullOrEmpty(c.InlineTriggerEvent))
            {
                SkillEventTriggerSystem.FireEvent(c.InlineTriggerEvent, 1);
                short actualUses = CustomSkillRegistry.ActiveStates[c.SkillId].Uses;
                if (actualUses != c.ExpectedTriggerUses)
                    Debug.LogWarning($"[1B.2-Diag] Inline trigger expected +{c.ExpectedTriggerUses} uses, got {actualUses}.");
                CustomSkillTestHarness.Assert(actualUses == c.ExpectedTriggerUses,
                    $"1B.2: Inline trigger did not fire (+{c.ExpectedTriggerUses} uses expected, got {actualUses})", ref passed, ref total, failures);
            }

            int unregisteredGuilds = CustomGuildRegistry.UnregisterAllForSkill(c.SkillId);
            string guildTestId = c.TestId == "1B.1" ? "1B.3" : "1B.5";
            if (unregisteredGuilds != c.ExpectedUnregisteredGuilds)
                Debug.LogWarning($"[{guildTestId}-Diag] Expected {c.ExpectedUnregisteredGuilds} guild binding(s) for {c.SkillId}, unregistered {unregisteredGuilds}.");
            CustomSkillTestHarness.Assert(unregisteredGuilds == c.ExpectedUnregisteredGuilds,
                $"{guildTestId}: Inline guild binding count mismatch ({unregisteredGuilds}/{c.ExpectedUnregisteredGuilds})", ref passed, ref total, failures);
        }

        private static void EvaluateDuplicateCase(DuplicateRejectionCase c, ref int passed, ref int total, List<string> failures)
        {
            short usesBefore = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, c.Payload, out bool dupOk);
            if (dupOk)
                Debug.LogWarning($"[{c.TestId}-Diag] {c.Label} unexpectedly succeeded.");
            CustomSkillTestHarness.Assert(!dupOk, $"{c.TestId}: {c.Label} should fail", ref passed, ref total, failures);

            if (c.VerifyNoChildLeak)
            {
                SkillEventTriggerSystem.FireEvent(CustomSkillTestConstants.EVENT_SHOULD_NOT_EXIST, 1);
                short usesAfter = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
                int leakedGuilds = CustomGuildRegistry.UnregisterAllForSkill(CustomSkillTestHarness.TestSkillA);
                if (usesAfter != usesBefore || leakedGuilds != 0)
                    Debug.LogWarning($"[{c.TestId}-Diag] Failed RegisterSkill leaked children: uses={usesBefore}->{usesAfter}, leakedGuilds={leakedGuilds}");
                CustomSkillTestHarness.Assert(usesAfter == usesBefore && leakedGuilds == 0,
                    $"{c.TestId}: Failed RegisterSkill must not register nested Triggers or Guilds", ref passed, ref total, failures);
            }
        }
        /// <summary>
        /// Section 1C: Verifies all four <see cref="CustomSkillTier"/> starting values, <c>Uses</c> reset on tier change,
        /// zero/negative <c>TallySkill</c> ignore guards, positive increments, and <see cref="short.MaxValue"/> overflow clamping.
        /// </summary>
        /// <param name="passed">Running count of passed assertions.</param>
        /// <param name="total">Running count of total assertions executed.</param>
        /// <param name="failures">Mutable list collecting failure messages.</param>
        private static void RunSection1C(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite01][1C] Testing all 4 skill tiers and TallySkill boundaries...");

            // 1C.1–1C.4: All 4 CustomSkillTier starting levels & Uses reset (table-driven)
            TierStartingValueCase[] tierCases = Suite01_RegistrationTables.TierCases;
            for (int i = 0; i != tierCases.Length; i++)
            {
                TierStartingValueCase c = tierCases[i];
                CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillA, c.Tier);
                CustomSkillTier actualTier = CustomSkillRegistry.GetSkillTier(CustomSkillTestHarness.TestSkillA);
                short actualLvl = CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA);
                short actualUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
                bool ok = actualTier == c.Tier && actualLvl == c.ExpectedLevel && (!c.ExpectUsesReset || actualUses == 0);
                if (!ok)
                    Debug.LogWarning($"[{c.TestId}-Diag] {c.Tier} tier mismatch: tier={actualTier}, level={actualLvl}/{c.ExpectedLevel}, uses={actualUses}");
                CustomSkillTestHarness.Assert(ok,
                    $"{c.TestId}: {c.Tier} tier starting value expected {c.ExpectedLevel}", ref passed, ref total, failures);
            }

            // 1C.5–1C.7: TallySkill zero, negative, positive, and short.MaxValue overflow boundaries (table-driven)
            TallyBoundaryCase[] tallyCases = Suite01_RegistrationTables.TallyCases;
            for (int i = 0; i != tallyCases.Length; i++)
            {
                TallyBoundaryCase c = tallyCases[i];
                CustomSkillRegistry.TallySkill(CustomSkillTestHarness.TestSkillA, c.Delta);
                short actualUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
                if (actualUses != c.ExpectedUses)
                    Debug.LogWarning($"[{c.TestId}-Diag] TallySkill({c.Delta}) yielded Uses={actualUses}/{c.ExpectedUses}.");
                CustomSkillTestHarness.Assert(actualUses == c.ExpectedUses,
                    $"{c.TestId}: {c.Description} (got {actualUses}/{c.ExpectedUses})", ref passed, ref total, failures);
            }

            // Leave Uses at 12 for downstream section 1D/1E round-trip checks
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 12;
        }
    }
}

