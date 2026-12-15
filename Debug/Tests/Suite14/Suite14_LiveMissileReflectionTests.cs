using System;
using System.Collections;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 14A.6: Multi-frame live 3D <see cref="DaggerfallMissile"/> verification of
    /// <c>SpellReflection</c> bouncing a hostile <see cref="TargetTypes.SingleTargetAtRange"/>
    /// Shock missile from <c>EnemyB</c> back onto its caster (<c>EnemyA</c>) and evaluating
    /// <c>EnemyA</c>'s equipped custom material Shock vulnerability.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 14A.6   | EnemyA fires 3D Shock missile at SpellReflection EnemyB| EnemyB takes 0 dmg; EnemyA loses 45..60 HP (-15 DR)
    /// </code>
    /// </remarks>
    internal static class Suite14_LiveMissileReflectionTests
    {
        private const string MAT_PHYS_SHOCK_VULN = "csf_s14_phys_shock_vuln";

        internal static IEnumerator VerifyLiveMissileSpellReflectionBounce(
            DaggerfallEntityBehaviour playerBeh,
            EntityEffectManager playerEffMgr,
            GameObject enemyAGo, DaggerfallEntityBehaviour enemyABeh, EnemyEntity enemyA,
            GameObject enemyBGo, DaggerfallEntityBehaviour enemyBBeh, EnemyEntity enemyB,
            Vector3 forward,
            Action<int, int, List<string>> recordResult)
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_PHYS_SHOCK_VULN,
                DisplayName = "VoltBane",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_SHOCK, -200 },
                    { CombatDomainKeys.ELEMENT_MAGIC, -200 }
                },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_SHOCK, -15 }
                }
            });

            DaggerfallMissile missile = null;
            try
            {
                enemyAGo.transform.position = playerBeh.transform.position + forward * 5.0f;
                enemyBGo.transform.position = playerBeh.transform.position + forward * 2.0f;
                Physics.SyncTransforms();

                DaggerfallUnityItem vulnCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, MAT_PHYS_SHOCK_VULN);
                enemyA.ItemEquipTable.Clear();
                enemyA.ItemEquipTable.EquipItem(vulnCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(enemyA);

                enemyB.ItemEquipTable.Clear();
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(enemyB);

                enemyA.MaxHealth = 500;
                enemyA.CurrentHealth = 500;
                enemyB.MaxHealth = 500;
                enemyB.CurrentHealth = 500;

                Suite13_SpellDefenseOrderTests.GrantDefenseBuff(enemyBBeh, CombatDomainKeys.SPELL_EFFECT_SPELL_REFLECTION, 100, durationRounds: 5);
                yield return null;

                var settings = new EffectSettings { MagnitudeBaseMin = 40, MagnitudeBaseMax = 40, MagnitudePerLevel = 1, ChanceBase = 100, ChancePerLevel = 1 };
                var bundleSettings = new EffectBundleSettings
                {
                    Version = EntityEffectBroker.CurrentSpellVersion,
                    Name = CustomSkillTestConstants.LIVE_TEST_SPELL_NAME,
                    BundleType = BundleTypes.Spell,
                    TargetType = TargetTypes.SingleTargetAtRange,
                    ElementType = ElementTypes.Shock,
                    Effects = new EffectEntry[] { new EffectEntry(CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, settings) }
                };

                Vector3 launchOrigin = enemyABeh.transform.position + Vector3.up * 0.9f;
                Vector3 targetChest = enemyBBeh.transform.position + Vector3.up * 0.9f;
                Vector3 aimDir = (targetChest - launchOrigin).normalized;

                if (playerEffMgr != null)
                {
                    for (int shot = 0; shot != 3 && enemyA.CurrentHealth == 500; shot++)
                    {
                        var payload = new EntityEffectBundle(bundleSettings, enemyABeh);
                        missile = playerEffMgr.InstantiateSpellMissile(ElementTypes.Shock);
                        if (missile == null)
                            break;

                        missile.Caster = enemyABeh;
                        missile.Payload = payload;
                        missile.TargetType = TargetTypes.SingleTargetAtRange;
                        missile.ElementType = ElementTypes.Shock;
                        missile.CustomAimPosition = launchOrigin;
                        missile.CustomAimDirection = aimDir;

                        for (int frame = 0; frame != 90 && enemyA.CurrentHealth == 500; frame++)
                            yield return null;

                        UnityEngine.Object.Destroy(missile.gameObject);
                        missile = null;
                    }
                }

                int lossA = 500 - enemyA.CurrentHealth;
                int lossB = 500 - enemyB.CurrentHealth;
                bool ok = lossB == 0 && lossA >= 45 && lossA <= 60;
                if (!ok)
                    UnityEngine.Debug.LogWarning($"[14A.6-Diag] Live 3D SpellReflection bounce failed: enemyAHp={enemyA.CurrentHealth}/500 (lossA={lossA}/45..60), enemyBHp={enemyB.CurrentHealth}/500 (lossB={lossB}/0)");

                int p = 0, t = 0;
                var f = new List<string>();
                CustomSkillTestHarness.Assert(ok, $"14A.6: Live 3D SingleTargetAtRange SpellReflection bounce failed (lossA={lossA}/45..60, lossB={lossB}/0)", ref p, ref t, f);
                recordResult?.Invoke(p, t, f);
            }
            finally
            {
                if (missile != null) UnityEngine.Object.Destroy(missile.gameObject);
                enemyA.ItemEquipTable.Clear();
                enemyB.ItemEquipTable.Clear();
            }
        }
    }
}
