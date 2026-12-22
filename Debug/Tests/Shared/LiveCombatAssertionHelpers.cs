using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Shared combatant preset, spell-measurement, peak-swing, hit-rate, and enemy configuration
    /// helpers consolidated from live combat and magic test suites (<c>Suites 12–14</c>).
    /// </summary>
    internal static class LiveCombatAssertionHelpers
    {
        /// <summary>
        /// Sets <c>Willpower = 1</c>, <c>Luck = 1</c>, and <see cref="DFCareer.Tolerance.CriticalWeakness"/>
        /// on <paramref name="target"/> so saving-throw rolls evaluate material bonuses deterministically.
        /// </summary>
        private const int MM_BASELINE_WILLPOWER = 50;

        internal static void ConfigureMagicWeaknessTarget(DaggerfallEntity target, bool includeElements = false)
        {
            if (target == null)
                return;
            bool mmActive = MightyMagickCompat.IsSavingThrowActive;
            target.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, mmActive ? MM_BASELINE_WILLPOWER : 1);
            target.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 1);
            if (target.Career == null)
                return;
            DFCareer.Tolerance tol = mmActive ? DFCareer.Tolerance.Normal : DFCareer.Tolerance.CriticalWeakness;
            target.Career.Magic = tol;
            if (includeElements)
            {
                target.Career.Fire = tol;
                target.Career.Frost = tol;
                target.Career.Shock = tol;
                target.Career.Poison = tol;
            }
        }

        /// <summary>
        /// Sets all 8 permanent attributes on  to <paramref name="value"/>.
        /// </summary>
        internal static void SetUniformPermanentStats(DaggerfallEntity entity, int value)
        {
            for (int s = 0; s != SkillDefinitionKeys.ALL_STATS.Length; s++)
                entity.Stats.SetPermanentStatValue(SkillDefinitionKeys.ALL_STATS[s], value);
        }

        /// <summary>
        /// Clears active spell bundles, attribute drains, status flags, and vitals on
        ///  between on-hit effect checks.
        /// </summary>
        internal static void ResetCombatantForOnHit(DaggerfallEntity entity, EntityEffectManager effMgr, int hp = 2000)
        {
            if (effMgr != null && effMgr.EffectCount > 0)
            {
                effMgr.CureAllPoisons();
                effMgr.CureAllDiseases();
                effMgr.CureAllAttributes();
                effMgr.ClearSpellBundles();
            }
            entity.IsParalyzed = false;
            entity.IsSilenced = false;
            entity.MagicalConcealmentFlags = MagicalConcealmentFlags.None;
            if (entity is EnemyEntity enemy)
                enemy.SoulTrapActive = false;
            entity.Stats.SetPermanentStatValue(DFCareer.Stats.Strength, 50);
            if (entity.Stats.GetPermanentStatValue(DFCareer.Stats.Endurance) < 50)
                entity.Stats.SetPermanentStatValue(DFCareer.Stats.Endurance, 50);
            entity.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, MightyMagickCompat.IsSavingThrowActive ? MM_BASELINE_WILLPOWER : 1);
            entity.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 1);
            entity.MaxHealth = Math.Max(entity.MaxHealth, hp);
            entity.CurrentHealth = hp;
            entity.CurrentFatigue = 300;
            entity.CurrentMagicka = 300;
            LiveCombatTestFixtures.SetPermissiveHitAc(entity);
        }

        /// <summary>
        /// Sets <paramref name="target"/> to 3,000 HP, casts a touch <c>Damage-Health</c> spell,
        /// clears active bundles, and returns the exact HP lost.
        /// </summary>
        internal static int CastTouchDamageAndMeasure(
            DaggerfallEntityBehaviour casterBeh,
            DaggerfallEntityBehaviour targetBeh,
            DaggerfallEntity target,
            ElementTypes elem,
            int magnitude)
        {
            target.MaxHealth = Math.Max(target.MaxHealth, 3000);
            target.CurrentHealth = 3000;
            LiveCombatTestFixtures.CastTouchSpell(
                casterBeh, targetBeh, elem, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, magnitude);
            EntityEffectManager effMgr = targetBeh.GetComponent<EntityEffectManager>();
            effMgr?.ClearSpellBundles();
            return 3000 - target.CurrentHealth;
        }

        /// <summary>
        /// Advances world time slightly and invokes <c>DoConstantEffects</c>, magic rounds, and
        /// <c>UpdateEntityMods</c> on <paramref name="effMgr"/> so attached effects evaluate immediately.
        /// </summary>
        internal static void FlushEffectManager(EntityEffectManager effMgr, int rounds = 3, int secondsPerRound = 5)
        {
            uint beforeTime = DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.ToClassicDaggerfallTime();
            try
            {
                effMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS, SendMessageOptions.DontRequireReceiver);
                for (int round = 0; round < rounds; round++)
                {
                    DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.RaiseTime(secondsPerRound);
                    effMgr.SendMessage(DfuReflectionKeys.MSG_ON_NEW_MAGIC_ROUND, SendMessageOptions.DontRequireReceiver);
                }
                effMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
            }
            finally
            {
                DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.FromClassicDaggerfallTime(beforeTime);
            }
        }

        /// <summary>
        /// Executes <paramref name="swings"/> live swings against <paramref name="defender"/>
        /// (resetting HP and permissive AC before each swing) and returns the highest single-hit damage.
        /// </summary>
        internal static int MeasurePeakLiveSwing(
            DaggerfallEntity attacker,
            DaggerfallEntityBehaviour defenderBeh,
            EnemyEntity defender,
            DaggerfallUnityItem weapon,
            int swings)
        {
            int peak = 0;
            for (int i = 0; i != swings; i++)
            {
                defender.MaxHealth = 2000;
                defender.CurrentHealth = 2000;
                LiveCombatTestFixtures.SetPermissiveHitAc(defender);
                int dmg = LiveCombatTestFixtures.ExecuteLiveSwing(attacker, defenderBeh, weapon);
                if (dmg > peak)
                    peak = dmg;
            }
            return peak;
        }

        /// <summary>
        /// Evaluates <paramref name="swings"/> simulated physical swings and returns the total hit count.
        /// </summary>
        internal static int CountSimulatedHits(
            DaggerfallEntity attacker,
            DaggerfallEntity defender,
            DaggerfallUnityItem weapon,
            int swings = 60,
            int weaponAnimTime = 100)
        {
            int hits = 0;
            for (int swing = 0; swing != swings; swing++)
            {
                if (FormulaHelper.CalculateAttackDamage(attacker, defender, false, weaponAnimTime, weapon) != 0)
                    hits++;
            }
            return hits;
        }

        /// <summary>
        /// Registers a temporary test skill with flat-amount triggers via <see cref="ModMessageNames.REGISTER_SKILL"/>.
        /// </summary>
        internal static void RegisterTestSkillWithTriggers(
            string skillId,
            string displayName,
            string governingStat,
            params (string eventKey, int flatAmount)[] triggers)
        {
            CustomSkillRegistry.Unregister(skillId);
            var triggerList = new List<Dictionary<string, object>>(triggers.Length);
            for (int i = 0; i != triggers.Length; i++)
            {
                triggerList.Add(new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.EVENT_KEY, triggers[i].eventKey },
                    { SkillDefinitionKeys.FLAT_AMOUNT, triggers[i].flatAmount }
                });
            }

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, skillId },
                { SkillDefinitionKeys.DISPLAY_NAME, displayName },
                { SkillDefinitionKeys.GOVERNING_STAT, governingStat },
                { SkillDefinitionKeys.TRIGGERS, triggerList }
            }, out bool _);
        }

        /// <summary>
        /// Creates a weapon of <paramref name="weaponType"/> and stamps <paramref name="materialId"/> onto it.
        /// </summary>
        internal static DaggerfallUnityItem CreateCustomWeapon(Weapons weaponType, string materialId)
        {
            DaggerfallUnityItem item = ItemBuilder.CreateWeapon(weaponType, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(item, materialId);
            return item;
        }

        /// <summary>
        /// Creates an armor piece of <paramref name="armorType"/> and stamps <paramref name="materialId"/> onto it.
        /// </summary>
        internal static DaggerfallUnityItem CreateCustomArmor(Genders gender, Races race, Armor armorType, string materialId)
        {
            DaggerfallUnityItem item = ItemBuilder.CreateArmor(gender, race, armorType, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(item, materialId);
            return item;
        }
    }
}
