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
    public static class CustomMaterialLootHook
    {
        public const int VanillaMaterialPoolSize = 10;

        private static readonly HashSet<ulong> processedItemUids = new HashSet<ulong>();
        private static bool isHooked = false;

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
            isHooked = true;
            CustomSkillFrameworkMod.LogTrace("CustomMaterialLootHook.Initialize: exit (LootTables + EnemyEntity + TradeWindow + UCCShopCompat hooked).");
        }

        public static void ClearProcessedCache()
        {
            processedItemUids.Clear();
            CustomMaterialUccShopCompat.ClearProcessedCache();
        }

        internal static bool TryMarkProcessedUid(ulong uid)
        {
            return uid != 0 && processedItemUids.Add(uid);
        }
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
                if (ItemMatchesTargetTags(item, mat.TargetWeaponTags))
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

        private static bool IsEligibleBaseItem(DaggerfallUnityItem item)
        {
            if (item == null || item.IsArtifact)
                return false;
            if (CustomMaterialRegistry.GetByValue(item.NativeMaterialValue) != null)
                return false;
            if (item.ItemGroup == ItemGroups.Weapons)
                return item.TemplateIndex != (int)Weapons.Arrow;
            if (item.ItemGroup == ItemGroups.Armor)
                return true;
            return false;
        }


        internal static bool ItemMatchesTargetTags(DaggerfallUnityItem item, List<string> targetTags)
        {
            if (targetTags == null || targetTags.Count == 0)
                return true;

            string templateName = item.ItemTemplate.name ?? string.Empty;
            string enumName = string.Empty;
            if (item.ItemGroup == ItemGroups.Weapons && Enum.IsDefined(typeof(Weapons), item.TemplateIndex))
                enumName = ((Weapons)item.TemplateIndex).ToString();
            else if (item.ItemGroup == ItemGroups.Armor && Enum.IsDefined(typeof(Armor), item.TemplateIndex))
                enumName = ((Armor)item.TemplateIndex).ToString();

            string groupName = item.ItemGroup.ToString();
            bool isShield = item.IsShield;

            for (int i = 0; i < targetTags.Count; i++)
            {
                string tag = targetTags[i];
                if (string.IsNullOrWhiteSpace(tag))
                    continue;

                string trimmed = tag.Trim();
                if (item.ItemGroup == ItemGroups.Weapons && string.Equals(trimmed, "Weapon", StringComparison.OrdinalIgnoreCase))
                    return true;
                if (item.ItemGroup == ItemGroups.Armor && string.Equals(trimmed, "Armor", StringComparison.OrdinalIgnoreCase))
                    return !isShield;
                if (string.Equals(trimmed, "Shield", StringComparison.OrdinalIgnoreCase))
                    return isShield;
                if (string.Equals(trimmed, groupName, StringComparison.OrdinalIgnoreCase))
                    return true;
                if (!string.IsNullOrEmpty(enumName) &&
                    enumName.IndexOf(trimmed, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
                if (!string.IsNullOrEmpty(templateName) &&
                    templateName.IndexOf(trimmed, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static void HandleLootSpawned(object sender, TabledLootSpawnedEventArgs e)
        {
            if (e?.Items == null || e.Items.Count == 0)
                return;

            int converted = ProcessItemCollection(e.Items, forShop: false);
            if (converted > 0)
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialLootHook: applied custom materials to {converted} loot item(s) (Key='{e.Key}').");
        }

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

        private static void HandleTradeWindowPushed(DaggerfallTradeWindow tradeWindow)
        {
            if (tradeWindow == null || tradeWindow.MerchantItems == null || tradeWindow.MerchantItems.Count == 0)
                return;

            int converted = ProcessItemCollection(tradeWindow.MerchantItems, forShop: true);
            if (converted > 0)
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialLootHook: applied custom materials to {converted} merchant item(s).");
        }
    }
}
