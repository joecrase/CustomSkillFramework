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
        /// <summary>
        /// Dispatches unarmed combat to either humanoid hand-to-hand resolution or monster
        /// 3-slot natural multi-attack resolution, returning clamped non-negative damage.
        /// </summary>
        internal static int ResolveHandToHandOrMonsterAttack(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            PlayerEntity player,
            EnemyEntity aiAttacker,
            short skillID,
            int chanceToHitMod,
            int damageModifiers,
            int backstabChance,
            int struckBodyPart,
            string swingDirLabel,
            int swingToHitMod,
            bool defenderHasCustomArmor)
        {
            if (attacker == player || (aiAttacker != null && aiAttacker.EntityType == EntityTypes.EnemyClass))
            {
                return ResolveHumanoidHandToHand(
                    attacker, target, player, skillID, chanceToHitMod, damageModifiers,
                    backstabChance, struckBodyPart, swingDirLabel, swingToHitMod, defenderHasCustomArmor);
            }

            if (aiAttacker != null)
            {
                return ResolveMonsterNaturalMultiAttack(
                    aiAttacker, target, player, skillID, chanceToHitMod, struckBodyPart, defenderHasCustomArmor);
            }

            return 0;
        }

        /// <summary>
        /// Evaluates a single player or <see cref="EntityTypes.EnemyClass"/> hand-to-hand strike.
        /// </summary>
        private static int ResolveHumanoidHandToHand(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            PlayerEntity player,
            short skillID,
            int chanceToHitMod,
            int damageModifiers,
            int backstabChance,
            int struckBodyPart,
            string swingDirLabel,
            int swingToHitMod,
            bool defenderHasCustomArmor)
        {
            var defBreakdown = defenderHasCustomArmor
                ? CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(target, attacker, struckBodyPart, null)
                : default(CustomMaterialDefenseResolver.PhysicalDefenseBreakdown);

            var hitCtx = new HitEvaluationContext
            {
                Attacker = attacker,
                Target = target,
                ChanceToHitMod = chanceToHitMod + defBreakdown.TotalToHitMod,
                StruckBodyPart = struckBodyPart,
                SwingDirection = swingDirLabel,
                SwingToHitMod = swingToHitMod,
                DefBreakdown = defBreakdown,
                BackstabMod = backstabChance
            };

            bool hitSuccess = MaterialHitChanceEvaluator.EvaluateAndRecordHit(in hitCtx, out LastPlayerAttackSnapshot snap);
            if (attacker == player)
                snap.WeaponName = CombatHudTelemetryRecorder.LABEL_UNARMED_HAND_TO_HAND;

            int damage = 0;
            if (hitSuccess)
            {
                damage = FormulaHelper.CalculateHandToHandAttackDamage(attacker, target, damageModifiers, attacker == player);
                int preBackstabDmg = damage;
                damage = FormulaHelper.CalculateBackstabDamage(damage, backstabChance);
                bool backstabTriggered = CombatHudTelemetryRecorder.WasBackstabTriggered(backstabChance, preBackstabDmg, damage);
                if (damage > 0 && defenderHasCustomArmor)
                    damage = Mathf.Max(0, damage - defBreakdown.TotalDamageReduction);

                if (attacker == player)
                {
                    snap.BackstabTriggered = backstabTriggered;
                    snap.ApplyDamageDefenseBreakdown(defBreakdown);
                }
            }

            damage = Mathf.Max(0, damage);
            if (attacker == player)
            {
                snap.DamageDealt = damage;
                CombatToHitHudOverlay.RecordLastPlayerAttack(snap);
            }
            else if (target == player)
            {
                CombatHudTelemetryRecorder.RecordNpcDirectAttackIncomingSnapshot(
                    attacker, player, skillID, struckBodyPart,
                    CombatHudTelemetryRecorder.LABEL_UNARMED_HAND_TO_HAND,
                    null, null, defBreakdown, hitSuccess, damage);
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

            int reflexesChance = player != null ? 50 - (10 * ((int)player.Reflexes - 2)) : 50;
            bool recordSlots = target == player && CombatIncomingHudOverlay.IsVisible;
            var slotRollEntries = recordSlots ? new List<string>(3) : null;
            var slotDmgEntries = recordSlots ? new List<string>(3) : null;

            int damage = 0;
            int activeAttackCount = 0;
            int hitsLanded = 0;
            bool allEvadedByReflexes = true;

            for (int attackNumber = 0; attackNumber < 3; attackNumber++)
            {
                GetMonsterAttackSlotRange(monster.MobileEnemy, attackNumber, out int minBase, out int maxBase);
                if (minBase <= 0)
                    continue;

                activeAttackCount++;
                bool passedReflexes = (DFRandom.rand() % 100) < reflexesChance;
                if (!passedReflexes)
                {
                    if (recordSlots)
                    {
                        slotRollEntries.Add($"#{activeAttackCount}: Reflexes (EVADED)");
                        slotDmgEntries.Add($"#{activeAttackCount}: Evaded");
                    }
                    continue;
                }

                allEvadedByReflexes = false;
                bool slotHit = FormulaHelper.CalculateSuccessfulHit(monster, target, chanceToHitMod + defBreakdown.TotalToHitMod, struckBodyPart);
                int slotRollVal = recordSlots ? CombatIncomingHudOverlay.GetLastEnemyAttackSnapshotForTest().RolledValue : 0;

                if (slotHit)
                {
                    hitsLanded++;
                    int hitDamage = UnityEngine.Random.Range(minBase, maxBase + 1);
                    if (hitDamage > 0)
                    {
                        FormulaHelper.OnMonsterHit(monster, target, hitDamage);
                        damage += hitDamage + FormulaHelper.GetBonusOrPenaltyByEnemyType(monster, target);
                    }
                    if (recordSlots)
                    {
                        slotRollEntries.Add($"#{activeAttackCount}: {slotRollVal} (HIT)");
                        slotDmgEntries.Add($"#{activeAttackCount}: {hitDamage}");
                    }
                }
                else if (recordSlots)
                {
                    slotRollEntries.Add($"#{activeAttackCount}: {slotRollVal} (MISS)");
                    slotDmgEntries.Add($"#{activeAttackCount}: Missed");
                }
            }

            if (damage > 0 && defenderHasCustomArmor)
                damage = Mathf.Max(0, damage - defBreakdown.TotalDamageReduction);

            damage = Mathf.Max(0, damage);
            if (recordSlots)
            {
                CombatHudTelemetryRecorder.RecordMonsterMultiAttackIncomingSnapshot(
                    monster, player, skillID, chanceToHitMod, struckBodyPart,
                    activeAttackCount, hitsLanded, allEvadedByReflexes,
                    slotRollEntries, slotDmgEntries, defBreakdown, damage);
            }

            return damage;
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
