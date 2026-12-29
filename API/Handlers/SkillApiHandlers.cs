using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    internal static class SkillApiHandlers
    {
        public static void Register(Dictionary<string, Action<object, DFModMessageCallback>> table)
        {
            table[ModMessageNames.REGISTER_SKILL] = HandleRegisterSkill;
            table[ModMessageNames.TALLY_SKILL] = HandleTallySkill;
            table[ModMessageNames.APPLY_CREATION_SKILL_BONUS] = HandleApplyCreationSkillBonus;
            table[ModMessageNames.GET_PENDING_CREATION_SKILLS] = HandleGetPendingCreationSkills;
            table[ModMessageNames.UNLOCK_SKILL] = HandleUnlockSkill;
            table[ModMessageNames.IS_SKILL_UNLOCKED] = HandleIsSkillUnlocked;
            table[ModMessageNames.GET_SKILL_LEVEL] = HandleGetSkillLevel;
            table[ModMessageNames.GET_LIVE_SKILL_LEVEL] = HandleGetLiveSkillLevel;
            table[ModMessageNames.MODIFY_SKILL] = HandleModifySkill;
            table[ModMessageNames.REMOVE_SKILL_MODIFIER] = HandleRemoveSkillModifier;
            table[ModMessageNames.ROLL_SKILL_CHECK] = HandleRollSkillCheck;
            table[ModMessageNames.GET_SKILL_TIER] = HandleGetSkillTier;
        }

        private static void HandleRegisterSkill(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"SkillApiHandlers.HandleRegisterSkill: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            bool registered = false;
            if (data is CustomSkillDefinition def)
            {
                registered = CustomSkillRegistry.Register(def);
            }
            else if (data is Dictionary<string, object> dict)
            {
                registered = ModPayloadMapper.RegisterSkillFromDictionary(dict);
            }
            else
            {
                Debug.LogWarning($"[CustomSkillFramework] RegisterSkill received unsupported payload: {data?.GetType().FullName ?? "null"}");
                CustomSkillFrameworkMod.LogTrace("SkillApiHandlers.HandleRegisterSkill: early exit (unsupported payload).");
                callBack?.Invoke(ModMessageNames.REGISTER_SKILL, false);
                return;
            }

            callBack?.Invoke(ModMessageNames.REGISTER_SKILL, registered);
            CustomSkillFrameworkMod.LogTrace($"SkillApiHandlers.HandleRegisterSkill: exit (registered={registered}).");
        }

        private static void HandleTallySkill(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"SkillApiHandlers.HandleTallySkill: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            if (data is object[] args && args.Length == 2 && args[0] is string id)
            {
                short amount = Convert.ToInt16(args[1]);
                CustomSkillRegistry.TallySkill(id, amount);
                CustomSkillFrameworkMod.LogTrace($"SkillApiHandlers.HandleTallySkill: exit (SkillId='{id}', amount={amount}).");
            }
            else
            {
                Debug.LogWarning($"[CustomSkillFramework] TallySkill received invalid payload: {data?.GetType().FullName ?? "null"}");
                CustomSkillFrameworkMod.LogTrace("SkillApiHandlers.HandleTallySkill: early exit (invalid payload).");
            }
        }

        private static void HandleApplyCreationSkillBonus(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"SkillApiHandlers.HandleApplyCreationSkillBonus: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            bool applied = false;
            if (data is Dictionary<string, object> bonusDict &&
                bonusDict.TryGetValue(ModPayloadKeys.SKILL_ID, out object bSkillObj) && bSkillObj is string bSkillId &&
                bonusDict.TryGetValue(ModPayloadKeys.AMOUNT, out object bAmtObj))
            {
                short delta = Convert.ToInt16(bAmtObj);
                applied = CharacterCreationStaging.ApplyCreationSkillBonus(bSkillId, delta);
                callBack?.Invoke(ModMessageNames.APPLY_CREATION_SKILL_BONUS, applied);
                CustomSkillFrameworkMod.LogTrace($"SkillApiHandlers.HandleApplyCreationSkillBonus: exit (SkillId='{bSkillId}', delta={delta}, applied={applied}).");
            }
            else if (data is object[] bArgs && bArgs.Length >= 2 && bArgs[0] is string arrSkillId)
            {
                short delta = Convert.ToInt16(bArgs[1]);
                applied = CharacterCreationStaging.ApplyCreationSkillBonus(arrSkillId, delta);
                callBack?.Invoke(ModMessageNames.APPLY_CREATION_SKILL_BONUS, applied);
                CustomSkillFrameworkMod.LogTrace($"SkillApiHandlers.HandleApplyCreationSkillBonus: exit (SkillId='{arrSkillId}', delta={delta}, applied={applied}).");
            }
            else
            {
                Debug.LogWarning("[CustomSkillFramework] ApplyCreationSkillBonus expected Dictionary { SkillId, Amount } or object[] { skillId, amount }.");
                CustomSkillFrameworkMod.LogTrace("SkillApiHandlers.HandleApplyCreationSkillBonus: early exit (invalid payload).");
                callBack?.Invoke(ModMessageNames.APPLY_CREATION_SKILL_BONUS, false);
            }
        }

        private static void HandleGetPendingCreationSkills(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace("SkillApiHandlers.HandleGetPendingCreationSkills: enter.");
            var pending = CharacterCreationStaging.ExportPendingCreationSkills();
            callBack?.Invoke(ModMessageNames.GET_PENDING_CREATION_SKILLS, pending);
            CustomSkillFrameworkMod.LogTrace($"SkillApiHandlers.HandleGetPendingCreationSkills: exit (count={pending.Count}).");
        }

        private static void HandleUnlockSkill(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"SkillApiHandlers.HandleUnlockSkill: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            bool unlocked = false;
            if (data is string unlockId)
            {
                unlocked = SkillUnlockManager.UnlockSkill(unlockId, showNotification: true);
                callBack?.Invoke(ModMessageNames.UNLOCK_SKILL, unlocked);
                CustomSkillFrameworkMod.LogTrace($"SkillApiHandlers.HandleUnlockSkill: exit (SkillId='{unlockId}', showNotif=true, unlocked={unlocked}).");
            }
            else if (data is Dictionary<string, object> unlockDict &&
                     unlockDict.TryGetValue(ModPayloadKeys.SKILL_ID, out object uIdObj) && uIdObj is string dictUnlockId)
            {
                bool showNotif = ModPayloadMapper.GetBool(unlockDict, ModPayloadKeys.SHOW_NOTIFICATION, true);
                unlocked = SkillUnlockManager.UnlockSkill(dictUnlockId, showNotif);
                callBack?.Invoke(ModMessageNames.UNLOCK_SKILL, unlocked);
                CustomSkillFrameworkMod.LogTrace($"SkillApiHandlers.HandleUnlockSkill: exit (SkillId='{dictUnlockId}', showNotif={showNotif}, unlocked={unlocked}).");
            }
            else
            {
                Debug.LogWarning("[CustomSkillFramework] UnlockSkill expected string SkillId or Dictionary with SkillId.");
                CustomSkillFrameworkMod.LogTrace("SkillApiHandlers.HandleUnlockSkill: early exit (invalid payload).");
                callBack?.Invoke(ModMessageNames.UNLOCK_SKILL, false);
            }
        }

        private static void HandleIsSkillUnlocked(object data, DFModMessageCallback callBack)
        {
            if (data is string checkUnlockId)
            {
                callBack?.Invoke(ModMessageNames.IS_SKILL_UNLOCKED, SkillUnlockManager.IsSkillUnlocked(checkUnlockId));
            }
            else
            {
                Debug.LogWarning($"[CustomSkillFramework] IsSkillUnlocked expected string SkillId, got: {data?.GetType().FullName ?? "null"}");
                CustomSkillFrameworkMod.LogTrace("SkillApiHandlers.HandleIsSkillUnlocked: early exit (invalid payload).");
                callBack?.Invoke(ModMessageNames.IS_SKILL_UNLOCKED, false);
            }
        }

        private static void HandleGetSkillLevel(object data, DFModMessageCallback callBack)
        {
            if (data is string skillId)
            {
                callBack?.Invoke(ModMessageNames.GET_SKILL_LEVEL, CustomSkillRegistry.GetSkillLevel(skillId));
            }
            else
            {
                Debug.LogWarning($"[CustomSkillFramework] GetSkillLevel expected string SkillId, got: {data?.GetType().FullName ?? "null"}");
                CustomSkillFrameworkMod.LogTrace("SkillApiHandlers.HandleGetSkillLevel: early exit (invalid payload).");
            }
        }

        private static void HandleGetLiveSkillLevel(object data, DFModMessageCallback callBack)
        {
            if (data is string liveSkillId)
            {
                callBack?.Invoke(ModMessageNames.GET_LIVE_SKILL_LEVEL, CustomSkillModifierSystem.GetLiveSkillLevel(liveSkillId));
            }
            else
            {
                Debug.LogWarning($"[CustomSkillFramework] GetLiveSkillLevel expected string SkillId, got: {data?.GetType().FullName ?? "null"}");
                CustomSkillFrameworkMod.LogTrace("SkillApiHandlers.HandleGetLiveSkillLevel: early exit (invalid payload).");
            }
        }

        private static void HandleModifySkill(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"SkillApiHandlers.HandleModifySkill: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            if (data is Dictionary<string, object> modDict &&
                modDict.TryGetValue(ModPayloadKeys.SKILL_ID, out object mSkillObj) && mSkillObj is string mSkillId &&
                modDict.TryGetValue(ModPayloadKeys.SOURCE_ID, out object mSrcObj) && mSrcObj is string mSrcId &&
                modDict.TryGetValue(ModPayloadKeys.AMOUNT, out object mAmtObj))
            {
                int amount = Convert.ToInt32(mAmtObj);
                uint duration = modDict.TryGetValue(ModPayloadKeys.DURATION_SECONDS, out object durObj) ? Convert.ToUInt32(durObj) : 0u;
                bool ok = CustomSkillModifierSystem.AddOrUpdateModifier(mSkillId, mSrcId, amount, duration);
                callBack?.Invoke(ModMessageNames.MODIFY_SKILL, ok);
                CustomSkillFrameworkMod.LogTrace($"SkillApiHandlers.HandleModifySkill: exit (SkillId='{mSkillId}', SourceId='{mSrcId}', amount={amount}, duration={duration}, result={ok}).");
            }
            else
            {
                Debug.LogWarning("[CustomSkillFramework] ModifySkill expected Dictionary with SkillId, SourceId, and Amount.");
                CustomSkillFrameworkMod.LogTrace("SkillApiHandlers.HandleModifySkill: early exit (invalid payload).");
                callBack?.Invoke(ModMessageNames.MODIFY_SKILL, false);
            }
        }

        private static void HandleRemoveSkillModifier(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"SkillApiHandlers.HandleRemoveSkillModifier: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            if (data is object[] remArgs && remArgs.Length >= 2 && remArgs[0] is string remSkillId && remArgs[1] is string remSrcId)
            {
                bool removed = CustomSkillModifierSystem.RemoveModifier(remSkillId, remSrcId);
                callBack?.Invoke(ModMessageNames.REMOVE_SKILL_MODIFIER, removed);
                CustomSkillFrameworkMod.LogTrace($"SkillApiHandlers.HandleRemoveSkillModifier: exit (SkillId='{remSkillId}', SourceId='{remSrcId}', removed={removed}).");
            }
            else
            {
                Debug.LogWarning("[CustomSkillFramework] RemoveSkillModifier expected object[] { string skillId, string sourceId }.");
                CustomSkillFrameworkMod.LogTrace("SkillApiHandlers.HandleRemoveSkillModifier: early exit (invalid payload).");
                callBack?.Invoke(ModMessageNames.REMOVE_SKILL_MODIFIER, false);
            }
        }
        private static void HandleRollSkillCheck(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"SkillApiHandlers.HandleRollSkillCheck: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            if (data is Dictionary<string, object> checkDict)
            {
                var result = CustomSkillCheckHelper.RollSkillCheck(checkDict);
                callBack?.Invoke(ModMessageNames.ROLL_SKILL_CHECK, result);
                CustomSkillFrameworkMod.LogTrace($"SkillApiHandlers.HandleRollSkillCheck: exit (success={result?[ModPayloadKeys.SUCCESS]}).");
            }
            else
            {
                Debug.LogWarning("[CustomSkillFramework] RollSkillCheck expected Dictionary<string, object>.");
                CustomSkillFrameworkMod.LogTrace("SkillApiHandlers.HandleRollSkillCheck: early exit (invalid payload).");
                callBack?.Invoke(ModMessageNames.ROLL_SKILL_CHECK, null);
            }
        }
        private static void HandleGetSkillTier(object data, DFModMessageCallback callBack)
        {
            if (data is string tierSkillId)
            {
                callBack?.Invoke(ModMessageNames.GET_SKILL_TIER, (int)CustomSkillRegistry.GetSkillTier(tierSkillId));
            }
            else
            {
                Debug.LogWarning($"[CustomSkillFramework] GetSkillTier expected string SkillId, got: {data?.GetType().FullName ?? "null"}");
                CustomSkillFrameworkMod.LogTrace("SkillApiHandlers.HandleGetSkillTier: early exit (invalid payload).");
            }
        }
    }
}
