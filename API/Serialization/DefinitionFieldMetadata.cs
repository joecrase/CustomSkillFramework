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
                FieldInfo field = fields[i];
                var attr = field.GetCustomAttribute<DefinitionFieldAttribute>();
                if (attr == null)
                    continue;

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
                {
                    Type genDef = field.FieldType.GetGenericTypeDefinition();
                    Type[] genArgs = field.FieldType.GetGenericArguments();
                    if (genDef == typeof(List<>) && genArgs.Length == 1)
                    {
                        desc.IsGenericList = true;
                        desc.ListElementType = genArgs[0];
                    }
                    else if (genDef == typeof(Dictionary<,>) && genArgs.Length == 2 && genArgs[0] == typeof(string))
                    {
                        if (genArgs[1] == typeof(int))
                            desc.IsStringIntDict = true;
                        else if (genArgs[1] == typeof(object))
                            desc.IsStringObjectDict = true;
                    }
                }

                list.Add(desc);
            }
            return list;
        }
    }
}
