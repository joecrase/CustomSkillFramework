using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Synchronizes gender/race paperdoll archives and applies resolved armor silhouette families
    /// and sprite variants to custom-material armor items while preserving vanilla DFU
    /// variant-family invariants.
    /// </summary>
    /// <seealso cref="CustomMaterialArmorSilhouetteResolver"/>
    /// <seealso cref="CustomMaterialItemApplier"/>
    /// <seealso cref="CustomMaterialItemTintHelper"/>
    internal static class CustomMaterialArmorVisualHelper
    {
        /// <summary>
        /// Applies <paramref name="def"/>'s visual armor silhouette, gender/race texture archive,
        /// and armor sprite variant to <paramref name="item"/>.
        /// </summary>
        public static void ApplyArmorVisualSilhouette(DaggerfallUnityItem item, CustomMaterialDefinition def)
        {
            if (item == null || def == null || item.ItemGroup != ItemGroups.Armor)
                return;

            ArmorMaterialTypes targetVisualMat = CustomMaterialArmorSilhouetteResolver.ResolveTargetArmorMaterialType(def, out IReadOnlyList<int> inlineVariants);
            EnsureValidPlayerGenderRaceArchive(item);

            if (TryResolveConfiguredArmorVariant(item, def, targetVisualMat, inlineVariants, out int resolvedVariant))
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

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialArmorVisualHelper.ApplyArmorVisualSilhouette: item='{item.shortName}', mat='{def.MaterialId}', ownerMat={(ArmorMaterialTypes)item.nativeMaterialValue}, variant={item.CurrentVariant}.");
        }

        /// <summary>
        /// Resolves the target <see cref="ArmorMaterialTypes"/> visual silhouette family via
        /// <see cref="CustomMaterialArmorSilhouetteResolver"/>.
        /// </summary>
        public static ArmorMaterialTypes ResolveTargetArmorMaterialType(CustomMaterialDefinition def)
        {
            return CustomMaterialArmorSilhouetteResolver.ResolveTargetArmorMaterialType(def);
        }

        /// <summary>
        /// Parses a visual armor silhouette token via <see cref="CustomMaterialArmorSilhouetteResolver"/>.
        /// </summary>
        public static bool TryParseKnownArmorSilhouette(string token, out ArmorMaterialTypes armorMat)
        {
            return CustomMaterialArmorSilhouetteResolver.TryParseKnownArmorSilhouette(token, out armorMat);
        }

        /// <summary>
        /// Resolves an explicit armor variant index from <see cref="CustomMaterialDefinition.ArmorVariants"/>
        /// or <see cref="CustomMaterialDefinition.ArmorVariant"/> when configured on <paramref name="def"/>.
        /// </summary>
        internal static bool TryResolveConfiguredArmorVariant(
            DaggerfallUnityItem item,
            CustomMaterialDefinition def,
            ArmorMaterialTypes targetVisualMat,
            IReadOnlyList<int> inlineVariants,
            out int resolvedVariant)
        {
            resolvedVariant = -1;
            int maxVariants = item != null && def != null ? item.ItemTemplate.variants : 0;
            if (maxVariants <= 0)
                return false;

            // Tier 1: Inline variant qualifier on the selected VisualArmorTypes token (e.g., "Leather:0", "Plate:2,3").
            if (TryPickFromVariantList(item, inlineVariants, targetVisualMat, maxVariants, out resolvedVariant))
                return true;

            // Tier 2: Top-level ArmorVariants / ArmorVariant fallback.
            if (TryPickFromVariantList(item, def.ArmorVariants, targetVisualMat, maxVariants, out resolvedVariant))
                return true;

            if (def.ArmorVariant >= 0)
            {
                resolvedVariant = Mathf.Clamp(def.ArmorVariant, 0, maxVariants - 1);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Selects a random valid variant from <paramref name="variants"/> for <paramref name="targetVisualMat"/>.
        /// </summary>
        private static bool TryPickFromVariantList(
            DaggerfallUnityItem item,
            IReadOnlyList<int> variants,
            ArmorMaterialTypes targetVisualMat,
            int maxVariants,
            out int resolvedVariant)
        {
            resolvedVariant = -1;
            if (variants == null || variants.Count == 0)
                return false;

            List<int> pool = CollectConfiguredVariantCandidates(item, variants, targetVisualMat, maxVariants);
            if (pool.Count == 0)
                return false;

            resolvedVariant = pool.Count == 1 ? pool[0] : pool[UnityEngine.Random.Range(0, pool.Count)];
            return true;
        }

        /// <summary>
        /// Defaults gender and body morphology archive to the active player only when <paramref name="item"/>
        /// does not already carry a valid vanilla gender/race archive (<c>245..252</c>).
        /// </summary>
        internal static void EnsureValidPlayerGenderRaceArchive(DaggerfallUnityItem item)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return;

            const int lastVanillaArmorArchive = ItemBuilder.firstMaleArchive + 3; // 252
            bool hasValidGenderRaceArchive = item.PlayerTextureArchive >= ItemBuilder.firstFemaleArchive &&
                                             item.PlayerTextureArchive <= lastVanillaArmorArchive;
            if (!hasValidGenderRaceArchive)
                CustomMaterialRriCompat.AlignArmorGenderRaceArchive(item);
        }

        /// <summary>
        /// Maps an explicit sprite <paramref name="variant"/> back to its owning vanilla armor family
        /// (<c>Leather</c>, <c>Chain</c>, or <c>Iron</c>/Plate) when <paramref name="fallbackMat"/> does not own it.
        /// </summary>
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

        /// <summary>
        /// Filters <paramref name="configuredVariants"/> to valid template indices, preferring
        /// variants matching <paramref name="targetVisualMat"/>'s silhouette family.
        /// </summary>
        private static List<int> CollectConfiguredVariantCandidates(
            DaggerfallUnityItem item,
            IReadOnlyList<int> configuredVariants,
            ArmorMaterialTypes targetVisualMat,
            int maxVariants)
        {
            var familyMatches = new List<int>(configuredVariants.Count);
            var templateMatches = new List<int>(configuredVariants.Count);

            for (int i = 0; i < configuredVariants.Count; i++)
            {
                int v = configuredVariants[i];
                if (v < 0 || v >= maxVariants)
                    continue;

                if (!templateMatches.Contains(v))
                    templateMatches.Add(v);

                if (IsVariantValidForArmorFamily(item, targetVisualMat, v) && !familyMatches.Contains(v))
                    familyMatches.Add(v);
            }

            return familyMatches.Count > 0 ? familyMatches : templateMatches;
        }

        /// <summary>
        /// Validates whether <paramref name="variant"/> belongs to <paramref name="targetMat"/>'s
        /// sprite sheet range for <paramref name="item"/>'s armor slot template.
        /// </summary>
        private static bool IsVariantValidForArmorFamily(DaggerfallUnityItem item, ArmorMaterialTypes targetMat, int variant)
        {
            if (variant < 0 || variant >= item.ItemTemplate.variants)
                return false;

            if (item.IsOfTemplate(ItemGroups.Armor, (int)Armor.Cuirass) ||
                item.IsOfTemplate(ItemGroups.Armor, (int)Armor.Left_Pauldron) ||
                item.IsOfTemplate(ItemGroups.Armor, (int)Armor.Right_Pauldron))
            {
                return IsTorsoOrPauldronVariantValid(targetMat, variant);
            }

            if (item.IsOfTemplate(ItemGroups.Armor, (int)Armor.Greaves))
                return IsGreavesVariantValid(targetMat, variant);

            if (item.IsOfTemplate(ItemGroups.Armor, (int)Armor.Gauntlets))
                return targetMat == ArmorMaterialTypes.Leather ? variant == 0 : variant == 1;

            if (item.IsOfTemplate(ItemGroups.Armor, (int)Armor.Boots))
                return targetMat == ArmorMaterialTypes.Leather ? variant == 0 : (variant >= 1 && variant <= 2);

            return true;
        }

        /// <summary>
        /// Validates cuirass and pauldron variant indices (<c>0</c> Leather, <c>4</c> Chain, <c>1..3</c> Plate).
        /// </summary>
        private static bool IsTorsoOrPauldronVariantValid(ArmorMaterialTypes targetMat, int variant)
        {
            if (targetMat == ArmorMaterialTypes.Leather)
                return variant == 0;

            if (targetMat == ArmorMaterialTypes.Chain || targetMat == ArmorMaterialTypes.Chain2)
                return variant == 4;

            return variant >= 1 && variant <= 3;
        }

        /// <summary>
        /// Validates greaves variant indices (<c>0..1</c> Leather, <c>6</c> Chain, <c>2..5</c> Plate).
        /// </summary>
        private static bool IsGreavesVariantValid(ArmorMaterialTypes targetMat, int variant)
        {
            if (targetMat == ArmorMaterialTypes.Leather)
                return variant >= 0 && variant <= 1;
            if (targetMat == ArmorMaterialTypes.Chain || targetMat == ArmorMaterialTypes.Chain2)
                return variant == 6;
            return variant >= 2 && variant <= 5;
        }
    }
}
