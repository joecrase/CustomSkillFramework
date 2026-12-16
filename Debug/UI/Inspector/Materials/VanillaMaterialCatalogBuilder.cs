using System.Collections.Generic;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Populates filtered <see cref="CustomMaterialDebugPanel.MaterialRowData"/> entries for
    /// Daggerfall's built-in Leather, Chain, Shield, and 10 standard metallic/crystalline material tiers.
    /// </summary>
    /// <seealso cref="VanillaMaterialTierTable"/>
    /// <seealso cref="CustomMaterialDebugPanel"/>
    internal static class VanillaMaterialCatalogBuilder
    {
        /// <summary>
        /// Appends all filter-matching vanilla material rows (Leather, Chain, Shield, and Iron..Daedric)
        /// to <paramref name="rows"/>.
        /// </summary>
        /// <param name="rows">The target row list displayed in <see cref="CustomMaterialDebugPanel"/>.</param>
        /// <seealso cref="TryAddVanillaRow"/>
        internal static void AppendVanillaMaterialRows(List<CustomMaterialDebugPanel.MaterialRowData> rows)
        {
            // Armor-only vanilla tiers (Leather = 0x0000, Chain = 0x0100) and generic Shields
            TryAddVanillaRow(rows, new CustomMaterialDebugPanel.MaterialRowData
            {
                RowKey = "vanilla:Leather",
                DisplayName = "Leather (Armor)",
                SubtitleId = "ArmorMaterialTypes.Leather (0x0000)",
                MaterialValue = 0,
                TierLabel = "Leather",
                TierSortOrder = -2,
                ArmorRating = 3,
                ArmorEnchMult = FormulaHelper.GetArmorEnchantmentMultiplier(ArmorMaterialTypes.Leather),
                ValueMult = 1.0f,
                WeightMult = 1.0f,
                VanillaSummary = "Vanilla light armor material. Armor Rating +3, Enchantment Multiplier 0%."
            });

            TryAddVanillaRow(rows, new CustomMaterialDebugPanel.MaterialRowData
            {
                RowKey = "vanilla:Chain",
                DisplayName = "Chain (Armor)",
                SubtitleId = "ArmorMaterialTypes.Chain (0x0100)",
                MaterialValue = 0x0100,
                TierLabel = "Chain",
                TierSortOrder = -1,
                ArmorRating = 6,
                ArmorEnchMult = FormulaHelper.GetArmorEnchantmentMultiplier(ArmorMaterialTypes.Chain),
                ValueMult = 1.0f,
                WeightMult = 1.0f,
                VanillaSummary = "Vanilla medium armor material. Armor Rating +6, Enchantment Multiplier 0%."
            });

            TryAddVanillaRow(rows, new CustomMaterialDebugPanel.MaterialRowData
            {
                RowKey = "vanilla:Shield",
                DisplayName = "Shield (Vanilla)",
                SubtitleId = "GetShieldArmorValue() (Buckler..Tower)",
                MaterialValue = 0,
                TierLabel = "Shield",
                TierSortOrder = -3,
                ArmorRating = 2,
                ValueMult = 1.0f,
                WeightMult = 1.0f,
                VanillaSummary = "Vanilla shields: Buckler (+1 AR), Round (+2 AR), Kite (+3 AR), Tower (+4 AR). Protects covered body parts."
            });

            // Standard 10 weapon & plate armor material tiers (0..9)
            WeaponMaterialTypes[] weaponTiers = VanillaMaterialTierTable.StandardWeaponTiers;
            for (int i = 0; i < weaponTiers.Length; i++)
            {
                WeaponMaterialTypes wt = weaponTiers[i];
                ArmorMaterialTypes at = (ArmorMaterialTypes)(0x0200 + (int)wt);

                int dmgMod = VanillaMaterialTierTable.GetVanillaWeaponDamageModifier(wt);
                int hitMod = dmgMod * 10;
                int armorRating = VanillaMaterialTierTable.GetVanillaPlateArmorValue(at);
                float wEnch = FormulaHelper.GetWeaponEnchantmentMultiplier(wt);
                float aEnch = FormulaHelper.GetArmorEnchantmentMultiplier(at);

                TryAddVanillaRow(rows, new CustomMaterialDebugPanel.MaterialRowData
                {
                    RowKey = "vanilla:" + wt,
                    DisplayName = wt.ToString(),
                    SubtitleId = $"Weapon={wt} ({(int)wt}) / Plate=0x{0x0200 + (int)wt:X3}",
                    MaterialValue = (int)wt,
                    TierLabel = wt.ToString(),
                    TierSortOrder = (int)wt,
                    DamageMod = dmgMod,
                    ToHitMod = hitMod,
                    ArmorRating = armorRating,
                    WeaponEnchMult = wEnch,
                    ArmorEnchMult = aEnch,
                    ValueMult = 1.0f,
                    WeightMult = 1.0f,
                    VanillaSummary = $"Vanilla tier {(int)wt} ({wt}): Weapon Dmg {dmgMod:+#;-#;0}, To-Hit {hitMod:+#;-#;0}%, Plate Armor Rating +{armorRating}, Enchantment Multiplier {wEnch:+#0%;-#0%;0%}."
                });
            }
        }

        /// <summary>
        /// Appends <paramref name="row"/> to <paramref name="rows"/> if either its
        /// <see cref="CustomMaterialDebugPanel.MaterialRowData.DisplayName"/> or
        /// <see cref="CustomMaterialDebugPanel.MaterialRowData.SubtitleId"/> matches the active filter.
        /// </summary>
        private static void TryAddVanillaRow(
            List<CustomMaterialDebugPanel.MaterialRowData> rows,
            CustomMaterialDebugPanel.MaterialRowData row)
        {
            if (CustomMaterialDebugPanel.MatchesFilter(row.DisplayName) ||
                CustomMaterialDebugPanel.MatchesFilter(row.SubtitleId))
            {
                rows.Add(row);
            }
        }
    }
}
