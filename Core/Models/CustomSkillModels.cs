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
        public string SkillId;
        public string DisplayName;
        public string Description;
        public DFCareer.Stats GoverningStat = DFCareer.Stats.Intelligence;
        public float AdvancementMultiplier = 1.0f;
        public short StartingValueMisc = 5;
        public short StartingValueMinor = 15;
        public short StartingValueMajor = 20;
        public short StartingValuePrimary = 30;
        public bool AllowLootEnchantments = true;
        public bool AllowSkillBook = true;
        public string BasicBookTitle;
        public string AdvancedBookTitle;
        public bool IsMagicSkill = false;
        public List<int> QualifyingGuildFactions = new List<int>();

        // Hidden / Locked skill options
        public bool StartHidden = false;
        public string UnlockEventKey = null;
        public List<string> UnlockEventKeys = new List<string>();
        public List<List<string>> UnlockConditionGroups = new List<List<string>>();
        public string UnlockMessage = "You have unlocked the %s skill!";
        public string LockedGuildTrainingMessage = "You haven't even learned the basics to begin serious training.";
        public bool AllowLootWhileHidden = false;
        public bool AllowBookWhileHidden = false;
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
