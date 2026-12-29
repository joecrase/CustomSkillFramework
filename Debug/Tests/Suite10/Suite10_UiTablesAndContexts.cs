using System;
using System.Collections.Generic;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Declarative test case for Character Sheet skill tier popup buttons (Section 10A.2).
    /// </summary>
    internal struct CharacterSheetTierTabCase
    {
        public string TierName;
        public float ButtonY;
        public string RequiredSkillDisplayName;
    }

    /// <summary>
    /// Declarative test case for Guild Training picker selection clicks (Section 10B.2–10B.5).
    /// </summary>
    internal struct GuildTrainingClickCase
    {
        public string TestId;
        public string Label;
        public string SkillDisplayName;
        public string SkillId;
        public short StagedLevel;
        public int StagedGold;
        public bool ExpectLockedPopup;
        public bool ExpectTrainingGain;
    }

    /// <summary>
    /// Declarative test case for Custom Class Creation 12-slot layout masks (Section 10E.2–10F.1).
    /// </summary>
    internal struct CustomClassLayoutCase
    {
        public string ScenarioName;
        public bool[] CustomSlotMask;
        public bool TestSwapBackOnSlot0;
        public bool VerifyFinalizationOnTempPlayer;
    }

    /// <summary>
    /// Context object passed to <see cref="Suite10_CustomClassCreationUiTests"/> coroutine helpers
    /// to keep parameter counts clean (<c>S107 &lt;= 7</c>).
    /// </summary>
    internal sealed class CustomClassScenarioContext
    {
        public CustomClassLayoutCase Case;
        public Action<(int passed, int total)> AddPassed;
        public Action<(int passed, int total)> AddTotal;
        public List<string> Failures;
    }

    /// <summary>
    /// Snapshot of active player session state captured before Suite 10 UI coroutines run and restored in <c>finally</c>.
    /// </summary>
    internal sealed class Suite10SessionSnapshot
    {
        public PlayerEntity Player;
        public CustomSkillSaveData SaveInterface;
        public object PreTestSaveBlob;
        public short[] OrigAllSkills;
        public int OrigGold;
        public uint OrigTime;
        public uint OrigLastTrain;
        public int OrigFatigue;
        public int OrigTrainingHours;
        public ulong TestAmuletUid;
    }

    /// <summary>
    /// Centralized data-driven UI test tables for Suite 10 (<see cref="Suite10_CharacterSheetAndGuildUiTests"/>
    /// and <see cref="Suite10_CustomClassCreationUiTests"/>).
    /// </summary>
    internal static class Suite10_UiTablesAndContexts
    {
        internal static CharacterSheetTierTabCase[] BuildTierTabCases()
        {
            return new[]
            {
                new CharacterSheetTierTabCase { TierName = "Primary", ButtonY = 106f, RequiredSkillDisplayName = CustomSkillTestConstants.SKILL_NAME_UI_A },
                new CharacterSheetTierTabCase { TierName = "Major", ButtonY = 116f, RequiredSkillDisplayName = null },
                new CharacterSheetTierTabCase { TierName = "Minor", ButtonY = 126f, RequiredSkillDisplayName = null },
                new CharacterSheetTierTabCase { TierName = "Miscellaneous", ButtonY = 136f, RequiredSkillDisplayName = CustomSkillTestConstants.SKILL_NAME_UI_B }
            };
        }

        internal static GuildTrainingClickCase[] BuildGuildClickCases(int ampleGold)
        {
            return new[]
            {
                new GuildTrainingClickCase
                {
                    TestId = "10B.2", Label = "locked hidden skill",
                    SkillDisplayName = CustomSkillTestConstants.SKILL_NAME_LOCKED_TRAIN,
                    SkillId = CustomSkillTestHarness.TestChainedSkill,
                    StagedLevel = 20, StagedGold = ampleGold,
                    ExpectLockedPopup = true, ExpectTrainingGain = false
                },
                new GuildTrainingClickCase
                {
                    TestId = "10B.3", Label = "valid skill with 0 gold",
                    SkillDisplayName = CustomSkillTestConstants.SKILL_NAME_UI_A,
                    SkillId = CustomSkillTestHarness.TestSkillA,
                    StagedLevel = 35, StagedGold = 0,
                    ExpectLockedPopup = false, ExpectTrainingGain = false
                },
                new GuildTrainingClickCase
                {
                    TestId = "10B.4", Label = "valid skill with ample gold",
                    SkillDisplayName = CustomSkillTestConstants.SKILL_NAME_UI_A,
                    SkillId = CustomSkillTestHarness.TestSkillA,
                    StagedLevel = 35, StagedGold = ampleGold,
                    ExpectLockedPopup = false, ExpectTrainingGain = true
                },
                new GuildTrainingClickCase
                {
                    TestId = "10B.5", Label = "skill above MaxTrainingSkill (56 > 55)",
                    SkillDisplayName = CustomSkillTestConstants.SKILL_NAME_UI_A,
                    SkillId = CustomSkillTestHarness.TestSkillA,
                    StagedLevel = 56, StagedGold = ampleGold,
                    ExpectLockedPopup = false, ExpectTrainingGain = false
                }
            };
        }

        internal static CustomClassLayoutCase[] BuildCustomClassLayoutCases()
        {
            return new[]
            {
                new CustomClassLayoutCase { ScenarioName = "All12Custom", CustomSlotMask = new[] { true, true, true, true, true, true, true, true, true, true, true, true } },
                new CustomClassLayoutCase { ScenarioName = "PrimaryOnlyCustom", CustomSlotMask = new[] { true, true, true, false, false, false, false, false, false, false, false, false } },
                new CustomClassLayoutCase { ScenarioName = "MajorOnlyCustom", CustomSlotMask = new[] { false, false, false, true, true, true, false, false, false, false, false, false } },
                new CustomClassLayoutCase { ScenarioName = "MinorOnlyCustom", CustomSlotMask = new[] { false, false, false, false, false, false, true, true, true, true, true, true } },
                new CustomClassLayoutCase { ScenarioName = "InterspersedAllCategories", CustomSlotMask = new[] { true, false, true, false, true, false, true, false, true, false, true, false }, TestSwapBackOnSlot0 = true, VerifyFinalizationOnTempPlayer = true }
            };
        }
    }
}
