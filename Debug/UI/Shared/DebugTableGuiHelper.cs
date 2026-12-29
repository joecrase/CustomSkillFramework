using System;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Provides reusable <see cref="GUILayout"/> helpers for debug inspector filter toolbars,
    /// static column headers, and clickable sortable column headers across all inspector tabs.
    /// </summary>
    /// <seealso cref="DebugGuiStyleCache"/>
    /// <seealso cref="CustomSkillTabDebugPanel"/>
    /// <seealso cref="CustomMaterialDebugPanel"/>
    internal static class DebugTableGuiHelper
    {
        /// <summary>
        /// Draws a search filter text field with a conditional "Clear" button, an optional middle
        /// custom control callback (such as a toggle), and a right-aligned "Reset Sort" button.
        /// </summary>
        /// <param name="filterText">Current filter string; updated in place when edited or cleared.</param>
        /// <param name="fieldWidth">Pixel width of the search <see cref="GUILayout.TextField"/>.</param>
        /// <param name="isDefaultSort"><see langword="true"/> if the table is currently using its default sort order.</param>
        /// <param name="onResetSort">Invoked when the user clicks "Reset Sort".</param>
        /// <param name="drawMiddleControls">Optional callback invoked after the Clear button for extra toolbar controls.</param>
        internal static void DrawFilterAndSortToolbar(
            ref string filterText,
            float fieldWidth,
            bool isDefaultSort,
            Action onResetSort,
            Action drawMiddleControls = null)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Filter:", GUILayout.Width(42f));
            filterText = GUILayout.TextField(filterText, GUILayout.Width(fieldWidth));
            if (!string.IsNullOrEmpty(filterText) && GUILayout.Button("Clear", GUILayout.Width(50f)))
                filterText = string.Empty;

            drawMiddleControls?.Invoke();

            GUILayout.FlexibleSpace();
            if (!isDefaultSort && onResetSort != null && GUILayout.Button("Reset Sort", GUILayout.Width(85f)))
                onResetSort();

            GUILayout.EndHorizontal();
        }

        /// <summary>
        /// Draws a single clickable column header button that displays an ascending/descending arrow
        /// when active and invokes <paramref name="onColumnClicked"/> when pressed.
        /// </summary>
        /// <typeparam name="TColumn">Enum type identifying the table's sortable columns.</typeparam>
        /// <param name="label">Display text for the column header.</param>
        /// <param name="column">The column identifier bound to this button.</param>
        /// <param name="activeColumn">The currently active sort column.</param>
        /// <param name="sortAscending"><see langword="true"/> if sorted ascending; <see langword="false"/> if descending.</param>
        /// <param name="width">Fixed layout width in pixels.</param>
        /// <param name="onColumnClicked">Callback invoked with <paramref name="column"/> when clicked.</param>
        internal static void DrawSortHeaderButton<TColumn>(
            string label,
            TColumn column,
            TColumn activeColumn,
            bool sortAscending,
            float width,
            Action<TColumn> onColumnClicked) where TColumn : struct
        {
            string indicator = string.Empty;
            if (column.Equals(activeColumn))
                indicator = sortAscending ? " ▲" : " ▼";

            GUIStyle headerStyle = DebugGuiStyleCache.GetBoldLeftHeaderButton();
            if (GUILayout.Button(label + indicator, headerStyle, GUILayout.Width(width), GUILayout.Height(22f)))
                onColumnClicked?.Invoke(column);
        }

        /// <summary>
        /// Draws a non-clickable bold rich-text column header label with an optional fixed pixel width.
        /// </summary>
        /// <param name="boldMarkupLabel">Rich-text markup label (e.g., <c>"&lt;b&gt;Slot&lt;/b&gt;"</c>).</param>
        /// <param name="width">Fixed pixel width, or <c>0f</c> (or negative) to expand across remaining width.</param>
        internal static void DrawStaticHeaderLabel(string boldMarkupLabel, float width = 0f)
        {
            GUIStyle style = DebugGuiStyleCache.GetRichLabel(11, wordWrap: false);
            if (width > 0f)
                GUILayout.Label(boldMarkupLabel, style, GUILayout.Width(width));
            else
                GUILayout.Label(boldMarkupLabel, style, GUILayout.ExpandWidth(true));
        }
    }
}
