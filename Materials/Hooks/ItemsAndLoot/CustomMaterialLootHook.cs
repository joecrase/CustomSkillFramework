using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    /// <summary>
    /// Hooks <see cref="LootTables.OnLootSpawned"/>, <see cref="EnemyEntity.OnLootSpawned"/>, and
    /// <see cref="DaggerfallTradeWindow"/> push events to roll and apply eligible custom materials
    /// onto generated weapons and armor using weighted drop tables and tag filters.
    /// </summary>
    /// <seealso cref="CustomMaterialUccShopCompat"/>
    /// <seealso cref="CustomMaterialItemApplier"/>
    public static class CustomMaterialLootHook
    {
        /// <summary>Baseline vanilla material pool weight used when computing conversion probability.</summary>
        public const int VanillaMaterialPoolSize = 10;

        private static readonly HashSet<ulong> processedItemUids = new HashSet<ulong>();
        private static bool isHooked = false;
        private static EventHandler<EnemyLootSpawnedEventArgs> stashedExternalEnemyLootHandlers;
        private static int lootIsolationDepth = 0;

        /// <summary>
        /// Temporarily removes external <see cref="EnemyEntity.OnLootSpawned"/> subscribers (such as
        /// <c>GuaranteedIngredientLootdrops</c> which assumes <c>EntityBehaviour != null</c>) while
        /// keeping CSF's own <see cref="HandleEnemyLootSpawned"/> active during automated tests.
        /// </summary>
        internal static void BeginTestSuiteIsolation()
        {
            lootIsolationDepth++;
            if (lootIsolationDepth > 1)
                return;

            System.Reflection.FieldInfo evtField = typeof(EnemyEntity).GetField(
                nameof(EnemyEntity.OnLootSpawned),
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            if (evtField == null)
                return;

            var current = evtField.GetValue(null) as EventHandler<EnemyLootSpawnedEventArgs>;
            if (current == null)
                return;

            stashedExternalEnemyLootHandlers = null;
            Delegate[] invocationList = current.GetInvocationList();
            for (int i = 0; i < invocationList.Length; i++)
            {
                if (invocationList[i] is EventHandler<EnemyLootSpawnedEventArgs> handler &&
                    handler != HandleEnemyLootSpawned)
                {
                    EnemyEntity.OnLootSpawned -= handler;
                    stashedExternalEnemyLootHandlers += handler;
                }
            }
        }

        /// <summary>
        /// Restores any external <see cref="EnemyEntity.OnLootSpawned"/> subscribers stashed by
        /// <see cref="BeginTestSuiteIsolation"/>.
        /// </summary>
        internal static void EndTestSuiteIsolation()
        {
            if (lootIsolationDepth <= 0)
                return;

            lootIsolationDepth--;
            if (lootIsolationDepth > 0 || stashedExternalEnemyLootHandlers == null)
                return;

            EnemyEntity.OnLootSpawned += stashedExternalEnemyLootHandlers;
            stashedExternalEnemyLootHandlers = null;
        }

        /// <summary>
        /// Subscribes to loot-table, enemy-spawn, and trade-window events once per session.
        /// </summary>
        public static void Initialize()
        {
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialLootHook.Initialize: enter (alreadyHooked={isHooked}).");
            if (isHooked)
            {
                CustomSkillFrameworkMod.LogTrace("CustomMaterialLootHook.Initialize: early exit (already initialized).");
                return;
            }

            LootTables.OnLootSpawned += HandleLootSpawned;
            EnemyEntity.OnLootSpawned += HandleEnemyLootSpawned;
            WindowRouter.OnWindowPushed<DaggerfallTradeWindow>(HandleTradeWindowPushed);
            CustomMaterialUccShopCompat.Initialize();
            CustomMaterialCapLootSync.Initialize();
            isHooked = true;
            CustomSkillFrameworkMod.LogTrace("CustomMaterialLootHook.Initialize: exit (LootTables + EnemyEntity + TradeWindow + UCCShopCompat hooked).");
        }

        /// <summary>
        /// Clears the processed item UID cache (and delegates to <see cref="CustomMaterialUccShopCompat.ClearProcessedCache"/>).
        /// </summary>
        public static void ClearProcessedCache()
        {
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialLootHook.ClearProcessedCache: enter (cachedUids={processedItemUids.Count}).");
            processedItemUids.Clear();
            CustomMaterialUccShopCompat.ClearProcessedCache();
            CustomSkillFrameworkMod.LogTrace("CustomMaterialLootHook.ClearProcessedCache: exit.");
        }

        /// <summary>
        /// Marks <paramref name="uid"/> as processed so neither standard loot hooks nor UCC shop hooks roll it twice.
        /// </summary>
        internal static bool TryMarkProcessedUid(ulong uid)
        {
            return uid != 0 && processedItemUids.Add(uid);
        }

        /// <summary>
        /// Returns all non-fallback registered custom materials eligible for loot or shop generation
        /// at <paramref name="playerLevel"/>.
        /// </summary>
        public static List<CustomMaterialDefinition> GetEligibleMaterials(bool forShop, int playerLevel)
        {
            var eligible = new List<CustomMaterialDefinition>();
            if (!CustomMaterialRegistry.HasAnyMaterials)
                return eligible;

            foreach (var kvp in CustomMaterialRegistry.DefinitionsById)
            {
                CustomMaterialDefinition mat = kvp.Value;
                if (mat == null || mat.IsFallback || mat.DropWeight <= 0f)
                    continue;
                if (forShop && !mat.AllowShops)
                    continue;
                if (!forShop && !mat.AllowLoot)
                    continue;
                if (playerLevel < mat.MinPlayerLevel)
                    continue;

                eligible.Add(mat);
            }
            return eligible;
        }

        /// <summary>
        /// Iterates all unprocessed weapons and armor in <paramref name="collection"/> and rolls
        /// eligible custom material conversions for loot or merchant inventories.
        /// </summary>
        public static int ProcessItemCollection(
            ItemCollection collection,
            bool forShop = false,
            float? overrideConversionChance = null,
            int? overridePlayerLevel = null)
        {
            if (collection == null || collection.Count == 0 || !CustomMaterialRegistry.HasAnyMaterials)
                return 0;

            int playerLevel = overridePlayerLevel ?? (GameManager.Instance?.PlayerEntity?.Level ?? 1);
            List<CustomMaterialDefinition> eligible = GetEligibleMaterials(forShop, playerLevel);
            if (eligible.Count == 0)
                return 0;

            int convertedCount = 0;
            for (int i = 0; i < collection.Count; i++)
            {
                DaggerfallUnityItem item = collection.GetItem(i);
                if (item == null || item.UID == 0)
                    continue;

                if (!processedItemUids.Add(item.UID))
                    continue;

                if (TryApplyRandomMaterialToItem(item, eligible, overrideConversionChance))
                    convertedCount++;
            }
            return convertedCount;
        }

        /// <summary>
        /// Filters <paramref name="eligiblePool"/> by <paramref name="item"/>'s target tags, rolls
        /// conversion probability, and applies a weighted random custom material if selected.
        /// </summary>
        internal static bool TryApplyRandomMaterialToItem(
            DaggerfallUnityItem item,
            List<CustomMaterialDefinition> eligiblePool,
            float? overrideConversionChance = null)
        {
            if (!IsEligibleBaseItem(item) || eligiblePool == null || eligiblePool.Count == 0)
                return false;

            float totalWeight = 0f;
            var matching = new List<CustomMaterialDefinition>(eligiblePool.Count);
            for (int i = 0; i < eligiblePool.Count; i++)
            {
                CustomMaterialDefinition mat = eligiblePool[i];
                if (ItemMatchesMaterialTargetTags(item, mat))
                {
                    matching.Add(mat);
                    totalWeight += mat.DropWeight;
                }
            }

            if (matching.Count == 0 || totalWeight <= 0f)
                return false;

            float chance = overrideConversionChance ?? (totalWeight / (VanillaMaterialPoolSize + totalWeight));
            if (chance <= 0f || UnityEngine.Random.value >= chance)
                return false;

            float roll = UnityEngine.Random.Range(0f, totalWeight);
            float cumulative = 0f;
            CustomMaterialDefinition chosen = matching[matching.Count - 1];
            for (int i = 0; i < matching.Count; i++)
            {
                cumulative += matching[i].DropWeight;
                if (roll <= cumulative)
                {
                    chosen = matching[i];
                    break;
                }
            }

            return CustomMaterialItemApplier.ApplyDefinitionToItem(item, chosen);
        }

        /// <summary>
        /// Returns whether <paramref name="item"/> is a non-artifact, non-custom-material weapon
        /// (excluding arrows) or armor piece eligible for random material conversion.
        /// </summary>
        private static bool IsEligibleBaseItem(DaggerfallUnityItem item)
        {
            if (item == null || item.IsArtifact)
                return false;
            if (CustomMaterialRegistry.GetByValue(CustomMaterialRriCompat.ResolveRawMaterialValue(item)) != null)
                return false;
            if (item.ItemGroup == ItemGroups.Weapons)
                return item.TemplateIndex != (int)Weapons.Arrow;
            if (item.ItemGroup == ItemGroups.Armor)
                return true;
            return false;
        }

        /// <summary>
        /// Evaluates whether <paramref name="item"/> is permitted by <paramref name="mat"/>'s
        /// blacklist (<see cref="CustomMaterialDefinition.ExcludeWeaponTags"/>, <see cref="CustomMaterialDefinition.ExcludeArmorTags"/>)
        /// and whitelist (<see cref="CustomMaterialDefinition.TargetWeaponTags"/>, <see cref="CustomMaterialDefinition.TargetArmorTags"/>)
        /// filters. Blacklist matches always take precedence over whitelist matches.
        /// </summary>
        internal static bool ItemMatchesMaterialTargetTags(DaggerfallUnityItem item, CustomMaterialDefinition mat)
        {
            if (item == null || mat == null)
                return false;

            if (item.ItemGroup == ItemGroups.Weapons && ItemMatchesExcludeTags(item, mat.ExcludeWeaponTags))
                return false;

            if (item.ItemGroup == ItemGroups.Armor && ItemMatchesExcludeTags(item, mat.ExcludeArmorTags))
                return false;

            bool hasWeaponTags = HasNonEmptyEntries(mat.TargetWeaponTags);
            bool hasArmorTags = HasNonEmptyEntries(mat.TargetArmorTags);

            if (!hasWeaponTags && !hasArmorTags)
                return true;

            if (item.ItemGroup == ItemGroups.Weapons)
            {
                if (!hasWeaponTags)
                    return false;
                return ItemMatchesTargetTags(item, mat.TargetWeaponTags);
            }

            if (item.ItemGroup == ItemGroups.Armor)
            {
                if (hasArmorTags)
                    return ItemMatchesTargetTags(item, mat.TargetArmorTags);

                // Backwards compatibility: allow legacy armor/shield tags placed in TargetWeaponTags when TargetArmorTags is omitted.
                return ContainsLegacyArmorTag(mat.TargetWeaponTags) && ItemMatchesTargetTags(item, mat.TargetWeaponTags);
            }

            return false;
        }

        /// <summary>
        /// Returns <see langword="true"/> when <paramref name="item"/> matches any non-empty blacklist
        /// entry in <paramref name="excludeTags"/> (ignoring <c>"None"</c> entries).
        /// </summary>
        internal static bool ItemMatchesExcludeTags(DaggerfallUnityItem item, List<string> excludeTags)
        {
            if (item == null || excludeTags == null || excludeTags.Count == 0)
                return false;

            string templateName = item.ItemTemplate.name ?? string.Empty;
            string enumName = ResolveItemEnumName(item);
            string groupName = item.ItemGroup.ToString();

            for (int i = 0; i < excludeTags.Count; i++)
            {
                string tag = excludeTags[i];
                if (string.IsNullOrWhiteSpace(tag))
                    continue;

                string trimmed = tag.Trim();
                if (string.Equals(trimmed, "None", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (MatchesSingleTargetTag(item, trimmed, groupName, enumName, templateName))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Checks whether <paramref name="item"/> satisfies at least one tag in <paramref name="targetTags"/>
        /// (or returns <see langword="false"/> if <c>"None"</c> is present; <see langword="true"/> when empty).
        /// </summary>
        internal static bool ItemMatchesTargetTags(DaggerfallUnityItem item, List<string> targetTags)
        {
            if (targetTags == null || targetTags.Count == 0)
                return true;

            string templateName = item.ItemTemplate.name ?? string.Empty;
            string enumName = ResolveItemEnumName(item);
            string groupName = item.ItemGroup.ToString();

            bool matchedAny = false;
            for (int i = 0; i < targetTags.Count; i++)
            {
                string tag = targetTags[i];
                if (string.IsNullOrWhiteSpace(tag))
                    continue;

                string trimmed = tag.Trim();
                if (string.Equals(trimmed, "None", StringComparison.OrdinalIgnoreCase))
                    return false;

                if (!matchedAny && MatchesSingleTargetTag(item, trimmed, groupName, enumName, templateName))
                    matchedAny = true;
            }
            return matchedAny;
        }

        private static bool HasNonEmptyEntries(List<string> list)
        {
            if (list == null || list.Count == 0)
                return false;
            for (int i = 0; i < list.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(list[i]))
                    return true;
            }
            return false;
        }

        private static bool ContainsLegacyArmorTag(List<string> tags)
        {
            for (int i = 0; i < tags.Count; i++)
            {
                string t = tags[i]?.Trim();
                if (string.IsNullOrEmpty(t))
                    continue;
                if (string.Equals(t, "Armor", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(t, "Shield", StringComparison.OrdinalIgnoreCase) ||
                    Enum.TryParse(t, ignoreCase: true, out Armor _))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Resolves the <see cref="Weapons"/> or <see cref="Armor"/> enum name for <paramref name="item"/>.
        /// </summary>
        private static string ResolveItemEnumName(DaggerfallUnityItem item)
        {
            if (CustomMaterialRriCompat.TryGetLootTagKeywords(item, out string rriTagKeywords))
                return rriTagKeywords;

            if (CustomTomeOfBattleAddendumCompat.TryGetLootTagKeywords(item, out string tobaTagKeywords))
                return tobaTagKeywords;

            if (item.ItemGroup == ItemGroups.Weapons && Enum.IsDefined(typeof(Weapons), item.TemplateIndex))
                return ((Weapons)item.TemplateIndex).ToString();

            if (item.ItemGroup == ItemGroups.Armor)
            {
                if (Enum.IsDefined(typeof(Armor), item.TemplateIndex))
                    return ((Armor)item.TemplateIndex).ToString();

                if (CustomMaterialCapCompat.IsCapItem(item))
                {
                    switch (CustomMaterialCapCompat.ResolveCapBaseTextureRecord(item))
                    {
                        case ModCompatKeys.CAP_REC_BOOTS: return nameof(Armor.Boots);
                        case ModCompatKeys.CAP_REC_CUIRASS: return nameof(Armor.Cuirass);
                        case ModCompatKeys.CAP_REC_GAUNTLETS: return nameof(Armor.Gauntlets);
                        case ModCompatKeys.CAP_REC_GREAVES: return nameof(Armor.Greaves);
                        case ModCompatKeys.CAP_REC_HELM: return nameof(Armor.Helm);
                        case ModCompatKeys.CAP_REC_LEFT_PAULDRON: return nameof(Armor.Left_Pauldron);
                        case ModCompatKeys.CAP_REC_RIGHT_PAULDRON: return nameof(Armor.Right_Pauldron);
                    }
                }

            }

            return string.Empty;
        }

        /// <summary>
        /// Evaluates a single trimmed target tag against <paramref name="item"/>'s category, shield flag,
        /// enum name, and template name.
        /// </summary>
        private static bool MatchesSingleTargetTag(
            DaggerfallUnityItem item,
            string trimmedTag,
            string groupName,
            string enumName,
            string templateName)
        {
            if (item.ItemGroup == ItemGroups.Weapons && string.Equals(trimmedTag, "Weapon", StringComparison.OrdinalIgnoreCase))
                return true;

            if (item.ItemGroup == ItemGroups.Armor && string.Equals(trimmedTag, "Armor", StringComparison.OrdinalIgnoreCase))
                return !item.IsShield;

            if (item.ItemGroup == ItemGroups.Armor && !item.IsShield)
            {
                int rawMat = CustomMaterialRriCompat.ResolveRawMaterialValue(item);
                bool hasCapTier = CustomMaterialCapCompat.TryResolveActiveCapArmorType(item, out int capTier);

                if (string.Equals(trimmedTag, "Leather", StringComparison.OrdinalIgnoreCase))
                    return rawMat == (int)ArmorMaterialTypes.Leather || (hasCapTier && capTier == ModCompatKeys.CAP_TYPE_LEATHER);

                if (string.Equals(trimmedTag, "Chain", StringComparison.OrdinalIgnoreCase))
                    return rawMat == (int)ArmorMaterialTypes.Chain || rawMat == (int)ArmorMaterialTypes.Chain2 || (hasCapTier && capTier == ModCompatKeys.CAP_TYPE_CHAIN);

                if (string.Equals(trimmedTag, "Plate", StringComparison.OrdinalIgnoreCase))
                    return rawMat >= (int)ArmorMaterialTypes.Iron || (hasCapTier && capTier == ModCompatKeys.CAP_TYPE_PLATE);
            }

            if (string.Equals(trimmedTag, "Shield", StringComparison.OrdinalIgnoreCase))
                return item.IsShield;

            if (string.Equals(trimmedTag, VisualArmorTokenParser.SCOPE_RRI, StringComparison.OrdinalIgnoreCase))
                return CustomMaterialRriCompat.IsRriItem(item);

            if (string.Equals(trimmedTag, VisualArmorTokenParser.SCOPE_CAP, StringComparison.OrdinalIgnoreCase))
                return CustomMaterialCapCompat.IsCapItem(item);

            if (string.Equals(trimmedTag, VisualArmorTokenParser.SCOPE_VANILLA, StringComparison.OrdinalIgnoreCase))
                return !CustomMaterialRriCompat.IsRriItem(item) && !CustomMaterialCapCompat.IsCapItem(item);

            if (string.Equals(trimmedTag, groupName, StringComparison.OrdinalIgnoreCase))
                return true;

            if (!string.IsNullOrEmpty(enumName) && enumName.IndexOf(trimmedTag, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            return !string.IsNullOrEmpty(templateName) && templateName.IndexOf(trimmedTag, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Rolls custom material conversions on items generated from DFU tabled loot containers.
        /// </summary>
        private static void HandleLootSpawned(object sender, TabledLootSpawnedEventArgs e)
        {
            if (e?.Items == null || e.Items.Count == 0)
                return;

            int converted = ProcessItemCollection(e.Items, forShop: false);
            if (converted > 0)
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialLootHook: applied custom materials to {converted} loot item(s) (Key='{e.Key}').");
        }

        /// <summary>
        /// Rolls custom material conversions on newly spawned enemy inventories and syncs enemy armor ratings.
        /// </summary>
        private static void HandleEnemyLootSpawned(object sender, EnemyLootSpawnedEventArgs e)
        {
            if (e?.Items == null || e.Items.Count == 0)
                return;

            int converted = ProcessItemCollection(e.Items, forShop: false);
            if (converted > 0)
            {
                if (sender is EnemyEntity spawnedEnemy)
                    CustomMaterialEntityArmorSync.SyncEnemyArmorValues(spawnedEnemy);
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialLootHook: applied custom materials to {converted} enemy loot item(s) (Enemy='{e.EnemyCareer?.Name ?? "Unknown"}').");
            }
        }

        /// <summary>
        /// Rolls shop-eligible custom material conversions on merchant stock when a trade window opens.
        /// </summary>
        private static void HandleTradeWindowPushed(DaggerfallTradeWindow tradeWindow)
        {
            if (tradeWindow == null || tradeWindow.MerchantItems == null || tradeWindow.MerchantItems.Count == 0)
                return;

            CustomMaterialCapLootSync.RestoreCustomMaterialsOnCapItems(tradeWindow.MerchantItems);
            int converted = ProcessItemCollection(tradeWindow.MerchantItems, forShop: true);
            for (int i = 0; i < tradeWindow.MerchantItems.Count; i++)
            {
                DaggerfallUnityItem shopItem = tradeWindow.MerchantItems.GetItem(i);
                if (shopItem != null && CustomMaterialCapCompat.IsCapItem(shopItem) && CustomMaterialRegistry.GetMaterialForItem(shopItem) == null)
                    CustomMaterialCapVisualBridge.SyncVanillaCapItemVisuals(shopItem);
            }
            if (converted > 0)
                tradeWindow.Refresh();
            if (converted > 0)
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialLootHook: applied custom materials to {converted} merchant item(s).");
        }
    }
}
