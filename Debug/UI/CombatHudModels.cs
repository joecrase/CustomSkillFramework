using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework

{
    public struct LastPlayerAttackSnapshot
    {
        public bool HasAttack;
        public bool IsIneffectiveMaterial;
        public string RequiredMaterialTier;
        public string TargetName;
        public string WeaponName;
        public string SwingDirection;
        public int SwingToHitMod;
        public int SwingDamageMod;
        public int BodyPart;
        public int PreSwingPreAcChance;
        public int TargetArmorMod;
        public string ArmorFormulaProvider;
        public int MaterialTargetToHitMod;
        public int WeaponVsTargetHitMod;
        public string WeaponMatSource;
        public int DefenderEvadeHitMod;
        public int DefenderTargetEvadeHitMod;
        public int DefenderWeaponTypeEvadeHitMod;
        public int DefenderWeaponMatEvadeHitMod;
        public string DefenderArmorSource;
        public int WeaponAdjHitDelta;
        public string WeaponAdjHitProvider;
        public string SuccessfulHitProvider;
        public int BackstabMod;
        public bool BackstabTriggered;
        public int AdrenalineMod;
        public bool CritStrikeRolled;
        public int CritStrikeMod;
        public int FinalClampedChance;
        public int RolledValue;
        public bool IsHit;
        public int StrengthDamageMod;
        public int MaterialDamageMod;
        public int ProfAndRaceDamageMod;
        public int TargetBonusDamageMod;
        public int CustomMaterialVsDamage;
        public string CustomMaterialName;
        public int DefenderDamageReduction;
        public int DefenderFlatDamageReduction;
        public int DefenderTargetDamageReduction;
        public int DefenderWeaponTypeDamageReduction;
        public int DefenderWeaponMatDamageReduction;
        public string DefenderArmorSourceDamage;
        public bool IsSkeletonEdgedHalf;
        public bool IsSkeletonSilverDouble;
        public bool TierBypassedByMaterial;
        public bool PoisonSuppressedByMaterial;
        public string CustomPropsAwareness;
        public string OnHitPoisonName;
        public bool OnHitPoisonSucceeded;
        public string OnHitEffectName;
        public bool OnHitEffectSucceeded;
        public int ExternalDamageDelta;
        public string ExternalDamageProvider;
        public int DamageDealt;
        internal void ApplyDamageDefenseBreakdown(CustomMaterialDefenseResolver.PhysicalDefenseBreakdown breakdown)
        {
            DefenderDamageReduction = breakdown.TotalDamageReduction;
            DefenderFlatDamageReduction = breakdown.FlatDamageReduction;
            DefenderTargetDamageReduction = breakdown.TargetDamageReduction;
            DefenderWeaponTypeDamageReduction = breakdown.WeaponTypeDamageReduction;
            DefenderWeaponMatDamageReduction = breakdown.WeaponMaterialDamageReduction;
            DefenderArmorSourceDamage = breakdown.ContributingMaterials;
        }
    }

    public struct LastEnemyAttackSnapshot
    {
        public bool HasAttack;
        public bool IsIneffectiveMaterial;
        public string RequiredMaterialTier;
        public string AttackerName;
        public string AttackSourceName;
        public string EnemyWeaponMatSource;
        public bool IsMonsterMultiAttack;
        public int MonsterAttackCount;
        public int MonsterHitsLanded;
        public string MonsterSlotRollSummary;
        public string MonsterSlotDamageSummary;
        public string PlayerReflexesLabel;
        public int PlayerReflexesChance;
        public bool EvadedByReflexes;
        public int BodyPart;
        public int PreAcHitChance;
        public string AttackerSkillName;
        public int AttackerSkillValue;
        public int AttackerEnchantHitMod;
        public int AgiDiffHitMod;
        public int LuckDiffHitMod;
        public int PlayerDodgeHitMod;
        public int BaseAdjustmentHitMod;
        public int AdrenalineHitMod;
        public int WeaponMaterialHitMod;
        public int EnemyWeaponVsTargetHitMod;
        public int PlayerArmorRollMod;
        public string ArmorFormulaProvider;
        public int PlayerAvoidHitBioMod;
        public int PlayerEvadeHitMod;
        public int PlayerTargetEvadeHitMod;
        public int PlayerWeaponTypeEvadeHitMod;
        public int PlayerWeaponMatEvadeHitMod;
        public string PlayerArmorSource;
        public int WeaponAdjHitDelta;
        public string WeaponAdjHitProvider;
        public string SuccessfulHitProvider;
        public int FinalClampedChance;
        public int RolledValue;
        public bool IsHit;
        public int AttackerStrengthDamageMod;
        public int WeaponMaterialDamageMod;
        public int EnemyCareerVsPlayerDamageMod;
        public int EnemyWeaponVsPlayerDamageMod;
        public int PlayerDamageReduction;
        public int PlayerFlatDamageReduction;
        public int PlayerTargetDamageReduction;
        public int PlayerWeaponTypeDamageReduction;
        public int PlayerWeaponMatDamageReduction;
        public string PlayerArmorSourceDamage;
        public string CustomPropsAwareness;
        public int ExternalDamageDelta;
        public string ExternalDamageProvider;
        public int DamageDealt;

        internal void ApplyPlayerDefenseBreakdown(CustomMaterialDefenseResolver.PhysicalDefenseBreakdown breakdown)
        {
            PlayerEvadeHitMod = breakdown.TotalToHitMod;
            PlayerTargetEvadeHitMod = breakdown.TargetToHitMod;
            PlayerWeaponTypeEvadeHitMod = breakdown.WeaponTypeToHitMod;
            PlayerWeaponMatEvadeHitMod = breakdown.WeaponMaterialToHitMod;
            PlayerArmorSource = breakdown.ContributingMaterials;

            PlayerDamageReduction = breakdown.TotalDamageReduction;
            PlayerFlatDamageReduction = breakdown.FlatDamageReduction;
            PlayerTargetDamageReduction = breakdown.TargetDamageReduction;
            PlayerWeaponTypeDamageReduction = breakdown.WeaponTypeDamageReduction;
            PlayerWeaponMatDamageReduction = breakdown.WeaponMaterialDamageReduction;
            PlayerArmorSourceDamage = breakdown.ContributingMaterials;
        }
    }

    internal static class CombatHudFormatter
    {
        internal static string BuildAccuracySpecialEffectsText(LastPlayerAttackSnapshot snap)
        {
            var effects = new List<string>(8);
            if (snap.WeaponVsTargetHitMod != 0)
            {
                string src = !string.IsNullOrEmpty(snap.WeaponMatSource) ? $" <color=#77CCFF>[{snap.WeaponMatSource}]</color>" : string.Empty;
                effects.Add($"MatVs {snap.WeaponVsTargetHitMod:+#;-#;0}%{src}");
            }
            if (snap.DefenderEvadeHitMod != 0)
            {
                string src = !string.IsNullOrEmpty(snap.DefenderArmorSource) ? $" <color=#77CCFF>[{snap.DefenderArmorSource}]</color>" : string.Empty;
                bool hasSubBreakdown = snap.DefenderTargetEvadeHitMod != 0 || snap.DefenderWeaponTypeEvadeHitMod != 0 || snap.DefenderWeaponMatEvadeHitMod != 0;
                if (hasSubBreakdown)
                {
                    if (snap.DefenderTargetEvadeHitMod != 0)
                        effects.Add($"ArmorVsTarget {snap.DefenderTargetEvadeHitMod:+#;-#;0}%{src}");
                    if (snap.DefenderWeaponTypeEvadeHitMod != 0)
                        effects.Add($"ArmorVsWepType {snap.DefenderWeaponTypeEvadeHitMod:+#;-#;0}%{src}");
                    if (snap.DefenderWeaponMatEvadeHitMod != 0)
                        effects.Add($"ArmorVsMat {snap.DefenderWeaponMatEvadeHitMod:+#;-#;0}%{src}");
                }
                else
                {
                    effects.Add($"TargetArmorEvade {snap.DefenderEvadeHitMod:+#;-#;0}%{src}");
                }
            }
            if (snap.WeaponAdjHitDelta != 0)
            {
                string src = !string.IsNullOrEmpty(snap.WeaponAdjHitProvider) ? $" <color=#FFD27F>[{snap.WeaponAdjHitProvider}]</color>" : string.Empty;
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

            return effects.Count > 0 ? string.Join(" | ", effects) : "<color=#AAAAAA>None</color>";
        }

        internal static int ReconstructWeaponBaseRoll(LastPlayerAttackSnapshot snap)
        {
            // Reverse post-roll operations in exact DFU + CSF order:
            // Final -> (+ DefenderDR) -> (/3 if Backstab) -> (- CustomMatDmg - CustomMatVsDmg - ExternalDamageDelta - CareerEnemyDmg - MatDmg - StrDmg)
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
            if (snap.DefenderDamageReduction != 0)
            {
                string src = !string.IsNullOrEmpty(snap.DefenderArmorSourceDamage) ? $" <color=#77CCFF>[{snap.DefenderArmorSourceDamage}]</color>" : string.Empty;
                bool hasSubBreakdown = snap.DefenderFlatDamageReduction != 0 || snap.DefenderTargetDamageReduction != 0 ||
                                       snap.DefenderWeaponTypeDamageReduction != 0 || snap.DefenderWeaponMatDamageReduction != 0;
                if (hasSubBreakdown)
                {
                    if (snap.DefenderFlatDamageReduction != 0)
                        effects.Add($"FlatDR {-snap.DefenderFlatDamageReduction:+#;-#;0}{src}");
                    if (snap.DefenderTargetDamageReduction != 0)
                        effects.Add($"ArmorVsTarget {-snap.DefenderTargetDamageReduction:+#;-#;0}{src}");
                    if (snap.DefenderWeaponTypeDamageReduction != 0)
                        effects.Add($"ArmorVsWepType {-snap.DefenderWeaponTypeDamageReduction:+#;-#;0}{src}");
                    if (snap.DefenderWeaponMatDamageReduction != 0)
                        effects.Add($"ArmorVsMat {-snap.DefenderWeaponMatDamageReduction:+#;-#;0}{src}");
                }
                else
                {
                    effects.Add($"TargetDR {-snap.DefenderDamageReduction:+#;-#;0}{src}");
                }
            }
            if (snap.PoisonSuppressedByMaterial)
            {
                string src = !string.IsNullOrEmpty(snap.CustomMaterialName) ? $" <color=#77CCFF>[{snap.CustomMaterialName}]</color>" : string.Empty;
                effects.Add($"PoisonSuppressed{src}");
            }
            if (!string.IsNullOrEmpty(snap.OnHitPoisonName))
            {
                string src = !string.IsNullOrEmpty(snap.CustomMaterialName) ? $" <color=#77CCFF>[{snap.CustomMaterialName}]</color>" : string.Empty;
                string status = snap.OnHitPoisonSucceeded ? snap.OnHitPoisonName : $"{snap.OnHitPoisonName} Failed";
                effects.Add($"Poison ({status}){src}");
            }
            if (!string.IsNullOrEmpty(snap.OnHitEffectName))
            {
                string src = !string.IsNullOrEmpty(snap.CustomMaterialName) ? $" <color=#77CCFF>[{snap.CustomMaterialName}]</color>" : string.Empty;
                string status = snap.OnHitEffectSucceeded ? snap.OnHitEffectName : $"{snap.OnHitEffectName} Failed";
                effects.Add($"OnHitEffect ({status}){src}");
            }
            if (snap.ExternalDamageDelta != 0 || !string.IsNullOrEmpty(snap.ExternalDamageProvider))
            {
                string src = !string.IsNullOrEmpty(snap.ExternalDamageProvider) ? $" <color=#FFD27F>[{snap.ExternalDamageProvider}]</color>" : string.Empty;
                effects.Add($"DmgHook {snap.ExternalDamageDelta:+#;-#;0}{src}");
            }
            if (!string.IsNullOrEmpty(snap.CustomPropsAwareness))
                effects.Add($"<color=#DDA0DD>{snap.CustomPropsAwareness}</color>");
            return effects.Count > 0 ? string.Join(", ", effects) : "<color=#AAAAAA>None</color>";
        }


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
            if (snap.PlayerEvadeHitMod != 0)
            {
                string src = !string.IsNullOrEmpty(snap.PlayerArmorSource) ? $" <color=#77CCFF>[{snap.PlayerArmorSource}]</color>" : string.Empty;
                if (snap.PlayerTargetEvadeHitMod != 0)
                    effects.Add($"YourArmorVsTarget {snap.PlayerTargetEvadeHitMod:+#;-#;0}%{src}");
                if (snap.PlayerWeaponTypeEvadeHitMod != 0)
                    effects.Add($"YourArmorVsWepType {snap.PlayerWeaponTypeEvadeHitMod:+#;-#;0}%{src}");
                if (snap.PlayerWeaponMatEvadeHitMod != 0)
                    effects.Add($"YourArmorVsMat {snap.PlayerWeaponMatEvadeHitMod:+#;-#;0}%{src}");
            }
            if (snap.WeaponAdjHitDelta != 0)
            {
                string src = !string.IsNullOrEmpty(snap.WeaponAdjHitProvider) ? $" <color=#FFD27F>[{snap.WeaponAdjHitProvider}]</color>" : string.Empty;
                effects.Add($"WeaponHitAdj {snap.WeaponAdjHitDelta:+#;-#;0}%{src}");
            }
            return effects.Count > 0 ? string.Join(" | ", effects) : "<color=#AAAAAA>None</color>";
        }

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
            if (snap.PlayerDamageReduction != 0)
            {
                string src = !string.IsNullOrEmpty(snap.PlayerArmorSourceDamage) ? $" <color=#77CCFF>[{snap.PlayerArmorSourceDamage}]</color>" : string.Empty;
                if (snap.PlayerFlatDamageReduction != 0)
                    effects.Add($"YourFlatDR {-snap.PlayerFlatDamageReduction:+#;-#;0}{src}");
                if (snap.PlayerTargetDamageReduction != 0)
                    effects.Add($"YourArmorVsTarget {-snap.PlayerTargetDamageReduction:+#;-#;0}{src}");
                if (snap.PlayerWeaponTypeDamageReduction != 0)
                    effects.Add($"YourArmorVsWepType {-snap.PlayerWeaponTypeDamageReduction:+#;-#;0}{src}");
                if (snap.PlayerWeaponMatDamageReduction != 0)
                    effects.Add($"YourArmorVsMat {-snap.PlayerWeaponMatDamageReduction:+#;-#;0}{src}");
            }
            if (snap.ExternalDamageDelta != 0 || !string.IsNullOrEmpty(snap.ExternalDamageProvider))
            {
                string src = !string.IsNullOrEmpty(snap.ExternalDamageProvider) ? $" <color=#FFD27F>[{snap.ExternalDamageProvider}]</color>" : string.Empty;
                effects.Add($"DmgHook {snap.ExternalDamageDelta:+#;-#;0}{src}");
            }
            if (!string.IsNullOrEmpty(snap.CustomPropsAwareness))
                effects.Add($"<color=#DDA0DD>{snap.CustomPropsAwareness}</color>");
            return effects.Count > 0 ? string.Join(", ", effects) : "<color=#AAAAAA>None</color>";
        }

        internal static string FormatCustomPropertiesAwareness(CustomMaterialDefinition weaponMat, DaggerfallEntity defender, int struckBodyPart)
        {
            var segments = new List<string>(2);
            AppendSingleMaterialCustomProps(weaponMat, segments);

            if (defender != null && CustomMaterialRegistry.HasAnyMaterials)
            {
                List<DaggerfallUnityItem> defItems = CustomMaterialDefenseResolver.GetPhysicalDefenseItemsForBodyPart(defender, struckBodyPart);
                if (defItems == null || defItems.Count == 0)
                    defItems = CustomMaterialDefenseResolver.GetDistinctEquippedItems(defender);
                if (defItems != null)
                {
                    var seenIds = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < defItems.Count; i++)
                    {
                        CustomMaterialDefinition armMat = CustomMaterialRegistry.GetMaterialForItem(defItems[i]);
                        if (armMat != null && seenIds.Add(armMat.MaterialId))
                            AppendSingleMaterialCustomProps(armMat, segments);
                    }
                }
            }

            return segments.Count > 0 ? string.Join("; ", segments) : null;
        }

        private static void AppendSingleMaterialCustomProps(CustomMaterialDefinition mat, List<string> segments)
        {
            if (mat == null || mat.CustomProperties == null || mat.CustomProperties.Count == 0)
                return;

            var pairs = new List<string>(mat.CustomProperties.Count);
            foreach (var kvp in mat.CustomProperties)
            {
                if (string.IsNullOrWhiteSpace(kvp.Key) || kvp.Value == null)
                    continue;
                string valText;
                if (kvp.Value is IEnumerable<string> strList)
                    valText = string.Join("/", strList);
                else
                    valText = kvp.Value.ToString();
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