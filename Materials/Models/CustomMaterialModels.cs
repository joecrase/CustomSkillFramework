using System;
using System.Collections.Generic;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Controls how defensive bonuses from multiple equipped armor or shield pieces of the
    /// same custom material combine during combat and saving-throw resolution.
    /// </summary>
    public enum DefenseStackMode
    {
        /// <summary>Physical defense applies only to pieces protecting the struck body part; elemental defense stacks per piece.</summary>
        VanillaParity = 0,

        /// <summary>Every unbroken equipped piece of this material contributes its defense bonus regardless of hit location.</summary>
        PerPiece = 1,

        /// <summary>Only the single strongest equipped piece of this material contributes its defense bonus.</summary>
        HighestOnly = 2
    }

    /// <summary>
    /// Declarative schema for a registered custom weapon and armor material, serialized via
    /// <see cref="DefinitionFieldMapper{T}"/> across ModMessages and save-game fallbacks.
    /// </summary>
    /// <seealso cref="CustomMaterialRegistry"/>
    /// <seealso cref="DefenseStackMode"/>
    public class CustomMaterialDefinition
    {
        [DefinitionField(SaveFallback = true)]
        public string MaterialId;

        [DefinitionField(SaveFallback = true)]
        public int MaterialValue;

        [DefinitionField(SaveFallback = true, RequireNonEmptyString = true)]
        public string DisplayName;

        [DefinitionField(SaveFallback = true)]
        public string TooltipDescription;

        [DefinitionField(SaveFallback = true)]
        public string WeaponTooltipDescription;

        [DefinitionField(SaveFallback = true)]
        public string ArmorTooltipDescription;

        [DefinitionField(SaveFallback = true)]
        public WeaponMaterialTypes EquivalentTier = WeaponMaterialTypes.Iron;

        [DefinitionField]
        public MetalTypes VisualMetalType = MetalTypes.None;

        [DefinitionField(SaveFallback = true)]
        public string WeaponTintColor = string.Empty;

        [DefinitionField(SaveFallback = true, AliasKeys = new[] { MaterialDefinitionKeys.ITEM_TINT_COLOR, MaterialDefinitionKeys.ARMOR_TINT_COLOR })]
        public string MetalTintColor = string.Empty;

        [DefinitionField(SaveFallback = true)]
        public string VanillaArmorTintColor = string.Empty;

        [DefinitionField(SaveFallback = true)]
        public string CapArmorTintColor = string.Empty;

        [DefinitionField(SaveFallback = true)]
        public string LeatherTintColor = string.Empty;

        [DefinitionField(AliasKeys = new[]
        {
            MaterialDefinitionKeys.ALIAS_ARMOR_MATERIAL_TYPES,
            MaterialDefinitionKeys.ALIAS_VISUAL_ARMOR_TYPE,
            MaterialDefinitionKeys.ALIAS_ARMOR_MATERIAL_TYPE
        })]
        public List<string> VisualArmorTypes = new List<string>();

        [DefinitionField(SaveFallback = true)]
        public int ArmorVariant = -1;

        [DefinitionField(AliasKeys = new[] { MaterialDefinitionKeys.ALIAS_ARMOR_VARIANT_LIST })]
        public List<int> ArmorVariants = new List<int>();

        [DefinitionField(SaveFallback = true)]
        public int DamageModifier = 0;

        [DefinitionField(SaveFallback = true, ExplicitFlagField = nameof(HasExplicitToHitModifier), ExportGetterName = nameof(EffectiveToHitModifier))]
        public int ToHitModifier = 0;

        [DefinitionField(SaveFallback = true)]
        public bool HasExplicitToHitModifier = false;

        [DefinitionField(SaveFallback = true)]
        public int? SvaToHitModifier = null;

        [DefinitionField(SaveFallback = true)]
        public int ArmorRating = 0;

        [DefinitionField(SaveFallback = true)]
        public int ShieldArmorRating = 0;

        [DefinitionField(SaveFallback = true)]
        public float WeaponEnchantmentMultiplier = 0f;

        [DefinitionField(SaveFallback = true, ExplicitFlagField = nameof(HasExplicitArmorEnchantmentMultiplier), ExportGetterName = nameof(EffectiveArmorEnchantmentMultiplier))]
        public float ArmorEnchantmentMultiplier = 0f;

        [DefinitionField(SaveFallback = true)]
        public bool HasExplicitArmorEnchantmentMultiplier = false;

        [DefinitionField(SaveFallback = true)]
        public bool CanBeEnchanted = true;

        [DefinitionField(SaveFallback = true)]
        public bool AllowPoison = true;

        [DefinitionField]
        public Poisons ApplyPoisonOnHit = Poisons.None;

        [DefinitionField(MinInt = 0, MaxInt = 100)]
        public int PoisonChance = 0;

        [DefinitionField]
        public bool BypassPoisonResistance = false;

        [DefinitionField(SaveFallback = true)]
        public string ApplyEffectOnHit = null;

        [DefinitionField(SaveFallback = true, MinInt = 0, MaxInt = 100)]
        public int EffectChance = 0;

        [DefinitionField(SaveFallback = true)]
        public int EffectMagnitude = 5;

        [DefinitionField(SaveFallback = true)]
        public int EffectDuration = 1;

        [DefinitionField(SaveFallback = true)]
        public List<CustomMaterialOnHitEffect> OnHitEffects = new List<CustomMaterialOnHitEffect>();

        [DefinitionField(SaveFallback = true)]
        public List<CustomMaterialEquippedEffect> EquippedEffects = new List<CustomMaterialEquippedEffect>();

        [DefinitionField(SaveFallback = true, MinFloat = 0.0001f)]
        public float ValueMultiplier = 1.0f;

        [DefinitionField(SaveFallback = true, MinFloat = 0.0001f)]
        public float WeightMultiplier = 1.0f;

        [DefinitionField(SaveFallback = true, MinFloat = 0.0001f)]
        public float ConditionMultiplier = 1.0f;

        [DefinitionField(SaveFallback = true, MinFloat = 0f)]
        public float ConditionLossMultiplier = 1.0f;

        [DefinitionField(SaveFallback = true, MinFloat = 0f, ExplicitFlagField = nameof(HasExplicitWeaponConditionLossMultiplier), ExportGetterName = nameof(EffectiveWeaponConditionLossMultiplier))]
        public float WeaponConditionLossMultiplier = 1.0f;

        [DefinitionField(SaveFallback = true)]
        public bool HasExplicitWeaponConditionLossMultiplier = false;

        [DefinitionField(SaveFallback = true)]
        public Dictionary<string, float> ConditionLossMultiplierVsWeaponType = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

        [DefinitionField(SaveFallback = true)]
        public Dictionary<string, float> ConditionLossMultiplierVsElement = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

        [DefinitionField(SaveFallback = true, MinFloat = 0f)]
        public float RepairCostMultiplier = 1.0f;

        [DefinitionField(SaveFallback = true, MinFloat = 0f)]
        public float SpellCostPenaltyMultiplier = 1.0f;

        [DefinitionField(SaveFallback = true)]
        public bool CanBeRepaired = true;

        [DefinitionField(SaveFallback = true)]
        public string UnrepairableMessage = null;

        [DefinitionField(MinInt = 1)]
        public int MinPlayerLevel = 1;

        [DefinitionField(MinFloat = 0f)]
        public float DropWeight = 1.0f;

        [DefinitionField]
        public bool AllowLoot = true;

        [DefinitionField]
        public bool AllowShops = true;

        [DefinitionField(AliasKeys = new[] { MaterialDefinitionKeys.DYE_COLOR })]
        public DyeColors MetalDyeColor = DyeColors.Unchanged;

        [DefinitionField]
        public DyeColors LeatherDyeColor = DyeColors.Unchanged;

        [DefinitionField(SaveFallback = true)]
        public bool IgnoreMaterialCheck = false;

        [DefinitionField]
        public List<WeaponMaterialTypes> CanHitTiers = new List<WeaponMaterialTypes>();

        [DefinitionField]
        public List<string> CanHitTargets = new List<string>();

        [DefinitionField(AliasKeys = new[] { MaterialDefinitionKeys.ALIAS_DAMAGE_VS_GROUP })]
        public Dictionary<string, int> DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        [DefinitionField(AliasKeys = new[] { MaterialDefinitionKeys.ALIAS_TO_HIT_VS_GROUP })]
        public Dictionary<string, int> ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        [DefinitionField(AliasKeys = new[] { MaterialDefinitionKeys.ALIAS_DEFENSE_TO_HIT_VS_GROUP })]
        public Dictionary<string, int> DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        [DefinitionField(AliasKeys = new[] { MaterialDefinitionKeys.ALIAS_DAMAGE_REDUCTION_VS_GROUP })]
        public Dictionary<string, int> DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        [DefinitionField(AliasKeys = new[] { MaterialDefinitionKeys.ALIAS_DEFENSE_TO_HIT_VS_DAMAGE_TYPE })]
        public Dictionary<string, int> DefenseToHitVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        [DefinitionField(AliasKeys = new[] { MaterialDefinitionKeys.ALIAS_DAMAGE_REDUCTION_VS_DAMAGE_TYPE })]
        public Dictionary<string, int> DamageReductionVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        [DefinitionField]
        public Dictionary<string, int> DefenseToHitVsMaterial = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        [DefinitionField]
        public Dictionary<string, int> DamageReductionVsMaterial = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        [DefinitionField(SaveFallback = true)]
        public int FlatDamageReduction = 0;

        [DefinitionField]
        public Dictionary<string, int> SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        [DefinitionField(SaveFallback = true)]
        public Dictionary<string, float> DamageMultiplierVsTarget = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

        [DefinitionField(SaveFallback = true)]
        public Dictionary<string, float> DamageMultiplierVsWeaponType = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

        [DefinitionField]
        public Dictionary<string, int> ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        [DefinitionField(SaveFallback = true)]
        public Dictionary<string, float> ElementalDamageMultiplier = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

        [DefinitionField(SaveFallback = true, MinFloat = 0f)]
        public float PoisonDurationMultiplier = 1.0f;

        [DefinitionField(SaveFallback = true, ExportAsString = true)]
        public DefenseStackMode DefenseStackMode = DefenseStackMode.VanillaParity;

        [DefinitionField(SaveFallback = true)]
        public int MaxStackBonus = -1;

        [DefinitionField]
        public Action<Dictionary<string, object>> OnEquipCallback = null;

        [DefinitionField]
        public Action<Dictionary<string, object>> OnUnequipCallback = null;

        [DefinitionField]
        public List<string> Tags = new List<string>();

        [DefinitionField]
        public List<string> TargetWeaponTags = new List<string>();

        [DefinitionField]
        public List<string> TargetArmorTags = new List<string>();

        [DefinitionField]
        public List<string> ExcludeWeaponTags = new List<string>();

        [DefinitionField]
        public List<string> ExcludeArmorTags = new List<string>();

        [DefinitionField]
        public Dictionary<string, object> CustomProperties = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

        [NonSerialized]
        internal bool IsFallback = false;

        /// <summary>Gets the explicit <see cref="ToHitModifier"/> or DFU's default <c>DamageModifier * 10</c> parity value.</summary>
        public int EffectiveToHitModifier => HasExplicitToHitModifier ? ToHitModifier : DamageModifier * 10;

        /// <summary>Gets the explicit <see cref="ArmorEnchantmentMultiplier"/> or falls back to <see cref="WeaponEnchantmentMultiplier"/>.</summary>
        public float EffectiveArmorEnchantmentMultiplier => HasExplicitArmorEnchantmentMultiplier ? ArmorEnchantmentMultiplier : WeaponEnchantmentMultiplier;

        /// <summary>Gets the explicit <see cref="WeaponConditionLossMultiplier"/> or falls back to <see cref="ConditionLossMultiplier"/>.</summary>
        public float EffectiveWeaponConditionLossMultiplier => HasExplicitWeaponConditionLossMultiplier ? WeaponConditionLossMultiplier : ConditionLossMultiplier;

        /// <summary>Returns <see cref="UnrepairableMessage"/> when set, or the default unrepairable prompt.</summary>
        public string GetEffectiveUnrepairableMessage()
        {
            return !string.IsNullOrWhiteSpace(UnrepairableMessage)
                ? UnrepairableMessage
                : "This item cannot be repaired.";
        }
    }
}
