using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Renders individual equipped weapon and armor rows inside <see cref="CustomEquippedGearDebugPanel"/>,
    /// formatting custom-material primary stats and active combat/on-hit modifiers versus vanilla
    /// material baselines.
    /// </summary>
    /// <seealso cref="CustomEquippedGearDebugPanel"/>
    /// <seealso cref="EquippedWeaponSummaryRenderer"/>
    internal static class EquippedGearRowRenderer
    {
        private const string LABEL_NONE = "None";

        /// <summary>
        /// Draws a single equipped item row (Slot, Item Name, Material badge, Primary Stats, and
        /// Active Effects &amp; Target Modifiers) inside the equipped gear scroll view.
        /// </summary>
        /// <param name="slot">The <see cref="EquipSlots"/> slot containing <paramref name="item"/>.</param>
        /// <param name="item">The equipped <see cref="DaggerfallUnityItem"/>.</param>
        /// <param name="customMat">
        /// The item's <see cref="CustomMaterialDefinition"/>, or <see langword="null"/> if vanilla.
        /// </param>
        internal static void DrawGearRow(EquipSlots slot, DaggerfallUnityItem item, CustomMaterialDefinition customMat)
        {
            if (item == null)
            {
                CustomSkillFrameworkMod.LogTrace($"EquippedGearRowRenderer.DrawGearRow: early exit (null item in slot={slot}).");
                return;
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label(slot.ToString(), DebugGuiStyleCache.GetColoredLabel(11, new Color(0.85f, 0.85f, 0.85f)), GUILayout.Width(95f));

            Color nameColor = customMat != null ? new Color(0.47f, 0.80f, 1.0f) : Color.white;
            GUILayout.Label(item.LongName.Trim(), DebugGuiStyleCache.GetColoredLabel(11, nameColor), GUILayout.Width(185f));

            if (customMat != null)
                DrawCustomMaterialColumns(slot, item, customMat);
            else
                DrawVanillaMaterialColumns(slot, item);

            GUILayout.EndHorizontal();
        }

        /// <summary>
        /// Renders the Material, Primary Stats, and Active Effects columns for an item with a
        /// registered <see cref="CustomMaterialDefinition"/>.
        /// </summary>
        private static void DrawCustomMaterialColumns(EquipSlots slot, DaggerfallUnityItem item, CustomMaterialDefinition customMat)
        {
            GUILayout.Label($"{customMat.DisplayName} [Custom]", DebugGuiStyleCache.GetColoredLabel(11, new Color(0.47f, 0.80f, 1.0f)), GUILayout.Width(115f));

            string primaryStat;
            List<string> details;
            if (item.ItemGroup == ItemGroups.Weapons)
            {
                primaryStat = $"Dmg {customMat.DamageModifier:+#;-#;0}, Hit {customMat.EffectiveToHitModifier:+#;-#;0}%";
                details = BuildCustomWeaponDetails(customMat);
            }
            else
            {
                int scaledAr = CustomMaterialRriCompat.ResolveEffectiveArmorRating(item, customMat.ArmorRating);
                int ar = item.IsArtifact ? scaledAr / 2 : scaledAr;
                primaryStat = $"AR +{ar}, DR +{customMat.FlatDamageReduction}";
                details = BuildCustomArmorDetails(customMat);
            }

            string spellCostTag = ResolveSlotSpellCostLabel(slot);
            if (!string.IsNullOrEmpty(spellCostTag))
                details.Add(spellCostTag);

            GUILayout.Label(primaryStat, DebugGuiStyleCache.GetColoredLabel(11, Color.white), GUILayout.Width(135f));
            string effStr = details.Count > 0 ? string.Join(" | ", details) : LABEL_NONE;
            GUILayout.Label(effStr, DebugGuiStyleCache.GetColoredLabel(11, new Color(0.75f, 0.92f, 1.0f), wordWrap: true), GUILayout.ExpandWidth(true));
        }

        /// <summary>
        /// Collects active offensive/on-hit modifier summaries for an equipped custom-material weapon.
        /// </summary>
        private static List<string> BuildCustomWeaponDetails(CustomMaterialDefinition customMat)
        {
            var details = new List<string>();
            MaterialModifierFormatter.AppendTargetPenetrationParts(customMat, details);
            MaterialModifierFormatter.AppendOffensiveDictionaryParts(customMat, details, expandedStyle: false);
            if (customMat.ApplyPoisonOnHit != Poisons.None && customMat.PoisonChance > 0)
                details.Add($"{customMat.PoisonChance}% {customMat.ApplyPoisonOnHit}");
            if (!string.IsNullOrWhiteSpace(customMat.ApplyEffectOnHit) && customMat.EffectChance > 0)
                details.Add($"{customMat.EffectChance}% {customMat.ApplyEffectOnHit}");
            if (!customMat.AllowPoison)
                details.Add("No poison");

            return details;
        }

        /// <summary>
        /// Collects active defensive/resistance modifier summaries for an equipped custom-material armor piece or shield.
        /// </summary>
        private static List<string> BuildCustomArmorDetails(CustomMaterialDefinition customMat)
        {
            var details = new List<string>();
            MaterialModifierFormatter.AppendDefensiveDictionaryParts(customMat, details, expandedStyle: false);
            if (!Mathf.Approximately(customMat.PoisonDurationMultiplier, 1.0f))
                details.Add($"PoisonDur {customMat.PoisonDurationMultiplier:F2}x");

            return details;
        }

        /// <summary>
        /// Renders the Material, Primary Stats, and <see cref="LABEL_NONE"/> columns for a pure vanilla item.
        /// </summary>
        private static void DrawVanillaMaterialColumns(EquipSlots slot, DaggerfallUnityItem item)
        {
            Color matColor = new Color(0.95f, 0.85f, 0.55f);
            Color effectsColor = new Color(0.72f, 0.86f, 1.0f);
            string spellCostTag = ResolveSlotSpellCostLabel(slot);
            string effText = !string.IsNullOrEmpty(spellCostTag) ? spellCostTag : LABEL_NONE;

            if (item.ItemGroup == ItemGroups.Armor)
            {
                int ar = item.GetMaterialArmorValue();
                string matLabel = item.IsShield
                    ? "Shield"
                    : DaggerfallUnity.Instance.TextProvider.GetArmorMaterialName((ArmorMaterialTypes)item.NativeMaterialValue);
                GUILayout.Label(matLabel, DebugGuiStyleCache.GetColoredLabel(11, matColor), GUILayout.Width(115f));
                GUILayout.Label($"AR +{ar}", DebugGuiStyleCache.GetColoredLabel(11, Color.white), GUILayout.Width(135f));
                GUILayout.Label(effText, DebugGuiStyleCache.GetColoredLabel(11, effectsColor, wordWrap: true), GUILayout.ExpandWidth(true));
                return;
            }

            int dmg = item.GetWeaponMaterialModifier();
            int hit = FormulaHelper.CalculateWeaponToHit(item);
            string wepMatLabel = DaggerfallUnity.Instance.TextProvider.GetWeaponMaterialName((WeaponMaterialTypes)item.NativeMaterialValue);
            GUILayout.Label(wepMatLabel, DebugGuiStyleCache.GetColoredLabel(11, matColor), GUILayout.Width(115f));
            GUILayout.Label($"Dmg {dmg:+#;-#;0}, Hit {hit:+#;-#;0}%", DebugGuiStyleCache.GetColoredLabel(11, Color.white), GUILayout.Width(135f));
            GUILayout.Label(effText, DebugGuiStyleCache.GetColoredLabel(11, effectsColor, wordWrap: true), GUILayout.ExpandWidth(true));
        }

        private static string ResolveSlotSpellCostLabel(EquipSlots slot)
        {
            if (!MightyMagickCompat.IsEquipmentPenaltyActive)
                return null;

            DaggerfallUnityItem[] equipTable = DaggerfallWorkshop.Game.GameManager.Instance?.PlayerEntity?.ItemEquipTable?.EquipTable;
            if (equipTable == null)
                return null;

            var entries = new List<MightyMagickEquipmentPenaltyBridge.EquipmentSpellCostSlotEntry>(8);
            MightyMagickEquipmentPenaltyBridge.ComputeEquipmentPenaltyBreakdown(equipTable, entries, out _);
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].Slot == slot)
                {
                    string prefix = entries[i].PenaltyPercent < 0f ? "StaffFocus" : "SpellCost";
                    return $"{prefix} {entries[i].PenaltyPercent:+0.0;-0.0;0.0}%";
                }
            }
            return null;
        }
    }
}
