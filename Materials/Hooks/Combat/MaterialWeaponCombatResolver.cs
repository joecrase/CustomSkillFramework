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
        /// <summary>
        /// Resolves a weapon strike against <paramref name="target"/> and records outgoing or incoming
        /// Combat HUD snapshots, returning clamped non-negative damage.
        /// </summary>
        internal static int ResolveWeaponAttack(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            PlayerEntity player,
            DaggerfallUnityItem weapon,
            CustomMaterialDefinition weaponMat,
            bool tierBypassedByMaterial,
            short skillID,
            int chanceToHitMod,
            int damageModifiers,
            int weaponAnimTime,
            int backstabChance,
            int struckBodyPart,
            string swingDirLabel,
            int swingToHitMod,
            bool defenderHasCustomArmor)
        {
            int weaponVsTargetHit = 0;
            string weaponMatSource = weaponMat?.DisplayName;
            if (weaponMat != null)
            {
                chanceToHitMod += weaponMat.EffectiveToHitModifier;
                weaponVsTargetHit = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(weaponMat.ToHitVsTarget, target);
                chanceToHitMod += weaponVsTargetHit;
            }
            else
            {
                chanceToHitMod += FormulaHelper.CalculateWeaponToHit(weapon);
            }

            var defBreakdown = defenderHasCustomArmor
                ? CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(target, attacker, struckBodyPart, weapon)
                : default(CustomMaterialDefenseResolver.PhysicalDefenseBreakdown);
            if (defenderHasCustomArmor)
                chanceToHitMod += defBreakdown.TotalToHitMod;

            int preAdjHitMod = chanceToHitMod;
            chanceToHitMod = FormulaHelper.AdjustWeaponHitChanceMod(attacker, target, chanceToHitMod, weaponAnimTime, weapon);
            int weaponAdjHitDelta = chanceToHitMod - preAdjHitMod;
            string weaponAdjHitProvider = weaponAdjHitDelta != 0
                ? CombatToHitHudOverlay.GetFormulaOverrideProviderTitle(FormulaHookNames.ADJUST_WEAPON_HIT_CHANCE_MOD)
                : null;

            var hitCtx = new HitEvaluationContext
            {
                Attacker = attacker,
                Target = target,
                ChanceToHitMod = chanceToHitMod,
                StruckBodyPart = struckBodyPart,
                SwingDirection = swingDirLabel,
                SwingToHitMod = swingToHitMod,
                WeaponVsTargetHitMod = weaponVsTargetHit,
                WeaponMatSource = weaponMatSource,
                DefBreakdown = defBreakdown,
                WeaponAdjHitDelta = weaponAdjHitDelta,
                WeaponAdjHitProvider = weaponAdjHitProvider,
                BackstabMod = backstabChance
            };

            bool hitSuccess = MaterialHitChanceEvaluator.EvaluateAndRecordHit(in hitCtx, out LastPlayerAttackSnapshot snap);
            if (attacker == player)
                snap.WeaponName = weapon.shortName;

            int damage = 0;
            if (hitSuccess)
            {
                damage = ComputeConfirmedWeaponHitDamage(
                    attacker, target, player, weapon, weaponMat,
                    tierBypassedByMaterial, weaponMatSource, defBreakdown,
                    damageModifiers, weaponAnimTime, backstabChance, struckBodyPart,
                    ref snap);
            }

            ApplyWeaponPoisonAndSuppression(attacker, target, player, weapon, weaponMat, damage, ref snap);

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
                    weapon.shortName, weapon, weaponMat, defBreakdown,
                    damage > 0 || hitSuccess, damage);
            }

            return damage;
        }

        /// <summary>
        /// Computes final damage on a confirmed weapon hit, triggers custom material on-hit
        /// effects, and populates player outgoing HUD damage fields.
        /// </summary>
        private static int ComputeConfirmedWeaponHitDamage(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            PlayerEntity player,
            DaggerfallUnityItem weapon,
            CustomMaterialDefinition weaponMat,
            bool tierBypassedByMaterial,
            string weaponMatSource,
            CustomMaterialDefenseResolver.PhysicalDefenseBreakdown defBreakdown,
            int damageModifiers,
            int weaponAnimTime,
            int backstabChance,
            int struckBodyPart,
            ref LastPlayerAttackSnapshot snap)
        {
            int damage = FormulaHelper.CalculateWeaponAttackDamage(attacker, target, damageModifiers, weaponAnimTime, weapon);
            int customMatVsDmg = 0;
            if (weaponMat != null)
            {
                // Vanilla CalculateWeaponAttackDamage added weapon.GetWeaponMaterialModifier() which is 0 for >= 10
                damage += weaponMat.DamageModifier;
                customMatVsDmg = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(weaponMat.DamageVsTarget, target);
                damage = Mathf.Max(1, damage + customMatVsDmg);
            }

            int preBackstabDmg = damage;
            damage = FormulaHelper.CalculateBackstabDamage(damage, backstabChance);
            bool backstabTriggered = CombatHudTelemetryRecorder.WasBackstabTriggered(backstabChance, preBackstabDmg, damage);

            if (damage > 0 && defenderHasCustomArmor(defBreakdown))
                damage = Mathf.Max(0, damage - defBreakdown.TotalDamageReduction);

            if (damage > 0 && weaponMat != null)
                CustomMaterialHitEffects.HandleCustomMaterialWeaponHitEffects(attacker, target, weaponMat);

            if (attacker == player)
            {
                bool isSkeleton = target is EnemyEntity enemyTarget && enemyTarget.CareerIndex == (int)MonsterCareers.SkeletalWarrior;
                snap.TierBypassedByMaterial = tierBypassedByMaterial;
                snap.CustomMaterialVsDamage = customMatVsDmg;
                snap.CustomMaterialName = weaponMatSource;
                snap.BackstabTriggered = backstabTriggered;
                snap.ApplyDamageDefenseBreakdown(defBreakdown);
                snap.IsSkeletonEdgedHalf = isSkeleton && (weapon.flags & 0x10) == 0;
                snap.IsSkeletonSilverDouble = isSkeleton && weapon.NativeMaterialValue == (int)WeaponMaterialTypes.Silver;
                snap.OnHitPoisonName = CustomMaterialHitEffects.lastRolledPoisonName;
                snap.OnHitPoisonSucceeded = CustomMaterialHitEffects.lastRolledPoisonSucceeded;
                snap.OnHitEffectName = CustomMaterialHitEffects.lastRolledEffectName;
                snap.OnHitEffectSucceeded = CustomMaterialHitEffects.lastRolledEffectSucceeded;
                snap.CustomPropsAwareness = CombatHudFormatter.FormatCustomPropertiesAwareness(weaponMat, target, struckBodyPart);
                snap.ExternalDamageDelta = CustomMaterialCombatHooks.LastExternalWeaponDamageDelta;
                snap.ExternalDamageProvider = CombatHudTelemetryRecorder.ResolveExternalDamageProviderTitle();
            }

            return damage;
        }

        private static bool defenderHasCustomArmor(CustomMaterialDefenseResolver.PhysicalDefenseBreakdown defBreakdown)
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
