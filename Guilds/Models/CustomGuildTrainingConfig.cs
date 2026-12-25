using System;
using System.Collections.Generic;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Stores global configuration parameters for custom guild skill training sessions
    /// (duration, gold cost scaling, tally bounds, price multiplier, and optional level cap).
    /// </summary>
    /// <seealso cref="CustomGuildTrainingHook"/>
    /// <seealso cref="CustomGuildRegistry"/>
    public static class CustomGuildTrainingConfig
    {
        /// <summary>Gets or sets the in-game hours elapsed per guild training session.</summary>
        public static int TrainingHours { get; set; } = 3;

        /// <summary>Gets or sets the base gold cost per current skill level before multipliers.</summary>
        public static int BaseGoldCostPerLevel { get; set; } = 10;

        /// <summary>Gets or sets the minimum skill-use tally awarded per training session.</summary>
        public static int MinTallyAmount { get; set; } = 10;

        /// <summary>Gets or sets the maximum skill-use tally awarded per training session.</summary>
        public static int MaxTallyAmount { get; set; } = 20;

        /// <summary>Gets or sets the global multiplier applied to calculated guild training gold costs.</summary>
        public static float GlobalPriceMultiplier { get; set; } = 1.0f;

        /// <summary>Gets or sets an optional global maximum skill level cap across all guild trainers.</summary>
        public static int? GlobalTrainingMax { get; set; } = null;

        /// <summary>
        /// Applies partial or full training configuration overrides from a mod-message payload
        /// dictionary, clamping invalid negative or inverted values with warnings.
        /// </summary>
        /// <param name="dict">Payload dictionary keyed by <see cref="SkillDefinitionKeys"/> constants.</param>
        public static void ApplyFromDictionary(Dictionary<string, object> dict)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomGuildTrainingConfig.ApplyFromDictionary: enter (keys={dict?.Count ?? 0}).");
            if (dict == null)
            {
                Debug.LogWarning("[CustomSkillFramework] SetTrainingConfig ignored: payload dictionary is null.");
                CustomSkillFrameworkMod.LogTrace("CustomGuildTrainingConfig.ApplyFromDictionary: early exit (null dictionary).");
                return;
            }

            TrainingHours = ReadClampedInt(dict, SkillDefinitionKeys.TRAINING_HOURS, TrainingHours, 0, "negative TrainingHours");
            BaseGoldCostPerLevel = ReadClampedInt(dict, SkillDefinitionKeys.BASE_GOLD_COST_PER_LEVEL, BaseGoldCostPerLevel, 0, "negative BaseGoldCostPerLevel");
            MinTallyAmount = ReadClampedInt(dict, SkillDefinitionKeys.MIN_TALLY_AMOUNT, MinTallyAmount, 0, "negative MinTallyAmount");
            MaxTallyAmount = ReadClampedInt(dict, SkillDefinitionKeys.MAX_TALLY_AMOUNT, MaxTallyAmount, MinTallyAmount, $"MaxTallyAmount below MinTallyAmount ({MinTallyAmount})");

            float priceMult = ModPayloadMapper.GetFloat(dict, SkillDefinitionKeys.GLOBAL_PRICE_MULTIPLIER, GlobalPriceMultiplier);
            if (priceMult < 0f)
            {
                Debug.LogWarning($"[CustomSkillFramework] SetTrainingConfig clamped negative GlobalPriceMultiplier ({priceMult}) to 0.");
                priceMult = 0f;
            }
            GlobalPriceMultiplier = priceMult;

            ApplyGlobalTrainingMax(dict);
            CustomSkillFrameworkMod.LogTrace($"CustomGuildTrainingConfig.ApplyFromDictionary: exit (Hours={TrainingHours}, CostPerLvl={BaseGoldCostPerLevel}, Tally={MinTallyAmount}-{MaxTallyAmount}, PriceMult={GlobalPriceMultiplier}, GlobalMax={GlobalTrainingMax}).");
        }

        /// <summary>
        /// Reads an integer setting from <paramref name="dict"/> and clamps values below
        /// <paramref name="minValue"/> with a descriptive warning.
        /// </summary>
        private static int ReadClampedInt(
            Dictionary<string, object> dict,
            string key,
            int currentValue,
            int minValue,
            string clampReason)
        {
            int parsed = ModPayloadMapper.GetInt(dict, key, currentValue);
            if (parsed < minValue)
            {
                Debug.LogWarning($"[CustomSkillFramework] SetTrainingConfig clamped {clampReason} ({parsed}) to {minValue}.");
                return minValue;
            }
            return parsed;
        }

        /// <summary>
        /// Updates or clears <see cref="GlobalTrainingMax"/> when present in <paramref name="dict"/>.
        /// </summary>
        private static void ApplyGlobalTrainingMax(Dictionary<string, object> dict)
        {
            if (!dict.TryGetValue(SkillDefinitionKeys.GLOBAL_TRAINING_MAX, out object maxObj))
                return;

            if (maxObj == null)
            {
                GlobalTrainingMax = null;
                return;
            }

            int parsedMax = Convert.ToInt32(maxObj);
            if (parsedMax <= 0)
            {
                Debug.LogWarning($"[CustomSkillFramework] SetTrainingConfig ignored non-positive GlobalTrainingMax ({parsedMax}); clearing global cap.");
                GlobalTrainingMax = null;
            }
            else
            {
                GlobalTrainingMax = parsedMax;
            }
        }
    }
}
