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

        /// <summary>
        /// Parameter object grouping arena entities, orientation, and result callback for
        /// <see cref="VerifyLiveMissileSpellReflectionBounce"/>.
        /// </summary>
        internal struct LiveMissileReflectionContext
        {
            public DaggerfallEntityBehaviour PlayerBeh;
            public EntityEffectManager PlayerEffMgr;
            public GameObject EnemyAGo;
            public DaggerfallEntityBehaviour EnemyABeh;
            public EnemyEntity EnemyA;
            public GameObject EnemyBGo;
            public DaggerfallEntityBehaviour EnemyBBeh;
            public EnemyEntity EnemyB;
            public Vector3 Forward;
            public Action<int, int, List<string>> RecordResult;
        }

        /// <summary>
        /// Coroutine test (<c>14A.6</c>) launching a live 3D Shock missile from <c>EnemyA</c> at
        /// <c>SpellReflection</c>-buffed <c>EnemyB</c> and asserting the bounced missile damages <c>EnemyA</c>.
        /// </summary>
        /// <param name="context">Arena participants, forward vector, and test result callback.</param>
        /// <returns>Coroutine enumerator stepping through missile flight frames.</returns>
        internal static IEnumerator VerifyLiveMissileSpellReflectionBounce(LiveMissileReflectionContext context)
        {
            int failSave = MightyMagickCompat.IsSavingThrowActive ? 0 : -200;
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_PHYS_SHOCK_VULN,
                DisplayName = "VoltBane",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_SHOCK, failSave },
                    { CombatDomainKeys.ELEMENT_MAGIC, failSave }
                },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_SHOCK, -15 }
                }
            });

            DaggerfallMissile missile = null;
            try
            {
                context.EnemyAGo.transform.position = context.PlayerBeh.transform.position + context.Forward * 5.0f;
                context.EnemyBGo.transform.position = context.PlayerBeh.transform.position + context.Forward * 2.0f;
                Physics.SyncTransforms();

                DaggerfallUnityItem vulnCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, MAT_PHYS_SHOCK_VULN);
                context.EnemyA.ItemEquipTable.Clear();
                context.EnemyA.ItemEquipTable.EquipItem(vulnCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(context.EnemyA);

                context.EnemyB.ItemEquipTable.Clear();
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(context.EnemyB);

                context.EnemyA.MaxHealth = 500;
                context.EnemyA.CurrentHealth = 500;
                context.EnemyB.MaxHealth = 500;
                context.EnemyB.CurrentHealth = 500;

                Suite13_SpellDefenseOrderTests.GrantDefenseBuff(context.EnemyBBeh, CombatDomainKeys.SPELL_EFFECT_SPELL_REFLECTION, 100, durationRounds: 5);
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

                Vector3 launchOrigin = context.EnemyABeh.transform.position + Vector3.up * 0.9f;
                Vector3 targetChest = context.EnemyBBeh.transform.position + Vector3.up * 0.9f;
                Vector3 aimDir = (targetChest - launchOrigin).normalized;

                if (context.PlayerEffMgr != null)
                {
                    for (int shot = 0; shot != 3 && context.EnemyA.CurrentHealth == 500; shot++)
                    {
                        var payload = new EntityEffectBundle(bundleSettings, context.EnemyABeh);
                        missile = context.PlayerEffMgr.InstantiateSpellMissile(ElementTypes.Shock);
                        if (missile == null)
                            break;

                        missile.Caster = context.EnemyABeh;
                        missile.Payload = payload;
                        missile.TargetType = TargetTypes.SingleTargetAtRange;
                        missile.ElementType = ElementTypes.Shock;
                        missile.CustomAimPosition = launchOrigin;
                        missile.CustomAimDirection = aimDir;

                        for (int frame = 0; frame != 90 && context.EnemyA.CurrentHealth == 500; frame++)
                            yield return null;

                        if (missile != null)
                            UnityEngine.Object.Destroy(missile.gameObject);
                        missile = null;
                    }
                }

                Suite13_SpellDefenseOrderTests.ScaleExpectedSpellLossRange(45, 60, out int bounceMin, out int bounceMax);
                int lossA = 500 - context.EnemyA.CurrentHealth;
                int lossB = 500 - context.EnemyB.CurrentHealth;
                bool ok = lossB == 0 && lossA >= bounceMin && lossA <= bounceMax;
                if (!ok)
                    UnityEngine.Debug.LogWarning($"[14A.6-Diag] Live 3D SpellReflection bounce failed: enemyAHp={context.EnemyA.CurrentHealth}/500 (lossA={lossA}/{bounceMin}..{bounceMax}), enemyBHp={context.EnemyB.CurrentHealth}/500 (lossB={lossB}/0), timeScale={Time.timeScale}");

                int p = 0, t = 0;
                var f = new List<string>();
                CustomSkillTestHarness.Assert(ok, $"14A.6: Live 3D SingleTargetAtRange SpellReflection bounce failed (lossA={lossA}/45..60, lossB={lossB}/0)", ref p, ref t, f);
                context.RecordResult?.Invoke(p, t, f);
            }
            finally
            {
                if (missile != null) UnityEngine.Object.Destroy(missile.gameObject);
                context.EnemyA.ItemEquipTable.Clear();
                context.EnemyB.ItemEquipTable.Clear();
            }
        }
    }
}
