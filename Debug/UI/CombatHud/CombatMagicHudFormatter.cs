using System.Collections.Generic;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Formats itemized saving-throw factor stacks, roll outcomes, and elemental mitigation
    /// breakdowns for <see cref="CombatMagicPanelRenderer"/> (excluding durability wear).
    /// </summary>
    /// <seealso cref="CombatMagicPanelRenderer"/>
    /// <seealso cref="CombatMagicTelemetryTracker"/>
    internal static class CombatMagicHudFormatter
    {
        private const int PARTIAL_SAVE_MARGIN = 20;
        private const float FULL_PERCENT_F = 100f;

        /// <summary>
        /// Appends formatted lines describing <paramref name="snap"/> to <paramref name="lines"/>.
        /// </summary>
        internal static void AppendSpellSaveBreakdownLines(List<string> lines, LastSpellSaveSnapshot snap)
        {
            if (lines == null)
                return;

            if (!snap.HasSnapshot)
            {
                lines.Add("<b>Last Player Spell Save:</b> <color=#AAAAAA>None recorded yet</color>");
                return;
            }

            string dirTag = snap.IsPlayerCaster ? "<color=#77CCFF>[You -> Enemy]</color>" : "<color=#FFAA77>[Enemy -> You]</color>";
            string kindTag = ResolveScalingKindLabel(snap);
            string badgeColor = ResolveHandlerBadgeColor(snap);
            string handlerName = !string.IsNullOrEmpty(snap.HandlerLabel) ? snap.HandlerLabel : ModCompatKeys.LABEL_VANILLA_DFU;
            lines.Add(
                $"<b>Last Spell Save #{snap.SequenceNumber} {dirTag}:</b> {snap.EffectKey} ({snap.Element} | {kindTag}) <color={badgeColor}>[{handlerName}]</color>");

            if (snap.IsSpellChanceFailed)
            {
                lines.Add("  Save%: <color=#FF9977><b>N/A (Spell failed to cast)</b></color> <color=#AAAAAA>[No Saving Throw Rolled]</color>");
                return;
            }

            if (snap.IsAlreadyActiveMerge)
            {
                lines.Add("  Save%: <color=#FFD27F><b>N/A (Already Active / Merged)</b></color> <color=#AAAAAA>[No Saving Throw Rolled]</color>");
                return;
            }

            if (snap.BoWBreakdown.HasBoWBreakdown)
                AppendBoWFactorLines(lines, snap);
            else
                lines.Add(BuildSaveFactorLine(snap));

            lines.Add(BuildSaveOutcomeAndMitigationLine(snap));
        }

        /// <summary>
        /// Builds the second HUD line detailing every factor that contributed to the saving-throw
        /// threshold or <c>MightyMagick</c> Willpower resistance percentage.
        /// </summary>
        internal static string BuildSaveFactorLine(LastSpellSaveSnapshot snap)
        {
            if (snap.HandledByMightyMagickFormula && snap.HasHybridBoWBreakdown)
                return BuildHybridFactorLine(snap);

            if (snap.HandledByMightyMagickFormula)
            {
                int wilFactor = 100 + snap.CasterWillpower - snap.TargetWillpower;
                string multTag = !Mathf.Approximately(snap.MightyMagickMultiplier, 1.0f)
                    ? $" (x{snap.MightyMagickMultiplier:F2})"
                    : string.Empty;
                string wilText = $"Willpower [MM]: 100 + {snap.CasterWillpower} (Caster) - {snap.TargetWillpower} (Target) = {wilFactor}%{multTag}";

                int matDelta = snap.PostMatSavePercent - snap.UpstreamPercent;
                string resText = snap.MaterialSaveBonus != 0
                    ? $"Resistance: MatSave {snap.MaterialSaveBonus:+#;-#;0} ({matDelta:+#;-#;0}%)"
                    : "Resistance: None";

                string saveStage = snap.PostMatSavePercent != snap.UpstreamPercent
                    ? $"Save%: {snap.UpstreamPercent}% -> <b>{snap.PostMatSavePercent}%</b>"
                    : $"Save%: <b>{snap.PostMatSavePercent}%</b>";
                return $"  {wilText} | {resText} => {saveStage}";
            }

            SpellSaveBreakdown bd = snap.ClassicBreakdown;
            if (!bd.HasClassicBreakdown)
            {
                string resFallback = snap.MaterialSaveBonus != 0 ? $"MatSave {snap.MaterialSaveBonus:+#;-#;0}" : "None";
                return $"  Resistance: {resFallback} | Upstream: {snap.UpstreamPercent}% => Save%: <b>{snap.PostMatSavePercent}%</b>";
            }

            if (bd.ImmunityReason == SpellImmunityReason.NativeResistFlag)
                return $"  Resistance: Native Resist Flag ({bd.NativeResistChance}%) => <color=#88FF88><b>Auto-Immune (0%)</b></color>";

            var resParts = new List<string>(6);
            if (bd.RacialMod != 0) resParts.Add($"Race {bd.RacialMod:+#;-#;0}");
            if (bd.CareerToleranceMod != 0) resParts.Add($"Career {bd.CareerToleranceMod:+#;-#;0}");
            if (bd.BiographyMod != 0) resParts.Add($"Bio {bd.BiographyMod:+#;-#;0}");
            if (bd.BaseResistanceMod != 0) resParts.Add($"BaseRes {bd.BaseResistanceMod:+#;-#;0}");
            if (bd.MagicResistMod != 0) resParts.Add($"MagicRes {bd.MagicResistMod:+#;-#;0}");
            if (snap.MaterialSaveBonus != 0) resParts.Add($"MatSave {snap.MaterialSaveBonus:+#;-#;0}");

            string resistanceSummary = resParts.Count > 0 ? string.Join(" | ", resParts) : "None";
            if (bd.ImmunityReason == SpellImmunityReason.RacialImmunity)
                return $"  Resistance: {resistanceSummary} | Racial Immunity => <color=#88FF88><b>Auto-Immune (0%)</b></color>";
            if (bd.ImmunityReason == SpellImmunityReason.ThresholdCap)
                return $"  Resistance: Base {bd.BaseThreshold} | {resistanceSummary} => Raw {bd.UnclampedThreshold}% >= 100 (<color=#88FF88><b>Auto-Immune 0%</b></color>)";

            string clampNote = bd.UnclampedThreshold != bd.ClampedThreshold ? $" (raw {bd.UnclampedThreshold}%)" : string.Empty;
            return $"  Resistance: {resistanceSummary} | Base {bd.BaseThreshold} => Save Threshold: <b>{bd.ClampedThreshold}%</b>{clampNote}";
        }

        /// <summary>
        /// Builds the third HUD line detailing the <c>d100</c> roll outcome, poison duration scaling,
        /// and post-save elemental damage mitigation (excluding durability wear).
        /// </summary>
        internal static string BuildSaveOutcomeAndMitigationLine(LastSpellSaveSnapshot snap)
        {
            string outcomeText;
            if (snap.HasClassicRoll)
            {
                string rollVerdict = ResolveClassicRollVerdict(snap.ClassicRoll, snap.ClassicSaveThreshold);
                outcomeText = $"Roll <b>{snap.ClassicRoll}</b> vs {snap.ClassicSaveThreshold} ({rollVerdict}) => <b>{snap.PostMatSavePercent}%</b>";
            }
            else if (snap.BoWBreakdown.HasBoWBreakdown && snap.BoWBreakdown.ImmunityReason == SpellImmunityReason.None)
            {
                string handlerName = !string.IsNullOrEmpty(snap.HandlerLabel) ? snap.HandlerLabel : ModCompatKeys.LABEL_BOW;
                string verdict = ResolvePercentOutcomeVerdict(snap.PostMatSavePercent);
                string rollInfo = ResolveBoWRollReconstructionText(snap.PostMatSavePercent, snap.BoWBreakdown.ClampedThreshold);
                outcomeText = $"{verdict} [{handlerName}] ({rollInfo}) => <b>{snap.PostMatSavePercent}%</b>";
            }
            else if (snap.ClassicBreakdown.HasClassicBreakdown && snap.ClassicBreakdown.ImmunityReason == SpellImmunityReason.None && !snap.HandledByMightyMagickFormula)
            {
                string handlerName = !string.IsNullOrEmpty(snap.HandlerLabel) ? snap.HandlerLabel : ModCompatKeys.LABEL_UPSTREAM_MOD;
                string verdict = ResolvePercentOutcomeVerdict(snap.PostMatSavePercent);
                outcomeText = $"{verdict} [{handlerName}] => <b>{snap.PostMatSavePercent}%</b>";
            }

            else
            {
                outcomeText = snap.PostMatSavePercent != snap.FinalPercent
                    ? $"Save%: {snap.PostMatSavePercent}% -> <b>{snap.FinalPercent}%</b>"
                    : $"Save%: <b>{snap.FinalPercent}%</b>";
            }

            if (!Mathf.Approximately(snap.PoisonDurationMultiplier, 1.0f))
                outcomeText += $" | PoisonDur x{snap.PoisonDurationMultiplier:F2} => <b>{snap.FinalPercent}%</b>";

            if (!snap.IsDamageSpell)
            {
                string unitLabel = snap.SupportsMagnitude ? "magnitude" : "duration";
                return $"  Result: {outcomeText} ({unitLabel})";
            }

            int afterSaveDmg = Mathf.Max(0, Mathf.RoundToInt(snap.BaseDamageEst * (snap.PostMatSavePercent / FULL_PERCENT_F)));
            return $"  Result: {outcomeText} | Dmg: ~{snap.BaseDamageEst} x {snap.PostMatSavePercent}% = {afterSaveDmg} | ElemDR {snap.FlatElementalDr:+#;-#;0} | Mult x{snap.ElementalMultiplier:F2} => <color=#FF9977><b>{snap.FinalDamageEst}</b></color> ({snap.FinalPercent}%)";
        }

        private static string ResolveScalingKindLabel(LastSpellSaveSnapshot snap)
        {
            if (snap.IsDamageSpell)
                return "Damage";
            return snap.SupportsMagnitude ? "Magnitude" : "Non-Magnitude";
        }

        private static string ResolveHandlerBadgeColor(LastSpellSaveSnapshot snap)
        {
            if (snap.HandledByMightyMagickFormula)
                return "#88FF88";
            if (snap.HandlerLabel != null && snap.HandlerLabel.StartsWith("CSF"))
                return "#77CCFF";
            return "#FFD27F";
        }

        private static string ResolveClassicRollVerdict(int roll, int threshold)
        {
            if (roll > threshold)
                return "<color=#FF9977>Failed Save</color>";
            if (threshold - PARTIAL_SAVE_MARGIN <= roll)
                return "<color=#FFD27F>Partial Save</color>";
            return "<color=#88FF88>Resisted</color>";
        }

        private static string BuildHybridFactorLine(LastSpellSaveSnapshot snap)
        {
            string targetStatLabel = snap.UsesTargetEndurance ? "Target End" : "Target Wil";
            string luckPart = snap.LuckDifferential != 0 ? $" {snap.LuckDifferential:+#;-#;0} (Luck)" : string.Empty;
            int statFactor = 100 + snap.CasterWillpower - snap.TargetDefenseStatValue + snap.LuckDifferential;
            string multTag = !Mathf.Approximately(snap.MightyMagickMultiplier, 1.0f)
                ? $" (x{snap.MightyMagickMultiplier:F2})"
                : string.Empty;
            string statText = $"Stat [Hybrid]: 100 + {snap.CasterWillpower} (Caster) - {snap.TargetDefenseStatValue} ({targetStatLabel}){luckPart} = {statFactor}%{multTag}";

            var resParts = new List<string>(3);
            if (snap.HybridBaseResistance != 0)
                resParts.Add($"Base {snap.HybridBaseResistance:+#;-#;0}%");
            if (snap.EnemyTraitResistance != 0)
            {
                string traitLabel = snap.EnemyTraitResistance < 0 ? "Bonus" : "Phobia";
                resParts.Add($"{traitLabel} {snap.EnemyTraitResistance:+#;-#;0}%");
            }
            if (snap.MaterialSaveBonus != 0)
                resParts.Add($"MatSave {snap.MaterialSaveBonus:+#;-#;0}%");

            int totalResist = snap.HybridBaseResistance + snap.EnemyTraitResistance + snap.MaterialSaveBonus;
            int takenFactorPct = Mathf.Max(0, 100 - totalResist);
            string resText = resParts.Count > 0
                ? $"Resistance: {string.Join(" | ", resParts)} (x{takenFactorPct}%)"
                : "Resistance: None";

            string saveStage = snap.PostMatSavePercent != snap.UpstreamPercent
                ? $"Save%: {snap.UpstreamPercent}% -> <b>{snap.PostMatSavePercent}%</b>"
                : $"Save%: <b>{snap.PostMatSavePercent}%</b>";
            return $"  {statText} | {resText} => {saveStage}";
        }

        private static void AppendBoWFactorLines(List<string> lines, LastSpellSaveSnapshot snap)
        {
            BoWSaveBreakdown bd = snap.BoWBreakdown;
            if (bd.ImmunityReason == SpellImmunityReason.NativeResistFlag)
            {
                lines.Add($"  Resistance: Native Resist Flag ({bd.NativeResistChance}%) => <color=#88FF88><b>Auto-Immune (0%)</b></color>");
                return;
            }

            string statLabel = bd.UsesTargetEndurance ? "TargetEnd" : "TargetWil";
            string opposedLabel = bd.UsesTargetEndurance ? "End vs Wil" : "Wil vs Wil";
            string selfModText = bd.TargetStatSelfMod.ToString("+#;-#;+0");
            string opposedText = bd.OpposedStatMod.ToString("+#;-#;+0");
            string luckText = bd.LuckDifferential.ToString("+#;-#;+0");
            int totalStatMod = bd.TargetStatSelfMod + bd.OpposedStatMod + bd.LuckDifferential;
            string totalStatText = totalStatMod.ToString("+#;-#;+0");

            lines.Add(
                $"  Stat [BoW]: {statLabel} {bd.TargetStatValue} ({selfModText}) | Opposed {opposedLabel} ({bd.TargetStatValue} - {bd.CasterWillpower})/2 ({opposedText}) | Luck ({bd.TargetLuck} - {bd.CasterLuck})/10 ({luckText}) => Stat {totalStatText}");

            var resParts = new List<string>(6);
            if (bd.RacialMod != 0) resParts.Add($"Race {bd.RacialMod:+#;-#;0}");
            if (bd.CareerToleranceMod != 0) resParts.Add($"Career {bd.CareerToleranceMod:+#;-#;0}");
            if (bd.BiographyMod != 0) resParts.Add($"Bio {bd.BiographyMod:+#;-#;0}");
            if (bd.BaseResistanceMod != 0) resParts.Add($"BaseRes {bd.BaseResistanceMod:+#;-#;0}");
            if (bd.EnemyTraitMod != 0)
            {
                string traitLabel = bd.EnemyTraitMod < 0 ? "Bonus" : "Phobia";
                resParts.Add($"{traitLabel} {bd.EnemyTraitMod:+#;-#;0}");
            }
            if (snap.MaterialSaveBonus != 0) resParts.Add($"MatSave {snap.MaterialSaveBonus:+#;-#;0}");

            string resText = resParts.Count > 0 ? $"Resistance: {string.Join(" | ", resParts)}" : "Resistance: None";
            if (bd.ImmunityReason == SpellImmunityReason.RacialImmunity)
            {
                lines.Add($"  {resText} | Racial Immunity => <color=#88FF88><b>Auto-Immune (0%)</b></color>");
                return;
            }
            if (bd.ImmunityReason == SpellImmunityReason.ThresholdCap)
            {
                lines.Add($"  {resText} | Base {bd.BaseThreshold} + Stat {totalStatText} => Raw {bd.UnclampedThreshold}% >= 100 (<color=#88FF88><b>Auto-Immune 0%</b></color>)");
                return;
            }

            string clampNote = bd.UnclampedThreshold != bd.ClampedThreshold ? $" (raw {bd.UnclampedThreshold}%)" : string.Empty;
            lines.Add($"  {resText} | Base {bd.BaseThreshold} + Stat {totalStatText} => Save Threshold: <b>{bd.ClampedThreshold}%</b>{clampNote}");
        }

        private static string ResolveBoWRollReconstructionText(int effectPercent, int threshold)
        {
            if (effectPercent <= 0)
            {
                int maxFullSaveRoll = Mathf.Max(1, threshold - 50);
                return $"Roll <= {maxFullSaveRoll} vs {threshold}";
            }
            if (effectPercent < 100)
            {
                int impliedRoll = threshold - ((100 - effectPercent) / 2);
                return $"Roll ~<b>{impliedRoll}</b> vs {threshold}";
            }
            return $"Roll > {threshold} vs {threshold}";
        }

        private static string ResolvePercentOutcomeVerdict(int effectPercent)
        {
            if (effectPercent <= 0)
                return "<color=#88FF88>Resisted</color>";
            if (effectPercent < 100)
                return "<color=#FFD27F>Partial Save</color>";
            return "<color=#FF9977>Failed Save</color>";
        }
    }
}

