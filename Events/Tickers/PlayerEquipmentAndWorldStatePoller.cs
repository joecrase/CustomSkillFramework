using System;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Polls player equipment slot changes, lit light sources, imprisonment, beast-form
    /// transformations, tavern meals, room rentals, and rest/loiter completion events.
    /// </summary>
    /// <seealso cref="PlayerActivityAndVitalsTicker"/>
    /// <seealso cref="PlayerMinuteActivityPoller"/>
    internal static class PlayerEquipmentAndWorldStatePoller
    {
        private static readonly ulong[] lastEquipUids = new ulong[ItemEquipTable.EquipTableLength];

        private static uint lastTavernTime = 0;
        private static int lastRentedRoomCount = 0;
        private static ulong lastRentedRoomMaxExpiry = 0;
        private static ulong lastLightSourceUid = 0;

        private static bool wasResting = false;
        private static bool wasLoitering = false;
        private static bool wasInPrison = false;
        private static bool wasInBeastForm = false;
        private static ulong restStartWorldSeconds = 0;
        private static ulong loiterStartWorldSeconds = 0;

        /// <summary>
        /// Clears all cached equipment UIDs and world-state flags to their default values.
        /// </summary>
        internal static void Reset()
        {
            Array.Clear(lastEquipUids, 0, lastEquipUids.Length);
            lastTavernTime = 0;
            lastRentedRoomCount = 0;
            lastRentedRoomMaxExpiry = 0;
            lastLightSourceUid = 0;
            wasResting = false;
            wasLoitering = false;
            wasInPrison = false;
            wasInBeastForm = false;
            restStartWorldSeconds = 0;
            loiterStartWorldSeconds = 0;
        }

        /// <summary>
        /// Captures the baseline equipment table and world-state flags for <paramref name="player"/>
        /// without firing spurious startup events.
        /// </summary>
        /// <param name="player">The active <see cref="PlayerEntity"/>.</param>
        internal static void Initialize(PlayerEntity player)
        {
            if (player == null)
                return;

            SnapshotEquipTable(player.ItemEquipTable);
            lastLightSourceUid = player.LightSource != null ? player.LightSource.UID : 0;
            lastTavernTime = player.LastTimePlayerAteOrDrankAtTavern;
            (lastRentedRoomCount, lastRentedRoomMaxExpiry) = GetRentedRoomTotals(player);

            wasResting = player.IsResting;
            wasLoitering = player.IsLoitering;
            wasInPrison = player.InPrison;
            wasInBeastForm = player.IsInBeastForm;
            restStartWorldSeconds = 0;
            loiterStartWorldSeconds = 0;
        }

        /// <summary>
        /// Evaluates equipment slot diffs and world-state transitions for <paramref name="player"/>,
        /// firing corresponding <see cref="SkillEventTriggerSystem"/> events on any change.
        /// </summary>
        /// <param name="player">The active <see cref="PlayerEntity"/>.</param>
        internal static void Poll(PlayerEntity player)
        {
            if (player == null)
                return;

            PollEquipmentTableChanges(player.ItemEquipTable);
            PollLightSourceAndSocialStates(player);
            PollRestAndLoiterCompletion(player);
        }

        /// <summary>
        /// Diffs each slot in <paramref name="equipTable"/> against <see cref="lastEquipUids"/> and
        /// fires unequip/equip/slot/shield events when an item UID changes.
        /// </summary>
        private static void PollEquipmentTableChanges(ItemEquipTable equipTable)
        {
            if (equipTable?.EquipTable == null)
                return;

            DaggerfallUnityItem[] eqTable = equipTable.EquipTable;
            int len = Mathf.Min(eqTable.Length, lastEquipUids.Length);
            for (int i = 0; i < len; i++)
            {
                DaggerfallUnityItem equippedItem = eqTable[i];
                ulong curUid = equippedItem != null ? equippedItem.UID : 0;
                ulong prevUid = lastEquipUids[i];
                if (curUid == prevUid)
                    continue;

                if (prevUid != 0)
                    SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_ITEM_UNEQUIPPED, 1);

                if (curUid != 0 && equippedItem != null)
                {
                    EquipSlots slot = (EquipSlots)i;
                    SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_ITEM_EQUIPPED, 1);
                    SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_ITEM_EQUIPPED}:{equippedItem.ItemGroup}", 1);
                    SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_EQUIP_SLOT_FILLED}:{slot}", 1);
                    if (equippedItem.IsShield)
                        SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_SHIELD_EQUIPPED, 1);
                }

                lastEquipUids[i] = curUid;
            }
        }

        /// <summary>
        /// Polls lit light sources, imprisonment, beast-form shifts, tavern consumption, and room rentals.
        /// </summary>
        private static void PollLightSourceAndSocialStates(PlayerEntity player)
        {
            ulong curLightUid = player.LightSource != null ? player.LightSource.UID : 0;
            if (curLightUid != 0 && curLightUid != lastLightSourceUid)
                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_LIGHT_SOURCE_LIT, 1);
            lastLightSourceUid = curLightUid;

            if (player.InPrison && !wasInPrison)
                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_IMPRISONED, 1);
            wasInPrison = player.InPrison;

            if (player.IsInBeastForm && !wasInBeastForm)
                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_BEAST_FORM_TRANSFORMED, 1);
            wasInBeastForm = player.IsInBeastForm;

            if (player.LastTimePlayerAteOrDrankAtTavern > lastTavernTime)
            {
                lastTavernTime = player.LastTimePlayerAteOrDrankAtTavern;
                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_TAVERN_EAT_OR_DRINK, 1);
            }

            (int curRooms, ulong curMaxExpiry) = GetRentedRoomTotals(player);
            if (curRooms > lastRentedRoomCount || curMaxExpiry > lastRentedRoomMaxExpiry)
                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_ROOM_RENTED, 1);
            lastRentedRoomCount = curRooms;
            lastRentedRoomMaxExpiry = curMaxExpiry;
        }

        /// <summary>
        /// Tracks rest and loiter start timestamps and fires <c>OnRestCompleted</c> /
        /// <c>OnLoiterCompleted</c> with elapsed game hours when the player finishes.
        /// </summary>
        private static void PollRestAndLoiterCompletion(PlayerEntity player)
        {
            ulong nowSeconds = DaggerfallUnity.Instance?.WorldTime?.Now?.ToSeconds() ?? 0;
            if (player.IsResting && !wasResting)
            {
                wasResting = true;
                restStartWorldSeconds = nowSeconds;
            }
            else if (!player.IsResting && wasResting)
            {
                wasResting = false;
                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_REST_COMPLETED, ComputeElapsedHours(restStartWorldSeconds, nowSeconds));
            }

            if (player.IsLoitering && !wasLoitering)
            {
                wasLoitering = true;
                loiterStartWorldSeconds = nowSeconds;
            }
            else if (!player.IsLoitering && wasLoitering)
            {
                wasLoitering = false;
                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_LOITER_COMPLETED, ComputeElapsedHours(loiterStartWorldSeconds, nowSeconds));
            }
        }

        /// <summary>
        /// Converts a world-time duration in seconds into rounded positive hours (minimum 1).
        /// </summary>
        private static short ComputeElapsedHours(ulong startSeconds, ulong endSeconds)
        {
            ulong elapsed = endSeconds >= startSeconds ? (endSeconds - startSeconds) : 0;
            return (short)Mathf.Max(1, Mathf.RoundToInt(elapsed / 3600f));
        }

        /// <summary>
        /// Copies all currently equipped item UIDs from <paramref name="table"/> into <see cref="lastEquipUids"/>.
        /// </summary>
        private static void SnapshotEquipTable(ItemEquipTable table)
        {
            Array.Clear(lastEquipUids, 0, lastEquipUids.Length);
            if (table?.EquipTable == null)
                return;

            int len = Mathf.Min(table.EquipTable.Length, lastEquipUids.Length);
            for (int i = 0; i < len; i++)
            {
                if (table.EquipTable[i] != null)
                    lastEquipUids[i] = table.EquipTable[i].UID;
            }
        }

        /// <summary>
        /// Computes the active rented room count and latest expiry timestamp on <paramref name="player"/>.
        /// </summary>
        private static (int count, ulong maxExpiry) GetRentedRoomTotals(PlayerEntity player)
        {
            if (player?.RentedRooms == null)
                return (0, 0);

            ulong maxExp = 0;
            for (int i = 0; i < player.RentedRooms.Count; i++)
            {
                if (player.RentedRooms[i].expiryTime > maxExp)
                    maxExp = player.RentedRooms[i].expiryTime;
            }
            return (player.RentedRooms.Count, maxExp);
        }
    }
}
