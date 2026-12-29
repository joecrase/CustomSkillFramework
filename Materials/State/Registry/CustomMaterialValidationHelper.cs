using System;
using System.Collections.Generic;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Computes deterministic FNV-1a material values, resolves value collisions, and sanitizes
    /// numeric defaults and bounds on <see cref="CustomMaterialDefinition"/> instances prior to
    /// registration in <see cref="CustomMaterialRegistry"/>.
    /// </summary>
    /// <seealso cref="CustomMaterialRegistry"/>
    internal static class CustomMaterialValidationHelper
    {
        /// <summary>
        /// Computes a deterministic, non-vanilla <see cref="CustomMaterialDefinition.MaterialValue"/>
        /// from <paramref name="materialId"/> using 32-bit FNV-1a hashing while keeping the low
        /// byte in <c>[16..255]</c> so DFU never masks it into vanilla plate material indices (<c>0..9</c>).
        /// </summary>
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

                // Keep low byte in [16..255] so DFU's GetArmorMaterialName((ArmorMaterialTypes)value)
                // never masks the low nibble into vanilla plate sub-materials (0..9, e.g., Daedric = 9).
                int lowByte = 16 + (int)(hash % 240u);
                int highBlocks = (int)((hash / 240u) % 4194300u);
                return 1024 + (highBlocks * 256) + lowByte;
            }
        }

        /// <summary>
        /// Assigns a deterministic collision-free <see cref="CustomMaterialDefinition.MaterialValue"/>
        /// when <c>0</c>, or validates that an explicit value is <c>&gt;= MinCustomMaterialValue</c>.
        /// </summary>
        internal static bool TryAssignMaterialValue(
            CustomMaterialDefinition def,
            IReadOnlyDictionary<int, CustomMaterialDefinition> existingByValue)
        {
            if (def.MaterialValue == 0)
            {
                int candidate = ComputeDeterministicMaterialValue(def.MaterialId);
                while (existingByValue != null &&
                       existingByValue.TryGetValue(candidate, out CustomMaterialDefinition existingVal) &&
                       !string.Equals(existingVal.MaterialId, def.MaterialId, StringComparison.OrdinalIgnoreCase))
                {
                    candidate++;
                }
                def.MaterialValue = candidate;
                return true;
            }

            if (def.MaterialValue < CustomMaterialRegistry.MinCustomMaterialValue)
            {
                Debug.LogWarning($"[CustomSkillFramework] RegisterMaterial rejected: MaterialValue ({def.MaterialValue}) for '{def.MaterialId}' must be >= {CustomMaterialRegistry.MinCustomMaterialValue} (0..9 are reserved for vanilla materials).");
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialValidationHelper.TryAssignMaterialValue: early exit (MaterialValue={def.MaterialValue} < {CustomMaterialRegistry.MinCustomMaterialValue}).");
                return false;
            }

            return true;
        }

        /// <summary>
        /// Normalizes missing display names, non-finite/out-of-range multipliers, and chance bounds on <paramref name="def"/>.
        /// </summary>
        internal static void SanitizeDefinitionDefaults(CustomMaterialDefinition def)
        {
            if (string.IsNullOrWhiteSpace(def.DisplayName))
                def.DisplayName = def.MaterialId;

            def.DropWeight = SanitizeNonNegativeFloat(def.DropWeight, 1.0f);
            if (def.MinPlayerLevel < 1)
                def.MinPlayerLevel = 1;

            def.ValueMultiplier = SanitizePositiveFloat(def.ValueMultiplier, 1.0f);
            def.WeightMultiplier = SanitizePositiveFloat(def.WeightMultiplier, 1.0f);
            def.ConditionMultiplier = SanitizePositiveFloat(def.ConditionMultiplier, 1.0f);
            def.ConditionLossMultiplier = SanitizeMultiplierWithWarning(def.MaterialId, MaterialDefinitionKeys.CONDITION_LOSS_MULTIPLIER, def.ConditionLossMultiplier, 1.0f);
            if (def.HasExplicitWeaponConditionLossMultiplier)
                def.WeaponConditionLossMultiplier = SanitizeMultiplierWithWarning(def.MaterialId, MaterialDefinitionKeys.WEAPON_CONDITION_LOSS_MULTIPLIER, def.WeaponConditionLossMultiplier, 1.0f);
            def.WeaponEnchantmentMultiplier = SanitizeMultiplierWithWarning(def.MaterialId, MaterialDefinitionKeys.WEAPON_ENCHANTMENT_MULTIPLIER, def.WeaponEnchantmentMultiplier, 1.0f);
            if (def.HasExplicitArmorEnchantmentMultiplier)
                def.ArmorEnchantmentMultiplier = SanitizeMultiplierWithWarning(def.MaterialId, MaterialDefinitionKeys.ARMOR_ENCHANTMENT_MULTIPLIER, def.ArmorEnchantmentMultiplier, 1.0f);
            def.RepairCostMultiplier = SanitizeNonNegativeFloat(def.RepairCostMultiplier, 1.0f);
            def.PoisonDurationMultiplier = SanitizeMultiplierWithWarning(def.MaterialId, MaterialDefinitionKeys.POISON_DURATION_MULTIPLIER, def.PoisonDurationMultiplier, 1.0f);

            SanitizeMultiplierDictionary(def.MaterialId, MaterialDefinitionKeys.DAMAGE_MULTIPLIER_VS_WEAPON_TYPE, def.DamageMultiplierVsWeaponType);
            SanitizeMultiplierDictionary(def.MaterialId, MaterialDefinitionKeys.CONDITION_LOSS_MULTIPLIER_VS_WEAPON_TYPE, def.ConditionLossMultiplierVsWeaponType);
            SanitizeMultiplierDictionary(def.MaterialId, MaterialDefinitionKeys.DAMAGE_MULTIPLIER_VS_TARGET, def.DamageMultiplierVsTarget);
            SanitizeMultiplierDictionary(def.MaterialId, MaterialDefinitionKeys.ELEMENTAL_DAMAGE_MULTIPLIER, def.ElementalDamageMultiplier);
            SanitizeMultiplierDictionary(def.MaterialId, MaterialDefinitionKeys.CONDITION_LOSS_MULTIPLIER_VS_ELEMENT, def.ConditionLossMultiplierVsElement);

            def.PoisonChance = Mathf.Clamp(def.PoisonChance, 0, 100);
            def.EffectChance = Mathf.Clamp(def.EffectChance, 0, 100);
        }

        /// <summary>
        /// Clamps negative or non-finite multipliers to <paramref name="fallback"/> (<c>1.0f</c>) and logs a warning.
        /// </summary>
        private static float SanitizeMultiplierWithWarning(string materialId, string fieldName, float value, float fallback)
        {
            if (value < 0f || float.IsNaN(value) || float.IsInfinity(value))
            {
                Debug.LogWarning($"[CustomSkillFramework] Material '{materialId}' has invalid negative/non-finite multiplier '{fieldName}' ({value}); clamping to {fallback:F1}f.");
                return fallback;
            }
            return value;
        }

        /// <summary>
        /// Validates all entries in a <see cref="Dictionary{TKey, TValue}"/> (<c>string</c> to <c>float</c>)
        /// multiplier dictionary, clamping any negative or non-finite value to <c>1.0f</c> with a warning.
        /// </summary>
        private static void SanitizeMultiplierDictionary(string materialId, string fieldName, Dictionary<string, float> dict)
        {
            if (dict == null || dict.Count == 0)
                return;

            var invalidKeys = new List<string>();
            foreach (var kvp in dict)
            {
                if (kvp.Value < 0f || float.IsNaN(kvp.Value) || float.IsInfinity(kvp.Value))
                    invalidKeys.Add(kvp.Key);
            }

            for (int i = 0; i < invalidKeys.Count; i++)
            {
                string key = invalidKeys[i];
                float badVal = dict[key];
                Debug.LogWarning($"[CustomSkillFramework] Material '{materialId}' has invalid negative/non-finite multiplier '{fieldName}[\"{key}\"]' ({badVal}); clamping to 1.0f.");
                dict[key] = 1.0f;
            }
        }

        private static float SanitizePositiveFloat(float value, float fallback)
        {
            return (value <= 0f || float.IsNaN(value) || float.IsInfinity(value)) ? fallback : value;
        }

        private static float SanitizeNonNegativeFloat(float value, float fallback)
        {
            return (value < 0f || float.IsNaN(value) || float.IsInfinity(value)) ? fallback : value;
        }

    }
}
