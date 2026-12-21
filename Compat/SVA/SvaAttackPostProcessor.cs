using System;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop;

namespace CustomSkillFramework
{
    /// <summary>
    /// Handles post-hit <c>SphincterVision Attacks!</c> (<c>SVA v2.9</c>) combat resolution:
    /// equipment durability &amp; <c>ConditionLossMultiplier</c> wear, Ring of Namira reflection,
    /// <c>MinMetalToHit</c> penetration scaling, post-mitigation armor &amp; global damage multipliers,
    /// <c>SkilledPoison</c> + custom material on-hit effects, and single VCEH event broadcasting.
    /// </summary>
    /// <seealso cref="SvaAttackPipeline"/>
    internal static class SvaAttackPostProcessor
    {
        private const int SVA_ENEMY_EXPANSION_SKELETON_ID = 266;

        internal struct PostHitContext
        {
            public DaggerfallEntity Attacker;
            public DaggerfallEntity Target;
            public PlayerEntity Player;
            public EnemyEntity EnemyAttacker;
            public DaggerfallUnityItem Weapon;
            public CustomMaterialDefinition WeaponMat;
            public short SkillId;
            public int AttackerLevelSkill;
            public int TwoHandBonus;
            public int StruckBodyPart;
            public SvaDefenseAndSkillHelper.SvaArmorHitResult ArmorHit;
            public CustomMaterialDefenseResolver.PhysicalDefenseBreakdown CustomDef;
        }

        /// <summary>Applies SVA equipment durability wear to attacker weapon and struck shield or armor.</summary>
        internal static void ApplyEquipmentDurability(in PostHitContext ctx, int damage, int unmodifiedDmg)
        {
            if (damage <= 0)
                return;

            if (ctx.Weapon != null)
                ApplyItemConditionLoss(ctx.Weapon, ctx.Attacker, unmodifiedDmg, ctx.Weapon);

            DaggerfallUnityItem shield = ctx.Target.ItemEquipTable.GetItem(EquipSlots.LeftHand);
            if (shield != null && SvaDefenseAndSkillHelper.ShieldProtectsBodyPart(shield, ctx.StruckBodyPart))
            {
                ApplyItemConditionLoss(shield, ctx.Target, damage, ctx.Weapon);
                return;
            }

            EquipSlots slot = DaggerfallUnityItem.GetEquipSlotForBodyPart((BodyParts)ctx.StruckBodyPart);
            DaggerfallUnityItem struckArmor = ctx.Target.ItemEquipTable.GetItem(slot);
            if (struckArmor != null)
                ApplyItemConditionLoss(struckArmor, ctx.Target, damage, ctx.Weapon);
        }

        private static void ApplyItemConditionLoss(
            DaggerfallUnityItem item,
            DaggerfallEntity owner,
            int damage,
            DaggerfallUnityItem attackingWeapon)
        {
            int loss;
            if (item.ItemGroup == ItemGroups.Armor)
                loss = item.IsShield ? (damage * 4) : (damage * 2);
            else if (item.ItemGroup == ItemGroups.MensClothing || item.ItemGroup == ItemGroups.WomensClothing)
                loss = damage;
            else if (item.GetWeaponSkillIDAsShort() == (short)DFCareer.Skills.Archery)
                loss = 1;
            else
            {
                loss = damage / 10;
                if (item.GetWeaponSkillIDAsShort() == (short)DFCareer.Skills.ShortBlade)
                    loss = (int)(loss / 1.5f);
            }

            if (loss < 1 && Dice100.SuccessRoll(20))
                loss = 1;

            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (mat != null)
            {
                float mult = CustomMaterialMultiplierResolver.ResolvePhysicalConditionLossMultiplier(item, mat, attackingWeapon);
                loss = Mathf.RoundToInt(loss * mult);
            }

            if (loss <= 0)
                return;

            if (item.IsEnchanted && owner is PlayerEntity playerOwner)
                item.LowerCondition(loss, owner, playerOwner.Items);
            else
                item.LowerCondition(loss, owner);

            if (item.currentCondition <= 0 && owner is PlayerEntity brokenOwner)
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: brokenOwner);
        }

        /// <summary>Evaluates <see cref="CustomMaterialDefinition.CanHitTargets"/> and SVA's <c>MinMetalToHit</c> damage penalty.</summary>
        internal static int ApplyMinMetalToHitPenalty(
            in PostHitContext ctx,
            int damage,
            out bool materialBlocked,
            out bool tierBypassedByMaterial)
        {
            materialBlocked = false;
            tierBypassedByMaterial = false;
            if (ctx.Weapon == null || damage <= 0)
                return damage;

            int weaponTier = ctx.WeaponMat != null ? (int)ctx.WeaponMat.EquivalentTier : ctx.Weapon.NativeMaterialValue;
            int requiredTier = (int)ctx.Target.MinMetalToHit;
            if (ctx.WeaponMat != null)
            {
                if (!CustomMaterialTargetResolver.CanMaterialHitTarget(ctx.WeaponMat, ctx.Target))
                {
                    materialBlocked = true;
                    if (ctx.Attacker == ctx.Player && DaggerfallUI.Instance != null)
                        DaggerfallUI.Instance.PopupMessage(TextManager.Instance.GetLocalizedText(ModCompatKeys.SVA_LOCALIZED_MATERIAL_INEFFECTIVE));
                    return 0;
                }
                if (requiredTier > weaponTier)
                {
                    tierBypassedByMaterial = true;
                    return damage;
                }
            }

            if (damage <= 1)
                return damage;

            if (requiredTier > weaponTier)
            {
                if (ctx.Attacker == ctx.Player && DaggerfallUI.Instance != null)
                    DaggerfallUI.Instance.PopupMessage(TextManager.Instance.GetLocalizedText(ModCompatKeys.SVA_LOCALIZED_MATERIAL_INEFFECTIVE));
                damage = Mathf.Max(0, damage / 2 - (requiredTier - weaponTier) * 3);
            }
            return damage;
        }

        /// <summary>Applies SVA armor absorption, CSF physical/weapon-type DR, global damage multipliers, and <c>AlwaysHit</c> floor.</summary>
        internal static int ApplyPostMitigationArmorAndScaling(in PostHitContext ctx, int damage, bool materialBlocked)
        {
            if (damage > 0)
            {
                int armorMit = ctx.ArmorHit.ArmorDmgMod;
                if (ctx.SkillId == (short)DFCareer.Skills.BluntWeapon)
                    armorMit /= 4;
                armorMit += Mathf.Clamp(ctx.Target.Stats.LiveEndurance / 10 - 5, -5, 5);
                armorMit += ctx.CustomDef.TotalDamageReduction;
                damage -= armorMit;
                damage *= 1 - ctx.ArmorHit.ArmorTypeMod / 10;

                float wepTypeMult = CustomMaterialMultiplierResolver.ComputeDefenderWeaponTypeDamageMultiplier(
                    ctx.Target, ctx.StruckBodyPart, ctx.Weapon);
                if (!Mathf.Approximately(wepTypeMult, 1.0f))
                    damage = Mathf.RoundToInt(damage * wepTypeMult);

                if (damage < 0)
                {
                    damage = 1;
                }
                else
                {
                    float globalMult = ctx.Attacker == ctx.Player ? SvaReflectionCache.PlayerDamage : SvaReflectionCache.EnemyDamage;
                    damage = (int)(damage * globalMult);
                }
            }

            if (SvaReflectionCache.AlwaysHit && !materialBlocked && damage < 1)
                damage = 1;
            return damage;
        }

        /// <summary>Evaluates SVA <c>SkilledPoison</c> blade poison and CSF innate material on-hit poison/spell effects.</summary>
        internal static void EvaluateSvaAndMaterialPoison(in PostHitContext ctx)
        {
            if (ctx.WeaponMat != null && !ctx.WeaponMat.AllowPoison && ctx.Weapon.poisonType != Poisons.None)
                ctx.Weapon.poisonType = Poisons.None;

            if (ctx.Weapon.poisonType != Poisons.None)
            {
                if (SvaReflectionCache.SkilledPoison)
                {
                    if (RollSkilledPoisonSuccess(in ctx))
                    {
                        InflictPoisonViaSvaOrVanilla(ctx.Attacker, ctx.Target, ctx.Weapon.poisonType, false);
                        ctx.Weapon.poisonType = Poisons.None;
                        if (ctx.Attacker == ctx.Player && DaggerfallUI.Instance != null)
                            DaggerfallUI.Instance.PopupMessage(ModCompatKeys.SVA_POPUP_POISON_STRIKE);
                    }
                    else if (Dice100.SuccessRoll(25))
                    {
                        ctx.Weapon.poisonType = Poisons.None;
                        if (ctx.Attacker == ctx.Player && DaggerfallUI.Instance != null)
                            DaggerfallUI.Instance.PopupMessage(ModCompatKeys.SVA_POPUP_POISON_EXPIRED);
                    }
                }
                else
                {
                    InflictPoisonViaSvaOrVanilla(ctx.Attacker, ctx.Target, ctx.Weapon.poisonType, false);
                    ctx.Weapon.poisonType = Poisons.None;
                    if (ctx.Attacker == ctx.Player && DaggerfallUI.Instance != null)
                        DaggerfallUI.Instance.PopupMessage(ModCompatKeys.SVA_POPUP_POISON_STRIKE);
                }
            }

            if (ctx.WeaponMat != null)
                CustomMaterialHitEffects.HandleCustomMaterialWeaponHitEffects(ctx.Attacker, ctx.Target, ctx.WeaponMat);
        }

        private static bool RollSkilledPoisonSuccess(in PostHitContext ctx)
        {
            int bsSkill = ctx.Attacker == ctx.Player
            ? SvaDefenseAndSkillHelper.GetTrueSkillValue(ctx.Player, DFCareer.Skills.Backstabbing)
            : ctx.AttackerLevelSkill;
            bool isClass = ctx.Attacker == ctx.Player || ctx.EnemyAttacker?.EntityType == EntityTypes.EnemyClass;
            if (isClass)
                bsSkill = (int)(bsSkill * SvaDefenseAndSkillHelper.GetTrueCareerSkillMultiplier(ctx.Attacker, DFCareer.Skills.Backstabbing));
            int chance = 20 + bsSkill / 4;
            if (isClass)
                chance += SvaAttackHitEvaluator.CountForbiddenShieldBonus(ctx.Attacker);
            if (ctx.SkillId == (short)DFCareer.Skills.ShortBlade)
                chance *= 2;
            chance += ctx.Attacker.Stats.LiveAgility / 10 - 5 + ctx.Attacker.Stats.LiveLuck / 10 - 5;
            if ((ctx.TwoHandBonus > 0 && ctx.SkillId != (short)DFCareer.Skills.Archery) ||
            ctx.SkillId == (short)DFCareer.Skills.BluntWeapon)
            {
                chance /= 2;
            }
            if (Dice100.SuccessRoll(chance))
            {
                if (ctx.Attacker == ctx.Player && Dice100.SuccessRoll(50))
                    ctx.Player.TallySkill(DFCareer.Skills.Backstabbing, 1);
                return true;
            }
            return false;
        }
        /// Triggers Ring of Namira melee damage reflection when equipped on the player defender.
        internal static void ApplyRingOfNamiraIfEquipped(in PostHitContext ctx, int damage)
        {
            if (ctx.Target != ctx.Player || ctx.EnemyAttacker?.EntityBehaviour == null)
                return;
            DaggerfallUnityItem[] equip = ctx.Target.ItemEquipTable.EquipTable;
            if (equip == null || equip.Length < 6)
                return;
            bool hasNamira = SvaReflectionCache.IsRingOfNamiraDelegate != null
            ? (SvaReflectionCache.IsRingOfNamiraDelegate(equip[4]) || SvaReflectionCache.IsRingOfNamiraDelegate(equip[5]))
            : ((equip[4]?.ContainsEnchantment(EnchantmentTypes.SpecialArtifactEffect, 7) ?? false) ||
            (equip[5]?.ContainsEnchantment(EnchantmentTypes.SpecialArtifactEffect, 7) ?? false));
            if (hasNamira)
            {
                GameManager.Instance?.EntityEffectBroker?.GetEffectTemplate(RingOfNamiraEffect.EffectKey)
                ?.EnchantmentPayloadCallback(EnchantmentPayloadFlags.None, null, null, ctx.EnemyAttacker.EntityBehaviour, null, damage);
            }
        }
        /// Broadcasts a single OnAttackDamageCalculated event through test subscribers or SVA's event hook.
        internal static void BroadcastSingleVcehEvent(in PostHitContext ctx, int damage)
        {
            if (CustomCombatEventHandlerCompat.HasTestSubscribersForSelfTest)
            {
                CustomCombatEventHandlerCompat.NotifyAttackDamageCalculated(ctx.Attacker, ctx.Target, ctx.Weapon, ctx.StruckBodyPart, damage);
                return;
            }
            if (CustomCombatEventHandlerCompat.IsTestSuiteIsolated)
                return;
            SvaReflectionCache.InvokeSvaAttackDamageCalculated(ctx.Attacker, ctx.Target, ctx.Weapon, ctx.StruckBodyPart, damage);
        }
        private static void InflictPoisonViaSvaOrVanilla(DaggerfallEntity attacker, DaggerfallEntity target, Poisons poison, bool bypass)
        {
            if (SvaReflectionCache.InflictPoisonDelegate != null)
                SvaReflectionCache.InflictPoisonDelegate(attacker, target, poison, bypass);
            else
                FormulaHelper.InflictPoison(attacker, target, poison, bypass);
        }
        internal static bool IsEnemyExpansionSkeleton(int mobileId)
        {
            return SvaReflectionCache.EnemyExpansion && mobileId == SVA_ENEMY_EXPANSION_SKELETON_ID;
        }
    }
}