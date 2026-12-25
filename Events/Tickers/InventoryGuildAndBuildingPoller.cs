using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    /// <summary>
    /// Periodically polls player/wagon inventory deltas (ingredients, potions, enchanted items,
    /// wagon storage), guild membership/rank totals, active scene enemy armor sync, and
    /// <see cref="PlayerGPS"/> building discoveries.
    /// </summary>
    /// <seealso cref="ProgressionAndInventoryTicker"/>
    internal static class InventoryGuildAndBuildingPoller
    {
        private static readonly FieldInfo discoveredLocationsField =
            typeof(PlayerGPS).GetField("discoveredLocations", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly HashSet<int> knownDiscoveredBuildingKeys = new HashSet<int>();

        private static int lastIngredientCount = 0;
        private static int lastPotionCount = 0;
        private static int lastEnchantedItemCount = 0;
        private static int lastWagonItemCount = 0;
        private static int lastGuildCount = 0;
        private static int lastTotalGuildRank = 0;
        private static int lastDiscoveredMapPixelId = -1;

        /// <summary>
        /// Resets all cached inventory counts, guild totals, and discovered building keys.
        /// </summary>
        internal static void Reset()
        {
            CustomSkillFrameworkMod.LogTrace("InventoryGuildAndBuildingPoller.Reset: enter.");
            knownDiscoveredBuildingKeys.Clear();
            lastIngredientCount = 0;
            lastPotionCount = 0;
            lastEnchantedItemCount = 0;
            lastWagonItemCount = 0;
            lastGuildCount = 0;
            lastTotalGuildRank = 0;
            lastDiscoveredMapPixelId = -1;
            CustomSkillFrameworkMod.LogTrace("InventoryGuildAndBuildingPoller.Reset: exit.");
        }

        /// <summary>
        /// Captures baseline inventory, guild, and current-location building counts for
        /// <paramref name="player"/> without firing startup events.
        /// </summary>
        /// <param name="player">The active <see cref="PlayerEntity"/>.</param>
        internal static void Initialize(PlayerEntity player)
        {
            if (player == null)
                return;

            CustomSkillFrameworkMod.LogTrace("InventoryGuildAndBuildingPoller.Initialize: snapshotting inventory, guilds, and location buildings.");
            lastIngredientCount = CountIngredients(player.Items);
            lastPotionCount = CountPotions(player.Items);
            lastEnchantedItemCount = CountEnchantedItems(player.Items);
            lastWagonItemCount = CountTotalItems(player.WagonItems);
            (lastGuildCount, lastTotalGuildRank) = GetGuildTotals();
            SyncCurrentLocationDiscoveredBuildings(emitEvents: false);
        }

        /// <summary>
        /// Evaluates slow-poll inventory, guild, building discovery, and scene enemy armor updates.
        /// </summary>
        /// <param name="player">The active <see cref="PlayerEntity"/>.</param>
        /// <param name="topWindow">The active top UI window, if any.</param>
        internal static void Poll(PlayerEntity player, IUserInterfaceWindow topWindow)
        {
            if (player == null)
                return;

            PollInventoryChanges(player, topWindow);
            PollGuildChanges();
            SyncCurrentLocationDiscoveredBuildings(emitEvents: true);
            CustomMaterialEntityArmorSync.SyncActiveSceneEnemies();
        }

        /// <summary>
        /// Diffs ingredient, potion, enchanted item, and wagon item counts against cached baselines.
        /// </summary>
        private static void PollInventoryChanges(PlayerEntity player, IUserInterfaceWindow topWindow)
        {
            // Suppress ingredient/potion collection triggers while buying/selling in a trade window
            bool inTradeWindow = topWindow is DaggerfallTradeWindow;

            int currentIngredients = CountIngredients(player.Items);
            if (!inTradeWindow && currentIngredients > lastIngredientCount)
                FireClampedPositiveDelta(EventTriggerKeys.ON_INGREDIENT_COLLECTED, currentIngredients - lastIngredientCount);
            lastIngredientCount = currentIngredients;

            int currentPotions = CountPotions(player.Items);
            if (!inTradeWindow && currentPotions > lastPotionCount)
                FireClampedPositiveDelta(EventTriggerKeys.ON_POTION_BREWED, currentPotions - lastPotionCount);
            lastPotionCount = currentPotions;

            int curEnchanted = CountEnchantedItems(player.Items);
            if (curEnchanted > lastEnchantedItemCount && topWindow is DaggerfallItemMakerWindow)
                FireClampedPositiveDelta(EventTriggerKeys.ON_ITEM_ENCHANTED, curEnchanted - lastEnchantedItemCount);
            lastEnchantedItemCount = curEnchanted;

            int currentWagonItems = CountTotalItems(player.WagonItems);
            if (currentWagonItems > lastWagonItemCount)
                FireClampedPositiveDelta(EventTriggerKeys.ON_WAGON_STORED, currentWagonItems - lastWagonItemCount);
            lastWagonItemCount = currentWagonItems;
        }

        /// <summary>
        /// Clamps a positive integer delta into <c>[1, short.MaxValue]</c> and dispatches <paramref name="eventKey"/>.
        /// </summary>
        private static void FireClampedPositiveDelta(string eventKey, int delta)
        {
            short amount = (short)Mathf.Clamp(delta, 1, short.MaxValue);
            SkillEventTriggerSystem.FireEvent(eventKey, amount);
        }

        /// <summary>
        /// Diffs active guild membership counts and summed guild ranks against cached baselines.
        /// </summary>
        private static void PollGuildChanges()
        {
            (int curGuilds, int curTotalRank) = GetGuildTotals();
            if (curGuilds > lastGuildCount)
                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_GUILD_JOINED, (short)(curGuilds - lastGuildCount));
            if (curTotalRank > lastTotalGuildRank)
                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_GUILD_RANK_UP, (short)(curTotalRank - lastTotalGuildRank));
            lastGuildCount = curGuilds;
            lastTotalGuildRank = curTotalRank;
        }

        private static int CountIngredients(ItemCollection items)
        {
            return CountMatchingItems(items, item => item.IsIngredient ? Mathf.Max(1, item.stackCount) : 0);
        }

        private static int CountPotions(ItemCollection items)
        {
            return CountMatchingItems(items, item => item.IsPotion ? Mathf.Max(1, item.stackCount) : 0);
        }

        private static int CountEnchantedItems(ItemCollection items)
        {
            return CountMatchingItems(items, item => item.IsEnchanted ? 1 : 0);
        }

        private static int CountTotalItems(ItemCollection items)
        {
            return CountMatchingItems(items, item => Mathf.Max(1, item.stackCount));
        }

        /// <summary>
        /// Sums <paramref name="weightSelector"/> across all non-null items in <paramref name="items"/>.
        /// </summary>
        private static int CountMatchingItems(ItemCollection items, Func<DaggerfallUnityItem, int> weightSelector)
        {
            if (items == null)
                return 0;

            int total = 0;
            for (int i = 0; i < items.Count; i++)
            {
                DaggerfallUnityItem item = items.GetItem(i);
                if (item != null)
                    total += weightSelector(item);
            }
            return total;
        }

        private static (int count, int totalRank) GetGuildTotals()
        {
            GuildManager gm = GameManager.Instance?.GuildManager;
            var memberships = gm?.GetMemberships();
            if (memberships == null)
                return (0, 0);

            int rankSum = 0;
            for (int i = 0; i < memberships.Count; i++)
            {
                if (memberships[i] != null)
                    rankSum += Mathf.Max(0, memberships[i].Rank);
            }
            return (memberships.Count, rankSum);
        }

        /// <summary>
        /// Synchronizes <see cref="knownDiscoveredBuildingKeys"/> for the current map pixel and
        /// optionally emits <c>OnBuildingDiscovered</c> events for newly revealed buildings.
        /// </summary>
        private static void SyncCurrentLocationDiscoveredBuildings(bool emitEvents)
        {
            PlayerGPS gps = GameManager.Instance?.PlayerGPS;
            if (gps == null || !gps.HasCurrentLocation || !gps.CurrentLocation.Loaded)
            {
                lastDiscoveredMapPixelId = -1;
                knownDiscoveredBuildingKeys.Clear();
                return;
            }

            int mapPixelId = MapsFile.GetMapPixelIDFromLongitudeLatitude(
                gps.CurrentLocation.MapTableData.Longitude,
                gps.CurrentLocation.MapTableData.Latitude);
            if (mapPixelId != lastDiscoveredMapPixelId)
            {
                lastDiscoveredMapPixelId = mapPixelId;
                knownDiscoveredBuildingKeys.Clear();
                emitEvents = false;
            }

            var discoveryData = discoveredLocationsField?.GetValue(gps) as Dictionary<int, PlayerGPS.DiscoveredLocation>;
            if (discoveryData == null ||
                !discoveryData.TryGetValue(mapPixelId, out PlayerGPS.DiscoveredLocation loc) ||
                loc.discoveredBuildings == null)
            {
                return;
            }

            foreach (var kvp in loc.discoveredBuildings)
            {
                if (knownDiscoveredBuildingKeys.Add(kvp.Key) && emitEvents)
                {
                    PlayerGPS.DiscoveredBuilding db = kvp.Value;
                    SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_BUILDING_DISCOVERED, 1);
                    SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_BUILDING_DISCOVERED}:{db.buildingType}", 1);
                }
            }
        }
    }
}