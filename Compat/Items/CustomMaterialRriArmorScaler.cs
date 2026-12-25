using UnityEngine;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Scales custom material <see cref="CustomMaterialDefinition.ArmorRating"/> proportionally
    /// for <c>RoleplayRealism-Items</c> custom armor tiers (<c>0.85x</c> for medium Mail,
    /// <c>0.70x</c> for light Brigandine/Leather, and <c>1.0x</c> for standard Plate).
    /// </summary>
    /// <seealso cref="CustomMaterialRriClassifier"/>
    /// <seealso cref="CustomMaterialEntityArmorSync"/>
    internal static class CustomMaterialRriArmorScaler
    {
        public const float MAIL_ARMOR_RATING_SCALE = 0.85f;
        public const float BRIGANDINE_ARMOR_RATING_SCALE = 0.70f;

        /// <summary>
        /// Returns the armor-tier scaling multiplier for <paramref name="item"/> (<c>0.85f</c> for Mail,
        /// <c>0.70f</c> for Brigandine, or <c>1.0f</c> for standard/vanilla armors).
        /// </summary>
        public static float GetArmorRatingScale(DaggerfallUnityItem item)
        {
            if (!CustomMaterialRriClassifier.TryGetRriTemplate(item, out RriTemplateSpec spec))
                return 1.0f;

            switch (spec.ArmorTier)
            {
                case RriArmorTier.Mail:
                    return MAIL_ARMOR_RATING_SCALE;
                case RriArmorTier.Brigandine:
                    return BRIGANDINE_ARMOR_RATING_SCALE;
                default:
                    return 1.0f;
            }
        }

        /// <summary>
        /// Scales <paramref name="baseArmorRating"/> according to <paramref name="item"/>'s R&amp;R-Items
        /// armor tier, preserving at least <c>1</c> AC whenever <paramref name="baseArmorRating"/> is positive.
        /// </summary>
        public static int ResolveScaledArmorRating(DaggerfallUnityItem item, int baseArmorRating)
        {
            if (baseArmorRating <= 0)
                return baseArmorRating;

            float scale = GetArmorRatingScale(item);
            if (Mathf.Approximately(scale, 1.0f))
                return baseArmorRating;

            return Mathf.Max(1, Mathf.RoundToInt(baseArmorRating * scale));
        }
    }
}
