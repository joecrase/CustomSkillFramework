using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Computes physical to-hit evasion, physical damage reduction, elemental saving-throw
    /// bonuses, elemental damage reduction, and poison duration multipliers from equipped custom
    /// material armor and shields, delegating piece deduplication and stacking rules to
    /// <see cref="CustomMaterialDefenseStacker"/>.
    /// </summary>
    /// <seealso cref="CustomMaterialDefenseStacker"/>
    /// <seealso cref="CustomMaterialCombatHooks"/>
    internal static class CustomMaterialDefenseResolver
    {
        private static readonly List<string> reusableElementKeys =
            new List<string>(4);

        /// <summary>
        /// Returns a list of distinct, unbroken equipped items on .
        /// </summary>
        public static List<DaggerfallUnityItem> GetDistinctEquippedItems(DaggerfallEntity entity)
        {
            return CustomMaterialDefenseStacker.GetDistinctEquippedItems(entity);
        }

        /// <summary>
        /// Returns unbroken equipped shield and body-part armor pieces protecting
        /// <paramref name="struckBodyPart"/> on <paramref name="target"/>.
        /// </summary>
        public static List<DaggerfallUnityItem> GetPhysicalDefenseItemsForBodyPart(DaggerfallEntity target, int struckBodyPart)
        {
            return CustomMaterialDefenseStacker.GetPhysicalDefenseItemsForBodyPart(target, struckBodyPart);
        }

        /// <summary>
        /// Evaluates a defense metric selected by <paramref name="selector"/> across all unbroken
        /// custom-material armor and shield pieces on <paramref name="target"/>.
        /// </summary>
        public static int EvaluateStackedDefenseBonus(
            DaggerfallEntity target,
            int struckBodyPart,
            bool isPhysicalSlotScoped,
            Func<CustomMaterialDefinition, int> selector)
        {
            return CustomMaterialDefenseStacker.EvaluateStackedDefenseBonus(
                target,
                struckBodyPart,
                isPhysicalSlotScoped,
                selector);
        }

        /// <summary>
        /// Evaluates the combined <see cref="CustomMaterialDefinition.PoisonDurationMultiplier"/>
        /// across all unbroken equipped custom-material armor and shield pieces on <paramref name="target"/>.
        /// </summary>
        public static float EvaluatePoisonDurationMultiplier(DaggerfallEntity target)
        {
            return CustomMaterialDefenseStacker.EvaluatePoisonDurationMultiplier(target);
        }

        internal struct PhysicalDefenseBreakdown
        {
            public int TotalToHitMod;
            public int TargetToHitMod;
            public int WeaponTypeToHitMod;
            public int WeaponMaterialToHitMod;

            public int TotalDamageReduction;
            public int FlatDamageReduction;
            public int TargetDamageReduction;
            public int WeaponTypeDamageReduction;
            public int WeaponMaterialDamageReduction;

            public string ContributingMaterials;
        }

        internal static PhysicalDefenseBreakdown ComputeDefenderPhysicalDefenseBreakdown(
            DaggerfallEntity defender,
            DaggerfallEntity attacker,
            int struckBodyPart,
            DaggerfallUnityItem weapon)
        {
            var result = default(PhysicalDefenseBreakdown);
            if (defender == null || !CustomMaterialRegistry.HasAnyMaterials)
                return result;

            int evadeVsTarget = EvaluateStackedDefenseBonus(
                defender, struckBodyPart, isPhysicalSlotScoped: true,
                mat => CustomMaterialTargetResolver.ResolveTargetDictionaryValue(mat.DefenseToHitVsTarget, attacker));
            int evadeVsWeaponType = EvaluateStackedDefenseBonus(
                defender, struckBodyPart, isPhysicalSlotScoped: true,
                mat => CustomMaterialWeaponAttackResolver.ResolveWeaponTypeDictionaryValue(mat.DefenseToHitVsWeaponType, weapon));
            int evadeVsWeaponMat = EvaluateStackedDefenseBonus(
                defender, struckBodyPart, isPhysicalSlotScoped: true,
                mat => CustomMaterialWeaponAttackResolver.ResolveWeaponMaterialDictionaryValue(mat.DefenseToHitVsMaterial, weapon));

            result.TargetToHitMod = -evadeVsTarget;
            result.WeaponTypeToHitMod = -evadeVsWeaponType;
            result.WeaponMaterialToHitMod = -evadeVsWeaponMat;
            result.TotalToHitMod = ComputeDefenderPhysicalToHitMod(defender, attacker, struckBodyPart, weapon);

            result.FlatDamageReduction = EvaluateStackedDefenseBonus(
                defender, struckBodyPart, isPhysicalSlotScoped: true,
                mat => mat.FlatDamageReduction);
            result.TargetDamageReduction = EvaluateStackedDefenseBonus(
                defender, struckBodyPart, isPhysicalSlotScoped: true,
                mat => CustomMaterialTargetResolver.ResolveTargetDictionaryValue(mat.DamageReductionVsTarget, attacker));
            result.WeaponTypeDamageReduction = EvaluateStackedDefenseBonus(
                defender, struckBodyPart, isPhysicalSlotScoped: true,
                mat => CustomMaterialWeaponAttackResolver.ResolveWeaponTypeDictionaryValue(mat.DamageReductionVsWeaponType, weapon));
            result.WeaponMaterialDamageReduction = EvaluateStackedDefenseBonus(
                defender, struckBodyPart, isPhysicalSlotScoped: true,
                mat => CustomMaterialWeaponAttackResolver.ResolveWeaponMaterialDictionaryValue(mat.DamageReductionVsMaterial, weapon));
            result.TotalDamageReduction = ComputeDefenderPhysicalDamageReduction(defender, attacker, struckBodyPart, weapon);

            if (result.TotalToHitMod != 0 || result.TotalDamageReduction != 0)
            {
                result.ContributingMaterials =
                    CustomMaterialDefenseStacker.CollectContributingDefenseMaterialNames(defender, struckBodyPart);
            }

            return result;
        }

        public static int ComputeDefenderPhysicalToHitMod(DaggerfallEntity defender, DaggerfallEntity attacker, int struckBodyPart)
        {
            return ComputeDefenderPhysicalToHitMod(defender, attacker, struckBodyPart, null);
        }

        public static int ComputeDefenderPhysicalToHitMod(DaggerfallEntity defender, DaggerfallEntity attacker, int struckBodyPart, DaggerfallUnityItem weapon)
        {
            int totalDefenseEvasion = EvaluateStackedDefenseBonus(
                defender,
                struckBodyPart,
                isPhysicalSlotScoped: true,
                mat => CustomMaterialTargetResolver.ResolveTargetDictionaryValue(mat.DefenseToHitVsTarget, attacker)
                     + CustomMaterialWeaponAttackResolver.ResolveWeaponTypeDictionaryValue(mat.DefenseToHitVsWeaponType, weapon)
                     + CustomMaterialWeaponAttackResolver.ResolveWeaponMaterialDictionaryValue(mat.DefenseToHitVsMaterial, weapon));
            // Positive DefenseToHit* = harder to hit = negative to-hit modifier for attacker
            return -totalDefenseEvasion;
        }

        public static int ComputeDefenderPhysicalDamageReduction(DaggerfallEntity defender, DaggerfallEntity attacker, int struckBodyPart)
        {
            return ComputeDefenderPhysicalDamageReduction(defender, attacker, struckBodyPart, null);
        }

        public static int ComputeDefenderPhysicalDamageReduction(DaggerfallEntity defender, DaggerfallEntity attacker, int struckBodyPart, DaggerfallUnityItem weapon)
        {
            return EvaluateStackedDefenseBonus(
                defender,
                struckBodyPart,
                isPhysicalSlotScoped: true,
                mat => mat.FlatDamageReduction
                     + CustomMaterialTargetResolver.ResolveTargetDictionaryValue(mat.DamageReductionVsTarget, attacker)
                     + CustomMaterialWeaponAttackResolver.ResolveWeaponTypeDictionaryValue(mat.DamageReductionVsWeaponType, weapon)
                     + CustomMaterialWeaponAttackResolver.ResolveWeaponMaterialDictionaryValue(mat.DamageReductionVsMaterial, weapon));
        }
        public static int ComputeSavingThrowMaterialBonus(DaggerfallEntity target, DFCareer.Elements elementType, DFCareer.EffectFlags effectFlags)
        {
            if (!CustomMaterialRegistry.HasAnyMaterials)
                return 0;
            FillElementDictionaryKeys(elementType, effectFlags, reusableElementKeys);
            return EvaluateStackedDefenseBonus(
            target,
            -1,
            isPhysicalSlotScoped: false,
            mat => LookupBestElementValue(mat.SavingThrowModifiers, reusableElementKeys));
        }
        public static int ComputeElementalDamageReduction(DaggerfallEntity target, DFCareer.Elements elementType, DFCareer.EffectFlags effectFlags)
        {
            if (!CustomMaterialRegistry.HasAnyMaterials)
                return 0;
            FillElementDictionaryKeys(elementType, effectFlags, reusableElementKeys);
            return EvaluateStackedDefenseBonus(
            target,
            -1,
            isPhysicalSlotScoped: false,
            mat => LookupBestElementValue(mat.ElementalDamageReduction, reusableElementKeys));
        }
        public static float ComputePoisonDurationMaterialMultiplier(DaggerfallEntity target)
        {
            if (!CustomMaterialRegistry.HasAnyMaterials)
                return 1.0f;
            return EvaluatePoisonDurationMultiplier(target);
        }
        private static void FillElementDictionaryKeys(DFCareer.Elements elementType, DFCareer.EffectFlags effectFlags, List<string> targetList)
        {
            targetList.Clear();
            bool isElemental = false;
            if ((effectFlags & DFCareer.EffectFlags.Paralysis) != 0)
                targetList.Add(CombatDomainKeys.ELEMENT_PARALYSIS);
            if ((effectFlags & DFCareer.EffectFlags.Disease) != 0)
                targetList.Add(CombatDomainKeys.ELEMENT_DISEASE);
            if ((effectFlags & DFCareer.EffectFlags.Poison) != 0 || elementType == DFCareer.Elements.DiseaseOrPoison)
                targetList.Add(CombatDomainKeys.ELEMENT_POISON);
            if ((effectFlags & DFCareer.EffectFlags.Fire) != 0 || elementType == DFCareer.Elements.Fire)
            {
                targetList.Add(CombatDomainKeys.ELEMENT_FIRE);
                isElemental = true;
            }
            if ((effectFlags & DFCareer.EffectFlags.Frost) != 0 || elementType == DFCareer.Elements.Frost)
            {
                targetList.Add(CombatDomainKeys.ELEMENT_FROST);
                targetList.Add(CombatDomainKeys.ELEMENT_COLD);
                isElemental = true;
            }
            if ((effectFlags & DFCareer.EffectFlags.Shock) != 0 || elementType == DFCareer.Elements.Shock)
            {
                targetList.Add(CombatDomainKeys.ELEMENT_SHOCK);
                isElemental = true;
            }
            if ((effectFlags & DFCareer.EffectFlags.Magic) != 0 || elementType == DFCareer.Elements.Magic)
                targetList.Add(CombatDomainKeys.ELEMENT_MAGIC);

            if (isElemental)
                targetList.Add(CombatDomainKeys.ELEMENT_ELEMENTAL);
            if (targetList.Count > 0)
                targetList.Add(CombatDomainKeys.ELEMENT_ALL);
        }

        private static int LookupBestElementValue(Dictionary<string, int> dict, List<string> keys)
        {
            if (dict == null || dict.Count == 0 || keys == null)
                return 0;
            for (int i = 0; i < keys.Count; i++)
            {
                if (dict.TryGetValue(keys[i], out int val))
                    return val;
            }
            return 0;
        }

    }
}