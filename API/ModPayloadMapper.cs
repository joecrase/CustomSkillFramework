using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;


namespace CustomSkillFramework
{
    public static class ModPayloadMapper
    {
        /// <summary>
        /// Parses a cross-mod dictionary payload into a <see cref="CustomSkillDefinition"/>, registers
        /// the skill with <see cref="CustomSkillRegistry"/>, and binds any inline triggers or guild
        /// associations declared in the payload.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Requires a non-empty string <see cref="ModPayloadKeys.SKILL_ID"/> entry. Missing optional
        /// metadata fields (<c>DisplayName</c>, <c>Description</c>, <c>UnlockMessage</c>,
        /// <c>LockedGuildTrainingMessage</c>, and <c>GoverningStat</c>) are populated with safe defaults.
        /// </para>
        /// </remarks>
        /// <param name="dict">
        /// The dictionary payload sent by an external mod via <see cref="ModMessageNames.REGISTER_SKILL"/>.
        /// </param>
        /// <returns>
        /// <see langword="true"/> if the skill definition was valid and successfully registered;
        /// otherwise, <see langword="false"/>.
        /// </returns>
        /// <seealso cref="CustomSkillRegistry.Register"/>
        /// <seealso cref="DefinitionFieldMapper{T}.ApplyFromDictionary"/>
        public static bool RegisterSkillFromDictionary(Dictionary<string, object> dict)
        {
            CustomSkillFrameworkMod.LogTrace($"ModPayloadMapper.RegisterSkillFromDictionary: enter (keys={dict?.Count ?? 0}).");

            if (dict == null || !dict.TryGetValue(ModPayloadKeys.SKILL_ID, out object idObj) || !(idObj is string skillId) || string.IsNullOrWhiteSpace(skillId))
            {
                Debug.LogWarning("[CustomSkillFramework] RegisterSkill rejected: missing or empty 'SkillId'.");
                CustomSkillFrameworkMod.LogTrace("ModPayloadMapper.RegisterSkillFromDictionary: early exit (missing or invalid 'SkillId').");
                return false;
            }

            DFCareer.Stats governingStat = ResolveGoverningStat(dict, skillId);

            // Map declarative definition fields first, then enforce canonical SkillId, GoverningStat, and fallback strings
            var def = new CustomSkillDefinition();
            DefinitionFieldMapper<CustomSkillDefinition>.ApplyFromDictionary(def, dict, isPartialUpdate: false);
            def.SkillId = skillId;
            def.GoverningStat = governingStat;
            ApplySkillDefinitionDefaults(def, skillId);
            PopulateUnlockConditionGroups(def, dict);

            if (!CustomSkillRegistry.Register(def))
            {
                CustomSkillFrameworkMod.LogTrace($"ModPayloadMapper.RegisterSkillFromDictionary: early exit (CustomSkillRegistry.Register returned false for '{skillId}').");
                return false;
            }

            // Register optional inline triggers and guild training/advancement bindings after skill registration succeeds
            int triggersBound = BindInlineTriggers(dict, skillId);
            int guildsBound = BindInlineGuilds(dict, skillId);

            CustomSkillFrameworkMod.LogTrace($"ModPayloadMapper.RegisterSkillFromDictionary: exit (SkillId='{skillId}', triggersBound={triggersBound}, guildsBound={guildsBound}, result=true).");
            return true;
        }

        /// <summary>
        /// Populates missing display and UI message strings on a <see cref="CustomSkillDefinition"/>
        /// with standard framework fallback text.
        /// </summary>
        /// <param name="def">
        /// The skill definition instance to normalize.
        /// </param>
        /// <param name="skillId">
        /// The canonical skill identifier used as fallback when <see cref="CustomSkillDefinition.DisplayName"/> is blank.
        /// </param>
        /// <seealso cref="RegisterSkillFromDictionary"/>
        private static void ApplySkillDefinitionDefaults(CustomSkillDefinition def, string skillId)
        {
            if (string.IsNullOrWhiteSpace(def.DisplayName))
                def.DisplayName = skillId;
            if (def.Description == null)
                def.Description = string.Empty;
            if (def.UnlockMessage == null)
                def.UnlockMessage = "You have unlocked the %s skill!";
            if (def.LockedGuildTrainingMessage == null)
                def.LockedGuildTrainingMessage = "You haven't even learned the basics to begin serious training.";
        }

        /// <summary>
        /// Parses nested <see cref="ModPayloadKeys.UNLOCK_CONDITION_GROUPS"/> collections from a skill
        /// payload dictionary and appends non-empty condition groups to <paramref name="def"/>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Expects an outer <see cref="System.Collections.IEnumerable"/> of inner string enumerables
        /// (OR-of-AND condition groups), ignoring bare strings and whitespace-only event keys.
        /// </para>
        /// </remarks>
        /// <param name="def">
        /// The target <see cref="CustomSkillDefinition"/> whose <see cref="CustomSkillDefinition.UnlockConditionGroups"/> list is populated.
        /// </param>
        /// <param name="dict">
        /// The incoming skill registration dictionary.
        /// </param>
        /// <seealso cref="RegisterSkillFromDictionary"/>
        private static void PopulateUnlockConditionGroups(CustomSkillDefinition def, Dictionary<string, object> dict)
        {
            if (!dict.TryGetValue(ModPayloadKeys.UNLOCK_CONDITION_GROUPS, out object groupsObj) ||
                !(groupsObj is System.Collections.IEnumerable outerEnum))
            {
                return;
            }

            foreach (object groupItem in outerEnum)
            {
                // Guard against strings since string implements IEnumerable
                if (!(groupItem is System.Collections.IEnumerable innerEnum) || groupItem is string)
                    continue;

                var groupList = new List<string>();
                foreach (object stepItem in innerEnum)
                {
                    if (stepItem is string stepStr && !string.IsNullOrWhiteSpace(stepStr))
                        groupList.Add(stepStr.Trim());
                }
                if (groupList.Count > 0)
                    def.UnlockConditionGroups.Add(groupList);
            }
        }

        /// <summary>
        /// Registers any inline trigger dictionaries declared under <see cref="ModPayloadKeys.TRIGGERS"/>
        /// for the newly registered skill.
        /// </summary>
        /// <param name="dict">
        /// The incoming skill registration dictionary.
        /// </param>
        /// <param name="skillId">
        /// The skill ID injected into any trigger dictionary that omits <see cref="ModPayloadKeys.SKILL_ID"/>.
        /// </param>
        /// <returns>
        /// The number of inline triggers successfully registered.
        /// </returns>
        /// <seealso cref="SkillEventTriggerSystem.RegisterTriggerFromDictionary"/>
        private static int BindInlineTriggers(Dictionary<string, object> dict, string skillId)
        {
            if (!dict.TryGetValue(ModPayloadKeys.TRIGGERS, out object triggersObj))
                return 0;

            if (!(triggersObj is IEnumerable<Dictionary<string, object>> triggerList))
            {
                Debug.LogWarning($"[CustomSkillFramework] Skill '{skillId}' provided unsupported 'Triggers' payload type '{triggersObj?.GetType().Name ?? "null"}'.");
                return 0;
            }

            int triggersBound = 0;
            foreach (var triggerDict in triggerList)
            {
                if (!triggerDict.ContainsKey(ModPayloadKeys.SKILL_ID))
                    triggerDict[ModPayloadKeys.SKILL_ID] = skillId;
                if (SkillEventTriggerSystem.RegisterTriggerFromDictionary(triggerDict))
                    triggersBound++;
            }
            return triggersBound;
        }

        /// <summary>
        /// Registers any inline guild bindings declared under <see cref="ModPayloadKeys.GUILDS"/>
        /// from either guild-name strings or full binding dictionaries.
        /// </summary>
        /// <param name="dict">
        /// The incoming skill registration dictionary.
        /// </param>
        /// <param name="skillId">
        /// The skill ID associated with each inline guild binding.
        /// </param>
        /// <returns>
        /// The number of inline guild bindings successfully registered.
        /// </returns>
        /// <seealso cref="BindGuildNamesList"/>
        /// <seealso cref="BindGuildDictionariesList"/>
        private static int BindInlineGuilds(Dictionary<string, object> dict, string skillId)
        {
            if (!dict.TryGetValue(ModPayloadKeys.GUILDS, out object guildsObj))
                return 0;

            if (guildsObj is IEnumerable<string> guildNames)
                return BindGuildNamesList(guildNames, skillId);

            if (guildsObj is IEnumerable<Dictionary<string, object>> guildDicts)
                return BindGuildDictionariesList(guildDicts, skillId);

            Debug.LogWarning($"[CustomSkillFramework] Skill '{skillId}' provided unsupported 'Guilds' payload type '{guildsObj?.GetType().Name ?? "null"}'.");
            return 0;
        }

        /// <summary>
        /// Registers default <see cref="GuildCustomSkillBinding"/> entries for each guild name in
        /// <paramref name="guildNames"/> against <paramref name="skillId"/>.
        /// </summary>
        /// <param name="guildNames">
        /// Sequence of target guild names to bind to the custom skill.
        /// </param>
        /// <param name="skillId">
        /// The custom skill identifier being bound.
        /// </param>
        /// <returns>
        /// The count of guild bindings successfully registered.
        /// </returns>
        /// <seealso cref="CustomGuildRegistry.RegisterGuildSkill"/>
        private static int BindGuildNamesList(IEnumerable<string> guildNames, string skillId)
        {
            int guildsBound = 0;
            foreach (string gName in guildNames)
            {
                // Construct a default binding when only the guild name string is supplied
                if (CustomGuildRegistry.RegisterGuildSkill(new GuildCustomSkillBinding
                {
                    SkillId = skillId,
                    GuildName = gName
                }))
                {
                    guildsBound++;
                }
            }
            return guildsBound;
        }

        /// <summary>
        /// Registers full guild binding dictionaries from <paramref name="guildDicts"/>, injecting
        /// <paramref name="skillId"/> into any entry that omits <see cref="ModPayloadKeys.SKILL_ID"/>.
        /// </summary>
        /// <param name="guildDicts">
        /// Sequence of guild binding payload dictionaries.
        /// </param>
        /// <param name="skillId">
        /// The custom skill identifier injected when absent from an individual dictionary.
        /// </param>
        /// <returns>
        /// The count of guild bindings successfully registered.
        /// </returns>
        /// <seealso cref="CustomGuildRegistry.RegisterGuildSkillFromDictionary"/>
        private static int BindGuildDictionariesList(IEnumerable<Dictionary<string, object>> guildDicts, string skillId)
        {
            int guildsBound = 0;
            foreach (var gDict in guildDicts)
            {
                if (!gDict.ContainsKey(ModPayloadKeys.SKILL_ID))
                    gDict[ModPayloadKeys.SKILL_ID] = skillId;
                if (CustomGuildRegistry.RegisterGuildSkillFromDictionary(gDict))
                    guildsBound++;
            }
            return guildsBound;
        }

        /// <summary>
        /// Resolves and validates <see cref="ModPayloadKeys.GOVERNING_STAT"/> from a skill dictionary,
        /// logging a warning and falling back to <see cref="DFCareer.Stats.Intelligence"/> if omitted or invalid.
        /// </summary>
        /// <param name="dict">
        /// The incoming skill registration dictionary.
        /// </param>
        /// <param name="skillId">
        /// The skill identifier included in diagnostic warning logs.
        /// </param>
        /// <returns>
        /// The resolved <see cref="DFCareer.Stats"/> value, or <see cref="DFCareer.Stats.Intelligence"/>
        /// when missing or unrecognized.
        /// </returns>
        /// <seealso cref="ParseEnum{TEnum}"/>
        private static DFCareer.Stats ResolveGoverningStat(Dictionary<string, object> dict, string skillId)
        {
            if (!dict.TryGetValue(ModPayloadKeys.GOVERNING_STAT, out object val) || val == null)
            {
                Debug.LogWarning($"[CustomSkillFramework] Skill '{skillId}' did not specify GoverningStat; defaulting to Intelligence.");
                return DFCareer.Stats.Intelligence;
            }

            DFCareer.Stats parsed = ParseEnum(dict, ModPayloadKeys.GOVERNING_STAT, DFCareer.Stats.None);
            if (parsed == DFCareer.Stats.None || !Enum.IsDefined(typeof(DFCareer.Stats), parsed))
            {
                Debug.LogWarning($"[CustomSkillFramework] Skill '{skillId}' had invalid GoverningStat '{val}'; defaulting to Intelligence.");
                return DFCareer.Stats.Intelligence;
            }

            return parsed;
        }

        /// <summary>
        /// Retrieves a <see cref="string"/> value from <paramref name="dict"/> for <paramref name="key"/>,
        /// returning <paramref name="fallback"/> if the key is absent or not a string.
        /// </summary>
        /// <param name="dict">The source payload dictionary.</param>
        /// <param name="key">The dictionary key to look up.</param>
        /// <param name="fallback">The value returned when <paramref name="key"/> is missing or non-string.</param>
        /// <returns>The matching <see cref="string"/> value, or <paramref name="fallback"/>.</returns>
        public static string GetString(Dictionary<string, object> dict, string key, string fallback)
        {
            return dict.TryGetValue(key, out object val) && val is string s ? s : fallback;
        }

        /// <summary>
        /// Retrieves and converts a <see cref="short"/> value from <paramref name="dict"/> for
        /// <paramref name="key"/>, returning <paramref name="fallback"/> if absent or <see langword="null"/>.
        /// </summary>
        /// <param name="dict">The source payload dictionary.</param>
        /// <param name="key">The dictionary key to look up.</param>
        /// <param name="fallback">The value returned when <paramref name="key"/> is missing or <see langword="null"/>.</param>
        /// <returns>The converted <see cref="short"/> value, or <paramref name="fallback"/>.</returns>
        public static short GetShort(Dictionary<string, object> dict, string key, short fallback)
        {
            return dict.TryGetValue(key, out object val) && val != null ? Convert.ToInt16(val) : fallback;
        }

        /// <summary>
        /// Retrieves and converts an <see cref="int"/> value from <paramref name="dict"/> for
        /// <paramref name="key"/>, returning <paramref name="fallback"/> if absent or <see langword="null"/>.
        /// </summary>
        /// <param name="dict">The source payload dictionary.</param>
        /// <param name="key">The dictionary key to look up.</param>
        /// <param name="fallback">The value returned when <paramref name="key"/> is missing or <see langword="null"/>.</param>
        /// <returns>The converted <see cref="int"/> value, or <paramref name="fallback"/>.</returns>
        public static int GetInt(Dictionary<string, object> dict, string key, int fallback)
        {
            return dict.TryGetValue(key, out object val) && val != null ? Convert.ToInt32(val) : fallback;
        }

        /// <summary>
        /// Retrieves and converts a <see cref="float"/> value from <paramref name="dict"/> for
        /// <paramref name="key"/>, returning <paramref name="fallback"/> if absent or <see langword="null"/>.
        /// </summary>
        /// <param name="dict">The source payload dictionary.</param>
        /// <param name="key">The dictionary key to look up.</param>
        /// <param name="fallback">The value returned when <paramref name="key"/> is missing or <see langword="null"/>.</param>
        /// <returns>The converted <see cref="float"/> value, or <paramref name="fallback"/>.</returns>
        public static float GetFloat(Dictionary<string, object> dict, string key, float fallback)
        {
            return dict.TryGetValue(key, out object val) && val != null ? Convert.ToSingle(val) : fallback;
        }

        /// <summary>
        /// Retrieves and converts a <see cref="bool"/> value from <paramref name="dict"/> for
        /// <paramref name="key"/>, returning <paramref name="fallback"/> if absent or <see langword="null"/>.
        /// </summary>
        /// <param name="dict">The source payload dictionary.</param>
        /// <param name="key">The dictionary key to look up.</param>
        /// <param name="fallback">The value returned when <paramref name="key"/> is missing or <see langword="null"/>.</param>
        /// <returns>The converted <see cref="bool"/> value, or <paramref name="fallback"/>.</returns>
        public static bool GetBool(Dictionary<string, object> dict, string key, bool fallback)
        {
            return dict.TryGetValue(key, out object val) && val != null ? Convert.ToBoolean(val) : fallback;
        }

        /// <summary>
        /// Parses an enum value of type <typeparamref name="TEnum"/> from <paramref name="dict"/> for
        /// <paramref name="key"/>, accepting typed enum instances, case-insensitive or space-separated
        /// enum names, or underlying integer values.
        /// </summary>
        /// <typeparam name="TEnum">
        /// The target value-type enumeration to parse.
        /// </typeparam>
        /// <param name="dict">The source payload dictionary.</param>
        /// <param name="key">The dictionary key to look up.</param>
        /// <param name="fallback">The value returned if the key is missing, <see langword="null"/>, or cannot be parsed.</param>
        /// <returns>
        /// The parsed <typeparamref name="TEnum"/> value, or <paramref name="fallback"/> on failure.
        /// </returns>
        public static TEnum ParseEnum<TEnum>(Dictionary<string, object> dict, string key, TEnum fallback) where TEnum : struct
        {
            if (!dict.TryGetValue(key, out object val) || val == null)
                return fallback;

            if (val is TEnum typed)
                return typed;

            if (val is string str && !string.IsNullOrWhiteSpace(str))
            {
                // Support both exact enum identifiers and human-readable spaced names (e.g. "Short Blade")
                string trimmed = str.Trim();
                if (Enum.TryParse(trimmed, true, out TEnum parsed))
                    return parsed;

                string compact = trimmed.Replace(" ", string.Empty);
                if (Enum.TryParse(compact, true, out TEnum parsedCompact))
                    return parsedCompact;

                return fallback;
            }

            try
            {
                return (TEnum)Enum.ToObject(typeof(TEnum), Convert.ToInt32(val));
            }
            catch
            {
                return fallback;
            }
        }

    }
}