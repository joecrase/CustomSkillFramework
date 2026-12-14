namespace CustomSkillFramework
{
    internal static class EventTriggerKeys
    {
        // Skill Progression & Unlock Events
        internal const string ON_SKILL_UNLOCKED = "OnSkillUnlocked";
        internal const string ON_VANILLA_SKILL = "OnVanillaSkill";
        internal const string ON_LEVEL_UP = "OnLevelUp";

        // Combat & Material Events
        internal const string ON_ENEMY_KILLED = "OnEnemyKilled";
        internal const string ON_ENEMY_KILLED_TYPE = "OnEnemyKilledType";
        internal const string ON_ENEMY_KILLED_ID = "OnEnemyKilledId";
        internal const string ON_ENEMY_KILLED_NAME = "OnEnemyKilledName";
        internal const string ON_ENEMY_PACIFIED = "OnEnemyPacified";
        internal const string ON_ENEMY_PACIFIED_TYPE = "OnEnemyPacifiedType";
        internal const string ON_ENEMY_PACIFIED_ID = "OnEnemyPacifiedId";
        internal const string ON_ENEMY_PACIFIED_NAME = "OnEnemyPacifiedName";
        internal const string ON_MATERIAL_HIT = "OnMaterialHit";
        internal const string ON_MATERIAL_KILL = "OnMaterialKill";
        internal const string ON_MATERIAL_EQUIP = "OnMaterialEquip";
        internal const string ON_MATERIAL_UNEQUIP = "OnMaterialUnequip";


        // Quest & Guild Events
        internal const string ON_QUEST_STARTED = "OnQuestStarted";
        internal const string ON_QUEST_COMPLETED = "OnQuestCompleted";
        internal const string ON_QUEST_FAILED = "OnQuestFailed";
        internal const string ON_QUEST_FACTION_STARTED = "OnQuestFactionStarted";
        internal const string ON_QUEST_FACTION_COMPLETED = "OnQuestFactionCompleted";
        internal const string ON_QUEST_FACTION_FAILED = "OnQuestFactionFailed";
        internal const string ON_GUILD_TRAINED = "OnGuildTrained";

        // Economy, Crafting & Magic Events
        internal const string ON_ITEM_REPAIRED = "OnItemRepaired";
        internal const string ON_ITEM_ENCHANTED = "OnItemEnchanted";
        internal const string ON_ITEM_IDENTIFIED = "OnItemIdentified";
        internal const string ON_ITEM_SOLD = "OnItemSold";
        internal const string ON_ITEM_PURCHASED = "OnItemPurchased";
        internal const string ON_SPELL_CAST = "OnSpellCast";
        internal const string ON_POTION_MIXED = "OnPotionMixed";

        // World, Travel & Vitals Events
        internal const string ON_REST_COMPLETED = "OnRestCompleted";
        internal const string ON_HOUR_PASSED = "OnHourPassed";
        internal const string ON_FAST_TRAVEL = "OnFastTravel";
        internal const string ON_SWIMMING = "OnSwimming";
        internal const string ON_CLIMBING = "OnClimbing";
        internal const string ON_JUMPED = "OnJumped";
        internal const string ON_DAMAGE_TAKEN = "OnDamageTaken";

        // UI Window Events
        internal const string ON_SPELLBOOK_OPENED = "OnSpellbookOpened";
        internal const string ON_JOURNAL_OPENED = "OnJournalOpened";
        internal const string ON_AUTOMAP_OPENED = "OnAutomapOpened";
        internal const string ON_INVENTORY_OPENED = "OnInventoryOpened";
        internal const string ON_CHARACTER_SHEET_OPENED = "OnCharacterSheetOpened";

        // Composite Event Separator & Condition Tokens
        internal const string COMPOSITE_SEPARATOR = "+";
        internal const string COND_IS_MOUNTED = "IsMounted";
        internal const string COND_MOUNTED = "Mounted";
        internal const string COND_IS_ON_SHIP = "IsOnShip";
        internal const string COND_ON_SHIP = "OnShip";
        internal const string COND_IS_IN_WILDERNESS = "IsInWilderness";
        internal const string COND_IN_WILDERNESS = "InWilderness";
        internal const string COND_WILDERNESS = "Wilderness";
        internal const string COND_IS_IN_DUNGEON = "IsInDungeon";
        internal const string COND_IN_DUNGEON = "InDungeon";
        internal const string COND_DUNGEON = "Dungeon";
        internal const string COND_IS_IN_TOWN = "IsInTown";
        internal const string COND_IN_TOWN = "InTown";
        internal const string COND_TOWN = "Town";
        internal const string COND_IS_NIGHT = "IsNight";
        internal const string COND_NIGHT = "Night";
        internal const string COND_IS_WINTER = "IsWinter";
        internal const string COND_WINTER = "Winter";
        internal const string COND_IS_FULL_MOON = "IsFullMoon";
        internal const string COND_FULL_MOON = "FullMoon";
        internal const string COND_IS_HARSH_WEATHER = "IsHarshWeather";
        internal const string COND_HARSH_WEATHER = "HarshWeather";
        internal const string COND_IS_OFF_ROAD = "IsOffRoad";
        internal const string COND_OFF_ROAD = "OffRoad";
        internal const string COND_IS_UNDERWATER = "IsUnderwater";
        internal const string COND_UNDERWATER = "Underwater";
        internal const string COND_IS_CROUCHING = "IsCrouching";
        internal const string COND_CROUCHING = "Crouching";
        internal const string COND_SNEAKING = "Sneaking";
        internal const string COND_IS_LOW_HEALTH = "IsLowHealth";
        internal const string COND_LOW_HEALTH = "LowHealth";
        internal const string COND_IS_UNARMORED = "IsUnarmored";
        internal const string COND_UNARMORED = "Unarmored";
        internal const string COND_HAS_NO_LIGHT_SOURCE = "HasNoLightSource";
        internal const string COND_NO_LIGHT = "NoLight";
        internal const string COND_IN_DARKNESS = "InDarkness";
        internal const string COND_IN_COMBAT = "InCombat";
        internal const string COND_ENEMY_ALERT = "EnemyAlert";

        // Pre-Made Composite Events (Base Event + Condition)
        internal const string COMP_VANILLA_SKILL_IN_COMBAT = ON_VANILLA_SKILL + " + " + COND_IN_COMBAT;
        internal const string COMP_VANILLA_SKILL_IN_DUNGEON = ON_VANILLA_SKILL + " + " + COND_IS_IN_DUNGEON;
        internal const string COMP_VANILLA_SKILL_IN_WILDERNESS = ON_VANILLA_SKILL + " + " + COND_IS_IN_WILDERNESS;
        internal const string COMP_VANILLA_SKILL_IN_TOWN = ON_VANILLA_SKILL + " + " + COND_IS_IN_TOWN;
        internal const string COMP_VANILLA_SKILL_AT_NIGHT = ON_VANILLA_SKILL + " + " + COND_IS_NIGHT;
        internal const string COMP_VANILLA_SKILL_WHILE_MOUNTED = ON_VANILLA_SKILL + " + " + COND_IS_MOUNTED;
        internal const string COMP_VANILLA_SKILL_ON_SHIP = ON_VANILLA_SKILL + " + " + COND_IS_ON_SHIP;
        internal const string COMP_VANILLA_SKILL_WHILE_SNEAKING = ON_VANILLA_SKILL + " + " + COND_IS_CROUCHING;
        internal const string COMP_VANILLA_SKILL_UNARMORED = ON_VANILLA_SKILL + " + " + COND_IS_UNARMORED;
        internal const string COMP_VANILLA_SKILL_UNDERWATER = ON_VANILLA_SKILL + " + " + COND_IS_UNDERWATER;

        internal const string COMP_ENEMY_KILLED_IN_COMBAT = ON_ENEMY_KILLED + " + " + COND_IN_COMBAT;
        internal const string COMP_ENEMY_KILLED_IN_DUNGEON = ON_ENEMY_KILLED + " + " + COND_IS_IN_DUNGEON;
        internal const string COMP_ENEMY_KILLED_AT_NIGHT = ON_ENEMY_KILLED + " + " + COND_IS_NIGHT;
        internal const string COMP_ENEMY_KILLED_WHILE_SNEAKING = ON_ENEMY_KILLED + " + " + COND_IS_CROUCHING;
        internal const string COMP_ENEMY_KILLED_UNARMORED = ON_ENEMY_KILLED + " + " + COND_IS_UNARMORED;

        internal const string COMP_REST_COMPLETED_IN_WILDERNESS = ON_REST_COMPLETED + " + " + COND_IS_IN_WILDERNESS;
        internal const string COMP_REST_COMPLETED_IN_DUNGEON = ON_REST_COMPLETED + " + " + COND_IS_IN_DUNGEON;

        internal const string COMP_HOUR_PASSED_IN_WILDERNESS = ON_HOUR_PASSED + " + " + COND_IS_IN_WILDERNESS;
        internal const string COMP_HOUR_PASSED_ON_SHIP = ON_HOUR_PASSED + " + " + COND_IS_ON_SHIP;
        internal const string COMP_HOUR_PASSED_AT_NIGHT = ON_HOUR_PASSED + " + " + COND_IS_NIGHT;
        internal const string COMP_HOUR_PASSED_IN_HARSH_WEATHER = ON_HOUR_PASSED + " + " + COND_IS_HARSH_WEATHER;

        internal const string COMP_SPELL_CAST_IN_COMBAT = ON_SPELL_CAST + " + " + COND_IN_COMBAT;
        internal const string COMP_SPELL_CAST_AT_NIGHT = ON_SPELL_CAST + " + " + COND_IS_NIGHT;
        internal const string COMP_SPELL_CAST_UNDER_FULL_MOON = ON_SPELL_CAST + " + " + COND_IS_FULL_MOON;

        internal const string COMP_DAMAGE_TAKEN_IN_COMBAT = ON_DAMAGE_TAKEN + " + " + COND_IN_COMBAT;
        internal const string COMP_DAMAGE_TAKEN_LOW_HEALTH = ON_DAMAGE_TAKEN + " + " + COND_IS_LOW_HEALTH;
        internal const string COMP_DAMAGE_TAKEN_UNARMORED = ON_DAMAGE_TAKEN + " + " + COND_IS_UNARMORED;

        internal static string Compose(string baseEvent, params string[] conditions)
        {
            if (conditions == null || conditions.Length == 0)
                return baseEvent;
            return $"{baseEvent} + {string.Join(" + ", conditions)}";
        }
    }
}

