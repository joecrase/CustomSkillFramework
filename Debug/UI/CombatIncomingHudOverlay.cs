using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    public class CombatIncomingHudOverlay : MonoBehaviour
    {
        private static CombatIncomingHudOverlay instance;
        private static LastEnemyAttackSnapshot lastIncomingAttack;

        private bool isVisible = false;

        public static bool IsVisible => instance != null && instance.isVisible;

        public static void Initialize(GameObject hostObject)
        {
            if (instance != null || hostObject == null)
                return;

            instance = hostObject.AddComponent<CombatIncomingHudOverlay>();
        }

        public static void SetVisible(bool visible)
        {
            if (instance == null)
                return;

            instance.isVisible = visible;
            if (visible)
                CustomMaterialFormulaHooks.EnsureOverridesInstalledForHud();
        }

        public static bool Toggle()
        {
            if (instance == null)
                return false;

            SetVisible(!instance.isVisible);
            CustomSkillFrameworkMod.LogTrace($"CombatIncomingHudOverlay toggled: isVisible={instance.isVisible}.");
            return instance.isVisible;
        }

        internal static void RecordLastEnemyAttack(LastEnemyAttackSnapshot snapshot)
        {
            snapshot.HasAttack = true;
            lastIncomingAttack = snapshot;
        }

        internal static LastEnemyAttackSnapshot GetLastEnemyAttackSnapshotForTest() => lastIncomingAttack;

        internal static void ResetLastEnemyAttackForTest()
        {
            lastIncomingAttack = default(LastEnemyAttackSnapshot);
        }

        private void OnGUI()
        {
            if (!isVisible)
                return;

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return;

            float hudWidth = Mathf.Min(980f, Screen.width * 0.72f);
            float hudHeight = 186f;
            float x = (Screen.width - hudWidth) * 0.5f;
            float y = 12f;

            GUI.Box(new Rect(x - 6f, y - 4f, hudWidth + 12f, hudHeight + 8f), GUIContent.none);
            GUILayout.BeginArea(new Rect(x, y, hudWidth, hudHeight));

            if (!lastIncomingAttack.HasAttack)
            {
                GUILayout.Label("<b>Enemy Base:</b> <color=#AAAAAA>No enemy attacks recorded yet</color>", CreateRichStyle(13));
                GUILayout.Label("<b>Player Matchup:</b> <color=#AAAAAA>—</color>", CreateRichStyle(13));
                GUILayout.Label("<b>Incoming Attack:</b> <color=#AAAAAA>—</color>", CreateRichStyle(13));
                GUILayout.Label("<b>Incoming Accuracy Special Effects:</b> <color=#AAAAAA>—</color>", CreateRichStyle(13));
                GUILayout.Label("<b>Incoming Damage:</b> <color=#AAAAAA>—</color>", CreateRichStyle(13));
                GUILayout.Label("<b>Incoming Damage Special Effects:</b> <color=#AAAAAA>—</color>", CreateRichStyle(13));
                GUILayout.EndArea();
                return;
            }

            string attackerLabel = !string.IsNullOrEmpty(lastIncomingAttack.AttackerName) ? lastIncomingAttack.AttackerName : "Enemy";
            string srcLabel = !string.IsNullOrEmpty(lastIncomingAttack.AttackSourceName) ? lastIncomingAttack.AttackSourceName : "Attack";
            string partName = lastIncomingAttack.BodyPart >= 0 && lastIncomingAttack.BodyPart <= (int)BodyParts.Feet
                ? ((BodyParts)lastIncomingAttack.BodyPart).ToString()
                : "Body";

            // Line 1: Enemy Base (mirrors Bottom HUD Line 1)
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
                CreateRichStyle(13)
            );

            // Line 2: Player Matchup Modifier (mirrors Bottom HUD Line 2 Crosshair Target Mod)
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
                CreateRichStyle(13)
            );

            if (lastIncomingAttack.IsIneffectiveMaterial)
            {
                GUILayout.Label(
                    $"<b>Incoming ({attackerLabel} -> Your {partName}):</b> <color=#88FF88><b>[INEFFECTIVE MATERIAL — Requires {lastIncomingAttack.RequiredMaterialTier}]</b></color>",
                    CreateRichStyle(13)
                );
                GUILayout.Label("<b>Incoming Accuracy Special Effects:</b> <color=#AAAAAA>Blocked by material tier</color>", CreateRichStyle(13));
                GUILayout.Label($"<b>Incoming Damage ({srcLabel}):</b> <color=#AAAAAA>No damage taken (0)</color>", CreateRichStyle(13));
                GUILayout.Label("<b>Incoming Damage Special Effects:</b> <color=#AAAAAA>None</color>", CreateRichStyle(13));
                GUILayout.EndArea();
                return;
            }

            // Line 3: Incoming Hit Roll Equation (mirrors Bottom HUD Line 3 Last Swing)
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
            int incomingPreArmor = enemyBaseTotal + matchupModTotal;
            int incomingRawSum = incomingPreArmor + lastIncomingAttack.PlayerArmorRollMod + incomingSpecialTotal;
            string clampNote = incomingRawSum != lastIncomingAttack.FinalClampedChance
                ? $" (Raw {incomingRawSum}%->Clamp)"
                : string.Empty;

            if (lastIncomingAttack.IsMonsterMultiAttack)
            {
                string outcomeColor = lastIncomingAttack.IsHit ? "#FF7777" : "#88FF88";
                string outcomeText = lastIncomingAttack.IsHit
                    ? $"HIT ({lastIncomingAttack.MonsterHitsLanded}/{lastIncomingAttack.MonsterAttackCount})"
                    : (lastIncomingAttack.EvadedByReflexes ? "EVADED (REFLEXES)" : "MISS");

                int displayChance = lastIncomingAttack.EvadedByReflexes
                    ? Mathf.Clamp(incomingRawSum, 3, 97)
                    : lastIncomingAttack.FinalClampedChance;
                string displayClampNote = incomingRawSum != displayChance
                    ? $" (Raw {incomingRawSum}%->Clamp)"
                    : string.Empty;
                string slotRollText = !string.IsNullOrEmpty(lastIncomingAttack.MonsterSlotRollSummary)
                    ? $"Rolls: {lastIncomingAttack.MonsterSlotRollSummary}"
                    : (lastIncomingAttack.EvadedByReflexes
                        ? "(Not Rolled)"
                        : $"Last Roll vs {lastIncomingAttack.RolledValue}");

                GUILayout.Label(
                    $"<b>Incoming ({attackerLabel} -> Your {partName}):</b> Pre-Armor {incomingPreArmor}% | " +
                    $"Your {partName} Armor {lastIncomingAttack.PlayerArmorRollMod:+#;-#;0}%{armorSrc} | " +
                    $"Special {incomingSpecialTotal:+#;-#;0}% => " +
                    $"<b>Chance {displayChance}%{displayClampNote} | {slotRollText}</b>{hitResolverTag} " +
                    $"<color={outcomeColor}><b>[{outcomeText}]</b></color>",
                    CreateRichStyle(13)
                );
            }
            else
            {
                string outcomeColor = lastIncomingAttack.IsHit ? "#FF7777" : "#88FF88";
                string outcomeText = lastIncomingAttack.IsHit ? "HIT" : "MISS";

                GUILayout.Label(
                    $"<b>Incoming ({attackerLabel} -> Your {partName}):</b> Pre-Armor {incomingPreArmor}% | " +
                    $"Your {partName} Armor {lastIncomingAttack.PlayerArmorRollMod:+#;-#;0}%{armorSrc} | " +
                    $"Special {incomingSpecialTotal:+#;-#;0}% => " +
                    $"<b>Chance {lastIncomingAttack.FinalClampedChance}%{clampNote} vs Rolled {lastIncomingAttack.RolledValue}</b>{hitResolverTag} " +
                    $"<color={outcomeColor}><b>[{outcomeText}]</b></color>",
                    CreateRichStyle(13)
                );
            }

            // Line 4: Dedicated Incoming Accuracy Special Effects & Source Attribution
            string incomingAccSpecials = CombatHudFormatter.BuildIncomingAccuracySpecialEffectsText(lastIncomingAttack);
            GUILayout.Label($"<b>Incoming Accuracy Special Effects:</b> {incomingAccSpecials}", CreateRichStyle(13));

            // Line 5: Incoming Damage Breakdown (mirrors Bottom HUD Line 5 left-to-right sum)
            if (lastIncomingAttack.IsHit)
            {
                int rawRoll = CombatHudFormatter.ReconstructEnemyBaseRoll(lastIncomingAttack);
                string dmgSpecials = CombatHudFormatter.BuildIncomingDamageSpecialEffectsText(lastIncomingAttack);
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
                    CreateRichStyle(13)
                );

                // Line 6: Dedicated Incoming Damage & Armor Mitigation Special Effects
                GUILayout.Label($"<b>Incoming Damage Special Effects:</b> {dmgSpecials}", CreateRichStyle(13));
            }
            else
            {
                string missedSlotsTag = lastIncomingAttack.IsMonsterMultiAttack && !string.IsNullOrEmpty(lastIncomingAttack.MonsterSlotDamageSummary)
                    ? $" ({lastIncomingAttack.MonsterSlotDamageSummary})"
                    : string.Empty;
                GUILayout.Label(
                    $"<b>Incoming Damage ({srcLabel}):</b> <color=#AAAAAA>No damage taken{missedSlotsTag} (0)</color>",
                    CreateRichStyle(13)
                );
                GUILayout.Label("<b>Incoming Damage Special Effects:</b> <color=#AAAAAA>None</color>", CreateRichStyle(13));
            }

            GUILayout.EndArea();
        }

        private static GUIStyle CreateRichStyle(int fontSize)
        {
            return DebugGuiStyleCache.GetRichLabel(fontSize, wordWrap: true);
        }
    }
}