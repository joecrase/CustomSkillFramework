using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop;

namespace CustomSkillFramework
{
    /// <summary>
    /// Resolves SVA-compatible armor/shield absorption, dodge weight classification (including
    /// <c>RoleplayRealism-Items</c> <c>515..526</c> rules), <c>"Silver"</c> defensive tags,
    /// and neutralized placeholder career skill baselines for <see cref="SvaAttackPipeline"/>.
    /// </summary>
    internal static class SvaDefenseAndSkillHelper
    {
        private static readonly short[] vanillaWeaponSkillIds = { 28, 29, 30, 31, 32, 33 };
        private static readonly int[] topSixSkillsBuffer = new int[6];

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
        internal static SvaArmorHitResult EvaluateArmorAndShield(DaggerfallEntity target, int struckBodyPart, PlayerEntity player)
        {
            var res = new SvaArmorHitResult();
            if (target == null || struckBodyPart < 0 || struckBodyPart >= target.ArmorValues.Length)
                return res;

            bool isClassTarget = target == player || (target as EnemyEntity)?.EntityType == EntityTypes.EnemyClass;
            int rawArmorToHit = isClassTarget
                ? target.ArmorValues[struckBodyPart]
                : target.ArmorValues[struckBodyPart] + target.IncreasedArmorValueModifier + target.DecreasedArmorValueModifier + 40;

            int shieldHitPenalty = 0;
            int shieldTierAbsorption = 0;
            DaggerfallUnityItem shield = target.ItemEquipTable.GetItem(EquipSlots.LeftHand);
            if (shield != null && shield.IsShield && ShieldProtectsBodyPart(shield, struckBodyPart))
            {
                shieldHitPenalty = 10;
                shieldTierAbsorption = ResolveShieldAbsorption(shield, out res.SilverShieldMod);
            }

            EquipSlots slot = DaggerfallUnityItem.GetEquipSlotForBodyPart((BodyParts)struckBodyPart);
            DaggerfallUnityItem armor = target.ItemEquipTable.GetItem(slot);
            if (armor == null)
            {
                rawArmorToHit = isClassTarget ? (100 - shieldHitPenalty) : (rawArmorToHit - shieldHitPenalty);
            }
            else
            {
                CustomMaterialDefinition armorMat = CustomMaterialRegistry.GetMaterialForItem(armor);
                if (armorMat != null)
                {
                    int effectiveAr = CustomMaterialRriArmorScaler.ResolveScaledArmorRating(armor, armorMat.ArmorRating);
                    res.ArmorDmgMod += effectiveAr;
                    res.ArmorTypeMod = ResolveCustomArmorTypeMod(armor, armorMat);
                    if (isClassTarget)
                        rawArmorToHit = GetBaseHitForArmorTypeMod(res.ArmorTypeMod) - shieldHitPenalty;
                    if (HasSilverTagOrTier(armorMat))
                        res.SilverArmorMod = 6;
                }
                else
                {
                    EvaluateVanillaArmorPiece(armor, shield, isClassTarget, shieldHitPenalty, ref res, ref rawArmorToHit);
                }
            }

            res.ArmorDmgMod += (target.IncreasedArmorValueModifier + target.DecreasedArmorValueModifier) * -1;
            res.ArmorDmgMod += shieldTierAbsorption;
            if (res.ArmorDmgMod > 0)
                res.ArmorDmgMod = UnityEngine.Random.Range(res.ArmorDmgMod / 2, res.ArmorDmgMod + 1);

            res.ArmorToHitDelta = rawArmorToHit - 50;
            return res;
        }

        /// <summary>Computes SVA's <c>svCalculateSkillsToHit</c> dodge reduction using un-neutralized placeholder skill baselines.</summary>
        internal static int EvaluateSkillsToHit(DaggerfallEntity target, PlayerEntity player, int armorTypeMod)
        {
            if (target == null || target.IsParalyzed)
                return 0;

            int enemySkill = Mathf.Max(1, SvaReflectionCache.EnemySkill);
            float scale = 75f / enemySkill;
            int dodgeBase = target == player
                ? GetTrueSkillValue(player, DFCareer.Skills.Dodging)
                : (int)Mathf.Clamp(scale * target.Level + 25f, 25f, 100f);

            if (target == player || (target as EnemyEntity)?.EntityType == EntityTypes.EnemyClass)
                dodgeBase = (int)(dodgeBase * GetTrueCareerSkillMultiplier(target, DFCareer.Skills.Dodging));

            int toHitDelta = -dodgeBase;
            float divisor = 4f;
            if (target.Career.ForbiddenArmors.HasFlag(DFCareer.ArmorFlags.Leather))
                divisor -= 0.25f;
            if (target.Career.ForbiddenArmors.HasFlag(DFCareer.ArmorFlags.Chain))
                divisor -= 0.75f;
            if (target.Career.ForbiddenArmors.HasFlag(DFCareer.ArmorFlags.Plate))
                divisor -= 2f;

            toHitDelta = (int)(toHitDelta / divisor);
            if (armorTypeMod >= 3)
                toHitDelta = (int)(toHitDelta * 0.5f);
            else if (armorTypeMod == 2)
                toHitDelta = (int)(toHitDelta * 0.8125f);
            else if (armorTypeMod == 1)
                toHitDelta = (int)(toHitDelta * 0.9375f);

            return toHitDelta;
        }

        /// <summary>Returns the un-neutralized skill value for <paramref name="skill"/> (never <c>0</c> for placeholder career slots).</summary>
        internal static int GetTrueSkillValue(DaggerfallEntity entity, DFCareer.Skills skill)
        {
            if (entity == null)
                return 0;
            if (entity is PlayerEntity && CharacterCreationStaging.IsPlaceholderSkill(skill))
                return PlaceholderSkillNeutralizer.GetOriginalPlaceholderBaseValue(skill);
            return entity.Skills.GetLiveSkillValue(skill);
        }

        /// <summary>Returns SVA's career tier multiplier (<c>1.3x</c>/<c>1.2x</c>/<c>1.1x</c>/<c>1.0x</c>), forcing <c>1.0x</c> for neutralized placeholder slots.</summary>
        internal static float GetTrueCareerSkillMultiplier(DaggerfallEntity entity, DFCareer.Skills skill)
        {
            if (entity == null)
                return 1f;
            if (entity is PlayerEntity && CharacterCreationStaging.IsPlaceholderSkill(skill))
                return 1f;

            DFCareer c = entity.Career;
            if (c.PrimarySkill1 == skill || c.PrimarySkill2 == skill || c.PrimarySkill3 == skill)
                return 1.3f;
            if (c.MajorSkill1 == skill || c.MajorSkill2 == skill || c.MajorSkill3 == skill)
                return 1.2f;
            if (c.MinorSkill1 == skill || c.MinorSkill2 == skill || c.MinorSkill3 == skill ||
                c.MinorSkill4 == skill || c.MinorSkill5 == skill || c.MinorSkill6 == skill)
                return 1.1f;
            return 1f;
        }

        /// <summary>
        /// Computes SVA's Combat Prowess sum across the 6 vanilla weapon skills (<c>28..33</c>) using true un-neutralized baselines.
        /// Note: Currently only sums the 6 vanilla weapon skills; if third-party mods register custom weapon skills,
        /// this helper will need to be extended to include custom weapon skill contributions.
        /// </summary>
        internal static int ComputeCombatProwessSum(PlayerEntity player)
        {
            for (int i = 0; i < vanillaWeaponSkillIds.Length; i++)
            {
                DFCareer.Skills sk = (DFCareer.Skills)vanillaWeaponSkillIds[i];
                topSixSkillsBuffer[i] = (int)(GetTrueSkillValue(player, sk) * GetTrueCareerSkillMultiplier(player, sk));
            }
            int sum = 0;
            for (int i = 0; i < topSixSkillsBuffer.Length; i++)
                sum += topSixSkillsBuffer[i];
            return sum;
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
                    silverShieldMod = 3;
                if (SvaCompatBridge.IsImprovedShieldsActive)
                {
                    int tierBonus = SvaImprovedShieldsHelper.MapEquivalentTierToImprovedShieldBonus(mat.EquivalentTier);
                    int customBonus = mat.ShieldArmorRating != 0
                        ? (shield.IsArtifact ? mat.ShieldArmorRating / 2 : mat.ShieldArmorRating)
                        : 0;
                    return Math.Max(1, tierBonus + 3) + customBonus;
                }
                if (mat.ShieldArmorRating != 0)
                    return mat.ShieldArmorRating;
                return MapTierToShieldAbsorption(mat.EquivalentTier);
            }

            switch (shield.NativeMaterialValue)
            {
                case 0: return 1;
                case 256:
                case 259: return 2;
                case 512: return 3;
                case 513: return 4;
                case 514:
                    silverShieldMod = 3;
                    return 4;
                case 515: return 5;
                case 516: return 6;
                case 517:
                case 518: return 7;
                case 519: return 8;
                case 520: return 9;
                case 521: return 10;
                default: return 0;
            }
        }
        private static int MapTierToShieldAbsorption(WeaponMaterialTypes tier)
        {
            switch (tier)
            {
                case WeaponMaterialTypes.Iron: return 1;
                case WeaponMaterialTypes.Steel:
                case WeaponMaterialTypes.Silver: return 2;
                case WeaponMaterialTypes.Elven: return 3;
                case WeaponMaterialTypes.Dwarven: return 4;
                case WeaponMaterialTypes.Mithril:
                case WeaponMaterialTypes.Adamantium: return 5;
                case WeaponMaterialTypes.Ebony: return 6;
                case WeaponMaterialTypes.Orcish: return 8;
                case WeaponMaterialTypes.Daedric: return 10;
                default: return 1;
            }
        }
        private static int ResolveCustomArmorTypeMod(DaggerfallUnityItem armor, CustomMaterialDefinition mat)
        {
            // R&RI 515..526 rule: metal-backed R&RI armors count as Plate (3) unless explicitly non-metal Leather
            if (CustomMaterialRriClassifier.TryGetRriTemplate(armor, out RriTemplateSpec rriSpec))
            {
                if (rriSpec.ArmorTier == RriArmorTier.Mail)
                    return 3;
                RriSubVariant sub = CustomMaterialRriClassifier.ResolveRriSubVariant(rriSpec, mat);
                return (sub == RriSubVariant.Leather || sub == RriSubVariant.Fur) ? 1 : 3;
            }
            ArmorMaterialTypes silhouette = CustomMaterialArmorSilhouetteResolver.ResolveTargetArmorMaterialType(mat);
            if (silhouette == ArmorMaterialTypes.Leather)
                return 1;
            if (silhouette == ArmorMaterialTypes.Chain)
                return 2;
            return 3;
        }
        private static int GetBaseHitForArmorTypeMod(int armorTypeMod)
        {
            if (armorTypeMod == 1)
                return 85;
            if (armorTypeMod == 2)
                return 70;
            return 55;
        }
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
            if (armor.NativeMaterialValue == 0)
            {
                res.ArmorTypeMod = (res.ArmorDmgMod > 3 || armor.dyeColor != DyeColors.Chain) ? 3 : 1;
                if (isClassTarget)
                    rawArmorToHit = 85 - shieldHitPenalty;
            }
            else if (armor.NativeMaterialValue == 256 || armor.NativeMaterialValue == 259)
            {
                res.ArmorTypeMod = (res.ArmorDmgMod > 6 || armor.dyeColor != DyeColors.Chain) ? 3 : 2;
                if (isClassTarget)
                    rawArmorToHit = 70 - shieldHitPenalty;
            }
            else
            {
                res.ArmorTypeMod = 3;
                if (isClassTarget)
                    rawArmorToHit = (armor.NativeMaterialValue >= 512 ? 55 : (armor.NativeMaterialValue < 256 ? 85 : 70)) - shieldHitPenalty;
                if (armor.NativeMaterialValue == 514)
                    res.SilverArmorMod = 6;
            }
        }
    }
}