using System.Collections.Generic;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Formats rich-text accuracy, damage, and base-roll breakdown strings for incoming enemy
    /// attacks displayed in <see cref="CombatIncomingHudOverlay"/>.
    /// </summary>
    /// <seealso cref="LastEnemyAttackSnapshot"/>
    /// <seealso cref="CombatHudFormatter"/>
    internal static class CombatIncomingHudFormatter
    {
        private const string RICH_NONE = "<color=#AAAAAA>None</color>";

        /// <summary>
        /// Builds the rich-text summary of special accuracy modifiers (reflexes gate, adrenaline,
        /// biography avoidance, enemy weapon vs-target bonuses, player armor evasion, and external
        /// weapon hit hooks) for an incoming enemy attack.
        /// </summary>
        /// <param name="snap">The captured <see cref="LastEnemyAttackSnapshot"/> telemetry.</param>
        /// <returns>
        /// A pipe-delimited (<c>" | "</c>) rich-text string of active accuracy modifiers, or
        /// <see cref="RICH_NONE"/> if none applied.
        /// </returns>
        /// <seealso cref="AppendPlayerEvadeAccuracyEffects"/>
        internal static string BuildIncomingAccuracySpecialEffectsText(LastEnemyAttackSnapshot snap)
        {
            var effects = new List<string>(9);
            if (snap.IsMonsterMultiAttack)
                effects.Add($"Reflexes {snap.PlayerReflexesLabel} ({snap.PlayerReflexesChance}% hit gate)");
            if (snap.AdrenalineHitMod != 0)
                effects.Add($"Adren {snap.AdrenalineHitMod:+#;-#;0}%");
            if (snap.PlayerAvoidHitBioMod != 0)
                effects.Add($"BioAvoid {-snap.PlayerAvoidHitBioMod:+#;-#;0}%");
            if (snap.EnemyWeaponVsTargetHitMod != 0)
            {
                string src = !string.IsNullOrEmpty(snap.EnemyWeaponMatSource) ? $" <color=#77CCFF>[{snap.EnemyWeaponMatSource}]</color>" : string.Empty;
                effects.Add($"EnemyMatVs {snap.EnemyWeaponVsTargetHitMod:+#;-#;0}%{src}");
            }

            AppendPlayerEvadeAccuracyEffects(snap, effects);

            if (snap.WeaponAdjHitDelta != 0)
            {
                string src = CombatFormulaPanelRenderer.FormatModBadge(snap.WeaponAdjHitProvider);
                effects.Add($"WeaponHitAdj {snap.WeaponAdjHitDelta:+#;-#;0}%{src}");
            }

            return effects.Count > 0 ? string.Join(" | ", effects) : RICH_NONE;
        }

        /// <summary>
        /// Reconstructs the enemy's raw pre-flat-modifier weapon or monster base damage roll by
        /// reversing player damage reduction, external damage hooks, and flat strength/material/career bonuses.
        /// </summary>
        /// <param name="snap">The captured <see cref="LastEnemyAttackSnapshot"/> telemetry.</param>
        /// <returns>The non-negative reconstructed base damage roll.</returns>
        internal static int ReconstructEnemyBaseRoll(LastEnemyAttackSnapshot snap)
        {
            int working = snap.DamageDealt + snap.PlayerDamageReduction - snap.ExternalDamageDelta;
            if (snap.IsMonsterMultiAttack)
            {
                int careerTotal = snap.EnemyCareerVsPlayerDamageMod * Mathf.Max(1, snap.MonsterHitsLanded);
                return Mathf.Max(0, working - careerTotal);
            }

            int flats = snap.AttackerStrengthDamageMod + snap.WeaponMaterialDamageMod +
                        snap.EnemyWeaponVsPlayerDamageMod + snap.EnemyCareerVsPlayerDamageMod;
            return Mathf.Max(0, working - flats);
        }

        /// <summary>
        /// Builds the rich-text summary of special damage modifiers (enemy career/material bonuses,
        /// player armor damage reduction breakdowns, external damage hooks, and custom property
        /// awareness) for an incoming enemy attack.
        /// </summary>
        /// <param name="snap">The captured <see cref="LastEnemyAttackSnapshot"/> telemetry.</param>
        /// <returns>
        /// A comma-separated rich-text string of active damage modifiers, or <see cref="RICH_NONE"/>
        /// if none applied.
        /// </returns>
        /// <seealso cref="AppendPlayerDamageReductionEffects"/>
        internal static string BuildIncomingDamageSpecialEffectsText(LastEnemyAttackSnapshot snap)
        {
            var effects = new List<string>(8);
            if (snap.EnemyCareerVsPlayerDamageMod != 0)
            {
                int totalCareer = snap.IsMonsterMultiAttack
                    ? snap.EnemyCareerVsPlayerDamageMod * Mathf.Max(1, snap.MonsterHitsLanded)
                    : snap.EnemyCareerVsPlayerDamageMod;
                effects.Add($"EnemyCareerVs {totalCareer:+#;-#;0}");
            }
            if (snap.EnemyWeaponVsPlayerDamageMod != 0)
            {
                string src = !string.IsNullOrEmpty(snap.EnemyWeaponMatSource) ? $" <color=#77CCFF>[{snap.EnemyWeaponMatSource}]</color>" : string.Empty;
                effects.Add($"EnemyMatVs {snap.EnemyWeaponVsPlayerDamageMod:+#;-#;0}{src}");
            }

            AppendPlayerDamageReductionEffects(snap, effects);

            if (snap.ExternalDamageDelta != 0 || !string.IsNullOrEmpty(snap.ExternalDamageProvider))
            {
                string src = CombatFormulaPanelRenderer.FormatModBadge(snap.ExternalDamageProvider);
                effects.Add($"DmgHook {snap.ExternalDamageDelta:+#;-#;0}{src}");
            }
            if (!string.IsNullOrEmpty(snap.CustomPropsAwareness))
                effects.Add($"<color=#DDA0DD>{snap.CustomPropsAwareness}</color>");

            return effects.Count > 0 ? string.Join(", ", effects) : RICH_NONE;
        }

        /// <summary>
        /// Appends player equipped custom-armor evasion breakdowns (vs-target, vs-weapon-type, and
        /// vs-weapon-material) to <paramref name="effects"/> when non-zero.
        /// </summary>
        private static void AppendPlayerEvadeAccuracyEffects(LastEnemyAttackSnapshot snap, List<string> effects)
        {
            if (snap.PlayerEvadeHitMod == 0)
                return;

            string src = !string.IsNullOrEmpty(snap.PlayerArmorSource) ? $" <color=#77CCFF>[{snap.PlayerArmorSource}]</color>" : string.Empty;
            if (snap.PlayerTargetEvadeHitMod != 0)
                effects.Add($"YourArmorVsTarget {snap.PlayerTargetEvadeHitMod:+#;-#;0}%{src}");
            if (snap.PlayerWeaponTypeEvadeHitMod != 0)
                effects.Add($"YourArmorVsWepType {snap.PlayerWeaponTypeEvadeHitMod:+#;-#;0}%{src}");
            if (snap.PlayerWeaponMatEvadeHitMod != 0)
                effects.Add($"YourArmorVsMat {snap.PlayerWeaponMatEvadeHitMod:+#;-#;0}%{src}");
        }

        /// <summary>
        /// Appends player equipped custom-armor physical damage reduction breakdowns (flat DR,
        /// vs-target DR, vs-weapon-type DR, and vs-weapon-material DR) to <paramref name="effects"/>.
        /// </summary>
        private static void AppendPlayerDamageReductionEffects(LastEnemyAttackSnapshot snap, List<string> effects)
        {
            if (snap.SvaArmorAbsorption != 0)
                effects.Add($"ArmorAbsorb {-snap.SvaArmorAbsorption:+#;-#;0} <color=#4EC9B0>[SVA]</color>");

            int csfDrSum = snap.PlayerFlatDamageReduction + snap.PlayerTargetDamageReduction +
                           snap.PlayerWeaponTypeDamageReduction + snap.PlayerWeaponMatDamageReduction;
            int matDrTotal = snap.PlayerDamageReduction - snap.SvaArmorAbsorption;
            int pcaoDr = (string.Equals(snap.ArmorFormulaProvider, ModCompatKeys.MOD_PCAO, System.StringComparison.OrdinalIgnoreCase) && matDrTotal > csfDrSum)
                ? (matDrTotal - csfDrSum)
                : 0;

            string src = !string.IsNullOrEmpty(snap.PlayerArmorSourceDamage) ? $" <color=#77CCFF>[{snap.PlayerArmorSourceDamage}]</color>" : string.Empty;
            if (pcaoDr > 0)
                effects.Add($"YourArmorMit {-pcaoDr:+#;-#;0} <color=#FFAA55>[PCAO]</color>{src}");
            if (snap.PlayerFlatDamageReduction != 0)
                effects.Add($"YourFlatDR {-snap.PlayerFlatDamageReduction:+#;-#;0}{src}");
            if (snap.PlayerTargetDamageReduction != 0)
                effects.Add($"YourArmorVsTarget {-snap.PlayerTargetDamageReduction:+#;-#;0}{src}");
            if (snap.PlayerWeaponTypeDamageReduction != 0)
                effects.Add($"YourArmorVsWepType {-snap.PlayerWeaponTypeDamageReduction:+#;-#;0}{src}");
            if (snap.PlayerWeaponMatDamageReduction != 0)
                effects.Add($"YourArmorVsMat {-snap.PlayerWeaponMatDamageReduction:+#;-#;0}{src}");
        }
    }
}
