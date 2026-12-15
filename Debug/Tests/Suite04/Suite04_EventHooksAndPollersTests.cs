using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Utility;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests event hook lifecycle and live player state pollers across Sections 4F through 4H:
    /// normalizing messy whitespace in composite triggers, detaching world time hooks cleanly,
    /// tracking pacify trigger reference counts, and polling equipment, tavern meals, rest/loiter,
    /// vanilla skill gains, gold earned, gathered ingredients, and wagon item storage.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Sections 4F-4H):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 4F.1    | Registering trigger with extra spaces/case | Normalizes expression and awards +3 uses         |
    /// | 4F.2    | Cycling WorldAndEconomyEventHooks          | OnNewHour (+2) &amp; OnNewDay (+5) fire once (= 7)   |
    /// | 4F.3    | Scaling composite + dictionary unregisters | Multiplier gives +6; pacify ref-count toggles    |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 4G.1    | Equipping/unequipping gear, tavern &amp; rest  | Baseline=0, equip=+5, tavern=+9, rest/loiter=+13 |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 4H.1    | Suppressed vs organic skill, gold &amp; items  | Suppressed=0, skill+gold=+9, ingredient+wagon=+6 |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite04_EventHooksAndPollersTests
    {
        private const string EVENT_DICT_V1 = "CSF.SelfTest.DictV1";

        /// <summary>
        /// Runs sections 4F through 4H sequentially against <paramref name="player"/>.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            RunSection4F(player, ref passed, ref total, failures);
            RunSection4G(player, ref passed, ref total, failures);
            RunSection4H(player, ref passed, ref total, failures);
        }

        /// <summary>
        /// Section 4F: Verifies whitespace/negation composite normalization, clean detachment of
        /// <see cref="WorldAndEconomyEventHooks"/>, composite multiplier scaling, dictionary unregister
        /// mod messages, and <see cref="SkillEventTriggerSystem.HasAnyPacifyTriggers"/> ref-counting.
        /// </summary>
        private static void RunSection4F(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite04][4F] Testing whitespace composite normalization and WorldAndEconomyEventHooks.UnregisterAll clean detachment...");

            bool inCombat = player?.EnemyAlertActive ?? false;
            bool isCrouching = GameManager.Instance?.PlayerMotor?.IsCrouching ?? false;
            string cond1 = inCombat ? "InCombat" : "!InCombat";

            // 4F.1: Extra spaces and mixed case in composite expression normalize cleanly
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
            string spacedNegCond1 = inCombat ? "  iNcOmBaT  " : "  !  iNcOmBaT  ";
            string spacedNegCond2 = isCrouching ? "  cRoUcHiNg  " : "  !  cRoUcHiNg  ";
            string messyExpr = $"  CSF.SelfTest.MessyComp  + {spacedNegCond1} + {spacedNegCond2} ";
            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, messyExpr, 3, 0f);
            SkillEventTriggerSystem.FireEvent("CSF.SelfTest.MessyComp", 1);
            short messyUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            if (messyUses != 3)
                Debug.LogWarning($"[4F.1-Diag] Messy composite normalization yielded Uses={messyUses} (expected 3).");
            CustomSkillTestHarness.Assert(messyUses == 3,
                $"4F.1: Pre-normalized composite with extra spaces/negation expected +3, got {messyUses}",
                ref passed, ref total, failures);

            // 4F.2: WorldAndEconomyEventHooks.UnregisterAll -> RegisterAll does not double-subscribe
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
            WorldAndEconomyEventHooks.UnregisterAll();
            WorldAndEconomyEventHooks.RegisterAll();
            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, CustomSkillTestConstants.EVENT_ON_NEW_HOUR, 2, 0f);
            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, CustomSkillTestConstants.EVENT_ON_NEW_DAY, 5, 0f);

            FieldInfo onNewHourField = typeof(WorldTime).GetField("OnNewHour", BindingFlags.Static | BindingFlags.NonPublic);
            FieldInfo onNewDayField = typeof(WorldTime).GetField("OnNewDay", BindingFlags.Static | BindingFlags.NonPublic);
            (onNewHourField?.GetValue(null) as Delegate)?.DynamicInvoke();
            (onNewDayField?.GetValue(null) as Delegate)?.DynamicInvoke();

            short timeHookUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
            if (timeHookUses != 7)
                Debug.LogWarning($"[4F.2-Diag] WorldTime hooks yielded Uses={timeHookUses} (expected 7).");
            CustomSkillTestHarness.Assert(timeHookUses == 7,
                $"4F.2: WorldAndEconomyEventHooks UnregisterAll->RegisterAll should fire OnNewHour(+2) and OnNewDay(+5) once each (=7), got {timeHookUses}",
                ref passed, ref total, failures);

            // 4F.3: Composite Multiplier scaling + Dictionary unregister ModMessages + HasAnyPacifyTriggers ref-count
            VerifyCompositeScalingAndDictUnregister(player, cond1, ref passed, ref total, failures);
        }

        /// <summary>
        /// Section 4F.3 helper: Verifies composite multiplier rounding, <see cref="SkillEventTriggerSystem.HasAnyPacifyTriggers"/>
        /// reference counting, and dictionary-based trigger unregister mod messages.
        /// </summary>
        private static void VerifyCompositeScalingAndDictUnregister(PlayerEntity player, string activeCondToken, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
            string scaledCompExpr = $"CSF.SelfTest.ScaledComp + {activeCondToken}";
            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, scaledCompExpr, 1, 2.5f);
            SkillEventTriggerSystem.FireEvent("CSF.SelfTest.ScaledComp", 2);
            short scaledCompUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;

            bool pacifyBefore = SkillEventTriggerSystem.HasAnyPacifyTriggers;
            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, CustomSkillTestConstants.EVENT_ON_ENEMY_PACIFIED, 1, 0f);
            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, CustomSkillTestConstants.EVENT_ON_ENEMY_PACIFIED, 2, 0f);
            bool pacifyDuring = SkillEventTriggerSystem.HasAnyPacifyTriggers;

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNREGISTER_TRIGGER, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                { SkillDefinitionKeys.EVENT_KEY, CustomSkillTestConstants.EVENT_ON_ENEMY_PACIFIED }
            }, out bool dictUnregOneOk);
            bool pacifyAfterUnreg = SkillEventTriggerSystem.HasAnyPacifyTriggers;

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNREGISTER_ALL_TRIGGERS_FOR_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA }
            }, out int dictUnregAllCustom);

            if (player?.SkillUses == null)
                return;

            SkillEventTriggerSystem.RegisterVanillaTrigger(DFCareer.Skills.Stealth, EVENT_DICT_V1, 1, 0f);
            SkillEventTriggerSystem.RegisterVanillaTrigger(DFCareer.Skills.Stealth, "CSF.SelfTest.DictV2", 1, 0f);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNREGISTER_VANILLA_TRIGGER, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.VANILLA_SKILL, CustomSkillTestConstants.SKILL_STEALTH },
                { SkillDefinitionKeys.EVENT_KEY, EVENT_DICT_V1 }
            }, out bool dictVUnregOneOk);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNREGISTER_ALL_TRIGGERS_FOR_VANILLA_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.VANILLA_SKILL, CustomSkillTestConstants.SKILL_STEALTH }
            }, out int dictVUnregAllCount);

            bool section4F3Ok = scaledCompUses == 6 &&
                !pacifyBefore && pacifyDuring && !pacifyAfterUnreg &&
                dictUnregOneOk && dictUnregAllCustom >= 1 &&
                dictVUnregOneOk && dictVUnregAllCount == 1;
            if (!section4F3Ok)
                Debug.LogWarning($"[4F.3-Diag] Composite/DictUnreg/Pacify mismatch: compUses={scaledCompUses}/6, pacify={pacifyBefore}->{pacifyDuring}->{pacifyAfterUnreg}, dictUnreg={dictUnregOneOk}/{dictUnregAllCustom}, vanillaDict={dictVUnregOneOk}/{dictVUnregAllCount}");
            CustomSkillTestHarness.Assert(section4F3Ok,
                $"4F.3: Composite multiplier / Dictionary unregister / HasAnyPacifyTriggers mismatch (compUses={scaledCompUses}/6, pacify={pacifyBefore}->{pacifyDuring}->{pacifyAfterUnreg}, dictUnreg={dictUnregOneOk}/{dictUnregAllCustom}, vanillaDict={dictVUnregOneOk}/{dictVUnregAllCount})",
                ref passed, ref total, failures);
        }
        /// <summary>
        /// Section 4G: Verifies <see cref="PlayerActivityAndVitalsTicker"/> and subordinate pollers
        /// across equipment equip/unequip, tavern eat/drink timestamps, and rest/loiter completion.
        /// </summary>
        private static void RunSection4G(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            if (player?.ItemEquipTable == null)
                return;

            CustomSkillFrameworkMod.LogTrace("[Suite04][4G] Testing PlayerActivityAndVitalsTicker, PlayerEquipmentAndWorldStatePoller & PlayerMinuteActivityPoller...");
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;

            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, CustomSkillTestConstants.EVENT_ON_ITEM_EQUIPPED, 2, 0f);
            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, CustomSkillTestConstants.EVENT_ON_EQUIP_RIGHT_HAND, 3, 0f);
            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, CustomSkillTestConstants.EVENT_ON_ITEM_UNEQUIPPED, 4, 0f);
            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, CustomSkillTestConstants.EVENT_ON_TAVERN_EAT_OR_DRINK, 5, 0f);
            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, CustomSkillTestConstants.EVENT_ON_REST_COMPLETED, 6, 0f);
            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, CustomSkillTestConstants.EVENT_ON_LOITER_COMPLETED, 7, 0f);

            DaggerfallUnityItem origRightHand = player.ItemEquipTable.GetItem(EquipSlots.RightHand);
            uint origTavernTime = player.LastTimePlayerAteOrDrankAtTavern;
            bool origResting = player.IsResting;
            bool origLoitering = player.IsLoitering;
            DaggerfallUnityItem testDagger = ItemBuilder.CreateWeapon(Weapons.Dagger, WeaponMaterialTypes.Iron);

            try
            {
                if (origRightHand != null)
                    player.ItemEquipTable.UnequipItem(origRightHand);
                player.IsResting = false;
                player.IsLoitering = false;

                // Reset + first TickUpdate captures initial baseline without firing spurious events
                PlayerActivityAndVitalsTicker.RegisterAll();
                PlayerActivityAndVitalsTicker.TickUpdate();
                short baselineUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;

                // Equipping RightHand dagger fires OnItemEquipped (+2) + OnEquipSlotFilled:RightHand (+3) = +5
                player.ItemEquipTable.EquipItem(testDagger, alwaysEquip: true, playEquipSounds: false);
                PlayerActivityAndVitalsTicker.TickUpdate();
                short afterEquipUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;

                // Unequipping dagger + advancing tavern timestamp + starting rest/loiter fires OnItemUnequipped (+4) + OnTavernEatOrDrink (+5) = +9 (total 14)
                player.ItemEquipTable.UnequipItem(testDagger);
                player.LastTimePlayerAteOrDrankAtTavern = origTavernTime + 120;
                player.IsResting = true;
                player.IsLoitering = true;
                PlayerActivityAndVitalsTicker.TickUpdate();
                short midRestUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;

                // Ending rest + loiter fires OnRestCompleted (+6) + OnLoiterCompleted (+7) = +13 (total 27)
                player.IsResting = false;
                player.IsLoitering = false;
                PlayerActivityAndVitalsTicker.TickUpdate();
                short finalTickerUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;

                bool tickerOk = baselineUses == 0 && afterEquipUses == 5 && midRestUses == 14 && finalTickerUses == 27;
                if (!tickerOk)
                    Debug.LogWarning($"[4G.1-Diag] PlayerActivityAndVitalsTicker mismatch: baseline={baselineUses}/0, afterEquip={afterEquipUses}/5, midRest={midRestUses}/14, final={finalTickerUses}/27");

                CustomSkillTestHarness.Assert(
                    tickerOk,
                    $"4G.1: PlayerActivityAndVitalsTicker equipment/tavern/rest polling mismatch (baseline={baselineUses}/0, afterEquip={afterEquipUses}/5, midRest={midRestUses}/14, final={finalTickerUses}/27)",
                    ref passed, ref total, failures);
            }
            finally
            {
                player.ItemEquipTable.UnequipItem(testDagger);
                if (origRightHand != null)
                    player.ItemEquipTable.EquipItem(origRightHand, alwaysEquip: true, playEquipSounds: false);
                player.LastTimePlayerAteOrDrankAtTavern = origTavernTime;
                player.IsResting = origResting;
                player.IsLoitering = origLoitering;
                PlayerActivityAndVitalsTicker.RegisterAll();
            }
        }

        /// <summary>
        /// Section 4H: Verifies <see cref="ProgressionAndInventoryTicker"/> and
        /// <see cref="InventoryGuildAndBuildingPoller"/> across programmatic tally suppression,
        /// vanilla skill gains, gold earned, ingredient collection, and wagon item storage.
        /// </summary>
        private static void RunSection4H(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            if (player?.SkillUses == null)
                return;

            CustomSkillFrameworkMod.LogTrace("[Suite04][4H] Testing ProgressionAndInventoryTicker & InventoryGuildAndBuildingPoller...");
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;

            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, CustomSkillTestConstants.EVENT_ON_VANILLA_STEALTH, 1, 1.0f);
            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, CustomSkillTestConstants.EVENT_ON_GOLD_GAINED, 1, 1.0f);
            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, CustomSkillTestConstants.EVENT_ON_INGREDIENT_COLLECTED, 2, 0f);
            SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, CustomSkillTestConstants.EVENT_ON_WAGON_STORED, 4, 0f);

            short savedStealthUses = player.SkillUses[(int)DFCareer.Skills.Stealth];
            int savedGold = player.GoldPieces;
            DaggerfallUnityItem testIngredient = ItemBuilder.CreateRandomIngredient();
            DaggerfallUnityItem testWagonItem = ItemBuilder.CreateWeapon(Weapons.Dagger, WeaponMaterialTypes.Iron);

            try
            {
                // Reset + first TickFixedUpdate captures initial baseline without firing spurious events
                ProgressionAndInventoryTicker.RegisterAll();
                ProgressionAndInventoryTicker.TickFixedUpdate();
                short initUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;

                // NotifyProgrammaticVanillaTally suppresses redundant OnVanillaSkill event
                player.SkillUses[(int)DFCareer.Skills.Stealth] = (short)(savedStealthUses + 3);
                ProgressionAndInventoryTicker.NotifyProgrammaticVanillaTally(DFCareer.Skills.Stealth, 3);
                ProgressionAndInventoryTicker.TickFixedUpdate();
                short afterSuppressedUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;

                // Organic +2 Stealth uses + +5 gold fires OnVanillaSkill:Stealth (+3) and OnGoldGained (+6) -> total 9
                player.SkillUses[(int)DFCareer.Skills.Stealth] = (short)(savedStealthUses + 5);
                player.GoldPieces = savedGold + 5;
                ProgressionAndInventoryTicker.TickFixedUpdate();
                short afterProgUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;

                // Adding 1 ingredient to player.Items + 1 item to player.WagonItems and polling fires OnIngredientCollected (+2) + OnWagonStored (+4) -> total 15
                player.Items?.AddItem(testIngredient);
                player.WagonItems?.AddItem(testWagonItem);
                InventoryGuildAndBuildingPoller.Poll(player, null);
                short finalProgUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;

                bool progTickerOk = initUses == 0 && afterSuppressedUses == 0 && afterProgUses == 9 && finalProgUses == 15;
                if (!progTickerOk)
                    Debug.LogWarning($"[4H.1-Diag] ProgressionAndInventoryTicker/Poller mismatch: init={initUses}/0, suppressed={afterSuppressedUses}/0, afterProg={afterProgUses}/9, final={finalProgUses}/15");

                CustomSkillTestHarness.Assert(
                    progTickerOk,
                    $"4H.1: ProgressionAndInventoryTicker / InventoryGuildAndBuildingPoller mismatch (init={initUses}/0, suppressed={afterSuppressedUses}/0, afterProg={afterProgUses}/9, final={finalProgUses}/15)",
                    ref passed, ref total, failures);
            }
            finally
            {
                player.Items?.RemoveItem(testIngredient);
                player.WagonItems?.RemoveItem(testWagonItem);
                player.SkillUses[(int)DFCareer.Skills.Stealth] = savedStealthUses;
                player.GoldPieces = savedGold;
                ProgressionAndInventoryTicker.RegisterAll();
            }
        }
    }
}
