using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;

namespace CustomSkillFramework
{
    /// <summary>
    /// Runs Section 9O of Suite 09, verifying compatibility with <c>Daggerfall Enemy Expansion</c>
    /// (<c>DEX</c> / <c>DaggerfallBestiaryProject</c>) across all 35 custom monster IDs (<c>256..290</c>)
    /// and 15 custom enemy class IDs (<c>384..398</c>).
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                        | Expected Behavior
    /// --------+---------------------------------------------------------+--------------------------------------------------------
    /// 9O.1    | DEX detection &amp; inactive fallback invariance            | Honors overrides &amp; returns false cleanly when absent
    /// 9O.2    | Full 50-entry DEX catalog (256..290 &amp; 384..398) matrix  | Resolves EnemyGroup, PacifyGroup &amp; DisplayName cleanly
    /// 9O.3    | Live MaterialAttackPipeline slayer &amp; ward evaluation    | Group &amp; individual DEX name bonuses apply &amp; isolate
    /// 9O.4    | Auto-Pacify MonsterGroupNames matching on DEX monsters  | Undead, Animals, Atronachs, Fey &amp; Monsters match DEX
    /// </code>
    /// </remarks>
    /// <seealso cref="DaggerfallEnemyExpansionCompat"/>
    /// <seealso cref="EntityTargetClassificationHelper"/>
    internal static class Suite09_DaggerfallEnemyExpansionCompatTests
    {
        private const string MAT_DEX_SLAYER_ID = "CSF.SelfTest.S09.DexSlayer";
        private const string MAT_DEX_WARD_ID = "CSF.SelfTest.S09.DexWard";
        private const string SKILL_DEX_PACIFY_ID = "CSF.SelfTest.S09.DexPacifySkill";
        private const string RULE_DEX_PACIFY_ID = "CSF.SelfTest.S09.DexPacifyRule";

        /// <summary>Executes all Section 9O checks (9O.1 through 9O.4).</summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            try
            {
                RunSection9O1_DetectionAndAbsentFallback(ref passed, ref total, failures);
                RunSection9O2_FullCatalogClassificationMatrix(ref passed, ref total, failures);
                RunSection9O3_LiveCombatSlayerAndWardEvaluation(ref passed, ref total, failures);
                RunSection9O4_AutoPacifyMonsterGroupMatching(ref passed, ref total, failures);
            }
            finally
            {
                DaggerfallEnemyExpansionCompat.ClearSelfTestOverrides();
                CleanupTestArtifacts();
            }
        }

        private static void RunSection9O1_DetectionAndAbsentFallback(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            DaggerfallEnemyExpansionCompat.ClearSelfTestOverrides();

            bool liveActive = DaggerfallEnemyExpansionCompat.IsActive;
            bool expectedLive = ModCompatHelper.FindEnabledMod(
                ModCompatKeys.GUID_DAGGERFALL_ENEMY_EXPANSION,
                ModCompatKeys.MOD_DAGGERFALL_ENEMY_EXPANSION) != null;
            if (liveActive != expectedLive)
                issues.Add($"LiveDetectionMismatch(got={liveActive}, expected={expectedLive})");

            DaggerfallEnemyExpansionCompat.SetSelfTestOverrides(installed: false);
            if (DaggerfallEnemyExpansionCompat.IsActive)
                issues.Add("InactiveOverrideReturnedTrue");
            if (DaggerfallEnemyExpansionCompat.TryResolveDexEnemyGroup(256, out _))
                issues.Add("GroupResolvedWhenInactive");
            if (DaggerfallEnemyExpansionCompat.TryResolveDexMonsterGroupName(277, out _))
                issues.Add("PacifyGroupResolvedWhenInactive");
            if (DaggerfallEnemyExpansionCompat.TryResolveDexEnemyName(285, out _))
                issues.Add("NameResolvedWhenInactive");

            DaggerfallEnemyExpansionCompat.SetSelfTestOverrides(installed: true);
            if (!DaggerfallEnemyExpansionCompat.IsActive)
                issues.Add("ActiveOverrideReturnedFalse");

            DaggerfallEnemyExpansionCompat.ClearSelfTestOverrides();

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9O.1-Diag] DEX detection/fallback failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9O.1: Daggerfall Enemy Expansion detection & absent fallback pass", ref passed, ref total, failures);
        }

        private static void RunSection9O2_FullCatalogClassificationMatrix(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            EnemyEntity probeEnemy = CreateDexProbeEnemy("CSF_S09_DexCatalogProbe", out GameObject probeGo, out _, out _);

            CustomMaterialLootHook.BeginTestSuiteIsolation();
            DaggerfallEnemyExpansionCompat.SetSelfTestOverrides(installed: true);
            try
            {
                IReadOnlyDictionary<int, DaggerfallEnemyExpansionCompat.DexEnemySpec> specs = DaggerfallEnemyExpansionCompat.EnemySpecs;
                if (specs.Count != 50)
                    issues.Add($"CatalogCountMismatch(got={specs.Count}, expected=50)");

                foreach (var kvp in specs)
                {
                    DaggerfallEnemyExpansionCompat.DexEnemySpec spec = kvp.Value;
                    bool isClass = spec.MobileId >= DaggerfallEnemyExpansionCompat.DEX_CLASS_ID_MIN;
                    EntityTypes entityType = isClass ? EntityTypes.EnemyClass : EntityTypes.EnemyMonster;
                    EnsureCustomCareerRegistered(spec.MobileId, spec.DisplayName);

                    probeEnemy.SetEnemyCareer(new MobileEnemy
                    {
                        ID = spec.MobileId,
                        Affinity = isClass ? MobileAffinity.Human : MobileAffinity.None,
                        MinHealth = 100,
                        MaxHealth = 100,
                        Level = 5,
                        LootTableKey = string.Empty
                    }, entityType);

                    DFCareer.EnemyGroups resolvedGroup = EntityTargetClassificationHelper.GetEffectiveEnemyGroup(probeEnemy);
                    if (resolvedGroup != spec.EnemyGroup)
                        issues.Add($"GroupMismatch(id={spec.MobileId}:{spec.DisplayName}, got={resolvedGroup}, expected={spec.EnemyGroup})");

                    string resolvedPacify = EntityTargetClassificationHelper.ResolveMonsterGroupName(spec.MobileId);
                    if (!string.Equals(resolvedPacify, spec.MonsterGroupName, StringComparison.Ordinal))
                        issues.Add($"PacifyMismatch(id={spec.MobileId}:{spec.DisplayName}, got='{resolvedPacify}', expected='{spec.MonsterGroupName}')");

                    if (!DaggerfallEnemyExpansionCompat.TryResolveDexEnemyName(spec.MobileId, out string resolvedName) ||
                        !string.Equals(resolvedName, spec.DisplayName, StringComparison.Ordinal))
                    {
                        issues.Add($"NameMismatch(id={spec.MobileId}, got='{resolvedName ?? "null"}', expected='{spec.DisplayName}')");
                    }
                }
            }
            finally
            {
                DaggerfallEnemyExpansionCompat.ClearSelfTestOverrides();
                CustomMaterialLootHook.EndTestSuiteIsolation();
                UnityEngine.Object.DestroyImmediate(probeGo);
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9O.2-Diag] DEX full catalog classification failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9O.2: Full 50-entry DEX monster & class catalog resolves EnemyGroup, PacifyGroup & DisplayName", ref passed, ref total, failures);
        }

        private static void RunSection9O3_LiveCombatSlayerAndWardEvaluation(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player != null)
            {
                DaggerfallEnemyExpansionCompat.SetSelfTestOverrides(installed: true);
                RegisterTestMaterials();

                DaggerfallUnityItem[] savedEquip = player.ItemEquipTable != null
                    ? (DaggerfallUnityItem[])player.ItemEquipTable.EquipTable.Clone()
                    : null;

                EnemyEntity dexEnemy = CreateDexProbeEnemy("CSF_S09_DexCombatEnemy", out GameObject enemyGo, out _, out _);
                CustomMaterialLootHook.BeginTestSuiteIsolation();

                try
                {
                    CustomMaterialDefinition slayerMat = CustomMaterialRegistry.GetById(MAT_DEX_SLAYER_ID);

                    // 1. Dremora Churl (285, Daedra) -> matches "Daedra" (+10 dmg) & "Dremora Churl" (+6 dmg) = +16 dmg
                    ConfigureDexCombatTarget(dexEnemy, 285, EntityTypes.EnemyMonster);
                    int dremoraBonus = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(slayerMat?.DamageVsTarget, dexEnemy);
                    if (dremoraBonus != 16)
                        issues.Add($"DremoraSlayerBonusMismatch(got={dremoraBonus}, expected=16)");

                    // 2. Skeletal Soldier (266, Undead) -> matches "Undead" (+8 dmg) & "Skeletal Soldier" (+5 dmg) = +13 dmg
                    ConfigureDexCombatTarget(dexEnemy, 266, EntityTypes.EnemyMonster);
                    int skelBonus = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(slayerMat?.DamageVsTarget, dexEnemy);
                    if (skelBonus != 13)
                        issues.Add($"SkeletalSoldierSlayerBonusMismatch(got={skelBonus}, expected=13)");

                    // 3. Iron Golem (270, None) -> matches only individual name "Iron Golem" (+7 dmg)
                    ConfigureDexCombatTarget(dexEnemy, 270, EntityTypes.EnemyMonster);
                    int golemBonus = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(slayerMat?.DamageVsTarget, dexEnemy);
                    if (golemBonus != 7)
                        issues.Add($"IronGolemSlayerBonusMismatch(got={golemBonus}, expected=7)");

                    // 4. Dark Slayer (395, EnemyClass -> Humanoid) -> matches "Humanoid" (+9 dmg)
                    ConfigureDexCombatTarget(dexEnemy, 395, EntityTypes.EnemyClass);
                    int darkSlayerBonus = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(slayerMat?.DamageVsTarget, dexEnemy);
                    if (darkSlayerBonus != 9)
                        issues.Add($"DarkSlayerClassBonusMismatch(got={darkSlayerBonus}, expected=9)");

                    // 5. Defensive ward against Daedra -> reduces incoming damage from Fire Daemon (276, Daedra)
                    if (player.ItemEquipTable != null)
                    {
                        Array.Clear(player.ItemEquipTable.EquipTable, 0, player.ItemEquipTable.EquipTable.Length);
                        DaggerfallUnityItem wardCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Steel);
                        CustomMaterialRegistry.ApplyMaterial(wardCuirass, MAT_DEX_WARD_ID);
                        player.ItemEquipTable.EquipItem(wardCuirass, alwaysEquip: true, playEquipSounds: false);
                        CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                        ConfigureDexCombatTarget(dexEnemy, 276, EntityTypes.EnemyMonster);
                        int drVsDaemon = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, dexEnemy, (int)BodyParts.Chest);
                        if (drVsDaemon != 12)
                            issues.Add($"DaedraWardDrMismatch(got={drVsDaemon}, expected=12)");
                    }
                }
                finally
                {
                    DaggerfallEnemyExpansionCompat.ClearSelfTestOverrides();
                    CustomMaterialLootHook.EndTestSuiteIsolation();
                    if (savedEquip != null && player.ItemEquipTable != null)
                    {
                        Array.Copy(savedEquip, player.ItemEquipTable.EquipTable, savedEquip.Length);
                        CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                    }
                    UnityEngine.Object.DestroyImmediate(enemyGo);
                    CleanupTestArtifacts();
                }
            }
            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9O.3-Diag] DEX live combat slayer/ward failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9O.3: Live slayer & ward modifiers resolve accurately for DEX monsters and classes", ref passed, ref total, failures);
        }
        private static void RunSection9O4_AutoPacifyMonsterGroupMatching(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            CustomMaterialLootHook.BeginTestSuiteIsolation();
            DaggerfallEnemyExpansionCompat.SetSelfTestOverrides(installed: true);
            EnemyEntity dexEnemy = CreateDexProbeEnemy("CSF_S09_DexPacifyEnemy", out GameObject enemyGo, out _, out EnemyMotor motor);
            var groupCases = new (int MobileId, string RuleGroup, string Label)[]
            {
(277, MonsterGroupNames.UNDEAD, "Ghoul->Undead"),
(278, MonsterGroupNames.ANIMALS, "Boar->Animals"),
(270, MonsterGroupNames.ATRONACHS, "IronGolem->Atronachs"),
(283, MonsterGroupNames.FEY, "WillOWisp->Fey"),
(272, MonsterGroupNames.MONSTERS, "Troll->Monsters")
            };
            try
            {
                CustomSkillRegistry.Register(new CustomSkillDefinition
                {
                    SkillId = SKILL_DEX_PACIFY_ID,
                    DisplayName = "DEX Pacify Probe",
                    StartingValueMisc = 80
                });
                for (int i = 0; i < groupCases.Length; i++)
                {
                    var tc = groupCases[i];
                    ConfigureDexCombatTarget(dexEnemy, tc.MobileId, EntityTypes.EnemyMonster);
                    dexEnemy.Team = MobileTeams.PlayerEnemy;
                    motor.IsHostile = true;
                    CustomSkillAutoPacifySystem.RegisterRule(new AutoPacifyRule
                    {
                        RuleId = RULE_DEX_PACIFY_ID,
                        SkillId = SKILL_DEX_PACIFY_ID,
                        TargetKind = AutoPacifyTargetKind.MonsterGroup,
                        MonsterGroupName = tc.RuleGroup,
                        MinSkillLevel = 10,
                        BaseChance = 100f,
                        UseSkillCheckRoll = false
                    });
                    CustomSkillAutoPacifySystem.ClearCycleCache();
                    CustomSkillAutoPacifySystem.EvaluateNewlyAlertedEnemy(motor, dexEnemy, motor.GetInstanceID() + i + 1);
                    if (dexEnemy.Team != MobileTeams.PlayerAlly || motor.IsHostile)
                        issues.Add($"PacifyFailed({tc.Label}, team={dexEnemy.Team}, hostile={motor.IsHostile})");
                    CustomSkillAutoPacifySystem.UnregisterRule(RULE_DEX_PACIFY_ID);
                }
            }
            finally
            {
                DaggerfallEnemyExpansionCompat.ClearSelfTestOverrides();
                CustomMaterialLootHook.EndTestSuiteIsolation();
                CustomSkillAutoPacifySystem.UnregisterRule(RULE_DEX_PACIFY_ID);
                CustomSkillAutoPacifySystem.ClearCycleCache();
                CustomSkillRegistry.Unregister(SKILL_DEX_PACIFY_ID);
                UnityEngine.Object.DestroyImmediate(enemyGo);
            }
            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9O.4-Diag] DEX Auto-Pacify group matching failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9O.4: Auto-Pacify MonsterGroup rules calm DEX monsters across Undead, Animals, Atronachs, Fey & Monsters", ref passed, ref total, failures);
        }
        private static EnemyEntity CreateDexProbeEnemy(
            string goName,
            out GameObject go,
            out DaggerfallEntityBehaviour beh,
            out EnemyMotor motor)
        {
            go = new GameObject(goName);
            beh = go.AddComponent<DaggerfallEntityBehaviour>();
            beh.enabled = false;
            var effMgr = go.AddComponent<EntityEffectManager>();
            effMgr.enabled = false;
            motor = go.AddComponent<EnemyMotor>();
            motor.enabled = false;
            var enemy = new EnemyEntity(beh);
            beh.Entity = enemy;
            return enemy;
        }

        private static void EnsureCustomCareerRegistered(int mobileId, string displayName)
        {
            if (DaggerfallEntity.GetCustomCareerTemplate(mobileId) != null)
                return;

            DFCareer template = DaggerfallEntity.GetMonsterCareerTemplate(MonsterCareers.Rat) ?? new DFCareer();
            var fallback = new DFCareer
            {
                Name = displayName ?? $"DEX_{mobileId}",
                HitPointsPerLevel = template.HitPointsPerLevel > 0 ? template.HitPointsPerLevel : 8,
                Strength = 50,
                Intelligence = 50,
                Willpower = 50,
                Agility = 50,
                Endurance = 50,
                Personality = 50,
                Speed = 50,
                Luck = 50
            };
            DaggerfallEntity.RegisterCustomCareerTemplate(mobileId, fallback);
        }

        private static void ConfigureDexCombatTarget(EnemyEntity target, int mobileId, EntityTypes entityType)
        {
            bool isClass = entityType == EntityTypes.EnemyClass;
            string name = DaggerfallEnemyExpansionCompat.TryResolveDexEnemyName(mobileId, out string dexName) ? dexName : null;
            EnsureCustomCareerRegistered(mobileId, name);
            target.SetEnemyCareer(new MobileEnemy
            {
                ID = mobileId,
                Affinity = isClass ? MobileAffinity.Human : MobileAffinity.None,
                MinMetalToHit = WeaponMaterialTypes.Iron,
                MinHealth = 400,
                MaxHealth = 400,
                Level = 5,
                LootTableKey = string.Empty
            }, entityType);
            target.MaxHealth = 400;
            target.CurrentHealth = 400;
            LiveCombatTestFixtures.SetPermissiveHitAc(target);
        }
        private static void RegisterTestMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_DEX_SLAYER_ID,
                DisplayName = "DEX Slayer Blade",
                EquivalentTier = WeaponMaterialTypes.Daedric,
                ToHitModifier = 100,
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
{
{ "Daedra", 10 },
{ "Dremora Churl", 6 },
{ "Undead", 8 },
{ "Skeletal Soldier", 5 },
{ "Iron Golem", 7 },
{ "Humanoid", 9 }
}
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_DEX_WARD_ID,
                DisplayName = "DEX Daedra Ward",
                EquivalentTier = WeaponMaterialTypes.Steel,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
{
{ "Daedra", 12 }
}
            });
        }
        private static void CleanupTestArtifacts()
        {
            CustomMaterialRegistry.UnregisterMaterial(MAT_DEX_SLAYER_ID);
            CustomMaterialRegistry.UnregisterMaterial(MAT_DEX_WARD_ID);
            CustomSkillAutoPacifySystem.UnregisterRule(RULE_DEX_PACIFY_ID);
            CustomSkillRegistry.Unregister(SKILL_DEX_PACIFY_ID);
        }
    }
}