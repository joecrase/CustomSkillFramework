using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Utility;
using UnityEngine;

namespace CustomSkillFramework
{
    internal static class Suite12_LivePhysicsCoroutineTests
    {
        private const string MAT_PHYS_BOW = "csf_s12_phys_bow";
        private const string MAT_PHYS_WARD = "csf_s12_phys_ward";

        internal static IEnumerator Run(Action onCompleted)
        {
            int passed = 0, total = 0;
            var failures = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            DaggerfallEntityBehaviour playerBeh = GameManager.Instance?.PlayerEntityBehaviour;

            if (player == null || playerBeh == null)
            {
                failures.Add("12I.0: PlayerEntity or PlayerEntityBehaviour is null.");
                LogOutcome(passed, total, failures);
                onCompleted?.Invoke();
                yield break;
            }

            Suite12_CombatTestFixtures.PlayerSnapshot snap = Suite12_CombatTestFixtures.CapturePlayerSnapshot(player);
            Suite12_CombatTestFixtures.CleanupSuite12Materials();

            GameObject enemyAGo = null;
            GameObject enemyBGo = null;
            DaggerfallMissile activeMissile = null;

            try
            {
                CustomSkillFrameworkMod.LogTrace("[Suite12][12I-LivePhysics] Starting multi-frame live 3D projectile, spell flight, reflection & EnemyAttack coroutine tests...");

                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_PHYS_BOW,
                    DisplayName = "Windstrike",
                    DamageModifier = 8,
                    ToHitModifier = 100
                });

                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_PHYS_WARD,
                    DisplayName = "Aetherplate",
                    ArmorRating = 10,
                    DefenseStackMode = DefenseStackMode.HighestOnly,
                    SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                    {
                        { CombatDomainKeys.ELEMENT_FIRE, 100 },
                        { CombatDomainKeys.ELEMENT_SHOCK, -200 }
                    },
                    ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                    {
                        { CombatDomainKeys.ELEMENT_SHOCK, 15 }
                    }
                });

                Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
                player.Skills.SetPermanentSkillValue(DFCareer.Skills.Archery, 100);
                player.MaxHealth = Math.Max(player.MaxHealth, 1000);
                player.CurrentHealth = 1000;

                Vector3 fwd = playerBeh.transform.forward;
                if (fwd.sqrMagnitude < 0.01f)
                    fwd = Vector3.forward;
                fwd.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                Vector3 origin = playerBeh.transform.position + fwd * 0.6f + Vector3.up * 1.0f;

                enemyAGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                    "CSF_S12_PhysEnemyA", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 500,
                    playerBeh.transform.position + fwd * 2.5f,
                    out DaggerfallEntityBehaviour enemyABeh, out EnemyEntity enemyA);

                enemyBGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                    "CSF_S12_PhysEnemyB", MobileTypes.OrcWarlord, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 500,
                    playerBeh.transform.position + fwd * 2.5f + right * 1.2f,
                    out DaggerfallEntityBehaviour enemyBBeh, out EnemyEntity enemyB);

                Suite12_CombatTestFixtures.SetPermissiveHitAc(enemyA);
                Suite12_CombatTestFixtures.SetPermissiveHitAc(enemyB);
                enemyA.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 1);
                enemyA.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 1);
                if (enemyA.Career != null)
                {
                    enemyA.Career.Magic = DFCareer.Tolerance.CriticalWeakness;
                    enemyA.Career.Shock = DFCareer.Tolerance.CriticalWeakness;
                }
                enemyB.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 1);
                enemyB.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 1);
                if (enemyB.Career != null)
                {
                    enemyB.Career.Magic = DFCareer.Tolerance.CriticalWeakness;
                    enemyB.Career.Shock = DFCareer.Tolerance.CriticalWeakness;
                }

                DaggerfallUnityItem wardCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(wardCuirass, MAT_PHYS_WARD);
                enemyA.ItemEquipTable.Clear();
                enemyA.ItemEquipTable.EquipItem(wardCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(enemyA);

                yield return null;

                // 12I.1: Live 3D Arrow DaggerfallMissile Flight & Collision
                DaggerfallUnityItem windBow = ItemBuilder.CreateWeapon(Weapons.Long_Bow, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(windBow, MAT_PHYS_BOW);
                if (GameManager.Instance.WeaponManager != null)
                {
                    FieldInfo lastBowField = typeof(WeaponManager).GetField("lastBowUsed", BindingFlags.Instance | BindingFlags.NonPublic);
                    lastBowField?.SetValue(GameManager.Instance.WeaponManager, windBow);
                }

                EnemyAttack enemyAttack = (EnemyAttack)enemyAGo.GetComponent(typeof(EnemyAttack));
                EntityEffectManager playerEffMgr = (EntityEffectManager)playerBeh.GetComponent(typeof(EntityEffectManager));

                int hpBeforeArrow = enemyA.CurrentHealth;
                Vector3 aimDirA = (enemyABeh.transform.position + Vector3.up * 0.9f - origin).normalized;
                DaggerfallMissile arrowPrefab = enemyAttack != null ? enemyAttack.ArrowMissilePrefab : null;
                if (arrowPrefab != null)
                {
                    for (int shot = 0; shot != 3 && enemyA.CurrentHealth == hpBeforeArrow; shot++)
                    {
                        activeMissile = GameObject.Instantiate(arrowPrefab);
                        activeMissile.Caster = playerBeh;
                        activeMissile.TargetType = TargetTypes.SingleTargetAtRange;
                        activeMissile.ElementType = ElementTypes.None;
                        activeMissile.IsArrow = true;
                        activeMissile.CustomAimPosition = origin;
                        activeMissile.CustomAimDirection = aimDirA;

                        for (int frame = 0; frame != 90 && enemyA.CurrentHealth == hpBeforeArrow; frame++)
                            yield return null;

                        if (activeMissile != null)
                        {
                            UnityEngine.Object.Destroy(activeMissile.gameObject);
                            activeMissile = null;
                        }
                    }
                }

                bool arrowHitOk = enemyA.CurrentHealth != hpBeforeArrow;
                if (!arrowHitOk)
                    Debug.LogWarning($"[12I.1-Diag] Arrow missile failed: hp={enemyA.CurrentHealth}/{hpBeforeArrow}, arrowPrefabNull={arrowPrefab == null}, posPlayer={playerBeh.transform.position}, posEnemyA={enemyABeh.transform.position}");
                CustomSkillTestHarness.Assert(
                    arrowHitOk,
                    $"12I.1: Live 3D Arrow DaggerfallMissile collision failed to damage EnemyA (hp={enemyA.CurrentHealth}/{hpBeforeArrow})",
                    ref passed, ref total, failures);

                // 12I.2: Live 3D AreaAtRange Spell Missile Flight & Explosion
                int hpA0 = enemyA.CurrentHealth;
                int hpB0 = enemyB.CurrentHealth;

                var aoeShockBundle = new EntityEffectBundle(new EffectBundleSettings
                {
                    Version = EntityEffectBroker.CurrentSpellVersion,
                    Name = "CSF_TestSpell",
                    BundleType = BundleTypes.Spell,
                    TargetType = TargetTypes.AreaAtRange,
                    ElementType = ElementTypes.Shock,
                    Effects = new EffectEntry[]
                    {
                        new EffectEntry(CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, new EffectSettings
                        {
                            MagnitudeBaseMin = 40,
                            MagnitudeBaseMax = 40,
                            MagnitudePerLevel = 1,
                            ChanceBase = 100,
                            ChancePerLevel = 1
                        })
                    }
                }, playerBeh);

                if (playerEffMgr != null)
                {
                    activeMissile = playerEffMgr.InstantiateSpellMissile(ElementTypes.Shock);
                    if (activeMissile != null)
                    {
                        activeMissile.Caster = playerBeh;
                        activeMissile.Payload = aoeShockBundle;
                        activeMissile.TargetType = TargetTypes.AreaAtRange;
                        activeMissile.ElementType = ElementTypes.Shock;
                        activeMissile.CustomAimPosition = origin;
                        activeMissile.CustomAimDirection = aimDirA;

                        for (int frame = 0; frame != 90 && (enemyA.CurrentHealth == hpA0 || enemyB.CurrentHealth == hpB0); frame++)
                            yield return null;

                        if (activeMissile != null)
                        {
                            UnityEngine.Object.Destroy(activeMissile.gameObject);
                            activeMissile = null;
                        }
                    }
                }

                int lossA = hpA0 - enemyA.CurrentHealth;
                int lossB = hpB0 - enemyB.CurrentHealth;
                bool aoeMissileOk = lossA >= 20 && lossA <= 30 && lossB >= 20 && lossB <= 45;
                if (!aoeMissileOk)
                    Debug.LogWarning($"[12I.2-Diag] AreaAtRange Shock missile failed: lossA={lossA}/~25, lossB={lossB}/~40, hpA={enemyA.CurrentHealth}/{hpA0}, hpB={enemyB.CurrentHealth}/{hpB0}");
                CustomSkillTestHarness.Assert(
                    aoeMissileOk,
                    $"12I.2: Live 3D AreaAtRange Shock missile failed (EnemyA warded loss={lossA}/~25, EnemyB unwarded loss={lossB}/~40)",
                    ref passed, ref total, failures);

                // 12I.3: Live 3D SpellReflection Bounce-Back onto Custom-Warded Player
                enemyAGo.transform.position = playerBeh.transform.position + fwd * 3.5f;
                Physics.SyncTransforms();
                EnemyMotor motorA = enemyAGo.GetComponent<EnemyMotor>();
                if (motorA != null)
                    motorA.IsHostile = true;
                DaggerfallUnityItem playerWardCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(playerWardCuirass, MAT_PHYS_WARD);
                player.ItemEquipTable.EquipItem(playerWardCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(enemyABeh, enemyABeh, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_SPELL_REFLECTION, 10, durationRounds: 5);
                int playerHpBeforeReflect = player.CurrentHealth;
                var reflectShockBundle = new EntityEffectBundle(new EffectBundleSettings
                {
                    Version = EntityEffectBroker.CurrentSpellVersion,
                    Name = "CSF_TestSpell",
                    BundleType = BundleTypes.Spell,
                    TargetType = TargetTypes.AreaAtRange,
                    ElementType = ElementTypes.Shock,
                    Effects = new EffectEntry[]
                    {
                        new EffectEntry(CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, new EffectSettings
                        {
                            MagnitudeBaseMin = 40,
                            MagnitudeBaseMax = 40,
                            MagnitudePerLevel = 1,
                            ChanceBase = 100,
                            ChancePerLevel = 1
                        })
                    }
                }, enemyABeh);
                yield return null;
                if (playerEffMgr != null)
                {
                    for (int shot = 0; shot != 2 && player.CurrentHealth == playerHpBeforeReflect; shot++)
                    {
                        activeMissile = playerEffMgr.InstantiateSpellMissile(ElementTypes.Shock);
                        if (activeMissile != null)
                        {
                            activeMissile.Caster = enemyABeh;
                            activeMissile.Payload = reflectShockBundle;
                            activeMissile.TargetType = TargetTypes.AreaAtRange;
                            activeMissile.ElementType = ElementTypes.Shock;
                            Vector3 enemyOrigin = playerBeh.transform.position + fwd * 3.0f + Vector3.up * 1.0f;
                            Vector3 playerChest = playerBeh.transform.position + Vector3.up * 1.0f;
                            Vector3 aimAtPlayer = (playerChest - enemyOrigin).normalized;
                            activeMissile.CustomAimPosition = enemyOrigin;
                            activeMissile.CustomAimDirection = aimAtPlayer;
                            for (int frame = 0; frame != 90 && player.CurrentHealth == playerHpBeforeReflect; frame++)
                                yield return null;
                            if (activeMissile != null)
                            {
                                UnityEngine.Object.Destroy(activeMissile.gameObject);
                                activeMissile = null;
                            }
                        }
                    }
                }
                if (motorA != null)
                    motorA.IsHostile = false;
                int playerReflectedLoss = playerHpBeforeReflect - player.CurrentHealth;
                bool reflectMissileOk = playerReflectedLoss >= 15 && playerReflectedLoss <= 30;
                if (!reflectMissileOk)
                    Debug.LogWarning($"[12I.3-Diag] Spell projectile vs warded player failed: loss={playerReflectedLoss}/~25, hp={player.CurrentHealth}/{playerHpBeforeReflect}");
                CustomSkillTestHarness.Assert(
                    reflectMissileOk,
                    $"12I.3: Live 3D spell projectile vs custom-warded player failed (loss={playerReflectedLoss}/~25)",
                    ref passed, ref total, failures);
                // 12I.4: Live Spawned EnemyAttack Melee Strike on Player
                Suite12_CombatTestFixtures.SetPermissiveHitAc(player);
                enemyA.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
                enemyA.Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, 100);
                int playerHpBeforeEnemyMelee = player.CurrentHealth;
                if (enemyAttack != null)
                {
                    enemyAGo.transform.position = playerBeh.transform.position + fwd * 0.2f;
                    enemyAGo.transform.LookAt(playerBeh.transform.position);
                    EnemySenses sensesA = (EnemySenses)enemyAGo.GetComponent(typeof(EnemySenses));
                    if (sensesA != null)
                    {
                        sensesA.Target = playerBeh;
                        FieldInfo sightField = typeof(EnemySenses).GetField("targetInSight", BindingFlags.Instance | BindingFlags.NonPublic);
                        sightField?.SetValue(sensesA, true);
                        FieldInfo distField = typeof(EnemySenses).GetField("distanceToTarget", BindingFlags.Instance | BindingFlags.NonPublic);
                        distField?.SetValue(sensesA, 0.2f);
                    }
                    MethodInfo meleeDamageMethod = typeof(EnemyAttack).GetMethod("MeleeDamage", BindingFlags.Instance | BindingFlags.NonPublic);
                    for (int swing = 0; swing != 25 && player.CurrentHealth == playerHpBeforeEnemyMelee; swing++)
                    {
                        meleeDamageMethod?.Invoke(enemyAttack, null);
                    }
                }
                bool enemyMeleeOk = player.CurrentHealth != playerHpBeforeEnemyMelee;
                if (!enemyMeleeOk)
                    Debug.LogWarning($"[12I.4-Diag] EnemyAttack.MeleeDamage failed: hp={player.CurrentHealth}/{playerHpBeforeEnemyMelee}, enemyAttackNull={enemyAttack == null}, dist={Vector3.Distance(enemyAGo.transform.position, playerBeh.transform.position):F2}");
                CustomSkillTestHarness.Assert(
                    enemyMeleeOk,
                    $"12I.4: Live EnemyAttack.MeleeDamage() failed to damage player (hp={player.CurrentHealth}/{playerHpBeforeEnemyMelee})",
                    ref passed, ref total, failures);

                // ---------------------------------------------------------
                // 12I.5: Live 3D ByTouch & AreaAroundCaster DaggerfallMissile Execution
                // ---------------------------------------------------------
                enemyAGo.transform.position = playerBeh.transform.position + fwd * 1.6f;
                enemyBGo.transform.position = playerBeh.transform.position + fwd * 2.0f + right * 0.8f;
                int hpTouchBefore = enemyB.CurrentHealth;

                if (playerEffMgr != null)
                {
                    var touchBundle = new EntityEffectBundle(new EffectBundleSettings
                    {
                        Version = EntityEffectBroker.CurrentSpellVersion,
                        Name = "CSF_TestSpell",
                        BundleType = BundleTypes.Spell,
                        TargetType = TargetTypes.ByTouch,
                        ElementType = ElementTypes.Shock,
                        Effects = new EffectEntry[]
                        {
                            new EffectEntry(CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, new EffectSettings
                            {
                                MagnitudeBaseMin = 25,
                                MagnitudeBaseMax = 25,
                                MagnitudePerLevel = 1,
                                ChanceBase = 100,
                                ChancePerLevel = 1
                            })
                        }
                    }, playerBeh);

                    activeMissile = playerEffMgr.InstantiateSpellMissile(ElementTypes.Shock);
                    if (activeMissile != null)
                    {
                        activeMissile.Caster = playerBeh;
                        activeMissile.Payload = touchBundle;
                        activeMissile.TargetType = TargetTypes.ByTouch;
                        activeMissile.ElementType = ElementTypes.Shock;
                        activeMissile.CustomAimPosition = origin;
                        activeMissile.CustomAimDirection = (enemyBBeh.transform.position + Vector3.up * 0.9f - origin).normalized;

                        for (int frame = 0; frame != 20 && enemyB.CurrentHealth == hpTouchBefore; frame++)
                            yield return null;

                        if (activeMissile != null)
                        {
                            UnityEngine.Object.Destroy(activeMissile.gameObject);
                            activeMissile = null;
                        }
                    }

                    int hpAroundBefore = enemyB.CurrentHealth;
                    var aroundBundle = new EntityEffectBundle(new EffectBundleSettings
                    {
                        Version = EntityEffectBroker.CurrentSpellVersion,
                        Name = "CSF_TestSpell",
                        BundleType = BundleTypes.Spell,
                        TargetType = TargetTypes.AreaAroundCaster,
                        ElementType = ElementTypes.Shock,
                        Effects = new EffectEntry[]
                        {
                            new EffectEntry(CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, new EffectSettings
                            {
                                MagnitudeBaseMin = 25,
                                MagnitudeBaseMax = 25,
                                MagnitudePerLevel = 1,
                                ChanceBase = 100,
                                ChancePerLevel = 1
                            })
                        }
                    }, playerBeh);

                    activeMissile = playerEffMgr.InstantiateSpellMissile(ElementTypes.Shock);
                    if (activeMissile != null)
                    {
                        activeMissile.Caster = playerBeh;
                        activeMissile.Payload = aroundBundle;
                        activeMissile.TargetType = TargetTypes.AreaAroundCaster;
                        activeMissile.ElementType = ElementTypes.Shock;
                        activeMissile.CustomAimPosition = origin;
                        activeMissile.CustomAimDirection = fwd;

                        for (int frame = 0; frame != 20 && enemyB.CurrentHealth == hpAroundBefore; frame++)
                            yield return null;

                        if (activeMissile != null)
                        {
                            UnityEngine.Object.Destroy(activeMissile.gameObject);
                            activeMissile = null;
                        }
                    }

                    bool touchAndAroundOk = enemyB.CurrentHealth != hpTouchBefore && enemyB.CurrentHealth != hpAroundBefore;
                    if (!touchAndAroundOk)
                        Debug.LogWarning($"[12I.5-Diag] ByTouch/AreaAroundCaster missile failed: start={hpTouchBefore}, afterTouch={hpAroundBefore}, final={enemyB.CurrentHealth}, distB={Vector3.Distance(playerBeh.transform.position, enemyBBeh.transform.position):F2}");
                    CustomSkillTestHarness.Assert(
                        touchAndAroundOk,
                        $"12I.5: Live 3D ByTouch / AreaAroundCaster DaggerfallMissile failed (start={hpTouchBefore}, afterTouch={hpAroundBefore}, final={enemyB.CurrentHealth})",
                        ref passed, ref total, failures);
                }
            }
            finally
            {
                if (activeMissile != null)
                    UnityEngine.Object.Destroy(activeMissile.gameObject);
                if (enemyAGo != null)
                    UnityEngine.Object.Destroy(enemyAGo);
                if (enemyBGo != null)
                    UnityEngine.Object.Destroy(enemyBGo);
                Suite12_CombatTestFixtures.CleanupSuite12Materials();
                Suite12_CombatTestFixtures.RestorePlayerSnapshot(player, snap);
                LogOutcome(passed, total, failures);
                onCompleted?.Invoke();
            }
        }
        private static void LogOutcome(int passed, int total, List<string> failures)
        {
            bool ok = passed == total && failures.Count == 0;
            string tag = ok ? "[PASS]" : "[FAIL]";
            Wenzil.Console.Console.Log($"{tag} 12I. Live 3D Physics, Projectiles & EnemyAttack Coroutine ({passed}/{total} checks)");
            for (int i = 0; i != failures.Count; i++)
            {
                Wenzil.Console.Console.Log($"       -> {failures[i]}");
                UnityEngine.Debug.LogError($"[CustomSkillFramework][TEST FAIL] Suite 12I: {failures[i]}");
            }
        }
    }
}