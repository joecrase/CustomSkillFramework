using System;
using System.Collections.Generic;
using System.Reflection;

namespace CustomSkillFramework
{
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = true)]
    internal sealed class DefinitionFieldAttribute : Attribute
    {
        public string[] AliasKeys { get; set; }
        public string ExplicitFlagField { get; set; }
        public bool SaveFallback { get; set; }
        public bool ExportAsString { get; set; }
        public string ExportGetterName { get; set; }
        public bool RequireNonEmptyString { get; set; }

        public float MinFloat { get; set; } = float.NaN;
        public float MaxFloat { get; set; } = float.NaN;
        public int MinInt { get; set; } = int.MinValue;
        public int MaxInt { get; set; } = int.MaxValue;
    }

    [Serializable]
    public class SerializedDefinitionFieldEntry
    {
        public string Key;
        public string Value;
    }

    internal sealed class DefinitionFieldDescriptor
    {
        public FieldInfo Field;
        public DefinitionFieldAttribute Attr;
        public FieldInfo ExplicitFlagField;
        public PropertyInfo ExportGetterProp;
        public Type FieldType;
        public bool IsEnum;
        public bool IsArray;
        public Type ArrayElementType;
        public bool IsGenericList;
        public Type ListElementType;
        public bool IsStringIntDict;
        public bool IsStringFloatDict;
        public bool IsStringObjectDict;
        public bool IsDelegate;
    }

    internal static class DefinitionFieldSchemaCache<T> where T : class
    {
        public static readonly List<DefinitionFieldDescriptor> Descriptors = BuildDescriptors();

        private static List<DefinitionFieldDescriptor> BuildDescriptors()
        {
            var list = new List<DefinitionFieldDescriptor>();
            Type targetType = typeof(T);
            FieldInfo[] fields = targetType.GetFields(BindingFlags.Instance | BindingFlags.Public);

            for (int i = 0; i < fields.Length; i++)
            {
                DefinitionFieldDescriptor desc = BuildDescriptorForField(targetType, fields[i]);
                if (desc != null)
                    list.Add(desc);
            }
            return list;
        }

        private static DefinitionFieldDescriptor BuildDescriptorForField(Type targetType, FieldInfo field)
        {
            var attr = field.GetCustomAttribute<DefinitionFieldAttribute>();
            if (attr == null)
                return null;

            var desc = new DefinitionFieldDescriptor
            {
                Field = field,
                Attr = attr,
                FieldType = field.FieldType,
                IsEnum = field.FieldType.IsEnum,
                IsArray = field.FieldType.IsArray,
                ArrayElementType = field.FieldType.IsArray ? field.FieldType.GetElementType() : null,
                IsDelegate = typeof(Delegate).IsAssignableFrom(field.FieldType)
            };

            if (!string.IsNullOrEmpty(attr.ExplicitFlagField))
                desc.ExplicitFlagField = targetType.GetField(attr.ExplicitFlagField, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            if (!string.IsNullOrEmpty(attr.ExportGetterName))
                desc.ExportGetterProp = targetType.GetProperty(attr.ExportGetterName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            if (field.FieldType.IsGenericType)
                PopulateGenericCollectionFlags(desc, field.FieldType);

            return desc;
        }

        private static void PopulateGenericCollectionFlags(DefinitionFieldDescriptor desc, Type fieldType)
        {
            Type genDef = fieldType.GetGenericTypeDefinition();
            Type[] genArgs = fieldType.GetGenericArguments();
            if (genDef == typeof(List<>) && genArgs.Length == 1)
            {
                desc.IsGenericList = true;
                desc.ListElementType = genArgs[0];
            }
            else if (genDef == typeof(Dictionary<,>) && genArgs.Length == 2 && genArgs[0] == typeof(string))
            {
                desc.IsStringIntDict = genArgs[1] == typeof(int);
                desc.IsStringFloatDict = genArgs[1] == typeof(float);
                desc.IsStringObjectDict = genArgs[1] == typeof(object);
            }
        }
    }
}
