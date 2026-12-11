using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    internal static class CustomMaterialParser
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

        internal static void ParseStringList(Dictionary<string, object> dict, string key, List<string> targetList)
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

        internal static void ParseTierList(Dictionary<string, object> dict, string key, List<WeaponMaterialTypes> targetList)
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

        internal static void ParseIntDictionary(Dictionary<string, object> dict, string key, Dictionary<string, int> targetDict)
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
