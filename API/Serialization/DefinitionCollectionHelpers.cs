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
                PopulateListFromString(rawStr, targetList, elemType);
                return;
            }

            if (obj is IEnumerable anyEnum)
                PopulateListFromEnumerable(anyEnum, targetList, elemType);
        }

        private static void PopulateListFromString(string rawStr, IList targetList, Type elemType)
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
        }

        private static void PopulateListFromEnumerable(IEnumerable items, IList targetList, Type elemType)
        {
            foreach (object item in items)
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
                    TryAddConvertedInt(item, targetList);
                }
                else if (elemType.IsEnum)
                {
                    object parsed = ParseEnumUntyped(item, elemType, null);
                    if (parsed != null)
                        targetList.Add(parsed);
                }
            }
        }

        private static void TryAddConvertedInt(object item, IList targetList)
        {
            try
            {
                targetList.Add(Convert.ToInt32(item));
            }
            catch (Exception ex) when (ex is FormatException || ex is OverflowException || ex is InvalidCastException)
            {
                // Ignore non-numeric or out-of-range payload entries while keeping valid list items.
            }
        }

        public static Array BuildArrayFromDictionary(Dictionary<string, object> dict, string key, Type elemType)
        {
            if (!dict.TryGetValue(key, out object obj) || obj == null)
                return null;
            if (!(obj is IEnumerable) || obj is string)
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
                PopulateIntDictFromRawDictionary(rawDict, targetDict);
            }
        }

        private static void PopulateIntDictFromRawDictionary(IDictionary rawDict, Dictionary<string, int> targetDict)
        {
            foreach (DictionaryEntry entry in rawDict)
            {
                if (entry.Key == null || entry.Value == null)
                    continue;

                string entryKey = entry.Key.ToString();
                if (string.IsNullOrWhiteSpace(entryKey))
                    continue;

                try
                {
                    targetDict[entryKey.Trim()] = Convert.ToInt32(entry.Value);
                }
                catch (Exception ex) when (ex is FormatException || ex is OverflowException || ex is InvalidCastException)
                {
                    // Ignore malformed or out-of-range integer values in untyped mod dictionaries.
                }
            }
        }

        public static void PopulateFloatDict(Dictionary<string, object> dict, string key, Dictionary<string, float> targetDict)
        {
            if (!dict.TryGetValue(key, out object obj) || obj == null)
                return;

            if (obj is Dictionary<string, float> typedDict)
            {
                foreach (var kvp in typedDict)
                {
                    if (!string.IsNullOrWhiteSpace(kvp.Key))
                        targetDict[kvp.Key.Trim()] = kvp.Value;
                }
            }
            else if (obj is IDictionary rawDict)
            {
                PopulateFloatDictFromRawDictionary(rawDict, targetDict);
            }
        }

        private static void PopulateFloatDictFromRawDictionary(IDictionary rawDict, Dictionary<string, float> targetDict)
        {
            foreach (DictionaryEntry entry in rawDict)
            {
                if (entry.Key == null || entry.Value == null)
                    continue;

                string entryKey = entry.Key.ToString();
                if (string.IsNullOrWhiteSpace(entryKey))
                    continue;

                try
                {
                    targetDict[entryKey.Trim()] = Convert.ToSingle(entry.Value, System.Globalization.CultureInfo.InvariantCulture);
                }
                catch (Exception ex) when (ex is FormatException || ex is OverflowException || ex is InvalidCastException)
                {
                    // Ignore malformed or out-of-range float values in untyped mod dictionaries.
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
                return ParseEnumFromString(str, enumType, fallback);

            try
            {
                int intVal = Convert.ToInt32(val);
                if (Enum.IsDefined(enumType, intVal))
                    return Enum.ToObject(enumType, intVal);
            }
            catch (Exception ex) when (ex is FormatException || ex is OverflowException || ex is InvalidCastException)
            {
                // Non-numeric or out-of-range values fall back safely to the caller's default.
            }
            return fallback;
        }

        private static object ParseEnumFromString(string str, Type enumType, object fallback)
        {
            string trimmed = str.Trim();
            if (TryParseEnumByName(enumType, trimmed, out object parsed))
                return parsed;

            string compact = trimmed.Replace(" ", string.Empty);
            if (TryParseEnumByName(enumType, compact, out parsed))
                return parsed;

            return fallback;
        }

        private static bool TryParseEnumByName(Type enumType, string name, out object parsed)
        {
            try
            {
                parsed = Enum.Parse(enumType, name, true);
                return true;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is OverflowException)
            {
                // Unrecognized enum names fall through to compact-name or fallback handling.
                parsed = null;
                return false;
            }
        }
    }
}
