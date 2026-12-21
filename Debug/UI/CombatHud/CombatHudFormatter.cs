using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Formats rich-text accuracy, damage, base-roll, and custom-property awareness strings for
    /// outgoing player attacks displayed in <see cref="CombatToHitHudOverlay"/>, and delegates
    /// incoming enemy-attack formatting to <see cref="CombatIncomingHudFormatter"/>.
    /// </summary>
    /// <seealso cref="LastPlayerAttackSnapshot"/>
    /// <seealso cref="CombatIncomingHudFormatter"/>
    internal static class CombatHudFormatter
    {
        private const string RICH_NONE = "<color=#AAAAAA>None</color>";

        /// <summary>
        /// Builds the rich-text summary of special accuracy modifiers (material vs-target hit bonus,
        /// defender armor evasion breakdown, external weapon hit hooks, tier bypass, backstab,
        /// adrenaline, and critical strike) for an outgoing player attack.
        /// </summary>
        /// <param name="snap">The captured <see cref="LastPlayerAttackSnapshot"/> telemetry.</param>
        /// <returns>
        /// A pipe-delimited (<c>" | "</c>) rich-text string of active accuracy modifiers, or
        /// <see cref="RICH_NONE"/> if none applied.
        /// </returns>
        /// <seealso cref="AppendDefenderEvadeAccuracyEffects"/>
        internal static string BuildAccuracySpecialEffectsText(LastPlayerAttackSnapshot snap)
        {
            var effects = new List<string>(8);
            if (snap.WeaponVsTargetHitMod != 0)
            {
                string src = !string.IsNullOrEmpty(snap.WeaponMatSource) ? $" <color=#77CCFF>[{snap.WeaponMatSource}]</color>" : string.Empty;
                effects.Add($"MatVs {snap.WeaponVsTargetHitMod:+#;-#;0}%{src}");
            }

            AppendDefenderEvadeAccuracyEffects(snap, effects);

            if (snap.WeaponAdjHitDelta != 0)
            {
                string src = CombatFormulaPanelRenderer.FormatModBadge(snap.WeaponAdjHitProvider);
                effects.Add($"WeaponHitAdj {snap.WeaponAdjHitDelta:+#;-#;0}%{src}");
            }
            if (snap.TierBypassedByMaterial)
            {
                string src = !string.IsNullOrEmpty(snap.WeaponMatSource) ? $" <color=#77CCFF>[{snap.WeaponMatSource}]</color>" : string.Empty;
                effects.Add($"TierBypass{src}");
            }
            if (snap.BackstabMod != 0)
                effects.Add($"Backstab {snap.BackstabMod:+#;-#;0}%");
            if (snap.AdrenalineMod != 0)
                effects.Add($"Adren {snap.AdrenalineMod:+#;-#;0}%");
            if (snap.CritStrikeMod != 0)
                effects.Add($"CritStrike {snap.CritStrikeMod:+#;-#;0}%");
            else if (snap.CritStrikeRolled)
                effects.Add("CritStrike (Failed)");

            return effects.Count > 0 ? string.Join(" | ", effects) : RICH_NONE;
        }

        /// <summary>
        /// Reconstructs the player's raw pre-flat-modifier weapon damage roll by reversing post-roll
        /// damage reduction, backstab multipliers, flat stat/material bonuses, skeleton multipliers,
        /// and pre-multiplier swing/proficiency modifiers in exact DFU + CSF order.
        /// </summary>
        /// <param name="snap">The captured <see cref="LastPlayerAttackSnapshot"/> telemetry.</param>
        /// <returns>The non-negative reconstructed base weapon roll.</returns>
        internal static int ReconstructWeaponBaseRoll(LastPlayerAttackSnapshot snap)
        {
            // Reverse post-roll operations in exact DFU + CSF order:
            // Final -> (+ DefenderDR) -> (/3 if Backstab) -> (- Str/Mat/MatVs/Career/External flats)
            // -> (/2 if Silver vs Skeleton) -> (*2 if Edged vs Skeleton) -> (- SwingDmg - Prof/RaceDmg)
            int working = snap.DamageDealt + snap.DefenderDamageReduction;
            if (snap.BackstabTriggered)
                working /= 3;

            int postMultFlats = snap.StrengthDamageMod + snap.MaterialDamageMod +
                                snap.CustomMaterialVsDamage + snap.TargetBonusDamageMod +
                                snap.ExternalDamageDelta;
            working -= postMultFlats;

            if (snap.IsSkeletonSilverDouble)
                working /= 2;
            if (snap.IsSkeletonEdgedHalf)
                working *= 2;

            int preMultFlats = snap.SwingDamageMod + snap.ProfAndRaceDamageMod;
            return Mathf.Max(0, working - preMultFlats);
        }

        /// <summary>
        /// Builds the rich-text summary of special damage modifiers (skeleton multipliers, career/material
        /// vs-target damage, backstab, defender damage reduction breakdowns, on-hit poison/spell outcomes,
        /// external damage hooks, and custom property awareness) for an outgoing player attack.
        /// </summary>
        /// <param name="snap">The captured <see cref="LastPlayerAttackSnapshot"/> telemetry.</param>
        /// <returns>
        /// A comma-separated rich-text string of active damage modifiers, or <see cref="RICH_NONE"/>
        /// if none applied.
        /// </returns>
        /// <seealso cref="AppendDefenderDamageReductionEffects"/>
        /// <seealso cref="AppendOnHitOutcomeEffects"/>
        internal static string BuildDamageSpecialEffectsText(LastPlayerAttackSnapshot snap)
        {
            var effects = new List<string>(9);
            if (snap.IsSkeletonEdgedHalf)
                effects.Add("Edged vs Skeleton (÷2)");
            if (snap.IsSkeletonSilverDouble)
                effects.Add("Silver vs Skeleton (×2)");
            if (snap.TargetBonusDamageMod != 0)
                effects.Add($"CareerVs {snap.TargetBonusDamageMod:+#;-#;0}");
            if (snap.CustomMaterialVsDamage != 0)
            {
                string src = !string.IsNullOrEmpty(snap.CustomMaterialName) ? $" <color=#77CCFF>[{snap.CustomMaterialName}]</color>" : string.Empty;
                effects.Add($"MatVs {snap.CustomMaterialVsDamage:+#;-#;0}{src}");
            }
            if (snap.BackstabTriggered)
                effects.Add("Backstab (×3)");
            else if (snap.BackstabMod > 0)
                effects.Add("Backstab (×3 Failed)");

            AppendDefenderDamageReductionEffects(snap, effects);
            AppendOnHitOutcomeEffects(snap, effects);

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
        /// Forwards incoming enemy accuracy formatting to <see cref="CombatIncomingHudFormatter.BuildIncomingAccuracySpecialEffectsText"/>.
        /// </summary>
        internal static string BuildIncomingAccuracySpecialEffectsText(LastEnemyAttackSnapshot snap)
        {
            return CombatIncomingHudFormatter.BuildIncomingAccuracySpecialEffectsText(snap);
        }

        /// <summary>
        /// Forwards incoming enemy base-roll reconstruction to <see cref="CombatIncomingHudFormatter.ReconstructEnemyBaseRoll"/>.
        /// </summary>
        internal static int ReconstructEnemyBaseRoll(LastEnemyAttackSnapshot snap)
        {
            return CombatIncomingHudFormatter.ReconstructEnemyBaseRoll(snap);
        }

        /// <summary>
        /// Forwards incoming enemy damage formatting to <see cref="CombatIncomingHudFormatter.BuildIncomingDamageSpecialEffectsText"/>.
        /// </summary>
        internal static string BuildIncomingDamageSpecialEffectsText(LastEnemyAttackSnapshot snap)
        {
            return CombatIncomingHudFormatter.BuildIncomingDamageSpecialEffectsText(snap);
        }

        /// <summary>
        /// Formats any custom key-value properties attached to the attacking <paramref name="weaponMat"/>
        /// and any custom armor pieces protecting <paramref name="defender"/> on <paramref name="struckBodyPart"/>.
        /// </summary>
        /// <param name="weaponMat">The attacking weapon's custom material definition, if any.</param>
        /// <param name="defender">The defending <see cref="DaggerfallEntity"/>, if any.</param>
        /// <param name="struckBodyPart">The body-part slot index struck during the attack.</param>
        /// <returns>
        /// A semicolon-delimited summary of custom material properties, or <see langword="null"/> if none exist.
        /// </returns>
        /// <seealso cref="AppendSingleMaterialCustomProps"/>
        internal static string FormatCustomPropertiesAwareness(CustomMaterialDefinition weaponMat, DaggerfallEntity defender, int struckBodyPart)
        {
            var segments = new List<string>(2);
            AppendSingleMaterialCustomProps(weaponMat, segments);

            if (defender != null && CustomMaterialRegistry.HasAnyMaterials)
                AppendDefenderCustomProps(defender, struckBodyPart, segments);

            return segments.Count > 0 ? string.Join("; ", segments) : null;
        }

        /// <summary>
        /// Appends defender armor evasion breakdowns (vs-target, vs-weapon-type, vs-weapon-material,
        /// or aggregate target armor evade) to <paramref name="effects"/>.
        /// </summary>
        private static void AppendDefenderEvadeAccuracyEffects(LastPlayerAttackSnapshot snap, List<string> effects)
        {
            if (snap.DefenderEvadeHitMod == 0)
                return;

            string src = !string.IsNullOrEmpty(snap.DefenderArmorSource) ? $" <color=#77CCFF>[{snap.DefenderArmorSource}]</color>" : string.Empty;
            bool hasSubBreakdown = snap.DefenderTargetEvadeHitMod != 0 || snap.DefenderWeaponTypeEvadeHitMod != 0 || snap.DefenderWeaponMatEvadeHitMod != 0;
            if (!hasSubBreakdown)
            {
                effects.Add($"TargetArmorEvade {snap.DefenderEvadeHitMod:+#;-#;0}%{src}");
                return;
            }
            if (snap.DefenderTargetEvadeHitMod != 0)
                effects.Add($"ArmorVsTarget {snap.DefenderTargetEvadeHitMod:+#;-#;0}%{src}");
            if (snap.DefenderWeaponTypeEvadeHitMod != 0)
                effects.Add($"ArmorVsWepType {snap.DefenderWeaponTypeEvadeHitMod:+#;-#;0}%{src}");
            if (snap.DefenderWeaponMatEvadeHitMod != 0)
                effects.Add($"ArmorVsMat {snap.DefenderWeaponMatEvadeHitMod:+#;-#;0}%{src}");
        }

        /// <summary>
        /// Appends defender physical damage reduction breakdowns (flat DR, vs-target, vs-weapon-type,
        /// vs-weapon-material, or aggregate target DR) to <paramref name="effects"/>.
        /// </summary>
        private static void AppendDefenderDamageReductionEffects(LastPlayerAttackSnapshot snap, List<string> effects)
        {
            if (snap.SvaArmorAbsorption != 0)
                effects.Add($"ArmorAbsorb {-snap.SvaArmorAbsorption:+#;-#;0} <color=#4EC9B0>[SVA]</color>");

            int csfDrSum = snap.DefenderFlatDamageReduction + snap.DefenderTargetDamageReduction +
                           snap.DefenderWeaponTypeDamageReduction + snap.DefenderWeaponMatDamageReduction;
            int matDrTotal = snap.DefenderDamageReduction - snap.SvaArmorAbsorption;
            int pcaoDr = (string.Equals(snap.ArmorFormulaProvider, ModCompatKeys.MOD_PCAO, StringComparison.OrdinalIgnoreCase) && matDrTotal > csfDrSum)
                ? (matDrTotal - csfDrSum)
                : 0;
            if (pcaoDr > 0)
                effects.Add($"TargetArmor {-pcaoDr:+#;-#;0} <color=#FFAA55>[PCAO]</color>");

            int remainingDr = matDrTotal - pcaoDr;
            if (remainingDr == 0)
                return;

            string src = !string.IsNullOrEmpty(snap.DefenderArmorSourceDamage) ? $" <color=#77CCFF>[{snap.DefenderArmorSourceDamage}]</color>" : string.Empty;
            bool hasSubBreakdown = csfDrSum != 0;
            if (!hasSubBreakdown)
            {
                effects.Add($"TargetDR {-remainingDr:+#;-#;0}{src}");
                return;
            }
            if (snap.DefenderFlatDamageReduction != 0)
                effects.Add($"FlatDR {-snap.DefenderFlatDamageReduction:+#;-#;0}{src}");
            if (snap.DefenderTargetDamageReduction != 0)
                effects.Add($"ArmorVsTarget {-snap.DefenderTargetDamageReduction:+#;-#;0}{src}");
            if (snap.DefenderWeaponTypeDamageReduction != 0)
                effects.Add($"ArmorVsWepType {-snap.DefenderWeaponTypeDamageReduction:+#;-#;0}{src}");
            if (snap.DefenderWeaponMatDamageReduction != 0)
                effects.Add($"ArmorVsMat {-snap.DefenderWeaponMatDamageReduction:+#;-#;0}{src}");
        }

        /// <summary>
        /// Appends poison suppression, on-hit poison application, and on-hit magic effect outcomes
        /// to <paramref name="effects"/>.
        /// </summary>
        private static void AppendOnHitOutcomeEffects(LastPlayerAttackSnapshot snap, List<string> effects)
        {
            string src = !string.IsNullOrEmpty(snap.CustomMaterialName) ? $" <color=#77CCFF>[{snap.CustomMaterialName}]</color>" : string.Empty;
            if (snap.PoisonSuppressedByMaterial)
                effects.Add($"PoisonSuppressed{src}");
            if (!string.IsNullOrEmpty(snap.OnHitPoisonName))
            {
                string status = snap.OnHitPoisonSucceeded ? snap.OnHitPoisonName : $"{snap.OnHitPoisonName} Failed";
                effects.Add($"Poison ({status}){src}");
            }
            if (!string.IsNullOrEmpty(snap.OnHitEffectName))
            {
                string status = snap.OnHitEffectSucceeded ? snap.OnHitEffectName : $"{snap.OnHitEffectName} Failed";
                effects.Add($"OnHitEffect ({status}){src}");
            }
        }

        /// <summary>
        /// Collects deduplicated custom-material property summaries from equipped items protecting
        /// <paramref name="defender"/> on <paramref name="struckBodyPart"/>.
        /// </summary>
        private static void AppendDefenderCustomProps(DaggerfallEntity defender, int struckBodyPart, List<string> segments)
        {
            List<DaggerfallUnityItem> defItems = CustomMaterialDefenseResolver.GetPhysicalDefenseItemsForBodyPart(defender, struckBodyPart);
            if (defItems == null || defItems.Count == 0)
                defItems = CustomMaterialDefenseResolver.GetDistinctEquippedItems(defender);
            if (defItems == null)
                return;

            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < defItems.Count; i++)
            {
                CustomMaterialDefinition armMat = CustomMaterialRegistry.GetMaterialForItem(defItems[i]);
                if (armMat != null && seenIds.Add(armMat.MaterialId))
                    AppendSingleMaterialCustomProps(armMat, segments);
            }
        }

        /// <summary>
        /// Formats all non-null key-value entries in <see cref="CustomMaterialDefinition.CustomProperties"/>
        /// for a single material definition and appends the formatted segment to <paramref name="segments"/>.
        /// </summary>
        private static void AppendSingleMaterialCustomProps(CustomMaterialDefinition mat, List<string> segments)
        {
            if (mat == null || mat.CustomProperties == null || mat.CustomProperties.Count == 0)
                return;

            var pairs = new List<string>(mat.CustomProperties.Count);
            foreach (var kvp in mat.CustomProperties)
            {
                if (string.IsNullOrWhiteSpace(kvp.Key) || kvp.Value == null)
                    continue;

                string valText = kvp.Value is IEnumerable<string> strList
                    ? string.Join("/", strList)
                    : kvp.Value.ToString();
                pairs.Add($"{kvp.Key}={valText}");
            }

            if (pairs.Count > 0)
            {
                string label = !string.IsNullOrEmpty(mat.DisplayName) ? mat.DisplayName : mat.MaterialId;
                segments.Add($"CustomProps [{label}]: {string.Join(", ", pairs)}");
            }
        }
    }
}
