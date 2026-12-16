using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;

namespace CustomSkillFramework
{
    /// <summary>
    /// Gathers, filters, and sorts <see cref="SkillRowData"/> entries for custom and vanilla skills
    /// displayed in <see cref="CustomSkillTabDebugPanel"/>, and provides tier label/color styling.
    /// </summary>
    /// <seealso cref="CustomSkillTabDebugPanel"/>
    /// <seealso cref="CustomSkillDebugOverlay"/>
    internal static class CustomSkillTableBuilder
    {
        /// <summary>
        /// Identifies the active sort column for the skills inspector table.
        /// </summary>
        internal enum SkillSortColumn
        {
            Default,
            Name,
            Category,
            Level,
            CurrentUses,
            UsesNeeded,
            Progress
        }

        /// <summary>
        /// Represents a single custom or vanilla skill row displayed in the skills inspector table.
        /// </summary>
        internal struct SkillRowData
        {
            public string RawName;
            public bool IsCustom;
            public CustomSkillTier Tier;
            public short Level;
            public int CurrentUses;
            public int NeededUses;
            public float ProgressPct;
        }

        /// <summary>
        /// Collects all filter-matching custom skill rows (plus vanilla skill rows when
        /// <paramref name="includeVanilla"/> is <see langword="true"/>) and sorts them according to
        /// <paramref name="sortColumn"/> and <paramref name="sortAscending"/>.
        /// </summary>
        internal static List<SkillRowData> GatherAndSortRows(
            PlayerEntity player,
            string filterText,
            bool includeVanilla,
            SkillSortColumn sortColumn,
            bool sortAscending)
        {
            var rows = new List<SkillRowData>();
            AppendCustomSkillRows(rows, player, filterText);

            if (includeVanilla)
                AppendVanillaSkillRows(rows, player, filterText);

            if (sortColumn != SkillSortColumn.Default)
                rows.Sort((a, b) => CompareRows(a, b, sortColumn, sortAscending));

            return rows;
        }

        /// <summary>
        /// Appends filter-matching custom skill rows from <see cref="CustomSkillRegistry"/> to <paramref name="rows"/>.
        /// </summary>
        private static void AppendCustomSkillRows(List<SkillRowData> rows, PlayerEntity player, string filterText)
        {
            foreach (var kvp in CustomSkillRegistry.Definitions)
            {
                CustomSkillDefinition def = kvp.Value;
                if (!CustomSkillRegistry.ActiveStates.TryGetValue(def.SkillId, out CustomSkillState state))
                    continue;

                string displayLabel = state.IsUnlocked ? def.DisplayName : $"{def.DisplayName} [LOCKED]";
                if (!MatchesFilter(displayLabel, filterText))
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
        }

        /// <summary>
        /// Appends filter-matching vanilla <see cref="DFCareer.Skills"/> rows to <paramref name="rows"/>.
        /// </summary>
        private static void AppendVanillaSkillRows(List<SkillRowData> rows, PlayerEntity player, string filterText)
        {
            float careerAdvMult = player.Career != null ? player.Career.AdvancementMultiplier : 1.0f;
            var primarySet = new HashSet<DFCareer.Skills>(player.GetPrimarySkills());
            var majorSet = new HashSet<DFCareer.Skills>(player.GetMajorSkills());
            var minorSet = new HashSet<DFCareer.Skills>(player.GetMinorSkills());

            foreach (DFCareer.Skills skill in Enum.GetValues(typeof(DFCareer.Skills)))
            {
                if (skill == DFCareer.Skills.None || skill == DFCareer.Skills.Count)
                    continue;

                string skillName = DaggerfallUnity.Instance.TextProvider.GetSkillName(skill);
                if (!MatchesFilter(skillName, filterText))
                    continue;

                CustomSkillTier vanillaTier = ResolveVanillaSkillTier(skill, primarySet, majorSet, minorSet);
                short level = player.Skills.GetPermanentSkillValue(skill);
                int effectiveUses = SkillAdvancementFormulas.GetEffectiveSkillUses(player.SkillUses[(int)skill], player);
                int needed = FormulaHelper.CalculateSkillUsesForAdvancement(
                    level,
                    DaggerfallSkills.GetAdvancementMultiplier(skill),
                    careerAdvMult,
                    player.Level);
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

        /// <summary>
        /// Maps a vanilla <see cref="DFCareer.Skills"/> enum to its career <see cref="CustomSkillTier"/>.
        /// </summary>
        private static CustomSkillTier ResolveVanillaSkillTier(
            DFCareer.Skills skill,
            HashSet<DFCareer.Skills> primarySet,
            HashSet<DFCareer.Skills> majorSet,
            HashSet<DFCareer.Skills> minorSet)
        {
            if (primarySet.Contains(skill))
                return CustomSkillTier.Primary;
            if (majorSet.Contains(skill))
                return CustomSkillTier.Major;
            if (minorSet.Contains(skill))
                return CustomSkillTier.Minor;
            return CustomSkillTier.Miscellaneous;
        }

        /// <summary>
        /// Evaluates whether <paramref name="name"/> contains <paramref name="filterText"/> (case-insensitive).
        /// </summary>
        internal static bool MatchesFilter(string name, string filterText)
        {
            if (string.IsNullOrWhiteSpace(filterText))
                return true;
            return !string.IsNullOrEmpty(name) &&
                   name.IndexOf(filterText.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Compares two <see cref="SkillRowData"/> entries according to <paramref name="sortColumn"/>
        /// and <paramref name="sortAscending"/>.
        /// </summary>
        private static int CompareRows(SkillRowData a, SkillRowData b, SkillSortColumn sortColumn, bool sortAscending)
        {
            int cmp = 0;
            switch (sortColumn)
            {
                case SkillSortColumn.Name:
                    cmp = string.Compare(a.RawName, b.RawName, StringComparison.OrdinalIgnoreCase);
                    break;
                case SkillSortColumn.Category:
                    cmp = GetTierSortOrder(a.Tier).CompareTo(GetTierSortOrder(b.Tier));
                    break;
                case SkillSortColumn.Level:
                    cmp = a.Level.CompareTo(b.Level);
                    break;
                case SkillSortColumn.CurrentUses:
                    cmp = a.CurrentUses.CompareTo(b.CurrentUses);
                    break;
                case SkillSortColumn.UsesNeeded:
                    cmp = a.NeededUses.CompareTo(b.NeededUses);
                    break;
                case SkillSortColumn.Progress:
                    cmp = a.ProgressPct.CompareTo(b.ProgressPct);
                    break;
            }
            if (cmp == 0)
                cmp = string.Compare(a.RawName, b.RawName, StringComparison.OrdinalIgnoreCase);
            return sortAscending ? cmp : -cmp;
        }

        /// <summary>
        /// Returns the numeric sort priority for <paramref name="tier"/> (<c>Primary = 0</c> through <c>Misc = 3</c>).
        /// </summary>
        internal static int GetTierSortOrder(CustomSkillTier tier)
        {
            switch (tier)
            {
                case CustomSkillTier.Primary: return 0;
                case CustomSkillTier.Major: return 1;
                case CustomSkillTier.Minor: return 2;
                default: return 3;
            }
        }

        /// <summary>
        /// Returns the compact display label for <paramref name="tier"/>.
        /// </summary>
        internal static string GetTierLabel(CustomSkillTier tier)
        {
            switch (tier)
            {
                case CustomSkillTier.Primary: return "Primary";
                case CustomSkillTier.Major: return "Major";
                case CustomSkillTier.Minor: return "Minor";
                default: return "Misc";
            }
        }

        /// <summary>
        /// Returns the HUD color used for <paramref name="tier"/> badges in the skills table.
        /// </summary>
        internal static Color GetTierColor(CustomSkillTier tier)
        {
            switch (tier)
            {
                case CustomSkillTier.Primary: return new Color(1.0f, 0.85f, 0.40f);
                case CustomSkillTier.Major: return new Color(0.62f, 0.77f, 0.91f);
                case CustomSkillTier.Minor: return new Color(0.71f, 0.84f, 0.66f);
                default: return new Color(0.82f, 0.82f, 0.82f);
            }
        }
    }
}