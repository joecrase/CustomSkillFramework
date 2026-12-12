using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    internal static class CustomMaterialCombatResolver
    {
        public static bool CanMaterialHitTarget(CustomMaterialDefinition mat, DaggerfallEntity target)
            => CustomMaterialTargetResolver.CanMaterialHitTarget(mat, target);

        public static int ResolveTargetDictionaryValue(Dictionary<string, int> dict, DaggerfallEntity entity)
            => CustomMaterialTargetResolver.ResolveTargetDictionaryValue(dict, entity);

        public static bool MatchesTargetKey(DaggerfallEntity entity, string targetKey)
            => CustomMaterialTargetResolver.MatchesTargetKey(entity, targetKey);

        public static List<DaggerfallUnityItem> GetDistinctEquippedItems(DaggerfallEntity entity)
            => CustomMaterialDefenseResolver.GetDistinctEquippedItems(entity);

        public static List<DaggerfallUnityItem> GetPhysicalDefenseItemsForBodyPart(DaggerfallEntity target, int struckBodyPart)
            => CustomMaterialDefenseResolver.GetPhysicalDefenseItemsForBodyPart(target, struckBodyPart);

        public static int EvaluateStackedDefenseBonus(
            DaggerfallEntity target,
            int struckBodyPart,
            bool isPhysicalSlotScoped,
            Func<CustomMaterialDefinition, int> selector)
            => CustomMaterialDefenseResolver.EvaluateStackedDefenseBonus(target, struckBodyPart, isPhysicalSlotScoped, selector);

        public static float EvaluatePoisonDurationMultiplier(DaggerfallEntity target)
            => CustomMaterialDefenseResolver.EvaluatePoisonDurationMultiplier(target);

        public static int ComputeDefenderPhysicalToHitMod(DaggerfallEntity defender, DaggerfallEntity attacker, int struckBodyPart)
            => CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(defender, attacker, struckBodyPart, null);

        public static int ComputeDefenderPhysicalToHitMod(DaggerfallEntity defender, DaggerfallEntity attacker, int struckBodyPart, DaggerfallUnityItem weapon)
            => CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(defender, attacker, struckBodyPart, weapon);

        public static int ComputeDefenderPhysicalDamageReduction(DaggerfallEntity defender, DaggerfallEntity attacker, int struckBodyPart)
            => CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(defender, attacker, struckBodyPart, null);

        public static int ComputeDefenderPhysicalDamageReduction(DaggerfallEntity defender, DaggerfallEntity attacker, int struckBodyPart, DaggerfallUnityItem weapon)
            => CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(defender, attacker, struckBodyPart, weapon);

        public static int ComputeSavingThrowMaterialBonus(DaggerfallEntity target, DFCareer.Elements elementType, DFCareer.EffectFlags effectFlags)
            => CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(target, elementType, effectFlags);

        public static int ComputeElementalDamageReduction(DaggerfallEntity target, DFCareer.Elements elementType, DFCareer.EffectFlags effectFlags)
            => CustomMaterialDefenseResolver.ComputeElementalDamageReduction(target, elementType, effectFlags);

        public static float ComputePoisonDurationMaterialMultiplier(DaggerfallEntity target)
            => CustomMaterialDefenseResolver.ComputePoisonDurationMaterialMultiplier(target);
    }
}