using System.Collections.Generic;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Declarative test case for invalid enchantment and query rejection guards (Section 7A.1).
    /// </summary>
    internal struct InvalidEnchantGuardCase
    {
        public string Label;
        public bool IsQuery;
        public object Payload;
    }

    /// <summary>
    /// Declarative test case for <c>CreateCustomSkillMagicItem</c> payload overloads (Section 7B.3).
    /// </summary>
    internal struct MagicItemOverloadCase
    {
        public string Label;
        public object Payload;
        public bool ExpectNonNull;
        public string ExpectedSkillId;
        public int ExpectedAmount;
    }

    /// <summary>
    /// Declarative test case for <see cref="CustomSkillBookService.GetSkillCapForTier"/> (Section 7C.2).
    /// </summary>
    internal struct BookTierCapCase
    {
        public CustomSkillTier Tier;
        public int ExpectedCap;
    }

    /// <summary>
    /// Declarative step for Advanced and Basic skill book study, wear, and shattering (Section 7C.4–7C.5).
    /// </summary>
    internal struct BookReadingStepCase
    {
        public string Label;
        public bool IsAdvanced;
        public short SkillLevel;
        public int StartCondition;
        public int ExpectedEndCondition;
        public uint ExpectedMinutesDelta;
        public bool ExpectUsesGained;
    }

    /// <summary>
    /// Centralized data-driven test tables for Suite 07 (<see cref="Suite07_EnchantmentApiAndEquipSyncTests"/>,
    /// <see cref="Suite07_LootHookAndProbabilityTests"/>, and <see cref="Suite07_SkillBookServiceAndReadingTests"/>).
    /// </summary>
    internal static class Suite07_EnchantmentAndBookTables
    {
        internal static InvalidEnchantGuardCase[] BuildInvalidEnchantCases(DaggerfallUnityItem ring)
        {
            return new[]
            {
                new InvalidEnchantGuardCase { Label = "null EnchantItem", IsQuery = false, Payload = null },
                new InvalidEnchantGuardCase
                {
                    Label = "Amount=0 EnchantItem", IsQuery = false,
                    Payload = new Dictionary<string, object> { { ModPayloadKeys.ITEM, ring }, { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA }, { ModPayloadKeys.AMOUNT, 0 } }
                },
                new InvalidEnchantGuardCase
                {
                    Label = "unregistered SkillId EnchantItem", IsQuery = false,
                    Payload = new Dictionary<string, object> { { ModPayloadKeys.ITEM, ring }, { SkillDefinitionKeys.SKILL_ID, CustomSkillTestConstants.UNREGISTERED_ENCHANT_SKILL }, { ModPayloadKeys.AMOUNT, 10 } }
                },
                new InvalidEnchantGuardCase { Label = "invalid GetItemEnchantments query", IsQuery = true, Payload = "InvalidPayload" }
            };
        }

        internal static MagicItemOverloadCase[] BuildMagicItemOverloadCases()
        {
            return new[]
            {
                new MagicItemOverloadCase
                {
                    Label = "explicit Dictionary",
                    Payload = new Dictionary<string, object> { { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillB }, { ModPayloadKeys.AMOUNT, 18 } },
                    ExpectNonNull = true, ExpectedSkillId = CustomSkillTestHarness.TestSkillB, ExpectedAmount = 18
                },
                new MagicItemOverloadCase
                {
                    Label = "string SkillId",
                    Payload = CustomSkillTestHarness.TestSkillA,
                    ExpectNonNull = true, ExpectedSkillId = CustomSkillTestHarness.TestSkillA, ExpectedAmount = CustomSkillLootHook.DefaultLootFortifyAmount
                },
                new MagicItemOverloadCase
                {
                    Label = "null random eligible",
                    Payload = null,
                    ExpectNonNull = true, ExpectedSkillId = null, ExpectedAmount = 0
                },
                new MagicItemOverloadCase
                {
                    Label = "unknown SkillId returns null",
                    Payload = CustomSkillTestConstants.NON_EXISTENT_SKILL,
                    ExpectNonNull = false
                }
            };
        }

        internal static readonly BookTierCapCase[] BookTierCapCases =
        {
            new BookTierCapCase { Tier = CustomSkillTier.Primary, ExpectedCap = 70 },
            new BookTierCapCase { Tier = CustomSkillTier.Major, ExpectedCap = 60 },
            new BookTierCapCase { Tier = CustomSkillTier.Minor, ExpectedCap = 50 },
            new BookTierCapCase { Tier = CustomSkillTier.Miscellaneous, ExpectedCap = 40 }
        };

        internal static readonly BookReadingStepCase[] BookReadingSteps =
        {
            new BookReadingStepCase { Label = "Adv below minReq (15 < 40)", IsAdvanced = true, SkillLevel = 15, StartCondition = 2, ExpectedEndCondition = 2, ExpectedMinutesDelta = 0, ExpectUsesGained = false },
            new BookReadingStepCase { Label = "Adv eligible study (45 <= 60)", IsAdvanced = true, SkillLevel = 45, StartCondition = 2, ExpectedEndCondition = 1, ExpectedMinutesDelta = 60, ExpectUsesGained = true },
            new BookReadingStepCase { Label = "Adv above cap shatters (70 > 60)", IsAdvanced = true, SkillLevel = 70, StartCondition = 1, ExpectedEndCondition = 0, ExpectedMinutesDelta = 60, ExpectUsesGained = false },
            new BookReadingStepCase { Label = "Basic eligible study (15 <= 40)", IsAdvanced = false, SkillLevel = 15, StartCondition = 2, ExpectedEndCondition = 1, ExpectedMinutesDelta = 60, ExpectUsesGained = true },
            new BookReadingStepCase { Label = "Basic above cap shatters (41 > 40)", IsAdvanced = false, SkillLevel = 41, StartCondition = 1, ExpectedEndCondition = 0, ExpectedMinutesDelta = 60, ExpectUsesGained = false }
        };
    }
}
