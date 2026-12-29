using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CustomSkillFramework
{
    internal static class DefinitionFieldMapper<T> where T : class, new()
    {
        /// <summary>
        /// Populates or updates fields on <paramref name="target"/> from <paramref name="dict"/> using
        /// the cached <see cref="DefinitionFieldAttribute"/> schema for <typeparamref name="T"/>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Supports primary field names and <see cref="DefinitionFieldAttribute.AliasKeys"/>. When
        /// <paramref name="isPartialUpdate"/> is <see langword="true"/>, existing collections are
        /// cleared prior to repopulation and numeric fields enforce configured attribute bounds.
        /// </para>
        /// </remarks>
        /// <param name="target">
        /// The definition instance to populate or update.
        /// </param>
        /// <param name="dict">
        /// The incoming payload dictionary containing field keys and values.
        /// </param>
        /// <param name="isPartialUpdate">
        /// <see langword="true"/> when applying an incremental update to an existing definition;
        /// <see langword="false"/> when initializing a new definition.
        /// </param>
        /// <seealso cref="ApplyFieldFromDictionary"/>
        public static void ApplyFromDictionary(T target, Dictionary<string, object> dict, bool isPartialUpdate)
        {
            if (target == null || dict == null)
                return;

            List<DefinitionFieldDescriptor> descriptors = DefinitionFieldSchemaCache<T>.Descriptors;
            for (int i = 0; i < descriptors.Count; i++)
                ApplyFieldFromDictionary(target, descriptors[i], dict, isPartialUpdate);
        }

        /// <summary>
        /// Resolves whether a single field descriptor has a matching primary key or alias in
        /// <paramref name="dict"/> and dispatches to collection or scalar field application.
        /// </summary>
        /// <param name="target">The definition instance being updated.</param>
        /// <param name="desc">The cached field descriptor to apply.</param>
        /// <param name="dict">The source payload dictionary.</param>
        /// <param name="isPartialUpdate">Whether this operation is a partial update.</param>
        /// <seealso cref="TryApplyCollectionField"/>
        /// <seealso cref="ApplyScalarField"/>
        private static void ApplyFieldFromDictionary(
            T target,
            DefinitionFieldDescriptor desc,
            Dictionary<string, object> dict,
            bool isPartialUpdate)
        {
            string primaryKey = desc.Field.Name;
            string[] aliases = desc.Attr.AliasKeys;

            bool hasPrimary = dict.ContainsKey(primaryKey);
            string firstAlias = DefinitionCollectionHelpers.FindFirstPresentAlias(dict, aliases);
            if (!hasPrimary && firstAlias == null)
                return;

            if (TryApplyCollectionField(target, desc, dict, hasPrimary, firstAlias, isPartialUpdate))
                return;

            string activeKey = hasPrimary ? primaryKey : firstAlias;
            if (activeKey != null)
                ApplyScalarField(target, desc, dict, activeKey, isPartialUpdate);
        }

        /// <summary>
        /// Applies array, generic list, string-int dictionary, or string-object dictionary fields
        /// when <paramref name="desc"/> represents a collection type.
        /// </summary>
        /// <param name="target">The definition instance being updated.</param>
        /// <param name="desc">The cached field descriptor.</param>
        /// <param name="dict">The source payload dictionary.</param>
        /// <param name="hasPrimary"><see langword="true"/> if <paramref name="dict"/> contains the primary field name.</param>
        /// <param name="firstAlias">The first matching alias key present in <paramref name="dict"/>, or <see langword="null"/>.</param>
        /// <param name="isPartialUpdate">Whether existing list/dictionary entries should be cleared before populating.</param>
        /// <returns>
        /// <see langword="true"/> if <paramref name="desc"/> was handled as a collection field; otherwise, <see langword="false"/>.
        /// </returns>
        /// <seealso cref="PopulateListWithAliases"/>
        /// <seealso cref="PopulateIntDictWithAliases"/>
        private static bool TryApplyCollectionField(
            T target,
            DefinitionFieldDescriptor desc,
            Dictionary<string, object> dict,
            bool hasPrimary,
            string firstAlias,
            bool isPartialUpdate)
        {
            string primaryKey = desc.Field.Name;

            if (desc.IsArray)
            {
                string arrayKey = hasPrimary ? primaryKey : firstAlias;
                if (arrayKey != null)
                    desc.Field.SetValue(target, DefinitionCollectionHelpers.BuildArrayFromDictionary(dict, arrayKey, desc.ArrayElementType));
                return true;
            }

            if (desc.IsGenericList)
            {
                PopulateListWithAliases(target, desc, dict, hasPrimary, isPartialUpdate);
                return true;
            }

            if (desc.IsStringIntDict)
            {
                PopulateIntDictWithAliases(target, desc, dict, hasPrimary, isPartialUpdate);
                return true;
            }

            if (desc.IsStringFloatDict)
            {
                PopulateFloatDictWithAliases(target, desc, dict, hasPrimary, isPartialUpdate);
                return true;
            }

            if (desc.IsStringObjectDict)
            {
                if (desc.Field.GetValue(target) is Dictionary<string, object> objDict &&
                    hasPrimary && dict[primaryKey] is Dictionary<string, object> srcProps)
                {
                    foreach (var kvp in srcProps)
                        objDict[kvp.Key] = kvp.Value;
                }
                return true;
            }

            return false;
        }

        /// <summary>
        /// Clears (on partial updates) and populates a <see cref="IList"/> field from the primary key
        /// and any configured alias keys present in <paramref name="dict"/>.
        /// </summary>
        /// <param name="target">The definition instance being updated.</param>
        /// <param name="desc">The generic list field descriptor.</param>
        /// <param name="dict">The source payload dictionary.</param>
        /// <param name="hasPrimary"><see langword="true"/> if the primary field key exists in <paramref name="dict"/>.</param>
        /// <param name="isPartialUpdate">Whether to clear existing elements before populating.</param>
        private static void PopulateListWithAliases(
            T target,
            DefinitionFieldDescriptor desc,
            Dictionary<string, object> dict,
            bool hasPrimary,
            bool isPartialUpdate)
        {
            if (!(desc.Field.GetValue(target) is IList listObj))
                return;

            if (isPartialUpdate)
                listObj.Clear();
            if (hasPrimary)
                DefinitionCollectionHelpers.PopulateList(dict, desc.Field.Name, listObj, desc.ListElementType);

            string[] aliases = desc.Attr.AliasKeys;
            if (aliases == null)
                return;

            for (int a = 0; a < aliases.Length; a++)
            {
                if (dict.ContainsKey(aliases[a]))
                    DefinitionCollectionHelpers.PopulateList(dict, aliases[a], listObj, desc.ListElementType);
            }
        }

        /// <summary>
        /// Clears (on partial updates) and populates a <see cref="Dictionary{TKey, TValue}"/> (<c>string</c> to <c>int</c>)
        /// field from the primary key and any configured alias keys present in <paramref name="dict"/>.
        /// </summary>
        /// <param name="target">The definition instance being updated.</param>
        /// <param name="desc">The string-int dictionary field descriptor.</param>
        /// <param name="dict">The source payload dictionary.</param>
        /// <param name="hasPrimary"><see langword="true"/> if the primary field key exists in <paramref name="dict"/>.</param>
        /// <param name="isPartialUpdate">Whether to clear existing entries before populating.</param>
        private static void PopulateIntDictWithAliases(
            T target,
            DefinitionFieldDescriptor desc,
            Dictionary<string, object> dict,
            bool hasPrimary,
            bool isPartialUpdate)
        {
            if (!(desc.Field.GetValue(target) is Dictionary<string, int> intDict))
                return;

            if (isPartialUpdate)
                intDict.Clear();
            if (hasPrimary)
                DefinitionCollectionHelpers.PopulateIntDict(dict, desc.Field.Name, intDict);

            string[] aliases = desc.Attr.AliasKeys;
            if (aliases == null)
                return;

            for (int a = 0; a < aliases.Length; a++)
            {
                if (dict.ContainsKey(aliases[a]))
                    DefinitionCollectionHelpers.PopulateIntDict(dict, aliases[a], intDict);
            }
        }

        /// <summary>
        /// Clears (on partial updates) and populates a <see cref="Dictionary{TKey, TValue}"/> (<c>string</c> to <c>float</c>)
        /// field from the primary key and any configured alias keys present in <paramref name="dict"/>.
        /// </summary>
        /// <param name="target">The definition instance being updated.</param>
        /// <param name="desc">The string-float dictionary field descriptor.</param>
        /// <param name="dict">The source payload dictionary.</param>
        /// <param name="hasPrimary"><see langword="true"/> if the primary field key exists in <paramref name="dict"/>.</param>
        /// <param name="isPartialUpdate">Whether to clear existing entries before populating.</param>
        private static void PopulateFloatDictWithAliases(
            T target,
            DefinitionFieldDescriptor desc,
            Dictionary<string, object> dict,
            bool hasPrimary,
            bool isPartialUpdate)
        {
            if (!(desc.Field.GetValue(target) is Dictionary<string, float> floatDict))
                return;

            if (isPartialUpdate)
                floatDict.Clear();
            if (hasPrimary)
                DefinitionCollectionHelpers.PopulateFloatDict(dict, desc.Field.Name, floatDict);

            string[] aliases = desc.Attr.AliasKeys;
            if (aliases == null)
                return;

            for (int a = 0; a < aliases.Length; a++)
            {
                if (dict.ContainsKey(aliases[a]))
                    DefinitionCollectionHelpers.PopulateFloatDict(dict, aliases[a], floatDict);
            }
        }

        /// <summary>
        /// Applies a non-collection field (delegate, string, numeric, boolean, or enum) from
        /// <paramref name="dict"/> at <paramref name="activeKey"/> and updates any linked
        /// <see cref="DefinitionFieldDescriptor.ExplicitFlagField"/>.
        /// </summary>
        /// <param name="target">The definition instance being updated.</param>
        /// <param name="desc">The cached field descriptor.</param>
        /// <param name="dict">The source payload dictionary.</param>
        /// <param name="activeKey">The resolved primary or alias key present in <paramref name="dict"/>.</param>
        /// <param name="isPartialUpdate">Whether partial-update clamping and string preservation apply.</param>
        /// <seealso cref="ApplyNumericField"/>
        private static void ApplyScalarField(
            T target,
            DefinitionFieldDescriptor desc,
            Dictionary<string, object> dict,
            string activeKey,
            bool isPartialUpdate)
        {
            object rawVal = dict[activeKey];
            // Record whether the caller explicitly supplied a non-null override value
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
            else
            {
                ApplyNumericField(target, desc, dict, activeKey, isPartialUpdate);
            }
        }
        /// <summary>
        /// Dispatches numeric field parsing and clamping for <see cref="int"/>, <see cref="short"/>,
        /// and <see cref="float"/> fields on <paramref name="target"/>.
        /// </summary>
        /// <param name="target">The definition instance being updated.</param>
        /// <param name="desc">The numeric field descriptor.</param>
        /// <param name="dict">The source payload dictionary.</param>
        /// <param name="activeKey">The resolved dictionary key.</param>
        /// <param name="isPartialUpdate">Whether configured min/max attribute bounds are enforced.</param>
        /// <seealso cref="ApplyIntField"/>
        /// <seealso cref="ApplyShortField"/>
        /// <seealso cref="ApplyFloatField"/>
        private static void ApplyNumericField(
            T target,
            DefinitionFieldDescriptor desc,
            Dictionary<string, object> dict,
            string activeKey,
            bool isPartialUpdate)
        {
            if (desc.FieldType == typeof(int))
                ApplyIntField(target, desc, dict, activeKey, isPartialUpdate);
            else if (desc.FieldType == typeof(short))
                ApplyShortField(target, desc, dict, activeKey, isPartialUpdate);
            else if (desc.FieldType == typeof(float))
                ApplyFloatField(target, desc, dict, activeKey, isPartialUpdate);
        }

        /// <summary>
        /// Parses and sets an <see cref="int"/> field on <paramref name="target"/>, clamping to
        /// <see cref="DefinitionFieldAttribute.MinInt"/> and <see cref="DefinitionFieldAttribute.MaxInt"/>
        /// during partial updates.
        /// </summary>
        /// <param name="target">The definition instance being updated.</param>
        /// <param name="desc">The cached <see cref="int"/> field descriptor.</param>
        /// <param name="dict">The source payload dictionary.</param>
        /// <param name="activeKey">The resolved dictionary key.</param>
        /// <param name="isPartialUpdate">Whether configured integer bounds are enforced.</param>
        /// <seealso cref="ApplyNumericField"/>
        private static void ApplyIntField(
            T target,
            DefinitionFieldDescriptor desc,
            Dictionary<string, object> dict,
            string activeKey,
            bool isPartialUpdate)
        {
            int current = (int)desc.Field.GetValue(target);
            int val = ModPayloadMapper.GetInt(dict, activeKey, current);

            // Enforce attribute bounds only on partial updates so initial registrations preserve explicit values
            if (isPartialUpdate && (desc.Attr.MinInt != int.MinValue || desc.Attr.MaxInt != int.MaxValue))
                val = Mathf.Clamp(val, desc.Attr.MinInt, desc.Attr.MaxInt);

            desc.Field.SetValue(target, val);
        }

        /// <summary>
        /// Parses and sets a <see cref="short"/> field on <paramref name="target"/>, clamping to
        /// <see cref="DefinitionFieldAttribute.MinInt"/> and <see cref="DefinitionFieldAttribute.MaxInt"/>
        /// during partial updates.
        /// </summary>
        /// <param name="target">The definition instance being updated.</param>
        /// <param name="desc">The cached <see cref="short"/> field descriptor.</param>
        /// <param name="dict">The source payload dictionary.</param>
        /// <param name="activeKey">The resolved dictionary key.</param>
        /// <param name="isPartialUpdate">Whether configured integer bounds are enforced.</param>
        /// <seealso cref="ApplyNumericField"/>
        private static void ApplyShortField(
            T target,
            DefinitionFieldDescriptor desc,
            Dictionary<string, object> dict,
            string activeKey,
            bool isPartialUpdate)
        {
            short current = (short)desc.Field.GetValue(target);
            short val = ModPayloadMapper.GetShort(dict, activeKey, current);

            if (isPartialUpdate && (desc.Attr.MinInt != int.MinValue || desc.Attr.MaxInt != int.MaxValue))
                val = (short)Mathf.Clamp(val, desc.Attr.MinInt, desc.Attr.MaxInt);

            desc.Field.SetValue(target, val);
        }

        /// <summary>
        /// Parses and sets a <see cref="float"/> field on <paramref name="target"/>, clamping to
        /// <see cref="DefinitionFieldAttribute.MinFloat"/> and <see cref="DefinitionFieldAttribute.MaxFloat"/>
        /// when non-NaN bounds are configured on partial updates.
        /// </summary>
        /// <param name="target">The definition instance being updated.</param>
        /// <param name="desc">The cached <see cref="float"/> field descriptor.</param>
        /// <param name="dict">The source payload dictionary.</param>
        /// <param name="activeKey">The resolved dictionary key.</param>
        /// <param name="isPartialUpdate">Whether configured floating-point bounds are enforced.</param>
        /// <seealso cref="ApplyNumericField"/>
        private static void ApplyFloatField(
            T target,
            DefinitionFieldDescriptor desc,
            Dictionary<string, object> dict,
            string activeKey,
            bool isPartialUpdate)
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

        /// <summary>
        /// Exports all non-delegate fields on <paramref name="source"/> into a case-insensitive
        /// <see cref="Dictionary{TKey, TValue}"/> via <see cref="DefinitionFallbackSerializer{T}.ExportToDictionary"/>.
        /// </summary>
        /// <param name="source">The definition instance to export.</param>
        /// <returns>
        /// A dictionary mapping field names to exported values, or <see langword="null"/> if <paramref name="source"/> is <see langword="null"/>.
        /// </returns>
        /// <seealso cref="DefinitionFallbackSerializer{T}.ExportToDictionary"/>
        public static Dictionary<string, object> ExportToDictionary(T source)
        {
            return DefinitionFallbackSerializer<T>.ExportToDictionary(source);
        }

        /// <summary>
        /// Serializes all <see cref="DefinitionFieldAttribute.SaveFallback"/> fields on <paramref name="source"/>
        /// into invariant-culture string entries via <see cref="DefinitionFallbackSerializer{T}.ExportFallbackEntries"/>.
        /// </summary>
        /// <param name="source">The definition instance whose fallback fields should be exported.</param>
        /// <returns>A list of serialized fallback field entries.</returns>
        /// <seealso cref="DefinitionFallbackSerializer{T}.ExportFallbackEntries"/>
        public static List<SerializedDefinitionFieldEntry> ExportFallbackEntries(T source)
        {
            return DefinitionFallbackSerializer<T>.ExportFallbackEntries(source);
        }

        /// <summary>
        /// Restores <see cref="DefinitionFieldAttribute.SaveFallback"/> fields onto <paramref name="target"/>
        /// from serialized entries via <see cref="DefinitionFallbackSerializer{T}.ApplyFallbackEntries"/>.
        /// </summary>
        /// <param name="target">The definition instance to populate.</param>
        /// <param name="entries">The serialized fallback entries loaded from save data.</param>
        /// <seealso cref="DefinitionFallbackSerializer{T}.ApplyFallbackEntries"/>
        public static void ApplyFallbackEntries(T target, List<SerializedDefinitionFieldEntry> entries)
        {
            DefinitionFallbackSerializer<T>.ApplyFallbackEntries(target, entries);
        }

    }
}