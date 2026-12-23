using System;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Encapsulates <c>SphincterVision Improved Shields</c> compatibility rules:
    /// body-part coverage (<c>Buckler</c>, <c>Round</c>, <c>Kite</c>, <c>Tower</c> across both vanilla
    /// indices <c>109..112</c> and <c>ShieldChangeMod.Items</c> indices <c>877..880</c>) and
    /// <see cref="CustomMaterialDefinition.EquivalentTier"/>-scaled shield armor ratings so converted
    /// custom-material shields avoid <c>ShieldChange</c>'s <c>default (-2 + 3 = 1)</c> AC fallback.
    /// </summary>
    /// <seealso cref="SvaCompatBridge"/>
    /// <seealso cref="CustomMaterialDefenseResolver"/>
    internal static class SvaImprovedShieldsHelper
    {
        // ShieldChangeMod.Items custom template indices corresponding to Buckler, Round, Kite, and Tower shields
        private const int SHIELD_CHANGE_BUCKLER_TEMPLATE = 877;
        private const int SHIELD_CHANGE_ROUND_TEMPLATE = 878;
        private const int SHIELD_CHANGE_KITE_TEMPLATE = 879;
        private const int SHIELD_CHANGE_TOWER_TEMPLATE = 880;

        private const int ARTIFACT_SHIELD_AR_DIVISOR = 2;
        private const int IMPROVED_SHIELDS_BASE_OFFSET = 3;

        // Improved Shields material AC bonuses (-1..+6) added to IMPROVED_SHIELDS_BASE_OFFSET
        private const int IMPROVED_TIER_BONUS_IRON = -1;
        private const int IMPROVED_TIER_BONUS_STEEL = 0;
        private const int IMPROVED_TIER_BONUS_SILVER_ELVEN = 1;
        private const int IMPROVED_TIER_BONUS_DWARVEN = 2;
        private const int IMPROVED_TIER_BONUS_MITHRIL = 3;
        private const int IMPROVED_TIER_BONUS_ADAMANT_EBONY = 4;
        private const int IMPROVED_TIER_BONUS_ORCISH = 5;
        private const int IMPROVED_TIER_BONUS_DAEDRIC = 6;

        private static readonly BodyParts[] improvedBucklerParts =
            { BodyParts.LeftArm, BodyParts.Hands };
        private static readonly BodyParts[] improvedRoundShieldParts =
            { BodyParts.LeftArm, BodyParts.Hands, BodyParts.Chest };
        private static readonly BodyParts[] improvedKiteShieldParts =
            { BodyParts.LeftArm, BodyParts.Hands, BodyParts.Chest, BodyParts.Legs };
        private static readonly BodyParts[] improvedTowerShieldParts =
            { BodyParts.Head, BodyParts.LeftArm, BodyParts.Chest, BodyParts.Hands, BodyParts.Legs };

        /// <summary>
        /// Resolves the <see cref="BodyParts"/> protected by <paramref name="shield"/>, applying
        /// <c>SphincterVision Improved Shields</c> coverage rules when active.
        /// </summary>
        /// <param name="shield">Shield item being evaluated.</param>
        /// <returns>Array of protected <see cref="BodyParts"/>, or an empty array when invalid.</returns>
        internal static BodyParts[] ResolveEffectiveShieldBodyParts(DaggerfallUnityItem shield)
        {
            if (shield == null || !shield.IsShield)
                return Array.Empty<BodyParts>();

            if (SvaCompatBridge.IsImprovedShieldsActive)
            {
                switch (shield.TemplateIndex)
                {
                    case (int)Armor.Buckler:
                    case SHIELD_CHANGE_BUCKLER_TEMPLATE:
                        return improvedBucklerParts;
                    case (int)Armor.Round_Shield:
                    case SHIELD_CHANGE_ROUND_TEMPLATE:
                        return improvedRoundShieldParts;
                    case (int)Armor.Kite_Shield:
                    case SHIELD_CHANGE_KITE_TEMPLATE:
                        return improvedKiteShieldParts;
                    case (int)Armor.Tower_Shield:
                    case SHIELD_CHANGE_TOWER_TEMPLATE:
                        return improvedTowerShieldParts;
                }
            }

            return shield.GetShieldProtectedBodyParts() ?? Array.Empty<BodyParts>();
        }

        /// <summary>
        /// Computes the effective total shield armor rating for <paramref name="shield"/>, scaling
        /// converted <c>ShieldChangeMod.Items.*</c> shields by <see cref="CustomMaterialDefinition.EquivalentTier"/>
        /// plus <see cref="CustomMaterialDefinition.ShieldArmorRating"/> (halved for artifacts).
        /// </summary>
        /// <param name="shield">Shield item being evaluated.</param>
        /// <param name="mat">Resolved custom material definition, or <see langword="null"/> for vanilla shields.</param>
        /// <returns>Effective total shield armor rating.</returns>
        internal static int ResolveEffectiveShieldArmorValue(DaggerfallUnityItem shield, CustomMaterialDefinition mat)
        {
            if (shield == null || !shield.IsShield)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("SvaImprovedShieldsHelper.ResolveEffectiveShieldArmorValue: early exit (null or non-shield item).");
                return 0;
            }

            int customBonus = ComputeCustomShieldArmorBonus(shield, mat);

            // Only replace base AR when ShieldChange has swapped the item into ShieldChangeMod.Items.*
            // (where ShieldChange.ShieldArmorValue fell back to default -2 + 3 = 1). Unconverted
            // DaggerfallUnityItem shields still return vanilla GetShieldArmorValue() (1..4).
            if (SvaCompatBridge.IsImprovedShieldsActive && mat != null &&
                string.Equals(shield.GetType().Namespace, ModCompatKeys.SVA_IMPROVED_SHIELDS_NAMESPACE, StringComparison.Ordinal))
            {
                int tierBonus = MapEquivalentTierToImprovedShieldBonus(mat.EquivalentTier);
                int improvedBaseAr = Math.Max(1, tierBonus + IMPROVED_SHIELDS_BASE_OFFSET);
                if (CustomSkillFrameworkMod.VerboseLogging)
                {
                    CustomSkillFrameworkMod.LogTrace(
                        $"SvaImprovedShieldsHelper.ResolveEffectiveShieldArmorValue: AR={improvedBaseAr}+{customBonus} for '{mat.MaterialId}'.");
                }
                return improvedBaseAr + customBonus;
            }

            return shield.GetShieldArmorValue() + customBonus;
        }

        private static int ComputeCustomShieldArmorBonus(DaggerfallUnityItem shield, CustomMaterialDefinition mat)
        {
            if (mat == null || mat.ShieldArmorRating == 0)
                return 0;

            return shield.IsArtifact
                ? mat.ShieldArmorRating / ARTIFACT_SHIELD_AR_DIVISOR
                : mat.ShieldArmorRating;
        }

        /// <summary>
        /// Maps a <see cref="WeaponMaterialTypes"/> tier to Improved Shields' material bonus (<c>-1..+6</c>).
        /// </summary>
        /// <param name="tier">Equivalent weapon/armor material tier.</param>
        /// <returns>Improved Shields material AC bonus (<c>-1..+6</c>).</returns>
        internal static int MapEquivalentTierToImprovedShieldBonus(WeaponMaterialTypes tier)
        {
            switch (tier)
            {
                case WeaponMaterialTypes.Iron: return IMPROVED_TIER_BONUS_IRON;
                case WeaponMaterialTypes.Steel: return IMPROVED_TIER_BONUS_STEEL;
                case WeaponMaterialTypes.Silver:
                case WeaponMaterialTypes.Elven: return IMPROVED_TIER_BONUS_SILVER_ELVEN;
                case WeaponMaterialTypes.Dwarven: return IMPROVED_TIER_BONUS_DWARVEN;
                case WeaponMaterialTypes.Mithril: return IMPROVED_TIER_BONUS_MITHRIL;
                case WeaponMaterialTypes.Adamantium:
                case WeaponMaterialTypes.Ebony: return IMPROVED_TIER_BONUS_ADAMANT_EBONY;
                case WeaponMaterialTypes.Orcish: return IMPROVED_TIER_BONUS_ORCISH;
                case WeaponMaterialTypes.Daedric: return IMPROVED_TIER_BONUS_DAEDRIC;
                default: return IMPROVED_TIER_BONUS_IRON;
            }
        }
    }
}
