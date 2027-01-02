using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests custom material combat offense and armor defense formulas across Sections 11D, 11E,
    /// 11F, 11G, 11I, 11J, 11M, 11Q, and 11U: tier penetration gates, target damage/evade bonuses,
    /// multi-piece stacking, weapon-only defense isolation, enemy armor sync, and weapon-type math.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Sections 11D-11G, 11I-11J, 11M, 11Q, 11U):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 11D.1   | Hitting Daedric-tier monster with Silver   | Blocked until CanHitTargets/Tiers/Ignore added   |
    /// | 11E.1   | Attacking Daedroth with target bonuses     | Sums Daedra (+8) + Daedroth (+4) = +12; no poison|
    /// | 11F.1   | Equipping Wardplate cuirass on player      | Improves Chest AC, counts 1 equipped &amp; fires hook|
    /// | 11F.2   | ShieldArmorRating=0 vs +4 &amp; artifact half  | Default 0 keeps vanilla shield AC; +4 adds +20   |
    /// | 11G.1   | Equipping 2 Wardplate pieces (MaxStack=11) | Clamps PerPiece DR at 11; HighestOnly yields 7   |
    /// | 11I.1   | Equipping weapon with defensive stats      | Weapon never leaks armor rating or DR to player  |
    /// | 11J.1   | Running repeated ReverifyOverrides &amp; rolls | Completes without recursion; clears temp buffers |
    /// | 11M.1   | Equipping Dreadplate (+15 AR) on enemy     | Syncs enemy Chest AC by -75 (-15 * 5) cleanly    |
    /// | 11M.2   | Syncing enemy with sibling MonoBehaviour   | Initializes EntityEffectManager without re-firing|
    /// |         | (BloodOverlay / EnemyMotor Start() guard)  | Start() on sibling components on enemy GameObject|
    /// | 11Q.1   | Enemy swinging custom +6 DamageModifier wep| Connects and deals positive damage over 25 rolls |
    /// | 11U.1   | Testing Warhammer/Mace/Bow/Polearm/Unarmed | Specific weapon types override broad categories  |
    /// | 11V.1   | Granular DamageMultiplierVsWeaponType &amp; Target| Flat DR/bonus applies first, then float mult    |
    /// | 11V.2   | Slot-weighted ElementalDamageMultiplier    | Cuirass 25% + Greaves 20% scales proportionally |
    /// | 11V.3   | Negative mult clamping &amp; save-fallback   | Negative clamps to 1.0f; float dicts round-trip |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite11_MaterialCombatDefenseTests
    {
        internal static void Run(
            PlayerEntity player,
            DaggerfallUnityItem origChest,
            DaggerfallUnityItem origLegs,
            DaggerfallUnityItem origRightHand,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            var dummyDaedra = Suite11_MaterialApiTests.CreateTestMonsterEntity(MobileTypes.Daedroth, DFCareer.EnemyGroups.Daedra, WeaponMaterialTypes.Daedric);
            var skeleton = Suite11_MaterialApiTests.CreateTestMonsterEntity(MobileTypes.SkeletalWarrior, DFCareer.EnemyGroups.Undead, WeaponMaterialTypes.Iron);
            var ctx = new MaterialLoadoutContext
            {
                Player = player,
                OrigChest = origChest,
                OrigLegs = origLegs,
                DummyDaedra = dummyDaedra,
                Skeleton = skeleton
            };

            RunSection11Dto11G(ctx, ref passed, ref total, failures);
            RunSection11Ito11Q(player, origRightHand, skeleton, ref passed, ref total, failures);
            RunSection11U(player, origChest, skeleton, ref passed, ref total, failures);
            RunSection11V(player, origChest, skeleton, ref passed, ref total, failures);
        }

        private static void RunSection11Dto11G(
            MaterialLoadoutContext ctx,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            // 11D.1: Material Tier Penetration & Target Immunity Gates
            CustomSkillFrameworkMod.LogTrace("[Suite11][11D] Testing EquivalentTier blocking and CanHitTargets/CanHitTiers/IgnoreMaterialCheck...");
            CustomMaterialDefinition silverEquiv = Suite11_MaterialCatalog.BuildSilverDaedrabane();
            bool blockedByTier = !CustomMaterialTargetResolver.CanMaterialHitTarget(silverEquiv, ctx.DummyDaedra);
            silverEquiv.CanHitTargets.Add(MonsterGroupNames.DAEDRA);
            bool allowedByGroup = CustomMaterialTargetResolver.CanMaterialHitTarget(silverEquiv, ctx.DummyDaedra);
            silverEquiv.CanHitTargets.Clear();
            silverEquiv.CanHitTiers.Add(WeaponMaterialTypes.Daedric);
            bool allowedByTierList = CustomMaterialTargetResolver.CanMaterialHitTarget(silverEquiv, ctx.DummyDaedra);
            silverEquiv.CanHitTiers.Clear();
            silverEquiv.IgnoreMaterialCheck = true;
            bool allowedByIgnore = CustomMaterialTargetResolver.CanMaterialHitTarget(silverEquiv, ctx.DummyDaedra);
            if (!blockedByTier || !allowedByGroup || !allowedByTierList || !allowedByIgnore)
                Debug.LogWarning($"[11D.1-Diag] Tier penetration gate mismatch: blocked={blockedByTier}, group={allowedByGroup}, tier={allowedByTierList}, ignore={allowedByIgnore}.");
            CustomSkillTestHarness.Assert(blockedByTier && allowedByGroup && allowedByTierList && allowedByIgnore,
                "11D.1: EquivalentTier blocking or CanHitTargets/CanHitTiers/IgnoreMaterialCheck gate failed", ref passed, ref total, failures);

            // 11E.1: Weapon Offensive Target Bonuses & AllowPoison = false
            CustomSkillFrameworkMod.LogTrace("[Suite11][11E] Testing DamageVsTarget, ToHitVsTarget, and AllowPoison=false...");
            Suite11_MaterialCatalog.RegisterOffensiveDaedrabane();
            CustomMaterialDefinition offMat = CustomMaterialRegistry.GetById(CustomSkillTestConstants.MAT_DAEDRABANE);
            int dmgBonus = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(offMat.DamageVsTarget, ctx.DummyDaedra);
            int hitBonus = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(offMat.ToHitVsTarget, ctx.DummyDaedra);
            DaggerfallUnityItem poisonedSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            poisonedSword.poisonType = (Poisons)1;
            CustomMaterialRegistry.ApplyMaterial(poisonedSword, CustomSkillTestConstants.MAT_DAEDRABANE);
            if (dmgBonus != 12 || hitBonus != 15 || poisonedSword.poisonType != Poisons.None)
                Debug.LogWarning($"[11E.1-Diag] Offensive target bonus mismatch: dmg={dmgBonus}/12, hit={hitBonus}/15, poison={poisonedSword.poisonType}.");
            CustomSkillTestHarness.Assert(dmgBonus == 12 && hitBonus == 15 && poisonedSword.poisonType == Poisons.None,
                $"11E.1: Expected dmgBonus=12 (got {dmgBonus}), hitBonus=15 (got {hitBonus}), poisonType=None (got {poisonedSword.poisonType})",
                ref passed, ref total, failures);

            RunArmorStackingChecks(ctx.Player, ctx.OrigChest, ctx.OrigLegs, ctx.Skeleton, ref passed, ref total, failures);
        }

        private static void RunArmorStackingChecks(
            PlayerEntity player,
            DaggerfallUnityItem origChest,
            DaggerfallUnityItem origLegs,
            EnemyEntity skeleton,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            // 11F.1 & 11G.1: Armor Rating Sync, Stacking & Lifecycle Callbacks
            CustomSkillFrameworkMod.LogTrace("[Suite11][11F/11G] Testing ArmorValues AC sync, stacking, MaxStackBonus, and callbacks...");
            bool equipFired = false;
            bool unequipFired = false;
            CustomMaterialDefinition wardMat = Suite11_MaterialCatalog.RegisterWardplateArmor(
                () => equipFired = true,
                () => unequipFired = true);

            if (origChest != null) player.ItemEquipTable.UnequipItem(origChest);
            if (origLegs != null) player.ItemEquipTable.UnequipItem(origLegs);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            int unarmoredChestAc = player.ArmorValues[(int)BodyParts.Chest];

            DaggerfallUnityItem tempCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(tempCuirass, CustomSkillTestConstants.MAT_WARDPLATE);
            player.ItemEquipTable.EquipItem(tempCuirass, alwaysEquip: true);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            int equippedChestAc = player.ArmorValues[(int)BodyParts.Chest];

            int eqCount = 0;
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_EQUIPPED_CUSTOM_MATERIALS, null, out Dictionary<string, int> equippedCounts);
            bool hasWardplateCount = equippedCounts != null && equippedCounts.TryGetValue(CustomSkillTestConstants.MAT_WARDPLATE, out eqCount) && eqCount == 1;
            bool chestAcSyncOk = PcaoCompatBridge.IsArmorHitFormulaActive ? (equippedChestAc == unarmoredChestAc) : (equippedChestAc < unarmoredChestAc);
            if (!equipFired || !chestAcSyncOk || !hasWardplateCount)
                Debug.LogWarning($"[11F.1-Diag] Equip sync failed: fired={equipFired}, ac={unarmoredChestAc}->{equippedChestAc}, pcao={PcaoCompatBridge.IsArmorHitFormulaActive}, count={eqCount}.");
            CustomSkillTestHarness.Assert(equipFired && chestAcSyncOk && hasWardplateCount,
                $"11F.1: Equip sync failed (equipFired={equipFired}, ac={unarmoredChestAc}->{equippedChestAc}, count={eqCount})",
                ref passed, ref total, failures);

            // 11F.2: ShieldArmorRating default (0 = vanilla shield only) vs explicit additive bonus & artifact halving
            DaggerfallUnityItem tempShield = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Kite_Shield, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(tempShield, CustomSkillTestConstants.MAT_WARDPLATE);
            int leftArmBeforeShield = player.ArmorValues[(int)BodyParts.LeftArm];
            wardMat.ShieldArmorRating = 0;
            player.ItemEquipTable.EquipItem(tempShield, alwaysEquip: true);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            int leftArmDefaultShield = player.ArmorValues[(int)BodyParts.LeftArm];

            player.ItemEquipTable.UnequipItem(tempShield);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            wardMat.ShieldArmorRating = 4;
            player.ItemEquipTable.EquipItem(tempShield, alwaysEquip: true);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            int leftArmBonusShield = player.ArmorValues[(int)BodyParts.LeftArm];

            bool shieldArtDeltaOk = CustomMaterialEntityArmorSync.TryComputeShieldArmorDelta(tempShield, wardMat, out _, out int normalShieldDelta);
            ushort prevShieldFlags = tempShield.flags;
            tempShield.flags |= 0x800; // IsArtifact
            CustomMaterialEntityArmorSync.TryComputeShieldArmorDelta(tempShield, wardMat, out _, out int artifactShieldDelta);
            tempShield.flags = prevShieldFlags;

            player.ItemEquipTable.UnequipItem(tempShield);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            int leftArmAfterShield = player.ArmorValues[(int)BodyParts.LeftArm];
            wardMat.ShieldArmorRating = 0;

            int expectedLeftArmBonusShield = PcaoCompatBridge.IsArmorHitFormulaActive ? leftArmBeforeShield : (leftArmBeforeShield - 20);
            bool shieldRatingOk = leftArmDefaultShield == leftArmBeforeShield &&
                leftArmBonusShield == expectedLeftArmBonusShield &&
                leftArmAfterShield == leftArmBeforeShield &&
                shieldArtDeltaOk && normalShieldDelta == 20 && artifactShieldDelta == 10;
            if (!shieldRatingOk)
                Debug.LogWarning($"[11F.2-Diag] ShieldArmorRating mismatch: before={leftArmBeforeShield}, defaultZero={leftArmDefaultShield}, bonusPlus4={leftArmBonusShield}, after={leftArmAfterShield}, normalDelta={normalShieldDelta}/20, artifactDelta={artifactShieldDelta}/10.");
            CustomSkillTestHarness.Assert(shieldRatingOk,
                "11F.2: ShieldArmorRating default-zero isolation, +4 additive bonus, and artifact halving failed",
                ref passed, ref total, failures);

            DaggerfallUnityItem tempGreaves = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Greaves, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(tempGreaves, CustomSkillTestConstants.MAT_WARDPLATE);
            player.ItemEquipTable.EquipItem(tempGreaves, alwaysEquip: true);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            int cappedDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest);
            int cappedToHitMod = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, skeleton, (int)BodyParts.Chest);
            int fireSaveBonus = CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire);
            int fireDr = CustomMaterialDefenseResolver.ComputeElementalDamageReduction(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire);
            float poisonMult = CustomMaterialDefenseResolver.ComputePoisonDurationMaterialMultiplier(player);
            wardMat.DefenseStackMode = DefenseStackMode.HighestOnly;
            int singleDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest);

            player.ItemEquipTable.UnequipItem(tempCuirass);
            player.ItemEquipTable.UnequipItem(tempGreaves);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            int restoredChestAc = player.ArmorValues[(int)BodyParts.Chest];

            bool stackAndRestoreOk = cappedDr == 11 && cappedToHitMod == -11 && singleDr == 7 &&
                fireSaveBonus == 11 && fireDr == 11 && Mathf.Approximately(poisonMult, 0.25f) &&
                unequipFired && restoredChestAc == unarmoredChestAc;
            if (!stackAndRestoreOk)
                Debug.LogWarning($"[11G.1-Diag] Stacking/restoration mismatch: dr={cappedDr}/11, toHit={cappedToHitMod}/-11, single={singleDr}/7, fireSave={fireSaveBonus}/11, fireDr={fireDr}/11, poisonMult={poisonMult}/0.25, unequipFired={unequipFired}, restoredAc={restoredChestAc}/{unarmoredChestAc}.");

            CustomSkillTestHarness.Assert(stackAndRestoreOk,
                "11G.1: Multi-piece defensive stacking, elemental/poison modifiers, or unequip restoration failed",
                ref passed, ref total, failures);
        }

        private static void RunSection11Ito11Q(
            PlayerEntity player,
            DaggerfallUnityItem origRightHand,
            EnemyEntity skeleton,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            // 11I.1 & 11J.1: Weapon-Only Defensive Isolation & Re-Entrant Formula Non-Recursion
            CustomSkillFrameworkMod.LogTrace("[Suite11][11I/11J] Testing hybrid weapon defensive isolation and FormulaHelper override non-recursion...");
            Suite11_MaterialCatalog.RegisterHybridAndEnemyMaterials();

            if (origRightHand != null) player.ItemEquipTable.UnequipItem(origRightHand);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            int acBeforeHybridWeapon = player.ArmorValues[(int)BodyParts.Chest];

            DaggerfallUnityItem tempHybridSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(tempHybridSword, CustomSkillTestConstants.MAT_HYBRID_ISOLATION);
            player.ItemEquipTable.EquipItem(tempHybridSword, alwaysEquip: true);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            int leakedDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest);
            int leakedHit = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, skeleton, (int)BodyParts.Chest);
            int leakedFireSave = CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire);
            int leakedFireDr = CustomMaterialDefenseResolver.ComputeElementalDamageReduction(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire);
            float leakedPoisonMult = CustomMaterialDefenseResolver.ComputePoisonDurationMaterialMultiplier(player);
            int acWithHybridWeapon = player.ArmorValues[(int)BodyParts.Chest];
            bool weaponIsolated =
                leakedDr == 0 && leakedHit == 0 && leakedFireSave == 0 && leakedFireDr == 0 &&
                Mathf.Approximately(leakedPoisonMult, 1.0f) && acWithHybridWeapon == acBeforeHybridWeapon;

            player.ItemEquipTable.UnequipItem(tempHybridSword);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            if (!weaponIsolated)
                Debug.LogWarning($"[11I.1-Diag] Hybrid weapon leaked defensive stats: dr={leakedDr}/0, hit={leakedHit}/0, fireSave={leakedFireSave}/0, fireDr={leakedFireDr}/0, poisonMult={leakedPoisonMult}/1.0, ac={acWithHybridWeapon}/{acBeforeHybridWeapon}.");

            CustomSkillTestHarness.Assert(weaponIsolated,
                "11I.1: Hybrid weapon leaked defensive stats onto player", ref passed, ref total, failures);

            // 11J.1: Re-entrant non-recursion
            CustomMaterialFormulaHooks.ReverifyOverrides();
            CustomMaterialFormulaHooks.EnsureOverridesInstalledForHud();
            CustomMaterialFormulaHooks.ReverifyOverrides();
            DaggerfallUnityItem plainIronSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            FormulaHelper.CalculateSuccessfulHit(skeleton, player, 50, (int)BodyParts.Chest);
            FormulaHelper.CalculateAttackDamage(player, skeleton, false, 100, plainIronSword);
            int postReverifyDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest);
            bool nonRecursiveOk = CustomMaterialFormulaHooks.AreOverridesInstalled && postReverifyDr == 0;
            if (!nonRecursiveOk)
                Debug.LogWarning($"[11J.1-Diag] ReverifyOverrides / formula non-recursion check failed: installed={CustomMaterialFormulaHooks.AreOverridesInstalled}, dr={postReverifyDr}/0.");

            CustomSkillTestHarness.Assert(nonRecursiveOk,
                "11J.1: ReverifyOverrides and formula non-recursion check failed", ref passed, ref total, failures);
            // 11M.1 & 11Q.1: Enemy Armor Sync & Enemy Custom Weapon Damage
            var testEnemy = Suite11_MaterialApiTests.CreateTestMonsterEntity(MobileTypes.SkeletalWarrior, DFCareer.EnemyGroups.Undead, WeaponMaterialTypes.Iron);
            int enemyAcBefore = testEnemy.ArmorValues[(int)BodyParts.Chest];
            DaggerfallUnityItem enemyCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(enemyCuirass, CustomSkillTestConstants.MAT_ENEMY_ARMOR);
            testEnemy.ItemEquipTable.EquipItem(enemyCuirass, alwaysEquip: true, playEquipSounds: false);
            bool enemySynced = CustomMaterialEntityArmorSync.SyncEnemyArmorValues(testEnemy);
            if (!enemySynced || testEnemy.ArmorValues[(int)BodyParts.Chest] != Mathf.Clamp(enemyAcBefore - 75, sbyte.MinValue, sbyte.MaxValue))
                Debug.LogWarning($"[11M.1-Diag] Enemy armor sync failed: synced={enemySynced}, ac={enemyAcBefore}->{testEnemy.ArmorValues[(int)BodyParts.Chest]}.");
            CustomSkillTestHarness.Assert(enemySynced && testEnemy.ArmorValues[(int)BodyParts.Chest] == Mathf.Clamp(enemyAcBefore - 75, sbyte.MinValue, sbyte.MaxValue),
            "11M.1: Enemy armor sync failed", ref passed, ref total, failures);

            RunEnemySiblingStartIsolationCheck(ref passed, ref total, failures);

            var helplessTarget = Suite11_MaterialApiTests.CreateTestMonsterEntity(MobileTypes.Rat, DFCareer.EnemyGroups.Animals, WeaponMaterialTypes.Iron);
            for (int i = 0; i < helplessTarget.ArmorValues.Length; i++) helplessTarget.ArmorValues[i] = 100;
            DaggerfallUnityItem customEnemyWep = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(customEnemyWep, CustomSkillTestConstants.MAT_ENEMY_ARMOR);
            int maxObservedEnemyDmg = 0;
            for (int attempt = 0; attempt < 25; attempt++)
            {
                int dmg = CustomMaterialCombatHooks.OnCalculateAttackDamage(testEnemy, helplessTarget, false, 100, customEnemyWep);
                if (dmg > maxObservedEnemyDmg) maxObservedEnemyDmg = dmg;
            }
            if (maxObservedEnemyDmg <= 0)
                Debug.LogWarning("[11Q.1-Diag] Enemy armed with custom weapon dealt 0 damage across 25 rolls.");
            CustomSkillTestHarness.Assert(maxObservedEnemyDmg > 0,
            "11Q.1: Enemy armed with custom-material weapon dealt 0 damage across 25 attempts", ref passed, ref total, failures);
        }
        private static void RunSection11U(
            PlayerEntity player,
            DaggerfallUnityItem origChest,
            EnemyEntity skeleton,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite11][11U] Testing DamageReductionVsWeaponType, DefenseToHitVsWeaponType, VsMaterial, and vanilla parity...");
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_MATERIAL, Suite11_MaterialCatalog.BuildWeaponTypeVulnPayload(), out bool wtRegOk);
            Suite11_MaterialCatalog.RegisterCustomPolearmWeaponMaterial();

            DaggerfallUnityItem tempCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(tempCuirass, CustomSkillTestConstants.MAT_WEAPONTYPE_VULN);
            player.ItemEquipTable.EquipItem(tempCuirass, alwaysEquip: true);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            try
            {
                DaggerfallUnityItem ironWarhammer = ItemBuilder.CreateWeapon(Weapons.Warhammer, WeaponMaterialTypes.Iron);
                DaggerfallUnityItem silverMace = ItemBuilder.CreateWeapon(Weapons.Mace, WeaponMaterialTypes.Silver);
                DaggerfallUnityItem ironLongsword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                DaggerfallUnityItem daedricBow = ItemBuilder.CreateWeapon(Weapons.Long_Bow, WeaponMaterialTypes.Daedric);
                DaggerfallUnityItem customPolearm = ItemBuilder.CreateWeapon(Weapons.Staff, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(customPolearm, CustomSkillTestConstants.MAT_CUSTOM_ATTACKER_WEP);

                int drWarhammer = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest, ironWarhammer);
                int hitWarhammer = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, skeleton, (int)BodyParts.Chest, ironWarhammer);
                int drSilverMace = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest, silverMace);
                int hitSilverMace = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, skeleton, (int)BodyParts.Chest, silverMace);
                int drLongsword = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest, ironLongsword);
                int drDaedricBow = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest, daedricBow);
                int hitDaedricBow = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, skeleton, (int)BodyParts.Chest, daedricBow);
                int drCustomPolearm = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest, customPolearm);
                int drUnarmed = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest, null);
                int hitUnarmed = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, skeleton, (int)BodyParts.Chest, null);
                int drUnarmoredLegs = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Legs, ironWarhammer);

                bool weaponTypeDefenseOk = wtRegOk &&
                    drWarhammer == -6 && hitWarhammer == 15 &&
                    drSilverMace == -5 && hitSilverMace == 5 &&
                    drLongsword == 1 &&
                    drDaedricBow == -1 && hitDaedricBow == -10 &&
                    drCustomPolearm == -9 &&
                    drUnarmed == 0 && hitUnarmed == -8 &&
                    drUnarmoredLegs == 0;
                if (!weaponTypeDefenseOk)
                    Debug.LogWarning($"[11U.1-Diag] WeaponType/Material defense mismatch: reg={wtRegOk}, wh={drWarhammer}/-6|{hitWarhammer}/15, mace={drSilverMace}/-5|{hitSilverMace}/5, sword={drLongsword}/1, bow={drDaedricBow}/-1|{hitDaedricBow}/-10, polearm={drCustomPolearm}/-9, unarmed={drUnarmed}/0|{hitUnarmed}/-8, legs={drUnarmoredLegs}/0.");

                CustomSkillTestHarness.Assert(weaponTypeDefenseOk,
                    $"11U.1: WeaponType/Material defense mismatch (wh={drWarhammer}/{hitWarhammer}, mace={drSilverMace}/{hitSilverMace}, sword={drLongsword}, bow={drDaedricBow}/{hitDaedricBow}, polearm={drCustomPolearm}, unarmed={drUnarmed}/{hitUnarmed}, legs={drUnarmoredLegs})",
                    ref passed, ref total, failures);
            }
            finally
            {
                player.ItemEquipTable.UnequipItem(tempCuirass);
                if (origChest != null) player.ItemEquipTable.EquipItem(origChest, alwaysEquip: true);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            }
        }

        private static void RunSection11V(
            PlayerEntity player,
            DaggerfallUnityItem origChest,
            EnemyEntity skeleton,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            const string matArmorId = "CSF.S11.11V.GranularArmor";
            const string matWepId = "CSF.S11.11V.GranularBaneWep";
            const string matNegId = "CSF.S11.11V.NegativeClampMat";

            var armorPayload = new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.MATERIAL_ID, matArmorId },
                { MaterialDefinitionKeys.DISPLAY_NAME, "11V Granular Armor" },
                { MaterialDefinitionKeys.DAMAGE_REDUCTION_VS_WEAPON_TYPE, new Dictionary<string, int> { { CombatDomainKeys.WEAPON_BLUNT, 2 } } },
                { MaterialDefinitionKeys.DAMAGE_MULTIPLIER_VS_WEAPON_TYPE, new Dictionary<string, float> { { CombatDomainKeys.WEAPON_BLUNT, 2.0f }, { CombatDomainKeys.WEAPON_PIERCING, 0.5f } } },
                { MaterialDefinitionKeys.ELEMENTAL_DAMAGE_REDUCTION, new Dictionary<string, int> { { CombatDomainKeys.ELEMENT_FIRE, 4 } } },
                { MaterialDefinitionKeys.ELEMENTAL_DAMAGE_MULTIPLIER, new Dictionary<string, float> { { CombatDomainKeys.ELEMENT_FIRE, 0.6f }, { CombatDomainKeys.SPELL_EFFECT_DRAIN_HEALTH, 0.0f } } },
                { MaterialDefinitionKeys.CONDITION_LOSS_MULTIPLIER, 1.0f },
                { MaterialDefinitionKeys.CONDITION_LOSS_MULTIPLIER_VS_ELEMENT, new Dictionary<string, float> { { CombatDomainKeys.ELEMENT_FIRE, 2.5f }, { CombatDomainKeys.ELEMENT_POISON, 0.25f } } }
            };
            var wepPayload = new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.MATERIAL_ID, matWepId },
                { MaterialDefinitionKeys.DISPLAY_NAME, "11V Bane Weapon" },
                { MaterialDefinitionKeys.DAMAGE_VS_TARGET, new Dictionary<string, int> { { MonsterGroupNames.UNDEAD, 4 } } },
                { MaterialDefinitionKeys.DAMAGE_MULTIPLIER_VS_TARGET, new Dictionary<string, float> { { MonsterGroupNames.UNDEAD, 1.5f }, { MonsterGroupNames.ANIMALS, 0.5f } } },
                { MaterialDefinitionKeys.CONDITION_LOSS_MULTIPLIER, 1.0f },
                { MaterialDefinitionKeys.WEAPON_CONDITION_LOSS_MULTIPLIER, 0.8f },
                { MaterialDefinitionKeys.CONDITION_LOSS_MULTIPLIER_VS_WEAPON_TYPE, new Dictionary<string, float> { { CombatDomainKeys.WEAPON_BLUNT, 2.0f }, { CombatDomainKeys.WEAPON_SLASHING, 0.5f } } }
            };
            var negPayload = new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.MATERIAL_ID, matNegId },
                { MaterialDefinitionKeys.DISPLAY_NAME, "11V Negative Clamp" },
                { MaterialDefinitionKeys.CONDITION_LOSS_MULTIPLIER, -2.0f },
                { MaterialDefinitionKeys.WEAPON_CONDITION_LOSS_MULTIPLIER, -1.5f },
                { MaterialDefinitionKeys.ARMOR_ENCHANTMENT_MULTIPLIER, -0.5f },
                { MaterialDefinitionKeys.DAMAGE_MULTIPLIER_VS_WEAPON_TYPE, new Dictionary<string, float> { { CombatDomainKeys.WEAPON_BLUNT, -3.0f } } }
            };

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_MATERIAL, armorPayload, out bool regArmorOk);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_MATERIAL, wepPayload, out bool regWepOk);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_MATERIAL, negPayload, out bool regNegOk);

            DaggerfallUnityItem cuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            DaggerfallUnityItem greaves = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Greaves, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(cuirass, matArmorId);
            CustomMaterialRegistry.ApplyMaterial(greaves, matArmorId);
            player.ItemEquipTable.EquipItem(cuirass, alwaysEquip: true);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            try
            {
                // 11V.1: Weapon-type & target multipliers
                DaggerfallUnityItem ironMace = ItemBuilder.CreateWeapon(Weapons.Mace, WeaponMaterialTypes.Iron);
                DaggerfallUnityItem ironDagger = ItemBuilder.CreateWeapon(Weapons.Dagger, WeaponMaterialTypes.Iron);
                float bluntMult = CustomMaterialMultiplierResolver.ComputeDefenderWeaponTypeDamageMultiplier(player, (int)BodyParts.Chest, ironMace);
                float pierceMult = CustomMaterialMultiplierResolver.ComputeDefenderWeaponTypeDamageMultiplier(player, (int)BodyParts.Chest, ironDagger);
                CustomMaterialDefinition baneDef = CustomMaterialRegistry.GetById(matWepId);
                float undeadMult = CustomMaterialMultiplierResolver.ResolveTargetDamageMultiplier(baneDef, skeleton);
                bool v1Ok = regArmorOk && regWepOk && Mathf.Approximately(bluntMult, 2.0f) && Mathf.Approximately(pierceMult, 0.5f) && Mathf.Approximately(undeadMult, 1.5f);
                if (!v1Ok)
                    Debug.LogWarning($"[11V.1-Diag] Multiplier mismatch: regArmor={regArmorOk}, regWep={regWepOk}, blunt={bluntMult}/2.0, pierce={pierceMult}/0.5, undead={undeadMult}/1.5.");
                CustomSkillTestHarness.Assert(v1Ok, "11V.1: Granular DamageMultiplierVsWeaponType / Target resolution failed", ref passed, ref total, failures);

                // 11V.2: Slot-weighted ElementalDamageMultiplier (Cuirass 25% of -0.4 = 0.90f; + Greaves 20% = 0.82f; 45% coverage Drain-Health 0.0x = 0.55f; HighestOnly = 0.0f)
                float fireOnePiece = CustomMaterialMultiplierResolver.ComputeElementalDamageMultiplier(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH);
                player.ItemEquipTable.EquipItem(greaves, alwaysEquip: true);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                float fireTwoPieces = CustomMaterialMultiplierResolver.ComputeElementalDamageMultiplier(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH);
                float drainPartialSet = CustomMaterialMultiplierResolver.ComputeElementalDamageMultiplier(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire, CombatDomainKeys.SPELL_EFFECT_DRAIN_HEALTH);
                CustomMaterialDefinition armorDef = CustomMaterialRegistry.GetById(matArmorId);
                armorDef.DefenseStackMode = DefenseStackMode.HighestOnly;
                float drainHighestOnly = CustomMaterialMultiplierResolver.ComputeElementalDamageMultiplier(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire, CombatDomainKeys.SPELL_EFFECT_DRAIN_HEALTH);
                armorDef.DefenseStackMode = DefenseStackMode.VanillaParity;
                bool v2Ok = Mathf.Approximately(fireOnePiece, 0.90f) && Mathf.Approximately(fireTwoPieces, 0.82f) &&
                    Mathf.Approximately(drainPartialSet, 0.55f) && Mathf.Approximately(drainHighestOnly, 0.0f);
                if (!v2Ok)
                    Debug.LogWarning($"[11V.2-Diag] Elemental slot-weighted mult mismatch: 1pc={fireOnePiece}/0.90, 2pc={fireTwoPieces}/0.82, drainPartial={drainPartialSet}/0.55, drainHighest={drainHighestOnly}/0.0.");
                CustomSkillTestHarness.Assert(v2Ok, "11V.2: Slot-weighted ElementalDamageMultiplier or EffectKey precedence failed", ref passed, ref total, failures);

                // 11V.3: Negative clamping to 1.0f + save-fallback dictionary round-trip
                CustomMaterialDefinition negDef = CustomMaterialRegistry.GetById(matNegId);
                bool clampedOk = regNegOk && negDef != null &&
                    Mathf.Approximately(negDef.ConditionLossMultiplier, 1.0f) &&
                    Mathf.Approximately(negDef.EffectiveWeaponConditionLossMultiplier, 1.0f) &&
                    Mathf.Approximately(negDef.EffectiveArmorEnchantmentMultiplier, 1.0f) &&
                    Mathf.Approximately(negDef.DamageMultiplierVsWeaponType[CombatDomainKeys.WEAPON_BLUNT], 1.0f);
                List<SerializedDefinitionFieldEntry> fallbackEntries = DefinitionFieldMapper<CustomMaterialDefinition>.ExportFallbackEntries(armorDef);
                var restoredDef = new CustomMaterialDefinition();
                DefinitionFieldMapper<CustomMaterialDefinition>.ApplyFallbackEntries(restoredDef, fallbackEntries);
                bool roundTripOk = restoredDef.DamageMultiplierVsWeaponType.TryGetValue(CombatDomainKeys.WEAPON_BLUNT, out float rtBlunt) &&
                    Mathf.Approximately(rtBlunt, 2.0f) &&
                    restoredDef.ConditionLossMultiplierVsElement.TryGetValue(CombatDomainKeys.ELEMENT_FIRE, out float rtFireWear) &&
                    Mathf.Approximately(rtFireWear, 2.5f);

                if (!clampedOk || !roundTripOk)
                    Debug.LogWarning($"[11V.3-Diag] Clamping or save-fallback round-trip failed: clampedOk={clampedOk}, roundTripOk={roundTripOk}.");
                CustomSkillTestHarness.Assert(clampedOk && roundTripOk, "11V.3: Negative multiplier clamping or save-fallback dictionary round-trip failed", ref passed, ref total, failures);
            }
            finally
            {
                player.ItemEquipTable.UnequipItem(cuirass);
                player.ItemEquipTable.UnequipItem(greaves);
                if (origChest != null) player.ItemEquipTable.EquipItem(origChest, alwaysEquip: true);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                CustomMaterialRegistry.UnregisterMaterial(matArmorId);
                CustomMaterialRegistry.UnregisterMaterial(matWepId);
                CustomMaterialRegistry.UnregisterMaterial(matNegId);
            }
        }

        /// <summary>
        /// 11M.2: Verifies that synchronizing custom-material armor and equipped effects on an
        /// <see cref="EnemyEntity"/> initializes <see cref="DaggerfallWorkshop.Game.MagicAndEffects.EntityEffectManager"/>
        /// without broadcasting <c>Start()</c> to sibling <see cref="MonoBehaviour"/> components on the
        /// enemy <see cref="GameObject"/> (such as <c>Blood N' Dirt</c>'s <c>BloodOverlay</c>).
        /// </summary>
        private static void RunEnemySiblingStartIsolationCheck(ref int passed, ref int total, List<string> failures)
        {
            var probeGo = new GameObject("CSF_Suite11_SiblingStartProbeEnemy");
            probeGo.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var beh = probeGo.AddComponent<DaggerfallEntityBehaviour>();
                beh.enabled = false;
                var effMgr = probeGo.AddComponent<DaggerfallWorkshop.Game.MagicAndEffects.EntityEffectManager>();
                var siblingProbe = probeGo.AddComponent<EnemySiblingStartProbe>();

                var enemy = new EnemyEntity(beh);
                beh.Entity = enemy;
                enemy.SetEnemyCareer(new MobileEnemy
                {
                    ID = (int)MobileTypes.SkeletalWarrior,
                    MinMetalToHit = WeaponMaterialTypes.Iron,
                    MinHealth = 40,
                    MaxHealth = 40,
                    Level = 1,
                    LootTableKey = string.Empty
                }, EntityTypes.EnemyMonster);

                DaggerfallUnityItem cuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(cuirass, CustomSkillTestConstants.MAT_ENEMY_ARMOR);
                enemy.ItemEquipTable.EquipItem(cuirass, alwaysEquip: true, playEquipSounds: false);

                // Ensure baseline Start() count is 1 before running enemy armor/effect sync
                if (siblingProbe.StartCallCount == 0)
                    siblingProbe.SimulateUnityStart();

                int startCallsBeforeSync = siblingProbe.StartCallCount;
                bool synced = CustomMaterialEntityArmorSync.SyncEnemyArmorValues(enemy);
                int startCallsAfterSync = siblingProbe.StartCallCount;
                bool effMgrPeered = ReferenceEquals(effMgr.EntityBehaviour, beh);

                bool siblingIsolatedOk = synced && effMgrPeered && startCallsBeforeSync == 1 && startCallsAfterSync == 1;
                if (!siblingIsolatedOk)
                {
                    Debug.LogWarning(
                        $"[11M.2-Diag] Sibling Start() isolation failed: synced={synced}, effMgrPeered={effMgrPeered}, " +
                        $"siblingStartCalls={startCallsBeforeSync}->{startCallsAfterSync} (expected 1->1).");
                }

                CustomSkillTestHarness.Assert(
                    siblingIsolatedOk,
                    "11M.2: SyncEnemyArmorValues must not re-invoke Start() on sibling MonoBehaviours attached to enemy GameObject",
                    ref passed,
                    ref total,
                    failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(probeGo);
            }
        }

        private sealed class EnemySiblingStartProbe : MonoBehaviour
        {
            public int StartCallCount { get; private set; }

            private void Start()
            {
                StartCallCount++;
            }

            public void SimulateUnityStart()
            {
                Start();
            }
        }
    }
}
