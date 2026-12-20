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
        private static readonly List<DaggerfallUnityItem> reusableEquipped = new List<DaggerfallUnityItem>(16);
        private static readonly List<DaggerfallUnityItem> reusableStruckItems = new List<DaggerfallUnityItem>(4);
        private static readonly List<string> reusableElementKeys = new List<string>(6);

        /// <summary>
        /// Resolves a floating-point multiplier from <paramref name="dict"/> using CSF's 3-tier
        /// weapon specificity cascade, returning <c>1.0f</c> when no key matches.
        /// </summary>
        public static float ResolveWeaponTypeMultiplierValue(Dictionary<string, float> dict, DaggerfallUnityItem weapon)
        {
            if (dict == null || dict.Count == 0)
                return 1.0f;

            if (weapon == null)
            {
                if (dict.TryGetValue(CombatDomainKeys.WEAPON_UNARMED, out float byUnarmed))
                    return Mathf.Max(0f, byUnarmed);
                return dict.TryGetValue(CombatDomainKeys.WEAPON_MELEE, out float byMelee) ? Mathf.Max(0f, byMelee) : 1.0f;
            }

            string enumName = WeaponClassificationHelper.GetCachedWeaponEnumName(weapon.TemplateIndex);
            if (!string.IsNullOrEmpty(enumName) && dict.TryGetValue(enumName, out float byEnum))
                return Mathf.Max(0f, byEnum);

            string templateName = weapon.ItemTemplate.name;
            if (!string.IsNullOrWhiteSpace(templateName))
            {
                string trimmed = templateName.Trim();
                if (!string.Equals(trimmed, enumName, StringComparison.OrdinalIgnoreCase) && dict.TryGetValue(trimmed, out float byTemplate))
                    return Mathf.Max(0f, byTemplate);
            }

            CustomMaterialDefinition weaponMat = CustomMaterialRegistry.GetMaterialForItem(weapon);
            if (WeaponClassificationHelper.TryResolveMaterialWeaponTags(dict, weaponMat, out float byTag))
                return Mathf.Max(0f, byTag);

            bool isBlunt = weapon.ItemTemplate.isBluntWeapon;
            if (isBlunt)
            {
                if (dict.TryGetValue(CombatDomainKeys.WEAPON_BLUNT, out float byBlunt))
                    return Mathf.Max(0f, byBlunt);
                if (dict.TryGetValue(CombatDomainKeys.WEAPON_CRUSHING, out float byCrush))
                    return Mathf.Max(0f, byCrush);
            }
            else if (WeaponClassificationHelper.IsPiercingWeapon(weapon))
            {
                if (dict.TryGetValue(CombatDomainKeys.WEAPON_PIERCING, out float byPierce))
                    return Mathf.Max(0f, byPierce);
            }
            else if (dict.TryGetValue(CombatDomainKeys.WEAPON_SLASHING, out float bySlash))
            {
                return Mathf.Max(0f, bySlash);
            }

            if (WeaponClassificationHelper.IsRangedWeapon(weapon))
            {
                if (dict.TryGetValue(CombatDomainKeys.WEAPON_RANGED, out float byRanged))
                    return Mathf.Max(0f, byRanged);
            }
            else if (dict.TryGetValue(CombatDomainKeys.WEAPON_MELEE, out float byMelee))
            {
                return Mathf.Max(0f, byMelee);
            }

            if (!isBlunt && dict.TryGetValue(CombatDomainKeys.WEAPON_EDGED, out float byEdged))
                return Mathf.Max(0f, byEdged);

            return 1.0f;
        }

        /// <summary>
        /// Resolves the combined outgoing <see cref="CustomMaterialDefinition.DamageMultiplierVsTarget"/>
        /// for <paramref name="weaponMat"/> against <paramref name="target"/>, multiplying any matching
        /// creature-specific and creature-group entries.
        /// </summary>
        public static float ResolveTargetDamageMultiplier(CustomMaterialDefinition weaponMat, DaggerfallEntity target)
        {
            Dictionary<string, float> dict = weaponMat?.DamageMultiplierVsTarget;
            if (dict == null || dict.Count == 0 || target == null)
                return 1.0f;

            float mult = 1.0f;
            if (target is EnemyEntity enemy)
            {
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
            }
            else if (target is PlayerEntity)
            {
                string playerGroup = EntityTargetClassificationHelper.ResolvePlayerTargetGroupKey();
                if (dict.TryGetValue(playerGroup, out float byPlayerGroup))
                    mult *= Mathf.Max(0f, byPlayerGroup);
            }
            return mult;
        }
        /// <summary>
        /// Computes the combined defender <see cref="CustomMaterialDefinition.DamageMultiplierVsWeaponType"/>
        /// across unbroken custom armor/shield pieces according to each piece's <see cref="DefenseStackMode"/>.
        /// </summary>
        public static float ComputeDefenderWeaponTypeDamageMultiplier(
            DaggerfallEntity defender,
            int struckBodyPart,
            DaggerfallUnityItem weapon)
        {
            if (defender == null || !CustomMaterialRegistry.HasAnyMaterials)
                return 1.0f;

            CustomMaterialDefenseStacker.FillDistinctEquippedItems(defender, reusableEquipped);
            if (reusableEquipped.Count == 0)
                return 1.0f;

            CustomMaterialDefenseStacker.FillPhysicalDefenseItemsForBodyPart(defender, struckBodyPart, reusableStruckItems);
            float combined = 1.0f;
            float highestDeviationMult = 1.0f;
            bool hasHighestCandidate = false;

            for (int i = 0; i < reusableEquipped.Count; i++)
            {
                DaggerfallUnityItem item = reusableEquipped[i];
                if (item.ItemGroup != ItemGroups.Armor && !item.IsShield)
                    continue;

                CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
                if (mat?.DamageMultiplierVsWeaponType == null || mat.DamageMultiplierVsWeaponType.Count == 0)
                    continue;

                if (mat.DefenseStackMode == DefenseStackMode.VanillaParity && !reusableStruckItems.Contains(item))
                    continue;

                float pieceMult = ResolveWeaponTypeMultiplierValue(mat.DamageMultiplierVsWeaponType, weapon);
                if (Mathf.Approximately(pieceMult, 1.0f))
                    continue;

                if (mat.DefenseStackMode == DefenseStackMode.HighestOnly)
                {
                    if (!hasHighestCandidate || Mathf.Abs(pieceMult - 1.0f) > Mathf.Abs(highestDeviationMult - 1.0f))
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

            if (hasHighestCandidate)
                combined *= highestDeviationMult;

            return Mathf.Max(0f, combined);
        }

        /// <summary>
        /// Computes the combined defender <see cref="CustomMaterialDefinition.ElementalDamageMultiplier"/>
        /// using slot-weighted full-set scaling under <see cref="DefenseStackMode.VanillaParity"/>,
        /// strongest-piece selection under <see cref="DefenseStackMode.HighestOnly"/>, or raw product under <see cref="DefenseStackMode.PerPiece"/>.
        /// </summary>
        public static float ComputeElementalDamageMultiplier(
            DaggerfallEntity target,
            DFCareer.Elements elementType,
            DFCareer.EffectFlags effectFlags,
            string effectKey = null)
        {
            if (target == null || !CustomMaterialRegistry.HasAnyMaterials)
                return 1.0f;

            CustomMaterialDefenseStacker.FillDistinctEquippedItems(target, reusableEquipped);
            if (reusableEquipped.Count == 0)
                return 1.0f;

            FillElementAndEffectLookupKeys(elementType, effectFlags, effectKey, reusableElementKeys);
            float weightedDeltaSum = 0f;
            float perPieceProduct = 1.0f;
            float highestDeviationMult = 1.0f;
            bool hasHighestCandidate = false;

            for (int i = 0; i < reusableEquipped.Count; i++)
            {
                DaggerfallUnityItem item = reusableEquipped[i];
                if (item.ItemGroup != ItemGroups.Armor && !item.IsShield)
                    continue;

                CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
                if (mat?.ElementalDamageMultiplier == null || mat.ElementalDamageMultiplier.Count == 0)
                    continue;

                float pieceMult = LookupBestElementMultiplier(mat.ElementalDamageMultiplier, reusableElementKeys);
                if (Mathf.Approximately(pieceMult, 1.0f))
                    continue;

                if (mat.DefenseStackMode == DefenseStackMode.HighestOnly)
                {
                    if (!hasHighestCandidate || Mathf.Abs(pieceMult - 1.0f) > Mathf.Abs(highestDeviationMult - 1.0f))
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
                    weightedDeltaSum += GetArmorSlotCoverageWeight(item) * (pieceMult - 1.0f);
                }
            }

            float weightedMult = Mathf.Max(0f, 1.0f + weightedDeltaSum);
            float finalMult = weightedMult * perPieceProduct * (hasHighestCandidate ? highestDeviationMult : 1.0f);
            return Mathf.Max(0f, finalMult);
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
                return -1f;

            FillElementAndEffectLookupKeys(elementType, effectFlags, effectKey, reusableElementKeys);
            if (!TryLookupBestElementMultiplier(mat.ConditionLossMultiplierVsElement, reusableElementKeys, out float elementMult))
                return -1f;

            return Mathf.Max(0f, mat.ConditionLossMultiplier * elementMult);
        }

        /// <summary>Returns DFU's proportional body-coverage weight for <paramref name="item"/> (clamped to 1.0 across a full set).</summary>
        private static float GetArmorSlotCoverageWeight(DaggerfallUnityItem item)
        {
            if (item == null)
                return 0f;
            if (item.IsShield)
                return 0.15f;

            switch (item.EquipSlot)
            {
                case EquipSlots.ChestArmor:
                    return 0.25f;
                case EquipSlots.LegsArmor:
                    return 0.20f;
                case EquipSlots.Head:
                case EquipSlots.Gloves:
                case EquipSlots.Feet:
                case EquipSlots.LeftArm:
                case EquipSlots.RightArm:
                    return 0.11f;
                default:
                    return 0.11f;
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