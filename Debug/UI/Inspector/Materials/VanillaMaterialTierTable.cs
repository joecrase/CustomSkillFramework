using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Provides reference lookup tables for Daggerfall's 10 standard weapon and plate armor
    /// material tiers (<see cref="WeaponMaterialTypes.Iron"/> through <see cref="WeaponMaterialTypes.Daedric"/>).
    /// </summary>
    /// <seealso cref="VanillaMaterialCatalogBuilder"/>
    /// <seealso cref="CustomMaterialDebugPanel"/>
    internal static class VanillaMaterialTierTable
    {
        /// <summary>
        /// Ordered array of Daggerfall's 10 standard metallic/crystalline weapon material tiers (<c>0..9</c>).
        /// </summary>
        internal static readonly WeaponMaterialTypes[] StandardWeaponTiers =
        {
            WeaponMaterialTypes.Iron,
            WeaponMaterialTypes.Steel,
            WeaponMaterialTypes.Silver,
            WeaponMaterialTypes.Elven,
            WeaponMaterialTypes.Dwarven,
            WeaponMaterialTypes.Mithril,
            WeaponMaterialTypes.Adamantium,
            WeaponMaterialTypes.Ebony,
            WeaponMaterialTypes.Orcish,
            WeaponMaterialTypes.Daedric
        };

        /// <summary>
        /// Returns Daggerfall's native flat weapon damage modifier for <paramref name="wt"/>
        /// (<c>-1</c> for Iron up to <c>+6</c> for Daedric).
        /// </summary>
        /// <param name="wt">The vanilla <see cref="WeaponMaterialTypes"/> tier.</param>
        /// <returns>The flat damage modifier associated with <paramref name="wt"/>.</returns>
        /// <seealso cref="GetVanillaPlateArmorValue"/>
        internal static int GetVanillaWeaponDamageModifier(WeaponMaterialTypes wt)
        {
            switch (wt)
            {
                case WeaponMaterialTypes.Iron: return -1;
                case WeaponMaterialTypes.Steel:
                case WeaponMaterialTypes.Silver: return 0;
                case WeaponMaterialTypes.Elven: return 1;
                case WeaponMaterialTypes.Dwarven: return 2;
                case WeaponMaterialTypes.Mithril:
                case WeaponMaterialTypes.Adamantium: return 3;
                case WeaponMaterialTypes.Ebony: return 4;
                case WeaponMaterialTypes.Orcish: return 5;
                case WeaponMaterialTypes.Daedric: return 6;
                default: return 0;
            }
        }

        /// <summary>
        /// Returns Daggerfall's native plate armor rating bonus for <paramref name="at"/>
        /// (<c>+7</c> for Iron up to <c>+21</c> for Daedric).
        /// </summary>
        /// <param name="at">The vanilla <see cref="ArmorMaterialTypes"/> plate material.</param>
        /// <returns>The armor rating bonus associated with <paramref name="at"/>.</returns>
        /// <seealso cref="GetVanillaWeaponDamageModifier"/>
        internal static int GetVanillaPlateArmorValue(ArmorMaterialTypes at)
        {
            switch (at)
            {
                case ArmorMaterialTypes.Iron: return 7;
                case ArmorMaterialTypes.Steel:
                case ArmorMaterialTypes.Silver: return 9;
                case ArmorMaterialTypes.Elven: return 11;
                case ArmorMaterialTypes.Dwarven: return 13;
                case ArmorMaterialTypes.Mithril:
                case ArmorMaterialTypes.Adamantium: return 15;
                case ArmorMaterialTypes.Ebony: return 17;
                case ArmorMaterialTypes.Orcish: return 19;
                case ArmorMaterialTypes.Daedric: return 21;
                default: return 0;
            }
        }
    }
}
