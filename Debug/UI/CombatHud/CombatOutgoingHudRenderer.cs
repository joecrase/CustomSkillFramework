using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Renders the 6-line bottom-center outgoing player attack breakdown panel inside
    /// <see cref="CombatToHitHudOverlay"/> (Line 1 base accuracy, Line 2 crosshair target matchup,
    /// Lines 3–4 last swing hit roll &amp; special accuracy effects, and Lines 5–6 weapon damage &amp;
    /// special damage/on-hit effects).
    /// </summary>
    /// <seealso cref="CombatToHitHudOverlay"/>
    /// <seealso cref="CombatHudFormatter"/>
    internal static class CombatOutgoingHudRenderer
    {
        private const int HUD_LABEL_FONT_SIZE = 13;
        private const string COLOR_POSITIVE_HEX = "#88FF88";
        private const string COLOR_NEGATIVE_HEX = "#FF7777";
        private const string COLOR_ACCENT_HEX = "#77CCFF";
        private const string COLOR_MUTED_HEX = "#AAAAAA";
        private const string COLOR_WARN_HEX = "#FFAA66";

        /// <summary>
        /// Renders all 6 lines of the outgoing combat HUD panel for <paramref name="player"/>.
        /// </summary>
        /// <param name="player">The active <see cref="PlayerEntity"/>.</param>
        internal static void RenderAllLines(PlayerEntity player)
        {
            if (player == null)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("CombatOutgoingHudRenderer.RenderAllLines: early exit (player is null).");
                return;
            }

            DaggerfallUnityItem activeWeapon = CombatCrosshairScanner.GetActivePlayerWeapon(player);
            CrosshairBaseModifiers baseMods = RenderBaseHitLine(player, activeWeapon, out CustomMaterialDefinition weaponCustomMat);
            RenderCrosshairTargetLine(player, activeWeapon, weaponCustomMat, baseMods);

            LastPlayerAttackSnapshot snap = CombatAttackTelemetryStore.LastAttack;
            if (!snap.HasAttack)
            {
                RenderEmptyLastAttackLines();
                return;
            }

            RenderLastSwingLines(snap);
            RenderLastDamageLines(snap);
        }

        /// <summary>
        /// Renders Line 1 (weapon skill, material to-hit, proficiency, racial, and enchantment bonuses)
        /// and returns the computed <see cref="CrosshairBaseModifiers"/> for Line 2 reuse.
        /// </summary>
        private static CrosshairBaseModifiers RenderBaseHitLine(
            PlayerEntity player,
            DaggerfallUnityItem activeWeapon,
            out CustomMaterialDefinition weaponCustomMat)
        {
            short weaponSkillId = activeWeapon != null
                ? activeWeapon.GetWeaponSkillIDAsShort()
                : (short)DFCareer.Skills.HandToHand;

            string skillName = DaggerfallUnity.Instance.TextProvider.GetSkillName((DFCareer.Skills)weaponSkillId);
            int liveSkill = player.Skills.GetLiveSkillValue(weaponSkillId);
            int effectiveSkill;
            string skillDisplay = SvaCompatBridge.IsActive
                ? SvaCombatHudTelemetry.FormatOutgoingBaseSkillDisplay(player, activeWeapon, weaponSkillId, skillName, liveSkill, out effectiveSkill)
                : PcaoCombatHudTelemetry.FormatOutgoingBaseSkillDisplay(skillName, liveSkill, out effectiveSkill);

            weaponCustomMat = activeWeapon != null
                ? CustomMaterialRegistry.GetMaterialForItem(activeWeapon)
                : null;

            int matToHit = ComputeActiveWeaponMaterialToHit(activeWeapon, weaponCustomMat);
            var profMods = FormulaHelper.CalculateProficiencyModifiers(player, activeWeapon);
            var racialMods = FormulaHelper.CalculateRacialModifiers(player, activeWeapon, player);
            int enchantToHit = player.ChanceToHitModifier;

            var baseMods = new CrosshairBaseModifiers
            {
                LiveSkill = effectiveSkill,
                MaterialToHit = matToHit,
                ProficiencyToHit = profMods.toHitMod,
                RacialToHit = racialMods.toHitMod,
                EnchantToHit = enchantToHit
            };

            string overhaulMatBadge = ResolveActiveCombatOverhaulBadge();
            string matTag = weaponCustomMat != null
                ? $" <color={COLOR_ACCENT_HEX}>[{weaponCustomMat.DisplayName}]</color>{overhaulMatBadge}"
                : overhaulMatBadge;
            string basePrefix = $"{skillName} {liveSkill}% | Mat {matToHit:+#;-#;0}%{matTag} | Prof {profMods.toHitMod:+#;-#;0}% | Race {racialMods.toHitMod:+#;-#;0}% | Ench {enchantToHit:+#;-#;0}%";
            string baseLine = SvaCompatBridge.IsActive
                ? $"<b>Base:</b> {basePrefix} | {SvaCombatHudTelemetry.FormatOutgoingExtraTerms(player, activeWeapon, weaponSkillId, liveSkill)} => <color={COLOR_POSITIVE_HEX}><b>{baseMods.Total:+#;-#;0}%</b></color>"
                : $"<b>Base:</b> {skillDisplay} | Mat {matToHit:+#;-#;0}%{matTag} | Prof {profMods.toHitMod:+#;-#;0}% | Race {racialMods.toHitMod:+#;-#;0}% | Ench {enchantToHit:+#;-#;0}% => <color={COLOR_POSITIVE_HEX}><b>{baseMods.Total:+#;-#;0}%</b></color>";
            GUILayout.Label(baseLine, CreateRichStyle(HUD_LABEL_FONT_SIZE));

            return baseMods;
        }

        private static int ComputeActiveWeaponMaterialToHit(DaggerfallUnityItem activeWeapon, CustomMaterialDefinition weaponCustomMat)
        {
            if (activeWeapon == null)
                return 0;

            if (SvaCompatBridge.IsActive)
                return SvaAttackPipeline.ComputeSvaWeaponMaterialToHit(activeWeapon, weaponCustomMat);

            if (PcaoCompatBridge.IsArmorHitFormulaActive)
                return PcaoAttackPipeline.ComputePcaoWeaponMaterialToHit(activeWeapon, weaponCustomMat);

            return weaponCustomMat != null
                ? weaponCustomMat.EffectiveToHitModifier
                : FormulaHelper.CalculateWeaponToHit(activeWeapon);
        }

        private static string ResolveActiveCombatOverhaulBadge()
        {
            if (SvaCompatBridge.IsActive)
                return CombatFormulaPanelRenderer.FormatModBadge(ModCompatKeys.MOD_SVA);
            if (PcaoCompatBridge.IsArmorHitFormulaActive)
                return CombatFormulaPanelRenderer.FormatModBadge(ModCompatKeys.MOD_PCAO);
            return string.Empty;
        }

        /// <summary>
        /// Renders Line 2 (crosshair locked enemy name, reach/dead badge, target matchup terms, and net target modifier).
        /// </summary>
        private static void RenderCrosshairTargetLine(
            PlayerEntity player,
            DaggerfallUnityItem activeWeapon,
            CustomMaterialDefinition weaponCustomMat,
            CrosshairBaseModifiers baseMods)
        {
            EnemyEntity crosshairEnemy = CombatCrosshairScanner.FindCrosshairEnemy(out float targetDist);
            if (crosshairEnemy == null)
            {
                GUILayout.Label($"<b>Crosshair Target:</b> <color={COLOR_MUTED_HEX}>None</color>", CreateRichStyle(HUD_LABEL_FONT_SIZE));
                return;
            }

            int targetMod = CombatCrosshairHitEvaluator.ComputeLiveCrosshairHitChance(
                player, crosshairEnemy, activeWeapon, weaponCustomMat, baseMods, out string targetBreakdown);

            float reach = GameManager.Instance?.WeaponManager?.ScreenWeapon != null
                ? GameManager.Instance.WeaponManager.ScreenWeapon.Reach
                : WeaponManager.defaultWeaponReach;
            string reachTag = ResolveCrosshairReachTag(crosshairEnemy, targetDist, reach);

            GUILayout.Label(
                $"<b>Crosshair ({crosshairEnemy.Name}) {reachTag}:</b> {targetBreakdown} => " +
                $"<color={COLOR_ACCENT_HEX}><b>Target Mod: {targetMod:+#;-#;0}%</b></color>",
                CreateRichStyle(HUD_LABEL_FONT_SIZE));
        }

        /// <summary>
        /// Resolves the colored <c>[DEAD]</c>, <c>[In Reach]</c>, or distance badge for the crosshair target.
        /// </summary>
        private static string ResolveCrosshairReachTag(EnemyEntity enemy, float targetDist, float reach)
        {
            if (enemy.CurrentHealth <= 0)
                return $"<color={COLOR_NEGATIVE_HEX}>[DEAD]</color>";
            if (targetDist <= reach)
                return $"<color={COLOR_POSITIVE_HEX}>[In Reach]</color>";
            return $"<color={COLOR_WARN_HEX}>[{targetDist:F1}m]</color>";
        }

        /// <summary>
        /// Renders Lines 3–6 placeholder rows when no outgoing player attack has been recorded yet.
        /// </summary>
        private static void RenderEmptyLastAttackLines()
        {
            GUILayout.Label($"<b>Last Swing:</b> <color={COLOR_MUTED_HEX}>No attacks recorded yet</color>", CreateRichStyle(HUD_LABEL_FONT_SIZE));
            GUILayout.Label($"<b>Accuracy Special Effects:</b> <color={COLOR_MUTED_HEX}>—</color>", CreateRichStyle(HUD_LABEL_FONT_SIZE));
            GUILayout.Label($"<b>Weapon & Damage:</b> <color={COLOR_MUTED_HEX}>—</color>", CreateRichStyle(HUD_LABEL_FONT_SIZE));
            GUILayout.Label($"<b>Damage Special Effects:</b> <color={COLOR_MUTED_HEX}>—</color>", CreateRichStyle(HUD_LABEL_FONT_SIZE));
        }

        /// <summary>
        /// Renders Lines 3 and 4 (pre-armor accuracy, struck body-part armor roll, swing modifier,
        /// special accuracy total, clamped hit chance vs. rolled value, and accuracy special effects).
        /// </summary>
        private static void RenderLastSwingLines(LastPlayerAttackSnapshot snap)
        {
            if (snap.IsIneffectiveMaterial)
            {
                GUILayout.Label(
                    $"<b>Last Swing vs {snap.TargetName}:</b> <color={COLOR_NEGATIVE_HEX}><b>[INEFFECTIVE MATERIAL — Requires {snap.RequiredMaterialTier}]</b></color>",
                    CreateRichStyle(HUD_LABEL_FONT_SIZE));
                GUILayout.Label($"<b>Accuracy Special Effects:</b> <color={COLOR_MUTED_HEX}>Blocked by material tier</color>", CreateRichStyle(HUD_LABEL_FONT_SIZE));
                return;
            }

            string outcomeColor = snap.IsHit ? COLOR_POSITIVE_HEX : COLOR_NEGATIVE_HEX;
            string outcomeText = snap.IsHit ? "HIT" : "MISS";

            string partName = snap.BodyPart >= 0 && snap.BodyPart <= (int)BodyParts.Feet
                ? ((BodyParts)snap.BodyPart).ToString()
                : "Body";
            string armorSrc = CombatFormulaPanelRenderer.FormatModBadge(snap.ArmorFormulaProvider);
            string hitResolverTag = CombatFormulaPanelRenderer.FormatModBadge(snap.SuccessfulHitProvider);
            int specialAccTotal = snap.WeaponVsTargetHitMod + snap.DefenderEvadeHitMod +
            snap.WeaponAdjHitDelta + snap.BackstabMod +
            snap.AdrenalineMod + snap.CritStrikeMod;
            int rawSum = snap.PreSwingPreAcChance + snap.TargetArmorMod +
            snap.SwingToHitMod + specialAccTotal;
            string clampNote = rawSum != snap.FinalClampedChance ? $" (Raw {rawSum}%->Clamp)" : string.Empty;
            string swingLabel = !string.IsNullOrEmpty(snap.SwingDirection) ? snap.SwingDirection : "None";
            GUILayout.Label(
                $"<b>Last Swing vs {snap.TargetName}:</b> Pre-Swing {snap.PreSwingPreAcChance}% | " +
                $"{partName} Armor {snap.TargetArmorMod:+#;-#;0}%{armorSrc} | " +
                $"Swing {swingLabel} ({snap.SwingToHitMod:+#;-#;0}%) | " +
                $"Special {specialAccTotal:+#;-#;0}% => " +
                $"<b>Chance {snap.FinalClampedChance}%{clampNote} vs Rolled {snap.RolledValue}</b>{hitResolverTag} " +
                $"<color={outcomeColor}><b>[{outcomeText}]</b></color>",
                CreateRichStyle(HUD_LABEL_FONT_SIZE));
            string accSpecials = CombatHudFormatter.BuildAccuracySpecialEffectsText(snap);
            GUILayout.Label($"<b>Accuracy Special Effects:</b> {accSpecials}", CreateRichStyle(HUD_LABEL_FONT_SIZE));
        }
        /// 
        /// Renders Lines 5 and 6 (reconstructed base weapon roll, STR/material/swing/proficiency/racial
        /// modifiers, total damage dealt, and special damage/on-hit effects).
        /// 
        private static void RenderLastDamageLines(LastPlayerAttackSnapshot snap)
        {
            string wepLabel = !string.IsNullOrEmpty(snap.WeaponName) ? snap.WeaponName : "Unarmed";
            if (!snap.IsHit || snap.DamageDealt <= 0)
            {
                string reason = snap.IsIneffectiveMaterial ? "Ineffective material" : "No damage dealt";
                GUILayout.Label($"<b>Weapon & Damage ({wepLabel}):</b> <color={COLOR_MUTED_HEX}>{reason} (0)</color>", CreateRichStyle(HUD_LABEL_FONT_SIZE));
                GUILayout.Label($"<b>Damage Special Effects:</b> <color={COLOR_MUTED_HEX}>None</color>", CreateRichStyle(HUD_LABEL_FONT_SIZE));
                return;
            }
            int impliedRoll = CombatHudFormatter.ReconstructWeaponBaseRoll(snap);
            string dmgSpecials = CombatHudFormatter.BuildDamageSpecialEffectsText(snap);
            string dmgSwingLabel = !string.IsNullOrEmpty(snap.SwingDirection) ? snap.SwingDirection : "None";
            int flatSpecialDmg = snap.TargetBonusDamageMod + snap.CustomMaterialVsDamage +
            snap.ExternalDamageDelta - snap.DefenderDamageReduction;
            GUILayout.Label(
                $"<b>Weapon & Damage ({wepLabel}):</b> Roll ~{impliedRoll} | STR {snap.StrengthDamageMod:+#;-#;0} | " +
                $"Mat {snap.MaterialDamageMod:+#;-#;0} | Swing {dmgSwingLabel} ({snap.SwingDamageMod:+#;-#;0}) | " +
                $"Prof/Race {snap.ProfAndRaceDamageMod:+#;-#;0} | Special {flatSpecialDmg:+#;-#;0} => " +
                $"<color={COLOR_POSITIVE_HEX}><b>Total Damage: {snap.DamageDealt}</b></color>",
                CreateRichStyle(HUD_LABEL_FONT_SIZE));
            GUILayout.Label($"<b>Damage Special Effects:</b> {dmgSpecials}", CreateRichStyle(HUD_LABEL_FONT_SIZE));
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