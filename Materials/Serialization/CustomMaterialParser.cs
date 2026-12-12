using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    internal static class CustomMaterialParser
    {
        public static CustomMaterialDefinition ParseNewDefinition(Dictionary<string, object> dict)
        {
            if (dict == null)
                return null;

            string materialId = ModPayloadMapper.GetString(dict, "MaterialId", null);
            if (string.IsNullOrWhiteSpace(materialId))
                return null;

            var def = new CustomMaterialDefinition();
            DefinitionFieldMapper<CustomMaterialDefinition>.ApplyFromDictionary(def, dict, isPartialUpdate: false);
            def.MaterialId = materialId;
            return def;
        }

        internal static void ParseStringList(Dictionary<string, object> dict, string key, List<string> targetList)
        {
            if (!dict.TryGetValue(key, out object obj) || obj == null)
                return;
            if (obj is IEnumerable<string> strEnum)
            {
                foreach (string s in strEnum)
                {
                    if (!string.IsNullOrWhiteSpace(s))
                        targetList.Add(s.Trim());
                }
            }
            else if (obj is System.Collections.IEnumerable anyEnum && !(obj is string))
            {
                foreach (object item in anyEnum)
                {
                    if (item != null && !string.IsNullOrWhiteSpace(item.ToString()))
                        targetList.Add(item.ToString().Trim());
                }
            }
        }

        internal static void ParseTierList(Dictionary<string, object> dict, string key, List<WeaponMaterialTypes> targetList)
        {
            if (!dict.TryGetValue(key, out object obj) || obj == null)
                return;
            if (obj is System.Collections.IEnumerable anyEnum && !(obj is string))
            {
                foreach (object item in anyEnum)
                {
                    if (item == null)
                        continue;
                    if (item is WeaponMaterialTypes tier)
                    {
                        targetList.Add(tier);
                    }
                    else if (item is string str && Enum.TryParse(str.Trim(), true, out WeaponMaterialTypes parsedTier))
                    {
                        targetList.Add(parsedTier);
                    }
                    else
                    {
                        try
                        {
                            int intVal = Convert.ToInt32(item);
                            if (Enum.IsDefined(typeof(WeaponMaterialTypes), intVal))
                                targetList.Add((WeaponMaterialTypes)intVal);
                        }
                        catch
                        {
                        }
                    }
                }
            }
        }

        internal static void ParseIntDictionary(Dictionary<string, object> dict, string key, Dictionary<string, int> targetDict)
        {
            if (!dict.TryGetValue(key, out object obj) || obj == null)
                return;
            if (obj is Dictionary<string, int> typedDict)
            {
                foreach (var kvp in typedDict)
                {
                    if (!string.IsNullOrWhiteSpace(kvp.Key))
                        targetDict[kvp.Key.Trim()] = kvp.Value;
                }
            }
            else if (obj is System.Collections.IDictionary rawDict)
            {
                foreach (System.Collections.DictionaryEntry entry in rawDict)
                {
                    if (entry.Key != null && entry.Value != null && !string.IsNullOrWhiteSpace(entry.Key.ToString()))
                    {
                        try
                        {
                            targetDict[entry.Key.ToString().Trim()] = Convert.ToInt32(entry.Value);
                        }
                        catch
                        {
                        }
                    }
                }
            }
        }
    }
}
