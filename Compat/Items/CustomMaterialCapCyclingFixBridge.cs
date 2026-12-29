using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Isolated runtime bridge for <c>Configurable Armor Progression</c> (<c>CurrentVariant</c> setter),
    /// providing pool-stepping variant cycling across <c>0..9</c>, <c>10+</c>, sparse gaps (e.g., <c>v=6</c>
    /// without <c>v=5</c>), and restricted custom material pools (<c>:vanilla</c> or pinned indices),
    /// while preventing CAP's <c>nativeMaterialValue</c> array check from snapping <c>type</c> back to Leather.
    /// </summary>
    /// <seealso cref="CustomMaterialCapDynamicSubclassBridge"/>
    /// <seealso cref="CustomMaterialCapVariantIndex"/>
    public static class CustomMaterialCapCyclingFixBridge
    {
        private struct CapCyclingState
        {
            public int Type;
            public int Variant;
            public int Message;
        }

        private static readonly Dictionary<ulong, CapCyclingState> lastCyclingStateByUid =
            new Dictionary<ulong, CapCyclingState>();

        private static bool hasPendingRestore;
        private static ulong pendingRestoreUid;
        private static int pendingRestoreType;
        private static int pendingRestoreVariant;

        internal static void ClearCyclingStateCache()
        {
            lastCyclingStateByUid.Clear();
            hasPendingRestore = false;
        }

        /// <summary>
        /// Resolves the next valid <c>(activeType, targetVariant)</c> before CAP's base
        /// <c>CurrentVariant</c> setter runs, advancing sequentially through the item's sorted
        /// valid variant pool across <c>9 -&gt; 10 -&gt; 11 -&gt; 0</c>, sparse gaps, and custom material pools.
        /// </summary>
        public static void BeforeCapCurrentVariantSet(DaggerfallUnityItem item, int incomingVariant)
        {
            if (item == null || !CustomMaterialCapCompat.IsCapActive || CustomMaterialCapCompat.TextureArchiveMode != 3)
                return;

            CustomMaterialDefinition customMat = CustomMaterialRegistry.HasAnyMaterials
                ? CustomMaterialRegistry.GetMaterialForItem(item)
                : null;

            int activeType = ResolveTargetCapType(item, customMat);
            // Only when CAP's UseItem steps 9 -> 10 does ((msg/10)*10)+10 carry +1 into the tens digit;
            // guard strictly for that carry case without overriding legitimate external tier changes.
            if (incomingVariant == 10 &&
                lastCyclingStateByUid.TryGetValue(item.UID, out CapCyclingState prevState) &&
                (prevState.Variant % 10) == 9)
            {
                if (customMat == null || CustomMaterialCapRuleResolver.ResolveAllowedCapArmorTypes(customMat).Contains(prevState.Type))
                    activeType = prevState.Type;
            }

            int recIdx = CustomMaterialCapCompat.ResolveCapBaseTextureRecord(item);
            List<int> validPool = customMat != null
                ? CustomMaterialCapRuleResolver.ResolveAllowedCapVariants(item, customMat, activeType)
                : CustomMaterialCapVariantIndex.GetValidVariantPoolForItem(item, activeType, recIdx);

            if (validPool == null || validPool.Count == 0)
                validPool = new List<int> { 0 };

            int decodedVariant = CustomMaterialCapCompat.GetVariantFromMessage(item.message);
            int candidateVariant = decodedVariant >= 0 ? decodedVariant : incomingVariant;
            int targetVariant = ResolveNextPooledVariant(item, activeType, incomingVariant, candidateVariant, validPool);

            item.message = CustomMaterialCapCompat.SetTypeToMessage(item.message, activeType);
            item.message = CustomMaterialCapCompat.SetVariantToMessage(item.message, targetVariant);

            int rawMatTierCount = ResolveRawMaterialTierVariantCount(item, recIdx);
            pendingRestoreUid = item.UID;
            pendingRestoreType = activeType;
            pendingRestoreVariant = targetVariant;
            hasPendingRestore = targetVariant >= 10 || targetVariant >= rawMatTierCount ||
                                CustomMaterialCapCompat.GetTypeFromMessage(item.message) != activeType;

            lastCyclingStateByUid[item.UID] = new CapCyclingState
            {
                Type = activeType,
                Variant = targetVariant,
                Message = item.message
            };

            if (CustomSkillFrameworkMod.VerboseLogging)
            {
                CustomSkillFrameworkMod.LogTrace(
                    $"CustomMaterialCapCyclingFixBridge.BeforeCapCurrentVariantSet: tpl={item.TemplateIndex}, type={activeType}, targetVar={targetVariant}, pool=[{string.Join(",", validPool)}], pendingRestore={hasPendingRestore}.");
            }
        }

        /// <summary>
        /// Restores the intended <c>(activeType, targetVariant)</c> immediately after CAP's base
        /// <c>CurrentVariant</c> setter runs so multi-digit <c>10+</c> encodings and non-Leather tiers
        /// are preserved verbatim.
        /// </summary>
        public static void AfterCapCurrentVariantSet(DaggerfallUnityItem item)
        {
            if (!hasPendingRestore || item == null || item.UID != pendingRestoreUid)
                return;

            hasPendingRestore = false;
            item.message = CustomMaterialCapCompat.SetTypeToMessage(item.message, pendingRestoreType);
            item.message = CustomMaterialCapCompat.SetVariantToMessage(item.message, pendingRestoreVariant);
            lastCyclingStateByUid[item.UID] = new CapCyclingState
            {
                Type = pendingRestoreType,
                Variant = pendingRestoreVariant,
                Message = item.message
            };
        }

        private static int ResolveTargetCapType(DaggerfallUnityItem item, CustomMaterialDefinition customMat)
        {
            if (customMat != null)
            {
                List<int> allowedTypes = CustomMaterialCapRuleResolver.ResolveAllowedCapArmorTypes(customMat);
                int msgType = item.message >= 0 ? CustomMaterialCapMessageCodec.GetTypeFromMessage(item.message) : -1;
                if (CustomMaterialCapCompat.IsUniversalArmorTypesActive && allowedTypes.Contains(msgType))
                    return msgType;
                return allowedTypes[0];
            }

            if (CustomMaterialCapCompat.IsUniversalArmorTypesActive && item.message >= 0)
            {
                return Mathf.Clamp(
                    CustomMaterialCapMessageCodec.GetTypeFromMessage(item.message),
                    ModCompatKeys.CAP_TYPE_LEATHER,
                    ModCompatKeys.CAP_TYPE_PLATE);
            }

            return CustomMaterialCapCompat.TryResolveActiveCapArmorType(item, out int resolved)
                ? resolved
                : ModCompatKeys.CAP_TYPE_PLATE;
        }

        private static int ResolveNextPooledVariant(
            DaggerfallUnityItem item,
            int activeType,
            int incomingVariant,
            int candidateVariant,
            List<int> validPool)
        {
            if (validPool.Count == 1)
                return validPool[0];

            if (lastCyclingStateByUid.TryGetValue(item.UID, out CapCyclingState prev))
            {
                // Detect LeftShift+Use tier switch (type changed and CAP reset incomingVariant to 0)
                if (prev.Type != activeType && incomingVariant == 0)
                    return validPool[0];

                // Detect CAP UseItem right-click step when message changed from previous state
                int prevIdx = validPool.IndexOf(prev.Variant);
                if (prevIdx >= 0 && item.message != prev.Message)
                    return validPool[(prevIdx + 1) % validPool.Count];
            }

            if (validPool.Contains(candidateVariant))
                return candidateVariant;

            return validPool[0];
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
