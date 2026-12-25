using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    public static class CustomSkillMessageHandler
    {
        private static readonly HashSet<string> highFrequencyQueries =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                ModMessageNames.GET_LIVE_SKILL_LEVEL,
                ModMessageNames.GET_SKILL_LEVEL,
                ModMessageNames.GET_SKILL_TIER,
                ModMessageNames.IS_SKILL_UNLOCKED,
                ModMessageNames.GET_MATERIAL,
                ModMessageNames.GET_EQUIPPED_CUSTOM_MATERIALS
            };


        private static readonly Dictionary<string, Action<object, DFModMessageCallback>> handlers =
            BuildHandlerTable();

        private static Dictionary<string, Action<object, DFModMessageCallback>> BuildHandlerTable()
        {
            var table = new Dictionary<string, Action<object, DFModMessageCallback>>(StringComparer.OrdinalIgnoreCase);
            SkillApiHandlers.Register(table);
            TriggerApiHandlers.Register(table);
            GuildApiHandlers.Register(table);
            MagicAndItemApiHandlers.Register(table);
            MaterialApiHandlers.Register(table);
            return table;
        }


        public static void OnModMessage(string message, object data, DFModMessageCallback callBack)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillMessageHandler.OnModMessage: early exit (null or whitespace message).");
                return;
            }

            bool shouldTrace = CustomSkillFrameworkMod.VerboseLogging &&
                               !highFrequencyQueries.Contains(message) &&
                               !string.Equals(message, ModMessageNames.GET_ITEM_ENCHANTMENTS, StringComparison.OrdinalIgnoreCase);

            if (shouldTrace)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillMessageHandler.OnModMessage: enter (message='{message}', payloadType='{data?.GetType().Name ?? "null"}', hasCallback={callBack != null}).");
            }

            if (handlers.TryGetValue(message, out Action<object, DFModMessageCallback> handler))
            {
                handler(data, callBack);
                if (shouldTrace)
                {
                    CustomSkillFrameworkMod.LogTrace($"CustomSkillMessageHandler.OnModMessage: exit (dispatched message='{message}').");
                }
            }
            else
            {
                Debug.LogWarning($"[CustomSkillFramework] Unknown ModMessage received: '{message}'");
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"CustomSkillMessageHandler.OnModMessage: early exit (unknown message='{message}').");
            }
        }
    }
}
