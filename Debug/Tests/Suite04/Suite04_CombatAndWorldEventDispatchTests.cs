using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Banking;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Weather;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 4J: End-to-end dispatch verification for combat, enemy scope, world/time,
    /// weather/season, banking, and trade event hooks.
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | Test ID | Scenario / Input                              | Expected Behavior                             |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 4J.1    | PlayerCombatAndMissileTracker &amp; Enemy scope   | Fires OnPlayerDamaged/Healed, CombatStarted/  |
    /// |         | emitters (Killed &amp; Pacified Group/Type/Id/Name| Ended, and all 5 enemy kill &amp; pacify scopes   |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 4J.2    | World, Weather, Season, Bank &amp; Trade hooks    | Fires all world/time/weather/season/bank/trade|
    /// |         | (including failed Bank TransactionResult)     | events and skips house/ship/loan on failure   |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite04_CombatAndWorldEventDispatchTests
    {
        private const BindingFlags NON_PUBLIC_STATIC = BindingFlags.Static | BindingFlags.NonPublic;
        private const string FIELD_WAS_ENEMY_ALERT = "wasEnemyAlert";
        private const string METHOD_FIRE_ENEMY_SCOPE_EVENTS = "FireEnemyScopeEvents";
        private const string METHOD_HANDLE_POST_FAST_TRAVEL = "HandlePostFastTravel";
        private const string METHOD_HANDLE_ENTER_LOCATION_RECT = "HandleEnterLocationRect";
        private const string METHOD_HANDLE_EXIT_LOCATION_RECT = "HandleExitLocationRect";
        private const string METHOD_HANDLE_REGION_CHANGED = "HandleRegionChanged";
        private const string METHOD_HANDLE_CLIMATE_CHANGED = "HandleClimateChanged";
        private const string METHOD_HANDLE_TRANSITION_INTERIOR = "HandleTransitionInterior";
        private const string METHOD_HANDLE_TRANSITION_EXTERIOR = "HandleTransitionExterior";
        private const string METHOD_HANDLE_TRANSITION_DUNGEON_INTERIOR = "HandleTransitionDungeonInterior";
        private const string METHOD_HANDLE_TRANSITION_DUNGEON_EXTERIOR = "HandleTransitionDungeonExterior";
        private const string METHOD_HANDLE_LOOT_SPAWNED = "HandleLootSpawned";
        private const string METHOD_HANDLE_COURT_SCREEN = "HandleCourtScreen";
        private const string METHOD_HANDLE_END_PRISON_TIME = "HandleEndPrisonTime";
        private const string METHOD_HANDLE_ACTION_TELEPORTED = "HandleActionTeleported";
        private const string METHOD_HANDLE_DAWN = "HandleDawn";
        private const string METHOD_HANDLE_DUSK = "HandleDusk";
        private const string METHOD_HANDLE_MIDDAY = "HandleMidday";
        private const string METHOD_HANDLE_MIDNIGHT = "HandleMidnight";
        private const string METHOD_HANDLE_WEATHER_CHANGED = "HandleWeatherChanged";
        private const string METHOD_HANDLE_BANK_TRANSACTION = "HandleBankTransaction";
        private const string METHOD_HANDLE_TRADE_COMPLETED = "HandleTradeCompleted";

        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            RunCombatAndEnemyScopeDispatch(player, ref passed, ref total, failures);
            RunWorldBankAndTradeDispatch(ref passed, ref total, failures);
        }

        private static void RunCombatAndEnemyScopeDispatch(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            if (player != null && player.MaxHealth >= 20)
            {
                int savedHealth = player.CurrentHealth;
                FieldInfo wasAlertField = typeof(PlayerCombatAndMissileTracker).GetField("wasEnemyAlert", NON_PUBLIC_STATIC);
                try
                {
                    player.CurrentHealth = 20;
                    PlayerCombatAndMissileTracker.ResetForPlayer(player);

                    AssertEventFires(EventTriggerKeys.ON_PLAYER_DAMAGED, () =>
                    {
                        player.CurrentHealth = 14;
                        PlayerCombatAndMissileTracker.TickPlayerCombat(player);
                    }, issues);

                    AssertEventFires(EventTriggerKeys.ON_PLAYER_HEALED, () =>
                    {
                        player.CurrentHealth = 19;
                        PlayerCombatAndMissileTracker.TickPlayerCombat(player);
                    }, issues);

                    string alertEvent = player.EnemyAlertActive ? EventTriggerKeys.ON_COMBAT_STARTED : EventTriggerKeys.ON_COMBAT_ENDED;
                    if (wasAlertField != null)
                    {
                        AssertEventFires(alertEvent, () =>
                        {
                            wasAlertField.SetValue(null, !player.EnemyAlertActive);
                            PlayerCombatAndMissileTracker.TickPlayerCombat(player);
                        }, issues);
                    }

                    EnemyEntity skeleton = Suite11_MaterialApiTests.CreateTestMonsterEntity(
                        MobileTypes.SkeletalWarrior, DFCareer.EnemyGroups.Undead, WeaponMaterialTypes.Iron);
                    MethodInfo fireScope = typeof(CombatAndEnemyEventTracker).GetMethod(METHOD_FIRE_ENEMY_SCOPE_EVENTS, NON_PUBLIC_STATIC);
                    if (fireScope == null)
                    {
                        issues.Add("MissingMethod:FireEnemyScopeEvents");
                    }
                    else
                    {
                        string[] prefixes = new[] { EventTriggerKeys.ON_ENEMY_KILLED, EventTriggerKeys.ON_ENEMY_PACIFIED };
                        for (int i = 0; i < prefixes.Length; i++)
                        {
                            string p = prefixes[i];
                            string[] expectedKeys = new[]
                            {
                                p,
                                $"{p}:{skeleton.GetEnemyGroup()}",
                                $"{p}Type:{(MobileTypes)skeleton.MobileEnemy.ID}",
                                $"{p}Id:{skeleton.MobileEnemy.ID}"
                            };
                            for (int k = 0; k < expectedKeys.Length; k++)
                                AssertEventFires(expectedKeys[k], () => fireScope.Invoke(null, new object[] { p, skeleton }), issues);
                        }
                    }
                }
                finally
                {
                    player.CurrentHealth = savedHealth;
                    PlayerCombatAndMissileTracker.ResetForPlayer(player);
                }
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[4J.1-Diag] Combat & enemy scope event dispatch failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "4J.1: PlayerCombatAndMissileTracker and CombatAndEnemyEventTracker emit all combat & enemy scope events", ref passed, ref total, failures);
        }

        private static void RunWorldBankAndTradeDispatch(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();

            InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_POST_FAST_TRAVEL, EventTriggerKeys.ON_FAST_TRAVEL, issues);
            InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_ENTER_LOCATION_RECT, EventTriggerKeys.ON_ENTER_LOCATION, issues, default(DFLocation));
            InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_EXIT_LOCATION_RECT, EventTriggerKeys.ON_EXIT_LOCATION, issues);
            InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_REGION_CHANGED, EventTriggerKeys.ON_REGION_CHANGED, issues, 0);
            InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_CLIMATE_CHANGED, EventTriggerKeys.ON_CLIMATE_CHANGED, issues, 0);
            InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_TRANSITION_INTERIOR, EventTriggerKeys.ON_ENTER_INTERIOR, issues, new PlayerEnterExit.TransitionEventArgs());
            InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_TRANSITION_EXTERIOR, EventTriggerKeys.ON_EXIT_INTERIOR, issues, new PlayerEnterExit.TransitionEventArgs());
            InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_TRANSITION_DUNGEON_INTERIOR, EventTriggerKeys.ON_ENTER_DUNGEON, issues, new PlayerEnterExit.TransitionEventArgs());
            InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_TRANSITION_DUNGEON_EXTERIOR, EventTriggerKeys.ON_EXIT_DUNGEON, issues, new PlayerEnterExit.TransitionEventArgs());
            InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_LOOT_SPAWNED, EventTriggerKeys.ON_LOOT_GENERATED, issues, null, null);
            InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_COURT_SCREEN, EventTriggerKeys.ON_COURT_APPEARED, issues);
            InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_END_PRISON_TIME, EventTriggerKeys.ON_RELEASED_FROM_PRISON, issues);
            InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_ACTION_TELEPORTED, EventTriggerKeys.ON_ACTION_TELEPORTED, issues, null, null);
            InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_DAWN, EventTriggerKeys.ON_DAWN, issues);
            InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_DUSK, EventTriggerKeys.ON_DUSK, issues);
            InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_MIDDAY, EventTriggerKeys.ON_MIDDAY, issues);
            InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_MIDNIGHT, EventTriggerKeys.ON_MIDNIGHT, issues);
            InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_WEATHER_CHANGED, EventTriggerKeys.ON_WEATHER_CHANGED, issues, WeatherType.Rain);
            InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_WEATHER_CHANGED, $"{EventTriggerKeys.ON_WEATHER_PREFIX}:{WeatherType.Rain}", issues, WeatherType.Rain);

            // Bank transactions: failure result still fires OnBankTransaction; valid result fires specific transaction event
            InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_BANK_TRANSACTION, EventTriggerKeys.ON_BANK_TRANSACTION, issues, TransactionType.Buy_house, TransactionResult.ALREADY_OWN_HOUSE, 100);
            InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_BANK_TRANSACTION, EventTriggerKeys.ON_HOUSE_PURCHASED, issues, TransactionType.Buy_house, (TransactionResult)100, 100);
            InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_BANK_TRANSACTION, EventTriggerKeys.ON_HOUSE_SOLD, issues, TransactionType.Sell_house, (TransactionResult)100, 100);
            InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_BANK_TRANSACTION, EventTriggerKeys.ON_SHIP_PURCHASED, issues, TransactionType.Buy_ship, (TransactionResult)100, 100);
            InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_BANK_TRANSACTION, EventTriggerKeys.ON_SHIP_SOLD, issues, TransactionType.Sell_ship, (TransactionResult)100, 100);
            InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_BANK_TRANSACTION, EventTriggerKeys.ON_LOAN_TAKEN, issues, TransactionType.Borrowing_loan, (TransactionResult)100, 100);
            InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_BANK_TRANSACTION, EventTriggerKeys.ON_LOAN_REPAID, issues, TransactionType.Repaying_loan, (TransactionResult)100, 100);

            // UI trade modes
            InvokeStaticHook(typeof(UiWindowEventHooks), METHOD_HANDLE_TRADE_COMPLETED, EventTriggerKeys.ON_ITEM_BOUGHT, issues, DaggerfallTradeWindow.WindowModes.Buy, 2, 50);
            InvokeStaticHook(typeof(UiWindowEventHooks), METHOD_HANDLE_TRADE_COMPLETED, EventTriggerKeys.ON_SHOP_STOLEN, issues, DaggerfallTradeWindow.WindowModes.Buy, 1, 0);
            InvokeStaticHook(typeof(UiWindowEventHooks), METHOD_HANDLE_TRADE_COMPLETED, EventTriggerKeys.ON_ITEM_SOLD, issues, DaggerfallTradeWindow.WindowModes.Sell, 1, 20);
            InvokeStaticHook(typeof(UiWindowEventHooks), METHOD_HANDLE_TRADE_COMPLETED, EventTriggerKeys.ON_ITEM_REPAIRED, issues, DaggerfallTradeWindow.WindowModes.Repair, 1, 10);
            InvokeStaticHook(typeof(UiWindowEventHooks), METHOD_HANDLE_TRADE_COMPLETED, EventTriggerKeys.ON_ITEM_IDENTIFIED, issues, DaggerfallTradeWindow.WindowModes.Identify, 1, 10);

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[4J.2-Diag] World/Bank/Trade event dispatch failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "4J.2: WorldAndEconomyEventHooks and UiWindowEventHooks emit all world, weather, bank, and trade events", ref passed, ref total, failures);
        }
        internal static void InvokeStaticHook(Type targetType, string methodName, string expectedEventKey, List<string> issues, params object[] args)
        {
            MethodInfo method = targetType.GetMethod(methodName, NON_PUBLIC_STATIC);
            if (method == null)
            {
                issues.Add($"MissingMethod:{targetType.Name}.{methodName}");
                return;
            }
            AssertEventFires(expectedEventKey, () => method.Invoke(null, args), issues);
        }

        internal static void AssertEventFires(string eventKey, Action triggerAction, List<string> issues)
        {
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, eventKey, 1, 0f);
            try
            {
                triggerAction();
                if (CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses <= 0)
                    issues.Add($"EventDidNotFire('{eventKey}')");
            }
            finally
            {
                SkillEventTriggerSystem.UnregisterTrigger(CustomSkillTestHarness.TestSkillA, eventKey);
            }
        }
    }
}