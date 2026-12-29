using System;
using System.Collections.Generic;
using DaggerfallConnect;

namespace CustomSkillFramework
{
    public enum CustomSkillTier
    {
        Miscellaneous = 0,
        Minor = 1,
        Major = 2,
        Primary = 3
    }

    [Serializable]
    public class CustomSkillDefinition
    {
        [DefinitionField]
        public string SkillId;

        [DefinitionField]
        public string DisplayName;

        [DefinitionField]
        public string Description;

        [DefinitionField]
        public DFCareer.Stats GoverningStat = DFCareer.Stats.Intelligence;

        [DefinitionField]
        public float AdvancementMultiplier = 1.0f;

        [DefinitionField]
        public short StartingValueMisc = 5;

        [DefinitionField]
        public short StartingValueMinor = 15;

        [DefinitionField]
        public short StartingValueMajor = 20;

        [DefinitionField]
        public short StartingValuePrimary = 30;

        [DefinitionField]
        public bool AllowLootEnchantments = true;

        [DefinitionField]
        public bool AllowSkillBook = true;

        [DefinitionField]
        public string BasicBookTitle;

        [DefinitionField]
        public string AdvancedBookTitle;

        [DefinitionField]
        public bool IsMagicSkill = false;

        public List<int> QualifyingGuildFactions = new List<int>();

        // Hidden / Locked skill options
        [DefinitionField]
        public bool StartHidden = false;

        [DefinitionField]
        public string UnlockEventKey = null;

        [DefinitionField]
        public List<string> UnlockEventKeys = new List<string>();

        public List<List<string>> UnlockConditionGroups = new List<List<string>>();

        [DefinitionField]
        public string UnlockMessage = "You have unlocked the %s skill!";

        [DefinitionField]
        public string LockedGuildTrainingMessage = "You haven't even learned the basics to begin serious training.";

        [DefinitionField]
        public bool AllowLootWhileHidden = false;

        [DefinitionField]
        public bool AllowBookWhileHidden = false;

        [DefinitionField]
        public bool ShowInGuildTrainingWhileHidden = false;
    }

    [Serializable]
    public class CustomSkillState
    {
        public string SkillId;
        public CustomSkillTier Tier = CustomSkillTier.Miscellaneous;
        public short Level = 5;
        public short Uses = 0;
        public bool IsUnlocked = true;
        public bool UnlockStateInitialized = true;
        public List<string> CompletedUnlockEvents = new List<string>();
    }
}
