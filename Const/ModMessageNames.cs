namespace CustomSkillFramework
{
    internal static class ModMessageNames
    {
        // Skills
        internal const string REGISTER_SKILL = "RegisterSkill";
        internal const string TALLY_SKILL = "TallySkill";
        internal const string APPLY_CREATION_SKILL_BONUS = "ApplyCreationSkillBonus";
        internal const string GET_PENDING_CREATION_SKILLS = "GetPendingCreationSkills";
        internal const string UNLOCK_SKILL = "UnlockSkill";
        internal const string IS_SKILL_UNLOCKED = "IsSkillUnlocked";
        internal const string GET_SKILL_LEVEL = "GetSkillLevel";
        internal const string GET_LIVE_SKILL_LEVEL = "GetLiveSkillLevel";
        internal const string MODIFY_SKILL = "ModifySkill";
        internal const string REMOVE_SKILL_MODIFIER = "RemoveSkillModifier";
        internal const string ROLL_SKILL_CHECK = "RollSkillCheck";
        internal const string GET_SKILL_TIER = "GetSkillTier";

        // Triggers & Auto-Pacify
        internal const string REGISTER_TRIGGER = "RegisterTrigger";
        internal const string UNREGISTER_TRIGGER = "UnregisterTrigger";
        internal const string UNREGISTER_ALL_TRIGGERS_FOR_SKILL = "UnregisterAllTriggersForSkill";
        internal const string REGISTER_VANILLA_TRIGGER = "RegisterVanillaTrigger";
        internal const string UNREGISTER_VANILLA_TRIGGER = "UnregisterVanillaTrigger";
        internal const string UNREGISTER_ALL_TRIGGERS_FOR_VANILLA_SKILL = "UnregisterAllTriggersForVanillaSkill";
        internal const string FIRE_EVENT = "FireEvent";
        internal const string REGISTER_AUTO_PACIFY = "RegisterAutoPacify";
        internal const string UNREGISTER_AUTO_PACIFY = "UnregisterAutoPacify";

        // Guilds
        internal const string REGISTER_GUILD_SKILL = "RegisterGuildSkill";
        internal const string SET_TRAINING_CONFIG = "SetTrainingConfig";

        // Magic, Items & Skill Books
        internal const string ENCHANT_ITEM = "EnchantItem";
        internal const string GET_ITEM_ENCHANTMENTS = "GetItemEnchantments";
        internal const string CREATE_CUSTOM_SKILL_MAGIC_ITEM = "CreateCustomSkillMagicItem";
        internal const string ROLL_CUSTOM_SKILL_LOOT = "RollCustomSkillLoot";
        internal const string REGISTER_SKILL_BOOK = "RegisterSkillBook";
        internal const string CREATE_CUSTOM_SKILL_BOOK = "CreateCustomSkillBook";

        // Materials
        internal const string REGISTER_MATERIAL = "RegisterMaterial";
        internal const string UPDATE_MATERIAL = "UpdateMaterial";
        internal const string UNREGISTER_MATERIAL = "UnregisterMaterial";
        internal const string APPLY_MATERIAL = "ApplyMaterial";
        internal const string GET_MATERIAL = "GetMaterial";
        internal const string GET_REGISTERED_MATERIALS = "GetRegisteredMaterials";
        internal const string GET_EQUIPPED_CUSTOM_MATERIALS = "GetEquippedCustomMaterials";
        internal const string ROLL_CUSTOM_MATERIAL_LOOT = "RollCustomMaterialLoot";
        internal const string GET_ITEM_MATERIAL = "GetItemMaterial";
        internal const string GET_MATERIALS_BY_TAG = "GetMaterialsByTag";
        internal const string HAS_MATERIAL = "HasMaterial";
        internal const string CAN_MATERIAL_HIT_TARGET = "CanMaterialHitTarget";
        internal const string CREATE_CUSTOM_MATERIAL_ITEM = "CreateCustomMaterialItem";
    }
}
