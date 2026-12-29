using System;
using System.Collections.Generic;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Resolves defensive modifiers keyed by weapon type (using a 3-tier specificity cascade from
    /// exact weapon identity/tags to martial damage class to broad melee/ranged delivery) and by
    /// striking weapon material (custom material ID/display name or vanilla <see cref="WeaponMaterialTypes"/>).
    /// </summary>
    /// <seealso cref="WeaponClassificationHelper"/>
    /// <seealso cref="CustomMaterialDefenseResolver"/>
    internal static class CustomMaterialWeaponAttackResolver
    {
        /// <summary>
        /// Evaluates a weapon-type defense dictionary against <paramref name="weapon"/> using a
        /// 3-tier specificity cascade (or Unarmed/Melee fallback when <paramref name="weapon"/> is <see langword="null"/>).
        /// </summary>
        /// <param name="dict">Weapon-type keyed signed modifier dictionary.</param>
        /// <param name="weapon">The striking <see cref="DaggerfallUnityItem"/>, or <see langword="null"/> for unarmed/monster strikes.</param>
        /// <returns>The highest-precedence matching modifier value, or <c>0</c> if none matched.</returns>
        public static int ResolveWeaponTypeDictionaryValue(Dictionary<string, int> dict, DaggerfallUnityItem weapon)
        {
            if (dict == null || dict.Count == 0)
                return 0;

            if (weapon == null)
                return ResolveUnarmedWeaponTypeValue(dict);

            if (TryResolveTier1WeaponIdentityOrTag(dict, weapon, out int tier1Value))
                return tier1Value;

            bool isBlunt = weapon.ItemTemplate.isBluntWeapon;
            if (TryResolveTier2WeaponDamageClass(dict, weapon, isBlunt, out int tier2Value))
                return tier2Value;

            return ResolveTier3WeaponDelivery(dict, weapon, isBlunt);
        }

        /// <summary>
        /// Evaluates a weapon-material defense dictionary against <paramref name="weapon"/>,
        /// checking custom material ID/display name first and falling back to vanilla <see cref="WeaponMaterialTypes"/>.
        /// </summary>
        /// <param name="dict">Weapon-material keyed signed modifier dictionary.</param>
        /// <param name="weapon">The striking <see cref="DaggerfallUnityItem"/>.</param>
        /// <returns>The matching modifier value, or <c>0</c> if none matched.</returns>
        public static int ResolveWeaponMaterialDictionaryValue(Dictionary<string, int> dict, DaggerfallUnityItem weapon)
        {
            if (dict == null || dict.Count == 0 || weapon == null)
                return 0;

            CustomMaterialDefinition weaponMat = CustomMaterialRegistry.GetMaterialForItem(weapon);
            if (weaponMat != null)
            {
                if (!string.IsNullOrWhiteSpace(weaponMat.MaterialId) &&
                    dict.TryGetValue(weaponMat.MaterialId.Trim(), out int byMatId))
                {
                    return byMatId;
                }

                if (!string.IsNullOrWhiteSpace(weaponMat.DisplayName) &&
                    dict.TryGetValue(weaponMat.DisplayName.Trim(), out int byDisplayName))
                {
                    return byDisplayName;
                }

                return 0;
            }

            WeaponMaterialTypes vanillaMat = (WeaponMaterialTypes)weapon.NativeMaterialValue;
            if (vanillaMat != WeaponMaterialTypes.None)
            {
                string vanillaName = WeaponClassificationHelper.GetCachedVanillaMaterialName(vanillaMat);
                if (dict.TryGetValue(vanillaName, out int byVanilla))
                    return byVanilla;
            }

            return 0;
        }

        /// <summary>
        /// Resolves unarmed / natural monster melee strikes (<c>"Unarmed"</c>, falling back to <c>"Melee"</c>).
        /// </summary>
        private static int ResolveUnarmedWeaponTypeValue(Dictionary<string, int> dict)
        {
            if (dict.TryGetValue(CombatDomainKeys.WEAPON_UNARMED, out int byUnarmed))
                return byUnarmed;

            return dict.TryGetValue(CombatDomainKeys.WEAPON_MELEE, out int byMelee) ? byMelee : 0;
        }

        /// <summary>
        /// Tier 1 (Most Specific): Matches exact <see cref="Weapons"/> enum name, template name,
        /// or custom <c>damage_tags</c> / material <see cref="CustomMaterialDefinition.Tags"/>.
        /// </summary>
        private static bool TryResolveTier1WeaponIdentityOrTag(
            Dictionary<string, int> dict,
            DaggerfallUnityItem weapon,
            out int value)
        {
            string enumName = WeaponClassificationHelper.GetCachedWeaponEnumName(weapon.TemplateIndex);
            if (!string.IsNullOrEmpty(enumName) && dict.TryGetValue(enumName, out value))
                return true;

            string templateName = weapon.ItemTemplate.name;
            if (!string.IsNullOrWhiteSpace(templateName))
            {
                string trimmedTemplate = templateName.Trim();
                if (!string.Equals(trimmedTemplate, enumName, StringComparison.OrdinalIgnoreCase) &&
                    dict.TryGetValue(trimmedTemplate, out value))
                {
                    return true;
                }
            }

            CustomMaterialDefinition weaponMat = CustomMaterialRegistry.GetMaterialForItem(weapon);
            return WeaponClassificationHelper.TryResolveMaterialWeaponTags(dict, weaponMat, out value);
        }

        /// <summary>
        /// Tier 2: Matches martial damage class (<c>"Blunt"</c>/<c>"Crushing"</c>, <c>"Piercing"</c>, or <c>"Slashing"</c>).
        /// </summary>
        private static bool TryResolveTier2WeaponDamageClass(
            Dictionary<string, int> dict,
            DaggerfallUnityItem weapon,
            bool isBlunt,
            out int value)
        {
            if (isBlunt)
            {
                if (dict.TryGetValue(CombatDomainKeys.WEAPON_BLUNT, out value))
                    return true;

                return dict.TryGetValue(CombatDomainKeys.WEAPON_CRUSHING, out value);
            }

            if (WeaponClassificationHelper.IsPiercingWeapon(weapon))
                return dict.TryGetValue(CombatDomainKeys.WEAPON_PIERCING, out value);

            return dict.TryGetValue(CombatDomainKeys.WEAPON_SLASHING, out value);
        }

        /// <summary>
        /// Tier 3 (Most General): Matches broad delivery (<c>"Ranged"</c> vs. <c>"Melee"</c>) or vanilla <c>"Edged"</c>.
        /// </summary>
        private static int ResolveTier3WeaponDelivery(
            Dictionary<string, int> dict,
            DaggerfallUnityItem weapon,
            bool isBlunt)
        {
            if (WeaponClassificationHelper.IsRangedWeapon(weapon))
            {
                if (dict.TryGetValue(CombatDomainKeys.WEAPON_RANGED, out int byRanged))
                    return byRanged;
            }
            else if (dict.TryGetValue(CombatDomainKeys.WEAPON_MELEE, out int byMelee))
            {
                return byMelee;
            }

            if (!isBlunt && dict.TryGetValue(CombatDomainKeys.WEAPON_EDGED, out int byEdged))
                return byEdged;

            return 0;
        }
    }
}
