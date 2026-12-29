using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;

namespace CustomSkillFramework
{
    /// <summary>
    /// Serializable record binding a custom skill fortification amount to a specific
    /// <see cref="DaggerfallUnityItem"/> instance via its unique <see cref="DaggerfallUnityItem.UID"/>.
    /// </summary>
    /// <seealso cref="CustomSkillEnchantmentRegistry"/>
    [Serializable]
    public class ItemCustomSkillEnchantment
    {
        /// <summary>Unique <see cref="DaggerfallUnityItem.UID"/> of the enchanted item.</summary>
        public ulong ItemUid;

        /// <summary>Identifier of the custom skill fortified or drained by this enchantment.</summary>
        public string SkillId;

        /// <summary>Signed skill bonus (or drain when negative) applied while equipped.</summary>
        public int FortifyAmount;
    }

    /// <summary>
    /// Central registry and equipment-modifier synchronizer for custom skill item enchantments,
    /// supporting both UID-indexed sidecar records and Item Maker <c>CustomSkill:</c> tags.
    /// </summary>
    /// <seealso cref="ItemCustomSkillEnchantment"/>
    /// <seealso cref="CustomSkillEnchantmentSyncBehaviour"/>
    public static class CustomSkillEnchantmentRegistry
    {
        /// <summary>Prefix used in <see cref="CustomEnchantment.CustomParam"/> to tag custom skill enchantments.</summary>
        public const string CustomSkillTagPrefix = "CustomSkill:";

        /// <summary>Default fortify magnitude granted by Item Maker and random loot custom skill enchantments.</summary>
        public const int DefaultItemMakerFortifyAmount = 15;

        private static readonly Dictionary<ulong, List<ItemCustomSkillEnchantment>> itemEnchantments =
            new Dictionary<ulong, List<ItemCustomSkillEnchantment>>();

        private static readonly HashSet<string> appliedEquipModifierKeys =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Attaches or updates a custom skill enchantment on <paramref name="item"/> and ensures
        /// the item carries a magic marker so DFU recognizes it as enchanted.
        /// </summary>
        /// <param name="item">Target <see cref="DaggerfallUnityItem"/> to enchant.</param>
        /// <param name="skillId">Registered custom skill identifier.</param>
        /// <param name="fortifyAmount">Non-zero signed skill bonus or drain.</param>
        /// <returns><see langword="true"/> if the enchantment was recorded; otherwise, <see langword="false"/>.</returns>
        public static bool EnchantItem(DaggerfallUnityItem item, string skillId, int fortifyAmount)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillEnchantmentRegistry.EnchantItem: enter (item='{item?.LongName ?? "null"}', uid={item?.UID ?? 0}, SkillId='{skillId ?? "null"}', fortifyAmount={fortifyAmount}).");

            if (item == null || item.UID == 0 || string.IsNullOrWhiteSpace(skillId) || fortifyAmount == 0)
            {
                Debug.LogWarning($"[CustomSkillFramework] EnchantItem ignored: invalid item, SkillId ('{skillId}'), or zero fortifyAmount.");
                CustomSkillFrameworkMod.LogTrace("CustomSkillEnchantmentRegistry.EnchantItem: early exit (invalid item, UID=0, empty SkillId, or zero fortifyAmount).");
                return false;
            }

            if (!EnchantItemByUid(item.UID, skillId, fortifyAmount))
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillEnchantmentRegistry.EnchantItem: early exit (EnchantItemByUid returned false for uid={item.UID}).");
                return false;
            }

            EnsureItemHasMagicFlag(item);
            CustomSkillFrameworkMod.LogTrace($"CustomSkillEnchantmentRegistry.EnchantItem: exit (uid={item.UID}, SkillId='{skillId}', result=true).");
            return true;
        }



        /// <summary>
        /// Appends a no-op <see cref="CustomEnchantment"/> marker to <paramref name="item"/> when
        /// <see cref="DaggerfallUnityItem.IsEnchanted"/> is <see langword="false"/> so DFU treats it as magical.
        /// </summary>
        /// <param name="item">The item to mark as enchanted.</param>
        public static void EnsureItemHasMagicFlag(DaggerfallUnityItem item)
        {
            if (item == null || item.IsEnchanted)
                return;

            var marker = new CustomEnchantment
            {
                EffectKey = string.Empty,
                CustomParam = string.Empty
            };

            if (item.customMagic == null || item.customMagic.Length == 0)
            {
                item.customMagic = new CustomEnchantment[] { marker };
            }
            else
            {
                var list = item.customMagic.ToList();
                list.Add(marker);
                item.customMagic = list.ToArray();
            }
        }

        /// <summary>
        /// Registers or updates a custom skill enchantment entry keyed by <paramref name="itemUid"/>
        /// and immediately resynchronizes equipped player modifiers.
        /// </summary>
        /// <param name="itemUid">Unique <see cref="DaggerfallUnityItem.UID"/> of the target item.</param>
        /// <param name="skillId">Registered custom skill identifier.</param>
        /// <param name="fortifyAmount">Non-zero signed skill bonus or drain.</param>
        /// <returns><see langword="true"/> if valid and stored; otherwise, <see langword="false"/>.</returns>
        public static bool EnchantItemByUid(ulong itemUid, string skillId, int fortifyAmount)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillEnchantmentRegistry.EnchantItemByUid: enter (itemUid={itemUid}, SkillId='{skillId ?? "null"}', fortifyAmount={fortifyAmount}).");

            if (itemUid == 0 || string.IsNullOrWhiteSpace(skillId) || fortifyAmount == 0)
            {
                Debug.LogWarning($"[CustomSkillFramework] EnchantItemByUid ignored: invalid ItemUID ({itemUid}), SkillId ('{skillId}'), or zero fortifyAmount.");
                CustomSkillFrameworkMod.LogTrace("CustomSkillEnchantmentRegistry.EnchantItemByUid: early exit (itemUid=0, empty SkillId, or zero fortifyAmount).");
                return false;
            }

            if (!CustomSkillRegistry.Definitions.ContainsKey(skillId))
            {
                Debug.LogWarning($"[CustomSkillFramework] EnchantItem ignored: '{skillId}' is not registered.");
                CustomSkillFrameworkMod.LogTrace($"CustomSkillEnchantmentRegistry.EnchantItemByUid: early exit ('{skillId}' not registered).");
                return false;
            }

            if (!itemEnchantments.TryGetValue(itemUid, out List<ItemCustomSkillEnchantment> list))
            {
                list = new List<ItemCustomSkillEnchantment>();
                itemEnchantments[itemUid] = list;
            }

            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].SkillId, skillId, StringComparison.OrdinalIgnoreCase))
                {
                    list[i].FortifyAmount = fortifyAmount;
                    ForceSyncEquippedModifiers();
                    CustomSkillFrameworkMod.LogTrace($"CustomSkillEnchantmentRegistry.EnchantItemByUid: exit (updated itemUid={itemUid}, SkillId='{skillId}', Amount={fortifyAmount:+#;-#;0}, result=true).");
                    return true;
                }
            }

            list.Add(new ItemCustomSkillEnchantment
            {
                ItemUid = itemUid,
                SkillId = skillId,
                FortifyAmount = fortifyAmount
            });

            ForceSyncEquippedModifiers();
            CustomSkillFrameworkMod.LogTrace($"CustomSkillEnchantmentRegistry.EnchantItemByUid: exit (added itemUid={itemUid}, SkillId='{skillId}', Amount={fortifyAmount:+#;-#;0}, result=true).");
            return true;
        }


        /// <summary>
        /// Removes all sidecar custom skill enchantments associated with <paramref name="itemUid"/>
        /// and refreshes active equipped modifiers if any entry was removed.
        /// </summary>
        /// <param name="itemUid">Unique <see cref="DaggerfallUnityItem.UID"/> to purge.</param>
        /// <returns><see langword="true"/> if one or more entries were removed; otherwise, <see langword="false"/>.</returns>
        public static bool RemoveItemEnchantments(ulong itemUid)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillEnchantmentRegistry.RemoveItemEnchantments: enter (itemUid={itemUid}).");
            bool removed = itemEnchantments.Remove(itemUid);
            if (removed)
            {
                ForceSyncEquippedModifiers();
            }
            CustomSkillFrameworkMod.LogTrace($"CustomSkillEnchantmentRegistry.RemoveItemEnchantments: exit (itemUid={itemUid}, removed={removed}).");
            return removed;
        }

        /// <summary>
        /// Returns all deduplicated custom skill enchantments attached to <paramref name="item"/>
        /// across both the UID sidecar registry and <see cref="DaggerfallUnityItem.customMagic"/> tags.
        /// </summary>
        /// <param name="item">The item to inspect.</param>
        /// <returns>A list of active <see cref="ItemCustomSkillEnchantment"/> entries.</returns>
        public static List<ItemCustomSkillEnchantment> GetEnchantmentsForItem(DaggerfallUnityItem item)
        {
            var results = new List<ItemCustomSkillEnchantment>();
            if (item == null)
                return results;

            var seenSkillIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            CollectSidecarEnchantments(item.UID, seenSkillIds, results);
            CollectCustomMagicTagEnchantments(item, seenSkillIds, results);
            return results;
        }

        /// <summary>
        /// Appends deduplicated sidecar UID enchantments for <paramref name="itemUid"/> to <paramref name="results"/>.
        /// </summary>
        private static void CollectSidecarEnchantments(
            ulong itemUid,
            HashSet<string> seenSkillIds,
            List<ItemCustomSkillEnchantment> results)
        {
            if (itemUid == 0 || !itemEnchantments.TryGetValue(itemUid, out List<ItemCustomSkillEnchantment> sidecarList))
                return;

            for (int i = 0; i < sidecarList.Count; i++)
            {
                if (seenSkillIds.Add(sidecarList[i].SkillId))
                    results.Add(sidecarList[i]);
            }
        }

        /// <summary>
        /// Appends deduplicated <see cref="CustomSkillTagPrefix"/> entries written onto
        /// <see cref="DaggerfallUnityItem.customMagic"/> by the Item Maker to <paramref name="results"/>.
        /// </summary>
        private static void CollectCustomMagicTagEnchantments(
            DaggerfallUnityItem item,
            HashSet<string> seenSkillIds,
            List<ItemCustomSkillEnchantment> results)
        {
            if (item.customMagic == null)
                return;

            for (int i = 0; i < item.customMagic.Length; i++)
            {
                string param = item.customMagic[i].CustomParam;
                if (string.IsNullOrEmpty(param) || !param.StartsWith(CustomSkillTagPrefix, StringComparison.Ordinal))
                    continue;

                string skillId = param.Substring(CustomSkillTagPrefix.Length);
                if (!string.IsNullOrWhiteSpace(skillId) && seenSkillIds.Add(skillId))
                {
                    results.Add(new ItemCustomSkillEnchantment
                    {
                        ItemUid = item.UID,
                        SkillId = skillId,
                        FortifyAmount = DefaultItemMakerFortifyAmount
                    });
                }
            }
        }

        /// <summary>
        /// Returns whether <paramref name="item"/> carries at least one sidecar or Item Maker custom skill enchantment.
        /// </summary>
        /// <param name="item">The item to inspect.</param>
        /// <returns><see langword="true"/> if custom skill enchantments are present; otherwise, <see langword="false"/>.</returns>
        public static bool HasCustomEnchantments(DaggerfallUnityItem item)
        {
            return GetEnchantmentsForItem(item).Count > 0;
        }

        /// <summary>
        /// Exports a flat snapshot list of all sidecar <see cref="ItemCustomSkillEnchantment"/> records
        /// for save-game serialization.
        /// </summary>
        /// <returns>A list of all stored <see cref="ItemCustomSkillEnchantment"/> entries.</returns>
        public static List<ItemCustomSkillEnchantment> ExportAll()
        {
            var exported = new List<ItemCustomSkillEnchantment>();
            foreach (var list in itemEnchantments.Values)
            {
                exported.AddRange(list);
            }
            return exported;
        }

        /// <summary>
        /// Replaces the in-memory enchantment registry with <paramref name="savedEnchantments"/>
        /// on save load and resynchronizes active equipped item modifiers.
        /// </summary>
        /// <param name="savedEnchantments">Serialized enchantment entries, or <see langword="null"/> to clear.</param>
        public static void ImportAll(List<ItemCustomSkillEnchantment> savedEnchantments)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillEnchantmentRegistry.ImportAll: enter (savedCount={savedEnchantments?.Count ?? 0}).");
            itemEnchantments.Clear();
            appliedEquipModifierKeys.Clear();

            if (savedEnchantments == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillEnchantmentRegistry.ImportAll: early exit (savedEnchantments is null; cleared).");
                return;
            }

            int importedCount = 0;
            foreach (var entry in savedEnchantments)
            {
                if (entry == null || entry.ItemUid == 0 || string.IsNullOrWhiteSpace(entry.SkillId) || entry.FortifyAmount == 0)
                    continue;

                if (!itemEnchantments.TryGetValue(entry.ItemUid, out List<ItemCustomSkillEnchantment> list))
                {
                    list = new List<ItemCustomSkillEnchantment>();
                    itemEnchantments[entry.ItemUid] = list;
                }
                list.Add(entry);
                importedCount++;
            }

            ForceSyncEquippedModifiers();
            CustomSkillFrameworkMod.LogTrace($"CustomSkillEnchantmentRegistry.ImportAll: exit (importedCount={importedCount}, itemBuckets={itemEnchantments.Count}).");
        }


        /// <summary>
        /// Synchronizes <see cref="CustomSkillModifierSystem"/> modifiers with all unbroken
        /// custom-enchanted items currently equipped on the player, removing modifiers for
        /// unequipped or broken items.
        /// </summary>
        public static void ForceSyncEquippedModifiers()
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null || player.ItemEquipTable == null)
                return;

            var desiredKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            ApplyEquippedItemModifiers(player.ItemEquipTable.EquipTable, desiredKeys);
            RemoveStaleEquippedModifiers(desiredKeys);
        }

        /// <summary>
        /// Iterates unique unbroken equipped items in <paramref name="equipTable"/>, ensures their
        /// magic flag is set, and registers active skill modifiers in <paramref name="desiredKeys"/>.
        /// </summary>
        private static void ApplyEquippedItemModifiers(
            DaggerfallUnityItem[] equipTable,
            HashSet<string> desiredKeys)
        {
            if (equipTable == null)
                return;

            var seenItemUids = new HashSet<ulong>();
            for (int i = 0; i < equipTable.Length; i++)
            {
                DaggerfallUnityItem item = equipTable[i];
                if (item == null || item.UID == 0 || item.currentCondition <= 0 || !seenItemUids.Add(item.UID))
                    continue;

                List<ItemCustomSkillEnchantment> enchants = GetEnchantmentsForItem(item);
                if (enchants.Count == 0)
                    continue;

                EnsureItemHasMagicFlag(item);

                for (int j = 0; j < enchants.Count; j++)
                {
                    ItemCustomSkillEnchantment ench = enchants[j];
                    string sourceId = $"ItemEnchant:{item.UID}";
                    string trackingKey = $"{ench.SkillId}|{sourceId}";
                    desiredKeys.Add(trackingKey);

                    if (appliedEquipModifierKeys.Add(trackingKey))
                    {
                        CustomSkillFrameworkMod.LogTrace($"Equipped item modifier synced: ItemUID={item.UID}, SkillId='{ench.SkillId}', Amount={ench.FortifyAmount:+#;-#;0}.");
                    }
                    CustomSkillModifierSystem.AddOrUpdateModifier(ench.SkillId, sourceId, ench.FortifyAmount, 0);
                }
            }
        }

        /// <summary>
        /// Removes any previously tracked item enchantment modifiers no longer present in <paramref name="desiredKeys"/>.
        /// </summary>
        private static void RemoveStaleEquippedModifiers(HashSet<string> desiredKeys)
        {
            foreach (string oldKey in appliedEquipModifierKeys.ToList())
            {
                if (desiredKeys.Contains(oldKey))
                    continue;

                int sep = oldKey.IndexOf('|');
                if (sep > 0)
                {
                    string skillId = oldKey.Substring(0, sep);
                    string sourceId = oldKey.Substring(sep + 1);
                    CustomSkillFrameworkMod.LogTrace($"Unequipped/broken item modifier removed: SourceId='{sourceId}', SkillId='{skillId}'.");
                    CustomSkillModifierSystem.RemoveModifier(skillId, sourceId);
                }
                appliedEquipModifierKeys.Remove(oldKey);
            }
        }
    }
}
