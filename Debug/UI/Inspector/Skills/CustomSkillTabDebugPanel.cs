using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Renders the "Skills" tab of <see cref="CustomSkillDebugOverlay"/>, including character level
    /// progress, filter/sort controls, sortable table headers, and skill progression rows.
    /// </summary>
    /// <seealso cref="CustomSkillTableBuilder"/>
    /// <seealso cref="CustomSkillDebugOverlay"/>
    internal static class CustomSkillTabDebugPanel
    {
        private static Vector2 scrollPos = Vector2.zero;
        private static string filterText = string.Empty;
        private static bool showVanillaSkills = true;
        private static CustomSkillTableBuilder.SkillSortColumn sortColumn = CustomSkillTableBuilder.SkillSortColumn.Default;
        private static bool sortAscending = true;

        /// <summary>
        /// Gets or sets whether vanilla <see cref="DaggerfallConnect.DFCareer.Skills"/> are shown
        /// alongside registered custom skills in the Skills tab.
        /// </summary>
        internal static bool ShowVanillaSkills
        {
            get => showVanillaSkills;
            set => showVanillaSkills = value;
        }

        /// <summary>
        /// Renders the complete "Skills" tab content for <paramref name="player"/>.
        /// </summary>
        /// <param name="player">The active <see cref="PlayerEntity"/>.</param>
        internal static void DrawTabContent(PlayerEntity player)
        {
            DrawCharacterProgressSummary(player);
            DrawFilterAndSortToolbar();
            GUILayout.Space(4f);
            DrawTableHeader();

            List<CustomSkillTableBuilder.SkillRowData> rows = CustomSkillTableBuilder.GatherAndSortRows(
                player, filterText, showVanillaSkills, sortColumn, sortAscending);

            scrollPos = GUILayout.BeginScrollView(scrollPos);
            for (int i = 0; i < rows.Count; i++)
            {
                DrawSkillRow(rows[i]);
            }
            GUILayout.EndScrollView();
        }

        /// <summary>
        /// Draws the top summary box displaying character level, cumulative qualifying skill-ups,
        /// and remaining skill-ups required for the next character level.
        /// </summary>
        private static void DrawCharacterProgressSummary(PlayerEntity player)
        {
            (int currentSum, int startingSum) = SkillAdvancementFormulas.GetLevelUpSkillSums(player);

            int skillPerLevel = CustomSkillPenwickCompat.SkillPerLevel;
            int gainedSinceStart = Mathf.Max(0, currentSum - startingSum);
            int firstLevelNeeded = Mathf.Max(1, skillPerLevel - (28 % skillPerLevel));
            int levelRequired = (player.Level <= 1) ? firstLevelNeeded : skillPerLevel;
            int prevLevelThreshold = (player.Level <= 1) ? 0 : (firstLevelNeeded + (player.Level - 2) * skillPerLevel);
            int nextLevelThreshold = firstLevelNeeded + (player.Level - 1) * skillPerLevel;

            int progressInLevel = Mathf.Max(0, gainedSinceStart - prevLevelThreshold);
            int neededForNextLevel = Mathf.Max(0, nextLevelThreshold - gainedSinceStart);
            string readySuffix = neededForNextLevel == 0 ? " <color=#66FF66>(Ready to level up!)</color>" : string.Empty;

            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label(
                $"<b>Character Level:</b> {player.Level}    |    " +
                $"<b>Qualifying Skill-Ups Gained:</b> {gainedSinceStart}    |    " +
                $"<b>Progress to Level {player.Level + 1}:</b> {progressInLevel} / {levelRequired}  (<b>{neededForNextLevel}</b> skill-up{(neededForNextLevel == 1 ? "" : "s")} needed){readySuffix}",
                DebugGuiStyleCache.GetRichLabel(12, wordWrap: false));
            GUILayout.EndVertical();
        }

        /// <summary>
        /// Draws the search filter text field, clear button, and sort-reset button.
        /// </summary>
        private static void DrawFilterAndSortToolbar()
        {
            DebugTableGuiHelper.DrawFilterAndSortToolbar(
                ref filterText,
                220f,
                sortColumn == CustomSkillTableBuilder.SkillSortColumn.Default,
                () =>
                {
                    sortColumn = CustomSkillTableBuilder.SkillSortColumn.Default;
                    sortAscending = true;
                    CustomSkillFrameworkMod.LogTrace("CustomSkillTabDebugPanel sort reset to Default.");
                });
        }

        /// <summary>
        /// Draws the clickable sortable table column header bar.
        /// </summary>
        private static void DrawTableHeader()
        {
            GUILayout.BeginHorizontal(GUI.skin.box);
            DrawSortHeader("Skill Name", CustomSkillTableBuilder.SkillSortColumn.Name, 210f);
            DrawSortHeader("Category", CustomSkillTableBuilder.SkillSortColumn.Category, 90f);
            DrawSortHeader("Level", CustomSkillTableBuilder.SkillSortColumn.Level, 65f);
            DrawSortHeader("Current Uses", CustomSkillTableBuilder.SkillSortColumn.CurrentUses, 100f);
            DrawSortHeader("Uses Needed", CustomSkillTableBuilder.SkillSortColumn.UsesNeeded, 100f);
            DrawSortHeader("Progress", CustomSkillTableBuilder.SkillSortColumn.Progress, 120f);
            GUILayout.EndHorizontal();
        }

        /// <summary>
        /// Draws a single clickable column header button that toggles sort column or direction.
        /// </summary>
        private static void DrawSortHeader(
            string label,
            CustomSkillTableBuilder.SkillSortColumn column,
            float width)
        {
            DebugTableGuiHelper.DrawSortHeaderButton(
                label,
                column,
                sortColumn,
                sortAscending,
                width,
                clicked =>
                {
                    if (sortColumn == clicked)
                    {
                        sortAscending = !sortAscending;
                    }
                    else
                    {
                        sortColumn = clicked;
                        sortAscending = (clicked == CustomSkillTableBuilder.SkillSortColumn.Name ||
                                         clicked == CustomSkillTableBuilder.SkillSortColumn.Category);
                    }
                    CustomSkillFrameworkMod.LogTrace($"CustomSkillTabDebugPanel sort changed: column={sortColumn}, ascending={sortAscending}.");
                });
        }

        /// <summary>
        /// Draws a single custom or vanilla skill row in the scrollable table.
        /// </summary>
        private static void DrawSkillRow(CustomSkillTableBuilder.SkillRowData row)
        {
            GUILayout.BeginHorizontal();
            GUILayout.BeginHorizontal(GUILayout.Width(210f));
            GUILayout.Label(row.RawName, DebugGuiStyleCache.GetColoredLabel(11, Color.white));
            if (row.IsCustom)
                GUILayout.Label("[Custom]", DebugGuiStyleCache.GetColoredLabel(11, new Color(0.47f, 0.80f, 1.0f)));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.Label(
                CustomSkillTableBuilder.GetTierLabel(row.Tier),
                DebugGuiStyleCache.GetColoredLabel(11, CustomSkillTableBuilder.GetTierColor(row.Tier)),
                GUILayout.Width(90f));
            GUILayout.Label($"{row.Level}%", DebugGuiStyleCache.GetColoredLabel(11, Color.white), GUILayout.Width(65f));
            GUILayout.Label(row.CurrentUses.ToString(), DebugGuiStyleCache.GetColoredLabel(11, Color.white), GUILayout.Width(100f));

            if (row.Level >= 100)
            {
                Color maxColor = new Color(0.40f, 1.0f, 0.40f);
                GUILayout.Label("MAX", DebugGuiStyleCache.GetColoredLabel(11, maxColor), GUILayout.Width(100f));
                GUILayout.Label("100%", DebugGuiStyleCache.GetColoredLabel(11, maxColor), GUILayout.Width(120f));
            }
            else
            {
                Color progressColor = row.CurrentUses >= row.NeededUses
                    ? new Color(0.40f, 1.0f, 0.40f)
                    : new Color(0.87f, 0.87f, 0.87f);
                GUILayout.Label(row.NeededUses.ToString(), DebugGuiStyleCache.GetColoredLabel(11, Color.white), GUILayout.Width(100f));
                GUILayout.Label(
                    $"{row.ProgressPct:F0}% ({row.CurrentUses}/{row.NeededUses})",
                    DebugGuiStyleCache.GetColoredLabel(11, progressColor),
                    GUILayout.Width(120f));
            }
            GUILayout.EndHorizontal();
        }
    }
}
