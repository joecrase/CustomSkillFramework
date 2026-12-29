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

        /// <summary>
        /// Subscribes to loot-spawn, enemy-death, and inventory window events so custom skill books
        /// spawn proportionally in bookseller shelves/corpses and magic-book study grants cross-school bonuses.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Guarded by <see cref="eventsHooked"/> so repeated initialization calls are idempotent.
        /// </para>
        /// </remarks>
        /// <seealso cref="HandleBooksellerLootSpawned"/>
        /// <seealso cref="HandleEnemyDeathLoot"/>
        /// <seealso cref="CaptureMagicBookSnapshots"/>
        /// <seealso cref="CheckForConsumedMagicBookStudy"/>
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

        /// <summary>
        /// Handles <see cref="PlayerActivate.OnLootSpawned"/> to proportionally replace spawned vanilla
        /// skill books on <see cref="DFLocation.BuildingTypes.Bookseller"/> shop shelves with custom skill books.
        /// </summary>
        /// <param name="sender">The event source.</param>
        /// <param name="e">The container loot spawn arguments containing the spawned <see cref="ItemCollection"/>.</param>
        /// <seealso cref="ReplaceProportionalSkillBooksInCollection"/>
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

        /// <summary>
        /// Handles <see cref="EnemyDeath.OnEnemyDeath"/> to proportionally replace vanilla skill books
        /// inside newly generated enemy corpse loot containers with custom skill books.
        /// </summary>
        /// <param name="sender">The <see cref="EnemyDeath"/> component of the defeated enemy.</param>
        /// <param name="e">Event arguments.</param>
        /// <seealso cref="ReplaceProportionalSkillBooksInCollection"/>
        private static void HandleEnemyDeathLoot(object sender, EventArgs e)
        {
            if (!CustomSkillBookService.IsSkillBooksActive || !(sender is EnemyDeath enemyDeath))
                return;

            DaggerfallEntityBehaviour behaviour = enemyDeath.GetComponent<DaggerfallEntityBehaviour>();
            if (behaviour?.CorpseLootContainer?.Items == null)
                return;

            ReplaceProportionalSkillBooksInCollection(behaviour.CorpseLootContainer.Items, "Enemy corpse");
        }

        /// <summary>
        /// Proportionally swaps vanilla Skill Books (<c>TemplateIndex</c> <c>551</c> and <c>552</c>) in
        /// <paramref name="items"/> with custom skill books weighted by <c>eligible.Count / (13 + eligible.Count)</c>.
        /// </summary>
        /// <param name="items">The loot <see cref="ItemCollection"/> to inspect and mutate.</param>
        /// <param name="contextLabel">Human-readable source label used in diagnostic trace logs.</param>
        /// <seealso cref="CollectBooksToReplace"/>
        /// <seealso cref="SwapBooksInCollection"/>
        private static void ReplaceProportionalSkillBooksInCollection(ItemCollection items, string contextLabel)
        {
            if (items == null || items.Count == 0)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillBookLootHook.ReplaceProportionalSkillBooksInCollection: early exit ({contextLabel}, collection null or empty).");
                return;
            }

            List<CustomSkillDefinition> eligible = CustomSkillBookService.GetBookEligibleSkills();
            if (eligible.Count == 0)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillBookLootHook.ReplaceProportionalSkillBooksInCollection: early exit ({contextLabel}, 0 eligible custom skill books).");
                return;
            }

            // Proportional probability keeps vanilla vs. custom book distribution balanced as more custom skills are added
            float swapChance = (float)eligible.Count / (VanillaSkillBookCategoryCount + eligible.Count);
            List<DaggerfallUnityItem> toReplace = CollectBooksToReplace(items, swapChance);
            if (toReplace.Count == 0)
                return;

            int replacedCount = SwapBooksInCollection(items, toReplace, eligible, contextLabel);
            if (replacedCount > 0)
                CustomSkillFrameworkMod.LogTrace($"CustomSkillBookLootHook.ReplaceProportionalSkillBooksInCollection: exit ({contextLabel}, replacedCount={replacedCount}, swapChance={swapChance:F2}).");
        }

        /// <summary>
        /// Scans <paramref name="items"/> for Skill Books (<c>UselessItems2</c> template indices
        /// <c>551</c> and <c>552</c>) and selects candidates that pass the <paramref name="swapChance"/> roll.
        /// </summary>
        /// <param name="items">The source loot collection.</param>
        /// <param name="swapChance">Probability threshold in <c>[0, 1]</c> for replacing each vanilla skill book.</param>
        /// <returns>A list of vanilla skill book items selected for replacement.</returns>
        /// <seealso cref="ReplaceProportionalSkillBooksInCollection"/>
        private static List<DaggerfallUnityItem> CollectBooksToReplace(ItemCollection items, float swapChance)
        {
            var toReplace = new List<DaggerfallUnityItem>();
            for (int i = 0; i < items.Count; i++)
            {
                DaggerfallUnityItem item = items.GetItem(i);
                if (item != null &&
                    item.ItemGroup == ItemGroups.UselessItems2 &&
                    (item.TemplateIndex == 551 || item.TemplateIndex == 552) &&
                    UnityEngine.Random.value < swapChance)
                {
                    toReplace.Add(item);
                }
            }
            return toReplace;
        }

        /// <summary>
        /// Replaces each selected vanilla skill book in <paramref name="items"/> with a randomly chosen
        /// custom skill book of matching tier (<c>551</c> standard vs. <c>552</c> advanced), preserving
        /// clamped condition durability.
        /// </summary>
        /// <param name="items">The target loot <see cref="ItemCollection"/>.</param>
        /// <param name="toReplace">The list of vanilla skill books selected by <see cref="CollectBooksToReplace"/>.</param>
        /// <param name="eligible">Non-empty list of book-eligible <see cref="CustomSkillDefinition"/> entries.</param>
        /// <param name="contextLabel">Human-readable source label used in diagnostic logs.</param>
        /// <returns>The count of vanilla books successfully replaced.</returns>
        /// <seealso cref="CustomSkillBookService.CreateCustomSkillBook"/>
        private static int SwapBooksInCollection(
            ItemCollection items,
            List<DaggerfallUnityItem> toReplace,
            List<CustomSkillDefinition> eligible,
            string contextLabel)
        {
            int replacedCount = 0;
            for (int i = 0; i < toReplace.Count; i++)
            {
                DaggerfallUnityItem vanillaBook = toReplace[i];
                bool isAdvanced = vanillaBook.TemplateIndex == 552;
                CustomSkillDefinition chosenDef = eligible[UnityEngine.Random.Range(0, eligible.Count)];
                DaggerfallUnityItem customBook = CustomSkillBookService.CreateCustomSkillBook(chosenDef.SkillId, isAdvanced);
                if (customBook == null)
                {
                    Debug.LogWarning($"[CustomSkillFramework] CustomSkillBookService.CreateCustomSkillBook returned null for SkillId='{chosenDef.SkillId}' (isAdvanced={isAdvanced}).");
                    continue;
                }

                customBook.currentCondition = Mathf.Clamp(vanillaBook.currentCondition, 1, customBook.maxCondition);
                items.RemoveItem(vanillaBook);
                items.AddItem(customBook);
                replacedCount++;
                CustomSkillFrameworkMod.LogTrace($"CustomSkillBookLootHook.ReplaceProportionalSkillBooksInCollection: [{contextLabel}] replaced vanilla {(isAdvanced ? "552" : "551")} book with '{customBook.shortName}'.");
            }
            return replacedCount;
        }


        /// <summary>
        /// Records UIDs and current durability conditions of all vanilla Magic Books (<c>553</c> and <c>554</c>)
        /// in the player's inventory and wagon so subsequent study consumption can be detected.
        /// </summary>
        /// <seealso cref="ScanCollectionForMagicBooks"/>
        /// <seealso cref="CheckForConsumedMagicBookStudy"/>
        internal static void CaptureMagicBookSnapshots()
        {
            lastMagicBookSnapshots.Clear();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return;

            ScanCollectionForMagicBooks(player.Items, lastMagicBookSnapshots);
            ScanCollectionForMagicBooks(player.WagonItems, lastMagicBookSnapshots);
        }

        /// <summary>
        /// Appends <see cref="VanillaMagicBookSnapshot"/> entries for every vanilla Magic Book
        /// (<c>UselessItems2</c> template indices <c>553</c> and <c>554</c>) found in <paramref name="items"/>.
        /// </summary>
        /// <param name="items">The <see cref="ItemCollection"/> to scan.</param>
        /// <param name="output">The snapshot list populated with matching magic books.</param>
        /// <seealso cref="CaptureMagicBookSnapshots"/>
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

        /// <summary>
        /// Compares current player/wagon magic books against <see cref="lastMagicBookSnapshots"/> to detect
        /// whether a magic book lost condition or was consumed on its final charge, awarding a proportional
        /// bonus tally to an eligible unlocked custom magic skill.
        /// </summary>
        /// <seealso cref="CaptureMagicBookSnapshots"/>
        /// <seealso cref="TryAwardCustomMagicBookBonus"/>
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
                // Detect either partial durability loss or final-charge consumption (ConditionBefore == 1 -> removed)
                bool wasRead = (currentByUid.TryGetValue(prev.Uid, out int curCond) && curCond < prev.ConditionBefore) ||
                               (!currentByUid.ContainsKey(prev.Uid) && prev.ConditionBefore == 1);

                if (wasRead)
                {
                    TryAwardCustomMagicBookBonus(player, isAdvanced: prev.TemplateIndex == 554);
                    break;
                }
            }
        }

        /// <summary>
        /// Rolls a proportional bonus chance across unlocked book-eligible custom magic skills and applies
        /// a skill-book tally and HUD notification to one eligible skill within tier/level bounds.
        /// </summary>
        /// <param name="player">The active <see cref="PlayerEntity"/> receiving the study insight.</param>
        /// <param name="isAdvanced"><see langword="true"/> when the studied magic book was advanced (<c>554</c>).</param>
        /// <seealso cref="CheckForConsumedMagicBookStudy"/>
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
