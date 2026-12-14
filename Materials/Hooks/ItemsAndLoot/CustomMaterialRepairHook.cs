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
    /// <summary>
    /// Tracks hovered items in <see cref="DaggerfallTradeWindow"/> (Repair mode) and
    /// <see cref="DaggerfallInventoryWindow"/>, automatically ejects unrepairable custom-material
    /// items (<see cref="CustomMaterialDefinition.CanBeRepaired"/> = <see langword="false"/>) from
    /// the repair queue, and scales repair costs by <see cref="CustomMaterialDefinition.RepairCostMultiplier"/>.
    /// </summary>
    /// <seealso cref="CustomMaterialItemHooks"/>
    /// <seealso cref="CustomMaterialFormulaHooks"/>
    internal static class CustomMaterialRepairHook
    {
        private static readonly PropertyInfo tradeWindowModeProp =
            typeof(DaggerfallTradeWindow).GetProperty("WindowMode", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly PropertyInfo tradeUsingWagonProp =
            typeof(DaggerfallTradeWindow).GetProperty("UsingWagon", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static bool repairWindowHooked = false;
        private static DaggerfallUnityItem lastHoveredRepairItem = null;

        /// <summary>Gets or sets the previously registered <c>CalculateItemRepairCost</c> formula delegate.</summary>
        internal static Func<int, int, int, int, IGuild, int> prevCalculateItemRepairCost { get; set; }

        /// <summary>
        /// Subscribes to trade and inventory window push notifications once per session to track hovered repair items.
        /// </summary>
        public static void InitializeRepairWindowTracker()
        {
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialRepairHook.InitializeRepairWindowTracker: enter (alreadyHooked={repairWindowHooked}).");
            if (repairWindowHooked)
            {
                CustomSkillFrameworkMod.LogTrace("CustomMaterialRepairHook.InitializeRepairWindowTracker: early exit (already initialized).");
                return;
            }

            WindowRouter.OnWindowPushed<DaggerfallTradeWindow>(AttachTradeRepairHoverTracker);
            WindowRouter.OnWindowPushed<DaggerfallInventoryWindow>(AttachInventoryRepairHoverTracker);
            repairWindowHooked = true;
            CustomSkillFrameworkMod.LogTrace("CustomMaterialRepairHook.InitializeRepairWindowTracker: exit (initialized=true).");
        }

        /// <summary>
        /// Returns the last hovered <see cref="DaggerfallUnityItem"/> while a Trade or Inventory window is active.
        /// </summary>
        internal static DaggerfallUnityItem GetActiveRepairItemContext()
        {
            var top = DaggerfallUI.UIManager?.TopWindow;
            if (top is DaggerfallTradeWindow || top is DaggerfallInventoryWindow)
                return lastHoveredRepairItem;
            return null;
        }

        /// <summary>
        /// Clears the cached hovered repair item reference (on test reset or save load).
        /// </summary>
        internal static void ResetHoverContext()
        {
            lastHoveredRepairItem = null;
        }

        /// <summary>
        /// Inspects the active <see cref="DaggerfallTradeWindow"/> repair queue and returns any
        /// unrepairable custom-material items back to the player's inventory or wagon.
        /// </summary>
        internal static void RejectUnrepairableItemsInRepairQueue()
        {
            if (!IsActiveRepairTradeWindow(out DaggerfallTradeWindow activeTrade))
                return;

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player?.OtherItems == null || player.OtherItems.Count == 0)
                return;

            bool usingWagon = tradeUsingWagonProp != null &&
                              tradeUsingWagonProp.GetValue(activeTrade) is bool uw &&
                              uw;
            ItemCollection returnTarget = usingWagon ? player.WagonItems : player.Items;

            if (ReturnUnrepairableQueuedItems(player.OtherItems, returnTarget, out string popupMsg))
            {
                if (!string.IsNullOrEmpty(popupMsg) && DaggerfallUI.Instance != null)
                    DaggerfallUI.Instance.PopupMessage(popupMsg);

                activeTrade.Refresh(false);
            }
        }

        /// <summary>
        /// Formula override entry point for <c>CalculateItemRepairCost</c>, applying
        /// <see cref="CustomMaterialDefinition.RepairCostMultiplier"/> when matching the hovered repair item.
        /// </summary>
        internal static int OnCalculateItemRepairCost(int baseItemValue, int shopQuality, int condition, int max, IGuild guild)
        {
            RejectUnrepairableItemsInRepairQueue();
            int baseCost = ComputeVanillaOrChainedRepairCost(baseItemValue, shopQuality, condition, max, guild);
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

        /// <summary>
        /// Computes the effective repair gold cost for <paramref name="item"/> without double-counting
        /// <see cref="CustomMaterialDefinition.RepairCostMultiplier"/> if already applied during hover.
        /// </summary>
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

            if (mat != null &&
                !Mathf.Approximately(mat.RepairCostMultiplier, 1.0f) &&
                (lastHoveredRepairItem == null || lastHoveredRepairItem.UID != item.UID))
            {
                return Mathf.Max(1, Mathf.RoundToInt(baseCost * mat.RepairCostMultiplier));
            }

            return baseCost;
        }

        /// <summary>
        /// Attaches the repair hover listener to <paramref name="tradeWin"/> and resets <see cref="lastHoveredRepairItem"/>.
        /// </summary>
        private static void AttachTradeRepairHoverTracker(DaggerfallTradeWindow tradeWin)
        {
            if (tradeWin == null)
                return;

            lastHoveredRepairItem = null;
            tradeWin.OnItemHover -= OnRepairItemHover;
            tradeWin.OnItemHover += OnRepairItemHover;
        }

        /// <summary>
        /// Attaches the repair hover listener to <paramref name="invWin"/>.
        /// </summary>
        private static void AttachInventoryRepairHoverTracker(DaggerfallInventoryWindow invWin)
        {
            if (invWin == null)
                return;

            invWin.OnItemHover -= OnRepairItemHover;
            invWin.OnItemHover += OnRepairItemHover;
        }

        /// <summary>
        /// Records the hovered <paramref name="item"/> and triggers unrepairable-item queue validation.
        /// </summary>
        private static void OnRepairItemHover(DaggerfallUnityItem item, DaggerfallInventoryWindow.ItemHoverLocation loc)
        {
            if (item != null)
                lastHoveredRepairItem = item;

            RejectUnrepairableItemsInRepairQueue();
        }

        /// <summary>
        /// Checks whether the active top UI window is a <see cref="DaggerfallTradeWindow"/> in <c>Repair</c> mode.
        /// </summary>
        private static bool IsActiveRepairTradeWindow(out DaggerfallTradeWindow activeTrade)
        {
            activeTrade = DaggerfallUI.UIManager?.TopWindow as DaggerfallTradeWindow;
            if (activeTrade == null || tradeWindowModeProp == null)
                return false;

            return tradeWindowModeProp.GetValue(activeTrade) is DaggerfallTradeWindow.WindowModes mode &&
                   mode == DaggerfallTradeWindow.WindowModes.Repair;
        }

        /// <summary>
        /// Transfers any unrepairable custom-material items from <paramref name="repairQueue"/> back to
        /// <paramref name="returnTarget"/>, returning <see langword="true"/> if at least one item was ejected.
        /// </summary>
        private static bool ReturnUnrepairableQueuedItems(
            ItemCollection repairQueue,
            ItemCollection returnTarget,
            out string popupMsg)
        {
            bool removedAny = false;
            popupMsg = null;

            for (int i = repairQueue.Count - 1; i >= 0; i--)
            {
                DaggerfallUnityItem item = repairQueue.GetItem(i);
                if (item == null)
                    continue;

                CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
                if (mat != null && !mat.CanBeRepaired)
                {
                    returnTarget?.Transfer(item, repairQueue);
                    removedAny = true;
                    popupMsg = mat.GetEffectiveUnrepairableMessage();
                }
            }

            return removedAny;
        }

        /// <summary>
        /// Evaluates base repair cost via <see cref="prevCalculateItemRepairCost"/> or DFU's standard repair formula.
        /// </summary>
        private static int ComputeVanillaOrChainedRepairCost(int baseItemValue, int shopQuality, int condition, int max, IGuild guild)
        {
            if (prevCalculateItemRepairCost != null)
                return prevCalculateItemRepairCost(baseItemValue, shopQuality, condition, max, guild);

            if (condition == max)
                return 0;
            int cost = 10 * baseItemValue / 100;
            if (cost < 1)
                cost = 1;
            cost = FormulaHelper.CalculateCost(cost, shopQuality);
            return guild != null ? guild.ReducedRepairCost(cost) : cost;
        }
    }
}
