using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Evaluates weapon attack accuracy, custom material damage modifiers, custom armor damage
    /// reduction, on-hit poison/spell triggers, and weapon poison suppression when either the
    /// weapon or defender armor uses a custom material.
    /// </summary>
    /// <seealso cref="CustomMaterialCombatHooks"/>
    /// <seealso cref="CombatHudTelemetryRecorder"/>
    internal static class MaterialWeaponCombatResolver
    {
        private const int ITEM_FLAG_BLUNT_WEAPON = 0x10;
        private const float NEUTRAL_MULTIPLIER = 1.0f;

        /// <summary>
        /// Resolves a weapon strike described by <paramref name="ctx"/> and records outgoing or incoming
        /// Combat HUD snapshots, returning clamped non-negative damage.
        /// </summary>
        /// <param name="ctx">Captured physical attack context.</param>
        /// <returns>Clamped non-negative weapon damage dealt.</returns>
        internal static int ResolveWeaponAttack(in PhysicalAttackContext ctx)
        {
            int chanceToHitMod = ctx.ChanceToHitMod;
            int weaponVsTargetHit = 0;
            string weaponMatSource = ctx.WeaponMat?.DisplayName;
            if (ctx.WeaponMat != null)
            {
                chanceToHitMod += ctx.WeaponMat.EffectiveToHitModifier;
                weaponVsTargetHit = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(ctx.WeaponMat.ToHitVsTarget, ctx.Target);
                chanceToHitMod += weaponVsTargetHit;
            }
            else
            {
                chanceToHitMod += FormulaHelper.CalculateWeaponToHit(ctx.Weapon);
            }

            var defBreakdown = ctx.DefenderHasCustomArmor
                ? CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(ctx.Target, ctx.Attacker, ctx.StruckBodyPart, ctx.Weapon)
                : default(CustomMaterialDefenseResolver.PhysicalDefenseBreakdown);
            if (ctx.DefenderHasCustomArmor)
                chanceToHitMod += defBreakdown.TotalToHitMod;

            int preAdjHitMod = chanceToHitMod;
            chanceToHitMod = FormulaHelper.AdjustWeaponHitChanceMod(ctx.Attacker, ctx.Target, chanceToHitMod, ctx.WeaponAnimTime, ctx.Weapon);
            int weaponAdjHitDelta = chanceToHitMod - preAdjHitMod;
            string weaponAdjHitProvider = weaponAdjHitDelta != 0
                ? CombatToHitHudOverlay.GetFormulaOverrideProviderTitle(FormulaHookNames.ADJUST_WEAPON_HIT_CHANCE_MOD)
                : null;

            var hitCtx = new HitEvaluationContext
            {
                Attacker = ctx.Attacker,
                Target = ctx.Target,
                ChanceToHitMod = chanceToHitMod,
                StruckBodyPart = ctx.StruckBodyPart,
                SwingDirection = ctx.SwingDirLabel,
                SwingToHitMod = ctx.SwingToHitMod,
                WeaponVsTargetHitMod = weaponVsTargetHit,
                WeaponMatSource = weaponMatSource,
                DefBreakdown = defBreakdown,
                WeaponAdjHitDelta = weaponAdjHitDelta,
                WeaponAdjHitProvider = weaponAdjHitProvider,
                BackstabMod = ctx.BackstabChance
            };

            bool hitSuccess = MaterialHitChanceEvaluator.EvaluateAndRecordHit(in hitCtx, out LastPlayerAttackSnapshot snap);
            if (ctx.Attacker == ctx.Player)
                snap.WeaponName = ctx.Weapon.shortName;

            int damage = 0;
            int eliteBossDelta = 0;
            if (hitSuccess)
                damage = ComputeConfirmedWeaponHitDamage(in ctx, weaponMatSource, defBreakdown, ref snap, out eliteBossDelta);

            ApplyWeaponPoisonAndSuppression(ctx.Attacker, ctx.Target, ctx.Player, ctx.Weapon, ctx.WeaponMat, damage, ref snap);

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
                    AttackSourceName = ctx.Weapon.shortName,
                    Weapon = ctx.Weapon,
                    WeaponMat = ctx.WeaponMat,
                    DefBreakdown = defBreakdown,
                    IsHit = damage > 0 || hitSuccess,
                    Damage = damage
                };
                CombatHudTelemetryRecorder.RecordNpcDirectAttackIncomingSnapshot(in incomingReq);
                if (eliteBossDelta != 0)
                    NoticeBoardsCompat.UpdateIncomingHudForEliteBoss(ctx.Attacker, ctx.Target, damage - eliteBossDelta, damage);
            }

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"MaterialWeaponCombatResolver.ResolveWeaponAttack: weapon='{ctx.Weapon?.shortName ?? "null"}', hit={hitSuccess}, damage={damage}.");

            return damage;
        }

        /// <summary>
        /// Computes final damage on a confirmed weapon hit, triggers custom material on-hit
        /// effects, and populates player outgoing HUD damage fields.
        /// </summary>
        private static int ComputeConfirmedWeaponHitDamage(
            in PhysicalAttackContext ctx,
            string weaponMatSource,
            CustomMaterialDefenseResolver.PhysicalDefenseBreakdown defBreakdown,
            ref LastPlayerAttackSnapshot snap,
            out int eliteBossDelta)
        {
            int damage = FormulaHelper.CalculateWeaponAttackDamage(ctx.Attacker, ctx.Target, ctx.DamageModifiers, ctx.WeaponAnimTime, ctx.Weapon);
            damage = ApplyCustomOutgoingWeaponDamage(in ctx, damage, out int customMatVsDmg);

            int preBackstabDmg = damage;
            damage = FormulaHelper.CalculateBackstabDamage(damage, ctx.BackstabChance);
            bool backstabTriggered = CombatHudTelemetryRecorder.WasBackstabTriggered(ctx.BackstabChance, preBackstabDmg, damage);

            // Scale Notice Boards elite boss weapon damage BEFORE custom armor damage reduction runs
            damage = NoticeBoardsCompat.ApplyPreArmorEliteBossDamage(ctx.Attacker, damage, out eliteBossDelta);

            if (damage > 0 && DefenderHasCustomArmor(defBreakdown))
                damage = Mathf.Max(0, damage - defBreakdown.TotalDamageReduction);

            // Flat-first, multiplier-second: scale incoming physical damage by defender DamageMultiplierVsWeaponType
            if (damage > 0 && ctx.DefenderHasCustomArmor)
            {
                float weaponTypeMult = CustomMaterialMultiplierResolver.ComputeDefenderWeaponTypeDamageMultiplier(
                    ctx.Target, ctx.StruckBodyPart, ctx.Weapon);
                if (!Mathf.Approximately(weaponTypeMult, NEUTRAL_MULTIPLIER))
                    damage = Mathf.Max(0, Mathf.RoundToInt(damage * weaponTypeMult));
            }

            if (damage > 0 && ctx.Attacker == ctx.Player && ctx.Target?.EntityBehaviour != null)
                CombatAttributionTracker.RecordPlayerHitOnEnemy(ctx.Target.EntityBehaviour);

            if (damage > 0 && ctx.WeaponMat != null)
                CustomMaterialHitEffects.HandleCustomMaterialWeaponHitEffects(ctx.Attacker, ctx.Target, ctx.WeaponMat);

            if (ctx.Attacker == ctx.Player)
            {
                PopulatePlayerOutgoingDamageSnapshot(
                    in ctx, weaponMatSource, in defBreakdown, customMatVsDmg, backstabTriggered, ref snap);
            }

            return damage;
        }

        private static int ApplyCustomOutgoingWeaponDamage(
            in PhysicalAttackContext ctx,
            int baseDamage,
            out int customMatVsDmg)
        {
            customMatVsDmg = 0;
            if (ctx.WeaponMat == null)
                return baseDamage;

            // Vanilla CalculateWeaponAttackDamage added weapon.GetWeaponMaterialModifier() which is 0 for >= 10
            customMatVsDmg = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(ctx.WeaponMat.DamageVsTarget, ctx.Target);
            int scaledMatBonus = CustomTomeOfBattleCompat.ApplyScaledPowerToCustomMaterialBonus(
                ctx.Attacker,
                ctx.WeaponMat.DamageModifier + customMatVsDmg);
            int damage = Mathf.Max(1, baseDamage + scaledMatBonus);

            // Flat-first, multiplier-second: scale outgoing weapon damage by DamageMultiplierVsTarget
            float targetDmgMult = CustomMaterialMultiplierResolver.ResolveTargetDamageMultiplier(ctx.WeaponMat, ctx.Target);
            if (!Mathf.Approximately(targetDmgMult, NEUTRAL_MULTIPLIER))
                damage = Mathf.Max(0, Mathf.RoundToInt(damage * targetDmgMult));

            return damage;
        }

        private static void PopulatePlayerOutgoingDamageSnapshot(
            in PhysicalAttackContext ctx,
            string weaponMatSource,
            in CustomMaterialDefenseResolver.PhysicalDefenseBreakdown defBreakdown,
            int customMatVsDmg,
            bool backstabTriggered,
            ref LastPlayerAttackSnapshot snap)
        {
            bool isSkeleton = ctx.Target is EnemyEntity enemyTarget && enemyTarget.CareerIndex == (int)MonsterCareers.SkeletalWarrior;
            snap.TierBypassedByMaterial = ctx.TierBypassedByMaterial;
            snap.CustomMaterialVsDamage = customMatVsDmg;
            snap.CustomMaterialName = weaponMatSource;
            snap.BackstabTriggered = backstabTriggered;
            snap.ApplyDamageDefenseBreakdown(defBreakdown);
            snap.IsSkeletonEdgedHalf = isSkeleton && (ctx.Weapon.flags & ITEM_FLAG_BLUNT_WEAPON) == 0;
            snap.IsSkeletonSilverDouble = isSkeleton && ctx.Weapon.NativeMaterialValue == (int)WeaponMaterialTypes.Silver;
            snap.OnHitPoisonName = CustomMaterialHitEffects.lastRolledPoisonName;
            snap.OnHitPoisonSucceeded = CustomMaterialHitEffects.lastRolledPoisonSucceeded;
            snap.OnHitEffectName = CustomMaterialHitEffects.lastRolledEffectName;
            snap.OnHitEffectSucceeded = CustomMaterialHitEffects.lastRolledEffectSucceeded;
            snap.CustomPropsAwareness = CombatHudFormatter.FormatCustomPropertiesAwareness(ctx.WeaponMat, ctx.Target, ctx.StruckBodyPart);
            snap.ExternalDamageDelta = CustomMaterialCombatHooks.LastExternalWeaponDamageDelta;
            snap.ExternalDamageProvider = CombatHudTelemetryRecorder.ResolveExternalDamageProviderTitle();
        }

        /// <summary>Returns whether <paramref name="defBreakdown"/> reflects active custom armor protection.</summary>
        private static bool DefenderHasCustomArmor(CustomMaterialDefenseResolver.PhysicalDefenseBreakdown defBreakdown)
        {
            return defBreakdown.TotalDamageReduction != 0 || !string.IsNullOrEmpty(defBreakdown.ContributingMaterials);
        }


        /// <summary>
        /// Suppresses applied blade poison when <see cref="CustomMaterialDefinition.AllowPoison"/> is
        /// <see langword="false"/>, or inflicts normal weapon poison on positive damage.
        /// </summary>
        private static void ApplyWeaponPoisonAndSuppression(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            PlayerEntity player,
            DaggerfallUnityItem weapon,
            CustomMaterialDefinition weaponMat,
            int damage,
            ref LastPlayerAttackSnapshot snap)
        {
            if (weaponMat != null && !weaponMat.AllowPoison && weapon.poisonType != Poisons.None)
            {
                weapon.poisonType = Poisons.None;
                if (attacker == player)
                    snap.PoisonSuppressedByMaterial = true;
            }

            if (damage > 0 && weapon.poisonType != Poisons.None)
            {
                FormulaHelper.InflictPoison(attacker, target, weapon.poisonType, false);
                weapon.poisonType = Poisons.None;
            }
        }
    }
}
