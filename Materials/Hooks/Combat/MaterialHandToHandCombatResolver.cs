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

            return 0;
        }

        /// <summary>
        /// Evaluates a single player or <see cref="EntityTypes.EnemyClass"/> hand-to-hand strike from <paramref name="ctx"/>.
        /// </summary>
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

                if (damage > 0 && ctx.DefenderHasCustomArmor)
                {
                    damage = Mathf.Max(0, damage - defBreakdown.TotalDamageReduction);
                    float unarmedMult = CustomMaterialMultiplierResolver.ComputeDefenderWeaponTypeDamageMultiplier(
                        ctx.Target, ctx.StruckBodyPart, null);
                    if (!Mathf.Approximately(unarmedMult, 1.0f))
                        damage = Mathf.Max(0, Mathf.RoundToInt(damage * unarmedMult));
                }

                if (damage > 0 && ctx.Attacker == ctx.Player && ctx.Target?.EntityBehaviour != null)
                    CombatAttributionTracker.RecordPlayerHitOnEnemy(ctx.Target.EntityBehaviour);

                if (ctx.Attacker == ctx.Player)
                {
                    snap.BackstabTriggered = backstabTriggered;
                    snap.ApplyDamageDefenseBreakdown(defBreakdown);
                }
            }

            damage = Mathf.Max(0, damage);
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
            return damage;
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
                ReflexesChance = player != null ? 50 - (10 * ((int)player.Reflexes - 2)) : 50,
                RecordSlots = recordSlots,
                SlotRollEntries = recordSlots ? new List<string>(3) : null,
                SlotDmgEntries = recordSlots ? new List<string>(3) : null,
                AllEvadedByReflexes = true
            };

            for (int attackNumber = 0; attackNumber < 3; attackNumber++)
            {
                GetMonsterAttackSlotRange(monster.MobileEnemy, attackNumber, out int minBase, out int maxBase);
                if (minBase > 0)
                    EvaluateSingleMonsterAttackSlot(monster, target, chanceToHitMod + defBreakdown.TotalToHitMod, struckBodyPart, minBase, maxBase, ref state);
            }

            // Scale Notice Boards elite boss natural attack damage BEFORE custom armor damage reduction runs
            int damage = NoticeBoardsCompat.ApplyPreArmorEliteBossDamage(monster, state.Damage, out int eliteBossDelta);

            if (damage > 0 && defenderHasCustomArmor)
            {
                damage = Mathf.Max(0, damage - defBreakdown.TotalDamageReduction);
                float monsterUnarmedMult = CustomMaterialMultiplierResolver.ComputeDefenderWeaponTypeDamageMultiplier(
                    target, struckBodyPart, null);
                if (!Mathf.Approximately(monsterUnarmedMult, 1.0f))
                    damage = Mathf.Max(0, Mathf.RoundToInt(damage * monsterUnarmedMult));
            }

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
            if ((DFRandom.rand() % 100) >= state.ReflexesChance)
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
