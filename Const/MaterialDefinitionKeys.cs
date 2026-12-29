namespace CustomSkillFramework
{
    internal static class MaterialDefinitionKeys
    {
        // Identity & Visuals
        internal const string MATERIAL_ID = "MaterialId";
        internal const string MATERIAL_VALUE = "MaterialValue";
        internal const string DISPLAY_NAME = "DisplayName";
        internal const string TOOLTIP_DESCRIPTION = "TooltipDescription";
        internal const string WEAPON_TOOLTIP_DESCRIPTION = "WeaponTooltipDescription";
        internal const string ARMOR_TOOLTIP_DESCRIPTION = "ArmorTooltipDescription";
        internal const string EQUIVALENT_TIER = "EquivalentTier";
        internal const string VISUAL_METAL_TYPE = "VisualMetalType";
        internal const string WEAPON_TINT_COLOR = "WeaponTintColor";
        internal const string METAL_TINT_COLOR = "MetalTintColor";
        internal const string METAL_DYE_COLOR = "MetalDyeColor";
        internal const string LEATHER_TINT_COLOR = "LeatherTintColor";
        internal const string LEATHER_DYE_COLOR = "LeatherDyeColor";
        internal const string VISUAL_ARMOR_TYPES = "VisualArmorTypes";
        internal const string ARMOR_VARIANT = "ArmorVariant";
        internal const string ARMOR_VARIANTS = "ArmorVariants";

        // Offense & Target Penetration
        internal const string DAMAGE_MODIFIER = "DamageModifier";
        internal const string TO_HIT_MODIFIER = "ToHitModifier";
        internal const string EFFECTIVE_TO_HIT_MODIFIER = "EffectiveToHitModifier";
        internal const string SVA_TO_HIT_MODIFIER = "SvaToHitModifier";
        internal const string IGNORE_MATERIAL_CHECK = "IgnoreMaterialCheck";
        internal const string CAN_HIT_TIERS = "CanHitTiers";
        internal const string CAN_HIT_TARGETS = "CanHitTargets";
        internal const string DAMAGE_VS_TARGET = "DamageVsTarget";
        internal const string TO_HIT_VS_TARGET = "ToHitVsTarget";

        // Offense & Target Penetration (Multipliers)
        internal const string DAMAGE_MULTIPLIER_VS_TARGET = "DamageMultiplierVsTarget";

        // Defense, Resistances & Stacking
        internal const string ARMOR_RATING = "ArmorRating";
        internal const string SHIELD_ARMOR_RATING = "ShieldArmorRating";
        internal const string FLAT_DAMAGE_REDUCTION = "FlatDamageReduction";
        internal const string DEFENSE_TO_HIT_VS_TARGET = "DefenseToHitVsTarget";
        internal const string DAMAGE_REDUCTION_VS_TARGET = "DamageReductionVsTarget";
        internal const string DEFENSE_TO_HIT_VS_WEAPON_TYPE = "DefenseToHitVsWeaponType";
        internal const string DAMAGE_REDUCTION_VS_WEAPON_TYPE = "DamageReductionVsWeaponType";
        internal const string DAMAGE_MULTIPLIER_VS_WEAPON_TYPE = "DamageMultiplierVsWeaponType";
        internal const string DEFENSE_TO_HIT_VS_MATERIAL = "DefenseToHitVsMaterial";
        internal const string DAMAGE_REDUCTION_VS_MATERIAL = "DamageReductionVsMaterial";
        internal const string SAVING_THROW_MODIFIERS = "SavingThrowModifiers";
        internal const string ELEMENTAL_DAMAGE_REDUCTION = "ElementalDamageReduction";
        internal const string ELEMENTAL_DAMAGE_MULTIPLIER = "ElementalDamageMultiplier";
        internal const string POISON_DURATION_MULTIPLIER = "PoisonDurationMultiplier";
        internal const string DEFENSE_STACK_MODE = "DefenseStackMode";
        internal const string MAX_STACK_BONUS = "MaxStackBonus";

        // Enchanting, Poison & On-Hit Effects
        internal const string WEAPON_ENCHANTMENT_MULTIPLIER = "WeaponEnchantmentMultiplier";
        internal const string ARMOR_ENCHANTMENT_MULTIPLIER = "ArmorEnchantmentMultiplier";
        internal const string EFFECTIVE_ARMOR_ENCHANTMENT_MULTIPLIER = "EffectiveArmorEnchantmentMultiplier";
        internal const string CAN_BE_ENCHANTED = "CanBeEnchanted";
        internal const string ALLOW_POISON = "AllowPoison";
        internal const string APPLY_POISON_ON_HIT = "ApplyPoisonOnHit";
        internal const string POISON_CHANCE = "PoisonChance";
        internal const string BYPASS_POISON_RESISTANCE = "BypassPoisonResistance";
        internal const string APPLY_EFFECT_ON_HIT = "ApplyEffectOnHit";
        internal const string EFFECT_CHANCE = "EffectChance";
        internal const string EFFECT_MAGNITUDE = "EffectMagnitude";
        internal const string EFFECT_DURATION = "EffectDuration";
        internal const string ON_HIT_EFFECTS = "OnHitEffects";
        internal const string EQUIPPED_EFFECTS = "EquippedEffects";
        internal const string EFFECT_ENTRY_KEY = "EffectKey";
        internal const string EFFECT_ENTRY_CHANCE = "Chance";
        internal const string EFFECT_ENTRY_MAGNITUDE = "Magnitude";
        internal const string EFFECT_ENTRY_DURATION = "Duration";
        internal const string EFFECT_ENTRY_BYPASS_SAVING_THROWS = "BypassSavingThrows";
        internal const string EFFECT_ENTRY_REQUIRE_WIELDED = "RequireWielded";
        internal const string EFFECT_ENTRY_STACK_ACROSS_PIECES = "StackAcrossPieces";

        // Economy, Durability & Loot
        internal const string VALUE_MULTIPLIER = "ValueMultiplier";
        internal const string WEIGHT_MULTIPLIER = "WeightMultiplier";
        internal const string CONDITION_MULTIPLIER = "ConditionMultiplier";
        internal const string CONDITION_LOSS_MULTIPLIER = "ConditionLossMultiplier";
        internal const string WEAPON_CONDITION_LOSS_MULTIPLIER = "WeaponConditionLossMultiplier";
        internal const string EFFECTIVE_WEAPON_CONDITION_LOSS_MULTIPLIER = "EffectiveWeaponConditionLossMultiplier";
        internal const string CONDITION_LOSS_MULTIPLIER_VS_WEAPON_TYPE = "ConditionLossMultiplierVsWeaponType";
        internal const string CONDITION_LOSS_MULTIPLIER_VS_ELEMENT = "ConditionLossMultiplierVsElement";
        internal const string REPAIR_COST_MULTIPLIER = "RepairCostMultiplier";
        internal const string SPELL_COST_PENALTY_MULTIPLIER = "SpellCostPenaltyMultiplier";
        internal const string CAN_BE_REPAIRED = "CanBeRepaired";
        internal const string UNREPAIRABLE_MESSAGE = "UnrepairableMessage";
        internal const string MIN_PLAYER_LEVEL = "MinPlayerLevel";
        internal const string DROP_WEIGHT = "DropWeight";
        internal const string ALLOW_LOOT = "AllowLoot";
        internal const string ALLOW_SHOPS = "AllowShops";

        // Callbacks & Metadata
        internal const string ON_EQUIP_CALLBACK = "OnEquipCallback";
        internal const string ON_UNEQUIP_CALLBACK = "OnUnequipCallback";
        internal const string TAGS = "Tags";
        internal const string TARGET_WEAPON_TAGS = "TargetWeaponTags";
        internal const string TARGET_ARMOR_TAGS = "TargetArmorTags";
        internal const string EXCLUDE_WEAPON_TAGS = "ExcludeWeaponTags";
        internal const string EXCLUDE_ARMOR_TAGS = "ExcludeArmorTags";
        internal const string CUSTOM_PROPERTIES = "CustomProperties";

        // Explicit-Flag Fields
        internal const string HAS_EXPLICIT_TO_HIT_MODIFIER = "HasExplicitToHitModifier";
        internal const string HAS_EXPLICIT_ARMOR_ENCHANTMENT_MULTIPLIER = "HasExplicitArmorEnchantmentMultiplier";
        internal const string HAS_EXPLICIT_WEAPON_CONDITION_LOSS_MULTIPLIER = "HasExplicitWeaponConditionLossMultiplier";

        // Schema Field Aliases
        internal const string ITEM_TINT_COLOR = "ItemTintColor";
        internal const string ARMOR_TINT_COLOR = "ArmorTintColor";
        internal const string DYE_COLOR = "DyeColor";
        internal const string ALIAS_ARMOR_MATERIAL_TYPES = "ArmorMaterialTypes";
        internal const string ALIAS_VISUAL_ARMOR_TYPE = "VisualArmorType";
        internal const string ALIAS_ARMOR_MATERIAL_TYPE = "ArmorMaterialType";
        internal const string ALIAS_ARMOR_VARIANT_LIST = "ArmorVariantList";
        internal const string ALIAS_DAMAGE_VS_GROUP = "DamageVsGroup";
        internal const string ALIAS_TO_HIT_VS_GROUP = "ToHitVsGroup";
        internal const string ALIAS_DEFENSE_TO_HIT_VS_GROUP = "DefenseToHitVsGroup";
        internal const string ALIAS_DAMAGE_REDUCTION_VS_GROUP = "DamageReductionVsGroup";
        internal const string ALIAS_DEFENSE_TO_HIT_VS_DAMAGE_TYPE = "DefenseToHitVsDamageType";
        internal const string ALIAS_DAMAGE_REDUCTION_VS_DAMAGE_TYPE = "DamageReductionVsDamageType";
    }
}

