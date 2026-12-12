using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    internal static class CustomMaterialArmorVisualHelper
    {
        public static void ApplyArmorVisualSilhouette(DaggerfallUnityItem item, CustomMaterialDefinition def)
        {
            if (item == null || def == null || item.ItemGroup != ItemGroups.Armor)
                return;

            ArmorMaterialTypes targetVisualMat = ResolveTargetArmorMaterialType(def);

            // Only default gender & body morphology archive to player if the item has no valid vanilla
            // gender/race archive assigned yet (preserving explicit 245..252 archives set via ItemBuilder.CreateArmor).
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            const int lastVanillaArmorArchive = ItemBuilder.firstMaleArchive + 3; // 252
            bool hasValidGenderRaceArchive = item.PlayerTextureArchive >= ItemBuilder.firstFemaleArchive &&
                                             item.PlayerTextureArchive <= lastVanillaArmorArchive;
            if (player != null && !hasValidGenderRaceArchive)
            {
                item.PlayerTextureArchive = (player.Gender == Genders.Female)
                    ? ItemBuilder.firstFemaleArchive
                    : ItemBuilder.firstMaleArchive;
                ItemBuilder.SetRace(item, player.Race);
            }

            if (TryResolveConfiguredArmorVariant(item, def, targetVisualMat, out int resolvedVariant))
            {
                ArmorMaterialTypes variantOwnerMat = ResolveArmorFamilyForExplicitVariant(item, resolvedVariant, targetVisualMat);
                item.nativeMaterialValue = (int)variantOwnerMat;
                ItemBuilder.SetVariant(item, resolvedVariant);
            }
            else
            {
                item.nativeMaterialValue = (int)targetVisualMat;
                if (!IsVariantValidForArmorFamily(item, targetVisualMat, item.CurrentVariant))
                    ItemBuilder.RandomizeArmorVariant(item);
            }
        }

        private static ArmorMaterialTypes ResolveArmorFamilyForExplicitVariant(
            DaggerfallUnityItem item,
            int variant,
            ArmorMaterialTypes fallbackMat)
        {
            if (IsVariantValidForArmorFamily(item, fallbackMat, variant))
                return fallbackMat;
            if (IsVariantValidForArmorFamily(item, ArmorMaterialTypes.Leather, variant))
                return ArmorMaterialTypes.Leather;
            if (IsVariantValidForArmorFamily(item, ArmorMaterialTypes.Chain, variant))
                return ArmorMaterialTypes.Chain;
            if (IsVariantValidForArmorFamily(item, ArmorMaterialTypes.Iron, variant))
                return ArmorMaterialTypes.Iron;
            return fallbackMat;
        }

        internal static bool TryResolveConfiguredArmorVariant(
            DaggerfallUnityItem item,
            CustomMaterialDefinition def,
            ArmorMaterialTypes targetVisualMat,
            out int resolvedVariant)
        {
            resolvedVariant = -1;
            if (item == null || def == null)
                return false;

            int maxVariants = item.ItemTemplate.variants;
            if (maxVariants <= 0)
                return false;

            if (def.ArmorVariants != null && def.ArmorVariants.Count > 0)
            {
                var familyMatches = new List<int>(def.ArmorVariants.Count);
                var templateMatches = new List<int>(def.ArmorVariants.Count);

                for (int i = 0; i < def.ArmorVariants.Count; i++)
                {
                    int v = def.ArmorVariants[i];
                    if (v < 0 || v >= maxVariants)
                        continue;

                    if (!templateMatches.Contains(v))
                        templateMatches.Add(v);

                    if (IsVariantValidForArmorFamily(item, targetVisualMat, v) && !familyMatches.Contains(v))
                        familyMatches.Add(v);
                }

                List<int> pool = familyMatches.Count > 0 ? familyMatches : templateMatches;
                if (pool.Count == 1)
                {
                    resolvedVariant = pool[0];
                    return true;
                }
                if (pool.Count > 1)
                {
                    resolvedVariant = pool[UnityEngine.Random.Range(0, pool.Count)];
                    return true;
                }
            }

            if (def.ArmorVariant >= 0)
            {
                resolvedVariant = Mathf.Clamp(def.ArmorVariant, 0, maxVariants - 1);
                return true;
            }

            return false;
        }

        public static ArmorMaterialTypes ResolveTargetArmorMaterialType(CustomMaterialDefinition def)
        {
            if (def == null)
                return ArmorMaterialTypes.Iron;

            if (def.VisualArmorTypes != null && def.VisualArmorTypes.Count > 0)
            {
                var validCandidates = new List<ArmorMaterialTypes>(def.VisualArmorTypes.Count);
                for (int i = 0; i < def.VisualArmorTypes.Count; i++)
                {
                    string rawEntry = def.VisualArmorTypes[i];
                    if (string.IsNullOrWhiteSpace(rawEntry))
                        continue;

                    string[] parts = rawEntry.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                    for (int p = 0; p < parts.Length; p++)
                    {
                        if (TryParseKnownArmorSilhouette(parts[p], out ArmorMaterialTypes parsed))
                            validCandidates.Add(parsed);
                    }
                }

                if (validCandidates.Count == 1)
                    return validCandidates[0];
                if (validCandidates.Count > 1)
                    return validCandidates[UnityEngine.Random.Range(0, validCandidates.Count)];
            }

            // Vanilla DFU ArmorRating parity fallback (Leather = 3, Chain = 6, Iron..Daedric Plate = 7..21)
            if (def.ArmorRating >= 7)
                return ArmorMaterialTypes.Iron;
            if (def.ArmorRating >= 4)
                return ArmorMaterialTypes.Chain;
            return ArmorMaterialTypes.Leather;
        }

        public static bool TryParseKnownArmorSilhouette(string token, out ArmorMaterialTypes armorMat)
        {
            armorMat = ArmorMaterialTypes.Iron;
            if (string.IsNullOrWhiteSpace(token))
                return false;

            switch (token.Trim().ToLowerInvariant())
            {
                case "leather":
                    armorMat = ArmorMaterialTypes.Leather;
                    return true;

                case "chain":
                case "chain2":
                case "chainmail":
                    armorMat = ArmorMaterialTypes.Chain;
                    return true;

                case "plate":
                case "iron":
                case "steel":
                case "silver":
                case "elven":
                case "dwarven":
                case "mithril":
                case "adamantium":
                case "ebony":
                case "orcish":
                case "daedric":
                    armorMat = ArmorMaterialTypes.Iron;
                    return true;

                default:
                    // Unrecognized/future armor silhouette types (e.g. "Scale") are ignored rather than defaulting to Leather
                    return false;
            }
        }

        private static bool IsVariantValidForArmorFamily(DaggerfallUnityItem item, ArmorMaterialTypes targetMat, int variant)
        {
            if (variant < 0 || variant >= item.ItemTemplate.variants)
                return false;

            if (item.IsOfTemplate(ItemGroups.Armor, (int)Armor.Cuirass))
            {
                if (targetMat == ArmorMaterialTypes.Leather) return variant == 0;
                if (targetMat == ArmorMaterialTypes.Chain || targetMat == ArmorMaterialTypes.Chain2) return variant == 4;
                return variant >= 1 && variant <= 3;
            }
            if (item.IsOfTemplate(ItemGroups.Armor, (int)Armor.Greaves))
            {
                if (targetMat == ArmorMaterialTypes.Leather) return variant >= 0 && variant <= 1;
                if (targetMat == ArmorMaterialTypes.Chain || targetMat == ArmorMaterialTypes.Chain2) return variant == 6;
                return variant >= 2 && variant <= 5;
            }
            if (item.IsOfTemplate(ItemGroups.Armor, (int)Armor.Left_Pauldron) || item.IsOfTemplate(ItemGroups.Armor, (int)Armor.Right_Pauldron))
            {
                if (targetMat == ArmorMaterialTypes.Leather) return variant == 0;
                if (targetMat == ArmorMaterialTypes.Chain || targetMat == ArmorMaterialTypes.Chain2) return variant == 4;
                return variant >= 1 && variant <= 3;
            }
            if (item.IsOfTemplate(ItemGroups.Armor, (int)Armor.Gauntlets))
            {
                if (targetMat == ArmorMaterialTypes.Leather) return variant == 0;
                return variant == 1;
            }
            if (item.IsOfTemplate(ItemGroups.Armor, (int)Armor.Boots))
            {
                if (targetMat == ArmorMaterialTypes.Leather) return variant == 0;
                return variant >= 1 && variant <= 2;
            }

            return true;
        }
    }
}
