using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Renders the clickable sortable column headers and individual material rows for
    /// <see cref="CustomMaterialDebugPanel"/>.
    /// </summary>
    /// <seealso cref="CustomMaterialDebugPanel"/>
    /// <seealso cref="CustomMaterialDetailDrawer"/>
    internal static class CustomMaterialTableRenderer
    {
        /// <summary>
        /// Draws the horizontal header bar containing clickable sort buttons for every numeric
        /// and text column in the materials table.
        /// </summary>
        internal static void DrawTableHeader()
        {
            GUILayout.BeginHorizontal(GUI.skin.box);
            DrawSortHeader("Material Name", CustomMaterialDebugPanel.MaterialSortColumn.Name, 170f);
            DrawSortHeader("Tier", CustomMaterialDebugPanel.MaterialSortColumn.Tier, 72f);
            DrawSortHeader("Dmg / Hit", CustomMaterialDebugPanel.MaterialSortColumn.Offense, 78f);
            DrawSortHeader("Armor / DR", CustomMaterialDebugPanel.MaterialSortColumn.Defense, 84f);
            DrawSortHeader("Ench (W/A)", CustomMaterialDebugPanel.MaterialSortColumn.EnchantMult, 84f);
            DrawSortHeader("Val / Wt", CustomMaterialDebugPanel.MaterialSortColumn.ValueWeight, 74f);
            DebugTableGuiHelper.DrawStaticHeaderLabel("<b>Special Effects &amp; Modifiers</b>");
            GUILayout.EndHorizontal();
        }

        /// <summary>
        /// Draws a single clickable column header button that toggles sort column or direction
        /// in <see cref="CustomMaterialDebugPanel"/>.
        /// </summary>
        /// <param name="label">Display label for the column.</param>
        /// <param name="column">The <see cref="CustomMaterialDebugPanel.MaterialSortColumn"/> bound to this header.</param>
        /// <param name="width">Fixed layout width in pixels.</param>
        private static void DrawSortHeader(
            string label,
            CustomMaterialDebugPanel.MaterialSortColumn column,
            float width)
        {
            string indicator = CustomMaterialDebugPanel.GetSortIndicator(column);
            GUIStyle headerStyle = DebugGuiStyleCache.GetBoldLeftHeaderButton();
            if (GUILayout.Button(label + indicator, headerStyle, GUILayout.Width(width), GUILayout.Height(22f)))
            {
                CustomMaterialDebugPanel.ToggleSortColumn(column);
            }
        }

        /// <summary>
        /// Draws a single material table row (custom or vanilla), highlighting the row when selected
        /// and toggling detail drawer selection when the material name button is clicked.
        /// </summary>
        /// <param name="row">The <see cref="CustomMaterialDebugPanel.MaterialRowData"/> to render.</param>
        /// <param name="isSelected"><see langword="true"/> if this row is currently expanded in the detail drawer.</param>
        internal static void DrawMaterialRow(CustomMaterialDebugPanel.MaterialRowData row, bool isSelected)
        {
            GUIStyle rowBox = isSelected ? GUI.skin.box : GUIStyle.none;
            GUILayout.BeginHorizontal(rowBox);

            // Name + [Custom] badge
            GUILayout.BeginHorizontal(GUILayout.Width(170f));
            Color nameColor = isSelected ? new Color(1f, 0.92f, 0.5f) : Color.white;
            if (GUILayout.Button(row.DisplayName, DebugGuiStyleCache.GetColoredLabel(11, nameColor)))
            {
                CustomMaterialDebugPanel.ToggleSelectedRow(row.RowKey, isSelected);
            }
            if (row.IsCustom)
                GUILayout.Label("[Custom]", DebugGuiStyleCache.GetColoredLabel(11, new Color(0.47f, 0.80f, 1.0f)));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.Label(row.TierLabel, DebugGuiStyleCache.GetColoredLabel(11, new Color(0.95f, 0.85f, 0.55f)), GUILayout.Width(72f));
            GUILayout.Label($"{row.DamageMod:+#;-#;0} / {row.ToHitMod:+#;-#;0}%", DebugGuiStyleCache.GetColoredLabel(11, Color.white), GUILayout.Width(78f));
            GUILayout.Label($"AR {row.ArmorRating:+#;-#;0} / DR {row.FlatDr}", DebugGuiStyleCache.GetColoredLabel(11, Color.white), GUILayout.Width(84f));
            GUILayout.Label($"{row.WeaponEnchMult:+#0%;-#0%;0%} / {row.ArmorEnchMult:+#0%;-#0%;0%}", DebugGuiStyleCache.GetColoredLabel(11, Color.white), GUILayout.Width(84f));
            GUILayout.Label($"{row.ValueMult:F1}x / {row.WeightMult:F1}x", DebugGuiStyleCache.GetColoredLabel(11, Color.white), GUILayout.Width(74f));

            string effectsText = row.IsCustom
                ? CustomMaterialDetailDrawer.BuildEffectsColumnText(row.CustomDef)
                : CustomMaterialDetailDrawer.LABEL_NONE;
            Color effectsColor = row.IsCustom && effectsText != CustomMaterialDetailDrawer.LABEL_NONE
                ? new Color(0.75f, 0.92f, 1.0f)
                : new Color(0.72f, 0.86f, 1.0f);
            GUILayout.Label(effectsText, DebugGuiStyleCache.GetColoredLabel(11, effectsColor, wordWrap: true), GUILayout.ExpandWidth(true));

            GUILayout.EndHorizontal();
        }
    }
}
