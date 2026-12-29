using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    internal static class MagicAndItemApiHandlers
    {

        private static int lastLoggedEnchantQueryItemKey = 0;

        internal static void ResetEnchantQueryTraceCache()
        {
            lastLoggedEnchantQueryItemKey = 0;
        }

        public static void Register(Dictionary<string, Action<object, DFModMessageCallback>> table)
        {
            table[ModMessageNames.ENCHANT_ITEM] = HandleEnchantItem;
            table[ModMessageNames.GET_ITEM_ENCHANTMENTS] = HandleGetItemEnchantments;
            table[ModMessageNames.CREATE_CUSTOM_SKILL_MAGIC_ITEM] = HandleCreateCustomSkillMagicItem;
            table[ModMessageNames.ROLL_CUSTOM_SKILL_LOOT] = HandleRollCustomSkillLoot;
            table[ModMessageNames.REGISTER_SKILL_BOOK] = HandleRegisterSkillBook;
            table[ModMessageNames.CREATE_CUSTOM_SKILL_BOOK] = HandleCreateCustomSkillBook;
        }

        private static void HandleEnchantItem(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"MagicAndItemApiHandlers.HandleEnchantItem: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            if (data is Dictionary<string, object> enchDict &&
                enchDict.TryGetValue(ModPayloadKeys.ITEM, out object itemObj) && itemObj is DaggerfallUnityItem targetItem &&
                enchDict.TryGetValue(ModPayloadKeys.SKILL_ID, out object eSkillObj) && eSkillObj is string eSkillId &&
                enchDict.TryGetValue(ModPayloadKeys.AMOUNT, out object eAmtObj))
            {
                int amount = Convert.ToInt32(eAmtObj);
                bool ok = CustomSkillEnchantmentRegistry.EnchantItem(targetItem, eSkillId, amount);
                callBack?.Invoke(ModMessageNames.ENCHANT_ITEM, ok);
                CustomSkillFrameworkMod.LogTrace($"MagicAndItemApiHandlers.HandleEnchantItem: exit (item='{targetItem.LongName}', SkillId='{eSkillId}', amount={amount}, result={ok}).");
            }
            else
            {
                Debug.LogWarning("[CustomSkillFramework] EnchantItem expected Dictionary with Item (DaggerfallUnityItem), SkillId, and Amount.");
                CustomSkillFrameworkMod.LogTrace("MagicAndItemApiHandlers.HandleEnchantItem: early exit (invalid payload).");
                callBack?.Invoke(ModMessageNames.ENCHANT_ITEM, false);
            }
        }

        private static void HandleGetItemEnchantments(object data, DFModMessageCallback callBack)
        {
            if (data is DaggerfallUnityItem queryItem)
            {
                int itemKey = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(queryItem);
                bool shouldTrace = itemKey != lastLoggedEnchantQueryItemKey;
                if (shouldTrace)
                {
                    lastLoggedEnchantQueryItemKey = itemKey;
                    CustomSkillFrameworkMod.LogTrace($"MagicAndItemApiHandlers.HandleGetItemEnchantments: enter (item='{queryItem.LongName}', key={itemKey}).");
                }

                var list = CustomSkillEnchantmentRegistry.GetEnchantmentsForItem(queryItem);
                var formatted = new List<Dictionary<string, object>>();
                foreach (var entry in list)
                {
                    string dispName = CustomSkillRegistry.Definitions.TryGetValue(entry.SkillId, out CustomSkillDefinition d)
                        ? d.DisplayName
                        : entry.SkillId;
                    formatted.Add(new Dictionary<string, object>
                    {
                        { ModPayloadKeys.SKILL_ID, entry.SkillId },
                        { ModPayloadKeys.DISPLAY_NAME, dispName },
                        { ModPayloadKeys.AMOUNT, entry.FortifyAmount }
                    });
                }
                callBack?.Invoke(ModMessageNames.GET_ITEM_ENCHANTMENTS, formatted);

                if (shouldTrace)
                {
                    CustomSkillFrameworkMod.LogTrace($"MagicAndItemApiHandlers.HandleGetItemEnchantments: exit (key={itemKey}, count={formatted.Count}).");
                }
            }
            else
            {
                Debug.LogWarning("[CustomSkillFramework] GetItemEnchantments expected DaggerfallUnityItem.");
                CustomSkillFrameworkMod.LogTrace("MagicAndItemApiHandlers.HandleGetItemEnchantments: early exit (invalid payload).");
                callBack?.Invoke(ModMessageNames.GET_ITEM_ENCHANTMENTS, null);
            }
        }


        private static void HandleCreateCustomSkillMagicItem(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"MagicAndItemApiHandlers.HandleCreateCustomSkillMagicItem: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            string targetSkill = null;
            int amount = CustomSkillLootHook.DefaultLootFortifyAmount;

            if (data is string sId)
            {
                targetSkill = sId;
            }
            else if (data is Dictionary<string, object> itemDict)
            {
                targetSkill = ModPayloadMapper.GetString(itemDict, ModPayloadKeys.SKILL_ID, null);
                amount = ModPayloadMapper.GetInt(itemDict, ModPayloadKeys.AMOUNT, CustomSkillLootHook.DefaultLootFortifyAmount);
            }

            DaggerfallUnityItem created = CustomSkillLootHook.CreateCustomSkillMagicItem(targetSkill, amount);
            callBack?.Invoke(ModMessageNames.CREATE_CUSTOM_SKILL_MAGIC_ITEM, created);
            CustomSkillFrameworkMod.LogTrace($"MagicAndItemApiHandlers.HandleCreateCustomSkillMagicItem: exit (targetSkill='{targetSkill ?? "random"}', amount={amount}, created='{created?.LongName ?? "null"}').");
        }

        private static void HandleRollCustomSkillLoot(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"MagicAndItemApiHandlers.HandleRollCustomSkillLoot: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            int converted = 0;
            if (data is ItemCollection directCollection)
            {
                converted = CustomSkillLootHook.ProcessItemCollection(directCollection);
                callBack?.Invoke(ModMessageNames.ROLL_CUSTOM_SKILL_LOOT, converted);
                CustomSkillFrameworkMod.LogTrace($"MagicAndItemApiHandlers.HandleRollCustomSkillLoot: exit (converted={converted}).");
            }
            else if (data is Dictionary<string, object> lootDict &&
                     lootDict.TryGetValue(ModPayloadKeys.ITEMS, out object itemsObj) &&
                     itemsObj is ItemCollection dictCollection)
            {
                float? overrideChance = lootDict.TryGetValue(ModPayloadKeys.CONVERSION_CHANCE, out object cObj)
                    ? (float?)Convert.ToSingle(cObj)
                    : null;
                converted = CustomSkillLootHook.ProcessItemCollection(dictCollection, overrideChance);
                callBack?.Invoke(ModMessageNames.ROLL_CUSTOM_SKILL_LOOT, converted);
                CustomSkillFrameworkMod.LogTrace($"MagicAndItemApiHandlers.HandleRollCustomSkillLoot: exit (overrideChance={overrideChance?.ToString() ?? "default"}, converted={converted}).");
            }
            else
            {
                Debug.LogWarning("[CustomSkillFramework] RollCustomSkillLoot expected ItemCollection or Dictionary with 'Items'.");
                CustomSkillFrameworkMod.LogTrace("MagicAndItemApiHandlers.HandleRollCustomSkillLoot: early exit (invalid payload).");
                callBack?.Invoke(ModMessageNames.ROLL_CUSTOM_SKILL_LOOT, 0);
            }
        }

        private static void HandleRegisterSkillBook(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"MagicAndItemApiHandlers.HandleRegisterSkillBook: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            if (data is Dictionary<string, object> sbDict)
            {
                bool ok = CustomSkillRegistry.ConfigureSkillBookFromDictionary(sbDict);
                callBack?.Invoke(ModMessageNames.REGISTER_SKILL_BOOK, ok);
                CustomSkillFrameworkMod.LogTrace($"MagicAndItemApiHandlers.HandleRegisterSkillBook: exit (result={ok}).");
            }
            else
            {
                Debug.LogWarning("[CustomSkillFramework] RegisterSkillBook expected Dictionary<string, object>.");
                CustomSkillFrameworkMod.LogTrace("MagicAndItemApiHandlers.HandleRegisterSkillBook: early exit (invalid payload).");
                callBack?.Invoke(ModMessageNames.REGISTER_SKILL_BOOK, false);
            }
        }

        private static void HandleCreateCustomSkillBook(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"MagicAndItemApiHandlers.HandleCreateCustomSkillBook: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            string targetSkill = null;
            bool isAdvanced = false;

            if (data is string sId)
            {
                targetSkill = sId;
            }
            else if (data is Dictionary<string, object> bookDict)
            {
                targetSkill = ModPayloadMapper.GetString(bookDict, ModPayloadKeys.SKILL_ID, null);
                isAdvanced = ModPayloadMapper.GetBool(bookDict, ModPayloadKeys.IS_ADVANCED, false);
            }

            DaggerfallUnityItem book = CustomSkillBookService.CreateCustomSkillBook(targetSkill, isAdvanced);
            callBack?.Invoke(ModMessageNames.CREATE_CUSTOM_SKILL_BOOK, book);
            CustomSkillFrameworkMod.LogTrace($"MagicAndItemApiHandlers.HandleCreateCustomSkillBook: exit (targetSkill='{targetSkill ?? "random"}', isAdvanced={isAdvanced}, created='{book?.LongName ?? "null"}').");
        }
    }
}
