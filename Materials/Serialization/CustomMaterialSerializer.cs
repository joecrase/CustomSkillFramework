using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    internal static class CustomMaterialSerializer
    {
        public static CustomMaterialDefinition ParseNewDefinition(Dictionary<string, object> dict)
        {
            if (dict == null)
                return null;

            string materialId = ModPayloadMapper.GetString(dict, "MaterialId", null);
            if (string.IsNullOrWhiteSpace(materialId))
                return null;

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

            return def;
        }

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