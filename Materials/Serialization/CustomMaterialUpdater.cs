using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    internal static class CustomMaterialUpdater
    {
        public static void ApplyPartialUpdate(CustomMaterialDefinition def, Dictionary<string, object> dict)
        {
            if (def == null || dict == null)
                return;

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
                CustomMaterialParser.ParseTierList(dict, "CanHitTiers", def.CanHitTiers);
            }
            if (dict.ContainsKey("CanHitTargets"))
            {
                def.CanHitTargets.Clear();
                CustomMaterialParser.ParseStringList(dict, "CanHitTargets", def.CanHitTargets);
            }
            if (dict.ContainsKey("Tags"))
            {
                def.Tags.Clear();
                CustomMaterialParser.ParseStringList(dict, "Tags", def.Tags);
            }
            if (dict.ContainsKey("TargetWeaponTags"))
            {
                def.TargetWeaponTags.Clear();
                CustomMaterialParser.ParseStringList(dict, "TargetWeaponTags", def.TargetWeaponTags);
            }
            if (dict.ContainsKey("DamageVsTarget") || dict.ContainsKey("DamageVsGroup"))
            {
                def.DamageVsTarget.Clear();
                CustomMaterialParser.ParseIntDictionary(dict, "DamageVsTarget", def.DamageVsTarget);
                CustomMaterialParser.ParseIntDictionary(dict, "DamageVsGroup", def.DamageVsTarget);
            }
            if (dict.ContainsKey("ToHitVsTarget") || dict.ContainsKey("ToHitVsGroup"))
            {
                def.ToHitVsTarget.Clear();
                CustomMaterialParser.ParseIntDictionary(dict, "ToHitVsTarget", def.ToHitVsTarget);
                CustomMaterialParser.ParseIntDictionary(dict, "ToHitVsGroup", def.ToHitVsTarget);
            }
            if (dict.ContainsKey("DefenseToHitVsTarget") || dict.ContainsKey("DefenseToHitVsGroup"))
            {
                def.DefenseToHitVsTarget.Clear();
                CustomMaterialParser.ParseIntDictionary(dict, "DefenseToHitVsTarget", def.DefenseToHitVsTarget);
                CustomMaterialParser.ParseIntDictionary(dict, "DefenseToHitVsGroup", def.DefenseToHitVsTarget);
            }
            if (dict.ContainsKey("DamageReductionVsTarget") || dict.ContainsKey("DamageReductionVsGroup"))
            {
                def.DamageReductionVsTarget.Clear();
                CustomMaterialParser.ParseIntDictionary(dict, "DamageReductionVsTarget", def.DamageReductionVsTarget);
                CustomMaterialParser.ParseIntDictionary(dict, "DamageReductionVsGroup", def.DamageReductionVsTarget);
            }
            if (dict.ContainsKey("SavingThrowModifiers"))
            {
                def.SavingThrowModifiers.Clear();
                CustomMaterialParser.ParseIntDictionary(dict, "SavingThrowModifiers", def.SavingThrowModifiers);
            }
            if (dict.ContainsKey("ElementalDamageReduction"))
            {
                def.ElementalDamageReduction.Clear();
                CustomMaterialParser.ParseIntDictionary(dict, "ElementalDamageReduction", def.ElementalDamageReduction);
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
        }
    }
}
