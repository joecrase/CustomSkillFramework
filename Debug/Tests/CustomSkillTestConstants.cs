using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Centralizes shared test skill IDs, event trigger keys, condition tokens, and reusable
    /// sample tables across all automated test suites so string literals and lookup arrays are
    /// defined once and never duplicated across test files.
    /// </summary>
    internal static class CustomSkillTestConstants
    {
        // Shared Self-Test Skill & Modifier Identifiers
        internal const string TEST_SKILL_A = "CSF.SelfTest.SkillA";
        internal const string TEST_SKILL_B = "CSF.SelfTest.SkillB";
        internal const string TEST_SKILL_C = "CSF.SelfTest.SkillC";
        internal const string TEST_SKILL_D = "CSF.SelfTest.SkillD";
        internal const string TEST_HIDDEN_SKILL = "CSF.SelfTest.HiddenSkill";
        internal const string TEST_CHAINED_SKILL = "CSF.SelfTest.ChainedSkill";
        internal const string TEST_MATRIX_SKILL = "CSF.SelfTest.MatrixSkill";
        internal const string TEST_MID_SAVE_PRIM = "CSF.SelfTest.MidSavePrim";
        internal const string NON_EXISTENT_SKILL = "CSF.NonExistent";
        internal const string UNREGISTERED_SKILL = "CSF.Unregistered.Skill";

        // Suite 01 Registration, Schema & Trigger Constants
        internal const string EVENT_INLINE_TRIG = "CSF.SelfTest.InlineTrig";
        internal const string EVENT_SHOULD_NOT_EXIST = "CSF.SelfTest.ShouldNotExist";
        internal const string EVENT_PRIMARY_UNLOCK = "CSF.SelfTest.PrimaryUnlock";
        internal const string EVENT_SECONDARY_UNLOCK = "CSF.SelfTest.SecondaryUnlock";
        internal const string EVENT_SCHEMA_TRIG = "CSF.SelfTest.SchemaTrig";
        internal const string SOURCE_API_MOD = "CSF.SelfTest.ApiMod";
        internal const string GUILD_MAGES_NAME = "Mages Guild";
        internal const string GUILD_FIGHTERS_NAME = "Fighters Guild";

        // Vanilla Skill Names
        internal const string SKILL_STEALTH = "Stealth";
        internal const string SKILL_SHORT_BLADE = "Short Blade";

        // Framework Built-In Event Trigger Keys
        internal const string EVENT_ON_ENEMY_PACIFIED = "OnEnemyPacified";
        internal const string EVENT_ON_NEW_HOUR = "OnNewHour";
        internal const string EVENT_ON_NEW_DAY = "OnNewDay";
        internal const string EVENT_ON_ITEM_EQUIPPED = "OnItemEquipped";
        internal const string EVENT_ON_EQUIP_RIGHT_HAND = "OnEquipSlotFilled:RightHand";
        internal const string EVENT_ON_ITEM_UNEQUIPPED = "OnItemUnequipped";
        internal const string EVENT_ON_TAVERN_EAT_OR_DRINK = "OnTavernEatOrDrink";
        internal const string EVENT_ON_REST_COMPLETED = "OnRestCompleted";
        internal const string EVENT_ON_LOITER_COMPLETED = "OnLoiterCompleted";
        internal const string EVENT_ON_VANILLA_STEALTH = "OnVanillaSkill:Stealth";
        internal const string EVENT_ON_GOLD_GAINED = "OnGoldGained";
        internal const string EVENT_ON_INGREDIENT_COLLECTED = "OnIngredientCollected";
        internal const string EVENT_ON_WAGON_STORED = "OnWagonStored";

        // Composite Condition Tokens
        internal const string COND_IN_COMBAT = "InCombat";
        internal const string COND_NOT_IN_COMBAT = "!InCombat";
        internal const string COND_CROUCHING = "Crouching";
        internal const string COND_NOT_CROUCHING = "!Crouching";
        internal const string COND_LOW_HEALTH = "LowHealth";
        internal const string COND_IS_LOW_HEALTH = "IsLowHealth";
        internal const string COND_NOT_LOW_HEALTH = "!LowHealth";

        /// <summary>
        /// All 16 base composite predicates supported by <see cref="CompositeEventEvaluator"/>.
        /// </summary>
        internal static readonly string[] BaseCompositePredicates = new string[]
        {
            "InCombat", "Mounted", "OnShip", "Wilderness", "Dungeon", "Town",
            "Night", "Winter", "FullMoon", "HarshWeather", "OffRoad",
            "Underwater", "Crouching", "LowHealth", "Unarmored", "NoLight"
        };

        /// <summary>
        /// All recognized composite condition tokens, aliases, and negated forms.
        /// </summary>
        internal static readonly string[] AllKnownCompositeTokens = new string[]
        {
            "InCombat", "EnemyAlert", "!InCombat",
            "Mounted", "IsMounted", "!Mounted",
            "OnShip", "IsOnShip", "!OnShip",
            "Wilderness", "InWilderness", "IsInWilderness", "!Wilderness",
            "Dungeon", "InDungeon", "IsInDungeon", "!Dungeon",
            "Town", "InTown", "IsInTown", "!Town",
            "Night", "IsNight", "!Night",
            "Winter", "IsWinter", "!Winter",
            "FullMoon", "IsFullMoon", "!FullMoon",
            "HarshWeather", "IsHarshWeather", "!HarshWeather",
            "OffRoad", "IsOffRoad", "!OffRoad",
            "Underwater", "IsUnderwater", "!Underwater",
            "Crouching", "IsCrouching", "Sneaking", "!Crouching",
            "LowHealth", "IsLowHealth", "!LowHealth",
            "Unarmored", "IsUnarmored", "!Unarmored",
            "NoLight", "HasNoLightSource", "InDarkness", "!NoLight"
        };

        // Suite 02 Formula Matrix Sample Parameter Tables (5 x 5 x 4 x 5 x 3 = 1,500 cases)
        internal static readonly short[] SampleSkillLevels = new short[] { 1, 30, 59, 80, 100 };
        internal static readonly int[] SampleStatValues = new int[] { 10, 35, 59, 80, 100 };
        internal static readonly int[] SamplePlayerLevels = new int[] { 1, 10, 25, 50 };
        internal static readonly float[] SampleSkillMults = new float[] { 0f, 0.5f, 1.0f, 1.5f, 3.0f };
        internal static readonly float[] SampleCareerMults = new float[] { 0.5f, 1.0f, 2.5f };

        // Suite 05 Hidden Skill & Auto-Pacify Identifiers
        internal const string TEST_EXTRA_HIDDEN_SKILL = "CSF.SelfTest.ExtraHiddenSkill";
        internal const string TEST_PACIFY_RULE_ID_2 = "CSF.SelfTest.PacifyRule2";
        internal const string MODIFIER_SOURCE_1 = "CSF.SelfTest.Mod1";

        /// <summary>
        /// All 38 monsters across all 6 <see cref="MonsterGroupNames"/> categories for Auto-Pacify matrix verification.
        /// </summary>
        internal static readonly (string groupName, MonsterCareers career)[] AllMonsterGroupSamples = new (string, MonsterCareers)[]
        {
            (MonsterGroupNames.ANIMALS, MonsterCareers.Rat),
            (MonsterGroupNames.ANIMALS, MonsterCareers.GiantBat),
            (MonsterGroupNames.ANIMALS, MonsterCareers.GrizzlyBear),
            (MonsterGroupNames.ANIMALS, MonsterCareers.SabertoothTiger),
            (MonsterGroupNames.ANIMALS, MonsterCareers.Spider),
            (MonsterGroupNames.ANIMALS, MonsterCareers.GiantScorpion),
            (MonsterGroupNames.ANIMALS, MonsterCareers.Slaughterfish),
            (MonsterGroupNames.FEY, MonsterCareers.Centaur),
            (MonsterGroupNames.FEY, MonsterCareers.Nymph),
            (MonsterGroupNames.FEY, MonsterCareers.Spriggan),
            (MonsterGroupNames.FEY, MonsterCareers.Harpy),
            (MonsterGroupNames.FEY, MonsterCareers.Dragonling),
            (MonsterGroupNames.FEY, MonsterCareers.Dragonling_Alternate),
            (MonsterGroupNames.MONSTERS, MonsterCareers.Imp),
            (MonsterGroupNames.MONSTERS, MonsterCareers.Gargoyle),
            (MonsterGroupNames.MONSTERS, MonsterCareers.Giant),
            (MonsterGroupNames.MONSTERS, MonsterCareers.Orc),
            (MonsterGroupNames.MONSTERS, MonsterCareers.OrcSergeant),
            (MonsterGroupNames.MONSTERS, MonsterCareers.OrcShaman),
            (MonsterGroupNames.MONSTERS, MonsterCareers.OrcWarlord),
            (MonsterGroupNames.ATRONACHS, MonsterCareers.FireAtronach),
            (MonsterGroupNames.ATRONACHS, MonsterCareers.IronAtronach),
            (MonsterGroupNames.ATRONACHS, MonsterCareers.FleshAtronach),
            (MonsterGroupNames.ATRONACHS, MonsterCareers.IceAtronach),
            (MonsterGroupNames.UNDEAD, MonsterCareers.SkeletalWarrior),
            (MonsterGroupNames.UNDEAD, MonsterCareers.Zombie),
            (MonsterGroupNames.UNDEAD, MonsterCareers.Ghost),
            (MonsterGroupNames.UNDEAD, MonsterCareers.Mummy),
            (MonsterGroupNames.UNDEAD, MonsterCareers.Wraith),
            (MonsterGroupNames.UNDEAD, MonsterCareers.Vampire),
            (MonsterGroupNames.UNDEAD, MonsterCareers.VampireAncient),
            (MonsterGroupNames.UNDEAD, MonsterCareers.Lich),
            (MonsterGroupNames.UNDEAD, MonsterCareers.AncientLich),
            (MonsterGroupNames.DAEDRA, MonsterCareers.FireDaedra),
            (MonsterGroupNames.DAEDRA, MonsterCareers.FrostDaedra),
            (MonsterGroupNames.DAEDRA, MonsterCareers.Daedroth),
            (MonsterGroupNames.DAEDRA, MonsterCareers.DaedraSeducer),
            (MonsterGroupNames.DAEDRA, MonsterCareers.DaedraLord)
        };

        /// <summary>
        /// All 10 vanilla Daggerfall language/social pacification skills paired with representative target encounters.
        /// </summary>
        internal static readonly (DFCareer.Skills langSkill, MonsterCareers monsterCareer, EntityTypes entType, MobileTeams team)[] VanillaLanguagePacifySamples =
            new (DFCareer.Skills, MonsterCareers, EntityTypes, MobileTeams)[]
        {
            (DFCareer.Skills.Dragonish, MonsterCareers.Dragonling, EntityTypes.EnemyMonster, MobileTeams.Bears),
            (DFCareer.Skills.Orcish, MonsterCareers.OrcWarlord, EntityTypes.EnemyMonster, MobileTeams.Orcs),
            (DFCareer.Skills.Daedric, MonsterCareers.DaedraLord, EntityTypes.EnemyMonster, MobileTeams.Daedra),
            (DFCareer.Skills.Harpy, MonsterCareers.Harpy, EntityTypes.EnemyMonster, MobileTeams.Bears),
            (DFCareer.Skills.Giantish, MonsterCareers.Gargoyle, EntityTypes.EnemyMonster, MobileTeams.Bears),
            (DFCareer.Skills.Spriggan, MonsterCareers.Spriggan, EntityTypes.EnemyMonster, MobileTeams.Bears),
            (DFCareer.Skills.Centaurian, MonsterCareers.Centaur, EntityTypes.EnemyMonster, MobileTeams.Bears),
            (DFCareer.Skills.Impish, MonsterCareers.Dreugh, EntityTypes.EnemyMonster, MobileTeams.Bears),
            (DFCareer.Skills.Nymph, MonsterCareers.Lamia, EntityTypes.EnemyMonster, MobileTeams.Bears),
            (DFCareer.Skills.Streetwise, (MonsterCareers)(128 + (int)ClassCareers.Thief), EntityTypes.EnemyClass, MobileTeams.Criminals)
        };

        // Suite 06 Guild Registry & Training Constants
        internal const string TEST_EXTRA_GUILD_SKILL = "CSF.SelfTest.ExtraGuildSkill";

        /// <summary>
        /// Accepted string name variants for matching the Mages Guild in <see cref="CustomGuildMatcher"/>.
        /// </summary>
        internal static readonly string[] MagesGuildNameVariants = new string[]
        {
            "Mages Guild",
            "The Mages Guild",
            "MagesGuild"
        };

        // Suite 07 Enchantments, Loot & Skill Book Constants
        internal const string BOOK_TITLE_PRIMER = "SelfTest Primer";
        internal const string BOOK_TITLE_TREATISE = "SelfTest Treatise";
        internal const string UNREGISTERED_ENCHANT_SKILL = "CSF.SelfTest.UnregisteredEnchantSkill";

        // Suite 08 Reflection & Compiled Type Audit Arrays
        /// <summary>
        /// Public/static configuration properties expected on Viewable Skill Progress when installed.
        /// </summary>
        internal static readonly string[] ViewableSkillProgressProperties = new string[]
        {
            "ProgressDisplayType", "GovernAttributeText", "ProgressTextType", "TextWithOrWithoutBrackets",
            "ProgressTextScale", "ProgressTextColor", "ProgressBarPosX", "ProgressBarPosY",
            "ProgressBarWidth", "ProgressBarOutlineColor", "ProgressBarColor", "ReadyToLevelBarColor",
            "MasteredBarColor", "MaxedBarColor", "SkillReadyNotifications", "NotificationCheckFrequency",
            "AllowHUDTextNotification", "AllowSoundNotification", "NotificationSoundClip",
            "SoundClipVolume", "NotificationTextType"
        };

        /// <summary>
        /// Core compiled framework type names verified against the active assembly / .dfmod bundle.
        /// </summary>
        internal static readonly string[] CoreCompiledFrameworkTypes = new string[]
        {
            "CustomSkillFramework.CustomSkillFrameworkMod",
            "CustomSkillFramework.CustomSkillRegistry",
            "CustomSkillFramework.SkillUnlockManager",
            "CustomSkillFramework.CustomGuildRegistry",
            "CustomSkillFramework.CustomSkillEnchantmentRegistry",
            "CustomSkillFramework.CustomSkillBookService",
            "CustomSkillFramework.CustomMaterialRegistry",
            "CustomSkillFramework.CustomMaterialCombatHooks",
            "CustomSkillFramework.CustomMaterialFormulaHooks",
            "CustomSkillFramework.CustomMaterialEquipmentTracker"
        };

        // Suite 09 Third-Party Compatibility Constants
        internal const string TEST_MAGIC_BOOK_SKILL = "CSF.SelfTest.MagicBookSkill";
        internal const string UCC_GLASS_NAME = "UccGlass";
        internal const string UCC_SHOP_MAT_ID = "csf_test_ucc_shop_mat";
        internal const string UCC_NO_SHOP_MAT_ID = "csf_test_ucc_noshop_mat";
        internal const string MM_TEST_LEATHER_MAT = "csf_test_mm_leather";
        internal const string MM_TEST_CHAIN_MAT = "csf_test_mm_chain";
        internal const string MM_TEST_PLATE_MAT = "csf_test_mm_plate";
        internal const string MM_TEST_WARD_MAT = "csf_test_mm_ward";
        internal const string MM_TEST_VULN_MAT = "csf_test_mm_vuln";
        internal const string MM_TEST_ABSORB_MAT = "csf_test_mm_absorb";
        internal const string BOW_TEST_WARD_MAT = "csf_test_bow_ward";
        internal const int MM_BASELINE_WILLPOWER = 50;
        internal const int VANILLA_SAVE_SUPPRESSION_BONUS = -200;

        // Suite 10 End-to-End UI Coroutine Constants
        internal const int STRESS_SLOT_COUNT = 12;
        internal const string SKILL_NAME_UI_A = "AaaSelfTestUiSkill";
        internal const string SKILL_NAME_UI_B = "BbbSelfTestMiscSkill";
        internal const string SKILL_NAME_HIDDEN = "EeeSelfTestHiddenSkill";
        internal const string SKILL_NAME_LOCKED_TRAIN = "ZzzLockedTrainSkill";
        internal const string MODIFIER_UI_BUFF = "CSF.SelfTest.UiBuff";
        internal const string MAT_UI_PAPERDOLL_ARMOR = "csf_test_ui_paperdoll_armor";
        internal const string VANILLA_SKILL_DESTRUCTION = "Destruction";
        internal const string VANILLA_SKILL_MYSTICISM = "Mysticism";
        internal const string VANILLA_SKILL_SHORT_BLADE = "Short Blade";
        internal const string FIELD_ON_USE_SELECTED_ITEM = "OnUseSelectedItem";
        internal const string FIELD_SKILLS_ROLLOUT = "skillsRollout";
        internal const string METHOD_RAISE_ITEM_HOVER = "RaiseOnItemHoverEvent";

        // Suite 11 Custom Material API & Combat Formula Constants
        internal const string MAT_DAEDRABANE = "csf_test_daedrabane";
        internal const string MAT_WARDPLATE = "csf_test_wardplate";
        internal const string MAT_BRITTLE = "csf_test_brittle";
        internal const string MAT_INDESTRUCTIBLE = "csf_test_indestructible";
        internal const string MAT_NULLENCHANT = "csf_test_nullenchant";
        internal const string MAT_HYBRID_ISOLATION = "csf_test_hybrid_isolation";
        internal const string MAT_INVALID_LOW = "csf_test_invalid_low";
        internal const string MAT_FALLBACK_SAVE = "csf_test_fallback_save";
        internal const string MAT_LOOT_ONLY = "csf_test_loot_only";
        internal const string MAT_SHOP_ONLY = "csf_test_shop_only";
        internal const string MAT_ENEMY_ARMOR = "csf_test_enemy_armor";
        internal const string MAT_UNREPAIRABLE = "csf_test_unrepairable";
        internal const string MAT_CROSSMOD_TAG = "csf_test_crossmod_tag";
        internal const string MAT_SCHEMA_ROUNDTRIP = "csf_test_schema_roundtrip";
        internal const string MAT_WEAPONTYPE_VULN = "csf_test_weapontype_vuln";
        internal const string MAT_CUSTOM_ATTACKER_WEP = "csf_test_custom_attacker_wep";
        internal const string MAT_VISUAL_PLATE_SCALE = "csf_test_visual_plate_scale";
        internal const string MAT_VISUAL_CHAIN_AUTO = "csf_test_visual_chain_auto";
        internal const string MAT_VISUAL_LEATHER_AUTO = "csf_test_visual_leather_auto";
        internal const string MAT_ONHIT_FX = "csf_test_onhit_fx";
        internal const string MAT_ARMOR_ENCH_ART = "csf_test_armor_ench_art";
        internal const string MAT_REAPPLY_A = "csf_test_reapply_a";
        internal const string MAT_REAPPLY_B = "csf_test_reapply_b";
        internal const string MAT_ALIASES_ALL = "csf_test_aliases_all";
        internal const string MAT_HUD_WEP = "csf_test_hud_wep";
        internal const string MAT_HUD_ARMOR = "csf_test_hud_armor";
        internal const string MAT_INCOMING_WEP = "csf_test_incoming_wep";
        internal const string MAT_INCOMING_ARMOR = "csf_test_incoming_armor";
        internal const string MAT_SAVELOAD_TINT = "csf_test_saveload_tint";
        internal const string MAT_EVE_WEP = "csf_test_eve_wep";
        internal const string MAT_EVE_ARMOR = "csf_test_eve_armor";

        internal static readonly string[] Suite11TestMaterialIds = new string[]
        {
            MAT_DAEDRABANE, MAT_WARDPLATE, MAT_BRITTLE, MAT_INDESTRUCTIBLE, MAT_NULLENCHANT,
            MAT_HYBRID_ISOLATION, MAT_INVALID_LOW, MAT_FALLBACK_SAVE, MAT_LOOT_ONLY, MAT_SHOP_ONLY,
            MAT_ENEMY_ARMOR, MAT_UNREPAIRABLE, MAT_CROSSMOD_TAG, MAT_SCHEMA_ROUNDTRIP, MAT_WEAPONTYPE_VULN,
            MAT_CUSTOM_ATTACKER_WEP, MAT_VISUAL_PLATE_SCALE, MAT_VISUAL_CHAIN_AUTO, MAT_VISUAL_LEATHER_AUTO,
            MAT_ONHIT_FX, MAT_ARMOR_ENCH_ART, MAT_REAPPLY_A, MAT_REAPPLY_B, MAT_ALIASES_ALL,
            MAT_HUD_WEP, MAT_HUD_ARMOR, MAT_INCOMING_WEP, MAT_INCOMING_ARMOR, MAT_SAVELOAD_TINT,
            MAT_EVE_WEP, MAT_EVE_ARMOR
        };

        internal static readonly DaggerfallWorkshop.Game.Items.ArmorMaterialTypes[] AllVanillaArmorMaterials =
            new DaggerfallWorkshop.Game.Items.ArmorMaterialTypes[]
        {
            DaggerfallWorkshop.Game.Items.ArmorMaterialTypes.Leather,
            DaggerfallWorkshop.Game.Items.ArmorMaterialTypes.Chain,
            DaggerfallWorkshop.Game.Items.ArmorMaterialTypes.Iron,
            DaggerfallWorkshop.Game.Items.ArmorMaterialTypes.Steel,
            DaggerfallWorkshop.Game.Items.ArmorMaterialTypes.Silver,
            DaggerfallWorkshop.Game.Items.ArmorMaterialTypes.Elven,
            DaggerfallWorkshop.Game.Items.ArmorMaterialTypes.Dwarven,
            DaggerfallWorkshop.Game.Items.ArmorMaterialTypes.Mithril,
            DaggerfallWorkshop.Game.Items.ArmorMaterialTypes.Adamantium,
            DaggerfallWorkshop.Game.Items.ArmorMaterialTypes.Ebony,
            DaggerfallWorkshop.Game.Items.ArmorMaterialTypes.Orcish,
            DaggerfallWorkshop.Game.Items.ArmorMaterialTypes.Daedric
        };

        internal static readonly DaggerfallWorkshop.Game.Items.WeaponMaterialTypes[] AllVanillaWeaponMaterials =
            new DaggerfallWorkshop.Game.Items.WeaponMaterialTypes[]
        {
            DaggerfallWorkshop.Game.Items.WeaponMaterialTypes.Iron,
            DaggerfallWorkshop.Game.Items.WeaponMaterialTypes.Steel,
            DaggerfallWorkshop.Game.Items.WeaponMaterialTypes.Silver,
            DaggerfallWorkshop.Game.Items.WeaponMaterialTypes.Elven,
            DaggerfallWorkshop.Game.Items.WeaponMaterialTypes.Dwarven,
            DaggerfallWorkshop.Game.Items.WeaponMaterialTypes.Mithril,
            DaggerfallWorkshop.Game.Items.WeaponMaterialTypes.Adamantium,
            DaggerfallWorkshop.Game.Items.WeaponMaterialTypes.Ebony,
            DaggerfallWorkshop.Game.Items.WeaponMaterialTypes.Orcish,
            DaggerfallWorkshop.Game.Items.WeaponMaterialTypes.Daedric
        };

        // Live Combat, Magic & Physics Shared Constants (Suites 12, 13 & 14)
        internal const string SUITE11_MATERIAL_PREFIX = "csf_test_";
        internal const string SUITE12_MATERIAL_PREFIX = "csf_s12_";
        internal const string SUITE13_MATERIAL_PREFIX = "csf_s13_";
        internal const string SUITE14_MATERIAL_PREFIX = "csf_s14_";
        internal const string LIVE_TEST_SPELL_NAME = "CSF_TestSpell";

        /// <summary>
        /// All 41 named vanilla Daggerfall monster archetypes used in creature-targeting matrices.
        /// </summary>
        internal static readonly MobileTypes[] AllVanillaMonsterTypes =
        {
            MobileTypes.Rat, MobileTypes.Imp, MobileTypes.Spriggan, MobileTypes.GiantBat,
            MobileTypes.GrizzlyBear, MobileTypes.SabertoothTiger, MobileTypes.Spider, MobileTypes.Orc,
            MobileTypes.Centaur, MobileTypes.Werewolf, MobileTypes.Nymph, MobileTypes.Slaughterfish,
            MobileTypes.OrcSergeant, MobileTypes.Harpy, MobileTypes.Wereboar, MobileTypes.SkeletalWarrior,
            MobileTypes.Giant, MobileTypes.Zombie, MobileTypes.Ghost, MobileTypes.Mummy,
            MobileTypes.GiantScorpion, MobileTypes.OrcShaman, MobileTypes.Gargoyle, MobileTypes.Wraith,
            MobileTypes.OrcWarlord, MobileTypes.FrostDaedra, MobileTypes.FireDaedra, MobileTypes.Daedroth,
            MobileTypes.Vampire, MobileTypes.DaedraSeducer, MobileTypes.VampireAncient, MobileTypes.DaedraLord,
            MobileTypes.Lich, MobileTypes.AncientLich, MobileTypes.Dragonling, MobileTypes.FireAtronach,
            MobileTypes.IronAtronach, MobileTypes.FleshAtronach, MobileTypes.IceAtronach,
            MobileTypes.Dreugh, MobileTypes.Lamia
        };

        /// <summary>
        /// Returns whether <paramref name="materialId"/> uses any internal CSF automated test prefix.
        /// </summary>
        internal static bool IsInternalTestMaterialId(string materialId)
        {
            if (string.IsNullOrEmpty(materialId))
                return false;
            return materialId.StartsWith(SUITE11_MATERIAL_PREFIX, System.StringComparison.OrdinalIgnoreCase) ||
                   materialId.StartsWith(SUITE12_MATERIAL_PREFIX, System.StringComparison.OrdinalIgnoreCase) ||
                   materialId.StartsWith(SUITE13_MATERIAL_PREFIX, System.StringComparison.OrdinalIgnoreCase) ||
                   materialId.StartsWith(SUITE14_MATERIAL_PREFIX, System.StringComparison.OrdinalIgnoreCase);
        }
    }
}


