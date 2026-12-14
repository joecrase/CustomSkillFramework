using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using Wenzil.Console;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    public static class CustomSkillConsoleCommands
    {
        private const int ScholarsFactionId = 513;
        private const int CommonersFactionId = 510;
        private const int UnderworldFactionId = 514;

        private const string DEFAULT_TEST_SKILL_ID = "TestMod.Foraging";
        private const string DEFAULT_TEST_SKILL_NAME = "Foraging";
        private const string DEFAULT_TEST_GUILD_NAME = "Mages Guild";
        private const string MSG_NO_PLAYER_ENTITY = "No active PlayerEntity found.";

        private static readonly FieldInfo guildLastRankChangeField =
            typeof(Guild).GetField("lastRankChange", BindingFlags.Instance | BindingFlags.NonPublic);

        public static void RegisterCommands()
        {
            ConsoleCommandsDatabase.RegisterCommand(
                "csf_test_register",
                "Registers a test custom skill via ModMessage.",
                "csf_test_register [skillId] [displayName...]",
                TestRegisterSkill
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_tally",
                "Sends a TallySkill ModMessage for a custom skill.",
                "csf_tally [skillId] [amount]",
                TestTallySkill
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_test_trigger",
                "Binds a gameplay event trigger to a custom skill.",
                "csf_test_trigger [skillId] [eventKey] [flatAmount]",
                TestRegisterTrigger
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_test_guild",
                "Binds a custom skill (by Display Name) to a guild for training & rank advancement (defaults to Foraging -> Mages Guild).",
                "csf_test_guild [\"displayName\" | displayName] [guildName...]",
                TestRegisterGuildSkill
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_test_guild_promo",
                "Sets guild reputation and rewinds the 28-day cooldown so you can immediately test guild joining or rank promotion (defaults to 50 Mages Guild).",
                "csf_test_guild_promo [reputation] [guildName...]",
                TestGuildPromotionSetup
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_set_skill",
                "Manually sets a custom skill's level (1-100) by Display Name.",
                "csf_set_skill [displayName...] [level]",
                SetCustomSkillCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "setcustomskill",
                "Alias for csf_set_skill: manually sets a custom skill's level (1-100) by Display Name.",
                "setcustomskill [displayName...] [level]",
                SetCustomSkillCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_raise_skills",
                "Forces an immediate custom skill advancement check (or levels up a specific custom skill by Display Name).",
                "csf_raise_skills [optionalDisplayName...]",
                RaiseSkillsCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "raiseskill",
                "Evaluates custom skill advancement or levels up a specific custom skill by Display Name.",
                "raiseskill [optionalDisplayName...]",
                RaiseSkillsCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_buff",
                "Applies or clears a live fortify/drain modifier on a custom skill (use amount 0 to remove).",
                "csf_buff [displayName...] [amount] [optionalDurationSeconds] [optionalSourceId]",
                BuffCustomSkillCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_roll",
                "Executes a one-call vanilla-parity RollSkillCheck on a custom skill and logs the roll details.",
                "csf_roll [displayName...] [optionalDifficulty]",
                RollSkillCheckCommand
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
                EnchantTestItemCommand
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
                TestLootDropCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_test_book",
                "Adds custom skill books to your inventory (no args = 1 Basic + 1 Advanced for every eligible custom skill).",
                "csf_test_book [optionalSkillName...] [optional basic|adv]",
                TestSkillBookCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_unbind_trigger",
                "Unbinds a specific gameplay event trigger from a custom skill via ModMessage.",
                "csf_unbind_trigger [skillIdOrDisplayName] [eventKey]",
                TestUnregisterTrigger
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_unbind_all_triggers",
                "Unbinds all gameplay event triggers from a custom skill via ModMessage.",
                "csf_unbind_all_triggers [skillIdOrDisplayName...]",
                TestUnregisterAllTriggers
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_test_hidden",
                "Registers a locked/hidden test custom skill via ModMessage (optional UnlockEventKey & guild training visibility).",
                "csf_test_hidden [skillId] [displayName] [optionalUnlockEventKey] [optionalShowInGuild:true|false]",
                TestRegisterHiddenSkill
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_test_vanilla_trigger",
                "Binds a gameplay event trigger to a vanilla Daggerfall skill via ModMessage.",
                "csf_test_vanilla_trigger [vanillaSkill] [eventKey] [flatAmount]",
                TestRegisterVanillaTrigger
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_unbind_vanilla_trigger",
                "Unbinds a gameplay event trigger from a vanilla Daggerfall skill via ModMessage.",
                "csf_unbind_vanilla_trigger [vanillaSkill] [eventKey]",
                TestUnregisterVanillaTrigger
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_unlock",
                "Unlocks a locked/hidden custom skill via ModMessage.",
                "csf_unlock [skillIdOrDisplayName...]",
                UnlockCustomSkillCommand
            );
            ConsoleCommandsDatabase.RegisterCommand(
                "csf_run_all_tests",
                "Runs the automated CSF regression test suite (pass 'ui' to also run the UI WindowRouter coroutine check).",
                "csf_run_all_tests [optional ui]",
                CustomSkillTestRunner.RunCommand
            );

            CustomMaterialConsoleCommands.RegisterCommands();
        }

        private static string TestLootDropCommand(params string[] rawArgs)
        {
            string[] args = NormalizeArgs(rawArgs);
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return MSG_NO_PLAYER_ENTITY;

            var eligible = CustomSkillLootHook.GetLootEligibleSkills();
            if (eligible.Count == 0)
                return "No loot-eligible custom skills are currently registered.";

            if (args.Length >= 1 && string.Equals(args[0], "sim", StringComparison.OrdinalIgnoreCase))
            {
                int rolls = (args.Length >= 2 && int.TryParse(args[1], out int parsedRolls)) ? Mathf.Clamp(parsedRolls, 1, 10000) : 500;
                float parityChance = CustomSkillLootHook.ComputeVanillaParityConversionProbability(eligible.Count);
                int hits = 0;
                var hitCountsBySkill = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < rolls; i++)
                {
                    if (UnityEngine.Random.value < parityChance)
                    {
                        hits++;
                        var chosen = eligible[UnityEngine.Random.Range(0, eligible.Count)];
                        hitCountsBySkill[chosen.DisplayName] = hitCountsBySkill.TryGetValue(chosen.DisplayName, out int c) ? c + 1 : 1;
                    }
                }

                string breakdown = hits > 0
                ? string.Join(", ", hitCountsBySkill.Select(kv => $"{kv.Key}: {kv.Value}"))
: "none";
                return $"Simulated {rolls} magic item drops at vanilla parity ({parityChance * 100f:F2}% per magic item across {eligible.Count} custom skill(s)) -> {hits} custom skill drop(s) [{breakdown}].";
            }
            string targetSkillName = null;
            int count = 1;
            if (args.Length >= 2 && int.TryParse(args[args.Length - 1], out int parsedCount))
            {
                count = Mathf.Clamp(parsedCount, 1, 20);
                targetSkillName = JoinSlice(args, 0, args.Length - 1);
            }
            else if (args.Length == 1)
            {
                if (int.TryParse(args[0], out int singleCount))
                    count = Mathf.Clamp(singleCount, 1, 20);
                else
                    targetSkillName = args[0];
            }
            if (!string.IsNullOrEmpty(targetSkillName) && CustomSkillRegistry.FindDefinition(targetSkillName) == null)
                return $"No custom skill found matching '{targetSkillName}'.";
            DaggerfallLoot lootPile = DaggerfallWorkshop.Utility.GameObjectHelper.CreateDroppedLootContainer(
            GameManager.Instance.PlayerObject,
            DaggerfallUnity.NextUID
            );
            int created = 0;
            var spawnedNames = new List<string>();
            for (int i = 0; i < count; i++)
            {
                DaggerfallUnityItem magicItem = CustomSkillLootHook.CreateCustomSkillMagicItem(targetSkillName);
                if (magicItem != null)
                {
                    lootPile.Items.AddItem(magicItem);
                    spawnedNames.Add(magicItem.shortName);
                    created++;
                }
            }
            float dropPct = CustomSkillLootHook.ComputeVanillaParityConversionProbability(eligible.Count) * 100f;
            return $"Spawned loot pile at your feet with {created} custom magic item(s) [Vanilla magic-item parity rate: {dropPct:F2}%]: {string.Join(", ", spawnedNames)}";
        }
        private static string ShowHelpCommand(params string[] rawArgs)
        {
            string[] args = NormalizeArgs(rawArgs);
            string filter = args.Length > 0 ? args[0].Trim() : string.Empty;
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
                return $"No CustomSkillFramework commands matched '{filter}'.";
            CustomSkillFrameworkMod.LogTrace($"Console csf_help listed {count} command(s) (filter='{filter}').");
            return sb.ToString();
        }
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

                if (activeQuote == '\0')
                {
                    char first = token[0];
                    if ((first == '"' || first == '\'') && token.Length >= 2 && token[token.Length - 1] == first)
                    {
                        result.Add(token.Substring(1, token.Length - 2));
                    }
                    else if (first == '"' || first == '\'')
                    {
                        activeQuote = first;
                        buffer.Clear();
                        buffer.Append(token.Substring(1));
                    }
                    else
                    {
                        result.Add(token);
                    }
                }
                else
                {
                    buffer.Append(' ');
                    if (token[token.Length - 1] == activeQuote)
                    {
                        buffer.Append(token.Substring(0, token.Length - 1));
                        result.Add(buffer.ToString());
                        buffer.Clear();
                        activeQuote = '\0';
                    }
                    else
                    {
                        buffer.Append(token);
                    }
                }
            }

            if (activeQuote != '\0' && buffer.Length > 0)
            {
                result.Add(buffer.ToString());
            }

            return result.ToArray();
        }

        internal static string JoinSlice(string[] parts, int startIndex, int count)
        {
            if (parts == null || count <= 0 || startIndex < 0 || startIndex >= parts.Length)
                return string.Empty;
            int clampedCount = Mathf.Min(count, parts.Length - startIndex);
            return string.Join(" ", parts, startIndex, clampedCount).Trim();
        }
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
        public static void RegisterDefaultTestSkill()
        {
            TestRegisterSkill(DEFAULT_TEST_SKILL_ID, DEFAULT_TEST_SKILL_NAME);
            TestRegisterHiddenSkill(
            "TestMod.Astrology",
            "Astrology",
            "OnSpellbookOpened,OnJournalOpened + OnAutomapOpened",
            "true",
            "Come back once you have studied %s on your own."
            );
        }
        private static string TestRegisterSkill(params string[] rawArgs)
        {
            string[] args = NormalizeArgs(rawArgs);
            string id = args.Length > 0 ? args[0] : DEFAULT_TEST_SKILL_ID;
            string name = args.Length > 1 ? JoinSlice(args, 1, args.Length - 1) : DEFAULT_TEST_SKILL_NAME;
            var payload = new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, id },
                { SkillDefinitionKeys.DISPLAY_NAME, name },
                { SkillDefinitionKeys.GOVERNING_STAT, DFCareer.Stats.Intelligence },
                { SkillDefinitionKeys.ADVANCEMENT_MULTIPLIER, 1.0f }
            };
            ModManager.Instance.SendModMessage(
            CustomSkillFrameworkMod.ModTitle,
            ModMessageNames.REGISTER_SKILL,
            payload
            );
            CustomSkillFrameworkMod.LogTrace($"Console csf_test_register: id='{id}', name='{name}'.");
            return $"Sent RegisterSkill message for '{name}' ({id}).";
        }
        private static string TestTallySkill(params string[] rawArgs)
        {
            string[] args = NormalizeArgs(rawArgs);
            if (args.Length < 2 || !short.TryParse(args[args.Length - 1], out short amount))
                return "Usage: csf_tally [skillIdOrDisplayName...] [amount]";
            string query = JoinSlice(args, 0, args.Length - 1);
            CustomSkillDefinition matchedDef = CustomSkillRegistry.FindDefinition(query);
            string targetId = matchedDef != null ? matchedDef.SkillId : query;
            ModManager.Instance.SendModMessage(
            CustomSkillFrameworkMod.ModTitle,
            ModMessageNames.TALLY_SKILL,
            new object[] { targetId, amount }
            );
            CustomSkillFrameworkMod.LogTrace($"Console csf_tally: target='{targetId}', amount={amount}.");
            return $"Sent TallySkill ({amount}) for '{targetId}'.";
        }
        private static string TestRegisterTrigger(params string[] rawArgs)
        {
            string[] args = NormalizeArgs(rawArgs);
            string skillId = args.Length > 0 ? args[0] : DEFAULT_TEST_SKILL_ID;
            string eventKey = args.Length > 1 ? args[1] : "OnVanillaSkill:Running";
            short flatAmount = (args.Length > 2 && short.TryParse(args[2], out short parsed)) ? parsed : (short)3;
            var payload = new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, skillId },
                { SkillDefinitionKeys.EVENT_KEY, eventKey },
                { SkillDefinitionKeys.FLAT_AMOUNT, flatAmount },
                { SkillDefinitionKeys.MULTIPLIER, 0.0f }
            };
            ModManager.Instance.SendModMessage(
                CustomSkillFrameworkMod.ModTitle,
                ModMessageNames.REGISTER_TRIGGER,
                payload
            );
            CustomSkillFrameworkMod.LogTrace($"Console csf_test_trigger: skillId='{skillId}', eventKey='{eventKey}', flatAmount={flatAmount}.");
            return $"Bound trigger '{eventKey}' -> '{skillId}' (+{flatAmount} uses).";
        }
        private static string TestRegisterGuildSkill(params string[] rawArgs)
        {
            string[] args = NormalizeArgs(rawArgs);
            string queryName = DEFAULT_TEST_SKILL_NAME;
            string guildName = DEFAULT_TEST_GUILD_NAME;
            if (args.Length == 1)
            {
                queryName = args[0];
            }
            else if (args.Length >= 2)
            {
                int splitIdx = 1;
                for (int i = args.Length - 1; i >= 1; i--)
                {
                    string candidateSkill = JoinSlice(args, 0, i);
                    if (CustomSkillRegistry.FindDefinition(candidateSkill) != null)
                    {
                        splitIdx = i;
                        break;
                    }
                }
                queryName = JoinSlice(args, 0, splitIdx);
                guildName = JoinSlice(args, splitIdx, args.Length - splitIdx);
            }
            CustomSkillDefinition matchedDef = CustomSkillRegistry.FindDefinition(queryName);
            if (matchedDef == null)
                return $"No custom skill found matching '{queryName}'. Run csf_test_register first.";
            var payload = new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, matchedDef.SkillId },
                { SkillDefinitionKeys.GUILD_NAME, guildName },
                { SkillDefinitionKeys.AVAILABLE_FOR_TRAINING, true },
                { SkillDefinitionKeys.COUNTS_FOR_RANK, true }
            };
            ModManager.Instance.SendModMessage(
                CustomSkillFrameworkMod.ModTitle,
                ModMessageNames.REGISTER_GUILD_SKILL,
                payload
            );
            CustomSkillFrameworkMod.LogTrace($"Console csf_test_guild: skill='{matchedDef.SkillId}', guild='{guildName}'.");
            return $"Bound guild skill '{matchedDef.DisplayName}' ({matchedDef.SkillId}) -> '{guildName}' (Training & Rank enabled).";
        }
        private static string TestGuildPromotionSetup(params string[] rawArgs)
        {
            string[] args = NormalizeArgs(rawArgs);
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            GuildManager guildManager = GameManager.Instance?.GuildManager;
            if (player == null || guildManager == null)
                return "No active PlayerEntity or GuildManager found.";
            int targetRep = (args.Length > 0 && int.TryParse(args[0], out int parsedRep)) ? parsedRep : 50;
            string guildNameInput = args.Length > 1 ? JoinSlice(args, 1, args.Length - 1) : DEFAULT_TEST_GUILD_NAME;

            if (!TryResolveGuildGroup(guildNameInput, out FactionFile.GuildGroups guildGroup))
                return $"Unknown guild '{guildNameInput}'. Try e.g. 'Mages Guild', 'Fighters Guild', 'Thieves Guild', or 'Dark Brotherhood'.";
            IGuild guild = guildManager.GetGuild(guildGroup);
            if (guild == null)
                return $"Could not resolve guild for '{guildNameInput}'.";
            int factionId = guildManager.GetGuildFactionId(guildGroup);
            if (factionId <= 0)
                factionId = guild.GetFactionId();
            int currentRep = player.FactionData.GetReputation(factionId);
            if (currentRep < targetRep)
            {
                player.FactionData.ChangeReputation(factionId, targetRep - currentRep, false);
            }
            BoostSocialFaction(player, ScholarsFactionId, 20);
            BoostSocialFaction(player, CommonersFactionId, 20);
            BoostSocialFaction(player, UnderworldFactionId, 20);
            int finalRep = player.FactionData.GetReputation(factionId);
            int scholarRep = player.FactionData.GetReputation(ScholarsFactionId);
            if (guild.IsMember() && guild is Guild guildBase && guildLastRankChangeField != null)
            {
                int currentDay = Guild.CalculateDaySinceZero(DaggerfallUnity.Instance.WorldTime.Now);
                guildLastRankChangeField.SetValue(guildBase, currentDay - 29);
                return $"Set '{guildNameInput}' (FactionId={factionId}) rep={finalRep}, Scholars={scholarRep}, rewound 28-day cooldown (Rank: {guild.Rank} - '{guild.GetTitle()}'). Talk to a guild NPC to trigger promotion!";
            }
            return $"Set '{guildNameInput}' (FactionId={factionId}) rep={finalRep}, Scholars={scholarRep} (Not yet a member). Click 'Join Guild' at a {guildNameInput} NPC to test joining eligibility!";
        }
        private static void BoostSocialFaction(PlayerEntity player, int socialFactionId, int minRep)
        {
            int cur = player.FactionData.GetReputation(socialFactionId);
            if (cur < minRep)
            {
                player.FactionData.ChangeReputation(socialFactionId, minRep - cur, false);
            }
        }
        private static bool TryResolveGuildGroup(string guildName, out FactionFile.GuildGroups guildGroup)
        {
            guildGroup = FactionFile.GuildGroups.MagesGuild;
            if (string.IsNullOrWhiteSpace(guildName))
                return true;
            string normalized = guildName.Replace(" ", string.Empty).Replace("'", string.Empty);
            if (Enum.TryParse(normalized, true, out FactionFile.GuildGroups parsed))
            {
                guildGroup = parsed;
                return true;
            }
            if (normalized.IndexOf("Mage", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                guildGroup = FactionFile.GuildGroups.MagesGuild;
                return true;
            }
            if (normalized.IndexOf("Fighter", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                guildGroup = FactionFile.GuildGroups.FightersGuild;
                return true;
            }
            if (normalized.IndexOf("Thie", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                guildGroup = FactionFile.GuildGroups.GeneralPopulace;
                return true;
            }
            if (normalized.IndexOf("DarkBrotherhood", StringComparison.OrdinalIgnoreCase) >= 0 ||
            normalized.IndexOf("Brotherhood", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                guildGroup = FactionFile.GuildGroups.DarkBrotherHood;
                return true;
            }
            return false;
        }
        private static string SetCustomSkillCommand(params string[] rawArgs)
        {
            string[] args = NormalizeArgs(rawArgs);
            if (args.Length < 2 || !short.TryParse(args[args.Length - 1], out short newLevel))
                return "Usage: csf_set_skill [DisplayName...] [Level (1-100)]";
            string targetName = JoinSlice(args, 0, args.Length - 1);
            if (string.IsNullOrEmpty(targetName))
                return "Usage: csf_set_skill [DisplayName...] [Level (1-100)]";
            CustomSkillDefinition matchedDef = CustomSkillRegistry.FindDefinition(targetName);
            if (matchedDef == null)
                return $"No custom skill found matching '{targetName}'.";
            if (!CustomSkillRegistry.ActiveStates.TryGetValue(matchedDef.SkillId, out CustomSkillState state))
                return $"Custom skill '{matchedDef.DisplayName}' has no active state.";
            short clampedLevel = (short)Mathf.Clamp(newLevel, 1, 100);
            state.Level = clampedLevel;
            state.Uses = 0;
            CustomSkillFrameworkMod.LogTrace($"Console csf_set_skill: '{matchedDef.SkillId}' -> {state.Level}%.");
            return $"Set '{matchedDef.DisplayName}' ({matchedDef.SkillId}) to {state.Level}% (Tier: {state.Tier}).";
        }
        private static string RaiseSkillsCommand(params string[] rawArgs)
        {
            string[] args = NormalizeArgs(rawArgs);
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return MSG_NO_PLAYER_ENTITY;
            if (args.Length > 0)
            {
                string targetName = JoinSlice(args, 0, args.Length);
                if (string.IsNullOrEmpty(targetName))
                    return "Usage: raiseskill [DisplayName...]";
                CustomSkillDefinition matchedDef = CustomSkillRegistry.FindDefinition(targetName);
                if (matchedDef == null)
                    return $"No custom skill found matching '{targetName}'.";
                if (!CustomSkillRegistry.ActiveStates.TryGetValue(matchedDef.SkillId, out CustomSkillState state))
                    return $"Custom skill '{matchedDef.DisplayName}' has no active state.";
                state.Uses = short.MaxValue;
                CustomSkillAdvancementSystem.EvaluateAllSkills(player);
                return $"Leveled up '{matchedDef.DisplayName}' -> {state.Level}% (Tier: {state.Tier}, Cycle Gains: {CustomSkillAdvancementSystem.CycleCustomLevelUpGains}).";
            }
            CustomSkillAdvancementSystem.EvaluateAllSkills(player);
            return $"Evaluated all custom skills (Cycle Gains: {CustomSkillAdvancementSystem.CycleCustomLevelUpGains}).";
        }
        private static string BuffCustomSkillCommand(params string[] rawArgs)
        {
            string[] args = NormalizeArgs(rawArgs);
            if (args.Length < 2)
                return "Usage: csf_buff [DisplayName...] [Amount (+/-)] [OptionalDurationSeconds] [OptionalSourceId]";
            int amountIdx = -1;
            int amount = 0;
            for (int i = 1; i < args.Length; i++)
            {
                if (int.TryParse(args[i], out int parsedAmt))
                {
                    amountIdx = i;
                    amount = parsedAmt;
                    break;
                }
            }
            if (amountIdx < 1)
                return "Usage: csf_buff [DisplayName...] [Amount (+/-)] [OptionalDurationSeconds] [OptionalSourceId]";
            string queryName = JoinSlice(args, 0, amountIdx);
            CustomSkillDefinition matchedDef = CustomSkillRegistry.FindDefinition(queryName);
            if (matchedDef == null)
                return $"No custom skill found matching '{queryName}'.";
            uint duration = (args.Length > amountIdx + 1 && uint.TryParse(args[amountIdx + 1], out uint parsedDur)) ? parsedDur : 0u;
            string sourceId = (args.Length > amountIdx + 2 && !string.IsNullOrWhiteSpace(args[amountIdx + 2]))
            ? JoinSlice(args, amountIdx + 2, args.Length - (amountIdx + 2))
            : "ConsoleDebugBuff";
            var payload = new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, matchedDef.SkillId },
                { ModPayloadKeys.SOURCE_ID, sourceId },
                { ModPayloadKeys.AMOUNT, amount },
                { ModPayloadKeys.DURATION_SECONDS, duration }
            };
            ModManager.Instance.SendModMessage(CustomSkillFrameworkMod.ModTitle, ModMessageNames.MODIFY_SKILL, payload);
            short baseVal = CustomSkillRegistry.GetSkillLevel(matchedDef.SkillId);
            short liveVal = CustomSkillModifierSystem.GetLiveSkillLevel(matchedDef.SkillId);
            string durText = duration > 0 ? $" for {duration}s" : " (until cleared with amount 0)";
            return $"Applied {amount:+#;-#;0} modifier ('{sourceId}') to '{matchedDef.DisplayName}'{durText}. Base: {baseVal}% -> Live: {liveVal}%";
        }
        private static string RollSkillCheckCommand(params string[] rawArgs)
        {
            string[] args = NormalizeArgs(rawArgs);
            string queryName = DEFAULT_TEST_SKILL_NAME;
            int difficulty = 0;
            if (args.Length >= 2 && int.TryParse(args[args.Length - 1], out int parsedDiff))
            {
                difficulty = parsedDiff;
                queryName = JoinSlice(args, 0, args.Length - 1);
            }
            else if (args.Length >= 1)
            {
                queryName = JoinSlice(args, 0, args.Length);
            }
            CustomSkillDefinition matchedDef = CustomSkillRegistry.FindDefinition(queryName);
            if (matchedDef == null)
                return $"No custom skill found matching '{queryName}'.";
            var request = new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, matchedDef.SkillId },
                { ModPayloadKeys.DIFFICULTY, difficulty },
                { ModPayloadKeys.TALLY_ON_SUCCESS, (short)3 },
                { ModPayloadKeys.TALLY_ON_FAIL, (short)1 }
            };
            string summary = "RollSkillCheck failed to return a result.";
            ModManager.Instance.SendModMessage(
            CustomSkillFrameworkMod.ModTitle,
            ModMessageNames.ROLL_SKILL_CHECK,
            request,
            (msg, data) =>
            {
                if (data is Dictionary<string, object> res)
                {
                    bool success = (bool)res[ModPayloadKeys.SUCCESS];
                    int roll = (int)res[ModPayloadKeys.ROLL];
                    int chance = (int)res[ModPayloadKeys.CHANCE];
                    short eff = (short)res[ModPayloadKeys.EFFECTIVE_SKILL];
                    short baseVal = (short)res[ModPayloadKeys.BASE_SKILL];
                    summary = $"[{matchedDef.DisplayName}] Roll={roll} vs Chance={chance}% (Diff={difficulty}, Live={eff}%, Base={baseVal}%) -> {(success ? "SUCCESS (+3 uses)" : "FAILURE (+1 use)")}";
                }
            }
            );
            return summary;
        }
        private static string ShowStatus(params string[] rawArgs)
        {
            if (CustomSkillRegistry.Definitions.Count == 0)
                return "No custom skills registered.";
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
            return sb.ToString();
        }
        private static string EnchantTestItemCommand(params string[] rawArgs)
        {
            string[] args = NormalizeArgs(rawArgs);
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return MSG_NO_PLAYER_ENTITY;
            string queryName = DEFAULT_TEST_SKILL_NAME;
            int amount = 15;
            if (args.Length >= 2 && int.TryParse(args[args.Length - 1], out int parsedAmt))
            {
                amount = parsedAmt;
                queryName = JoinSlice(args, 0, args.Length - 1);
            }
            else if (args.Length >= 1)
            {
                queryName = JoinSlice(args, 0, args.Length);
            }
            CustomSkillDefinition matchedDef = CustomSkillRegistry.FindDefinition(queryName);
            if (matchedDef == null)
                return $"No custom skill found matching '{queryName}'.";
            DaggerfallUnityItem targetItem = null;
            if (player.ItemEquipTable?.EquipTable != null)
            {
                for (int i = 0; i < player.ItemEquipTable.EquipTable.Length; i++)
                {
                    if (player.ItemEquipTable.EquipTable[i] != null)
                    {
                        targetItem = player.ItemEquipTable.EquipTable[i];
                        break;
                    }
                }
            }
            bool createdNew = false;
            if (targetItem == null)
            {
                targetItem = ItemBuilder.CreateItem(ItemGroups.Jewellery, (int)Jewellery.Amulet);
                player.Items.AddItem(targetItem);
                createdNew = true;
            }
            CustomSkillEnchantmentRegistry.EnchantItem(targetItem, matchedDef.SkillId, amount);
            CustomSkillFrameworkMod.LogTrace($"Console csf_enchant: '{matchedDef.SkillId}' ({amount:+#;-#;0}) on '{targetItem.LongName}'.");
            string status = createdNew ? "Created Amulet in inventory — equip it" : $"Enchanted equipped '{targetItem.LongName}'";
            return $"{status} with Fortify {matchedDef.DisplayName} ({amount:+#;-#;0}).";
        }
        private static string TestSkillBookCommand(params string[] rawArgs)
        {
            if (!CustomSkillBookService.IsSkillBooksActive)
            {
                Debug.LogWarning("[CustomSkillFramework] Skill Books mod was not found or is disabled; cannot spawn custom skill book.");
                return "Skill Books mod is not active; cannot spawn custom skill books.";
            }
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return MSG_NO_PLAYER_ENTITY;
            string[] args = NormalizeArgs(rawArgs);
            if (args.Length == 0)
            {
                List<CustomSkillDefinition> eligible = CustomSkillBookService.GetBookEligibleSkills();
                if (eligible.Count == 0)
                    return "No book-eligible custom skills are currently registered.";
                int spawnedCount = 0;
                var titles = new List<string>();
                for (int i = 0; i < eligible.Count; i++)
                {
                    DaggerfallUnityItem basicBook = CustomSkillBookService.CreateCustomSkillBook(eligible[i].SkillId, isAdvanced: false);
                    if (basicBook != null)
                    {
                        player.Items.AddItem(basicBook);
                        titles.Add(basicBook.shortName);
                        spawnedCount++;
                    }
                    DaggerfallUnityItem advBook = CustomSkillBookService.CreateCustomSkillBook(eligible[i].SkillId, isAdvanced: true);
                    if (advBook != null)
                    {
                        player.Items.AddItem(advBook);
                        titles.Add(advBook.shortName);
                        spawnedCount++;
                    }
                }
                return $"Added {spawnedCount} custom skill book(s) across {eligible.Count} skill(s): {string.Join(", ", titles)}";
            }
            bool spawnBasic = true;
            bool spawnAdv = true;
            string skillQuery = null;
            string lastToken = args[args.Length - 1];
            bool lastIsBasic = string.Equals(lastToken, "basic", StringComparison.OrdinalIgnoreCase);
            bool lastIsAdv = string.Equals(lastToken, "adv", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(lastToken, "advanced", StringComparison.OrdinalIgnoreCase);
            if (lastIsBasic || lastIsAdv)
            {
                spawnBasic = lastIsBasic;
                spawnAdv = lastIsAdv;
                if (args.Length > 1)
                    skillQuery = JoinSlice(args, 0, args.Length - 1);
            }
            else
            {
                skillQuery = JoinSlice(args, 0, args.Length);
            }
            CustomSkillDefinition targetDef = null;
            if (!string.IsNullOrWhiteSpace(skillQuery))
            {
                targetDef = CustomSkillRegistry.FindDefinition(skillQuery);
                if (targetDef == null)
                    return $"No custom skill found matching '{skillQuery}'.";
                if (!targetDef.AllowSkillBook)
                    return $"Custom skill '{targetDef.DisplayName}' has AllowSkillBook = false.";
            }
            else
            {
                targetDef = CustomSkillBookService.GetRandomBookEligibleSkill();
                if (targetDef == null)
                    return "No book-eligible custom skills are currently registered.";
            }
            var createdNames = new List<string>();
            if (spawnBasic)
            {
                DaggerfallUnityItem basicBook = CustomSkillBookService.CreateCustomSkillBook(targetDef.SkillId, isAdvanced: false);
                if (basicBook != null)
                {
                    player.Items.AddItem(basicBook);
                    createdNames.Add(basicBook.shortName);
                }
            }
            if (spawnAdv)
            {
                DaggerfallUnityItem advBook = CustomSkillBookService.CreateCustomSkillBook(targetDef.SkillId, isAdvanced: true);
                if (advBook != null)
                {
                    player.Items.AddItem(advBook);
                    createdNames.Add(advBook.shortName);
                }
            }
            return $"Added {createdNames.Count} custom skill book(s): {string.Join(", ", createdNames)}";
        }
        private static string TestUnregisterTrigger(params string[] rawArgs)
        {
            string[] args = NormalizeArgs(rawArgs);
            if (args.Length < 2)
                return "Usage: csf_unbind_trigger [skillIdOrDisplayName] [eventKey]";
            string eventKey = args[args.Length - 1];
            string query = JoinSlice(args, 0, args.Length - 1);
            CustomSkillDefinition matchedDef = CustomSkillRegistry.FindDefinition(query);
            string targetId = matchedDef != null ? matchedDef.SkillId : query;
            bool removed = false;
            ModManager.Instance.SendModMessage(
            CustomSkillFrameworkMod.ModTitle,
            ModMessageNames.UNREGISTER_TRIGGER,
            new object[] { targetId, eventKey },
            (msg, data) =>
            {
                if (data is bool ok)
                    removed = ok;
            }
            );
            CustomSkillFrameworkMod.LogTrace($"Console csf_unbind_trigger: skillId='{targetId}', eventKey='{eventKey}', removed={removed}.");
            return removed
            ? $"Unbound trigger '{eventKey}' from '{targetId}' (HasAnyPacifyTriggers={SkillEventTriggerSystem.HasAnyPacifyTriggers})."
            : $"No active trigger '{eventKey}' found for '{targetId}'.";
        }
        private static string TestUnregisterAllTriggers(params string[] rawArgs)
        {
            string[] args = NormalizeArgs(rawArgs);
            if (args.Length < 1)
                return "Usage: csf_unbind_all_triggers [skillIdOrDisplayName...]";
            string query = JoinSlice(args, 0, args.Length);
            CustomSkillDefinition matchedDef = CustomSkillRegistry.FindDefinition(query);
            string targetId = matchedDef != null ? matchedDef.SkillId : query;
            int removedCount = 0;
            ModManager.Instance.SendModMessage(
            CustomSkillFrameworkMod.ModTitle,
            ModMessageNames.UNREGISTER_ALL_TRIGGERS_FOR_SKILL,
            targetId,
            (msg, data) =>
            {
                if (data is int count)
                    removedCount = count;
            }
            );
            CustomSkillFrameworkMod.LogTrace($"Console csf_unbind_all_triggers: skillId='{targetId}', removedCount={removedCount}.");
            return $"Unbound {removedCount} trigger(s) from '{targetId}' (HasAnyPacifyTriggers={SkillEventTriggerSystem.HasAnyPacifyTriggers}).";
        }
        private static string UnlockCustomSkillCommand(params string[] rawArgs)
        {
            string[] args = NormalizeArgs(rawArgs);
            if (args.Length < 1)
                return "Usage: csf_unlock [skillIdOrDisplayName...]";
            string query = JoinSlice(args, 0, args.Length);
            CustomSkillDefinition matchedDef = CustomSkillRegistry.FindDefinition(query);
            string targetId = matchedDef != null ? matchedDef.SkillId : query;
            bool unlocked = false;
            ModManager.Instance.SendModMessage(
            CustomSkillFrameworkMod.ModTitle,
            ModMessageNames.UNLOCK_SKILL,
            targetId,
            (msg, data) =>
            {
                if (data is bool ok)
                    unlocked = ok;
            }
            );
            return unlocked
            ? $"Unlocked custom skill '{targetId}'."
            : $"Skill '{targetId}' was already unlocked or is not registered.";
        }
        private static string TestRegisterHiddenSkill(params string[] rawArgs)
        {
            string[] args = NormalizeArgs(rawArgs);
            string id = args.Length > 0 ? args[0] : "TestMod.Runecrafting";
            string name = args.Length > 1 ? args[1] : "Runecrafting";
            string unlockEventsCsv = args.Length > 2 ? args[2] : "OnJournalOpened,OnSpellbookOpened";
            bool showInGuild = args.Length > 3 && bool.TryParse(args[3], out bool parsedGuild) ? parsedGuild : true;
            string lockedMsg = args.Length > 4 ? args[4] : "We do not teach %s to the uninitiated.";
            var unlockKeys = new List<string>();
            if (!string.IsNullOrWhiteSpace(unlockEventsCsv))
            {
                string[] parts = unlockEventsCsv.Split(',');
                for (int i = 0; i < parts.Length; i++)
                {
                    if (!string.IsNullOrWhiteSpace(parts[i]))
                        unlockKeys.Add(parts[i].Trim());
                }
            }
            var payload = new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, id },
                { SkillDefinitionKeys.DISPLAY_NAME, name },
                { SkillDefinitionKeys.GOVERNING_STAT, DFCareer.Stats.Intelligence },
                { SkillDefinitionKeys.START_HIDDEN, true },
                { SkillDefinitionKeys.UNLOCK_EVENT_KEYS, unlockKeys },
                { SkillDefinitionKeys.SHOW_IN_GUILD_TRAINING_WHILE_HIDDEN, showInGuild },
                { SkillDefinitionKeys.LOCKED_GUILD_TRAINING_MESSAGE, lockedMsg },
                { SkillDefinitionKeys.ALLOW_LOOT_WHILE_HIDDEN, false },
                { SkillDefinitionKeys.ALLOW_BOOK_WHILE_HIDDEN, false }
            };
            ModManager.Instance.SendModMessage(
                CustomSkillFrameworkMod.ModTitle,
                ModMessageNames.REGISTER_SKILL,
                payload
            );
            return $"Registered hidden skill '{name}' ({id}) [UnlockEventKeys='{string.Join(", ", unlockKeys)}', LockedMsg='{lockedMsg}'].";
        }
        private static string TestRegisterVanillaTrigger(params string[] rawArgs)
        {
            string[] args = NormalizeArgs(rawArgs);
            string skillInput = args.Length > 0 ? args[0] : "Stealth";
            string eventKey = args.Length > 1 ? args[1] : "OnJournalOpened";
            short flatAmount = (args.Length > 2 && short.TryParse(args[2], out short parsed)) ? parsed : (short)3;
            DFCareer.Skills parsedSkill = SkillEventTriggerSystem.ParseVanillaSkillObject(skillInput);
            if (parsedSkill == DFCareer.Skills.None || parsedSkill == DFCareer.Skills.Count)
                return $"Unknown vanilla skill '{skillInput}'. Use a DFCareer.Skills name (e.g. Stealth, Running, Medical).";
            var payload = new Dictionary<string, object>
            {
                { SkillDefinitionKeys.VANILLA_SKILL, parsedSkill },
                { SkillDefinitionKeys.EVENT_KEY, eventKey },
                { SkillDefinitionKeys.FLAT_AMOUNT, flatAmount },
                { SkillDefinitionKeys.MULTIPLIER, 0.0f }
            };
            bool ok = false;
            ModManager.Instance.SendModMessage(
                CustomSkillFrameworkMod.ModTitle,
                ModMessageNames.REGISTER_VANILLA_TRIGGER,
                payload,
            (msg, data) =>
            {
                if (data is bool res)
                    ok = res;
            }
            );
            return ok
            ? $"Bound trigger '{eventKey}' -> Vanilla '{parsedSkill}' (+{flatAmount} uses)."
            : $"Failed to bind trigger '{eventKey}' -> Vanilla '{parsedSkill}'.";
        }
        private static string TestUnregisterVanillaTrigger(params string[] rawArgs)
        {
            string[] args = NormalizeArgs(rawArgs);
            if (args.Length < 2)
                return "Usage: csf_unbind_vanilla_trigger [vanillaSkill] [eventKey]";
            DFCareer.Skills parsedSkill = SkillEventTriggerSystem.ParseVanillaSkillObject(args[0]);
            if (parsedSkill == DFCareer.Skills.None || parsedSkill == DFCareer.Skills.Count)
                return $"Unknown vanilla skill '{args[0]}'.";
            string eventKey = args[1];
            bool removed = false;
            ModManager.Instance.SendModMessage(
            CustomSkillFrameworkMod.ModTitle,
            ModMessageNames.UNREGISTER_VANILLA_TRIGGER,
            new object[] { parsedSkill, eventKey },
            (msg, data) =>
            {
                if (data is bool res)
                    removed = res;
            }
            );
            return removed
            ? $"Unbound trigger '{eventKey}' from Vanilla '{parsedSkill}'."
            : $"No active trigger '{eventKey}' found for Vanilla '{parsedSkill}'.";
        }
    }
}