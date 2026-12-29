namespace CustomSkillFramework
{
    internal static class EventTriggerKeys
    {
        // Skill Progression & Unlock Events
        internal const string ON_SKILL_UNLOCKED = "OnSkillUnlocked";
        internal const string ON_VANILLA_SKILL = "OnVanillaSkill";
        internal const string ON_VANILLA_SKILL_LEVEL_UP = "OnVanillaSkillLevelUp";
        internal const string ON_PLAYER_LEVEL_UP = "OnPlayerLevelUp";
        internal const string ON_LEVEL_UP = "OnLevelUp";

        // Combat & Material Events
        internal const string ON_COMBAT_STARTED = "OnCombatStarted";
        internal const string ON_COMBAT_ENDED = "OnCombatEnded";
        internal const string ON_WEAPON_ATTACK = "OnWeaponAttack";
        internal const string ON_WEAPON_HIT = "OnWeaponHit";
        internal const string ON_MISSILE_IMPACT = "OnMissileImpact";
        internal const string ON_PLAYER_DAMAGED = "OnPlayerDamaged";
        internal const string ON_PLAYER_HEALED = "OnPlayerHealed";
        internal const string ON_PLAYER_DEATH = "OnPlayerDeath";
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
        internal const string ON_ARMOR_HIT = "OnArmorHit";
        internal const string ON_ARMOR_HIT_TYPE = "OnArmorHitType";
        internal const string ON_ARMOR_HIT_SLOT = "OnArmorHitSlot";
        internal const string ON_ARMOR_MITIGATED = "OnArmorMitigated";
        internal const string ON_ARMOR_MITIGATED_TYPE = "OnArmorMitigatedType";
        internal const string ON_ARMOR_MATERIAL_HIT = "OnArmorMaterialHit";
        internal const string ON_ARMOR_MATERIAL_MITIGATED = "OnArmorMaterialMitigated";
        internal const string ON_UNARMORED_HIT = "OnUnarmoredHit";
        internal const string ON_UNARMORED_HIT_SLOT = "OnUnarmoredHitSlot";

        // Equipment, Loot & Reading Events
        internal const string ON_ITEM_EQUIPPED = "OnItemEquipped";
        internal const string ON_EQUIP_SLOT_FILLED = "OnEquipSlotFilled";
        internal const string ON_SHIELD_EQUIPPED = "OnShieldEquipped";
        internal const string ON_ITEM_UNEQUIPPED = "OnItemUnequipped";
        internal const string ON_LIGHT_SOURCE_LIT = "OnLightSourceLit";
        internal const string ON_ACTION_TELEPORTED = "OnActionTeleported";
        internal const string ON_LOOT_OPENED = "OnLootOpened";
        internal const string ON_LOOT_GENERATED = "OnLootGenerated";
        internal const string ON_INGREDIENT_COLLECTED = "OnIngredientCollected";
        internal const string ON_WAGON_STORED = "OnWagonStored";
        internal const string ON_BOOK_READ = "OnBookRead";
        internal const string ON_SKILL_BOOK_READ = "OnSkillBookRead";

        // Quest, Guild, Crime & Social Events
        internal const string ON_GUILD_JOINED = "OnGuildJoined";
        internal const string ON_GUILD_RANK_UP = "OnGuildRankUp";
        internal const string ON_GUILD_TRAINED = "OnGuildTrained";
        internal const string ON_TEMPLE_DONATED = "OnTempleDonated";
        internal const string ON_DAEDRA_SUMMONED = "OnDaedraSummoned";
        internal const string ON_WITCHES_COVEN_VISITED = "OnWitchesCovenVisited";
        internal const string ON_NPC_TALKED = "OnNpcTalked";
        internal const string ON_QUEST_STARTED = "OnQuestStarted";
        internal const string ON_QUEST_COMPLETED = "OnQuestCompleted";
        internal const string ON_QUEST_FAILED = "OnQuestFailed";
        internal const string ON_QUEST_FACTION_STARTED = "OnQuestFactionStarted";
        internal const string ON_QUEST_FACTION_COMPLETED = "OnQuestFactionCompleted";
        internal const string ON_QUEST_FACTION_FAILED = "OnQuestFactionFailed";
        internal const string ON_QUEST_TASK = "OnQuestTask";
        internal const string ON_CRIME_COMMITTED = "OnCrimeCommitted";
        internal const string ON_CRIME_PREFIX = "OnCrime";
        internal const string ON_COURT_APPEARED = "OnCourtAppeared";
        internal const string ON_IMPRISONED = "OnImprisoned";
        internal const string ON_RELEASED_FROM_PRISON = "OnReleasedFromPrison";

        // Economy, Crafting, Magic & Affliction Events
        internal const string ON_ITEM_BOUGHT = "OnItemBought";
        internal const string ON_ITEM_PURCHASED = "OnItemPurchased";
        internal const string ON_ITEM_SOLD = "OnItemSold";
        internal const string ON_ITEM_REPAIRED = "OnItemRepaired";
        internal const string ON_ITEM_ENCHANTED = "OnItemEnchanted";
        internal const string ON_ITEM_IDENTIFIED = "OnItemIdentified";
        internal const string ON_SHOP_STOLEN = "OnShopStolen";
        internal const string ON_BANK_TRANSACTION = "OnBankTransaction";
        internal const string ON_HOUSE_PURCHASED = "OnHousePurchased";
        internal const string ON_HOUSE_SOLD = "OnHouseSold";
        internal const string ON_SHIP_PURCHASED = "OnShipPurchased";
        internal const string ON_SHIP_SOLD = "OnShipSold";
        internal const string ON_LOAN_TAKEN = "OnLoanTaken";
        internal const string ON_LOAN_REPAID = "OnLoanRepaid";
        internal const string ON_GOLD_GAINED = "OnGoldGained";
        internal const string ON_SPELL_CAST = "OnSpellCast";
        internal const string ON_SPELL_CRAFTED = "OnSpellCrafted";
        internal const string ON_POTION_DRUNK = "OnPotionDrunk";
        internal const string ON_POTION_BREWED = "OnPotionBrewed";
        internal const string ON_POTION_MIXED = "OnPotionMixed";
        internal const string ON_DISEASE_CONTRACTED = "OnDiseaseContracted";
        internal const string ON_DISEASE_CURED = "OnDiseaseCured";
        internal const string ON_POISONED = "OnPoisoned";
        internal const string ON_POISON_CURED = "OnPoisonCured";
        internal const string ON_VAMPIRISM_CONTRACTED = "OnVampirismContracted";
        internal const string ON_VAMPIRISM_CURED = "OnVampirismCured";
        internal const string ON_LYCANTHROPY_CONTRACTED = "OnLycanthropyContracted";
        internal const string ON_LYCANTHROPY_CURED = "OnLycanthropyCured";
        internal const string ON_MAGICKA_DEPLETED = "OnMagickaDepleted";
        internal const string ON_MAGIC_ROUND = "OnMagicRound";

        // World, Travel, Movement & Vitals Events
        internal const string ON_WILDERNESS_TRAVEL_MINUTE = "OnWildernessTravelMinute";
        internal const string ON_RIDING_MINUTE = "OnRidingMinute";
        internal const string ON_SAILING_MINUTE = "OnSailingMinute";
        internal const string ON_SWIMMING_MINUTE = "OnSwimmingMinute";
        internal const string ON_SUBMERGED_MINUTE = "OnSubmergedMinute";
        internal const string ON_CLIMBING_MINUTE = "OnClimbingMinute";
        internal const string ON_LEVITATING_MINUTE = "OnLevitatingMinute";
        internal const string ON_CROUCHING_MINUTE = "OnCrouchingMinute";
        internal const string ON_REST_COMPLETED = "OnRestCompleted";
        internal const string ON_LOITER_COMPLETED = "OnLoiterCompleted";
        internal const string ON_ROOM_RENTED = "OnRoomRented";
        internal const string ON_TAVERN_EAT_OR_DRINK = "OnTavernEatOrDrink";
        internal const string ON_EXHAUSTED = "OnExhausted";
        internal const string ON_BEAST_FORM_TRANSFORMED = "OnBeastFormTransformed";
        internal const string ON_BUILDING_DISCOVERED = "OnBuildingDiscovered";
        internal const string ON_REGION_CHANGED = "OnRegionChanged";
        internal const string ON_CLIMATE_CHANGED = "OnClimateChanged";
        internal const string ON_ENTER_LOCATION = "OnEnterLocation";
        internal const string ON_EXIT_LOCATION = "OnExitLocation";
        internal const string ON_ENTER_INTERIOR = "OnEnterInterior";
        internal const string ON_EXIT_INTERIOR = "OnExitInterior";
        internal const string ON_ENTER_DUNGEON = "OnEnterDungeon";
        internal const string ON_EXIT_DUNGEON = "OnExitDungeon";
        internal const string ON_WEATHER_CHANGED = "OnWeatherChanged";
        internal const string ON_WEATHER_PREFIX = "OnWeather";
        internal const string ON_SEASON_CHANGED = "OnSeasonChanged";
        internal const string ON_SEASON_PREFIX = "OnSeason";
        internal const string ON_DAWN = "OnDawn";
        internal const string ON_DUSK = "OnDusk";
        internal const string ON_MIDDAY = "OnMidday";
        internal const string ON_MIDNIGHT = "OnMidnight";
        internal const string ON_NEW_HOUR = "OnNewHour";
        internal const string ON_NEW_DAY = "OnNewDay";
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
        internal const string ON_EXTERIOR_MAP_OPENED = "OnExteriorMapOpened";
        internal const string ON_TRAVEL_MAP_OPENED = "OnTravelMapOpened";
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

        internal const string COMP_DAMAGE_TAKEN_IN_COMBAT = ON_PLAYER_DAMAGED + " + " + COND_IN_COMBAT;
        internal const string COMP_DAMAGE_TAKEN_LOW_HEALTH = ON_PLAYER_DAMAGED + " + " + COND_IS_LOW_HEALTH;
        internal const string COMP_DAMAGE_TAKEN_UNARMORED = ON_PLAYER_DAMAGED + " + " + COND_IS_UNARMORED;

        // Named Composite Event Aliases (EventKeys.md Section 7)
        internal const string ON_MOUNTED_COMBAT_KILL = "OnMountedCombatKill";
        internal const string ON_SNEAK_ATTACK_KILL = "OnSneakAttackKill";
        internal const string ON_DUNGEON_KILL = "OnDungeonKill";
        internal const string ON_DARKNESS_KILL = "OnDarknessKill";
        internal const string ON_NIGHT_KILL = "OnNightKill";
        internal const string ON_UNDERWATER_KILL = "OnUnderwaterKill";
        internal const string ON_LOW_HEALTH_KILL = "OnLowHealthKill";
        internal const string ON_UNARMORED_COMBAT_KILL = "OnUnarmoredCombatKill";
        internal const string ON_MOUNTED_WEAPON_HIT = "OnMountedWeaponHit";
        internal const string ON_UNARMORED_HIT_TAKEN = "OnUnarmoredHitTaken";
        internal const string ON_DUNGEON_REST = "OnDungeonRest";
        internal const string ON_WILDERNESS_CAMP_REST = "OnWildernessCampRest";
        internal const string ON_HARSH_WEATHER_REST = "OnHarshWeatherRest";
        internal const string ON_HARSH_WEATHER_TRAVEL_MINUTE = "OnHarshWeatherTravelMinute";
        internal const string ON_NIGHT_WILDERNESS_TRAVEL_MINUTE = "OnNightWildernessTravelMinute";
        internal const string ON_WINTER_WILDERNESS_TRAVEL_MINUTE = "OnWinterWildernessTravelMinute";
        internal const string ON_OFF_ROAD_WILDERNESS_MINUTE = "OnOffRoadWildernessMinute";
        internal const string ON_STORM_SAILING_MINUTE = "OnStormSailingMinute";
        internal const string ON_DUNGEON_SNEAK_MINUTE = "OnDungeonSneakMinute";
        internal const string ON_TOWN_NIGHT_SNEAK_MINUTE = "OnTownNightSneakMinute";
        internal const string ON_DUNGEON_LOOT_OPENED = "OnDungeonLootOpened";
        internal const string ON_NIGHT_SHOP_STOLEN = "OnNightShopStolen";
        internal const string ON_NIGHT_CRIME_COMMITTED = "OnNightCrimeCommitted";
        internal const string ON_COMBAT_SPELL_CAST = "OnCombatSpellCast";
        internal const string ON_FULL_MOON_SPELL_CAST = "OnFullMoonSpellCast";
        internal const string ON_NIGHT_DAEDRA_SUMMONED = "OnNightDaedraSummoned";
        internal const string ON_DUNGEON_BOOK_READ = "OnDungeonBookRead";
        internal const string ON_DUNGEON_POTION_BREWED = "OnDungeonPotionBrewed";
        internal const string ON_WILDERNESS_INGREDIENT_COLLECTED = "OnWildernessIngredientCollected";


        internal static string Compose(string baseEvent, params string[] conditions)
        {
            if (conditions == null || conditions.Length == 0)
                return baseEvent;
            return $"{baseEvent} + {string.Join(" + ", conditions)}";
        }
    }
}

