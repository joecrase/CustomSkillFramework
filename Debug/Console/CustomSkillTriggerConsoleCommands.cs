using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    /// <summary>
    /// Implements console commands for registering test custom skills, hidden/unlockable skills,
    /// custom-skill tallies, and custom or vanilla gameplay event triggers via <see cref="ModManager"/>.
    /// </summary>
    /// <seealso cref="CustomSkillConsoleCommands"/>
    internal static class CustomSkillTriggerConsoleCommands
    {
        private const string DEFAULT_TEST_SKILL_ID = "TestMod.Foraging";
        private const string DEFAULT_TEST_SKILL_NAME = "Foraging";

        /// <summary>
        /// Handles <c>csf_test_register</c>, registering a standard test custom skill via
        /// <see cref="ModMessageNames.REGISTER_SKILL"/>.
        /// </summary>
        /// <param name="rawArgs">Optional arguments: <c>[skillId] [displayName...]</c>.</param>
        /// <returns>Confirmation message printed to the console.</returns>
        /// <seealso cref="RegisterDefaultTestSkill"/>
        public static string TestRegisterSkill(params string[] rawArgs)
        {
            string[] args = CustomSkillConsoleCommands.NormalizeArgs(rawArgs);
            string id = args.Length > 0 ? args[0] : DEFAULT_TEST_SKILL_ID;
            string name = args.Length > 1 ? CustomSkillConsoleCommands.JoinSlice(args, 1, args.Length - 1) : DEFAULT_TEST_SKILL_NAME;
            RegisterTestSkillCore(id, name);
            return $"Sent RegisterSkill message for '{name}' ({id}).";
        }

        /// <summary>
        /// Sends a <see cref="ModMessageNames.REGISTER_SKILL"/> payload for <paramref name="id"/> and <paramref name="name"/>.
        /// </summary>
        /// <param name="id">The unique skill identifier.</param>
        /// <param name="name">The display name shown in UI screens.</param>
        internal static void RegisterTestSkillCore(string id, string name)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillTriggerConsoleCommands.RegisterTestSkillCore: enter (id='{id}', name='{name}').");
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
            CustomSkillFrameworkMod.LogTrace($"CustomSkillTriggerConsoleCommands.RegisterTestSkillCore: exit (id='{id}', name='{name}').");
        }

        /// <summary>
        /// Handles <c>csf_test_hidden</c>, registering a locked/hidden test custom skill with optional
        /// unlock event keys and guild training visibility settings.
        /// </summary>
        /// <param name="rawArgs">Optional arguments: <c>[skillId] [displayName] [unlockEventsCsv] [showInGuild] [lockedMsg]</c>.</param>
        /// <returns>Confirmation message summarizing the registered hidden skill.</returns>
        /// <seealso cref="UnlockCustomSkillCommand"/>
        public static string TestRegisterHiddenSkill(params string[] rawArgs)
        {
            string[] args = CustomSkillConsoleCommands.NormalizeArgs(rawArgs);
            string id = args.Length > 0 ? args[0] : "TestMod.Runecrafting";
            string name = args.Length > 1 ? args[1] : "Runecrafting";
            string unlockEventsCsv = args.Length > 2 ? args[2] : "OnJournalOpened,OnSpellbookOpened";
            bool showInGuild = args.Length <= 3 || !bool.TryParse(args[3], out bool parsedGuild) || parsedGuild;
            string lockedMsg = args.Length > 4 ? args[4] : "We do not teach %s to the uninitiated.";

            List<string> unlockKeys = RegisterHiddenSkillCore(id, name, unlockEventsCsv, showInGuild, lockedMsg);
            return $"Registered hidden skill '{name}' ({id}) [UnlockEventKeys='{string.Join(", ", unlockKeys)}', LockedMsg='{lockedMsg}'].";
        }

        /// <summary>
        /// Builds and dispatches a <see cref="ModMessageNames.REGISTER_SKILL"/> payload configured with
        /// <see cref="SkillDefinitionKeys.START_HIDDEN"/> set to <see langword="true"/>.
        /// </summary>
        /// <returns>The parsed list of unlock event keys attached to the hidden skill.</returns>
        internal static List<string> RegisterHiddenSkillCore(
            string id,
            string name,
            string unlockEventsCsv,
            bool showInGuild,
            string lockedMsg)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillTriggerConsoleCommands.RegisterHiddenSkillCore: enter (id='{id}', name='{name}', showInGuild={showInGuild}).");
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
            CustomSkillFrameworkMod.LogTrace($"CustomSkillTriggerConsoleCommands.RegisterHiddenSkillCore: exit (id='{id}', unlockKeyCount={unlockKeys.Count}).");
            return unlockKeys;
        }

        /// <summary>
        /// Handles <c>csf_tally</c>, dispatching <see cref="ModMessageNames.TALLY_SKILL"/> for a custom skill.
        /// </summary>
        /// <param name="rawArgs">Raw console arguments: <c>[skillIdOrDisplayName...] [amount]</c>.</param>
        /// <returns>Confirmation or usage string.</returns>
        public static string TestTallySkill(params string[] rawArgs)
        {
            string[] args = CustomSkillConsoleCommands.NormalizeArgs(rawArgs);
            CustomSkillFrameworkMod.LogTrace($"CustomSkillTriggerConsoleCommands.TestTallySkill: enter (argCount={args.Length}).");

            if (args.Length < 2 || !short.TryParse(args[args.Length - 1], out short amount))
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillTriggerConsoleCommands.TestTallySkill: early exit (invalid arguments).");
                return "Usage: csf_tally [skillIdOrDisplayName...] [amount]";
            }

            string query = CustomSkillConsoleCommands.JoinSlice(args, 0, args.Length - 1);
            CustomSkillDefinition matchedDef = CustomSkillRegistry.FindDefinition(query);
            string targetId = matchedDef != null ? matchedDef.SkillId : query;
            ModManager.Instance.SendModMessage(
                CustomSkillFrameworkMod.ModTitle,
                ModMessageNames.TALLY_SKILL,
                new object[] { targetId, amount }
            );
            CustomSkillFrameworkMod.LogTrace($"CustomSkillTriggerConsoleCommands.TestTallySkill: exit (target='{targetId}', amount={amount}).");
            return $"Sent TallySkill ({amount}) for '{targetId}'.";
        }

        /// <summary>
        /// Handles <c>csf_test_trigger</c>, binding a gameplay event key to a custom skill via
        /// <see cref="ModMessageNames.REGISTER_TRIGGER"/>.
        /// </summary>
        /// <param name="rawArgs">Optional arguments: <c>[skillId] [eventKey] [flatAmount]</c>.</param>
        /// <returns>Confirmation string.</returns>
        public static string TestRegisterTrigger(params string[] rawArgs)
        {
            string[] args = CustomSkillConsoleCommands.NormalizeArgs(rawArgs);
            CustomSkillFrameworkMod.LogTrace($"CustomSkillTriggerConsoleCommands.TestRegisterTrigger: enter (argCount={args.Length}).");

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
            CustomSkillFrameworkMod.LogTrace($"CustomSkillTriggerConsoleCommands.TestRegisterTrigger: exit (skillId='{skillId}', eventKey='{eventKey}', flatAmount={flatAmount}).");
            return $"Bound trigger '{eventKey}' -> '{skillId}' (+{flatAmount} uses).";
        }

        /// <summary>
        /// Handles <c>csf_unbind_trigger</c>, removing a specific <c>(skillId, eventKey)</c> trigger binding.
        /// </summary>
        /// <param name="rawArgs">Raw console arguments: <c>[skillIdOrDisplayName] [eventKey]</c>.</param>
        /// <returns>Status message indicating whether the trigger was removed.</returns>
        public static string TestUnregisterTrigger(params string[] rawArgs)
        {
            string[] args = CustomSkillConsoleCommands.NormalizeArgs(rawArgs);
            CustomSkillFrameworkMod.LogTrace($"CustomSkillTriggerConsoleCommands.TestUnregisterTrigger: enter (argCount={args.Length}).");
            if (args.Length < 2)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillTriggerConsoleCommands.TestUnregisterTrigger: early exit (fewer than 2 arguments).");
                return "Usage: csf_unbind_trigger [skillIdOrDisplayName] [eventKey]";
            }
            string eventKey = args[args.Length - 1];
            string query = CustomSkillConsoleCommands.JoinSlice(args, 0, args.Length - 1);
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
            CustomSkillFrameworkMod.LogTrace($"CustomSkillTriggerConsoleCommands.TestUnregisterTrigger: exit (skillId='{targetId}', eventKey='{eventKey}', removed={removed}).");
            return removed
            ? $"Unbound trigger '{eventKey}' from '{targetId}' (HasAnyPacifyTriggers={SkillEventTriggerSystem.HasAnyPacifyTriggers})."
            : $"No active trigger '{eventKey}' found for '{targetId}'.";
        }
        /// <summary>
        /// Handles <c>csf_unbind_all_triggers</c>, removing every trigger binding associated with a custom skill.
        /// </summary>
        /// <param name="rawArgs">Raw console arguments: <c>[skillIdOrDisplayName...]</c>.</param>
        /// <returns>Status message reporting the count of removed bindings.</returns>
        public static string TestUnregisterAllTriggers(params string[] rawArgs)
        {
            string[] args = CustomSkillConsoleCommands.NormalizeArgs(rawArgs);
            CustomSkillFrameworkMod.LogTrace($"CustomSkillTriggerConsoleCommands.TestUnregisterAllTriggers: enter (argCount={args.Length}).");
            if (args.Length < 1)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillTriggerConsoleCommands.TestUnregisterAllTriggers: early exit (missing SkillId).");
                return "Usage: csf_unbind_all_triggers [skillIdOrDisplayName...]";
            }
            string query = CustomSkillConsoleCommands.JoinSlice(args, 0, args.Length);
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
            CustomSkillFrameworkMod.LogTrace($"CustomSkillTriggerConsoleCommands.TestUnregisterAllTriggers: exit (skillId='{targetId}', removedCount={removedCount}).");
            return $"Unbound {removedCount} trigger(s) from '{targetId}' (HasAnyPacifyTriggers={SkillEventTriggerSystem.HasAnyPacifyTriggers}).";
        }
        /// <summary>
        /// Handles <c>csf_unlock</c>, unlocking a hidden custom skill via <see cref="ModMessageNames.UNLOCK_SKILL"/>.
        /// </summary>
        /// <param name="rawArgs">Raw console arguments: <c>[skillIdOrDisplayName...]</c>.</param>
        /// <returns>Status message indicating whether the skill transitioned to unlocked.</returns>
        public static string UnlockCustomSkillCommand(params string[] rawArgs)
        {
            string[] args = CustomSkillConsoleCommands.NormalizeArgs(rawArgs);
            CustomSkillFrameworkMod.LogTrace($"CustomSkillTriggerConsoleCommands.UnlockCustomSkillCommand: enter (argCount={args.Length}).");
            if (args.Length < 1)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillTriggerConsoleCommands.UnlockCustomSkillCommand: early exit (missing SkillId).");
                return "Usage: csf_unlock [skillIdOrDisplayName...]";
            }
            string query = CustomSkillConsoleCommands.JoinSlice(args, 0, args.Length);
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
            CustomSkillFrameworkMod.LogTrace($"CustomSkillTriggerConsoleCommands.UnlockCustomSkillCommand: exit (skillId='{targetId}', unlocked={unlocked}).");
            return unlocked
            ? $"Unlocked custom skill '{targetId}'."
            : $"Skill '{targetId}' was already unlocked or is not registered.";
        }
        /// <summary>
        /// Handles <c>csf_test_vanilla_trigger</c>, binding a gameplay event key to a vanilla
        /// <see cref="DFCareer.Skills"/> entry via <see cref="ModMessageNames.REGISTER_VANILLA_TRIGGER"/>.
        /// </summary>
        /// <param name="rawArgs">Optional arguments: <c>[vanillaSkill] [eventKey] [flatAmount]</c>.</param>
        /// <returns>Status message indicating whether the vanilla trigger was bound.</returns>
        public static string TestRegisterVanillaTrigger(params string[] rawArgs)
        {
            string[] args = CustomSkillConsoleCommands.NormalizeArgs(rawArgs);
            CustomSkillFrameworkMod.LogTrace($"CustomSkillTriggerConsoleCommands.TestRegisterVanillaTrigger: enter (argCount={args.Length}).");
            string skillInput = args.Length > 0 ? args[0] : "Stealth";
            string eventKey = args.Length > 1 ? args[1] : "OnJournalOpened";
            short flatAmount = (args.Length > 2 && short.TryParse(args[2], out short parsed)) ? parsed : (short)3;
            DFCareer.Skills parsedSkill = SkillEventTriggerSystem.ParseVanillaSkillObject(skillInput);
            if (parsedSkill == DFCareer.Skills.None || parsedSkill == DFCareer.Skills.Count)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillTriggerConsoleCommands.TestRegisterVanillaTrigger: early exit (unknown vanilla skill '{skillInput}').");
                return $"Unknown vanilla skill '{skillInput}'. Use a DFCareer.Skills name (e.g. Stealth, Running, Medical).";
            }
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
            CustomSkillFrameworkMod.LogTrace($"CustomSkillTriggerConsoleCommands.TestRegisterVanillaTrigger: exit (vanillaSkill={parsedSkill}, eventKey='{eventKey}', ok={ok}).");
            return ok
            ? $"Bound trigger '{eventKey}' -> Vanilla '{parsedSkill}' (+{flatAmount} uses)."
            : $"Failed to bind trigger '{eventKey}' -> Vanilla '{parsedSkill}'.";
        }
        /// <summary>
        /// Handles <c>csf_unbind_vanilla_trigger</c>, removing a specific <c>(vanillaSkill, eventKey)</c> trigger binding.
        /// </summary>
        /// <param name="rawArgs">Raw console arguments: <c>[vanillaSkill] [eventKey]</c>.</param>
        /// <returns>Status message indicating whether the vanilla trigger was removed.</returns>
        public static string TestUnregisterVanillaTrigger(params string[] rawArgs)
        {
            string[] args = CustomSkillConsoleCommands.NormalizeArgs(rawArgs);
            CustomSkillFrameworkMod.LogTrace($"CustomSkillTriggerConsoleCommands.TestUnregisterVanillaTrigger: enter (argCount={args.Length}).");
            if (args.Length < 2)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillTriggerConsoleCommands.TestUnregisterVanillaTrigger: early exit (fewer than 2 arguments).");
                return "Usage: csf_unbind_vanilla_trigger [vanillaSkill] [eventKey]";
            }
            DFCareer.Skills parsedSkill = SkillEventTriggerSystem.ParseVanillaSkillObject(args[0]);
            if (parsedSkill == DFCareer.Skills.None || parsedSkill == DFCareer.Skills.Count)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillTriggerConsoleCommands.TestUnregisterVanillaTrigger: early exit (unknown vanilla skill '{args[0]}').");
                return $"Unknown vanilla skill '{args[0]}'.";
            }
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
            CustomSkillFrameworkMod.LogTrace($"CustomSkillTriggerConsoleCommands.TestUnregisterVanillaTrigger: exit (vanillaSkill={parsedSkill}, eventKey='{eventKey}', removed={removed}).");
            return removed
            ? $"Unbound trigger '{eventKey}' from Vanilla '{parsedSkill}'."
            : $"No active trigger '{eventKey}' found for Vanilla '{parsedSkill}'.";
        }
    }
}