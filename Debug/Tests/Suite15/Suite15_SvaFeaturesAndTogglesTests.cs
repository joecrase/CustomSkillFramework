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
    /// Sections <c>15I</c> and <c>15J</c> of Suite 15:
    /// <list type="bullet">
    ///   <item><description><c>15I.1–15I.4</c>: CSF material combat features inside <see cref="SvaAttackPipeline"/>
    ///   (<c>Enemy -&gt; Player</c> mitigation &amp; <c>DamageMultiplierVsWeaponType</c>, <c>CanHitTargets</c> +
    ///   <c>DamageVsTarget</c> + <c>DamageMultiplierVsTarget</c>, <c>AllowPoison = false</c> vs innate
    ///   <c>ApplyPoisonOnHit</c>, and custom <c>ShieldArmorRating</c> + <c>ToHitVsTarget</c>).</description></item>
    ///   <item><description><c>15J.1–15J.3</c>: Live and simulated SVA settings toggle matrix
    ///   (<c>AlwaysHit</c>, <c>MaterialsAccuracy</c>, <c>MaxDmgCrit</c>, <c>SkilledPoison</c>,
    ///   <c>PlayerDamage</c>, <c>EnemyDamage</c>, <c>EnemySkill</c>) verified across <b>both</b> the
    ///   vanilla SVA fast path and the custom-material <see cref="SvaAttackPipeline"/>.</description></item>
    /// </list>
    /// </summary>
    internal static class Suite15_SvaFeaturesAndTogglesTests
    {
        private const string MAT_15I_WARD_ARMOR = "csf_test_sva_15i_ward_armor";
        private const string MAT_15I_DAEDRA_SLAYER = "csf_test_sva_15i_daedra_slayer";
        private const string MAT_15I_INNATE_VENOM = "csf_test_sva_15i_innate_venom";
        private const string MAT_15I_AEGIS_SHIELD = "csf_test_sva_15i_aegis_shield";

        private static readonly string[] sectionMaterialIds =
        {
            MAT_15I_WARD_ARMOR, MAT_15I_DAEDRA_SLAYER, MAT_15I_INNATE_VENOM, MAT_15I_AEGIS_SHIELD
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

            SvaLiveSettingsSnapshot.Apply(1f, 0.5f, 18, false, true, false, false, false);
            player.ItemEquipTable.EquipItem(wardCuirass, alwaysEquip: true);
            int lowEnemyMultDmg = 0;
            for (int i = 0; i < 5; i++)
                lowEnemyMultDmg = Mathf.Max(lowEnemyMultDmg, FormulaHelper.CalculateAttackDamage(knightAttacker, player, false, 0, enemySword));
            SvaLiveSettingsSnapshot.Apply(1f, 2.5f, 18, false, true, false, false, false);
            int highEnemyMultDmg = 0;
            for (int i = 0; i < 5; i++)
                highEnemyMultDmg = Mathf.Max(highEnemyMultDmg, FormulaHelper.CalculateAttackDamage(knightAttacker, player, false, 0, enemySword));

            bool epOk = lowEnemyMultDmg >= 1 && highEnemyMultDmg >= lowEnemyMultDmg;
            if (!epOk)
                Debug.LogWarning($"[15I.1-Diag] Enemy->Player mitigation/EnemyDamage mismatch: lowDmg={lowEnemyMultDmg}, highDmg={highEnemyMultDmg}.");
            CustomSkillTestHarness.Assert(epOk,
                "15I.1: Enemy->Player custom armor mitigation, DamageMultiplierVsWeaponType & EnemyDamage scaling", ref passed, ref total, failures);

            // 15I.2: CanHitTargets + DamageVsTarget + DamageMultiplierVsTarget bypass on Daedric-gated Daedroth
            DaggerfallUnityItem slayerSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(slayerSword, MAT_15I_DAEDRA_SLAYER);
            EnemyEntity daedroth = Suite15_SvaCompatTests.CreateIsolatedEnemy(MobileTypes.Daedroth, DFCareer.EnemyGroups.Daedra, WeaponMaterialTypes.Daedric);
            daedroth.Stats.SetPermanentStatValue(DFCareer.Stats.Agility, 1);
            LiveCombatTestFixtures.SetPermissiveHitAc(daedroth);
            SvaLiveSettingsSnapshot.Apply(1f, 1f, 18, false, false, false, false, false);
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
                SvaLiveSettingsSnapshot.Apply(1f, 1f, 18, false, true, false, false, true);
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
            bool shieldOk = shieldHit.ArmorDmgMod >= 1 && defEvadeMod == -25;
            if (!shieldOk)
                Debug.LogWarning($"[15I.4-Diag] Shield/evasion check failed: armorDmgMod={shieldHit.ArmorDmgMod} (expected >= 1), defEvadeMod={defEvadeMod}/-25.");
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
            SvaLiveSettingsSnapshot.Apply(1f, 1f, 18, false, true, false, false, false);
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
            SvaLiveSettingsSnapshot.Apply(0.5f, 1f, 5, false, true, false, false, false);
            int vanLowSum = 0;
            int custLowSum = 0;
            for (int i = 0; i < 12; i++)
            {
                vanLowSum += FormulaHelper.CalculateAttackDamage(player, standardTarget, false, 0, vanillaIronSword);
                custLowSum += FormulaHelper.CalculateAttackDamage(player, standardTarget, false, 0, customSlayerSword);
            }
            SvaLiveSettingsSnapshot.Apply(3.0f, 1f, 40, false, true, false, false, false);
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
            SvaLiveSettingsSnapshot.Apply(1f, 1f, 18, false, false, false, false, false);
            DaggerfallUnityItem heavyCustomSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(heavyCustomSword, "csf_test_sva_high");
            CustomMaterialDefinition heavyDef = CustomMaterialRegistry.GetById("csf_test_sva_high");
            int unClampedAcc = SvaAttackPipeline.ComputeSvaWeaponMaterialToHit(heavyCustomSword, heavyDef);
            SvaLiveSettingsSnapshot.Apply(1f, 1f, 18, true, false, true, true, true);
            int clampedAcc = SvaAttackPipeline.ComputeSvaWeaponMaterialToHit(heavyCustomSword, heavyDef);
            bool togglesOk = unClampedAcc == -8 && clampedAcc == 0 && SvaReflectionCache.MaxDmgCrit && SvaReflectionCache.MonsterCriticals && SvaReflectionCache.SkilledPoison;
            if (!togglesOk)
                Debug.LogWarning($"[15J.3-Diag] MaterialsAccuracy/MaxDmgCrit toggle failed: unClamped={unClampedAcc}/-8, clamped={clampedAcc}/0.");
            CustomSkillTestHarness.Assert(togglesOk,
            "15J.3: SVA MaterialsAccuracy, MaxDmgCrit, MonsterCriticals & SkilledPoison toggles", ref passed, ref total, failures);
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
        }
        private static void CleanupSectionMaterials()
        {
            for (int i = 0; i < sectionMaterialIds.Length; i++)
                CustomMaterialRegistry.UnregisterMaterial(sectionMaterialIds[i]);
        }
    }
}