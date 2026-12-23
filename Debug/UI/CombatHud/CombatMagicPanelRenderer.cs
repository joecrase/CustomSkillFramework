using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Renders the left-middle "Magic &amp; MightyMagick Telemetry" panel (<c>csf_combat_hud magic</c>),
    /// displaying active <c>MightyMagick</c> module flags, live equipment spell-cost modifiers per slot,
    /// and the most recent player-involved spell saving-throw / resistance blend.
    /// </summary>
    /// <seealso cref="CombatMagicTelemetryTracker"/>
    /// <seealso cref="CombatToHitHudOverlay"/>
    /// <seealso cref="MightyMagickEquipmentPenaltyBridge"/>
    internal static class CombatMagicPanelRenderer
    {
        private const int SLOT_BREAKDOWN_CAPACITY = 8;
        private const int PANEL_LINES_CAPACITY = 14;
        private const int MAX_VISIBLE_EQUIP_ROWS = 8;
        private const float PANEL_WIDTH_RATIO = 0.42f;
        private const float PANEL_MIN_WIDTH = 470f;
        private const float PANEL_MAX_WIDTH = 550f;
        private const float PANEL_HEADER_HEIGHT = 40f;
        private const float PANEL_ROW_HEIGHT = 20f;
        private const float PANEL_LEFT_MARGIN = 10f;
        private const float PANEL_VERTICAL_MARGIN = 12f;
        private const float BOX_HORIZONTAL_PAD = 6f;
        private const float BOX_VERTICAL_PAD = 4f;
        private const float MIN_SPELL_COST_FACTOR = 0.10f;
        private const float PERCENT_SCALE = 100f;
        private const float NEUTRAL_PENALTY_EPSILON = 0.05f;
        private const ulong FNV1A_OFFSET_BASIS = 14695981039346656037ul;
        private const ulong FNV1A_PRIME = 1099511628211ul;
        private const ulong FNV_SLOT_STRIDE = 31ul;

        private static readonly List<MightyMagickEquipmentPenaltyBridge.EquipmentSpellCostSlotEntry> slotBreakdownBuffer =
            new List<MightyMagickEquipmentPenaltyBridge.EquipmentSpellCostSlotEntry>(SLOT_BREAKDOWN_CAPACITY);

        private static readonly List<string> cachedMagicPanelLines = new List<string>(PANEL_LINES_CAPACITY);
        private static ulong lastEquipSignature;

        /// <summary>
        /// Draws the left-middle "Magic &amp; MightyMagick Telemetry" panel inside <c>OnGUI</c>,
        /// positioned symmetrically opposite <see cref="CombatFormulaPanelRenderer.DrawRightMiddleFormulaPanel"/>.
        /// </summary>
        /// <param name="player">Active player entity whose equipment and spell telemetry are displayed.</param>
        internal static void DrawLeftMiddleMagicPanel(PlayerEntity player)
        {
            if (player == null)
                return;

            CombatMagicTelemetryTracker.EvaluatePendingSpellChanceFailure();
            DaggerfallUnityItem[] equipTable = player.ItemEquipTable?.EquipTable;
            ulong currentEquipSig = ComputeEquipSignature(equipTable);
            if (CombatMagicTelemetryTracker.IsCacheDirty || currentEquipSig != lastEquipSignature)
            {
                lastEquipSignature = currentEquipSig;
                CombatMagicTelemetryTracker.IsCacheDirty = false;
                RebuildCachedMagicPanelLines(equipTable);
            }

            float panelWidth = Mathf.Clamp(Screen.width * PANEL_WIDTH_RATIO, PANEL_MIN_WIDTH, PANEL_MAX_WIDTH);
            float panelHeight = Mathf.Min(Screen.height - (PANEL_VERTICAL_MARGIN * 2f), PANEL_HEADER_HEIGHT + cachedMagicPanelLines.Count * PANEL_ROW_HEIGHT);
            float panelX = PANEL_LEFT_MARGIN;
            float panelY = Mathf.Max(PANEL_VERTICAL_MARGIN, (Screen.height - panelHeight) * 0.5f);

            GUI.Box(new Rect(panelX - BOX_HORIZONTAL_PAD, panelY - BOX_VERTICAL_PAD, panelWidth + (BOX_HORIZONTAL_PAD * 2f), panelHeight + (BOX_VERTICAL_PAD * 2f)), GUIContent.none);
            GUILayout.BeginArea(new Rect(panelX, panelY, panelWidth, panelHeight));
            GUILayout.Label("<b>Magic & MightyMagick Telemetry</b>", DebugGuiStyleCache.GetRichLabel(13, wordWrap: false));
            for (int i = 0; i < cachedMagicPanelLines.Count; i++)
            {
                GUILayout.Label(cachedMagicPanelLines[i], DebugGuiStyleCache.GetRichLabel(11, wordWrap: false));
            }
            GUILayout.EndArea();
        }

        private static ulong ComputeEquipSignature(DaggerfallUnityItem[] equipTable)
        {
            if (equipTable == null)
                return 0ul;

            ulong hash = FNV1A_OFFSET_BASIS;
            for (int i = 0; i < equipTable.Length; i++)
            {
                DaggerfallUnityItem item = equipTable[i];
                ulong uid = item != null ? item.UID : 0ul;
                hash ^= uid + ((ulong)i * FNV_SLOT_STRIDE);
                hash *= FNV1A_PRIME;
            }
            return hash;
        }

        private static void RebuildCachedMagicPanelLines(DaggerfallUnityItem[] equipTable)
        {
            cachedMagicPanelLines.Clear();
            AppendMightyMagickStatusLine();

            MightyMagickEquipmentPenaltyBridge.ComputeEquipmentPenaltyBreakdown(equipTable, slotBreakdownBuffer, out float netPenaltyPct);
            AppendEquipmentSpellCostLines(netPenaltyPct);
            AppendLastSpellSaveLines(CombatMagicTelemetryTracker.LastSpellSave);
        }

        private static void AppendMightyMagickStatusLine()
        {
            if (!MightyMagickCompat.IsActive)
            {
                cachedMagicPanelLines.Add("<b>MightyMagick:</b> <color=#AAAAAA>Inactive (Vanilla DFU Magic)</color>");
                return;
            }

            var badges = new List<string>(4);
            if (MightyMagickCompat.IsEquipmentPenaltyActive)
                badges.Add("<color=#88FF88>EquipPenalty</color>");
            if (MightyMagickCompat.IsSavingThrowActive)
                badges.Add($"<color=#88FF88>SavingThrow ({MightyMagickCompat.SavingThrowMultiplier:F2}x)</color>");
            if (MightyMagickCompat.IsSpellAbsorbActive)
                badges.Add("<color=#88FF88>SpellAbsorb</color>");
            if (MightyMagickCompat.IsSpellProgressionActive)
                badges.Add("<color=#88FF88>SkillGate</color>");

            string modulesText = badges.Count > 0 ? string.Join(" | ", badges) : "<color=#CCCCCC>No Overhaul Modules Active</color>";
            cachedMagicPanelLines.Add($"<b>MightyMagick:</b> {modulesText}");
        }

        private static void AppendEquipmentSpellCostLines(float netPenaltyPct)
        {
            bool bridgeActive = MightyMagickCompat.IsEquipmentPenaltyActive;
            float effectiveFactor = Mathf.Max(MIN_SPELL_COST_FACTOR, 1f + (netPenaltyPct / PERCENT_SCALE));
            string stateBadge = bridgeActive
                ? "<color=#88FF88>[Active]</color>"
                : "<color=#AAAAAA>[EquipPenalty Off]</color>";
            string netColor = netPenaltyPct > NEUTRAL_PENALTY_EPSILON
                ? "#FF9977"
                : (netPenaltyPct < -NEUTRAL_PENALTY_EPSILON ? "#88FF88" : "#CCCCCC");

            cachedMagicPanelLines.Add(
                $"<b>Equipment Spell Cost {stateBadge}:</b> <color={netColor}><b>{netPenaltyPct:+0.0;-0.0;0.0}% ({effectiveFactor:F2}x)</b></color>");

            int visibleSlotRows = Mathf.Min(slotBreakdownBuffer.Count, MAX_VISIBLE_EQUIP_ROWS);
            if (visibleSlotRows == 0)
            {
                cachedMagicPanelLines.Add("  <color=#AAAAAA>No equipped armor, shield, weapon, or staff modifiers</color>");
                return;
            }

            for (int i = 0; i < visibleSlotRows; i++)
            {
                var entry = slotBreakdownBuffer[i];
                string matTag = entry.IsCustomMaterial ? " <color=#77CCFF>[Custom]</color>" : string.Empty;
                string valColor = entry.PenaltyPercent > NEUTRAL_PENALTY_EPSILON ? "#FFAA88" : "#88FF88";
                cachedMagicPanelLines.Add(
                    $"  • <color=#B8DBFF>{entry.Slot}:</color> {entry.ItemName}{matTag} => <color={valColor}>{entry.PenaltyPercent:+0.0;-0.0;0.0}%</color>");
            }
        }

        private static void AppendLastSpellSaveLines(LastSpellSaveSnapshot lastSpellSave)
        {
            if (!lastSpellSave.HasSnapshot)
            {
                cachedMagicPanelLines.Add("<b>Last Player Spell Save:</b> <color=#AAAAAA>None recorded yet</color>");
                return;
            }

            string dirTag = lastSpellSave.IsPlayerCaster ? "<color=#77CCFF>[You -> Enemy]</color>" : "<color=#FFAA77>[Enemy -> You]</color>";
            cachedMagicPanelLines.Add(
                $"<b>Last Spell Save #{lastSpellSave.SequenceNumber} {dirTag}:</b> {lastSpellSave.EffectKey} ({lastSpellSave.Element}) on {lastSpellSave.TargetName}");

            if (lastSpellSave.IsSpellChanceFailed)
            {
                cachedMagicPanelLines.Add(
                    "  Save%: <color=#FF9977><b>N/A (Spell failed to cast)</b></color> <color=#AAAAAA>[No Saving Throw Rolled]</color>");
                return;
            }

            if (lastSpellSave.IsAlreadyActiveMerge)
            {
                cachedMagicPanelLines.Add(
                    "  Save%: <color=#FFD27F><b>N/A (Already Active / Merged)</b></color> <color=#AAAAAA>[No Saving Throw Rolled]</color>");
                return;
            }

            string badgeColor = lastSpellSave.HandledByMightyMagickFormula
                ? "#88FF88"
                : (lastSpellSave.HandlerLabel != null && lastSpellSave.HandlerLabel.StartsWith("CSF") ? "#77CCFF" : "#FFD27F");
            string srcBadge = $"<color={badgeColor}>[{lastSpellSave.HandlerLabel}]</color>";
            string rollSegment = lastSpellSave.HasClassicRoll
                ? $" | Roll: <b>{lastSpellSave.ClassicRoll}</b> vs {lastSpellSave.ClassicSaveThreshold}"
                : string.Empty;
            string dmgSegment = lastSpellSave.IsDamageSpell
                ? $" | Dmg: ~{lastSpellSave.BaseDamageEst} -> <color=#FF9977><b>{lastSpellSave.FinalDamageEst}</b></color>"
                : string.Empty;
            cachedMagicPanelLines.Add(
            $"  Save%: {lastSpellSave.UpstreamPercent}% -> {lastSpellSave.FinalPercent}% {srcBadge}{rollSegment}{dmgSegment} | MatSave: {lastSpellSave.MaterialSaveBonus:+#;-#;0} | ElemDR: {lastSpellSave.FlatElementalDr:+#;-#;0} | Mult: {lastSpellSave.ElementalMultiplier:F2}x");
        }
    }
}