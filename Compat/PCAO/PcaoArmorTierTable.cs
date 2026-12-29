using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Maps vanilla and CSF custom armor/shield materials into PCAO's <c>1..10</c> mitigation tiers
    /// and <c>1..8</c> durability hardness tiers, and evaluates PCAO's average percentage damage-taken
    /// tables across armor condition brackets.
    /// </summary>
    /// <seealso cref="PcaoDefenseAndArmorHelper"/>
    /// <seealso cref="PcaoEquipmentWearHelper"/>
    /// <seealso cref="PcaoShieldBlockHelper"/>
    internal static class PcaoArmorTierTable
    {
        // PCAO 1..10 Mitigation Tiers (each tier corresponds to ~2 points of DFU ArmorRating)
        internal const int MIN_PCAO_TIER = 1;
        internal const int MAX_PCAO_TIER = 10;
        private const int PCAO_TIER_LEATHER = 1;
        private const int PCAO_TIER_CHAIN = 2;
        private const int PCAO_TIER_IRON_SHIELD = 3;
        private const int PCAO_TIER_IRON_ARMOR = 4;
        private const int PCAO_TIER_STEEL_ARMOR = 5;
        private const int PCAO_TIER_SILVER_ELVEN_ARMOR = 6;
        private const int PCAO_TIER_DWARVEN_ARMOR = 7;
        private const int PCAO_TIER_MITHRIL_ADAMANT_ARMOR = 8;
        private const int PCAO_TIER_EBONY_ARMOR = 9;
        private const int PCAO_TIER_ORCISH_DAEDRIC_ARMOR = 10;

        // PCAO 1..8 Durability Hardness Tiers (used by EqualizeMaterialConditions & ArmorMaterialModifierFinder)
        internal const int MIN_HARDNESS_TIER = 1;
        internal const int MAX_HARDNESS_TIER = 8;
        private const int HARDNESS_TIER_1_LEATHER_OR_IRON_WEP = 1;
        private const int HARDNESS_TIER_2_CHAIN_OR_STEEL_WEP = 2;
        private const int HARDNESS_TIER_3_STEEL_ARMOR_OR_SILVER_WEP = 3;
        private const int HARDNESS_TIER_4_ELVEN = 4;
        private const int HARDNESS_TIER_5_DWARVEN = 5;
        private const int HARDNESS_TIER_6_EBONY_ARMOR_OR_MITHRIL_WEP = 6;
        private const int HARDNESS_TIER_7_ORCISH_ARMOR_OR_ADAMANT_WEP = 7;
        private const int HARDNESS_TIER_8_DAEDRIC = 8;

        // PCAO average damage-taken fractions indexed by tier [0..10] (index 0 = unarmored fallback 1.00f)
        // basePct = mean damage taken at 100% condition; capPct = worst-case damage taken when degraded
        private static readonly float[] shieldBaseDamageThroughByTier =
            { 1.00f, 0.68f, 0.64f, 0.58f, 0.52f, 0.49f, 0.45f, 0.41f, 0.38f, 0.34f, 0.30f };
        private static readonly float[] shieldMaxDamageThroughByTier =
            { 1.00f, 0.81f, 0.77f, 0.70f, 0.66f, 0.62f, 0.61f, 0.54f, 0.47f, 0.41f, 0.35f };
        private static readonly float[] armorBaseDamageThroughByTier =
            { 1.00f, 0.83f, 0.81f, 0.86f, 0.78f, 0.73f, 0.65f, 0.58f, 0.51f, 0.42f, 0.35f };
        private static readonly float[] armorMaxDamageThroughByTier =
            { 1.00f, 0.93f, 0.93f, 0.92f, 0.90f, 0.87f, 0.84f, 0.81f, 0.76f, 0.65f, 0.56f };

        private const int AC_POINTS_PER_TIER = 10;
        private const int MAX_AC_EQUIVALENT = 100;
        private const int ARMOR_RATING_PER_TIER = 2;
        private const int ARTIFACT_AR_DIVISOR = 2;

        // Vanilla NativeMaterialValue ranges for weapons (0..9) and armor/shields (256..521)
        private const int NATIVE_WEP_MATERIAL_MAX = 9;
        private const int NATIVE_WEP_LOW_TIER_MAX = 2;
        private const int NATIVE_WEP_HARDNESS_OFFSET = 1;
        private const int NATIVE_ARMOR_MATERIAL_MIN = 256;
        private const int NATIVE_ARMOR_MATERIAL_MAX = 521;
        private const int NATIVE_ARMOR_LOW_TIER_MAX = 514;
        private const int NATIVE_ARMOR_HARDNESS_OFFSET = 513;

        // PCAO armor condition brackets for ComputePercentageReductionAverage
        private const int ARMOR_COND_PRISTINE_MIN = 92;
        private const int ARMOR_COND_EXCELLENT_MIN = 76;
        private const int ARMOR_COND_GOOD_MIN = 61;
        private const int ARMOR_COND_WORN_MIN = 41;
        private const int ARMOR_COND_DAMAGED_MIN = 16;
        private const int ARMOR_COND_CRITICAL_MIN = 6;
        private const float ARMOR_COND_FACTOR_PRISTINE = 0.85f;
        private const float ARMOR_COND_FACTOR_EXCELLENT = 0.95f;
        private const float ARMOR_COND_FACTOR_GOOD = 1.00f;
        private const float ARMOR_COND_FACTOR_WORN = 1.10f;
        private const float ARMOR_COND_FACTOR_DAMAGED = 1.20f;
        private const float ARMOR_COND_FACTOR_CRITICAL = 1.35f;
        private const float ARMOR_COND_FACTOR_BROKEN = 1.50f;

        /// <summary>
        /// Estimates AC-equivalent points (<c>10..100</c>) from equipped custom armor/shields on
        /// <paramref name="struckBodyPart"/> when PCAO skips writing <c>PlayerEntity.ArmorValues</c>.
        /// </summary>
        /// <param name="player">Active player entity.</param>
        /// <param name="struckBodyPart">Struck <see cref="BodyParts"/> integer index.</param>
        /// <returns>Estimated AC-equivalent points (<c>0..100</c>).</returns>
        internal static int EstimateAcEquivalentPoints(PlayerEntity player, int struckBodyPart)
        {
            if (player == null || !PcaoCompatBridge.IsArmorHitFormulaActive)
                return 0;

            var items = CustomMaterialDefenseResolver.GetPhysicalDefenseItemsForBodyPart(player, struckBodyPart);
            int maxTier = 0;
            for (int i = 0; i < items.Count; i++)
            {
                if (CustomMaterialRegistry.GetMaterialForItem(items[i]) != null)
                    maxTier = Mathf.Max(maxTier, ResolvePcaoArmorTier(items[i]));
            }
            return Mathf.Clamp(maxTier * AC_POINTS_PER_TIER, 0, MAX_AC_EQUIVALENT);
        }

        /// <summary>
        /// Maps any vanilla or custom-material armor/shield to PCAO's <c>1..10</c> mitigation tier.
        /// </summary>
        /// <param name="item">Armor or shield item to classify.</param>
        /// <returns>PCAO mitigation tier clamped to <c>[1, 10]</c>.</returns>
        internal static int ResolvePcaoArmorTier(DaggerfallUnityItem item)
        {
            if (item == null)
                return MIN_PCAO_TIER;

            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (mat != null)
                return ResolveCustomMaterialPcaoTier(item, mat);

            if (!item.IsShield)
                return Mathf.Clamp(item.GetMaterialArmorValue() / ARMOR_RATING_PER_TIER, MIN_PCAO_TIER, MAX_PCAO_TIER);

            return MapNativeMaterialToShieldTier(item.NativeMaterialValue);
        }

        /// <summary>
        /// Resolves PCAO's <c>1..8</c> <c>EqualizeMaterialConditions</c> tier for a weapon, armor, or shield.
        /// </summary>
        internal static int ResolveEqualizeConditionTier(DaggerfallUnityItem item)
        {
            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (mat != null)
                return MapEquivalentTierToHardness(mat.EquivalentTier);

            int val = CustomMaterialRriCompat.ResolveRawMaterialValue(item);

            if (val >= 0 && val <= NATIVE_WEP_MATERIAL_MAX)
                return val <= NATIVE_WEP_LOW_TIER_MAX ? MIN_HARDNESS_TIER : Mathf.Clamp(val - NATIVE_WEP_HARDNESS_OFFSET, MIN_HARDNESS_TIER, MAX_HARDNESS_TIER);
            if (val >= NATIVE_ARMOR_MATERIAL_MIN && val <= NATIVE_ARMOR_MATERIAL_MAX)
                return val <= NATIVE_ARMOR_LOW_TIER_MAX ? MIN_HARDNESS_TIER : Mathf.Clamp(val - NATIVE_ARMOR_HARDNESS_OFFSET, MIN_HARDNESS_TIER, MAX_HARDNESS_TIER);
            return MIN_HARDNESS_TIER;
        }

        /// <summary>
        /// Resolves PCAO's <c>1..8</c> <c>ArmorMaterialModifierFinder</c> hardness rating for armor or shields,
        /// used when calculating attacker-vs-defender material difference wear.
        /// </summary>
        internal static int ResolveArmorHardnessMod(DaggerfallUnityItem armor)
        {
            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(armor);
            if (mat != null)
                return MapEquivalentTierToHardness(mat.EquivalentTier);

            switch ((ArmorMaterialTypes)CustomMaterialRriCompat.ResolveRawMaterialValue(armor))
            {
                case ArmorMaterialTypes.Leather: return HARDNESS_TIER_1_LEATHER_OR_IRON_WEP;
                case ArmorMaterialTypes.Chain:
                case ArmorMaterialTypes.Chain2:
                case ArmorMaterialTypes.Iron: return HARDNESS_TIER_2_CHAIN_OR_STEEL_WEP;
                case ArmorMaterialTypes.Steel:
                case ArmorMaterialTypes.Silver: return HARDNESS_TIER_3_STEEL_ARMOR_OR_SILVER_WEP;
                case ArmorMaterialTypes.Elven: return HARDNESS_TIER_4_ELVEN;
                case ArmorMaterialTypes.Dwarven:
                case ArmorMaterialTypes.Mithril:
                case ArmorMaterialTypes.Adamantium: return HARDNESS_TIER_5_DWARVEN;
                case ArmorMaterialTypes.Ebony: return HARDNESS_TIER_6_EBONY_ARMOR_OR_MITHRIL_WEP;
                case ArmorMaterialTypes.Orcish: return HARDNESS_TIER_7_ORCISH_ARMOR_OR_ADAMANT_WEP;
                case ArmorMaterialTypes.Daedric: return HARDNESS_TIER_8_DAEDRIC;
                default: return MIN_HARDNESS_TIER;
            }
        }

        /// <summary>
        /// Computes PCAO's average post-reduction damage taken for <paramref name="item"/> at <paramref name="tier"/>.
        /// </summary>
        internal static int ComputePercentageReductionAverage(
            DaggerfallUnityItem item,
            int tier,
            int damage,
            float naturalDamResist,
            bool isShield)
        {
            float condMult = PcaoReflectionCache.CondBasedEffectModule ? ResolveConditionFactor(item) : 1f;
            float basePct;
            float capPct;
            if (isShield)
                GetShieldReductionBounds(tier, out basePct, out capPct);
            else
                GetArmorReductionBounds(tier, out basePct, out capPct);

            return (int)Mathf.Round(damage * (Mathf.Min(basePct * condMult, capPct) - naturalDamResist));
        }

        private static int ResolveCustomMaterialPcaoTier(DaggerfallUnityItem item, CustomMaterialDefinition mat)
        {
            if (item.IsShield)
            {
                int baseTier = MapEquivalentTierToShieldTier(mat.EquivalentTier);
                int arBonus = (item.IsArtifact ? mat.ShieldArmorRating / ARTIFACT_AR_DIVISOR : mat.ShieldArmorRating) / ARMOR_RATING_PER_TIER;
                return Mathf.Clamp(baseTier + arBonus, MIN_PCAO_TIER, MAX_PCAO_TIER);
            }

            int scaledBaseAr = CustomMaterialCapCompat.IsCapItem(item)
                ? CustomMaterialCapCompat.ResolveScaledCapArmorRating(item, mat.ArmorRating)
                : CustomMaterialRriCompat.ResolveEffectiveArmorRating(item, mat.ArmorRating);
            int effectiveAr = item.IsArtifact ? scaledBaseAr / ARTIFACT_AR_DIVISOR : scaledBaseAr;
            return effectiveAr > 0
                ? Mathf.Clamp(effectiveAr / ARMOR_RATING_PER_TIER, MIN_PCAO_TIER, MAX_PCAO_TIER)
                : MapEquivalentTierToArmorTier(mat.EquivalentTier);
        }

        /// <summary>
        /// Maps a vanilla <see cref="ArmorMaterialTypes"/> shield value into PCAO's <c>1..10</c> shield tier.
        /// </summary>
        private static int MapNativeMaterialToShieldTier(int nativeMaterialValue)
        {
            switch ((ArmorMaterialTypes)nativeMaterialValue)
            {
                case ArmorMaterialTypes.Leather: return PCAO_TIER_LEATHER;
                case ArmorMaterialTypes.Chain:
                case ArmorMaterialTypes.Chain2: return PCAO_TIER_CHAIN;
                case ArmorMaterialTypes.Iron: return PCAO_TIER_IRON_SHIELD;
                case ArmorMaterialTypes.Steel:
                case ArmorMaterialTypes.Silver: return PCAO_TIER_IRON_ARMOR;
                case ArmorMaterialTypes.Elven: return PCAO_TIER_STEEL_ARMOR;
                case ArmorMaterialTypes.Dwarven: return PCAO_TIER_SILVER_ELVEN_ARMOR;
                case ArmorMaterialTypes.Mithril:
                case ArmorMaterialTypes.Adamantium: return PCAO_TIER_DWARVEN_ARMOR;
                case ArmorMaterialTypes.Ebony: return PCAO_TIER_MITHRIL_ADAMANT_ARMOR;
                case ArmorMaterialTypes.Orcish: return PCAO_TIER_EBONY_ARMOR;
                case ArmorMaterialTypes.Daedric: return PCAO_TIER_ORCISH_DAEDRIC_ARMOR;
                default: return MIN_PCAO_TIER;
            }
        }

        /// <summary>
        /// Looks up PCAO's mean (<paramref name="basePct"/>) and degraded ceiling (<paramref name="capPct"/>)
        /// damage-taken fractions for a shield of the given <c>1..10</c> <paramref name="tier"/>.
        /// </summary>
        private static void GetShieldReductionBounds(int tier, out float basePct, out float capPct)
        {
            int idx = (tier >= MIN_PCAO_TIER && tier <= MAX_PCAO_TIER) ? tier : 0;
            basePct = shieldBaseDamageThroughByTier[idx];
            capPct = shieldMaxDamageThroughByTier[idx];
        }

        /// <summary>
        /// Looks up PCAO's mean (<paramref name="basePct"/>) and degraded ceiling (<paramref name="capPct"/>)
        /// damage-taken fractions for body armor of the given <c>1..10</c> <paramref name="tier"/>.
        /// </summary>
        private static void GetArmorReductionBounds(int tier, out float basePct, out float capPct)
        {
            int idx = (tier >= MIN_PCAO_TIER && tier <= MAX_PCAO_TIER) ? tier : 0;
            basePct = armorBaseDamageThroughByTier[idx];
            capPct = armorMaxDamageThroughByTier[idx];
        }

        /// <summary>
        /// Computes PCAO's condition degradation multiplier (<c>0.85x</c> pristine up to <c>1.50x</c> broken)
        /// that scales how much incoming damage passes through worn armor.
        /// </summary>
        private static float ResolveConditionFactor(DaggerfallUnityItem armor)
        {
            if (armor == null)
                return 1f;

            int pct = armor.ConditionPercentage;
            if (pct >= ARMOR_COND_PRISTINE_MIN) return ARMOR_COND_FACTOR_PRISTINE;
            if (pct >= ARMOR_COND_EXCELLENT_MIN) return ARMOR_COND_FACTOR_EXCELLENT;
            if (pct >= ARMOR_COND_GOOD_MIN) return ARMOR_COND_FACTOR_GOOD;
            if (pct >= ARMOR_COND_WORN_MIN) return ARMOR_COND_FACTOR_WORN;
            if (pct >= ARMOR_COND_DAMAGED_MIN) return ARMOR_COND_FACTOR_DAMAGED;
            if (pct >= ARMOR_COND_CRITICAL_MIN) return ARMOR_COND_FACTOR_CRITICAL;
            return ARMOR_COND_FACTOR_BROKEN;
        }

        /// <summary>
        /// Maps a custom material's <see cref="WeaponMaterialTypes"/> <c>EquivalentTier</c> to PCAO's
        /// <c>4..10</c> plate-armor mitigation tiers when no explicit <c>ArmorRating</c> is set.
        /// </summary>
        private static int MapEquivalentTierToArmorTier(WeaponMaterialTypes tier)
        {
            switch (tier)
            {
                case WeaponMaterialTypes.Iron: return PCAO_TIER_IRON_ARMOR;
                case WeaponMaterialTypes.Steel: return PCAO_TIER_STEEL_ARMOR;
                case WeaponMaterialTypes.Silver:
                case WeaponMaterialTypes.Elven: return PCAO_TIER_SILVER_ELVEN_ARMOR;
                case WeaponMaterialTypes.Dwarven: return PCAO_TIER_DWARVEN_ARMOR;
                case WeaponMaterialTypes.Mithril:
                case WeaponMaterialTypes.Adamantium: return PCAO_TIER_MITHRIL_ADAMANT_ARMOR;
                case WeaponMaterialTypes.Ebony: return PCAO_TIER_EBONY_ARMOR;
                case WeaponMaterialTypes.Orcish:
                case WeaponMaterialTypes.Daedric: return PCAO_TIER_ORCISH_DAEDRIC_ARMOR;
                default: return MIN_PCAO_TIER;
            }
        }

        /// <summary>
        /// Maps a custom material's <see cref="WeaponMaterialTypes"/> <c>EquivalentTier</c> to PCAO's
        /// <c>3..10</c> shield mitigation tiers before adding <c>ShieldArmorRating / 2</c>.
        /// </summary>
        private static int MapEquivalentTierToShieldTier(WeaponMaterialTypes tier)
        {
            switch (tier)
            {
                case WeaponMaterialTypes.Iron: return PCAO_TIER_IRON_SHIELD;
                case WeaponMaterialTypes.Steel: return PCAO_TIER_IRON_ARMOR;
                case WeaponMaterialTypes.Silver: return PCAO_TIER_STEEL_ARMOR;
                case WeaponMaterialTypes.Elven: return PCAO_TIER_SILVER_ELVEN_ARMOR;
                case WeaponMaterialTypes.Dwarven: return PCAO_TIER_DWARVEN_ARMOR;
                case WeaponMaterialTypes.Mithril:
                case WeaponMaterialTypes.Adamantium: return PCAO_TIER_MITHRIL_ADAMANT_ARMOR;
                case WeaponMaterialTypes.Ebony: return PCAO_TIER_EBONY_ARMOR;
                case WeaponMaterialTypes.Orcish:
                case WeaponMaterialTypes.Daedric: return PCAO_TIER_ORCISH_DAEDRIC_ARMOR;
                default: return MIN_PCAO_TIER;
            }
        }

        /// <summary>
        /// Maps a custom material's <see cref="WeaponMaterialTypes"/> <c>EquivalentTier</c> to PCAO's
        /// <c>1..8</c> durability hardness tiers.
        /// </summary>
        private static int MapEquivalentTierToHardness(WeaponMaterialTypes tier)
        {
            switch (tier)
            {
                case WeaponMaterialTypes.Iron: return HARDNESS_TIER_1_LEATHER_OR_IRON_WEP;
                case WeaponMaterialTypes.Steel: return HARDNESS_TIER_2_CHAIN_OR_STEEL_WEP;
                case WeaponMaterialTypes.Silver: return HARDNESS_TIER_3_STEEL_ARMOR_OR_SILVER_WEP;
                case WeaponMaterialTypes.Elven: return HARDNESS_TIER_4_ELVEN;
                case WeaponMaterialTypes.Dwarven: return HARDNESS_TIER_5_DWARVEN;
                case WeaponMaterialTypes.Mithril: return HARDNESS_TIER_6_EBONY_ARMOR_OR_MITHRIL_WEP;
                case WeaponMaterialTypes.Adamantium: return HARDNESS_TIER_7_ORCISH_ARMOR_OR_ADAMANT_WEP;
                case WeaponMaterialTypes.Ebony:
                case WeaponMaterialTypes.Orcish:
                case WeaponMaterialTypes.Daedric: return HARDNESS_TIER_8_DAEDRIC;
                default: return MIN_HARDNESS_TIER;
            }
        }
    }
}