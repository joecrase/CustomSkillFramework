using System;
using UnityEngine;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Isolated runtime fix for <c>Configurable Armor Progression</c>'s <c>UniversalArmorTypes</c>
    /// variant-validation bug: CAP's <c>CurrentVariant</c> setter validates <c>variantFromMessage</c>
    /// against <c>nativeMaterialValue</c> (<c>variantsLeather</c> / <c>variantsChain</c>) rather than
    /// <c>GetTypeFromMessage(message)</c>, causing higher-index Chain/Plate variants on Leather or Chain
    /// base items to fail validation and snap <c>type</c> back to Leather (<c>0</c>).
    /// </summary>
    /// <seealso cref="CustomMaterialCapDynamicSubclassBridge"/>
    /// <seealso cref="CustomMaterialCapCompat"/>
    public static class CustomMaterialCapCyclingFixBridge
    {
        /// <summary>
        /// Pre-validates and clamps <paramref name="item"/>'s <c>message</c> variant index against the
        /// active tier encoded in <c>GetTypeFromMessage(item.message)</c> before CAP's base
        /// <c>CurrentVariant</c> setter runs, preventing false out-of-range resets when
        /// <c>UniversalArmorTypes</c> is enabled and tiers have different variant counts.
        /// </summary>
        public static void BeforeCapCurrentVariantSet(DaggerfallUnityItem item, int incomingVariant)
        {
            if (item == null || !CustomMaterialCapCompat.IsCapActive || !CustomMaterialCapCompat.IsUniversalArmorTypesActive)
                return;

            if (CustomMaterialCapCompat.TextureArchiveMode != 3)
                return;

            int activeType = Mathf.Clamp(
                CustomMaterialCapCompat.GetTypeFromMessage(item.message),
                ModCompatKeys.CAP_TYPE_LEATHER,
                ModCompatKeys.CAP_TYPE_PLATE);

            int recIdx = CustomMaterialCapCompat.ResolveCapBaseTextureRecord(item);
            int activeTierCount = Mathf.Max(1, CustomMaterialCapCompat.ResolveItemTierVariantLimit(item, activeType, recIdx));
            int rawMatTierCount = ResolveRawMaterialTierVariantCount(item, recIdx);

            int currentVariant = CustomMaterialCapCompat.GetVariantFromMessage(item.message);
            int targetVariant = currentVariant >= 0 ? currentVariant : incomingVariant;

            if (targetVariant < 0 || targetVariant >= activeTierCount)
            {
                targetVariant = 0;
                item.message = CustomMaterialCapCompat.SetVariantToMessage(item.message, targetVariant);
            }

            // When targetVariant >= rawMatTierCount, CAP's base setter would set flag=true and reset type to 0;
            // save activeType so AfterCapCurrentVariantSet restores the intended tier & variant cleanly.
            pendingRestoreUid = item.UID;
            pendingRestoreType = activeType;
            pendingRestoreVariant = targetVariant;
            hasPendingRestore = targetVariant >= rawMatTierCount;

            if (CustomSkillFrameworkMod.VerboseLogging)
            {
                CustomSkillFrameworkMod.LogTrace(
                    $"CustomMaterialCapCyclingFixBridge.BeforeCapCurrentVariantSet: tpl={item.TemplateIndex}, rawMat={CustomMaterialRriCompat.ResolveRawMaterialValue(item)}, msg={item.message}, activeType={activeType}, activeTierCount={activeTierCount}, rawMatTierCount={rawMatTierCount}, targetVar={targetVariant}, pendingRestore={hasPendingRestore}.");
            }
        }

        private static bool hasPendingRestore;
        private static ulong pendingRestoreUid;
        private static int pendingRestoreType;
        private static int pendingRestoreVariant;

        /// <summary>
        /// Restores the intended <c>(activeType, targetVariant)</c> immediately after CAP's base
        /// <c>CurrentVariant</c> setter runs if CAP's <c>nativeMaterialValue</c> array check snapped
        /// <c>type</c> back to Leather/Chain.
        /// </summary>
        public static void AfterCapCurrentVariantSet(DaggerfallUnityItem item)
        {
            if (!hasPendingRestore || item == null || item.UID != pendingRestoreUid)
                return;

            hasPendingRestore = false;
            item.message = CustomMaterialCapCompat.SetTypeToMessage(item.message, pendingRestoreType);
            item.message = CustomMaterialCapCompat.SetVariantToMessage(item.message, pendingRestoreVariant);
        }

        private static int ResolveRawMaterialTierVariantCount(DaggerfallUnityItem item, int recIdx)
        {
            int rawMat = CustomMaterialRriCompat.ResolveRawMaterialValue(item);
            int rawTier = ModCompatKeys.CAP_TYPE_PLATE;
            if (rawMat == (int)ArmorMaterialTypes.Leather || item.NativeMaterialValue == (int)ArmorMaterialTypes.Leather)
                rawTier = ModCompatKeys.CAP_TYPE_LEATHER;
            else if (rawMat == (int)ArmorMaterialTypes.Chain || rawMat == (int)ArmorMaterialTypes.Chain2 ||
                     item.NativeMaterialValue == (int)ArmorMaterialTypes.Chain || item.NativeMaterialValue == (int)ArmorMaterialTypes.Chain2)
                rawTier = ModCompatKeys.CAP_TYPE_CHAIN;

            return Mathf.Max(1, CustomMaterialCapCompat.ReadCapVariantArrayCount(rawTier, recIdx));
        }
    }
}
