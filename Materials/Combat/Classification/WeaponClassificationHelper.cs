using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Provides zero-allocation cached weapon/material enum name lookups, martial damage-class
    /// predicates (piercing vs. ranged vs. blunt/slashing), and custom material weapon-tag
    /// matching shared across weapon-type and weapon-material resolvers.
    /// </summary>
    /// <seealso cref="CustomMaterialWeaponAttackResolver"/>
    internal static class WeaponClassificationHelper
    {
        private static readonly Dictionary<int, string> weaponEnumNameCache =
            new Dictionary<int, string>();

        private static readonly Dictionary<WeaponMaterialTypes, string> vanillaMaterialNameCache =
            new Dictionary<WeaponMaterialTypes, string>();

        /// <summary>
        /// Returns the cached <see cref="Weapons"/> enum member name for <paramref name="templateIndex"/>,
        /// or <see langword="null"/> if the template index is outside the vanilla enum.
        /// </summary>
        internal static string GetCachedWeaponEnumName(int templateIndex)
        {
            if (!weaponEnumNameCache.TryGetValue(templateIndex, out string name))
            {
                if (Enum.IsDefined(typeof(Weapons), templateIndex))
                    name = ((Weapons)templateIndex).ToString();
                else if (!CustomTomeOfBattleAddendumCompat.TryGetWeaponClassificationName(templateIndex, out name))
                    name = null;
                weaponEnumNameCache[templateIndex] = name;
            }
            return name;
        }

        /// <summary>
        /// Returns the cached <see cref="WeaponMaterialTypes"/> enum member name for <paramref name="matType"/>.
        /// </summary>
        internal static string GetCachedVanillaMaterialName(WeaponMaterialTypes matType)
        {
            if (!vanillaMaterialNameCache.TryGetValue(matType, out string name))
            {
                name = matType.ToString();
                vanillaMaterialNameCache[matType] = name;
            }
            return name;
        }

        /// <summary>
        /// Checks whether any custom <c>DamageTags</c> property or <see cref="CustomMaterialDefinition.Tags"/>
        /// entry on <paramref name="weaponMat"/> matches a key in <paramref name="dict"/>.
        /// </summary>
        /// <param name="dict">The defense-by-weapon-type lookup dictionary.</param>
        /// <param name="weaponMat">The attacker's custom weapon material definition.</param>
        /// <param name="value">Receives the matched modifier value when <see langword="true"/> is returned.</param>
        /// <returns><see langword="true"/> if any tag on <paramref name="weaponMat"/> matched <paramref name="dict"/>; otherwise <see langword="false"/>.</returns>
        internal static bool TryResolveMaterialWeaponTags(
            Dictionary<string, int> dict,
            CustomMaterialDefinition weaponMat,
            out int value)
        {
            value = 0;
            if (weaponMat == null || dict == null)
                return false;

            // Check explicit custom DamageTags first, then fall back to general material Tags.
            if (weaponMat.CustomProperties != null &&
                weaponMat.CustomProperties.TryGetValue(CombatDomainKeys.CUSTOM_PROP_DAMAGE_TAGS, out object rawDamageTags) &&
                rawDamageTags is IEnumerable<string> damageTags &&
                TryMatchAnyTagInDictionary(damageTags, dict, out value))
            {
                return true;
            }

            return TryMatchAnyTagInDictionary(weaponMat.Tags, dict, out value);
        }

        /// <summary>
        /// Scans <paramref name="tags"/> in order and returns the first non-whitespace entry
        /// present in <paramref name="dict"/>.
        /// </summary>
        /// <summary>
        /// Checks whether any custom <c>DamageTags</c> property or <see cref="CustomMaterialDefinition.Tags"/>
        /// entry on <paramref name="weaponMat"/> matches a key in <paramref name="dict"/>.
        /// </summary>
        internal static bool TryResolveMaterialWeaponTags(
            Dictionary<string, float> dict,
            CustomMaterialDefinition weaponMat,
            out float value)
        {
            value = 1.0f;
            if (weaponMat == null || dict == null)
                return false;

            if (weaponMat.CustomProperties != null &&
                weaponMat.CustomProperties.TryGetValue(CombatDomainKeys.CUSTOM_PROP_DAMAGE_TAGS, out object rawDamageTags) &&
                rawDamageTags is IEnumerable<string> damageTags &&
                TryMatchAnyTagInDictionary(damageTags, dict, out value))
            {
                return true;
            }

            return TryMatchAnyTagInDictionary(weaponMat.Tags, dict, out value);
        }

        private static bool TryMatchAnyTagInDictionary(
            IEnumerable<string> tags,
            Dictionary<string, int> dict,
            out int value)
        {
            value = 0;
            if (tags == null)
                return false;

            foreach (string tag in tags)
            {
                if (!string.IsNullOrWhiteSpace(tag) && dict.TryGetValue(tag.Trim(), out value))
                    return true;
            }

            return false;
        }

        private static bool TryMatchAnyTagInDictionary(
            IEnumerable<string> tags,
            Dictionary<string, float> dict,
            out float value)
        {
            value = 1.0f;
            if (tags == null)
                return false;

            foreach (string tag in tags)
            {
                if (!string.IsNullOrWhiteSpace(tag) && dict.TryGetValue(tag.Trim(), out value))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Returns whether <paramref name="weapon"/> deals piercing damage (Short Blade, Archery/bows,
        /// arrows, daggers, tantos, or shortswords).
        /// </summary>
        internal static bool IsPiercingWeapon(DaggerfallUnityItem weapon)
        {
            if (IsRangedWeapon(weapon))
                return true;

            if (weapon.GetWeaponSkillIDAsShort() == (short)DFCareer.Skills.ShortBlade)
                return true;

            int idx = weapon.TemplateIndex;
            return idx == (int)Weapons.Dagger ||
                   idx == (int)Weapons.Tanto ||
                   idx == (int)Weapons.Shortsword;
        }

        /// <summary>
        /// Returns whether <paramref name="weapon"/> is a ranged bow or ammunition projectile.
        /// </summary>
        internal static bool IsRangedWeapon(DaggerfallUnityItem weapon)
        {
            if (weapon.GetWeaponSkillIDAsShort() == (short)DFCareer.Skills.Archery)
                return true;

            if (CustomTomeOfBattleAddendumCompat.IsRangedTobaWeapon(weapon))
                return true;

            int idx = weapon.TemplateIndex;
            return idx == (int)Weapons.Short_Bow ||
                   idx == (int)Weapons.Long_Bow ||
                   idx == (int)Weapons.Arrow;
        }
    }
}
