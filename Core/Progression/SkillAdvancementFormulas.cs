using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;

namespace CustomSkillFramework
{
    public static class SkillAdvancementFormulas
    {
        private static readonly FieldInfo currentLevelUpSumField =
            typeof(PlayerEntity).GetField("currentLevelUpSkillSum", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo startingLevelUpSumField =
            typeof(PlayerEntity).GetField("startingLevelUpSkillSum", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly List<short> reusablePrimaryVals = new List<short>(8);
        private static readonly List<short> reusableMajorVals = new List<short>(8);
        private static readonly List<short> reusableMinorVals = new List<short>(8);

        private static bool hasLoggedMissingCurrentSumField = false;
        private static bool hasLoggedMissingStartingSumField = false;
        private static bool isNewCharacterCreation = false;
        internal static void MarkNewCharacterCreation()
        {
            isNewCharacterCreation = true;
        }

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

        public static int GetEffectiveSkillUses(short rawUses, PlayerEntity player)
        {
            if (rawUses <= 0)
                return 0;

            PlayerReflexes reflexes = player != null ? player.Reflexes : PlayerReflexes.Average;
            // Exact vanilla DFU PlayerEntity.RaiseSkills() reflexes fixed-point formula
            int reflexesMod = 0x10000 - (((int)reflexes - 2) << 13);
            return (rawUses * reflexesMod) >> 16;
        }

        public static bool CountsTowardCharacterLevel(CustomSkillTier tier)
        {
            return tier == CustomSkillTier.Primary ||
                   tier == CustomSkillTier.Major ||
                   tier == CustomSkillTier.Minor;
        }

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

        // Backward-compatible alias used by CustomCharacterSheetVspCompat
        public static bool HasAnyMasteredSkill(PlayerEntity player)
        {
            return HasMasteredPrimarySkill(player);
        }

        public static void SyncPlayerLevelUpSkillSum(PlayerEntity player, bool isSkillAdvancement = false)
        {
            CustomSkillFrameworkMod.LogTrace($"SkillAdvancementFormulas.SyncPlayerLevelUpSkillSum: enter (hasPlayer={player != null}, isSkillAdvancement={isSkillAdvancement}).");

            if (player == null)
            {
                CustomSkillFrameworkMod.LogTrace("SkillAdvancementFormulas.SyncPlayerLevelUpSkillSum: early exit (player is null).");
                return;
            }

            int newCurrentSum = ComputeCombinedLevelUpSkillSum(player);

            if (currentLevelUpSumField == null)
            {
                if (!hasLoggedMissingCurrentSumField)
                {
                    hasLoggedMissingCurrentSumField = true;
                    Debug.LogWarning("[CustomSkillFramework] Could not find PlayerEntity.currentLevelUpSkillSum via reflection.");
                }
                CustomSkillFrameworkMod.LogTrace("SkillAdvancementFormulas.SyncPlayerLevelUpSkillSum: early exit (currentLevelUpSumField reflection missing).");
                return;
            }

            int oldCurrentSum = (int)currentLevelUpSumField.GetValue(player);
            int startingSum = startingLevelUpSumField != null ? (int)startingLevelUpSumField.GetValue(player) : 0;

            if (isNewCharacterCreation || (startingSum <= 0 && newCurrentSum > 0))
            {
                isNewCharacterCreation = false;
                currentLevelUpSumField.SetValue(player, newCurrentSum);
                if (startingLevelUpSumField != null)
                {
                    startingLevelUpSumField.SetValue(player, newCurrentSum);
                }
                CustomSkillFrameworkMod.LogTrace($"SkillAdvancementFormulas.SyncPlayerLevelUpSkillSum: exit (initialized startingSum and currentSum to {newCurrentSum}).");
                return;
            }

            if (!isSkillAdvancement && oldCurrentSum > 0 && newCurrentSum != oldCurrentSum && startingLevelUpSumField != null)
            {
                int delta = newCurrentSum - oldCurrentSum;
                int adjustedStarting = Mathf.Max(1, startingSum + delta);
                startingLevelUpSumField.SetValue(player, adjustedStarting);
                CustomSkillFrameworkMod.LogTrace($"SkillAdvancementFormulas.SyncPlayerLevelUpSkillSum: adjusted startingSum by {delta:+#;-#;0} ({startingSum} -> {adjustedStarting}) to match mid-save skill pool.");
            }

            currentLevelUpSumField.SetValue(player, newCurrentSum);
            CustomSkillFrameworkMod.LogTrace($"SkillAdvancementFormulas.SyncPlayerLevelUpSkillSum: exit (oldCurrentSum={oldCurrentSum}, newCurrentSum={newCurrentSum}).");
        }


        public static (int currentSum, int startingSum) GetLevelUpSkillSums(PlayerEntity player)
        {
            if (player == null)
                return (0, 0);

            int cur = currentLevelUpSumField != null ? (int)currentLevelUpSumField.GetValue(player) : 0;
            int start = startingLevelUpSumField != null ? (int)startingLevelUpSumField.GetValue(player) : 0;
            return (cur, start);
        }

        public static int ComputeCombinedLevelUpSkillSum(PlayerEntity player)
        {
            if (player == null)
                return 0;

            reusablePrimaryVals.Clear();
            reusableMajorVals.Clear();
            reusableMinorVals.Clear();

            List<short> primaryVals = reusablePrimaryVals;
            List<short> majorVals = reusableMajorVals;
            List<short> minorVals = reusableMinorVals;

            List<DFCareer.Skills> vanillaPrimary = player.GetPrimarySkills();
            if (vanillaPrimary != null)
            {
                for (int i = 0; i < vanillaPrimary.Count; i++)
                {
                    if (!CharacterCreationStaging.IsPlaceholderSkill(vanillaPrimary[i]))
                        primaryVals.Add(player.Skills.GetPermanentSkillValue(vanillaPrimary[i]));
                }
            }

            List<DFCareer.Skills> vanillaMajor = player.GetMajorSkills();
            if (vanillaMajor != null)
            {
                for (int i = 0; i < vanillaMajor.Count; i++)
                {
                    if (!CharacterCreationStaging.IsPlaceholderSkill(vanillaMajor[i]))
                        majorVals.Add(player.Skills.GetPermanentSkillValue(vanillaMajor[i]));
                }
            }

            List<DFCareer.Skills> vanillaMinor = player.GetMinorSkills();
            if (vanillaMinor != null)
            {
                for (int i = 0; i < vanillaMinor.Count; i++)
                {
                    if (!CharacterCreationStaging.IsPlaceholderSkill(vanillaMinor[i]))
                        minorVals.Add(player.Skills.GetPermanentSkillValue(vanillaMinor[i]));
                }
            }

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

            primaryVals.Sort((a, b) => b.CompareTo(a));
            majorVals.Sort((a, b) => b.CompareTo(a));
            minorVals.Sort((a, b) => b.CompareTo(a));

            int sum = 0;
            int pCount = Mathf.Min(3, primaryVals.Count);
            for (int i = 0; i < pCount; i++)
                sum += primaryVals[i];

            int mCount = Mathf.Min(2, majorVals.Count);
            for (int i = 0; i < mCount; i++)
                sum += majorVals[i];

            if (minorVals.Count > 0)
                sum += minorVals[0];

            return sum;
        }
    }
}
