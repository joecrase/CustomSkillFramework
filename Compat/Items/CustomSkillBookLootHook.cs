using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    public static class CustomSkillBookLootHook
    {
        public const int VanillaSkillBookCategoryCount = 13;
        public const int VanillaMagicSchoolCount = 6;

        private struct VanillaMagicBookSnapshot
        {
            public ulong Uid;
            public int TemplateIndex;
            public int ConditionBefore;
        }

        private static bool eventsHooked = false;
        private static readonly List<VanillaMagicBookSnapshot> lastMagicBookSnapshots =
            new List<VanillaMagicBookSnapshot>();

        public static void Initialize()
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillBookLootHook.Initialize: enter (alreadyHooked={eventsHooked}).");
            if (eventsHooked)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillBookLootHook.Initialize: early exit (already initialized).");
                return;
            }

            PlayerActivate.OnLootSpawned += HandleBooksellerLootSpawned;
            EnemyDeath.OnEnemyDeath += HandleEnemyDeathLoot;
            WindowRouter.OnWindowPushed<DaggerfallInventoryWindow>(_ => CaptureMagicBookSnapshots());
            WindowRouter.OnMessageBoxOver<DaggerfallInventoryWindow>(_ =>
            {
                CheckForConsumedMagicBookStudy();
                CaptureMagicBookSnapshots();
            });
            eventsHooked = true;
            CustomSkillFrameworkMod.LogTrace("CustomSkillBookLootHook.Initialize: exit (initialized=true).");
        }


        private static void HandleBooksellerLootSpawned(object sender, ContainerLootSpawnedEventArgs e)
        {
            if (!CustomSkillBookService.IsSkillBooksActive || e?.Loot == null)
                return;

            DaggerfallInterior interior = GameManager.Instance?.PlayerEnterExit?.Interior;
            if (interior == null ||
                e.ContainerType != LootContainerTypes.ShopShelves ||
                interior.BuildingData.BuildingType != DFLocation.BuildingTypes.Bookseller)
            {
                return;
            }

            ReplaceProportionalSkillBooksInCollection(e.Loot, "Bookseller shelves");
        }

        private static void HandleEnemyDeathLoot(object sender, EventArgs e)
        {
            if (!CustomSkillBookService.IsSkillBooksActive || !(sender is EnemyDeath enemyDeath))
                return;

            DaggerfallEntityBehaviour behaviour = enemyDeath.GetComponent<DaggerfallEntityBehaviour>();
            if (behaviour?.CorpseLootContainer?.Items == null)
                return;

            ReplaceProportionalSkillBooksInCollection(behaviour.CorpseLootContainer.Items, "Enemy corpse");
        }

        private static void ReplaceProportionalSkillBooksInCollection(ItemCollection items, string contextLabel)
        {
            if (items == null || items.Count == 0)
                return;

            List<CustomSkillDefinition> eligible = CustomSkillBookService.GetBookEligibleSkills();
            if (eligible.Count == 0)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillBookLootHook.ReplaceProportionalSkillBooksInCollection: early exit ({contextLabel}, 0 eligible custom skill books).");
                return;
            }

            float swapChance = (float)eligible.Count / (VanillaSkillBookCategoryCount + eligible.Count);
            var toReplace = new List<DaggerfallUnityItem>();

            for (int i = 0; i < items.Count; i++)
            {
                DaggerfallUnityItem item = items.GetItem(i);
                if (item == null || item.ItemGroup != ItemGroups.UselessItems2)
                    continue;

                if (item.TemplateIndex == 551 || item.TemplateIndex == 552)
                {
                    if (UnityEngine.Random.value < swapChance)
                        toReplace.Add(item);
                }
            }

            int replacedCount = 0;
            for (int i = 0; i < toReplace.Count; i++)
            {
                DaggerfallUnityItem vanillaBook = toReplace[i];
                bool isAdvanced = vanillaBook.TemplateIndex == 552;
                CustomSkillDefinition chosenDef = eligible[UnityEngine.Random.Range(0, eligible.Count)];
                DaggerfallUnityItem customBook = CustomSkillBookService.CreateCustomSkillBook(chosenDef.SkillId, isAdvanced);
                if (customBook != null)
                {
                    customBook.currentCondition = Mathf.Clamp(vanillaBook.currentCondition, 1, customBook.maxCondition);
                    items.RemoveItem(vanillaBook);
                    items.AddItem(customBook);
                    replacedCount++;
                    CustomSkillFrameworkMod.LogTrace($"CustomSkillBookLootHook.ReplaceProportionalSkillBooksInCollection: [{contextLabel}] replaced vanilla {(isAdvanced ? "552" : "551")} book with '{customBook.shortName}'.");
                }
            }

            if (replacedCount > 0)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillBookLootHook.ReplaceProportionalSkillBooksInCollection: exit ({contextLabel}, replacedCount={replacedCount}, swapChance={swapChance:F2}).");
            }
        }


        internal static void CaptureMagicBookSnapshots()
        {
            lastMagicBookSnapshots.Clear();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return;

            ScanCollectionForMagicBooks(player.Items, lastMagicBookSnapshots);
            ScanCollectionForMagicBooks(player.WagonItems, lastMagicBookSnapshots);
        }

        private static void ScanCollectionForMagicBooks(ItemCollection items, List<VanillaMagicBookSnapshot> output)
        {
            if (items == null)
                return;

            for (int i = 0; i < items.Count; i++)
            {
                DaggerfallUnityItem item = items.GetItem(i);
                if (item != null &&
                    item.ItemGroup == ItemGroups.UselessItems2 &&
                    (item.TemplateIndex == 553 || item.TemplateIndex == 554))
                {
                    output.Add(new VanillaMagicBookSnapshot
                    {
                        Uid = item.UID,
                        TemplateIndex = item.TemplateIndex,
                        ConditionBefore = item.currentCondition
                    });
                }
            }
        }

        internal static void CheckForConsumedMagicBookStudy()
        {
            if (lastMagicBookSnapshots.Count == 0)
                return;

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return;

            var currentByUid = new Dictionary<ulong, int>();
            var tempNow = new List<VanillaMagicBookSnapshot>();
            ScanCollectionForMagicBooks(player.Items, tempNow);
            ScanCollectionForMagicBooks(player.WagonItems, tempNow);

            for (int i = 0; i < tempNow.Count; i++)
                currentByUid[tempNow[i].Uid] = tempNow[i].ConditionBefore;

            for (int i = 0; i < lastMagicBookSnapshots.Count; i++)
            {
                VanillaMagicBookSnapshot prev = lastMagicBookSnapshots[i];
                bool wasRead = false;
                if (currentByUid.TryGetValue(prev.Uid, out int curCond))
                {
                    if (curCond < prev.ConditionBefore)
                        wasRead = true;
                }
                else if (prev.ConditionBefore == 1)
                {
                    wasRead = true;
                }

                if (wasRead)
                {
                    TryAwardCustomMagicBookBonus(player, isAdvanced: prev.TemplateIndex == 554);
                    break;
                }
            }
        }

        private static void TryAwardCustomMagicBookBonus(PlayerEntity player, bool isAdvanced)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillBookLootHook.TryAwardCustomMagicBookBonus: enter (isAdvanced={isAdvanced}).");

            var customMagicSkills = new List<CustomSkillDefinition>();
            foreach (var kvp in CustomSkillRegistry.Definitions)
            {
                CustomSkillDefinition def = kvp.Value;
                if (def != null && def.AllowSkillBook && def.IsMagicSkill && SkillUnlockManager.IsSkillUnlocked(def.SkillId))
                    customMagicSkills.Add(def);
            }

            if (customMagicSkills.Count == 0)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillBookLootHook.TryAwardCustomMagicBookBonus: early exit (0 unlocked custom magic skills).");
                return;
            }

            float bonusChance = (float)customMagicSkills.Count / (VanillaMagicSchoolCount + customMagicSkills.Count);
            if (UnityEngine.Random.value >= bonusChance)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillBookLootHook.TryAwardCustomMagicBookBonus: early exit (bonusChance roll missed; chance={bonusChance:F2}).");
                return;
            }

            var eligibleNow = new List<CustomSkillDefinition>();
            for (int i = 0; i < customMagicSkills.Count; i++)
            {
                CustomSkillDefinition def = customMagicSkills[i];
                int maxCap = CustomSkillBookService.GetSkillCapForTier(CustomSkillRegistry.GetSkillTier(def.SkillId)) + (isAdvanced ? 20 : 0);
                int minReq = isAdvanced ? 40 : 0;
                short liveVal = CustomSkillModifierSystem.GetLiveSkillLevel(def.SkillId);
                if (liveVal <= maxCap && liveVal >= minReq)
                    eligibleNow.Add(def);
            }

            if (eligibleNow.Count == 0)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillBookLootHook.TryAwardCustomMagicBookBonus: early exit (no custom magic skills within tier/level range).");
                return;
            }

            CustomSkillDefinition chosen = eligibleNow[UnityEngine.Random.Range(0, eligibleNow.Count)];
            CustomSkillBookService.ApplySkillBookTally(chosen, isAdvanced, player);
            DaggerfallUI.AddHUDText($"You also gain insight into {chosen.DisplayName}.", 4f);
            CustomSkillFrameworkMod.LogTrace($"CustomSkillBookLootHook.TryAwardCustomMagicBookBonus: exit (awarded bonus tally to '{chosen.SkillId}', isAdvanced={isAdvanced}).");
        }

    }
}
