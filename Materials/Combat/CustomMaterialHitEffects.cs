using System;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;


namespace CustomSkillFramework
{
    internal static class CustomMaterialHitEffects
    {
        private static string lastHitCustomMaterialId = null;
        private static int lastHitTargetInstanceId = 0;

        public static string LastHitCustomMaterialId => lastHitCustomMaterialId;

        public static string ConsumeKillingMaterialIdForEnemy(int enemyInstanceId)
        {
            if (lastHitTargetInstanceId == enemyInstanceId && !string.IsNullOrEmpty(lastHitCustomMaterialId))
            {
                string matId = lastHitCustomMaterialId;
                lastHitCustomMaterialId = null;
                lastHitTargetInstanceId = 0;
                return matId;
            }
            return null;
        }

        public static void HandleCustomMaterialWeaponHitEffects(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            CustomMaterialDefinition weaponMat)
        {
            if (weaponMat.ApplyPoisonOnHit != Poisons.None && weaponMat.PoisonChance > 0)
            {
                if (UnityEngine.Random.Range(1, 101) <= weaponMat.PoisonChance)
                    FormulaHelper.InflictPoison(attacker, target, weaponMat.ApplyPoisonOnHit, weaponMat.BypassPoisonResistance);
            }
            if (!string.IsNullOrWhiteSpace(weaponMat.ApplyEffectOnHit) && weaponMat.EffectChance > 0)
            {
                if (UnityEngine.Random.Range(1, 101) <= weaponMat.EffectChance)
                    ApplyOnHitSpellEffect(attacker, target, weaponMat.ApplyEffectOnHit, weaponMat.EffectMagnitude, weaponMat.EffectDuration);
            }
            if (attacker == GameManager.Instance?.PlayerEntity)
            {
                if (target?.EntityBehaviour != null)
                {
                    lastHitCustomMaterialId = weaponMat.MaterialId;
                    lastHitTargetInstanceId = target.EntityBehaviour.GetInstanceID();
                }
                SkillEventTriggerSystem.FireEvent("OnMaterialHit", 1);
                SkillEventTriggerSystem.FireEvent($"OnMaterialHit:{weaponMat.MaterialId}", 1);
            }
        }

        private static void ApplyOnHitSpellEffect(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            string effectKey,
            int magnitude,
            int duration)
        {
            try
            {
                EntityEffectBroker broker = GameManager.Instance?.EntityEffectBroker;
                EntityEffectManager targetMgr = target?.EntityBehaviour?.GetComponent<EntityEffectManager>();
                if (broker == null || targetMgr == null)
                    return;
                IEntityEffect template = broker.GetEffectTemplate(effectKey);
                if (template == null)
                    return;
                var settings = new EffectSettings
                {
                    MagnitudeBaseMin = Mathf.Max(1, magnitude),
                    MagnitudeBaseMax = Mathf.Max(1, magnitude),
                    MagnitudePlusMin = 0,
                    MagnitudePlusMax = 0,
                    MagnitudePerLevel = 1,
                    DurationBase = Mathf.Max(1, duration),
                    DurationPlus = 0,
                    DurationPerLevel = 1,
                    ChanceBase = 100,
                    ChancePlus = 0,
                    ChancePerLevel = 1
                };
                var bundleSettings = new EffectBundleSettings
                {
                    Version = EntityEffectBroker.CurrentSpellVersion,
                    BundleType = BundleTypes.Spell,
                    TargetType = TargetTypes.ByTouch,
                    ElementType = ElementTypes.Magic,
                    Effects = new EffectEntry[]
                    {
                        new EffectEntry(effectKey, settings)
                    }
                };
                var bundle = new EntityEffectBundle(bundleSettings, attacker?.EntityBehaviour);
                targetMgr.AssignBundle(bundle, AssignBundleFlags.None);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CustomSkillFramework] ApplyEffectOnHit '{effectKey}' failed: {ex.Message}");
            }
        }
    }
}
