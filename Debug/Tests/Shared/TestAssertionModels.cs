using System;
using System.Collections.Generic;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Declarative expectation for a single mapped property or field on a definition object,
    /// evaluated via <see cref="SchemaAssertionHelper.CollectMismatches"/> so schema tests stay
    /// flat, low-complexity (<c>S3776</c>), and easily expandable as new fields are added.
    /// </summary>
    internal struct SchemaFieldExpectation
    {
        public string FieldName;
        public Func<object> ActualGetter;
        public object ExpectedValue;
        public bool IsFloatApprox;

        public SchemaFieldExpectation(string fieldName, Func<object> actualGetter, object expectedValue, bool isFloatApprox = false)
        {
            FieldName = fieldName;
            ActualGetter = actualGetter;
            ExpectedValue = expectedValue;
            IsFloatApprox = isFloatApprox;
        }
    }

    /// <summary>
    /// Declarative test case for <see cref="DefinitionCollectionHelpers.ParseEnumUntyped"/>
    /// across string names, integer values, out-of-range numbers, and fallback defaults.
    /// </summary>
    internal struct EnumParseTestCase
    {
        public string Label;
        public object Input;
        public Type EnumType;
        public object DefaultValue;
        public object ExpectedValue;

        public EnumParseTestCase(string label, object input, Type enumType, object defaultValue, object expectedValue)
        {
            Label = label;
            Input = input;
            EnumType = enumType;
            DefaultValue = defaultValue;
            ExpectedValue = expectedValue;
        }
    }

    /// <summary>
    /// Declarative test case for <see cref="DefinitionCollectionHelpers.FindFirstPresentAlias"/>.
    /// </summary>
    internal struct AliasLookupTestCase
    {
        public string Label;
        public Dictionary<string, object> SourceDict;
        public string[] Aliases;
        public string ExpectedKey;

        public AliasLookupTestCase(string label, Dictionary<string, object> sourceDict, string[] aliases, string expectedKey)
        {
            Label = label;
            SourceDict = sourceDict;
            Aliases = aliases;
            ExpectedKey = expectedKey;
        }
    }

    /// <summary>
    /// Declarative test case for <see cref="DefinitionCollectionHelpers.PopulateList"/>.
    /// </summary>
    internal struct ListPopulateTestCase
    {
        public string Label;
        public string Key;
        public Type ElementType;
        public object[] ExpectedItems;

        public ListPopulateTestCase(string label, string key, Type elementType, object[] expectedItems)
        {
            Label = label;
            Key = key;
            ElementType = elementType;
            ExpectedItems = expectedItems;
        }
    }

    /// <summary>
    /// Declarative test case for <see cref="DefinitionCollectionHelpers.BuildArrayFromDictionary"/>.
    /// </summary>
    internal struct ArrayBuildTestCase
    {
        public string Label;
        public string Key;
        public Type ElementType;
        public bool ExpectNull;
        public int ExpectedLength;
        public int CheckIndex;
        public object ExpectedAtIndex;

        public ArrayBuildTestCase(string label, string key, Type elementType, bool expectNull, int expectedLength = 0, int checkIndex = -1, object expectedAtIndex = null)
        {
            Label = label;
            Key = key;
            ElementType = elementType;
            ExpectNull = expectNull;
            ExpectedLength = expectedLength;
            CheckIndex = checkIndex;
            ExpectedAtIndex = expectedAtIndex;
        }
    }

    /// <summary>
    /// Shared evaluator helpers for declarative schema, enum, alias, and collection test tables across all suites.
    /// </summary>
    internal static class SchemaAssertionHelper
    {
        /// <summary>
        /// Evaluates every <see cref="SchemaFieldExpectation"/> in <paramref name="expectations"/>
        /// and appends formatted <c>FieldName=Actual/Expected</c> entries to <paramref name="failuresOut"/>.
        /// </summary>
        internal static void CollectMismatches(SchemaFieldExpectation[] expectations, List<string> failuresOut)
        {
            for (int i = 0; i != expectations.Length; i++)
            {
                SchemaFieldExpectation exp = expectations[i];
                object actual = exp.ActualGetter != null ? exp.ActualGetter() : null;
                bool matched = exp.IsFloatApprox && actual is float af && exp.ExpectedValue is float ef
                    ? Mathf.Approximately(af, ef)
                    : Equals(actual, exp.ExpectedValue);
                if (!matched)
                    failuresOut.Add($"{exp.FieldName}={actual ?? "null"}/{exp.ExpectedValue ?? "null"}");
            }
        }

        internal static void CollectListMismatches(Dictionary<string, object> payload, ListPopulateTestCase[] cases, List<string> failuresOut)
        {
            for (int i = 0; i != cases.Length; i++)
            {
                ListPopulateTestCase c = cases[i];
                var list = (System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(c.ElementType));
                DefinitionCollectionHelpers.PopulateList(payload, c.Key, list, c.ElementType);
                if (list.Count != c.ExpectedItems.Length)
                {
                    failuresOut.Add($"{c.Label}:count={list.Count}/{c.ExpectedItems.Length}");
                    continue;
                }
                for (int j = 0; j != c.ExpectedItems.Length; j++)
                {
                    if (!Equals(list[j], c.ExpectedItems[j]))
                        failuresOut.Add($"{c.Label}[{j}]={list[j]}/{c.ExpectedItems[j]}");
                }
            }
        }

        internal static void CollectArrayMismatches(Dictionary<string, object> payload, ArrayBuildTestCase[] cases, List<string> failuresOut)
        {
            for (int i = 0; i != cases.Length; i++)
            {
                ArrayBuildTestCase c = cases[i];
                Array arr = DefinitionCollectionHelpers.BuildArrayFromDictionary(payload, c.Key, c.ElementType);
                if (c.ExpectNull)
                {
                    if (arr != null) failuresOut.Add($"{c.Label}:expectedNull");
                    continue;
                }
                if (arr == null || arr.Length != c.ExpectedLength)
                    failuresOut.Add($"{c.Label}:len={arr?.Length ?? -1}/{c.ExpectedLength}");
                else if (c.CheckIndex >= 0 && !Equals(arr.GetValue(c.CheckIndex), c.ExpectedAtIndex))
                    failuresOut.Add($"{c.Label}[{c.CheckIndex}]={arr.GetValue(c.CheckIndex)}/{c.ExpectedAtIndex}");
            }
        }
    }
}
