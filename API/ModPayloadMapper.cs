using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;


namespace CustomSkillFramework
{
    public static class ModPayloadMapper
    {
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

            var def = new CustomSkillDefinition();
            DefinitionFieldMapper<CustomSkillDefinition>.ApplyFromDictionary(def, dict, isPartialUpdate: false);
            def.SkillId = skillId;
            def.GoverningStat = governingStat;
            if (string.IsNullOrWhiteSpace(def.DisplayName))
                def.DisplayName = skillId;
            if (def.Description == null)
                def.Description = string.Empty;
            if (def.UnlockMessage == null)
                def.UnlockMessage = "You have unlocked the %s skill!";
            if (def.LockedGuildTrainingMessage == null)
                def.LockedGuildTrainingMessage = "You haven't even learned the basics to begin serious training.";
            if (dict.TryGetValue(ModPayloadKeys.UNLOCK_CONDITION_GROUPS, out object groupsObj) &&
                groupsObj is System.Collections.IEnumerable outerEnum)
            {
                foreach (object groupItem in outerEnum)
                {
                    if (groupItem is System.Collections.IEnumerable innerEnum && !(groupItem is string))
                    {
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
            }

            if (!CustomSkillRegistry.Register(def))
            {
                CustomSkillFrameworkMod.LogTrace($"ModPayloadMapper.RegisterSkillFromDictionary: early exit (CustomSkillRegistry.Register returned false for '{skillId}').");
                return false;
            }

            int triggersBound = 0;
            if (dict.TryGetValue(ModPayloadKeys.TRIGGERS, out object triggersObj))
            {
                if (triggersObj is IEnumerable<Dictionary<string, object>> triggerList)
                {
                    foreach (var triggerDict in triggerList)
                    {
                        if (!triggerDict.ContainsKey(ModPayloadKeys.SKILL_ID))
                            triggerDict[ModPayloadKeys.SKILL_ID] = skillId;
                        if (SkillEventTriggerSystem.RegisterTriggerFromDictionary(triggerDict))
                            triggersBound++;
                    }
                }
                else
                {
                    Debug.LogWarning($"[CustomSkillFramework] Skill '{skillId}' provided unsupported 'Triggers' payload type '{triggersObj?.GetType().Name ?? "null"}'.");
                }
            }

            int guildsBound = 0;
            if (dict.TryGetValue(ModPayloadKeys.GUILDS, out object guildsObj))
            {
                if (guildsObj is IEnumerable<string> guildNames)
                {
                    foreach (string gName in guildNames)
                    {
                        if (CustomGuildRegistry.RegisterGuildSkill(new GuildCustomSkillBinding
                        {
                            SkillId = skillId,
                            GuildName = gName
                        }))
                        {
                            guildsBound++;
                        }
                    }
                }
                else if (guildsObj is IEnumerable<Dictionary<string, object>> guildDicts)
                {
                    foreach (var gDict in guildDicts)
                    {
                        if (!gDict.ContainsKey(ModPayloadKeys.SKILL_ID))
                            gDict[ModPayloadKeys.SKILL_ID] = skillId;
                        if (CustomGuildRegistry.RegisterGuildSkillFromDictionary(gDict))
                            guildsBound++;
                    }
                }
                else
                {
                    Debug.LogWarning($"[CustomSkillFramework] Skill '{skillId}' provided unsupported 'Guilds' payload type '{guildsObj?.GetType().Name ?? "null"}'.");
                }
            }

            CustomSkillFrameworkMod.LogTrace($"ModPayloadMapper.RegisterSkillFromDictionary: exit (SkillId='{skillId}', triggersBound={triggersBound}, guildsBound={guildsBound}, result=true).");
            return true;
        }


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

        public static string GetString(Dictionary<string, object> dict, string key, string fallback)
        {
            return dict.TryGetValue(key, out object val) && val is string s ? s : fallback;
        }

        public static short GetShort(Dictionary<string, object> dict, string key, short fallback)
        {
            return dict.TryGetValue(key, out object val) && val != null ? Convert.ToInt16(val) : fallback;
        }

        public static int GetInt(Dictionary<string, object> dict, string key, int fallback)
        {
            return dict.TryGetValue(key, out object val) && val != null ? Convert.ToInt32(val) : fallback;
        }

        public static float GetFloat(Dictionary<string, object> dict, string key, float fallback)
        {
            return dict.TryGetValue(key, out object val) && val != null ? Convert.ToSingle(val) : fallback;
        }

        public static bool GetBool(Dictionary<string, object> dict, string key, bool fallback)
        {
            return dict.TryGetValue(key, out object val) && val != null ? Convert.ToBoolean(val) : fallback;
        }

        public static TEnum ParseEnum<TEnum>(Dictionary<string, object> dict, string key, TEnum fallback) where TEnum : struct
        {
            if (!dict.TryGetValue(key, out object val) || val == null)
                return fallback;

            if (val is TEnum typed)
                return typed;

            if (val is string str && !string.IsNullOrWhiteSpace(str))
            {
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