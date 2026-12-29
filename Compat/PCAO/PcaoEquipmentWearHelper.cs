using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility;

namespace CustomSkillFramework
{
    /// <summary>
    /// Executes PCAO's <c>DamageEquipment</c> weapon, armor, and shield condition degradation
    /// scaled by CSF's <see cref="CustomMaterialDefinition.ConditionLossMultiplier"/> and
    /// <see cref="CustomMaterialDefinition.ConditionLossMultiplierVsElement"/>.
    /// </summary>
    /// <seealso cref="PcaoDefenseAndArmorHelper"/>
    /// <seealso cref="PcaoArmorTierTable"/>
    internal static class PcaoEquipmentWearHelper
    {
        // PCAO weapon & armor durability wear constants
        private const int WEAPON_VS_ARMOR_HARDNESS_OFFSET = 2;
        private const int FALLBACK_ARMOR_WEAR_DIVISOR = 2;
        private const float UNARMED_SHIELD_HARDNESS_FACTOR = 0.4f;
        private const float UNARMED_ARMOR_HARDNESS_FACTOR = 0.2f;
        private const int UNARMED_STRENGTH_DIVISOR = 5;

        // ShortBlade (Dagger/Tanto) vs standard melee self-wear formula constants
        private const float DAGGER_TANTO_HARDNESS_FACTOR = 0.9f;
        private const float SHORT_BLADE_OTHER_HARDNESS_FACTOR = 0.3f;
        private const float STANDARD_MELEE_HARDNESS_FACTOR = 0.2f;
        private const int SHORT_BLADE_STRENGTH_DIVISOR = 30;
        private const int STANDARD_MELEE_STRENGTH_DIVISOR = 10;
        private const int WEAR_SCALE_NUMERATOR = 10;
        private const int WEAR_SCALE_DENOMINATOR = 50;
        private const int MINIMUM_WEAR_ROLL_CHANCE = 40;

        // Bow wear tiers indexed by EqualizeConditionTier (1 = low tier, 2 = mid tier, 3+ = high tier)
        private const int BOW_LOW_EQ_TIER = 1;
        private const int BOW_MID_EQ_TIER = 2;
        private const int LONG_BOW_WEAR_LOW = 1;
        private const int LONG_BOW_WEAR_MID = 2;
        private const int LONG_BOW_WEAR_HIGH = 3;
        private const int SHORT_BOW_WEAR_LOW = 1;
        private const int SHORT_BOW_WEAR_HIGH = 2;

        // Armor vs. shield condition-loss multipliers
        private const int ARMED_ARMOR_WEAR_MULTIPLIER = 2;
        private const int UNARMED_SHIELD_WEAR_DIVISOR = 2;

        /// <summary>
        /// Applies PCAO durability wear to <paramref name="weapon"/> (if armed) and to the struck
        /// shield or body armor piece on <paramref name="target"/>.
        /// </summary>
        /// <param name="attacker">Attacking entity.</param>
        /// <param name="target">Defending entity.</param>
        /// <param name="damage">Post-pre-armor damage dealt by the strike.</param>
        /// <param name="weapon">Attacking weapon, or <see langword="null"/> for unarmed/monster attacks.</param>
        /// <param name="struckBodyPart">Struck <see cref="BodyParts"/> integer index.</param>
        /// <param name="shieldBlocked">Whether the defender's shield intercepted the blow.</param>
        internal static void ApplyEquipmentWear(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            int damage,
            DaggerfallUnityItem weapon,
            int struckBodyPart,
            bool shieldBlocked)
        {
            if (damage <= 0 || attacker == null || target == null)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("PcaoEquipmentWearHelper.ApplyEquipmentWear: early exit (damage <= 0 or null entity).");
                return;
            }

            DaggerfallUnityItem defItem = shieldBlocked
                ? target.ItemEquipTable?.GetItem(EquipSlots.LeftHand)
                : target.ItemEquipTable?.GetItem(DaggerfallUnityItem.GetEquipSlotForBodyPart((BodyParts)struckBodyPart));

            if (weapon != null)
            {
                ApplyArmedWeaponAndDefenderWear(attacker, target, damage, weapon, defItem, shieldBlocked);
            }
            else if (defItem != null)
            {
                ApplyUnarmedDefenderWear(attacker, target, damage, defItem, shieldBlocked);
            }
        }

        /// <summary>
        /// Degrades both the attacker's weapon and the defender's struck shield/armor when armed.
        /// </summary>
        private static void ApplyArmedWeaponAndDefenderWear(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            int damage,
            DaggerfallUnityItem weapon,
            DaggerfallUnityItem defItem,
            bool shieldBlocked)
        {
            int atkStr = attacker.Stats.LiveStrength;
            short skillId = weapon.GetWeaponSkillIDAsShort();
            bool bluntWep = skillId == (short)DFCareer.Skills.BluntWeapon;
            bool missileWep = skillId == (short)DFCareer.Skills.Archery;
            int wepWeight = bluntWep ? (int)Mathf.Ceil(weapon.EffectiveUnitWeightInKg()) : 1;

            int wepMatMod = ResolveWeaponMaterialMod(weapon);
            int wepEq = PcaoArmorTierTable.ResolveEqualizeConditionTier(weapon);
            int wepDmg = ComputeWeaponSelfWearDamage(weapon, damage, atkStr, wepEq, missileWep);
            ApplyLossAndWarnIfPlayer(weapon, attacker, wepDmg, weapon, isArmor: false);

            if (defItem == null)
                return;

            int scaled = damage * PcaoArmorTierTable.ResolveEqualizeConditionTier(defItem);
            int matDiff = PcaoArmorTierTable.ResolveArmorHardnessMod(defItem) - (wepMatMod + WEAPON_VS_ARMOR_HARDNESS_OFFSET);
            int defWear = PcaoReflectionCache.MatDiffDamageCalcDelegate != null
                ? PcaoReflectionCache.MatDiffDamageCalcDelegate(defItem, matDiff, atkStr, scaled, bluntWep, wepWeight, shieldBlocked)
                : Mathf.Max(1, scaled / FALLBACK_ARMOR_WEAR_DIVISOR);

            ApplyLossAndWarnIfPlayer(defItem, target, defWear, weapon, isArmor: true);
        }

        /// <summary>
        /// Degrades the defender's struck shield/armor when struck by an unarmed or monster attack.
        /// </summary>
        private static void ApplyUnarmedDefenderWear(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            int damage,
            DaggerfallUnityItem defItem,
            bool shieldBlocked)
        {
            int atkStr = attacker.Stats.LiveStrength;
            int scaled = damage * PcaoArmorTierTable.ResolveEqualizeConditionTier(defItem);
            float hardnessFactor = shieldBlocked ? UNARMED_SHIELD_HARDNESS_FACTOR : UNARMED_ARMOR_HARDNESS_FACTOR;
            float div = PcaoArmorTierTable.ResolveArmorHardnessMod(defItem) * hardnessFactor + 1f;
            int defWear = (int)Mathf.Ceil((scaled + atkStr / UNARMED_STRENGTH_DIVISOR) / div);

            ApplyLossAndWarnIfPlayer(defItem, target, defWear, null, isArmor: true);
        }

        private static void ApplyLossAndWarnIfPlayer(
            DaggerfallUnityItem item,
            DaggerfallEntity owner,
            int baseAmount,
            DaggerfallUnityItem attackingWeapon,
            bool isArmor)
        {
            int startPct = item.ConditionPercentage;
            ApplyConditionLoss(item, owner, baseAmount, attackingWeapon, isArmor);
            if (owner == GameManager.Instance?.PlayerEntity)
                PcaoReflectionCache.WarnPlayerEquipCondDelegate?.Invoke(item, startPct);
        }

        /// <summary>
        /// Computes self-wear points for <paramref name="weapon"/> based on weapon skill category
        /// (Short Blade, Archery bow tier, or standard melee) and material hardness.
        /// </summary>
        private static int ComputeWeaponSelfWearDamage(
            DaggerfallUnityItem weapon,
            int damage,
            int atkStr,
            int wepEq,
            bool missileWep)
        {
            int scaled = damage * wepEq;
            short skillId = weapon.GetWeaponSkillIDAsShort();
            if (skillId == (short)DFCareer.Skills.ShortBlade)
            {
                bool isDaggerOrTanto = weapon.TemplateIndex == (int)Weapons.Dagger || weapon.TemplateIndex == (int)Weapons.Tanto;
                float mult = isDaggerOrTanto ? DAGGER_TANTO_HARDNESS_FACTOR : SHORT_BLADE_OTHER_HARDNESS_FACTOR;
                scaled = (int)Mathf.Ceil((scaled + atkStr / SHORT_BLADE_STRENGTH_DIVISOR) / (wepEq * mult + 1f));
            }
            else if (skillId != (short)DFCareer.Skills.Archery)
            {
                scaled = (int)Mathf.Ceil((scaled + atkStr / STANDARD_MELEE_STRENGTH_DIVISOR) / (wepEq * STANDARD_MELEE_HARDNESS_FACTOR + 1f));
            }

            int amount = WEAR_SCALE_NUMERATOR * scaled / WEAR_SCALE_DENOMINATOR;
            if (amount == 0 && Dice100.SuccessRoll(MINIMUM_WEAR_ROLL_CHANCE))
                amount = 1;

            if (missileWep)
                amount = ComputeBowSelfWearAmount(weapon.TemplateIndex, wepEq, amount);

            return amount;
        }

        /// <summary>
        /// Computes PCAO's fixed wear-per-shot amount for <see cref="Weapons.Long_Bow"/> and
        /// <see cref="Weapons.Short_Bow"/> based on material hardness tier.
        /// </summary>
        private static int ComputeBowSelfWearAmount(int templateIndex, int wepEq, int fallbackAmount)
        {
            if (templateIndex == (int)Weapons.Long_Bow)
            {
                if (wepEq == BOW_LOW_EQ_TIER) return LONG_BOW_WEAR_LOW;
                if (wepEq == BOW_MID_EQ_TIER) return LONG_BOW_WEAR_MID;
                return LONG_BOW_WEAR_HIGH;
            }
            if (templateIndex == (int)Weapons.Short_Bow)
                return wepEq == BOW_LOW_EQ_TIER ? SHORT_BOW_WEAR_LOW : SHORT_BOW_WEAR_HIGH;
            return fallbackAmount;
        }
        /// <summary>
        /// Applies armor/shield wear multipliers and CSF's <see cref="CustomMaterialDefinition.ConditionLossMultiplier"/>
        /// before calling <see cref="DaggerfallUnityItem.LowerCondition(int, DaggerfallEntity)"/>.
        /// </summary>
        private static void ApplyConditionLoss(
        DaggerfallUnityItem item,
        DaggerfallEntity owner,
        int baseAmount,
        DaggerfallUnityItem attackingWeapon,
        bool isArmor)
        {
            if (item == null || owner == null)
                return;
            int amount = isArmor
            ? ComputeArmorOrShieldWearAmount(item.IsShield, baseAmount, attackingWeapon != null)
            : baseAmount;
            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (mat != null)
            {
                float mult = CustomMaterialMultiplierResolver.ResolvePhysicalConditionLossMultiplier(item, mat, attackingWeapon);
                amount = mult <= 0f ? 0 : Mathf.Max(0, (int)Mathf.Round(amount * mult));
            }
            if (amount <= 0)
                return;
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            bool fadeEnchanted = PcaoReflectionCache.FadingEnchantedItemsModule && owner == player && item.IsEnchanted;
            if (fadeEnchanted)
                item.LowerCondition(amount, owner, player.Items);
            else
                item.LowerCondition(amount, owner);
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"PcaoEquipmentWearHelper.ApplyConditionLoss: item='{item.LongName}', owner='{owner.Name}', loss={amount}, remCond={item.currentCondition}/{item.maxCondition}.");
            if (item.currentCondition <= 0 && owner == player && mat != null)
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(player);
        }
        private static int ComputeArmorOrShieldWearAmount(bool isShield, int baseAmount, bool isArmedAttack)
        {
            if (isArmedAttack)
                return isShield ? baseAmount : baseAmount * ARMED_ARMOR_WEAR_MULTIPLIER;
            return isShield ? baseAmount / UNARMED_SHIELD_WEAR_DIVISOR : baseAmount;
        }
        private static int ResolveWeaponMaterialMod(DaggerfallUnityItem weapon)
        {
            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(weapon);
            return mat != null ? mat.DamageModifier : weapon.GetWeaponMaterialModifier();
        }
    }
}
