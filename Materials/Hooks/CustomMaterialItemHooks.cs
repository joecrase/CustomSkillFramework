using System;
using System.Reflection;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    internal static class CustomMaterialItemHooks
    {
        private static readonly PropertyInfo tradeWindowModeProp =
            typeof(DaggerfallTradeWindow).GetProperty("WindowMode", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly PropertyInfo tradeUsingWagonProp =
            typeof(DaggerfallTradeWindow).GetProperty("UsingWagon", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static bool repairWindowHooked = false;
        private static DaggerfallUnityItem lastHoveredRepairItem = null;

        internal static Func<DaggerfallUnityItem, int> prevGetItemEnchantmentPower;
        internal static Func<DaggerfallUnityItem, DaggerfallEntity, int, bool> prevApplyConditionDamage;
        internal static Func<int, int, int, int, IGuild, int> prevCalculateItemRepairCost;

        public static void InitializeRepairWindowTracker()
        {
            if (repairWindowHooked)
                return;

            WindowRouter.OnWindowPushed<DaggerfallTradeWindow>(AttachTradeRepairHoverTracker);
            WindowRouter.OnWindowPushed<DaggerfallInventoryWindow>(AttachInventoryRepairHoverTracker);
            repairWindowHooked = true;
        }

        private static void AttachTradeRepairHoverTracker(DaggerfallTradeWindow tradeWin)
        {
            if (tradeWin == null)
                return;

            lastHoveredRepairItem = null;
            tradeWin.OnItemHover -= OnRepairItemHover;
            tradeWin.OnItemHover += OnRepairItemHover;
        }

        internal static void RejectUnrepairableItemsInRepairQueue()
        {
            DaggerfallTradeWindow activeTrade = DaggerfallUI.UIManager?.TopWindow as DaggerfallTradeWindow;
            if (activeTrade == null)
                return;

            if (tradeWindowModeProp == null ||
                !(tradeWindowModeProp.GetValue(activeTrade) is DaggerfallTradeWindow.WindowModes mode) ||
                mode != DaggerfallTradeWindow.WindowModes.Repair)
                return;

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player?.OtherItems == null || player.OtherItems.Count == 0)
                return;

            bool usingWagon = tradeUsingWagonProp != null &&
                              tradeUsingWagonProp.GetValue(activeTrade) is bool uw &&
                              uw;
            ItemCollection returnTarget = usingWagon ? player.WagonItems : player.Items;

            bool removedAny = false;
            string popupMsg = null;

            for (int i = player.OtherItems.Count - 1; i >= 0; i--)
            {
                DaggerfallUnityItem item = player.OtherItems.GetItem(i);
                if (item == null)
                    continue;

                CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
                if (mat != null && !mat.CanBeRepaired)
                {
                    returnTarget?.Transfer(item, player.OtherItems);
                    removedAny = true;
                    popupMsg = mat.GetEffectiveUnrepairableMessage();
                }
            }

            if (removedAny)
            {
                if (!string.IsNullOrEmpty(popupMsg) && DaggerfallUI.Instance != null)
                    DaggerfallUI.Instance.PopupMessage(popupMsg);

                activeTrade.Refresh(false);
            }
        }

        private static void AttachInventoryRepairHoverTracker(DaggerfallInventoryWindow invWin)
        {
            if (invWin == null)
                return;

            invWin.OnItemHover -= OnRepairItemHover;
            invWin.OnItemHover += OnRepairItemHover;
        }

        private static void OnRepairItemHover(DaggerfallUnityItem item, DaggerfallInventoryWindow.ItemHoverLocation loc)
        {
            if (item != null)
                lastHoveredRepairItem = item;

            RejectUnrepairableItemsInRepairQueue();
        }

        internal static int OnGetItemEnchantmentPower(DaggerfallUnityItem item)
        {
            if (item == null)
                throw new Exception("GetItemEnchantmentPower: item is null");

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

            int scaledAmount = Mathf.RoundToInt(baseAmount * mat.ConditionLossMultiplier);
            if (scaledAmount <= 0)
                return true; // Handled (0 condition loss)

            if (item.IsEnchanted && owner is PlayerEntity playerOwner)
                item.LowerCondition(scaledAmount, owner, playerOwner.Items);
            else
                item.LowerCondition(scaledAmount, owner);

            return true;
        }

        internal static int OnCalculateItemRepairCost(int baseItemValue, int shopQuality, int condition, int max, IGuild guild)
        {
            RejectUnrepairableItemsInRepairQueue();
            int baseCost;

            if (prevCalculateItemRepairCost != null)
            {
                baseCost = prevCalculateItemRepairCost(baseItemValue, shopQuality, condition, max, guild);
            }
            else
            {
                if (condition == max)
                    return 0;
                int cost = 10 * baseItemValue / 100;
                if (cost < 1)
                    cost = 1;
                cost = FormulaHelper.CalculateCost(cost, shopQuality);
                if (guild != null)
                    cost = guild.ReducedRepairCost(cost);
                baseCost = cost;
            }
            if (baseCost <= 0)
                return baseCost;
            CustomMaterialDefinition hoveredMat = lastHoveredRepairItem != null && lastHoveredRepairItem.value == baseItemValue
                ? CustomMaterialRegistry.GetMaterialForItem(lastHoveredRepairItem)
                : null;
            if (hoveredMat != null)
            {
                if (!hoveredMat.CanBeRepaired)
                    return 0;
                if (!Mathf.Approximately(hoveredMat.RepairCostMultiplier, 1.0f))
                    return Mathf.Max(1, Mathf.RoundToInt(baseCost * hoveredMat.RepairCostMultiplier));
            }
            return baseCost;
        }

        public static int GetEffectiveRepairCost(DaggerfallUnityItem item, int shopQuality, IGuild guild = null)
        {
            if (item == null)
                return 0;
            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (mat != null && !mat.CanBeRepaired)
                return 0;
            int baseCost = FormulaHelper.CalculateItemRepairCost(item.value, shopQuality, item.currentCondition, item.maxCondition, guild);
            if (baseCost <= 0)
                return baseCost;
            if (mat != null && !Mathf.Approximately(mat.RepairCostMultiplier, 1.0f))
            {
                // Avoid double-multiplying if OnCalculateItemRepairCost already applied hoveredMat
                if (lastHoveredRepairItem == null || lastHoveredRepairItem.UID != item.UID)
                    return Mathf.Max(1, Mathf.RoundToInt(baseCost * mat.RepairCostMultiplier));
            }
            return baseCost;
        }
    }
}
