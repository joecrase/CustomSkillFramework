using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;



namespace CustomSkillFramework
{
    public enum DefenseStackMode
    {
        VanillaParity = 0,
        PerPiece = 1,
        HighestOnly = 2
    }

    public class CustomMaterialDefinition
    {
        public string MaterialId;
        public int MaterialValue;
        public string DisplayName;
        public string TooltipDescription;

        public WeaponMaterialTypes EquivalentTier = WeaponMaterialTypes.Iron;
        public MetalTypes VisualMetalType = MetalTypes.None;

        public int DamageModifier = 0;
        public int ToHitModifier = 0;
        public bool HasExplicitToHitModifier = false;
        public int ArmorRating = 0;

        public float WeaponEnchantmentMultiplier = 0f;
        public float ArmorEnchantmentMultiplier = 0f;
        public bool HasExplicitArmorEnchantmentMultiplier = false;
        public bool CanBeEnchanted = true;

        public bool AllowPoison = true;
        public Poisons ApplyPoisonOnHit = Poisons.None;
        public int PoisonChance = 0;
        public bool BypassPoisonResistance = false;

        public string ApplyEffectOnHit = null;
        public int EffectChance = 0;
        public int EffectMagnitude = 5;
        public int EffectDuration = 1;

        public float ValueMultiplier = 1.0f;
        public float WeightMultiplier = 1.0f;
        public float ConditionMultiplier = 1.0f;
        public float ConditionLossMultiplier = 1.0f;
        public float RepairCostMultiplier = 1.0f;

        public int MinPlayerLevel = 1;
        public float DropWeight = 1.0f;
        public DyeColors DyeColor = DyeColors.Unchanged;

        public bool IgnoreMaterialCheck = false;
        public List<WeaponMaterialTypes> CanHitTiers = new List<WeaponMaterialTypes>();
        public List<string> CanHitTargets = new List<string>();

        public Dictionary<string, int> DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, int> ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, int> DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, int> DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public int FlatDamageReduction = 0;

        public Dictionary<string, int> SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, int> ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public float PoisonDurationMultiplier = 1.0f;

        public DefenseStackMode DefenseStackMode = DefenseStackMode.VanillaParity;
        public int MaxStackBonus = -1;

        public Action<Dictionary<string, object>> OnEquipCallback = null;
        public Action<Dictionary<string, object>> OnUnequipCallback = null;

        public List<string> Tags = new List<string>();
        public List<string> TargetWeaponTags = new List<string>();
        public Dictionary<string, object> CustomProperties = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

        public int EffectiveToHitModifier => HasExplicitToHitModifier ? ToHitModifier : DamageModifier * 10;
        public float EffectiveArmorEnchantmentMultiplier => HasExplicitArmorEnchantmentMultiplier ? ArmorEnchantmentMultiplier : WeaponEnchantmentMultiplier;
    }
}
