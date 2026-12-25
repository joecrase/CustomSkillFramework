using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.Utility;

namespace CustomSkillFramework
{
    public static class CustomSkillCheckHelper
    {
        public static Dictionary<string, object> RollSkillCheck(Dictionary<string, object> dict)
        {
            string skillId = ModPayloadMapper.GetString(dict, ModPayloadKeys.SKILL_ID, null);
            int difficulty = ModPayloadMapper.GetInt(dict, ModPayloadKeys.DIFFICULTY, 0);
            short tallyOnSuccess = ModPayloadMapper.GetShort(dict, ModPayloadKeys.TALLY_ON_SUCCESS, 0);
            short tallyOnFail = ModPayloadMapper.GetShort(dict, ModPayloadKeys.TALLY_ON_FAIL, 0);
            bool includeStats = ModPayloadMapper.GetBool(dict, ModPayloadKeys.INCLUDE_STATS, true);

            CustomSkillFrameworkMod.LogTrace($"CustomSkillCheckHelper.RollSkillCheck: enter (SkillId='{skillId ?? "null"}', difficulty={difficulty}, tallyOnSuccess={tallyOnSuccess}, tallyOnFail={tallyOnFail}, includeStats={includeStats}).");

            if (string.IsNullOrWhiteSpace(skillId) || !CustomSkillRegistry.Definitions.ContainsKey(skillId))
            {
                Debug.LogWarning($"[CustomSkillFramework] RollSkillCheck called for unregistered or empty SkillId '{skillId ?? "null"}'; returning failure.");
                CustomSkillFrameworkMod.LogTrace($"CustomSkillCheckHelper.RollSkillCheck: early exit (unregistered or empty SkillId '{skillId ?? "null"}').");
                return BuildRollResult(false, 100, 0, 0, 0, includeStats);
            }

            short baseSkill = CustomSkillRegistry.GetSkillLevel(skillId);
            short effectiveSkill = CustomSkillModifierSystem.GetLiveSkillLevel(skillId);
            int chance = Mathf.Clamp(effectiveSkill - difficulty, 5, 95);
            int roll = Dice100.Roll();
            bool success = roll <= chance;

            short tallyToAward = success ? tallyOnSuccess : tallyOnFail;
            if (tallyToAward > 0)
            {
                CustomSkillRegistry.TallySkill(skillId, tallyToAward);
            }

            CustomSkillFrameworkMod.LogTrace(
                $"CustomSkillCheckHelper.RollSkillCheck: exit (SkillId='{skillId}', Roll={roll} vs Chance={chance}%, Diff={difficulty}, Live={effectiveSkill}%, Base={baseSkill}%, Success={success}, Tally=+{tallyToAward})."
            );

            return BuildRollResult(success, roll, chance, effectiveSkill, baseSkill, includeStats);
        }


        private static Dictionary<string, object> BuildRollResult(
            bool success,
            int roll,
            int chance,
            short effectiveSkill,
            short baseSkill,
            bool includeStats)
        {
            var result = new Dictionary<string, object>
            {
                { ModPayloadKeys.SUCCESS, success }
            };

            if (includeStats)
            {
                result[ModPayloadKeys.ROLL] = roll;
                result[ModPayloadKeys.CHANCE] = chance;
                result[ModPayloadKeys.EFFECTIVE_SKILL] = effectiveSkill;
                result[ModPayloadKeys.BASE_SKILL] = baseSkill;
            }

            return result;
        }
    }
}