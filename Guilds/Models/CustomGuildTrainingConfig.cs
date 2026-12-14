using System;
using System.Collections.Generic;
using UnityEngine;

namespace CustomSkillFramework
{
    public static class CustomGuildTrainingConfig
    {
        public static int TrainingHours = 3;
        public static int BaseGoldCostPerLevel = 10;
        public static int MinTallyAmount = 10;
        public static int MaxTallyAmount = 20;
        public static float GlobalPriceMultiplier = 1.0f;
        public static int? GlobalTrainingMax = null;

        public static void ApplyFromDictionary(Dictionary<string, object> dict)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomGuildTrainingConfig.ApplyFromDictionary: enter (keys={dict?.Count ?? 0}).");
            if (dict == null)
            {
                Debug.LogWarning("[CustomSkillFramework] SetTrainingConfig ignored: payload dictionary is null.");
                CustomSkillFrameworkMod.LogTrace("CustomGuildTrainingConfig.ApplyFromDictionary: early exit (null dictionary).");
                return;
            }

            int hours = ModPayloadMapper.GetInt(dict, SkillDefinitionKeys.TRAINING_HOURS, TrainingHours);
            if (hours < 0)
            {
                Debug.LogWarning($"[CustomSkillFramework] SetTrainingConfig clamped negative TrainingHours ({hours}) to 0.");
                hours = 0;
            }
            TrainingHours = hours;

            int costPerLvl = ModPayloadMapper.GetInt(dict, SkillDefinitionKeys.BASE_GOLD_COST_PER_LEVEL, BaseGoldCostPerLevel);
            if (costPerLvl < 0)
            {
                Debug.LogWarning($"[CustomSkillFramework] SetTrainingConfig clamped negative BaseGoldCostPerLevel ({costPerLvl}) to 0.");
                costPerLvl = 0;
            }
            BaseGoldCostPerLevel = costPerLvl;

            int minTally = ModPayloadMapper.GetInt(dict, SkillDefinitionKeys.MIN_TALLY_AMOUNT, MinTallyAmount);
            if (minTally < 0)
            {
                Debug.LogWarning($"[CustomSkillFramework] SetTrainingConfig clamped negative MinTallyAmount ({minTally}) to 0.");
                minTally = 0;
            }
            MinTallyAmount = minTally;

            int maxTally = ModPayloadMapper.GetInt(dict, SkillDefinitionKeys.MAX_TALLY_AMOUNT, MaxTallyAmount);
            if (maxTally < MinTallyAmount)
            {
                Debug.LogWarning($"[CustomSkillFramework] SetTrainingConfig clamped MaxTallyAmount ({maxTally}) to MinTallyAmount ({MinTallyAmount}).");
                maxTally = MinTallyAmount;
            }
            MaxTallyAmount = maxTally;

            float priceMult = ModPayloadMapper.GetFloat(dict, SkillDefinitionKeys.GLOBAL_PRICE_MULTIPLIER, GlobalPriceMultiplier);
            if (priceMult < 0f)
            {
                Debug.LogWarning($"[CustomSkillFramework] SetTrainingConfig clamped negative GlobalPriceMultiplier ({priceMult}) to 0.");
                priceMult = 0f;
            }
            GlobalPriceMultiplier = priceMult;

            if (dict.TryGetValue(SkillDefinitionKeys.GLOBAL_TRAINING_MAX, out object maxObj))
            {
                if (maxObj == null)
                {
                    GlobalTrainingMax = null;
                }
                else
                {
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
            CustomSkillFrameworkMod.LogTrace($"CustomGuildTrainingConfig.ApplyFromDictionary: exit (Hours={TrainingHours}, CostPerLvl={BaseGoldCostPerLevel}, Tally={MinTallyAmount}-{MaxTallyAmount}, PriceMult={GlobalPriceMultiplier}, GlobalMax={GlobalTrainingMax}).");
        }
    }
}
