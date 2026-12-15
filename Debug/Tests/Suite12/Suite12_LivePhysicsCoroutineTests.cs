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
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 12N: Multi-frame Unity coroutine verification of live 3D <see cref="DaggerfallMissile"/>
    /// arrow flight, <see cref="TargetTypes.AreaAtRange"/> spell explosions, hostile spell projectiles
    /// hitting a custom-warded player, <see cref="EnemyAttack.MeleeDamage"/> strikes, and
    /// <see cref="TargetTypes.ByTouch"/> / <see cref="TargetTypes.AreaAroundCaster"/> missiles.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 12N.0   | Validate live PlayerEntity &amp; PlayerEntityBehaviour    | Coroutine aborts cleanly with [12N.0-Diag] if null
    /// 12N.1   | Live 3D Arrow DaggerfallMissile flight at EnemyA      | Arrow collides across frames and reduces EnemyA HP
    /// 12N.2   | Live 3D AreaAtRange Shock missile vs warded/unwarded  | Warded EnemyA loses ~25 HP; unwarded EnemyB loses ~40
    /// 12N.3   | Hostile Shock spell missile hitting warded Player     | Player Shock ward (+15 DR) caps damage to 15..30 HP
    /// 12N.4   | Spawned Knight invoking EnemyAttack.MeleeDamage()     | Live enemy melee swing lands and reduces player HP
    /// 12N.5   | Live 3D ByTouch &amp; AreaAroundCaster Shock missiles     | Both missile delivery modes hit EnemyB across frames
    /// </code>
    /// </remarks>
    internal static class Suite12_LivePhysicsCoroutineTests
    {
        private const string MAT_PHYS_BOW = "csf_s12_phys_bow";
        private const string MAT_PHYS_WARD = "csf_s12_phys_ward";

        /// <summary>
        /// Mutable state carrier passed across <see cref="IEnumerator"/> coroutine steps
        /// (since C# iterator methods cannot take <c>ref</c> parameters).
        /// </summary>
        private sealed class CoroutineTestState
        {
            public int Passed;
            public int Total;
            public readonly List<string> Failures = new List<string>();
            public DaggerfallMissile ActiveMissile;
            public PlayerEntity Player;
            public DaggerfallEntityBehaviour PlayerBeh;
            public EntityEffectManager PlayerEffMgr;
            public GameObject EnemyAGo;
            public DaggerfallEntityBehaviour EnemyABeh;
            public EnemyEntity EnemyA;
            public GameObject EnemyBGo;
            public DaggerfallEntityBehaviour EnemyBBeh;
            public EnemyEntity EnemyB;
            public Vector3 Origin;
            public Vector3 Forward;
            public Vector3 Right;
        }

        /// <summary>
        /// Executes all Section 12N multi-frame live 3D physics and projectile coroutine tests,
        /// restoring player state and destroying spawned entities in <c>finally</c>.
        /// </summary>
        /// <param name="onCompleted">Optional callback invoked once cleanup and console logging finish.</param>
        internal static IEnumerator Run(Action onCompleted)
        {
            var state = new CoroutineTestState();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            DaggerfallEntityBehaviour playerBeh = GameManager.Instance?.PlayerEntityBehaviour;

            if (player == null || playerBeh == null)
            {
                const string missingMsg = "12N.0: PlayerEntity or PlayerEntityBehaviour is null.";
                Debug.LogWarning($"[12N.0-Diag] {missingMsg}");
                state.Failures.Add(missingMsg);
                LogOutcome(state.Passed, state.Total, state.Failures);
                onCompleted?.Invoke();
                yield break;
            }

            Suite12_CombatTestFixtures.PlayerSnapshot snap = Suite12_CombatTestFixtures.CapturePlayerSnapshot(player);
            Suite12_CombatTestFixtures.CleanupSuite12Materials();

            GameObject enemyAGo = null;
            GameObject enemyBGo = null;

            try
            {
                CustomSkillFrameworkMod.LogTrace("[Suite12][12N-LivePhysics] Starting multi-frame live 3D projectile, spell flight, reflection & EnemyAttack coroutine tests...");

                RegisterLivePhysicsMaterials();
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

                ConfigurePhysicsEnemy(enemyA);
                ConfigurePhysicsEnemy(enemyB);

                DaggerfallUnityItem wardCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(wardCuirass, MAT_PHYS_WARD);
                enemyA.ItemEquipTable.Clear();
                enemyA.ItemEquipTable.EquipItem(wardCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(enemyA);

                yield return null;

                state.Player = player;
                state.PlayerBeh = playerBeh;
                state.PlayerEffMgr = (EntityEffectManager)playerBeh.GetComponent(typeof(EntityEffectManager));
                state.EnemyAGo = enemyAGo;
                state.EnemyABeh = enemyABeh;
                state.EnemyA = enemyA;
                state.EnemyBGo = enemyBGo;
                state.EnemyBBeh = enemyBBeh;
                state.EnemyB = enemyB;
                state.Origin = origin;
                state.Forward = fwd;
                state.Right = right;

                EnemyAttack enemyAttack = (EnemyAttack)enemyAGo.GetComponent(typeof(EnemyAttack));
                Vector3 aimDirA = (enemyABeh.transform.position + Vector3.up * 0.9f - origin).normalized;

                yield return VerifyArrowProjectileFlight(state, enemyAttack, aimDirA);
                yield return VerifyAreaAtRangeShockMissile(state, aimDirA);
                yield return VerifySpellProjectileVsWardedPlayer(state);
                VerifyEnemyAttackMeleeStrike(state, enemyAttack);
                yield return VerifyByTouchAndAreaAroundCasterMissiles(state);
            }
            finally
            {
                if (state.ActiveMissile != null)
                    UnityEngine.Object.Destroy(state.ActiveMissile.gameObject);
                if (enemyAGo != null)
                    UnityEngine.Object.Destroy(enemyAGo);
                if (enemyBGo != null)
                    UnityEngine.Object.Destroy(enemyBGo);
                Suite12_CombatTestFixtures.CleanupSuite12Materials();
                Suite12_CombatTestFixtures.RestorePlayerSnapshot(player, snap);
                LogOutcome(state.Passed, state.Total, state.Failures);
                onCompleted?.Invoke();
            }
        }

        /// <summary>
        /// Test 12N.1: Instantiates a live 3D arrow <see cref="DaggerfallMissile"/> aimed at
        /// <paramref name="enemyA"/> and yields across frames until collision damage registers.
        /// </summary>
        private static IEnumerator VerifyArrowProjectileFlight(CoroutineTestState state, EnemyAttack enemyAttack, Vector3 aimDirA)
        {
            DaggerfallUnityItem windBow = ItemBuilder.CreateWeapon(Weapons.Long_Bow, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(windBow, MAT_PHYS_BOW);
            if (GameManager.Instance.WeaponManager != null)
            {
                FieldInfo lastBowField = typeof(WeaponManager).GetField("lastBowUsed", BindingFlags.Instance | BindingFlags.NonPublic);
                lastBowField?.SetValue(GameManager.Instance.WeaponManager, windBow);
            }

            int hpBeforeArrow = state.EnemyA.CurrentHealth;
            DaggerfallMissile arrowPrefab = enemyAttack != null ? enemyAttack.ArrowMissilePrefab : null;
            if (arrowPrefab != null)
            {
                for (int shot = 0; shot != 3 && state.EnemyA.CurrentHealth == hpBeforeArrow; shot++)
                {
                    state.ActiveMissile = GameObject.Instantiate(arrowPrefab);
                    state.ActiveMissile.Caster = state.PlayerBeh;
                    state.ActiveMissile.TargetType = TargetTypes.SingleTargetAtRange;
                    state.ActiveMissile.ElementType = ElementTypes.None;
                    state.ActiveMissile.IsArrow = true;
                    state.ActiveMissile.CustomAimPosition = state.Origin;
                    state.ActiveMissile.CustomAimDirection = aimDirA;

                    for (int frame = 0; frame != 90 && state.EnemyA.CurrentHealth == hpBeforeArrow; frame++)
                        yield return null;

                    DestroyActiveMissile(state);
                }
            }

            bool arrowHitOk = state.EnemyA.CurrentHealth != hpBeforeArrow;
            if (!arrowHitOk)
                Debug.LogWarning($"[12N.1-Diag] Arrow missile failed: hp={state.EnemyA.CurrentHealth}/{hpBeforeArrow}, arrowPrefabNull={arrowPrefab == null}, posPlayer={state.PlayerBeh.transform.position}, posEnemyA={state.EnemyABeh.transform.position}");

            CustomSkillTestHarness.Assert(
                arrowHitOk,
                $"12N.1: Live 3D Arrow DaggerfallMissile collision failed to damage EnemyA (hp={state.EnemyA.CurrentHealth}/{hpBeforeArrow})",
                ref state.Passed, ref state.Total, state.Failures);
        }

        /// <summary>
        /// Test 12N.2: Fires a live 3D <see cref="TargetTypes.AreaAtRange"/> Shock missile at
        /// warded <c>EnemyA</c> and unwarded <c>EnemyB</c>, verifying explosion splash damage
        /// scales per each target's custom Shock DR.
        /// </summary>
        private static IEnumerator VerifyAreaAtRangeShockMissile(CoroutineTestState state, Vector3 aimDirA)
        {
            int hpA0 = state.EnemyA.CurrentHealth;
            int hpB0 = state.EnemyB.CurrentHealth;
            EntityEffectBundle aoeShockBundle = BuildShockDamageBundle(state.PlayerBeh, TargetTypes.AreaAtRange, 40);

            yield return LaunchShockMissileAndWait(
                state, state.PlayerBeh, aoeShockBundle, TargetTypes.AreaAtRange, new Ray(state.Origin, aimDirA), 90,
                () => state.EnemyA.CurrentHealth != hpA0 && state.EnemyB.CurrentHealth != hpB0);

            int lossA = hpA0 - state.EnemyA.CurrentHealth;
            int lossB = hpB0 - state.EnemyB.CurrentHealth;
            bool aoeMissileOk = lossA >= 15 && lossA <= 30 && lossB >= 20 && lossB <= 45 && lossA < lossB;
            if (!aoeMissileOk)
                Debug.LogWarning($"[12N.2-Diag] AreaAtRange Shock missile failed: lossA={lossA}/15..30, lossB={lossB}/20..45, hpA={state.EnemyA.CurrentHealth}/{hpA0}, hpB={state.EnemyB.CurrentHealth}/{hpB0}");

            CustomSkillTestHarness.Assert(
                aoeMissileOk,
                $"12N.2: Live 3D AreaAtRange Shock missile failed (EnemyA warded loss={lossA}/~25, EnemyB unwarded loss={lossB}/~40)",
                ref state.Passed, ref state.Total, state.Failures);
        }

        /// <summary>
        /// Test 12N.3: Fires a hostile 40-magnitude Shock spell missile from <c>EnemyA</c>
        /// onto the player wearing <c>Aetherplate</c> (+15 Shock DR) and verifies net HP loss is 15..30.
        /// </summary>
        private static IEnumerator VerifySpellProjectileVsWardedPlayer(CoroutineTestState state)
        {
            state.EnemyAGo.transform.position = state.PlayerBeh.transform.position + state.Forward * 3.5f;
            Physics.SyncTransforms();
            EnemyMotor motorA = state.EnemyAGo.GetComponent<EnemyMotor>();
            if (motorA != null)
                motorA.IsHostile = true;

            DaggerfallUnityItem playerWardCuirass = ItemBuilder.CreateArmor(state.Player.Gender, state.Player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(playerWardCuirass, MAT_PHYS_WARD);
            state.Player.ItemEquipTable.EquipItem(playerWardCuirass, alwaysEquip: true, playEquipSounds: false);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: state.Player);

            Suite12_CombatTestFixtures.CastLiveSpellByTargetType(state.EnemyABeh, state.EnemyABeh, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_SPELL_REFLECTION, 10, durationRounds: 5);
            int playerHpBeforeReflect = state.Player.CurrentHealth;
            EntityEffectBundle reflectShockBundle = BuildShockDamageBundle(state.EnemyABeh, TargetTypes.AreaAtRange, 40);
            yield return null;

            Vector3 enemyOrigin = state.PlayerBeh.transform.position + state.Forward * 3.0f + Vector3.up * 1.0f;
            Vector3 playerChest = state.PlayerBeh.transform.position + Vector3.up * 1.0f;
            Vector3 aimAtPlayer = (playerChest - enemyOrigin).normalized;

            for (int shot = 0; shot != 2 && state.Player.CurrentHealth == playerHpBeforeReflect; shot++)
            {
                yield return LaunchShockMissileAndWait(
                    state, state.EnemyABeh, reflectShockBundle, TargetTypes.AreaAtRange, new Ray(enemyOrigin, aimAtPlayer), 90,
                    () => state.Player.CurrentHealth != playerHpBeforeReflect);
            }

            if (motorA != null)
                motorA.IsHostile = false;

            int playerReflectedLoss = playerHpBeforeReflect - state.Player.CurrentHealth;
            bool reflectMissileOk = playerReflectedLoss >= 15 && playerReflectedLoss <= 30;
            if (!reflectMissileOk)
                Debug.LogWarning($"[12N.3-Diag] Spell projectile vs warded player failed: loss={playerReflectedLoss}/~25, hp={state.Player.CurrentHealth}/{playerHpBeforeReflect}");

            CustomSkillTestHarness.Assert(
                reflectMissileOk,
                $"12N.3: Live 3D spell projectile vs custom-warded player failed (loss={playerReflectedLoss}/~25)",
                ref state.Passed, ref state.Total, state.Failures);
        }

        /// <summary>
        /// Test 12N.4: Positions <paramref name="enemyAGo"/> in melee range and invokes DFU's
        /// <see cref="EnemyAttack"/> <c>MeleeDamage</c> method directly against the live player.
        /// </summary>
        private static void VerifyEnemyAttackMeleeStrike(CoroutineTestState state, EnemyAttack enemyAttack)
        {
            Suite12_CombatTestFixtures.SetPermissiveHitAc(state.Player);
            state.EnemyA.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
            state.EnemyA.Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, 100);
            int playerHpBeforeEnemyMelee = state.Player.CurrentHealth;

            if (enemyAttack != null)
            {
                state.EnemyAGo.transform.position = state.PlayerBeh.transform.position + state.Forward * 0.2f;
                state.EnemyAGo.transform.LookAt(state.PlayerBeh.transform.position);
                EnemySenses sensesA = (EnemySenses)state.EnemyAGo.GetComponent(typeof(EnemySenses));
                if (sensesA != null)
                {
                    sensesA.Target = state.PlayerBeh;
                    FieldInfo sightField = typeof(EnemySenses).GetField("targetInSight", BindingFlags.Instance | BindingFlags.NonPublic);
                    sightField?.SetValue(sensesA, true);
                    FieldInfo distField = typeof(EnemySenses).GetField("distanceToTarget", BindingFlags.Instance | BindingFlags.NonPublic);
                    distField?.SetValue(sensesA, 0.2f);
                }
                MethodInfo meleeDamageMethod = typeof(EnemyAttack).GetMethod("MeleeDamage", BindingFlags.Instance | BindingFlags.NonPublic);
                for (int swing = 0; swing != 25 && state.Player.CurrentHealth == playerHpBeforeEnemyMelee; swing++)
                    meleeDamageMethod?.Invoke(enemyAttack, null);
            }

            bool enemyMeleeOk = state.Player.CurrentHealth != playerHpBeforeEnemyMelee;
            if (!enemyMeleeOk)
                Debug.LogWarning($"[12N.4-Diag] EnemyAttack.MeleeDamage failed: hp={state.Player.CurrentHealth}/{playerHpBeforeEnemyMelee}, enemyAttackNull={enemyAttack == null}, dist={Vector3.Distance(state.EnemyAGo.transform.position, state.PlayerBeh.transform.position):F2}");

            CustomSkillTestHarness.Assert(
                enemyMeleeOk,
                $"12N.4: Live EnemyAttack.MeleeDamage() failed to damage player (hp={state.Player.CurrentHealth}/{playerHpBeforeEnemyMelee})",
                ref state.Passed, ref state.Total, state.Failures);
        }

        /// <summary>
        /// Test 12N.5: Executes live 3D <see cref="TargetTypes.ByTouch"/> and
        /// <see cref="TargetTypes.AreaAroundCaster"/> Shock <see cref="DaggerfallMissile"/> deliveries
        /// against <c>EnemyB</c> across frames.
        /// </summary>
        private static IEnumerator VerifyByTouchAndAreaAroundCasterMissiles(CoroutineTestState state)
        {
            if (state.PlayerEffMgr == null)
                yield break;

            state.EnemyAGo.transform.position = state.PlayerBeh.transform.position + state.Forward * 1.6f;
            state.EnemyBGo.transform.position = state.PlayerBeh.transform.position + state.Forward * 2.0f + state.Right * 0.8f;
            int hpTouchBefore = state.EnemyB.CurrentHealth;

            EntityEffectBundle touchBundle = BuildShockDamageBundle(state.PlayerBeh, TargetTypes.ByTouch, 25);
            Vector3 aimAtEnemyB = (state.EnemyBBeh.transform.position + Vector3.up * 0.9f - state.Origin).normalized;
            yield return LaunchShockMissileAndWait(
                state, state.PlayerBeh, touchBundle, TargetTypes.ByTouch, new Ray(state.Origin, aimAtEnemyB), 20,
                () => state.EnemyB.CurrentHealth != hpTouchBefore);

            int hpAroundBefore = state.EnemyB.CurrentHealth;
            EntityEffectBundle aroundBundle = BuildShockDamageBundle(state.PlayerBeh, TargetTypes.AreaAroundCaster, 25);
            yield return LaunchShockMissileAndWait(
                state, state.PlayerBeh, aroundBundle, TargetTypes.AreaAroundCaster, new Ray(state.Origin, state.Forward), 20,
                () => state.EnemyB.CurrentHealth != hpAroundBefore);

            bool touchAndAroundOk = state.EnemyB.CurrentHealth != hpTouchBefore && state.EnemyB.CurrentHealth != hpAroundBefore;
            if (!touchAndAroundOk)
                Debug.LogWarning($"[12N.5-Diag] ByTouch/AreaAroundCaster missile failed: start={hpTouchBefore}, afterTouch={hpAroundBefore}, final={state.EnemyB.CurrentHealth}, distB={Vector3.Distance(state.PlayerBeh.transform.position, state.EnemyBBeh.transform.position):F2}");

            CustomSkillTestHarness.Assert(
                touchAndAroundOk,
                $"12N.5: Live 3D ByTouch / AreaAroundCaster DaggerfallMissile failed (start={hpTouchBefore}, afterTouch={hpAroundBefore}, final={state.EnemyB.CurrentHealth})",
                ref state.Passed, ref state.Total, state.Failures);
        }

        /// <summary>
        /// Instantiates a single Shock <see cref="DaggerfallMissile"/>, yields up to
        /// <paramref name="maxFrames"/> until <paramref name="stopCondition"/> becomes true,
        /// and destroys the projectile instance afterwards.
        /// </summary>
        private static IEnumerator LaunchShockMissileAndWait(
            CoroutineTestState state,
            DaggerfallEntityBehaviour caster,
            EntityEffectBundle payload,
            TargetTypes targetType,
            Ray aimRay,
            int maxFrames,
            Func<bool> stopCondition)
        {
            if (state.PlayerEffMgr == null)
                yield break;

            state.ActiveMissile = state.PlayerEffMgr.InstantiateSpellMissile(ElementTypes.Shock);
            if (state.ActiveMissile == null)
                yield break;

            state.ActiveMissile.Caster = caster;
            state.ActiveMissile.Payload = payload;
            state.ActiveMissile.TargetType = targetType;
            state.ActiveMissile.ElementType = ElementTypes.Shock;
            state.ActiveMissile.CustomAimPosition = aimRay.origin;
            state.ActiveMissile.CustomAimDirection = aimRay.direction;

            for (int frame = 0; frame != maxFrames && !stopCondition(); frame++)
                yield return null;

            DestroyActiveMissile(state);
        }

        /// <summary>
        /// Destroys <see cref="CoroutineTestState.ActiveMissile"/> if still alive and clears the reference.
        /// </summary>
        private static void DestroyActiveMissile(CoroutineTestState state)
        {
            if (state.ActiveMissile == null)
                return;
            UnityEngine.Object.Destroy(state.ActiveMissile.gameObject);
            state.ActiveMissile = null;
        }
        /// <summary>
        /// Registers the temporary <c>Windstrike</c> bow and <c>Aetherplate</c> shock-ward materials
        /// exercised across Section 12N.
        /// </summary>
        private static void RegisterLivePhysicsMaterials()
        {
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
        }
        /// <summary>
        /// Configures <paramref name="enemy"/> with permissive hit AC and low saving-throw stats so
        /// spell missiles register deterministic damage.
        /// </summary>
        private static void ConfigurePhysicsEnemy(EnemyEntity enemy)
        {
            Suite12_CombatTestFixtures.SetPermissiveHitAc(enemy);
            enemy.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 1);
            enemy.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 1);
            if (enemy.Career != null)
            {
                enemy.Career.Magic = DFCareer.Tolerance.CriticalWeakness;
                enemy.Career.Shock = DFCareer.Tolerance.CriticalWeakness;
            }
        }
        /// <summary>
        /// Builds a deterministic single-effect Shock <see cref="EntityEffectBundle"/> for live
        /// <see cref="DaggerfallMissile"/> flight tests.
        /// </summary>
        private static EntityEffectBundle BuildShockDamageBundle(DaggerfallEntityBehaviour casterBeh, TargetTypes targetType, int magnitude)
        {
            return new EntityEffectBundle(new EffectBundleSettings
            {
                Version = EntityEffectBroker.CurrentSpellVersion,
                Name = CustomSkillTestConstants.SUITE12_TEST_SPELL_NAME,
                BundleType = BundleTypes.Spell,
                TargetType = targetType,
                ElementType = ElementTypes.Shock,
                Effects = new EffectEntry[]
            {
new EffectEntry(CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, new EffectSettings
{
MagnitudeBaseMin = magnitude,
MagnitudeBaseMax = magnitude,
MagnitudePerLevel = 1,
ChanceBase = 100,
ChancePerLevel = 1
})
            }
            }, casterBeh);
        }
        /// <summary>
        /// Logs the final Section 12N pass/fail summary to both the DFU console and Unity error log.
        /// </summary>
        private static void LogOutcome(int passed, int total, List<string> failures)
        {
            bool ok = passed == total && failures.Count == 0;
            string tag = ok ? "[PASS]" : "[FAIL]";
            Wenzil.Console.Console.Log($"{tag} 12N. Live 3D Physics, Projectiles & EnemyAttack Coroutine ({passed}/{total} checks)");
            for (int i = 0; i != failures.Count; i++)
            {
                Wenzil.Console.Console.Log($"       -> {failures[i]}");
                UnityEngine.Debug.LogError($"[CustomSkillFramework][TEST FAIL] Suite 12N: {failures[i]}");
            }
        }
    }
}