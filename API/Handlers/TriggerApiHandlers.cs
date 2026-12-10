using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    internal static class TriggerApiHandlers
    {
        public static void Register(Dictionary<string, Action<object, DFModMessageCallback>> table)
        {
            table["RegisterTrigger"] = HandleRegisterTrigger;
            table["UnregisterTrigger"] = HandleUnregisterTrigger;
            table["UnregisterAllTriggersForSkill"] = HandleUnregisterAllTriggersForSkill;
            table["RegisterVanillaTrigger"] = HandleRegisterVanillaTrigger;
            table["UnregisterVanillaTrigger"] = HandleUnregisterVanillaTrigger;
            table["UnregisterAllTriggersForVanillaSkill"] = HandleUnregisterAllTriggersForVanillaSkill;
            table["FireEvent"] = HandleFireEvent;
            table["RegisterAutoPacify"] = HandleRegisterAutoPacify;
            table["UnregisterAutoPacify"] = HandleUnregisterAutoPacify;
        }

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
                callBack?.Invoke("RegisterTrigger", false);
                return;
            }

            callBack?.Invoke("RegisterTrigger", bound);
            CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleRegisterTrigger: exit (bound={bound}).");
        }


        private static void HandleUnregisterTrigger(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleUnregisterTrigger: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            bool removed = false;
            if (data is object[] unregArgs && unregArgs.Length >= 2 &&
                unregArgs[0] is string unregSkillId && unregArgs[1] is string unregEventKey)
            {
                removed = SkillEventTriggerSystem.UnregisterTrigger(unregSkillId, unregEventKey);
                callBack?.Invoke("UnregisterTrigger", removed);
                CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleUnregisterTrigger: exit (SkillId='{unregSkillId}', EventKey='{unregEventKey}', removed={removed}).");
            }
            else if (data is Dictionary<string, object> unregDict &&
                     unregDict.TryGetValue("SkillId", out object uSkillObj) && uSkillObj is string dictSkillId &&
                     unregDict.TryGetValue("EventKey", out object uEventObj) && uEventObj is string dictEventKey)
            {
                removed = SkillEventTriggerSystem.UnregisterTrigger(dictSkillId, dictEventKey);
                callBack?.Invoke("UnregisterTrigger", removed);
                CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleUnregisterTrigger: exit (SkillId='{dictSkillId}', EventKey='{dictEventKey}', removed={removed}).");
            }
            else
            {
                Debug.LogWarning("[CustomSkillFramework] UnregisterTrigger expected object[] { skillId, eventKey } or Dictionary with SkillId and EventKey.");
                CustomSkillFrameworkMod.LogTrace("TriggerApiHandlers.HandleUnregisterTrigger: early exit (invalid payload).");
                callBack?.Invoke("UnregisterTrigger", false);
            }
        }

        private static void HandleUnregisterAllTriggersForSkill(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleUnregisterAllTriggersForSkill: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            int removedCount = 0;
            if (data is string targetSkillId)
            {
                removedCount = SkillEventTriggerSystem.UnregisterAllTriggersForSkill(targetSkillId);
                callBack?.Invoke("UnregisterAllTriggersForSkill", removedCount);
                CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleUnregisterAllTriggersForSkill: exit (SkillId='{targetSkillId}', removedCount={removedCount}).");
            }
            else if (data is Dictionary<string, object> unregAllDict &&
                     unregAllDict.TryGetValue("SkillId", out object allSkillObj) && allSkillObj is string dictAllSkillId)
            {
                removedCount = SkillEventTriggerSystem.UnregisterAllTriggersForSkill(dictAllSkillId);
                callBack?.Invoke("UnregisterAllTriggersForSkill", removedCount);
                CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleUnregisterAllTriggersForSkill: exit (SkillId='{dictAllSkillId}', removedCount={removedCount}).");
            }
            else
            {
                Debug.LogWarning("[CustomSkillFramework] UnregisterAllTriggersForSkill expected string SkillId or Dictionary with SkillId.");
                CustomSkillFrameworkMod.LogTrace("TriggerApiHandlers.HandleUnregisterAllTriggersForSkill: early exit (invalid payload).");
                callBack?.Invoke("UnregisterAllTriggersForSkill", 0);
            }
        }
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
                callBack?.Invoke("RegisterVanillaTrigger", false);
                return;
            }

            callBack?.Invoke("RegisterVanillaTrigger", vBound);
            CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleRegisterVanillaTrigger: exit (bound={vBound}).");
        }


        private static void HandleUnregisterVanillaTrigger(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleUnregisterVanillaTrigger: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            bool vRemoved = false;
            if (data is object[] vUnregArgs && vUnregArgs.Length >= 2 && vUnregArgs[1] is string vEventKey)
            {
                DFCareer.Skills vSkill = SkillEventTriggerSystem.ParseVanillaSkillObject(vUnregArgs[0]);
                vRemoved = SkillEventTriggerSystem.UnregisterVanillaTrigger(vSkill, vEventKey);
                callBack?.Invoke("UnregisterVanillaTrigger", vRemoved);
                CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleUnregisterVanillaTrigger: exit (VanillaSkill={vSkill}, EventKey='{vEventKey}', removed={vRemoved}).");
            }
            else if (data is Dictionary<string, object> vUnregDict &&
                     vUnregDict.TryGetValue("VanillaSkill", out object vSkillObj) &&
                     vUnregDict.TryGetValue("EventKey", out object vEvtObj) && vEvtObj is string dictVEventKey)
            {
                DFCareer.Skills vSkill = SkillEventTriggerSystem.ParseVanillaSkillObject(vSkillObj);
                vRemoved = SkillEventTriggerSystem.UnregisterVanillaTrigger(vSkill, dictVEventKey);
                callBack?.Invoke("UnregisterVanillaTrigger", vRemoved);
                CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleUnregisterVanillaTrigger: exit (VanillaSkill={vSkill}, EventKey='{dictVEventKey}', removed={vRemoved}).");
            }
            else
            {
                Debug.LogWarning("[CustomSkillFramework] UnregisterVanillaTrigger expected object[] { vanillaSkill, eventKey } or Dictionary with VanillaSkill and EventKey.");
                CustomSkillFrameworkMod.LogTrace("TriggerApiHandlers.HandleUnregisterVanillaTrigger: early exit (invalid payload).");
                callBack?.Invoke("UnregisterVanillaTrigger", false);
            }
        }

        private static void HandleUnregisterAllTriggersForVanillaSkill(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleUnregisterAllTriggersForVanillaSkill: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            int vRemovedCount = 0;
            DFCareer.Skills targetVSkill = DFCareer.Skills.None;
            if (data is Dictionary<string, object> vUnregAllDict &&
                vUnregAllDict.TryGetValue("VanillaSkill", out object vAllObj))
            {
                targetVSkill = SkillEventTriggerSystem.ParseVanillaSkillObject(vAllObj);
            }
            else
            {
                targetVSkill = SkillEventTriggerSystem.ParseVanillaSkillObject(data);
            }

            if (targetVSkill != DFCareer.Skills.None && targetVSkill != DFCareer.Skills.Count)
            {
                vRemovedCount = SkillEventTriggerSystem.UnregisterAllTriggersForVanillaSkill(targetVSkill);
                callBack?.Invoke("UnregisterAllTriggersForVanillaSkill", vRemovedCount);
                CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleUnregisterAllTriggersForVanillaSkill: exit (VanillaSkill={targetVSkill}, removedCount={vRemovedCount}).");
            }
            else
            {
                Debug.LogWarning("[CustomSkillFramework] UnregisterAllTriggersForVanillaSkill expected DFCareer.Skills, string skill name, or Dictionary with VanillaSkill.");
                CustomSkillFrameworkMod.LogTrace("TriggerApiHandlers.HandleUnregisterAllTriggersForVanillaSkill: early exit (invalid VanillaSkill).");
                callBack?.Invoke("UnregisterAllTriggersForVanillaSkill", 0);
            }
        }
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
                string dictKey = ModPayloadMapper.GetString(fireDict, "EventKey", null);
                if (!string.IsNullOrWhiteSpace(dictKey))
                {
                    short dictVal = ModPayloadMapper.GetShort(fireDict, "Amount", 1);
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

        private static void HandleRegisterAutoPacify(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleRegisterAutoPacify: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            if (data is AutoPacifyRule apRule)
            {
                bool ok = CustomSkillAutoPacifySystem.RegisterRule(apRule);
                callBack?.Invoke("RegisterAutoPacify", ok);
                CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleRegisterAutoPacify: exit (RuleId='{apRule?.RuleId ?? "null"}', result={ok}).");
            }
            else if (data is Dictionary<string, object> apDict)
            {
                bool ok = CustomSkillAutoPacifySystem.RegisterRuleFromDictionary(apDict);
                callBack?.Invoke("RegisterAutoPacify", ok);
                CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleRegisterAutoPacify: exit (result={ok}).");
            }
            else
            {
                Debug.LogWarning("[CustomSkillFramework] RegisterAutoPacify expected Dictionary<string, object> or AutoPacifyRule.");
                CustomSkillFrameworkMod.LogTrace("TriggerApiHandlers.HandleRegisterAutoPacify: early exit (invalid payload).");
                callBack?.Invoke("RegisterAutoPacify", false);
            }
        }

        private static void HandleUnregisterAutoPacify(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleUnregisterAutoPacify: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            if (data is string unregRuleId && !string.IsNullOrWhiteSpace(unregRuleId))
            {
                bool ok = CustomSkillAutoPacifySystem.UnregisterRule(unregRuleId);
                callBack?.Invoke("UnregisterAutoPacify", ok);
                CustomSkillFrameworkMod.LogTrace($"TriggerApiHandlers.HandleUnregisterAutoPacify: exit (RuleId='{unregRuleId}', result={ok}).");
            }
            else
            {
                Debug.LogWarning($"[CustomSkillFramework] UnregisterAutoPacify expected non-empty string RuleId, got: {data?.GetType().FullName ?? "null"}");
                CustomSkillFrameworkMod.LogTrace("TriggerApiHandlers.HandleUnregisterAutoPacify: early exit (invalid RuleId).");
                callBack?.Invoke("UnregisterAutoPacify", false);
            }
        }
    }
}