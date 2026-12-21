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
    /// Applies PCAO hit-chance rules to crosshair target previews and records outgoing
    /// (<see cref="CombatToHitHudOverlay"/>) and incoming (<see cref="CombatIncomingHudOverlay"/>)
    /// Combat HUD telemetry for strikes resolved through <see cref="PcaoAttackPipeline"/>.
    /// </summary>
    internal static class PcaoCombatHudTelemetry
    {
        internal struct PcaoTelemetryCapture
        {
            public int PreSwingPreAcChance;
            public int TargetArmorMod;
            public string SwingDirection;
            public int SwingToHitMod;
            public int SwingDamageMod;
            public int ProfAndRaceDamageMod;
            public int AdrenalineMod;
            public int CritStrikeMod;
            public bool CritStrikeRolled;
            public int EffectiveAttackerSkill;
            public int FinalClampedChance;
            public int RolledValue;
            public bool IsHit;
            public int WeaponAdjHitDelta;
            public string WeaponAdjHitProvider;
            public int WeaponVsTargetHitMod;
            public int ExternalDamageDelta;
            public string ExternalDamageProvider;
            public bool TierBypassedByMaterial;
            public bool BackstabTriggered;
            public bool IsSkeletonEdgedHalf;
            public bool IsSkeletonSilverDouble;
            public int StruckBodyPart;
            public int DamageDealt;
            public int PostArmorMitigationDelta;
        }

        /// <summary>Resolves effective player weapon skill (<c>Ceil(liveSkill * 1.5)</c>) and formatted HUD label when PCAO is active.</summary>
        internal static string FormatOutgoingBaseSkillDisplay(string skillName, int liveSkill, out int effectiveSkill)
        {
            if (!PcaoCompatBridge.IsArmorHitFormulaActive)
            {
                effectiveSkill = liveSkill;
                return $"{skillName} {liveSkill}%";
            }

            effectiveSkill = Mathf.CeilToInt(liveSkill * 1.5f);
            return $"{skillName} {effectiveSkill}% ({liveSkill}%×1.5){CombatFormulaPanelRenderer.FormatModBadge(ModCompatKeys.MOD_PCAO)}";
        }

        /// <summary>Returns the <c>[PCAO Inlined]</c> badge for <see cref="CombatFormulaPanelRenderer"/> when PCAO is active.</summary>
        internal static string GetFormulaInlinedTag()
            => PcaoCompatBridge.IsArmorHitFormulaActive ? " <color=#FFAA55>[PCAO Inlined]</color>" : string.Empty;

        /// <summary>Extracts and formats PCAO percentage armor mitigation on an enemy target for outgoing HUD breakdowns.</summary>
        internal static int ExtractDefenderPcaoMitigation(
            LastPlayerAttackSnapshot snap,
            int matDrTotal,
            int csfDrSum,
            System.Collections.Generic.List<string> effects)
        {
            if (!string.Equals(snap.ArmorFormulaProvider, ModCompatKeys.MOD_PCAO, System.StringComparison.OrdinalIgnoreCase) || matDrTotal <= csfDrSum)
                return 0;

            int pcaoDr = matDrTotal - csfDrSum;
            effects.Add($"TargetArmor {-pcaoDr:+#;-#;0} <color=#FFAA55>[PCAO]</color>");
            return pcaoDr;
        }

        /// <summary>Extracts and formats PCAO percentage armor mitigation on the player for incoming HUD breakdowns.</summary>
        internal static int ExtractPlayerPcaoMitigation(
            LastEnemyAttackSnapshot snap,
            int matDrTotal,
            int csfDrSum,
            string src,
            System.Collections.Generic.List<string> effects)
        {
            if (!string.Equals(snap.ArmorFormulaProvider, ModCompatKeys.MOD_PCAO, System.StringComparison.OrdinalIgnoreCase) || matDrTotal <= csfDrSum)
                return 0;

            int pcaoDr = matDrTotal - csfDrSum;
            effects.Add($"YourArmorMit {-pcaoDr:+#;-#;0} <color=#FFAA55>[PCAO]</color>{src}");
            return pcaoDr;
        }

        /// <summary>Applies PCAO's dodging (`/2`), monster adjustment (`0` vs `-50`), and stat diffs to crosshair target preview.</summary>
        internal static void ApplyCrosshairTargetModifiers(
            PlayerEntity player,
            EnemyEntity target,
            ref int dodgePenalty,
            ref int monsterAdj)
        {
            if (!PcaoCompatBridge.IsArmorHitFormulaActive || player == null || target == null)
                return;

            dodgePenalty = -(target.Skills.GetLiveSkillValue(DFCareer.Skills.Dodging) / 2);
            int vanillaStatDiff = (player.Stats.LiveAgility - target.Stats.LiveAgility) / 10
                + (player.Stats.LiveLuck - target.Stats.LiveLuck) / 10;
            int pcaoStatDiff = (player.Stats.LiveLuck - target.Stats.LiveLuck) / 10
                + (player.Stats.LiveAgility - target.Stats.LiveAgility) / 4
                + (player.Stats.LiveSpeed - target.Stats.LiveSpeed) / 8
                - (int)Mathf.Round((target.Stats.LiveLuck - 50) / 10f);
            monsterAdj = (target.EntityType == EntityTypes.EnemyMonster ? 0 : -50) + (pcaoStatDiff - vanillaStatDiff);
        }

        internal static void RecordPlayerOutgoing(
            PlayerEntity player,
            DaggerfallEntity target,
            DaggerfallUnityItem weapon,
            CustomMaterialDefinition weaponMat,
            bool isEnemyFacingAway,
            in PcaoTelemetryCapture cap)
        {
            if (player == null || target == null || !CombatToHitHudOverlay.IsOutgoingVisible)
                return;

            var defBreakdown = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(
                target, player, cap.StruckBodyPart, weapon);
            int vsTargetDmg = weaponMat != null
                ? CustomMaterialTargetResolver.ResolveTargetDictionaryValue(weaponMat.DamageVsTarget, target)
                : 0;
            string wepName = weapon != null ? weapon.shortName : CombatHudTelemetryRecorder.LABEL_UNARMED_HAND_TO_HAND;
            int strDmg = FormulaHelper.DamageModifier(player.Stats.LiveStrength);
            if (weapon != null && ItemEquipTable.GetItemHands(weapon) == ItemHands.Both && weapon.TemplateIndex != 129 && weapon.TemplateIndex != 130)
                strDmg *= 2;

            var snap = new LastPlayerAttackSnapshot
            {
                HasAttack = true,
                TargetName = (target as EnemyEntity)?.Name ?? target.Name ?? CombatHudTelemetryRecorder.LABEL_DEFAULT_TARGET,
                WeaponName = wepName,
                BodyPart = cap.StruckBodyPart,
                PreSwingPreAcChance = cap.PreSwingPreAcChance,
                TargetArmorMod = cap.TargetArmorMod,
                ArmorFormulaProvider = ModCompatKeys.MOD_PCAO,
                SuccessfulHitProvider = ModCompatKeys.MOD_PCAO,
                SwingDirection = cap.SwingDirection,
                SwingToHitMod = cap.SwingToHitMod,
                SwingDamageMod = cap.SwingDamageMod,
                ProfAndRaceDamageMod = cap.ProfAndRaceDamageMod,
                AdrenalineMod = cap.AdrenalineMod,
                CritStrikeMod = cap.CritStrikeMod,
                CritStrikeRolled = cap.CritStrikeRolled,
                MaterialTargetToHitMod = cap.WeaponVsTargetHitMod + defBreakdown.TotalToHitMod,
                WeaponVsTargetHitMod = cap.WeaponVsTargetHitMod,
                WeaponMatSource = weaponMat?.DisplayName,
                DefenderEvadeHitMod = defBreakdown.TotalToHitMod,
                DefenderTargetEvadeHitMod = defBreakdown.TargetToHitMod,
                DefenderWeaponTypeEvadeHitMod = defBreakdown.WeaponTypeToHitMod,
                DefenderWeaponMatEvadeHitMod = defBreakdown.WeaponMaterialToHitMod,
                DefenderArmorSource = defBreakdown.ContributingMaterials,
                WeaponAdjHitDelta = cap.WeaponAdjHitDelta,
                WeaponAdjHitProvider = cap.WeaponAdjHitProvider,
                TierBypassedByMaterial = cap.TierBypassedByMaterial,
                FinalClampedChance = cap.FinalClampedChance,
                RolledValue = cap.RolledValue,
                IsHit = cap.IsHit,
                DamageDealt = cap.DamageDealt,
                StrengthDamageMod = strDmg,
                MaterialDamageMod = weaponMat != null ? weaponMat.DamageModifier : (weapon?.GetWeaponMaterialModifier() ?? 0),
                CustomMaterialVsDamage = vsTargetDmg,
                CustomMaterialName = weaponMat?.DisplayName,
                TargetBonusDamageMod = FormulaHelper.GetBonusOrPenaltyByEnemyType(player, target),
                IsSkeletonEdgedHalf = cap.IsSkeletonEdgedHalf,
                IsSkeletonSilverDouble = cap.IsSkeletonSilverDouble,
                ExternalDamageDelta = cap.ExternalDamageDelta,
                ExternalDamageProvider = cap.ExternalDamageProvider,
                DefenderDamageReduction = defBreakdown.TotalDamageReduction + cap.PostArmorMitigationDelta,
                DefenderFlatDamageReduction = defBreakdown.FlatDamageReduction,
                DefenderTargetDamageReduction = defBreakdown.TargetDamageReduction,
                DefenderWeaponTypeDamageReduction = defBreakdown.WeaponTypeDamageReduction,
                DefenderWeaponMatDamageReduction = defBreakdown.WeaponMaterialDamageReduction,
                DefenderArmorSourceDamage = defBreakdown.ContributingMaterials,
                BackstabMod = isEnemyFacingAway ? SvaDefenseAndSkillHelper.GetTrueSkillValue(player, DFCareer.Skills.Backstabbing) : 0,
                BackstabTriggered = cap.BackstabTriggered,
                CustomPropsAwareness = weapon != null ? CombatHudFormatter.FormatCustomPropertiesAwareness(weaponMat, target, cap.StruckBodyPart) : null
            };
            CombatToHitHudOverlay.RecordLastPlayerAttack(snap);
        }
        internal static void RecordPlayerIncoming(
            DaggerfallEntity attacker,
            PlayerEntity player,
            DaggerfallUnityItem weapon,
            CustomMaterialDefinition weaponMat,
            short skillId,
            in PcaoTelemetryCapture cap)
        {
            if (attacker == null || player == null || !CombatIncomingHudOverlay.IsVisible)
                return;

            var defBreakdown = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(
                player, attacker, cap.StruckBodyPart, weapon);
            int vsTargetDmg = weaponMat != null
                ? CustomMaterialTargetResolver.ResolveTargetDictionaryValue(weaponMat.DamageVsTarget, player)
                : 0;

            int wepMatHit = weapon != null ? PcaoAttackPipeline.ComputePcaoWeaponMaterialToHit(weapon, weaponMat) : 0;
            int baseAdj = cap.PreSwingPreAcChance - cap.EffectiveAttackerSkill - wepMatHit;

            var snap = new LastEnemyAttackSnapshot
            {
                HasAttack = true,
                AttackerName = (attacker as EnemyEntity)?.Name ?? attacker.Name ?? CombatHudTelemetryRecorder.LABEL_DEFAULT_ENEMY,
                AttackSourceName = weapon != null ? weapon.shortName : ModCompatKeys.SVA_LABEL_MONSTER_NATURAL_ATTACK,
                EnemyWeaponMatSource = weaponMat?.DisplayName,
                IsMonsterMultiAttack = weapon == null && (attacker as EnemyEntity)?.EntityType == EntityTypes.EnemyMonster,
                BodyPart = cap.StruckBodyPart,
                AttackerSkillName = DaggerfallUnity.Instance.TextProvider.GetSkillName((DFCareer.Skills)skillId),
                AttackerSkillValue = cap.EffectiveAttackerSkill,
                WeaponMaterialHitMod = wepMatHit,
                BaseAdjustmentHitMod = baseAdj,
                PlayerArmorRollMod = cap.TargetArmorMod,
                ArmorFormulaProvider = ModCompatKeys.MOD_PCAO,
                SuccessfulHitProvider = ModCompatKeys.MOD_PCAO,
                AdrenalineHitMod = cap.AdrenalineMod,
                EnemyWeaponVsTargetHitMod = cap.WeaponVsTargetHitMod,
                WeaponAdjHitDelta = cap.WeaponAdjHitDelta,
                WeaponAdjHitProvider = cap.WeaponAdjHitProvider,
                FinalClampedChance = cap.FinalClampedChance,
                RolledValue = cap.RolledValue,
                IsHit = cap.IsHit,
                AttackerStrengthDamageMod = weapon != null ? FormulaHelper.DamageModifier(attacker.Stats.LiveStrength) : 0,
                WeaponMaterialDamageMod = weaponMat != null ? weaponMat.DamageModifier : (weapon?.GetWeaponMaterialModifier() ?? 0),
                EnemyCareerVsPlayerDamageMod = FormulaHelper.GetBonusOrPenaltyByEnemyType(attacker, player),
                EnemyWeaponVsPlayerDamageMod = vsTargetDmg,
                ExternalDamageDelta = cap.ExternalDamageDelta,
                ExternalDamageProvider = cap.ExternalDamageProvider,
                CustomPropsAwareness = weapon != null ? CombatHudFormatter.FormatCustomPropertiesAwareness(weaponMat, player, cap.StruckBodyPart) : null,
                DamageDealt = cap.DamageDealt
            };
            snap.ApplyPlayerDefenseBreakdown(defBreakdown);
            snap.PlayerDamageReduction += cap.PostArmorMitigationDelta;
            CombatIncomingHudOverlay.RecordLastEnemyAttack(snap);
        }
    }
}
