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

            WindowRouter.OnWindowPushed<DaggerfallBookReaderWindow>(_ => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_BOOK_READ, 1));
            WindowRouter.OnWindowPushed<DaggerfallTalkWindow>(_ => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_NPC_TALKED, 1));
            WindowRouter.OnWindowPushed<DaggerfallDaedraSummonedWindow>(_ => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_DAEDRA_SUMMONED, 1));
            WindowRouter.OnWindowPushed<DaggerfallWitchesCovenPopupWindow>(_ => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_WITCHES_COVEN_VISITED, 1));
            WindowRouter.OnWindowPushed<DaggerfallAutomapWindow>(_ => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_AUTOMAP_OPENED, 1));
            WindowRouter.OnWindowPushed<DaggerfallExteriorAutomapWindow>(_ => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_EXTERIOR_MAP_OPENED, 1));
            WindowRouter.OnWindowPushed<DaggerfallQuestJournalWindow>(_ => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_JOURNAL_OPENED, 1));
            WindowRouter.OnWindowPushed<DaggerfallTravelMapWindow>(_ => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_TRAVEL_MAP_OPENED, 1));
            WindowRouter.OnWindowPushed<DaggerfallSpellBookWindow>(_ => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_SPELLBOOK_OPENED, 1));
            WindowRouter.OnWindowPushed<DaggerfallGuildServiceTraining>(_ => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_GUILD_TRAINED, 1));

            WindowRouter.OnWindowPushed<DaggerfallInventoryWindow>(invWin =>
            {
                if (!(invWin is DaggerfallTradeWindow) && invWin.LootTarget != null)
                    SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_LOOT_OPENED, 1);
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
                        SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_SHOP_STOLEN, count);
                    else if (numItems > 0)
                        SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_ITEM_BOUGHT, count);
                    break;
                case DaggerfallTradeWindow.WindowModes.Sell:
                case DaggerfallTradeWindow.WindowModes.SellMagic:
                    if (numItems > 0)
                        SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_ITEM_SOLD, count);
                    break;
                case DaggerfallTradeWindow.WindowModes.Repair:
                    if (numItems > 0)
                        SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_ITEM_REPAIRED, count);
                    break;
                case DaggerfallTradeWindow.WindowModes.Identify:
                    if (numItems > 0)
                        SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_ITEM_IDENTIFIED, count);
                    break;
            }
        }
    }
}
