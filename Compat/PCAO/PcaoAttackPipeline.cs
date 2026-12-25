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
    /// Orchestrates the direct-pipe <c>PhysicalCombatAndArmorOverhaul</c> (<c>PCAO v1.44</c>)
    /// combat pipeline whenever a strike involves custom materials, active HUD telemetry, or
    /// neutralized placeholder career skills—delegating setup and hit rolls to
    /// <see cref="PcaoAttackHitAndSetupHelper"/> and damage/mitigation resolution to
    /// <see cref="PcaoAttackDamageResolver"/>.
    /// </summary>
    /// <seealso cref="PcaoAttackContext"/>
    /// <seealso cref="PcaoAttackHitAndSetupHelper"/>
    /// <seealso cref="PcaoAttackDamageResolver"/>
    internal static class PcaoAttackPipeline
    {
        /// <summary>
        /// Computes PCAO's weapon material hit bonus (<c>DamageModifier * 2 + 2</c> or <c>SvaToHitModifier</c>).
        /// </summary>
        /// <param name="weapon">Equipped weapon item, or <see langword="null"/> for unarmed strikes.</param>
        /// <param name="weaponMat">Resolved custom material definition, or <see langword="null"/> for vanilla weapons.</param>
        /// <returns>Material hit-chance bonus added to the attacker's pre-armor roll.</returns>
        internal static int ComputePcaoWeaponMaterialToHit(DaggerfallUnityItem weapon, CustomMaterialDefinition weaponMat)
        {
            if (weapon == null)
                return 0;

            if (weaponMat != null)
            {
                return weaponMat.SvaToHitModifier
                    ?? (weaponMat.DamageModifier * PcaoAttackContext.PCAO_MATERIAL_HIT_MULTIPLIER + PcaoAttackContext.PCAO_MATERIAL_HIT_BASE_OFFSET);
            }

            return PcaoReflectionCache.WeaponToHitDelegate != null
                ? PcaoReflectionCache.WeaponToHitDelegate(weapon)
                : (weapon.GetWeaponMaterialModifier() * PcaoAttackContext.PCAO_MATERIAL_HIT_MULTIPLIER + PcaoAttackContext.PCAO_MATERIAL_HIT_BASE_OFFSET);
        }

        /// <summary>
        /// Single-pass PCAO + CSF custom-involvement <c>CalculateAttackDamage</c> orchestrator.
        /// </summary>
        /// <param name="attacker">Attacking entity.</param>
        /// <param name="target">Defending entity.</param>
        /// <param name="isEnemyFacingAwayFromPlayer">Whether the enemy has its back turned to the player.</param>
        /// <param name="weaponAnimTime">Weapon swing animation duration in milliseconds.</param>
        /// <param name="weapon">Equipped weapon item, or <see langword="null"/> for unarmed/monster attacks.</param>
        /// <returns>Final post-mitigation damage dealt to <paramref name="target"/>.</returns>
        internal static int CalculateAttackDamage(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            bool isEnemyFacingAwayFromPlayer,
            int weaponAnimTime,
            DaggerfallUnityItem weapon)
        {
            if (attacker == null || target == null)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("PcaoAttackPipeline.CalculateAttackDamage: early exit (attacker or target is null).");
                return 0;
            }

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"PcaoAttackPipeline.CalculateAttackDamage: entry attacker='{attacker.Name}', target='{target.Name}', weapon='{weapon?.LongName ?? "Unarmed"}', backTurned={isEnemyFacingAwayFromPlayer}.");

            var ctx = new PcaoAttackContext
            {
                Attacker = attacker,
                Target = target,
                Player = GameManager.Instance?.PlayerEntity,
                EnemyAttacker = attacker as EnemyEntity,
                EnemyTarget = target as EnemyEntity,
                Weapon = weapon,
                WeaponMat = weapon != null ? CustomMaterialRegistry.GetMaterialForItem(weapon) : null,
                CritDamageMult = 1f,
                SoftMatDamageMult = 1f
            };

            if (!PcaoAttackHitAndSetupHelper.InitializeWeaponAndSkillTerms(ref ctx, isEnemyFacingAwayFromPlayer))
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("PcaoAttackPipeline.CalculateAttackDamage: early exit (InitializeWeaponAndSkillTerms blocked strike).");
                return 0;
            }

            ctx.StruckBodyPart = PcaoReflectionCache.StruckBodyPartDelegate != null
                ? PcaoReflectionCache.StruckBodyPartDelegate()
                : FormulaHelper.CalculateStruckBodyPart();

            bool isUnarmed = ctx.SkillId == (short)DFCareer.Skills.HandToHand;
            int damage = isUnarmed
                ? PcaoAttackDamageResolver.EvaluateHandToHandOrMonsterBranch(ref ctx, out isUnarmed)
                : PcaoAttackDamageResolver.EvaluateWeaponBranch(ref ctx, weaponAnimTime);

            damage = PcaoAttackDamageResolver.FinalizeDamageAndMitigation(ref ctx, damage, isUnarmed);
            RecordTelemetryAndEvents(in ctx, isEnemyFacingAwayFromPlayer, damage);

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"PcaoAttackPipeline.CalculateAttackDamage: exit isHit={ctx.Telemetry.IsHit}, bodyPart={ctx.StruckBodyPart}, finalDamage={damage}.");

            return damage;
        }

        /// <summary>
        /// Applies PCAO or vanilla DFU backstab damage scaling when <see cref="PcaoAttackContext.BackstabChance"/> &gt; 1.
        /// </summary>
        internal static int ApplyBackstabDamage(ref PcaoAttackContext ctx, int damage)
        {
            if (ctx.BackstabChance > 1)
            {
                int postBs = PcaoReflectionCache.BackstabDamageDelegate != null
                    ? PcaoReflectionCache.BackstabDamageDelegate(damage, ctx.BackstabChance)
                    : FormulaHelper.CalculateBackstabDamage(damage, ctx.BackstabChance);
                if (postBs > damage)
                    ctx.Telemetry.BackstabTriggered = true;
                return postBs;
            }
            return damage;
        }

        /// <summary>
        /// Evaluates PCAO or vanilla DFU enemy-type damage bonuses (e.g., racial/career bonuses).
        /// </summary>
        internal static int InvokeEnemyTypeBonus(DaggerfallEntity attacker, DaggerfallEntity target)
        {
            return PcaoReflectionCache.EnemyTypeBonusDelegate != null
                ? PcaoReflectionCache.EnemyTypeBonusDelegate(attacker, target)
                : FormulaHelper.GetBonusOrPenaltyByEnemyType(attacker, target);
        }

        /// <summary>
        /// Records outgoing/incoming Combat HUD telemetry and broadcasts CSF combat events.
        /// </summary>
        private static void RecordTelemetryAndEvents(in PcaoAttackContext ctx, bool isEnemyFacingAwayFromPlayer, int damage)
        {
            PcaoCombatHudTelemetry.PcaoTelemetryCapture cap = ctx.Telemetry;
            cap.StruckBodyPart = ctx.StruckBodyPart;
            cap.DamageDealt = damage;
            if (damage > 0)
                cap.IsHit = true;

            if (ctx.Attacker == ctx.Player)
                PcaoCombatHudTelemetry.RecordPlayerOutgoing(ctx.Player, ctx.Target, ctx.Weapon, ctx.WeaponMat, isEnemyFacingAwayFromPlayer, in cap);
            else if (ctx.Target == ctx.Player)
                PcaoCombatHudTelemetry.RecordPlayerIncoming(ctx.Attacker, ctx.Player, ctx.Weapon, ctx.WeaponMat, ctx.SkillId, in cap);

            PcaoAttackPostProcessor.BroadcastCombatEvents(ctx.Attacker, ctx.Target, ctx.Weapon, ctx.StruckBodyPart, damage);
        }
    }
}

