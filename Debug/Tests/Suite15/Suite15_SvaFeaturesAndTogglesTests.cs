using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Utility;

namespace CustomSkillFramework
{
    /// <summary>
    /// Sections <c>15I</c>, <c>15J</c>, and <c>15K</c> of Suite 15: verifies CSF material combat features inside
    /// <see cref="SvaAttackPipeline"/>, live/simulated SVA settings toggles across both pipelines, and optional
    /// SVA companion modules (<c>Short Bow</c> and <c>Improved Shields</c>).
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 15I.1   | Enemy -> Player custom ward armor &amp; Mult   | Scales EnemyDamage &amp; DamageMultiplierVsWeaponType|
    /// | 15I.2   | CanHitTargets + DamageVsTarget + Mult      | Penetrates Daedric-gated Daedroth with 1.5x dmg  |
    /// | 15I.3   | AllowPoison=false vs innate ApplyPoisonHit | Strips blade poison; triggers innate poison      |
    /// | 15I.4   | Custom ShieldArmorRating &amp; DefenseToHitVs  | Adds shield absorption &amp; target evasion delta    |
    /// | 15J.1   | AlwaysHit=true toggle across pipelines     | Guarantees >= 1 dmg on both vanilla &amp; custom SVA |
    /// | 15J.2   | PlayerDamage (0.5x vs 3.0x) &amp; EnemySkill   | Scales damage &amp; skill curves on both pipelines   |
    /// | 15J.3   | MaterialsAccuracy, MaxDmgCrit &amp; SkilledPsn | Clamps negative hit mod &amp; toggles crit/poison    |
    /// | 15K.1   | SphincterVision Attacks! Short Bow module  | Detects module &amp; honors 2..14 vs 1..6 bow bounds |
    /// | 15K.2   | SphincterVision Improved Shields module    | 5-part Tower Shield, tier AR &amp; SVA absorption    |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite15_SvaFeaturesAndTogglesTests
    {
        private const string MAT_15I_WARD_ARMOR = "csf_test_sva_15i_ward_armor";
        private const string MAT_15I_DAEDRA_SLAYER = "csf_test_sva_15i_daedra_slayer";
        private const string MAT_15I_INNATE_VENOM = "csf_test_sva_15i_innate_venom";
        private const string MAT_15I_AEGIS_SHIELD = "csf_test_sva_15i_aegis_shield";
        private const string MAT_15K_DAEDRIC_SHIELD = "csf_test_sva_15k_daedric_shield";

        private static readonly string[] sectionMaterialIds =
        {
            MAT_15I_WARD_ARMOR, MAT_15I_DAEDRA_SLAYER, MAT_15I_INNATE_VENOM, MAT_15I_AEGIS_SHIELD, MAT_15K_DAEDRIC_SHIELD
        };

        internal static void Run(
            PlayerEntity player,
            DaggerfallUnityItem origChest,
            DaggerfallUnityItem origLeft,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            RegisterSectionMaterials();
            var svaSnap = SvaLiveSettingsSnapshot.Capture();
            try
            {
                VerifyCsfFeaturesInsideSvaPipeline(player, origChest, origLeft, ref passed, ref total, failures);
                VerifySvaSettingsToggleMatrix(player, ref passed, ref total, failures);
                VerifyOptionalSvaCompanionModules(player, origChest, origLeft, ref passed, ref total, failures);
            }
            finally
            {
                svaSnap.Restore();
                CleanupSectionMaterials();
            }
        }
        private static void VerifyCsfFeaturesInsideSvaPipeline(
            PlayerEntity player,
            DaggerfallUnityItem origChest,
            DaggerfallUnityItem origLeft,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            // 15I.1: Enemy -> Player custom armor mitigation, DamageMultiplierVsWeaponType & EnemyDamage scaling
            DaggerfallUnityItem wardCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(wardCuirass, MAT_15I_WARD_ARMOR);
            DaggerfallUnityItem enemySword = ItemBuilder.CreateWeapon(Weapons.Claymore, WeaponMaterialTypes.Daedric);
            EnemyEntity knightAttacker = Suite15_SvaCompatTests.CreateIsolatedEnemy(MobileTypes.Knight, DFCareer.EnemyGroups.None, WeaponMaterialTypes.Iron);
            knightAttacker.Stats.SetPermanentStatValue(DFCareer.Stats.Strength, 100);
            knightAttacker.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);

            SvaTestSettingsPreset enemyScalePreset = SvaTestSettingsPreset.CreateAlwaysHit();
            enemyScalePreset.EnemyDamage = 0.5f;
            SvaLiveSettingsSnapshot.Apply(in enemyScalePreset);
            player.ItemEquipTable.EquipItem(wardCuirass, alwaysEquip: true);
            int lowEnemyMultDmg = 0;
            for (int i = 0; i < 15; i++)
            {
                wardCuirass.currentCondition = wardCuirass.maxCondition;
                lowEnemyMultDmg = Mathf.Max(lowEnemyMultDmg, FormulaHelper.CalculateAttackDamage(knightAttacker, player, false, 0, enemySword));
            }
            enemyScalePreset.EnemyDamage = 2.5f;
            SvaLiveSettingsSnapshot.Apply(in enemyScalePreset);
            int highEnemyMultDmg = 0;
            for (int i = 0; i < 15; i++)
            {
                wardCuirass.currentCondition = wardCuirass.maxCondition;
                highEnemyMultDmg = Mathf.Max(highEnemyMultDmg, FormulaHelper.CalculateAttackDamage(knightAttacker, player, false, 0, enemySword));
            }

            bool epOk = lowEnemyMultDmg >= 1 && highEnemyMultDmg >= lowEnemyMultDmg;
            if (!epOk)
                Debug.LogWarning($"[15I.1-Diag] Enemy->Player mitigation/EnemyDamage mismatch: lowDmg={lowEnemyMultDmg}, highDmg={highEnemyMultDmg}, svaActive={SvaCompatBridge.IsActive}, pcaoActive={PcaoCompatBridge.IsArmorHitFormulaActive}, alwaysHit={SvaReflectionCache.AlwaysHit}, enemyMult={SvaReflectionCache.EnemyDamage}.");

            CustomSkillTestHarness.Assert(epOk,
                "15I.1: Enemy->Player custom armor mitigation, DamageMultiplierVsWeaponType & EnemyDamage scaling", ref passed, ref total, failures);

            // 15I.2: CanHitTargets + DamageVsTarget + DamageMultiplierVsTarget bypass on Daedric-gated Daedroth
            DaggerfallUnityItem slayerSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(slayerSword, MAT_15I_DAEDRA_SLAYER);
            EnemyEntity daedroth = Suite15_SvaCompatTests.CreateIsolatedEnemy(MobileTypes.Daedroth, DFCareer.EnemyGroups.Daedra, WeaponMaterialTypes.Daedric);
            daedroth.Stats.SetPermanentStatValue(DFCareer.Stats.Agility, 1);
            LiveCombatTestFixtures.SetPermissiveHitAc(daedroth);
            SvaLiveSettingsSnapshot.Apply(SvaTestSettingsPreset.CreateNeutral());
            int slayerDmg = 0;
            for (int i = 0; i < 15 && slayerDmg <= 0; i++)
                slayerDmg = FormulaHelper.CalculateAttackDamage(player, daedroth, false, 0, slayerSword);
            bool slayerOk = slayerDmg >= 15;
            if (!slayerOk)
                Debug.LogWarning($"[15I.2-Diag] CanHitTargets + DamageMultiplierVsTarget failed: slayerDmg={slayerDmg} (expected >= 15).");
            CustomSkillTestHarness.Assert(slayerOk,
                "15I.2: CanHitTargets + DamageVsTarget + DamageMultiplierVsTarget inside SVA pipeline", ref passed, ref total, failures);

            // 15I.3: AllowPoison = false strips blade poison while innate ApplyPoisonOnHit still inflicts poison
            DaggerfallUnityItem venomSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(venomSword, MAT_15I_INNATE_VENOM);
            venomSword.poisonType = Poisons.Nux_Vomica;

            GameObject targetGo = LiveCombatTestFixtures.SpawnEnemyMonster(
                "Suite15_15I_PoisonTarget", MobileTypes.OrcWarlord, 500, new Vector3(0f, 0f, 3f), out _, out EnemyEntity targetEnemy);
            var effMgr = targetGo.GetComponent<EntityEffectManager>();
            try
            {
                SvaTestSettingsPreset skilledPoisonPreset = SvaTestSettingsPreset.CreateAlwaysHit();
                skilledPoisonPreset.SkilledPoison = true;
                SvaLiveSettingsSnapshot.Apply(in skilledPoisonPreset);
                FormulaHelper.CalculateAttackDamage(player, targetEnemy, false, 0, venomSword);
                bool bladeStripped = venomSword.poisonType == Poisons.None;
                bool innateApplied = effMgr != null && effMgr.PoisonCount > 0;
                if (!bladeStripped || !innateApplied)
                    Debug.LogWarning($"[15I.3-Diag] Poison gating failed: bladeStripped={bladeStripped}, innateApplied={innateApplied} (poisonCount={effMgr?.PoisonCount ?? -1}).");
                CustomSkillTestHarness.Assert(bladeStripped && innateApplied,
                    "15I.3: AllowPoison=false strips blade poison while innate ApplyPoisonOnHit triggers under SVA", ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(targetGo);
            }

            // 15I.4: Custom ShieldArmorRating & ToHitVsTarget / DefenseToHitVsTarget
            DaggerfallUnityItem aegisShield = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Tower_Shield, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(aegisShield, MAT_15I_AEGIS_SHIELD);
            DaggerfallUnityItem aegisCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(aegisCuirass, MAT_15I_AEGIS_SHIELD);
            player.ItemEquipTable.EquipItem(aegisShield, alwaysEquip: true);
            player.ItemEquipTable.EquipItem(aegisCuirass, alwaysEquip: true);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            var shieldHit = SvaDefenseAndSkillHelper.EvaluateArmorAndShield(player, (int)BodyParts.Chest, player);
            int defEvadeMod = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, daedroth, (int)BodyParts.Chest, slayerSword);
            int expectedEvadeMod = SvaCompatBridge.IsImprovedShieldsActive ? -50 : -25;
            bool shieldOk = shieldHit.ArmorDmgMod >= 1 && defEvadeMod == expectedEvadeMod;
            if (!shieldOk)
                Debug.LogWarning($"[15I.4-Diag] Shield/evasion check failed: armorDmgMod={shieldHit.ArmorDmgMod} (expected >= 1), defEvadeMod={defEvadeMod}/{expectedEvadeMod}.");
            CustomSkillTestHarness.Assert(shieldOk,
                "15I.4: Custom ShieldArmorRating & DefenseToHitVsTarget inside SVA pipeline", ref passed, ref total, failures);

            Suite15_SvaCompatTests.RestorePlayerEquipment(player, origChest, origLeft);
        }

        private static void VerifySvaSettingsToggleMatrix(
            PlayerEntity player,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            DaggerfallUnityItem vanillaIronSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            DaggerfallUnityItem customSlayerSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(customSlayerSword, MAT_15I_DAEDRA_SLAYER);

            EnemyEntity highAcTarget = Suite15_SvaCompatTests.CreateIsolatedEnemy(MobileTypes.Daedroth, DFCareer.EnemyGroups.Daedra, WeaponMaterialTypes.Iron);
            highAcTarget.ArmorValues = new sbyte[] { -40, -40, -40, -40, -40, -40, -40 };
            highAcTarget.Stats.SetPermanentStatValue(DFCareer.Stats.Agility, 100);
            highAcTarget.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 100);
            // 15J.1: AlwaysHit toggle ON -> both vanilla SVA & custom SVA guarantee >= 1 damage every swing
            SvaLiveSettingsSnapshot.Apply(SvaTestSettingsPreset.CreateAlwaysHit());
            int vanillaAlwaysHits = 0;
            int customAlwaysHits = 0;
            for (int i = 0; i < 12; i++)
            {
                if (FormulaHelper.CalculateAttackDamage(player, highAcTarget, false, 0, vanillaIronSword) >= 1)
                    vanillaAlwaysHits++;
                if (FormulaHelper.CalculateAttackDamage(player, highAcTarget, false, 0, customSlayerSword) >= 1)
                    customAlwaysHits++;
            }
            bool alwaysHitOk = vanillaAlwaysHits == 12 && customAlwaysHits == 12;
            if (!alwaysHitOk)
                Debug.LogWarning($"[15J.1-Diag] AlwaysHit=true toggle failed: vanillaHits={vanillaAlwaysHits}/12, customHits={customAlwaysHits}/12.");
            CustomSkillTestHarness.Assert(alwaysHitOk,
                "15J.1: SVA AlwaysHit=true toggle across both vanilla SVA and custom material pipelines", ref passed, ref total, failures);

            // 15J.2: PlayerDamage & EnemySkill toggles across both vanilla SVA & custom SVA pipelines
            EnemyEntity standardTarget = Suite15_SvaCompatTests.CreateIsolatedEnemy(MobileTypes.OrcWarlord, DFCareer.EnemyGroups.None, WeaponMaterialTypes.Iron);
            standardTarget.Stats.SetPermanentStatValue(DFCareer.Stats.Agility, 1);
            LiveCombatTestFixtures.SetPermissiveHitAc(standardTarget);
            SvaTestSettingsPreset scalingPreset = SvaTestSettingsPreset.CreateAlwaysHit();
            scalingPreset.PlayerDamage = 0.5f;
            scalingPreset.EnemySkill = 5;
            SvaLiveSettingsSnapshot.Apply(in scalingPreset);
            int vanLowSum = 0;
            int custLowSum = 0;
            for (int i = 0; i < 12; i++)
            {
                vanLowSum += FormulaHelper.CalculateAttackDamage(player, standardTarget, false, 0, vanillaIronSword);
                custLowSum += FormulaHelper.CalculateAttackDamage(player, standardTarget, false, 0, customSlayerSword);
            }
            scalingPreset.PlayerDamage = 3.0f;
            scalingPreset.EnemySkill = 40;
            SvaLiveSettingsSnapshot.Apply(in scalingPreset);
            int vanHighSum = 0;
            int custHighSum = 0;
            for (int i = 0; i < 12; i++)
            {
                vanHighSum += FormulaHelper.CalculateAttackDamage(player, standardTarget, false, 0, vanillaIronSword);
                custHighSum += FormulaHelper.CalculateAttackDamage(player, standardTarget, false, 0, customSlayerSword);
            }
            bool scalingOk = vanHighSum > vanLowSum && custHighSum > custLowSum;
            if (!scalingOk)
                Debug.LogWarning($"[15J.2-Diag] PlayerDamage/EnemySkill toggle scaling failed: vanilla={vanLowSum}->{vanHighSum}, custom={custLowSum}->{custHighSum}.");
            CustomSkillTestHarness.Assert(scalingOk,
                "15J.2: SVA PlayerDamage (0.5x vs 3.0x) & EnemySkill toggles across vanilla and custom pipelines", ref passed, ref total, failures);

            // 15J.3: MaterialsAccuracy & MaxDmgCrit toggles
            SvaLiveSettingsSnapshot.Apply(SvaTestSettingsPreset.CreateNeutral());
            DaggerfallUnityItem heavyCustomSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(heavyCustomSword, "csf_test_sva_high");
            CustomMaterialDefinition heavyDef = CustomMaterialRegistry.GetById("csf_test_sva_high");
            int unClampedAcc = SvaAttackPipeline.ComputeSvaWeaponMaterialToHit(heavyCustomSword, heavyDef);
            var enabledTogglesPreset = new SvaTestSettingsPreset
            {
                PlayerDamage = SvaTestSettingsPreset.DEFAULT_DAMAGE_MULTIPLIER,
                EnemyDamage = SvaTestSettingsPreset.DEFAULT_DAMAGE_MULTIPLIER,
                EnemySkill = SvaTestSettingsPreset.DEFAULT_ENEMY_SKILL,
                MonsterCriticals = true,
                AlwaysHit = false,
                MaxDmgCrit = true,
                MaterialsAccuracy = true,
                SkilledPoison = true
            };
            SvaLiveSettingsSnapshot.Apply(in enabledTogglesPreset);
            int clampedAcc = SvaAttackPipeline.ComputeSvaWeaponMaterialToHit(heavyCustomSword, heavyDef);
            bool togglesOk = unClampedAcc == -8 && clampedAcc == 0 && SvaReflectionCache.MaxDmgCrit && SvaReflectionCache.MonsterCriticals && SvaReflectionCache.SkilledPoison;
            if (!togglesOk)
                Debug.LogWarning($"[15J.3-Diag] MaterialsAccuracy/MaxDmgCrit toggle failed: unClamped={unClampedAcc}/-8, clamped={clampedAcc}/0.");
            CustomSkillTestHarness.Assert(togglesOk,
            "15J.3: SVA MaterialsAccuracy, MaxDmgCrit, MonsterCriticals & SkilledPoison toggles", ref passed, ref total, failures);
        }
        private static void VerifyOptionalSvaCompanionModules(
            PlayerEntity player,
            DaggerfallUnityItem origChest,
            DaggerfallUnityItem origLeft,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            bool? prevBowOverride = SvaReflectionCache.TestShortBowModuleOverride;
            bool? prevShieldOverride = SvaReflectionCache.TestImprovedShieldsOverride;
            try
            {
                // 15K.1: SphincterVision Attacks! Short Bow detection & dynamic min/max bounds
                var bowIssues = new List<string>();
                SvaReflectionCache.TestShortBowModuleOverride = true;
                if (!SvaCompatBridge.IsShortBowModuleActive)
                    bowIssues.Add("BridgeIsShortBowModuleActive=false when override=true");
                SvaReflectionCache.TestShortBowModuleOverride = false;
                if (SvaCompatBridge.IsShortBowModuleActive)
                    bowIssues.Add("BridgeIsShortBowModuleActive=true when override=false");
                SvaReflectionCache.TestShortBowModuleOverride = prevBowOverride;

                DaggerfallUnityItem customShortBow = ItemBuilder.CreateWeapon(Weapons.Short_Bow, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(customShortBow, MAT_15I_DAEDRA_SLAYER);
                int bowMin = customShortBow.GetBaseDamageMin();
                int bowMax = customShortBow.GetBaseDamageMax();
                bool isVanillaBowBounds = bowMin == 1 && bowMax == 6;
                bool isPcaoBowBounds = bowMin == 4 && bowMax == 16;
                if (SvaCompatBridge.IsShortBowModuleActive)
                {
                    if (bowMin < 2 || bowMax < 14)
                        bowIssues.Add($"ActiveShortBowBounds=({bowMin}..{bowMax}, expected >= 2..14)");
                }
                else if (!isVanillaBowBounds && !isPcaoBowBounds)
                {
                    bowIssues.Add($"InactiveShortBowBounds=({bowMin}..{bowMax}, expected 1..6 vanilla or 4..16 PCAO)");
                }
                bool bowOk = bowIssues.Count == 0;
                if (!bowOk)
                    Debug.LogWarning($"[15K.1-Diag] Short Bow module check failed: [{string.Join(", ", bowIssues)}], bowMin={bowMin}, bowMax={bowMax}, svaShortBow={SvaCompatBridge.IsShortBowModuleActive}, pcaoSuppressed={PcaoReflectionCache.TestSuppressLiveMod}.");
                CustomSkillTestHarness.Assert(bowOk,
                    "15K.1: SphincterVision Attacks! Short Bow detection & dynamic base damage bounds", ref passed, ref total, failures);

                // 15K.2: SphincterVision Improved Shields coverage (5-part Tower Shield) & EquivalentTier AR scaling
                var shieldIssues = new List<string>();
                DaggerfallUnityItem towerShield = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Tower_Shield, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(towerShield, MAT_15K_DAEDRIC_SHIELD);
                CustomMaterialDefinition daedricShieldMat = CustomMaterialRegistry.GetById(MAT_15K_DAEDRIC_SHIELD);

                // Active Improved Shields: Daedric (+6) + 3 = 9 base AR + 4 ShieldArmorRating = 13 total AR; 5 protected body parts
                SvaReflectionCache.TestImprovedShieldsOverride = true;
                BodyParts[] activeParts = SvaImprovedShieldsHelper.ResolveEffectiveShieldBodyParts(towerShield);
                var activePartSet = new HashSet<BodyParts>(activeParts);
                if (activeParts.Length != 5 || activePartSet.Contains(BodyParts.RightArm) || activePartSet.Contains(BodyParts.Feet) ||
                    !activePartSet.Contains(BodyParts.Head) || !activePartSet.Contains(BodyParts.Legs))
                {
                    shieldIssues.Add($"ActiveTowerPartsCount={activeParts.Length}/5 (RightArm={activePartSet.Contains(BodyParts.RightArm)}, Feet={activePartSet.Contains(BodyParts.Feet)})");
                }

                int activeEffectiveAr = SvaImprovedShieldsHelper.ResolveEffectiveShieldArmorValue(towerShield, daedricShieldMat);
                int expectedActiveTowerAr = string.Equals(towerShield.GetType().Namespace, ModCompatKeys.SVA_IMPROVED_SHIELDS_NAMESPACE, StringComparison.Ordinal)
                    ? 13
                    : towerShield.GetShieldArmorValue() + 4;
                if (activeEffectiveAr != expectedActiveTowerAr)
                    shieldIssues.Add($"ActiveDaedricTowerAr={activeEffectiveAr}/{expectedActiveTowerAr}");

                Suite15_SvaCompatTests.RestorePlayerEquipment(player, origChest, origLeft);
                sbyte[] baselineAc = (sbyte[])player.ArmorValues.Clone();
                player.ItemEquipTable.EquipItem(towerShield, alwaysEquip: true);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                int expectedAcDelta = (activeEffectiveAr - towerShield.GetShieldArmorValue()) * 5;
                int chestAcDelta = baselineAc[(int)BodyParts.Chest] - player.ArmorValues[(int)BodyParts.Chest];
                int rightArmAcDelta = baselineAc[(int)BodyParts.RightArm] - player.ArmorValues[(int)BodyParts.RightArm];
                if (chestAcDelta != expectedAcDelta || rightArmAcDelta != 0)
                    shieldIssues.Add($"ActiveAcSync(Chest={chestAcDelta}/{expectedAcDelta}, RightArm={rightArmAcDelta}/0)");

                SvaLiveSettingsSnapshot.Apply(SvaTestSettingsPreset.CreateAlwaysHit());
                var svaChestHit = SvaDefenseAndSkillHelper.EvaluateArmorAndShield(player, (int)BodyParts.Chest, player);
                var svaRightArmHit = SvaDefenseAndSkillHelper.EvaluateArmorAndShield(player, (int)BodyParts.RightArm, player);
                if (svaChestHit.ArmorToHitDelta != 40 || svaRightArmHit.ArmorToHitDelta != 50)
                    shieldIssues.Add($"SvaShieldHitThreshold(Chest={svaChestHit.ArmorToHitDelta}/40, RightArm={svaRightArmHit.ArmorToHitDelta}/50)");

                // Inactive Improved Shields: reverts cleanly to native Tower Shield parts (4) & native AR + bonus
                Suite15_SvaCompatTests.RestorePlayerEquipment(player, origChest, origLeft);
                SvaReflectionCache.TestImprovedShieldsOverride = false;
                BodyParts[] vanillaParts = SvaImprovedShieldsHelper.ResolveEffectiveShieldBodyParts(towerShield);
                int nativePartCount = towerShield.GetShieldProtectedBodyParts().Length;
                int vanillaEffectiveAr = SvaImprovedShieldsHelper.ResolveEffectiveShieldArmorValue(towerShield, daedricShieldMat);
                if (vanillaParts.Length != nativePartCount || vanillaEffectiveAr != towerShield.GetShieldArmorValue() + 4)
                    shieldIssues.Add($"InactiveTowerFallback(parts={vanillaParts.Length}/{nativePartCount}, ar={vanillaEffectiveAr}/{towerShield.GetShieldArmorValue() + 4})");

                bool shieldOk = shieldIssues.Count == 0;
                if (!shieldOk)
                    Debug.LogWarning($"[15K.2-Diag] Improved Shields module check failed: [{string.Join(", ", shieldIssues)}]");
                CustomSkillTestHarness.Assert(shieldOk,
                    "15K.2: SphincterVision Improved Shields 5-part Tower Shield coverage, EquivalentTier AR scaling & SVA absorption", ref passed, ref total, failures);
            }
            finally
            {
                SvaReflectionCache.TestShortBowModuleOverride = prevBowOverride;
                SvaReflectionCache.TestImprovedShieldsOverride = prevShieldOverride;
                Suite15_SvaCompatTests.RestorePlayerEquipment(player, origChest, origLeft);
            }
        }

        private static void RegisterSectionMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_15I_WARD_ARMOR,
                DisplayName = "SVA Ward Plate",
                ArmorRating = 14,
                FlatDamageReduction = 4,
                DamageMultiplierVsWeaponType = new Dictionary<string, float> { { "LongBlade", 0.5f } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_15I_DAEDRA_SLAYER,
                DisplayName = "SVA Daedra Slayer",
                EquivalentTier = WeaponMaterialTypes.Iron,
                DamageModifier = 6,
                ToHitModifier = 100,
                CanHitTargets = new List<string> { "Daedra" },
                DamageVsTarget = new Dictionary<string, int> { { "Daedra", 12 } },
                DamageMultiplierVsTarget = new Dictionary<string, float> { { "Daedra", 1.5f } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_15I_INNATE_VENOM,
                DisplayName = "SVA Innate Venom",
                EquivalentTier = WeaponMaterialTypes.Iron,
                DamageModifier = 4,
                ToHitModifier = 100,
                AllowPoison = false,
                ApplyPoisonOnHit = Poisons.Nux_Vomica,
                PoisonChance = 100,
                BypassPoisonResistance = true
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_15I_AEGIS_SHIELD,
                DisplayName = "SVA Aegis Tower",
                ArmorRating = 8,
                ShieldArmorRating = 12,
                DefenseToHitVsTarget = new Dictionary<string, int> { { "Daedra", 25 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_15K_DAEDRIC_SHIELD,
                DisplayName = "SVA Daedric Bulwark",
                EquivalentTier = WeaponMaterialTypes.Daedric,
                ArmorRating = 10,
                ShieldArmorRating = 4
            });
        }
        private static void CleanupSectionMaterials()
        {
            for (int i = 0; i < sectionMaterialIds.Length; i++)
                CustomMaterialRegistry.UnregisterMaterial(sectionMaterialIds[i]);
        }
    }
}