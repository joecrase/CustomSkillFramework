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
        internal static BodyParts[] ResolveEffectiveShieldBodyParts(DaggerfallUnityItem shield)
        {
            if (shield == null || !shield.IsShield)
                return Array.Empty<BodyParts>();

            if (SvaCompatBridge.IsImprovedShieldsActive)
            {
                switch (shield.TemplateIndex)
                {
                    case 109:
                    case 877:
                        return improvedBucklerParts;
                    case 110:
                    case 878:
                        return improvedRoundShieldParts;
                    case 111:
                    case 879:
                        return improvedKiteShieldParts;
                    case 112:
                    case 880:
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
        internal static int ResolveEffectiveShieldArmorValue(DaggerfallUnityItem shield, CustomMaterialDefinition mat)
        {
            if (shield == null || !shield.IsShield)
                return 0;

            int customBonus = (mat != null && mat.ShieldArmorRating != 0)
                ? (shield.IsArtifact ? mat.ShieldArmorRating / 2 : mat.ShieldArmorRating)
                : 0;

            // Only replace base AR when ShieldChange has swapped the item into ShieldChangeMod.Items.*
            // (where ShieldChange.ShieldArmorValue fell back to default -2 + 3 = 1). Unconverted
            // DaggerfallUnityItem shields still return vanilla GetShieldArmorValue() (1..4).
            if (SvaCompatBridge.IsImprovedShieldsActive && mat != null &&
                string.Equals(shield.GetType().Namespace, ModCompatKeys.SVA_IMPROVED_SHIELDS_NAMESPACE, StringComparison.Ordinal))
            {
                int tierBonus = MapEquivalentTierToImprovedShieldBonus(mat.EquivalentTier);
                int improvedBaseAr = Math.Max(1, tierBonus + 3);
                if (CustomSkillFrameworkMod.VerboseLogging)
                {
                    CustomSkillFrameworkMod.LogTrace(
                        $"SvaImprovedShieldsHelper.ResolveEffectiveShieldArmorValue: AR={improvedBaseAr}+{customBonus} for '{mat.MaterialId}'.");
                }
                return improvedBaseAr + customBonus;
            }

            return shield.GetShieldArmorValue() + customBonus;
        }

        /// <summary>Maps a <see cref="WeaponMaterialTypes"/> tier to Improved Shields' material bonus (<c>-1..+6</c>).</summary>
        internal static int MapEquivalentTierToImprovedShieldBonus(WeaponMaterialTypes tier)
        {
            switch (tier)
            {
                case WeaponMaterialTypes.Iron: return -1;
                case WeaponMaterialTypes.Steel: return 0;
                case WeaponMaterialTypes.Silver:
                case WeaponMaterialTypes.Elven: return 1;
                case WeaponMaterialTypes.Dwarven: return 2;
                case WeaponMaterialTypes.Mithril: return 3;
                case WeaponMaterialTypes.Adamantium:
                case WeaponMaterialTypes.Ebony: return 4;
                case WeaponMaterialTypes.Orcish: return 5;
                case WeaponMaterialTypes.Daedric: return 6;
                default: return -1;
            }
        }
    }
}
