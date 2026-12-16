using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallConnect.Arena2;

namespace CustomSkillFramework
{
    /// <summary>
    /// Implements console commands for inspecting and mutating custom skill levels, advancement
    /// evaluations, temporary modifiers, skill checks, item enchantments, and guild training/promotion testing.
    /// </summary>
    /// <seealso cref="CustomSkillConsoleCommands"/>
    internal static class CustomSkillProgressionConsoleCommands
    {
        private const int ScholarsFactionId = 513;
        private const int CommonersFactionId = 510;
        private const int UnderworldFactionId = 514;

        private const string DEFAULT_TEST_SKILL_NAME = "Foraging";
        private const string DEFAULT_TEST_GUILD_NAME = "Mages Guild";
        private const string MSG_NO_PLAYER_ENTITY = "No active PlayerEntity found.";

        private static readonly FieldInfo guildLastRankChangeField =
            typeof(Guild).GetField("lastRankChange", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>
        /// Handles <c>csf_test_guild</c>, binding a custom skill (resolved by ID or display name)
        /// to a guild for training and rank advancement via <see cref="ModMessageNames.REGISTER_GUILD_SKILL"/>.
        /// </summary>
        /// <param name="rawArgs">Raw console arguments: <c>[displayName] [guildName...]</c>.</param>
        /// <returns>Human-readable status message printed to the console.</returns>
        /// <seealso cref="TestGuildPromotionSetup"/>
        public static string TestRegisterGuildSkill(params string[] rawArgs)
        {
            string[] args = CustomSkillConsoleCommands.NormalizeArgs(rawArgs);
            CustomSkillFrameworkMod.LogTrace($"CustomSkillProgressionConsoleCommands.TestRegisterGuildSkill: enter (argCount={args.Length}).");

            string queryName = DEFAULT_TEST_SKILL_NAME;
            string guildName = DEFAULT_TEST_GUILD_NAME;
            if (args.Length == 1)
            {
                queryName = args[0];
            }
            else if (args.Length >= 2)
            {
                // Find the longest prefix matching a registered custom skill so multi-word skill and guild names both split cleanly
                int splitIdx = 1;
                for (int i = args.Length - 1; i >= 1; i--)
                {
                    string candidateSkill = CustomSkillConsoleCommands.JoinSlice(args, 0, i);
                    if (CustomSkillRegistry.FindDefinition(candidateSkill) != null)
                    {
                        splitIdx = i;
                        break;
                    }
                }
                queryName = CustomSkillConsoleCommands.JoinSlice(args, 0, splitIdx);
                guildName = CustomSkillConsoleCommands.JoinSlice(args, splitIdx, args.Length - splitIdx);
            }

            CustomSkillDefinition matchedDef = CustomSkillRegistry.FindDefinition(queryName);
            if (matchedDef == null)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillProgressionConsoleCommands.TestRegisterGuildSkill: early exit (no skill matched '{queryName}').");
                return $"No custom skill found matching '{queryName}'. Run csf_test_register first.";
            }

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
            CustomSkillFrameworkMod.LogTrace($"CustomSkillProgressionConsoleCommands.TestRegisterGuildSkill: exit (skill='{matchedDef.SkillId}', guild='{guildName}').");
            return $"Bound guild skill '{matchedDef.DisplayName}' ({matchedDef.SkillId}) -> '{guildName}' (Training & Rank enabled).";
        }

        /// <summary>
        /// Handles <c>csf_test_guild_promo</c>, raising guild and social-group reputation and rewinding
        /// the 28-day guild promotion cooldown so joining or rank promotion can be tested immediately.
        /// </summary>
        /// <param name="rawArgs">Raw console arguments: <c>[reputation] [guildName...]</c>.</param>
        /// <returns>Human-readable summary of updated faction reputations and cooldown state.</returns>
        /// <seealso cref="TryResolveGuildGroup"/>
        public static string TestGuildPromotionSetup(params string[] rawArgs)
        {
            string[] args = CustomSkillConsoleCommands.NormalizeArgs(rawArgs);
            CustomSkillFrameworkMod.LogTrace($"CustomSkillProgressionConsoleCommands.TestGuildPromotionSetup: enter (argCount={args.Length}).");

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            GuildManager guildManager = GameManager.Instance?.GuildManager;
            if (player == null || guildManager == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillProgressionConsoleCommands.TestGuildPromotionSetup: early exit (PlayerEntity or GuildManager null).");
                return "No active PlayerEntity or GuildManager found.";
            }

            int targetRep = (args.Length > 0 && int.TryParse(args[0], out int parsedRep)) ? parsedRep : 50;
            string guildNameInput = args.Length > 1 ? CustomSkillConsoleCommands.JoinSlice(args, 1, args.Length - 1) : DEFAULT_TEST_GUILD_NAME;

            if (!TryResolveGuildGroup(guildNameInput, out FactionFile.GuildGroups guildGroup))
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillProgressionConsoleCommands.TestGuildPromotionSetup: early exit (unknown guild '{guildNameInput}').");
                return $"Unknown guild '{guildNameInput}'. Try e.g. 'Mages Guild', 'Fighters Guild', 'Thieves Guild', or 'Dark Brotherhood'.";
            }

            IGuild guild = guildManager.GetGuild(guildGroup);
            if (guild == null)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillProgressionConsoleCommands.TestGuildPromotionSetup: early exit (GetGuild returned null for {guildGroup}).");
                return $"Could not resolve guild for '{guildNameInput}'.";
            }

            int factionId = guildManager.GetGuildFactionId(guildGroup);
            if (factionId <= 0)
                factionId = guild.GetFactionId();

            int currentRep = player.FactionData.GetReputation(factionId);
            if (currentRep < targetRep)
                player.FactionData.ChangeReputation(factionId, targetRep - currentRep, false);

            // Boost base social factions required by DFU guild membership/rank gates
            BoostSocialFaction(player, ScholarsFactionId, 20);
            BoostSocialFaction(player, CommonersFactionId, 20);
            BoostSocialFaction(player, UnderworldFactionId, 20);

            int finalRep = player.FactionData.GetReputation(factionId);
            int scholarRep = player.FactionData.GetReputation(ScholarsFactionId);
            if (guild.IsMember() && guild is Guild guildBase && guildLastRankChangeField != null)
            {
                int currentDay = Guild.CalculateDaySinceZero(DaggerfallUnity.Instance.WorldTime.Now);
                guildLastRankChangeField.SetValue(guildBase, currentDay - 29);
                CustomSkillFrameworkMod.LogTrace($"CustomSkillProgressionConsoleCommands.TestGuildPromotionSetup: exit (member guild='{guildNameInput}', rep={finalRep}, cooldownRewound=true).");
                return $"Set '{guildNameInput}' (FactionId={factionId}) rep={finalRep}, Scholars={scholarRep}, rewound 28-day cooldown (Rank: {guild.Rank} - '{guild.GetTitle()}'). Talk to a guild NPC to trigger promotion!";
            }

            CustomSkillFrameworkMod.LogTrace($"CustomSkillProgressionConsoleCommands.TestGuildPromotionSetup: exit (non-member guild='{guildNameInput}', rep={finalRep}).");
            return $"Set '{guildNameInput}' (FactionId={factionId}) rep={finalRep}, Scholars={scholarRep} (Not yet a member). Click 'Join Guild' at a {guildNameInput} NPC to test joining eligibility!";
        }

        /// <summary>
        /// Handles <c>csf_set_skill</c> and <c>setcustomskill</c>, setting a custom skill's permanent
        /// level (clamped to <c>[1, 100]</c>) and resetting its accumulated uses to <c>0</c>.
        /// </summary>
        /// <param name="rawArgs">Raw console arguments: <c>[displayName...] [level]</c>.</param>
        /// <returns>Human-readable confirmation or usage string.</returns>
        public static string SetCustomSkillCommand(params string[] rawArgs)
        {
            string[] args = CustomSkillConsoleCommands.NormalizeArgs(rawArgs);
            CustomSkillFrameworkMod.LogTrace($"CustomSkillProgressionConsoleCommands.SetCustomSkillCommand: enter (argCount={args.Length}).");

            if (args.Length < 2 || !short.TryParse(args[args.Length - 1], out short newLevel))
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillProgressionConsoleCommands.SetCustomSkillCommand: early exit (invalid arguments).");
                return "Usage: csf_set_skill [DisplayName...] [Level (1-100)]";
            }

            string targetName = CustomSkillConsoleCommands.JoinSlice(args, 0, args.Length - 1);
            if (string.IsNullOrEmpty(targetName))
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillProgressionConsoleCommands.SetCustomSkillCommand: early exit (empty DisplayName).");
                return "Usage: csf_set_skill [DisplayName...] [Level (1-100)]";
            }
            CustomSkillDefinition matchedDef = CustomSkillRegistry.FindDefinition(targetName);
            if (matchedDef == null)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillProgressionConsoleCommands.SetCustomSkillCommand: early exit (no skill matched '{targetName}').");
                return $"No custom skill found matching '{targetName}'.";
            }
            if (!CustomSkillRegistry.ActiveStates.TryGetValue(matchedDef.SkillId, out CustomSkillState state))
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillProgressionConsoleCommands.SetCustomSkillCommand: early exit (no active state for '{matchedDef.SkillId}').");
                return $"Custom skill '{matchedDef.DisplayName}' has no active state.";
            }
            short clampedLevel = (short)Mathf.Clamp(newLevel, 1, 100);
            state.Level = clampedLevel;
            state.Uses = 0;
            CustomSkillFrameworkMod.LogTrace($"CustomSkillProgressionConsoleCommands.SetCustomSkillCommand: exit ('{matchedDef.SkillId}' -> {state.Level}%).");
            return $"Set '{matchedDef.DisplayName}' ({matchedDef.SkillId}) to {state.Level}% (Tier: {state.Tier}).";
        }
        /// <summary>
        /// Handles <c>csf_raise_skills</c> and <c>raiseskill</c>, either forcing an immediate level-up
        /// on a named custom skill or evaluating all custom skills for advancement.
        /// </summary>
        /// <param name="rawArgs">Optional custom skill display name or ID.</param>
        /// <returns>Human-readable summary of skill advancement results.</returns>
        /// <seealso cref="CustomSkillAdvancementSystem.EvaluateAllSkills"/>
        public static string RaiseSkillsCommand(params string[] rawArgs)
        {
            string[] args = CustomSkillConsoleCommands.NormalizeArgs(rawArgs);
            CustomSkillFrameworkMod.LogTrace($"CustomSkillProgressionConsoleCommands.RaiseSkillsCommand: enter (argCount={args.Length}).");
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillProgressionConsoleCommands.RaiseSkillsCommand: early exit (PlayerEntity null).");
                return MSG_NO_PLAYER_ENTITY;
            }
            if (args.Length > 0)
            {
                string targetName = CustomSkillConsoleCommands.JoinSlice(args, 0, args.Length);
                if (string.IsNullOrEmpty(targetName))
                {
                    CustomSkillFrameworkMod.LogTrace("CustomSkillProgressionConsoleCommands.RaiseSkillsCommand: early exit (empty DisplayName).");
                    return "Usage: raiseskill [DisplayName...]";
                }
                CustomSkillDefinition matchedDef = CustomSkillRegistry.FindDefinition(targetName);
                if (matchedDef == null)
                {
                    CustomSkillFrameworkMod.LogTrace($"CustomSkillProgressionConsoleCommands.RaiseSkillsCommand: early exit (no skill matched '{targetName}').");
                    return $"No custom skill found matching '{targetName}'.";
                }
                if (!CustomSkillRegistry.ActiveStates.TryGetValue(matchedDef.SkillId, out CustomSkillState state))
                {
                    CustomSkillFrameworkMod.LogTrace($"CustomSkillProgressionConsoleCommands.RaiseSkillsCommand: early exit (no active state for '{matchedDef.SkillId}').");
                    return $"Custom skill '{matchedDef.DisplayName}' has no active state.";
                }
                state.Uses = short.MaxValue;
                CustomSkillAdvancementSystem.EvaluateAllSkills(player);
                CustomSkillFrameworkMod.LogTrace($"CustomSkillProgressionConsoleCommands.RaiseSkillsCommand: exit (raised '{matchedDef.SkillId}' -> {state.Level}%).");
                return $"Leveled up '{matchedDef.DisplayName}' -> {state.Level}% (Tier: {state.Tier}, Cycle Gains: {CustomSkillAdvancementSystem.CycleCustomLevelUpGains}).";
            }
            CustomSkillAdvancementSystem.EvaluateAllSkills(player);
            CustomSkillFrameworkMod.LogTrace($"CustomSkillProgressionConsoleCommands.RaiseSkillsCommand: exit (evaluated all skills; cycleGains={CustomSkillAdvancementSystem.CycleCustomLevelUpGains}).");
            return $"Evaluated all custom skills (Cycle Gains: {CustomSkillAdvancementSystem.CycleCustomLevelUpGains}).";
        }
        /// <summary>
        /// Handles <c>csf_buff</c>, applying or clearing a signed fortify/drain modifier on a custom skill
        /// via <see cref="ModMessageNames.MODIFY_SKILL"/>.
        /// </summary>
        /// <param name="rawArgs">Raw console arguments: <c>[displayName...] [amount] [optionalDuration] [optionalSourceId]</c>.</param>
        /// <returns>Human-readable summary of base and live skill levels.</returns>
        /// <seealso cref="CustomSkillModifierSystem.AddOrUpdateModifier"/>
        public static string BuffCustomSkillCommand(params string[] rawArgs)
        {
            string[] args = CustomSkillConsoleCommands.NormalizeArgs(rawArgs);
            CustomSkillFrameworkMod.LogTrace($"CustomSkillProgressionConsoleCommands.BuffCustomSkillCommand: enter (argCount={args.Length}).");
            if (args.Length < 2)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillProgressionConsoleCommands.BuffCustomSkillCommand: early exit (fewer than 2 arguments).");
                return "Usage: csf_buff [DisplayName...] [Amount (+/-)] [OptionalDurationSeconds] [OptionalSourceId]";
            }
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
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillProgressionConsoleCommands.BuffCustomSkillCommand: early exit (no numeric amount token found).");
                return "Usage: csf_buff [DisplayName...] [Amount (+/-)] [OptionalDurationSeconds] [OptionalSourceId]";
            }
            string queryName = CustomSkillConsoleCommands.JoinSlice(args, 0, amountIdx);
            CustomSkillDefinition matchedDef = CustomSkillRegistry.FindDefinition(queryName);
            if (matchedDef == null)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillProgressionConsoleCommands.BuffCustomSkillCommand: early exit (no skill matched '{queryName}').");
                return $"No custom skill found matching '{queryName}'.";
            }
            uint duration = (args.Length > amountIdx + 1 && uint.TryParse(args[amountIdx + 1], out uint parsedDur)) ? parsedDur : 0u;
            string sourceId = (args.Length > amountIdx + 2 && !string.IsNullOrWhiteSpace(args[amountIdx + 2]))
            ? CustomSkillConsoleCommands.JoinSlice(args, amountIdx + 2, args.Length - (amountIdx + 2))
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
            CustomSkillFrameworkMod.LogTrace($"CustomSkillProgressionConsoleCommands.BuffCustomSkillCommand: exit (skill='{matchedDef.SkillId}', amount={amount}, duration={duration}, live={liveVal}%).");
            return $"Applied {amount:+#;-#;0} modifier ('{sourceId}') to '{matchedDef.DisplayName}'{durText}. Base: {baseVal}% -> Live: {liveVal}%";
        }
        /// <summary>
        /// Handles <c>csf_roll</c>, executing a vanilla-parity <see cref="ModMessageNames.ROLL_SKILL_CHECK"/>
        /// against a custom skill and formatting the roll, chance, and tally outcome.
        /// </summary>
        /// <param name="rawArgs">Raw console arguments: <c>[displayName...] [optionalDifficulty]</c>.</param>
        /// <returns>Formatted roll result string.</returns>
        public static string RollSkillCheckCommand(params string[] rawArgs)
        {
            string[] args = CustomSkillConsoleCommands.NormalizeArgs(rawArgs);
            CustomSkillFrameworkMod.LogTrace($"CustomSkillProgressionConsoleCommands.RollSkillCheckCommand: enter (argCount={args.Length}).");
            string queryName = DEFAULT_TEST_SKILL_NAME;
            int difficulty = 0;
            if (args.Length >= 2 && int.TryParse(args[args.Length - 1], out int parsedDiff))
            {
                difficulty = parsedDiff;
                queryName = CustomSkillConsoleCommands.JoinSlice(args, 0, args.Length - 1);
            }
            else if (args.Length >= 1)
            {
                queryName = CustomSkillConsoleCommands.JoinSlice(args, 0, args.Length);
            }
            CustomSkillDefinition matchedDef = CustomSkillRegistry.FindDefinition(queryName);
            if (matchedDef == null)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillProgressionConsoleCommands.RollSkillCheckCommand: early exit (no skill matched '{queryName}').");
                return $"No custom skill found matching '{queryName}'.";
            }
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
            CustomSkillFrameworkMod.LogTrace($"CustomSkillProgressionConsoleCommands.RollSkillCheckCommand: exit ({summary}).");
            return summary;
        }
        /// <summary>
        /// Handles <c>csf_enchant</c>, enchanting the player's first equipped item (or spawning an
        /// enchanted Amulet) with <c>Fortify [Custom Skill]</c>.
        /// </summary>
        /// <param name="rawArgs">Raw console arguments: <c>[displayName...] [optionalAmount]</c>.</param>
        /// <returns>Human-readable confirmation message.</returns>
        /// <seealso cref="CustomSkillEnchantmentRegistry.EnchantItem"/>
        public static string EnchantTestItemCommand(params string[] rawArgs)
        {
            string[] args = CustomSkillConsoleCommands.NormalizeArgs(rawArgs);
            CustomSkillFrameworkMod.LogTrace($"CustomSkillProgressionConsoleCommands.EnchantTestItemCommand: enter (argCount={args.Length}).");
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillProgressionConsoleCommands.EnchantTestItemCommand: early exit (PlayerEntity null).");
                return MSG_NO_PLAYER_ENTITY;
            }
            string queryName = DEFAULT_TEST_SKILL_NAME;
            int amount = 15;
            if (args.Length >= 2 && int.TryParse(args[args.Length - 1], out int parsedAmt))
            {
                amount = parsedAmt;
                queryName = CustomSkillConsoleCommands.JoinSlice(args, 0, args.Length - 1);
            }
            else if (args.Length >= 1)
            {
                queryName = CustomSkillConsoleCommands.JoinSlice(args, 0, args.Length);
            }
            CustomSkillDefinition matchedDef = CustomSkillRegistry.FindDefinition(queryName);
            if (matchedDef == null)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillProgressionConsoleCommands.EnchantTestItemCommand: early exit (no skill matched '{queryName}').");
                return $"No custom skill found matching '{queryName}'.";
            }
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
            CustomSkillFrameworkMod.LogTrace($"CustomSkillProgressionConsoleCommands.EnchantTestItemCommand: exit ('{matchedDef.SkillId}' {amount:+#;-#;0} on '{targetItem.LongName}').");
            string status = createdNew ? "Created Amulet in inventory — equip it" : $"Enchanted equipped '{targetItem.LongName}'";
            return $"{status} with Fortify {matchedDef.DisplayName} ({amount:+#;-#;0}).";
        }
        /// <summary>
        /// Ensures the player's reputation with <paramref name="socialFactionId"/> is at least <paramref name="minRep"/>.
        /// </summary>
        /// <param name="player">The active <see cref="PlayerEntity"/>.</param>
        /// <param name="socialFactionId">The social faction ID (e.g., Scholars, Commoners, Underworld).</param>
        /// <param name="minRep">The minimum reputation floor to enforce.</param>
        private static void BoostSocialFaction(PlayerEntity player, int socialFactionId, int minRep)
        {
            int cur = player.FactionData.GetReputation(socialFactionId);
            if (cur < minRep)
                player.FactionData.ChangeReputation(socialFactionId, minRep - cur, false);
        }

        /// <summary>
        /// Resolves a user-supplied guild name string to a <see cref="FactionFile.GuildGroups"/> enum value.
        /// </summary>
        /// <param name="guildName">The guild name or keyword entered by the user.</param>
        /// <param name="guildGroup">Receives the resolved <see cref="FactionFile.GuildGroups"/> enum value.</param>
        /// <returns><see langword="true"/> if a supported guild group matched; otherwise, <see langword="false"/>.</returns>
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
    }
}