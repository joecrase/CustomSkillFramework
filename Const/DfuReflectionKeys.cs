namespace CustomSkillFramework
{
    internal static class DfuReflectionKeys
    {
        // EntityEffectManager & MonoBehaviour SendMessage Hooks
        internal const string MSG_ON_NEW_MAGIC_ROUND = "EntityEffectBroker_OnNewMagicRound";
        internal const string MSG_DO_CONSTANT_EFFECTS = "DoConstantEffects";
        internal const string MSG_UPDATE_ENTITY_MODS = "UpdateEntityMods";
        internal const string MSG_START = "Start";
        internal const string MSG_UPDATE = "Update";

        // PlayerEntity Private Fields
        internal const string FIELD_CURRENT_LEVEL_UP_SKILL_SUM = "currentLevelUpSkillSum";
        internal const string FIELD_STARTING_LEVEL_UP_SKILL_SUM = "startingLevelUpSkillSum";
        internal const string FIELD_SKILLS = "skills";

        // DFU UI Windows & Controls Fields / Methods
        internal const string FIELD_SKILLS_ROLLOUT = "skillsRollout";
        internal const string FIELD_ON_USE_SELECTED_ITEM = "OnUseSelectedItem";
        internal const string METHOD_RAISE_ON_ITEM_HOVER_EVENT = "RaiseOnItemHoverEvent";

        // FormulaHelper Override & FPSWeapon Reflection Members
        internal const string FIELD_OVERRIDES = "overrides";
        internal const string MEMBER_PROVIDER = "Provider";
        internal const string MEMBER_FORMULA = "Formula";
        internal const string FIELD_DAMAGE_MOD = "damageMod";
        internal const string FIELD_TO_HIT_MOD = "toHitMod";
        internal const string FIELD_CURRENT_WEAPON_TYPE = "currentWeaponType";
        internal const string FIELD_WEAPON_ANIMS = "weaponAnims";
        internal const string FIELD_SCREEN_WEAPON = "ScreenWeapon";
    }
}
