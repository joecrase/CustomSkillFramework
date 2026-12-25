using System.Collections.Generic;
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
    /// Parameter object passed to <see cref="MaterialHitChanceEvaluator.EvaluateAndRecordHit"/>
    /// to avoid a 14-parameter method signature while preserving full Combat HUD telemetry.
    /// </summary>
    internal struct HitEvaluationContext
    {
        public DaggerfallEntity Attacker;
        public DaggerfallEntity Target;
        public int ChanceToHitMod;
        public int StruckBodyPart;
        public string SwingDirection;
        public int SwingToHitMod;
        public int WeaponVsTargetHitMod;
        public string WeaponMatSource;
        public CustomMaterialDefenseResolver.PhysicalDefenseBreakdown DefBreakdown;
        public int WeaponAdjHitDelta;
        public string WeaponAdjHitProvider;
        public int BackstabMod;
        public bool AllowDelegateToPrev;
    }

    /// <summary>
    /// Evaluates DFU hit-chance rolls for player and NPC attackers while capturing complete
    /// outgoing and incoming Combat HUD breakdown snapshots.
    /// </summary>
    /// <seealso cref="CustomMaterialCombatHooks"/>
    /// <seealso cref="CombatHudTelemetryRecorder"/>
    internal static class MaterialHitChanceEvaluator
    {
        private static readonly Dictionary<WeaponStates, string> weaponStateNameCache =
            new Dictionary<WeaponStates, string>();

        /// <summary>
        /// Returns the cached string name for <paramref name="state"/> without per-swing enum boxing.
        /// </summary>
        internal static string GetCachedWeaponStateName(WeaponStates state)
        {
            if (!weaponStateNameCache.TryGetValue(state, out string name))
            {
                name = state.ToString();
                weaponStateNameCache[state] = name;
            }
            return name;
        }

        /// <summary>
        /// Evaluates a hit roll described by <paramref name="ctx"/>, recording an incoming HUD
        /// snapshot when an NPC attacks the player or populating <paramref name="snapshot"/> when
        /// the player attacks an enemy.
        /// </summary>
        internal static bool EvaluateAndRecordHit(
            in HitEvaluationContext ctx,
            out LastPlayerAttackSnapshot snapshot)
        {
            snapshot = default(LastPlayerAttackSnapshot);
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (ctx.Attacker != player)
                return EvaluateNpcHitChance(in ctx, player);

            return EvaluatePlayerHitChance(in ctx, out snapshot);
        }

        /// <summary>
        /// Evaluates an NPC-to-player or NPC-to-NPC hit roll and records incoming HUD telemetry when targeting the player.
        /// </summary>
        private static bool EvaluateNpcHitChance(in HitEvaluationContext ctx, PlayerEntity player)
        {
            int npcArmorMod = FormulaHelper.CalculateArmorToHit(ctx.Target, ctx.StruckBodyPart);
            int npcAdrenalineMod = FormulaHelper.CalculateAdrenalineRushToHit(ctx.Attacker, ctx.Target);
            int npcEnchantMod = ctx.Attacker.ChanceToHitModifier;
            int npcStatsMod = FormulaHelper.CalculateStatsToHit(ctx.Attacker, ctx.Target);
            int npcSkillsMod = FormulaHelper.CalculateSkillsToHit(ctx.Attacker, ctx.Target);
            int npcAdjustmentsMod = FormulaHelper.CalculateAdjustmentsToHit(ctx.Attacker, ctx.Target);

            int npcRawUnclamped = ctx.ChanceToHitMod + npcArmorMod + npcAdrenalineMod +
                                  npcEnchantMod + npcStatsMod + npcSkillsMod + npcAdjustmentsMod;
            int npcFinalChance = Mathf.Clamp(npcRawUnclamped, 3, 97);
            int npcRoll = UnityEngine.Random.Range(1, 101);
            bool npcIsHit = npcRoll <= npcFinalChance;

            bool npcDelegated = ctx.AllowDelegateToPrev && CustomMaterialCombatHooks.prevCalculateSuccessfulHit != null;
            if (npcDelegated)
                npcIsHit = CustomMaterialCombatHooks.prevCalculateSuccessfulHit(ctx.Attacker, ctx.Target, ctx.ChanceToHitMod, ctx.StruckBodyPart);

            if (ctx.Target == player && CombatIncomingHudOverlay.IsVisible)
            {
                var npcHitReq = new CombatHudTelemetryRecorder.NpcHitRollSnapshotRequest
                {
                    NpcArmorMod = npcArmorMod,
                    NpcAdrenalineMod = npcAdrenalineMod,
                    NpcEnchantMod = npcEnchantMod,
                    NpcAdjustmentsMod = npcAdjustmentsMod,
                    NpcRawUnclamped = npcRawUnclamped,
                    NpcFinalChance = npcFinalChance,
                    NpcRoll = npcRoll,
                    NpcIsHit = npcIsHit,
                    NpcDelegated = npcDelegated
                };
                CombatHudTelemetryRecorder.RecordNpcHitRollSnapshot(in ctx, player, in npcHitReq);
            }

            return npcIsHit;
        }

        /// <summary>
        /// Evaluates a player-to-target hit roll (including explicit Critical Strike roll capture)
        /// and populates <paramref name="snapshot"/> for the outgoing Combat HUD.
        /// </summary>
        private static bool EvaluatePlayerHitChance(
            in HitEvaluationContext ctx,
            out LastPlayerAttackSnapshot snapshot)
        {
            int armorMod = FormulaHelper.CalculateArmorToHit(ctx.Target, ctx.StruckBodyPart);
            int adrenalineMod = FormulaHelper.CalculateAdrenalineRushToHit(ctx.Attacker, ctx.Target);
            int enchantMod = ctx.Attacker.ChanceToHitModifier;
            int statsMod = FormulaHelper.CalculateStatsToHit(ctx.Attacker, ctx.Target);
            int adjustmentsMod = FormulaHelper.CalculateAdjustmentsToHit(ctx.Attacker, ctx.Target);

            int critMod = 0;
            int critSkill = ctx.Attacker.Skills.GetLiveSkillValue(DFCareer.Skills.CriticalStrike);
            bool critRolled = critSkill > 0;
            if (critRolled && UnityEngine.Random.Range(1, 101) <= critSkill)
                critMod = critSkill / 10;

            int skillsMod = -(ctx.Target.Skills.GetLiveSkillValue(DFCareer.Skills.Dodging) / 4) + critMod;
            int rawUnclampedChance = ctx.ChanceToHitMod + armorMod + adrenalineMod + enchantMod + statsMod + skillsMod + adjustmentsMod;
            int finalChance = Mathf.Clamp(rawUnclampedChance, 3, 97);
            int roll = UnityEngine.Random.Range(1, 101);
            bool isHit = roll <= finalChance;

            bool delegatedToExternal = ctx.AllowDelegateToPrev && CustomMaterialCombatHooks.prevCalculateSuccessfulHit != null;
            if (delegatedToExternal)
                isHit = CustomMaterialCombatHooks.prevCalculateSuccessfulHit(ctx.Attacker, ctx.Target, ctx.ChanceToHitMod, ctx.StruckBodyPart);

            int specialAccuracySum = ctx.WeaponVsTargetHitMod + ctx.DefBreakdown.TotalToHitMod + ctx.WeaponAdjHitDelta +
                                     ctx.BackstabMod + adrenalineMod + critMod;
            int preSwingPreAcChance = rawUnclampedChance - armorMod - ctx.SwingToHitMod - specialAccuracySum;

            var playerHitReq = new CombatHudTelemetryRecorder.PlayerAttackSnapshotRequest
            {
                ArmorMod = armorMod,
                PreSwingPreAcChance = preSwingPreAcChance,
                AdrenalineMod = adrenalineMod,
                CritRolled = critRolled,
                CritMod = critMod,
                FinalChance = finalChance,
                Roll = roll,
                IsHit = isHit,
                DelegatedToExternal = delegatedToExternal
            };
            snapshot = CombatHudTelemetryRecorder.CreatePlayerAttackSnapshot(in ctx, in playerHitReq);
            return isHit;
        }
    }
}
