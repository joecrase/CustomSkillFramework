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
    internal static class CustomEquippedGearDebugPanel
    {
        private const string LABEL_NONE = "None";

        private static Vector2 scrollPos = Vector2.zero;

        public static int CountEquippedGear(PlayerEntity player)
        {
            DaggerfallUnityItem[] equipTable = player?.ItemEquipTable?.EquipTable;
            if (equipTable == null)
                return 0;

            int count = 0;
            var seenUids = new HashSet<ulong>();
            for (int i = 0; i < equipTable.Length; i++)
            {
                DaggerfallUnityItem item = equipTable[i];
                if (item == null || item.currentCondition <= 0)
                    continue;
                if (item.UID != 0 && !seenUids.Add(item.UID))
                    continue;
                if (item.ItemGroup != ItemGroups.Weapons && item.ItemGroup != ItemGroups.Armor)
                    continue;

                count++;
            }
            return count;
        }

        public static void DrawTabContent(PlayerEntity player)
        {
            DaggerfallUnityItem[] equipTable = player?.ItemEquipTable?.EquipTable;
            var gearRows = new List<(EquipSlots Slot, DaggerfallUnityItem Item, CustomMaterialDefinition CustomMat)>();
            int totalArmorRating = 0;
            int totalFlatDr = 0;

            if (equipTable != null)
            {
                var seenUids = new HashSet<ulong>();
                for (int i = 0; i < equipTable.Length; i++)
                {
                    DaggerfallUnityItem item = equipTable[i];
                    if (item == null || item.currentCondition <= 0)
                        continue;
                    if (item.UID != 0 && !seenUids.Add(item.UID))
                        continue;
                    if (item.ItemGroup != ItemGroups.Weapons && item.ItemGroup != ItemGroups.Armor)
                        continue;

                    CustomMaterialDefinition customMat = CustomMaterialRegistry.GetMaterialForItem(item);
                    gearRows.Add(((EquipSlots)i, item, customMat));

                    if (customMat != null)
                    {
                        if (item.ItemGroup == ItemGroups.Armor || item.IsShield)
                        {
                            totalArmorRating += item.IsArtifact ? customMat.ArmorRating / 2 : customMat.ArmorRating;
                            totalFlatDr += customMat.FlatDamageReduction;
                        }
                    }
                    else if (item.ItemGroup == ItemGroups.Armor)
                    {
                        totalArmorRating += item.GetMaterialArmorValue();
                    }
                }
            }

            // Active Weapon Breakdown (Respects WeaponManager.UsingRightHand and ignores LeftHand shields)
            bool usingRightHand = GameManager.Instance?.WeaponManager?.UsingRightHand ?? true;
            DaggerfallUnityItem activeWeapon = usingRightHand
                ? player.ItemEquipTable?.GetItem(EquipSlots.RightHand)
                : player.ItemEquipTable?.GetItem(EquipSlots.LeftHand);
            if (activeWeapon != null && (activeWeapon.IsShield || activeWeapon.ItemGroup != ItemGroups.Weapons))
                activeWeapon = null;

            short weaponSkillId = activeWeapon != null
                ? activeWeapon.GetWeaponSkillIDAsShort()
                : (short)DFCareer.Skills.HandToHand;

            string skillName = DaggerfallUnity.Instance.TextProvider.GetSkillName((DFCareer.Skills)weaponSkillId);
            int liveSkill = player.Skills.GetLiveSkillValue(weaponSkillId);

            CustomMaterialDefinition weaponCustomMat = activeWeapon != null
                ? CustomMaterialRegistry.GetMaterialForItem(activeWeapon)
                : null;
            int matToHit = 0;
            int matDamage = 0;
            int baseDmgMin = 1;
            int baseDmgMax = 4;
            if (activeWeapon != null)
            {
                matToHit = weaponCustomMat != null
                    ? weaponCustomMat.EffectiveToHitModifier
                    : FormulaHelper.CalculateWeaponToHit(activeWeapon);
                matDamage = weaponCustomMat != null
                    ? weaponCustomMat.DamageModifier
                    : activeWeapon.GetWeaponMaterialModifier();
                baseDmgMin = activeWeapon.GetBaseDamageMin();
                baseDmgMax = activeWeapon.GetBaseDamageMax();
            }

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
                CreateRichLabelStyle(12)
            );
            GUILayout.Label(
                $"<b>To-Hit Breakdown:</b> Skill <b>{liveSkill}%</b>  |  Material <b>{matToHit:+#;-#;0}%</b>  |  " +
                $"Proficiency <b>{profMods.toHitMod:+#;-#;0}%</b>  |  Racial <b>{racialMods.toHitMod:+#;-#;0}%</b>  |  " +
                $"Agility <b>{agilityToHit:+#;-#;0}%</b>  |  Enchant <b>{enchantToHit:+#;-#;0}%</b>  =>  " +
                $"<color=#88FF88><b>Net Base To-Hit: {netWeaponToHit}%</b></color>",
                CreateRichLabelStyle(11)
            );
            GUILayout.Label(
                $"<b>Damage Breakdown:</b> Base <b>{baseDmgMin}-{baseDmgMax}</b>  |  Material <b>{matDamage:+#;-#;0}</b>  |  " +
                $"Strength <b>{strengthDmg:+#;-#;0}</b>  |  Proficiency <b>{profMods.damageMod:+#;-#;0}</b>  |  " +
                $"Racial <b>{racialMods.damageMod:+#;-#;0}</b>  =>  " +
                $"<color=#FFCC66><b>Net Base Damage: {netDmgMin}-{netDmgMax}</b></color>",
                CreateRichLabelStyle(11)
            );
            if (weaponCustomMat != null && (weaponCustomMat.ToHitVsTarget.Count > 0 || weaponCustomMat.DamageVsTarget.Count > 0))
            {
                string vsHit = weaponCustomMat.ToHitVsTarget.Count > 0
                    ? "Hit: " + string.Join(", ", weaponCustomMat.ToHitVsTarget.Select(kv => $"{kv.Key} {kv.Value:+#;-#;0}%"))
                    : string.Empty;
                string vsDmg = weaponCustomMat.DamageVsTarget.Count > 0
                    ? "Dmg: " + string.Join(", ", weaponCustomMat.DamageVsTarget.Select(kv => $"{kv.Key} {kv.Value:+#;-#;0}"))
                    : string.Empty;
                string combinedVs = string.Join("  |  ", new[] { vsHit, vsDmg }.Where(s => !string.IsNullOrEmpty(s)));
                GUILayout.Label($"<color=#77CCFF><b>Target-Specific Bonuses:</b> {combinedVs}</color>", CreateRichLabelStyle(11));
            }
            GUILayout.EndVertical();
            GUILayout.Space(4f);

            // Table Header
            GUILayout.BeginHorizontal(GUI.skin.box);
            GUILayout.Label("<b>Slot</b>", CreateRichLabelStyle(11), GUILayout.Width(95f));
            GUILayout.Label("<b>Equipped Item</b>", CreateRichLabelStyle(11), GUILayout.Width(185f));
            GUILayout.Label("<b>Material</b>", CreateRichLabelStyle(11), GUILayout.Width(115f));
            GUILayout.Label("<b>Primary Stats</b>", CreateRichLabelStyle(11), GUILayout.Width(135f));
            GUILayout.Label("<b>Active Effects & Target Modifiers</b>", CreateRichLabelStyle(11));
            GUILayout.EndHorizontal();

            scrollPos = GUILayout.BeginScrollView(scrollPos, GUILayout.ExpandHeight(true));
            if (gearRows.Count == 0)
            {
                GUILayout.Label("No weapons or armor currently equipped.", CreateColoredLabelStyle(11, Color.gray));
            }
            else
            {
                for (int i = 0; i < gearRows.Count; i++)
                {
                    DrawGearRow(gearRows[i].Slot, gearRows[i].Item, gearRows[i].CustomMat);
                }
            }
            GUILayout.EndScrollView();
        }

        private static void DrawGearRow(EquipSlots slot, DaggerfallUnityItem item, CustomMaterialDefinition customMat)
        {
            GUILayout.BeginHorizontal();

            GUILayout.Label(slot.ToString(), CreateColoredLabelStyle(11, new Color(0.85f, 0.85f, 0.85f)), GUILayout.Width(95f));

            Color nameColor = customMat != null ? new Color(0.47f, 0.80f, 1.0f) : Color.white;
            GUILayout.Label(item.LongName.Trim(), CreateColoredLabelStyle(11, nameColor), GUILayout.Width(185f));

            if (customMat != null)
            {
                GUILayout.Label($"{customMat.DisplayName} [Custom]", CreateColoredLabelStyle(11, new Color(0.47f, 0.80f, 1.0f)), GUILayout.Width(115f));

                var details = new List<string>();
                string primaryStat;
                if (item.ItemGroup == ItemGroups.Weapons)
                {
                    primaryStat = $"Dmg {customMat.DamageModifier:+#;-#;0}, Hit {customMat.EffectiveToHitModifier:+#;-#;0}%";
                    if (customMat.IgnoreMaterialCheck)
                        details.Add("Hits all tiers");
                    else if (customMat.CanHitTargets.Count > 0 || customMat.CanHitTiers.Count > 0)
                        details.Add("Hits(" + string.Join(",", customMat.CanHitTargets.Concat(customMat.CanHitTiers.Select(t => t.ToString()))) + ")");
                    if (customMat.DamageVsTarget.Count > 0)
                        details.Add("DmgVs(" + string.Join(",", customMat.DamageVsTarget.Select(kv => $"{kv.Key}:{kv.Value:+#;-#;0}")) + ")");
                    if (customMat.ToHitVsTarget.Count > 0)
                        details.Add("HitVs(" + string.Join(",", customMat.ToHitVsTarget.Select(kv => $"{kv.Key}:{kv.Value:+#;-#;0}%")) + ")");
                    if (customMat.ApplyPoisonOnHit != Poisons.None && customMat.PoisonChance > 0)
                        details.Add($"{customMat.PoisonChance}% {customMat.ApplyPoisonOnHit}");
                    if (!string.IsNullOrWhiteSpace(customMat.ApplyEffectOnHit) && customMat.EffectChance > 0)
                        details.Add($"{customMat.EffectChance}% {customMat.ApplyEffectOnHit}");
                    if (!customMat.AllowPoison)
                        details.Add("No poison");
                }
                else
                {
                    int ar = item.IsArtifact ? customMat.ArmorRating / 2 : customMat.ArmorRating;
                    primaryStat = $"AR +{ar}, DR +{customMat.FlatDamageReduction}";
                    if (customMat.DamageReductionVsTarget.Count > 0)
                        details.Add("DRVs(" + string.Join(",", customMat.DamageReductionVsTarget.Select(kv => $"{kv.Key}:{kv.Value:+#;-#;0}")) + ")");
                    if (customMat.DefenseToHitVsTarget.Count > 0)
                        details.Add("EvadeVs(" + string.Join(",", customMat.DefenseToHitVsTarget.Select(kv => $"{kv.Key}:{kv.Value:+#;-#;0}%")) + ")");
                    if (customMat.DamageReductionVsWeaponType.Count > 0)
                        details.Add("DRVsType(" + string.Join(",", customMat.DamageReductionVsWeaponType.Select(kv => $"{kv.Key}:{kv.Value:+#;-#;0}")) + ")");
                    if (customMat.DefenseToHitVsWeaponType.Count > 0)
                        details.Add("EvadeVsType(" + string.Join(",", customMat.DefenseToHitVsWeaponType.Select(kv => $"{kv.Key}:{kv.Value:+#;-#;0}%")) + ")");
                    if (customMat.DamageReductionVsMaterial.Count > 0)
                        details.Add("DRVsMat(" + string.Join(",", customMat.DamageReductionVsMaterial.Select(kv => $"{kv.Key}:{kv.Value:+#;-#;0}")) + ")");
                    if (customMat.DefenseToHitVsMaterial.Count > 0)
                        details.Add("EvadeVsMat(" + string.Join(",", customMat.DefenseToHitVsMaterial.Select(kv => $"{kv.Key}:{kv.Value:+#;-#;0}%")) + ")");
                    if (customMat.SavingThrowModifiers.Count > 0)
                        details.Add("Saves(" + string.Join(",", customMat.SavingThrowModifiers.Select(kv => $"{kv.Key}:{kv.Value:+#;-#;0}")) + ")");
                    if (customMat.ElementalDamageReduction.Count > 0)
                        details.Add("ElemDR(" + string.Join(",", customMat.ElementalDamageReduction.Select(kv => $"{kv.Key}:{kv.Value:+#;-#;0}")) + ")");
                    if (!Mathf.Approximately(customMat.PoisonDurationMultiplier, 1.0f))
                        details.Add($"PoisonDur {customMat.PoisonDurationMultiplier:F2}x");
                }

                GUILayout.Label(primaryStat, CreateColoredLabelStyle(11, Color.white), GUILayout.Width(135f));
                string effStr = details.Count > 0 ? string.Join(" | ", details) : LABEL_NONE;
                GUILayout.Label(effStr, CreateColoredLabelStyle(11, new Color(0.75f, 0.92f, 1.0f), wrap: true), GUILayout.ExpandWidth(true));
            }
            else
            {
                if (item.ItemGroup == ItemGroups.Armor)
                {
                    int ar = item.GetMaterialArmorValue();
                    string matLabel = item.IsShield
                        ? "Shield"
                        : DaggerfallUnity.Instance.TextProvider.GetArmorMaterialName((ArmorMaterialTypes)item.NativeMaterialValue);
                    GUILayout.Label(matLabel, CreateColoredLabelStyle(11, new Color(0.95f, 0.85f, 0.55f)), GUILayout.Width(115f));
                    GUILayout.Label($"AR +{ar}", CreateColoredLabelStyle(11, Color.white), GUILayout.Width(135f));
                    GUILayout.Label(LABEL_NONE, CreateColoredLabelStyle(11, new Color(0.72f, 0.86f, 1.0f), wrap: true), GUILayout.ExpandWidth(true));
                }
                else
                {
                    int dmg = item.GetWeaponMaterialModifier();
                    int hit = FormulaHelper.CalculateWeaponToHit(item);
                    string matLabel = DaggerfallUnity.Instance.TextProvider.GetWeaponMaterialName((WeaponMaterialTypes)item.NativeMaterialValue);
                    GUILayout.Label(matLabel, CreateColoredLabelStyle(11, new Color(0.95f, 0.85f, 0.55f)), GUILayout.Width(115f));
                    GUILayout.Label($"Dmg {dmg:+#;-#;0}, Hit {hit:+#;-#;0}%", CreateColoredLabelStyle(11, Color.white), GUILayout.Width(135f));
                    GUILayout.Label(LABEL_NONE, CreateColoredLabelStyle(11, new Color(0.72f, 0.86f, 1.0f), wrap: true), GUILayout.ExpandWidth(true));
                }
            }


            GUILayout.EndHorizontal();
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