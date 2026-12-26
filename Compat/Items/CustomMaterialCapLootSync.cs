using System;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Ensures non-exclusive loot and shop coexistence between <c>Configurable Armor Progression</c>
    /// and CSF custom materials: restores full custom-material stats, names, and tints when CAP
    /// replaces <c>102..108</c> items with <c>1300..1306</c>, and supports <c>UCCShopWindow</c> shelves.
    /// </summary>
    /// <seealso cref="CustomMaterialCapCompat"/>
    /// <seealso cref="CustomMaterialLootHook"/>
    internal static class CustomMaterialCapLootSync
    {
        private static bool isInitialized;

        /// <summary>
        /// Subscribes to container loot and enemy death events once per session so items converted
        /// by CAP retain or receive custom materials cleanly.
        /// </summary>
        public static void Initialize()
        {
            if (isInitialized)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("CustomMaterialCapLootSync.Initialize: early exit (already initialized).");
                return;
            }

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("CustomMaterialCapLootSync.Initialize: entry.");

            CustomMaterialCapDynamicSubclassBridge.EnsureInstalled();
            PlayerActivate.OnLootSpawned += HandleContainerLootSpawned;
            EnemyDeath.OnEnemyDeath += HandleEnemyDeath;
            isInitialized = true;

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("CustomMaterialCapLootSync.Initialize: exit (subscribed to container loot & enemy death).");
        }

        /// <summary>
        /// Scans <paramref name="collection"/> for any CAP-converted item (<c>1300..1306</c> or add-on)
        /// carrying a custom <c>nativeMaterialValue</c> and re-applies its <see cref="CustomMaterialDefinition"/>
        /// in place so CAP's replacement never strips custom names, multipliers, or tints.
        /// </summary>
        public static int RestoreCustomMaterialsOnCapItems(ItemCollection collection)
        {
            if (collection == null || collection.Count == 0 || !CustomMaterialRegistry.HasAnyMaterials)
                return 0;

            int restored = 0;
            for (int i = 0; i < collection.Count; i++)
            {
                DaggerfallUnityItem item = collection.GetItem(i);
                if (!CustomMaterialCapCompat.IsCapItem(item))
                    continue;

                CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
                if (mat == null)
                    continue;

                // Skip items that already carry this material's applied weight/value signature
                float expectedWeight = Mathf.Max(0.01f, item.ItemTemplate.baseWeight * mat.WeightMultiplier);
                float expectedChainWeight = Mathf.Max(0.01f, expectedWeight * 0.85f);
                float expectedLeatherWeight = Mathf.Max(0.01f, expectedWeight * 0.70f);
                if (Mathf.Approximately(item.weightInKg, expectedWeight) ||
                    Mathf.Approximately(item.weightInKg, expectedChainWeight) ||
                    Mathf.Approximately(item.weightInKg, expectedLeatherWeight))
                {
                    continue;
                }

                if (CustomMaterialItemApplier.ApplyDefinitionToItem(item, mat))
                    restored++;
            }

            if (restored > 0 && CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialCapLootSync.RestoreCustomMaterialsOnCapItems: exit (restored {restored} CAP item(s)).");

            return restored;
        }

        /// <summary>
        /// Maps a vanilla <see cref="Armor"/> template (<c>102..108</c>) to CAP's corresponding
        /// template index (<c>1300..1306</c>) when CAP's <c>ConvertInventory</c> is active.
        /// </summary>
        public static int ResolveShopArmorTemplateIndex(Armor vanillaArmor)
        {
            if (!CustomMaterialCapCompat.IsCapActive || !CustomMaterialCapCompat.IsConvertInventoryEnabled)
                return (int)vanillaArmor;

            switch (vanillaArmor)
            {
                case Armor.Cuirass: return 1300;
                case Armor.Gauntlets: return 1301;
                case Armor.Greaves: return 1302;
                case Armor.Left_Pauldron: return 1303;
                case Armor.Right_Pauldron: return 1304;
                case Armor.Helm: return 1305;
                case Armor.Boots: return 1306;
                default: return (int)vanillaArmor;
            }
        }

        private static void HandleContainerLootSpawned(object sender, ContainerLootSpawnedEventArgs e)
        {
            if (e?.Loot == null || !CustomMaterialRegistry.HasAnyMaterials)
                return;

            RestoreCustomMaterialsOnCapItems(e.Loot);
            CustomMaterialLootHook.ProcessItemCollection(e.Loot, forShop: false);
        }

        private static void HandleEnemyDeath(object sender, EventArgs e)
        {
            if (!CustomMaterialRegistry.HasAnyMaterials)
                return;

            var enemyDeath = sender as EnemyDeath;
            DaggerfallEntityBehaviour beh = enemyDeath != null ? enemyDeath.GetComponent<DaggerfallEntityBehaviour>() : null;
            ItemCollection items = beh?.CorpseLootContainer?.Items;
            if (items == null)
                return;

            RestoreCustomMaterialsOnCapItems(items);
            CustomMaterialLootHook.ProcessItemCollection(items, forShop: false);
        }
    }
}
