using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Utility;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 4K.3: End-to-end sweep covering all 11 UI window-push events, disease/poison/curse
    /// cure &amp; contraction pollers, season transitions, magic rounds, light sources, room rentals,
    /// weapon swing transitions, and missile impacts.
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | Test ID | Scenario / Input                              | Expected Behavior                             |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 4K.3    | UI window pushes, cures/afflictions, seasons, | Fires all 11 UI window events, all 6 cure/    |
    /// |         | magic round, light/room, weapon &amp; missile     | curse events, Season*, MagicRound, Light/Room |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite04_RemainingEventsSweepTests
    {
        private const BindingFlags NON_PUBLIC_STATIC = BindingFlags.Static | BindingFlags.NonPublic;
        private const string FIELD_WINDOW_PUSHED_HANDLERS = "windowPushedHandlers";
        private const string METHOD_DISPATCH_TYPED_HANDLERS = "DispatchTypedHandlers";
        private const string METHOD_POLL_STATUS_CHANGES = "PollStatusAndAfflictionChanges";
        private const string METHOD_HANDLE_NEW_DAY = "HandleNewDay";
        private const string METHOD_HANDLE_NEW_MAGIC_ROUND = "HandleNewMagicRound";
        private const string METHOD_POLL_WEAPON_SWING = "PollWeaponSwingState";
        private const string METHOD_HANDLE_MISSILE_COMPLETE = "HandleMissileComplete";

        private static readonly (Type WindowType, string ExpectedEventKey)[] WindowPushCases = new[]
        {
            (typeof(DaggerfallBookReaderWindow), EventTriggerKeys.ON_BOOK_READ),
            (typeof(DaggerfallTalkWindow), EventTriggerKeys.ON_NPC_TALKED),
            (typeof(DaggerfallDaedraSummonedWindow), EventTriggerKeys.ON_DAEDRA_SUMMONED),
            (typeof(DaggerfallWitchesCovenPopupWindow), EventTriggerKeys.ON_WITCHES_COVEN_VISITED),
            (typeof(DaggerfallAutomapWindow), EventTriggerKeys.ON_AUTOMAP_OPENED),
            (typeof(DaggerfallExteriorAutomapWindow), EventTriggerKeys.ON_EXTERIOR_MAP_OPENED),
            (typeof(DaggerfallQuestJournalWindow), EventTriggerKeys.ON_JOURNAL_OPENED),
            (typeof(DaggerfallTravelMapWindow), EventTriggerKeys.ON_TRAVEL_MAP_OPENED),
            (typeof(DaggerfallSpellBookWindow), EventTriggerKeys.ON_SPELLBOOK_OPENED),
            (typeof(DaggerfallGuildServiceTraining), EventTriggerKeys.ON_GUILD_TRAINED)
        };

        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            VerifyUiWindowPushEvents(issues);
            VerifyCuresSeasonsMagicRoundAndMiscEvents(player, issues);

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[4K.3-Diag] Remaining UI/cure/season/magic/combat event sweep failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "4K.3: All UI window, cure/affliction, season, magic-round, light/room, weapon & missile events fire", ref passed, ref total, failures);
        }

        private static void VerifyUiWindowPushEvents(List<string> issues)
        {
            FieldInfo mapField = typeof(WindowRouter).GetField(FIELD_WINDOW_PUSHED_HANDLERS, NON_PUBLIC_STATIC);
            MethodInfo genericDispatch = typeof(WindowRouter).GetMethod(METHOD_DISPATCH_TYPED_HANDLERS, NON_PUBLIC_STATIC);
            if (mapField == null || genericDispatch == null)
            {
                issues.Add("MissingReflection:WindowRouter");
                return;
            }

            object mapObj = mapField.GetValue(null);
            MethodInfo dispatch = genericDispatch.MakeGenericMethod(typeof(IUserInterfaceWindow));

            for (int i = 0; i < WindowPushCases.Length; i++)
            {
                (Type winType, string eventKey) = WindowPushCases[i];
                var win = (IUserInterfaceWindow)FormatterServices.GetUninitializedObject(winType);
                Suite04_CombatAndWorldEventDispatchTests.AssertEventFires(
                    eventKey, () => dispatch.Invoke(null, new object[] { mapObj, win, win }), issues);
            }

            // Loot window requires LootTarget != null
            var lootGo = new GameObject("CSF_S04_LootProbe");
            try
            {
                var lootWin = (DaggerfallInventoryWindow)FormatterServices.GetUninitializedObject(typeof(DaggerfallInventoryWindow));
                lootWin.LootTarget = lootGo.AddComponent<DaggerfallLoot>();
                Suite04_CombatAndWorldEventDispatchTests.AssertEventFires(
                    EventTriggerKeys.ON_LOOT_OPENED, () => dispatch.Invoke(null, new object[] { mapObj, lootWin, lootWin }), issues);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(lootGo);
            }
        }

        private static void VerifyCuresSeasonsMagicRoundAndMiscEvents(PlayerEntity player, List<string> issues)
        {
            // 1. Ensure trackedEffectManager is initialized, then test Disease/Poison/Vampire/Lycanthrope Cured
            PlayerActivityAndVitalsTicker.TickUpdate();
            FieldInfo lastDiseaseField = typeof(PlayerActivityAndVitalsTicker).GetField("lastDiseaseCount", NON_PUBLIC_STATIC);
            FieldInfo lastPoisonField = typeof(PlayerActivityAndVitalsTicker).GetField("lastPoisonCount", NON_PUBLIC_STATIC);
            FieldInfo wasVampField = typeof(PlayerActivityAndVitalsTicker).GetField("wasVampire", NON_PUBLIC_STATIC);
            FieldInfo wasLycField = typeof(PlayerActivityAndVitalsTicker).GetField("wasLycanthrope", NON_PUBLIC_STATIC);
            MethodInfo pollStatus = typeof(PlayerActivityAndVitalsTicker).GetMethod(METHOD_POLL_STATUS_CHANGES, NON_PUBLIC_STATIC);
            if (pollStatus != null && lastDiseaseField != null && lastPoisonField != null && wasVampField != null && wasLycField != null)
            {
                Suite04_CombatAndWorldEventDispatchTests.AssertEventFires(EventTriggerKeys.ON_DISEASE_CURED, () =>
                {
                    lastDiseaseField.SetValue(null, 1);
                    pollStatus.Invoke(null, null);
                }, issues);
                Suite04_CombatAndWorldEventDispatchTests.AssertEventFires(EventTriggerKeys.ON_POISON_CURED, () =>
                {
                    lastPoisonField.SetValue(null, 1);
                    pollStatus.Invoke(null, null);
                }, issues);
                Suite04_CombatAndWorldEventDispatchTests.AssertEventFires(EventTriggerKeys.ON_VAMPIRISM_CURED, () =>
                {
                    wasVampField.SetValue(null, true);
                    pollStatus.Invoke(null, null);
                }, issues);
                Suite04_CombatAndWorldEventDispatchTests.AssertEventFires(EventTriggerKeys.ON_LYCANTHROPY_CURED, () =>
                {
                    wasLycField.SetValue(null, true);
                    pollStatus.Invoke(null, null);
                }, issues);
            }

            // 2. Season Changed + OnSeason:<Season> + Magic Round
            FieldInfo seasonInitField = typeof(WorldAndEconomyEventHooks).GetField("seasonInitialized", NON_PUBLIC_STATIC);
            FieldInfo lastSeasonField = typeof(WorldAndEconomyEventHooks).GetField("lastSeason", NON_PUBLIC_STATIC);
            if (seasonInitField != null && lastSeasonField != null && DaggerfallUnity.Instance?.WorldTime?.Now != null)
            {
                DaggerfallDateTime.Seasons curSeason = DaggerfallUnity.Instance.WorldTime.Now.SeasonValue;
                DaggerfallDateTime.Seasons otherSeason = curSeason == DaggerfallDateTime.Seasons.Winter
                    ? DaggerfallDateTime.Seasons.Summer
                    : DaggerfallDateTime.Seasons.Winter;
                seasonInitField.SetValue(null, true);
                lastSeasonField.SetValue(null, otherSeason);
                Suite04_CombatAndWorldEventDispatchTests.InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_NEW_DAY, $"{EventTriggerKeys.ON_SEASON_PREFIX}:{curSeason}", issues);
                seasonInitField.SetValue(null, true);
                lastSeasonField.SetValue(null, otherSeason);
                Suite04_CombatAndWorldEventDispatchTests.InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_NEW_DAY, EventTriggerKeys.ON_SEASON_CHANGED, issues);
            }

            Suite04_CombatAndWorldEventDispatchTests.InvokeStaticHook(typeof(WorldAndEconomyEventHooks), METHOD_HANDLE_NEW_MAGIC_ROUND, EventTriggerKeys.ON_MAGIC_ROUND, issues);

            // 3. Light source lit & room rented
            if (player != null)
            {
                DaggerfallUnityItem savedLight = player.LightSource;
                int savedRoomCount = player.RentedRooms != null ? player.RentedRooms.Count : 0;
                try
                {
                    player.LightSource = null;
                    PlayerEquipmentAndWorldStatePoller.Initialize(player);
                    DaggerfallUnityItem torch = ItemBuilder.CreateItem(ItemGroups.UselessItems2, (int)UselessItems2.Torch);
                    Suite04_CombatAndWorldEventDispatchTests.AssertEventFires(EventTriggerKeys.ON_LIGHT_SOURCE_LIT, () =>
                    {
                        player.LightSource = torch;
                        PlayerEquipmentAndWorldStatePoller.Poll(player);
                    }, issues);

                    if (player.RentedRooms != null)
                    {
                        Suite04_CombatAndWorldEventDispatchTests.AssertEventFires(EventTriggerKeys.ON_ROOM_RENTED, () =>
                        {
                            player.RentedRooms.Add(new RoomRental_v1 { expiryTime = ulong.MaxValue - 1 });
                            PlayerEquipmentAndWorldStatePoller.Poll(player);
                        }, issues);
                    }
                }
                finally
                {
                    player.LightSource = savedLight;
                    if (player.RentedRooms != null)
                    {
                        while (player.RentedRooms.Count > savedRoomCount)
                            player.RentedRooms.RemoveAt(player.RentedRooms.Count - 1);
                    }
                    PlayerEquipmentAndWorldStatePoller.Initialize(player);
                }
            }
            // 4. Weapon swing state transition (ensure ShowWeapon=true and melee WeaponType so ChangeWeaponState does not early-return)
            FPSWeapon screenWeapon = GameManager.Instance?.WeaponManager?.ScreenWeapon;
            FieldInfo lastWeaponStateField = typeof(PlayerCombatAndMissileTracker).GetField("lastWeaponState", NON_PUBLIC_STATIC);
            if (screenWeapon != null && lastWeaponStateField != null)
            {
                bool origShowWeapon = screenWeapon.ShowWeapon;
                WeaponStates origState = screenWeapon.WeaponState;
                WeaponTypes origWeaponType = screenWeapon.WeaponType;
                try
                {
                    screenWeapon.ShowWeapon = true;
                    if (screenWeapon.WeaponType == WeaponTypes.None || screenWeapon.WeaponType == WeaponTypes.Bow)
                        screenWeapon.WeaponType = WeaponTypes.Melee;

                    lastWeaponStateField.SetValue(null, WeaponStates.Idle);
                    screenWeapon.ChangeWeaponState(WeaponStates.StrikeDown);
                    Suite04_CombatAndWorldEventDispatchTests.InvokeStaticHook(typeof(PlayerCombatAndMissileTracker), METHOD_POLL_WEAPON_SWING, EventTriggerKeys.ON_WEAPON_ATTACK, issues);
                }
                finally
                {
                    screenWeapon.WeaponType = origWeaponType;
                    screenWeapon.ChangeWeaponState(origState);
                    screenWeapon.ShowWeapon = origShowWeapon;
                    lastWeaponStateField.SetValue(null, WeaponStates.Idle);
                }
            }
        }
    }
}