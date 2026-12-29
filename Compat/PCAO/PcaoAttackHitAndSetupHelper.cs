using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop;

namespace CustomSkillFramework
{
    /// <summary>
    /// Handles pre-strike weapon/material validation, skill/critical-strike/swing modifier accumulation,
    /// and PCAO <c>d100</c> hit-chance evaluation for <see cref="PcaoAttackPipeline"/>.
    /// </summary>
    /// <seealso cref="PcaoAttackPipeline"/>
    /// <seealso cref="PcaoAttackContext"/>
    /// <seealso cref="PcaoAttackDamageResolver"/>
    internal static class PcaoAttackHitAndSetupHelper
    {
        /// <summary>
        /// Initializes weapon/unarmed skill classification, material tier gate checks, critical-strike
        /// bonuses, and player swing/proficiency/backstab modifiers on <paramref name="ctx"/>.
        /// </summary>
        /// <param name="ctx">Mutable per-strike PCAO context.</param>
        /// <param name="isEnemyFacingAwayFromPlayer">Whether the target enemy has its back turned to the player.</param>
        /// <returns><see langword="true"/> if the strike can proceed; <see langword="false"/> if blocked by target/tier rules.</returns>
        internal static bool InitializeWeaponAndSkillTerms(ref PcaoAttackContext ctx, bool isEnemyFacingAwayFromPlayer)
        {
            NormalizeMonsterWeaponPreference(ref ctx);

            if (ctx.Weapon != null)
            {
                if (!TryValidateWeaponMaterialAndTier(ref ctx))
                    return false;

                ctx.SkillId = ctx.Weapon.GetWeaponSkillIDAsShort();
                ctx.BluntWeapon = ctx.SkillId == (short)DFCareer.Skills.BluntWeapon;
            }
            else
            {
                ctx.SkillId = (short)DFCareer.Skills.HandToHand;
            }

            int rawSkill = ctx.Attacker == ctx.Player
                ? SvaDefenseAndSkillHelper.GetTrueSkillValue(ctx.Player, (DFCareer.Skills)ctx.SkillId)
                : ctx.Attacker.Skills.GetLiveSkillValue(ctx.SkillId);
            ctx.Telemetry.EffectiveAttackerSkill = rawSkill;
            ctx.ChanceToHitMod = ctx.Attacker == ctx.Player
                ? Mathf.CeilToInt(rawSkill * PcaoAttackContext.PLAYER_PRIMARY_SKILL_HIT_SCALE)
                : rawSkill;

            ApplyCriticalStrikeBonus(ref ctx);
            if (ctx.Attacker == ctx.Player)
                ApplyPlayerSwingProficiencyAndBackstab(ref ctx, isEnemyFacingAwayFromPlayer);

            return true;
        }

        /// <summary>
        /// Evaluates PCAO's pre-armor vs. armor hit-chance roll (<c>[3, 97]</c> clamped against <c>d100</c>)
        /// and records the resulting hit/miss breakdown into <paramref name="ctx"/> telemetry.
        /// </summary>
        /// <param name="ctx">Mutable per-strike PCAO context.</param>
        /// <param name="extraWeaponHitMod">Net weapon material, target-specific, and external hook hit bonus.</param>
        /// <returns><see langword="true"/> if the attack roll hits; otherwise <see langword="false"/>.</returns>
        internal static bool RollPcaoSuccessfulHit(ref PcaoAttackContext ctx, int extraWeaponHitMod)
        {
            int armorToHit = PcaoReflectionCache.ArmorToHitDelegate != null
                ? PcaoReflectionCache.ArmorToHitDelegate(ctx.Target, ctx.StruckBodyPart)
                : FormulaHelper.CalculateArmorToHit(ctx.Target, ctx.StruckBodyPart);
            int customDefHit = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(
                ctx.Target, ctx.Attacker, ctx.StruckBodyPart, ctx.Weapon);
            int adrenaline = PcaoReflectionCache.AdrenalineToHitDelegate != null
                ? PcaoReflectionCache.AdrenalineToHitDelegate(ctx.Attacker, ctx.Target)
                : FormulaHelper.CalculateAdrenalineRushToHit(ctx.Attacker, ctx.Target);
            int statDiffs = ComputeFallbackStatDiffs(ctx.Attacker, ctx.Target);
            int skillsDiff = PcaoReflectionCache.SkillsToHitDelegate != null
                ? PcaoReflectionCache.SkillsToHitDelegate(ctx.Attacker, ctx.Target)
                : -(ctx.Target.Skills.GetLiveSkillValue(DFCareer.Skills.Dodging) / PcaoAttackContext.DODGING_SKILL_DIVISOR);
            int adjustments = ComputeFallbackDefenderAdjustment(ctx.Attacker, ctx.Target);

            int preArmorBase = ctx.ChanceToHitMod + extraWeaponHitMod + adrenaline + ctx.Attacker.ChanceToHitModifier + statDiffs + skillsDiff + adjustments;
            int rawChance = preArmorBase + armorToHit + customDefHit;
            int clamped = Mathf.Clamp(rawChance, PcaoAttackContext.PCAO_MIN_HIT_CHANCE, PcaoAttackContext.PCAO_MAX_HIT_CHANCE);
            int roll = UnityEngine.Random.Range(PcaoAttackContext.D100_MIN_ROLL, PcaoAttackContext.D100_MAX_EXCLUSIVE);
            bool hit = roll <= clamped;

            ctx.Telemetry.PreSwingPreAcChance = preArmorBase - ctx.Telemetry.SwingToHitMod - ctx.Telemetry.WeaponAdjHitDelta;
            ctx.Telemetry.TargetArmorMod = armorToHit;
            ctx.Telemetry.AdrenalineMod = adrenaline;
            ctx.Telemetry.FinalClampedChance = clamped;
            ctx.Telemetry.RolledValue = roll;
            ctx.Telemetry.IsHit = hit;
            return hit;
        }

        /// <summary>
        /// Clears <see cref="PcaoAttackContext.Weapon"/> when an enemy's natural attack average exceeds
        /// its equipped weapon's average damage (matching DFU/PCAO monster attack precedence).
        /// </summary>
        private static void NormalizeMonsterWeaponPreference(ref PcaoAttackContext ctx)
        {
            if (ctx.EnemyAttacker == null || ctx.Weapon == null)
                return;

            int wepAvg = (ctx.Weapon.GetBaseDamageMin() + ctx.Weapon.GetBaseDamageMax()) / 2;
            int naturalAvg = (ctx.EnemyAttacker.MobileEnemy.MinDamage + ctx.EnemyAttacker.MobileEnemy.MaxDamage) / 2;
            if (naturalAvg > wepAvg)
            {
                ctx.Weapon = null;
                ctx.WeaponMat = null;
            }
        }

        /// <summary>
        /// Enforces custom <c>CanHitTargets</c> restrictions and <see cref="DaggerfallEntity.MinMetalToHit"/>
        /// requirements (or computes PCAO's soft-material damage penalty when <c>SoftMatRequireModule</c> is enabled).
        /// </summary>
        private static bool TryValidateWeaponMaterialAndTier(ref PcaoAttackContext ctx)
        {
            bool hasExplicitCanHitList = ctx.WeaponMat != null && ctx.WeaponMat.CanHitTargets != null && ctx.WeaponMat.CanHitTargets.Count > 0;
            bool explicitCanHit = hasExplicitCanHitList && CustomMaterialTargetResolver.CanMaterialHitTarget(ctx.WeaponMat, ctx.Target);
            if (hasExplicitCanHitList && !explicitCanHit)
            {
                ShowMaterialIneffectivePopupIfPlayer(ctx.Attacker, ctx.Player);
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"PcaoAttackHitAndSetupHelper.TryValidateWeaponMaterialAndTier: early exit (CanHitTargets excluded '{ctx.Target.Name}' for '{ctx.WeaponMat.MaterialId}').");
                return false;
            }

            int wepTier = ctx.WeaponMat != null ? (int)ctx.WeaponMat.EquivalentTier : ctx.Weapon.NativeMaterialValue;
            int reqTier = (int)ctx.Target.MinMetalToHit;
            if (!explicitCanHit && reqTier > wepTier)
            {
                if (!PcaoReflectionCache.SoftMatRequireModule)
                {
                    ShowMaterialIneffectivePopupIfPlayer(ctx.Attacker, ctx.Player);
                    if (CustomSkillFrameworkMod.VerboseLogging)
                        CustomSkillFrameworkMod.LogTrace($"PcaoAttackHitAndSetupHelper.TryValidateWeaponMaterialAndTier: early exit (wepTier={wepTier} < reqTier={reqTier}, SoftMatRequireModule=false).");
                    return false;
                }

                // PCAO soft-material penalty: 20% damage reduction per missing material tier, capped at 90% loss (0.10x floor)
                float rawPenalty = Mathf.Min((reqTier - wepTier) * PcaoAttackContext.SOFT_MAT_TIER_GAP_STEP, PcaoAttackContext.SOFT_MAT_MAX_PENALTY);
                ctx.SoftMatDamageMult = (rawPenalty - 1f) * -1f;
            }
            else if (ctx.WeaponMat != null && (explicitCanHit || reqTier > ctx.Weapon.NativeMaterialValue))
            {
                ctx.Telemetry.TierBypassedByMaterial = true;
            }

            return true;
        }

        private static void ShowMaterialIneffectivePopupIfPlayer(DaggerfallEntity attacker, PlayerEntity player)
        {
            if (attacker == player && DaggerfallUI.Instance != null)
                DaggerfallUI.Instance.PopupMessage(TextManager.Instance.GetLocalizedText(ModCompatKeys.SVA_LOCALIZED_MATERIAL_INEFFECTIVE));
        }

        /// <summary>
        /// Evaluates PCAO's <c>CriticalStrikeModule</c> roll and adds hit/damage multipliers when triggered.
        /// </summary>
        private static void ApplyCriticalStrikeBonus(ref PcaoAttackContext ctx)
        {
            if (!PcaoReflectionCache.CritStrikeModule || PcaoReflectionCache.CriticalStrikeHandlerDelegate == null)
                return;

            if (!PcaoReflectionCache.CriticalStrikeHandlerDelegate(ctx.Attacker))
                return;

            bool isPlayer = ctx.Attacker == ctx.Player;
            int csVal = isPlayer
                ? SvaDefenseAndSkillHelper.GetTrueSkillValue(ctx.Player, DFCareer.Skills.CriticalStrike)
                : ctx.Attacker.Skills.GetLiveSkillValue(DFCareer.Skills.CriticalStrike);
            float dmgStep = isPlayer ? PcaoAttackContext.PLAYER_CRIT_DAMAGE_STEP : PcaoAttackContext.ENEMY_CRIT_DAMAGE_STEP;
            int hitDivisor = isPlayer ? PcaoAttackContext.PLAYER_CRIT_HIT_DIVISOR : PcaoAttackContext.ENEMY_CRIT_HIT_DIVISOR;
            ctx.CritDamageMult = (csVal / PcaoAttackContext.CRIT_SKILL_DIVISOR) * dmgStep + 1f;
            int csHit = csVal / hitDivisor;
            ctx.ChanceToHitMod += csHit;
            ctx.Telemetry.CritStrikeMod = csHit;
            ctx.Telemetry.CritStrikeRolled = true;
        }
        /// <summary>
        /// Accumulates player swing direction, weapon proficiency, racial modifiers, and backstab hit chance.
        /// </summary>
        private static void ApplyPlayerSwingProficiencyAndBackstab(ref PcaoAttackContext ctx, bool isEnemyFacingAwayFromPlayer)
        {
            FPSWeapon screenWep = GameManager.Instance?.WeaponManager?.ScreenWeapon;
            FormulaHelper.ToHitAndDamageMods swing = FormulaHelper.CalculateSwingModifiers(screenWep);
            ctx.DamageMod += swing.damageMod;
            ctx.ChanceToHitMod += swing.toHitMod;
            ctx.Telemetry.SwingDirection = screenWep != null
            ? MaterialHitChanceEvaluator.GetCachedWeaponStateName(screenWep.WeaponState)
            : PcaoAttackContext.SWING_DIRECTION_NONE;
            ctx.Telemetry.SwingToHitMod = swing.toHitMod;
            ctx.Telemetry.SwingDamageMod = swing.damageMod;
            FormulaHelper.ToHitAndDamageMods prof = FormulaHelper.CalculateProficiencyModifiers(ctx.Attacker, ctx.Weapon);
            FormulaHelper.ToHitAndDamageMods race = FormulaHelper.CalculateRacialModifiers(ctx.Attacker, ctx.Weapon, ctx.Player);
            ctx.DamageMod += prof.damageMod + race.damageMod;
            ctx.ChanceToHitMod += prof.toHitMod + race.toHitMod;
            ctx.Telemetry.ProfAndRaceDamageMod = prof.damageMod + race.damageMod;
            ctx.BackstabChance = PcaoReflectionCache.BackstabChanceDelegate != null
            ? PcaoReflectionCache.BackstabChanceDelegate(ctx.Player, null, isEnemyFacingAwayFromPlayer)
            : FormulaHelper.CalculateBackstabChance(ctx.Player, null, isEnemyFacingAwayFromPlayer);
            ctx.ChanceToHitMod += ctx.BackstabChance;
        }
        private static int ComputeFallbackStatDiffs(DaggerfallEntity attacker, DaggerfallEntity target)
        {
            if (PcaoReflectionCache.StatDiffsToHitDelegate != null)
                return PcaoReflectionCache.StatDiffsToHitDelegate(attacker, target);
            return ((attacker.Stats.LiveLuck - target.Stats.LiveLuck) / PcaoAttackContext.STAT_LUCK_DIVISOR)
            + ((attacker.Stats.LiveAgility - target.Stats.LiveAgility) / PcaoAttackContext.STAT_AGILITY_DIVISOR)
            + ((attacker.Stats.LiveSpeed - target.Stats.LiveSpeed) / PcaoAttackContext.STAT_SPEED_DIVISOR)
            - (int)Mathf.Round((target.Stats.LiveLuck - PcaoAttackContext.TARGET_LUCK_BASELINE) / PcaoAttackContext.TARGET_LUCK_DIVISOR);
        }
        private static int ComputeFallbackDefenderAdjustment(DaggerfallEntity attacker, DaggerfallEntity target)
        {
            if (PcaoReflectionCache.AdjustmentsToHitDelegate != null)
                return PcaoReflectionCache.AdjustmentsToHitDelegate(attacker, target);
            bool isMonsterDefender = (target as EnemyEntity)?.EntityType == EntityTypes.EnemyMonster;
            return isMonsterDefender ? 0 : PcaoAttackContext.NON_MONSTER_DEFENDER_ADJUSTMENT;
        }
    }
}
