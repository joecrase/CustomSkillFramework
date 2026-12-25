using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Formats the compact "Special Effects &amp; Modifiers" column summary and renders the
    /// expandable bottom detail drawer (including quick-spawn/equip test buttons) when a
    /// material row is selected in <see cref="CustomMaterialDebugPanel"/>.
    /// </summary>
    /// <seealso cref="CustomMaterialDebugPanel"/>
    /// <seealso cref="CustomMaterialTableRenderer"/>
    internal static class CustomMaterialDetailDrawer
    {
        internal const string LABEL_NONE = "None";

        /// <summary>
        /// Builds the pipe-delimited summary string displayed in the table's "Special Effects &amp; Modifiers"
        /// column for a custom material definition.
        /// </summary>
        /// <param name="mat">The <see cref="CustomMaterialDefinition"/> to summarize.</param>
        /// <returns>
        /// A pipe-delimited (<c>" | "</c>) summary of active special effects, or <see cref="LABEL_NONE"/> if none apply.
        /// </returns>
        /// <seealso cref="AppendCombatModifierParts"/>
        /// <seealso cref="AppendFlagAndMultiplierParts"/>
        internal static string BuildEffectsColumnText(CustomMaterialDefinition mat)
        {
            if (mat == null)
                return LABEL_NONE;

            var parts = new List<string>();
            MaterialModifierFormatter.AppendTargetPenetrationParts(mat, parts);
            MaterialModifierFormatter.AppendOffensiveDictionaryParts(mat, parts, expandedStyle: false);
            MaterialModifierFormatter.AppendDefensiveDictionaryParts(mat, parts, expandedStyle: false);
            MaterialModifierFormatter.AppendOnHitAndRestrictionParts(mat, parts, expandedStyle: false, includeArmorMultipliers: true);

            return parts.Count > 0 ? string.Join(" | ", parts) : LABEL_NONE;
        }

        /// <summary>
        /// Renders the expandable bottom detail box for the currently selected vanilla or custom material row,
        /// including quick-spawn/equip test buttons for custom materials.
        /// </summary>
        /// <param name="row">The selected <see cref="CustomMaterialDebugPanel.MaterialRowData"/>.</param>
        /// <param name="player">The active <see cref="PlayerEntity"/> receiving spawned/applied test items.</param>
        /// <seealso cref="BuildExtraDetailParts"/>
        /// <seealso cref="DrawQuickTestActionButtons"/>
        internal static void DrawSelectedMaterialDrawer(CustomMaterialDebugPanel.MaterialRowData row, PlayerEntity player)
        {
            GUILayout.Space(4f);
            GUILayout.BeginVertical(GUI.skin.box);

            GUILayout.BeginHorizontal();
            GUILayout.Label($"<b>{row.DisplayName}</b>  <color=#AAAAAA>({row.SubtitleId})</color>", DebugGuiStyleCache.GetRichLabel(12, wordWrap: false));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Hide Details", GUILayout.Width(85f)))
                CustomMaterialDebugPanel.ClearSelectedRow();
            GUILayout.EndHorizontal();

            if (!row.IsCustom)
            {
                GUILayout.Label(row.VanillaSummary ?? string.Empty, DebugGuiStyleCache.GetColoredLabel(11, new Color(0.85f, 0.85f, 0.85f)));
                GUILayout.EndVertical();
                return;
            }

            CustomMaterialDefinition mat = row.CustomDef;
            if (!string.IsNullOrWhiteSpace(mat.TooltipDescription))
                GUILayout.Label($"<i>{mat.TooltipDescription}</i>", DebugGuiStyleCache.GetRichLabel(11, wordWrap: false));

            string canHitStr = ResolveCanHitDescription(mat);
            GUILayout.Label(
                $"<b>Can Hit:</b> {canHitStr}    |    <b>Condition:</b> {mat.ConditionMultiplier:F2}x (Wear {mat.ConditionLossMultiplier:F2}x, Repair {mat.RepairCostMultiplier:F2}x)    |    " +
                $"<b>Enchantable:</b> {(mat.CanBeEnchanted ? "Yes" : "No")}    |    <b>Poisonable:</b> {(mat.AllowPoison ? "Yes" : "No")}",
                DebugGuiStyleCache.GetRichLabel(11, wordWrap: false));

            List<string> extras = BuildExtraDetailParts(mat);
            if (extras.Count > 0)
            {
                GUILayout.Label(string.Join("  |  ", extras), DebugGuiStyleCache.GetColoredLabel(11, new Color(0.75f, 0.90f, 1.0f)));
            }

            DrawQuickTestActionButtons(mat, player);
            GUILayout.EndVertical();
        }

        /// <summary>
        /// Formats the human-readable target-tier penetration description for <paramref name="mat"/>.
        /// </summary>
        private static string ResolveCanHitDescription(CustomMaterialDefinition mat)
        {
            if (mat.IgnoreMaterialCheck)
                return "All Targets (IgnoreMaterialCheck)";
            if (mat.CanHitTargets.Count > 0 || mat.CanHitTiers.Count > 0)
                return string.Join(", ", mat.CanHitTargets.Concat(mat.CanHitTiers.Select(t => t.ToString())));
            return $"Up to {mat.EquivalentTier}";
        }

        /// <summary>
        /// Collects detailed modifier, saving-throw, elemental-DR, on-hit, and tag lines shown in
        /// the expanded detail drawer for <paramref name="mat"/>.
        /// </summary>
        private static List<string> BuildExtraDetailParts(CustomMaterialDefinition mat)
        {
            var extras = new List<string>();
            MaterialModifierFormatter.AppendOffensiveDictionaryParts(mat, extras, expandedStyle: true);
            MaterialModifierFormatter.AppendDefensiveDictionaryParts(mat, extras, expandedStyle: true);
            MaterialModifierFormatter.AppendOnHitAndRestrictionParts(mat, extras, expandedStyle: true, includeArmorMultipliers: false);
            if (!Mathf.Approximately(mat.SpellCostPenaltyMultiplier, 1.0f))
                extras.Add($"SpellCostMult: {mat.SpellCostPenaltyMultiplier:F2}x");
            if (mat.Tags.Count > 0)
                extras.Add("Tags: " + string.Join(", ", mat.Tags));
            return extras;
        }

        /// <summary>
        /// Draws the "Spawn Sword", "Spawn Cuirass", and "Apply to Right-Hand" quick test buttons
        /// inside the selected custom material detail drawer.
        /// </summary>
        /// <param name="mat">The selected <see cref="CustomMaterialDefinition"/>.</param>
        /// <param name="player">The active <see cref="PlayerEntity"/> receiving spawned or modified test gear.</param>
        private static void DrawQuickTestActionButtons(CustomMaterialDefinition mat, PlayerEntity player)
        {
            GUILayout.Space(2f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Spawn Sword", GUILayout.Width(105f)))
            {
                DaggerfallUnityItem sword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(sword, mat.MaterialId);
                player.Items.AddItem(sword);
                CustomMaterialDebugPanel.SetStatusBanner($"Spawned '{sword.shortName}' in inventory.");
            }
            if (GUILayout.Button("Spawn Cuirass", GUILayout.Width(110f)))
            {
                DaggerfallUnityItem cuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(cuirass, mat.MaterialId);
                player.Items.AddItem(cuirass);
                CustomMaterialDebugPanel.SetStatusBanner($"Spawned '{cuirass.shortName}' in inventory.");
            }
            if (GUILayout.Button("Apply to Right-Hand", GUILayout.Width(135f)))
            {
                DaggerfallUnityItem weapon = player.ItemEquipTable?.GetItem(EquipSlots.RightHand);
                if (weapon != null && CustomMaterialRegistry.ApplyMaterial(weapon, mat.MaterialId))
                    CustomMaterialDebugPanel.SetStatusBanner($"Applied '{mat.DisplayName}' to '{weapon.shortName}'.");
                else
                    CustomMaterialDebugPanel.SetStatusBanner("Equip a weapon in your right hand first.");
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }
    }
}