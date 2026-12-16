using System;
using System.Collections.Generic;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    /// <summary>
    /// Declarative test case for <see cref="ModCompatHelper.FindEnabledMod"/> (Section 9A.1).
    /// </summary>
    internal struct ModLookupTestCase
    {
        public string Label;
        public string Guid;
        public string[] Names;
        public bool ExpectFound;
    }

    /// <summary>
    /// Declarative test case for <see cref="ModCompatHelper.FindLoadedType"/> (Section 9A.3).
    /// </summary>
    internal struct TypeLookupTestCase
    {
        public string Label;
        public string TypeName;
        public bool ExpectFound;
    }

    /// <summary>
    /// Declarative step for Penwick Papers governing-stat practice tally scaling (Section 9B.3).
    /// </summary>
    internal struct PenwickStatSampleCase
    {
        public string Label;
        public int StatValue;
    }

    /// <summary>
    /// Declarative test case for Skill Books Basic/Advanced creation and FNV-1a resolution (Section 9F.3).
    /// </summary>
    internal struct SkillBookRoundTripCase
    {
        public string Label;
        public bool IsAdvanced;
    }

    /// <summary>
    /// Declarative test case for <see cref="CustomMaterialUccShopCompat.PopulateUccShopShelf"/> queries (Section 9G.1–9G.2).
    /// </summary>
    internal struct UccShopShelfQueryCase
    {
        public string TestId;
        public string Label;
        public string[] QueryTokens;
        public bool RequireStrictArmorOnly;
    }

    /// <summary>
    /// Centralized data-driven test tables for Suite 09 (<see cref="Suite09_ModHelperAndPenwickTests"/>
    /// and <see cref="Suite09_BooksAndShopCompatTests"/>).
    /// </summary>
    internal static class Suite09_CompatTables
    {
        internal static ModLookupTestCase[] BuildModLookupCases()
        {
            return new[]
            {
                new ModLookupTestCase { Label = "missing", Guid = "00000000-0000-0000-0000-000000000000", Names = new[] { "CSF.NonExistentModTitle", "", null }, ExpectFound = false },
                new ModLookupTestCase { Label = "exactTitle", Guid = null, Names = new[] { CustomSkillFrameworkMod.ModTitle }, ExpectFound = true },
                new ModLookupTestCase { Label = "substringTitle", Guid = null, Names = new[] { "SkillFramework" }, ExpectFound = true }
            };
        }

        internal static readonly TypeLookupTestCase[] TypeLookupCases =
        {
            new TypeLookupTestCase { Label = "null", TypeName = null, ExpectFound = false },
            new TypeLookupTestCase { Label = "whitespace", TypeName = "   ", ExpectFound = false },
            new TypeLookupTestCase { Label = "fakeNamespace", TypeName = "CSF.NonExistentNamespace.FakeType", ExpectFound = false },
            new TypeLookupTestCase { Label = "validRegistry", TypeName = "CustomSkillFramework.CustomSkillRegistry", ExpectFound = true }
        };

        internal static readonly PenwickStatSampleCase[] PenwickStatSamples =
        {
            new PenwickStatSampleCase { Label = "Stat100", StatValue = 100 },
            new PenwickStatSampleCase { Label = "Stat50", StatValue = 50 },
            new PenwickStatSampleCase { Label = "Stat10", StatValue = 10 }
        };

        internal static readonly SkillBookRoundTripCase[] SkillBookRoundTripCases =
        {
            new SkillBookRoundTripCase { Label = "Basic", IsAdvanced = false },
            new SkillBookRoundTripCase { Label = "Advanced", IsAdvanced = true }
        };

        internal static UccShopShelfQueryCase[] BuildUccShopQueryCases()
        {
            return new[]
            {
                new UccShopShelfQueryCase
                {
                    TestId = "9G.1",
                    Label = "targeted 'armor UccGlass'",
                    QueryTokens = new[] { "armor", CustomSkillTestConstants.UCC_GLASS_NAME },
                    RequireStrictArmorOnly = true
                },
                new UccShopShelfQueryCase
                {
                    TestId = "9G.2",
                    Label = "shorthand 'UccGlass'",
                    QueryTokens = new[] { CustomSkillTestConstants.UCC_GLASS_NAME },
                    RequireStrictArmorOnly = false
                }
            };
        }
    }
}
