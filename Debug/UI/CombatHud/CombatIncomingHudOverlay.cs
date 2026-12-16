using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Renders the top-center real-time Incoming Enemy Attack HUD overlay (<c>csf_combat_hud</c>),
    /// breaking down enemy base accuracy, player matchup modifiers, armor roll, reflexes gate,
    /// special accuracy/damage modifiers, and custom armor mitigation.
    /// </summary>
    /// <seealso cref="LastEnemyAttackSnapshot"/>
    /// <seealso cref="CombatIncomingHudFormatter"/>
    /// <seealso cref="CombatToHitHudOverlay"/>
    public class CombatIncomingHudOverlay : MonoBehaviour
    {
        private static CombatIncomingHudOverlay instance;
        private static LastEnemyAttackSnapshot lastIncomingAttack;

        private bool isVisible = false;

        /// <summary>
        /// Gets a value indicating whether the incoming enemy attack HUD overlay is currently visible.
        /// </summary>
        public static bool IsVisible => instance != null && instance.isVisible;

        /// <summary>
        /// Attaches a singleton <see cref="CombatIncomingHudOverlay"/> component to <paramref name="hostObject"/>.
        /// </summary>
        /// <param name="hostObject">The persistent mod host <see cref="GameObject"/>.</param>
        public static void Initialize(GameObject hostObject)
        {
            if (instance != null || hostObject == null)
                return;

            instance = hostObject.AddComponent<CombatIncomingHudOverlay>();
            CustomSkillFrameworkMod.LogTrace("CombatIncomingHudOverlay.Initialize: attached overlay component.");
        }

        /// <summary>
        /// Sets the visibility of the incoming enemy attack HUD overlay and ensures formula overrides
        /// are installed when shown so live telemetry is captured.
        /// </summary>
        /// <param name="visible"><see langword="true"/> to show the overlay; <see langword="false"/> to hide it.</param>
        public static void SetVisible(bool visible)
        {
            if (instance == null)
                return;

            instance.isVisible = visible;
            if (visible)
                CustomMaterialFormulaHooks.EnsureOverridesInstalledForHud();
        }

        /// <summary>
        /// Toggles visibility of the incoming enemy attack HUD overlay.
        /// </summary>
        /// <returns>The updated visibility state (<see langword="true"/> if now visible).</returns>
        public static bool Toggle()
        {
            if (instance == null)
            {
                CustomSkillFrameworkMod.LogTrace("CombatIncomingHudOverlay.Toggle: early exit (instance is null).");
                return false;
            }

            SetVisible(!instance.isVisible);
            CustomSkillFrameworkMod.LogTrace($"CombatIncomingHudOverlay.Toggle: isVisible={instance.isVisible}.");
            return instance.isVisible;
        }

        /// <summary>
        /// Stores the most recent incoming enemy attack telemetry snapshot for HUD rendering and test inspection.
        /// </summary>
        /// <param name="snapshot">The populated <see cref="LastEnemyAttackSnapshot"/> to record.</param>
        internal static void RecordLastEnemyAttack(LastEnemyAttackSnapshot snapshot)
        {
            snapshot.HasAttack = true;
            lastIncomingAttack = snapshot;
        }

        /// <summary>
        /// Returns the last recorded <see cref="LastEnemyAttackSnapshot"/> for automated test assertions.
        /// </summary>
        internal static LastEnemyAttackSnapshot GetLastEnemyAttackSnapshotForTest() => lastIncomingAttack;

        /// <summary>
        /// Clears the stored incoming attack snapshot between automated test sections.
        /// </summary>
        internal static void ResetLastEnemyAttackForTest()
        {
            lastIncomingAttack = default(LastEnemyAttackSnapshot);
        }

        /// <summary>
        /// Renders the 6-line incoming enemy attack breakdown panel at the top-center of the screen
        /// when <see cref="isVisible"/> is <see langword="true"/>.
        /// </summary>
        private void OnGUI()
        {
            if (!isVisible || GameManager.Instance?.PlayerEntity == null)
                return;

            float hudWidth = Mathf.Min(980f, Screen.width * 0.72f);
            float hudHeight = 186f;
            float x = (Screen.width - hudWidth) * 0.5f;
            float y = 12f;

            GUI.Box(new Rect(x - 6f, y - 4f, hudWidth + 12f, hudHeight + 8f), GUIContent.none);
            GUILayout.BeginArea(new Rect(x, y, hudWidth, hudHeight));

            if (!lastIncomingAttack.HasAttack)
            {
                RenderEmptyIncomingPlaceholder();
                GUILayout.EndArea();
                return;
            }

            string attackerLabel = !string.IsNullOrEmpty(lastIncomingAttack.AttackerName) ? lastIncomingAttack.AttackerName : "Enemy";
            string srcLabel = !string.IsNullOrEmpty(lastIncomingAttack.AttackSourceName) ? lastIncomingAttack.AttackSourceName : "Attack";
            string partName = lastIncomingAttack.BodyPart >= 0 && lastIncomingAttack.BodyPart <= (int)BodyParts.Feet
                ? ((BodyParts)lastIncomingAttack.BodyPart).ToString()
                : "Body";

            int enemyBaseTotal = RenderEnemyBaseLine(attackerLabel, srcLabel);
            int matchupModTotal = RenderPlayerMatchupLine();

            if (lastIncomingAttack.IsIneffectiveMaterial)
            {
                RenderIneffectiveIncomingAttack(attackerLabel, srcLabel, partName);
                GUILayout.EndArea();
                return;
            }

            RenderIncomingHitRollLine(attackerLabel, partName, enemyBaseTotal + matchupModTotal);
            GUILayout.Label($"<b>Incoming Accuracy Special Effects:</b> {CombatIncomingHudFormatter.BuildIncomingAccuracySpecialEffectsText(lastIncomingAttack)}", CreateRichStyle(13));
            RenderIncomingDamageLines(srcLabel);

            GUILayout.EndArea();
        }

        /// <summary>
        /// Renders the 6-line placeholder state before any enemy attack has been recorded.
        /// </summary>
        private static void RenderEmptyIncomingPlaceholder()
        {
            GUILayout.Label("<b>Enemy Base:</b> <color=#AAAAAA>No enemy attacks recorded yet</color>", CreateRichStyle(13));
            GUILayout.Label("<b>Player Matchup:</b> <color=#AAAAAA>—</color>", CreateRichStyle(13));
            GUILayout.Label("<b>Incoming Attack:</b> <color=#AAAAAA>—</color>", CreateRichStyle(13));
            GUILayout.Label("<b>Incoming Accuracy Special Effects:</b> <color=#AAAAAA>—</color>", CreateRichStyle(13));
            GUILayout.Label("<b>Incoming Damage:</b> <color=#AAAAAA>—</color>", CreateRichStyle(13));
            GUILayout.Label("<b>Incoming Damage Special Effects:</b> <color=#AAAAAA>—</color>", CreateRichStyle(13));
        }

        /// <summary>
        /// Renders Line 1 (enemy skill, weapon material, and enchantment accuracy baseline) and returns
        /// the combined enemy base hit total.
        /// </summary>
        private static int RenderEnemyBaseLine(string attackerLabel, string srcLabel)
        {
            string skillLabel = !string.IsNullOrEmpty(lastIncomingAttack.AttackerSkillName) ? lastIncomingAttack.AttackerSkillName : "Combat";
            string wepMatTag = !string.IsNullOrEmpty(lastIncomingAttack.EnemyWeaponMatSource)
                ? $" <color=#77CCFF>[{lastIncomingAttack.EnemyWeaponMatSource}]</color>"
                : string.Empty;
            int enemyBaseTotal = lastIncomingAttack.AttackerSkillValue +
                                 lastIncomingAttack.WeaponMaterialHitMod +
                                 lastIncomingAttack.AttackerEnchantHitMod;
            GUILayout.Label(
                $"<b>Enemy Base ({attackerLabel} / {srcLabel}):</b> {skillLabel} {lastIncomingAttack.AttackerSkillValue}% | " +
                $"Mat {lastIncomingAttack.WeaponMaterialHitMod:+#;-#;0}%{wepMatTag} | " +
                $"Ench {lastIncomingAttack.AttackerEnchantHitMod:+#;-#;0}% => " +
                $"<color=#FF7777><b>{enemyBaseTotal:+#;-#;0}%</b></color>",
                CreateRichStyle(13));
            return enemyBaseTotal;
        }

        /// <summary>
        /// Renders Line 2 (player agility, luck, dodge, and base adjustment matchup modifiers) and
        /// returns the combined matchup modifier total.
        /// </summary>
        private static int RenderPlayerMatchupLine()
        {
            int baseNoBio = lastIncomingAttack.BaseAdjustmentHitMod - lastIncomingAttack.PlayerAvoidHitBioMod;
            int matchupModTotal = lastIncomingAttack.AgiDiffHitMod +
                                  lastIncomingAttack.LuckDiffHitMod +
                                  lastIncomingAttack.PlayerDodgeHitMod +
                                  baseNoBio;
            GUILayout.Label(
                $"<b>Player Matchup:</b> AgiDiff {lastIncomingAttack.AgiDiffHitMod:+#;-#;0}%, " +
                $"LuckDiff {lastIncomingAttack.LuckDiffHitMod:+#;-#;0}%, " +
                $"Dodge {lastIncomingAttack.PlayerDodgeHitMod:+#;-#;0}%, " +
                $"Base {baseNoBio:+#;-#;0}% => " +
                $"<color=#77CCFF><b>Matchup Mod: {matchupModTotal:+#;-#;0}%</b></color>",
                CreateRichStyle(13));
            return matchupModTotal;
        }

        /// <summary>
        /// Renders Lines 3–6 when an enemy attack was blocked by the player's armor material tier immunity.
        /// </summary>
        private static void RenderIneffectiveIncomingAttack(string attackerLabel, string srcLabel, string partName)
        {
            GUILayout.Label(
                $"<b>Incoming ({attackerLabel} -> Your {partName}):</b> <color=#88FF88><b>[INEFFECTIVE MATERIAL — Requires {lastIncomingAttack.RequiredMaterialTier}]</b></color>",
                CreateRichStyle(13));
            GUILayout.Label("<b>Incoming Accuracy Special Effects:</b> <color=#AAAAAA>Blocked by material tier</color>", CreateRichStyle(13));
            GUILayout.Label($"<b>Incoming Damage ({srcLabel}):</b> <color=#AAAAAA>No damage taken (0)</color>", CreateRichStyle(13));
            GUILayout.Label("<b>Incoming Damage Special Effects:</b> <color=#AAAAAA>None</color>", CreateRichStyle(13));
        }

        /// <summary>
        /// Renders Line 3 (pre-armor accuracy, struck body-part armor roll, special accuracy total,
        /// clamped hit chance, and roll outcome) for both single-swing and monster multi-attack rounds.
        /// </summary>
        private static void RenderIncomingHitRollLine(string attackerLabel, string partName, int incomingPreArmor)
        {
            string armorSrc = !string.IsNullOrEmpty(lastIncomingAttack.ArmorFormulaProvider)
                ? $" <color=#FFD27F>[{lastIncomingAttack.ArmorFormulaProvider}]</color>"
                : string.Empty;
            string hitResolverTag = !string.IsNullOrEmpty(lastIncomingAttack.SuccessfulHitProvider)
                ? $" <color=#FFD27F>[{lastIncomingAttack.SuccessfulHitProvider}]</color>"
                : string.Empty;

            int incomingSpecialTotal = lastIncomingAttack.EnemyWeaponVsTargetHitMod +
                                       lastIncomingAttack.PlayerEvadeHitMod +
                                       lastIncomingAttack.WeaponAdjHitDelta +
                                       lastIncomingAttack.AdrenalineHitMod -
                                       lastIncomingAttack.PlayerAvoidHitBioMod;
            int incomingRawSum = incomingPreArmor + lastIncomingAttack.PlayerArmorRollMod + incomingSpecialTotal;

            if (lastIncomingAttack.IsMonsterMultiAttack)
            {
                RenderMonsterMultiAttackRollLine(attackerLabel, partName, incomingPreArmor, incomingSpecialTotal, incomingRawSum, armorSrc, hitResolverTag);
                return;
            }

            string clampNote = incomingRawSum != lastIncomingAttack.FinalClampedChance
                ? $" (Raw {incomingRawSum}%->Clamp)"
                : string.Empty;
            string outcomeColor = lastIncomingAttack.IsHit ? "#FF7777" : "#88FF88";
            string outcomeText = lastIncomingAttack.IsHit ? "HIT" : "MISS";

            GUILayout.Label(
                $"<b>Incoming ({attackerLabel} -> Your {partName}):</b> Pre-Armor {incomingPreArmor}% | " +
                $"Your {partName} Armor {lastIncomingAttack.PlayerArmorRollMod:+#;-#;0}%{armorSrc} | " +
                $"Special {incomingSpecialTotal:+#;-#;0}% => " +
                $"<b>Chance {lastIncomingAttack.FinalClampedChance}%{clampNote} vs Rolled {lastIncomingAttack.RolledValue}</b>{hitResolverTag} " +
                $"<color={outcomeColor}><b>[{outcomeText}]</b></color>",
                CreateRichStyle(13));
        }

        /// <summary>
        /// Renders Line 3 specifically for multi-attack monster rounds, handling reflexes evasion gates
        /// and per-slot roll summaries without nested ternary expressions.
        /// </summary>
        private static void RenderMonsterMultiAttackRollLine(
            string attackerLabel,
            string partName,
            int incomingPreArmor,
            int incomingSpecialTotal,
            int incomingRawSum,
            string armorSrc,
            string hitResolverTag)
        {
            string outcomeColor = lastIncomingAttack.IsHit ? "#FF7777" : "#88FF88";
            string outcomeText = ResolveMonsterOutcomeText();

            int displayChance = lastIncomingAttack.EvadedByReflexes
                ? Mathf.Clamp(incomingRawSum, 3, 97)
                : lastIncomingAttack.FinalClampedChance;
            string displayClampNote = incomingRawSum != displayChance
                ? $" (Raw {incomingRawSum}%->Clamp)"
                : string.Empty;
            string slotRollText = ResolveMonsterSlotRollText();

            GUILayout.Label(
                $"<b>Incoming ({attackerLabel} -> Your {partName}):</b> Pre-Armor {incomingPreArmor}% | " +
                $"Your {partName} Armor {lastIncomingAttack.PlayerArmorRollMod:+#;-#;0}%{armorSrc} | " +
                $"Special {incomingSpecialTotal:+#;-#;0}% => " +
                $"<b>Chance {displayChance}%{displayClampNote} | {slotRollText}</b>{hitResolverTag} " +
                $"<color={outcomeColor}><b>[{outcomeText}]</b></color>",
                CreateRichStyle(13));
        }

        /// <summary>
        /// Resolves the outcome badge text (<c>HIT (x/y)</c>, <c>EVADED (REFLEXES)</c>, or <c>MISS</c>)
        /// for a multi-attack monster round.
        /// </summary>
        private static string ResolveMonsterOutcomeText()
        {
            if (lastIncomingAttack.IsHit)
                return $"HIT ({lastIncomingAttack.MonsterHitsLanded}/{lastIncomingAttack.MonsterAttackCount})";
            if (lastIncomingAttack.EvadedByReflexes)
                return "EVADED (REFLEXES)";
            return "MISS";
        }

        /// <summary>
        /// Resolves the roll summary segment for a multi-attack monster round.
        /// </summary>
        private static string ResolveMonsterSlotRollText()
        {
            if (!string.IsNullOrEmpty(lastIncomingAttack.MonsterSlotRollSummary))
                return $"Rolls: {lastIncomingAttack.MonsterSlotRollSummary}";
            if (lastIncomingAttack.EvadedByReflexes)
                return "(Not Rolled)";
            return $"Last Roll vs {lastIncomingAttack.RolledValue}";
        }

        /// <summary>
        /// Renders Lines 5 and 6 (reconstructed base roll, stat/material/mitigation modifiers, final
        /// damage taken, and special damage/armor mitigation breakdown).
        /// </summary>
        /// <param name="srcLabel">Display label for the enemy's weapon or monster attack source.</param>
        private static void RenderIncomingDamageLines(string srcLabel)
        {
            if (!lastIncomingAttack.IsHit)
            {
                string missedSlotsTag = lastIncomingAttack.IsMonsterMultiAttack && !string.IsNullOrEmpty(lastIncomingAttack.MonsterSlotDamageSummary)
                    ? $" ({lastIncomingAttack.MonsterSlotDamageSummary})"
                    : string.Empty;
                GUILayout.Label($"<b>Incoming Damage ({srcLabel}):</b> <color=#AAAAAA>No damage taken{missedSlotsTag} (0)</color>", CreateRichStyle(13));
                GUILayout.Label("<b>Incoming Damage Special Effects:</b> <color=#AAAAAA>None</color>", CreateRichStyle(13));
                return;
            }

            int rawRoll = CombatIncomingHudFormatter.ReconstructEnemyBaseRoll(lastIncomingAttack);
            string dmgSpecials = CombatIncomingHudFormatter.BuildIncomingDamageSpecialEffectsText(lastIncomingAttack);
            int totalCareer = lastIncomingAttack.IsMonsterMultiAttack
                ? lastIncomingAttack.EnemyCareerVsPlayerDamageMod * Mathf.Max(1, lastIncomingAttack.MonsterHitsLanded)
                : lastIncomingAttack.EnemyCareerVsPlayerDamageMod;
            int flatIncomingSpecialDmg = totalCareer +
                                         lastIncomingAttack.EnemyWeaponVsPlayerDamageMod +
                                         lastIncomingAttack.ExternalDamageDelta -
                                         lastIncomingAttack.PlayerDamageReduction;

            string slotDmgTag = lastIncomingAttack.IsMonsterMultiAttack && !string.IsNullOrEmpty(lastIncomingAttack.MonsterSlotDamageSummary)
                ? $" ({lastIncomingAttack.MonsterSlotDamageSummary})"
                : string.Empty;
            string statSegment = lastIncomingAttack.IsMonsterMultiAttack
                ? $"Hits {lastIncomingAttack.MonsterHitsLanded}/{lastIncomingAttack.MonsterAttackCount}"
                : $"Enemy STR {lastIncomingAttack.AttackerStrengthDamageMod:+#;-#;0} | Mat {lastIncomingAttack.WeaponMaterialDamageMod:+#;-#;0}";

            GUILayout.Label(
                $"<b>Incoming Damage ({srcLabel}):</b> Raw ~{rawRoll}{slotDmgTag} | {statSegment} | Special {flatIncomingSpecialDmg:+#;-#;0} => " +
                $"<color=#FF7777><b>Damage Taken: {lastIncomingAttack.DamageDealt}</b></color>",
                CreateRichStyle(13));
            GUILayout.Label($"<b>Incoming Damage Special Effects:</b> {dmgSpecials}", CreateRichStyle(13));
        }

        /// <summary>
        /// Returns a cached word-wrapped rich-text <see cref="GUIStyle"/> at <paramref name="fontSize"/>.
        /// </summary>
        /// <param name="fontSize">Font size in points.</param>
        /// <returns>A word-wrapped rich-text <see cref="GUIStyle"/> instance.</returns>
        private static GUIStyle CreateRichStyle(int fontSize)
        {
            return DebugGuiStyleCache.GetRichLabel(fontSize, wordWrap: true);
        }
    }
}