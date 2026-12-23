using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;

namespace CustomSkillFramework
{
    /// <summary>
    /// Stores the most recent player-involved spell saving-throw evaluation for display in
    /// <see cref="CombatMagicPanelRenderer"/>.
    /// </summary>
    internal struct LastSpellSaveSnapshot
    {
        public bool HasSnapshot;
        public int SequenceNumber;
        public bool IsPlayerCaster;
        public bool IsAlreadyActiveMerge;
        public bool IsSpellChanceFailed;
        public string CasterName;
        public string TargetName;
        public string EffectKey;
        public DFCareer.Elements Element;
        public int UpstreamPercent;
        public int FinalPercent;
        public int MaterialSaveBonus;
        public int FlatElementalDr;
        public float ElementalMultiplier;
        public bool IsDamageSpell;
        public int BaseDamageEst;
        public int FinalDamageEst;
        public bool HandledByMightyMagickFormula;
        public string HandlerLabel;
        public bool HasClassicRoll;
        public int ClassicRoll;
        public int ClassicSaveThreshold;
    }

    /// <summary>
    /// Renders the left-middle "Magic &amp; MightyMagick Telemetry" panel (<c>csf_combat_hud magic</c>),
    /// displaying active <c>MightyMagick</c> module flags, live equipment spell-cost modifiers per slot,
    /// and the most recent player-involved spell saving-throw / resistance blend.
    /// </summary>
    /// <seealso cref="CombatToHitHudOverlay"/>
    /// <seealso cref="MightyMagickEquipmentPenaltyBridge"/>
    internal static class CombatMagicPanelRenderer
    {
        private static readonly List<MightyMagickEquipmentPenaltyBridge.EquipmentSpellCostSlotEntry> slotBreakdownBuffer =
            new List<MightyMagickEquipmentPenaltyBridge.EquipmentSpellCostSlotEntry>(8);

        private static readonly List<string> cachedMagicPanelLines = new List<string>(14);
        private static ulong lastEquipSignature;
        private static bool hasBuiltCache;
        private static int spellSaveSequenceCounter;
        private static LastSpellSaveSnapshot lastSpellSave;
        private static EntityEffectManager hookedPlayerEffectManager;
        private static bool missileCompleteListenerAttached;
        private static EntityEffectBundle pendingCastSpell;
        private static int seqAtCast;
        private static int frameAtCast;
        private static bool pendingMissileImpactCheck;
        private static int seqAtMissileImpact;
        private static DaggerfallEntity pendingClassicRollTarget;
        private static int pendingClassicRoll;
        private static int pendingClassicThreshold;
        private static string pendingSavingThrowHandler;

        internal static string LastConsumedHandlerLabel { get; private set; }

        /// <summary>Records which layer evaluated <c>FormulaHelper.SavingThrow</c>.</summary>
        internal static void RecordSavingThrowHandler(string handlerLabel)
        {
            pendingSavingThrowHandler = handlerLabel;
        }

        /// <summary>Consumes the pending <c>SavingThrow</c> handler label if one was recorded.</summary>
        internal static string ConsumePendingSavingThrowHandler()
        {
            LastConsumedHandlerLabel = pendingSavingThrowHandler;
            pendingSavingThrowHandler = null;
            return LastConsumedHandlerLabel;
        }

        /// <summary>
        /// Captures the <c>d100</c> roll and saving-throw threshold from CSF's vanilla saving-throw
        /// evaluation so non-magnitude effects (such as <c>Paralyze</c> or <c>Silence</c>) display
        /// their exact <c>Roll vs Save</c> outcome in the Magic HUD.
        /// </summary>
        internal static void RecordClassicSavingThrowRoll(DaggerfallEntity target, int roll, int threshold)
        {
            pendingClassicRollTarget = target;
            pendingClassicRoll = roll;
            pendingClassicThreshold = threshold;
        }

        /// <summary>
        /// Records a player-involved <c>SavingThrowSpellEffect</c> evaluation (either cast by the
        /// player or targeting the player) for the left-middle Magic HUD panel.
        /// </summary>
        internal static void RecordPlayerInvolvedSpellSave(
            IEntityEffect sourceEffect,
            DaggerfallEntity target,
            DFCareer.Elements element,
            int upstreamPct,
            int finalPct,
            int matSaveBonus,
            int flatElemDr,
            float elemMult,
            bool isDamageSpell = false,
            int baseDamageEst = 0,
            int finalDamageEst = 0,
            bool handledByMightyMagickFormula = false,
            string handlerLabel = "Vanilla (DFU)")
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null || target == null)
                return;

            DaggerfallEntity casterEntity = sourceEffect?.Caster?.Entity ?? sourceEffect?.ParentBundle?.caster?.Entity;
            bool isPlayerTarget = target == player;
            bool isPlayerCaster = casterEntity == player;
            if (!isPlayerTarget && !isPlayerCaster)
                return;

            string casterName = isPlayerCaster ? "You" : (casterEntity?.Name ?? "Environment");
            string targetName = isPlayerTarget ? "You" : (target.Name ?? "Target");
            string effectKey = !string.IsNullOrEmpty(sourceEffect?.Properties.Key)
                ? sourceEffect.Properties.Key
                : (sourceEffect?.GetType().Name ?? "SpellEffect");

            bool hasRoll = !handledByMightyMagickFormula && pendingClassicRollTarget == target;
            int classicRoll = hasRoll ? pendingClassicRoll : 0;
            int classicThreshold = hasRoll ? pendingClassicThreshold : 0;
            pendingClassicRollTarget = null;

            spellSaveSequenceCounter++;
            lastSpellSave = new LastSpellSaveSnapshot
            {
                HasSnapshot = true,
                SequenceNumber = spellSaveSequenceCounter,
                IsPlayerCaster = isPlayerCaster,
                CasterName = casterName,
                TargetName = targetName,
                EffectKey = effectKey,
                Element = element,
                UpstreamPercent = upstreamPct,
                FinalPercent = finalPct,
                MaterialSaveBonus = matSaveBonus,
                FlatElementalDr = flatElemDr,
                ElementalMultiplier = elemMult,
                IsDamageSpell = isDamageSpell,
                BaseDamageEst = baseDamageEst,
                FinalDamageEst = finalDamageEst,
                HandledByMightyMagickFormula = handledByMightyMagickFormula,
                HandlerLabel = !string.IsNullOrEmpty(handlerLabel) ? handlerLabel : "Vanilla (DFU)",
                HasClassicRoll = hasRoll,
                ClassicRoll = classicRoll,
                ClassicSaveThreshold = classicThreshold
            };
            hasBuiltCache = false;
        }


        /// <summary>
        /// Records a player-involved incumbent spell cast that merged into an already-active
        /// <see cref="IncumbentEffect"/> on <paramref name="target"/> without rolling a new saving throw.
        /// </summary>
        internal static void RecordIncumbentAlreadyActive(LiveEffectBundle bundle, DaggerfallEntity target)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null || target == null || bundle == null)
                return;

            DaggerfallEntity casterEntity = bundle.caster?.Entity;
            bool isPlayerTarget = target == player;
            bool isPlayerCaster = casterEntity == player;
            if (!isPlayerTarget && !isPlayerCaster)
                return;

            string casterName = isPlayerCaster ? "You" : (casterEntity?.Name ?? "Environment");
            string targetName = isPlayerTarget ? "You" : (target.Name ?? "Target");
            string bundleName = !string.IsNullOrEmpty(bundle.name) ? bundle.name : "Incumbent Spell";

            DFCareer.Elements mappedElement = bundle.elementType == ElementTypes.None
                ? DFCareer.Elements.None
                : (DFCareer.Elements)(int)bundle.elementType;

            bool alreadyActiveOnTarget = HasMatchingActiveBundleOnTarget(target, bundle);
            spellSaveSequenceCounter++;
            lastSpellSave = new LastSpellSaveSnapshot
            {
                HasSnapshot = true,
                SequenceNumber = spellSaveSequenceCounter,
                IsPlayerCaster = isPlayerCaster,
                IsAlreadyActiveMerge = alreadyActiveOnTarget,
                IsSpellChanceFailed = !alreadyActiveOnTarget,
                CasterName = casterName,
                TargetName = targetName,
                EffectKey = bundleName,
                Element = mappedElement
            };
            hasBuiltCache = false;
        }

        private static bool HasMatchingActiveBundleOnTarget(DaggerfallEntity target, LiveEffectBundle incomingBundle)
        {
            EntityEffectManager effMgr = target?.EntityBehaviour?.GetComponent<EntityEffectManager>();
            LiveEffectBundle[] activeBundles = effMgr?.EffectBundles;
            if (activeBundles == null || activeBundles.Length == 0 || string.IsNullOrEmpty(incomingBundle?.name))
                return false;

            string incomingName = incomingBundle.name.TrimStart('!');
            for (int b = 0; b < activeBundles.Length; b++)
            {
                LiveEffectBundle active = activeBundles[b];
                if (active == null || active.liveEffects == null || active.liveEffects.Count == 0)
                    continue;

                if (!string.IsNullOrEmpty(active.name) &&
                    string.Equals(active.name.TrimStart('!'), incomingName, System.StringComparison.OrdinalIgnoreCase))
                    return true;

                for (int l = 0; l < active.liveEffects.Count; l++)
                {
                    IEntityEffect fx = active.liveEffects[l];
                    if (fx == null)
                        continue;

                    if (string.Equals(fx.DisplayName, incomingName, System.StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(fx.Key, incomingName, System.StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Tracks a player spell release from <see cref="EntityEffectManager.OnCastReadySpell"/> so
        /// cast-chance failures (where DFU aborts before rolling a saving throw) can be surfaced.
        /// </summary>
        internal static void NotifyPlayerCastReadySpell(EntityEffectBundle spell)
        {
            if (spell == null)
                return;

            CustomSkillFrameworkMod.LogTrace($"[CSF-MagicHUD] OnCastReadySpell: name='{spell.Settings.Name}', targetType={spell.Settings.TargetType}, frame={Time.frameCount}, seq={spellSaveSequenceCounter}");
            if (spell.Settings.TargetType == TargetTypes.CasterOnly)
            {
                if (spellSaveSequenceCounter == seqAtCast)
                    RecordSpellChanceFailed(spell, "You");
                pendingCastSpell = null;
                pendingMissileImpactCheck = false;
                return;
            }

            pendingCastSpell = spell;
            seqAtCast = spellSaveSequenceCounter;
            frameAtCast = Time.frameCount;
            pendingMissileImpactCheck = false;
        }

        /// <summary>
        /// Marks that a <see cref="DaggerfallMissile"/> just impacted so <see cref="EvaluatePendingSpellChanceFailure"/>
        /// can verify on the next frame whether a saving throw was rolled or the spell failed its cast chance.
        /// </summary>
        internal static void NotifyMissileCompleted()
        {
            CustomSkillFrameworkMod.LogTrace($"[CSF-MagicHUD] Missile.OnComplete: pendingCastSpell={(pendingCastSpell != null ? pendingCastSpell.Settings.Name : "null")}, frame={Time.frameCount}, seq={spellSaveSequenceCounter}");
            if (pendingCastSpell == null)
                return;

            pendingMissileImpactCheck = true;
            seqAtMissileImpact = spellSaveSequenceCounter;
        }

        /// <summary>
        /// Lazily attaches <see cref="EntityEffectManager.OnCastReadySpell"/> and <see cref="DaggerfallMissile.OnComplete"/>
        /// so cast-chance failures are tracked across new games and save loads.
        /// </summary>
        internal static void EnsurePlayerCastListenerAttached()
        {
            if (!missileCompleteListenerAttached)
            {
                DaggerfallMissile.OnComplete -= NotifyMissileCompleted;
                DaggerfallMissile.OnComplete += NotifyMissileCompleted;
                missileCompleteListenerAttached = true;
                CustomSkillFrameworkMod.LogTrace("[CSF-MagicHUD] Subscribed DaggerfallMissile.OnComplete.");
            }

            EntityEffectManager currentPlayerMgr = GameManager.Instance?.PlayerEffectManager;
            if (currentPlayerMgr == null || currentPlayerMgr == hookedPlayerEffectManager)
                return;

            if (hookedPlayerEffectManager != null)
                hookedPlayerEffectManager.OnCastReadySpell -= NotifyPlayerCastReadySpell;

            hookedPlayerEffectManager = currentPlayerMgr;
            hookedPlayerEffectManager.OnCastReadySpell -= NotifyPlayerCastReadySpell;
            hookedPlayerEffectManager.OnCastReadySpell += NotifyPlayerCastReadySpell;
            CustomSkillFrameworkMod.LogTrace($"[CSF-MagicHUD] Subscribed OnCastReadySpell on PlayerEffectManager (id={currentPlayerMgr.GetInstanceID()}).");
        }

        /// <summary>
        /// Called from <see cref="CombatToHitHudOverlay.Update"/> and <see cref="DrawLeftMiddleMagicPanel"/>
        /// after missile payload assignment has completed for the impact frame.
        /// </summary>
        internal static void EvaluatePendingSpellChanceFailure()
        {
            EnsurePlayerCastListenerAttached();
            if (pendingCastSpell == null)
                return;

            // A saving throw or incumbent merge already incremented SequenceNumber on impact
            if (spellSaveSequenceCounter != seqAtCast)
            {
                CustomSkillFrameworkMod.LogTrace($"[CSF-MagicHUD] EvaluatePendingSpellChanceFailure: resolved by save/merge (seq {seqAtCast} -> {spellSaveSequenceCounter}).");
                pendingCastSpell = null;
                pendingMissileImpactCheck = false;
                return;
            }

            bool touchCompletedWithoutMissile =
                pendingCastSpell.Settings.TargetType == TargetTypes.ByTouch &&
                Time.frameCount >= frameAtCast + 2;

            if (!pendingMissileImpactCheck && !touchCompletedWithoutMissile)
                return;

            bool hadMissileComplete = pendingMissileImpactCheck;
            EntityEffectBundle spell = pendingCastSpell;
            pendingCastSpell = null;
            pendingMissileImpactCheck = false;

            CustomSkillFrameworkMod.LogTrace($"[CSF-MagicHUD] EvaluatePendingSpellChanceFailure: recording SpellFailedToCast #{spellSaveSequenceCounter + 1} for '{spell.Settings.Name}' (missileComplete={hadMissileComplete}, touchFallback={touchCompletedWithoutMissile}, frame={Time.frameCount}/{frameAtCast}).");
            RecordSpellChanceFailed(spell, "Target");
        }


        private static void RecordSpellChanceFailed(EntityEffectBundle spell, string targetName)
        {
            string spellName = !string.IsNullOrEmpty(spell.Settings.Name) ? spell.Settings.Name : "Spell";
            DFCareer.Elements mappedElement = spell.Settings.ElementType == ElementTypes.None
                ? DFCareer.Elements.None
                : (DFCareer.Elements)(int)spell.Settings.ElementType;

            spellSaveSequenceCounter++;
            lastSpellSave = new LastSpellSaveSnapshot
            {
                HasSnapshot = true,
                SequenceNumber = spellSaveSequenceCounter,
                IsPlayerCaster = true,
                IsSpellChanceFailed = true,
                CasterName = "You",
                TargetName = targetName,
                EffectKey = spellName,
                Element = mappedElement
            };
            hasBuiltCache = false;
        }

        /// <summary>Clears the stored spell-save snapshot between automated test runs.</summary>
        internal static void ResetLastSpellSaveForTest()
        {
            lastSpellSave = default(LastSpellSaveSnapshot);
            pendingCastSpell = null;
            pendingMissileImpactCheck = false;
            hasBuiltCache = false;
        }

        /// <summary>
        /// Draws the left-middle "Magic &amp; MightyMagick Telemetry" panel inside <c>OnGUI</c>,
        /// positioned symmetrically opposite <see cref="CombatFormulaPanelRenderer.DrawRightMiddleFormulaPanel"/>.
        /// </summary>
        internal static void DrawLeftMiddleMagicPanel(PlayerEntity player)
        {
            if (player == null)
                return;

            EvaluatePendingSpellChanceFailure();
            DaggerfallUnityItem[] equipTable = player.ItemEquipTable?.EquipTable;
            ulong currentEquipSig = ComputeEquipSignature(equipTable);
            if (!hasBuiltCache || currentEquipSig != lastEquipSignature)
            {
                lastEquipSignature = currentEquipSig;
                hasBuiltCache = true;
                RebuildCachedMagicPanelLines(equipTable);
            }

            float panelWidth = Mathf.Clamp(Screen.width * 0.42f, 470f, 550f);
            float panelHeight = Mathf.Min(Screen.height - 24f, 40f + cachedMagicPanelLines.Count * 20f);
            float panelX = 10f;
            float panelY = Mathf.Max(12f, (Screen.height - panelHeight) * 0.5f);

            GUI.Box(new Rect(panelX - 6f, panelY - 4f, panelWidth + 12f, panelHeight + 8f), GUIContent.none);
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

            ulong hash = 14695981039346656037ul;
            for (int i = 0; i < equipTable.Length; i++)
            {
                DaggerfallUnityItem item = equipTable[i];
                ulong uid = item != null ? item.UID : 0ul;
                hash ^= uid + (ulong)(i * 31);
                hash *= 1099511628211ul;
            }
            return hash;
        }

        private static void RebuildCachedMagicPanelLines(DaggerfallUnityItem[] equipTable)
        {
            cachedMagicPanelLines.Clear();
            AppendMightyMagickStatusLine();

            MightyMagickEquipmentPenaltyBridge.ComputeEquipmentPenaltyBreakdown(equipTable, slotBreakdownBuffer, out float netPenaltyPct);
            AppendEquipmentSpellCostLines(netPenaltyPct);
            AppendLastSpellSaveLines();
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
            float effectiveFactor = Mathf.Max(0.10f, 1f + (netPenaltyPct / 100f));
            string stateBadge = bridgeActive
                ? "<color=#88FF88>[Active]</color>"
                : "<color=#AAAAAA>[EquipPenalty Off]</color>";
            string netColor = netPenaltyPct > 0.05f ? "#FF9977" : (netPenaltyPct < -0.05f ? "#88FF88" : "#CCCCCC");

            cachedMagicPanelLines.Add(
                $"<b>Equipment Spell Cost {stateBadge}:</b> <color={netColor}><b>{netPenaltyPct:+0.0;-0.0;0.0}% ({effectiveFactor:F2}x)</b></color>");

            int visibleSlotRows = Mathf.Min(slotBreakdownBuffer.Count, 8);
            if (visibleSlotRows == 0)
            {
                cachedMagicPanelLines.Add("  <color=#AAAAAA>No equipped armor, shield, weapon, or staff modifiers</color>");
                return;
            }

            for (int i = 0; i < visibleSlotRows; i++)
            {
                var entry = slotBreakdownBuffer[i];
                string matTag = entry.IsCustomMaterial ? " <color=#77CCFF>[Custom]</color>" : string.Empty;
                string valColor = entry.PenaltyPercent > 0.05f ? "#FFAA88" : "#88FF88";
                cachedMagicPanelLines.Add(
                    $"  • <color=#B8DBFF>{entry.Slot}:</color> {entry.ItemName}{matTag} => <color={valColor}>{entry.PenaltyPercent:+0.0;-0.0;0.0}%</color>");
            }
        }

        private static void AppendLastSpellSaveLines()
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
                $"  Save%: {lastSpellSave.UpstreamPercent}% -> <b>{lastSpellSave.FinalPercent}%</b> {srcBadge}{rollSegment}{dmgSegment} | MatSave: {lastSpellSave.MaterialSaveBonus:+#;-#;0} | ElemDR: {lastSpellSave.FlatElementalDr:+#;-#;0} | Mult: {lastSpellSave.ElementalMultiplier:F2}x");
        }
    }
}
