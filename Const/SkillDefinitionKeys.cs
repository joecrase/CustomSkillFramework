using DaggerfallConnect;

namespace CustomSkillFramework
{
    internal static class SkillDefinitionKeys
    {

        // CustomSkillDefinition fields
        internal const string SKILL_ID = "SkillId";
        internal const string DISPLAY_NAME = "DisplayName";
        internal const string DESCRIPTION = "Description";
        internal const string GOVERNING_STAT = "GoverningStat";
        internal const string ADVANCEMENT_MULTIPLIER = "AdvancementMultiplier";
        internal const string STARTING_VALUE_MISC = "StartingValueMisc";
        internal const string STARTING_VALUE_MINOR = "StartingValueMinor";
        internal const string STARTING_VALUE_MAJOR = "StartingValueMajor";
        internal const string STARTING_VALUE_PRIMARY = "StartingValuePrimary";
        internal const string ALLOW_LOOT_ENCHANTMENTS = "AllowLootEnchantments";
        internal const string ALLOW_SKILL_BOOK = "AllowSkillBook";
        internal const string BASIC_BOOK_TITLE = "BasicBookTitle";
        internal const string ADVANCED_BOOK_TITLE = "AdvancedBookTitle";
        internal const string IS_MAGIC_SKILL = "IsMagicSkill";
        internal const string QUALIFYING_GUILD_FACTIONS = "QualifyingGuildFactions";

        // Hidden / Locked skill options
        internal const string START_HIDDEN = "StartHidden";
        internal const string UNLOCK_EVENT_KEY = "UnlockEventKey";
        internal const string UNLOCK_EVENT_KEYS = "UnlockEventKeys";
        internal const string UNLOCK_CONDITION_GROUPS = "UnlockConditionGroups";
        internal const string UNLOCK_MESSAGE = "UnlockMessage";
        internal const string LOCKED_GUILD_TRAINING_MESSAGE = "LockedGuildTrainingMessage";
        internal const string ALLOW_LOOT_WHILE_HIDDEN = "AllowLootWhileHidden";
        internal const string ALLOW_BOOK_WHILE_HIDDEN = "AllowBookWhileHidden";
        internal const string SHOW_IN_GUILD_TRAINING_WHILE_HIDDEN = "ShowInGuildTrainingWhileHidden";

        // Inline sub-collections & Trigger keys
        internal const string TRIGGERS = "Triggers";
        internal const string GUILDS = "Guilds";
        internal const string EVENT_KEY = "EventKey";
        internal const string VANILLA_SKILL = "VanillaSkill";
        internal const string FLAT_AMOUNT = "FlatAmount";
        internal const string MULTIPLIER = "Multiplier";

        // GuildCustomSkillBinding fields
        internal const string GUILD_GROUP = "GuildGroup";
        internal const string GUILD_NAME = "GuildName";
        internal const string AVAILABLE_FOR_TRAINING = "AvailableForTraining";
        internal const string COUNTS_FOR_RANK = "CountsForRank";
        internal const string MAX_TRAINING_SKILL = "MaxTrainingSkill";
        internal const string TRAINING_PRICE_OVERRIDE = "TrainingPriceOverride";
        internal const string TRAINING_MAX_OVERRIDE = "TrainingMaxOverride";
        internal const string HOURS_PASSED_OVERRIDE = "HoursPassedOverride";
        internal const string FATIGUE_COST_OVERRIDE = "FatigueCostOverride";

        // CustomGuildTrainingConfig fields
        internal const string TRAINING_HOURS = "TrainingHours";
        internal const string BASE_GOLD_COST_PER_LEVEL = "BaseGoldCostPerLevel";
        internal const string MIN_TALLY_AMOUNT = "MinTallyAmount";
        internal const string MAX_TALLY_AMOUNT = "MaxTallyAmount";
        internal const string GLOBAL_PRICE_MULTIPLIER = "GlobalPriceMultiplier";
        internal const string GLOBAL_TRAINING_MAX = "GlobalTrainingMax";

        // AutoPacifyRule fields
        internal const string RULE_ID = "RuleId";
        internal const string TARGET_KIND = "TargetKind";
        internal const string MONSTER_GROUP_NAME = "MonsterGroupName";
        internal const string ENEMY_ID = "EnemyId";
        internal const string CAREER_INDICES = "CareerIndices";
        internal const string ENTITY_TYPES = "EntityTypes";
        internal const string MIN_SKILL_LEVEL = "MinSkillLevel";
        internal const string BASE_CHANCE = "BaseChance";
        internal const string CHANCE_PER_SKILL_POINT = "ChancePerSkillPoint";
        internal const string DIFFICULTY = "Difficulty";
        internal const string USE_SKILL_CHECK_ROLL = "UseSkillCheckRoll";
        internal const string TALLY_ON_SUCCESS = "TallyOnSuccess";
        internal const string TALLY_ON_FAIL = "TallyOnFail";
        internal const string REQUIRE_PLAYER_NOT_ATTACKED = "RequirePlayerNotAttacked";
        internal const string SUCCESS_MESSAGE = "SuccessMessage";
        internal const string ENABLED_PREDICATE = "EnabledPredicate";
        internal const string CAN_PACIFY_PREDICATE = "CanPacifyPredicate";
        internal const string CUSTOM_ROLL_FORMULA = "CustomRollFormula";

        // Built-In Framework Event Keys
        internal const string EVENT_ON_SKILL_UNLOCKED = "OnSkillUnlocked";
        internal const string EVENT_ON_ENEMY_KILLED = "OnEnemyKilled";
        internal const string EVENT_ON_ENEMY_PACIFIED = "OnEnemyPacified";
        internal const string EVENT_ON_GUILD_TRAINED = "OnGuildTrained";
        internal const string EVENT_ON_QUEST_STARTED = "OnQuestStarted";
        internal const string EVENT_ON_QUEST_COMPLETED = "OnQuestCompleted";
        internal const string EVENT_ON_QUEST_FAILED = "OnQuestFailed";
        internal const string EVENT_ON_ITEM_REPAIRED = "OnItemRepaired";
        internal const string EVENT_ON_ITEM_ENCHANTED = "OnItemEnchanted";
        internal const string EVENT_ON_ITEM_IDENTIFIED = "OnItemIdentified";
        internal const string EVENT_ON_ITEM_SOLD = "OnItemSold";
        internal const string EVENT_ON_ITEM_PURCHASED = "OnItemPurchased";
        internal const string EVENT_ON_SPELL_CAST = "OnSpellCast";
        internal const string EVENT_ON_POTION_MIXED = "OnPotionMixed";
        internal const string EVENT_ON_REST_COMPLETED = "OnRestCompleted";
        internal const string EVENT_ON_HOUR_PASSED = "OnHourPassed";
        internal const string EVENT_ON_LEVEL_UP = "OnLevelUp";
        internal const string EVENT_ON_VANILLA_SKILL = "OnVanillaSkill";

        // Vanilla Guild Names
        internal const string GUILD_MAGES = "Mages Guild";
        internal const string GUILD_FIGHTERS = "Fighters Guild";
        internal const string GUILD_THIEVES = "Thieves Guild";
        internal const string GUILD_DARK_BROTHERHOOD = "Dark Brotherhood";
        internal const string GUILD_TEMPLE = "Temple";
        internal const string GUILD_KNIGHTLY_ORDER = "Knightly Order";
        internal const string GUILD_MERCHANTS = "Merchants";
        internal const string GUILD_SCHOLARS = "Scholars";
        internal const string GUILD_VAMPIRES = "Vampires";

        // DFU Governing Attributes (DFCareer.Stats)
        internal const string STAT_STRENGTH = "Strength";
        internal const string STAT_INTELLIGENCE = "Intelligence";
        internal const string STAT_WILLPOWER = "Willpower";
        internal const string STAT_AGILITY = "Agility";
        internal const string STAT_ENDURANCE = "Endurance";
        internal const string STAT_PERSONALITY = "Personality";
        internal const string STAT_SPEED = "Speed";
        internal const string STAT_LUCK = "Luck";

        internal static readonly DFCareer.Stats[] ALL_STATS =
        {
            DFCareer.Stats.Strength,
            DFCareer.Stats.Intelligence,
            DFCareer.Stats.Willpower,
            DFCareer.Stats.Agility,
            DFCareer.Stats.Endurance,
            DFCareer.Stats.Personality,
            DFCareer.Stats.Speed,
            DFCareer.Stats.Luck
        };
    }
}


