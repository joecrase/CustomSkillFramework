using System;
using System.Collections.Generic;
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
    internal static class CustomMaterialDebugPanel
    {
        private enum MaterialSortColumn
        {
            Default,
            Name,
            Tier,
            Offense,
            Defense,
            EnchantMult,
            ValueWeight
        }

        private struct MaterialRowData
        {
            public string RowKey;
            public string DisplayName;
            public string SubtitleId;
            public int MaterialValue;
            public bool IsCustom;
            public string TierLabel;
            public int TierSortOrder;
            public int DamageMod;
            public int ToHitMod;
            public int ArmorRating;
            public int FlatDr;
            public float WeaponEnchMult;
            public float ArmorEnchMult;
            public float ValueMult;
            public float WeightMult;
            public CustomMaterialDefinition CustomDef;
            public string VanillaSummary;

        }

        private const string LABEL_NONE = "None";

        private static Vector2 scrollPos = Vector2.zero;
        private static string filterText = string.Empty;
        private static bool showVanillaMaterials = true;
        private static MaterialSortColumn sortColumn = MaterialSortColumn.Default;
        private static bool sortAscending = true;
        private static string selectedRowKey = null;
        private static string statusBanner = null;



        public static void DrawTabContent(PlayerEntity player)
        {
            Dictionary<string, int> customEquipped = CustomMaterialEquipmentTracker.GetEquippedCustomMaterials(player);

            int totalCustomEquipped = customEquipped.Values.Sum();

            string eqSummary = totalCustomEquipped > 0
                ? string.Join(", ", customEquipped.Select(kv =>
                {
                    CustomMaterialDefinition def = CustomMaterialRegistry.GetById(kv.Key);
                    string label = def != null ? def.DisplayName : kv.Key;
                    return $"{label} (x{kv.Value})";
                }))
                : "None";

            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label(
                $"<b>Registered Custom Materials:</b> {CustomMaterialRegistry.DefinitionsById.Count}    |    " +
                $"<b>Equipped Custom Gear:</b> {eqSummary}",
                CreateRichLabelStyle(12)
            );
            if (!string.IsNullOrEmpty(statusBanner))
            {
                GUILayout.Label($"<color=#88FF88>{statusBanner}</color>", CreateRichLabelStyle(11));
            }
            GUILayout.EndVertical();

            // Filter, Vanilla Toggle & Sort Reset
            GUILayout.BeginHorizontal();
            GUILayout.Label("Filter:", GUILayout.Width(42f));
            filterText = GUILayout.TextField(filterText, GUILayout.Width(210f));
            if (!string.IsNullOrEmpty(filterText) && GUILayout.Button("Clear", GUILayout.Width(50f)))
                filterText = string.Empty;

            GUILayout.Space(12f);
            showVanillaMaterials = GUILayout.Toggle(showVanillaMaterials, " Show Vanilla Materials", GUILayout.Width(165f));

            GUILayout.FlexibleSpace();
            if (sortColumn != MaterialSortColumn.Default && GUILayout.Button("Reset Sort", GUILayout.Width(85f)))
            {
                sortColumn = MaterialSortColumn.Default;
                sortAscending = true;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);



            // Clickable Sortable Headers
            GUILayout.BeginHorizontal(GUI.skin.box);
            DrawSortHeader("Material Name", MaterialSortColumn.Name, 170f);
            DrawSortHeader("Tier", MaterialSortColumn.Tier, 72f);
            DrawSortHeader("Dmg / Hit", MaterialSortColumn.Offense, 78f);
            DrawSortHeader("Armor / DR", MaterialSortColumn.Defense, 84f);
            DrawSortHeader("Ench (W/A)", MaterialSortColumn.EnchantMult, 84f);
            DrawSortHeader("Val / Wt", MaterialSortColumn.ValueWeight, 74f);
            GUILayout.Label("<b>Special Effects & Modifiers</b>", CreateRichLabelStyle(11), GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();


            // Gather Rows
            var rows = new List<MaterialRowData>();

            foreach (var kvp in CustomMaterialRegistry.DefinitionsById)
            {
                CustomMaterialDefinition mat = kvp.Value;
                if (!MatchesFilter(mat.DisplayName) && !MatchesFilter(mat.MaterialId))
                    continue;

                rows.Add(new MaterialRowData
                {
                    RowKey = "custom:" + mat.MaterialId,
                    DisplayName = mat.DisplayName,
                    SubtitleId = $"{mat.MaterialId} (#{mat.MaterialValue})",
                    MaterialValue = mat.MaterialValue,
                    IsCustom = true,
                    TierLabel = mat.EquivalentTier.ToString(),
                    TierSortOrder = 100 + (int)mat.EquivalentTier,
                    DamageMod = mat.DamageModifier,
                    ToHitMod = mat.EffectiveToHitModifier,
                    ArmorRating = mat.ArmorRating,
                    FlatDr = mat.FlatDamageReduction,
                    WeaponEnchMult = mat.WeaponEnchantmentMultiplier,
                    ArmorEnchMult = mat.EffectiveArmorEnchantmentMultiplier,
                    ValueMult = mat.ValueMultiplier,
                    WeightMult = mat.WeightMultiplier,
                    CustomDef = mat,
                    VanillaSummary = null
                });
            }

            if (showVanillaMaterials)
            {
                AppendVanillaMaterialRows(rows);
            }


            if (sortColumn != MaterialSortColumn.Default)
            {
                rows.Sort(CompareRows);
            }

            MaterialRowData? selectedRow = null;
            scrollPos = GUILayout.BeginScrollView(scrollPos, GUILayout.ExpandHeight(true));
            if (rows.Count == 0)
            {
                GUILayout.Label("No materials match the current filter. Run 'csf_test_material' in console to register a test material.", CreateColoredLabelStyle(11, Color.gray));
            }
            else
            {
                for (int i = 0; i < rows.Count; i++)
                {
                    bool isSelected = string.Equals(selectedRowKey, rows[i].RowKey, StringComparison.OrdinalIgnoreCase);
                    if (isSelected)
                        selectedRow = rows[i];

                    DrawMaterialRow(rows[i], isSelected);
                }
            }
            GUILayout.EndScrollView();

            if (selectedRow.HasValue)
            {
                DrawSelectedMaterialDrawer(selectedRow.Value, player);
            }
        }

        private static void AppendVanillaMaterialRows(List<MaterialRowData> rows)
        {
            // Armor-only vanilla tiers (Leather = 0x0000, Chain = 0x0100)
            AddVanillaRow(rows, "vanilla:Leather", "Leather (Armor)", "ArmorMaterialTypes.Leather (0x0000)", 0,
                "Leather", -2, 0, 0, 3, 0f, FormulaHelper.GetArmorEnchantmentMultiplier(ArmorMaterialTypes.Leather),
                "Vanilla light armor material. Armor Rating +3, Enchantment Multiplier 0%.");

            AddVanillaRow(rows, "vanilla:Chain", "Chain (Armor)", "ArmorMaterialTypes.Chain (0x0100)", 0x0100,
                "Chain", -1, 0, 0, 6, 0f, FormulaHelper.GetArmorEnchantmentMultiplier(ArmorMaterialTypes.Chain),
                "Vanilla medium armor material. Armor Rating +6, Enchantment Multiplier 0%.");

            AddVanillaRow(rows, "vanilla:Shield", "Shield (Vanilla)", "GetShieldArmorValue() (Buckler..Tower)", 0,
                "Shield", -3, 0, 0, 2, 0f, 0f,
                "Vanilla shields: Buckler (+1 AR), Round (+2 AR), Kite (+3 AR), Tower (+4 AR). Protects covered body parts.");



            // Standard 10 weapon & plate armor material tiers (0..9)
            WeaponMaterialTypes[] weaponTiers =
            {
                WeaponMaterialTypes.Iron,
                WeaponMaterialTypes.Steel,
                WeaponMaterialTypes.Silver,
                WeaponMaterialTypes.Elven,
                WeaponMaterialTypes.Dwarven,
                WeaponMaterialTypes.Mithril,
                WeaponMaterialTypes.Adamantium,
                WeaponMaterialTypes.Ebony,
                WeaponMaterialTypes.Orcish,
                WeaponMaterialTypes.Daedric
            };

            for (int i = 0; i < weaponTiers.Length; i++)
            {
                WeaponMaterialTypes wt = weaponTiers[i];
                ArmorMaterialTypes at = (ArmorMaterialTypes)(0x0200 + (int)wt);

                int dmgMod = GetVanillaWeaponDamageModifier(wt);
                int hitMod = dmgMod * 10;
                int armorRating = GetVanillaPlateArmorValue(at);
                float wEnch = FormulaHelper.GetWeaponEnchantmentMultiplier(wt);
                float aEnch = FormulaHelper.GetArmorEnchantmentMultiplier(at);

                AddVanillaRow(rows, "vanilla:" + wt, wt.ToString(), $"Weapon={wt} ({(int)wt}) / Plate=0x{0x0200 + (int)wt:X3}", (int)wt,
                    wt.ToString(), (int)wt, dmgMod, hitMod, armorRating, wEnch, aEnch,
                    $"Vanilla tier {(int)wt} ({wt}): Weapon Dmg {dmgMod:+#;-#;0}, To-Hit {hitMod:+#;-#;0}%, Plate Armor Rating +{armorRating}, Enchantment Multiplier {wEnch:+#0%;-#0%;0%}.");
            }
        }

        private static void AddVanillaRow(
            List<MaterialRowData> rows,
            string key,
            string displayName,
            string subtitle,
            int matValue,
            string tierLabel,
            int tierSortOrder,
            int dmgMod,
            int hitMod,
            int armorRating,
            float wEnch,
            float aEnch,
            string summary)
        {
            if (!MatchesFilter(displayName) && !MatchesFilter(subtitle))
                return;

            rows.Add(new MaterialRowData
            {
                RowKey = key,
                DisplayName = displayName,
                SubtitleId = subtitle,
                MaterialValue = matValue,
                IsCustom = false,
                TierLabel = tierLabel,
                TierSortOrder = tierSortOrder,
                DamageMod = dmgMod,
                ToHitMod = hitMod,
                ArmorRating = armorRating,
                FlatDr = 0,
                WeaponEnchMult = wEnch,
                ArmorEnchMult = aEnch,
                ValueMult = 1.0f,
                WeightMult = 1.0f,
                CustomDef = null,
                VanillaSummary = summary
            });
        }

        private static int GetVanillaWeaponDamageModifier(WeaponMaterialTypes wt)
        {
            switch (wt)
            {
                case WeaponMaterialTypes.Iron: return -1;
                case WeaponMaterialTypes.Steel:
                case WeaponMaterialTypes.Silver: return 0;
                case WeaponMaterialTypes.Elven: return 1;
                case WeaponMaterialTypes.Dwarven: return 2;
                case WeaponMaterialTypes.Mithril:
                case WeaponMaterialTypes.Adamantium: return 3;
                case WeaponMaterialTypes.Ebony: return 4;
                case WeaponMaterialTypes.Orcish: return 5;
                case WeaponMaterialTypes.Daedric: return 6;
                default: return 0;
            }
        }
        private static int GetVanillaPlateArmorValue(ArmorMaterialTypes at)
        {
            switch (at)
            {
                case ArmorMaterialTypes.Iron: return 7;
                case ArmorMaterialTypes.Steel:
                case ArmorMaterialTypes.Silver: return 9;
                case ArmorMaterialTypes.Elven: return 11;
                case ArmorMaterialTypes.Dwarven: return 13;
                case ArmorMaterialTypes.Mithril:
                case ArmorMaterialTypes.Adamantium: return 15;
                case ArmorMaterialTypes.Ebony: return 17;
                case ArmorMaterialTypes.Orcish: return 19;
                case ArmorMaterialTypes.Daedric: return 21;
                default: return 0;
            }
        }
        private static void DrawSortHeader(string label, MaterialSortColumn column, float width)
        {
            string indicator = string.Empty;
            if (sortColumn == column)
                indicator = sortAscending ? " ▲" : " ▼";
            GUIStyle headerStyle = DebugGuiStyleCache.GetBoldLeftHeaderButton();
            if (GUILayout.Button(label + indicator, headerStyle, GUILayout.Width(width), GUILayout.Height(22f)))
            {
                if (sortColumn == column)
                {
                    sortAscending = !sortAscending;
                }
                else
                {
                    sortColumn = column;
                    sortAscending = (column == MaterialSortColumn.Name || column == MaterialSortColumn.Tier);
                }
            }
        }
        private static int CompareRows(MaterialRowData a, MaterialRowData b)
        {
            int cmp = 0;
            switch (sortColumn)
            {
                case MaterialSortColumn.Name:
                    cmp = string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
                    break;
                case MaterialSortColumn.Tier:
                    cmp = a.TierSortOrder.CompareTo(b.TierSortOrder);
                    break;
                case MaterialSortColumn.Offense:
                    cmp = a.DamageMod.CompareTo(b.DamageMod);
                    if (cmp == 0) cmp = a.ToHitMod.CompareTo(b.ToHitMod);
                    break;
                case MaterialSortColumn.Defense:
                    cmp = a.ArmorRating.CompareTo(b.ArmorRating);
                    if (cmp == 0) cmp = a.FlatDr.CompareTo(b.FlatDr);
                    break;
                case MaterialSortColumn.EnchantMult:
                    cmp = a.WeaponEnchMult.CompareTo(b.WeaponEnchMult);
                    break;
                case MaterialSortColumn.ValueWeight:
                    cmp = a.ValueMult.CompareTo(b.ValueMult);
                    break;
            }
            if (cmp == 0)
                cmp = string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
            return sortAscending ? cmp : -cmp;
        }
        private static void DrawMaterialRow(MaterialRowData row, bool isSelected)
        {
            GUIStyle rowBox = isSelected ? GUI.skin.box : GUIStyle.none;
            GUILayout.BeginHorizontal(rowBox);
            // Name + Custom Badge
            GUILayout.BeginHorizontal(GUILayout.Width(170f));
            if (GUILayout.Button(row.DisplayName, CreateColoredLabelStyle(11, isSelected ? new Color(1f, 0.92f, 0.5f) : Color.white)))
            {
                selectedRowKey = isSelected ? null : row.RowKey;
            }
            if (row.IsCustom)
                GUILayout.Label("[Custom]", CreateColoredLabelStyle(11, new Color(0.47f, 0.80f, 1.0f)));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.Label(row.TierLabel, CreateColoredLabelStyle(11, new Color(0.95f, 0.85f, 0.55f)), GUILayout.Width(72f));
            GUILayout.Label($"{row.DamageMod:+#;-#;0} / {row.ToHitMod:+#;-#;0}%", CreateColoredLabelStyle(11, Color.white), GUILayout.Width(78f));
            GUILayout.Label($"AR {row.ArmorRating:+#;-#;0} / DR {row.FlatDr}", CreateColoredLabelStyle(11, Color.white), GUILayout.Width(84f));
            GUILayout.Label($"{row.WeaponEnchMult:+#0%;-#0%;0%} / {row.ArmorEnchMult:+#0%;-#0%;0%}", CreateColoredLabelStyle(11, Color.white), GUILayout.Width(84f));
            GUILayout.Label($"{row.ValueMult:F1}x / {row.WeightMult:F1}x", CreateColoredLabelStyle(11, Color.white), GUILayout.Width(74f));

            string effectsText = row.IsCustom ? BuildEffectsColumnText(row.CustomDef) : LABEL_NONE;
            Color effectsColor = row.IsCustom && effectsText != LABEL_NONE
                ? new Color(0.75f, 0.92f, 1.0f)
                : new Color(0.72f, 0.86f, 1.0f);
            GUILayout.Label(effectsText, CreateColoredLabelStyle(11, effectsColor, wrap: true), GUILayout.ExpandWidth(true));

            GUILayout.EndHorizontal();
        }

        private static string BuildEffectsColumnText(CustomMaterialDefinition mat)
        {
            if (mat == null)
                return LABEL_NONE;

            var parts = new List<string>();
            if (mat.IgnoreMaterialCheck)
                parts.Add("Hits all tiers");
            else if (mat.CanHitTargets.Count > 0 || mat.CanHitTiers.Count > 0)
                parts.Add("Hits(" + string.Join(",", mat.CanHitTargets.Concat(mat.CanHitTiers.Select(t => t.ToString()))) + ")");

            if (mat.DamageVsTarget.Count > 0)
                parts.Add("DmgVs(" + string.Join(",", mat.DamageVsTarget.Select(kv => $"{kv.Key}:{kv.Value:+#;-#;0}")) + ")");
            if (mat.ToHitVsTarget.Count > 0)
                parts.Add("HitVs(" + string.Join(",", mat.ToHitVsTarget.Select(kv => $"{kv.Key}:{kv.Value:+#;-#;0}%")) + ")");
            if (mat.DamageReductionVsTarget.Count > 0)
                parts.Add("DRVs(" + string.Join(",", mat.DamageReductionVsTarget.Select(kv => $"{kv.Key}:{kv.Value:+#;-#;0}")) + ")");
            if (mat.DefenseToHitVsTarget.Count > 0)
                parts.Add("EvadeVs(" + string.Join(",", mat.DefenseToHitVsTarget.Select(kv => $"{kv.Key}:{kv.Value:+#;-#;0}%")) + ")");
            if (mat.DamageReductionVsWeaponType.Count > 0)
                parts.Add("DRVsType(" + string.Join(",", mat.DamageReductionVsWeaponType.Select(kv => $"{kv.Key}:{kv.Value:+#;-#;0}")) + ")");
            if (mat.DefenseToHitVsWeaponType.Count > 0)
                parts.Add("EvadeVsType(" + string.Join(",", mat.DefenseToHitVsWeaponType.Select(kv => $"{kv.Key}:{kv.Value:+#;-#;0}%")) + ")");
            if (mat.DamageReductionVsMaterial.Count > 0)
                parts.Add("DRVsMat(" + string.Join(",", mat.DamageReductionVsMaterial.Select(kv => $"{kv.Key}:{kv.Value:+#;-#;0}")) + ")");
            if (mat.DefenseToHitVsMaterial.Count > 0)
                parts.Add("EvadeVsMat(" + string.Join(",", mat.DefenseToHitVsMaterial.Select(kv => $"{kv.Key}:{kv.Value:+#;-#;0}%")) + ")");
            if (mat.SavingThrowModifiers.Count > 0)
                parts.Add("Saves(" + string.Join(",", mat.SavingThrowModifiers.Select(kv => $"{kv.Key}:{kv.Value:+#;-#;0}")) + ")");
            if (mat.ElementalDamageReduction.Count > 0)
                parts.Add("ElemDR(" + string.Join(",", mat.ElementalDamageReduction.Select(kv => $"{kv.Key}:{kv.Value:+#;-#;0}")) + ")");
            if (!Mathf.Approximately(mat.PoisonDurationMultiplier, 1.0f))
                parts.Add($"PoisonDur {mat.PoisonDurationMultiplier:F2}x");
            if (mat.ApplyPoisonOnHit != Poisons.None && mat.PoisonChance > 0)
                parts.Add($"{mat.PoisonChance}% {mat.ApplyPoisonOnHit}");
            if (!string.IsNullOrWhiteSpace(mat.ApplyEffectOnHit) && mat.EffectChance > 0)
                parts.Add($"{mat.EffectChance}% {mat.ApplyEffectOnHit}");
            if (!mat.CanBeEnchanted)
                parts.Add("No enchant");
            if (!mat.AllowPoison)
                parts.Add("No poison");
            if (!Mathf.Approximately(mat.ConditionMultiplier, 1.0f))
                parts.Add($"Cond {mat.ConditionMultiplier:F2}x");
            if (!Mathf.Approximately(mat.ConditionLossMultiplier, 1.0f))
                parts.Add($"Wear {mat.ConditionLossMultiplier:F2}x");

            return parts.Count > 0 ? string.Join(" | ", parts) : LABEL_NONE;
        }

        private static void DrawSelectedMaterialDrawer(MaterialRowData row, PlayerEntity player)
        {
            GUILayout.Space(4f);
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{row.DisplayName}  <color=#AAAAAA>({row.SubtitleId})", CreateRichLabelStyle(12));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Hide Details", GUILayout.Width(85f)))
                selectedRowKey = null;
            GUILayout.EndHorizontal();
            if (!row.IsCustom)
            {
                GUILayout.Label(row.VanillaSummary ?? string.Empty, CreateColoredLabelStyle(11, new Color(0.85f, 0.85f, 0.85f)));
                GUILayout.EndVertical();
                return;
            }
            CustomMaterialDefinition mat = row.CustomDef;
            if (!string.IsNullOrWhiteSpace(mat.TooltipDescription))
                GUILayout.Label($"{mat.TooltipDescription}", CreateRichLabelStyle(11));
            string canHitStr = mat.IgnoreMaterialCheck
            ? "All Targets (IgnoreMaterialCheck)"
            : (mat.CanHitTargets.Count > 0 || mat.CanHitTiers.Count > 0)
            ? string.Join(", ", mat.CanHitTargets.Concat(mat.CanHitTiers.Select(t => t.ToString())))
            : $"Up to {mat.EquivalentTier}";
            GUILayout.Label(
            $"Can Hit: {canHitStr}    |    Condition: {mat.ConditionMultiplier:F2}x (Wear {mat.ConditionLossMultiplier:F2}x, Repair {mat.RepairCostMultiplier:F2}x)    |    " +
            $"Enchantable: {(mat.CanBeEnchanted ? "Yes" : "No")}    |    Poisonable: {(mat.AllowPoison ? "Yes" : "No")}",
            CreateRichLabelStyle(11)
            );
            var extras = new List<string>();
            if (mat.DamageVsTarget.Count > 0)
                extras.Add("DmgVs: " + string.Join(", ", mat.DamageVsTarget.Select(kv => $"{kv.Key} {kv.Value:+#;-#;0}")));
            if (mat.ToHitVsTarget.Count > 0)
                extras.Add("HitVs: " + string.Join(", ", mat.ToHitVsTarget.Select(kv => $"{kv.Key} {kv.Value:+#;-#;0}%")));
            if (mat.DamageReductionVsTarget.Count > 0)
                extras.Add("DRVs: " + string.Join(", ", mat.DamageReductionVsTarget.Select(kv => $"{kv.Key} {kv.Value:+#;-#;0}")));
            if (mat.DefenseToHitVsTarget.Count > 0)
                extras.Add("EvadeVs: " + string.Join(", ", mat.DefenseToHitVsTarget.Select(kv => $"{kv.Key} {kv.Value:+#;-#;0}%")));
            if (mat.DamageReductionVsWeaponType.Count > 0)
                extras.Add("DRVsType: " + string.Join(", ", mat.DamageReductionVsWeaponType.Select(kv => $"{kv.Key} {kv.Value:+#;-#;0}")));
            if (mat.DefenseToHitVsWeaponType.Count > 0)
                extras.Add("EvadeVsType: " + string.Join(", ", mat.DefenseToHitVsWeaponType.Select(kv => $"{kv.Key} {kv.Value:+#;-#;0}%")));
            if (mat.DamageReductionVsMaterial.Count > 0)
                extras.Add("DRVsMat: " + string.Join(", ", mat.DamageReductionVsMaterial.Select(kv => $"{kv.Key} {kv.Value:+#;-#;0}")));
            if (mat.DefenseToHitVsMaterial.Count > 0)
                extras.Add("EvadeVsMat: " + string.Join(", ", mat.DefenseToHitVsMaterial.Select(kv => $"{kv.Key} {kv.Value:+#;-#;0}%")));
            if (mat.SavingThrowModifiers.Count > 0)
                extras.Add("Saves: " + string.Join(", ", mat.SavingThrowModifiers.Select(kv => $"{kv.Key} {kv.Value:+#;-#;0}")));
            if (mat.ElementalDamageReduction.Count > 0)
                extras.Add("ElemDR: " + string.Join(", ", mat.ElementalDamageReduction.Select(kv => $"{kv.Key} {kv.Value:+#;-#;0}")));
            if (mat.ApplyPoisonOnHit != Poisons.None && mat.PoisonChance > 0)
                extras.Add($"OnHit Poison: {mat.PoisonChance}% {mat.ApplyPoisonOnHit}");
            if (!string.IsNullOrWhiteSpace(mat.ApplyEffectOnHit) && mat.EffectChance > 0)
                extras.Add($"OnHit Effect: {mat.EffectChance}% {mat.ApplyEffectOnHit}");
            if (mat.Tags.Count > 0)
                extras.Add("Tags: " + string.Join(", ", mat.Tags));
            if (extras.Count > 0)
            {
                GUILayout.Label(string.Join("  |  ", extras), CreateColoredLabelStyle(11, new Color(0.75f, 0.90f, 1.0f)));
            }
            // Quick In-Game Test Buttons
            GUILayout.Space(2f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Spawn Sword", GUILayout.Width(105f)))
            {
                DaggerfallUnityItem sword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(sword, mat.MaterialId);
                player.Items.AddItem(sword);
                statusBanner = $"Spawned '{sword.shortName}' in inventory.";
            }
            if (GUILayout.Button("Spawn Cuirass", GUILayout.Width(110f)))
            {
                DaggerfallUnityItem cuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(cuirass, mat.MaterialId);
                player.Items.AddItem(cuirass);
                statusBanner = $"Spawned '{cuirass.shortName}' in inventory.";
            }
            if (GUILayout.Button("Apply to Right-Hand", GUILayout.Width(135f)))
            {
                DaggerfallUnityItem weapon = player.ItemEquipTable?.GetItem(EquipSlots.RightHand);
                if (weapon != null && CustomMaterialRegistry.ApplyMaterial(weapon, mat.MaterialId))
                    statusBanner = $"Applied '{mat.DisplayName}' to '{weapon.shortName}'.";
                else
                    statusBanner = "Equip a weapon in your right hand first.";
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }
        private static bool MatchesFilter(string text)
        {
            if (string.IsNullOrWhiteSpace(filterText))
                return true;
            return !string.IsNullOrEmpty(text) &&
            text.IndexOf(filterText.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;
        }
        private static GUIStyle CreateColoredLabelStyle(int fontSize, Color color, bool wrap = false)
        {
            return DebugGuiStyleCache.GetColoredLabel(fontSize, color, wordWrap: wrap);
        }

        private static GUIStyle CreateRichLabelStyle(int fontSize)
        {
            return DebugGuiStyleCache.GetRichLabel(fontSize, wordWrap: false);
        }

    }
}