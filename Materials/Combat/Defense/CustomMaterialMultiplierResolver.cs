using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Resolves granular floating-point damage and condition-loss multipliers across weapon types,
    /// target creatures/groups, and elemental/magical effects, honoring <see cref="DefenseStackMode"/>
    /// and DFU armor slot coverage weights.
    /// </summary>
    internal static class CustomMaterialMultiplierResolver
    {
        private const float NEUTRAL_MULTIPLIER = 1.0f;
        private const float NO_ELEMENTAL_WEAR_RULE = -1f;

        // DFU proportional body-coverage weights (sum = 1.0 across 7 armor slots; Shield = 0.15)
        private const float SHIELD_COVERAGE_WEIGHT = 0.15f;
        private const float CHEST_COVERAGE_WEIGHT = 0.25f;
        private const float LEGS_COVERAGE_WEIGHT = 0.20f;
        private const float MINOR_SLOT_COVERAGE_WEIGHT = 0.11f;

        private const int REUSABLE_EQUIPPED_CAPACITY = 16;
        private const int REUSABLE_STRUCK_CAPACITY = 4;
        private const int REUSABLE_ELEMENT_KEYS_CAPACITY = 6;

        private static readonly List<DaggerfallUnityItem> reusableEquipped = new List<DaggerfallUnityItem>(REUSABLE_EQUIPPED_CAPACITY);
        private static readonly List<DaggerfallUnityItem> reusableStruckItems = new List<DaggerfallUnityItem>(REUSABLE_STRUCK_CAPACITY);
        private static readonly List<string> reusableElementKeys = new List<string>(REUSABLE_ELEMENT_KEYS_CAPACITY);

        /// <summary>
        /// Resolves a floating-point multiplier from <paramref name="dict"/> using CSF's 3-tier
        /// weapon specificity cascade, returning <c>1.0f</c> when no key matches.
        /// </summary>
        /// <param name="dict">Weapon-keyed multiplier dictionary.</param>
        /// <param name="weapon">Equipped weapon item, or <see langword="null"/> for unarmed attacks.</param>
        /// <returns>Clamped non-negative multiplier, or <c>1.0f</c> when no rule matches.</returns>
        public static float ResolveWeaponTypeMultiplierValue(Dictionary<string, float> dict, DaggerfallUnityItem weapon)
        {
            if (dict == null || dict.Count == 0)
                return NEUTRAL_MULTIPLIER;

            if (weapon == null)
                return ResolveUnarmedMultiplier(dict);

            if (TryResolveExplicitWeaponKeyMultiplier(dict, weapon, out float byExplicit))
                return byExplicit;

            if (TryResolveWeaponDamageCategoryMultiplier(dict, weapon, out float byCategory))
                return byCategory;

            if (TryResolveWeaponRangeOrEdgedMultiplier(dict, weapon, out float byRangeOrEdged))
                return byRangeOrEdged;

            return NEUTRAL_MULTIPLIER;
        }

        private static float ResolveUnarmedMultiplier(Dictionary<string, float> dict)
        {
            if (dict.TryGetValue(CombatDomainKeys.WEAPON_UNARMED, out float byUnarmed))
                return Mathf.Max(0f, byUnarmed);
            return dict.TryGetValue(CombatDomainKeys.WEAPON_MELEE, out float byMelee)
                ? Mathf.Max(0f, byMelee)
                : NEUTRAL_MULTIPLIER;
        }

        private static bool TryResolveExplicitWeaponKeyMultiplier(
            Dictionary<string, float> dict,
            DaggerfallUnityItem weapon,
            out float value)
        {
            value = NEUTRAL_MULTIPLIER;
            string enumName = WeaponClassificationHelper.GetCachedWeaponEnumName(weapon.TemplateIndex);
            if (!string.IsNullOrEmpty(enumName) && dict.TryGetValue(enumName, out float byEnum))
            {
                value = Mathf.Max(0f, byEnum);
                return true;
            }

            string templateName = weapon.ItemTemplate.name;
            if (!string.IsNullOrWhiteSpace(templateName))
            {
                string trimmed = templateName.Trim();
                if (!string.Equals(trimmed, enumName, StringComparison.OrdinalIgnoreCase) && dict.TryGetValue(trimmed, out float byTemplate))
                {
                    value = Mathf.Max(0f, byTemplate);
                    return true;
                }
            }

            CustomMaterialDefinition weaponMat = CustomMaterialRegistry.GetMaterialForItem(weapon);
            if (WeaponClassificationHelper.TryResolveMaterialWeaponTags(dict, weaponMat, out float byTag))
            {
                value = Mathf.Max(0f, byTag);
                return true;
            }

            return false;
        }

        private static bool TryResolveWeaponDamageCategoryMultiplier(
            Dictionary<string, float> dict,
            DaggerfallUnityItem weapon,
            out float value)
        {
            value = NEUTRAL_MULTIPLIER;
            if (weapon.ItemTemplate.isBluntWeapon)
            {
                if (dict.TryGetValue(CombatDomainKeys.WEAPON_BLUNT, out float byBlunt))
                {
                    value = Mathf.Max(0f, byBlunt);
                    return true;
                }
                if (dict.TryGetValue(CombatDomainKeys.WEAPON_CRUSHING, out float byCrush))
                {
                    value = Mathf.Max(0f, byCrush);
                    return true;
                }
                return false;
            }

            if (WeaponClassificationHelper.IsPiercingWeapon(weapon))
            {
                if (dict.TryGetValue(CombatDomainKeys.WEAPON_PIERCING, out float byPierce))
                {
                    value = Mathf.Max(0f, byPierce);
                    return true;
                }
                return false;
            }

            if (dict.TryGetValue(CombatDomainKeys.WEAPON_SLASHING, out float bySlash))
            {
                value = Mathf.Max(0f, bySlash);
                return true;
            }

            return false;
        }

        private static bool TryResolveWeaponRangeOrEdgedMultiplier(
            Dictionary<string, float> dict,
            DaggerfallUnityItem weapon,
            out float value)
        {
            value = NEUTRAL_MULTIPLIER;
            if (WeaponClassificationHelper.IsRangedWeapon(weapon))
            {
                if (dict.TryGetValue(CombatDomainKeys.WEAPON_RANGED, out float byRanged))
                {
                    value = Mathf.Max(0f, byRanged);
                    return true;
                }
            }
            else if (dict.TryGetValue(CombatDomainKeys.WEAPON_MELEE, out float byMelee))
            {
                value = Mathf.Max(0f, byMelee);
                return true;
            }

            if (!weapon.ItemTemplate.isBluntWeapon && dict.TryGetValue(CombatDomainKeys.WEAPON_EDGED, out float byEdged))
            {
                value = Mathf.Max(0f, byEdged);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Resolves the combined outgoing <see cref="CustomMaterialDefinition.DamageMultiplierVsTarget"/>
        /// for <paramref name="weaponMat"/> against <paramref name="target"/>, multiplying any matching
        /// creature-specific and creature-group entries.
        /// </summary>
        /// <param name="weaponMat">Attacking weapon's custom material definition.</param>
        /// <param name="target">Defending entity.</param>
        /// <returns>Combined target damage multiplier (<c>1.0f</c> when unaffected).</returns>
        public static float ResolveTargetDamageMultiplier(CustomMaterialDefinition weaponMat, DaggerfallEntity target)
        {
            Dictionary<string, float> dict = weaponMat?.DamageMultiplierVsTarget;
            if (dict == null || dict.Count == 0 || target == null)
                return NEUTRAL_MULTIPLIER;

            if (target is EnemyEntity enemy)
                return ResolveEnemyTargetDamageMultiplier(dict, enemy);

            if (target is PlayerEntity)
            {
                string playerGroup = EntityTargetClassificationHelper.ResolvePlayerTargetGroupKey();
                if (dict.TryGetValue(playerGroup, out float byPlayerGroup))
                    return Mathf.Max(0f, byPlayerGroup);
            }

            return NEUTRAL_MULTIPLIER;
        }

        private static float ResolveEnemyTargetDamageMultiplier(Dictionary<string, float> dict, EnemyEntity enemy)
        {
            float mult = NEUTRAL_MULTIPLIER;
            int mobileId = enemy.MobileEnemy.ID;
            string idStr = EntityTargetClassificationHelper.GetCachedMobileIdString(mobileId);
            string enumStr = EntityTargetClassificationHelper.GetCachedMobileTypeName(mobileId);
            if (dict.TryGetValue(idStr, out float byId))
                mult *= Mathf.Max(0f, byId);
            else if (dict.TryGetValue(enumStr, out float byEnum))
                mult *= Mathf.Max(0f, byEnum);

            string locName = EntityTargetClassificationHelper.GetCachedLocalizedEnemyName(mobileId);
            string rawName = !string.IsNullOrWhiteSpace(enemy.Name) ? enemy.Name.Trim() : null;
            if (locName != null && !string.Equals(locName, enumStr, StringComparison.OrdinalIgnoreCase) && dict.TryGetValue(locName, out float byLoc))
                mult *= Mathf.Max(0f, byLoc);
            else if (rawName != null && !string.Equals(rawName, enumStr, StringComparison.OrdinalIgnoreCase) && dict.TryGetValue(rawName, out float byRaw))
                mult *= Mathf.Max(0f, byRaw);

            DFCareer.EnemyGroups group = EntityTargetClassificationHelper.GetEffectiveEnemyGroup(enemy);
            if (dict.TryGetValue(EntityTargetClassificationHelper.GetCachedEnemyGroupName(group), out float byGroup))
                mult *= Mathf.Max(0f, byGroup);
            else if (group == DFCareer.EnemyGroups.Animals && dict.TryGetValue(MonsterGroupNames.ANIMAL, out float byAnimal))
                mult *= Mathf.Max(0f, byAnimal);

            if (group == DFCareer.EnemyGroups.None && EntityTargetClassificationHelper.IsAtronach(enemy.CareerIndex) && dict.TryGetValue(MonsterGroupNames.ATRONACHS, out float byAtronach))
                mult *= Mathf.Max(0f, byAtronach);
            if (EntityTargetClassificationHelper.IsFey(enemy.CareerIndex) && dict.TryGetValue(MonsterGroupNames.FEY, out float byFey))
                mult *= Mathf.Max(0f, byFey);

            return mult;
        }
        /// <summary>
        /// Computes the combined defender <see cref="CustomMaterialDefinition.DamageMultiplierVsWeaponType"/>
        /// across unbroken custom armor/shield pieces according to each piece's <see cref="DefenseStackMode"/>.
        /// </summary>
        /// <param name="defender">Defending entity.</param>
        /// <param name="struckBodyPart">Struck <see cref="BodyParts"/> integer index.</param>
        /// <param name="weapon">Attacking weapon item, or <see langword="null"/> for unarmed attacks.</param>
        /// <returns>Combined defender weapon-type multiplier (<c>1.0f</c> when unaffected).</returns>
        public static float ComputeDefenderWeaponTypeDamageMultiplier(
            DaggerfallEntity defender,
            int struckBodyPart,
            DaggerfallUnityItem weapon)
        {
            if (defender == null || !CustomMaterialRegistry.HasAnyMaterials)
                return NEUTRAL_MULTIPLIER;

            CustomMaterialDefenseStacker.FillDistinctEquippedItems(defender, reusableEquipped);
            if (reusableEquipped.Count == 0)
                return NEUTRAL_MULTIPLIER;

            CustomMaterialDefenseStacker.FillPhysicalDefenseItemsForBodyPart(defender, struckBodyPart, reusableStruckItems);
            float combined = NEUTRAL_MULTIPLIER;
            float highestDeviationMult = NEUTRAL_MULTIPLIER;
            bool hasHighestCandidate = false;

            for (int i = 0; i < reusableEquipped.Count; i++)
            {
                AccumulateDefenderWeaponTypePiece(
                    reusableEquipped[i], weapon, ref combined, ref highestDeviationMult, ref hasHighestCandidate);
            }

            if (hasHighestCandidate)
                combined *= highestDeviationMult;

            float result = Mathf.Max(0f, combined);
            if (CustomSkillFrameworkMod.VerboseLogging && !Mathf.Approximately(result, NEUTRAL_MULTIPLIER))
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialMultiplierResolver.ComputeDefenderWeaponTypeDamageMultiplier: defender='{defender.Name}', part={struckBodyPart} -> {result:F2}x.");

            return result;
        }

        private static void AccumulateDefenderWeaponTypePiece(
            DaggerfallUnityItem item,
            DaggerfallUnityItem weapon,
            ref float combined,
            ref float highestDeviationMult,
            ref bool hasHighestCandidate)
        {
            if (item.ItemGroup != ItemGroups.Armor && !item.IsShield)
                return;

            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (mat?.DamageMultiplierVsWeaponType == null || mat.DamageMultiplierVsWeaponType.Count == 0)
                return;

            if (mat.DefenseStackMode == DefenseStackMode.VanillaParity && !reusableStruckItems.Contains(item))
                return;

            float pieceMult = ResolveWeaponTypeMultiplierValue(mat.DamageMultiplierVsWeaponType, weapon);
            if (Mathf.Approximately(pieceMult, NEUTRAL_MULTIPLIER))
                return;

            if (mat.DefenseStackMode == DefenseStackMode.HighestOnly)
            {
                if (!hasHighestCandidate || Mathf.Abs(pieceMult - NEUTRAL_MULTIPLIER) > Mathf.Abs(highestDeviationMult - NEUTRAL_MULTIPLIER))
                {
                    highestDeviationMult = pieceMult;
                    hasHighestCandidate = true;
                }
            }
            else
            {
                combined *= pieceMult;
            }
        }

        /// <summary>
        /// Computes the combined defender <see cref="CustomMaterialDefinition.ElementalDamageMultiplier"/>
        /// using slot-weighted full-set scaling under <see cref="DefenseStackMode.VanillaParity"/>,
        /// strongest-piece selection under <see cref="DefenseStackMode.HighestOnly"/>, or raw product under <see cref="DefenseStackMode.PerPiece"/>.
        /// </summary>
        /// <param name="target">Defending entity.</param>
        /// <param name="elementType">DFU <see cref="DFCareer.Elements"/> category.</param>
        /// <param name="effectFlags">DFU <see cref="DFCareer.EffectFlags"/> bitmask.</param>
        /// <param name="effectKey">Optional specific spell effect key.</param>
        /// <returns>Combined elemental damage multiplier (<c>1.0f</c> when unaffected).</returns>
        public static float ComputeElementalDamageMultiplier(
            DaggerfallEntity target,
            DFCareer.Elements elementType,
            DFCareer.EffectFlags effectFlags,
            string effectKey = null)
        {
            if (target == null || !CustomMaterialRegistry.HasAnyMaterials)
                return NEUTRAL_MULTIPLIER;

            CustomMaterialDefenseStacker.FillDistinctEquippedItems(target, reusableEquipped);
            if (reusableEquipped.Count == 0)
                return NEUTRAL_MULTIPLIER;

            FillElementAndEffectLookupKeys(elementType, effectFlags, effectKey, reusableElementKeys);
            float weightedDeltaSum = 0f;
            float perPieceProduct = NEUTRAL_MULTIPLIER;
            float highestDeviationMult = NEUTRAL_MULTIPLIER;
            bool hasHighestCandidate = false;

            for (int i = 0; i < reusableEquipped.Count; i++)
            {
                AccumulateElementalPieceMultiplier(
                    reusableEquipped[i], ref weightedDeltaSum, ref perPieceProduct, ref highestDeviationMult, ref hasHighestCandidate);
            }

            float weightedMult = Mathf.Max(0f, NEUTRAL_MULTIPLIER + weightedDeltaSum);
            float finalMult = weightedMult * perPieceProduct * (hasHighestCandidate ? highestDeviationMult : NEUTRAL_MULTIPLIER);
            float clamped = Mathf.Max(0f, finalMult);

            if (CustomSkillFrameworkMod.VerboseLogging && !Mathf.Approximately(clamped, NEUTRAL_MULTIPLIER))
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialMultiplierResolver.ComputeElementalDamageMultiplier: target='{target.Name}', element={elementType} -> {clamped:F2}x.");

            return clamped;
        }

        private static void AccumulateElementalPieceMultiplier(
            DaggerfallUnityItem item,
            ref float weightedDeltaSum,
            ref float perPieceProduct,
            ref float highestDeviationMult,
            ref bool hasHighestCandidate)
        {
            if (item.ItemGroup != ItemGroups.Armor && !item.IsShield)
                return;

            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (mat?.ElementalDamageMultiplier == null || mat.ElementalDamageMultiplier.Count == 0)
                return;

            float pieceMult = LookupBestElementMultiplier(mat.ElementalDamageMultiplier, reusableElementKeys);
            if (Mathf.Approximately(pieceMult, NEUTRAL_MULTIPLIER))
                return;

            if (mat.DefenseStackMode == DefenseStackMode.HighestOnly)
            {
                if (!hasHighestCandidate || Mathf.Abs(pieceMult - NEUTRAL_MULTIPLIER) > Mathf.Abs(highestDeviationMult - NEUTRAL_MULTIPLIER))
                {
                    highestDeviationMult = pieceMult;
                    hasHighestCandidate = true;
                }
            }
            else if (mat.DefenseStackMode == DefenseStackMode.PerPiece)
            {
                perPieceProduct *= pieceMult;
            }
            else
            {
                // VanillaParity: 7-piece full-set slot weights (Cuirass 25%, Greaves 20%, other slots 11%, Shield 15%)
                weightedDeltaSum += GetArmorSlotCoverageWeight(item) * (pieceMult - NEUTRAL_MULTIPLIER);
            }
        }

        /// <summary>
        /// Resolves the combined physical condition-loss multiplier for <paramref name="item"/>
        /// (<see cref="CustomMaterialDefinition.ConditionLossMultiplier"/> for armor/shields or
        /// <see cref="CustomMaterialDefinition.EffectiveWeaponConditionLossMultiplier"/> for weapons,
        /// multiplied by <see cref="CustomMaterialDefinition.ConditionLossMultiplierVsWeaponType"/>).
        /// </summary>
        public static float ResolvePhysicalConditionLossMultiplier(
            DaggerfallUnityItem item,
            CustomMaterialDefinition mat,
            DaggerfallUnityItem attackingWeapon)
        {
            if (item == null || mat == null)
                return 1.0f;

            bool isWeapon = item.ItemGroup == ItemGroups.Weapons && !item.IsShield;
            float baseLossMult = isWeapon ? mat.EffectiveWeaponConditionLossMultiplier : mat.ConditionLossMultiplier;
            if (baseLossMult <= 0f)
                return 0f;

            // Weapons match their own weapon type/tags; armor/shields match the incoming attacking weapon.
            DaggerfallUnityItem lookupWeapon = isWeapon ? item : attackingWeapon;
            float typeMult = ResolveWeaponTypeMultiplierValue(mat.ConditionLossMultiplierVsWeaponType, lookupWeapon);
            return Mathf.Max(0f, baseLossMult * typeMult);
        }

        /// <summary>
        /// Resolves the elemental condition-loss multiplier (<see cref="CustomMaterialDefinition.ConditionLossMultiplier"/>
        /// multiplied by <see cref="CustomMaterialDefinition.ConditionLossMultiplierVsElement"/>) for an
        /// equipped armor/shield piece, returning <c>-1f</c> if no elemental wear rule is configured on <paramref name="mat"/>.
        /// </summary>
        public static float ResolveElementalConditionLossMultiplier(
            CustomMaterialDefinition mat,
            DFCareer.Elements elementType,
            DFCareer.EffectFlags effectFlags,
            string effectKey)
        {
            if (mat?.ConditionLossMultiplierVsElement == null || mat.ConditionLossMultiplierVsElement.Count == 0)
                return NO_ELEMENTAL_WEAR_RULE;

            FillElementAndEffectLookupKeys(elementType, effectFlags, effectKey, reusableElementKeys);
            if (!TryLookupBestElementMultiplier(mat.ConditionLossMultiplierVsElement, reusableElementKeys, out float elementMult))
                return NO_ELEMENTAL_WEAR_RULE;

            return Mathf.Max(0f, mat.ConditionLossMultiplier * elementMult);
        }

        /// <summary>
        /// Returns DFU's proportional body-coverage weight for <paramref name="item"/> (summing to <c>1.0</c> across a 7-piece armor set).
        /// </summary>
        private static float GetArmorSlotCoverageWeight(DaggerfallUnityItem item)
        {
            if (item == null)
                return 0f;
            if (item.IsShield)
                return SHIELD_COVERAGE_WEIGHT;

            switch (item.EquipSlot)
            {
                case EquipSlots.ChestArmor:
                    return CHEST_COVERAGE_WEIGHT;
                case EquipSlots.LegsArmor:
                    return LEGS_COVERAGE_WEIGHT;
                case EquipSlots.Head:
                case EquipSlots.Gloves:
                case EquipSlots.Feet:
                case EquipSlots.LeftArm:
                case EquipSlots.RightArm:
                default:
                    return MINOR_SLOT_COVERAGE_WEIGHT;
            }
        }

        private static void FillElementAndEffectLookupKeys(
            DFCareer.Elements elementType,
            DFCareer.EffectFlags effectFlags,
            string effectKey,
            List<string> targetList)
        {
            targetList.Clear();
            if (!string.IsNullOrWhiteSpace(effectKey))
                targetList.Add(effectKey.Trim());

            if ((effectFlags & DFCareer.EffectFlags.Paralysis) != 0)
                targetList.Add(CombatDomainKeys.ELEMENT_PARALYSIS);
            if ((effectFlags & DFCareer.EffectFlags.Disease) != 0)
                targetList.Add(CombatDomainKeys.ELEMENT_DISEASE);
            if ((effectFlags & DFCareer.EffectFlags.Poison) != 0 || elementType == DFCareer.Elements.DiseaseOrPoison)
                targetList.Add(CombatDomainKeys.ELEMENT_POISON);

            bool isElemental = false;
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
        private static float LookupBestElementMultiplier(Dictionary<string, float> dict, List<string> keys)
        {
            return TryLookupBestElementMultiplier(dict, keys, out float val) ? val : 1.0f;
        }

        private static bool TryLookupBestElementMultiplier(Dictionary<string, float> dict, List<string> keys, out float value)
        {
            value = 1.0f;
            if (dict == null || dict.Count == 0 || keys == null)
                return false;

            for (int i = 0; i < keys.Count; i++)
            {
                if (dict.TryGetValue(keys[i], out float found))
                {
                    value = Mathf.Max(0f, found);
                    return true;
                }
            }
            return false;
        }
    }
}