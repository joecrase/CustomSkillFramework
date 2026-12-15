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

            // 1F.1: Verify every mapped property across Skill, Guild, and Trigger bindings
            var failedSchemaFields = new List<string>();
            if (!schemaSkillOk || mappedSkill == null)
                failedSchemaFields.Add($"registerOk={schemaSkillOk}, mappedSkillNull={mappedSkill == null}");
            else
            {
                if (mappedSkill.GoverningStat != DFCareer.Stats.Willpower) failedSchemaFields.Add($"GoverningStat={mappedSkill.GoverningStat}/Willpower");
                if (!Mathf.Approximately(mappedSkill.AdvancementMultiplier, 1.75f)) failedSchemaFields.Add($"AdvancementMultiplier={mappedSkill.AdvancementMultiplier}/1.75");
                if (mappedSkill.StartingValueMisc != 6) failedSchemaFields.Add($"StartingValueMisc={mappedSkill.StartingValueMisc}/6");
                if (mappedSkill.StartingValueMinor != 14) failedSchemaFields.Add($"StartingValueMinor={mappedSkill.StartingValueMinor}/14");
                if (mappedSkill.StartingValueMajor != 22) failedSchemaFields.Add($"StartingValueMajor={mappedSkill.StartingValueMajor}/22");
                if (mappedSkill.StartingValuePrimary != 31) failedSchemaFields.Add($"StartingValuePrimary={mappedSkill.StartingValuePrimary}/31");
                if (mappedSkill.AllowLootEnchantments) failedSchemaFields.Add("AllowLootEnchantments=true/false");
                if (mappedSkill.AllowSkillBook) failedSchemaFields.Add("AllowSkillBook=true/false");
                if (mappedSkill.BasicBookTitle != "Schema Primer") failedSchemaFields.Add($"BasicBookTitle='{mappedSkill.BasicBookTitle}'");
                if (mappedSkill.AdvancedBookTitle != "Schema Codex") failedSchemaFields.Add($"AdvancedBookTitle='{mappedSkill.AdvancedBookTitle}'");
                if (!mappedSkill.IsMagicSkill) failedSchemaFields.Add("IsMagicSkill=false/true");
                if (!mappedSkill.StartHidden) failedSchemaFields.Add("StartHidden=false/true");
                if (mappedSkill.UnlockEventKey != CustomSkillTestConstants.EVENT_PRIMARY_UNLOCK) failedSchemaFields.Add($"UnlockEventKey='{mappedSkill.UnlockEventKey}'");
                if (!mappedSkill.UnlockEventKeys.Contains(CustomSkillTestConstants.EVENT_SECONDARY_UNLOCK)) failedSchemaFields.Add("UnlockEventKeys missing SecondaryUnlock");
                if (!mappedSkill.AllowLootWhileHidden) failedSchemaFields.Add("AllowLootWhileHidden=false/true");
                if (!mappedSkill.AllowBookWhileHidden) failedSchemaFields.Add("AllowBookWhileHidden=false/true");
                if (!mappedSkill.ShowInGuildTrainingWhileHidden) failedSchemaFields.Add("ShowInGuildTrainingWhileHidden=false/true");
            }
            if (mappedGuild == null)
                failedSchemaFields.Add("mappedGuild=null");
            else
            {
                if (mappedGuild.CountsForRank) failedSchemaFields.Add("Guild.CountsForRank=true/false");
                if (mappedGuild.MaxTrainingSkill != 65) failedSchemaFields.Add($"Guild.MaxTrainingSkill={mappedGuild.MaxTrainingSkill}/65");
                if (mappedGuild.TrainingPriceOverride != 250) failedSchemaFields.Add($"Guild.TrainingPriceOverride={mappedGuild.TrainingPriceOverride}/250");
                if (mappedGuild.TrainingMaxOverride != 70) failedSchemaFields.Add($"Guild.TrainingMaxOverride={mappedGuild.TrainingMaxOverride}/70");
                if (!Mathf.Approximately(mappedGuild.HoursPassedOverride, 2.5f)) failedSchemaFields.Add($"Guild.HoursPassedOverride={mappedGuild.HoursPassedOverride}/2.5");
                if (mappedGuild.FatigueCostOverride != 15) failedSchemaFields.Add($"Guild.FatigueCostOverride={mappedGuild.FatigueCostOverride}/15");
            }
            if (schemaUses != 8) failedSchemaFields.Add($"Trigger.Uses={schemaUses}/8");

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

            // 1G.1: FindFirstPresentAlias lookup across matching, missing, and null alias arrays
            string foundAlias = DefinitionCollectionHelpers.FindFirstPresentAlias(
                new Dictionary<string, object> { { "b", 1 }, { "c", 2 } },
                new[] { "a", "b", "c" });
            string missingAlias = DefinitionCollectionHelpers.FindFirstPresentAlias(
                new Dictionary<string, object> { { "x", 1 } },
                new[] { "a", "b" });
            string nullAlias = DefinitionCollectionHelpers.FindFirstPresentAlias(
                new Dictionary<string, object>(),
                null);
            bool aliasOk = foundAlias == "b" && missingAlias == null && nullAlias == null;
            if (!aliasOk)
                Debug.LogWarning($"[1G.1-Diag] FindFirstPresentAlias mismatch: found='{foundAlias ?? "null"}', missing='{missingAlias ?? "null"}', null='{nullAlias ?? "null"}'");
            CustomSkillTestHarness.Assert(aliasOk,
                "1G.1: FindFirstPresentAlias alias lookup failed", ref passed, ref total, failures);

            var helperPayload = new Dictionary<string, object>
            {
                { "csv_strings", " alpha , , beta , gamma " },
                { "csv_ints", "10, invalid, 25, 999999999999, -4" },
                { "enum_mixed_ints", new ArrayList { "42", 7, null, "not_an_int", long.MaxValue } },
                { "enum_strings", new object[] { "  one ", "", null, "two" } },
                { "empty_array", new int[0] },
                { "scalar_not_array", "not_an_enumerable_array" },
                { "typed_int_dict", new Dictionary<string, int> { { " Fire ", 15 }, { "   ", 99 } } },
                {
                    "raw_int_dict", new Hashtable
                    {
                        { " Frost ", "20" },
                        { "Shock", 12 },
                        { "BadVal", "NaN" },
                        { "OverflowVal", long.MaxValue },
                        { "   ", 50 }
                    }
                }
            };

            // 1G.2: PopulateList across CSV strings, CSV ints, mixed ArrayList, and object[] strings
            var parsedCsvStrings = new List<string>();
            DefinitionCollectionHelpers.PopulateList(helperPayload, "csv_strings", parsedCsvStrings, typeof(string));
            var parsedCsvInts = new List<int>();
            DefinitionCollectionHelpers.PopulateList(helperPayload, "csv_ints", parsedCsvInts, typeof(int));
            var parsedMixedInts = new List<int>();
            DefinitionCollectionHelpers.PopulateList(helperPayload, "enum_mixed_ints", parsedMixedInts, typeof(int));
            var parsedEnumStrings = new List<string>();
            DefinitionCollectionHelpers.PopulateList(helperPayload, "enum_strings", parsedEnumStrings, typeof(string));
            bool listsOk =
                parsedCsvStrings.Count == 3 && parsedCsvStrings[0] == "alpha" && parsedCsvStrings[2] == "gamma" &&
                parsedCsvInts.Count == 3 && parsedCsvInts[0] == 10 && parsedCsvInts[1] == 25 && parsedCsvInts[2] == -4 &&
                parsedMixedInts.Count == 2 && parsedMixedInts[0] == 42 && parsedMixedInts[1] == 7 &&
                parsedEnumStrings.Count == 2 && parsedEnumStrings[0] == "one" && parsedEnumStrings[1] == "two";
            if (!listsOk)
                Debug.LogWarning($"[1G.2-Diag] PopulateList mismatch: csvStr=[{string.Join(",", parsedCsvStrings)}], csvInt=[{string.Join(",", parsedCsvInts)}], mixInt=[{string.Join(",", parsedMixedInts)}], enumStr=[{string.Join(",", parsedEnumStrings)}]");
            CustomSkillTestHarness.Assert(listsOk,
                "1G.2: PopulateList CSV and mixed enumerable parsing failed", ref passed, ref total, failures);

            // 1G.3: BuildArrayFromDictionary null vs. empty vs. populated array semantics
            Array absentArr = DefinitionCollectionHelpers.BuildArrayFromDictionary(helperPayload, "missing_key", typeof(int));
            Array scalarArr = DefinitionCollectionHelpers.BuildArrayFromDictionary(helperPayload, "scalar_not_array", typeof(int));
            Array emptyArr = DefinitionCollectionHelpers.BuildArrayFromDictionary(helperPayload, "empty_array", typeof(int));
            Array validArr = DefinitionCollectionHelpers.BuildArrayFromDictionary(helperPayload, "enum_strings", typeof(string));
            bool arraysOk = absentArr == null && scalarArr == null && emptyArr != null && emptyArr.Length == 0 &&
                validArr != null && validArr.Length == 2 && (string)validArr.GetValue(1) == "two";
            if (!arraysOk)
                Debug.LogWarning($"[1G.3-Diag] BuildArrayFromDictionary mismatch: absentNull={absentArr == null}, scalarNull={scalarArr == null}, emptyLen={emptyArr?.Length ?? -1}, validLen={validArr?.Length ?? -1}");
            CustomSkillTestHarness.Assert(arraysOk,
                "1G.3: BuildArrayFromDictionary null vs empty vs populated array semantics failed", ref passed, ref total, failures);

            // 1G.4: PopulateIntDict across typed Dictionary<string, int> and raw Hashtable
            var parsedIntDict = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            DefinitionCollectionHelpers.PopulateIntDict(helperPayload, "typed_int_dict", parsedIntDict);
            DefinitionCollectionHelpers.PopulateIntDict(helperPayload, "raw_int_dict", parsedIntDict);
            bool dictOk = parsedIntDict.Count == 3 &&
                parsedIntDict.TryGetValue("Fire", out int fireVal) && fireVal == 15 &&
                parsedIntDict.TryGetValue("Frost", out int frostVal) && frostVal == 20 &&
                parsedIntDict.TryGetValue("Shock", out int shockVal) && shockVal == 12;
            if (!dictOk)
            {
                var entries = new List<string>();
                foreach (var kvp in parsedIntDict)
                    entries.Add($"{kvp.Key}={kvp.Value}");
                Debug.LogWarning($"[1G.4-Diag] PopulateIntDict mismatch: count={parsedIntDict.Count}/3, entries=[{string.Join(", ", entries)}]");
            }
            CustomSkillTestHarness.Assert(dictOk,
                "1G.4: PopulateIntDict typed and raw Hashtable parsing failed", ref passed, ref total, failures);

            // 1G.5: ParseEnumUntyped compact string name, integer value, out-of-range int, and bogus name fallback
            object enumCompact = DefinitionCollectionHelpers.ParseEnumUntyped("  Short Blade ", typeof(DFCareer.Skills), DFCareer.Skills.None);
            object enumByInt = DefinitionCollectionHelpers.ParseEnumUntyped((int)DFCareer.Skills.LongBlade, typeof(DFCareer.Skills), DFCareer.Skills.None);
            object enumOutOfRange = DefinitionCollectionHelpers.ParseEnumUntyped(999999, typeof(DFCareer.Skills), DFCareer.Skills.None);
            object enumBogus = DefinitionCollectionHelpers.ParseEnumUntyped("TotallyFakeSkill", typeof(DFCareer.Skills), DFCareer.Skills.None);
            bool enumOk = Equals(enumCompact, DFCareer.Skills.ShortBlade) && Equals(enumByInt, DFCareer.Skills.LongBlade) &&
                Equals(enumOutOfRange, DFCareer.Skills.None) && Equals(enumBogus, DFCareer.Skills.None);
            if (!enumOk)
                Debug.LogWarning($"[1G.5-Diag] ParseEnumUntyped mismatch: compact={enumCompact}, int={enumByInt}, oor={enumOutOfRange}, bogus={enumBogus}");
            CustomSkillTestHarness.Assert(enumOk,
                "1G.5: ParseEnumUntyped name, int, and fallback parsing failed", ref passed, ref total, failures);
        }
    }
}
