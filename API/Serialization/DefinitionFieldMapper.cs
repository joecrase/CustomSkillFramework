using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace CustomSkillFramework
{
    internal static class DefinitionFieldMapper<T> where T : class, new()
    {
        public static void ApplyFromDictionary(T target, Dictionary<string, object> dict, bool isPartialUpdate)
        {
            if (target == null || dict == null)
                return;

            List<DefinitionFieldDescriptor> descriptors = DefinitionFieldSchemaCache<T>.Descriptors;
            for (int i = 0; i < descriptors.Count; i++)
            {
                DefinitionFieldDescriptor desc = descriptors[i];
                string primaryKey = desc.Field.Name;
                string[] aliases = desc.Attr.AliasKeys;

                bool hasPrimary = dict.ContainsKey(primaryKey);
                bool hasAnyAlias = DefinitionCollectionHelpers.FindFirstPresentAlias(dict, aliases) != null;
                if (!hasPrimary && !hasAnyAlias)
                    continue;

                if (desc.IsArray)
                {
                    string arrayKey = hasPrimary ? primaryKey : DefinitionCollectionHelpers.FindFirstPresentAlias(dict, aliases);
                    if (arrayKey != null)
                    {
                        Array built = DefinitionCollectionHelpers.BuildArrayFromDictionary(dict, arrayKey, desc.ArrayElementType);
                        desc.Field.SetValue(target, built);
                    }
                    continue;
                }

                if (desc.IsGenericList)
                {
                    if (desc.Field.GetValue(target) is IList listObj)
                    {
                        if (isPartialUpdate)
                            listObj.Clear();
                        if (hasPrimary)
                            DefinitionCollectionHelpers.PopulateList(dict, primaryKey, listObj, desc.ListElementType);
                        if (aliases != null)
                        {
                            for (int a = 0; a < aliases.Length; a++)
                            {
                                if (dict.ContainsKey(aliases[a]))
                                    DefinitionCollectionHelpers.PopulateList(dict, aliases[a], listObj, desc.ListElementType);
                            }
                        }
                    }
                    continue;
                }

                if (desc.IsStringIntDict)
                {
                    if (desc.Field.GetValue(target) is Dictionary<string, int> intDict)
                    {
                        if (isPartialUpdate)
                            intDict.Clear();
                        if (hasPrimary)
                            DefinitionCollectionHelpers.PopulateIntDict(dict, primaryKey, intDict);
                        if (aliases != null)
                        {
                            for (int a = 0; a < aliases.Length; a++)
                            {
                                if (dict.ContainsKey(aliases[a]))
                                    DefinitionCollectionHelpers.PopulateIntDict(dict, aliases[a], intDict);
                            }
                        }
                    }
                    continue;
                }

                if (desc.IsStringObjectDict)
                {
                    if (desc.Field.GetValue(target) is Dictionary<string, object> objDict &&
                        hasPrimary && dict[primaryKey] is Dictionary<string, object> srcProps)
                    {
                        foreach (var kvp in srcProps)
                            objDict[kvp.Key] = kvp.Value;
                    }
                    continue;
                }

                string activeKey = hasPrimary ? primaryKey : DefinitionCollectionHelpers.FindFirstPresentAlias(dict, aliases);
                if (activeKey == null)
                    continue;

                object rawVal = dict[activeKey];
                desc.ExplicitFlagField?.SetValue(target, rawVal != null);

                if (desc.IsDelegate)
                {
                    if (rawVal == null || desc.FieldType.IsInstanceOfType(rawVal))
                        desc.Field.SetValue(target, rawVal);
                }
                else if (desc.FieldType == typeof(string))
                {
                    string current = desc.Field.GetValue(target) as string;
                    string parsedStr = ModPayloadMapper.GetString(dict, activeKey, isPartialUpdate ? current : null);
                    if (!desc.Attr.RequireNonEmptyString || !string.IsNullOrWhiteSpace(parsedStr))
                        desc.Field.SetValue(target, parsedStr);
                }
                else if (desc.FieldType == typeof(int))
                {
                    int current = (int)desc.Field.GetValue(target);
                    int val = ModPayloadMapper.GetInt(dict, activeKey, current);
                    if (isPartialUpdate && (desc.Attr.MinInt != int.MinValue || desc.Attr.MaxInt != int.MaxValue))
                        val = Mathf.Clamp(val, desc.Attr.MinInt, desc.Attr.MaxInt);
                    desc.Field.SetValue(target, val);
                }
                else if (desc.FieldType == typeof(short))
                {
                    short current = (short)desc.Field.GetValue(target);
                    short val = ModPayloadMapper.GetShort(dict, activeKey, current);
                    if (isPartialUpdate && (desc.Attr.MinInt != int.MinValue || desc.Attr.MaxInt != int.MaxValue))
                        val = (short)Mathf.Clamp(val, desc.Attr.MinInt, desc.Attr.MaxInt);
                    desc.Field.SetValue(target, val);
                }
                else if (desc.FieldType == typeof(float))
                {
                    float current = (float)desc.Field.GetValue(target);
                    float val = ModPayloadMapper.GetFloat(dict, activeKey, current);
                    if (isPartialUpdate)
                    {
                        if (!float.IsNaN(desc.Attr.MinFloat) && val < desc.Attr.MinFloat)
                            val = desc.Attr.MinFloat;
                        if (!float.IsNaN(desc.Attr.MaxFloat) && val > desc.Attr.MaxFloat)
                            val = desc.Attr.MaxFloat;
                    }
                    desc.Field.SetValue(target, val);
                }
                else if (desc.FieldType == typeof(bool))
                {
                    bool current = (bool)desc.Field.GetValue(target);
                    desc.Field.SetValue(target, ModPayloadMapper.GetBool(dict, activeKey, current));
                }
                else if (desc.IsEnum)
                {
                    object current = desc.Field.GetValue(target);
                    desc.Field.SetValue(target, DefinitionCollectionHelpers.ParseEnumUntyped(rawVal, desc.FieldType, current));
                }
            }
        }

        public static Dictionary<string, object> ExportToDictionary(T source)
        {
            if (source == null)
                return null;

            List<DefinitionFieldDescriptor> descriptors = DefinitionFieldSchemaCache<T>.Descriptors;
            var result = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < descriptors.Count; i++)
            {
                DefinitionFieldDescriptor desc = descriptors[i];
                if (desc.IsDelegate)
                    continue;

                object val = desc.ExportGetterProp != null
                    ? desc.ExportGetterProp.GetValue(source)
                    : desc.Field.GetValue(source);

                if (desc.Attr.ExportAsString && val != null)
                {
                    result[desc.Field.Name] = val.ToString();
                }
                else if (desc.IsGenericList && val is IList srcList)
                {
                    var copyList = (IList)Activator.CreateInstance(desc.FieldType);
                    for (int j = 0; j < srcList.Count; j++)
                        copyList.Add(srcList[j]);
                    result[desc.Field.Name] = copyList;
                }
                else if (desc.IsStringIntDict && val is Dictionary<string, int> srcIntDict)
                {
                    result[desc.Field.Name] = new Dictionary<string, int>(srcIntDict, StringComparer.OrdinalIgnoreCase);
                }
                else if (desc.IsStringObjectDict && val is Dictionary<string, object> srcObjDict)
                {
                    result[desc.Field.Name] = new Dictionary<string, object>(srcObjDict, StringComparer.OrdinalIgnoreCase);
                }
                else
                {
                    result[desc.Field.Name] = val;
                }
            }
            return result;
        }

        public static List<SerializedDefinitionFieldEntry> ExportFallbackEntries(T source)
        {
            var entries = new List<SerializedDefinitionFieldEntry>();
            if (source == null)
                return entries;

            List<DefinitionFieldDescriptor> descriptors = DefinitionFieldSchemaCache<T>.Descriptors;
            for (int i = 0; i < descriptors.Count; i++)
            {
                DefinitionFieldDescriptor desc = descriptors[i];
                if (!desc.Attr.SaveFallback)
                    continue;

                object val = desc.Field.GetValue(source);
                if (val == null)
                    continue;

                string serialized;
                if (desc.IsEnum)
                    serialized = Convert.ToInt32(val).ToString(CultureInfo.InvariantCulture);
                else if (val is float f)
                    serialized = f.ToString("R", CultureInfo.InvariantCulture);
                else if (val is int n)
                    serialized = n.ToString(CultureInfo.InvariantCulture);
                else if (val is short sVal)
                    serialized = sVal.ToString(CultureInfo.InvariantCulture);
                else if (val is bool b)
                    serialized = b ? "1" : "0";
                else
                    serialized = val.ToString();

                entries.Add(new SerializedDefinitionFieldEntry { Key = desc.Field.Name, Value = serialized });
            }
            return entries;
        }

        public static void ApplyFallbackEntries(T target, List<SerializedDefinitionFieldEntry> entries)
        {
            if (target == null || entries == null || entries.Count == 0)
                return;

            var lookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] != null && !string.IsNullOrEmpty(entries[i].Key))
                    lookup[entries[i].Key] = entries[i].Value;
            }

            List<DefinitionFieldDescriptor> descriptors = DefinitionFieldSchemaCache<T>.Descriptors;
            for (int i = 0; i < descriptors.Count; i++)
            {
                DefinitionFieldDescriptor desc = descriptors[i];
                if (!desc.Attr.SaveFallback || !lookup.TryGetValue(desc.Field.Name, out string raw))
                    continue;
                if (desc.FieldType == typeof(string))
                    desc.Field.SetValue(target, raw);
                else if (desc.FieldType == typeof(int) && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n))
                    desc.Field.SetValue(target, n);
                else if (desc.FieldType == typeof(short) && short.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out short sVal))
                    desc.Field.SetValue(target, sVal);
                else if (desc.FieldType == typeof(float) && float.TryParse(raw, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out float f))
                    desc.Field.SetValue(target, f);
                else if (desc.FieldType == typeof(bool))
                    desc.Field.SetValue(target, raw == "1" || string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase));
                else if (desc.IsEnum && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int enumInt) && Enum.IsDefined(desc.FieldType, enumInt))
                    desc.Field.SetValue(target, Enum.ToObject(desc.FieldType, enumInt));
            }
        }
    }
}