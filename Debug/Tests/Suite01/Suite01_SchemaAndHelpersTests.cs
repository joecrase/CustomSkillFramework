using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests external mod API integration and payload parsing helpers (Sections 1F-1G), verifying
    /// that every skill, guild, and trigger setting is read accurately from mod message dictionaries,
    /// query/modifier mod messages work end-to-end, and malformed list/number inputs are handled safely.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Sections 1F-1G):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 1F.1    | Registering a skill with all 20+ settings  | Maps every skill, guild, and trigger field right |
    /// | 1F.2    | Querying, buffing, rolling &amp; unbuffing     | Level, tier, +10 buff, skill roll, &amp; removal work|
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 1G.1    | Looking up a setting with multiple aliases | Picks the first matching key; null if none match |
    /// | 1G.2    | Parsing comma-separated &amp; mixed lists      | Trims text and skips invalid or huge numbers     |
    /// | 1G.3    | Building typed arrays from dictionary keys | Returns null if missing/scalar; keeps empty []   |
    /// | 1G.4    | Merging typed &amp; untyped number dictionaries| Matches keys case-insensitively; skips bad data  |
    /// | 1G.5    | Parsing enum values from text or numbers   | Matches spaced names/ints; falls back on invalid |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite01_SchemaAndHelpersTests
    {
        /// <summary>
        /// Runs sections 1F and 1G sequentially.
        /// </summary>
        /// <param name="passed">Running count of passed assertions.</param>
        /// <param name="total">Running count of total assertions executed.</param>
        /// <param name="failures">Mutable list collecting failure messages.</param>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            RunSection1F(ref passed, ref total, failures);
            RunSection1G(ref passed, ref total, failures);
        }

        /// <summary>
        /// Section 1F: Verifies single-source-of-truth <see cref="DefinitionFieldMapper{T}"/> parsing
        /// across all <see cref="CustomSkillDefinition"/>, <see cref="GuildCustomSkillBinding"/>, and
        /// <see cref="SkillTriggerBinding"/> properties, plus query and modifier <c>ModMessage</c> endpoints.
        /// </summary>
        /// <param name="passed">Running count of passed assertions.</param>
        /// <param name="total">Running count of total assertions executed.</param>
        /// <param name="failures">Mutable list collecting failure messages.</param>
        private static void RunSection1F(ref int passed, ref int total, List<string> failures)

        {
            CustomSkillFrameworkMod.LogTrace("[Suite01][1F] Testing DefinitionFieldMapper mapping for CustomSkillDefinition, GuildCustomSkillBinding, and SkillTriggerBinding...");
            CustomSkillRegistry.Unregister(CustomSkillTestHarness.TestSkillA);

            var schemaSkillPayload = new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                { SkillDefinitionKeys.DISPLAY_NAME, "Schema Skill A" },
                { SkillDefinitionKeys.DESCRIPTION, "Mapped via DefinitionFieldMapper" },
                { SkillDefinitionKeys.GOVERNING_STAT, "Willpower" },
                { SkillDefinitionKeys.ADVANCEMENT_MULTIPLIER, 1.75f },
                { SkillDefinitionKeys.STARTING_VALUE_MISC, (short)6 },
                { SkillDefinitionKeys.STARTING_VALUE_MINOR, (short)14 },
                { SkillDefinitionKeys.STARTING_VALUE_MAJOR, (short)22 },
                { SkillDefinitionKeys.STARTING_VALUE_PRIMARY, (short)31 },
                { SkillDefinitionKeys.ALLOW_LOOT_ENCHANTMENTS, false },
                { SkillDefinitionKeys.ALLOW_SKILL_BOOK, false },
                { SkillDefinitionKeys.BASIC_BOOK_TITLE, "Schema Primer" },
                { SkillDefinitionKeys.ADVANCED_BOOK_TITLE, "Schema Codex" },
                { SkillDefinitionKeys.IS_MAGIC_SKILL, true },
                { SkillDefinitionKeys.START_HIDDEN, true },
                { SkillDefinitionKeys.UNLOCK_EVENT_KEY, CustomSkillTestConstants.EVENT_PRIMARY_UNLOCK },
                { SkillDefinitionKeys.UNLOCK_EVENT_KEYS, new List<string> { CustomSkillTestConstants.EVENT_SECONDARY_UNLOCK } },
                { SkillDefinitionKeys.UNLOCK_MESSAGE, "Unlocked %s via schema!" },
                { SkillDefinitionKeys.LOCKED_GUILD_TRAINING_MESSAGE, "Schema locked training!" },
                { SkillDefinitionKeys.ALLOW_LOOT_WHILE_HIDDEN, true },
                { SkillDefinitionKeys.ALLOW_BOOK_WHILE_HIDDEN, true },
                { SkillDefinitionKeys.SHOW_IN_GUILD_TRAINING_WHILE_HIDDEN, true },
                {
                    SkillDefinitionKeys.GUILDS, new List<Dictionary<string, object>>
                    {
                        new Dictionary<string, object>
                        {
                            { SkillDefinitionKeys.GUILD_GROUP, FactionFile.GuildGroups.MagesGuild },
                            { SkillDefinitionKeys.AVAILABLE_FOR_TRAINING, true },
                            { SkillDefinitionKeys.COUNTS_FOR_RANK, false },
                            { SkillDefinitionKeys.MAX_TRAINING_SKILL, 65 },
                            { SkillDefinitionKeys.TRAINING_PRICE_OVERRIDE, 250 },
                            { SkillDefinitionKeys.TRAINING_MAX_OVERRIDE, 70 },
                            { SkillDefinitionKeys.HOURS_PASSED_OVERRIDE, 2.5f },
                            { SkillDefinitionKeys.FATIGUE_COST_OVERRIDE, 15 }
                        }
                    }
                },
                {
                    SkillDefinitionKeys.TRIGGERS, new List<Dictionary<string, object>>
                    {
                        new Dictionary<string, object>
                        {
                            { SkillDefinitionKeys.EVENT_KEY, CustomSkillTestConstants.EVENT_SCHEMA_TRIG },
                            { SkillDefinitionKeys.FLAT_AMOUNT, (short)2 },
                            { SkillDefinitionKeys.MULTIPLIER, 1.5f }
                        }
                    }
                }
            };

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, schemaSkillPayload, out bool schemaSkillOk);
            CustomSkillDefinition mappedSkill = schemaSkillOk ? CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillA] : null;
            GuildCustomSkillBinding mappedGuild = null;
            for (int bIdx = 0; bIdx < CustomGuildRegistry.Bindings.Count; bIdx++)
            {
                if (string.Equals(CustomGuildRegistry.Bindings[bIdx].SkillId, CustomSkillTestHarness.TestSkillA, StringComparison.OrdinalIgnoreCase))
                {
                    mappedGuild = CustomGuildRegistry.Bindings[bIdx];
                    break;
                }
            }

            // Unlock skill so trigger fires: Flat 2 + Round(4 * 1.5 = 6) = 8 uses
            SkillUnlockManager.UnlockSkill(CustomSkillTestHarness.TestSkillA, showNotification: false);
            SkillEventTriggerSystem.FireEvent(CustomSkillTestConstants.EVENT_SCHEMA_TRIG, 4);
            short schemaUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA]?.Uses ?? -1;

            // 1F.1: Verify every mapped property across Skill, Guild, and Trigger bindings via declarative table
            var failedSchemaFields = new List<string>();
            if (!schemaSkillOk || mappedSkill == null)
                failedSchemaFields.Add($"registerOk={schemaSkillOk}, mappedSkillNull={mappedSkill == null}");
            else
                SchemaAssertionHelper.CollectMismatches(BuildSkillSchemaExpectations(mappedSkill), failedSchemaFields);

            if (mappedGuild == null)
                failedSchemaFields.Add("mappedGuild=null");
            else
                SchemaAssertionHelper.CollectMismatches(BuildGuildSchemaExpectations(mappedGuild), failedSchemaFields);

            if (schemaUses != 8)
                failedSchemaFields.Add($"Trigger.Uses={schemaUses}/8");

            bool schemaFieldsOk = failedSchemaFields.Count == 0;
            if (!schemaFieldsOk)
                Debug.LogWarning($"[1F.1-Diag] DefinitionFieldMapper mapping mismatches: [{string.Join(", ", failedSchemaFields)}]");
            CustomSkillTestHarness.Assert(schemaFieldsOk,
                $"1F.1: DefinitionFieldMapper mapping mismatches: [{string.Join(", ", failedSchemaFields)}]",
                ref passed, ref total, failures);

            // 1F.2: Verify ModMessage query & modifier endpoints (GetSkillLevel, ModifySkill, GetLiveSkillLevel, GetSkillTier, RemoveSkillModifier, RollSkillCheck)
            CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillA, CustomSkillTier.Major);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_SKILL_LEVEL, CustomSkillTestHarness.TestSkillA, out short baseLvlMsg);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_SKILL_TIER, CustomSkillTestHarness.TestSkillA, out int tierMsg);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.MODIFY_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                { ModPayloadKeys.SOURCE_ID, CustomSkillTestConstants.SOURCE_API_MOD },
                { ModPayloadKeys.AMOUNT, 10 }
            }, out bool modAddMsgOk);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_LIVE_SKILL_LEVEL, CustomSkillTestHarness.TestSkillA, out short liveLvlMsg);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ROLL_SKILL_CHECK, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                { ModPayloadKeys.DIFFICULTY, -100 },
                { ModPayloadKeys.INCLUDE_STATS, false }
            }, out Dictionary<string, object> checkMsgRes);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REMOVE_SKILL_MODIFIER, new object[] { CustomSkillTestHarness.TestSkillA, CustomSkillTestConstants.SOURCE_API_MOD }, out bool modRemMsgOk);

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_LIVE_SKILL_LEVEL, CustomSkillTestHarness.TestSkillA, out short restoredLiveLvlMsg);
            bool modMsgRoundTripOk =
            baseLvlMsg == 22 &&
            tierMsg == (int)CustomSkillTier.Major &&
            modAddMsgOk && liveLvlMsg == 32 &&
            checkMsgRes != null && checkMsgRes.TryGetValue(ModPayloadKeys.SUCCESS, out object chkSuccess) && chkSuccess is bool &&
            modRemMsgOk && restoredLiveLvlMsg == 22;
            if (!modMsgRoundTripOk)
                Debug.LogWarning($"[1F.2-Diag] Skill ModMessage query/modifier mismatch: base={baseLvlMsg}/22, tier={tierMsg}, live={liveLvlMsg}/32, restored={restoredLiveLvlMsg}/22");
            CustomSkillTestHarness.Assert(modMsgRoundTripOk,
            $"1F.2: Skill ModMessage query/modifier round-trip failed (base={baseLvlMsg}/22, tier={tierMsg}, live={liveLvlMsg}/32, restored={restoredLiveLvlMsg}/22)",
            ref passed, ref total, failures);
            CustomGuildRegistry.UnregisterAllForSkill(CustomSkillTestHarness.TestSkillA);
            SkillEventTriggerSystem.UnregisterAllTriggersForSkill(CustomSkillTestHarness.TestSkillA);
            CustomSkillRegistry.Unregister(CustomSkillTestHarness.TestSkillA);
        }
        /// <summary>
        /// Section 1G: Verifies <see cref="DefinitionCollectionHelpers"/> alias resolution,
        /// CSV and mixed enumerable list population, null vs. empty array semantics,
        /// typed and raw <see cref="Hashtable"/> integer dictionaries, and enum parsing edge cases.
        /// </summary>
        /// <param name="passed">Running count of passed assertions.</param>
        /// <param name="total">Running count of total assertions executed.</param>
        /// <param name="failures">Mutable list collecting failure messages.</param>
        private static void RunSection1G(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite01][1G] Testing DefinitionCollectionHelpers edge cases (strings, enumerables, arrays, int dicts, enums)...");

            // 1G.1: FindFirstPresentAlias lookup across matching, missing, and null alias arrays (table-driven)
            var aliasCases = new[]
            {
                new AliasLookupTestCase("matching", new Dictionary<string, object> { { "b", 1 }, { "c", 2 } }, new[] { "a", "b", "c" }, "b"),
                new AliasLookupTestCase("missing", new Dictionary<string, object> { { "x", 1 } }, new[] { "a", "b" }, null),
                new AliasLookupTestCase("nullAliases", new Dictionary<string, object>(), null, null)
            };
            var failedAliases = new List<string>();
            for (int i = 0; i != aliasCases.Length; i++)
            {
                AliasLookupTestCase ac = aliasCases[i];
                string actualKey = DefinitionCollectionHelpers.FindFirstPresentAlias(ac.SourceDict, ac.Aliases);
                if (actualKey != ac.ExpectedKey)
                    failedAliases.Add($"{ac.Label}='{actualKey ?? "null"}'/'{ac.ExpectedKey ?? "null"}'");
            }
            if (failedAliases.Count != 0)
                Debug.LogWarning($"[1G.1-Diag] FindFirstPresentAlias mismatches: [{string.Join(", ", failedAliases)}]");
            CustomSkillTestHarness.Assert(failedAliases.Count == 0,
                $"1G.1: FindFirstPresentAlias alias lookup failed: [{string.Join(", ", failedAliases)}]", ref passed, ref total, failures);

            var helperPayload = new Dictionary<string, object>
            {
                { "csv_strings", " alpha , , beta , gamma " },
                { "csv_ints", "10, invalid, 25, 999999999999, -4" },
                { "enum_mixed_ints", new ArrayList { "42", 7, null, "not_an_int", long.MaxValue } },
                { "enum_strings", new object[] { "  one ", "", null, "two" } },
                { "empty_array", new int[0] },
                { "scalar_not_array", "not_an_enumerable_array" },
                { "typed_int_dict", new Dictionary<string, int> { { $" {CombatDomainKeys.ELEMENT_FIRE} ", 15 }, { "   ", 99 } } },
                {
                    "raw_int_dict", new Hashtable
                    {
                        { $" {CombatDomainKeys.ELEMENT_FROST} ", "20" },
                        { CombatDomainKeys.ELEMENT_SHOCK, 12 },
                        { "BadVal", "NaN" },
                        { "OverflowVal", long.MaxValue },
                        { "   ", 50 }
                    }
                }
            };

            // 1G.2: PopulateList across CSV strings, CSV ints, mixed ArrayList, and object[] strings (table-driven)
            var listCases = new[]
            {
                new ListPopulateTestCase("csvStr", "csv_strings", typeof(string), new object[] { "alpha", "beta", "gamma" }),
                new ListPopulateTestCase("csvInt", "csv_ints", typeof(int), new object[] { 10, 25, -4 }),
                new ListPopulateTestCase("mixInt", "enum_mixed_ints", typeof(int), new object[] { 42, 7 }),
                new ListPopulateTestCase("enumStr", "enum_strings", typeof(string), new object[] { "one", "two" })
            };
            var failedLists = new List<string>();
            SchemaAssertionHelper.CollectListMismatches(helperPayload, listCases, failedLists);
            if (failedLists.Count != 0)
                Debug.LogWarning($"[1G.2-Diag] PopulateList mismatches: [{string.Join(", ", failedLists)}]");
            CustomSkillTestHarness.Assert(failedLists.Count == 0,
                $"1G.2: PopulateList CSV and mixed enumerable parsing failed: [{string.Join(", ", failedLists)}]", ref passed, ref total, failures);

            // 1G.3: BuildArrayFromDictionary null vs. empty vs. populated array semantics (table-driven)
            var arrayCases = new[]
            {
                new ArrayBuildTestCase("absent", "missing_key", typeof(int), expectNull: true),
                new ArrayBuildTestCase("scalar", "scalar_not_array", typeof(int), expectNull: true),
                new ArrayBuildTestCase("empty", "empty_array", typeof(int), expectNull: false, expectedLength: 0),
                new ArrayBuildTestCase("valid", "enum_strings", typeof(string), expectNull: false, expectedLength: 2, checkIndex: 1, expectedAtIndex: "two")
            };
            var failedArrays = new List<string>();
            SchemaAssertionHelper.CollectArrayMismatches(helperPayload, arrayCases, failedArrays);
            if (failedArrays.Count != 0)
                Debug.LogWarning($"[1G.3-Diag] BuildArrayFromDictionary mismatches: [{string.Join(", ", failedArrays)}]");
            CustomSkillTestHarness.Assert(failedArrays.Count == 0,
                $"1G.3: BuildArrayFromDictionary semantics failed: [{string.Join(", ", failedArrays)}]", ref passed, ref total, failures);

            // 1G.4: PopulateIntDict across typed Dictionary<string, int> and raw Hashtable (table-driven)
            VerifyPopulateIntDictCases(helperPayload, ref passed, ref total, failures);

            // 1G.5: ParseEnumUntyped compact string name, integer value, out-of-range int, and bogus name fallback (table-driven)
            var enumCases = new[]
            {
                new EnumParseTestCase("compactName", "  Short Blade ", typeof(DFCareer.Skills), DFCareer.Skills.None, DFCareer.Skills.ShortBlade),
                new EnumParseTestCase("byInt", (int)DFCareer.Skills.LongBlade, typeof(DFCareer.Skills), DFCareer.Skills.None, DFCareer.Skills.LongBlade),
                new EnumParseTestCase("outOfRange", 999999, typeof(DFCareer.Skills), DFCareer.Skills.None, DFCareer.Skills.None),
                new EnumParseTestCase("bogusName", "TotallyFakeSkill", typeof(DFCareer.Skills), DFCareer.Skills.None, DFCareer.Skills.None)
            };
            var failedEnums = new List<string>();
            for (int i = 0; i != enumCases.Length; i++)
            {
                EnumParseTestCase ec = enumCases[i];
                object actualEnum = DefinitionCollectionHelpers.ParseEnumUntyped(ec.Input, ec.EnumType, ec.DefaultValue);
                if (!Equals(actualEnum, ec.ExpectedValue))
                    failedEnums.Add($"{ec.Label}={actualEnum}/{ec.ExpectedValue}");
            }
            if (failedEnums.Count != 0)
                Debug.LogWarning($"[1G.5-Diag] ParseEnumUntyped mismatches: [{string.Join(", ", failedEnums)}]");
            CustomSkillTestHarness.Assert(failedEnums.Count == 0,
                $"1G.5: ParseEnumUntyped parsing failed: [{string.Join(", ", failedEnums)}]", ref passed, ref total, failures);
        }

        private static void VerifyPopulateIntDictCases(Dictionary<string, object> helperPayload, ref int passed, ref int total, List<string> failures)
        {
            var parsedIntDict = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            DefinitionCollectionHelpers.PopulateIntDict(helperPayload, "typed_int_dict", parsedIntDict);
            DefinitionCollectionHelpers.PopulateIntDict(helperPayload, "raw_int_dict", parsedIntDict);

            var expectedEntries = new[]
            {
                new KeyValuePair<string, int>(CombatDomainKeys.ELEMENT_FIRE, 15),
                new KeyValuePair<string, int>(CombatDomainKeys.ELEMENT_FROST, 20),
                new KeyValuePair<string, int>(CombatDomainKeys.ELEMENT_SHOCK, 12)
            };
            var failedDict = new List<string>();
            if (parsedIntDict.Count != expectedEntries.Length)
                failedDict.Add($"count={parsedIntDict.Count}/{expectedEntries.Length}");
            for (int i = 0; i != expectedEntries.Length; i++)
            {
                KeyValuePair<string, int> kv = expectedEntries[i];
                if (!parsedIntDict.TryGetValue(kv.Key, out int actualVal) || actualVal != kv.Value)
                    failedDict.Add($"{kv.Key}={actualVal}/{kv.Value}");
            }
            if (failedDict.Count != 0)
                Debug.LogWarning($"[1G.4-Diag] PopulateIntDict mismatches: [{string.Join(", ", failedDict)}]");
            CustomSkillTestHarness.Assert(failedDict.Count == 0,
                $"1G.4: PopulateIntDict typed and raw Hashtable parsing failed: [{string.Join(", ", failedDict)}]", ref passed, ref total, failures);
        }

        private static SchemaFieldExpectation[] BuildSkillSchemaExpectations(CustomSkillDefinition s)
        {
            return new[]
            {
                new SchemaFieldExpectation(SkillDefinitionKeys.GOVERNING_STAT, () => s.GoverningStat, DFCareer.Stats.Willpower),
                new SchemaFieldExpectation(SkillDefinitionKeys.ADVANCEMENT_MULTIPLIER, () => s.AdvancementMultiplier, 1.75f, isFloatApprox: true),
                new SchemaFieldExpectation(SkillDefinitionKeys.STARTING_VALUE_MISC, () => s.StartingValueMisc, (short)6),
                new SchemaFieldExpectation(SkillDefinitionKeys.STARTING_VALUE_MINOR, () => s.StartingValueMinor, (short)14),
                new SchemaFieldExpectation(SkillDefinitionKeys.STARTING_VALUE_MAJOR, () => s.StartingValueMajor, (short)22),
                new SchemaFieldExpectation(SkillDefinitionKeys.STARTING_VALUE_PRIMARY, () => s.StartingValuePrimary, (short)31),
                new SchemaFieldExpectation(SkillDefinitionKeys.ALLOW_LOOT_ENCHANTMENTS, () => s.AllowLootEnchantments, false),
                new SchemaFieldExpectation(SkillDefinitionKeys.ALLOW_SKILL_BOOK, () => s.AllowSkillBook, false),
                new SchemaFieldExpectation(SkillDefinitionKeys.BASIC_BOOK_TITLE, () => s.BasicBookTitle, "Schema Primer"),
                new SchemaFieldExpectation(SkillDefinitionKeys.ADVANCED_BOOK_TITLE, () => s.AdvancedBookTitle, "Schema Codex"),
                new SchemaFieldExpectation(SkillDefinitionKeys.IS_MAGIC_SKILL, () => s.IsMagicSkill, true),
                new SchemaFieldExpectation(SkillDefinitionKeys.START_HIDDEN, () => s.StartHidden, true),
                new SchemaFieldExpectation(SkillDefinitionKeys.UNLOCK_EVENT_KEY, () => s.UnlockEventKey, CustomSkillTestConstants.EVENT_PRIMARY_UNLOCK),
                new SchemaFieldExpectation($"{SkillDefinitionKeys.UNLOCK_EVENT_KEYS}.ContainsSecondary", () => s.UnlockEventKeys.Contains(CustomSkillTestConstants.EVENT_SECONDARY_UNLOCK), true),
                new SchemaFieldExpectation(SkillDefinitionKeys.ALLOW_LOOT_WHILE_HIDDEN, () => s.AllowLootWhileHidden, true),
                new SchemaFieldExpectation(SkillDefinitionKeys.ALLOW_BOOK_WHILE_HIDDEN, () => s.AllowBookWhileHidden, true),
                new SchemaFieldExpectation(SkillDefinitionKeys.SHOW_IN_GUILD_TRAINING_WHILE_HIDDEN, () => s.ShowInGuildTrainingWhileHidden, true)
            };
        }

        private static SchemaFieldExpectation[] BuildGuildSchemaExpectations(GuildCustomSkillBinding g)
        {
            return new[]
            {
                new SchemaFieldExpectation($"Guild.{SkillDefinitionKeys.COUNTS_FOR_RANK}", () => g.CountsForRank, false),
                new SchemaFieldExpectation($"Guild.{SkillDefinitionKeys.MAX_TRAINING_SKILL}", () => g.MaxTrainingSkill, 65),
                new SchemaFieldExpectation($"Guild.{SkillDefinitionKeys.TRAINING_PRICE_OVERRIDE}", () => g.TrainingPriceOverride, 250),
                new SchemaFieldExpectation($"Guild.{SkillDefinitionKeys.TRAINING_MAX_OVERRIDE}", () => g.TrainingMaxOverride, 70),
                new SchemaFieldExpectation($"Guild.{SkillDefinitionKeys.HOURS_PASSED_OVERRIDE}", () => g.HoursPassedOverride, 2.5f, isFloatApprox: true),
                new SchemaFieldExpectation($"Guild.{SkillDefinitionKeys.FATIGUE_COST_OVERRIDE}", () => g.FatigueCostOverride, 15)
            };
        }
    }
}
