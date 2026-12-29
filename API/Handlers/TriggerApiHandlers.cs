using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    internal static class TriggerApiHandlers
    {
        /// <summary>
        /// Registers all custom-skill trigger, vanilla-skill trigger, event-firing, and auto-pacify
        /// <see cref="ModMessageNames"/> handlers into the framework's message dispatch table.
        /// </summary>
        /// <param name="table">
        /// The message dispatch table mapping <see cref="ModMessageNames"/> constants to handler delegates.
        /// </param>
        /// <seealso cref="SkillEventTriggerSystem"/>
        /// <seealso cref="CustomSkillAutoPacifySystem"/>
        public static void Register(Dictionary<string, Action<object, DFModMessageCallback>> table)
        {
            table[ModMessageNames.REGISTER_TRIGGER] = HandleRegisterTrigger;
            table[ModMessageNames.UNREGISTER_TRIGGER] = HandleUnregisterTrigger;
            table[ModMessageNames.UNREGISTER_ALL_TRIGGERS_FOR_SKILL] = HandleUnregisterAllTriggersForSkill;
            table[ModMessageNames.REGISTER_VANILLA_TRIGGER] = HandleRegisterVanillaTrigger;
            table[ModMessageNames.UNREGISTER_VANILLA_TRIGGER] = HandleUnregisterVanillaTrigger;
            table[ModMessageNames.UNREGISTER_ALL_TRIGGERS_FOR_VANILLA_SKILL] = HandleUnregisterAllTriggersForVanillaSkill;
            table[ModMessageNames.FIRE_EVENT] = HandleFireEvent;
            table[ModMessageNames.REGISTER_AUTO_PACIFY] = HandleRegisterAutoPacify;
            table[ModMessageNames.UNREGISTER_AUTO_PACIFY] = HandleUnregisterAutoPacify;
        }

        /// <summary>
        /// Handles the <see cref="ModMessageNames.REGISTER_TRIGGER"/> mod message by binding an event key
        /// to a custom skill using either a <see cref="SkillTriggerBinding"/> or a payload dictionary.
        /// </summary>
        /// <param name="data">
        /// A <see cref="SkillTriggerBinding"/> instance or a <see cref="Dictionary{TKey, TValue}"/>
        /// describing the trigger mapping.
        /// </param>
        /// <param name="callBack">
        /// Optional callback invoked with <see cref="ModMessageNames.REGISTER_TRIGGER"/> and a
        /// <see cref="bool"/> indicating whether registration succeeded.
        /// </param>
        /// <seealso cref="HandleUnregisterTrigger"/>
        /// <seealso cref="SkillEventTriggerSystem.RegisterTrigger"/>
        private static void HandleRegisterTrigger(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleRegisterTrigger: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            bool bound = false;
            if (data is SkillTriggerBinding binding)
            {
                bound = SkillEventTriggerSystem.RegisterTrigger(binding);
            }
            else if (data is Dictionary<string, object> triggerDict)
            {
                bound = SkillEventTriggerSystem.RegisterTriggerFromDictionary(triggerDict);
            }
            else
            {
                Debug.LogWarning($"[CustomSkillFramework] RegisterTrigger received unsupported payload: {data?.GetType().FullName ?? "null"}");
                CustomSkillFrameworkMod.LogTrace("TriggerApiHandlers.HandleRegisterTrigger: early exit (unsupported payload).");
                callBack?.Invoke(ModMessageNames.REGISTER_TRIGGER, false);
                return;
            }

            callBack?.Invoke(ModMessageNames.REGISTER_TRIGGER, bound);
            CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleRegisterTrigger: exit (bound={bound}).");
        }

        /// <summary>
        /// Handles the <see cref="ModMessageNames.UNREGISTER_TRIGGER"/> mod message by removing a specific
        /// <c>(skillId, eventKey)</c> trigger binding.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Accepts either a two-element <c>object[] { skillId, eventKey }</c> or a dictionary containing
        /// <see cref="ModPayloadKeys.SKILL_ID"/> and <see cref="ModPayloadKeys.EVENT_KEY"/>.
        /// </para>
        /// </remarks>
        /// <param name="data">
        /// An <see cref="object"/> array or <see cref="Dictionary{TKey, TValue}"/> identifying the binding.
        /// </param>
        /// <param name="callBack">
        /// Optional callback invoked with <see cref="ModMessageNames.UNREGISTER_TRIGGER"/> and a
        /// <see cref="bool"/> indicating whether a matching trigger was removed.
        /// </param>
        /// <seealso cref="HandleRegisterTrigger"/>
        /// <seealso cref="HandleUnregisterAllTriggersForSkill"/>
        private static void HandleUnregisterTrigger(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleUnregisterTrigger: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            bool removed = false;
            if (data is object[] unregArgs && unregArgs.Length >= 2 &&
                unregArgs[0] is string unregSkillId && unregArgs[1] is string unregEventKey)
            {
                removed = SkillEventTriggerSystem.UnregisterTrigger(unregSkillId, unregEventKey);
                callBack?.Invoke(ModMessageNames.UNREGISTER_TRIGGER, removed);
                CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleUnregisterTrigger: exit (SkillId='{unregSkillId}', EventKey='{unregEventKey}', removed={removed}).");
            }
            else if (data is Dictionary<string, object> unregDict &&
                     unregDict.TryGetValue(ModPayloadKeys.SKILL_ID, out object uSkillObj) && uSkillObj is string dictSkillId &&
                     unregDict.TryGetValue(ModPayloadKeys.EVENT_KEY, out object uEventObj) && uEventObj is string dictEventKey)
            {
                removed = SkillEventTriggerSystem.UnregisterTrigger(dictSkillId, dictEventKey);
                callBack?.Invoke(ModMessageNames.UNREGISTER_TRIGGER, removed);
                CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleUnregisterTrigger: exit (SkillId='{dictSkillId}', EventKey='{dictEventKey}', removed={removed}).");
            }
            else
            {
                Debug.LogWarning("[CustomSkillFramework] UnregisterTrigger expected object[] { skillId, eventKey } or Dictionary with SkillId and EventKey.");
                CustomSkillFrameworkMod.LogTrace("TriggerApiHandlers.HandleUnregisterTrigger: early exit (invalid payload).");
                callBack?.Invoke(ModMessageNames.UNREGISTER_TRIGGER, false);
            }
        }

        /// <summary>
        /// Handles the <see cref="ModMessageNames.UNREGISTER_ALL_TRIGGERS_FOR_SKILL"/> mod message by
        /// removing every trigger binding associated with a custom skill ID.
        /// </summary>
        /// <param name="data">
        /// A skill ID <see cref="string"/> or a dictionary containing <see cref="ModPayloadKeys.SKILL_ID"/>.
        /// </param>
        /// <param name="callBack">
        /// Optional callback invoked with <see cref="ModMessageNames.UNREGISTER_ALL_TRIGGERS_FOR_SKILL"/>
        /// and the <see cref="int"/> count of removed bindings.
        /// </param>
        /// <seealso cref="HandleUnregisterTrigger"/>
        private static void HandleUnregisterAllTriggersForSkill(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleUnregisterAllTriggersForSkill: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            int removedCount = 0;
            if (data is string targetSkillId)
            {
                removedCount = SkillEventTriggerSystem.UnregisterAllTriggersForSkill(targetSkillId);
                callBack?.Invoke(ModMessageNames.UNREGISTER_ALL_TRIGGERS_FOR_SKILL, removedCount);
                CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleUnregisterAllTriggersForSkill: exit (SkillId='{targetSkillId}', removedCount={removedCount}).");
            }
            else if (data is Dictionary<string, object> unregAllDict &&
                     unregAllDict.TryGetValue(ModPayloadKeys.SKILL_ID, out object allSkillObj) && allSkillObj is string dictAllSkillId)
            {
                removedCount = SkillEventTriggerSystem.UnregisterAllTriggersForSkill(dictAllSkillId);
                callBack?.Invoke(ModMessageNames.UNREGISTER_ALL_TRIGGERS_FOR_SKILL, removedCount);
                CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleUnregisterAllTriggersForSkill: exit (SkillId='{dictAllSkillId}', removedCount={removedCount}).");
            }
            else
            {
                Debug.LogWarning("[CustomSkillFramework] UnregisterAllTriggersForSkill expected string SkillId or Dictionary with SkillId.");
                CustomSkillFrameworkMod.LogTrace("TriggerApiHandlers.HandleUnregisterAllTriggersForSkill: early exit (invalid payload).");
                callBack?.Invoke(ModMessageNames.UNREGISTER_ALL_TRIGGERS_FOR_SKILL, 0);
            }
        }

        /// <summary>
        /// Handles the <see cref="ModMessageNames.REGISTER_VANILLA_TRIGGER"/> mod message by binding an
        /// event key to a vanilla <see cref="DFCareer.Skills"/> entry so firing the event tallies the
        /// vanilla skill.
        /// </summary>
        /// <param name="data">
        /// A vanilla-targeted <see cref="SkillTriggerBinding"/> (<see cref="SkillTriggerBinding.IsVanillaBinding"/>)
        /// or a dictionary payload specifying <see cref="ModPayloadKeys.VANILLA_SKILL"/> and <see cref="ModPayloadKeys.EVENT_KEY"/>.
        /// </param>
        /// <param name="callBack">
        /// Optional callback invoked with <see cref="ModMessageNames.REGISTER_VANILLA_TRIGGER"/> and a
        /// <see cref="bool"/> indicating whether registration succeeded.
        /// </param>
        /// <seealso cref="HandleUnregisterVanillaTrigger"/>
        private static void HandleRegisterVanillaTrigger(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleRegisterVanillaTrigger: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            bool vBound = false;
            if (data is SkillTriggerBinding vBinding && vBinding.IsVanillaBinding)
            {
                vBound = SkillEventTriggerSystem.RegisterTrigger(vBinding);
            }
            else if (data is Dictionary<string, object> vTriggerDict)
            {
                vBound = SkillEventTriggerSystem.RegisterTriggerFromDictionary(vTriggerDict);
            }
            else
            {
                Debug.LogWarning($"[CustomSkillFramework] RegisterVanillaTrigger received unsupported payload: {data?.GetType().FullName ?? "null"}");
                CustomSkillFrameworkMod.LogTrace("TriggerApiHandlers.HandleRegisterVanillaTrigger: early exit (unsupported payload).");
                callBack?.Invoke(ModMessageNames.REGISTER_VANILLA_TRIGGER, false);
                return;
            }

            callBack?.Invoke(ModMessageNames.REGISTER_VANILLA_TRIGGER, vBound);
            CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleRegisterVanillaTrigger: exit (bound={vBound}).");
        }

        /// <summary>
        /// Handles the <see cref="ModMessageNames.UNREGISTER_VANILLA_TRIGGER"/> mod message by removing a
        /// specific <c>(vanillaSkill, eventKey)</c> trigger binding.
        /// </summary>
        /// <param name="data">
        /// An <c>object[] { vanillaSkill, eventKey }</c> or a dictionary containing
        /// <see cref="ModPayloadKeys.VANILLA_SKILL"/> and <see cref="ModPayloadKeys.EVENT_KEY"/>.
        /// </param>
        /// <param name="callBack">
        /// Optional callback invoked with <see cref="ModMessageNames.UNREGISTER_VANILLA_TRIGGER"/> and a
        /// <see cref="bool"/> indicating whether a matching vanilla trigger was removed.
        /// </param>
        /// <seealso cref="HandleRegisterVanillaTrigger"/>
        /// <seealso cref="HandleUnregisterAllTriggersForVanillaSkill"/>
        private static void HandleUnregisterVanillaTrigger(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleUnregisterVanillaTrigger: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            bool vRemoved = false;
            if (data is object[] vUnregArgs && vUnregArgs.Length >= 2 && vUnregArgs[1] is string vEventKey)
            {
                DFCareer.Skills vSkill = SkillEventTriggerSystem.ParseVanillaSkillObject(vUnregArgs[0]);
                vRemoved = SkillEventTriggerSystem.UnregisterVanillaTrigger(vSkill, vEventKey);
                callBack?.Invoke(ModMessageNames.UNREGISTER_VANILLA_TRIGGER, vRemoved);
                CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleUnregisterVanillaTrigger: exit (VanillaSkill={vSkill}, EventKey='{vEventKey}', removed={vRemoved}).");
            }
            else if (data is Dictionary<string, object> vUnregDict &&
                     vUnregDict.TryGetValue(ModPayloadKeys.VANILLA_SKILL, out object vSkillObj) &&
                     vUnregDict.TryGetValue(ModPayloadKeys.EVENT_KEY, out object vEvtObj) && vEvtObj is string dictVEventKey)
            {
                DFCareer.Skills vSkill = SkillEventTriggerSystem.ParseVanillaSkillObject(vSkillObj);
                vRemoved = SkillEventTriggerSystem.UnregisterVanillaTrigger(vSkill, dictVEventKey);
                callBack?.Invoke(ModMessageNames.UNREGISTER_VANILLA_TRIGGER, vRemoved);
                CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleUnregisterVanillaTrigger: exit (VanillaSkill={vSkill}, EventKey='{dictVEventKey}', removed={vRemoved}).");
            }
            else
            {
                Debug.LogWarning("[CustomSkillFramework] UnregisterVanillaTrigger expected object[] { vanillaSkill, eventKey } or Dictionary with VanillaSkill and EventKey.");
                CustomSkillFrameworkMod.LogTrace("TriggerApiHandlers.HandleUnregisterVanillaTrigger: early exit (invalid payload).");
                callBack?.Invoke(ModMessageNames.UNREGISTER_VANILLA_TRIGGER, false);
            }
        }

        /// <summary>
        /// Handles the <see cref="ModMessageNames.UNREGISTER_ALL_TRIGGERS_FOR_VANILLA_SKILL"/> mod message
        /// by removing all event triggers bound to a specified <see cref="DFCareer.Skills"/> entry.
        /// </summary>
        /// <param name="data">
        /// A <see cref="DFCareer.Skills"/> enum value, skill name <see cref="string"/>, or a dictionary
        /// containing <see cref="ModPayloadKeys.VANILLA_SKILL"/>.
        /// </param>
        /// <param name="callBack">
        /// Optional callback invoked with <see cref="ModMessageNames.UNREGISTER_ALL_TRIGGERS_FOR_VANILLA_SKILL"/>
        /// and the <see cref="int"/> count of removed bindings.
        /// </param>
        /// <seealso cref="HandleUnregisterVanillaTrigger"/>
        private static void HandleUnregisterAllTriggersForVanillaSkill(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleUnregisterAllTriggersForVanillaSkill: enter (payloadType='{data?.GetType().Name ?? "null"}').");

            // Resolve target vanilla skill from either a dictionary wrapper or direct enum/string value
            DFCareer.Skills targetVSkill = data is Dictionary<string, object> vUnregAllDict &&
                                           vUnregAllDict.TryGetValue(ModPayloadKeys.VANILLA_SKILL, out object vAllObj)
                ? SkillEventTriggerSystem.ParseVanillaSkillObject(vAllObj)
                : SkillEventTriggerSystem.ParseVanillaSkillObject(data);

            if (targetVSkill != DFCareer.Skills.None && targetVSkill != DFCareer.Skills.Count)
            {
                int vRemovedCount = SkillEventTriggerSystem.UnregisterAllTriggersForVanillaSkill(targetVSkill);
                callBack?.Invoke(ModMessageNames.UNREGISTER_ALL_TRIGGERS_FOR_VANILLA_SKILL, vRemovedCount);
                CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleUnregisterAllTriggersForVanillaSkill: exit (VanillaSkill={targetVSkill}, removedCount={vRemovedCount}).");
            }
            else
            {
                Debug.LogWarning("[CustomSkillFramework] UnregisterAllTriggersForVanillaSkill expected DFCareer.Skills, string skill name, or Dictionary with VanillaSkill.");
                CustomSkillFrameworkMod.LogTrace("TriggerApiHandlers.HandleUnregisterAllTriggersForVanillaSkill: early exit (invalid VanillaSkill).");
                callBack?.Invoke(ModMessageNames.UNREGISTER_ALL_TRIGGERS_FOR_VANILLA_SKILL, 0);
            }
        }
        /// <summary>
        /// Handles the <see cref="ModMessageNames.FIRE_EVENT"/> mod message by dispatching a named
        /// gameplay event to <see cref="SkillEventTriggerSystem.FireEvent"/> with an optional tally amount.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Supports a bare event-key <see cref="string"/> (defaults to <c>amount = 1</c>), an
        /// <c>object[] { eventKey, amount }</c>, or a dictionary containing
        /// <see cref="ModPayloadKeys.EVENT_KEY"/> and optional <see cref="ModPayloadKeys.AMOUNT"/>.
        /// </para>
        /// </remarks>
        /// <param name="data">
        /// The event key string, argument array, or dictionary payload describing the event to fire.
        /// </param>
        /// <param name="callBack">
        /// Optional callback parameter required by the <see cref="ModManager"/> handler signature (not invoked).
        /// </param>
        /// <seealso cref="SkillEventTriggerSystem.FireEvent"/>
        private static void HandleFireEvent(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleFireEvent: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            if (data is string singleEventKey)
            {
                SkillEventTriggerSystem.FireEvent(singleEventKey, 1);
                CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleFireEvent: exit (EventKey='{singleEventKey}', amount=1).");
            }
            else if (data is object[] eventArgs && eventArgs.Length >= 1 && eventArgs[0] is string eventKey)
            {
                short val = eventArgs.Length > 1 ? Convert.ToInt16(eventArgs[1]) : (short)1;
                SkillEventTriggerSystem.FireEvent(eventKey, val);
                CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleFireEvent: exit (EventKey='{eventKey}', amount={val}).");
            }
            else if (data is Dictionary<string, object> fireDict)
            {
                string dictKey = ModPayloadMapper.GetString(fireDict, ModPayloadKeys.EVENT_KEY, null);
                if (!string.IsNullOrWhiteSpace(dictKey))
                {
                    short dictVal = ModPayloadMapper.GetShort(fireDict, ModPayloadKeys.AMOUNT, 1);
                    SkillEventTriggerSystem.FireEvent(dictKey, dictVal);
                    CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleFireEvent: exit (EventKey='{dictKey}', amount={dictVal}).");
                }
                else
                {
                    Debug.LogWarning("[CustomSkillFramework] FireEvent dictionary payload missing valid 'EventKey'.");
                    CustomSkillFrameworkMod.LogTrace("TriggerApiHandlers.HandleFireEvent: early exit (missing 'EventKey').");
                }
            }
            else
            {
                Debug.LogWarning($"[CustomSkillFramework] FireEvent received invalid payload: {data?.GetType().FullName ?? "null"}");
                CustomSkillFrameworkMod.LogTrace("TriggerApiHandlers.HandleFireEvent: early exit (invalid payload).");
            }
        }

        /// <summary>
        /// Handles the <see cref="ModMessageNames.REGISTER_AUTO_PACIFY"/> mod message by registering a
        /// skill-gated enemy auto-pacification rule from an <see cref="AutoPacifyRule"/> or dictionary.
        /// </summary>
        /// <param name="data">
        /// An <see cref="AutoPacifyRule"/> instance or a <see cref="Dictionary{TKey, TValue}"/> defining the rule.
        /// </param>
        /// <param name="callBack">
        /// Optional callback invoked with <see cref="ModMessageNames.REGISTER_AUTO_PACIFY"/> and a
        /// <see cref="bool"/> indicating whether registration succeeded.
        /// </param>
        /// <seealso cref="HandleUnregisterAutoPacify"/>
        /// <seealso cref="CustomSkillAutoPacifySystem.RegisterRule"/>
        private static void HandleRegisterAutoPacify(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleRegisterAutoPacify: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            if (data is AutoPacifyRule apRule)
            {
                bool ok = CustomSkillAutoPacifySystem.RegisterRule(apRule);
                callBack?.Invoke(ModMessageNames.REGISTER_AUTO_PACIFY, ok);
                CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleRegisterAutoPacify: exit (RuleId='{apRule?.RuleId ?? "null"}', result={ok}).");
            }
            else if (data is Dictionary<string, object> apDict)
            {
                bool ok = CustomSkillAutoPacifySystem.RegisterRuleFromDictionary(apDict);
                callBack?.Invoke(ModMessageNames.REGISTER_AUTO_PACIFY, ok);
                CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleRegisterAutoPacify: exit (result={ok}).");
            }
            else
            {
                Debug.LogWarning("[CustomSkillFramework] RegisterAutoPacify expected Dictionary<string, object> or AutoPacifyRule.");
                CustomSkillFrameworkMod.LogTrace("TriggerApiHandlers.HandleRegisterAutoPacify: early exit (invalid payload).");
                callBack?.Invoke(ModMessageNames.REGISTER_AUTO_PACIFY, false);
            }
        }

        /// <summary>
        /// Handles the <see cref="ModMessageNames.UNREGISTER_AUTO_PACIFY"/> mod message by removing a
        /// previously registered auto-pacification rule by its rule ID.
        /// </summary>
        /// <param name="data">
        /// A non-empty rule ID <see cref="string"/> identifying the <see cref="AutoPacifyRule"/> to remove.
        /// </param>
        /// <param name="callBack">
        /// Optional callback invoked with <see cref="ModMessageNames.UNREGISTER_AUTO_PACIFY"/> and a
        /// <see cref="bool"/> indicating whether a matching rule was removed.
        /// </param>
        /// <seealso cref="HandleRegisterAutoPacify"/>
        /// <seealso cref="CustomSkillAutoPacifySystem.UnregisterRule"/>
        private static void HandleUnregisterAutoPacify(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleUnregisterAutoPacify: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            if (data is string unregRuleId && !string.IsNullOrWhiteSpace(unregRuleId))
            {
                bool ok = CustomSkillAutoPacifySystem.UnregisterRule(unregRuleId);
                callBack?.Invoke(ModMessageNames.UNREGISTER_AUTO_PACIFY, ok);
                CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleUnregisterAutoPacify: exit (RuleId='{unregRuleId}', result={ok}).");
            }
            else
            {
                Debug.LogWarning($"[CustomSkillFramework] UnregisterAutoPacify expected non-empty string RuleId, got: {data?.GetType().FullName ?? "null"}");
                CustomSkillFrameworkMod.LogTrace("TriggerApiHandlers.HandleUnregisterAutoPacify: early exit (invalid RuleId).");
                callBack?.Invoke(ModMessageNames.UNREGISTER_AUTO_PACIFY, false);
            }
        }

    }
}