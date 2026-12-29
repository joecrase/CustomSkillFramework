using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Orchestrates the single-pass <c>SphincterVision Attacks!</c> (<c>SVA v2.9</c>) combat pipeline
    /// whenever a strike involves custom materials or neutralized placeholder career skills,
    /// coordinating <see cref="SvaAttackHitEvaluator"/>, <see cref="SvaAttackDamageCalculator"/>,
    /// <see cref="SvaAttackPostProcessor"/>, and <see cref="SvaCombatHudTelemetry"/>.
    /// </summary>
    /// <seealso cref="SvaAttackHitEvaluator"/>
    /// <seealso cref="SvaAttackDamageCalculator"/>
    /// <seealso cref="SvaAttackPostProcessor"/>
    internal static class SvaAttackPipeline
    {
        internal struct SvaAttackState
        {
            public DaggerfallEntity Attacker;
            public DaggerfallEntity Target;
            public PlayerEntity Player;
            public EnemyEntity EnemyAttacker;
            public DaggerfallUnityItem Weapon;
            public CustomMaterialDefinition WeaponMat;
            public short SkillId;
            public int AttackerLevelSkill;
            public int TwoHandBonus;
            public int MinDmgMod;
            public int MaxDmgMod;
            public int ChanceToHitMod;
            public int BackstabChance;
            public int CritDmgMod;
            public int StruckBodyPart;
            public bool MaterialBlocked;
            public SvaDefenseAndSkillHelper.SvaArmorHitResult ArmorHit;
            public CustomMaterialDefenseResolver.PhysicalDefenseBreakdown CustomDef;
            public SvaCombatHudTelemetry.SvaTelemetryCapture Telemetry;
        }

        /// <summary>Computes SVA's inverted material to-hit bonus or explicit <see cref="CustomMaterialDefinition.SvaToHitModifier"/>.</summary>
        internal static int ComputeSvaWeaponMaterialToHit(DaggerfallUnityItem weapon, CustomMaterialDefinition weaponMat)
            => SvaAttackDamageCalculator.ComputeSvaWeaponMaterialToHit(weapon, weaponMat);

        /// <summary>Single-pass SVA + CSF custom-involvement <c>CalculateAttackDamage</c> implementation.</summary>
        internal static int CalculateAttackDamage(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            bool isEnemyFacingAwayFromPlayer,
            int weaponAnimTime,
            DaggerfallUnityItem weapon)
        {
            if (attacker == null || target == null)
                return 0;

            var s = new SvaAttackState
            {
                Attacker = attacker,
                Target = target,
                Player = GameManager.Instance?.PlayerEntity,
                EnemyAttacker = attacker as EnemyEntity,
                Weapon = weapon,
                WeaponMat = weapon != null ? CustomMaterialRegistry.GetMaterialForItem(weapon) : null
            };

            SvaAttackHitEvaluator.InitializeAttackerAndWeapon(ref s, isEnemyFacingAwayFromPlayer);
            s.StruckBodyPart = SvaAttackHitEvaluator.RollStruckBodyPart();
            s.ArmorHit = SvaDefenseAndSkillHelper.EvaluateArmorAndShield(target, s.StruckBodyPart, s.Player);
            s.CustomDef = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(target, attacker, s.StruckBodyPart, s.Weapon);
            s.ChanceToHitMod += s.CustomDef.TotalToHitMod;

            int damage = 0;
            int unmodifiedDmg = 0;
            if (s.SkillId == (short)DFCareer.Skills.HandToHand)
                damage = SvaAttackDamageCalculator.ResolveHandToHandOrMonsterBranch(ref s);
            else if (s.Weapon != null)
                damage = SvaAttackDamageCalculator.ResolveWeaponBranch(ref s, weaponAnimTime, out unmodifiedDmg);

            damage = Mathf.Max(0, damage);
            SvaAttackPostProcessor.PostHitContext postCtx = BuildPostHitContext(in s);
            SvaAttackPostProcessor.ApplyEquipmentDurability(in postCtx, damage, unmodifiedDmg);
            SvaAttackPostProcessor.ApplyRingOfNamiraIfEquipped(in postCtx, damage);
            damage = SvaAttackPostProcessor.ApplyMinMetalToHitPenalty(
                in postCtx, damage, out s.MaterialBlocked, out s.Telemetry.TierBypassedByMaterial);
            damage = SvaAttackPostProcessor.ApplyPostMitigationArmorAndScaling(in postCtx, damage, s.MaterialBlocked);

            if (s.Weapon != null && damage > 0 && !s.MaterialBlocked)
                SvaAttackPostProcessor.EvaluateSvaAndMaterialPoison(in postCtx);

            RecordTelemetryAndEvents(in s, in postCtx, isEnemyFacingAwayFromPlayer, damage);
            return damage;
        }

        private static SvaAttackPostProcessor.PostHitContext BuildPostHitContext(in SvaAttackState s)
        {
            return new SvaAttackPostProcessor.PostHitContext
            {
                Attacker = s.Attacker,
                Target = s.Target,
                Player = s.Player,
                EnemyAttacker = s.EnemyAttacker,
                Weapon = s.Weapon,
                WeaponMat = s.WeaponMat,
                SkillId = s.SkillId,
                AttackerLevelSkill = s.AttackerLevelSkill,
                TwoHandBonus = s.TwoHandBonus,
                StruckBodyPart = s.StruckBodyPart,
                ArmorHit = s.ArmorHit,
                CustomDef = s.CustomDef
            };
        }

        private static void RecordTelemetryAndEvents(
            in SvaAttackState s,
            in SvaAttackPostProcessor.PostHitContext postCtx,
            bool isEnemyFacingAwayFromPlayer,
            int damage)
        {
            SvaCombatHudTelemetry.SvaTelemetryCapture telemetry = s.Telemetry;
            telemetry.StruckBodyPart = s.StruckBodyPart;
            telemetry.DamageDealt = damage;
            telemetry.SvaArmorAbsorption = s.ArmorHit.ArmorDmgMod;
            telemetry.EffectiveAttackerSkill = s.Attacker == s.Player
                ? SvaDefenseAndSkillHelper.GetTrueSkillValue(s.Player, (DFCareer.Skills)s.SkillId)
                : s.AttackerLevelSkill;
            if (damage > 0)
                telemetry.IsHit = true;

            if (s.Attacker == s.Player)
                SvaCombatHudTelemetry.RecordPlayerOutgoing(s.Player, s.Target, s.Weapon, s.WeaponMat, isEnemyFacingAwayFromPlayer, in telemetry);
            else if (s.Target == s.Player)
                SvaCombatHudTelemetry.RecordPlayerIncoming(s.Attacker, s.Player, s.Weapon, s.WeaponMat, s.SkillId, in telemetry);

            if (s.Target == s.Player && damage > 0)
                PlayerArmorHitEventEmitter.EmitPlayerStruckArmorEvents(s.Player, s.Attacker, s.Weapon, s.StruckBodyPart, damage);

            if (s.Attacker == s.Player && damage > 0 && s.Target?.EntityBehaviour != null)
                CombatAttributionTracker.RecordPlayerHitOnEnemy(s.Target.EntityBehaviour);

            SvaAttackPostProcessor.BroadcastSingleVcehEvent(in postCtx, damage);
        }
    }
}