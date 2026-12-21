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

        private static readonly BodyParts[] improvedBucklerParts =
            { BodyParts.LeftArm, BodyParts.Hands };
        private static readonly BodyParts[] improvedRoundShieldParts =
            { BodyParts.LeftArm, BodyParts.Hands, BodyParts.Chest };
        private static readonly BodyParts[] improvedKiteShieldParts =
            { BodyParts.LeftArm, BodyParts.Hands, BodyParts.Chest, BodyParts.Legs };
        private static readonly BodyParts[] improvedTowerShieldParts =
            { BodyParts.Head, BodyParts.LeftArm, BodyParts.Chest, BodyParts.Hands, BodyParts.Legs };

        /// <summary>
        /// Resolves the <see cref="BodyParts"/> protected by <paramref name="shield"/>, accounting for
        /// <c>SphincterVision Improved Shields</c> coverage rules when active (covering both vanilla
        /// template indices <c>109..112</c> and custom subclass indices <c>877..880</c>).
        /// </summary>
        /// <param name="shield">The equipped or inspected shield item.</param>
        /// <returns>The protected <see cref="BodyParts"/> array, or an empty array when invalid.</returns>
        internal static BodyParts[] ResolveEffectiveShieldBodyParts(DaggerfallUnityItem shield)
        {
            if (shield == null || !shield.IsShield)
                return Array.Empty<BodyParts>();

            if (SvaCompatBridge.IsImprovedShieldsActive)
            {
                switch (shield.TemplateIndex)
                {
                    case 109:
                    case 877:
                        return improvedBucklerParts;
                    case 110:
                    case 878:
                        return improvedRoundShieldParts;
                    case 111:
                    case 879:
                        return improvedKiteShieldParts;
                    case 112:
                    case 880:
                        return improvedTowerShieldParts;
                }
            }

            return shield.GetShieldProtectedBodyParts() ?? Array.Empty<BodyParts>();
        }

        /// <summary>
        /// Computes the effective total shield armor rating for <paramref name="shield"/>, preventing
        /// <c>SphincterVision Improved Shields</c>' <c>nativeMaterialValue</c> <c>default (-2 + 3 = 1)</c>
        /// fallback on custom materials by mapping <see cref="CustomMaterialDefinition.EquivalentTier"/>
        /// to Improved Shields' material bonus (<c>-1..+6</c> plus <c>+3</c>, clamped to <c>&gt;= 1</c>)
        /// and adding <see cref="CustomMaterialDefinition.ShieldArmorRating"/> (halved for artifacts).
        /// </summary>
        /// <param name="shield">The shield item being evaluated.</param>
        /// <param name="mat">Optional <see cref="CustomMaterialDefinition"/> applied to <paramref name="shield"/>.</param>
        /// <returns>The resolved total shield armor value.</returns>
        internal static int ResolveEffectiveShieldArmorValue(DaggerfallUnityItem shield, CustomMaterialDefinition mat)
        {
            if (shield == null || !shield.IsShield)
                return 0;

            int customBonus = (mat != null && mat.ShieldArmorRating != 0)
                ? (shield.IsArtifact ? mat.ShieldArmorRating / 2 : mat.ShieldArmorRating)
                : 0;

            // Only replace base AR when ShieldChange has swapped the item into ShieldChangeMod.Items.*
            // (where ShieldChange.ShieldArmorValue fell back to default -2 + 3 = 1). Unconverted
            // DaggerfallUnityItem shields still return vanilla GetShieldArmorValue() (1..4).
            if (SvaCompatBridge.IsImprovedShieldsActive && mat != null &&
                string.Equals(shield.GetType().Namespace, ModCompatKeys.SVA_IMPROVED_SHIELDS_NAMESPACE, StringComparison.Ordinal))
            {
                int tierBonus = MapEquivalentTierToImprovedShieldBonus(mat.EquivalentTier);
                int improvedBaseAr = Math.Max(1, tierBonus + 3);
                return improvedBaseAr + customBonus;
            }

            return shield.GetShieldArmorValue() + customBonus;
        }

        internal static int MapEquivalentTierToImprovedShieldBonus(WeaponMaterialTypes tier)
        {
            switch (tier)
            {
                case WeaponMaterialTypes.Iron: return -1;
                case WeaponMaterialTypes.Steel: return 0;
                case WeaponMaterialTypes.Silver:
                case WeaponMaterialTypes.Elven: return 1;
                case WeaponMaterialTypes.Dwarven: return 2;
                case WeaponMaterialTypes.Mithril: return 3;
                case WeaponMaterialTypes.Adamantium:
                case WeaponMaterialTypes.Ebony: return 4;
                case WeaponMaterialTypes.Orcish: return 5;
                case WeaponMaterialTypes.Daedric: return 6;
                default: return -1;
            }
        }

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