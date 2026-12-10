using System;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;

namespace CustomSkillFramework
{
    internal static class PlayerActivityAndVitalsTicker
    {
        private static readonly ulong[] lastEquipUids = new ulong[ItemEquipTable.EquipTableLength];

        private static PlayerEntity trackedPlayer;
        private static EntityEffectManager trackedEffectManager;

        private static uint lastTavernTime = 0;
        private static int lastDiseaseCount = 0;
        private static int lastPoisonCount = 0;
        private static int lastRentedRoomCount = 0;
        private static ulong lastRentedRoomMaxExpiry = 0;
        private static ulong lastLightSourceUid = 0;

        private static bool wasResting = false;
        private static bool wasLoitering = false;
        private static bool wasInPrison = false;
        private static bool wasInBeastForm = false;
        private static bool wasVampire = false;
        private static bool wasLycanthrope = false;
        private static ulong restStartWorldSeconds = 0;

        private static uint lastTrackedGameMinute = 0;

        public static void RegisterAll()
        {
            CustomSkillFrameworkMod.LogTrace("PlayerActivityAndVitalsTicker.RegisterAll: enter.");
            UnhookPlayerEvents();
            Array.Clear(lastEquipUids, 0, lastEquipUids.Length);
            lastTavernTime = 0;
            lastDiseaseCount = 0;
            lastPoisonCount = 0;
            lastRentedRoomCount = 0;
            lastRentedRoomMaxExpiry = 0;
            lastLightSourceUid = 0;
            wasResting = false;
            wasLoitering = false;
            wasInPrison = false;
            wasInBeastForm = false;
            wasVampire = false;
            wasLycanthrope = false;
            restStartWorldSeconds = 0;
            lastTrackedGameMinute = 0;
            CustomSkillFrameworkMod.LogTrace("PlayerActivityAndVitalsTicker.RegisterAll: exit.");
        }


        public static void TickUpdate()
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return;

            if (!ReferenceEquals(trackedPlayer, player))
            {
                UnhookPlayerEvents();
                trackedPlayer = player;
                trackedPlayer.OnCrimeUpdate += HandlePlayerCrimeUpdate;
                trackedPlayer.OnExhausted += HandlePlayerExhausted;
                trackedPlayer.OnDeath += HandlePlayerDeath;
                trackedPlayer.OnMagickaDepleted += HandlePlayerMagickaDepleted;

                trackedEffectManager = GameManager.Instance?.PlayerEntityBehaviour?.GetComponent<EntityEffectManager>();
                if (trackedEffectManager != null)
                {
                    trackedEffectManager.OnCastReadySpell += HandlePlayerCastSpell;
                    trackedEffectManager.OnAssignBundle += HandlePlayerAssignBundle;
                    lastDiseaseCount = trackedEffectManager.DiseaseCount;
                    lastPoisonCount = trackedEffectManager.PoisonCount;
                    wasVampire = trackedEffectManager.HasVampirism();
                    wasLycanthrope = trackedEffectManager.HasLycanthropy();
                }

                SnapshotEquipTable(player.ItemEquipTable);
                lastLightSourceUid = player.LightSource != null ? player.LightSource.UID : 0;
                lastTavernTime = player.LastTimePlayerAteOrDrankAtTavern;
                (lastRentedRoomCount, lastRentedRoomMaxExpiry) = GetRentedRoomTotals(player);

                wasResting = player.IsResting;
                wasLoitering = player.IsLoitering;
                wasInPrison = player.InPrison;
                wasInBeastForm = player.IsInBeastForm;

                lastTrackedGameMinute = GetCurrentGameMinute();
                return;
            }

            if (trackedEffectManager != null)
            {
                int curDiseases = trackedEffectManager.DiseaseCount;
                if (curDiseases < lastDiseaseCount)
                    SkillEventTriggerSystem.FireEvent("OnDiseaseCured", (short)(lastDiseaseCount - curDiseases));
                lastDiseaseCount = curDiseases;

                int curPoisons = trackedEffectManager.PoisonCount;
                if (curPoisons < lastPoisonCount)
                    SkillEventTriggerSystem.FireEvent("OnPoisonCured", (short)(lastPoisonCount - curPoisons));
                lastPoisonCount = curPoisons;

                bool curVampire = trackedEffectManager.HasVampirism();
                if (curVampire && !wasVampire)
                    SkillEventTriggerSystem.FireEvent("OnVampirismContracted", 1);
                else if (!curVampire && wasVampire)
                    SkillEventTriggerSystem.FireEvent("OnVampirismCured", 1);
                wasVampire = curVampire;

                bool curLycanthrope = trackedEffectManager.HasLycanthropy();
                if (curLycanthrope && !wasLycanthrope)
                    SkillEventTriggerSystem.FireEvent("OnLycanthropyContracted", 1);
                else if (!curLycanthrope && wasLycanthrope)
                    SkillEventTriggerSystem.FireEvent("OnLycanthropyCured", 1);
                wasLycanthrope = curLycanthrope;
            }

            if (player.ItemEquipTable?.EquipTable != null)
            {
                DaggerfallUnityItem[] eqTable = player.ItemEquipTable.EquipTable;
                int len = Mathf.Min(eqTable.Length, lastEquipUids.Length);
                for (int i = 0; i < len; i++)
                {
                    DaggerfallUnityItem equippedItem = eqTable[i];
                    ulong curUid = equippedItem != null ? equippedItem.UID : 0;
                    ulong prevUid = lastEquipUids[i];
                    if (curUid != prevUid)
                    {
                        if (prevUid != 0)
                            SkillEventTriggerSystem.FireEvent("OnItemUnequipped", 1);
                        if (curUid != 0 && equippedItem != null)
                        {
                            EquipSlots slot = (EquipSlots)i;
                            SkillEventTriggerSystem.FireEvent("OnItemEquipped", 1);
                            SkillEventTriggerSystem.FireEvent($"OnItemEquipped:{equippedItem.ItemGroup}", 1);
                            SkillEventTriggerSystem.FireEvent($"OnEquipSlotFilled:{slot}", 1);
                            if (equippedItem.IsShield)
                                SkillEventTriggerSystem.FireEvent("OnShieldEquipped", 1);
                        }
                        lastEquipUids[i] = curUid;
                    }
                }
            }

            ulong curLightUid = player.LightSource != null ? player.LightSource.UID : 0;
            if (curLightUid != 0 && curLightUid != lastLightSourceUid)
                SkillEventTriggerSystem.FireEvent("OnLightSourceLit", 1);
            lastLightSourceUid = curLightUid;

            if (player.InPrison && !wasInPrison)
                SkillEventTriggerSystem.FireEvent("OnImprisoned", 1);
            wasInPrison = player.InPrison;

            if (player.IsInBeastForm && !wasInBeastForm)
                SkillEventTriggerSystem.FireEvent("OnBeastFormTransformed", 1);
            wasInBeastForm = player.IsInBeastForm;

            if (player.LastTimePlayerAteOrDrankAtTavern > lastTavernTime)
            {
                lastTavernTime = player.LastTimePlayerAteOrDrankAtTavern;
                SkillEventTriggerSystem.FireEvent("OnTavernEatOrDrink", 1);
            }

            (int curRooms, ulong curMaxExpiry) = GetRentedRoomTotals(player);
            if (curRooms > lastRentedRoomCount || curMaxExpiry > lastRentedRoomMaxExpiry)
                SkillEventTriggerSystem.FireEvent("OnRoomRented", 1);
            lastRentedRoomCount = curRooms;
            lastRentedRoomMaxExpiry = curMaxExpiry;

            ulong nowSeconds = DaggerfallUnity.Instance?.WorldTime?.Now?.ToSeconds() ?? 0;
            if (player.IsResting && !wasResting)
            {
                wasResting = true;
                restStartWorldSeconds = nowSeconds;
            }
            else if (!player.IsResting && wasResting)
            {
                wasResting = false;
                short hoursRested = (short)Mathf.Max(1, Mathf.RoundToInt((nowSeconds - restStartWorldSeconds) / 3600f));
                SkillEventTriggerSystem.FireEvent("OnRestCompleted", hoursRested);
            }

            if (player.IsLoitering && !wasLoitering)
            {
                wasLoitering = true;
                restStartWorldSeconds = nowSeconds;
            }
            else if (!player.IsLoitering && wasLoitering)
            {
                wasLoitering = false;
                short hoursLoitered = (short)Mathf.Max(1, Mathf.RoundToInt((nowSeconds - restStartWorldSeconds) / 3600f));
                SkillEventTriggerSystem.FireEvent("OnLoiterCompleted", hoursLoitered);
            }

            UpdateMinuteActivityBuckets(player);
        }

        private static void UpdateMinuteActivityBuckets(PlayerEntity player)
        {
            uint currentGameMinute = GetCurrentGameMinute();
            if (currentGameMinute == 0 || currentGameMinute == lastTrackedGameMinute)
                return;

            uint minuteDelta = currentGameMinute > lastTrackedGameMinute ? (currentGameMinute - lastTrackedGameMinute) : 0;
            lastTrackedGameMinute = currentGameMinute;

            if (minuteDelta == 0 || minuteDelta > 2 || player.IsResting || player.IsLoitering)
                return;

            PlayerEnterExit enterExit = GameManager.Instance?.PlayerEnterExit;
            PlayerMotor motor = GameManager.Instance?.PlayerMotor;
            bool isInside = enterExit?.IsPlayerInside ?? false;
            bool inLocationRect = GameManager.Instance?.PlayerGPS?.IsPlayerInLocationRect ?? false;
            TransportManager transportMgr = GameManager.Instance?.TransportManager;
            TransportModes transport = transportMgr?.TransportMode ?? TransportModes.Foot;
            bool onShip = transport == TransportModes.Ship || (transportMgr != null && transportMgr.IsOnShip());
            bool isMoving = !(motor?.IsStandingStill ?? true);
            bool isWildernessTraveling = !isInside && !inLocationRect && !onShip && isMoving;
            bool isSwimming = (enterExit?.IsPlayerSwimming ?? false) || (motor?.IsSwimming ?? false);
            bool isSubmerged = enterExit?.IsPlayerSubmerged ?? false;
            bool isClimbing = GameManager.Instance?.ClimbingMotor?.IsClimbing ?? false;
            bool isLevitating = motor?.IsLevitating ?? false;
            bool isCrouching = (motor?.IsCrouching ?? false) && isMoving;
            if (isWildernessTraveling)
                SkillEventTriggerSystem.FireEvent("OnWildernessTravelMinute", 1);
            if (transport == TransportModes.Horse || transport == TransportModes.Cart)
                SkillEventTriggerSystem.FireEvent("OnRidingMinute", 1);
            if (onShip)
                SkillEventTriggerSystem.FireEvent("OnSailingMinute", 1);
            if (isSwimming)
                SkillEventTriggerSystem.FireEvent("OnSwimmingMinute", 1);
            if (isSubmerged)
                SkillEventTriggerSystem.FireEvent("OnSubmergedMinute", 1);
            if (isClimbing)
                SkillEventTriggerSystem.FireEvent("OnClimbingMinute", 1);
            if (isLevitating)
                SkillEventTriggerSystem.FireEvent("OnLevitatingMinute", 1);
            if (isCrouching)
                SkillEventTriggerSystem.FireEvent("OnCrouchingMinute", 1);
        }
        private static void UnhookPlayerEvents()
        {
            if (trackedPlayer != null)
            {
                trackedPlayer.OnCrimeUpdate -= HandlePlayerCrimeUpdate;
                trackedPlayer.OnExhausted -= HandlePlayerExhausted;
                trackedPlayer.OnDeath -= HandlePlayerDeath;
                trackedPlayer.OnMagickaDepleted -= HandlePlayerMagickaDepleted;
                trackedPlayer = null;
            }
            if (trackedEffectManager != null)
            {
                trackedEffectManager.OnCastReadySpell -= HandlePlayerCastSpell;
                trackedEffectManager.OnAssignBundle -= HandlePlayerAssignBundle;
                trackedEffectManager = null;
            }
        }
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
        private static uint GetCurrentGameMinute()
        {
            return DaggerfallUnity.Instance?.WorldTime?.DaggerfallDateTime?.ToClassicDaggerfallTime() ?? 0;
        }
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
        private static void HandlePlayerCrimeUpdate(PlayerEntity.Crimes crime)
        {
            if (crime == PlayerEntity.Crimes.None)
                return;
            SkillEventTriggerSystem.FireEvent("OnCrimeCommitted", 1);
            SkillEventTriggerSystem.FireEvent($"OnCrime:{crime}", 1);
        }
        private static void HandlePlayerExhausted(DaggerfallEntity entity) => SkillEventTriggerSystem.FireEvent("OnExhausted", 1);
        private static void HandlePlayerDeath(DaggerfallEntity entity) => SkillEventTriggerSystem.FireEvent("OnPlayerDeath", 1);
        private static void HandlePlayerMagickaDepleted(DaggerfallEntity entity) => SkillEventTriggerSystem.FireEvent("OnMagickaDepleted", 1);
        private static void HandlePlayerCastSpell(EntityEffectBundle spell) => SkillEventTriggerSystem.FireEvent("OnSpellCast", 1);
        private static void HandlePlayerAssignBundle(LiveEffectBundle bundleAdded)
        {
            if (bundleAdded == null)
                return;
            switch (bundleAdded.bundleType)
            {
                case BundleTypes.Potion:
                    SkillEventTriggerSystem.FireEvent("OnPotionDrunk", 1);
                    break;
                case BundleTypes.Disease:
                    SkillEventTriggerSystem.FireEvent("OnDiseaseContracted", 1);
                    break;
                case BundleTypes.Poison:
                    SkillEventTriggerSystem.FireEvent("OnPoisoned", 1);
                    break;
            }
        }
    }
}