using DaggerfallConnect;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects;

namespace CustomSkillFramework
{
    /// <summary>
    /// Handles post-hit <c>PhysicalCombatAndArmorOverhaul</c> (<c>PCAO v1.44</c>) resolution:
    /// Ring of Namira reflection, weapon poison &amp; custom material on-hit effects, player
    /// armor-hit event emission, combat attribution, and single VCEH event broadcasting.
    /// </summary>
    /// <seealso cref="PcaoAttackPipeline"/>
    internal static class PcaoAttackPostProcessor
    {
        /// <summary>Triggers Ring of Namira melee damage reflection when equipped on the player defender.</summary>
        internal static void ApplyRingOfNamiraIfEquipped(DaggerfallEntity target, EnemyEntity enemyAttacker, int damage)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (target != player || enemyAttacker?.EntityBehaviour == null)
                return;

            DaggerfallUnityItem[] equip = target.ItemEquipTable?.EquipTable;
            if (equip == null || equip.Length < 6)
                return;

            bool hasNamira = (equip[4]?.ContainsEnchantment(EnchantmentTypes.SpecialArtifactEffect, 7) ?? false) ||
                             (equip[5]?.ContainsEnchantment(EnchantmentTypes.SpecialArtifactEffect, 7) ?? false);
            if (hasNamira)
            {
                GameManager.Instance?.EntityEffectBroker?.GetEffectTemplate(RingOfNamiraEffect.EffectKey)
                    ?.EnchantmentPayloadCallback(EnchantmentPayloadFlags.None, null, null, enemyAttacker.EntityBehaviour, null, damage);
            }
        }

        /// <summary>Honors <see cref="CustomMaterialDefinition.AllowPoison"/>, applies blade poison, and runs custom on-hit effects.</summary>
        internal static void EvaluateWeaponPoisonAndOnHitEffects(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            DaggerfallUnityItem weapon,
            CustomMaterialDefinition weaponMat,
            int damage)
        {
            if (weapon == null)
                return;

            if (weaponMat != null && !weaponMat.AllowPoison && weapon.poisonType != Poisons.None)
                weapon.poisonType = Poisons.None;

            if (damage > 0 && weapon.poisonType != Poisons.None)
            {
                FormulaHelper.InflictPoison(attacker, target, weapon.poisonType, bypassResistance: false);
                weapon.poisonType = Poisons.None;
            }

            if (damage > 0 && weaponMat != null)
                CustomMaterialHitEffects.HandleCustomMaterialWeaponHitEffects(attacker, target, weaponMat);
        }

        /// <summary>Emits player armor-hit events, records combat attribution, and fires a single VCEH event.</summary>
        internal static void BroadcastCombatEvents(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            DaggerfallUnityItem weapon,
            int struckBodyPart,
            int damage)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (target == player && damage > 0)
                PlayerArmorHitEventEmitter.EmitPlayerStruckArmorEvents(player, attacker, weapon, struckBodyPart, damage);

            if (attacker == player && damage > 0 && target?.EntityBehaviour != null)
                CombatAttributionTracker.RecordPlayerHitOnEnemy(target.EntityBehaviour);

            if (CustomCombatEventHandlerCompat.HasTestSubscribersForSelfTest)
            {
                CustomCombatEventHandlerCompat.NotifyAttackDamageCalculated(attacker, target, weapon, struckBodyPart, damage);
                return;
            }
            if (CustomCombatEventHandlerCompat.IsTestSuiteIsolated)
                return;

            PcaoReflectionCache.InvokePcaoAttackDamageCalculated(attacker, target, weapon, struckBodyPart, damage);
        }
    }
}
