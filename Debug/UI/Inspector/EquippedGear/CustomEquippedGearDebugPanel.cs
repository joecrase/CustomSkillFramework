using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Coordinates the "Equipped Gear" tab of <see cref="CustomSkillDebugOverlay"/>, collecting
    /// deduplicated equipped weapons and armor while delegating the top summary banner to
    /// <see cref="EquippedWeaponSummaryRenderer"/> and table rows to <see cref="EquippedGearRowRenderer"/>.
    /// </summary>
    /// <seealso cref="EquippedWeaponSummaryRenderer"/>
    /// <seealso cref="EquippedGearRowRenderer"/>
    internal static class CustomEquippedGearDebugPanel
    {
        private static Vector2 scrollPos = Vector2.zero;

        /// <summary>
        /// Counts distinct, non-broken equipped weapons and armor pieces on <paramref name="player"/>
        /// (deduplicating multi-slot two-handed weapons by UID) for the tab badge label.
        /// </summary>
        /// <param name="player">The active <see cref="PlayerEntity"/>.</param>
        /// <returns>The count of distinct equipped weapons and armor pieces.</returns>
        public static int CountEquippedGear(PlayerEntity player)
        {
            DaggerfallUnityItem[] equipTable = player?.ItemEquipTable?.EquipTable;
            if (equipTable == null)
                return 0;

            int count = 0;
            var seenUids = new HashSet<ulong>();
            for (int i = 0; i < equipTable.Length; i++)
            {
                DaggerfallUnityItem item = equipTable[i];
                if (!IsEligibleEquippedGearItem(item, seenUids))
                    continue;

                count++;
            }
            return count;
        }

        /// <summary>
        /// Renders the complete "Equipped Gear" debug inspector tab (active weapon/defense summary box,
        /// table column headers, and scrollable list of equipped weapons and armor).
        /// </summary>
        /// <param name="player">The active <see cref="PlayerEntity"/>.</param>
        public static void DrawTabContent(PlayerEntity player)
        {
            var gearRows = CollectEquippedGearRows(player, out int totalArmorRating, out int totalFlatDr);

            EquippedWeaponSummaryRenderer.DrawSummaryBanner(player, totalArmorRating, totalFlatDr);
            GUILayout.Space(4f);
            DrawTableHeader();

            scrollPos = GUILayout.BeginScrollView(scrollPos, GUILayout.ExpandHeight(true));
            if (gearRows.Count == 0)
            {
                GUILayout.Label(
                    "No weapons or armor currently equipped.",
                    DebugGuiStyleCache.GetColoredLabel(11, Color.gray));
            }
            else
            {
                for (int i = 0; i < gearRows.Count; i++)
                {
                    EquippedGearRowRenderer.DrawGearRow(gearRows[i].Slot, gearRows[i].Item, gearRows[i].CustomMat);
                }
            }
            GUILayout.EndScrollView();
        }

        /// <summary>
        /// Collects deduplicated equipped weapon and armor rows for <paramref name="player"/> while
        /// summing combined material armor rating and flat physical damage reduction.
        /// </summary>
        private static List<(EquipSlots Slot, DaggerfallUnityItem Item, CustomMaterialDefinition CustomMat)> CollectEquippedGearRows(
            PlayerEntity player,
            out int totalArmorRating,
            out int totalFlatDr)
        {
            totalArmorRating = 0;
            totalFlatDr = 0;
            var gearRows = new List<(EquipSlots Slot, DaggerfallUnityItem Item, CustomMaterialDefinition CustomMat)>();

            DaggerfallUnityItem[] equipTable = player?.ItemEquipTable?.EquipTable;
            if (equipTable == null)
                return gearRows;

            var seenUids = new HashSet<ulong>();
            for (int i = 0; i < equipTable.Length; i++)
            {
                DaggerfallUnityItem item = equipTable[i];
                if (!IsEligibleEquippedGearItem(item, seenUids))
                    continue;

                CustomMaterialDefinition customMat = CustomMaterialRegistry.GetMaterialForItem(item);
                gearRows.Add(((EquipSlots)i, item, customMat));

                if (customMat != null && (item.ItemGroup == ItemGroups.Armor || item.IsShield))
                {
                    int scaledAr = CustomMaterialRriArmorScaler.ResolveScaledArmorRating(item, customMat.ArmorRating);
                    totalArmorRating += item.IsArtifact ? scaledAr / 2 : scaledAr;
                    totalFlatDr += customMat.FlatDamageReduction;
                }
                else if (customMat == null && item.ItemGroup == ItemGroups.Armor)
                {
                    totalArmorRating += item.GetMaterialArmorValue();
                }
            }
            return gearRows;
        }

        /// <summary>
        /// Checks whether <paramref name="item"/> is a non-broken weapon or armor piece not yet
        /// recorded in <paramref name="seenUids"/>.
        /// </summary>
        private static bool IsEligibleEquippedGearItem(DaggerfallUnityItem item, HashSet<ulong> seenUids)
        {
            if (item == null || item.currentCondition <= 0)
                return false;
            if (item.UID != 0 && !seenUids.Add(item.UID))
                return false;
            return item.ItemGroup == ItemGroups.Weapons || item.ItemGroup == ItemGroups.Armor;
        }

        /// <summary>
        /// Draws the table column headers for the equipped gear list.
        /// </summary>
        private static void DrawTableHeader()
        {
            GUILayout.BeginHorizontal(GUI.skin.box);
            DebugTableGuiHelper.DrawStaticHeaderLabel("<b>Slot</b>", 95f);
            DebugTableGuiHelper.DrawStaticHeaderLabel("<b>Equipped Item</b>", 185f);
            DebugTableGuiHelper.DrawStaticHeaderLabel("<b>Material</b>", 115f);
            DebugTableGuiHelper.DrawStaticHeaderLabel("<b>Primary Stats</b>", 135f);
            DebugTableGuiHelper.DrawStaticHeaderLabel("<b>Active Effects &amp; Target Modifiers</b>");
            GUILayout.EndHorizontal();
        }
    }
}