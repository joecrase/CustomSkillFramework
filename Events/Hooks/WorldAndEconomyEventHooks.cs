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

            SkillEventTriggerSystem.FireEvent("OnMagicRound", 1);
        }


        private static void HandlePostFastTravel() => SkillEventTriggerSystem.FireEvent("OnFastTravel", 1);
        private static void HandleEnterLocationRect(DFLocation location) => SkillEventTriggerSystem.FireEvent("OnEnterLocation", 1);
        private static void HandleExitLocationRect() => SkillEventTriggerSystem.FireEvent("OnExitLocation", 1);
        private static void HandleRegionChanged(int regionIndex) => SkillEventTriggerSystem.FireEvent("OnRegionChanged", 1);
        private static void HandleClimateChanged(int climateIndex) => SkillEventTriggerSystem.FireEvent("OnClimateChanged", 1);
        private static void HandleTransitionInterior(PlayerEnterExit.TransitionEventArgs args) => SkillEventTriggerSystem.FireEvent("OnEnterInterior", 1);
        private static void HandleTransitionExterior(PlayerEnterExit.TransitionEventArgs args) => SkillEventTriggerSystem.FireEvent("OnExitInterior", 1);
        private static void HandleTransitionDungeonInterior(PlayerEnterExit.TransitionEventArgs args) => SkillEventTriggerSystem.FireEvent("OnEnterDungeon", 1);
        private static void HandleTransitionDungeonExterior(PlayerEnterExit.TransitionEventArgs args) => SkillEventTriggerSystem.FireEvent("OnExitDungeon", 1);
        private static void HandleLootSpawned(object sender, TabledLootSpawnedEventArgs e) => SkillEventTriggerSystem.FireEvent("OnLootGenerated", 1);
        private static void HandleCourtScreen() => SkillEventTriggerSystem.FireEvent("OnCourtAppeared", 1);
        private static void HandleEndPrisonTime() => SkillEventTriggerSystem.FireEvent("OnReleasedFromPrison", 1);
        private static void HandleActionTeleported(GameObject triggerObj, GameObject nextObj) => SkillEventTriggerSystem.FireEvent("OnActionTeleported", 1);
        private static void HandleDawn() => SkillEventTriggerSystem.FireEvent("OnDawn", 1);
        private static void HandleDusk() => SkillEventTriggerSystem.FireEvent("OnDusk", 1);
        private static void HandleMidday() => SkillEventTriggerSystem.FireEvent("OnMidday", 1);
        private static void HandleMidnight() => SkillEventTriggerSystem.FireEvent("OnMidnight", 1);
        private static void HandleNewHour() => SkillEventTriggerSystem.FireEvent("OnNewHour", 1);

        private static void HandleNewDay()
        {
            SkillEventTriggerSystem.FireEvent("OnNewDay", 1);

            if (DaggerfallUnity.Instance?.WorldTime?.Now != null)
            {
                DaggerfallDateTime.Seasons curSeason = DaggerfallUnity.Instance.WorldTime.Now.SeasonValue;
                if (seasonInitialized && curSeason != lastSeason)
                {
                    SkillEventTriggerSystem.FireEvent("OnSeasonChanged", 1);
                    SkillEventTriggerSystem.FireEvent($"OnSeason:{curSeason}", 1);
                }
                lastSeason = curSeason;
                seasonInitialized = true;
            }
        }

        private static void HandleWeatherChanged(WeatherType weather)
        {
            SkillEventTriggerSystem.FireEvent("OnWeatherChanged", 1);
            SkillEventTriggerSystem.FireEvent($"OnWeather:{weather}", 1);
        }

        private static void HandleBankTransaction(TransactionType type, TransactionResult result, int amount)
        {
            SkillEventTriggerSystem.FireEvent("OnBankTransaction", 1);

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
                        SkillEventTriggerSystem.FireEvent("OnHousePurchased", 1);
                        break;
                    case TransactionType.Sell_house:
                        SkillEventTriggerSystem.FireEvent("OnHouseSold", 1);
                        break;
                    case TransactionType.Buy_ship:
                        SkillEventTriggerSystem.FireEvent("OnShipPurchased", 1);
                        break;
                    case TransactionType.Sell_ship:
                        SkillEventTriggerSystem.FireEvent("OnShipSold", 1);
                        break;
                    case TransactionType.Borrowing_loan:
                        SkillEventTriggerSystem.FireEvent("OnLoanTaken", 1);
                        break;
                    case TransactionType.Repaying_loan:
                        SkillEventTriggerSystem.FireEvent("OnLoanRepaid", 1);
                        break;
                }
            }
        }
    }
}
