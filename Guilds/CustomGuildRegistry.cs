using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game;

namespace CustomSkillFramework
{
    public class GuildCustomSkillBinding
    {
        public string SkillId;
        public FactionFile.GuildGroups GuildGroup = FactionFile.GuildGroups.None;
        public string GuildName;
        public bool AvailableForTraining = true;
        public bool CountsForRank = true;
        public int MaxTrainingSkill = 50;

        // Optional Training Service Overhaul (TSO) / custom training overrides
        public int TrainingPriceOverride = -1;
        public int TrainingMaxOverride = -1;
        public float HoursPassedOverride = -1f;
        public int FatigueCostOverride = -1;
    }

    public static class CustomGuildRegistry
    {
        private static readonly List<GuildCustomSkillBinding> bindings = new List<GuildCustomSkillBinding>();

        public static IReadOnlyList<GuildCustomSkillBinding> Bindings => bindings;

        public static bool RegisterGuildSkill(GuildCustomSkillBinding binding)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomGuildRegistry.RegisterGuildSkill: enter (SkillId='{binding?.SkillId ?? "null"}', GuildGroup={binding?.GuildGroup ?? FactionFile.GuildGroups.None}, GuildName='{binding?.GuildName ?? "null"}').");

            if (binding == null || string.IsNullOrWhiteSpace(binding.SkillId))
            {
                Debug.LogWarning("[CustomSkillFramework] RegisterGuildSkill ignored: missing SkillId.");
                CustomSkillFrameworkMod.LogTrace("CustomGuildRegistry.RegisterGuildSkill: early exit (null binding or empty SkillId).");
                return false;
            }

            if (!CustomSkillRegistry.Definitions.ContainsKey(binding.SkillId))
            {
                Debug.LogWarning($"[CustomSkillFramework] RegisterGuildSkill ignored: '{binding.SkillId}' is not a registered custom skill.");
                CustomSkillFrameworkMod.LogTrace($"CustomGuildRegistry.RegisterGuildSkill: early exit ('{binding.SkillId}' not registered).");
                return false;
            }

            if (binding.GuildGroup == FactionFile.GuildGroups.None && string.IsNullOrWhiteSpace(binding.GuildName))
            {
                Debug.LogWarning($"[CustomSkillFramework] RegisterGuildSkill ignored for '{binding.SkillId}': must specify GuildGroup or GuildName.");
                CustomSkillFrameworkMod.LogTrace($"CustomGuildRegistry.RegisterGuildSkill: early exit ('{binding.SkillId}' missing GuildGroup and GuildName).");
                return false;
            }

            int replacedCount = bindings.RemoveAll(b =>
                string.Equals(b.SkillId, binding.SkillId, StringComparison.OrdinalIgnoreCase) &&
                MatchesSameGuild(b, binding));

            bindings.Add(binding);
            CustomSkillFrameworkMod.LogTrace($"CustomGuildRegistry.RegisterGuildSkill: exit (SkillId='{binding.SkillId}', GuildGroup={binding.GuildGroup}, GuildName='{binding.GuildName}', Train={binding.AvailableForTraining}, Max={binding.MaxTrainingSkill}, Rank={binding.CountsForRank}, replaced={replacedCount > 0}, result=true).");
            return true;
        }

        public static bool RegisterGuildSkillFromDictionary(Dictionary<string, object> dict)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomGuildRegistry.RegisterGuildSkillFromDictionary: enter (keys={dict?.Count ?? 0}).");

            if (dict == null)
            {
                Debug.LogWarning("[CustomSkillFramework] RegisterGuildSkill ignored: payload dictionary is null.");
                CustomSkillFrameworkMod.LogTrace("CustomGuildRegistry.RegisterGuildSkillFromDictionary: early exit (null dictionary).");
                return false;
            }

            string skillId = ModPayloadMapper.GetString(dict, "SkillId", null);
            if (string.IsNullOrWhiteSpace(skillId))
            {
                Debug.LogWarning("[CustomSkillFramework] RegisterGuildSkill ignored: missing SkillId.");
                CustomSkillFrameworkMod.LogTrace("CustomGuildRegistry.RegisterGuildSkillFromDictionary: early exit (missing or empty 'SkillId').");
                return false;
            }

            var binding = new GuildCustomSkillBinding
            {
                SkillId = skillId,
                GuildGroup = ModPayloadMapper.ParseEnum(dict, "GuildGroup", FactionFile.GuildGroups.None),
                GuildName = ModPayloadMapper.GetString(dict, "GuildName", null),
                AvailableForTraining = ModPayloadMapper.GetBool(dict, "AvailableForTraining", true),
                CountsForRank = ModPayloadMapper.GetBool(dict, "CountsForRank", true),
                MaxTrainingSkill = ModPayloadMapper.GetInt(dict, "MaxTrainingSkill", 50),
                TrainingPriceOverride = ModPayloadMapper.GetInt(dict, "TrainingPriceOverride", -1),
                TrainingMaxOverride = ModPayloadMapper.GetInt(dict, "TrainingMaxOverride", -1),
                HoursPassedOverride = ModPayloadMapper.GetFloat(dict, "HoursPassedOverride", -1f),
                FatigueCostOverride = ModPayloadMapper.GetInt(dict, "FatigueCostOverride", -1)
            };

            bool ok = RegisterGuildSkill(binding);
            CustomSkillFrameworkMod.LogTrace($"CustomGuildRegistry.RegisterGuildSkillFromDictionary: exit (SkillId='{skillId}', result={ok}).");
            return ok;
        }


        private static bool MatchesSameGuild(GuildCustomSkillBinding a, GuildCustomSkillBinding b)
        {
            if (a.GuildGroup != FactionFile.GuildGroups.None && b.GuildGroup != FactionFile.GuildGroups.None)
                return a.GuildGroup == b.GuildGroup;

            return !string.IsNullOrWhiteSpace(a.GuildName) &&
                   !string.IsNullOrWhiteSpace(b.GuildName) &&
                   string.Equals(a.GuildName, b.GuildName, StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeGuildName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return string.Empty;

            string trimmed = name.Trim();
            if (trimmed.StartsWith("The ", StringComparison.OrdinalIgnoreCase))
                trimmed = trimmed.Substring(4);

            return trimmed.Replace(" ", string.Empty).Replace("'", string.Empty);
        }

        public static bool DoesBindingMatchGuild(GuildCustomSkillBinding binding, IGuild guild)
        {
            if (binding == null || guild == null)
                return false;

            string actualTitle = guild.GetGuildName();
            string normActual = NormalizeGuildName(actualTitle);

            if (binding.GuildGroup != FactionFile.GuildGroups.None)
            {
                IGuild groupGuild = GameManager.Instance?.GuildManager?.GetGuild(binding.GuildGroup);
                if (groupGuild != null && groupGuild.GetFactionId() == guild.GetFactionId())
                    return true;

                if (!string.IsNullOrEmpty(normActual) &&
                    string.Equals(normActual, binding.GuildGroup.ToString(), StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            if (!string.IsNullOrWhiteSpace(binding.GuildName))
            {
                if (!string.IsNullOrEmpty(actualTitle) &&
                    string.Equals(actualTitle, binding.GuildName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                string normBinding = NormalizeGuildName(binding.GuildName);
                if (!string.IsNullOrEmpty(normActual) &&
                    string.Equals(normActual, normBinding, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                if (Enum.TryParse(normBinding, true, out FactionFile.GuildGroups parsedGroup) &&
                    parsedGroup != FactionFile.GuildGroups.None)
                {
                    IGuild parsedGuild = GameManager.Instance?.GuildManager?.GetGuild(parsedGroup);
                    if (parsedGuild != null && parsedGuild.GetFactionId() == guild.GetFactionId())
                        return true;
                }
            }

            return false;
        }


        public static List<GuildCustomSkillBinding> GetRankSkillsForGuild(IGuild guild)
        {
            var result = new List<GuildCustomSkillBinding>();
            if (guild == null)
                return result;

            for (int i = 0; i < bindings.Count; i++)
            {
                if (bindings[i].CountsForRank &&
                    SkillUnlockManager.IsSkillUnlocked(bindings[i].SkillId) &&
                    DoesBindingMatchGuild(bindings[i], guild))
                {
                    result.Add(bindings[i]);
                }
            }
            return result;
        }

        public static List<GuildCustomSkillBinding> GetTrainingSkillsForGuild(IGuild guild)
        {
            var result = new List<GuildCustomSkillBinding>();
            if (guild == null)
                return result;

            for (int i = 0; i < bindings.Count; i++)
            {
                GuildCustomSkillBinding b = bindings[i];
                if (!b.AvailableForTraining || !DoesBindingMatchGuild(b, guild))
                    continue;

                if (SkillUnlockManager.IsSkillUnlocked(b.SkillId) ||
                    (CustomSkillRegistry.Definitions.TryGetValue(b.SkillId, out CustomSkillDefinition def) &&
                     def.ShowInGuildTrainingWhileHidden))
                {
                    result.Add(b);
                }
            }
            return result;
        }

        public static int GetEffectiveMaxTrainingSkill(GuildCustomSkillBinding binding, IGuild guild)
        {
            if (binding == null)
                return 50;

            if (binding.TrainingMaxOverride > 0)
                return binding.TrainingMaxOverride;

            if (CustomGuildTrainingConfig.GlobalTrainingMax.HasValue)
                return CustomGuildTrainingConfig.GlobalTrainingMax.Value;

            int baseCap = binding.MaxTrainingSkill;

            if (CustomGuildRrCompat.IsRoleplayRealismActive &&
                CustomSkillRegistry.Definitions.TryGetValue(binding.SkillId, out CustomSkillDefinition def))
            {
                if (CustomGuildRrCompat.TryGetRoleplayRealismCap(def.GoverningStat, out int rrCap))
                {
                    return rrCap;
                }
            }

            return baseCap;
        }
        internal static int UnregisterAllForSkill(string skillId)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomGuildRegistry.UnregisterAllForSkill: enter (SkillId='{skillId ?? "null"}').");
            if (string.IsNullOrWhiteSpace(skillId))
            {
                CustomSkillFrameworkMod.LogTrace("CustomGuildRegistry.UnregisterAllForSkill: early exit (null or empty SkillId).");
                return 0;
            }

            int removed = bindings.RemoveAll(b => string.Equals(b.SkillId, skillId, StringComparison.OrdinalIgnoreCase));
            CustomSkillFrameworkMod.LogTrace($"CustomGuildRegistry.UnregisterAllForSkill: exit (SkillId='{skillId}', removed={removed}).");
            return removed;
        }


    }
}
