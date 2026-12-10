using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    internal static class UiWindowEventHooks
    {
        private static DaggerfallTradeWindow hookedTradeWindow = null;
        private static bool isRegistered = false;

        public static void RegisterAll()
        {
            CustomSkillFrameworkMod.LogTrace($"UiWindowEventHooks.RegisterAll: enter (alreadyRegistered={isRegistered}).");
            if (isRegistered)
            {
                CustomSkillFrameworkMod.LogTrace("UiWindowEventHooks.RegisterAll: early exit (already registered).");
                return;
            }

            isRegistered = true;

            WindowRouter.OnWindowPushed<DaggerfallBookReaderWindow>(_ => SkillEventTriggerSystem.FireEvent("OnBookRead", 1));
            WindowRouter.OnWindowPushed<DaggerfallTalkWindow>(_ => SkillEventTriggerSystem.FireEvent("OnNpcTalked", 1));
            WindowRouter.OnWindowPushed<DaggerfallDaedraSummonedWindow>(_ => SkillEventTriggerSystem.FireEvent("OnDaedraSummoned", 1));
            WindowRouter.OnWindowPushed<DaggerfallWitchesCovenPopupWindow>(_ => SkillEventTriggerSystem.FireEvent("OnWitchesCovenVisited", 1));
            WindowRouter.OnWindowPushed<DaggerfallAutomapWindow>(_ => SkillEventTriggerSystem.FireEvent("OnAutomapOpened", 1));
            WindowRouter.OnWindowPushed<DaggerfallExteriorAutomapWindow>(_ => SkillEventTriggerSystem.FireEvent("OnExteriorMapOpened", 1));
            WindowRouter.OnWindowPushed<DaggerfallQuestJournalWindow>(_ => SkillEventTriggerSystem.FireEvent("OnJournalOpened", 1));
            WindowRouter.OnWindowPushed<DaggerfallTravelMapWindow>(_ => SkillEventTriggerSystem.FireEvent("OnTravelMapOpened", 1));
            WindowRouter.OnWindowPushed<DaggerfallSpellBookWindow>(_ => SkillEventTriggerSystem.FireEvent("OnSpellbookOpened", 1));
            WindowRouter.OnWindowPushed<DaggerfallGuildServiceTraining>(_ => SkillEventTriggerSystem.FireEvent("OnGuildTrained", 1));

            WindowRouter.OnWindowPushed<DaggerfallInventoryWindow>(invWin =>
            {
                if (!(invWin is DaggerfallTradeWindow) && invWin.LootTarget != null)
                    SkillEventTriggerSystem.FireEvent("OnLootOpened", 1);
            });

            WindowRouter.OnWindowPushed<DaggerfallTradeWindow>(tradeWin =>
            {
                if (!ReferenceEquals(hookedTradeWindow, tradeWin))
                {
                    hookedTradeWindow = tradeWin;
                    tradeWin.OnTrade += HandleTradeCompleted;
                }
            });
            CustomSkillFrameworkMod.LogTrace("UiWindowEventHooks.RegisterAll: exit.");
        }

        public static void UnregisterAll()
        {
            CustomSkillFrameworkMod.LogTrace("UiWindowEventHooks.UnregisterAll: enter.");
            hookedTradeWindow = null;
            CustomSkillFrameworkMod.LogTrace("UiWindowEventHooks.UnregisterAll: exit.");
        }


        private static void HandleTradeCompleted(DaggerfallTradeWindow.WindowModes mode, int numItems, int value)
        {
            short count = (short)Mathf.Clamp(numItems, 1, short.MaxValue);
            switch (mode)
            {
                case DaggerfallTradeWindow.WindowModes.Buy:
                    if (value == 0 && numItems > 0)
                        SkillEventTriggerSystem.FireEvent("OnShopStolen", count);
                    else if (numItems > 0)
                        SkillEventTriggerSystem.FireEvent("OnItemBought", count);
                    break;
                case DaggerfallTradeWindow.WindowModes.Sell:
                case DaggerfallTradeWindow.WindowModes.SellMagic:
                    if (numItems > 0)
                        SkillEventTriggerSystem.FireEvent("OnItemSold", count);
                    break;
                case DaggerfallTradeWindow.WindowModes.Repair:
                    if (numItems > 0)
                        SkillEventTriggerSystem.FireEvent("OnItemRepaired", count);
                    break;
                case DaggerfallTradeWindow.WindowModes.Identify:
                    if (numItems > 0)
                        SkillEventTriggerSystem.FireEvent("OnItemIdentified", count);
                    break;
            }
        }
    }
}
