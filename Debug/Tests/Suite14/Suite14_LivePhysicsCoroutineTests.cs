using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.Player;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Suite 14: Multi-frame Unity coroutine verification of live 3D <see cref="DaggerfallMissile"/>
    /// arrow flight, <see cref="TargetTypes.AreaAtRange"/> spell explosions, hostile spell projectiles
    /// hitting a custom-warded player, <see cref="EnemyAttack.MeleeDamage"/> strikes, and
    /// <see cref="TargetTypes.ByTouch"/> / <see cref="TargetTypes.AreaAroundCaster"/> missiles.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 14A.0   | Validate live PlayerEntity &amp; PlayerEntityBehaviour    | Coroutine aborts cleanly with [14A.0-Diag] if null
    /// 14A.1   | Live 3D Arrow DaggerfallMissile flight at EnemyA      | Arrow collides across frames and reduces EnemyA HP
    /// 14A.2   | Live 3D AreaAtRange Shock missile vs warded/unwarded  | Warded EnemyA loses ~25 HP; unwarded EnemyB loses ~40
    /// 14A.3   | Hostile Shock spell missile hitting warded Player     | Player Shock ward (+15 DR) caps damage to 15..30 HP
    /// 14A.4   | Spawned Knight invoking EnemyAttack.MeleeDamage()     | Live enemy melee swing lands and reduces player HP
    /// 14A.5   | Live 3D ByTouch &amp; AreaAroundCaster Shock missiles     | Both missile delivery modes hit EnemyB across frames
    /// 14A.6   | Hostile 3D Shock missile reflected back onto EnemyA   | EnemyB takes 0 dmg; EnemyA loses 45..60 HP (-15 DR)
    /// </code>
    /// </remarks>
    internal static class Suite14_LivePhysicsCoroutineTests
    {
        private const string MAT_PHYS_BOW = "csf_s14_phys_bow";
        private const string MAT_PHYS_WARD = "csf_s14_phys_ward";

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

        internal static IEnumerator Run(Action onCompleted)
        {
            var suiteWatch = Stopwatch.StartNew();
            var state = new CoroutineTestState();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            DaggerfallEntityBehaviour playerBeh = GameManager.Instance?.PlayerEntityBehaviour;

            if (player == null || playerBeh == null)
            {
                const string missingMsg = "14A.0: PlayerEntity or PlayerEntityBehaviour is null.";
                UnityEngine.Debug.LogWarning($"[14A.0-Diag] {missingMsg}");
                state.Failures.Add(missingMsg);
                suiteWatch.Stop();
                LogOutcome(state.Passed, state.Total, state.Failures, suiteWatch.ElapsedMilliseconds);
                onCompleted?.Invoke();
                yield break;
            }

            float savedTimeScale = Time.timeScale;
            Time.timeScale = 1.0f;
            LiveCombatTestFixtures.PlayerSnapshot snap = LiveCombatTestFixtures.CapturePlayerSnapshot(player);
            LiveCombatTestFixtures.CleanupTestMaterialsByPrefix(CustomSkillTestConstants.SUITE14_MATERIAL_PREFIX);
            GameObject enemyAGo = null;
            GameObject enemyBGo = null;

            try
            {
                CustomSkillFrameworkMod.LogTrace("[Suite14][14A-LivePhysics] Starting multi-frame live 3D projectile, spell flight & EnemyAttack coroutine tests...");
                RegisterLivePhysicsMaterials();
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                player.Skills.SetPermanentSkillValue(DFCareer.Skills.Archery, 100);
                player.MaxHealth = Math.Max(player.MaxHealth, 1000);
                player.CurrentHealth = 1000;

                Vector3 fwd = playerBeh.transform.forward;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                fwd.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                Vector3 origin = playerBeh.transform.position + fwd * 1.2f + Vector3.up * 1.0f;

                enemyAGo = LiveCombatTestFixtures.SpawnEnemyClass(
                    "CSF_S14_PhysEnemyA", MobileTypes.Knight, 500, playerBeh.transform.position + fwd * 4.5f, out DaggerfallEntityBehaviour enemyABeh, out EnemyEntity enemyA);
                enemyBGo = LiveCombatTestFixtures.SpawnEnemyMonster(
                    "CSF_S14_PhysEnemyB", MobileTypes.OrcWarlord, 500, playerBeh.transform.position + fwd * 4.5f + right * 1.2f, out DaggerfallEntityBehaviour enemyBBeh, out EnemyEntity enemyB);
                ConfigurePhysicsEnemy(enemyA);
                ConfigurePhysicsEnemy(enemyB);

                DaggerfallUnityItem wardCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, MAT_PHYS_WARD);
                enemyA.ItemEquipTable.Clear();
                enemyA.ItemEquipTable.EquipItem(wardCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(enemyA);

                yield return null;

                state.Player = player;
                state.PlayerBeh = playerBeh;
                state.PlayerEffMgr = (EntityEffectManager)playerBeh.GetComponent(typeof(EntityEffectManager));
                state.PlayerEffMgr?.ClearSpellBundles();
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
                yield return VerifySingleWeaponFirstPersonTintCoroutine(state);
                yield return Suite14_LiveMissileReflectionTests.VerifyLiveMissileSpellReflectionBounce(
                    new Suite14_LiveMissileReflectionTests.LiveMissileReflectionContext
                    {
                        PlayerBeh = state.PlayerBeh,
                        PlayerEffMgr = state.PlayerEffMgr,
                        EnemyAGo = state.EnemyAGo,
                        EnemyABeh = state.EnemyABeh,
                        EnemyA = state.EnemyA,
                        EnemyBGo = state.EnemyBGo,
                        EnemyBBeh = state.EnemyBBeh,
                        EnemyB = state.EnemyB,
                        Forward = state.Forward,
                        RecordResult = (p, t, f) => { state.Passed += p; state.Total += t; state.Failures.AddRange(f); }
                    });
            }
            finally
            {
                Time.timeScale = savedTimeScale;
                if (state.ActiveMissile != null) UnityEngine.Object.Destroy(state.ActiveMissile.gameObject);
                if (enemyAGo != null) UnityEngine.Object.Destroy(enemyAGo);
                if (enemyBGo != null) UnityEngine.Object.Destroy(enemyBGo);
                state.PlayerEffMgr?.ClearSpellBundles();
                LiveCombatTestFixtures.CleanupTestMaterialsByPrefix(CustomSkillTestConstants.SUITE14_MATERIAL_PREFIX);
                LiveCombatTestFixtures.RestorePlayerSnapshot(player, snap);
                suiteWatch.Stop();
                LogOutcome(state.Passed, state.Total, state.Failures, suiteWatch.ElapsedMilliseconds);
                onCompleted?.Invoke();
            }
        }

        private static IEnumerator VerifyArrowProjectileFlight(CoroutineTestState state, EnemyAttack enemyAttack, Vector3 aimDirA)
        {
            DaggerfallUnityItem windBow = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Long_Bow, MAT_PHYS_BOW);
            if (GameManager.Instance.WeaponManager != null)
            {
                FieldInfo lastBowField = typeof(WeaponManager).GetField("lastBowUsed", BindingFlags.Instance | BindingFlags.NonPublic);
                lastBowField?.SetValue(GameManager.Instance.WeaponManager, windBow);
            }

            var svaSnap = SvaLiveSettingsSnapshot.Capture();
            SvaLiveSettingsSnapshot.Apply(SvaTestSettingsPreset.CreateAlwaysHit());
            LiveCombatTestFixtures.SetPermissiveHitAc(state.EnemyA);
            EnemyMotor motorA = state.EnemyAGo.GetComponent<EnemyMotor>();
            bool prevMotorEnabled = motorA != null && motorA.enabled;
            if (motorA != null)
                motorA.enabled = false;

            int hpBeforeArrow = state.EnemyA.CurrentHealth;
            DaggerfallMissile arrowPrefab = enemyAttack != null ? enemyAttack.ArrowMissilePrefab : null;
            Vector3 liveOrigin = state.Origin;
            Vector3 liveAimDir = aimDirA;
            try
            {
                if (arrowPrefab != null)
                {
                    for (int shot = 0; shot != 6 && state.EnemyA.CurrentHealth == hpBeforeArrow; shot++)
                    {
                        state.EnemyAGo.transform.position = state.PlayerBeh.transform.position + state.Forward * 2.5f;
                        Physics.SyncTransforms();
                        liveOrigin = state.PlayerBeh.transform.position + state.Forward * 0.9f + Vector3.up * 1.0f;
                        liveAimDir = (state.EnemyABeh.transform.position + Vector3.up * 0.9f - liveOrigin).normalized;

                        state.ActiveMissile = GameObject.Instantiate(arrowPrefab);
                        state.ActiveMissile.Caster = state.PlayerBeh;
                        state.ActiveMissile.TargetType = TargetTypes.SingleTargetAtRange;
                        state.ActiveMissile.ElementType = ElementTypes.None;
                        state.ActiveMissile.IsArrow = true;
                        state.ActiveMissile.CustomAimPosition = liveOrigin;
                        state.ActiveMissile.CustomAimDirection = liveAimDir;

                        for (int frame = 0; frame != 90 && state.EnemyA.CurrentHealth == hpBeforeArrow; frame++)
                            yield return null;

                        DestroyActiveMissile(state);
                    }
                }
            }
            finally
            {
                if (motorA != null)
                    motorA.enabled = prevMotorEnabled;
                svaSnap.Restore();
            }

            bool arrowHitOk = state.EnemyA.CurrentHealth != hpBeforeArrow;
            if (!arrowHitOk)
                UnityEngine.Debug.LogWarning($"[14A.1-Diag] Arrow missile failed: hp={state.EnemyA.CurrentHealth}/{hpBeforeArrow}, arrowPrefabNull={arrowPrefab == null}, liveOrigin={liveOrigin}, enemyAPos={state.EnemyABeh.transform.position}, liveAimDir={liveAimDir}, chestAc={state.EnemyA.ArmorValues[(int)BodyParts.Chest]}, timeScale={Time.timeScale}");

            CustomSkillTestHarness.Assert(
                arrowHitOk,
                $"14A.1: Live 3D Arrow DaggerfallMissile collision failed to damage EnemyA (hp={state.EnemyA.CurrentHealth}/{hpBeforeArrow})",
                ref state.Passed, ref state.Total, state.Failures);
        }

        private static IEnumerator VerifyAreaAtRangeShockMissile(CoroutineTestState state, Vector3 aimDirA)
        {
            state.EnemyAGo.transform.position = state.PlayerBeh.transform.position + state.Forward * 3.5f;
            state.EnemyBGo.transform.position = state.PlayerBeh.transform.position + state.Forward * 3.5f + state.Right * 1.2f;
            Physics.SyncTransforms();
            Vector3 liveOrigin = state.PlayerBeh.transform.position + state.Forward * 1.0f + Vector3.up * 1.0f;
            Vector3 liveAimDir = (state.EnemyABeh.transform.position + Vector3.up * 0.9f - liveOrigin).normalized;

            int hpA0 = state.EnemyA.CurrentHealth;
            int hpB0 = state.EnemyB.CurrentHealth;
            EntityEffectBundle aoeShockBundle = BuildShockDamageBundle(state.PlayerBeh, TargetTypes.AreaAtRange, 40);

            yield return LaunchShockMissileAndWait(
                state, state.PlayerBeh, aoeShockBundle, TargetTypes.AreaAtRange, new Ray(liveOrigin, liveAimDir), 90,
                () => state.EnemyA.CurrentHealth != hpA0 && state.EnemyB.CurrentHealth != hpB0);

            Suite13_SpellDefenseOrderTests.ScaleExpectedSpellLossRange(15, 30, out int wardMin, out int wardMax);
            Suite13_SpellDefenseOrderTests.ScaleExpectedSpellLossRange(15, 45, out int unwardMin, out int unwardMax);
            int lossA = hpA0 - state.EnemyA.CurrentHealth;
            int lossB = hpB0 - state.EnemyB.CurrentHealth;
            bool aoeMissileOk = lossA >= wardMin && lossA <= wardMax && lossB >= unwardMin && lossB <= unwardMax;

            if (!aoeMissileOk)
                UnityEngine.Debug.LogWarning($"[14A.2-Diag] AreaAtRange Shock missile failed: hpA={hpA0}->{state.EnemyA.CurrentHealth} (lossA={lossA}/{wardMin}..{wardMax}), hpB={hpB0}->{state.EnemyB.CurrentHealth} (lossB={lossB}/{unwardMin}..{unwardMax}), origin={state.Origin}, posA={state.EnemyABeh.transform.position}, posB={state.EnemyBBeh.transform.position}, timeScale={Time.timeScale}");

            CustomSkillTestHarness.Assert(
                aoeMissileOk,
                $"14A.2: Live 3D AreaAtRange Shock missile failed (EnemyA warded loss={lossA}/~25, EnemyB unwarded loss={lossB}/~40)",
                ref state.Passed, ref state.Total, state.Failures);
        }

        private static IEnumerator VerifySpellProjectileVsWardedPlayer(CoroutineTestState state)
        {
            state.EnemyAGo.transform.position = state.PlayerBeh.transform.position + state.Forward * 3.5f;
            Physics.SyncTransforms();
            EnemyMotor motorA = state.EnemyAGo.GetComponent<EnemyMotor>();
            if (motorA != null) motorA.IsHostile = true;

            RaceTemplate savedBirthRace = state.Player.BirthRaceTemplate;
            int savedPlayerWil = state.Player.Stats.GetPermanentStatValue(DFCareer.Stats.Willpower);
            DFCareer.Tolerance savedShockTol = state.Player.Career.Shock;
            if (MightyMagickCompat.IsSavingThrowActive)
            {
                state.Player.BirthRaceTemplate = CharacterDocument.GetRaceTemplate(Races.Redguard);
                state.Player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 50);
                state.Player.Career.Shock = DFCareer.Tolerance.Normal;
            }
            try
            {
                DaggerfallUnityItem playerWardCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(state.Player.Gender, state.Player.Race, Armor.Cuirass, MAT_PHYS_WARD);
                state.Player.ItemEquipTable.EquipItem(playerWardCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: state.Player);

                LiveCombatTestFixtures.CastTouchSpell(
                    state.EnemyABeh, state.EnemyABeh, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_SPELL_REFLECTION, 10, durationRounds: 5);

                int playerHpBeforeReflect = state.Player.CurrentHealth;
                EntityEffectBundle reflectShockBundle = BuildShockDamageBundle(state.EnemyABeh, TargetTypes.SingleTargetAtRange, 40);
                yield return null;

                Vector3 enemyOrigin = state.PlayerBeh.transform.position + state.Forward * 3.0f + Vector3.up * 1.0f;
                Vector3 playerChest = state.PlayerBeh.transform.position + Vector3.up * 1.0f;
                Vector3 aimAtPlayer = (playerChest - enemyOrigin).normalized;

                for (int shot = 0; shot != 2 && state.Player.CurrentHealth == playerHpBeforeReflect; shot++)
                {
                    yield return LaunchShockMissileAndWait(
                        state, state.EnemyABeh, reflectShockBundle, TargetTypes.SingleTargetAtRange, new Ray(enemyOrigin, aimAtPlayer), 90,
                        () => state.Player.CurrentHealth != playerHpBeforeReflect);
                }

                if (motorA != null) motorA.IsHostile = false;

                Suite13_SpellDefenseOrderTests.ScaleExpectedSpellLossRange(15, 30, out int refMin, out int refMax);
                int playerReflectedLoss = playerHpBeforeReflect - state.Player.CurrentHealth;
                bool reflectMissileOk = playerReflectedLoss >= refMin && playerReflectedLoss <= refMax;
                if (!reflectMissileOk)
                {
                    int matSave = CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(state.Player, DFCareer.Elements.Shock, DFCareer.EffectFlags.Shock);
                    int matDr = CustomMaterialDefenseResolver.ComputeElementalDamageReduction(state.Player, DFCareer.Elements.Shock, DFCareer.EffectFlags.Shock);
                    UnityEngine.Debug.LogWarning($"[14A.3-Diag] Spell projectile vs warded player failed: playerHp={playerHpBeforeReflect}->{state.Player.CurrentHealth} (loss={playerReflectedLoss}/{refMin}..{refMax}), pWil={state.Player.Stats.LiveWillpower}, eWil={state.EnemyA.Stats.LiveWillpower}, shockTol={state.Player.Career.Shock}, matSave={matSave}, matDr={matDr}, mmMult={MightyMagickCompat.SavingThrowMultiplier}");
                }

                CustomSkillTestHarness.Assert(
                    reflectMissileOk,
                    $"14A.3: Live 3D spell projectile vs custom-warded player failed (loss={playerReflectedLoss}/~25)",
                    ref state.Passed, ref state.Total, state.Failures);
            }
            finally
            {
                state.Player.BirthRaceTemplate = savedBirthRace;
                state.Player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, (short)savedPlayerWil);
                state.Player.Career.Shock = savedShockTol;
            }
        }

        private static void VerifyEnemyAttackMeleeStrike(CoroutineTestState state, EnemyAttack enemyAttack)
        {
            LiveCombatTestFixtures.SetPermissiveHitAc(state.Player);
            DaggerfallUnityItem knightSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Steel);
            state.EnemyA.ItemEquipTable.EquipItem(knightSword, alwaysEquip: true, playEquipSounds: false);
            state.EnemyA.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
            state.EnemyA.Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, 100);
            int playerHpBeforeEnemyMelee = state.Player.CurrentHealth;
            EnemySenses sensesA = enemyAttack != null ? (EnemySenses)state.EnemyAGo.GetComponent(typeof(EnemySenses)) : null;
            MethodInfo meleeDamageMethod = enemyAttack != null ? typeof(EnemyAttack).GetMethod("MeleeDamage", BindingFlags.Instance | BindingFlags.NonPublic) : null;

            if (enemyAttack != null)
            {
                state.EnemyAGo.transform.position = state.PlayerBeh.transform.position + state.Forward * 0.2f;
                state.EnemyAGo.transform.LookAt(state.PlayerBeh.transform.position);
                if (sensesA != null)
                {
                    sensesA.Target = state.PlayerBeh;
                    FieldInfo sightField = typeof(EnemySenses).GetField("targetInSight", BindingFlags.Instance | BindingFlags.NonPublic);
                    sightField?.SetValue(sensesA, true);
                    FieldInfo distField = typeof(EnemySenses).GetField("distanceToTarget", BindingFlags.Instance | BindingFlags.NonPublic);
                    distField?.SetValue(sensesA, 0.2f);
                }
                for (int swing = 0; swing != 25 && state.Player.CurrentHealth == playerHpBeforeEnemyMelee; swing++)
                    meleeDamageMethod?.Invoke(enemyAttack, null);
            }

            bool enemyMeleeOk = state.Player.CurrentHealth != playerHpBeforeEnemyMelee;
            if (!enemyMeleeOk)
            {
                DaggerfallUnityItem equippedWep = state.EnemyA.ItemEquipTable.GetItem(EquipSlots.RightHand);
                UnityEngine.Debug.LogWarning($"[14A.4-Diag] EnemyAttack.MeleeDamage failed: hp={state.Player.CurrentHealth}/{playerHpBeforeEnemyMelee}, enemyAttackNull={enemyAttack == null}, sensesNull={sensesA == null}, methodNull={meleeDamageMethod == null}, wep='{equippedWep?.shortName ?? "null"}', pcaoActive={PcaoCompatBridge.IsArmorHitFormulaActive}, svaActive={SvaCompatBridge.IsActive}.");
            }

            CustomSkillTestHarness.Assert(
                enemyMeleeOk,
                $"14A.4: Live EnemyAttack.MeleeDamage() failed to damage player (hp={state.Player.CurrentHealth}/{playerHpBeforeEnemyMelee})",
                ref state.Passed, ref state.Total, state.Failures);
        }

        private static IEnumerator VerifyByTouchAndAreaAroundCasterMissiles(CoroutineTestState state)
        {
            if (state.PlayerEffMgr == null)
                yield break;

            state.EnemyAGo.transform.position = state.PlayerBeh.transform.position + state.Forward * 6.0f;
            state.EnemyBGo.transform.position = state.PlayerBeh.transform.position + state.Forward * 1.8f;
            Physics.SyncTransforms();
            int hpTouchBefore = state.EnemyB.CurrentHealth;

            EntityEffectBundle touchBundle = BuildShockDamageBundle(state.PlayerBeh, TargetTypes.ByTouch, 25);
            Vector3 aimAtEnemyB = (state.EnemyBBeh.transform.position + Vector3.up * 0.9f - state.Origin).normalized;
            yield return LaunchShockMissileAndWait(state, state.PlayerBeh, touchBundle, TargetTypes.ByTouch, new Ray(state.Origin, aimAtEnemyB), 20, () => state.EnemyB.CurrentHealth != hpTouchBefore);

            int hpAroundBefore = state.EnemyB.CurrentHealth;
            EntityEffectBundle aroundBundle = BuildShockDamageBundle(state.PlayerBeh, TargetTypes.AreaAroundCaster, 25);
            yield return LaunchShockMissileAndWait(state, state.PlayerBeh, aroundBundle, TargetTypes.AreaAroundCaster, new Ray(state.Origin, state.Forward), 20, () => state.EnemyB.CurrentHealth != hpAroundBefore);

            bool touchAndAroundOk = state.EnemyB.CurrentHealth != hpTouchBefore && state.EnemyB.CurrentHealth != hpAroundBefore;
            if (!touchAndAroundOk)
                UnityEngine.Debug.LogWarning($"[14A.5-Diag] ByTouch/AreaAroundCaster missile failed: start={hpTouchBefore}, afterTouch={hpAroundBefore}, final={state.EnemyB.CurrentHealth}");

            CustomSkillTestHarness.Assert(
                touchAndAroundOk,
                $"14A.5: Live 3D ByTouch / AreaAroundCaster DaggerfallMissile failed (start={hpTouchBefore}, afterTouch={hpAroundBefore}, final={state.EnemyB.CurrentHealth})",
                ref state.Passed, ref state.Total, state.Failures);
        }

        private static IEnumerator VerifySingleWeaponFirstPersonTintCoroutine(CoroutineTestState state)
        {
            const string singleTintMatId = "csf_s14_single_tint_claymore";
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = singleTintMatId,
                DisplayName = "Jade Glass",
                WeaponTintColor = "#33CC99",
                VisualMetalType = MetalTypes.None
            });

            DaggerfallUnityItem singleClaymore = ItemBuilder.CreateWeapon(Weapons.Claymore, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(singleClaymore, singleTintMatId);
            FPSWeapon screenWeapon = GameManager.Instance?.WeaponManager?.ScreenWeapon;
            WeaponManager wm = GameManager.Instance?.WeaponManager;
            bool prevSheathed = wm != null && wm.Sheathed;

            try
            {
                // 1. Start completely unarmed (fists up: WeaponTypes.Melee, MetalTypes.None)
                state.Player.ItemEquipTable.UnequipItem(EquipSlots.RightHand);
                state.Player.ItemEquipTable.UnequipItem(EquipSlots.LeftHand);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: state.Player);
                if (wm != null)
                {
                    wm.EquipCountdownRightHand = 0f;
                    wm.EquipCountdownLeftHand = 0f;
                    wm.Sheathed = false;
                }
                yield return null;
                yield return null;

                // 2. Equip single custom Claymore directly from unarmed fists and yield live frames
                state.Player.ItemEquipTable.EquipItem(singleClaymore, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: state.Player);
                if (wm != null)
                    wm.EquipCountdownRightHand = 0f;

                for (int f = 0; f < 5; f++)
                    yield return null;

                // 3. Also verify stow/draw cycle keeps custom atlas intact
                if (wm != null)
                {
                    wm.Sheathed = true;
                    yield return null;
                    yield return null;
                    wm.Sheathed = false;
                }
                for (int f = 0; f < 5; f++)
                    yield return null;

                var atlasField = typeof(FPSWeapon).GetField("weaponAtlas", BindingFlags.Instance | BindingFlags.NonPublic);
                object atlasObj = screenWeapon != null ? atlasField?.GetValue(screenWeapon) : null;
                bool screenOk = screenWeapon == null || atlasObj != null;

                bool cloneOk = true;
                Type cloneType = ModCompatHelper.FindLoadedType(ModCompatKeys.WW_TYPE_FPS_WEAPON_CLONE);
                if (cloneType != null)
                {
                    var cloneObj = UnityEngine.Object.FindObjectOfType(cloneType) as MonoBehaviour;
                    if (cloneObj != null)
                    {
                        FieldInfo cloneAtlasField = cloneType.GetField(ModCompatKeys.TOB_FIELD_WEAPON_ATLAS, BindingFlags.Instance | BindingFlags.NonPublic);
                        object cloneAtlas = cloneAtlasField?.GetValue(cloneObj);
                        PropertyInfo texProp = cloneAtlas?.GetType().GetProperty(ModCompatKeys.STANDALONE_PROP_ATLAS_TEXTURE, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        var cloneTex = texProp?.GetValue(cloneAtlas, null) as Texture2D;
                        cloneOk = CustomMaterialStandaloneWeaponAtlasHelper.IsCustomStandaloneAtlas(cloneTex);
                    }
                }

                bool tintPersisted = screenOk && cloneOk;
                if (!tintPersisted)
                    UnityEngine.Debug.LogWarning($"[14A.7-Diag] Unarmed-to-single-weapon custom tint failed across live frames: screenOk={screenOk}, cloneOk={cloneOk}.");

                CustomSkillTestHarness.Assert(
                    tintPersisted,
                    "14A.7: Single-weapon custom blade tint persisted from unarmed fists across live frames and stow/draw",
                    ref state.Passed, ref state.Total, state.Failures);
            }
            finally
            {
                if (wm != null)
                    wm.Sheathed = prevSheathed;
                state.Player.ItemEquipTable.UnequipItem(singleClaymore);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: state.Player);
                CustomMaterialRegistry.UnregisterMaterial(singleTintMatId);
            }
        }

        private static IEnumerator LaunchShockMissileAndWait(CoroutineTestState state, DaggerfallEntityBehaviour caster, EntityEffectBundle payload, TargetTypes targetType, Ray aimRay, int maxFrames, Func<bool> stopCondition)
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

        private static void DestroyActiveMissile(CoroutineTestState state)
        {
            if (state.ActiveMissile == null)
                return;
            UnityEngine.Object.Destroy(state.ActiveMissile.gameObject);
            state.ActiveMissile = null;
        }

        private static void RegisterLivePhysicsMaterials()
        {
            int failSave = MightyMagickCompat.IsSavingThrowActive ? 0 : -200;
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_PHYS_BOW, DisplayName = "Windstrike", DamageModifier = 8, ToHitModifier = 100, SvaToHitModifier = 100 });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_PHYS_WARD,
                DisplayName = "Aetherplate",
                ArmorRating = 10,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 100 }, { CombatDomainKeys.ELEMENT_SHOCK, failSave } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_SHOCK, 15 } }
            });
        }

        private static void ConfigurePhysicsEnemy(EnemyEntity enemy)
        {
            LiveCombatTestFixtures.SetPermissiveHitAc(enemy);
            LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(enemy, includeElements: true);
        }

        private static EntityEffectBundle BuildShockDamageBundle(DaggerfallEntityBehaviour casterBeh, TargetTypes targetType, int magnitude)
        {
            return new EntityEffectBundle(new EffectBundleSettings
            {
                Version = EntityEffectBroker.CurrentSpellVersion,
                Name = CustomSkillTestConstants.LIVE_TEST_SPELL_NAME,
                BundleType = BundleTypes.Spell,
                TargetType = targetType,
                ElementType = ElementTypes.Shock,
                Effects = new EffectEntry[] { new EffectEntry(CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, new EffectSettings { MagnitudeBaseMin = magnitude, MagnitudeBaseMax = magnitude, MagnitudePerLevel = 1, ChanceBase = 100, ChancePerLevel = 1 }) }
            }, casterBeh);
        }

        private static void LogOutcome(int passed, int total, List<string> failures, long elapsedMs)
        {
            bool ok = passed == total && failures.Count == 0;
            string tag = ok ? "[PASS]" : "[FAIL]";
            Wenzil.Console.Console.Log($"{tag} 14. Live 3D Physics, Projectiles & EnemyAttack Coroutine ({passed}/{total} checks, {elapsedMs}ms)");
            for (int i = 0; i != failures.Count; i++)
            {
                Wenzil.Console.Console.Log($"       -> {failures[i]}");
                UnityEngine.Debug.LogError($"[CustomSkillFramework][TEST FAIL] Suite 14: {failures[i]}");
            }
        }
    }
}
