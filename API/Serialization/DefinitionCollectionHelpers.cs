using System;
using System.Collections;
using System.Collections.Generic;

namespace CustomSkillFramework
{
    internal static class DefinitionCollectionHelpers
    {
        public static string FindFirstPresentAlias(Dictionary<string, object> dict, string[] aliases)
        {
            if (aliases == null)
                return null;
            for (int i = 0; i < aliases.Length; i++)
            {
                if (dict.ContainsKey(aliases[i]))
                    return aliases[i];
            }
            return null;
        }

        public static void PopulateList(Dictionary<string, object> dict, string key, IList targetList, Type elemType)
        {
            if (!dict.TryGetValue(key, out object obj) || obj == null)
                return;

            if (obj is string rawStr)
            {
                if (string.IsNullOrWhiteSpace(rawStr))
                    return;

                string[] parts = rawStr.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < parts.Length; i++)
                {
                    string token = parts[i].Trim();
                    if (string.IsNullOrEmpty(token))
                        continue;

                    if (elemType == typeof(string))
                    {
                        targetList.Add(token);
                    }
                    else if (elemType == typeof(int))
                    {
                        if (int.TryParse(token, out int intVal))
                            targetList.Add(intVal);
                    }
                    else if (elemType.IsEnum)
                    {
                        object parsed = ParseEnumUntyped(token, elemType, null);
                        if (parsed != null)
                            targetList.Add(parsed);
                    }
                }
                return;
            }

            if (!(obj is IEnumerable anyEnum))
                return;

            foreach (object item in anyEnum)
            {
                if (item == null)
                    continue;

                if (elemType == typeof(string))
                {
                    string s = item.ToString();
                    if (!string.IsNullOrWhiteSpace(s))
                        targetList.Add(s.Trim());
                }
                else if (elemType == typeof(int))
                {
                    try { targetList.Add(Convert.ToInt32(item)); } catch { }
                }
                else if (elemType.IsEnum)
                {
                    object parsed = ParseEnumUntyped(item, elemType, null);
                    if (parsed != null)
                        targetList.Add(parsed);
                }
            }
        }

        public static Array BuildArrayFromDictionary(Dictionary<string, object> dict, string key, Type elemType)
        {
            if (!dict.TryGetValue(key, out object obj) || obj == null)
                return null;
            if (!(obj is IEnumerable anyEnum) || obj is string)
                return null;

            var temp = new ArrayList();
            PopulateList(dict, key, temp, elemType);
            Array arr = Array.CreateInstance(elemType, temp.Count);
            for (int i = 0; i < temp.Count; i++)
                arr.SetValue(temp[i], i);
            return arr;
        }

        public static void PopulateIntDict(Dictionary<string, object> dict, string key, Dictionary<string, int> targetDict)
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
            else if (obj is IDictionary rawDict)
            {
                foreach (DictionaryEntry entry in rawDict)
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

        public static object ParseEnumUntyped(object val, Type enumType, object fallback)
        {
            if (val == null)
                return fallback;
            if (enumType.IsInstanceOfType(val))
                return val;

            if (val is string str && !string.IsNullOrWhiteSpace(str))
            {
                string trimmed = str.Trim();
                try { return Enum.Parse(enumType, trimmed, true); } catch { }
                string compact = trimmed.Replace(" ", string.Empty);
                try { return Enum.Parse(enumType, compact, true); } catch { }
                return fallback;
            }

            try
            {
                int intVal = Convert.ToInt32(val);
                if (Enum.IsDefined(enumType, intVal))
                    return Enum.ToObject(enumType, intVal);
            }
            catch
            {
            }
            return fallback;
        }
    }
}
