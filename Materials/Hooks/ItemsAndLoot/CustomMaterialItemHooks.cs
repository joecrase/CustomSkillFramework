using System;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Formula override hooks for item enchantment capacity (<c>GetItemEnchantmentPower</c>) and
    /// physical combat condition wear (<c>ApplyConditionDamageThroughPhysicalHit</c>), while
    /// forwarding blacksmith repair queue and cost queries to <see cref="CustomMaterialRepairHook"/>.
    /// </summary>
    /// <seealso cref="CustomMaterialRepairHook"/>
    /// <seealso cref="CustomMaterialFormulaHooks"/>
    internal static class CustomMaterialItemHooks
    {
        /// <summary>Gets or sets the previously registered <c>GetItemEnchantmentPower</c> formula delegate.</summary>
        internal static Func<DaggerfallUnityItem, int> prevGetItemEnchantmentPower { get; set; }

        /// <summary>Gets or sets the active attacking weapon during a physical strike so armor condition loss can match weapon type/tags.</summary>
        internal static DaggerfallUnityItem ActivePhysicalAttackWeapon { get; set; }

        /// <summary>Gets or sets the previously registered <c>ApplyConditionDamageThroughPhysicalHit</c> formula delegate.</summary>
        internal static Func<DaggerfallUnityItem, DaggerfallEntity, int, bool> prevApplyConditionDamage { get; set; }

        /// <summary>Gets or sets the previously registered <c>DamageEquipment</c> formula delegate.</summary>
        internal static Func<DaggerfallEntity, DaggerfallEntity, int, DaggerfallUnityItem, int, bool> prevDamageEquipment { get; set; }

        /// <summary>Gets or sets the previously registered <c>CalculateItemRepairCost</c> formula delegate.</summary>
        internal static Func<int, int, int, int, IGuild, int> prevCalculateItemRepairCost
        {
            get => CustomMaterialRepairHook.prevCalculateItemRepairCost;
            set => CustomMaterialRepairHook.prevCalculateItemRepairCost = value;
        }

        /// <summary>
        /// Initializes repair window hover tracking via <see cref="CustomMaterialRepairHook"/>.
        /// </summary>
        public static void InitializeRepairWindowTracker()
        {
            CustomMaterialRepairHook.InitializeRepairWindowTracker();
        }

        /// <summary>
        /// Ejects unrepairable custom-material items from the active repair queue.
        /// </summary>
        internal static void RejectUnrepairableItemsInRepairQueue()
        {
            CustomMaterialRepairHook.RejectUnrepairableItemsInRepairQueue();
        }

        /// <summary>
        /// Formula override entry point for <c>GetItemEnchantmentPower</c>, scaling base template
        /// enchantment points by <see cref="CustomMaterialDefinition.WeaponEnchantmentMultiplier"/> or
        /// <see cref="CustomMaterialDefinition.EffectiveArmorEnchantmentMultiplier"/>.
        /// </summary>
        internal static int OnGetItemEnchantmentPower(DaggerfallUnityItem item)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item), "GetItemEnchantmentPower: item is null");

            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (mat == null)
            {
                if (prevGetItemEnchantmentPower != null)
                    return prevGetItemEnchantmentPower(item);

                float vanillaMult = 0f;
                if (item.ItemGroup == ItemGroups.Weapons)
                    vanillaMult = FormulaHelper.GetWeaponEnchantmentMultiplier((WeaponMaterialTypes)item.NativeMaterialValue);
                else if (item.ItemGroup == ItemGroups.Armor)
                    vanillaMult = FormulaHelper.GetArmorEnchantmentMultiplier((ArmorMaterialTypes)item.NativeMaterialValue);

                int vanillaBase = item.ItemTemplate.enchantmentPoints;
                return vanillaBase + Mathf.FloorToInt(vanillaBase * vanillaMult);
            }

            if (!mat.CanBeEnchanted)
                return 0;

            float mult = item.ItemGroup == ItemGroups.Armor
                ? mat.EffectiveArmorEnchantmentMultiplier
                : mat.WeaponEnchantmentMultiplier;

            int basePower = item.ItemTemplate.enchantmentPoints;
            return Mathf.Max(0, basePower + Mathf.FloorToInt(basePower * mult));
        }

        /// <summary>
        /// Formula override entry point for <c>ApplyConditionDamageThroughPhysicalHit</c>, scaling
        /// physical wear by <see cref="CustomMaterialDefinition.ConditionLossMultiplier"/>.
        /// </summary>
        internal static bool OnApplyConditionDamageThroughPhysicalHit(DaggerfallUnityItem item, DaggerfallEntity owner, int damage)
        {
            if (item == null)
                return false;

            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (mat == null)
            {
                if (prevApplyConditionDamage != null)
                    return prevApplyConditionDamage(item, owner, damage);
                return false; // Let vanilla execute
            }

            int baseAmount = (10 * damage + 50) / 100;
            if ((baseAmount == 0) && UnityEngine.Random.Range(1, 101) <= 20)
                baseAmount = 1;

            float combinedWearMult = CustomMaterialMultiplierResolver.ResolvePhysicalConditionLossMultiplier(
                item, mat, ActivePhysicalAttackWeapon);
            int scaledAmount = Mathf.RoundToInt(baseAmount * combinedWearMult);
            if (scaledAmount <= 0)
                return true; // Handled (0 condition loss)

            if (item.IsEnchanted && owner is PlayerEntity playerOwner)
                item.LowerCondition(scaledAmount, owner, playerOwner.Items);
            else
                item.LowerCondition(scaledAmount, owner);

            if (item.currentCondition <= 0 && owner is PlayerEntity brokenOwner)
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: brokenOwner);

            return true;
        }

        /// <summary>
        /// Formula override entry point for <c>DamageEquipment</c>, guarding null weapons against
        /// PCAO's unguarded <c>EqualizeMaterialConditions</c> lookup while preserving PCAO wear
        /// and <see cref="CustomMaterialDefinition.ConditionLossMultiplier"/>.
        /// </summary>
        internal static bool OnDamageEquipment(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            int damage,
            DaggerfallUnityItem weapon,
            int struckBodyPart)
        {
            if (attacker == null || target == null || damage <= 0)
                return false;

            if (PcaoCompatBridge.IsEquipmentDamageEnhancedActive)
            {
                PcaoDefenseAndArmorHelper.ApplyEquipmentWear(attacker, target, damage, weapon, struckBodyPart, shieldBlocked: false);
                return true;
            }

            if (prevDamageEquipment != null)
                return prevDamageEquipment(attacker, target, damage, weapon, struckBodyPart);

            if (weapon != null)
                FormulaHelper.ApplyConditionDamageThroughPhysicalHit(weapon, attacker, damage);

            DaggerfallUnityItem shield = target.ItemEquipTable?.GetItem(EquipSlots.LeftHand);
            bool shieldTakesDamage = false;
            if (shield != null && shield.IsShield)
            {
                BodyParts[] protectedBodyParts = SvaImprovedShieldsHelper.ResolveEffectiveShieldBodyParts(shield);
                for (int i = 0; i < protectedBodyParts.Length; i++)
                {
                    if (protectedBodyParts[i] == (BodyParts)struckBodyPart)
                    {
                        shieldTakesDamage = true;
                        break;
                    }
                }
            }

            if (shieldTakesDamage)
            {
                FormulaHelper.ApplyConditionDamageThroughPhysicalHit(shield, target, damage);
            }
            else
            {
                DaggerfallUnityItem struckArmor = target.ItemEquipTable?.GetItem(DaggerfallUnityItem.GetEquipSlotForBodyPart((BodyParts)struckBodyPart));
                if (struckArmor != null)
                    FormulaHelper.ApplyConditionDamageThroughPhysicalHit(struckArmor, target, damage);
            }

            return true;
        }

        /// <summary>
        /// Formula override entry point for <c>CalculateItemRepairCost</c>.
        /// </summary>
        internal static int OnCalculateItemRepairCost(int baseItemValue, int shopQuality, int condition, int max, IGuild guild)
        {
            return CustomMaterialRepairHook.OnCalculateItemRepairCost(baseItemValue, shopQuality, condition, max, guild);
        }

        /// <summary>
        /// Returns the effective repair gold cost for <paramref name="item"/>.
        /// </summary>
        public static int GetEffectiveRepairCost(DaggerfallUnityItem item, int shopQuality, IGuild guild = null)
        {
            return CustomMaterialRepairHook.GetEffectiveRepairCost(item, shopQuality, guild);
        }
    }
}
