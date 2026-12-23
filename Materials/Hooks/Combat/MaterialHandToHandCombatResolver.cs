using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;

namespace CustomSkillFramework
{
    /// <summary>
    /// Resolves player/humanoid hand-to-hand attacks and monster 3-slot natural multi-attacks
    /// when custom armor/shield defenses are active, recording outgoing and incoming HUD telemetry.
    /// </summary>
    /// <seealso cref="CustomMaterialCombatHooks"/>
    /// <seealso cref="CombatHudTelemetryRecorder"/>
    internal static class MaterialHandToHandCombatResolver
    {
        private const int MONSTER_ATTACK_SLOT_COUNT = 3;
        private const int REFLEX_BASE_THRESHOLD = 50;
        private const int REFLEX_STEP_MULTIPLIER = 10;
        private const int REFLEX_AVERAGE_INDEX = (int)PlayerReflexes.Average;
        private const int D100_MODULO = 100;

        private struct MonsterMultiAttackState
        {
            public int ReflexesChance;
            public bool RecordSlots;
            public List<string> SlotRollEntries;
            public List<string> SlotDmgEntries;
            public int Damage;
            public int ActiveAttackCount;
            public int HitsLanded;
            public bool AllEvadedByReflexes;
        }

        /// <summary>
        /// Dispatches unarmed combat described by <paramref name="ctx"/> to either humanoid hand-to-hand
        /// resolution or monster 3-slot natural multi-attack resolution, returning clamped non-negative damage.
        /// </summary>
        /// <param name="ctx">Captured physical attack context.</param>
        /// <returns>Clamped non-negative damage dealt.</returns>
        internal static int ResolveHandToHandOrMonsterAttack(in PhysicalAttackContext ctx)
        {
            if (ctx.Attacker == ctx.Player || (ctx.AiAttacker != null && ctx.AiAttacker.EntityType == EntityTypes.EnemyClass))
                return ResolveHumanoidHandToHand(in ctx);

            if (ctx.AiAttacker != null)
            {
                return ResolveMonsterNaturalMultiAttack(
                    ctx.AiAttacker, ctx.Target, ctx.Player, ctx.SkillID,
                    ctx.ChanceToHitMod, ctx.StruckBodyPart, ctx.DefenderHasCustomArmor);
            }

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("MaterialHandToHandCombatResolver.ResolveHandToHandOrMonsterAttack: early exit (non-player attacker with null AiAttacker).");
            return 0;
        }

        /// <summary>
        /// Evaluates a single player or <see cref="EntityTypes.EnemyClass"/> hand-to-hand strike from <paramref name="ctx"/>.
        /// </summary>
        /// <param name="ctx">Captured physical attack context.</param>
        /// <returns>Clamped non-negative hand-to-hand damage dealt.</returns>
        private static int ResolveHumanoidHandToHand(in PhysicalAttackContext ctx)
        {
            var defBreakdown = ctx.DefenderHasCustomArmor
                ? CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(ctx.Target, ctx.Attacker, ctx.StruckBodyPart, null)
                : default(CustomMaterialDefenseResolver.PhysicalDefenseBreakdown);

            var hitCtx = new HitEvaluationContext
            {
                Attacker = ctx.Attacker,
                Target = ctx.Target,
                ChanceToHitMod = ctx.ChanceToHitMod + defBreakdown.TotalToHitMod,
                StruckBodyPart = ctx.StruckBodyPart,
                SwingDirection = ctx.SwingDirLabel,
                SwingToHitMod = ctx.SwingToHitMod,
                DefBreakdown = defBreakdown,
                BackstabMod = ctx.BackstabChance
            };

            bool hitSuccess = MaterialHitChanceEvaluator.EvaluateAndRecordHit(in hitCtx, out LastPlayerAttackSnapshot snap);
            if (ctx.Attacker == ctx.Player)
                snap.WeaponName = CombatHudTelemetryRecorder.LABEL_UNARMED_HAND_TO_HAND;

            int damage = 0;
            int eliteBossDelta = 0;
            if (hitSuccess)
            {
                damage = FormulaHelper.CalculateHandToHandAttackDamage(ctx.Attacker, ctx.Target, ctx.DamageModifiers, ctx.Attacker == ctx.Player);
                int preBackstabDmg = damage;
                damage = FormulaHelper.CalculateBackstabDamage(damage, ctx.BackstabChance);
                bool backstabTriggered = CombatHudTelemetryRecorder.WasBackstabTriggered(ctx.BackstabChance, preBackstabDmg, damage);

                // Scale Notice Boards elite boss damage BEFORE custom armor damage reduction runs
                damage = NoticeBoardsCompat.ApplyPreArmorEliteBossDamage(ctx.Attacker, damage, out eliteBossDelta);
                damage = ApplyCustomDefenderArmorMitigation(ctx.Target, ctx.StruckBodyPart, ctx.DefenderHasCustomArmor, in defBreakdown, damage);

                if (damage > 0 && ctx.Attacker == ctx.Player && ctx.Target?.EntityBehaviour != null)
                    CombatAttributionTracker.RecordPlayerHitOnEnemy(ctx.Target.EntityBehaviour);

                if (ctx.Attacker == ctx.Player)
                {
                    snap.BackstabTriggered = backstabTriggered;
                    snap.ApplyDamageDefenseBreakdown(defBreakdown);
                }
            }

            damage = Mathf.Max(0, damage);
            RecordHumanoidHandToHandTelemetry(in ctx, in defBreakdown, ref snap, hitSuccess, damage, eliteBossDelta);
            return damage;
        }

        private static int ApplyCustomDefenderArmorMitigation(
            DaggerfallEntity target,
            int struckBodyPart,
            bool defenderHasCustomArmor,
            in CustomMaterialDefenseResolver.PhysicalDefenseBreakdown defBreakdown,
            int damage)
        {
            if (damage <= 0 || !defenderHasCustomArmor)
                return damage;

            int mitigated = Mathf.Max(0, damage - defBreakdown.TotalDamageReduction);
            float unarmedMult = CustomMaterialMultiplierResolver.ComputeDefenderWeaponTypeDamageMultiplier(
                target, struckBodyPart, null);
            if (!Mathf.Approximately(unarmedMult, 1.0f))
                mitigated = Mathf.Max(0, Mathf.RoundToInt(mitigated * unarmedMult));

            return mitigated;
        }

        private static void RecordHumanoidHandToHandTelemetry(
            in PhysicalAttackContext ctx,
            in CustomMaterialDefenseResolver.PhysicalDefenseBreakdown defBreakdown,
            ref LastPlayerAttackSnapshot snap,
            bool hitSuccess,
            int damage,
            int eliteBossDelta)
        {
            if (ctx.Attacker == ctx.Player)
            {
                snap.DamageDealt = damage;
                CombatToHitHudOverlay.RecordLastPlayerAttack(snap);
            }
            else if (ctx.Target == ctx.Player)
            {
                var incomingReq = new CombatHudTelemetryRecorder.NpcDirectAttackSnapshotRequest
                {
                    Attacker = ctx.Attacker,
                    Player = ctx.Player,
                    SkillID = ctx.SkillID,
                    StruckBodyPart = ctx.StruckBodyPart,
                    AttackSourceName = CombatHudTelemetryRecorder.LABEL_UNARMED_HAND_TO_HAND,
                    DefBreakdown = defBreakdown,
                    IsHit = hitSuccess,
                    Damage = damage
                };
                CombatHudTelemetryRecorder.RecordNpcDirectAttackIncomingSnapshot(in incomingReq);
                if (eliteBossDelta != 0)
                    NoticeBoardsCompat.UpdateIncomingHudForEliteBoss(ctx.Attacker, ctx.Target, damage - eliteBossDelta, damage);
            }
        }

        /// <summary>
        /// Evaluates up to three natural damage slots for an <see cref="EntityTypes.EnemyMonster"/>
        /// attacker, applying player Reflexes evasion gates and custom armor damage reduction.
        /// </summary>
        private static int ResolveMonsterNaturalMultiAttack(
            EnemyEntity monster,
            DaggerfallEntity target,
            PlayerEntity player,
            short skillID,
            int chanceToHitMod,
            int struckBodyPart,
            bool defenderHasCustomArmor)
        {
            var defBreakdown = defenderHasCustomArmor
                ? CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(target, monster, struckBodyPart, null)
                : default(CustomMaterialDefenseResolver.PhysicalDefenseBreakdown);

            bool recordSlots = target == player && CombatIncomingHudOverlay.IsVisible;
            var state = new MonsterMultiAttackState
            {
                ReflexesChance = player != null
                    ? REFLEX_BASE_THRESHOLD - (REFLEX_STEP_MULTIPLIER * ((int)player.Reflexes - REFLEX_AVERAGE_INDEX))
                    : REFLEX_BASE_THRESHOLD,
                RecordSlots = recordSlots,
                SlotRollEntries = recordSlots ? new List<string>(MONSTER_ATTACK_SLOT_COUNT) : null,
                SlotDmgEntries = recordSlots ? new List<string>(MONSTER_ATTACK_SLOT_COUNT) : null,
                AllEvadedByReflexes = true
            };

            for (int attackNumber = 0; attackNumber < MONSTER_ATTACK_SLOT_COUNT; attackNumber++)
            {
                GetMonsterAttackSlotRange(monster.MobileEnemy, attackNumber, out int minBase, out int maxBase);
                if (minBase > 0)
                    EvaluateSingleMonsterAttackSlot(monster, target, chanceToHitMod + defBreakdown.TotalToHitMod, struckBodyPart, minBase, maxBase, ref state);
            }

            // Scale Notice Boards elite boss natural attack damage BEFORE custom armor damage reduction runs
            int damage = NoticeBoardsCompat.ApplyPreArmorEliteBossDamage(monster, state.Damage, out int eliteBossDelta);
            damage = ApplyCustomDefenderArmorMitigation(target, struckBodyPart, defenderHasCustomArmor, in defBreakdown, damage);

            damage = Mathf.Max(0, damage);
            if (recordSlots)
            {
                var multiReq = new CombatHudTelemetryRecorder.MonsterMultiAttackSnapshotRequest
                {
                    Monster = monster,
                    Player = player,
                    SkillID = skillID,
                    ChanceToHitMod = chanceToHitMod,
                    StruckBodyPart = struckBodyPart,
                    ActiveAttackCount = state.ActiveAttackCount,
                    HitsLanded = state.HitsLanded,
                    AllEvadedByReflexes = state.AllEvadedByReflexes,
                    SlotRollEntries = state.SlotRollEntries,
                    SlotDmgEntries = state.SlotDmgEntries,
                    DefBreakdown = defBreakdown,
                    Damage = damage
                };
                CombatHudTelemetryRecorder.RecordMonsterMultiAttackIncomingSnapshot(in multiReq);
                if (eliteBossDelta != 0)
                    NoticeBoardsCompat.UpdateIncomingHudForEliteBoss(monster, target, damage - eliteBossDelta, damage);
            }

            return damage;
        }

        /// <summary>
        /// Evaluates a single active natural attack slot (Reflexes evasion gate, hit roll, damage roll, and HUD telemetry).
        /// </summary>
        private static void EvaluateSingleMonsterAttackSlot(
            EnemyEntity monster,
            DaggerfallEntity target,
            int adjustedToHitMod,
            int struckBodyPart,
            int minBase,
            int maxBase,
            ref MonsterMultiAttackState state)
        {
            state.ActiveAttackCount++;
            if ((DFRandom.rand() % D100_MODULO) >= state.ReflexesChance)
            {
                if (state.RecordSlots)
                {
                    state.SlotRollEntries.Add($"#{state.ActiveAttackCount}: Reflexes (EVADED)");
                    state.SlotDmgEntries.Add($"#{state.ActiveAttackCount}: Evaded");
                }
                return;
            }

            state.AllEvadedByReflexes = false;
            bool slotHit = FormulaHelper.CalculateSuccessfulHit(monster, target, adjustedToHitMod, struckBodyPart);
            int slotRollVal = state.RecordSlots ? CombatIncomingHudOverlay.GetLastEnemyAttackSnapshotForTest().RolledValue : 0;

            if (slotHit)
            {
                state.HitsLanded++;
                int hitDamage = UnityEngine.Random.Range(minBase, maxBase + 1);
                if (hitDamage > 0)
                {
                    FormulaHelper.OnMonsterHit(monster, target, hitDamage);
                    state.Damage += hitDamage + FormulaHelper.GetBonusOrPenaltyByEnemyType(monster, target);
                }
                if (state.RecordSlots)
                {
                    state.SlotRollEntries.Add($"#{state.ActiveAttackCount}: {slotRollVal} (HIT)");
                    state.SlotDmgEntries.Add($"#{state.ActiveAttackCount}: {hitDamage}");
                }
            }
            else if (state.RecordSlots)
            {
                state.SlotRollEntries.Add($"#{state.ActiveAttackCount}: {slotRollVal} (MISS)");
                state.SlotDmgEntries.Add($"#{state.ActiveAttackCount}: Missed");
            }
        }

        /// <summary>
        /// Reads the min/max base damage pair for slot <paramref name="slotIndex"/> (0, 1, or 2) on <paramref name="mobile"/>.
        /// </summary>
        private static void GetMonsterAttackSlotRange(MobileEnemy mobile, int slotIndex, out int minBase, out int maxBase)
        {
            if (slotIndex == 0)
            {
                minBase = mobile.MinDamage;
                maxBase = mobile.MaxDamage;
            }
            else if (slotIndex == 1)
            {
                minBase = mobile.MinDamage2;
                maxBase = mobile.MaxDamage2;
            }
            else
            {
                minBase = mobile.MinDamage3;
                maxBase = mobile.MaxDamage3;
            }
        }
    }
}
