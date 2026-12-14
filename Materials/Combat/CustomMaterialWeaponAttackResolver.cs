using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    internal static class CustomMaterialWeaponAttackResolver
    {
        private static readonly Dictionary<int, string> weaponEnumNameCache =
            new Dictionary<int, string>();

        private static readonly Dictionary<WeaponMaterialTypes, string> vanillaMaterialNameCache =
            new Dictionary<WeaponMaterialTypes, string>();

        private static string GetCachedWeaponEnumName(int templateIndex)
        {
            if (!weaponEnumNameCache.TryGetValue(templateIndex, out string name))
            {
                name = Enum.IsDefined(typeof(Weapons), templateIndex)
                    ? ((Weapons)templateIndex).ToString()
                    : null;
                weaponEnumNameCache[templateIndex] = name;
            }
            return name;
        }

        private static string GetCachedVanillaMaterialName(WeaponMaterialTypes matType)
        {
            if (!vanillaMaterialNameCache.TryGetValue(matType, out string name))
            {
                name = matType.ToString();
                vanillaMaterialNameCache[matType] = name;
            }
            return name;
        }

        public static int ResolveWeaponTypeDictionaryValue(Dictionary<string, int> dict, DaggerfallUnityItem weapon)
        {
            if (dict == null || dict.Count == 0)
                return 0;

            if (weapon == null)
            {
                // Tier 2: Unarmed / monster natural melee (does not fall back to Blunt)
                if (dict.TryGetValue(CombatDomainKeys.WEAPON_UNARMED, out int byUnarmed))
                    return byUnarmed;

                // Tier 3: Broad delivery class
                if (dict.TryGetValue(CombatDomainKeys.WEAPON_MELEE, out int byMelee))
                    return byMelee;

                return 0;
            }

            // Tier 1 (Most Specific): Exact weapon enum/template name or custom damage/weapon tags
            string enumName = GetCachedWeaponEnumName(weapon.TemplateIndex);
            if (!string.IsNullOrEmpty(enumName) && dict.TryGetValue(enumName, out int byEnumName))
                return byEnumName;

            string templateName = weapon.ItemTemplate.name;
            if (!string.IsNullOrWhiteSpace(templateName))
            {
                string trimmedTemplate = templateName.Trim();
                if (!string.Equals(trimmedTemplate, enumName, StringComparison.OrdinalIgnoreCase) &&
                    dict.TryGetValue(trimmedTemplate, out int byTemplateName))
                {
                    return byTemplateName;
                }
            }

            CustomMaterialDefinition weaponMat = CustomMaterialRegistry.GetMaterialForItem(weapon);
            if (weaponMat != null)
            {
                if (weaponMat.CustomProperties != null &&
                    weaponMat.CustomProperties.TryGetValue(CombatDomainKeys.CUSTOM_PROP_DAMAGE_TAGS, out object rawDamageTags) &&
                    rawDamageTags is IEnumerable<string> damageTags)
                {
                    foreach (string tag in damageTags)
                    {
                        if (!string.IsNullOrWhiteSpace(tag) && dict.TryGetValue(tag.Trim(), out int byDamageTag))
                            return byDamageTag;
                    }
                }

                if (weaponMat.Tags != null)
                {
                    for (int i = 0; i < weaponMat.Tags.Count; i++)
                    {
                        string tag = weaponMat.Tags[i];
                        if (!string.IsNullOrWhiteSpace(tag) && dict.TryGetValue(tag.Trim(), out int byMatTag))
                            return byMatTag;
                    }
                }
            }

            // Tier 2: Martial damage type (Blunt/Crushing, Piercing, Slashing)
            bool isBlunt = weapon.ItemTemplate.isBluntWeapon;
            if (isBlunt)
            {
                if (dict.TryGetValue(CombatDomainKeys.WEAPON_BLUNT, out int byBlunt))
                    return byBlunt;
                if (dict.TryGetValue(CombatDomainKeys.WEAPON_CRUSHING, out int byCrushing))
                    return byCrushing;
            }
            else if (IsPiercingWeapon(weapon))
            {
                if (dict.TryGetValue(CombatDomainKeys.WEAPON_PIERCING, out int byPiercing))
                    return byPiercing;
            }
            else
            {
                if (dict.TryGetValue(CombatDomainKeys.WEAPON_SLASHING, out int bySlashing))
                    return bySlashing;
            }

            // Tier 3 (Most General): Broad delivery (Ranged / Melee) or vanilla Edged (!isBluntWeapon)
            bool isRanged = IsRangedWeapon(weapon);
            if (isRanged)
            {
                if (dict.TryGetValue(CombatDomainKeys.WEAPON_RANGED, out int byRanged))
                    return byRanged;
            }
            else
            {
                if (dict.TryGetValue(CombatDomainKeys.WEAPON_MELEE, out int byMelee))
                    return byMelee;
            }

            if (!isBlunt && dict.TryGetValue(CombatDomainKeys.WEAPON_EDGED, out int byEdged))
                return byEdged;

            return 0;
        }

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
                string vanillaName = GetCachedVanillaMaterialName(vanillaMat);
                if (dict.TryGetValue(vanillaName, out int byVanilla))
                    return byVanilla;
            }

            return 0;
        }

        private static bool IsPiercingWeapon(DaggerfallUnityItem weapon)
        {
            short skillId = weapon.GetWeaponSkillIDAsShort();
            if (skillId == (short)DFCareer.Skills.ShortBlade || skillId == (short)DFCareer.Skills.Archery)
                return true;

            int idx = weapon.TemplateIndex;
            return idx == (int)Weapons.Dagger ||
                   idx == (int)Weapons.Tanto ||
                   idx == (int)Weapons.Shortsword ||
                   idx == (int)Weapons.Short_Bow ||
                   idx == (int)Weapons.Long_Bow ||
                   idx == (int)Weapons.Arrow;
        }

        private static bool IsRangedWeapon(DaggerfallUnityItem weapon)
        {
            if (weapon.GetWeaponSkillIDAsShort() == (short)DFCareer.Skills.Archery)
                return true;

            int idx = weapon.TemplateIndex;
            return idx == (int)Weapons.Short_Bow ||
                   idx == (int)Weapons.Long_Bow ||
                   idx == (int)Weapons.Arrow;
        }
    }
}
