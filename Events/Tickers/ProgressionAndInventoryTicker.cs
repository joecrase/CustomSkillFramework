using System;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tracks fixed-update player progression deltas (vanilla skill tallies, vanilla skill level-ups,
    /// player level-ups, crafted spells, gold gains, and temple donations) and schedules periodic
    /// slow-poll checks via <see cref="InventoryGuildAndBuildingPoller"/>.
    /// </summary>
    /// <seealso cref="InventoryGuildAndBuildingPoller"/>
    /// <seealso cref="PlayerActivityAndVitalsTicker"/>
    internal static class ProgressionAndInventoryTicker
    {
        private const int VanillaSkillCount = 35;
        private const float SlowPollIntervalSeconds = 0.25f;

        private static readonly short[] lastKnownSkillUses = new short[VanillaSkillCount];
        private static readonly short[] lastKnownSkillValues = new short[VanillaSkillCount];

        private static PlayerEntity trackedPlayer;
        private static float nextSlowPollTime = 0f;

        private static int lastPlayerLevel = 1;
        private static int lastGoldPieces = 0;
        private static int lastSpellbookCount = 0;

        /// <summary>
        /// Clears all cached skill-use/level baselines, resets <see cref="InventoryGuildAndBuildingPoller"/>,
        /// and resets equipment visual tracking.
        /// </summary>
        public static void RegisterAll()
        {
            CustomSkillFrameworkMod.LogTrace("ProgressionAndInventoryTicker.RegisterAll: enter.");
            trackedPlayer = null;
            Array.Clear(lastKnownSkillUses, 0, lastKnownSkillUses.Length);
            Array.Clear(lastKnownSkillValues, 0, lastKnownSkillValues.Length);
            nextSlowPollTime = 0f;
            lastPlayerLevel = 1;
            lastGoldPieces = 0;
            lastSpellbookCount = 0;
            InventoryGuildAndBuildingPoller.Reset();
            CustomMaterialInventoryUiHook.ResetEquipTracking();
            CustomSkillFrameworkMod.LogTrace("ProgressionAndInventoryTicker.RegisterAll: exit.");
        }

        /// <summary>
        /// Advances <see cref="lastKnownSkillUses"/> when CSF or a third-party mod programmatically
        /// adds uses to <paramref name="skill"/> so the next fixed update does not re-emit a redundant
        /// <c>OnVanillaSkill</c> event.
        /// </summary>
        /// <param name="skill">The vanilla <see cref="DFCareer.Skills"/> slot modified.</param>
        /// <param name="amount">The positive tally amount added.</param>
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
                    short.MaxValue);
            }
        }

        /// <summary>
        /// Polls vanilla skill use/level changes, player level-ups, spell crafting, and gold deltas
        /// on each fixed update, and triggers <see cref="InventoryGuildAndBuildingPoller"/> every
        /// <see cref="SlowPollIntervalSeconds"/>.
        /// </summary>
        public static void TickFixedUpdate()
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null || player.SkillUses == null || player.Skills == null)
                return;

            if (!ReferenceEquals(trackedPlayer, player))
            {
                InitializeTrackedPlayer(player);
                return;
            }

            IUserInterfaceWindow topWindow = DaggerfallUI.UIManager?.TopWindow;

            PollVanillaSkillChanges(player);
            PollLevelSpellsAndGoldChanges(player, topWindow);
            CustomMaterialInventoryUiHook.TickEquipChangeSync(player);

            if (Time.unscaledTime >= nextSlowPollTime)
            {
                nextSlowPollTime = Time.unscaledTime + SlowPollIntervalSeconds;
                InventoryGuildAndBuildingPoller.Poll(player, topWindow);
            }
        }

        /// <summary>
        /// Snapshots initial vanilla skill uses/values, player level, gold, spellbook count, and
        /// subordinate poller state for <paramref name="player"/> without firing startup events.
        /// </summary>
        private static void InitializeTrackedPlayer(PlayerEntity player)
        {
            CustomSkillFrameworkMod.LogTrace("ProgressionAndInventoryTicker.InitializeTrackedPlayer: snapshotting player progression baselines.");
            trackedPlayer = player;

            Array.Copy(player.SkillUses, lastKnownSkillUses, VanillaSkillCount);
            for (int i = 0; i < VanillaSkillCount; i++)
                lastKnownSkillValues[i] = player.Skills.GetPermanentSkillValue(i);

            lastPlayerLevel = player.Level;
            lastGoldPieces = player.GoldPieces;
            lastSpellbookCount = player.SpellbookCount();

            InventoryGuildAndBuildingPoller.Initialize(player);
            nextSlowPollTime = Time.unscaledTime + SlowPollIntervalSeconds;
        }

        /// <summary>
        /// Compares all 35 vanilla skill use counters and permanent skill levels against cached
        /// baselines, emits <c>OnVanillaSkill</c> / <c>OnVanillaSkillLevelUp</c> events on gains,
        /// and re-synchronizes character level-up sums whenever a legacy-backfilled Miscellaneous
        /// skill advances so DFU's internal career-slot sum increment never triggers a premature level-up.
        /// </summary>
        /// <param name="player">The active <see cref="PlayerEntity"/> being polled.</param>
        private static void PollVanillaSkillChanges(PlayerEntity player)
        {
            short[] currentUses = player.SkillUses;
            bool anyLegacyBackfillLeveledUp = false;

            for (int i = 0; i < VanillaSkillCount; i++)
            {
                DFCareer.Skills skill = (DFCareer.Skills)i;

                short currentUse = currentUses[i];
                short previousUse = lastKnownSkillUses[i];
                if (currentUse > previousUse)
                {
                    short delta = (short)(currentUse - previousUse);
                    SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_VANILLA_SKILL}:{skill}", delta);

                    // CriticalStrike tallies are incremented by DFU on successful melee/ranged weapon hits
                    if (skill == DFCareer.Skills.CriticalStrike)
                    {
                        SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_WEAPON_HIT, 1);
                        CombatAttributionTracker.RecordAimedEnemyHit();
                    }
                }
                lastKnownSkillUses[i] = currentUse;

                short currentVal = player.Skills.GetPermanentSkillValue(i);
                short previousVal = lastKnownSkillValues[i];
                if (currentVal > previousVal)
                {
                    short levelDelta = (short)(currentVal - previousVal);
                    SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_VANILLA_SKILL_LEVEL_UP, levelDelta);
                    SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_VANILLA_SKILL_LEVEL_UP}:{skill}", levelDelta);

                    if (CharacterCreationStaging.IsLegacyBackfilledSkill(skill))
                        anyLegacyBackfillLeveledUp = true;
                }
                lastKnownSkillValues[i] = currentVal;
            }

            if (anyLegacyBackfillLeveledUp)
            {
                SkillAdvancementFormulas.SyncPlayerLevelUpSkillSum(player, isSkillAdvancement: true);
                if (player.ReadyToLevelUp && !player.CheckForLevelUp())
                    player.ReadyToLevelUp = false;
            }
        }


        /// <summary>
        /// Diffs player character level, crafted spellbook count, and gold piece deltas.
        /// </summary>
        private static void PollLevelSpellsAndGoldChanges(PlayerEntity player, IUserInterfaceWindow topWindow)
        {
            if (player.Level > lastPlayerLevel)
                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_PLAYER_LEVEL_UP, (short)(player.Level - lastPlayerLevel));
            lastPlayerLevel = player.Level;

            int curSpells = player.SpellbookCount();
            if (curSpells > lastSpellbookCount && topWindow is DaggerfallSpellMakerWindow)
                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_SPELL_CRAFTED, (short)(curSpells - lastSpellbookCount));
            lastSpellbookCount = curSpells;

            if (player.GoldPieces < lastGoldPieces && topWindow is DaggerfallGuildServiceDonation)
            {
                short donated = (short)Mathf.Clamp(lastGoldPieces - player.GoldPieces, 1, short.MaxValue);
                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_TEMPLE_DONATED, donated);
            }
            else if (player.GoldPieces > lastGoldPieces)
            {
                short goldDelta = (short)Mathf.Clamp(player.GoldPieces - lastGoldPieces, 1, short.MaxValue);
                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_GOLD_GAINED, goldDelta);
            }
            lastGoldPieces = player.GoldPieces;
        }

    }
}