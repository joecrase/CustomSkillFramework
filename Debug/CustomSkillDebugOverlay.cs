using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;

namespace CustomSkillFramework
{
    public class CustomSkillDebugOverlay : MonoBehaviour
    {
        private enum SortColumn
        {
            Default,
            Name,
            Category,
            Level,
            CurrentUses,
            UsesNeeded,
            Progress
        }

        private struct SkillRowData
        {
            public string RawName;
            public bool IsCustom;
            public CustomSkillTier Tier;
            public short Level;
            public int CurrentUses;
            public int NeededUses;
            public float ProgressPct;
        }

        private static CustomSkillDebugOverlay instance;

        private enum InspectorTab
        {
            Skills = 0,
            Materials = 1,
            EquippedGear = 2
        }


        private bool isVisible = false;
        private InspectorTab activeTab = InspectorTab.Skills;
        private Vector2 scrollPos = Vector2.zero;
        private string filterText = string.Empty;
        private bool showVanillaSkills = true;

        private SortColumn sortColumn = SortColumn.Default;
        private bool sortAscending = true;

        public static bool IsVisible => instance != null && instance.isVisible;

        public static bool OpenMaterialsTab()
        {
            if (instance == null)
                return false;

            instance.activeTab = InspectorTab.Materials;
            instance.isVisible = true;
            CustomSkillFrameworkMod.LogTrace("CustomSkillDebugOverlay opened directly to Materials tab.");
            return true;
        }

        public static bool OpenEquippedGearTab()
        {
            if (instance == null)
                return false;

            instance.activeTab = InspectorTab.EquippedGear;
            instance.isVisible = true;
            CustomSkillFrameworkMod.LogTrace("CustomSkillDebugOverlay opened directly to Equipped Gear tab.");
            return true;
        }


        public static void Initialize(GameObject host)
        {
            if (instance != null || host == null)
                return;

            instance = host.AddComponent<CustomSkillDebugOverlay>();
            CustomSkillFrameworkMod.LogTrace("CustomSkillDebugOverlay initialized.");
        }

        public static bool Toggle()
        {
            if (instance == null)
                return false;

            instance.isVisible = !instance.isVisible;
            CustomSkillFrameworkMod.LogTrace($"CustomSkillDebugOverlay toggled: {(instance.isVisible ? "Visible" : "Hidden")}");
            return instance.isVisible;
        }

        private void OnGUI()
        {
            if (!isVisible)
                return;

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return;

            float width = Mathf.Min(790f, Screen.width - 40f);
            float height = Mathf.Min(640f, Screen.height - 40f);
            Rect windowRect = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);

            GUI.Box(windowRect, string.Empty);
            GUILayout.BeginArea(windowRect, GUI.skin.window);

            // Header & Tab Switcher
            GUILayout.BeginHorizontal();
            string headerTitle = activeTab == InspectorTab.Skills
                ? "<b>CustomSkillFramework — Live Skill & Advancement Inspector</b>"
                : activeTab == InspectorTab.Materials
                    ? "<b>CustomSkillFramework — Custom & Vanilla Materials Inspector</b>"
                    : "<b>CustomSkillFramework — Equipped Gear & Combat Modifiers</b>";
            GUILayout.Label(headerTitle, CreateRichLabelStyle(14));
            GUILayout.FlexibleSpace();
            if (activeTab == InspectorTab.Skills)
                showVanillaSkills = GUILayout.Toggle(showVanillaSkills, " Show Vanilla Skills", GUILayout.Width(145f));
            if (GUILayout.Button("Close", GUILayout.Width(70f)))
                isVisible = false;
            GUILayout.EndHorizontal();

            int equippedCount = CustomEquippedGearDebugPanel.CountEquippedGear(player);

            GUILayout.BeginHorizontal();
            string skillsTabLabel = activeTab == InspectorTab.Skills
                ? $"<b>[ Skills ({CustomSkillRegistry.Definitions.Count}) ]</b>"
                : $"Skills ({CustomSkillRegistry.Definitions.Count})";
            string matsTabLabel = activeTab == InspectorTab.Materials
                ? $"<b>[ Materials ({CustomMaterialRegistry.DefinitionsById.Count}) ]</b>"
                : $"Materials ({CustomMaterialRegistry.DefinitionsById.Count})";
            string gearTabLabel = activeTab == InspectorTab.EquippedGear
                ? $"<b>[ Equipped Gear ({equippedCount}) ]</b>"
                : $"Equipped Gear ({equippedCount})";

            GUIStyle tabStyle = new GUIStyle(GUI.skin.button) { richText = true, fontSize = 11 };
            if (GUILayout.Button(skillsTabLabel, tabStyle, GUILayout.Width(135f), GUILayout.Height(22f)))
                activeTab = InspectorTab.Skills;
            if (GUILayout.Button(matsTabLabel, tabStyle, GUILayout.Width(145f), GUILayout.Height(22f)))
                activeTab = InspectorTab.Materials;
            if (GUILayout.Button(gearTabLabel, tabStyle, GUILayout.Width(160f), GUILayout.Height(22f)))
                activeTab = InspectorTab.EquippedGear;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);

            if (activeTab == InspectorTab.Materials)
            {
                CustomMaterialDebugPanel.DrawTabContent(player);
                GUILayout.EndArea();
                return;
            }

            if (activeTab == InspectorTab.EquippedGear)
            {
                CustomEquippedGearDebugPanel.DrawTabContent(player);
                GUILayout.EndArea();
                return;
            }

            // Character Level Progress Summary via SkillAdvancementFormulas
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
                CreateRichLabelStyle(12)
            );
            GUILayout.EndVertical();

            // Search Filter & Reset Sort
            GUILayout.BeginHorizontal();
            GUILayout.Label("Filter:", GUILayout.Width(42f));
            filterText = GUILayout.TextField(filterText, GUILayout.Width(220f));
            if (!string.IsNullOrEmpty(filterText) && GUILayout.Button("Clear", GUILayout.Width(50f)))
                filterText = string.Empty;
            GUILayout.FlexibleSpace();
            if (sortColumn != SortColumn.Default && GUILayout.Button("Reset Sort", GUILayout.Width(85f)))
            {
                sortColumn = SortColumn.Default;
                sortAscending = true;
                CustomSkillFrameworkMod.LogTrace("CustomSkillDebugOverlay sort reset to Default.");
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);

            // Clickable Sortable Table Column Headers
            GUILayout.BeginHorizontal(GUI.skin.box);
            DrawSortHeader("Skill Name", SortColumn.Name, 210f);
            DrawSortHeader("Category", SortColumn.Category, 90f);
            DrawSortHeader("Level", SortColumn.Level, 65f);
            DrawSortHeader("Current Uses", SortColumn.CurrentUses, 100f);
            DrawSortHeader("Uses Needed", SortColumn.UsesNeeded, 100f);
            DrawSortHeader("Progress", SortColumn.Progress, 120f);
            GUILayout.EndHorizontal();

            // Gather rows
            var rows = new List<SkillRowData>();
            float careerAdvMult = player.Career != null ? player.Career.AdvancementMultiplier : 1.0f;

            // 1. Custom Skills
            foreach (var kvp in CustomSkillRegistry.Definitions)
            {
                CustomSkillDefinition def = kvp.Value;
                if (!CustomSkillRegistry.ActiveStates.TryGetValue(def.SkillId, out CustomSkillState state))
                    continue;

                string displayLabel = state.IsUnlocked ? def.DisplayName : $"{def.DisplayName} [LOCKED]";
                if (!MatchesFilter(displayLabel))
                    continue;

                int safeNeeded = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(def, state, player);
                int effectiveUses = SkillAdvancementFormulas.GetEffectiveSkillUses(state.Uses, player);
                float pct = state.Level >= 100 ? 100f : Mathf.Clamp01((float)effectiveUses / safeNeeded) * 100f;

                rows.Add(new SkillRowData
                {
                    RawName = displayLabel,
                    IsCustom = true,
                    Tier = state.Tier,
                    Level = state.Level,
                    CurrentUses = effectiveUses,
                    NeededUses = state.Level >= 100 ? int.MaxValue : safeNeeded,
                    ProgressPct = pct
                });
            }

            // 2. Vanilla Skills
            if (showVanillaSkills)
            {
                var primarySet = new HashSet<DFCareer.Skills>(player.GetPrimarySkills());
                var majorSet = new HashSet<DFCareer.Skills>(player.GetMajorSkills());
                var minorSet = new HashSet<DFCareer.Skills>(player.GetMinorSkills());

                foreach (DFCareer.Skills skill in Enum.GetValues(typeof(DFCareer.Skills)))
                {
                    if (skill == DFCareer.Skills.None || skill == DFCareer.Skills.Count)
                        continue;

                    string skillName = DaggerfallUnity.Instance.TextProvider.GetSkillName(skill);
                    if (!MatchesFilter(skillName))
                        continue;

                    CustomSkillTier vanillaTier = CustomSkillTier.Miscellaneous;
                    if (primarySet.Contains(skill))
                        vanillaTier = CustomSkillTier.Primary;
                    else if (majorSet.Contains(skill))
                        vanillaTier = CustomSkillTier.Major;
                    else if (minorSet.Contains(skill))
                        vanillaTier = CustomSkillTier.Minor;

                    short level = player.Skills.GetPermanentSkillValue(skill);
                    int effectiveUses = SkillAdvancementFormulas.GetEffectiveSkillUses(player.SkillUses[(int)skill], player);
                    int skillAdvMult = DaggerfallSkills.GetAdvancementMultiplier(skill);

                    int needed = FormulaHelper.CalculateSkillUsesForAdvancement(
                        level,
                        skillAdvMult,
                        careerAdvMult,
                        player.Level
                    );
                    int safeNeeded = Mathf.Max(1, needed);
                    float pct = level >= 100 ? 100f : Mathf.Clamp01((float)effectiveUses / safeNeeded) * 100f;

                    rows.Add(new SkillRowData
                    {
                        RawName = skillName,
                        IsCustom = false,
                        Tier = vanillaTier,
                        Level = level,
                        CurrentUses = effectiveUses,
                        NeededUses = level >= 100 ? int.MaxValue : safeNeeded,
                        ProgressPct = pct
                    });
                }
            }

            if (sortColumn != SortColumn.Default)
            {
                rows.Sort(CompareRows);
            }

            scrollPos = GUILayout.BeginScrollView(scrollPos);
            for (int i = 0; i < rows.Count; i++)
            {
                DrawSkillRow(rows[i]);
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
        private void DrawSortHeader(string label, SortColumn column, float width)
        {
            string indicator = string.Empty;
            if (sortColumn == column)
                indicator = sortAscending ? " ▲" : " ▼";
            GUIStyle headerStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            if (GUILayout.Button(label + indicator, headerStyle, GUILayout.Width(width), GUILayout.Height(22f)))
            {
                if (sortColumn == column)
                {
                    sortAscending = !sortAscending;
                }
                else
                {
                    sortColumn = column;
                    sortAscending = (column == SortColumn.Name || column == SortColumn.Category);
                }
                CustomSkillFrameworkMod.LogTrace($"CustomSkillDebugOverlay sort changed: column={sortColumn}, ascending={sortAscending}.");
            }
        }
        private int CompareRows(SkillRowData a, SkillRowData b)
        {
            int cmp = 0;
            switch (sortColumn)
            {
                case SortColumn.Name:
                    cmp = string.Compare(a.RawName, b.RawName, StringComparison.OrdinalIgnoreCase);
                    break;
                case SortColumn.Category:
                    cmp = GetTierSortOrder(a.Tier).CompareTo(GetTierSortOrder(b.Tier));
                    if (cmp == 0)
                        cmp = string.Compare(a.RawName, b.RawName, StringComparison.OrdinalIgnoreCase);
                    break;
                case SortColumn.Level:
                    cmp = a.Level.CompareTo(b.Level);
                    break;
                case SortColumn.CurrentUses:
                    cmp = a.CurrentUses.CompareTo(b.CurrentUses);
                    break;
                case SortColumn.UsesNeeded:
                    cmp = a.NeededUses.CompareTo(b.NeededUses);
                    break;
                case SortColumn.Progress:
                    cmp = a.ProgressPct.CompareTo(b.ProgressPct);
                    break;
            }
            if (cmp == 0)
                cmp = string.Compare(a.RawName, b.RawName, StringComparison.OrdinalIgnoreCase);
            return sortAscending ? cmp : -cmp;
        }
        private static int GetTierSortOrder(CustomSkillTier tier)
        {
            switch (tier)
            {
                case CustomSkillTier.Primary: return 0;
                case CustomSkillTier.Major: return 1;
                case CustomSkillTier.Minor: return 2;
                default: return 3;
            }
        }
        private static void DrawSkillRow(SkillRowData row)
        {
            GUILayout.BeginHorizontal();
            GUILayout.BeginHorizontal(GUILayout.Width(210f));
            GUILayout.Label(row.RawName, CreateColoredLabelStyle(11, Color.white));
            if (row.IsCustom)
            {
                GUILayout.Label("[Custom]", CreateColoredLabelStyle(11, new Color(0.47f, 0.80f, 1.0f)));
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Label(
            GetTierLabel(row.Tier),
            CreateColoredLabelStyle(11, GetTierColor(row.Tier)),
            GUILayout.Width(90f)
            );
            GUILayout.Label($"{row.Level}%", CreateColoredLabelStyle(11, Color.white), GUILayout.Width(65f));
            GUILayout.Label(row.CurrentUses.ToString(), CreateColoredLabelStyle(11, Color.white), GUILayout.Width(100f));
            if (row.Level >= 100)
            {
                GUILayout.Label("MAX", CreateColoredLabelStyle(11, new Color(0.40f, 1.0f, 0.40f)), GUILayout.Width(100f));
                GUILayout.Label("100%", CreateColoredLabelStyle(11, new Color(0.40f, 1.0f, 0.40f)), GUILayout.Width(120f));
            }
            else
            {
                Color progressColor = row.CurrentUses >= row.NeededUses
                ? new Color(0.40f, 1.0f, 0.40f)
                : new Color(0.87f, 0.87f, 0.87f);
                GUILayout.Label(row.NeededUses.ToString(), CreateColoredLabelStyle(11, Color.white), GUILayout.Width(100f));
                GUILayout.Label(
                $"{row.ProgressPct:F0}% ({row.CurrentUses}/{row.NeededUses})",
                CreateColoredLabelStyle(11, progressColor),
                GUILayout.Width(120f)
                );
            }
            GUILayout.EndHorizontal();
        }
        private bool MatchesFilter(string name)
        {
            if (string.IsNullOrWhiteSpace(filterText))
                return true;
            return !string.IsNullOrEmpty(name) &&
            name.IndexOf(filterText.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;
        }
        private static string GetTierLabel(CustomSkillTier tier)
        {
            switch (tier)
            {
                case CustomSkillTier.Primary: return "Primary";
                case CustomSkillTier.Major: return "Major";
                case CustomSkillTier.Minor: return "Minor";
                default: return "Misc";
            }
        }
        private static Color GetTierColor(CustomSkillTier tier)
        {
            switch (tier)
            {
                case CustomSkillTier.Primary: return new Color(1.0f, 0.85f, 0.40f);
                case CustomSkillTier.Major: return new Color(0.62f, 0.77f, 0.91f);
                case CustomSkillTier.Minor: return new Color(0.71f, 0.84f, 0.66f);
                default: return new Color(0.82f, 0.82f, 0.82f);
            }
        }
        private static GUIStyle CreateColoredLabelStyle(int fontSize, Color color)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                richText = false,
                fontSize = fontSize,
                wordWrap = false
            };
            style.normal.textColor = color;
            return style;
        }
        private static GUIStyle CreateRichLabelStyle(int fontSize)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                richText = true,
                fontSize = fontSize,
                wordWrap = false
            };
            return style;
        }
    }
}