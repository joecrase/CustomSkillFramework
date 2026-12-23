using System.Linq;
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
    /// Renders the top summary box in <see cref="CustomEquippedGearDebugPanel"/> displaying the
    /// player's active hand weapon (or unarmed Hand-to-Hand), combined equipped material armor
    /// rating and flat DR, base to-hit breakdown, base damage range breakdown, and target-specific
    /// weapon bonuses.
    /// </summary>
    /// <seealso cref="CustomEquippedGearDebugPanel"/>
    /// <seealso cref="EquippedGearRowRenderer"/>
    internal static class EquippedWeaponSummaryRenderer
    {
        /// <summary>
        /// Draws the active weapon, combined material armor rating/DR, to-hit breakdown, damage
        /// breakdown, and target-specific weapon bonus summary box for <paramref name="player"/>.
        /// </summary>
        /// <param name="player">The active <see cref="PlayerEntity"/>.</param>
        /// <param name="totalArmorRating">Sum of custom and vanilla material armor ratings across equipped items.</param>
        /// <param name="totalFlatDr">Sum of flat physical damage reduction across equipped custom armor pieces.</param>
        internal static void DrawSummaryBanner(PlayerEntity player, int totalArmorRating, int totalFlatDr)
        {
            if (player == null)
            {
                CustomSkillFrameworkMod.LogTrace("EquippedWeaponSummaryRenderer.DrawSummaryBanner: early exit (player is null).");
                return;
            }

            DaggerfallUnityItem activeWeapon = ResolveActivePlayerWeapon(player, out bool usingRightHand);
            short weaponSkillId = activeWeapon != null
                ? activeWeapon.GetWeaponSkillIDAsShort()
                : (short)DFCareer.Skills.HandToHand;

            string skillName = DaggerfallUnity.Instance.TextProvider.GetSkillName((DFCareer.Skills)weaponSkillId);
            int liveSkill = player.Skills.GetLiveSkillValue(weaponSkillId);

            CustomMaterialDefinition weaponCustomMat = activeWeapon != null
                ? CustomMaterialRegistry.GetMaterialForItem(activeWeapon)
                : null;

            ComputeWeaponBaseStats(activeWeapon, weaponCustomMat, out int matToHit, out int matDamage, out int baseDmgMin, out int baseDmgMax);

            var profMods = FormulaHelper.CalculateProficiencyModifiers(player, activeWeapon);
            var racialMods = FormulaHelper.CalculateRacialModifiers(player, activeWeapon, player);
            int agilityToHit = FormulaHelper.ToHitModifier(player.Stats.LiveAgility);
            int enchantToHit = player.ChanceToHitModifier;
            int netWeaponToHit = liveSkill + matToHit + profMods.toHitMod + racialMods.toHitMod + agilityToHit + enchantToHit;

            int strengthDmg = FormulaHelper.DamageModifier(player.Stats.LiveStrength);
            int flatBonusDmg = matDamage + strengthDmg + profMods.damageMod + racialMods.damageMod;
            int netDmgMin = Mathf.Max(1, baseDmgMin + flatBonusDmg);
            int netDmgMax = Mathf.Max(netDmgMin, baseDmgMax + flatBonusDmg);

            GUILayout.BeginVertical(GUI.skin.box);
            string handTag = usingRightHand ? "Right Hand" : "Left Hand";
            string weaponTitle = activeWeapon != null ? $"{activeWeapon.LongName.Trim()} ({handTag})" : "Unarmed (Hand-to-Hand)";

            GUILayout.Label(
                $"<b>Active Weapon:</b> {weaponTitle}    |    <b>Weapon Skill ({skillName}):</b> {liveSkill}%    |    " +
                $"<b>Combined Material AR:</b> +{totalArmorRating}    |    <b>Flat DR:</b> +{totalFlatDr}",
                DebugGuiStyleCache.GetRichLabel(12, wordWrap: false));

            GUILayout.Label(
                $"<b>To-Hit Breakdown:</b> Skill <b>{liveSkill}%</b>  |  Material <b>{matToHit:+#;-#;0}%</b>  |  " +
                $"Proficiency <b>{profMods.toHitMod:+#;-#;0}%</b>  |  Racial <b>{racialMods.toHitMod:+#;-#;0}%</b>  |  " +
                $"Agility <b>{agilityToHit:+#;-#;0}%</b>  |  Enchant <b>{enchantToHit:+#;-#;0}%</b>  =>  " +
                $"<color=#88FF88><b>Net Base To-Hit: {netWeaponToHit}%</b></color>",
                DebugGuiStyleCache.GetRichLabel(11, wordWrap: false));

            GUILayout.Label(
                $"<b>Damage Breakdown:</b> Base <b>{baseDmgMin}-{baseDmgMax}</b>  |  Material <b>{matDamage:+#;-#;0}</b>  |  " +
                $"Strength <b>{strengthDmg:+#;-#;0}</b>  |  Proficiency <b>{profMods.damageMod:+#;-#;0}</b>  |  " +
                $"Racial <b>{racialMods.damageMod:+#;-#;0}</b>  =>  " +
                $"<color=#FFCC66><b>Net Base Damage: {netDmgMin}-{netDmgMax}</b></color>",
                DebugGuiStyleCache.GetRichLabel(11, wordWrap: false));

            DrawWeaponTargetBonuses(weaponCustomMat);
            DrawMightyMagickSpellCostSummary(player);
            GUILayout.EndVertical();
        }

        /// <summary>
        /// Resolves the player's active melee or ranged weapon, respecting
        /// <see cref="WeaponManager.UsingRightHand"/> and ignoring off-hand shields.
        /// </summary>
        private static DaggerfallUnityItem ResolveActivePlayerWeapon(PlayerEntity player, out bool usingRightHand)
        {
            usingRightHand = GameManager.Instance?.WeaponManager?.UsingRightHand ?? true;
            DaggerfallUnityItem activeWeapon = usingRightHand
                ? player.ItemEquipTable?.GetItem(EquipSlots.RightHand)
                : player.ItemEquipTable?.GetItem(EquipSlots.LeftHand);

            if (activeWeapon != null && (activeWeapon.IsShield || activeWeapon.ItemGroup != ItemGroups.Weapons))
                return null;

            return activeWeapon;
        }

        /// <summary>
        /// Computes material to-hit, material damage, and base min/max damage for
        /// <paramref name="activeWeapon"/> (or unarmed <c>1-4</c> defaults when <see langword="null"/>).
        /// </summary>
        private static void ComputeWeaponBaseStats(
            DaggerfallUnityItem activeWeapon,
            CustomMaterialDefinition weaponCustomMat,
            out int matToHit,
            out int matDamage,
            out int baseDmgMin,
            out int baseDmgMax)
        {
            if (activeWeapon == null)
            {
                matToHit = 0;
                matDamage = 0;
                baseDmgMin = 1;
                baseDmgMax = 4;
                return;
            }

            matToHit = weaponCustomMat != null
                ? weaponCustomMat.EffectiveToHitModifier
                : FormulaHelper.CalculateWeaponToHit(activeWeapon);
            matDamage = weaponCustomMat != null
                ? weaponCustomMat.DamageModifier
                : activeWeapon.GetWeaponMaterialModifier();
            baseDmgMin = activeWeapon.GetBaseDamageMin();
            baseDmgMax = activeWeapon.GetBaseDamageMax();
        }

        /// <summary>
        /// Renders the cyan target-specific hit/damage bonus line when <paramref name="weaponCustomMat"/>
        /// defines <see cref="CustomMaterialDefinition.ToHitVsTarget"/> or <see cref="CustomMaterialDefinition.DamageVsTarget"/>.
        /// </summary>
        private static void DrawWeaponTargetBonuses(CustomMaterialDefinition weaponCustomMat)
        {
            if (weaponCustomMat == null || (weaponCustomMat.ToHitVsTarget.Count == 0 && weaponCustomMat.DamageVsTarget.Count == 0))
                return;

            string vsHit = weaponCustomMat.ToHitVsTarget.Count > 0
                ? "Hit: " + string.Join(", ", weaponCustomMat.ToHitVsTarget.Select(kv => $"{kv.Key} {kv.Value:+#;-#;0}%"))
                : string.Empty;
            string vsDmg = weaponCustomMat.DamageVsTarget.Count > 0
                ? "Dmg: " + string.Join(", ", weaponCustomMat.DamageVsTarget.Select(kv => $"{kv.Key} {kv.Value:+#;-#;0}"))
                : string.Empty;
            string combinedVs = string.Join("  |  ", new[] { vsHit, vsDmg }.Where(s => !string.IsNullOrEmpty(s)));

            GUILayout.Label($"<color=#77CCFF><b>Target-Specific Bonuses:</b> {combinedVs}</color>", DebugGuiStyleCache.GetRichLabel(11, wordWrap: false));
        }

        /// <summary>
        /// Renders the net <c>MightyMagick</c> equipment spell-cost penalty/focus summary line
        /// when <see cref="MightyMagickCompat.IsEquipmentPenaltyActive"/> is <see langword="true"/>.
        /// </summary>
        private static void DrawMightyMagickSpellCostSummary(PlayerEntity player)
        {
            if (!MightyMagickCompat.IsEquipmentPenaltyActive || player?.ItemEquipTable?.EquipTable == null)
                return;

            var entries = new System.Collections.Generic.List<MightyMagickEquipmentPenaltyBridge.EquipmentSpellCostSlotEntry>(8);
            MightyMagickEquipmentPenaltyBridge.ComputeEquipmentPenaltyBreakdown(player.ItemEquipTable.EquipTable, entries, out float netPct);
            float factor = Mathf.Max(0.10f, 1f + (netPct / 100f));
            string netColor = netPct > 0.05f ? "#FF9977" : (netPct < -0.05f ? "#88FF88" : "#CCCCCC");
            string breakdownText = entries.Count > 0
                ? string.Join(", ", entries.Select(e => $"{e.Slot} {e.PenaltyPercent:+0.0;-0.0;0.0}%"))
                : "No equipped modifiers";

            GUILayout.Label(
                $"<b>MightyMagick Spell Cost:</b> <color={netColor}><b>{netPct:+0.0;-0.0;0.0}% ({factor:F2}x)</b></color>  <color=#B8DBFF>[{breakdownText}]</color>",
                DebugGuiStyleCache.GetRichLabel(11, wordWrap: false));
        }
    }
}
