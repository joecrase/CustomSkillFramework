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
    internal static class ProgressionAndInventoryTicker
    {
        private static readonly FieldInfo discoveredLocationsField =
            typeof(PlayerGPS).GetField("discoveredLocations", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly short[] lastKnownSkillUses = new short[35];
        private static readonly short[] lastKnownSkillValues = new short[35];
        private static readonly HashSet<int> knownDiscoveredBuildingKeys = new HashSet<int>();

        private static PlayerEntity trackedPlayer;
        private static float nextSlowPollTime = 0f;

        private static int lastPlayerLevel = 1;
        private static int lastGoldPieces = 0;
        private static int lastIngredientCount = 0;
        private static int lastPotionCount = 0;
        private static int lastSpellbookCount = 0;
        private static int lastEnchantedItemCount = 0;
        private static int lastWagonItemCount = 0;
        private static int lastGuildCount = 0;
        private static int lastTotalGuildRank = 0;
        private static int lastDiscoveredMapPixelId = -1;
        private static int lastDiscoveredBuildingCount = 0;

        public static void RegisterAll()
        {
            CustomSkillFrameworkMod.LogTrace("ProgressionAndInventoryTicker.RegisterAll: enter.");
            trackedPlayer = null;
            Array.Clear(lastKnownSkillUses, 0, lastKnownSkillUses.Length);
            Array.Clear(lastKnownSkillValues, 0, lastKnownSkillValues.Length);
            knownDiscoveredBuildingKeys.Clear();
            nextSlowPollTime = 0f;
            lastDiscoveredMapPixelId = -1;
            lastDiscoveredBuildingCount = 0;
            CustomSkillFrameworkMod.LogTrace("ProgressionAndInventoryTicker.RegisterAll: exit.");
        }


        internal static void NotifyProgrammaticVanillaTally(DFCareer.Skills skill, short amount)
        {
            if (amount <= 0)
                return;

            int idx = (int)skill;
            if (idx >= 0 && idx < lastKnownSkillUses.Length)
            {
                lastKnownSkillUses[idx] = (short)Mathf.Clamp(
                    lastKnownSkillUses[idx] + amount,
                    0,
                    short.MaxValue
                );
            }
        }

        public static void TickFixedUpdate()
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null || player.SkillUses == null || player.Skills == null)
                return;

            if (!ReferenceEquals(trackedPlayer, player))
            {
                trackedPlayer = player;
                (lastDiscoveredMapPixelId, lastDiscoveredBuildingCount) = GetCurrentLocationDiscoveredBuildingCount();

                Array.Copy(player.SkillUses, lastKnownSkillUses, 35);
                for (int i = 0; i < 35; i++)
                    lastKnownSkillValues[i] = player.Skills.GetPermanentSkillValue(i);

                lastPlayerLevel = player.Level;
                lastGoldPieces = player.GoldPieces;
                lastIngredientCount = CountIngredients(player.Items);
                lastPotionCount = CountPotions(player.Items);
                lastSpellbookCount = player.SpellbookCount();
                lastEnchantedItemCount = CountEnchantedItems(player.Items);
                lastWagonItemCount = CountTotalItems(player.WagonItems);
                SyncCurrentLocationDiscoveredBuildings(emitEvents: false);
                (lastGuildCount, lastTotalGuildRank) = GetGuildTotals();

                nextSlowPollTime = Time.unscaledTime + 0.25f;
                return;
            }

            IUserInterfaceWindow topWindow = DaggerfallUI.UIManager?.TopWindow;

            short[] currentUses = player.SkillUses;
            for (int i = 0; i < 35; i++)
            {
                DFCareer.Skills skill = (DFCareer.Skills)i;

                short currentUse = currentUses[i];
                short previousUse = lastKnownSkillUses[i];
                if (currentUse > previousUse)
                {
                    short delta = (short)(currentUse - previousUse);
                    SkillEventTriggerSystem.FireEvent($"OnVanillaSkill:{skill}", delta);

                    if (skill == DFCareer.Skills.CriticalStrike)
                    {
                        SkillEventTriggerSystem.FireEvent("OnWeaponHit", 1);
                        CombatAttributionTracker.RecordAimedEnemyHit();
                    }
                }
                lastKnownSkillUses[i] = currentUse;

                short currentVal = player.Skills.GetPermanentSkillValue(i);
                short previousVal = lastKnownSkillValues[i];
                if (currentVal > previousVal)
                {
                    short levelDelta = (short)(currentVal - previousVal);
                    SkillEventTriggerSystem.FireEvent("OnVanillaSkillLevelUp", levelDelta);
                    SkillEventTriggerSystem.FireEvent($"OnVanillaSkillLevelUp:{skill}", levelDelta);
                }
                lastKnownSkillValues[i] = currentVal;
            }

            if (player.Level > lastPlayerLevel)
                SkillEventTriggerSystem.FireEvent("OnPlayerLevelUp", (short)(player.Level - lastPlayerLevel));
            lastPlayerLevel = player.Level;

            int curSpells = player.SpellbookCount();
            if (curSpells > lastSpellbookCount && topWindow is DaggerfallSpellMakerWindow)
                SkillEventTriggerSystem.FireEvent("OnSpellCrafted", (short)(curSpells - lastSpellbookCount));
            lastSpellbookCount = curSpells;

            if (player.GoldPieces < lastGoldPieces && topWindow is DaggerfallGuildServiceDonation)
            {
                short donated = (short)Mathf.Clamp(lastGoldPieces - player.GoldPieces, 1, short.MaxValue);
                SkillEventTriggerSystem.FireEvent("OnTempleDonated", donated);
            }
            else if (player.GoldPieces > lastGoldPieces)
            {
                short goldDelta = (short)Mathf.Clamp(player.GoldPieces - lastGoldPieces, 1, short.MaxValue);
                SkillEventTriggerSystem.FireEvent("OnGoldGained", goldDelta);
            }
            lastGoldPieces = player.GoldPieces;

            if (Time.unscaledTime >= nextSlowPollTime)
            {
                nextSlowPollTime = Time.unscaledTime + 0.25f;
                PollInventoryGuildsAndBuildings(player, topWindow);
            }
        }

        private static void PollInventoryGuildsAndBuildings(PlayerEntity player, IUserInterfaceWindow topWindow)
        {
            bool inTradeWindow = topWindow is DaggerfallTradeWindow;

            int currentIngredients = CountIngredients(player.Items);
            if (!inTradeWindow && currentIngredients > lastIngredientCount)
                SkillEventTriggerSystem.FireEvent("OnIngredientCollected", (short)Mathf.Clamp(currentIngredients - lastIngredientCount, 1, short.MaxValue));
            lastIngredientCount = currentIngredients;

            int currentPotions = CountPotions(player.Items);
            if (!inTradeWindow && currentPotions > lastPotionCount)
                SkillEventTriggerSystem.FireEvent("OnPotionBrewed", (short)Mathf.Clamp(currentPotions - lastPotionCount, 1, short.MaxValue));
            lastPotionCount = currentPotions;

            int curEnchanted = CountEnchantedItems(player.Items);
            if (curEnchanted > lastEnchantedItemCount && topWindow is DaggerfallItemMakerWindow)
                SkillEventTriggerSystem.FireEvent("OnItemEnchanted", (short)(curEnchanted - lastEnchantedItemCount));
            lastEnchantedItemCount = curEnchanted;

            int currentWagonItems = CountTotalItems(player.WagonItems);
            if (currentWagonItems > lastWagonItemCount)
                SkillEventTriggerSystem.FireEvent("OnWagonStored", (short)Mathf.Clamp(currentWagonItems - lastWagonItemCount, 1, short.MaxValue));
            lastWagonItemCount = currentWagonItems;

            (int curGuilds, int curTotalRank) = GetGuildTotals();
            if (curGuilds > lastGuildCount)
                SkillEventTriggerSystem.FireEvent("OnGuildJoined", (short)(curGuilds - lastGuildCount));
            if (curTotalRank > lastTotalGuildRank)
                SkillEventTriggerSystem.FireEvent("OnGuildRankUp", (short)(curTotalRank - lastTotalGuildRank));
            lastGuildCount = curGuilds;
            lastTotalGuildRank = curTotalRank;

            SyncCurrentLocationDiscoveredBuildings(emitEvents: true);
            (int curMapPixelId, int curDiscoveredBuildings) = GetCurrentLocationDiscoveredBuildingCount();
            if (curMapPixelId != -1 && curMapPixelId == lastDiscoveredMapPixelId && curDiscoveredBuildings > lastDiscoveredBuildingCount)
                SkillEventTriggerSystem.FireEvent("OnBuildingDiscovered", (short)Mathf.Clamp(curDiscoveredBuildings - lastDiscoveredBuildingCount, 1, short.MaxValue));
            lastDiscoveredMapPixelId = curMapPixelId;
            lastDiscoveredBuildingCount = curDiscoveredBuildings;
        }

        private static int CountIngredients(ItemCollection items)
        {
            if (items == null) return 0;
            int total = 0;
            for (int i = 0; i < items.Count; i++)
            {
                DaggerfallUnityItem item = items.GetItem(i);
                if (item != null && item.IsIngredient) total += Mathf.Max(1, item.stackCount);
            }
            return total;
        }

        private static int CountPotions(ItemCollection items)
        {
            if (items == null) return 0;
            int total = 0;
            for (int i = 0; i < items.Count; i++)
            {
                DaggerfallUnityItem item = items.GetItem(i);
                if (item != null && item.IsPotion) total += Mathf.Max(1, item.stackCount);
            }
            return total;
        }
        private static int CountEnchantedItems(ItemCollection items)
        {
            if (items == null) return 0;
            int total = 0;
            for (int i = 0; i < items.Count; i++)
            {
                DaggerfallUnityItem item = items.GetItem(i);
                if (item != null && item.IsEnchanted) total++;
            }
            return total;
        }
        private static int CountTotalItems(ItemCollection items)
        {
            if (items == null) return 0;
            int total = 0;
            for (int i = 0; i < items.Count; i++)
            {
                DaggerfallUnityItem item = items.GetItem(i);
                if (item != null) total += Mathf.Max(1, item.stackCount);
            }
            return total;
        }
        private static (int count, int totalRank) GetGuildTotals()
        {
            GuildManager gm = GameManager.Instance?.GuildManager;
            var memberships = gm?.GetMemberships();
            if (memberships == null) return (0, 0);
            int rankSum = 0;
            for (int i = 0; i < memberships.Count; i++)
                if (memberships[i] != null) rankSum += Mathf.Max(0, memberships[i].Rank);
            return (memberships.Count, rankSum);
        }
        private static (int mapPixelId, int count) GetCurrentLocationDiscoveredBuildingCount()
        {
            PlayerGPS gps = GameManager.Instance?.PlayerGPS;
            if (gps == null || !gps.HasCurrentLocation || !gps.CurrentLocation.Loaded)
                return (-1, 0);
            int mapPixelId = MapsFile.GetMapPixelIDFromLongitudeLatitude(
            (int)gps.CurrentLocation.MapTableData.Longitude,
            gps.CurrentLocation.MapTableData.Latitude);
            var discoveryData = discoveredLocationsField?.GetValue(gps) as Dictionary<int, PlayerGPS.DiscoveredLocation>;
            if (discoveryData != null &&
            discoveryData.TryGetValue(mapPixelId, out PlayerGPS.DiscoveredLocation loc) &&
            loc.discoveredBuildings != null)
            {
                return (mapPixelId, loc.discoveredBuildings.Count);
            }
            return (mapPixelId, 0);
        }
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
            (int)gps.CurrentLocation.MapTableData.Longitude,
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
                    SkillEventTriggerSystem.FireEvent("OnBuildingDiscovered", 1);
                    SkillEventTriggerSystem.FireEvent($"OnBuildingDiscovered:{db.buildingType}", 1);
                }
            }
        }
    }
}