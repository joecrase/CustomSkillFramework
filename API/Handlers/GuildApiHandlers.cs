using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    internal static class GuildApiHandlers
    {
        public static void Register(Dictionary<string, Action<object, DFModMessageCallback>> table)
        {
            table[ModMessageNames.REGISTER_GUILD_SKILL] = HandleRegisterGuildSkill;
            table[ModMessageNames.SET_TRAINING_CONFIG] = HandleSetTrainingConfig;
        }

        private static void HandleRegisterGuildSkill(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"GuildApiHandlers.HandleRegisterGuildSkill: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            if (data is Dictionary<string, object> guildDict)
            {
                bool ok = CustomGuildRegistry.RegisterGuildSkillFromDictionary(guildDict);
                callBack?.Invoke(ModMessageNames.REGISTER_GUILD_SKILL, ok);
                CustomSkillFrameworkMod.LogTrace($"GuildApiHandlers.HandleRegisterGuildSkill: exit (result={ok}, totalBindings={CustomGuildRegistry.Bindings.Count}).");
            }
            else
            {
                Debug.LogWarning("[CustomSkillFramework] 'RegisterGuildSkill' expected Dictionary<string, object>.");
                CustomSkillFrameworkMod.LogTrace("GuildApiHandlers.HandleRegisterGuildSkill: early exit (invalid payload).");
                callBack?.Invoke(ModMessageNames.REGISTER_GUILD_SKILL, false);
            }
        }

        private static void HandleSetTrainingConfig(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"GuildApiHandlers.HandleSetTrainingConfig: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            if (data is Dictionary<string, object> trainConfigDict)
            {
                CustomGuildTrainingConfig.ApplyFromDictionary(trainConfigDict);
                callBack?.Invoke(ModMessageNames.SET_TRAINING_CONFIG, true);
                CustomSkillFrameworkMod.LogTrace("GuildApiHandlers.HandleSetTrainingConfig: exit (result=true).");
            }
            else
            {
                Debug.LogWarning("[CustomSkillFramework] 'SetTrainingConfig' expected Dictionary<string, object>.");
                CustomSkillFrameworkMod.LogTrace("GuildApiHandlers.HandleSetTrainingConfig: early exit (invalid payload).");
                callBack?.Invoke(ModMessageNames.SET_TRAINING_CONFIG, false);
            }
        }

    }
}
