using System;
using System.Collections.Generic;
using System.Reflection;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;

namespace CustomSkillFramework
{
    /// <summary>
    /// Pre-seeds Tome of Battle's <c>WeaponFeatures.PoleWeapon</c> (<see cref="Weapons.Staff"/>)
    /// when the player wields a custom-material 2H polearm or warhammer, preventing TOB from passing
    /// custom <see cref="WeaponMaterialTypes"/> (&gt;= 10) into <see cref="ItemBuilder.CreateWeapon"/>.
    /// </summary>
    internal static class TomeOfBattlePoleWeaponSeeder
    {
        private static DaggerfallUnityItem lastPoleSourceWeapon;
        private static DaggerfallUnityItem lastSeededPoleStaff;
        private static string lastPoleSourceMaterialId;
        private static bool lastPoleSourceEnchanted;

        /// <summary>
        /// Ensures <c>WeaponFeatures.PoleWeapon</c> mirrors the active main-hand weapon's custom
        /// material and <see cref="EnchantmentTypes.CastWhenStrikes"/> enchantments.
        /// </summary>
        internal static void EnsureSeeded(object wfInstance, FieldInfo poleWeaponField)
        {
            if (wfInstance == null || poleWeaponField == null)
                return;

            DaggerfallUnityItem mainWeapon = GameManager.Instance?.WeaponManager?.ScreenWeapon?.SpecificWeapon;
            CustomMaterialDefinition mat = mainWeapon != null
                ? CustomMaterialRegistry.GetMaterialForItem(mainWeapon)
                : null;
            if (mat == null)
            {
                ResetCache();
                return;
            }

            // Steady-state fast path: zero reflection GetValue when main weapon & seeded staff are unchanged
            if (ReferenceEquals(lastPoleSourceWeapon, mainWeapon) &&
                lastSeededPoleStaff != null &&
                string.Equals(lastPoleSourceMaterialId, mat.MaterialId, StringComparison.OrdinalIgnoreCase) &&
                lastPoleSourceEnchanted == mainWeapon.IsEnchanted)
            {
                return;
            }

            DaggerfallUnityItem staff = ItemBuilder.CreateWeapon(Weapons.Staff, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(staff, mat.MaterialId);
            CopyCastWhenStrikesEnchantments(mainWeapon, staff);

            poleWeaponField.SetValue(wfInstance, staff);
            lastPoleSourceWeapon = mainWeapon;
            lastSeededPoleStaff = staff;
            lastPoleSourceMaterialId = mat.MaterialId;
            lastPoleSourceEnchanted = mainWeapon.IsEnchanted;

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"TomeOfBattlePoleWeaponSeeder.EnsureSeeded: seeded PoleWeapon with material '{mat.MaterialId}'.");
        }

        /// <summary>Clears cached polearm source tracking state.</summary>
        internal static void ResetCache()
        {
            lastPoleSourceWeapon = null;
            lastSeededPoleStaff = null;
            lastPoleSourceMaterialId = null;
            lastPoleSourceEnchanted = false;
        }

        /// <summary>Copies <see cref="EnchantmentTypes.CastWhenStrikes"/> enchantments onto the seeded pole staff.</summary>
        private static void CopyCastWhenStrikesEnchantments(DaggerfallUnityItem sourceWeapon, DaggerfallUnityItem targetStaff)
        {
            if (!sourceWeapon.IsEnchanted)
                return;

            EnchantmentSettings[] combined = sourceWeapon.GetCombinedEnchantmentSettings();
            if (combined == null || combined.Length == 0)
                return;

            var strikes = new List<EnchantmentSettings>();
            for (int i = 0; i < combined.Length; i++)
            {
                if (combined[i].ClassicType == EnchantmentTypes.CastWhenStrikes ||
                    combined[i].EffectKey == EnchantmentTypes.CastWhenStrikes.ToString())
                {
                    strikes.Add(combined[i]);
                }
            }
            if (strikes.Count > 0)
                targetStaff.SetEnchantments(strikes.ToArray());
        }
    }
}
