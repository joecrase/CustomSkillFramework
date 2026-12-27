using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Resolves material-author allowed <c>Configurable Armor Progression</c> (<c>CAP</c>) armor
    /// tiers (<c>Leather</c>, <c>Chain</c>, <c>Plate</c>), allowed variant pools (<c>0..9</c>),
    /// and runtime <c>Use</c> / <c>LeftShift+Use</c> cycling boundaries.
    /// </summary>
    /// <seealso cref="CustomMaterialCapCompat"/>
    /// <seealso cref="CustomMaterialCapMessageCodec"/>
    internal static class CustomMaterialCapRuleResolver
    {
        private static readonly HashSet<string> LeatherTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            CombatDomainKeys.ARMOR_VISUAL_LEATHER,
            ModCompatKeys.RRI_TOKEN_FUR,
            ModCompatKeys.RRI_TOKEN_HIDE
        };

        private static readonly HashSet<string> ChainTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            CombatDomainKeys.ARMOR_VISUAL_CHAIN,
            "chain2",
            "chainmail",
            "mail"
        };

        private static readonly HashSet<string> PlateTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            CombatDomainKeys.ARMOR_VISUAL_PLATE,
            ModCompatKeys.RRI_TOKEN_BRIGANDINE,
            "iron",
            "steel",
            "silver",
            "elven",
            "dwarven",
            "mithril",
            "adamantium",
            "ebony",
            "orcish",
            "daedric"
        };

        /// <summary>
        /// Returns the ordered list of CAP armor types (<c>0</c>=Leather, <c>1</c>=Chain, <c>2</c>=Plate)
        /// permitted by <paramref name="def"/>'s <c>VisualArmorTypes</c> (or <c>ArmorRating</c> fallback).
        /// </summary>
        public static List<int> ResolveAllowedCapArmorTypes(CustomMaterialDefinition def)
        {
            var allowed = new List<int>(3);
            if (def == null)
            {
                allowed.Add(ModCompatKeys.CAP_TYPE_PLATE);
                return allowed;
            }

            List<VisualArmorSpec> specs = VisualArmorTokenParser.ParseAll(def.VisualArmorTypes);
            for (int i = 0; i < specs.Count; i++)
            {
                VisualArmorSpec spec = specs[i];
                if (spec.Scope == VisualArmorScope.RriOnly)
                    continue;

                if (string.Equals(spec.FamilyToken, VisualArmorTokenParser.SCOPE_CAP, StringComparison.OrdinalIgnoreCase))
                    AddUniqueCapType(allowed, MapArmorRatingToCapType(def.ArmorRating));
                else if (TryMapTokenToCapType(spec.FamilyToken, out int parsedType))
                    AddUniqueCapType(allowed, parsedType);
            }

            if (allowed.Count == 0)
                allowed.Add(MapArmorRatingToCapType(def.ArmorRating));

            return allowed;
        }

        /// <summary>
        /// Resolves the sorted, sparse-aware allowed variant index pool for <paramref name="item"/> and
        /// <paramref name="capType"/>, filtering <see cref="CustomMaterialCapVariantIndex.GetValidVariantPoolForItem"/>
        /// to pinned <c>:CAP,v</c> / <c>:vanilla</c> / <c>ArmorVariants</c> / <c>ArmorVariant</c> indices when configured.
        /// </summary>
        public static List<int> ResolveAllowedCapVariants(DaggerfallUnityItem item, CustomMaterialDefinition def, int capType)
        {
            int recIdx = CustomMaterialCapMessageCodec.ResolveCapBaseTextureRecord(item);
            int mode = CustomMaterialCapCompat.TextureArchiveMode;
            List<int> discoveredPool;
            if (mode == 0 || mode == 1)
            {
                int maxVanilla = CustomMaterialCapCompat.ResolveAvailableCapVariantCount(item, capType);
                discoveredPool = new List<int>(maxVanilla);
                for (int v = 0; v < maxVanilla; v++)
                    discoveredPool.Add(v);
            }
            else
            {
                CustomMaterialCapCompat.ResolveAvailableCapVariantCount(item, capType);
                discoveredPool = CustomMaterialCapVariantIndex.GetValidVariantPoolForItem(item, capType, recIdx);
            }

            var pinned = CollectPinnedCapVariants(item, def, capType);
            var validPool = new List<int>(discoveredPool.Count);

            if (pinned.Count > 0)
            {
                for (int i = 0; i < pinned.Count; i++)
                {
                    int v = pinned[i];
                    if (discoveredPool.Contains(v) && !validPool.Contains(v))
                        validPool.Add(v);
                }
            }

            if (validPool.Count == 0)
                validPool.AddRange(discoveredPool);

            return validPool;
        }

        /// <summary>
        /// Enforces material-author tier and variant boundaries after CAP's <c>UseItem</c> or inventory
        /// click runs, snapping disallowed tiers back with a HUD warning and rescaling weight/armor.
        /// </summary>
        public static bool EnforceCapCyclingBoundaries(DaggerfallUnityItem item, CustomMaterialDefinition def)
        {
            if (!CustomMaterialCapCompat.IsCapItem(item) || def == null)
                return false;

            List<int> allowedTypes = ResolveAllowedCapArmorTypes(def);
            int msgType = CustomMaterialCapMessageCodec.GetTypeFromMessage(item.message);
            bool changed = false;

            if (!CustomMaterialCapCompat.IsUniversalArmorTypesActive || !allowedTypes.Contains(msgType))
            {
                int fallbackType = allowedTypes[0];
                if (msgType != fallbackType)
                {
                    item.message = CustomMaterialCapMessageCodec.SetTypeToMessage(item.message, fallbackType);
                    changed = true;
                    if (CustomMaterialCapCompat.IsUniversalArmorTypesActive && allowedTypes.Count == 1 && DaggerfallUI.Instance != null)
                        DaggerfallUI.AddHUDText($"{def.DisplayName} armor cannot be refitted into other armor classes.");
                }
            }

            int activeType = CustomMaterialCapMessageCodec.GetTypeFromMessage(item.message);
            List<int> allowedVariants = ResolveAllowedCapVariants(item, def, activeType);
            int msgVariant = CustomMaterialCapMessageCodec.GetVariantFromMessage(item.message);
            if (!allowedVariants.Contains(msgVariant))
            {
                item.message = CustomMaterialCapMessageCodec.SetVariantToMessage(item.message, allowedVariants[0]);
                changed = true;
            }

            if (changed)
            {
                float baseWeight = item.ItemTemplate.baseWeight > 0f ? item.ItemTemplate.baseWeight : item.weightInKg;
                float tierScale = CustomMaterialCapCompat.ResolveTierStatMultiplier(activeType);
                item.weightInKg = Mathf.Max(0.01f, baseWeight * def.WeightMultiplier * tierScale);
                CustomMaterialCapVisualBridge.ApplyCapVisuals(
                    item, def, activeType, CustomMaterialCapMessageCodec.GetVariantFromMessage(item.message));
                if (CustomSkillFrameworkMod.VerboseLogging)
                {
                    CustomSkillFrameworkMod.LogTrace(
                        $"CustomMaterialCapRuleResolver.EnforceCapCyclingBoundaries: enforced '{def.MaterialId}' -> type={activeType}, variant={CustomMaterialCapMessageCodec.GetVariantFromMessage(item.message)}, msg={item.message}.");
                }
            }

            return changed;
        }

        internal static bool TryMapTokenToCapType(string familyToken, out int capType)
        {
            capType = ModCompatKeys.CAP_TYPE_PLATE;
            if (string.IsNullOrWhiteSpace(familyToken))
                return false;

            string trimmed = familyToken.Trim();
            if (LeatherTokens.Contains(trimmed))
            {
                capType = ModCompatKeys.CAP_TYPE_LEATHER;
                return true;
            }

            if (ChainTokens.Contains(trimmed))
            {
                capType = ModCompatKeys.CAP_TYPE_CHAIN;
                return true;
            }

            if (PlateTokens.Contains(trimmed))
            {
                capType = ModCompatKeys.CAP_TYPE_PLATE;
                return true;
            }

            return false;
        }

        private static int MapArmorRatingToCapType(int armorRating)
        {
            if (armorRating >= 7)
                return ModCompatKeys.CAP_TYPE_PLATE;
            if (armorRating >= 4)
                return ModCompatKeys.CAP_TYPE_CHAIN;
            return ModCompatKeys.CAP_TYPE_LEATHER;
        }

        private static void AddUniqueCapType(List<int> list, int capType)
        {
            if (!list.Contains(capType))
                list.Add(capType);
        }

        private static List<int> CollectPinnedCapVariants(DaggerfallUnityItem item, CustomMaterialDefinition def, int capType)
        {
            var pinned = new List<int>();
            if (def == null)
                return pinned;

            int recIdx = CustomMaterialCapMessageCodec.ResolveCapBaseTextureRecord(item);
            int baseCapCount = CustomMaterialCapCompat.ResolveBaseCapOnlyVariantCount(item, capType, recIdx);
            int[] vanillaRecs = CustomMaterialCapCompat.GetVanillaRecordsForCapSlot(recIdx, capType);

            List<VisualArmorSpec> specs = VisualArmorTokenParser.ParseAll(def.VisualArmorTypes);
            for (int i = 0; i < specs.Count; i++)
            {
                VisualArmorSpec spec = specs[i];
                if (spec.Scope == VisualArmorScope.RriOnly)
                    continue;

                bool matchesTier = string.Equals(spec.FamilyToken, VisualArmorTokenParser.SCOPE_CAP, StringComparison.OrdinalIgnoreCase) ||
                                   (TryMapTokenToCapType(spec.FamilyToken, out int t) && t == capType);
                if (!matchesTier)
                    continue;

                if (spec.Scope == VisualArmorScope.VanillaOnly)
                {
                    AppendVanillaScopedVariants(pinned, recIdx, capType, baseCapCount, vanillaRecs, spec.InlineVariants);
                    continue;
                }

                for (int v = 0; v < spec.InlineVariants.Count; v++)
                {
                    int rawVar = spec.InlineVariants[v];
                    int resolvedVar = (spec.Scope == VisualArmorScope.Any && rawVar >= baseCapCount && vanillaRecs.Length > 0)
                        ? baseCapCount + CustomMaterialCapVanillaVariantBridge.MapVanillaVariantToInjectedOffset(recIdx, capType, rawVar, vanillaRecs.Length)
                        : rawVar;
                    if (!pinned.Contains(resolvedVar))
                        pinned.Add(resolvedVar);
                }
            }

            if (pinned.Count == 0 && def.ArmorVariants != null)
            {
                for (int i = 0; i < def.ArmorVariants.Count; i++)
                {
                    if (!pinned.Contains(def.ArmorVariants[i]))
                        pinned.Add(def.ArmorVariants[i]);
                }
            }
            if (pinned.Count == 0 && def.ArmorVariant >= 0)
                pinned.Add(def.ArmorVariant);
            return pinned;
        }
        private static void AppendVanillaScopedVariants(
            List<int> pinned,
            int recIdx,
            int capType,
            int baseCapCount,
            int[] vanillaRecs,
            IReadOnlyList<int> inlineVariants)
        {
            if (vanillaRecs.Length == 0)
                return;
            if (inlineVariants.Count == 0)
            {
                for (int vo = 0; vo < vanillaRecs.Length; vo++)
                {
                    int slot = baseCapCount + vo;
                    if (!pinned.Contains(slot))
                        pinned.Add(slot);
                }
                return;
            }
            for (int v = 0; v < inlineVariants.Count; v++)
            {
                int vo = CustomMaterialCapVanillaVariantBridge.MapVanillaVariantToInjectedOffset(
                recIdx, capType, inlineVariants[v], vanillaRecs.Length);
                int slot = baseCapCount + vo;
                if (!pinned.Contains(slot))
                    pinned.Add(slot);
            }
        }
    }
}