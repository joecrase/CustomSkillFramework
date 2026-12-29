using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility;

namespace CustomSkillFramework
{
    /// <summary>
    /// Applies <c>SphincterVision Attacks!</c> (<c>SVA v2.9</c>) equipment durability wear to
    /// attacking weapons and defending shields/armor, scaled by CSF's
    /// <see cref="CustomMaterialDefinition.ConditionLossMultiplier"/>.
    /// </summary>
    /// <seealso cref="SvaAttackPostProcessor"/>
    internal static class SvaEquipmentWearProcessor
    {
        private const int SHIELD_WEAR_MULTIPLIER = 4;
        private const int ARMOR_WEAR_MULTIPLIER = 2;
        private const int ARCHERY_WEAR_LOSS = 1;
        private const int MELEE_WEAR_DAMAGE_DIVISOR = 10;
        private const float SHORT_BLADE_WEAR_DIVISOR = 1.5f;
        private const int MINIMUM_WEAR_ROLL_CHANCE = 20;

        /// <summary>
        /// Applies SVA equipment durability wear to the attacker's weapon and the defender's struck shield or armor.
        /// </summary>
        /// <param name="ctx">Post-hit SVA combat context.</param>
        /// <param name="damage">Post-mitigation damage dealt to the target.</param>
        /// <param name="unmodifiedDmg">Pre-backstab/pre-crit weapon damage used for attacker weapon wear.</param>
        internal static void ApplyEquipmentDurability(in SvaAttackPostProcessor.PostHitContext ctx, int damage, int unmodifiedDmg)
        {
            if (damage <= 0)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("SvaEquipmentWearProcessor.ApplyEquipmentDurability: early exit (damage <= 0).");
                return;
            }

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
            int loss = ComputeBaseConditionLoss(item, damage);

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

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SvaEquipmentWearProcessor.ApplyItemConditionLoss: item='{item.LongName}', owner='{owner.Name}', loss={loss}, remCond={item.currentCondition}/{item.maxCondition}.");

            if (item.currentCondition <= 0 && owner is PlayerEntity brokenOwner)
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: brokenOwner);
        }

        private static int ComputeBaseConditionLoss(DaggerfallUnityItem item, int damage)
        {
            int loss;
            if (item.ItemGroup == ItemGroups.Armor)
            {
                loss = item.IsShield ? (damage * SHIELD_WEAR_MULTIPLIER) : (damage * ARMOR_WEAR_MULTIPLIER);
            }
            else if (item.ItemGroup == ItemGroups.MensClothing || item.ItemGroup == ItemGroups.WomensClothing)
            {
                loss = damage;
            }
            else if (item.GetWeaponSkillIDAsShort() == (short)DFCareer.Skills.Archery)
            {
                loss = ARCHERY_WEAR_LOSS;
            }
            else
            {
                loss = damage / MELEE_WEAR_DAMAGE_DIVISOR;
                if (item.GetWeaponSkillIDAsShort() == (short)DFCareer.Skills.ShortBlade)
                    loss = (int)(loss / SHORT_BLADE_WEAR_DIVISOR);
            }

            if (loss < 1 && Dice100.SuccessRoll(MINIMUM_WEAR_ROLL_CHANCE))
                loss = 1;

            return loss;
        }
    }
}
