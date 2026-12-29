using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;

namespace CustomSkillFramework
{
    /// <summary>
    /// Computes skill advancement tally thresholds, reflexes-adjusted effective tallies,
    /// primary mastery checks, and combined vanilla + custom character level-up skill sums.
    /// </summary>
    public static class SkillAdvancementFormulas
    {
        private static readonly FieldInfo currentLevelUpSumField =
            typeof(PlayerEntity).GetField(DfuReflectionKeys.FIELD_CURRENT_LEVEL_UP_SKILL_SUM, BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo startingLevelUpSumField =
            typeof(PlayerEntity).GetField(DfuReflectionKeys.FIELD_STARTING_LEVEL_UP_SKILL_SUM, BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly List<short> reusablePrimaryVals = new List<short>(8);
        private static readonly List<short> reusableMajorVals = new List<short>(8);
        private static readonly List<short> reusableMinorVals = new List<short>(8);

        private static bool hasLoggedMissingCurrentSumField;
        private static bool isNewCharacterCreation;

        /// <summary>
        /// Marks that a new character creation session has just finalized so the next
        /// <see cref="SyncPlayerLevelUpSkillSum"/> initializes both current and starting sums.
        /// </summary>
        internal static void MarkNewCharacterCreation()
        {
            isNewCharacterCreation = true;
        }

        /// <summary>
        /// Calculates the number of effective skill tallies required for <paramref name="def"/>
        /// to advance from its current level in <paramref name="state"/>.
        /// </summary>
        /// <param name="def">The registered custom skill definition.</param>
        /// <param name="state">The live custom skill state containing the current level.</param>
        /// <param name="player">The active player entity (used for career multiplier and level).</param>
        /// <returns>The minimum tally count required to advance (<c>&gt;= 1</c>).</returns>
        public static int GetTalliesNeededForAdvancement(CustomSkillDefinition def, CustomSkillState state, PlayerEntity player)
        {
            if (def == null || state == null)
                return 1;

            if (CustomSkillPenwickCompat.IsGoverningAttributesActive &&
                CustomSkillPenwickCompat.TryCalculateTalliesNeeded(def, state, player, out int penwickTallies))
            {
                return Mathf.Max(1, penwickTallies);
            }

            float skillAdvMult = def.AdvancementMultiplier > 0f ? def.AdvancementMultiplier : 1.0f;
            float careerAdvMult = player?.Career != null ? player.Career.AdvancementMultiplier : 1.0f;
            int playerLevel = player != null ? Mathf.Max(1, player.Level) : 1;

            // If AdvancementMultiplier is a whole integer, route through FormulaHelper so any third-party
            // FormulaHelper override on CalculateSkillUsesForAdvancement is automatically respected.
            int wholeSkillMult = Mathf.RoundToInt(skillAdvMult);
            if (Mathf.Approximately(skillAdvMult, wholeSkillMult))
            {
                int formulaResult = FormulaHelper.CalculateSkillUsesForAdvancement(state.Level, wholeSkillMult, careerAdvMult, playerLevel);
                return Mathf.Max(1, formulaResult);
            }

            // Exact vanilla FormulaHelper.CalculateSkillUsesForAdvancement equation with float skill multiplier
            double levelMod = Math.Pow(1.04, playerLevel);
            int needed = (int)Math.Floor((state.Level * skillAdvMult * careerAdvMult * levelMod * 2.0 / 5.0) + 1.0);
            return Mathf.Max(1, needed);
        }

        /// <summary>
        /// Applies Daggerfall's fixed-point player <see cref="PlayerReflexes"/> modifier to
        /// <paramref name="rawUses"/> to compute effective advancement tallies.
        /// </summary>
        /// <param name="rawUses">Raw accumulated skill tallies.</param>
        /// <param name="player">The player entity whose reflexes setting scales tally progress.</param>
        /// <returns>Effective reflexes-adjusted skill uses.</returns>
        public static int GetEffectiveSkillUses(short rawUses, PlayerEntity player)
        {
            if (rawUses <= 0)
                return 0;

            PlayerReflexes reflexes = player != null ? player.Reflexes : PlayerReflexes.Average;
            // Exact vanilla DFU PlayerEntity.RaiseSkills() reflexes fixed-point formula
            int reflexesMod = 0x10000 - (((int)reflexes - 2) << 13);
            return (rawUses * reflexesMod) >> 16;
        }

        /// <summary>
        /// Returns <c>true</c> if <paramref name="tier"/> contributes toward character level-up
        /// (<see cref="CustomSkillTier.Primary"/>, <see cref="CustomSkillTier.Major"/>, or <see cref="CustomSkillTier.Minor"/>).
        /// </summary>
        /// <param name="tier">The custom skill tier to evaluate.</param>
        /// <returns><c>true</c> when the tier counts toward character level progression.</returns>
        public static bool CountsTowardCharacterLevel(CustomSkillTier tier)
        {
            return tier == CustomSkillTier.Primary ||
                   tier == CustomSkillTier.Major ||
                   tier == CustomSkillTier.Minor;
        }

        /// <summary>
        /// Determines whether the player has reached level 100 in any vanilla primary skill
        /// or any unlocked <see cref="CustomSkillTier.Primary"/> custom skill.
        /// </summary>
        /// <param name="player">The active player entity.</param>
        /// <returns><c>true</c> if at least one primary skill is mastered.</returns>
        public static bool HasMasteredPrimarySkill(PlayerEntity player)
        {
            if (player != null && player.AlreadyMasteredASkill())
                return true;

            foreach (var kvp in CustomSkillRegistry.ActiveStates)
            {
                CustomSkillState state = kvp.Value;
                if (state != null && state.IsUnlocked && state.Tier == CustomSkillTier.Primary && state.Level >= 100)
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Synchronizes <see cref="PlayerEntity"/>'s private <c>currentLevelUpSkillSum</c>
        /// (and <c>startingLevelUpSkillSum</c> when initializing or adjusting mid-save skill pools)
        /// with the combined vanilla and custom skill pool.
        /// </summary>
        /// <param name="player">The active player entity to synchronize.</param>
        /// <param name="isSkillAdvancement"><c>true</c> when called due to a level-up skill gain rather than pool registration.</param>
        public static void SyncPlayerLevelUpSkillSum(PlayerEntity player, bool isSkillAdvancement = false)
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillAdvancementFormulas.SyncPlayerLevelUpSkillSum: enter (hasPlayer={player != null}, isSkillAdvancement={isSkillAdvancement}).");

            if (player == null || !EnsureCurrentLevelUpSumField())
                return;

            int newCurrentSum = ComputeCombinedLevelUpSkillSum(player);
            int oldCurrentSum = (int)currentLevelUpSumField.GetValue(player);
            int startingSum = startingLevelUpSumField != null ? (int)startingLevelUpSumField.GetValue(player) : 0;

            if (isNewCharacterCreation || (startingSum <= 0 && newCurrentSum > 0))
            {
                isNewCharacterCreation = false;
                currentLevelUpSumField.SetValue(player, newCurrentSum);
                startingLevelUpSumField?.SetValue(player, newCurrentSum);
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"SkillAdvancementFormulas.SyncPlayerLevelUpSkillSum: exit (initialized startingSum and currentSum to {newCurrentSum}).");
                return;
            }

            if (!isSkillAdvancement && oldCurrentSum > 0 && newCurrentSum != oldCurrentSum)
                AdjustStartingSkillSumForPoolChange(player, oldCurrentSum, newCurrentSum, startingSum);

            currentLevelUpSumField.SetValue(player, newCurrentSum);
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillAdvancementFormulas.SyncPlayerLevelUpSkillSum: exit (oldCurrentSum={oldCurrentSum}, newCurrentSum={newCurrentSum}).");
        }

        private static bool EnsureCurrentLevelUpSumField()
        {
            if (currentLevelUpSumField != null)
                return true;

            if (!hasLoggedMissingCurrentSumField)
            {
                hasLoggedMissingCurrentSumField = true;
                Debug.LogWarning("[CustomSkillFramework] Could not find PlayerEntity.currentLevelUpSkillSum via reflection.");
            }
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("SkillAdvancementFormulas.SyncPlayerLevelUpSkillSum: early exit (currentLevelUpSumField reflection missing).");
            return false;
        }

        private static void AdjustStartingSkillSumForPoolChange(PlayerEntity player, int oldCurrentSum, int newCurrentSum, int startingSum)
        {
            if (startingLevelUpSumField == null)
                return;

            int delta = newCurrentSum - oldCurrentSum;
            int adjustedStarting = Mathf.Max(1, startingSum + delta);
            startingLevelUpSumField.SetValue(player, adjustedStarting);
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillAdvancementFormulas.SyncPlayerLevelUpSkillSum: adjusted startingSum by {delta:+#;-#;0} ({startingSum} -> {adjustedStarting}) to match mid-save skill pool.");
        }

        /// <summary>
        /// Reads the current and starting character level-up skill sums from <paramref name="player"/>.
        /// </summary>
        /// <param name="player">The player entity to inspect.</param>
        /// <returns>A tuple containing <c>(currentSum, startingSum)</c>.</returns>
        public static (int currentSum, int startingSum) GetLevelUpSkillSums(PlayerEntity player)
        {
            if (player == null)
                return (0, 0);

            int cur = currentLevelUpSumField != null ? (int)currentLevelUpSumField.GetValue(player) : 0;
            int start = startingLevelUpSumField != null ? (int)startingLevelUpSumField.GetValue(player) : 0;
            return (cur, start);
        }

        /// <summary>
        /// Computes the combined level-up skill sum by pooling non-placeholder vanilla career skills
        /// with unlocked custom skills, sorting each tier descending, and summing the top 3 Primary,
        /// top 2 Major, and top 1 Minor values.
        /// </summary>
        /// <param name="player">The player entity whose career and custom skills are summed.</param>
        /// <returns>The combined level-up skill sum.</returns>
        public static int ComputeCombinedLevelUpSkillSum(PlayerEntity player)
        {
            if (player == null)
                return 0;

            reusablePrimaryVals.Clear();
            reusableMajorVals.Clear();
            reusableMinorVals.Clear();

            CollectNonPlaceholderVanillaSkills(player, player.GetPrimarySkills(), reusablePrimaryVals);
            CollectNonPlaceholderVanillaSkills(player, player.GetMajorSkills(), reusableMajorVals);
            CollectNonPlaceholderVanillaSkills(player, player.GetMinorSkills(), reusableMinorVals);
            CollectUnlockedCustomSkillTiers(reusablePrimaryVals, reusableMajorVals, reusableMinorVals);

            return SumTopSkillValues(reusablePrimaryVals, 3) +
                   SumTopSkillValues(reusableMajorVals, 2) +
                   SumTopSkillValues(reusableMinorVals, 1);
        }

        /// <summary>
        /// Appends permanent skill values for all genuine vanilla career skills in <paramref name="skills"/>,
        /// excluding both neutralized creation placeholders and legacy-backfilled Miscellaneous slots.
        /// </summary>
        /// <param name="player">The player entity whose permanent skill values are queried.</param>
        /// <param name="skills">The career skill list (<c>Primary</c>, <c>Major</c>, or <c>Minor</c>).</param>
        /// <param name="targetList">Destination list receiving qualifying permanent skill values.</param>
        private static void CollectNonPlaceholderVanillaSkills(
            PlayerEntity player,
            List<DFCareer.Skills> skills,
            List<short> targetList)
        {
            if (skills == null)
                return;

            for (int i = 0; i < skills.Count; i++)
            {
                DFCareer.Skills skill = skills[i];
                if (!CharacterCreationStaging.IsCareerPaddingSkill(skill))
                    targetList.Add(player.Skills.GetPermanentSkillValue(skill));
            }
        }


        private static void CollectUnlockedCustomSkillTiers(
            List<short> primaryVals,
            List<short> majorVals,
            List<short> minorVals)
        {
            foreach (var kvp in CustomSkillRegistry.ActiveStates)
            {
                CustomSkillState state = kvp.Value;
                if (state == null || !state.IsUnlocked)
                    continue;

                switch (state.Tier)
                {
                    case CustomSkillTier.Primary:
                        primaryVals.Add(state.Level);
                        break;
                    case CustomSkillTier.Major:
                        majorVals.Add(state.Level);
                        break;
                    case CustomSkillTier.Minor:
                        minorVals.Add(state.Level);
                        break;
                }
            }
        }

        private static int SumTopSkillValues(List<short> values, int takeCount)
        {
            if (values.Count == 0 || takeCount <= 0)
                return 0;

            values.Sort((a, b) => b.CompareTo(a));
            int sum = 0;
            int limit = Mathf.Min(takeCount, values.Count);
            for (int i = 0; i < limit; i++)
                sum += values[i];
            return sum;
        }
    }
}
