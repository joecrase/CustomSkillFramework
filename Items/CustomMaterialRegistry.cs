using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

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

    public static class CustomMaterialRegistry
    {
        public const int MinCustomMaterialValue = 10;
        public const int AutoHashBaseOffset = 1000;

        private static readonly Dictionary<string, CustomMaterialDefinition> byId =
            new Dictionary<string, CustomMaterialDefinition>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<int, CustomMaterialDefinition> byValue =
            new Dictionary<int, CustomMaterialDefinition>();

        private struct EquippedMaterialRecord
        {
            public ulong ItemUid;
            public string MaterialId;
            public int MaterialValue;
            public DaggerfallUnityItem Item;
            public int[] AppliedArmorDeltas;
        }

        private static readonly Dictionary<ulong, EquippedMaterialRecord> equippedCustomMaterials =
            new Dictionary<ulong, EquippedMaterialRecord>();

        private struct DefenseMaterialAccumulator
        {
            public CustomMaterialDefinition Material;
            public int TotalValue;
            public int MaxPositive;
            public int MinNegative;
        }

        private struct PoisonDurationAccumulator
        {
            public CustomMaterialDefinition Material;
            public float Product;
            public float Extreme;
        }

        private static readonly Dictionary<int, string> localizedEnemyNameCache =
            new Dictionary<int, string>();

        private static readonly List<DaggerfallUnityItem> reusableEquippedItems =
            new List<DaggerfallUnityItem>(16);

        private static readonly HashSet<ulong> reusableSeenUids =
            new HashSet<ulong>();

        private static readonly List<DaggerfallUnityItem> reusableBodyPartItems =
            new List<DaggerfallUnityItem>(4);

        private static readonly Dictionary<string, DefenseMaterialAccumulator> reusableDefenseAccumulators =
            new Dictionary<string, DefenseMaterialAccumulator>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, PoisonDurationAccumulator> reusablePoisonAccumulators =
            new Dictionary<string, PoisonDurationAccumulator>(StringComparer.OrdinalIgnoreCase);

        private static bool isRepairHooked = false;
        private static DaggerfallUnityItem lastHoveredRepairItem = null;

        public static IReadOnlyDictionary<string, CustomMaterialDefinition> DefinitionsById => byId;

        public static IReadOnlyDictionary<int, CustomMaterialDefinition> DefinitionsByValue => byValue;
        public static bool HasAnyMaterials => byId.Count > 0;

        public static void InitializeRepairHook()
        {
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.InitializeRepairHook: enter (alreadyHooked={isRepairHooked}).");
            if (isRepairHooked)
            {
                CustomSkillFrameworkMod.LogTrace("CustomMaterialRegistry.InitializeRepairHook: early exit (already initialized).");
                return;
            }

            WindowRouter.OnWindowPushed<DaggerfallTradeWindow>(AttachTradeRepairHoverTracker);
            WindowRouter.OnWindowPushed<DaggerfallInventoryWindow>(AttachInventoryRepairHoverTracker);
            isRepairHooked = true;
            CustomSkillFrameworkMod.LogTrace("CustomMaterialRegistry.InitializeRepairHook: exit (initialized=true).");
        }

        private static void AttachTradeRepairHoverTracker(DaggerfallTradeWindow tradeWindow)
        {
            if (tradeWindow == null)
                return;

            lastHoveredRepairItem = null;
            tradeWindow.OnItemHover -= OnRepairWindowItemHover;
            tradeWindow.OnItemHover += OnRepairWindowItemHover;
        }

        private static void AttachInventoryRepairHoverTracker(DaggerfallInventoryWindow invWindow)
        {
            if (invWindow == null)
                return;

            invWindow.OnItemHover -= OnRepairItemHover;
            invWindow.OnItemHover += OnRepairItemHover;
        }

        private static void OnRepairWindowItemHover(DaggerfallUnityItem item, DaggerfallInventoryWindow.ItemHoverLocation loc)
        {
            if (item != null)
                lastHoveredRepairItem = item;
        }

        private static void OnRepairItemHover(DaggerfallUnityItem item, DaggerfallInventoryWindow.ItemHoverLocation loc)
        {
            if (item != null)
                lastHoveredRepairItem = item;
        }

        public static DaggerfallUnityItem GetActiveRepairItemContext()
        {
            IUserInterfaceWindow top = DaggerfallUI.UIManager?.TopWindow;
            if (top is DaggerfallTradeWindow || top is DaggerfallInventoryWindow)
                return lastHoveredRepairItem;
            return null;
        }


        public static int ComputeDeterministicMaterialValue(string materialId)
        {
            if (string.IsNullOrWhiteSpace(materialId))
                return 0;

            string normalized = materialId.Trim().ToLowerInvariant();
            unchecked
            {
                uint hash = 2166136261u;
                for (int i = 0; i < normalized.Length; i++)
                {
                    hash ^= normalized[i];
                    hash *= 16777619u;
                }
                int offset = (int)(hash & 0x3FFFFFFFu);
                return AutoHashBaseOffset + offset;
            }
        }

        public static bool RegisterMaterial(CustomMaterialDefinition def)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.RegisterMaterial: enter (MaterialId='{def?.MaterialId ?? "null"}', MaterialValue={def?.MaterialValue ?? 0}).");

            if (def == null || string.IsNullOrWhiteSpace(def.MaterialId))
            {
                Debug.LogWarning("[CustomSkillFramework] RegisterMaterial rejected: null or empty MaterialId.");
                CustomSkillFrameworkMod.LogTrace("CustomMaterialRegistry.RegisterMaterial: early exit (null or empty MaterialId).");
                return false;
            }

            def.MaterialId = def.MaterialId.Trim();

            if (def.MaterialValue == 0)
            {
                int candidate = ComputeDeterministicMaterialValue(def.MaterialId);
                while (byValue.TryGetValue(candidate, out CustomMaterialDefinition existingVal) &&
                       !string.Equals(existingVal.MaterialId, def.MaterialId, StringComparison.OrdinalIgnoreCase))
                {
                    candidate++;
                }
                def.MaterialValue = candidate;
            }
            else if (def.MaterialValue < MinCustomMaterialValue)
            {
                Debug.LogWarning($"[CustomSkillFramework] RegisterMaterial rejected: MaterialValue ({def.MaterialValue}) for '{def.MaterialId}' must be >= {MinCustomMaterialValue} (0..9 are reserved for vanilla materials).");
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.RegisterMaterial: early exit (MaterialValue={def.MaterialValue} < {MinCustomMaterialValue}).");
                return false;
            }

            if (string.IsNullOrWhiteSpace(def.DisplayName))
                def.DisplayName = def.MaterialId;

            if (def.DropWeight < 0f || float.IsNaN(def.DropWeight) || float.IsInfinity(def.DropWeight))
                def.DropWeight = 1.0f;

            if (def.MinPlayerLevel < 1)
                def.MinPlayerLevel = 1;

            if (def.ValueMultiplier <= 0f || float.IsNaN(def.ValueMultiplier) || float.IsInfinity(def.ValueMultiplier))
                def.ValueMultiplier = 1.0f;

            if (def.WeightMultiplier <= 0f || float.IsNaN(def.WeightMultiplier) || float.IsInfinity(def.WeightMultiplier))
                def.WeightMultiplier = 1.0f;

            if (def.ConditionMultiplier <= 0f || float.IsNaN(def.ConditionMultiplier) || float.IsInfinity(def.ConditionMultiplier))
                def.ConditionMultiplier = 1.0f;
            if (def.ConditionLossMultiplier < 0f || float.IsNaN(def.ConditionLossMultiplier) || float.IsInfinity(def.ConditionLossMultiplier))
                def.ConditionLossMultiplier = 1.0f;
            if (def.RepairCostMultiplier < 0f || float.IsNaN(def.RepairCostMultiplier) || float.IsInfinity(def.RepairCostMultiplier))
                def.RepairCostMultiplier = 1.0f;
            if (def.PoisonDurationMultiplier < 0f || float.IsNaN(def.PoisonDurationMultiplier) || float.IsInfinity(def.PoisonDurationMultiplier))
                def.PoisonDurationMultiplier = 1.0f;
            def.PoisonChance = Mathf.Clamp(def.PoisonChance, 0, 100);
            def.EffectChance = Mathf.Clamp(def.EffectChance, 0, 100);
            bool replaced = false;
            if (byId.TryGetValue(def.MaterialId, out CustomMaterialDefinition oldById))
            {
                byValue.Remove(oldById.MaterialValue);
                replaced = true;
            }
            if (byValue.TryGetValue(def.MaterialValue, out CustomMaterialDefinition oldByVal))
            {
                byId.Remove(oldByVal.MaterialId);
                replaced = true;
            }
            if (replaced)
            {
                Debug.LogWarning($"[CustomSkillFramework] Custom material '{def.MaterialId}' (MaterialValue={def.MaterialValue}) replaced an existing definition.");
            }
            byId[def.MaterialId] = def;
            byValue[def.MaterialValue] = def;
            CustomMaterialFormulaHooks.EnsureOverridesInstalled();
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.RegisterMaterial: exit (MaterialId='{def.MaterialId}', MaterialValue={def.MaterialValue}, DisplayName='{def.DisplayName}', replaced={replaced}, result=true).");
            return true;
        }
        public static bool RegisterMaterialFromDictionary(Dictionary<string, object> dict)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.RegisterMaterialFromDictionary: enter (keys={dict?.Count ?? 0}).");
            if (dict == null)
            {
                Debug.LogWarning("[CustomSkillFramework] RegisterMaterial rejected: null payload.");
                CustomSkillFrameworkMod.LogTrace("CustomMaterialRegistry.RegisterMaterialFromDictionary: early exit (null dict).");
                return false;
            }
            string materialId = ModPayloadMapper.GetString(dict, "MaterialId", null);
            if (string.IsNullOrWhiteSpace(materialId))
            {
                Debug.LogWarning("[CustomSkillFramework] RegisterMaterial rejected: missing or empty 'MaterialId'.");
                CustomSkillFrameworkMod.LogTrace("CustomMaterialRegistry.RegisterMaterialFromDictionary: early exit (missing MaterialId).");
                return false;
            }
            var def = new CustomMaterialDefinition
            {
                MaterialId = materialId,
                MaterialValue = ModPayloadMapper.GetInt(dict, "MaterialValue", 0),
                DisplayName = ModPayloadMapper.GetString(dict, "DisplayName", null),
                TooltipDescription = ModPayloadMapper.GetString(dict, "TooltipDescription", null),
                EquivalentTier = ModPayloadMapper.ParseEnum(dict, "EquivalentTier", WeaponMaterialTypes.Iron),
                VisualMetalType = ModPayloadMapper.ParseEnum(dict, "VisualMetalType", MetalTypes.None),
                DamageModifier = ModPayloadMapper.GetInt(dict, "DamageModifier", 0),
                ToHitModifier = ModPayloadMapper.GetInt(dict, "ToHitModifier", 0),
                HasExplicitToHitModifier = dict.ContainsKey("ToHitModifier") && dict["ToHitModifier"] != null,
                ArmorRating = ModPayloadMapper.GetInt(dict, "ArmorRating", 0),
                WeaponEnchantmentMultiplier = ModPayloadMapper.GetFloat(dict, "WeaponEnchantmentMultiplier", 0f),
                ArmorEnchantmentMultiplier = ModPayloadMapper.GetFloat(dict, "ArmorEnchantmentMultiplier", 0f),
                HasExplicitArmorEnchantmentMultiplier = dict.ContainsKey("ArmorEnchantmentMultiplier") && dict["ArmorEnchantmentMultiplier"] != null,
                CanBeEnchanted = ModPayloadMapper.GetBool(dict, "CanBeEnchanted", true),
                AllowPoison = ModPayloadMapper.GetBool(dict, "AllowPoison", true),
                ApplyPoisonOnHit = ModPayloadMapper.ParseEnum(dict, "ApplyPoisonOnHit", Poisons.None),
                PoisonChance = ModPayloadMapper.GetInt(dict, "PoisonChance", 0),
                BypassPoisonResistance = ModPayloadMapper.GetBool(dict, "BypassPoisonResistance", false),
                ApplyEffectOnHit = ModPayloadMapper.GetString(dict, "ApplyEffectOnHit", null),
                EffectChance = ModPayloadMapper.GetInt(dict, "EffectChance", 0),
                EffectMagnitude = ModPayloadMapper.GetInt(dict, "EffectMagnitude", 5),
                EffectDuration = ModPayloadMapper.GetInt(dict, "EffectDuration", 1),
                ValueMultiplier = ModPayloadMapper.GetFloat(dict, "ValueMultiplier", 1.0f),
                WeightMultiplier = ModPayloadMapper.GetFloat(dict, "WeightMultiplier", 1.0f),
                ConditionMultiplier = ModPayloadMapper.GetFloat(dict, "ConditionMultiplier", 1.0f),
                ConditionLossMultiplier = ModPayloadMapper.GetFloat(dict, "ConditionLossMultiplier", 1.0f),
                RepairCostMultiplier = ModPayloadMapper.GetFloat(dict, "RepairCostMultiplier", 1.0f),
                MinPlayerLevel = ModPayloadMapper.GetInt(dict, "MinPlayerLevel", 1),
                DropWeight = ModPayloadMapper.GetFloat(dict, "DropWeight", 1.0f),
                DyeColor = ModPayloadMapper.ParseEnum(dict, "DyeColor", DyeColors.Unchanged),
                IgnoreMaterialCheck = ModPayloadMapper.GetBool(dict, "IgnoreMaterialCheck", false),
                FlatDamageReduction = ModPayloadMapper.GetInt(dict, "FlatDamageReduction", 0),
                PoisonDurationMultiplier = ModPayloadMapper.GetFloat(dict, "PoisonDurationMultiplier", 1.0f),
                DefenseStackMode = ModPayloadMapper.ParseEnum(dict, "DefenseStackMode", DefenseStackMode.VanillaParity),
                MaxStackBonus = ModPayloadMapper.GetInt(dict, "MaxStackBonus", -1)
            };
            ParseTierList(dict, "CanHitTiers", def.CanHitTiers);
            ParseStringList(dict, "CanHitTargets", def.CanHitTargets);
            ParseStringList(dict, "Tags", def.Tags);
            ParseStringList(dict, "TargetWeaponTags", def.TargetWeaponTags);
            ParseIntDictionary(dict, "DamageVsTarget", def.DamageVsTarget);
            ParseIntDictionary(dict, "DamageVsGroup", def.DamageVsTarget);
            ParseIntDictionary(dict, "ToHitVsTarget", def.ToHitVsTarget);
            ParseIntDictionary(dict, "ToHitVsGroup", def.ToHitVsTarget);
            ParseIntDictionary(dict, "DefenseToHitVsTarget", def.DefenseToHitVsTarget);
            ParseIntDictionary(dict, "DefenseToHitVsGroup", def.DefenseToHitVsTarget);
            ParseIntDictionary(dict, "DamageReductionVsTarget", def.DamageReductionVsTarget);
            ParseIntDictionary(dict, "DamageReductionVsGroup", def.DamageReductionVsTarget);
            ParseIntDictionary(dict, "SavingThrowModifiers", def.SavingThrowModifiers);
            ParseIntDictionary(dict, "ElementalDamageReduction", def.ElementalDamageReduction);
            if (dict.TryGetValue("OnEquipCallback", out object onEquipObj) && onEquipObj is Action<Dictionary<string, object>> onEquipCb)
                def.OnEquipCallback = onEquipCb;
            if (dict.TryGetValue("OnUnequipCallback", out object onUnequipObj) && onUnequipObj is Action<Dictionary<string, object>> onUnequipCb)
                def.OnUnequipCallback = onUnequipCb;
            if (dict.TryGetValue("CustomProperties", out object customPropsObj) && customPropsObj is Dictionary<string, object> customProps)
            {
                foreach (var kvp in customProps)
                    def.CustomProperties[kvp.Key] = kvp.Value;
            }
            bool ok = RegisterMaterial(def);
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.RegisterMaterialFromDictionary: exit (MaterialId='{materialId}', result={ok}).");
            return ok;
        }
        public static bool UpdateMaterialFromDictionary(Dictionary<string, object> dict)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.UpdateMaterialFromDictionary: enter (keys={dict?.Count ?? 0}).");
            if (dict == null)
            {
                Debug.LogWarning("[CustomSkillFramework] UpdateMaterial rejected: null payload.");
                CustomSkillFrameworkMod.LogTrace("CustomMaterialRegistry.UpdateMaterialFromDictionary: early exit (null dict).");
                return false;
            }
            CustomMaterialDefinition def = null;
            string idQuery = ModPayloadMapper.GetString(dict, "MaterialId", null);
            if (!string.IsNullOrWhiteSpace(idQuery))
            {
                byId.TryGetValue(idQuery.Trim(), out def);
            }
            else if (dict.TryGetValue("MaterialValue", out object valObj) && valObj != null)
            {
                byValue.TryGetValue(Convert.ToInt32(valObj), out def);
            }
            if (def == null)
            {
                Debug.LogWarning("[CustomSkillFramework] UpdateMaterial rejected: target material not found.");
                CustomSkillFrameworkMod.LogTrace("CustomMaterialRegistry.UpdateMaterialFromDictionary: early exit (target material not found).");
                return false;
            }
            if (dict.ContainsKey("DisplayName"))
            {
                string dn = ModPayloadMapper.GetString(dict, "DisplayName", null);
                if (!string.IsNullOrWhiteSpace(dn))
                    def.DisplayName = dn;
            }
            if (dict.ContainsKey("TooltipDescription"))
                def.TooltipDescription = ModPayloadMapper.GetString(dict, "TooltipDescription", null);
            if (dict.ContainsKey("EquivalentTier"))
                def.EquivalentTier = ModPayloadMapper.ParseEnum(dict, "EquivalentTier", def.EquivalentTier);
            if (dict.ContainsKey("VisualMetalType"))
                def.VisualMetalType = ModPayloadMapper.ParseEnum(dict, "VisualMetalType", def.VisualMetalType);
            if (dict.ContainsKey("DamageModifier"))
                def.DamageModifier = ModPayloadMapper.GetInt(dict, "DamageModifier", def.DamageModifier);
            if (dict.ContainsKey("ToHitModifier"))
            {
                def.ToHitModifier = ModPayloadMapper.GetInt(dict, "ToHitModifier", def.ToHitModifier);
                def.HasExplicitToHitModifier = dict["ToHitModifier"] != null;
            }
            if (dict.ContainsKey("ArmorRating"))
                def.ArmorRating = ModPayloadMapper.GetInt(dict, "ArmorRating", def.ArmorRating);
            if (dict.ContainsKey("WeaponEnchantmentMultiplier"))
                def.WeaponEnchantmentMultiplier = ModPayloadMapper.GetFloat(dict, "WeaponEnchantmentMultiplier", def.WeaponEnchantmentMultiplier);
            if (dict.ContainsKey("ArmorEnchantmentMultiplier"))
            {
                def.ArmorEnchantmentMultiplier = ModPayloadMapper.GetFloat(dict, "ArmorEnchantmentMultiplier", def.ArmorEnchantmentMultiplier);
                def.HasExplicitArmorEnchantmentMultiplier = dict["ArmorEnchantmentMultiplier"] != null;
            }
            if (dict.ContainsKey("CanBeEnchanted"))
                def.CanBeEnchanted = ModPayloadMapper.GetBool(dict, "CanBeEnchanted", def.CanBeEnchanted);
            if (dict.ContainsKey("AllowPoison"))
                def.AllowPoison = ModPayloadMapper.GetBool(dict, "AllowPoison", def.AllowPoison);
            if (dict.ContainsKey("ApplyPoisonOnHit"))
                def.ApplyPoisonOnHit = ModPayloadMapper.ParseEnum(dict, "ApplyPoisonOnHit", def.ApplyPoisonOnHit);
            if (dict.ContainsKey("PoisonChance"))
                def.PoisonChance = Mathf.Clamp(ModPayloadMapper.GetInt(dict, "PoisonChance", def.PoisonChance), 0, 100);
            if (dict.ContainsKey("BypassPoisonResistance"))
                def.BypassPoisonResistance = ModPayloadMapper.GetBool(dict, "BypassPoisonResistance", def.BypassPoisonResistance);
            if (dict.ContainsKey("ApplyEffectOnHit"))
                def.ApplyEffectOnHit = ModPayloadMapper.GetString(dict, "ApplyEffectOnHit", def.ApplyEffectOnHit);
            if (dict.ContainsKey("EffectChance"))
                def.EffectChance = Mathf.Clamp(ModPayloadMapper.GetInt(dict, "EffectChance", def.EffectChance), 0, 100);
            if (dict.ContainsKey("EffectMagnitude"))
                def.EffectMagnitude = ModPayloadMapper.GetInt(dict, "EffectMagnitude", def.EffectMagnitude);
            if (dict.ContainsKey("EffectDuration"))
                def.EffectDuration = ModPayloadMapper.GetInt(dict, "EffectDuration", def.EffectDuration);
            if (dict.ContainsKey("ValueMultiplier"))
                def.ValueMultiplier = Mathf.Max(0.0001f, ModPayloadMapper.GetFloat(dict, "ValueMultiplier", def.ValueMultiplier));
            if (dict.ContainsKey("WeightMultiplier"))
                def.WeightMultiplier = Mathf.Max(0.0001f, ModPayloadMapper.GetFloat(dict, "WeightMultiplier", def.WeightMultiplier));
            if (dict.ContainsKey("ConditionMultiplier"))
                def.ConditionMultiplier = Mathf.Max(0.0001f, ModPayloadMapper.GetFloat(dict, "ConditionMultiplier", def.ConditionMultiplier));
            if (dict.ContainsKey("ConditionLossMultiplier"))
                def.ConditionLossMultiplier = Mathf.Max(0f, ModPayloadMapper.GetFloat(dict, "ConditionLossMultiplier", def.ConditionLossMultiplier));
            if (dict.ContainsKey("RepairCostMultiplier"))
                def.RepairCostMultiplier = Mathf.Max(0f, ModPayloadMapper.GetFloat(dict, "RepairCostMultiplier", def.RepairCostMultiplier));
            if (dict.ContainsKey("MinPlayerLevel"))
                def.MinPlayerLevel = Mathf.Max(1, ModPayloadMapper.GetInt(dict, "MinPlayerLevel", def.MinPlayerLevel));
            if (dict.ContainsKey("DropWeight"))
                def.DropWeight = Mathf.Max(0f, ModPayloadMapper.GetFloat(dict, "DropWeight", def.DropWeight));
            if (dict.ContainsKey("DyeColor"))
                def.DyeColor = ModPayloadMapper.ParseEnum(dict, "DyeColor", def.DyeColor);
            if (dict.ContainsKey("IgnoreMaterialCheck"))
                def.IgnoreMaterialCheck = ModPayloadMapper.GetBool(dict, "IgnoreMaterialCheck", def.IgnoreMaterialCheck);
            if (dict.ContainsKey("FlatDamageReduction"))
                def.FlatDamageReduction = ModPayloadMapper.GetInt(dict, "FlatDamageReduction", def.FlatDamageReduction);
            if (dict.ContainsKey("PoisonDurationMultiplier"))
                def.PoisonDurationMultiplier = Mathf.Max(0f, ModPayloadMapper.GetFloat(dict, "PoisonDurationMultiplier", def.PoisonDurationMultiplier));
            if (dict.ContainsKey("DefenseStackMode"))
                def.DefenseStackMode = ModPayloadMapper.ParseEnum(dict, "DefenseStackMode", def.DefenseStackMode);
            if (dict.ContainsKey("MaxStackBonus"))
                def.MaxStackBonus = ModPayloadMapper.GetInt(dict, "MaxStackBonus", def.MaxStackBonus);
            if (dict.ContainsKey("CanHitTiers"))
            {
                def.CanHitTiers.Clear();
                ParseTierList(dict, "CanHitTiers", def.CanHitTiers);
            }
            if (dict.ContainsKey("CanHitTargets"))
            {
                def.CanHitTargets.Clear();
                ParseStringList(dict, "CanHitTargets", def.CanHitTargets);
            }
            if (dict.ContainsKey("Tags"))
            {
                def.Tags.Clear();
                ParseStringList(dict, "Tags", def.Tags);
            }
            if (dict.ContainsKey("TargetWeaponTags"))
            {
                def.TargetWeaponTags.Clear();
                ParseStringList(dict, "TargetWeaponTags", def.TargetWeaponTags);
            }
            if (dict.ContainsKey("DamageVsTarget") || dict.ContainsKey("DamageVsGroup"))
            {
                def.DamageVsTarget.Clear();
                ParseIntDictionary(dict, "DamageVsTarget", def.DamageVsTarget);
                ParseIntDictionary(dict, "DamageVsGroup", def.DamageVsTarget);
            }
            if (dict.ContainsKey("ToHitVsTarget") || dict.ContainsKey("ToHitVsGroup"))
            {
                def.ToHitVsTarget.Clear();
                ParseIntDictionary(dict, "ToHitVsTarget", def.ToHitVsTarget);
                ParseIntDictionary(dict, "ToHitVsGroup", def.ToHitVsTarget);
            }
            if (dict.ContainsKey("DefenseToHitVsTarget") || dict.ContainsKey("DefenseToHitVsGroup"))
            {
                def.DefenseToHitVsTarget.Clear();
                ParseIntDictionary(dict, "DefenseToHitVsTarget", def.DefenseToHitVsTarget);
                ParseIntDictionary(dict, "DefenseToHitVsGroup", def.DefenseToHitVsTarget);
            }
            if (dict.ContainsKey("DamageReductionVsTarget") || dict.ContainsKey("DamageReductionVsGroup"))
            {
                def.DamageReductionVsTarget.Clear();
                ParseIntDictionary(dict, "DamageReductionVsTarget", def.DamageReductionVsTarget);
                ParseIntDictionary(dict, "DamageReductionVsGroup", def.DamageReductionVsTarget);
            }
            if (dict.ContainsKey("SavingThrowModifiers"))
            {
                def.SavingThrowModifiers.Clear();
                ParseIntDictionary(dict, "SavingThrowModifiers", def.SavingThrowModifiers);
            }
            if (dict.ContainsKey("ElementalDamageReduction"))
            {
                def.ElementalDamageReduction.Clear();
                ParseIntDictionary(dict, "ElementalDamageReduction", def.ElementalDamageReduction);
            }
            if (dict.ContainsKey("OnEquipCallback"))
                def.OnEquipCallback = dict["OnEquipCallback"] as Action<Dictionary<string, object>>;
            if (dict.ContainsKey("OnUnequipCallback"))
                def.OnUnequipCallback = dict["OnUnequipCallback"] as Action<Dictionary<string, object>>;
            if (dict.TryGetValue("CustomProperties", out object customPropsObj) && customPropsObj is Dictionary<string, object> customProps)
            {
                foreach (var kvp in customProps)
                    def.CustomProperties[kvp.Key] = kvp.Value;
            }
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.UpdateMaterialFromDictionary: exit (MaterialId='{def.MaterialId}', result=true).");
            return true;
        }
        public static bool UnregisterMaterial(string materialId)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.UnregisterMaterial: enter (materialId='{materialId ?? "null"}').");
            if (string.IsNullOrWhiteSpace(materialId))
            {
                CustomSkillFrameworkMod.LogTrace("CustomMaterialRegistry.UnregisterMaterial: early exit (empty materialId).");
                return false;
            }
            if (!byId.TryGetValue(materialId.Trim(), out CustomMaterialDefinition def))
            {
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.UnregisterMaterial: early exit ('{materialId}' not found).");
                return false;
            }
            byId.Remove(def.MaterialId);
            byValue.Remove(def.MaterialValue);
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.UnregisterMaterial: exit (MaterialId='{def.MaterialId}', MaterialValue={def.MaterialValue}, removed=true).");
            return true;
        }
        public static bool UnregisterMaterialByValue(int materialValue)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.UnregisterMaterialByValue: enter (materialValue={materialValue}).");
            if (!byValue.TryGetValue(materialValue, out CustomMaterialDefinition def))
            {
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.UnregisterMaterialByValue: early exit (value={materialValue} not found).");
                return false;
            }
            bool removed = UnregisterMaterial(def.MaterialId);
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.UnregisterMaterialByValue: exit (materialValue={materialValue}, removed={removed}).");
            return removed;
        }
        public static CustomMaterialDefinition GetById(string materialId)
        {
            if (string.IsNullOrWhiteSpace(materialId))
                return null;
            byId.TryGetValue(materialId.Trim(), out CustomMaterialDefinition def);
            return def;
        }
        public static CustomMaterialDefinition GetByValue(int materialValue)
        {
            if (materialValue < MinCustomMaterialValue)
                return null;
            byValue.TryGetValue(materialValue, out CustomMaterialDefinition def);
            return def;
        }
        public static CustomMaterialDefinition GetMaterialForItem(DaggerfallUnityItem item)
        {
            if (item == null)
                return null;
            return GetByValue(item.NativeMaterialValue);
        }
        public static bool ApplyMaterial(DaggerfallUnityItem item, string materialId)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.ApplyMaterial: enter (item='{item?.shortName ?? "null"}', materialId='{materialId ?? "null"}').");
            if (item == null || string.IsNullOrWhiteSpace(materialId))
            {
                Debug.LogWarning("[CustomSkillFramework] ApplyMaterial rejected: null item or empty MaterialId.");
                CustomSkillFrameworkMod.LogTrace("CustomMaterialRegistry.ApplyMaterial: early exit (null item or empty materialId).");
                return false;
            }
            CustomMaterialDefinition def = GetById(materialId);
            if (def == null)
            {
                Debug.LogWarning($"[CustomSkillFramework] ApplyMaterial rejected: MaterialId '{materialId}' is not registered.");
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.ApplyMaterial: early exit ('{materialId}' not registered).");
                return false;
            }
            bool ok = ApplyMaterialDefinition(item, def);
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.ApplyMaterial: exit (item='{item.shortName}', MaterialId='{def.MaterialId}', result={ok}).");
            return ok;
        }
        public static bool ApplyMaterialByValue(DaggerfallUnityItem item, int materialValue)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.ApplyMaterialByValue: enter (item='{item?.shortName ?? "null"}', materialValue={materialValue}).");
            if (item == null)
            {
                Debug.LogWarning("[CustomSkillFramework] ApplyMaterial rejected: null item.");
                CustomSkillFrameworkMod.LogTrace("CustomMaterialRegistry.ApplyMaterialByValue: early exit (null item).");
                return false;
            }
            CustomMaterialDefinition def = GetByValue(materialValue);
            if (def == null)
            {
                Debug.LogWarning($"[CustomSkillFramework] ApplyMaterial rejected: MaterialValue {materialValue} is not registered.");
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.ApplyMaterialByValue: early exit (value={materialValue} not registered).");
                return false;
            }
            bool ok = ApplyMaterialDefinition(item, def);
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRegistry.ApplyMaterialByValue: exit (item='{item.shortName}', MaterialValue={materialValue}, result={ok}).");
            return ok;
        }
        private static bool ApplyMaterialDefinition(DaggerfallUnityItem item, CustomMaterialDefinition def)
        {
            if (item == null || def == null)
                return false;
            // Strip any previously applied custom material prefix and restore baseline template stats
            // so re-applying a new custom material never compounds names or multipliers.
            CustomMaterialDefinition prevDef = GetByValue(item.NativeMaterialValue);
            ItemTemplate template = item.ItemTemplate;
            string baseItemName = StripKnownMaterialPrefix(item.shortName, prevDef, template);
            int baseValue = template.basePrice > 0 ? template.basePrice : item.value;
            float baseWeight = template.baseWeight > 0f ? template.baseWeight : item.weightInKg;
            int baseMaxCond = template.hitPoints > 0 ? template.hitPoints : item.maxCondition;
            if (prevDef != null && template.basePrice <= 0)
            {
                baseValue = Mathf.Max(1, Mathf.RoundToInt(item.value / Mathf.Max(0.0001f, prevDef.ValueMultiplier)));
                baseWeight = Mathf.Max(0.01f, item.weightInKg / Mathf.Max(0.0001f, prevDef.WeightMultiplier));
                baseMaxCond = Mathf.Max(1, Mathf.RoundToInt(item.maxCondition / Mathf.Max(0.0001f, prevDef.ConditionMultiplier)));
            }
            float conditionRatio = item.maxCondition > 0
            ? Mathf.Clamp01((float)item.currentCondition / item.maxCondition)
            : 1.0f;
            item.nativeMaterialValue = def.MaterialValue;
            if (!string.IsNullOrWhiteSpace(def.DisplayName))
                item.shortName = $"{def.DisplayName.Trim()} {baseItemName}".Trim();
            else
                item.shortName = baseItemName;
            if (def.DyeColor != DyeColors.Unchanged)
                item.dyeColor = def.DyeColor;
            item.value = Mathf.Max(0, Mathf.RoundToInt(baseValue * def.ValueMultiplier));
            item.weightInKg = Mathf.Max(0.01f, baseWeight * def.WeightMultiplier);
            int newMaxCond = Mathf.Max(1, Mathf.RoundToInt(baseMaxCond * def.ConditionMultiplier));
            item.maxCondition = newMaxCond;
            item.currentCondition = Mathf.Clamp(Mathf.RoundToInt(newMaxCond * conditionRatio), 0, newMaxCond);
            if (!def.AllowPoison && item.poisonType != Poisons.None)
                item.poisonType = Poisons.None;
            ForceSyncEquippedMaterials();
            return true;
        }
        private static string StripKnownMaterialPrefix(string currentShortName, CustomMaterialDefinition prevDef, ItemTemplate template)
        {
            string candidate = !string.IsNullOrWhiteSpace(currentShortName)
            ? currentShortName.Trim()
            : (!string.IsNullOrWhiteSpace(template.name) ? template.name.Trim() : "Item");
            if (prevDef != null && !string.IsNullOrWhiteSpace(prevDef.DisplayName))
            {
                string prevPrefix = prevDef.DisplayName.Trim() + " ";
                if (candidate.StartsWith(prevPrefix, StringComparison.OrdinalIgnoreCase) && candidate.Length > prevPrefix.Length)
                    return candidate.Substring(prevPrefix.Length).Trim();
            }
            foreach (var kvp in byId)
            {
                string dn = kvp.Value?.DisplayName;
                if (string.IsNullOrWhiteSpace(dn))
                    continue;
                string prefix = dn.Trim() + " ";
                if (candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && candidate.Length > prefix.Length)
                    return candidate.Substring(prefix.Length).Trim();
            }
            if (!string.IsNullOrWhiteSpace(template.name))
                return template.name.Trim();
            return candidate;
        }
        public static Dictionary<string, object> ExportMaterialDictionary(CustomMaterialDefinition def)
        {
            if (def == null)
                return null;
            return new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
{
{ "MaterialId", def.MaterialId },
{ "MaterialValue", def.MaterialValue },
{ "DisplayName", def.DisplayName },
{ "TooltipDescription", def.TooltipDescription },
{ "EquivalentTier", def.EquivalentTier },
{ "VisualMetalType", def.VisualMetalType },
{ "DamageModifier", def.DamageModifier },
{ "ToHitModifier", def.EffectiveToHitModifier },
{ "ArmorRating", def.ArmorRating },
{ "WeaponEnchantmentMultiplier", def.WeaponEnchantmentMultiplier },
{ "ArmorEnchantmentMultiplier", def.EffectiveArmorEnchantmentMultiplier },
{ "CanBeEnchanted", def.CanBeEnchanted },
{ "AllowPoison", def.AllowPoison },
{ "ApplyPoisonOnHit", def.ApplyPoisonOnHit },
{ "PoisonChance", def.PoisonChance },
{ "BypassPoisonResistance", def.BypassPoisonResistance },
{ "ApplyEffectOnHit", def.ApplyEffectOnHit },
{ "EffectChance", def.EffectChance },
{ "EffectMagnitude", def.EffectMagnitude },
{ "EffectDuration", def.EffectDuration },
{ "ValueMultiplier", def.ValueMultiplier },
{ "WeightMultiplier", def.WeightMultiplier },
{ "ConditionMultiplier", def.ConditionMultiplier },
{ "ConditionLossMultiplier", def.ConditionLossMultiplier },
{ "RepairCostMultiplier", def.RepairCostMultiplier },
{ "MinPlayerLevel", def.MinPlayerLevel },
{ "DropWeight", def.DropWeight },
{ "DyeColor", def.DyeColor },
{ "IgnoreMaterialCheck", def.IgnoreMaterialCheck },
{ "CanHitTiers", new List<WeaponMaterialTypes>(def.CanHitTiers) },
{ "CanHitTargets", new List<string>(def.CanHitTargets) },
{ "DamageVsTarget", new Dictionary<string, int>(def.DamageVsTarget, StringComparer.OrdinalIgnoreCase) },
{ "ToHitVsTarget", new Dictionary<string, int>(def.ToHitVsTarget, StringComparer.OrdinalIgnoreCase) },
{ "DefenseToHitVsTarget", new Dictionary<string, int>(def.DefenseToHitVsTarget, StringComparer.OrdinalIgnoreCase) },
{ "DamageReductionVsTarget", new Dictionary<string, int>(def.DamageReductionVsTarget, StringComparer.OrdinalIgnoreCase) },
{ "FlatDamageReduction", def.FlatDamageReduction },
{ "SavingThrowModifiers", new Dictionary<string, int>(def.SavingThrowModifiers, StringComparer.OrdinalIgnoreCase) },
{ "ElementalDamageReduction", new Dictionary<string, int>(def.ElementalDamageReduction, StringComparer.OrdinalIgnoreCase) },
{ "PoisonDurationMultiplier", def.PoisonDurationMultiplier },
{ "DefenseStackMode", def.DefenseStackMode.ToString() },
{ "MaxStackBonus", def.MaxStackBonus },
{ "Tags", new List<string>(def.Tags) },
{ "TargetWeaponTags", new List<string>(def.TargetWeaponTags) },
{ "CustomProperties", new Dictionary<string, object>(def.CustomProperties, StringComparer.OrdinalIgnoreCase) }
};
        }
        public static List<Dictionary<string, object>> ExportAllMaterialDictionaries()
        {
            var list = new List<Dictionary<string, object>>(byId.Count);
            foreach (var kvp in byId)
            {
                list.Add(ExportMaterialDictionary(kvp.Value));
            }
            return list;
        }
        public static Dictionary<string, int> GetEquippedCustomMaterials(PlayerEntity player = null)
        {
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (player == null)
                player = GameManager.Instance?.PlayerEntity;
            DaggerfallUnityItem[] equipTable = player?.ItemEquipTable?.EquipTable;
            if (equipTable == null)
                return counts;
            var seenUids = new HashSet<ulong>();
            for (int i = 0; i < equipTable.Length; i++)
            {
                DaggerfallUnityItem item = equipTable[i];
                if (item == null || item.UID == 0 || item.currentCondition <= 0)
                    continue;
                if (!seenUids.Add(item.UID))
                    continue;
                CustomMaterialDefinition mat = GetMaterialForItem(item);
                if (mat != null)
                {
                    counts[mat.MaterialId] = counts.TryGetValue(mat.MaterialId, out int c) ? c + 1 : 1;
                }
            }
            return counts;
        }
        public static void ForceSyncEquippedMaterials(PlayerEntity overridePlayer = null)
        {
            PlayerEntity player = overridePlayer ?? GameManager.Instance?.PlayerEntity;
            if (player == null || player.ItemEquipTable == null)
                return;
            DaggerfallUnityItem[] equipTable = player.ItemEquipTable.EquipTable;
            var activeRecords = new Dictionary<ulong, EquippedMaterialRecord>();
            if (equipTable != null)
            {
                for (int i = 0; i < equipTable.Length; i++)
                {
                    DaggerfallUnityItem item = equipTable[i];
                    if (item == null || item.UID == 0 || item.currentCondition <= 0)
                        continue;
                    CustomMaterialDefinition mat = GetMaterialForItem(item);
                    if (mat == null)
                        continue;
                    if (!mat.AllowPoison && item.poisonType != Poisons.None)
                        item.poisonType = Poisons.None;
                    if (activeRecords.ContainsKey(item.UID))
                        continue;
                    if (equippedCustomMaterials.TryGetValue(item.UID, out EquippedMaterialRecord existing) &&
                    string.Equals(existing.MaterialId, mat.MaterialId, StringComparison.OrdinalIgnoreCase))
                    {
                        activeRecords[item.UID] = existing;
                        continue;
                    }
                    int[] armorDeltas = ApplyCustomArmorRating(player, item, mat);
                    var record = new EquippedMaterialRecord
                    {
                        ItemUid = item.UID,
                        MaterialId = mat.MaterialId,
                        MaterialValue = mat.MaterialValue,
                        Item = item,
                        AppliedArmorDeltas = armorDeltas
                    };
                    activeRecords[item.UID] = record;
                    if (mat.OnEquipCallback != null)
                    {
                        try
                        {
                            mat.OnEquipCallback(new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
{
{ "Player", player },
{ "Item", item },
{ "MaterialId", mat.MaterialId },
{ "MaterialValue", mat.MaterialValue }
});
                        }
                        catch (Exception ex)
                        {
                            Debug.LogWarning($"[CustomSkillFramework] OnEquipCallback threw for material '{mat.MaterialId}': {ex.Message}");
                        }
                    }
                }
            }
            foreach (var oldKvp in equippedCustomMaterials.ToList())
            {
                if (!activeRecords.ContainsKey(oldKvp.Key))
                {
                    EquippedMaterialRecord oldRec = oldKvp.Value;
                    RevertCustomArmorRating(player, oldRec.AppliedArmorDeltas);
                    CustomMaterialDefinition oldMat = GetById(oldRec.MaterialId);
                    if (oldMat?.OnUnequipCallback != null)
                    {
                        try
                        {
                            oldMat.OnUnequipCallback(new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
{
{ "Player", player },
{ "Item", oldRec.Item },
{ "MaterialId", oldRec.MaterialId },
{ "MaterialValue", oldRec.MaterialValue }
});
                        }
                        catch (Exception ex)
                        {
                            Debug.LogWarning($"[CustomSkillFramework] OnUnequipCallback threw for material '{oldRec.MaterialId}': {ex.Message}");
                        }
                    }
                }
            }
            equippedCustomMaterials.Clear();
            foreach (var kvp in activeRecords)
                equippedCustomMaterials[kvp.Key] = kvp.Value;
            SyncFirstPersonWeaponVisuals(player);
        }
        private static void SyncFirstPersonWeaponVisuals(PlayerEntity player)
        {
            FPSWeapon screenWeapon = GameManager.Instance?.WeaponManager?.ScreenWeapon;
            if (screenWeapon == null)
                return;
            DaggerfallUnityItem activeItem = screenWeapon.SpecificWeapon;
            if (activeItem == null && player?.ItemEquipTable != null)
                activeItem = player.ItemEquipTable.GetItem(EquipSlots.RightHand);
            CustomMaterialDefinition mat = GetMaterialForItem(activeItem);
            if (mat != null && mat.VisualMetalType != MetalTypes.None && screenWeapon.MetalType != mat.VisualMetalType)
            {
                screenWeapon.MetalType = mat.VisualMetalType;
            }
        }
        private static int[] ApplyCustomArmorRating(PlayerEntity player, DaggerfallUnityItem item, CustomMaterialDefinition mat)
        {
            if (player?.ArmorValues == null || item == null || mat == null)
                return null;
            if (item.ItemGroup != ItemGroups.Armor || item.IsShield || mat.ArmorRating == 0)
                return null;
            int effectiveRating = mat.ArmorRating;
            if (item.IsArtifact)
                effectiveRating /= 2;
            if (effectiveRating == 0)
                return null;
            EquipSlots slot = item.EquipSlot != EquipSlots.None ? item.EquipSlot : item.GetEquipSlot();
            BodyParts part = DaggerfallUnityItem.GetBodyPartForEquipSlot(slot);
            int partIndex = (int)part;
            if (part == BodyParts.None || partIndex < 0 || partIndex >= player.ArmorValues.Length)
                return null;
            // In DFU, lower/negative ArmorValues mean better protection (+20 unarmored down to -128).
            int oldVal = player.ArmorValues[partIndex];
            int newVal = Mathf.Clamp(oldVal - effectiveRating, sbyte.MinValue, sbyte.MaxValue);
            int appliedDelta = newVal - oldVal;
            if (appliedDelta == 0)
                return null;
            player.ArmorValues[partIndex] = (sbyte)newVal;
            var deltas = new int[player.ArmorValues.Length];
            deltas[partIndex] = appliedDelta;
            return deltas;
        }
        private static void RevertCustomArmorRating(PlayerEntity player, int[] appliedDeltas)
        {
            if (player?.ArmorValues == null || appliedDeltas == null)
                return;
            int len = Mathf.Min(player.ArmorValues.Length, appliedDeltas.Length);
            for (int i = 0; i < len; i++)
            {
                if (appliedDeltas[i] != 0)
                {
                    int restored = Mathf.Clamp(player.ArmorValues[i] - appliedDeltas[i], sbyte.MinValue, sbyte.MaxValue);
                    player.ArmorValues[i] = (sbyte)restored;
                }
            }
        }
        public static bool CanMaterialHitTarget(CustomMaterialDefinition mat, DaggerfallEntity target)
        {
            if (mat == null || target == null)
                return true;
            if (mat.IgnoreMaterialCheck)
                return true;
            WeaponMaterialTypes requiredTier = target.MinMetalToHit;
            if (requiredTier <= mat.EquivalentTier)
                return true;
            if (mat.CanHitTiers != null && mat.CanHitTiers.Contains(requiredTier))
                return true;
            if (mat.CanHitTargets != null && mat.CanHitTargets.Count > 0)
            {
                for (int i = 0; i < mat.CanHitTargets.Count; i++)
                {
                    if (MatchesTargetKey(target, mat.CanHitTargets[i]))
                        return true;
                }
            }
            return false;
        }
        private static string GetCachedLocalizedEnemyName(int mobileId)
        {
            if (localizedEnemyNameCache.TryGetValue(mobileId, out string cached))
                return cached;

            string trimmed = null;
            try
            {
                string raw = TextManager.Instance?.GetLocalizedEnemyName(mobileId);
                if (!string.IsNullOrWhiteSpace(raw))
                    trimmed = raw.Trim();
            }
            catch
            {
            }

            localizedEnemyNameCache[mobileId] = trimmed;
            return trimmed;
        }

        public static int ResolveTargetDictionaryValue(Dictionary<string, int> dict, DaggerfallEntity entity)
        {
            if (dict == null || dict.Count == 0 || entity == null)
                return 0;

            int total = 0;
            if (entity is EnemyEntity enemy)
            {
                int mobileId = enemy.MobileEnemy.ID;
                MobileTypes mType = (MobileTypes)mobileId;
                string idStr = mobileId.ToString();
                string enumStr = mType.ToString();

                if (dict.TryGetValue(idStr, out int byNumId))
                    total += byNumId;
                else if (dict.TryGetValue(enumStr, out int byEnumName))
                    total += byEnumName;

                string trimmedLoc = GetCachedLocalizedEnemyName(mobileId);
                string trimmedRaw = !string.IsNullOrWhiteSpace(enemy.Name) ? enemy.Name.Trim() : null;

                if (trimmedLoc != null &&
                    !string.Equals(trimmedLoc, enumStr, StringComparison.OrdinalIgnoreCase) &&
                    dict.TryGetValue(trimmedLoc, out int byLocName))
                {
                    total += byLocName;
                }
                else if (trimmedRaw != null &&
                         !string.Equals(trimmedRaw, enumStr, StringComparison.OrdinalIgnoreCase) &&
                         dict.TryGetValue(trimmedRaw, out int byRawName))
                {
                    total += byRawName;
                }

                DFCareer.EnemyGroups group = enemy.GetEnemyGroup();
                if (dict.TryGetValue(group.ToString(), out int byGroup))
                    total += byGroup;

                if (group == DFCareer.EnemyGroups.None && IsAtronach(enemy.CareerIndex) && dict.TryGetValue("Atronachs", out int byAtronach))
                    total += byAtronach;

                if (IsFey(enemy.CareerIndex) && dict.TryGetValue("Fey", out int byFey))
                    total += byFey;
            }
            else if (entity is PlayerEntity)
            {
                bool isVampire = false;
                try
                {
                    isVampire = GameManager.Instance?.PlayerEffectManager?.HasVampirism() ?? false;
                }
                catch
                {
                }

                string groupKey = isVampire ? DFCareer.EnemyGroups.Undead.ToString() : DFCareer.EnemyGroups.Humanoid.ToString();
                if (dict.TryGetValue(groupKey, out int byPlayerGroup))
                    total += byPlayerGroup;
            }

            return total;
        }

        public static bool MatchesTargetKey(DaggerfallEntity entity, string targetKey)
        {
            if (entity == null || string.IsNullOrWhiteSpace(targetKey))
                return false;
            string key = targetKey.Trim();
            if (entity is EnemyEntity enemy)
            {
                int mobileId = enemy.MobileEnemy.ID;
                if (int.TryParse(key, out int parsedId) && parsedId == mobileId)
                    return true;
                MobileTypes mType = (MobileTypes)mobileId;
                if (string.Equals(mType.ToString(), key, StringComparison.OrdinalIgnoreCase))
                    return true;
                string localizedName = GetCachedLocalizedEnemyName(mobileId);
                if (localizedName != null &&
                    string.Equals(localizedName, key, StringComparison.OrdinalIgnoreCase))
                    return true;
                if (!string.IsNullOrWhiteSpace(enemy.Name) &&
                string.Equals(enemy.Name.Trim(), key, StringComparison.OrdinalIgnoreCase))
                    return true;
                DFCareer.EnemyGroups group = enemy.GetEnemyGroup();
                if (string.Equals(group.ToString(), key, StringComparison.OrdinalIgnoreCase))
                    return true;
                if (string.Equals(key, "Atronachs", StringComparison.OrdinalIgnoreCase) && IsAtronach(enemy.CareerIndex))
                    return true;
                if (string.Equals(key, "Fey", StringComparison.OrdinalIgnoreCase) && IsFey(enemy.CareerIndex))
                    return true;
            }
            else if (entity is PlayerEntity)
            {
                bool isVampire = false;
                try
                {
                    isVampire = GameManager.Instance?.PlayerEffectManager?.HasVampirism() ?? false;
                }
                catch
                {
                }
                string groupKey = isVampire ? DFCareer.EnemyGroups.Undead.ToString() : DFCareer.EnemyGroups.Humanoid.ToString();
                if (string.Equals(groupKey, key, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }
        private static bool IsAtronach(int careerIndex)
        {
            return careerIndex == (int)MonsterCareers.FireAtronach ||
            careerIndex == (int)MonsterCareers.IronAtronach ||
            careerIndex == (int)MonsterCareers.FleshAtronach ||
            careerIndex == (int)MonsterCareers.IceAtronach;
        }
        private static bool IsFey(int careerIndex)
        {
            return careerIndex == (int)MonsterCareers.Imp ||
            careerIndex == (int)MonsterCareers.Spriggan ||
            careerIndex == (int)MonsterCareers.Nymph;
        }
        public static List<DaggerfallUnityItem> GetDistinctEquippedItems(DaggerfallEntity entity)
        {
            var items = new List<DaggerfallUnityItem>();
            FillDistinctEquippedItems(entity, items);
            return items;
        }

        private static void FillDistinctEquippedItems(DaggerfallEntity entity, List<DaggerfallUnityItem> targetList)
        {
            targetList.Clear();
            DaggerfallUnityItem[] equipTable = entity?.ItemEquipTable?.EquipTable;
            if (equipTable == null)
                return;

            reusableSeenUids.Clear();
            for (int i = 0; i < equipTable.Length; i++)
            {
                DaggerfallUnityItem item = equipTable[i];
                if (item == null || item.currentCondition <= 0)
                    continue;
                if (item.UID != 0)
                {
                    if (!reusableSeenUids.Add(item.UID))
                        continue;
                }
                else if (targetList.Contains(item))
                {
                    continue;
                }
                targetList.Add(item);
            }
        }

        public static List<DaggerfallUnityItem> GetPhysicalDefenseItemsForBodyPart(DaggerfallEntity target, int struckBodyPart)
        {
            var items = new List<DaggerfallUnityItem>();
            FillPhysicalDefenseItemsForBodyPart(target, struckBodyPart, items);
            return items;
        }

        private static void FillPhysicalDefenseItemsForBodyPart(DaggerfallEntity target, int struckBodyPart, List<DaggerfallUnityItem> targetList)
        {
            targetList.Clear();
            if (target?.ItemEquipTable == null)
                return;

            DaggerfallUnityItem shield = target.ItemEquipTable.GetItem(EquipSlots.LeftHand);
            if (shield != null && shield.currentCondition > 0 && shield.IsShield)
            {
                BodyParts[] protectedParts = shield.GetShieldProtectedBodyParts();
                for (int i = 0; i < protectedParts.Length; i++)
                {
                    if ((int)protectedParts[i] == struckBodyPart)
                    {
                        targetList.Add(shield);
                        break;
                    }
                }
            }
            if (struckBodyPart >= 0 && struckBodyPart <= (int)BodyParts.Feet)
            {
                EquipSlots hitSlot = DaggerfallUnityItem.GetEquipSlotForBodyPart((BodyParts)struckBodyPart);
                DaggerfallUnityItem armor = target.ItemEquipTable.GetItem(hitSlot);
                if (armor != null && armor.currentCondition > 0 && !targetList.Contains(armor))
                {
                    targetList.Add(armor);
                }
            }
        }

        public static int EvaluateStackedDefenseBonus(
            DaggerfallEntity target,
            int struckBodyPart,
            bool isPhysicalSlotScoped,
            Func<CustomMaterialDefinition, int> selector)
        {
            if (target == null || selector == null || byValue.Count == 0)
                return 0;

            FillDistinctEquippedItems(target, reusableEquippedItems);
            if (reusableEquippedItems.Count == 0)
                return 0;

            if (isPhysicalSlotScoped)
                FillPhysicalDefenseItemsForBodyPart(target, struckBodyPart, reusableBodyPartItems);

            reusableDefenseAccumulators.Clear();
            for (int i = 0; i < reusableEquippedItems.Count; i++)
            {
                DaggerfallUnityItem item = reusableEquippedItems[i];
                if (item.ItemGroup != ItemGroups.Armor && !item.IsShield)
                    continue;
                CustomMaterialDefinition mat = GetMaterialForItem(item);
                if (mat == null)
                    continue;
                if (isPhysicalSlotScoped && mat.DefenseStackMode == DefenseStackMode.VanillaParity)
                {
                    if (!reusableBodyPartItems.Contains(item))
                        continue;
                }
                int val = selector(mat);
                if (val == 0)
                    continue;
                if (!reusableDefenseAccumulators.TryGetValue(mat.MaterialId, out DefenseMaterialAccumulator acc))
                {
                    acc = new DefenseMaterialAccumulator
                    {
                        Material = mat,
                        TotalValue = 0,
                        MaxPositive = int.MinValue,
                        MinNegative = int.MaxValue
                    };
                }
                acc.TotalValue += val;
                if (val > acc.MaxPositive) acc.MaxPositive = val;
                if (val < acc.MinNegative) acc.MinNegative = val;
                reusableDefenseAccumulators[mat.MaterialId] = acc;
            }

            int grandTotal = 0;
            foreach (var kvp in reusableDefenseAccumulators)
            {
                DefenseMaterialAccumulator acc = kvp.Value;
                int materialContribution;
                if (acc.Material.DefenseStackMode == DefenseStackMode.HighestOnly)
                {
                    materialContribution = acc.MaxPositive > 0 ? acc.MaxPositive : (acc.MinNegative < 0 ? acc.MinNegative : 0);
                }
                else
                {
                    materialContribution = acc.TotalValue;
                }
                if (acc.Material.MaxStackBonus >= 0)
                {
                    materialContribution = Mathf.Clamp(materialContribution, -acc.Material.MaxStackBonus, acc.Material.MaxStackBonus);
                }
                grandTotal += materialContribution;
            }
            return grandTotal;
        }

        public static float EvaluatePoisonDurationMultiplier(DaggerfallEntity target)
        {
            if (target == null || byValue.Count == 0)
                return 1.0f;

            FillDistinctEquippedItems(target, reusableEquippedItems);
            if (reusableEquippedItems.Count == 0)
                return 1.0f;

            reusablePoisonAccumulators.Clear();
            for (int i = 0; i < reusableEquippedItems.Count; i++)
            {
                DaggerfallUnityItem item = reusableEquippedItems[i];
                if (item.ItemGroup != ItemGroups.Armor && !item.IsShield)
                    continue;
                CustomMaterialDefinition mat = GetMaterialForItem(item);
                if (mat == null || Mathf.Approximately(mat.PoisonDurationMultiplier, 1.0f))
                    continue;
                if (!reusablePoisonAccumulators.TryGetValue(mat.MaterialId, out PoisonDurationAccumulator acc))
                {
                    acc = new PoisonDurationAccumulator
                    {
                        Material = mat,
                        Product = 1.0f,
                        Extreme = mat.PoisonDurationMultiplier
                    };
                }
                acc.Product *= mat.PoisonDurationMultiplier;
                if (Mathf.Abs(mat.PoisonDurationMultiplier - 1.0f) > Mathf.Abs(acc.Extreme - 1.0f))
                    acc.Extreme = mat.PoisonDurationMultiplier;
                reusablePoisonAccumulators[mat.MaterialId] = acc;
            }

            float finalMult = 1.0f;
            foreach (var kvp in reusablePoisonAccumulators)
            {
                PoisonDurationAccumulator acc = kvp.Value;
                float contrib = acc.Material.DefenseStackMode == DefenseStackMode.HighestOnly ? acc.Extreme : acc.Product;
                finalMult *= contrib;
            }
            return Mathf.Max(0f, finalMult);
        }

        public static string BuildMaterialTooltipSummary(CustomMaterialDefinition mat)
        {
            if (mat == null)
                return null;
            if (mat.TooltipDescription != null)
                return mat.TooltipDescription;
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(mat.DisplayName))
                parts.Add($"Material: {mat.DisplayName}");
            if (mat.DamageModifier != 0)
                parts.Add($"Damage {mat.DamageModifier:+#;-#;0}");
            if (mat.ArmorRating != 0)
                parts.Add($"Armor {mat.ArmorRating:+#;-#;0}");
            if (mat.ApplyPoisonOnHit != Poisons.None && mat.PoisonChance > 0)
                parts.Add($"{mat.PoisonChance}% {mat.ApplyPoisonOnHit.ToString().Replace('_', ' ')}");
            if (!string.IsNullOrWhiteSpace(mat.ApplyEffectOnHit) && mat.EffectChance > 0)
                parts.Add($"{mat.EffectChance}% {mat.ApplyEffectOnHit}");
            return parts.Count > 0 ? string.Join(" | ", parts) : null;
        }
        public static void ClearAllForTests()
        {
            byId.Clear();
            byValue.Clear();
            equippedCustomMaterials.Clear();
            lastHoveredRepairItem = null;
        }
        private static void ParseStringList(Dictionary<string, object> dict, string key, List<string> targetList)
        {
            if (!dict.TryGetValue(key, out object obj) || obj == null)
                return;
            if (obj is IEnumerable<string> strEnum)
            {
                foreach (string s in strEnum)
                {
                    if (!string.IsNullOrWhiteSpace(s))
                        targetList.Add(s.Trim());
                }
            }
            else if (obj is System.Collections.IEnumerable anyEnum && !(obj is string))
            {
                foreach (object item in anyEnum)
                {
                    if (item != null && !string.IsNullOrWhiteSpace(item.ToString()))
                        targetList.Add(item.ToString().Trim());
                }
            }
        }
        private static void ParseTierList(Dictionary<string, object> dict, string key, List<WeaponMaterialTypes> targetList)
        {
            if (!dict.TryGetValue(key, out object obj) || obj == null)
                return;
            if (obj is System.Collections.IEnumerable anyEnum && !(obj is string))
            {
                foreach (object item in anyEnum)
                {
                    if (item == null)
                        continue;
                    if (item is WeaponMaterialTypes tier)
                    {
                        targetList.Add(tier);
                    }
                    else if (item is string str && Enum.TryParse(str.Trim(), true, out WeaponMaterialTypes parsedTier))
                    {
                        targetList.Add(parsedTier);
                    }
                    else
                    {
                        try
                        {
                            int intVal = Convert.ToInt32(item);
                            if (Enum.IsDefined(typeof(WeaponMaterialTypes), intVal))
                                targetList.Add((WeaponMaterialTypes)intVal);
                        }
                        catch
                        {
                        }
                    }
                }
            }
        }
        private static void ParseIntDictionary(Dictionary<string, object> dict, string key, Dictionary<string, int> targetDict)
        {
            if (!dict.TryGetValue(key, out object obj) || obj == null)
                return;
            if (obj is Dictionary<string, int> typedDict)
            {
                foreach (var kvp in typedDict)
                {
                    if (!string.IsNullOrWhiteSpace(kvp.Key))
                        targetDict[kvp.Key.Trim()] = kvp.Value;
                }
            }
            else if (obj is System.Collections.IDictionary rawDict)
            {
                foreach (System.Collections.DictionaryEntry entry in rawDict)
                {
                    if (entry.Key != null && entry.Value != null && !string.IsNullOrWhiteSpace(entry.Key.ToString()))
                    {
                        try
                        {
                            targetDict[entry.Key.ToString().Trim()] = Convert.ToInt32(entry.Value);
                        }
                        catch
                        {
                        }
                    }
                }
            }
        }
    }
}