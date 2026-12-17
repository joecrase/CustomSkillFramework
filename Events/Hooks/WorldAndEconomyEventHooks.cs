using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Banking;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Weather;
using DaggerfallWorkshop.Utility;

namespace CustomSkillFramework
{
    internal static class WorldAndEconomyEventHooks
    {
        private static DaggerfallDateTime.Seasons lastSeason;
        private static bool seasonInitialized = false;

        public static void RegisterAll()
        {
            CustomSkillFrameworkMod.LogTrace("WorldAndEconomyEventHooks.RegisterAll: enter.");
            seasonInitialized = false;

            EntityEffectBroker.OnNewMagicRound += HandleNewMagicRound;
            DaggerfallTravelPopUp.OnPostFastTravel += HandlePostFastTravel;
            PlayerGPS.OnEnterLocationRect += HandleEnterLocationRect;
            PlayerGPS.OnExitLocationRect += HandleExitLocationRect;
            PlayerGPS.OnRegionIndexChanged += HandleRegionChanged;
            PlayerGPS.OnClimateIndexChanged += HandleClimateChanged;
            PlayerEnterExit.OnTransitionInterior += HandleTransitionInterior;
            PlayerEnterExit.OnTransitionExterior += HandleTransitionExterior;
            PlayerEnterExit.OnTransitionDungeonInterior += HandleTransitionDungeonInterior;
            PlayerEnterExit.OnTransitionDungeonExterior += HandleTransitionDungeonExterior;
            DaggerfallBankManager.OnTransaction += HandleBankTransaction;
            LootTables.OnLootSpawned += HandleLootSpawned;
            WeatherManager.OnWeatherChange += HandleWeatherChanged;
            DaggerfallCourtWindow.OnCourtScreen += HandleCourtScreen;
            DaggerfallCourtWindow.OnEndPrisonTime += HandleEndPrisonTime;
            DaggerfallAction.OnTeleportAction += HandleActionTeleported;
            WorldTime.OnDawn += HandleDawn;
            WorldTime.OnDusk += HandleDusk;
            WorldTime.OnMidday += HandleMidday;
            WorldTime.OnMidnight += HandleMidnight;
            WorldTime.OnNewHour += HandleNewHour;
            WorldTime.OnNewDay += HandleNewDay;
        }

        public static void UnregisterAll()
        {
            CustomSkillFrameworkMod.LogTrace("WorldAndEconomyEventHooks.UnregisterAll: enter.");
            EntityEffectBroker.OnNewMagicRound -= HandleNewMagicRound;
            DaggerfallTravelPopUp.OnPostFastTravel -= HandlePostFastTravel;
            PlayerGPS.OnEnterLocationRect -= HandleEnterLocationRect;
            PlayerGPS.OnExitLocationRect -= HandleExitLocationRect;
            PlayerGPS.OnRegionIndexChanged -= HandleRegionChanged;
            PlayerGPS.OnClimateIndexChanged -= HandleClimateChanged;
            PlayerEnterExit.OnTransitionInterior -= HandleTransitionInterior;
            PlayerEnterExit.OnTransitionExterior -= HandleTransitionExterior;
            PlayerEnterExit.OnTransitionDungeonInterior -= HandleTransitionDungeonInterior;
            PlayerEnterExit.OnTransitionDungeonExterior -= HandleTransitionDungeonExterior;
            DaggerfallBankManager.OnTransaction -= HandleBankTransaction;
            LootTables.OnLootSpawned -= HandleLootSpawned;
            WeatherManager.OnWeatherChange -= HandleWeatherChanged;
            DaggerfallCourtWindow.OnCourtScreen -= HandleCourtScreen;
            DaggerfallCourtWindow.OnEndPrisonTime -= HandleEndPrisonTime;
            DaggerfallAction.OnTeleportAction -= HandleActionTeleported;
            WorldTime.OnDawn -= HandleDawn;
            WorldTime.OnDusk -= HandleDusk;
            WorldTime.OnMidday -= HandleMidday;
            WorldTime.OnMidnight -= HandleMidnight;
            WorldTime.OnNewHour -= HandleNewHour;
            WorldTime.OnNewDay -= HandleNewDay;
            CustomSkillFrameworkMod.LogTrace("WorldAndEconomyEventHooks.UnregisterAll: exit.");
        }

        private static void HandleNewMagicRound()
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null || player.IsResting || player.IsLoitering || SaveLoadManager.Instance.LoadInProgress)
                return;

            EntityEffectBroker broker = GameManager.Instance?.EntityEffectBroker;
            if (broker != null && broker.SyntheticTimeIncrease)
                return;

            SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_MAGIC_ROUND, 1);
        }


        private static void HandlePostFastTravel() => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_FAST_TRAVEL, 1);
        private static void HandleEnterLocationRect(DFLocation location) => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_ENTER_LOCATION, 1);
        private static void HandleExitLocationRect() => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_EXIT_LOCATION, 1);
        private static void HandleRegionChanged(int regionIndex) => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_REGION_CHANGED, 1);
        private static void HandleClimateChanged(int climateIndex) => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_CLIMATE_CHANGED, 1);
        private static void HandleTransitionInterior(PlayerEnterExit.TransitionEventArgs args) => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_ENTER_INTERIOR, 1);
        private static void HandleTransitionExterior(PlayerEnterExit.TransitionEventArgs args) => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_EXIT_INTERIOR, 1);
        private static void HandleTransitionDungeonInterior(PlayerEnterExit.TransitionEventArgs args) => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_ENTER_DUNGEON, 1);
        private static void HandleTransitionDungeonExterior(PlayerEnterExit.TransitionEventArgs args) => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_EXIT_DUNGEON, 1);
        private static void HandleLootSpawned(object sender, TabledLootSpawnedEventArgs e) => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_LOOT_GENERATED, 1);
        private static void HandleCourtScreen() => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_COURT_APPEARED, 1);
        private static void HandleEndPrisonTime() => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_RELEASED_FROM_PRISON, 1);
        private static void HandleActionTeleported(GameObject triggerObj, GameObject nextObj) => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_ACTION_TELEPORTED, 1);
        private static void HandleDawn() => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_DAWN, 1);
        private static void HandleDusk() => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_DUSK, 1);
        private static void HandleMidday() => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_MIDDAY, 1);
        private static void HandleMidnight() => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_MIDNIGHT, 1);
        private static void HandleNewHour() => SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_NEW_HOUR, 1);

        private static void HandleNewDay()
        {
            SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_NEW_DAY, 1);

            if (DaggerfallUnity.Instance?.WorldTime?.Now != null)
            {
                DaggerfallDateTime.Seasons curSeason = DaggerfallUnity.Instance.WorldTime.Now.SeasonValue;
                if (seasonInitialized && curSeason != lastSeason)
                {
                    SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_SEASON_CHANGED, 1);
                    SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_SEASON_PREFIX}:{curSeason}", 1);
                }
                lastSeason = curSeason;
                seasonInitialized = true;
            }
        }

        private static void HandleWeatherChanged(WeatherType weather)
        {
            SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_WEATHER_CHANGED, 1);
            SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_WEATHER_PREFIX}:{weather}", 1);
        }

        private static void HandleBankTransaction(TransactionType type, TransactionResult result, int amount)
        {
            SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_BANK_TRANSACTION, 1);

            if (result != TransactionResult.NONE &&
                result != TransactionResult.TOO_HEAVY &&
                result != TransactionResult.ALREADY_OWN_HOUSE &&
                result != TransactionResult.NO_HOUSES_FOR_SALE &&
                result != TransactionResult.ALREADY_OWN_SHIP &&
                result != TransactionResult.NOT_PORT_TOWN &&
                result != TransactionResult.ALREADY_HAVE_LOAN &&
                result != TransactionResult.ALREADY_DEFAULTED)
            {
                switch (type)
                {
                    case TransactionType.Buy_house:
                        SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_HOUSE_PURCHASED, 1);
                        break;
                    case TransactionType.Sell_house:
                        SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_HOUSE_SOLD, 1);
                        break;
                    case TransactionType.Buy_ship:
                        SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_SHIP_PURCHASED, 1);
                        break;
                    case TransactionType.Sell_ship:
                        SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_SHIP_SOLD, 1);
                        break;
                    case TransactionType.Borrowing_loan:
                        SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_LOAN_TAKEN, 1);
                        break;
                    case TransactionType.Repaying_loan:
                        SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_LOAN_REPAID, 1);
                        break;
                }
            }
        }
    }
}
