using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.Questing;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 4K: End-to-end dispatch verification for vitals/afflictions, equipment groups/shields,
    /// minute movement buckets, progression/level-up, potion brewing, and quest lifecycle hooks.
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | Test ID | Scenario / Input                              | Expected Behavior                             |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 4K.1    | PlayerActivityAndVitalsTicker, Equipment &amp;    | Fires Crime, Exhausted, Death, MagickaDepleted|
    /// |         | MinuteActivityPoller handlers                 | SpellCast, Potion/Disease/Poison, Shield &amp; 8m |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 4K.2    | ProgressionAndInventoryTicker, Poller &amp;       | Fires WeaponHit, VanillaSkillLevelUp*, LevelUp|
    /// |         | QuestEventHooks lifecycle handlers            | PotionBrewed &amp; Quest start/end/faction/task   |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite04_VitalsAndProgressionEventDispatchTests
    {
        private const BindingFlags NON_PUBLIC_STATIC = BindingFlags.Static | BindingFlags.NonPublic;
        private const string METHOD_HANDLE_PLAYER_CRIME_UPDATE = "HandlePlayerCrimeUpdate";
        private const string METHOD_HANDLE_PLAYER_EXHAUSTED = "HandlePlayerExhausted";
        private const string METHOD_HANDLE_PLAYER_DEATH = "HandlePlayerDeath";
        private const string METHOD_HANDLE_PLAYER_MAGICKA_DEPLETED = "HandlePlayerMagickaDepleted";
        private const string METHOD_HANDLE_PLAYER_CAST_SPELL = "HandlePlayerCastSpell";
        private const string METHOD_HANDLE_PLAYER_ASSIGN_BUNDLE = "HandlePlayerAssignBundle";
        private const string METHOD_FIRE_MOVEMENT_MINUTE_EVENTS = "FireMovementAndTravelMinuteEvents";
        private const string METHOD_HANDLE_QUEST_STARTED = "HandleQuestStarted";
        private const string METHOD_HANDLE_QUEST_ENDED = "HandleQuestEnded";
        private const string TEST_QUEST_NAME = "CSF_S04_TEST_QUEST";
        private const int TEST_QUEST_FACTION_ID = 42;

        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            RunVitalsEquipmentAndMinuteDispatch(player, ref passed, ref total, failures);
            RunProgressionAndQuestDispatch(player, ref passed, ref total, failures);
        }

        private static void RunVitalsEquipmentAndMinuteDispatch(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            Suite04_CombatAndWorldEventDispatchTests.InvokeStaticHook(typeof(PlayerActivityAndVitalsTicker), METHOD_HANDLE_PLAYER_CRIME_UPDATE, EventTriggerKeys.ON_CRIME_COMMITTED, issues, PlayerEntity.Crimes.Theft);
            Suite04_CombatAndWorldEventDispatchTests.InvokeStaticHook(typeof(PlayerActivityAndVitalsTicker), METHOD_HANDLE_PLAYER_CRIME_UPDATE, $"{EventTriggerKeys.ON_CRIME_PREFIX}:{PlayerEntity.Crimes.Theft}", issues, PlayerEntity.Crimes.Theft);
            Suite04_CombatAndWorldEventDispatchTests.InvokeStaticHook(typeof(PlayerActivityAndVitalsTicker), METHOD_HANDLE_PLAYER_EXHAUSTED, EventTriggerKeys.ON_EXHAUSTED, issues, new object[] { player });
            Suite04_CombatAndWorldEventDispatchTests.InvokeStaticHook(typeof(PlayerActivityAndVitalsTicker), METHOD_HANDLE_PLAYER_DEATH, EventTriggerKeys.ON_PLAYER_DEATH, issues, new object[] { player });
            Suite04_CombatAndWorldEventDispatchTests.InvokeStaticHook(typeof(PlayerActivityAndVitalsTicker), METHOD_HANDLE_PLAYER_MAGICKA_DEPLETED, EventTriggerKeys.ON_MAGICKA_DEPLETED, issues, new object[] { player });
            Suite04_CombatAndWorldEventDispatchTests.InvokeStaticHook(typeof(PlayerActivityAndVitalsTicker), METHOD_HANDLE_PLAYER_CAST_SPELL, EventTriggerKeys.ON_SPELL_CAST, issues, new object[] { null });
            Suite04_CombatAndWorldEventDispatchTests.InvokeStaticHook(typeof(PlayerActivityAndVitalsTicker), METHOD_HANDLE_PLAYER_ASSIGN_BUNDLE, EventTriggerKeys.ON_POTION_DRUNK, issues, new LiveEffectBundle { bundleType = BundleTypes.Potion });
            Suite04_CombatAndWorldEventDispatchTests.InvokeStaticHook(typeof(PlayerActivityAndVitalsTicker), METHOD_HANDLE_PLAYER_ASSIGN_BUNDLE, EventTriggerKeys.ON_DISEASE_CONTRACTED, issues, new LiveEffectBundle { bundleType = BundleTypes.Disease });
            Suite04_CombatAndWorldEventDispatchTests.InvokeStaticHook(typeof(PlayerActivityAndVitalsTicker), METHOD_HANDLE_PLAYER_ASSIGN_BUNDLE, EventTriggerKeys.ON_POISONED, issues, new LiveEffectBundle { bundleType = BundleTypes.Poison });

            if (player != null)
            {
                DaggerfallUnityItem[] savedEquip = (DaggerfallUnityItem[])player.ItemEquipTable.EquipTable.Clone();
                bool savedPrison = player.InPrison;
                bool savedBeast = player.IsInBeastForm;
                try
                {
                    Array.Clear(player.ItemEquipTable.EquipTable, 0, player.ItemEquipTable.EquipTable.Length);
                    player.InPrison = false;
                    player.IsInBeastForm = false;
                    PlayerEquipmentAndWorldStatePoller.Initialize(player);

                    DaggerfallUnityItem buckler = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Buckler, ArmorMaterialTypes.Iron);
                    Suite04_CombatAndWorldEventDispatchTests.AssertEventFires(EventTriggerKeys.ON_SHIELD_EQUIPPED, () =>
                    {
                        player.ItemEquipTable.EquipItem(buckler, alwaysEquip: true, playEquipSounds: false);
                        PlayerEquipmentAndWorldStatePoller.Poll(player);
                    }, issues);

                    Suite04_CombatAndWorldEventDispatchTests.AssertEventFires($"{EventTriggerKeys.ON_ITEM_EQUIPPED}:{ItemGroups.Weapons}", () =>
                    {
                        player.ItemEquipTable.EquipItem(ItemBuilder.CreateWeapon(Weapons.Dagger, WeaponMaterialTypes.Iron), alwaysEquip: true, playEquipSounds: false);
                        PlayerEquipmentAndWorldStatePoller.Poll(player);
                    }, issues);

                    Suite04_CombatAndWorldEventDispatchTests.AssertEventFires(EventTriggerKeys.ON_IMPRISONED, () =>
                    {
                        player.InPrison = true;
                        PlayerEquipmentAndWorldStatePoller.Poll(player);
                    }, issues);

                    Suite04_CombatAndWorldEventDispatchTests.AssertEventFires(EventTriggerKeys.ON_BEAST_FORM_TRANSFORMED, () =>
                    {
                        player.IsInBeastForm = true;
                        PlayerEquipmentAndWorldStatePoller.Poll(player);
                    }, issues);
                }
                finally
                {
                    Array.Copy(savedEquip, player.ItemEquipTable.EquipTable, savedEquip.Length);
                    player.InPrison = savedPrison;
                    player.IsInBeastForm = savedBeast;
                    PlayerEquipmentAndWorldStatePoller.Initialize(player);
                }
            }

            // Exercise minute movement buckets via TransportMode.Horse -> OnRidingMinute
            TransportManager transportMgr = GameManager.Instance?.TransportManager;
            if (transportMgr != null)
            {
                TransportModes savedMode = transportMgr.TransportMode;
                try
                {
                    transportMgr.TransportMode = TransportModes.Horse;
                    Suite04_CombatAndWorldEventDispatchTests.InvokeStaticHook(
                        typeof(PlayerMinuteActivityPoller), METHOD_FIRE_MOVEMENT_MINUTE_EVENTS, EventTriggerKeys.ON_RIDING_MINUTE, issues, null, null);
                }
                finally
                {
                    transportMgr.TransportMode = savedMode;
                }
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[4K.1-Diag] Vitals/Equipment/Minute event dispatch failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "4K.1: PlayerActivityAndVitalsTicker, EquipmentPoller, and MinuteActivityPoller emit vitals, gear & travel events", ref passed, ref total, failures);
        }

        private static void RunProgressionAndQuestDispatch(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            if (player != null && player.SkillUses != null && player.Skills != null)
            {
                int critIdx = (int)DFCareer.Skills.CriticalStrike;
                short savedCritUses = player.SkillUses[critIdx];
                short savedCritVal = player.Skills.GetPermanentSkillValue(critIdx);
                int savedLevel = player.Level;
                DaggerfallUnityItem potion = ItemBuilder.CreatePotion(0);
                try
                {
                    ProgressionAndInventoryTicker.RegisterAll();
                    ProgressionAndInventoryTicker.TickFixedUpdate();

                    Suite04_CombatAndWorldEventDispatchTests.AssertEventFires(EventTriggerKeys.ON_WEAPON_HIT, () =>
                    {
                        player.SkillUses[critIdx] = (short)(savedCritUses + 1);
                        ProgressionAndInventoryTicker.TickFixedUpdate();
                    }, issues);

                    Suite04_CombatAndWorldEventDispatchTests.AssertEventFires(EventTriggerKeys.ON_VANILLA_SKILL_LEVEL_UP, () =>
                    {
                        player.Skills.SetPermanentSkillValue(critIdx, (short)Mathf.Min(100, savedCritVal + 1));
                        ProgressionAndInventoryTicker.TickFixedUpdate();
                    }, issues);

                    Suite04_CombatAndWorldEventDispatchTests.AssertEventFires(EventTriggerKeys.ON_PLAYER_LEVEL_UP, () =>
                    {
                        player.Level = savedLevel + 1;
                        ProgressionAndInventoryTicker.TickFixedUpdate();
                    }, issues);

                    Suite04_CombatAndWorldEventDispatchTests.AssertEventFires(EventTriggerKeys.ON_POTION_BREWED, () =>
                    {
                        player.Items?.AddItem(potion);
                        InventoryGuildAndBuildingPoller.Poll(player, null);
                    }, issues);
                }
                finally
                {
                    player.Items?.RemoveItem(potion);
                    player.SkillUses[critIdx] = savedCritUses;
                    player.Skills.SetPermanentSkillValue(critIdx, savedCritVal);
                    player.Level = savedLevel;
                    ProgressionAndInventoryTicker.RegisterAll();
                }
            }
            var quest = new Quest { QuestName = TEST_QUEST_NAME, FactionId = TEST_QUEST_FACTION_ID };
            Suite04_CombatAndWorldEventDispatchTests.InvokeStaticHook(typeof(QuestEventHooks), METHOD_HANDLE_QUEST_STARTED, EventTriggerKeys.ON_QUEST_STARTED, issues, quest);
            Suite04_CombatAndWorldEventDispatchTests.InvokeStaticHook(typeof(QuestEventHooks), METHOD_HANDLE_QUEST_STARTED, $"{EventTriggerKeys.ON_QUEST_STARTED}:{TEST_QUEST_NAME}", issues, quest);
            Suite04_CombatAndWorldEventDispatchTests.InvokeStaticHook(typeof(QuestEventHooks), METHOD_HANDLE_QUEST_STARTED, $"{EventTriggerKeys.ON_QUEST_FACTION_STARTED}:{TEST_QUEST_FACTION_ID}", issues, quest);
            quest.QuestSuccess = true;
            Suite04_CombatAndWorldEventDispatchTests.InvokeStaticHook(typeof(QuestEventHooks), METHOD_HANDLE_QUEST_ENDED, EventTriggerKeys.ON_QUEST_COMPLETED, issues, quest);
            Suite04_CombatAndWorldEventDispatchTests.InvokeStaticHook(typeof(QuestEventHooks), METHOD_HANDLE_QUEST_ENDED, $"{EventTriggerKeys.ON_QUEST_FACTION_COMPLETED}:{TEST_QUEST_FACTION_ID}", issues, quest);
            quest.QuestSuccess = false;
            Suite04_CombatAndWorldEventDispatchTests.InvokeStaticHook(typeof(QuestEventHooks), METHOD_HANDLE_QUEST_ENDED, EventTriggerKeys.ON_QUEST_FAILED, issues, quest);
            Suite04_CombatAndWorldEventDispatchTests.InvokeStaticHook(typeof(QuestEventHooks), METHOD_HANDLE_QUEST_ENDED, $"{EventTriggerKeys.ON_QUEST_FACTION_FAILED}:{TEST_QUEST_FACTION_ID}", issues, quest);
            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[4K.2-Diag] Progression & Quest event dispatch failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "4K.2: ProgressionAndInventoryTicker, InventoryPoller, and QuestEventHooks emit progression & quest events", ref passed, ref total, failures);
        }
    }
}