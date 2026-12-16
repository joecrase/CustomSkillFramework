using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;

namespace CustomSkillFramework
{
    /// <summary>
    /// Handles dictionary export value cloning and save-game fallback serialization/deserialization
    /// for definition models annotated with <see cref="DefinitionFieldAttribute"/>.
    /// </summary>
    /// <typeparam name="T">
    /// The definition class type whose fields are described by <see cref="DefinitionFieldSchemaCache{T}"/>.
    /// </typeparam>
    /// <seealso cref="DefinitionFieldMapper{T}"/>
    internal static class DefinitionFallbackSerializer<T> where T : class, new()
    {
        /// <summary>
        /// Exports all non-delegate fields on <paramref name="source"/> into a case-insensitive
        /// <see cref="Dictionary{TKey, TValue}"/>, cloning collection instances so callers cannot mutate internal state.
        /// </summary>
        /// <param name="source">
        /// The definition instance to export. Returns <see langword="null"/> when <paramref name="source"/> is <see langword="null"/>.
        /// </param>
        /// <returns>
        /// A dictionary mapping field names to exported values, or <see langword="null"/> if <paramref name="source"/> is <see langword="null"/>.
        /// </returns>
        /// <seealso cref="ExportDescriptorValue"/>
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

                result[desc.Field.Name] = ExportDescriptorValue(source, desc);
            }
            return result;
        }

        /// <summary>
        /// Reads a single field or export-getter value from <paramref name="source"/> and applies
        /// string conversion or defensive collection cloning according to <paramref name="desc"/>.
        /// </summary>
        /// <param name="source">
        /// The definition instance being exported.
        /// </param>
        /// <param name="desc">
        /// The cached <see cref="DefinitionFieldDescriptor"/> describing the field's export behavior.
        /// </param>
        /// <returns>
        /// The exported field value or cloned collection instance.
        /// </returns>
        /// <seealso cref="ExportToDictionary"/>
        private static object ExportDescriptorValue(T source, DefinitionFieldDescriptor desc)
        {
            // Prefer custom ExportGetterProp when declared (e.g., computed properties on definition models)
            object val = desc.ExportGetterProp != null
                ? desc.ExportGetterProp.GetValue(source)
                : desc.Field.GetValue(source);

            if (desc.Attr.ExportAsString && val != null)
                return val.ToString();

            if (desc.IsGenericList && val is IList srcList)
            {
                var copyList = (IList)Activator.CreateInstance(desc.FieldType);
                for (int j = 0; j < srcList.Count; j++)
                    copyList.Add(srcList[j]);
                return copyList;
            }

            if (desc.IsStringIntDict && val is Dictionary<string, int> srcIntDict)
                return new Dictionary<string, int>(srcIntDict, StringComparer.OrdinalIgnoreCase);

            if (desc.IsStringObjectDict && val is Dictionary<string, object> srcObjDict)
                return new Dictionary<string, object>(srcObjDict, StringComparer.OrdinalIgnoreCase);

            return val;
        }

        /// <summary>
        /// Serializes all non-null fields marked with <see cref="DefinitionFieldAttribute.SaveFallback"/>
        /// on <paramref name="source"/> into invariant-culture string key-value entries for save persistence.
        /// </summary>
        /// <param name="source">
        /// The definition instance whose save-fallback fields should be serialized.
        /// </param>
        /// <returns>
        /// A list of <see cref="SerializedDefinitionFieldEntry"/> records (empty if <paramref name="source"/> is <see langword="null"/>).
        /// </returns>
        /// <seealso cref="FormatFallbackValue"/>
        /// <seealso cref="ApplyFallbackEntries"/>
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

                entries.Add(new SerializedDefinitionFieldEntry
                {
                    Key = desc.Field.Name,
                    Value = FormatFallbackValue(desc, val)
                });
            }
            return entries;
        }

        /// <summary>
        /// Formats a single non-null field value into an invariant-culture string representation
        /// suitable for save-data persistence.
        /// </summary>
        /// <param name="desc">
        /// The descriptor indicating whether the field is an enum or primitive type.
        /// </param>
        /// <param name="val">
        /// The non-null field value read from the source definition.
        /// </param>
        /// <returns>
        /// The invariant-culture serialized string representation of <paramref name="val"/>.
        /// </returns>
        /// <seealso cref="ExportFallbackEntries"/>
        private static string FormatFallbackValue(DefinitionFieldDescriptor desc, object val)
        {
            if (desc.IsEnum)
                return Convert.ToInt32(val).ToString(CultureInfo.InvariantCulture);
            if (val is float f)
                return f.ToString("R", CultureInfo.InvariantCulture);
            if (val is int n)
                return n.ToString(CultureInfo.InvariantCulture);
            if (val is short sVal)
                return sVal.ToString(CultureInfo.InvariantCulture);
            if (val is bool b)
                return b ? "1" : "0";

            return val.ToString();
        }

        /// <summary>
        /// Restores <see cref="DefinitionFieldAttribute.SaveFallback"/> field values onto
        /// <paramref name="target"/> from previously serialized <see cref="SerializedDefinitionFieldEntry"/> records.
        /// </summary>
        /// <param name="target">
        /// The definition instance to populate.
        /// </param>
        /// <param name="entries">
        /// The list of serialized fallback entries read from save data.
        /// </param>
        /// <seealso cref="ApplyFallbackValue"/>
        /// <seealso cref="ExportFallbackEntries"/>
        public static void ApplyFallbackEntries(T target, List<SerializedDefinitionFieldEntry> entries)
        {
            if (target == null || entries == null || entries.Count == 0)
                return;

            // Build a case-insensitive lookup table so field matching is O(1) per descriptor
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
                if (desc.Attr.SaveFallback && lookup.TryGetValue(desc.Field.Name, out string raw))
                    ApplyFallbackValue(target, desc, raw);
            }
        }

        /// <summary>
        /// Parses an invariant-culture serialized string <paramref name="raw"/> according to
        /// <paramref name="desc"/>'s field type and assigns it onto <paramref name="target"/> when valid.
        /// </summary>
        /// <param name="target">
        /// The definition instance whose field is being restored.
        /// </param>
        /// <param name="desc">
        /// The cached <see cref="DefinitionFieldDescriptor"/> for the target field.
        /// </param>
        /// <param name="raw">
        /// The serialized string value from save data.
        /// </param>
        /// <seealso cref="ApplyFallbackEntries"/>
        private static void ApplyFallbackValue(T target, DefinitionFieldDescriptor desc, string raw)
        {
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