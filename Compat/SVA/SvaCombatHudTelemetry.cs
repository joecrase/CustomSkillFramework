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
    /// Captures and records outgoing (<see cref="CombatToHitHudOverlay"/>) and incoming
    /// (<see cref="CombatIncomingHudOverlay"/>) Combat HUD telemetry for strikes resolved
    /// through <see cref="SvaAttackPipeline"/>.
    /// </summary>
    internal static class SvaCombatHudTelemetry
    {
        private const int SVA_TWO_HANDED_HIT_BONUS = 6;
        private const int SVA_H2H_AGILITY_DIVISOR = 5;
        private const int SVA_H2H_AGILITY_OFFSET = 10;
        private const int SVA_H2H_AGILITY_MAX_BONUS = 10;
        private const int SVA_COMBAT_PROWESS_DIVISOR = 15;
        private const int ONE_HANDED_STR_PENALTY_DIVISOR = 2;

        /// <summary>
        /// Decomposed SVA player offensive hit bonuses displayed on Outgoing Combat HUD Line 1.
        /// </summary>
        private struct SvaOffenseBreakdown
        {
            public int CareerDelta;
            public int TwoHandOrH2hBonus;
            public int ForbiddenProfBonus;
            public int WeaponAttributeBonus;
            public int CombatProwessBonus;
            public int EffectiveSkill;
        }

        /// <summary>
        /// Formats Line 1's base skill segment when SVA is active and outputs the player's
        /// total SVA-scaled <paramref name="effectiveSkill"/> (including Career Multiplier,
        /// Two-Handed/Unarmed Agility, Forbidden Proficiencies, Weapon Attribute, and Combat Prowess).
        /// </summary>
        /// <param name="player">Active player entity.</param>
        /// <param name="activeWeapon">Equipped weapon, or <see langword="null"/> for unarmed Hand-to-Hand.</param>
        /// <param name="weaponSkillId">Governing <see cref="DFCareer.Skills"/> ID.</param>
        /// <param name="skillName">Localized display name of the weapon skill.</param>
        /// <param name="liveSkill">Player's unscaled skill value.</param>
        /// <param name="effectiveSkill">Outputs total SVA-adjusted effective skill value.</param>
        /// <returns>Formatted <c>"SkillName XX%"</c> label for Line 1.</returns>
        internal static string FormatOutgoingBaseSkillDisplay(
            PlayerEntity player,
            DaggerfallUnityItem activeWeapon,
            short weaponSkillId,
            string skillName,
            int liveSkill,
            out int effectiveSkill)
        {
            effectiveSkill = liveSkill;
            if (!SvaCompatBridge.IsActive || player == null)
                return $"{skillName} {liveSkill}%";

            SvaOffenseBreakdown breakdown = ComputePlayerOffenseBreakdown(
                player, activeWeapon, (DFCareer.Skills)weaponSkillId, liveSkill);
            effectiveSkill = breakdown.EffectiveSkill;
            return $"{skillName} {liveSkill}%";
        }

        /// <summary>
        /// Formats SVA's flat pipe-separated player offense terms for Line 1 (<c>Base</c>).
        /// </summary>
        /// <param name="player">Active player entity.</param>
        /// <param name="activeWeapon">Equipped weapon, or <see langword="null"/> for unarmed Hand-to-Hand.</param>
        /// <param name="weaponSkillId">Governing <see cref="DFCareer.Skills"/> ID.</param>
        /// <param name="liveSkill">Player's unscaled skill value.</param>
        /// <returns>Pipe-separated <c>Career | 2H/H2H | ForbProf | WepAttr | Prowess</c> HUD segment.</returns>
        internal static string FormatOutgoingExtraTerms(
            PlayerEntity player,
            DaggerfallUnityItem activeWeapon,
            short weaponSkillId,
            int liveSkill)
        {
            if (!SvaCompatBridge.IsActive || player == null)
                return string.Empty;

            SvaOffenseBreakdown breakdown = ComputePlayerOffenseBreakdown(
                player, activeWeapon, (DFCareer.Skills)weaponSkillId, liveSkill);

            string badge = CombatFormulaPanelRenderer.FormatModBadge(ModCompatKeys.MOD_SVA);
            string handLabel = activeWeapon != null
                ? $"2H {breakdown.TwoHandOrH2hBonus:+#;-#;0}%{badge}"
                : $"H2H {breakdown.TwoHandOrH2hBonus:+#;-#;0}%{badge}";
            return $"Career {breakdown.CareerDelta:+#;-#;0}%{badge} | {handLabel} | ForbProf {breakdown.ForbiddenProfBonus:+#;-#;0}%{badge} | WepAttr {breakdown.WeaponAttributeBonus:+#;-#;0}%{badge} | Prowess {breakdown.CombatProwessBonus:+#;-#;0}%{badge}";
        }

        private static SvaOffenseBreakdown ComputePlayerOffenseBreakdown(
            PlayerEntity player,
            DaggerfallUnityItem activeWeapon,
            DFCareer.Skills dfSkill,
            int liveSkill)
        {
            int careerScaled = (int)(liveSkill * SvaDefenseAndSkillHelper.GetTrueCareerSkillMultiplier(player, dfSkill));
            int twoHandOrH2h = ComputeTwoHandOrUnarmedBonus(player, activeWeapon);
            int totalWithProfAndAttr = SvaAttackHitEvaluator.ComputeAttackerSkillAndOffenseBonuses(
                player, activeWeapon, dfSkill, liveSkill, useCareerMult: true, out _);
            int wepAttrBonus = SvaAttackHitEvaluator.ComputeWeaponSkillAttributeBonuses(player, dfSkill, liveSkill, out _);
            int forbProfBonus = totalWithProfAndAttr - careerScaled - twoHandOrH2h - wepAttrBonus;
            int prowessBonus = SvaDefenseAndSkillHelper.ComputeCombatProwessSum(player) / SVA_COMBAT_PROWESS_DIVISOR;

            return new SvaOffenseBreakdown
            {
                CareerDelta = careerScaled - liveSkill,
                TwoHandOrH2hBonus = twoHandOrH2h,
                ForbiddenProfBonus = forbProfBonus,
                WeaponAttributeBonus = wepAttrBonus,
                CombatProwessBonus = prowessBonus,
                EffectiveSkill = totalWithProfAndAttr + prowessBonus
            };
        }

        private static int ComputeTwoHandOrUnarmedBonus(PlayerEntity player, DaggerfallUnityItem activeWeapon)
        {
            if (activeWeapon != null)
                return ItemEquipTable.GetItemHands(activeWeapon) == ItemHands.Both ? SVA_TWO_HANDED_HIT_BONUS : 0;

            return Mathf.Clamp(
                player.Stats.LiveAgility / SVA_H2H_AGILITY_DIVISOR - SVA_H2H_AGILITY_OFFSET,
                0,
                SVA_H2H_AGILITY_MAX_BONUS);
        }

        /// <summary>Applies SVA's dodging weight scaling, stat differentials, monster/base adjustments, and adrenaline delegates to crosshair target preview values.</summary>
        internal static void ApplyCrosshairTargetModifiers(
            PlayerEntity player,
            EnemyEntity target,
            ref int agiDiff,
            ref int luckDiff,
            ref int dodgePenalty,
            ref int monsterAdj,
            ref int adrenaline)
        {
            if (!SvaCompatBridge.IsActive)
                return;

            dodgePenalty = SvaDefenseAndSkillHelper.EvaluateSkillsToHit(target, player, 0);
            if (SvaReflectionCache.AdjustmentsToHitDelegate != null)
                monsterAdj = SvaReflectionCache.AdjustmentsToHitDelegate(player, target);
            if (SvaReflectionCache.StatsToHitDelegate != null)
            {
                int svaStatsHit = SvaReflectionCache.StatsToHitDelegate(player, target);
                int statDelta = svaStatsHit - (agiDiff + luckDiff);
                monsterAdj += statDelta;
            }
            if (SvaReflectionCache.AdrenalineToHitDelegate != null)
                adrenaline = SvaReflectionCache.AdrenalineToHitDelegate(player, target);
        }

        internal struct SvaTelemetryCapture
        {
            public bool HasHitRoll;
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
            public int SvaArmorAbsorption;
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
        }

        /// <summary>
        /// Captures and forwards an SVA player-outgoing strike snapshot to <see cref="CombatToHitHudOverlay"/>.
        /// </summary>
        /// <param name="player">Attacking player entity.</param>
        /// <param name="target">Defending entity.</param>
        /// <param name="weapon">Equipped weapon, or <see langword="null"/> for unarmed Hand-to-Hand.</param>
        /// <param name="weaponMat">Resolved custom material definition, or <see langword="null"/> for vanilla weapons.</param>
        /// <param name="isEnemyFacingAway">Whether the target enemy has its back turned to the player.</param>
        /// <param name="cap">Captured SVA pipeline telemetry breakdown.</param>
        internal static void RecordPlayerOutgoing(
            PlayerEntity player,
            DaggerfallEntity target,
            DaggerfallUnityItem weapon,
            CustomMaterialDefinition weaponMat,
            bool isEnemyFacingAway,
            in SvaTelemetryCapture cap)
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
            if (weapon != null && ItemEquipTable.GetItemHands(weapon) != ItemHands.Both)
                strDmg -= FormulaHelper.DamageModifier(player.Stats.LiveStrength) / ONE_HANDED_STR_PENALTY_DIVISOR;

            var snap = new LastPlayerAttackSnapshot
            {
                HasAttack = true,
                TargetName = (target as EnemyEntity)?.Name ?? target.Name ?? CombatHudTelemetryRecorder.LABEL_DEFAULT_TARGET,
                WeaponName = wepName,
                BodyPart = cap.StruckBodyPart,
                PreSwingPreAcChance = cap.PreSwingPreAcChance,
                TargetArmorMod = cap.TargetArmorMod,
                ArmorFormulaProvider = ModCompatKeys.MOD_SVA,
                SuccessfulHitProvider = ModCompatKeys.MOD_SVA,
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
                SvaArmorAbsorption = cap.SvaArmorAbsorption,
                DefenderDamageReduction = defBreakdown.TotalDamageReduction + cap.SvaArmorAbsorption,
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

        /// <summary>
        /// Captures and forwards an SVA enemy-incoming strike snapshot to <see cref="CombatIncomingHudOverlay"/>.
        /// </summary>
        /// <param name="attacker">Attacking enemy entity.</param>
        /// <param name="player">Defending player entity.</param>
        /// <param name="weapon">Enemy weapon, or <see langword="null"/> for monster natural attacks.</param>
        /// <param name="weaponMat">Resolved custom material definition, or <see langword="null"/> for vanilla weapons.</param>
        /// <param name="skillId">Governing <see cref="DFCareer.Skills"/> ID of the enemy attack.</param>
        /// <param name="cap">Captured SVA pipeline telemetry breakdown.</param>
        internal static void RecordPlayerIncoming(
            DaggerfallEntity attacker,
            PlayerEntity player,
            DaggerfallUnityItem weapon,
            CustomMaterialDefinition weaponMat,
            short skillId,
            in SvaTelemetryCapture cap)
        {
            if (attacker == null || player == null || !CombatIncomingHudOverlay.IsVisible)
                return;

            var defBreakdown = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(
                player, attacker, cap.StruckBodyPart, weapon);
            int vsTargetDmg = weaponMat != null
                ? CustomMaterialTargetResolver.ResolveTargetDictionaryValue(weaponMat.DamageVsTarget, player)
                : 0;

            int wepMatHit = weapon != null ? SvaAttackPipeline.ComputeSvaWeaponMaterialToHit(weapon, weaponMat) : 0;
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
                ArmorFormulaProvider = ModCompatKeys.MOD_SVA,
                SuccessfulHitProvider = ModCompatKeys.MOD_SVA,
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
            snap.SvaArmorAbsorption = cap.SvaArmorAbsorption;
            snap.PlayerDamageReduction += cap.SvaArmorAbsorption;
            CombatIncomingHudOverlay.RecordLastEnemyAttack(snap);
        }
    }
}
