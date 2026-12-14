using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;

namespace CustomSkillFramework
{
    /// <summary>
    /// Hooks <see cref="LootTables.OnLootSpawned"/> and <see cref="EnemyDeath.OnEnemyDeath"/>
    /// to convert regular magic loot items into custom-skill enchanted items at vanilla-parity
    /// drop probabilities, and exposes direct magic item creation helpers.
    /// </summary>
    /// <seealso cref="CustomSkillEnchantmentRegistry"/>
    /// <seealso cref="CustomSkillItemTooltipHook"/>
    public static class CustomSkillLootHook
    {
        public const int DefaultLootFortifyAmount = CustomSkillEnchantmentRegistry.DefaultItemMakerFortifyAmount; // 15
        public const int VanillaEnhancesSkillEnchantmentCost = 0x384; // 900 (matches ItemBuilder.enchantmentPointCostsForNonParamTypes[(int)EnhancesSkill])

        // Item groups valid for regular magic items in ItemBuilder.CreateRegularMagicItem()
        private static readonly ItemGroups[] MagicItemGroups = new ItemGroups[]
        {
            ItemGroups.Armor,
            ItemGroups.Weapons,
            ItemGroups.MensClothing,
            ItemGroups.ReligiousItems,
            ItemGroups.Gems,
            ItemGroups.Jewellery
        };

        private static readonly HashSet<ulong> processedItemUids = new HashSet<ulong>();
        private static bool isHooked = false;
        private static int cachedRegularMagicTemplateCount = -1;

        /// <summary>
        /// Subscribes to <see cref="LootTables.OnLootSpawned"/> and <see cref="EnemyDeath.OnEnemyDeath"/>
        /// once per session.
        /// </summary>
        public static void Initialize()
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillLootHook.Initialize: enter (alreadyHooked={isHooked}).");
            if (isHooked)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillLootHook.Initialize: early exit (already initialized).");
                return;
            }

            LootTables.OnLootSpawned += HandleLootSpawned;
            EnemyDeath.OnEnemyDeath += HandleEnemyDeath;
            isHooked = true;
            CustomSkillFrameworkMod.LogTrace("CustomSkillLootHook.Initialize: exit (LootTables.OnLootSpawned + EnemyDeath.OnEnemyDeath hooked).");
        }

        /// <summary>
        /// Clears the processed item UID cache and cached magic template count (on save load or test reset).
        /// </summary>
        public static void ClearProcessedCache()
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillLootHook.ClearProcessedCache: enter (cachedUids={processedItemUids.Count}).");
            processedItemUids.Clear();
            cachedRegularMagicTemplateCount = -1;
            CustomSkillFrameworkMod.LogTrace("CustomSkillLootHook.ClearProcessedCache: exit.");
        }

        /// <summary>
        /// Returns all registered custom skills eligible for random loot enchantments.
        /// </summary>
        public static List<CustomSkillDefinition> GetLootEligibleSkills()
        {
            var eligible = new List<CustomSkillDefinition>();
            foreach (var kvp in CustomSkillRegistry.Definitions)
            {
                CustomSkillDefinition def = kvp.Value;
                if (IsSkillLootEligible(def))
                    eligible.Add(def);
            }
            return eligible;
        }

        /// <summary>
        /// Generates a brand-new, vanilla-parity enchanted item for a specific (or random eligible) custom skill.
        /// Can be called directly by other mods via the <c>CreateCustomSkillMagicItem</c> ModMessage.
        /// </summary>
        public static DaggerfallUnityItem CreateCustomSkillMagicItem(string specificSkillId = null, int fortifyAmount = DefaultLootFortifyAmount)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillLootHook.CreateCustomSkillMagicItem: enter (specificSkillId='{specificSkillId ?? "null"}', fortifyAmount={fortifyAmount}).");

            CustomSkillDefinition chosenDef = ResolveTargetSkill(specificSkillId);
            if (chosenDef == null)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillLootHook.CreateCustomSkillMagicItem: early exit (no loot-eligible skill resolved for '{specificSkillId ?? "<random>"}').");
                return null;
            }

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            int playerLevel = player != null ? player.Level : 1;
            Genders gender = player != null ? player.Gender : Genders.Male;
            Races race = player != null ? player.Race : Races.Breton;

            DaggerfallUnityItem item = CreateBaseMagicItem(playerLevel, gender, race);
            if (item == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillLootHook.CreateCustomSkillMagicItem: early exit (CreateBaseMagicItem returned null).");
                return null;
            }

            ApplyCustomSkillEnchantmentToMagicItem(item, chosenDef, fortifyAmount);
            processedItemUids.Add(item.UID);
            CustomSkillFrameworkMod.LogTrace($"CustomSkillLootHook.CreateCustomSkillMagicItem: exit (item='{item.shortName}', SkillId='{chosenDef.SkillId}', uid={item.UID}).");
            return item;
        }

        /// <summary>
        /// Instantiates a random unenchanted base item across <see cref="MagicItemGroups"/>,
        /// excluding arrows from weapon selection to match DFU's regular magic item pool.
        /// </summary>
        private static DaggerfallUnityItem CreateBaseMagicItem(int playerLevel, Genders gender, Races race)
        {
            ItemGroups group = MagicItemGroups[UnityEngine.Random.Range(0, MagicItemGroups.Length)];
            if (group == ItemGroups.MensClothing && gender == Genders.Female)
                group = ItemGroups.WomensClothing;

            if (group == ItemGroups.Weapons)
            {
                DaggerfallUnityItem weapon = ItemBuilder.CreateRandomWeapon(playerLevel);
                while (weapon != null && weapon.GroupIndex == 18) // Exclude arrows
                    weapon = ItemBuilder.CreateRandomWeapon(playerLevel);
                return weapon;
            }

            if (group == ItemGroups.Armor)
                return ItemBuilder.CreateRandomArmor(playerLevel, gender, race);

            if (group == ItemGroups.MensClothing || group == ItemGroups.WomensClothing)
                return ItemBuilder.CreateRandomClothing(gender, race);

            if (group == ItemGroups.ReligiousItems)
                return ItemBuilder.CreateRandomReligiousItem();

            if (group == ItemGroups.Gems)
                return ItemBuilder.CreateRandomGem();

            return ItemBuilder.CreateRandomJewellery();
        }


        /// <summary>
        /// Evaluates an ItemCollection for vanilla-parity custom skill magic item conversion.
        /// Can be invoked by third-party loot mods via the 'RollCustomSkillLoot' ModMessage.
        /// </summary>
        public static int ProcessItemCollection(ItemCollection collection, float? overrideConversionChance = null)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillLootHook.ProcessItemCollection: enter (itemCount={collection?.Count ?? 0}, overrideChance={overrideConversionChance?.ToString("F3") ?? "default"}).");

            if (collection == null || collection.Count == 0)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillLootHook.ProcessItemCollection: early exit (null or empty collection).");
                return 0;
            }

            List<CustomSkillDefinition> eligible = GetLootEligibleSkills();
            if (eligible.Count == 0)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillLootHook.ProcessItemCollection: early exit (0 loot-eligible custom skills).");
                return 0;
            }

            float conversionChance = overrideConversionChance ?? ComputeVanillaParityConversionProbability(eligible.Count);
            if (conversionChance <= 0f)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillLootHook.ProcessItemCollection: early exit (conversionChance={conversionChance:F3} <= 0).");
                return 0;
            }

            int convertedCount = 0;
            for (int i = 0; i < collection.Count; i++)
            {
                DaggerfallUnityItem item = collection.GetItem(i);
                if (item == null || item.UID == 0)
                    continue;

                if (!processedItemUids.Add(item.UID))
                    continue;

                if (TryConvertMagicItem(item, eligible, conversionChance))
                    convertedCount++;
            }

            CustomSkillFrameworkMod.LogTrace($"CustomSkillLootHook.ProcessItemCollection: exit (itemCount={collection.Count}, chance={conversionChance:F3}, convertedCount={convertedCount}).");
            return convertedCount;
        }


        /// <summary>
        /// Exact vanilla parity probability: K / (N_regularMagicTemplates + K),
        /// giving each custom skill the exact same drop rate as any individual vanilla EnhancesSkill template.
        /// </summary>
        public static float ComputeVanillaParityConversionProbability(int eligibleCustomSkillCount)
        {
            if (eligibleCustomSkillCount <= 0)
                return 0f;

            int vanillaTemplateCount = GetRegularMagicTemplateCount();
            return (float)eligibleCustomSkillCount / (vanillaTemplateCount + eligibleCustomSkillCount);
        }

        /// <summary>
        /// Counts regular magic item templates in <see cref="ItemHelper.MagicItemTemplates"/>,
        /// caching the result or returning <c>140</c> if <see cref="ItemHelper"/> is unavailable.
        /// </summary>
        private static int GetRegularMagicTemplateCount()
        {
            if (cachedRegularMagicTemplateCount > 0)
                return cachedRegularMagicTemplateCount;

            try
            {
                MagicItemTemplate[] templates = DaggerfallUnity.Instance?.ItemHelper?.MagicItemTemplates;
                if (templates != null && templates.Length > 0)
                {
                    int count = templates.Count(t => t.type == MagicItemTypes.RegularMagicItem);
                    if (count > 0)
                    {
                        cachedRegularMagicTemplateCount = count;
                        return count;
                    }
                }
            }
            catch (Exception ex)
            {
                // ItemHelper may not be initialized yet during early startup or headless tests; use default template count
                CustomSkillFrameworkMod.LogTrace($"CustomSkillLootHook.GetRegularMagicTemplateCount: falling back to 140 ({ex.Message}).");
            }

            return 140; // Fallback approximate count if ItemHelper is not yet populated
        }

        private static void HandleLootSpawned(object sender, TabledLootSpawnedEventArgs e)
        {
            if (e?.Items == null || e.Items.Count == 0)
                return;

            int converted = ProcessItemCollection(e.Items);
            if (converted > 0)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillLootHook converted {converted} magic item(s) in tabled loot (Key='{e.Key}').");
            }
        }

        /// <summary>
        /// Scans corpse loot markers spawned near a dying enemy and rolls eligible magic items
        /// for custom skill enchantment conversion.
        /// </summary>
        private static void HandleEnemyDeath(object sender, EventArgs e)
        {
            if (!(sender is Component comp) || !HasAnyLootEligibleSkill())
                return;

            // EnemyDeath spawns a corpse DaggerfallLoot marker near the enemy's position on the same frame
            ConvertNearbyCorpseLoot(comp.transform.position);
        }

        /// <summary>
        /// Returns whether <paramref name="def"/> is enabled for random loot enchantments and
        /// currently unlocked (or flagged <see cref="CustomSkillDefinition.AllowLootWhileHidden"/>).
        /// </summary>
        private static bool IsSkillLootEligible(CustomSkillDefinition def)
        {
            return def != null &&
                   def.AllowLootEnchantments &&
                   (SkillUnlockManager.IsSkillUnlocked(def.SkillId) || def.AllowLootWhileHidden);
        }

        /// <summary>
        /// Fast-path check for whether at least one registered custom skill is eligible for loot conversion.
        /// </summary>
        private static bool HasAnyLootEligibleSkill()
        {
            foreach (var kvp in CustomSkillRegistry.Definitions)
            {
                if (IsSkillLootEligible(kvp.Value))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Finds <see cref="LootContainerTypes.CorpseMarker"/> containers within 2 meters of
        /// <paramref name="deathPos"/> and processes their items for custom skill loot conversion.
        /// </summary>
        private static void ConvertNearbyCorpseLoot(Vector3 deathPos)
        {
            DaggerfallLoot[] nearbyLoot = UnityEngine.Object.FindObjectsOfType<DaggerfallLoot>();
            for (int i = 0; i < nearbyLoot.Length; i++)
            {
                DaggerfallLoot loot = nearbyLoot[i];
                if (loot == null ||
                    loot.ContainerType != LootContainerTypes.CorpseMarker ||
                    loot.Items == null ||
                    loot.Items.Count == 0)
                {
                    continue;
                }

                if ((loot.transform.position - deathPos).sqrMagnitude <= 4.0f)
                {
                    int converted = ProcessItemCollection(loot.Items);
                    if (converted > 0)
                    {
                        CustomSkillFrameworkMod.LogTrace($"CustomSkillLootHook converted {converted} magic item(s) on enemy corpse '{loot.entityName}'.");
                    }
                }
            }
        }

        private static bool TryConvertMagicItem(
            DaggerfallUnityItem item,
            List<CustomSkillDefinition> eligibleSkills,
            float conversionChance)
        {
            // Only convert regular non-artifact magic items (never touch unique artifacts or already custom-enchanted items)
            if (item == null || !item.IsEnchanted || item.IsArtifact)
                return false;

            if (CustomSkillEnchantmentRegistry.HasCustomEnchantments(item))
                return false;

            if (item.legacyMagic == null || item.legacyMagic.Length == 0)
                return false;

            if (UnityEngine.Random.value >= conversionChance)
                return false;

            CustomSkillDefinition chosen = eligibleSkills[UnityEngine.Random.Range(0, eligibleSkills.Count)];
            ApplyCustomSkillEnchantmentToMagicItem(item, chosen, DefaultLootFortifyAmount);
            return true;
        }
        private static void ApplyCustomSkillEnchantmentToMagicItem(
        DaggerfallUnityItem item,
        CustomSkillDefinition skillDef,
        int fortifyAmount)
        {
            if (item == null || skillDef == null)
                return;
            // Clear vanilla MAGIC.DEF legacy powers so the item cleanly represents a single vanilla-style EnhancesSkill item
            item.legacyMagic = null;
            string baseName = item.ItemTemplate.name;
            if (string.IsNullOrWhiteSpace(baseName))
                baseName = "Magic Item";
            item.shortName = $"{baseName} of {skillDef.DisplayName}";
            if (item.maxCondition <= 0)
                item.maxCondition = 500;
            item.currentCondition = item.maxCondition;
            if (item.value < VanillaEnhancesSkillEnchantmentCost)
                item.value = VanillaEnhancesSkillEnchantmentCost;
            CustomSkillEnchantmentRegistry.EnchantItem(item, skillDef.SkillId, fortifyAmount);
            CustomSkillFrameworkMod.LogTrace($"Generated custom skill magic loot: '{item.shortName}' (+{fortifyAmount} {skillDef.DisplayName}, UID={item.UID}).");
        }
        private static CustomSkillDefinition ResolveTargetSkill(string specificSkillId)
        {
            if (!string.IsNullOrWhiteSpace(specificSkillId))
            {
                if (CustomSkillRegistry.Definitions.TryGetValue(specificSkillId, out CustomSkillDefinition exact))
                    return exact;

                foreach (var kvp in CustomSkillRegistry.Definitions)
                {
                    if (string.Equals(kvp.Value.DisplayName, specificSkillId, StringComparison.OrdinalIgnoreCase))
                        return kvp.Value;
                }
                return null;
            }

            List<CustomSkillDefinition> eligible = GetLootEligibleSkills();
            if (eligible.Count == 0)
                return null;

            return eligible[UnityEngine.Random.Range(0, eligible.Count)];
        }
    }
}