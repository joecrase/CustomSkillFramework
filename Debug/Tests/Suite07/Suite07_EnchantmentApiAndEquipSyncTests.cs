using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests item enchantment registration, save persistence, and live equipment bonus syncing
    /// across Section 7A: rejecting invalid enchantment payloads, updating multiple skill bonuses
    /// on one item, exporting/importing enchantment state, suspending broken gear bonuses, and
    /// stacking sidecar enchantments with ItemMaker <c>customMagic</c> items.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Section 7A):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 7A.1    | Sending null, Amount=0, or unknown skill   | EnchantItem fails; bad query returns null        |
    /// | 7A.2    | Adding +15 SkillA, -8 SkillB, then +25 A   | Keeps 2 enchantments (+25 SkillA &amp; -8 SkillB)    |
    /// | 7A.3    | Exporting &amp; importing enchantment registry | ImportAll(null) clears; ImportAll(blob) restores |
    /// | 7A.4    | Equipping multi-enchant ring on player     | SkillA rises 20-&gt;45 (+25); SkillB drops 30-&gt;22 (-8)|
    /// | 7A.5    | Breaking equipped ring (condition = 0)     | Suspends +25 buff so SkillA returns to base 20   |
    /// | 7A.6    | Equipping ItemMaker amulet (+15) &amp; removing| Stacks to 60 (20+25+15); removing ring leaves 35 |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite07_EnchantmentApiAndEquipSyncTests
    {
        /// <summary>
        /// Runs Section 7A checks sequentially while snapshotting and restoring equipped player rings.
        /// </summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite07][7A] Testing item enchantments, save export/import, equip sync, broken gear, and ItemMaker stacking...");
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            DaggerfallUnityItem prevRightRing = null;
            DaggerfallUnityItem prevLeftRing = null;
            DaggerfallUnityItem ringA = null;
            DaggerfallUnityItem itemMakerAmulet = null;

            try
            {
                CustomSkillRegistry.Register(new CustomSkillDefinition
                {
                    SkillId = CustomSkillTestHarness.TestSkillA,
                    DisplayName = "CSF SelfTest EnchantA",
                    StartingValueMisc = 20,
                    AllowLootEnchantments = true,
                    AllowSkillBook = true
                });
                CustomSkillRegistry.Register(new CustomSkillDefinition
                {
                    SkillId = CustomSkillTestHarness.TestSkillB,
                    DisplayName = "CSF SelfTest EnchantB",
                    StartingValueMisc = 30,
                    AllowLootEnchantments = false,
                    AllowSkillBook = false
                });

                ringA = ItemBuilder.CreateItem(ItemGroups.Jewellery, (int)Jewellery.Ring);

                // 7A.1: Invalid EnchantItem & GetItemEnchantments payloads
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ENCHANT_ITEM, null, out bool nullEnchOk);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ENCHANT_ITEM, new Dictionary<string, object>
                {
                    { ModPayloadKeys.ITEM, ringA },
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                    { ModPayloadKeys.AMOUNT, 0 }
                }, out bool zeroAmtOk);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ENCHANT_ITEM, new Dictionary<string, object>
                {
                    { ModPayloadKeys.ITEM, ringA },
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestConstants.UNREGISTERED_ENCHANT_SKILL },
                    { ModPayloadKeys.AMOUNT, 10 }
                }, out bool unregEnchOk);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_ITEM_ENCHANTMENTS, "InvalidPayload", out List<Dictionary<string, object>> badQuery);

                bool invalidGuardsOk = !nullEnchOk && !zeroAmtOk && !unregEnchOk && badQuery == null;
                if (!invalidGuardsOk)
                    Debug.LogWarning($"[7A.1-Diag] Invalid enchantment guards failed: null={nullEnchOk}, zero={zeroAmtOk}, unreg={unregEnchOk}, badQueryNull={badQuery == null}.");
                CustomSkillTestHarness.Assert(invalidGuardsOk,
                    "7A.1: Invalid EnchantItem and GetItemEnchantments payloads must fail safely", ref passed, ref total, failures);

                RunMultiEnchantAndEquipChecks(player, ringA, ref prevRightRing, ref prevLeftRing, ref itemMakerAmulet, ref passed, ref total, failures);
            }
            finally
            {
                CleanupEquippedItems(player, ringA, itemMakerAmulet, prevRightRing, prevLeftRing);
                Suite07_EnchantmentsLootAndBooksTests.CleanupAllSuite07Artifacts();
            }
        }
        private static void RunMultiEnchantAndEquipChecks(
            PlayerEntity player,
            DaggerfallUnityItem ringA,
            ref DaggerfallUnityItem prevRightRing,
            ref DaggerfallUnityItem prevLeftRing,
            ref DaggerfallUnityItem itemMakerAmulet,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            // 7A.2: Multi-skill enchantment on same item (+15 SkillA, -8 SkillB) & in-place update (+15 -> +25)
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ENCHANT_ITEM, new Dictionary<string, object>
            {
                { ModPayloadKeys.ITEM, ringA },
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                { ModPayloadKeys.AMOUNT, 15 }
            }, out bool enchA1);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ENCHANT_ITEM, new Dictionary<string, object>
            {
                { ModPayloadKeys.ITEM, ringA },
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillB },
                { ModPayloadKeys.AMOUNT, -8 }
            }, out bool enchB1);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ENCHANT_ITEM, new Dictionary<string, object>
            {
                { ModPayloadKeys.ITEM, ringA },
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                { ModPayloadKeys.AMOUNT, 25 }
            }, out bool enchA2);

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_ITEM_ENCHANTMENTS, ringA, out List<Dictionary<string, object>> enchList);
            bool foundUpdatedA = enchList != null && enchList.Exists(e =>
                (string)e[SkillDefinitionKeys.SKILL_ID] == CustomSkillTestHarness.TestSkillA && Convert.ToInt32(e[ModPayloadKeys.AMOUNT]) == 25);
            bool foundDrainB = enchList != null && enchList.Exists(e =>
                (string)e[SkillDefinitionKeys.SKILL_ID] == CustomSkillTestHarness.TestSkillB && Convert.ToInt32(e[ModPayloadKeys.AMOUNT]) == -8);
            bool multiEnchOk = enchA1 && enchB1 && enchA2 && ringA.IsEnchanted && enchList != null && enchList.Count == 2 && foundUpdatedA && foundDrainB;
            if (!multiEnchOk)
                Debug.LogWarning($"[7A.2-Diag] Multi-skill enchantment failed: count={enchList?.Count ?? -1}, updatedA={foundUpdatedA}, drainB={foundDrainB}.");
            CustomSkillTestHarness.Assert(multiEnchOk,
                "7A.2: Multi-skill enchantment (+25 SkillA, -8 SkillB) and in-place update failed", ref passed, ref total, failures);

            // 7A.3: ExportAll / ImportAll round-trip persistence
            List<ItemCustomSkillEnchantment> exported = CustomSkillEnchantmentRegistry.ExportAll();
            CustomSkillEnchantmentRegistry.ImportAll(null);
            bool clearedOnNull = !CustomSkillEnchantmentRegistry.HasCustomEnchantments(ringA);
            CustomSkillEnchantmentRegistry.ImportAll(exported);
            bool restoredOnImport = CustomSkillEnchantmentRegistry.HasCustomEnchantments(ringA);
            if (!clearedOnNull || !restoredOnImport)
                Debug.LogWarning($"[7A.3-Diag] Export/Import round-trip mismatch: cleared={clearedOnNull}, restored={restoredOnImport}.");
            CustomSkillTestHarness.Assert(clearedOnNull && restoredOnImport,
                "7A.3: ExportAll / ImportAll round-trip failed to clear and restore item enchantments", ref passed, ref total, failures);

            if (player?.ItemEquipTable == null)
                return;

            prevRightRing = player.ItemEquipTable.GetItem(EquipSlots.Ring0);
            prevLeftRing = player.ItemEquipTable.GetItem(EquipSlots.Ring1);
            player.Items.AddItem(ringA);
            player.ItemEquipTable.EquipItem(ringA, true, false);
            CustomSkillEnchantmentRegistry.ForceSyncEquippedModifiers();

            // 7A.4: Equipping multi-enchant ring syncs SkillA=45 (20+25) and SkillB=22 (30-8)
            short liveAEquipped = CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA);
            short liveBEquipped = CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillB);
            if (liveAEquipped != 45 || liveBEquipped != 22)
                Debug.LogWarning($"[7A.4-Diag] Equipped ring sync mismatch: SkillA={liveAEquipped}/45, SkillB={liveBEquipped}/22.");
            CustomSkillTestHarness.Assert(liveAEquipped == 45 && liveBEquipped == 22,
                $"7A.4: Equipped multi-enchant ring expected SkillA=45 (20+25), SkillB=22 (30-8), got {liveAEquipped}/{liveBEquipped}",
                ref passed, ref total, failures);

            // 7A.5: Broken item (currentCondition = 0) suspends equipped modifier (returns to 20)
            int origCond = ringA.currentCondition;
            ringA.currentCondition = 0;
            CustomSkillEnchantmentRegistry.ForceSyncEquippedModifiers();
            short liveABroken = CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA);
            if (liveABroken != 20)
                Debug.LogWarning($"[7A.5-Diag] Broken enchanted item left live SkillA={liveABroken} (expected 20).");
            CustomSkillTestHarness.Assert(liveABroken == 20,
                $"7A.5: Broken enchanted item (condition=0) should suspend modifier (expected 20, got {liveABroken})",
                ref passed, ref total, failures);
            ringA.currentCondition = origCond;

            // 7A.6: ItemMaker customMagic ("CustomSkill:<SkillId>") stacks (+25 + +15 = 60), then RemoveItemEnchantments drops ring (+15 -> 35)
            itemMakerAmulet = ItemBuilder.CreateItem(ItemGroups.Jewellery, (int)Jewellery.Amulet);
            itemMakerAmulet.customMagic = new CustomEnchantment[]
            {
                new CustomEnchantment
                {
                    EffectKey = "EnhancesSkill",
                    CustomParam = CustomSkillEnchantmentRegistry.CustomSkillTagPrefix + CustomSkillTestHarness.TestSkillA
                }
            };
            player.Items.AddItem(itemMakerAmulet);
            player.ItemEquipTable.EquipItem(itemMakerAmulet, true, false);
            CustomSkillEnchantmentRegistry.ForceSyncEquippedModifiers();
            short liveAStacked = CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA);

            bool removedRingEnch = CustomSkillEnchantmentRegistry.RemoveItemEnchantments(ringA.UID);
            short liveAfterRemove = CustomSkillModifierSystem.GetLiveSkillLevel(CustomSkillTestHarness.TestSkillA);
            bool stackAndRemoveOk = liveAStacked == 60 && removedRingEnch && !CustomSkillEnchantmentRegistry.HasCustomEnchantments(ringA) && liveAfterRemove == 35;
            if (!stackAndRemoveOk)
                Debug.LogWarning($"[7A.6-Diag] ItemMaker stacking / removal mismatch: stacked={liveAStacked}/60, removed={removedRingEnch}, afterRemove={liveAfterRemove}/35.");
            CustomSkillTestHarness.Assert(stackAndRemoveOk,
                $"7A.6: ItemMaker stacking (expected 60, got {liveAStacked}) or RemoveItemEnchantments (expected 35, got {liveAfterRemove}) failed",
                ref passed, ref total, failures);
        }

        private static void CleanupEquippedItems(
            PlayerEntity player,
            DaggerfallUnityItem ringA,
            DaggerfallUnityItem itemMakerAmulet,
            DaggerfallUnityItem prevRightRing,
            DaggerfallUnityItem prevLeftRing)
        {
            if (player?.ItemEquipTable != null)
            {
                if (ringA != null)
                {
                    if (player.ItemEquipTable.IsEquipped(ringA))
                        player.ItemEquipTable.UnequipItem(ringA);
                    if (player.Items.Contains(ringA))
                        player.Items.RemoveItem(ringA);
                }
                if (itemMakerAmulet != null)
                {
                    if (player.ItemEquipTable.IsEquipped(itemMakerAmulet))
                        player.ItemEquipTable.UnequipItem(itemMakerAmulet);
                    if (player.Items.Contains(itemMakerAmulet))
                        player.Items.RemoveItem(itemMakerAmulet);
                }
                if (prevRightRing != null && !player.ItemEquipTable.IsEquipped(prevRightRing))
                    player.ItemEquipTable.EquipItem(prevRightRing, true, false);
                if (prevLeftRing != null && !player.ItemEquipTable.IsEquipped(prevLeftRing))
                    player.ItemEquipTable.EquipItem(prevLeftRing, true, false);
                CustomSkillEnchantmentRegistry.ForceSyncEquippedModifiers();
            }
            if (ringA != null && ringA.UID != 0)
                CustomSkillEnchantmentRegistry.RemoveItemEnchantments(ringA.UID);
        }
    }
}
