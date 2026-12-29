using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Wenzil.Console;

namespace CustomSkillFramework
{
    /// <summary>
    /// Registers all <c>csf_*</c> developer and diagnostic console commands into
    /// <see cref="ConsoleCommandsDatabase"/> and provides shared argument normalization,
    /// status reporting, and help commands.
    /// </summary>
    /// <seealso cref="CustomSkillProgressionConsoleCommands"/>
    /// <seealso cref="CustomSkillTriggerConsoleCommands"/>
    /// <seealso cref="CustomSkillLootAndBookConsoleCommands"/>
    public static class CustomSkillConsoleCommands
    {
        private const string DEFAULT_TEST_SKILL_ID = "TestMod.Foraging";
        private const string DEFAULT_TEST_SKILL_NAME = "Foraging";

        /// <summary>
        /// Registers all CustomSkillFramework skill, trigger, guild, loot, book, debug UI,
        /// test runner, and material console commands with <see cref="ConsoleCommandsDatabase"/>.
        /// </summary>
        /// <seealso cref="CustomMaterialConsoleCommands.RegisterCommands"/>
        public static void RegisterCommands()
        {
            CustomSkillFrameworkMod.LogTrace("CustomSkillConsoleCommands.RegisterCommands: enter.");

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_test_register",
                "Registers a test custom skill via ModMessage.",
                "csf_test_register [skillId] [displayName...]",
                CustomSkillTriggerConsoleCommands.TestRegisterSkill
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_tally",
                "Sends a TallySkill ModMessage for a custom skill.",
                "csf_tally [skillId] [amount]",
                CustomSkillTriggerConsoleCommands.TestTallySkill
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_test_trigger",
                "Binds a gameplay event trigger to a custom skill.",
                "csf_test_trigger [skillId] [eventKey] [flatAmount]",
                CustomSkillTriggerConsoleCommands.TestRegisterTrigger
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_test_guild",
                "Binds a custom skill (by Display Name) to a guild for training & rank advancement (defaults to Foraging -> Mages Guild).",
                "csf_test_guild [\"displayName\" | displayName] [guildName...]",
                CustomSkillProgressionConsoleCommands.TestRegisterGuildSkill
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_test_guild_promo",
                "Sets guild reputation and rewinds the 28-day cooldown so you can immediately test guild joining or rank promotion (defaults to 50 Mages Guild).",
                "csf_test_guild_promo [reputation] [guildName...]",
                CustomSkillProgressionConsoleCommands.TestGuildPromotionSetup
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_set_skill",
                "Manually sets a custom skill's level (1-100) by Display Name.",
                "csf_set_skill [displayName...] [level]",
                CustomSkillProgressionConsoleCommands.SetCustomSkillCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "setcustomskill",
                "Alias for csf_set_skill: manually sets a custom skill's level (1-100) by Display Name.",
                "setcustomskill [displayName...] [level]",
                CustomSkillProgressionConsoleCommands.SetCustomSkillCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_raise_skills",
                "Forces an immediate custom skill advancement check (or levels up a specific custom skill by Display Name).",
                "csf_raise_skills [optionalDisplayName...]",
                CustomSkillProgressionConsoleCommands.RaiseSkillsCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "raiseskill",
                "Evaluates custom skill advancement or levels up a specific custom skill by Display Name.",
                "raiseskill [optionalDisplayName...]",
                CustomSkillProgressionConsoleCommands.RaiseSkillsCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_buff",
                "Applies or clears a live fortify/drain modifier on a custom skill (use amount 0 to remove).",
                "csf_buff [displayName...] [amount] [optionalDurationSeconds] [optionalSourceId]",
                CustomSkillProgressionConsoleCommands.BuffCustomSkillCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_roll",
                "Executes a one-call vanilla-parity RollSkillCheck on a custom skill and logs the roll details.",
                "csf_roll [displayName...] [optionalDifficulty]",
                CustomSkillProgressionConsoleCommands.RollSkillCheckCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_debug_ui",
                "Toggles the live Skill & Character Level Advancement Inspector overlay.",
                "csf_debug_ui",
                args => $"Skill Debug Inspector {(CustomSkillDebugOverlay.Toggle() ? "OPENED" : "CLOSED")}."
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_status",
                "Displays all registered custom skills, tiers, base/live levels, and uses.",
                "csf_status",
                ShowStatus
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_enchant",
                "Enchants your currently equipped item (or spawns an enchanted Amulet) with Fortify [Custom Skill].",
                "csf_enchant [displayName...] [optionalAmount]",
                CustomSkillProgressionConsoleCommands.EnchantTestItemCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_debug",
                "Toggles verbose [TRACE] diagnostic logging (including all event triggers) in Player.log / Unity Console.",
                "csf_debug [optional on|off]",
                ToggleVerboseLoggingCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_help",
                "Lists all CustomSkillFramework console commands and their usage.",
                "csf_help [optionalCommandFilter]",
                ShowHelpCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_test_loot",
                "Spawns a physical loot pile at your feet with custom-skill magic items (or simulates vanilla drop odds).",
                "csf_test_loot [optionalSkillName | sim] [optionalCount]",
                CustomSkillLootAndBookConsoleCommands.TestLootDropCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_test_book",
                "Adds custom skill books to your inventory (no args = 1 Basic + 1 Advanced for every eligible custom skill).",
                "csf_test_book [optionalSkillName...] [optional basic|adv]",
                CustomSkillLootAndBookConsoleCommands.TestSkillBookCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_unbind_trigger",
                "Unbinds a specific gameplay event trigger from a custom skill via ModMessage.",
                "csf_unbind_trigger [skillIdOrDisplayName] [eventKey]",
                CustomSkillTriggerConsoleCommands.TestUnregisterTrigger
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_unbind_all_triggers",
                "Unbinds all gameplay event triggers from a custom skill via ModMessage.",
                "csf_unbind_all_triggers [skillIdOrDisplayName...]",
                CustomSkillTriggerConsoleCommands.TestUnregisterAllTriggers
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_test_hidden",
                "Registers a locked/hidden test custom skill via ModMessage (optional UnlockEventKey & guild training visibility).",
                "csf_test_hidden [skillId] [displayName] [optionalUnlockEventKey] [optionalShowInGuild:true|false]",
                CustomSkillTriggerConsoleCommands.TestRegisterHiddenSkill
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_test_vanilla_trigger",
                "Binds a gameplay event trigger to a vanilla Daggerfall skill via ModMessage.",
                "csf_test_vanilla_trigger [vanillaSkill] [eventKey] [flatAmount]",
                CustomSkillTriggerConsoleCommands.TestRegisterVanillaTrigger
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_unbind_vanilla_trigger",
                "Unbinds a gameplay event trigger from a vanilla Daggerfall skill via ModMessage.",
                "csf_unbind_vanilla_trigger [vanillaSkill] [eventKey]",
                CustomSkillTriggerConsoleCommands.TestUnregisterVanillaTrigger
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_unlock",
                "Unlocks a locked/hidden custom skill via ModMessage.",
                "csf_unlock [skillIdOrDisplayName...]",
                CustomSkillTriggerConsoleCommands.UnlockCustomSkillCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_run_all_tests",
                "Runs the automated CSF regression test suite (pass 'ui' to also run the UI WindowRouter coroutine check).",
                "csf_run_all_tests [optional ui]",
                CustomSkillTestRunner.RunCommand
            );

            CustomMaterialConsoleCommands.RegisterCommands();
            CustomSkillFrameworkMod.LogTrace("CustomSkillConsoleCommands.RegisterCommands: exit.");
        }
        /// <summary>
        /// Registers the default sample custom skills (<c>TestMod.Foraging</c> and hidden
        /// <c>TestMod.Astrology</c>) when debug sample skills are enabled.
        /// </summary>
        /// <seealso cref="CustomSkillTriggerConsoleCommands.RegisterTestSkillCore"/>
        /// <seealso cref="CustomSkillTriggerConsoleCommands.RegisterHiddenSkillCore"/>
        public static void RegisterDefaultTestSkill()
        {
            CustomSkillFrameworkMod.LogTrace("CustomSkillConsoleCommands.RegisterDefaultTestSkill: enter.");
            CustomSkillTriggerConsoleCommands.RegisterTestSkillCore(DEFAULT_TEST_SKILL_ID, DEFAULT_TEST_SKILL_NAME);
            CustomSkillTriggerConsoleCommands.RegisterHiddenSkillCore(
            "TestMod.Astrology",
            "Astrology",
            "OnSpellbookOpened,OnJournalOpened + OnAutomapOpened",
            showInGuild: true,
            lockedMsg: "Come back once you have studied %s on your own."
            );
            CustomSkillFrameworkMod.LogTrace("CustomSkillConsoleCommands.RegisterDefaultTestSkill: exit.");
        }
        /// <summary>
        /// Handles <c>csf_help</c>, listing all CustomSkillFramework console commands and usage notes,
        /// optionally filtered by a case-insensitive keyword.
        /// </summary>
        /// <param name="rawArgs">Optional keyword filter.</param>
        /// <returns>Formatted command help listing.</returns>
        private static string ShowHelpCommand(params string[] rawArgs)
        {
            string[] args = NormalizeArgs(rawArgs);
            string filter = args.Length > 0 ? args[0].Trim() : string.Empty;
            CustomSkillFrameworkMod.LogTrace($"CustomSkillConsoleCommands.ShowHelpCommand: enter (filter='{filter}').");
            var commands = new (string Usage, string Desc)[]
            {
("csf_help [filter]", "Lists all CustomSkillFramework console commands (or filters by keyword)."),
("csf_status", "Displays all registered custom skills, tiers, base/live levels, and uses."),
("csf_debug_ui", "Toggles the live Skill & Character Level Advancement Inspector overlay."),
("csf_debug [on|off]", "Toggles verbose [TRACE] diagnostic logging in Player.log / Unity Console."),
("csf_set_skill [displayName...] [level]", "Sets a custom skill's level (1-100). Alias: setcustomskill."),
("csf_raise_skills [optionalDisplayName...]", "Evaluates advancement or levels up a custom skill. Alias: raiseskill."),
("csf_buff [displayName...] [amount] [duration] [sourceId]", "Applies or clears a live fortify/drain modifier (0 clears)."),
("csf_enchant [displayName...] [amount]", "Enchants equipped item (or spawns Amulet) with Fortify [Skill]."),
("csf_roll [displayName...] [difficulty]", "Executes a vanilla-parity RollSkillCheck on a custom skill."),
("csf_tally [skillIdOrName...] [amount]", "Sends a TallySkill message to add raw uses to a custom skill."),
("csf_test_register [skillId] [displayName...]", "Registers a test custom skill via ModMessage."),
("csf_test_trigger [skillId] [eventKey] [amount]", "Binds a gameplay event trigger to a custom skill."),
("csf_test_guild [displayName] [guildName...]", "Binds a custom skill to a guild for training & rank advancement."),
("csf_test_guild_promo [rep] [guildName...]", "Sets guild rep & rewinds 28-day cooldown to test join/promotion."),
("csf_test_book [skillName] [basic|adv]", "Spawns custom skill books (no args = 1 Basic + 1 Adv for every eligible skill)."),
("csf_unbind_trigger [skillIdOrName] [eventKey]", "Unbinds a specific gameplay event trigger from a custom skill."),
("csf_unbind_all_triggers [skillIdOrName...]", "Unbinds all gameplay event triggers from a custom skill."),
("csf_test_hidden [skillId] [displayName] [unlockKeys] [showInGuild]", "Registers a locked/hidden test custom skill via ModMessage."),
("csf_unlock [skillIdOrDisplayName...]", "Unlocks a locked/hidden custom skill via ModMessage."),
("csf_test_vanilla_trigger [vanillaSkill] [eventKey] [amount]", "Binds a gameplay event trigger to a vanilla Daggerfall skill."),
("csf_unbind_vanilla_trigger [vanillaSkill] [eventKey]", "Unbinds a gameplay event trigger from a vanilla Daggerfall skill."),
("csf_test_material [materialId] [displayName...] [weapon|armor|poison]", "Registers a test custom material via ModMessage."),
("csf_apply_material [materialIdOrName...] [optionalItemType]", "Applies a custom material to equipped gear or spawns a new item."),
("csf_materials", "Displays all registered custom materials, stats, multipliers, and equipped counts."),
("csf_remove_material [materialIdOrName...]", "Unregisters a custom material via ModMessage."),
("csf_material_ui", "Opens the live Debug Inspector directly on the Materials tab."),
("csf_equipped_ui", "Opens the live Debug Inspector directly on the Equipped Gear tab."),
("csf_hit_hud", "Toggles the bottom-center live Combat To-Hit & Attack Roll HUD.")
            };
            var sb = new StringBuilder();
            sb.AppendLine("=== CustomSkillFramework Console Commands ===");
            int count = 0;
            for (int i = 0; i < commands.Length; i++)
            {
                if (!string.IsNullOrEmpty(filter) &&
                commands[i].Usage.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0 &&
                commands[i].Desc.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }
                sb.AppendLine($"  {commands[i].Usage} — {commands[i].Desc}");
                count++;
            }
            if (count == 0)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillConsoleCommands.ShowHelpCommand: early exit (0 matches for filter='{filter}').");
                return $"No CustomSkillFramework commands matched '{filter}'.";
            }
            CustomSkillFrameworkMod.LogTrace($"CustomSkillConsoleCommands.ShowHelpCommand: exit (listed={count}, filter='{filter}').");
            return sb.ToString();
        }
        /// <summary>
        /// Handles <c>csf_debug</c>, toggling or explicitly setting <see cref="CustomSkillFrameworkMod.VerboseLogging"/>.
        /// </summary>
        /// <param name="rawArgs">Optional <c>on</c> or <c>off</c> token.</param>
        /// <returns>Status message confirming the new verbose logging state.</returns>
        private static string ToggleVerboseLoggingCommand(params string[] rawArgs)
        {
            string[] args = NormalizeArgs(rawArgs);
            if (args.Length > 0)
            {
                if (string.Equals(args[0], "on", StringComparison.OrdinalIgnoreCase) || args[0] == "1" ||
                string.Equals(args[0], "true", StringComparison.OrdinalIgnoreCase))
                {
                    CustomSkillFrameworkMod.VerboseLogging = true;
                }
                else if (string.Equals(args[0], "off", StringComparison.OrdinalIgnoreCase) || args[0] == "0" ||
                string.Equals(args[0], "false", StringComparison.OrdinalIgnoreCase))
                {
                    CustomSkillFrameworkMod.VerboseLogging = false;
                }
                else
                {
                    return "Usage: csf_debug [on|off]";
                }
            }
            else
            {
                CustomSkillFrameworkMod.VerboseLogging = !CustomSkillFrameworkMod.VerboseLogging;
            }
            return $"CustomSkillFramework verbose [TRACE] logging is now {(CustomSkillFrameworkMod.VerboseLogging ? "ON" : "OFF")}.";
        }
        /// <summary>
        /// Handles <c>csf_status</c>, formatting all registered custom skills along with their unlock
        /// state, tier, base/live levels, and accumulated uses.
        /// </summary>
        /// <param name="rawArgs">Unused console argument array.</param>
        /// <returns>Formatted status report string.</returns>
        private static string ShowStatus(params string[] rawArgs)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillConsoleCommands.ShowStatus: enter (registeredCount={CustomSkillRegistry.Definitions.Count}).");
            if (CustomSkillRegistry.Definitions.Count == 0)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillConsoleCommands.ShowStatus: early exit (0 registered skills).");
                return "No custom skills registered.";
            }
            var sb = new StringBuilder();
            sb.AppendLine($"Registered Custom Skills (Cycle Level-Up Gains: {CustomSkillAdvancementSystem.CycleCustomLevelUpGains}):");
            foreach (var kvp in CustomSkillRegistry.Definitions)
            {
                CustomSkillDefinition def = kvp.Value;
                CustomSkillRegistry.ActiveStates.TryGetValue(def.SkillId, out CustomSkillState state);
                short baseVal = state?.Level ?? 0;
                short liveVal = CustomSkillModifierSystem.GetLiveSkillLevel(def.SkillId);
                string modStr = liveVal != baseVal ? $" (Live: {liveVal}%)" : string.Empty;
                string lockStr = (state != null && !state.IsUnlocked) ? " [LOCKED]" : string.Empty;
                sb.AppendLine($"- {def.DisplayName} ({def.SkillId}){lockStr} | Tier: {state?.Tier} | Level: {baseVal}%{modStr} | Uses: {state?.Uses}");
            }
            CustomSkillFrameworkMod.LogTrace($"CustomSkillConsoleCommands.ShowStatus: exit (listed={CustomSkillRegistry.Definitions.Count}).");
            return sb.ToString();
        }
        /// <summary>
        /// Re-joins whitespace-split console tokens that were wrapped in single or double quotes into
        /// single unquoted argument strings.
        /// </summary>
        /// <param name="rawArgs">Raw whitespace-split tokens supplied by Wenzil's console parser.</param>
        /// <returns>Normalized argument array with quoted multi-word phrases consolidated.</returns>
        /// <seealso cref="ProcessUnquotedToken"/>
        /// <seealso cref="AppendQuotedToken"/>
        internal static string[] NormalizeArgs(string[] rawArgs)
        {
            if (rawArgs == null || rawArgs.Length == 0)
                return Array.Empty<string>();

            var result = new List<string>(rawArgs.Length);
            var buffer = new StringBuilder();
            char activeQuote = '\0';
            for (int i = 0; i < rawArgs.Length; i++)
            {
                string token = rawArgs[i];
                if (string.IsNullOrEmpty(token))
                    continue;

                activeQuote = activeQuote == '\0'
                    ? ProcessUnquotedToken(token, result, buffer)
                    : AppendQuotedToken(token, activeQuote, result, buffer);
            }
            if (activeQuote != '\0' && buffer.Length > 0)
                result.Add(buffer.ToString());
            return result.ToArray();
        }

        /// <summary>
        /// Handles a single token when no quote delimiter is currently open, emitting complete tokens
        /// directly to <paramref name="result"/> or opening a multi-token quote buffer.
        /// </summary>
        private static char ProcessUnquotedToken(string token, List<string> result, StringBuilder buffer)
        {
            char first = token[0];
            if ((first == '"' || first == '\'') && token.Length >= 2 && token[token.Length - 1] == first)
            {
                result.Add(token.Substring(1, token.Length - 2));
                return '\0';
            }
            if (first == '"' || first == '\'')
            {
                buffer.Clear();
                buffer.Append(token.Substring(1));
                return first;
            }
            result.Add(token);
            return '\0';
        }

        /// <summary>
        /// Appends a continuation token to <paramref name="buffer"/> while inside an open quote delimiter,
        /// flushing to <paramref name="result"/> when the closing quote is encountered.
        /// </summary>
        private static char AppendQuotedToken(string token, char activeQuote, List<string> result, StringBuilder buffer)
        {
            buffer.Append(' ');
            if (token[token.Length - 1] == activeQuote)
            {
                buffer.Append(token.Substring(0, token.Length - 1));
                result.Add(buffer.ToString());
                buffer.Clear();
                return '\0';
            }
            buffer.Append(token);
            return activeQuote;
        }

        /// <summary>
        /// Joins <paramref name="count"/> elements of <paramref name="parts"/> starting at
        /// <paramref name="startIndex"/> with single spaces and trims leading/trailing whitespace.
        /// </summary>
        /// <param name="parts">Source token array.</param>
        /// <param name="startIndex">Zero-based start index within <paramref name="parts"/>.</param>
        /// <param name="count">Maximum number of tokens to join.</param>
        /// <returns>The trimmed space-joined substring, or <see cref="string.Empty"/> if out of range.</returns>
        internal static string JoinSlice(string[] parts, int startIndex, int count)
        {
            if (parts == null || count <= 0 || startIndex < 0 || startIndex >= parts.Length)
                return string.Empty;
            int clampedCount = Mathf.Min(count, parts.Length - startIndex);
            return string.Join(" ", parts, startIndex, clampedCount).Trim();
        }
    }
}