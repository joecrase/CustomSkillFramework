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
    [Serializable]
    public class ItemCustomSkillEnchantment
    {
        public ulong ItemUid;
        public string SkillId;
        public int FortifyAmount;
    }

    public static class CustomSkillEnchantmentRegistry
    {
        public const string CustomSkillTagPrefix = "CustomSkill:";
        public const int DefaultItemMakerFortifyAmount = 15;

        private static readonly Dictionary<ulong, List<ItemCustomSkillEnchantment>> itemEnchantments =
            new Dictionary<ulong, List<ItemCustomSkillEnchantment>>();

        private static readonly HashSet<string> appliedEquipModifierKeys =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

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

        public static List<ItemCustomSkillEnchantment> GetEnchantmentsForItem(DaggerfallUnityItem item)
        {
            var results = new List<ItemCustomSkillEnchantment>();
            if (item == null)
                return results;

            var seenSkillIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 1. Check sidecar UID registry (used by console commands & EnchantItem ModMessage API)
            if (item.UID != 0 && itemEnchantments.TryGetValue(item.UID, out List<ItemCustomSkillEnchantment> sidecarList))
            {
                for (int i = 0; i < sidecarList.Count; i++)
                {
                    if (seenSkillIds.Add(sidecarList[i].SkillId))
                        results.Add(sidecarList[i]);
                }
            }

            // 2. Check item.customMagic written directly by DaggerfallItemMakerWindow.SetEnchantments()
            if (item.customMagic != null)
            {
                for (int i = 0; i < item.customMagic.Length; i++)
                {
                    string param = item.customMagic[i].CustomParam;
                    if (!string.IsNullOrEmpty(param) &&
                        param.StartsWith(CustomSkillTagPrefix, StringComparison.Ordinal))
                    {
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
            }

            return results;
        }

        public static bool HasCustomEnchantments(DaggerfallUnityItem item)
        {
            return GetEnchantmentsForItem(item).Count > 0;
        }

        public static List<ItemCustomSkillEnchantment> ExportAll()
        {
            var exported = new List<ItemCustomSkillEnchantment>();
            foreach (var list in itemEnchantments.Values)
            {
                exported.AddRange(list);
            }
            return exported;
        }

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


        public static void ForceSyncEquippedModifiers()
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null || player.ItemEquipTable == null)
                return;

            var desiredKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            DaggerfallUnityItem[] equipTable = player.ItemEquipTable.EquipTable;

            if (equipTable != null)
            {
                var seenItemUids = new HashSet<ulong>();
                for (int i = 0; i < equipTable.Length; i++)
                {
                    DaggerfallUnityItem item = equipTable[i];
                    if (item == null || item.UID == 0 || item.currentCondition <= 0)
                        continue;

                    if (!seenItemUids.Add(item.UID))
                        continue;

                    List<ItemCustomSkillEnchantment> enchants = GetEnchantmentsForItem(item);
                    if (enchants.Count == 0)
                        continue;

                    EnsureItemHasMagicFlag(item);

                    foreach (var ench in enchants)
                    {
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

            foreach (string oldKey in appliedEquipModifierKeys.ToList())
            {
                if (!desiredKeys.Contains(oldKey))
                {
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
    public class CustomSkillEnchantmentSyncBehaviour : MonoBehaviour
    {
        private static CustomSkillEnchantmentSyncBehaviour instance;
        private int lastEquipSignature = 0;
        public static void Initialize(GameObject host)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillEnchantmentSyncBehaviour.Initialize: enter (alreadyInitialized={instance != null}, hasHost={host != null}).");
            if (instance != null || host == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillEnchantmentSyncBehaviour.Initialize: early exit (already initialized or null host).");
                return;
            }
            instance = host.AddComponent<CustomSkillEnchantmentSyncBehaviour>();
            CustomSkillFrameworkMod.LogTrace("CustomSkillEnchantmentSyncBehaviour.Initialize: exit (initialized=true).");
        }

        private void Update()
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player?.ItemEquipTable?.EquipTable == null)
                return;
            int sig = ComputeEquipSignature(player.ItemEquipTable.EquipTable);
            if (sig != lastEquipSignature)
            {
                lastEquipSignature = sig;
                CustomSkillEnchantmentRegistry.ForceSyncEquippedModifiers();
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials();
            }
        }

        private static int ComputeEquipSignature(DaggerfallUnityItem[] equipTable)
        {
            unchecked
            {
                int hash = 17;
                for (int i = 0; i < equipTable.Length; i++)
                {
                    DaggerfallUnityItem item = equipTable[i];
                    if (item != null)
                    {
                        hash = hash * 31 + item.UID.GetHashCode();
                        hash = hash * 31 + (item.currentCondition > 0 ? 1 : 0);
                        hash = hash * 31 + item.NativeMaterialValue;
                    }
                    else
                    {
                        hash = hash * 31;
                    }
                }
                return hash;
            }
        }
    }
}