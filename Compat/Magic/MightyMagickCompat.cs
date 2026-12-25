using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings;

namespace CustomSkillFramework
{
    /// <summary>
    /// Detects <c>MightyMagick</c>, reflects its active module settings, adjusts <c>EquipmentPenalty</c>
    /// spell-point costs for custom-material armor <see cref="CustomMaterialDefinition.EquivalentTier"/>,
    /// blends custom-material saving-throw modifiers into <c>MightyMagick</c>'s <c>TotalResistance</c>
    /// formula, and exposes magic-school placeholder helpers.
    /// </summary>
    /// <seealso cref="CustomMaterialFormulaHooks"/>
    /// <seealso cref="CustomMaterialMagicHooks"/>
    /// <seealso cref="PlaceholderSkillNeutralizer"/>
    internal static class MightyMagickCompat
    {
        // MightyMagick SavingThrowOverride constants (verified against SavingThrowOverride.cs)
        private const int MM_WILLPOWER_BASELINE = 50;
        private const float MM_PERCENT_SCALE = 100f;
        private const float MM_DEFAULT_MULTIPLIER = 1.0f;

        private static bool detectionAttempted;
        private static bool settingsCached;
        private static Mod mightyMagickMod;
        private static bool cachedEquipmentPenalty;
        private static float cachedSpellCostMultiplier = MM_DEFAULT_MULTIPLIER;
        private static bool cachedLimitSpellCastBySkill;
        private static bool cachedLimitSpellBuyBySkill;
        private static bool cachedSavingThrowEnabled;
        private static float cachedSavingThrowMultiplier = MM_DEFAULT_MULTIPLIER;
        private static bool cachedSpellAbsorbEnabled;
        private static bool cachedAbsorbCalculateWithResistances;

        // Optional deterministic overrides for automated regression tests (Suite 09 Section 9M)
        private static bool? overrideInstalled;
        private static bool? overrideEquipmentPenalty;
        private static float? overrideSpellCostMultiplier;
        private static bool? overrideLimitSpellCastBySkill;
        private static bool? overrideLimitSpellBuyBySkill;
        private static bool? overrideSavingThrowEnabled;
        private static float? overrideSavingThrowMultiplier;
        private static bool? overrideSpellAbsorbEnabled;
        private static bool? overrideAbsorbCalculateWithResistances;

        /// <summary>Gets whether <c>MightyMagick</c> is currently active (or overridden in tests).</summary>
        internal static bool IsActive
        {
            get
            {
                if (overrideInstalled.HasValue)
                    return overrideInstalled.Value;

                EnsureDetected();
                return mightyMagickMod != null && mightyMagickMod.Enabled;
            }
        }

        /// <summary>Gets whether <c>MightyMagick</c>'s <c>SpellCostModule.EquipmentPenalty</c> is enabled.</summary>
        internal static bool IsEquipmentPenaltyActive
        {
            get
            {
                if (!IsActive)
                    return false;
                if (overrideEquipmentPenalty.HasValue)
                    return overrideEquipmentPenalty.Value;

                EnsureSettingsCached();
                return cachedEquipmentPenalty;
            }
        }

        /// <summary>Gets <c>MightyMagick</c>'s <c>SpellCostModule.UseCostMultiplier</c> value.</summary>
        internal static float SpellCostMultiplier
        {
            get
            {
                if (!IsActive)
                    return MM_DEFAULT_MULTIPLIER;
                if (overrideSpellCostMultiplier.HasValue)
                    return overrideSpellCostMultiplier.Value;

                EnsureSettingsCached();
                return cachedSpellCostMultiplier;
            }
        }

        /// <summary>
        /// Gets whether <c>MightyMagick</c> gates spell casting or spell purchasing by live vanilla magic skill level.
        /// </summary>
        internal static bool IsSpellProgressionActive
        {
            get
            {
                if (!IsActive)
                    return false;

                EnsureSettingsCached();
                bool limitCast = overrideLimitSpellCastBySkill ?? cachedLimitSpellCastBySkill;
                bool limitBuy = overrideLimitSpellBuyBySkill ?? cachedLimitSpellBuyBySkill;
                return limitCast || limitBuy;
            }
        }

        /// <summary>Gets whether <c>MightyMagick</c>'s <c>SavingThrowModule.Enabled</c> is active.</summary>
        internal static bool IsSavingThrowActive
        {
            get
            {
                if (!IsActive)
                    return false;
                if (overrideSavingThrowEnabled.HasValue)
                    return overrideSavingThrowEnabled.Value;

                EnsureSettingsCached();
                return cachedSavingThrowEnabled;
            }
        }

        /// <summary>Gets <c>MightyMagick</c>'s <c>SavingThrowModule.Multiplier</c> value.</summary>
        internal static float SavingThrowMultiplier
        {
            get
            {
                if (!IsActive)
                    return MM_DEFAULT_MULTIPLIER;
                if (overrideSavingThrowMultiplier.HasValue)
                    return overrideSavingThrowMultiplier.Value;

                EnsureSettingsCached();
                return cachedSavingThrowMultiplier;
            }
        }

        /// <summary>Gets whether <c>MightyMagick</c>'s <c>SpellAbsorbModule.Enabled</c> is active.</summary>
        internal static bool IsSpellAbsorbActive
        {
            get
            {
                if (!IsActive)
                    return false;
                if (overrideSpellAbsorbEnabled.HasValue)
                    return overrideSpellAbsorbEnabled.Value;

                EnsureSettingsCached();
                return cachedSpellAbsorbEnabled;
            }
        }

        /// <summary>Gets whether <c>MightyMagick</c>'s <c>SpellAbsorbModule.CalculateWithResistances</c> is active.</summary>
        internal static bool IsAbsorbCalculateWithResistances
        {
            get
            {
                if (!IsSpellAbsorbActive)
                    return false;
                if (overrideAbsorbCalculateWithResistances.HasValue)
                    return overrideAbsorbCalculateWithResistances.Value;

                EnsureSettingsCached();
                return cachedAbsorbCalculateWithResistances;
            }
        }

        /// <summary>
        /// Returns <c>true</c> if <paramref name="skill"/> is one of the 6 vanilla Daggerfall magic schools
        /// checked by <c>MightyMagick</c>'s <c>SpellCostSkillChecker</c> and XP tally patches.
        /// </summary>
        internal static bool IsMagicSchoolSkill(DFCareer.Skills skill)
        {
            return skill == DFCareer.Skills.Destruction ||
                   skill == DFCareer.Skills.Restoration ||
                   skill == DFCareer.Skills.Illusion ||
                   skill == DFCareer.Skills.Alteration ||
                   skill == DFCareer.Skills.Thaumaturgy ||
                   skill == DFCareer.Skills.Mysticism;
        }

        // EquipmentPenalty calculation is isolated in MightyMagickEquipmentPenaltyBridge.cs.

        /// <summary>
        /// Integrates <see cref="CustomMaterialDefinition.SavingThrowModifiers"/> additively into <c>MightyMagick</c>'s
        /// <c>SavingThrowOverride</c> <c>TotalResistance</c> percentage while preserving Willpower
        /// differentials and <see cref="SavingThrowMultiplier"/>.
        /// </summary>
        internal static int BlendMaterialBonusIntoMightyMagickSavingThrow(
            int upstreamPct,
            int matSaveBonus,
            IEntityEffect sourceEffect,
            DaggerfallEntity target)
        {
            if (matSaveBonus == 0 || target == null)
                return upstreamPct;
            if (sourceEffect != null && !sourceEffect.Properties.SupportMagnitude)
                return upstreamPct;

            int casterWillpower = sourceEffect?.Caster?.Entity?.Stats != null
                ? sourceEffect.Caster.Entity.Stats.LiveWillpower
                : MM_WILLPOWER_BASELINE;
            int targetWillpower = target.Stats != null
                ? target.Stats.LiveWillpower
                : MM_WILLPOWER_BASELINE;
            int willpowerFactor = (int)MM_PERCENT_SCALE + (casterWillpower - MM_WILLPOWER_BASELINE) - (targetWillpower - MM_WILLPOWER_BASELINE);
            float multiplier = SavingThrowMultiplier;
            int bonusDelta = Mathf.RoundToInt((matSaveBonus * willpowerFactor) * multiplier / MM_PERCENT_SCALE);
            return Mathf.Max(0, upstreamPct - bonusDelta);
        }
        /// <summary>
        /// Configures deterministic <c>MightyMagick</c> module states for automated regression tests.
        /// </summary>
        /// <param name="installed">Simulated active state of <c>MightyMagick</c>, or <see langword="null"/> to use live detection.</param>
        /// <param name="equipmentPenalty">Simulated <c>SpellCostModule.EquipmentPenalty</c> flag.</param>
        /// <param name="spellCostMultiplier">Simulated <c>SpellCostModule.UseCostMultiplier</c> value.</param>
        /// <param name="limitSpellCastBySkill">Simulated <c>SpellCostModule.LimitSpellCastBySkill</c> flag.</param>
        /// <param name="limitSpellBuyBySkill">Simulated <c>SpellCostModule.LimitSpellBuyBySkill</c> flag.</param>
        /// <param name="savingThrowEnabled">Simulated <c>SavingThrowModule.Enabled</c> flag.</param>
        /// <param name="savingThrowMultiplier">Simulated <c>SavingThrowModule.Multiplier</c> value.</param>
        /// <param name="spellAbsorbEnabled">Simulated <c>SpellAbsorbModule.Enabled</c> flag.</param>
        /// <param name="absorbCalculateWithResistances">Simulated <c>SpellAbsorbModule.CalculateWithResistances</c> flag.</param>
        internal static void SetSelfTestOverrides(
            bool? installed,
            bool? equipmentPenalty = null,
            float? spellCostMultiplier = null,
            bool? limitSpellCastBySkill = null,
            bool? limitSpellBuyBySkill = null,
            bool? savingThrowEnabled = null,
            float? savingThrowMultiplier = null,
            bool? spellAbsorbEnabled = null,
            bool? absorbCalculateWithResistances = null)
        {
            overrideInstalled = installed;
            overrideEquipmentPenalty = equipmentPenalty;
            overrideSpellCostMultiplier = spellCostMultiplier;
            overrideLimitSpellCastBySkill = limitSpellCastBySkill;
            overrideLimitSpellBuyBySkill = limitSpellBuyBySkill;
            overrideSavingThrowEnabled = savingThrowEnabled;
            overrideSavingThrowMultiplier = savingThrowMultiplier;
            overrideSpellAbsorbEnabled = spellAbsorbEnabled;
            overrideAbsorbCalculateWithResistances = absorbCalculateWithResistances;
        }

        /// <summary>
        /// Clears all self-test overrides so normal runtime mod detection and cached settings resume.
        /// </summary>
        internal static void ClearSelfTestOverrides()
        {
            overrideInstalled = null;
            overrideEquipmentPenalty = null;
            overrideSpellCostMultiplier = null;
            overrideLimitSpellCastBySkill = null;
            overrideLimitSpellBuyBySkill = null;
            overrideSavingThrowEnabled = null;
            overrideSavingThrowMultiplier = null;
            overrideSpellAbsorbEnabled = null;
            overrideAbsorbCalculateWithResistances = null;
        }

        private static void EnsureDetected()
        {
            if (detectionAttempted)
                return;

            detectionAttempted = true;
            mightyMagickMod = ModCompatHelper.FindEnabledMod(
                ModCompatKeys.GUID_MIGHTY_MAGICK,
                ModCompatKeys.MOD_MIGHTY_MAGICK);

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"MightyMagickCompat.EnsureDetected: active={mightyMagickMod != null && mightyMagickMod.Enabled}.");
        }

        private static void EnsureSettingsCached()
        {
            if (settingsCached)
                return;

            settingsCached = true;
            EnsureDetected();
            if (mightyMagickMod == null || !mightyMagickMod.Enabled)
                return;

            if (!ModCompatHelper.TryGetSettings(mightyMagickMod, out ModSettings settings))
                return;

            cachedEquipmentPenalty = ModCompatHelper.TryGetBool(settings, ModCompatKeys.MM_SECTION_SPELL_COST_MODULE, ModCompatKeys.MM_KEY_EQUIPMENT_PENALTY, out bool eqPen) && eqPen;
            cachedSpellCostMultiplier = ModCompatHelper.TryGetFloat(settings, ModCompatKeys.MM_SECTION_SPELL_COST_MODULE, ModCompatKeys.MM_KEY_USE_COST_MULTIPLIER, out float costMult) ? costMult : MM_DEFAULT_MULTIPLIER;
            cachedLimitSpellCastBySkill = ModCompatHelper.TryGetBool(settings, ModCompatKeys.MM_SECTION_SPELL_COST_MODULE, ModCompatKeys.MM_KEY_LIMIT_SPELL_CAST_BY_SKILL, out bool limCast) && limCast;
            cachedLimitSpellBuyBySkill = ModCompatHelper.TryGetBool(settings, ModCompatKeys.MM_SECTION_SPELL_COST_MODULE, ModCompatKeys.MM_KEY_LIMIT_SPELL_BUY_BY_SKILL, out bool limBuy) && limBuy;
            cachedSavingThrowEnabled = ModCompatHelper.TryGetBool(settings, ModCompatKeys.MM_SECTION_SAVING_THROW_MODULE, ModCompatKeys.MM_KEY_ENABLE, out bool saveEn) && saveEn;
            cachedSavingThrowMultiplier = ModCompatHelper.TryGetFloat(settings, ModCompatKeys.MM_SECTION_SAVING_THROW_MODULE, ModCompatKeys.MM_KEY_MULTIPLIER, out float saveMult) ? saveMult : MM_DEFAULT_MULTIPLIER;
            cachedSpellAbsorbEnabled = ModCompatHelper.TryGetBool(settings, ModCompatKeys.MM_SECTION_SPELL_ABSORB_MODULE, ModCompatKeys.MM_KEY_ENABLE, out bool absEn) && absEn;
            cachedAbsorbCalculateWithResistances = ModCompatHelper.TryGetBool(settings, ModCompatKeys.MM_SECTION_SPELL_ABSORB_MODULE, ModCompatKeys.MM_KEY_CALCULATE_WITH_RESISTANCES, out bool absRes) && absRes;

            if (CustomSkillFrameworkMod.VerboseLogging)
            {
                CustomSkillFrameworkMod.LogTrace(
                    $"MightyMagickCompat.EnsureSettingsCached: equipPenalty={cachedEquipmentPenalty}, costMult={cachedSpellCostMultiplier:F2}, skillGate={(cachedLimitSpellCastBySkill || cachedLimitSpellBuyBySkill)}, savingThrow={cachedSavingThrowEnabled} ({cachedSavingThrowMultiplier:F2}x), spellAbsorb={cachedSpellAbsorbEnabled}.");
            }
        }
    }
}