using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Coordinates the "Materials" tab of <see cref="CustomSkillDebugOverlay"/>, managing filter,
    /// sort, and row-selection state while delegating table rendering to
    /// <see cref="CustomMaterialTableRenderer"/>, vanilla rows to <see cref="VanillaMaterialCatalogBuilder"/>,
    /// and expanded details to <see cref="CustomMaterialDetailDrawer"/>.
    /// </summary>
    /// <seealso cref="CustomMaterialTableRenderer"/>
    /// <seealso cref="VanillaMaterialCatalogBuilder"/>
    /// <seealso cref="CustomMaterialDetailDrawer"/>
    internal static class CustomMaterialDebugPanel
    {
        /// <summary>
        /// Identifies the active sort column for the materials table.
        /// </summary>
        internal enum MaterialSortColumn
        {
            Default,
            Name,
            Tier,
            Offense,
            Defense,
            EnchantMult,
            ValueWeight
        }

        /// <summary>
        /// Represents a single normalized custom or vanilla row displayed in the materials table.
        /// </summary>
        internal struct MaterialRowData
        {
            public string RowKey;
            public string DisplayName;
            public string SubtitleId;
            public int MaterialValue;
            public bool IsCustom;
            public string TierLabel;
            public int TierSortOrder;
            public int DamageMod;
            public int ToHitMod;
            public int ArmorRating;
            public int FlatDr;
            public float WeaponEnchMult;
            public float ArmorEnchMult;
            public float ValueMult;
            public float WeightMult;
            public CustomMaterialDefinition CustomDef;
            public string VanillaSummary;
        }

        private static Vector2 scrollPos = Vector2.zero;
        private static string filterText = string.Empty;
        private static bool showVanillaMaterials = true;
        private static MaterialSortColumn sortColumn = MaterialSortColumn.Default;
        private static bool sortAscending = true;
        private static string selectedRowKey = null;
        private static string statusBanner = null;

        /// <summary>
        /// Renders the complete "Materials" debug inspector tab (header summary, filter/sort toolbar,
        /// scrollable material table, and expandable selected-material detail drawer).
        /// </summary>
        /// <param name="player">The active <see cref="PlayerEntity"/>.</param>
        public static void DrawTabContent(PlayerEntity player)
        {
            DrawHeaderBanner(player);
            DrawFilterAndSortToolbar();
            GUILayout.Space(4f);
            CustomMaterialTableRenderer.DrawTableHeader();

            List<MaterialRowData> rows = GatherAndSortRows();
            MaterialRowData? selectedRow = null;

            scrollPos = GUILayout.BeginScrollView(scrollPos, GUILayout.ExpandHeight(true));
            if (rows.Count == 0)
            {
                GUILayout.Label(
                    "No materials match the current filter. Run 'csf_test_material' in console to register a test material.",
                    DebugGuiStyleCache.GetColoredLabel(11, Color.gray));
            }
            else
            {
                for (int i = 0; i < rows.Count; i++)
                {
                    bool isSelected = string.Equals(selectedRowKey, rows[i].RowKey, StringComparison.OrdinalIgnoreCase);
                    if (isSelected)
                        selectedRow = rows[i];

                    CustomMaterialTableRenderer.DrawMaterialRow(rows[i], isSelected);
                }
            }
            GUILayout.EndScrollView();

            if (selectedRow.HasValue)
                CustomMaterialDetailDrawer.DrawSelectedMaterialDrawer(selectedRow.Value, player);
        }

        /// <summary>
        /// Draws the top summary banner showing registered custom material count, equipped custom
        /// gear counts, and any status feedback message from quick-action buttons.
        /// </summary>
        private static void DrawHeaderBanner(PlayerEntity player)
        {
            Dictionary<string, int> customEquipped = CustomMaterialEquipmentTracker.GetEquippedCustomMaterials(player);
            int totalCustomEquipped = customEquipped.Values.Sum();

            string eqSummary = totalCustomEquipped > 0
                ? string.Join(", ", customEquipped.Select(kv =>
                {
                    CustomMaterialDefinition def = CustomMaterialRegistry.GetById(kv.Key);
                    string label = def != null ? def.DisplayName : kv.Key;
                    return $"{label} (x{kv.Value})";
                }))
                : "None";

            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label(
                $"<b>Registered Custom Materials:</b> {CustomMaterialRegistry.DefinitionsById.Count}    |    " +
                $"<b>Equipped Custom Gear:</b> {eqSummary}",
                DebugGuiStyleCache.GetRichLabel(12, wordWrap: false));
            if (!string.IsNullOrEmpty(statusBanner))
                GUILayout.Label($"<color=#88FF88>{statusBanner}</color>", DebugGuiStyleCache.GetRichLabel(11, wordWrap: false));
            GUILayout.EndVertical();
        }

        /// <summary>
        /// Draws the search filter text field, vanilla materials toggle, and sort reset button.
        /// </summary>
        private static void DrawFilterAndSortToolbar()
        {
            DebugTableGuiHelper.DrawFilterAndSortToolbar(
                ref filterText,
                210f,
                sortColumn == MaterialSortColumn.Default,
                () =>
                {
                    sortColumn = MaterialSortColumn.Default;
                    sortAscending = true;
                },
                () =>
                {
                    GUILayout.Space(12f);
                    showVanillaMaterials = GUILayout.Toggle(showVanillaMaterials, " Show Vanilla Materials", GUILayout.Width(165f));
                });
        }

        /// <summary>
        /// Collects filtered custom material rows (plus vanilla rows when enabled) and sorts them
        /// according to <see cref="sortColumn"/> and <see cref="sortAscending"/>.
        /// </summary>
        private static List<MaterialRowData> GatherAndSortRows()
        {
            var rows = new List<MaterialRowData>();
            foreach (var kvp in CustomMaterialRegistry.DefinitionsById)
            {
                CustomMaterialDefinition mat = kvp.Value;
                if (!MatchesFilter(mat.DisplayName) && !MatchesFilter(mat.MaterialId))
                    continue;

                rows.Add(new MaterialRowData
                {
                    RowKey = "custom:" + mat.MaterialId,
                    DisplayName = mat.DisplayName,
                    SubtitleId = $"{mat.MaterialId} (#{mat.MaterialValue})",
                    MaterialValue = mat.MaterialValue,
                    IsCustom = true,
                    TierLabel = mat.EquivalentTier.ToString(),
                    TierSortOrder = 100 + (int)mat.EquivalentTier,
                    DamageMod = mat.DamageModifier,
                    ToHitMod = mat.EffectiveToHitModifier,
                    ArmorRating = mat.ArmorRating,
                    FlatDr = mat.FlatDamageReduction,
                    WeaponEnchMult = mat.WeaponEnchantmentMultiplier,
                    ArmorEnchMult = mat.EffectiveArmorEnchantmentMultiplier,
                    ValueMult = mat.ValueMultiplier,
                    WeightMult = mat.WeightMultiplier,
                    CustomDef = mat,
                    VanillaSummary = null
                });
            }

            if (showVanillaMaterials)
                VanillaMaterialCatalogBuilder.AppendVanillaMaterialRows(rows);

            if (sortColumn != MaterialSortColumn.Default)
                rows.Sort(CompareRows);

            return rows;
        }


        /// <summary>
        /// Returns the ascending (<c>" ▲"</c>) or descending (<c>" ▼"</c>) sort arrow indicator when
        /// <paramref name="column"/> is the active sort column.
        /// </summary>
        internal static string GetSortIndicator(MaterialSortColumn column)
        {
            if (sortColumn != column)
                return string.Empty;
            return sortAscending ? " ▲" : " ▼";
        }

        /// <summary>
        /// Toggles sort direction if <paramref name="column"/> is already active, or switches to
        /// <paramref name="column"/> with default ascending/descending order.
        /// </summary>
        internal static void ToggleSortColumn(MaterialSortColumn column)
        {
            if (sortColumn == column)
            {
                sortAscending = !sortAscending;
                return;
            }

            sortColumn = column;
            sortAscending = (column == MaterialSortColumn.Name || column == MaterialSortColumn.Tier);
        }

        /// <summary>
        /// Toggles expansion of <paramref name="rowKey"/> in the bottom detail drawer.
        /// </summary>
        internal static void ToggleSelectedRow(string rowKey, bool isCurrentlySelected)
        {
            selectedRowKey = isCurrentlySelected ? null : rowKey;
        }

        /// <summary>
        /// Collapses the bottom detail drawer.
        /// </summary>
        internal static void ClearSelectedRow()
        {
            selectedRowKey = null;
        }

        /// <summary>
        /// Updates the green confirmation banner displayed in the panel header after a quick-test action.
        /// </summary>
        internal static void SetStatusBanner(string message)
        {
            statusBanner = message;
        }

        /// <summary>
        /// Evaluates whether <paramref name="text"/> matches the active case-insensitive search filter.
        /// </summary>
        internal static bool MatchesFilter(string text)
        {
            if (string.IsNullOrWhiteSpace(filterText))
                return true;
            return !string.IsNullOrEmpty(text) &&
                   text.IndexOf(filterText.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Compares two <see cref="MaterialRowData"/> rows according to the active
        /// <see cref="sortColumn"/> and <see cref="sortAscending"/> direction.
        /// </summary>
        private static int CompareRows(MaterialRowData a, MaterialRowData b)
        {
            int cmp = 0;
            switch (sortColumn)
            {
                case MaterialSortColumn.Name:
                    cmp = string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
                    break;
                case MaterialSortColumn.Tier:
                    cmp = a.TierSortOrder.CompareTo(b.TierSortOrder);
                    break;
                case MaterialSortColumn.Offense:
                    cmp = a.DamageMod.CompareTo(b.DamageMod);
                    if (cmp == 0) cmp = a.ToHitMod.CompareTo(b.ToHitMod);
                    break;
                case MaterialSortColumn.Defense:
                    cmp = a.ArmorRating.CompareTo(b.ArmorRating);
                    if (cmp == 0) cmp = a.FlatDr.CompareTo(b.FlatDr);
                    break;
                case MaterialSortColumn.EnchantMult:
                    cmp = a.WeaponEnchMult.CompareTo(b.WeaponEnchMult);
                    break;
                case MaterialSortColumn.ValueWeight:
                    cmp = a.ValueMult.CompareTo(b.ValueMult);
                    break;
            }
            if (cmp == 0)
                cmp = string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
            return sortAscending ? cmp : -cmp;
        }
    }
}
