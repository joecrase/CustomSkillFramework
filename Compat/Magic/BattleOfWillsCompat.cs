using System;
using System.Reflection;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    /// <summary>
    /// Compatibility bridge for <c>SphincterVision Battle of Wills</c> (<c>GUID: ae98230f-7085-4f1d-b5cb-86738830d16b</c>).
    /// Captures <c>BoW</c>'s <c>svSavingThrow</c> method directly, guards null casters, injects custom
    /// material <see cref="CustomMaterialDefinition.SavingThrowModifiers"/>, and routes Hybrid mode
    /// evaluations through <see cref="BattleOfWillsHybridEvaluator"/>.
    /// </summary>
    /// <seealso cref="BattleOfWillsHybridEvaluator"/>
    /// <seealso cref="CustomMaterialMagicHooks"/>
    /// <seealso cref="MightyMagickCompat"/>
    internal static class BattleOfWillsCompat
    {
        private const int FULL_SPELL_EFFECT_PERCENT = 100;

        private static bool detectionAttempted;
        private static Mod battleOfWillsMod;
        private static Func<DFCareer.Elements, DFCareer.EffectFlags, DaggerfallEntity, DaggerfallEntity, int, int> cachedSvSavingThrowDelegate;

        // Deterministic overrides for automated regression tests (Suite 09 Section 9N)
        private static bool? overrideInstalled;
        private static bool? overrideHybridEnabled;
        private static Func<DFCareer.Elements, DFCareer.EffectFlags, DaggerfallEntity, DaggerfallEntity, int, int> overrideSvSavingThrowDelegate;

        /// <summary>Gets whether <c>SphincterVision Battle of Wills</c> is active (or overridden in tests).</summary>
        internal static bool IsActive
        {
            get
            {
                if (overrideInstalled.HasValue)
                    return overrideInstalled.Value;

                EnsureDetected();
                return battleOfWillsMod != null && battleOfWillsMod.Enabled;
            }
        }

        /// <summary>
        /// Gets whether Hybrid mode (<c>BoW + MightyMagick</c>) is currently active.
        /// </summary>
        internal static bool IsHybridModeActive
        {
            get
            {
                if (!IsActive || !MightyMagickCompat.IsSavingThrowActive)
                    return false;

                return overrideHybridEnabled ?? CustomSkillFrameworkMod.EnableBoWMightyMagickHybrid;
            }
        }

        /// <summary>
        /// Evaluates <c>SavingThrowSpellEffect</c> through <c>BoW</c>'s direct pipeline (standalone <c>BoW</c>
        /// or <c>BoW + MightyMagick</c> Hybrid mode) when <c>BoW</c> is active.
        /// </summary>
        internal static bool TryEvaluateSavingThrowSpellEffect(
            IEntityEffect sourceEffect,
            DaggerfallEntity target,
            DFCareer.Elements elementType,
            DFCareer.EffectFlags effectFlags,
            int matSaveBonus,
            out int resultPercent,
            out int upstreamRecordedPct,
            out bool handledByHybridMagnitude,
            out string handlerLabel)
        {
            resultPercent = FULL_SPELL_EFFECT_PERCENT;
            upstreamRecordedPct = FULL_SPELL_EFFECT_PERCENT;
            handledByHybridMagnitude = false;
            handlerLabel = null;

            if (!IsActive || sourceEffect == null || target == null)
                return false;

            // 1. Hybrid Mode (BoW + MightyMagick SavingThrowModule both enabled + Hybrid toggle on)
            if (IsHybridModeActive)
            {
                if (sourceEffect.Properties.SupportMagnitude)
                {
                    resultPercent = BattleOfWillsHybridEvaluator.EvaluateHybridMagnitudeSpell(
                        sourceEffect, target, elementType, effectFlags, matSaveBonus, out upstreamRecordedPct);
                    handledByHybridMagnitude = true;
                    handlerLabel = matSaveBonus != 0
                        ? $"CSF + {ModCompatKeys.LABEL_HYBRID_BOW_MM}"
                        : ModCompatKeys.LABEL_HYBRID_BOW_MM;
                    return true;
                }

                // Non-magnitude spells in Hybrid mode divert to BoW's svSavingThrow pipeline
                resultPercent = EvaluateStandaloneBoWSavingThrow(
                    sourceEffect, target, elementType, effectFlags, matSaveBonus, out upstreamRecordedPct);
                handlerLabel = matSaveBonus != 0
                    ? $"CSF + {ModCompatKeys.LABEL_HYBRID_BOW_MM}"
                    : ModCompatKeys.LABEL_HYBRID_BOW_MM;
                return true;
            }

            // 2. Standalone BoW (MM absent, MM SavingThrowModule disabled, or Hybrid toggle off with BoW active)
            if (!MightyMagickCompat.IsSavingThrowActive)
            {
                resultPercent = EvaluateStandaloneBoWSavingThrow(
                    sourceEffect, target, elementType, effectFlags, matSaveBonus, out upstreamRecordedPct);
                handlerLabel = matSaveBonus != 0
                    ? $"CSF + {ModCompatKeys.LABEL_BOW}"
                    : ModCompatKeys.LABEL_BOW;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Evaluates <c>BoW</c>'s <c>svSavingThrow</c> with null-caster safety and CSF material save bonus.
        /// </summary>
        internal static int EvaluateStandaloneBoWSavingThrow(
            IEntityEffect sourceEffect,
            DaggerfallEntity target,
            DFCareer.Elements elementType,
            DFCareer.EffectFlags effectFlags,
            int matSaveBonus,
            out int upstreamRecordedPct)
        {
            int baseMod = FormulaHelper.GetResistanceModifier(effectFlags, target);
            DaggerfallEntity casterEntity = sourceEffect?.Caster?.Entity ?? sourceEffect?.ParentBundle?.caster?.Entity;
            var svDelegate = ResolveSvSavingThrowDelegate();

            if (svDelegate != null)
            {
                // Pass baseMod + matSaveBonus directly into BoW's svSavingThrow threshold;
                // BoW fires VCEH OnSavingThrow internally so CSF will not double-fire it.
                int pct = svDelegate(elementType, effectFlags, target, casterEntity, baseMod + matSaveBonus);
                BoWSaveBreakdown bowBreakdown = BattleOfWillsHybridEvaluator.BuildStandaloneBoWBreakdown(
                    elementType, effectFlags, target, casterEntity, baseMod, matSaveBonus, pct);
                CombatMagicTelemetryTracker.RecordBoWSavingThrowBreakdown(target, bowBreakdown);
                upstreamRecordedPct = pct;
                return pct;
            }

            int fallbackPct = VanillaSavingThrowEvaluator.EvaluateVanillaSavingThrow(
                elementType, effectFlags, target, baseMod, matSaveBonus);
            upstreamRecordedPct = fallbackPct;
            return fallbackPct;
        }

        /// <summary>Configures deterministic <c>BoW</c> states for automated regression tests.</summary>
        internal static void SetSelfTestOverrides(
            bool? installed,
            bool? hybridEnabled = null,
            Func<DFCareer.Elements, DFCareer.EffectFlags, DaggerfallEntity, DaggerfallEntity, int, int> svDelegate = null)
        {
            overrideInstalled = installed;
            overrideHybridEnabled = hybridEnabled;
            overrideSvSavingThrowDelegate = svDelegate;
        }

        /// <summary>Clears all self-test overrides so normal runtime detection resumes.</summary>
        internal static void ClearSelfTestOverrides()
        {
            overrideInstalled = null;
            overrideHybridEnabled = null;
            overrideSvSavingThrowDelegate = null;
        }

        private static Func<DFCareer.Elements, DFCareer.EffectFlags, DaggerfallEntity, DaggerfallEntity, int, int> ResolveSvSavingThrowDelegate()
        {
            if (overrideSvSavingThrowDelegate != null)
                return overrideSvSavingThrowDelegate;

            if (cachedSvSavingThrowDelegate != null)
                return cachedSvSavingThrowDelegate;

            Type bowType = ModCompatHelper.FindLoadedType(ModCompatKeys.BOW_TYPE_SAVING_THROWS);
            MethodInfo svMethod = bowType?.GetMethod(
                ModCompatKeys.BOW_METHOD_SV_SAVING_THROW,
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (svMethod != null)
            {
                cachedSvSavingThrowDelegate = Delegate.CreateDelegate(
                    typeof(Func<DFCareer.Elements, DFCareer.EffectFlags, DaggerfallEntity, DaggerfallEntity, int, int>),
                    svMethod) as Func<DFCareer.Elements, DFCareer.EffectFlags, DaggerfallEntity, DaggerfallEntity, int, int>;
            }

            return cachedSvSavingThrowDelegate;
        }

        private static void EnsureDetected()
        {
            if (detectionAttempted)
                return;

            detectionAttempted = true;
            battleOfWillsMod = ModCompatHelper.FindEnabledMod(
                ModCompatKeys.GUID_BATTLE_OF_WILLS,
                ModCompatKeys.MOD_BATTLE_OF_WILLS);
        }
    }
}
