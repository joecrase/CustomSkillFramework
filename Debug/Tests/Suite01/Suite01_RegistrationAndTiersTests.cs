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
        private const string EVENT_INLINE_TRIG = "CSF.SelfTest.InlineTrig";
        private const string EVENT_SHOULD_NOT_EXIST = "CSF.SelfTest.ShouldNotExist";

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

            // 1A.1: Direct C# rejection guard for null definition
            bool nullOk = CustomSkillRegistry.Register(null);
            if (nullOk)
                Debug.LogWarning("[1A.1-Diag] Register(null) unexpectedly returned true.");
            CustomSkillTestHarness.Assert(!nullOk,
                "1A.1: Register(null) should fail", ref passed, ref total, failures);

            // 1A.2: Direct C# rejection guards for empty and whitespace-only SkillIds
            bool emptyOk = CustomSkillRegistry.Register(new CustomSkillDefinition { SkillId = "", DisplayName = "EmptyId" });
            if (emptyOk)
                Debug.LogWarning("[1A.2-Diag] Register with empty SkillId unexpectedly returned true.");
            CustomSkillTestHarness.Assert(!emptyOk,
                "1A.2: Register with empty SkillId should fail", ref passed, ref total, failures);

            bool wsOk = CustomSkillRegistry.Register(new CustomSkillDefinition { SkillId = "   ", DisplayName = "WhitespaceId" });
            if (wsOk)
                Debug.LogWarning("[1A.2-Diag] Register with whitespace SkillId unexpectedly returned true.");
            CustomSkillTestHarness.Assert(!wsOk,
                "1A.2: Register with whitespace SkillId should fail", ref passed, ref total, failures);

            // 1A.3: ModMessage rejection guard for non-dictionary/non-definition payloads
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, 12345, out bool badPayloadOk);
            if (badPayloadOk)
                Debug.LogWarning("[1A.3-Diag] RegisterSkill with int payload (12345) unexpectedly succeeded.");
            CustomSkillTestHarness.Assert(!badPayloadOk,
                "1A.3: RegisterSkill with non-dictionary/non-definition payload should fail", ref passed, ref total, failures);

            // 1A.4: GoverningStat.None in C# and invalid stat string in dict should default to Intelligence
            bool noneStatCsOk = CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillA,
                DisplayName = "None Stat CS Skill",
                GoverningStat = DFCareer.Stats.None
            });
            DFCareer.Stats parsedNoneStat = noneStatCsOk && CustomSkillRegistry.Definitions.TryGetValue(CustomSkillTestHarness.TestSkillA, out CustomSkillDefinition defNone)
                ? defNone.GoverningStat : DFCareer.Stats.None;
            if (!noneStatCsOk || parsedNoneStat != DFCareer.Stats.Intelligence)
                Debug.LogWarning($"[1A.4-Diag] GoverningStat.None fallback mismatch: ok={noneStatCsOk}, stat={parsedNoneStat}");
            CustomSkillTestHarness.Assert(noneStatCsOk && parsedNoneStat == DFCareer.Stats.Intelligence,
                "1A.4: Register with GoverningStat.None should warn, default to Intelligence, and succeed", ref passed, ref total, failures);
            CustomSkillRegistry.Unregister(CustomSkillTestHarness.TestSkillA);

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                { SkillDefinitionKeys.DISPLAY_NAME, "Bogus Stat Skill" },
                { SkillDefinitionKeys.GOVERNING_STAT, "NotARealStat" }
            }, out bool bogusStatOk);
            DFCareer.Stats parsedBogusStat = bogusStatOk && CustomSkillRegistry.Definitions.TryGetValue(CustomSkillTestHarness.TestSkillA, out CustomSkillDefinition defBogus)
                ? defBogus.GoverningStat : DFCareer.Stats.None;
            if (!bogusStatOk || parsedBogusStat != DFCareer.Stats.Intelligence)
                Debug.LogWarning($"[1A.4-Diag] Bogus GoverningStat fallback mismatch: ok={bogusStatOk}, stat={parsedBogusStat}");
            CustomSkillTestHarness.Assert(bogusStatOk && parsedBogusStat == DFCareer.Stats.Intelligence,
                "1A.4: RegisterSkill with invalid GoverningStat string should warn, default to Intelligence, and succeed", ref passed, ref total, failures);
            CustomSkillRegistry.Unregister(CustomSkillTestHarness.TestSkillA);

            // 1A.5: Omitting GoverningStat in dictionary payload should default to Intelligence
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                { SkillDefinitionKeys.DISPLAY_NAME, "Default Stat Skill" }
            }, out bool omittedStatOk);
            DFCareer.Stats parsedOmittedStat = omittedStatOk && CustomSkillRegistry.Definitions.TryGetValue(CustomSkillTestHarness.TestSkillA, out CustomSkillDefinition defOmitted)
                ? defOmitted.GoverningStat : DFCareer.Stats.None;
            if (!omittedStatOk || parsedOmittedStat != DFCareer.Stats.Intelligence)
                Debug.LogWarning($"[1A.5-Diag] Omitted GoverningStat fallback mismatch: ok={omittedStatOk}, stat={parsedOmittedStat}");
            CustomSkillTestHarness.Assert(omittedStatOk && parsedOmittedStat == DFCareer.Stats.Intelligence,
                "1A.5: RegisterSkill without GoverningStat should warn, default to Intelligence, and succeed", ref passed, ref total, failures);
            CustomSkillRegistry.Unregister(CustomSkillTestHarness.TestSkillA);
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

            // 1B.1: Full dictionary payload with lowercase stat string, custom starting values, inline trigger, and inline guild binding
            var fullPayloadA = new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                { SkillDefinitionKeys.DISPLAY_NAME, "CSF SelfTest Skill A" },
                { SkillDefinitionKeys.GOVERNING_STAT, "agility" },
                { SkillDefinitionKeys.ADVANCEMENT_MULTIPLIER, 1.5f },
                { SkillDefinitionKeys.STARTING_VALUE_MISC, (short)7 },
                { SkillDefinitionKeys.STARTING_VALUE_MINOR, (short)16 },
                { SkillDefinitionKeys.STARTING_VALUE_MAJOR, (short)24 },
                { SkillDefinitionKeys.STARTING_VALUE_PRIMARY, (short)33 },
                {
                    SkillDefinitionKeys.TRIGGERS, new List<Dictionary<string, object>>
                    {
                        new Dictionary<string, object>
                        {
                            { SkillDefinitionKeys.EVENT_KEY, EVENT_INLINE_TRIG },
                            { SkillDefinitionKeys.FLAT_AMOUNT, (short)3 }
                        }
                    }
                },
                {
                    SkillDefinitionKeys.GUILDS, new List<Dictionary<string, object>>
                    {
                        new Dictionary<string, object>
                        {
                            { SkillDefinitionKeys.GUILD_GROUP, FactionFile.GuildGroups.MagesGuild },
                            { SkillDefinitionKeys.AVAILABLE_FOR_TRAINING, true },
                            { SkillDefinitionKeys.COUNTS_FOR_RANK, true }
                        }
                    }
                }
            };

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, fullPayloadA, out bool regOkA);
            DFCareer.Stats actualStatA = regOkA ? CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillA].GoverningStat : DFCareer.Stats.None;
            if (!regOkA || actualStatA != DFCareer.Stats.Agility)
                Debug.LogWarning($"[1B.1-Diag] fullPayloadA registration/stat mismatch: ok={regOkA}, stat={actualStatA} (expected Agility).");
            CustomSkillTestHarness.Assert(regOkA,
                "1B.1: RegisterSkill ModMessage failed for valid full payload", ref passed, ref total, failures);
            CustomSkillTestHarness.Assert(actualStatA == DFCareer.Stats.Agility,
                "1B.1: String GoverningStat ('agility') did not parse to DFCareer.Stats.Agility", ref passed, ref total, failures);

            // 1B.2: Verify inline trigger fires and increments Uses by +3
            SkillEventTriggerSystem.FireEvent(EVENT_INLINE_TRIG, 1);
            short usesAfterInlineTrig = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            if (usesAfterInlineTrig != 3)
                Debug.LogWarning($"[1B.2-Diag] Inline trigger expected +3 uses, got {usesAfterInlineTrig}.");
            CustomSkillTestHarness.Assert(usesAfterInlineTrig == 3,
                $"1B.2: Inline trigger did not fire (+3 uses expected, got {usesAfterInlineTrig})", ref passed, ref total, failures);

            // 1B.3: Verify inline Mages Guild binding registers and unregisters cleanly
            int unregisteredGuildsA = CustomGuildRegistry.UnregisterAllForSkill(CustomSkillTestHarness.TestSkillA);
            if (unregisteredGuildsA != 1)
                Debug.LogWarning($"[1B.3-Diag] Expected 1 inline guild binding for TestSkillA, unregistered {unregisteredGuildsA}.");
            CustomSkillTestHarness.Assert(unregisteredGuildsA == 1,
                "1B.3: Inline guild binding was not registered", ref passed, ref total, failures);

            // 1B.4 & 1B.5: Integer GoverningStat coercion + omitted DisplayName fallback + string-list Guilds
            var payloadB = new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillB },
                { SkillDefinitionKeys.GOVERNING_STAT, (int)DFCareer.Stats.Endurance },
                { SkillDefinitionKeys.GUILDS, new List<string> { "Fighters Guild" } }
            };
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, payloadB, out bool regOkB);
            CustomSkillDefinition defB = regOkB ? CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillB] : null;
            bool payloadBValid = regOkB && defB != null &&
                defB.GoverningStat == DFCareer.Stats.Endurance &&
                defB.DisplayName == CustomSkillTestHarness.TestSkillB;
            if (!payloadBValid)
                Debug.LogWarning($"[1B.4-Diag] payloadB coercion mismatch: ok={regOkB}, stat={defB?.GoverningStat}, displayName='{defB?.DisplayName ?? "null"}'");
            CustomSkillTestHarness.Assert(payloadBValid,
                "1B.4: Int GoverningStat or DisplayName fallback to SkillId failed", ref passed, ref total, failures);

            int unregisteredGuildsB = CustomGuildRegistry.UnregisterAllForSkill(CustomSkillTestHarness.TestSkillB);
            if (unregisteredGuildsB != 1)
                Debug.LogWarning($"[1B.5-Diag] Expected 1 Fighters Guild binding for TestSkillB, unregistered {unregisteredGuildsB}.");
            CustomSkillTestHarness.Assert(unregisteredGuildsB == 1,
                "1B.5: Inline string list Guilds did not register Fighters Guild binding", ref passed, ref total, failures);

            // 1B.6: Duplicate SkillId (case-insensitive) rejection + atomic rollback of nested Triggers/Guilds
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA.ToLowerInvariant() },
                { SkillDefinitionKeys.DISPLAY_NAME, "Unique Name But Dup Id" },
                { SkillDefinitionKeys.GOVERNING_STAT, DFCareer.Stats.Luck },
                {
                    SkillDefinitionKeys.TRIGGERS, new List<Dictionary<string, object>>
                    {
                        new Dictionary<string, object> { { SkillDefinitionKeys.EVENT_KEY, EVENT_SHOULD_NOT_EXIST }, { SkillDefinitionKeys.FLAT_AMOUNT, (short)99 } }
                    }
                },
                { SkillDefinitionKeys.GUILDS, new List<string> { "Mages Guild" } }
            }, out bool dupIdOk);
            short usesBeforeRejectedFire = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            SkillEventTriggerSystem.FireEvent(EVENT_SHOULD_NOT_EXIST, 1);
            short usesAfterRejectedFire = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            int leakedGuilds = CustomGuildRegistry.UnregisterAllForSkill(CustomSkillTestHarness.TestSkillA);
            if (dupIdOk || usesAfterRejectedFire != usesBeforeRejectedFire || leakedGuilds != 0)
                Debug.LogWarning($"[1B.6-Diag] Duplicate SkillId atomic check failed: dupIdOk={dupIdOk}, usesBefore={usesBeforeRejectedFire}, usesAfter={usesAfterRejectedFire}, leakedGuilds={leakedGuilds}");
            CustomSkillTestHarness.Assert(!dupIdOk,
                "1B.6: Duplicate SkillId (case-insensitive) should fail", ref passed, ref total, failures);
            CustomSkillTestHarness.Assert(usesAfterRejectedFire == usesBeforeRejectedFire && leakedGuilds == 0,
                "1B.6: Failed RegisterSkill must not register nested Triggers or Guilds", ref passed, ref total, failures);

            // 1B.7: Duplicate DisplayName (case-insensitive) across distinct SkillId rejection
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestHiddenSkill },
                { SkillDefinitionKeys.DISPLAY_NAME, "csf selftest skill a" },
                { SkillDefinitionKeys.GOVERNING_STAT, DFCareer.Stats.Personality }
            }, out bool dupNameOk);
            if (dupNameOk)
                Debug.LogWarning("[1B.7-Diag] Duplicate DisplayName (case-insensitive) unexpectedly succeeded.");
            CustomSkillTestHarness.Assert(!dupNameOk,
                "1B.7: Duplicate DisplayName (case-insensitive) across different SkillId should fail", ref passed, ref total, failures);

            // 1B.8: Case-insensitive FindDefinition lookup by SkillId, DisplayName, and unknown key
            bool lookupOk = CustomSkillRegistry.FindDefinition(CustomSkillTestHarness.TestSkillA) != null &&
                CustomSkillRegistry.FindDefinition("CSF SELFTEST SKILL A") != null &&
                CustomSkillRegistry.FindDefinition("NonExistentSkillXYZ") == null;
            if (!lookupOk)
                Debug.LogWarning("[1B.8-Diag] FindDefinition lookup by ID/DisplayName/Unknown returned unexpected results.");
            CustomSkillTestHarness.Assert(lookupOk,
            "1B.8: FindDefinition lookup by ID/DisplayName failed", ref passed, ref total, failures);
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

            // 1C.1: Miscellaneous -> 7
            CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillA, CustomSkillTier.Miscellaneous);
            CustomSkillTier miscTier = CustomSkillRegistry.GetSkillTier(CustomSkillTestHarness.TestSkillA);
            short miscLvl = CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA);
            if (miscTier != CustomSkillTier.Miscellaneous || miscLvl != 7)
                Debug.LogWarning($"[1C.1-Diag] Miscellaneous tier mismatch: tier={miscTier}, level={miscLvl} (expected 7).");
            CustomSkillTestHarness.Assert(miscTier == CustomSkillTier.Miscellaneous && miscLvl == 7,
                "1C.1: Miscellaneous tier starting value expected 7", ref passed, ref total, failures);

            // 1C.2: Minor -> 16
            CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillA, CustomSkillTier.Minor);
            CustomSkillTier minorTier = CustomSkillRegistry.GetSkillTier(CustomSkillTestHarness.TestSkillA);
            short minorLvl = CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA);
            if (minorTier != CustomSkillTier.Minor || minorLvl != 16)
                Debug.LogWarning($"[1C.2-Diag] Minor tier mismatch: tier={minorTier}, level={minorLvl} (expected 16).");
            CustomSkillTestHarness.Assert(minorTier == CustomSkillTier.Minor && minorLvl == 16,
                "1C.2: Minor tier starting value expected 16", ref passed, ref total, failures);

            // 1C.3: Major -> 24
            CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillA, CustomSkillTier.Major);
            CustomSkillTier majorTier = CustomSkillRegistry.GetSkillTier(CustomSkillTestHarness.TestSkillA);
            short majorLvl = CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA);
            if (majorTier != CustomSkillTier.Major || majorLvl != 24)
                Debug.LogWarning($"[1C.3-Diag] Major tier mismatch: tier={majorTier}, level={majorLvl} (expected 24).");
            CustomSkillTestHarness.Assert(majorTier == CustomSkillTier.Major && majorLvl == 24,
                "1C.3: Major tier starting value expected 24", ref passed, ref total, failures);

            // 1C.4: Primary -> 33 and Uses reset to 0
            CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillA, CustomSkillTier.Primary);
            CustomSkillTier primTier = CustomSkillRegistry.GetSkillTier(CustomSkillTestHarness.TestSkillA);
            short primLvl = CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA);
            short primUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            if (primTier != CustomSkillTier.Primary || primLvl != 33 || primUses != 0)
                Debug.LogWarning($"[1C.4-Diag] Primary tier mismatch: tier={primTier}, level={primLvl} (expected 33), uses={primUses} (expected 0).");
            CustomSkillTestHarness.Assert(primTier == CustomSkillTier.Primary && primLvl == 33 && primUses == 0,
                "1C.4: Primary tier starting value expected 33 and Uses reset to 0", ref passed, ref total, failures);

            // 1C.5: Zero and negative TallySkill amounts must be ignored
            ModManager.Instance.SendModMessage(CustomSkillFrameworkMod.ModTitle, ModMessageNames.TALLY_SKILL, new object[] { CustomSkillTestHarness.TestSkillA, (short)0 });
            ModManager.Instance.SendModMessage(CustomSkillFrameworkMod.ModTitle, ModMessageNames.TALLY_SKILL, new object[] { CustomSkillTestHarness.TestSkillA, (short)-10 });
            short usesAfterIgnored = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            if (usesAfterIgnored != 0)
                Debug.LogWarning($"[1C.5-Diag] Zero/negative TallySkill altered Uses to {usesAfterIgnored} (expected 0).");
            CustomSkillTestHarness.Assert(usesAfterIgnored == 0,
                "1C.5: TallySkill with 0 or negative amount should be ignored", ref passed, ref total, failures);

            // 1C.6: Positive TallySkill increment
            ModManager.Instance.SendModMessage(CustomSkillFrameworkMod.ModTitle, ModMessageNames.TALLY_SKILL, new object[] { CustomSkillTestHarness.TestSkillA, (short)12 });
            short usesAfterAdd = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            if (usesAfterAdd != 12)
                Debug.LogWarning($"[1C.6-Diag] TallySkill(+12) yielded Uses={usesAfterAdd} (expected 12).");
            CustomSkillTestHarness.Assert(usesAfterAdd == 12,
                "1C.6: TallySkill(+12) did not set Uses to 12", ref passed, ref total, failures);

            // 1C.7: Overflow TallySkill clamp to short.MaxValue
            ModManager.Instance.SendModMessage(CustomSkillFrameworkMod.ModTitle, ModMessageNames.TALLY_SKILL, new object[] { CustomSkillTestHarness.TestSkillA, short.MaxValue });
            short usesAfterOverflow = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            if (usesAfterOverflow != short.MaxValue)
                Debug.LogWarning($"[1C.7-Diag] TallySkill overflow yielded Uses={usesAfterOverflow} (expected {short.MaxValue}).");
            CustomSkillTestHarness.Assert(usesAfterOverflow == short.MaxValue,
                $"1C.7: TallySkill overflow expected clamped to {short.MaxValue}, got {usesAfterOverflow}", ref passed, ref total, failures);

            // Leave Uses at 12 for downstream section 1D/1E round-trip checks
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 12;
        }
    }
}

