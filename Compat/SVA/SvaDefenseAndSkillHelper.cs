using System;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop;

namespace CustomSkillFramework
{
    /// <summary>
    /// Resolves SVA-compatible armor &amp; shield absorption (including <c>RoleplayRealism-Items</c>
    /// <c>515..526</c> weight rules and <c>"Silver"</c> defensive tags), while forwarding dodge
    /// mitigation to <see cref="SvaDodgeMitigationHelper"/> and skill/career baselines to
    /// <see cref="SvaSkillBaselineHelper"/>.
    /// </summary>
    /// <seealso cref="SvaDodgeMitigationHelper"/>
    /// <seealso cref="SvaSkillBaselineHelper"/>
    internal static class SvaDefenseAndSkillHelper
    {
        // SVA armor weight categories (1 = Leather, 2 = Chain, 3 = Plate)
        private const int SVA_ARMOR_TYPE_LEATHER = SvaDodgeMitigationHelper.SVA_ARMOR_TYPE_LEATHER;
        private const int SVA_ARMOR_TYPE_CHAIN = SvaDodgeMitigationHelper.SVA_ARMOR_TYPE_CHAIN;
        private const int SVA_ARMOR_TYPE_PLATE = SvaDodgeMitigationHelper.SVA_ARMOR_TYPE_PLATE;

        // SVA base hit-chance thresholds and shield/silver defense bonuses
        private const int SVA_BASE_HIT_UNARMORED = 100;
        private const int SVA_BASE_HIT_LEATHER = 85;
        private const int SVA_BASE_HIT_CHAIN = 70;
        private const int SVA_BASE_HIT_PLATE = 55;
        private const int SVA_HIT_BASELINE_OFFSET = 50;
        private const int SVA_NON_CLASS_ARMOR_BONUS = 40;
        private const int SVA_SHIELD_HIT_PENALTY = 10;
        private const int SVA_SILVER_ARMOR_BONUS = 6;
        private const int SVA_SILVER_SHIELD_BONUS = 3;
        private const int SVA_IMPROVED_SHIELD_OFFSET = 3;
        private const int ARTIFACT_SHIELD_AR_DIVISOR = 2;
        private const int VANILLA_LEATHER_MAX_AR = 3;
        private const int VANILLA_CHAIN_MAX_AR = 6;

        // SVA shield absorption points by material tier (1..10)
        private const int SHIELD_ABSORB_LEATHER = 1;
        private const int SHIELD_ABSORB_CHAIN = 2;
        private const int SHIELD_ABSORB_IRON = 3;
        private const int SHIELD_ABSORB_STEEL_SILVER = 4;
        private const int SHIELD_ABSORB_ELVEN = 5;
        private const int SHIELD_ABSORB_DWARVEN = 6;
        private const int SHIELD_ABSORB_MITHRIL_ADAMANT = 7;
        private const int SHIELD_ABSORB_EBONY = 8;
        private const int SHIELD_ABSORB_ORCISH = 9;
        private const int SHIELD_ABSORB_DAEDRIC = 10;

        internal struct SvaArmorHitResult
        {
            public int ArmorToHitDelta;
            public int ArmorDmgMod;
            public int ArmorTypeMod;
            public int SilverArmorMod;
            public int SilverShieldMod;
        }

        /// <summary>
        /// Evaluates SVA armor &amp; shield to-hit threshold, <c>armorDmgMod</c> absorption roll,
        /// <c>armorTypeMod</c> (<c>1</c>=Leather, <c>2</c>=Chain, <c>3</c>=Plate), and <c>"Silver"</c> defense bonuses.
        /// </summary>
        /// <param name="target">Defending entity.</param>
        /// <param name="struckBodyPart">Struck <see cref="BodyParts"/> integer index.</param>
        /// <param name="player">Active player entity.</param>
        /// <returns>Populated <see cref="SvaArmorHitResult"/> struct.</returns>
        internal static SvaArmorHitResult EvaluateArmorAndShield(DaggerfallEntity target, int struckBodyPart, PlayerEntity player)
        {
            var res = new SvaArmorHitResult();
            if (target == null || struckBodyPart < 0 || struckBodyPart >= target.ArmorValues.Length)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("SvaDefenseAndSkillHelper.EvaluateArmorAndShield: early exit (null target or invalid struckBodyPart).");
                return res;
            }

            bool isClassTarget = target == player || (target as EnemyEntity)?.EntityType == EntityTypes.EnemyClass;
            int rawArmorToHit = isClassTarget
                ? target.ArmorValues[struckBodyPart]
                : target.ArmorValues[struckBodyPart] + target.IncreasedArmorValueModifier + target.DecreasedArmorValueModifier + SVA_NON_CLASS_ARMOR_BONUS;

            int shieldHitPenalty = 0;
            int shieldTierAbsorption = 0;
            DaggerfallUnityItem shield = target.ItemEquipTable.GetItem(EquipSlots.LeftHand);
            if (shield != null && shield.IsShield && ShieldProtectsBodyPart(shield, struckBodyPart))
            {
                shieldHitPenalty = SVA_SHIELD_HIT_PENALTY;
                shieldTierAbsorption = ResolveShieldAbsorption(shield, out res.SilverShieldMod);
            }

            EvaluateStruckArmorSlot(target, struckBodyPart, shield, isClassTarget, shieldHitPenalty, ref res, ref rawArmorToHit);

            res.ArmorDmgMod += (target.IncreasedArmorValueModifier + target.DecreasedArmorValueModifier) * -1;
            res.ArmorDmgMod += shieldTierAbsorption;
            if (res.ArmorDmgMod > 0)
                res.ArmorDmgMod = UnityEngine.Random.Range(res.ArmorDmgMod / 2, res.ArmorDmgMod + 1);

            res.ArmorToHitDelta = rawArmorToHit - SVA_HIT_BASELINE_OFFSET;
            return res;
        }

        private static void EvaluateStruckArmorSlot(
            DaggerfallEntity target,
            int struckBodyPart,
            DaggerfallUnityItem shield,
            bool isClassTarget,
            int shieldHitPenalty,
            ref SvaArmorHitResult res,
            ref int rawArmorToHit)
        {
            EquipSlots slot = DaggerfallUnityItem.GetEquipSlotForBodyPart((BodyParts)struckBodyPart);
            DaggerfallUnityItem armor = target.ItemEquipTable.GetItem(slot);
            if (armor == null)
            {
                rawArmorToHit = isClassTarget ? (SVA_BASE_HIT_UNARMORED - shieldHitPenalty) : (rawArmorToHit - shieldHitPenalty);
                return;
            }

            CustomMaterialDefinition armorMat = CustomMaterialRegistry.GetMaterialForItem(armor);
            if (armorMat != null)
                EvaluateCustomArmorPiece(armor, armorMat, isClassTarget, shieldHitPenalty, ref res, ref rawArmorToHit);
            else
                EvaluateVanillaArmorPiece(armor, shield, isClassTarget, shieldHitPenalty, ref res, ref rawArmorToHit);
        }

        private static void EvaluateCustomArmorPiece(
            DaggerfallUnityItem armor,
            CustomMaterialDefinition armorMat,
            bool isClassTarget,
            int shieldHitPenalty,
            ref SvaArmorHitResult res,
            ref int rawArmorToHit)
        {
            int effectiveAr = CustomMaterialCapCompat.IsCapItem(armor)
                ? CustomMaterialCapCompat.ResolveScaledCapArmorRating(armor, armorMat.ArmorRating)
                : CustomMaterialRriArmorScaler.ResolveScaledArmorRating(armor, armorMat.ArmorRating);
            res.ArmorDmgMod += effectiveAr;
            res.ArmorTypeMod = ResolveCustomArmorTypeMod(armor, armorMat);
            if (isClassTarget)
                rawArmorToHit = GetBaseHitForArmorTypeMod(res.ArmorTypeMod) - shieldHitPenalty;
            if (HasSilverTagOrTier(armorMat))
                res.SilverArmorMod = SVA_SILVER_ARMOR_BONUS;
        }

        /// <summary>
        /// Forwards SVA dodge hit-chance evaluation to <see cref="SvaDodgeMitigationHelper"/>.
        /// </summary>
        internal static int EvaluateSkillsToHit(DaggerfallEntity target, PlayerEntity player, int armorTypeMod)
        {
            return SvaDodgeMitigationHelper.EvaluateSkillsToHit(target, player, armorTypeMod);
        }

        /// <summary>
        /// Forwards true un-neutralized skill resolution to <see cref="SvaSkillBaselineHelper"/>.
        /// </summary>
        internal static int GetTrueSkillValue(DaggerfallEntity entity, DFCareer.Skills skill)
        {
            return SvaSkillBaselineHelper.GetTrueSkillValue(entity, skill);
        }

        /// <summary>
        /// Forwards SVA career skill multiplier resolution to <see cref="SvaSkillBaselineHelper"/>.
        /// </summary>
        internal static float GetTrueCareerSkillMultiplier(DaggerfallEntity entity, DFCareer.Skills skill)
        {
            return SvaSkillBaselineHelper.GetTrueCareerSkillMultiplier(entity, skill);
        }

        /// <summary>
        /// Forwards SVA Combat Prowess sum calculation to <see cref="SvaSkillBaselineHelper"/>.
        /// </summary>
        internal static int ComputeCombatProwessSum(PlayerEntity player)
        {
            return SvaSkillBaselineHelper.ComputeCombatProwessSum(player);
        }

        internal static bool HasSilverTagOrTier(CustomMaterialDefinition mat)
        {
            if (mat == null)
                return false;
            if (mat.EquivalentTier == WeaponMaterialTypes.Silver)
                return true;
            if (mat.Tags == null)
                return false;
            for (int i = 0; i < mat.Tags.Count; i++)
            {
                if (string.Equals(mat.Tags[i]?.Trim(), CombatDomainKeys.MATERIAL_SILVER, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        internal static bool ShieldProtectsBodyPart(DaggerfallUnityItem shield, int struckBodyPart)
        {
            BodyParts[] parts = SvaImprovedShieldsHelper.ResolveEffectiveShieldBodyParts(shield);
            if (parts == null)
                return false;
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i] == (BodyParts)struckBodyPart)
                    return true;
            }
            return false;
        }

        private static int ResolveShieldAbsorption(DaggerfallUnityItem shield, out int silverShieldMod)
        {
            silverShieldMod = 0;
            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(shield);
            if (mat != null)
            {
                if (HasSilverTagOrTier(mat))
                    silverShieldMod = SVA_SILVER_SHIELD_BONUS;
                if (SvaCompatBridge.IsImprovedShieldsActive)
                    return ComputeCustomImprovedShieldBonus(shield, mat);
                if (mat.ShieldArmorRating != 0)
                    return mat.ShieldArmorRating;
                return MapTierToShieldAbsorption(mat.EquivalentTier);
            }

            switch ((ArmorMaterialTypes)shield.NativeMaterialValue)
            {
                case ArmorMaterialTypes.Leather: return SHIELD_ABSORB_LEATHER;
                case ArmorMaterialTypes.Chain:
                case ArmorMaterialTypes.Chain2: return SHIELD_ABSORB_CHAIN;
                case ArmorMaterialTypes.Iron: return SHIELD_ABSORB_IRON;
                case ArmorMaterialTypes.Steel: return SHIELD_ABSORB_STEEL_SILVER;
                case ArmorMaterialTypes.Silver:
                    silverShieldMod = SVA_SILVER_SHIELD_BONUS;
                    return SHIELD_ABSORB_STEEL_SILVER;
                case ArmorMaterialTypes.Elven: return SHIELD_ABSORB_ELVEN;
                case ArmorMaterialTypes.Dwarven: return SHIELD_ABSORB_DWARVEN;
                case ArmorMaterialTypes.Mithril:
                case ArmorMaterialTypes.Adamantium: return SHIELD_ABSORB_MITHRIL_ADAMANT;
                case ArmorMaterialTypes.Ebony: return SHIELD_ABSORB_EBONY;
                case ArmorMaterialTypes.Orcish: return SHIELD_ABSORB_ORCISH;
                case ArmorMaterialTypes.Daedric: return SHIELD_ABSORB_DAEDRIC;
                default: return 0;
            }
        }

        private static int ComputeCustomImprovedShieldBonus(DaggerfallUnityItem shield, CustomMaterialDefinition mat)
        {
            int tierBonus = SvaImprovedShieldsHelper.MapEquivalentTierToImprovedShieldBonus(mat.EquivalentTier);
            int customBonus = 0;
            if (mat.ShieldArmorRating != 0)
                customBonus = shield.IsArtifact ? mat.ShieldArmorRating / ARTIFACT_SHIELD_AR_DIVISOR : mat.ShieldArmorRating;

            return Math.Max(1, tierBonus + SVA_IMPROVED_SHIELD_OFFSET) + customBonus;
        }

        private static int MapTierToShieldAbsorption(WeaponMaterialTypes tier)
        {
            switch (tier)
            {
                case WeaponMaterialTypes.Iron: return SHIELD_ABSORB_LEATHER;
                case WeaponMaterialTypes.Steel:
                case WeaponMaterialTypes.Silver: return SHIELD_ABSORB_CHAIN;
                case WeaponMaterialTypes.Elven: return SHIELD_ABSORB_IRON;
                case WeaponMaterialTypes.Dwarven: return SHIELD_ABSORB_STEEL_SILVER;
                case WeaponMaterialTypes.Mithril:
                case WeaponMaterialTypes.Adamantium: return SHIELD_ABSORB_ELVEN;
                case WeaponMaterialTypes.Ebony: return SHIELD_ABSORB_DWARVEN;
                case WeaponMaterialTypes.Orcish: return SHIELD_ABSORB_EBONY;
                case WeaponMaterialTypes.Daedric: return SHIELD_ABSORB_DAEDRIC;
                default: return SHIELD_ABSORB_LEATHER;
            }
        }

        private static int ResolveCustomArmorTypeMod(DaggerfallUnityItem armor, CustomMaterialDefinition mat)
        {
            if (CustomMaterialCapCompat.TryResolveActiveCapArmorType(armor, out int capType))
            {
                if (capType == ModCompatKeys.CAP_TYPE_LEATHER)
                    return SVA_ARMOR_TYPE_LEATHER;
                if (capType == ModCompatKeys.CAP_TYPE_CHAIN)
                    return SVA_ARMOR_TYPE_CHAIN;
                return SVA_ARMOR_TYPE_PLATE;
            }

            // R&RI 515..526 rule: metal-backed R&RI armors count as Plate (3) unless explicitly non-metal Leather/Fur
            if (CustomMaterialRriClassifier.TryGetRriTemplate(armor, out RriTemplateSpec rriSpec))

            {
                if (rriSpec.ArmorTier == RriArmorTier.Mail)
                    return SVA_ARMOR_TYPE_PLATE;
                RriSubVariant sub = CustomMaterialRriClassifier.ResolveRriSubVariant(rriSpec, mat);
                return (sub == RriSubVariant.Leather || sub == RriSubVariant.Fur) ? SVA_ARMOR_TYPE_LEATHER : SVA_ARMOR_TYPE_PLATE;
            }

            ArmorMaterialTypes silhouette = CustomMaterialArmorSilhouetteResolver.ResolveTargetArmorMaterialType(mat);
            if (silhouette == ArmorMaterialTypes.Leather)
                return SVA_ARMOR_TYPE_LEATHER;
            if (silhouette == ArmorMaterialTypes.Chain)
                return SVA_ARMOR_TYPE_CHAIN;
            return SVA_ARMOR_TYPE_PLATE;
        }

        private static int GetBaseHitForArmorTypeMod(int armorTypeMod)
        {
            if (armorTypeMod == SVA_ARMOR_TYPE_LEATHER)
                return SVA_BASE_HIT_LEATHER;
            if (armorTypeMod == SVA_ARMOR_TYPE_CHAIN)
                return SVA_BASE_HIT_CHAIN;
            return SVA_BASE_HIT_PLATE;
        }

        /// <summary>
        /// Evaluates SVA armor absorption, <c>ArmorTypeMod</c> (<c>1..3</c>), base hit threshold,
        /// and <c>Silver</c> armor bonuses for a non-custom vanilla armor piece.
        /// </summary>
        private static void EvaluateVanillaArmorPiece(
            DaggerfallUnityItem armor,
            DaggerfallUnityItem shield,
            bool isClassTarget,
            int shieldHitPenalty,
            ref SvaArmorHitResult res,
            ref int rawArmorToHit)
        {
            int shieldAc = (shield != null && shield.IsShield) ? shield.GetShieldArmorValue() : 0;
            int matAr = armor.GetMaterialArmorValue() - shieldAc;
            res.ArmorDmgMod += matAr;

            var nativeMat = (ArmorMaterialTypes)armor.NativeMaterialValue;
            if (nativeMat == ArmorMaterialTypes.Leather)
            {
                res.ArmorTypeMod = ResolveVanillaLightOrMediumArmorType(res.ArmorDmgMod, VANILLA_LEATHER_MAX_AR, armor.dyeColor, SVA_ARMOR_TYPE_LEATHER);
                if (isClassTarget)
                    rawArmorToHit = SVA_BASE_HIT_LEATHER - shieldHitPenalty;
                return;
            }

            if (nativeMat == ArmorMaterialTypes.Chain || nativeMat == ArmorMaterialTypes.Chain2)
            {
                res.ArmorTypeMod = ResolveVanillaLightOrMediumArmorType(res.ArmorDmgMod, VANILLA_CHAIN_MAX_AR, armor.dyeColor, SVA_ARMOR_TYPE_CHAIN);
                if (isClassTarget)
                    rawArmorToHit = SVA_BASE_HIT_CHAIN - shieldHitPenalty;
                return;
            }

            res.ArmorTypeMod = SVA_ARMOR_TYPE_PLATE;
            if (isClassTarget)
                rawArmorToHit = GetBaseHitForNativeArmorMaterial(armor.NativeMaterialValue) - shieldHitPenalty;
            if (nativeMat == ArmorMaterialTypes.Silver)
                res.SilverArmorMod = SVA_SILVER_ARMOR_BONUS;
        }

        private static int ResolveVanillaLightOrMediumArmorType(int armorDmgMod, int maxArForTier, DyeColors dyeColor, int tierTypeMod)
        {
            if (armorDmgMod > maxArForTier || dyeColor != DyeColors.Chain)
                return SVA_ARMOR_TYPE_PLATE;
            return tierTypeMod;
        }

        private static int GetBaseHitForNativeArmorMaterial(int nativeMaterialValue)
        {
            if (nativeMaterialValue >= (int)ArmorMaterialTypes.Iron)
                return SVA_BASE_HIT_PLATE;
            if (nativeMaterialValue < (int)ArmorMaterialTypes.Chain)
                return SVA_BASE_HIT_LEATHER;
            return SVA_BASE_HIT_CHAIN;
        }
    }
}