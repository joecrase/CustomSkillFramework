using System;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Declarative test case for extreme creation bonus clamping <c>[1..100]</c> (Section 1D.3).
    /// </summary>
    internal struct CreationBonusClampCase
    {
        public string Label;
        public short Delta;
        public short ExpectedLevel;
    }

    /// <summary>
    /// Declarative test case for save reset hooks (<c>RestoreSaveData(null)</c> vs <c>NewSaveData()</c>, Section 1E.1–1E.2).
    /// </summary>
    internal struct SaveResetTestCase
    {
        public string TestId;
        public string Label;
        public bool UseNullRestore;
    }

    /// <summary>
    /// Declarative test case verifying an individual persisted facet after JSON round-trip (Section 1E.3–1E.5).
    /// </summary>
    internal struct SaveRoundTripVerificationCase
    {
        public string TestId;
        public string Label;
        public Func<DaggerfallUnityItem, bool> Predicate;
        public Func<DaggerfallUnityItem, string> DiagnosticBuilder;
    }

    /// <summary>
    /// Centralized data-driven test tables for Suite 01 (<see cref="Suite01_CreationAndSaveTests"/>).
    /// </summary>
    internal static class Suite01_CreationTables
    {
        internal static readonly CreationBonusClampCase[] BonusClampCases =
        {
            new CreationBonusClampCase { Label = "+500 upper clamp", Delta = 500, ExpectedLevel = 100 },
            new CreationBonusClampCase { Label = "-500 lower clamp", Delta = -500, ExpectedLevel = 1 }
        };

        internal static readonly SaveResetTestCase[] SaveResetCases =
        {
            new SaveResetTestCase { TestId = "1E.1", Label = "RestoreSaveData(null)", UseNullRestore = true },
            new SaveResetTestCase { TestId = "1E.2", Label = "NewSaveData()", UseNullRestore = false }
        };

        internal static readonly SaveRoundTripVerificationCase[] RoundTripCases =
        {
            new SaveRoundTripVerificationCase
            {
                TestId = "1E.3",
                Label = "Save JSON round-trip failed to preserve Tier=Primary, Level=37, Uses=12",
                Predicate = _ =>
                {
                    CustomSkillState s = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA];
                    return s.Tier == CustomSkillTier.Primary && s.Level == 37 && s.Uses == 12;
                },
                DiagnosticBuilder = _ =>
                {
                    CustomSkillState s = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA];
                    return $"tier={s.Tier}, lvl={s.Level}, uses={s.Uses}";
                }
            },
            new SaveRoundTripVerificationCase
            {
                TestId = "1E.4",
                Label = "Save JSON round-trip failed to preserve PlaceholderCareerSkills",
                Predicate = _ => CharacterCreationStaging.IsPlaceholderSkill(DFCareer.Skills.Etiquette),
                DiagnosticBuilder = _ => "PlaceholderCareerSkills (Etiquette) was lost during JSON round-trip"
            },
            new SaveRoundTripVerificationCase
            {
                TestId = "1E.5",
                Label = "Save JSON round-trip failed to preserve ItemEnchantments",
                Predicate = amulet => CustomSkillEnchantmentRegistry.GetEnchantmentsForItem(amulet).Count == 1,
                DiagnosticBuilder = amulet => $"enchCount={CustomSkillEnchantmentRegistry.GetEnchantmentsForItem(amulet).Count}/1"
            }
        };
    }
}
