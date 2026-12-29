using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Utility;

namespace CustomSkillFramework
{
    /// <summary>
    /// Exhaustive regression test suite (<c>15A–15H</c>) verifying <c>SphincterVision Attacks!</c>
    /// (<c>SVA v2.9</c>) compatibility: fast-path routing, inverted accuracy, <c>MinMetalToHit</c>,
    /// <c>"Silver"</c> and Spriggan parity, custom armor/shield absorption &amp; dodge tiers,
    /// direct durability (<c>ConditionLossMultiplier</c>), <c>SkilledPoison</c>, global multipliers,
    /// neutralized placeholder career skill baselines, and single VCEH event firing.
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 15A.1   | Pure vanilla combat &amp; involvement gate     | HasCustomInvolvement=false on vanilla gear/career|
    /// | 15B.1   | ReverifyOverrides with SVA active          | Installs/chains FormulaHelper overrides cleanly   |
    /// | 15C.1   | Inverted accuracy &amp; SvaToHitModifier       | Dmg=1->+5, Dmg=5->-8 (or 0 if MaterialsAccuracy) |
    /// | 15D.1   | MinMetalToHit penalty on Iron-equiv weapon | Halves &amp; penalizes damage vs Mithril target      |
    /// | 15E.1   | Silver tag &amp; Spriggan Axe exemption        | +3 vs Undead; Axe deals full dmg to Spriggan     |
    /// | 15F.1   | Custom Leather/Plate armor &amp; shield math   | Leather=1 (93.75% dodge), Plate=3 (50% dodge)    |
    /// | 15G.1   | Direct SVA durability &amp; ConditionLossMult  | 0.0x loses 0 HP; 2.0x loses 2x SVA wear          |
    /// | 15H.1   | PlayerDamage, AlwaysHit, Poison, Skills &amp; VCEH| Scales dmg, enforces >=1, true placeholder &amp; 1 VCEH|
    /// | 15I.1-4 | CSF material features inside SVA pipeline  | Ward mult, CanHitTargets, AllowPoison &amp; Shield AR|
    /// | 15J.1-3 | SVA live &amp; simulated setting toggle matrix | AlwaysHit, PlayerDamage, EnemySkill &amp; MatAcc     |
    /// | 15K.1-2 | Optional Short Bow &amp; Improved Shields mods | Bow bounds, 5-part Tower Shield &amp; tier AR scaling|
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>


    /// </remarks>
    internal static class Suite15_SvaCompatTests
    {
        private const string MAT_SVA_LOW = "csf_test_sva_low";
        private const string MAT_SVA_HIGH = "csf_test_sva_high";
        private const string MAT_SVA_SILVER = "csf_test_sva_silver";
        private const string MAT_SVA_LEATHER = "csf_test_sva_leather";
        private const string MAT_SVA_PLATE = "csf_test_sva_plate";
        private const string MAT_SVA_ETERNAL = "csf_test_sva_eternal";
        private const string MAT_SVA_BRITTLE = "csf_test_sva_brittle";

        private static readonly string[] testMaterialIds =
        {
            MAT_SVA_LOW, MAT_SVA_HIGH, MAT_SVA_SILVER,
            MAT_SVA_LEATHER, MAT_SVA_PLATE, MAT_SVA_ETERNAL, MAT_SVA_BRITTLE
        };

        internal static SuiteOutcome Run()
        {
            int passed = 0;
            int total = 0;
            var failures = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return new SuiteOutcome { Name = "15. SVA Compat", Passed = 0, Total = 0, Failures = failures };

            int origLevel = player.Level;
            int origHp = player.CurrentHealth;
            int origMaxHp = player.MaxHealth;
            List<DFCareer.Skills> origPlaceholders = CharacterCreationStaging.ExportPlaceholderCareerSkills();
            DaggerfallUnityItem origChest = player.ItemEquipTable.GetItem(EquipSlots.ChestArmor);
            DaggerfallUnityItem origLeft = player.ItemEquipTable.GetItem(EquipSlots.LeftHand);

            bool prevSuppressPcao = PcaoReflectionCache.TestSuppressLiveMod;
            bool prevOverride = SvaReflectionCache.TestOverrideActive;
            float prevPlayerDmg = SvaReflectionCache.TestPlayerDamage;
            float prevEnemyDmg = SvaReflectionCache.TestEnemyDamage;
            bool prevAlwaysHit = SvaReflectionCache.TestAlwaysHit;
            bool prevMatAcc = SvaReflectionCache.TestMaterialsAccuracy;
            bool prevSkilledPoison = SvaReflectionCache.TestSkilledPoison;

            try
            {
                PcaoReflectionCache.TestSuppressLiveMod = true;
                player.MaxHealth = Mathf.Max(origMaxHp, 5000);
                player.CurrentHealth = player.MaxHealth;
                if (player.Level < 2)
                    player.Level = 2;

                RegisterSuite15Materials();
                SvaReflectionCache.TestOverrideActive = true;
                SvaReflectionCache.TestPlayerDamage = 1f;
                SvaReflectionCache.TestEnemyDamage = 1f;
                SvaReflectionCache.TestAlwaysHit = false;
                SvaReflectionCache.TestMaterialsAccuracy = false;
                SvaReflectionCache.TestSkilledPoison = false;

                RunSection15Ato15D(player, ref passed, ref total, failures);
                RunSection15Eto15H(player, origChest, origLeft, ref passed, ref total, failures);
                Suite15_SvaFeaturesAndTogglesTests.Run(player, origChest, origLeft, ref passed, ref total, failures);
            }

            catch (Exception ex)
            {
                CustomSkillTestHarness.RecordException("Suite15_SvaCompatTests", ex, ref total, failures);
            }
            finally
            {
                PcaoReflectionCache.TestSuppressLiveMod = prevSuppressPcao;
                SvaReflectionCache.TestOverrideActive = prevOverride;
                SvaReflectionCache.TestPlayerDamage = prevPlayerDmg;
                SvaReflectionCache.TestEnemyDamage = prevEnemyDmg;
                SvaReflectionCache.TestAlwaysHit = prevAlwaysHit;
                SvaReflectionCache.TestMaterialsAccuracy = prevMatAcc;
                SvaReflectionCache.TestSkilledPoison = prevSkilledPoison;
                CustomCombatEventHandlerCompat.ClearTestSubscribersForSelfTest();

                RestorePlayerEquipment(player, origChest, origLeft);
                CharacterCreationStaging.SetPlaceholderCareerSkills(origPlaceholders);
                PlaceholderSkillNeutralizer.NeutralizeAndRestorePlaceholderSkills(player);
                CleanupSuite15Materials();
                player.Level = origLevel;
                player.MaxHealth = origMaxHp;
                player.CurrentHealth = Mathf.Min(origHp, origMaxHp);
            }

            return new SuiteOutcome { Name = "15. SVA Compat", Passed = passed, Total = total, Failures = failures };
        }

        private static void RunSection15Ato15D(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            // 15A.1 & 15B.1: Involvement gate & override installation
            CharacterCreationStaging.SetPlaceholderCareerSkills(null);
            DaggerfallUnityItem vanillaSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            DaggerfallUnityItem customLowSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(customLowSword, MAT_SVA_LOW);

            EnemyEntity dummyEnemy = CreateIsolatedEnemy(MobileTypes.SkeletalWarrior, DFCareer.EnemyGroups.Undead, WeaponMaterialTypes.Iron);
            bool fastPathVanilla = !SvaCompatBridge.HasCustomInvolvement(player, dummyEnemy, vanillaSword);
            bool routesCustom = SvaCompatBridge.HasCustomInvolvement(player, dummyEnemy, customLowSword);
            SvaCompatBridge.ReverifyWrappers();
            CustomMaterialFormulaHooks.ReverifyOverrides();
            bool hooksInstalled = CustomMaterialFormulaHooks.AreOverridesInstalled;
            var profProbe = FormulaHelper.CalculateProficiencyModifiers(player, customLowSword);
            var racialProbe = FormulaHelper.CalculateRacialModifiers(player, customLowSword, player);
            bool tupleAdaptersOk = profProbe.toHitMod >= 0 && racialProbe.toHitMod >= 0;
            if (!fastPathVanilla || !routesCustom || !hooksInstalled || !tupleAdaptersOk)
                Debug.LogWarning($"[15A.1-Diag] SVA routing/hooks check failed: fastPathVanilla={fastPathVanilla}, routesCustom={routesCustom}, hooksInstalled={hooksInstalled}, tupleAdaptersOk={tupleAdaptersOk}.");
            CustomSkillTestHarness.Assert(fastPathVanilla && routesCustom && hooksInstalled && tupleAdaptersOk,
                "15A.1/15B.1: SVA fast-path involvement gate, FormulaHelper override installation, and ToHitAndDamageMods adaptation", ref passed, ref total, failures);

            // 15C.1: Inverted accuracy & SvaToHitModifier
            DaggerfallUnityItem customHighSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(customHighSword, MAT_SVA_HIGH);
            CustomMaterialDefinition lowDef = CustomMaterialRegistry.GetById(MAT_SVA_LOW);
            CustomMaterialDefinition highDef = CustomMaterialRegistry.GetById(MAT_SVA_HIGH);

            SvaReflectionCache.TestMaterialsAccuracy = false;
            int lowHit = SvaAttackPipeline.ComputeSvaWeaponMaterialToHit(customLowSword, lowDef);
            lowDef.DamageModifier = -1;
            int ironPenaltyTierHit = SvaAttackPipeline.ComputeSvaWeaponMaterialToHit(customLowSword, lowDef);
            lowDef.DamageModifier = 1;
            int highHitNeg = SvaAttackPipeline.ComputeSvaWeaponMaterialToHit(customHighSword, highDef);
            SvaReflectionCache.TestMaterialsAccuracy = true;
            int highHitClamped = SvaAttackPipeline.ComputeSvaWeaponMaterialToHit(customHighSword, highDef);
            highDef.SvaToHitModifier = 7;
            int explicitHit = SvaAttackPipeline.ComputeSvaWeaponMaterialToHit(customHighSword, highDef);
            highDef.SvaToHitModifier = null;
            SvaReflectionCache.TestMaterialsAccuracy = false;

            bool accOk = lowHit == 0 && ironPenaltyTierHit == 5 && highHitNeg == -8 && highHitClamped == 0 && explicitHit == 7;
            if (!accOk)
                Debug.LogWarning($"[15C.1-Diag] Inverted accuracy mismatch: lowHit={lowHit}/0, ironTierHit={ironPenaltyTierHit}/5, highHitNeg={highHitNeg}/-8, clamped={highHitClamped}/0, explicit={explicitHit}/7.");
            CustomSkillTestHarness.Assert(accOk,
                "15C.1: SVA inverted material accuracy curve and SvaToHitModifier override", ref passed, ref total, failures);

            // 15D.1: MinMetalToHit penalty on low-tier custom material
            EnemyEntity mithrilTarget = CreateIsolatedEnemy(MobileTypes.Daedroth, DFCareer.EnemyGroups.Daedra, WeaponMaterialTypes.Mithril);
            mithrilTarget.Stats.SetPermanentStatValue(DFCareer.Stats.Agility, 1);
            mithrilTarget.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 1);
            int maxPenalizedDmg = 0;
            for (int i = 0; i < 40; i++)
            {
                int d = FormulaHelper.CalculateAttackDamage(player, mithrilTarget, false, 0, customLowSword);
                if (d > maxPenalizedDmg)
                    maxPenalizedDmg = d;
            }
            // Iron(1) vs Mithril(5) -> penalty = (5 - 1) * 3 = 12 subtracted after halving -> <= 5
            bool minMetalOk = maxPenalizedDmg <= 5;
            if (!minMetalOk)
                Debug.LogWarning($"[15D.1-Diag] MinMetalToHit penalty too weak: maxPenalizedDmg={maxPenalizedDmg} (expected <= 5).");
            CustomSkillTestHarness.Assert(minMetalOk,
            "15D.1: SVA MinMetalToHit material-ineffective damage scaling on low-tier custom material", ref passed, ref total, failures);
        }
        private static void RunSection15Eto15H(
            PlayerEntity player,
            DaggerfallUnityItem origChest,
            DaggerfallUnityItem origLeft,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            // 15E.1: Silver tag & Spriggan Axe exemption
            DaggerfallUnityItem silverSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(silverSword, MAT_SVA_SILVER);
            DaggerfallUnityItem silverAxe = ItemBuilder.CreateWeapon(Weapons.Battle_Axe, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(silverAxe, MAT_SVA_SILVER);
            EnemyEntity spriggan = CreateIsolatedEnemy(MobileTypes.Spriggan, DFCareer.EnemyGroups.None, WeaponMaterialTypes.None);
            spriggan.Stats.SetPermanentStatValue(DFCareer.Stats.Agility, 1);
            LiveCombatTestFixtures.SetPermissiveHitAc(spriggan);
            int maxSwordSpriggan = 0;
            int maxAxeSpriggan = 0;
            for (int i = 0; i < 40; i++)
            {
                maxSwordSpriggan = Mathf.Max(maxSwordSpriggan, FormulaHelper.CalculateAttackDamage(player, spriggan, false, 0, silverSword));
                maxAxeSpriggan = Mathf.Max(maxAxeSpriggan, FormulaHelper.CalculateAttackDamage(player, spriggan, false, 0, silverAxe));
            }
            bool sprigganOk = maxAxeSpriggan > maxSwordSpriggan;
            if (!sprigganOk)
                Debug.LogWarning($"[15E.1-Diag] Spriggan Axe parity failed: maxAxe={maxAxeSpriggan}, maxSword={maxSwordSpriggan}.");
            CustomSkillTestHarness.Assert(sprigganOk,
            "15E.1: SVA Spriggan weapon resistance and custom Axe exemption", ref passed, ref total, failures);
            // 15F.1: Custom Leather vs Plate dodge scaling
            DaggerfallUnityItem leatherCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(leatherCuirass, MAT_SVA_LEATHER);
            DaggerfallUnityItem plateCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(plateCuirass, MAT_SVA_PLATE);
            player.ItemEquipTable.EquipItem(leatherCuirass, alwaysEquip: true);
            var leatherArmorHit = SvaDefenseAndSkillHelper.EvaluateArmorAndShield(player, (int)BodyParts.Chest, player);
            int leatherDodge = SvaDefenseAndSkillHelper.EvaluateSkillsToHit(player, player, leatherArmorHit.ArmorTypeMod);
            player.ItemEquipTable.EquipItem(plateCuirass, alwaysEquip: true);
            var plateArmorHit = SvaDefenseAndSkillHelper.EvaluateArmorAndShield(player, (int)BodyParts.Chest, player);
            int plateDodge = SvaDefenseAndSkillHelper.EvaluateSkillsToHit(player, player, plateArmorHit.ArmorTypeMod);
            bool armorClassOk = leatherArmorHit.ArmorTypeMod == 1 && plateArmorHit.ArmorTypeMod == 3 &&
            Math.Abs(leatherDodge) >= Math.Abs(plateDodge);
            if (!armorClassOk)
                Debug.LogWarning($"[15F.1-Diag] Armor type/dodge mismatch: leatherType={leatherArmorHit.ArmorTypeMod} (dodge={leatherDodge}), plateType={plateArmorHit.ArmorTypeMod} (dodge={plateDodge}).");
            CustomSkillTestHarness.Assert(armorClassOk,
            "15F.1: SVA custom Leather (1) vs Plate (3) armorTypeMod and dodge retention", ref passed, ref total, failures);
            // 15G.1: Direct SVA durability & ConditionLossMultiplier (0.0x vs 2.0x)
            DaggerfallUnityItem eternalSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(eternalSword, MAT_SVA_ETERNAL);
            DaggerfallUnityItem brittleSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(brittleSword, MAT_SVA_BRITTLE);
            int eternalCondBefore = eternalSword.currentCondition;
            int brittleCondBefore = brittleSword.currentCondition;
            EnemyEntity durabilityDummy = CreateIsolatedEnemy(MobileTypes.Daedroth, DFCareer.EnemyGroups.Daedra, WeaponMaterialTypes.Iron);
            durabilityDummy.Stats.SetPermanentStatValue(DFCareer.Stats.Agility, 1);
            durabilityDummy.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 1);
            LiveCombatTestFixtures.SetPermissiveHitAc(durabilityDummy);
            SvaReflectionCache.TestAlwaysHit = true;
            for (int i = 0; i < 10; i++)
            {
                FormulaHelper.CalculateAttackDamage(player, durabilityDummy, false, 0, eternalSword);
                FormulaHelper.CalculateAttackDamage(player, durabilityDummy, false, 0, brittleSword);
            }
            bool durabilityOk = eternalSword.currentCondition == eternalCondBefore &&
            brittleSword.currentCondition < brittleCondBefore;
            if (!durabilityOk)
                Debug.LogWarning($"[15G.1-Diag] Durability mismatch: eternal={eternalSword.currentCondition}/{eternalCondBefore}, brittle={brittleSword.currentCondition}/{brittleCondBefore}.");
            CustomSkillTestHarness.Assert(durabilityOk,
            "15G.1: Direct SVA equipment durability with ConditionLossMultiplier (0.0x vs 2.0x)", ref passed, ref total, failures);
            // 15H.1: PlayerDamage, AlwaysHit, Poison, Neutralized Placeholder Skills & Single VCEH Broadcast
            int vcehFireCount = 0;
            int vcehLastDmg = -1;
            CustomCombatEventHandlerCompat.SetTestSubscribersForSelfTest(
            (att, tgt, wep, part, dmg) => { vcehFireCount++; vcehLastDmg = dmg; },
            null);
            CharacterCreationStaging.SetPlaceholderCareerSkills(new[] { DFCareer.Skills.Dodging });
            PlaceholderSkillNeutralizer.NeutralizeAndRestorePlaceholderSkills(player);
            int trueDodging = SvaDefenseAndSkillHelper.GetTrueSkillValue(player, DFCareer.Skills.Dodging);
            SvaReflectionCache.TestPlayerDamage = 2.0f;
            SvaReflectionCache.TestAlwaysHit = true;
            silverSword.poisonType = Poisons.Nux_Vomica;
            int scaledDmg = FormulaHelper.CalculateAttackDamage(player, spriggan, false, 0, silverSword);
            SvaReflectionCache.TestPlayerDamage = 1.0f;
            SvaReflectionCache.TestAlwaysHit = false;
            bool section15HOk = trueDodging >= 5 && scaledDmg >= 1 && vcehFireCount == 1 && vcehLastDmg == scaledDmg;
            if (!section15HOk)
                Debug.LogWarning($"[15H.1-Diag] Section 15H mismatch: trueDodging={trueDodging}, scaledDmg={scaledDmg}, vcehCount={vcehFireCount}, vcehDmg={vcehLastDmg}.");
            CustomSkillTestHarness.Assert(section15HOk,
            "15H.1: PlayerDamage scaling, AlwaysHit, true placeholder skill baseline, and single VCEH broadcast", ref passed, ref total, failures);
            RestorePlayerEquipment(player, origChest, origLeft);
        }
        private static void RegisterSuite15Materials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_SVA_LOW,
                DisplayName = "SVA Low Alloy",
                EquivalentTier = WeaponMaterialTypes.Iron,
                DamageModifier = 1
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_SVA_HIGH,
                DisplayName = "SVA Heavy Alloy",
                EquivalentTier = WeaponMaterialTypes.Orcish,
                DamageModifier = 5
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_SVA_SILVER,
                DisplayName = "SVA Blessed Silver",
                EquivalentTier = WeaponMaterialTypes.Silver,
                DamageModifier = 2,
                Tags = new List<string> { CombatDomainKeys.MATERIAL_SILVER }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_SVA_LEATHER,
                DisplayName = "SVA Shadow Leather",
                ArmorRating = 6,
                VisualArmorTypes = new List<string> { CombatDomainKeys.ARMOR_VISUAL_LEATHER }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_SVA_PLATE,
                DisplayName = "SVA Heavy Plate",
                ArmorRating = 18,
                VisualArmorTypes = new List<string> { CombatDomainKeys.ARMOR_VISUAL_PLATE }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_SVA_ETERNAL,
                DisplayName = "SVA Eternal Alloy",
                DamageModifier = 30,
                SvaToHitModifier = 95,
                ConditionLossMultiplier = 0f
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_SVA_BRITTLE,
                DisplayName = "SVA Brittle Glass",
                DamageModifier = 30,
                SvaToHitModifier = 95,
                ConditionLossMultiplier = 2.0f
            });
        }
        private static void CleanupSuite15Materials()
        {
            for (int i = 0; i < testMaterialIds.Length; i++)
                CustomMaterialRegistry.UnregisterMaterial(testMaterialIds[i]);
        }
        internal static void RestorePlayerEquipment(PlayerEntity player, DaggerfallUnityItem origChest, DaggerfallUnityItem origLeft)
        {
            DaggerfallUnityItem curChest = player.ItemEquipTable.GetItem(EquipSlots.ChestArmor);
            if (curChest != null && curChest != origChest)
                player.ItemEquipTable.UnequipItem(curChest);
            if (origChest != null)
                player.ItemEquipTable.EquipItem(origChest, alwaysEquip: true);
            DaggerfallUnityItem curLeft = player.ItemEquipTable.GetItem(EquipSlots.LeftHand);
            if (curLeft != null && curLeft != origLeft)
                player.ItemEquipTable.UnequipItem(curLeft);
            if (origLeft != null)
                player.ItemEquipTable.EquipItem(origLeft, alwaysEquip: true);
        }
        internal static EnemyEntity CreateIsolatedEnemy(MobileTypes mobileType, DFCareer.EnemyGroups group, WeaponMaterialTypes minMetal)
        {
            var go = new GameObject("Suite15_TestEnemy");
            go.SetActive(false);
            var beh = go.AddComponent<DaggerfallEntityBehaviour>();
            var enemy = new EnemyEntity(beh);
            beh.Entity = enemy;
            int mobId = (int)mobileType;
            if (mobId >= 128)
            {
                enemy.SetEnemyCareer(new MobileEnemy
                {
                    ID = mobId,
                    MinMetalToHit = minMetal,
                    MinHealth = 500,
                    MaxHealth = 500,
                    Level = 5,
                    LootTableKey = string.Empty
                }, EntityTypes.EnemyClass);
            }
            else
            {
                enemy.SetEnemyCareer(EnemyBasics.Enemies[mobId], EntityTypes.EnemyMonster);
            }
            enemy.Level = 5;
            enemy.MaxHealth = 500;
            enemy.CurrentHealth = 500;
            enemy.MinMetalToHit = minMetal;
            var senses = go.GetComponent<EnemySenses>();
            if (senses != null)
            {
                senses.enabled = true;
                senses.Target = GameManager.Instance?.PlayerEntityBehaviour;
            }
            UnityEngine.Object.DestroyImmediate(go);
            return enemy;
        }
    }
}