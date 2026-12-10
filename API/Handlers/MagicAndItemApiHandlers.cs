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
            table["EnchantItem"] = HandleEnchantItem;
            table["GetItemEnchantments"] = HandleGetItemEnchantments;
            table["CreateCustomSkillMagicItem"] = HandleCreateCustomSkillMagicItem;
            table["RollCustomSkillLoot"] = HandleRollCustomSkillLoot;
            table["RegisterSkillBook"] = HandleRegisterSkillBook;
            table["CreateCustomSkillBook"] = HandleCreateCustomSkillBook;
        }

        private static void HandleEnchantItem(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"MagicAndItemApiHandlers.HandleEnchantItem: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            if (data is Dictionary<string, object> enchDict &&
                enchDict.TryGetValue("Item", out object itemObj) && itemObj is DaggerfallUnityItem targetItem &&
                enchDict.TryGetValue("SkillId", out object eSkillObj) && eSkillObj is string eSkillId &&
                enchDict.TryGetValue("Amount", out object eAmtObj))
            {
                int amount = Convert.ToInt32(eAmtObj);
                bool ok = CustomSkillEnchantmentRegistry.EnchantItem(targetItem, eSkillId, amount);
                callBack?.Invoke("EnchantItem", ok);
                CustomSkillFrameworkMod.LogTrace($"MagicAndItemApiHandlers.HandleEnchantItem: exit (item='{targetItem.LongName}', SkillId='{eSkillId}', amount={amount}, result={ok}).");
            }
            else
            {
                Debug.LogWarning("[CustomSkillFramework] EnchantItem expected Dictionary with Item (DaggerfallUnityItem), SkillId, and Amount.");
                CustomSkillFrameworkMod.LogTrace("MagicAndItemApiHandlers.HandleEnchantItem: early exit (invalid payload).");
                callBack?.Invoke("EnchantItem", false);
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
                        { "SkillId", entry.SkillId },
                        { "DisplayName", dispName },
                        { "Amount", entry.FortifyAmount }
                    });
                }
                callBack?.Invoke("GetItemEnchantments", formatted);

                if (shouldTrace)
                {
                    CustomSkillFrameworkMod.LogTrace($"MagicAndItemApiHandlers.HandleGetItemEnchantments: exit (key={itemKey}, count={formatted.Count}).");
                }
            }
            else
            {
                Debug.LogWarning("[CustomSkillFramework] GetItemEnchantments expected DaggerfallUnityItem.");
                CustomSkillFrameworkMod.LogTrace("MagicAndItemApiHandlers.HandleGetItemEnchantments: early exit (invalid payload).");
                callBack?.Invoke("GetItemEnchantments", null);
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
                targetSkill = ModPayloadMapper.GetString(itemDict, "SkillId", null);
                amount = ModPayloadMapper.GetInt(itemDict, "Amount", CustomSkillLootHook.DefaultLootFortifyAmount);
            }

            DaggerfallUnityItem created = CustomSkillLootHook.CreateCustomSkillMagicItem(targetSkill, amount);
            callBack?.Invoke("CreateCustomSkillMagicItem", created);
            CustomSkillFrameworkMod.LogTrace($"MagicAndItemApiHandlers.HandleCreateCustomSkillMagicItem: exit (targetSkill='{targetSkill ?? "random"}', amount={amount}, created='{created?.LongName ?? "null"}').");
        }

        private static void HandleRollCustomSkillLoot(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"MagicAndItemApiHandlers.HandleRollCustomSkillLoot: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            int converted = 0;
            if (data is ItemCollection directCollection)
            {
                converted = CustomSkillLootHook.ProcessItemCollection(directCollection);
                callBack?.Invoke("RollCustomSkillLoot", converted);
                CustomSkillFrameworkMod.LogTrace($"MagicAndItemApiHandlers.HandleRollCustomSkillLoot: exit (converted={converted}).");
            }
            else if (data is Dictionary<string, object> lootDict &&
                     lootDict.TryGetValue("Items", out object itemsObj) &&
                     itemsObj is ItemCollection dictCollection)
            {
                float? overrideChance = lootDict.TryGetValue("ConversionChance", out object cObj)
                    ? (float?)Convert.ToSingle(cObj)
                    : null;
                converted = CustomSkillLootHook.ProcessItemCollection(dictCollection, overrideChance);
                callBack?.Invoke("RollCustomSkillLoot", converted);
                CustomSkillFrameworkMod.LogTrace($"MagicAndItemApiHandlers.HandleRollCustomSkillLoot: exit (overrideChance={overrideChance?.ToString() ?? "default"}, converted={converted}).");
            }
            else
            {
                Debug.LogWarning("[CustomSkillFramework] RollCustomSkillLoot expected ItemCollection or Dictionary with 'Items'.");
                CustomSkillFrameworkMod.LogTrace("MagicAndItemApiHandlers.HandleRollCustomSkillLoot: early exit (invalid payload).");
                callBack?.Invoke("RollCustomSkillLoot", 0);
            }
        }

        private static void HandleRegisterSkillBook(object data, DFModMessageCallback callBack)
        {
            CustomSkillFrameworkMod.LogTrace($"MagicAndItemApiHandlers.HandleRegisterSkillBook: enter (payloadType='{data?.GetType().Name ?? "null"}').");
            if (data is Dictionary<string, object> sbDict)
            {
                bool ok = CustomSkillRegistry.ConfigureSkillBookFromDictionary(sbDict);
                callBack?.Invoke("RegisterSkillBook", ok);
                CustomSkillFrameworkMod.LogTrace($"MagicAndItemApiHandlers.HandleRegisterSkillBook: exit (result={ok}).");
            }
            else
            {
                Debug.LogWarning("[CustomSkillFramework] RegisterSkillBook expected Dictionary<string, object>.");
                CustomSkillFrameworkMod.LogTrace("MagicAndItemApiHandlers.HandleRegisterSkillBook: early exit (invalid payload).");
                callBack?.Invoke("RegisterSkillBook", false);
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
                targetSkill = ModPayloadMapper.GetString(bookDict, "SkillId", null);
                isAdvanced = ModPayloadMapper.GetBool(bookDict, "IsAdvanced", false);
            }

            DaggerfallUnityItem book = CustomSkillBookService.CreateCustomSkillBook(targetSkill, isAdvanced);
            callBack?.Invoke("CreateCustomSkillBook", book);
            CustomSkillFrameworkMod.LogTrace($"MagicAndItemApiHandlers.HandleCreateCustomSkillBook: exit (targetSkill='{targetSkill ?? "random"}', isAdvanced={isAdvanced}, created='{book?.LongName ?? "null"}').");
        }
    }
}
