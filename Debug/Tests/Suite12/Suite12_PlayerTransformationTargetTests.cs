using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 12N: Live player transformation target-group verification across Mortal (<c>"Humanoid"</c>),
    /// Vampiric (<c>"Undead"</c>), and Lycanthropic (<c>"Humanoid"</c> in human &amp; beast forms) states,
    /// testing all 4 target-keyed modifiers (<c>DamageVsTarget</c>, <c>ToHitVsTarget</c>,
    /// <c>DamageReductionVsTarget</c>, <c>DefenseToHitVsTarget</c>) back-and-forth across <c>P-&gt;E</c>
    /// and <c>E-&gt;P</c>, including simultaneous opposing gear loadouts.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 12N.1   | Mortal Player ("Humanoid") back-and-forth matrix      | Humanoid slayer/ward active; Undead slayer/ward == 0
    /// 12N.2   | Vampire Player ("Undead") + simultaneous cross-gear   | Undead slayer/ward active on player; Humanoid == 0
    /// 12N.3   | Lycanthrope Player (human &amp; beast) + cure restoration | Stays "Humanoid" in both forms; Silver MinMetal in beast
    /// </code>
    /// </remarks>
    internal static class Suite12_PlayerTransformationTargetTests
    {
        private struct TransformationLoadout
        {
            public EnemyEntity Knight;
            public DaggerfallEntityBehaviour KnightBeh;
            public EnemyEntity Skeleton;
            public DaggerfallEntityBehaviour SkeletonBeh;
            public DaggerfallUnityItem HumSlayerWep;
            public DaggerfallUnityItem UndSlayerWep;
            public DaggerfallUnityItem DualSlayerWep;
            public DaggerfallUnityItem HumWardCuirass;
            public DaggerfallUnityItem UndWardHelm;
            public DaggerfallUnityItem DualWardCuirass;
            public DaggerfallUnityItem EnemyHumWardCuirass;
            public DaggerfallUnityItem EnemyUndWardHelm;
            public DaggerfallUnityItem EnemyDualWardCuirass;
        }

        /// <summary>
        /// Executes all Section 12N live player transformation target-group checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12N] Running Mortal / Vampire / Lycanthrope back-and-forth target-group tests...");

            EntityEffectManager playerEffMgr = GameManager.Instance?.PlayerEffectManager;
            if (playerEffMgr == null)
            {
                CustomSkillTestHarness.Assert(false, "12N.0: PlayerEffectManager is null.", ref passed, ref total, failures);
                return;
            }

            if (playerEffMgr.HasVampirism() || playerEffMgr.HasLycanthropy())
            {
                string activeGroup = EntityTargetClassificationHelper.ResolvePlayerTargetGroupKey();
                string expected = playerEffMgr.HasVampirism() ? MonsterGroupNames.UNDEAD : CombatDomainKeys.TARGET_HUMANOID;
                CustomSkillTestHarness.Assert(
                    string.Equals(activeGroup, expected, StringComparison.OrdinalIgnoreCase),
                    $"12N.0: Pre-existing transformed save resolved '{activeGroup}' instead of '{expected}'",
                    ref passed, ref total, failures);
                return;
            }

            Suite12_MaterialCatalog.RegisterTransformationMaterials();
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
            player.MaxHealth = Math.Max(player.MaxHealth, 3000);
            player.CurrentHealth = 3000;

            GameObject knightGo = LiveCombatTestFixtures.CreateLiveEnemy("CSF_S12_XformKnight", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 3000, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour knightBeh, out EnemyEntity knight);
            GameObject skelGo = LiveCombatTestFixtures.CreateLiveEnemy("CSF_S12_XformSkeleton", MobileTypes.SkeletalWarrior, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 3000, new Vector3(2f, 0f, 3f), out DaggerfallEntityBehaviour skelBeh, out EnemyEntity skeleton);

            try
            {
                knight.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
                knight.Stats.SetPermanentStatValue(DFCareer.Stats.Strength, 100);
                knight.Stats.SetPermanentStatValue(DFCareer.Stats.Agility, 100);
                knight.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 100);
                skeleton.SetEnemyCareer(new MobileEnemy { ID = (int)MobileTypes.SkeletalWarrior, MinMetalToHit = WeaponMaterialTypes.Iron, MinHealth = 3000, MaxHealth = 3000, MinDamage = 15, MaxDamage = 20, Level = 5, LootTableKey = string.Empty }, EntityTypes.EnemyMonster);
                skeleton.Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, 100);
                var loadout = new TransformationLoadout
                {
                    Knight = knight,
                    KnightBeh = knightBeh,
                    Skeleton = skeleton,
                    SkeletonBeh = skelBeh,
                    HumSlayerWep = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite12_MaterialCatalog.MAT_XFORM_HUM_SLAYER),
                    UndSlayerWep = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite12_MaterialCatalog.MAT_XFORM_UND_SLAYER),
                    DualSlayerWep = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Silver),
                    HumWardCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Cuirass, Suite12_MaterialCatalog.MAT_XFORM_HUM_WARD),
                    UndWardHelm = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Helm, Suite12_MaterialCatalog.MAT_XFORM_UND_WARD),
                    DualWardCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Cuirass, Suite12_MaterialCatalog.MAT_XFORM_DUAL_WARD),
                    EnemyHumWardCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite12_MaterialCatalog.MAT_XFORM_HUM_WARD),
                    EnemyUndWardHelm = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Helm, Suite12_MaterialCatalog.MAT_XFORM_UND_WARD),
                    EnemyDualWardCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite12_MaterialCatalog.MAT_XFORM_DUAL_WARD)
                };
                CustomMaterialRegistry.ApplyMaterial(loadout.DualSlayerWep, Suite12_MaterialCatalog.MAT_XFORM_DUAL_SLAYER);

                VerifyMortalBackAndForth(player, loadout, ref passed, ref total, failures);
                VerifyVampireBackAndForthAndCrossGear(player, playerEffMgr, loadout, ref passed, ref total, failures);
                VerifyLycanthropeAndCureRestoration(player, playerEffMgr, loadout, ref passed, ref total, failures);
            }
            finally
            {
                if (playerEffMgr.HasVampirism()) playerEffMgr.EndVampirism();
                if (playerEffMgr.HasLycanthropy()) playerEffMgr.EndLycanthropy();
                LiveCombatAssertionHelpers.FlushEffectManager(playerEffMgr, rounds: 2, secondsPerRound: 60);
                playerEffMgr.ClearSpellBundles();
                player.IsInBeastForm = false;
                player.MinMetalToHit = WeaponMaterialTypes.Iron;
                player.IsImmuneToDisease = false;
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                UnityEngine.Object.DestroyImmediate(knightGo);
                UnityEngine.Object.DestroyImmediate(skelGo);
            }
        }

        private static void VerifyMortalBackAndForth(PlayerEntity player, TransformationLoadout loadout, ref int passed, ref int total, List<string> failures)
        {
            bool ok = VerifyFullStateMatrix(player, loadout, expectPlayerUndead: false, out string detail);
            if (!ok)
                Debug.LogWarning($"[12N.1-Diag] Mortal ('Humanoid') back-and-forth matrix failed: {detail}");
            CustomSkillTestHarness.Assert(ok, $"12N.1: Mortal ('Humanoid') transformation matrix failed ({detail})", ref passed, ref total, failures);
        }

        private static void VerifyVampireBackAndForthAndCrossGear(PlayerEntity player, EntityEffectManager playerEffMgr, TransformationLoadout loadout, ref int passed, ref int total, List<string> failures)
        {
            var vampBundle = new EntityEffectBundle(new EffectBundleSettings
            {
                Version = EntityEffectBroker.CurrentSpellVersion,
                Name = "CSF_VampirismTest",
                BundleType = BundleTypes.Spell,
                TargetType = TargetTypes.CasterOnly,
                ElementType = ElementTypes.Magic,
                Effects = new EffectEntry[] { new EffectEntry(VampirismEffect.VampirismCurseKey, new EffectSettings()) }
            }, player.EntityBehaviour);
            playerEffMgr.AssignBundle(vampBundle, AssignBundleFlags.BypassSavingThrows);
            LiveCombatAssertionHelpers.FlushEffectManager(playerEffMgr, rounds: 1, secondsPerRound: 5);

            string detail = string.Empty;
            bool ok = playerEffMgr.HasVampirism() && VerifyFullStateMatrix(player, loadout, expectPlayerUndead: true, out detail);
            if (!ok)
                Debug.LogWarning($"[12N.2-Diag] Vampire ('Undead') back-and-forth matrix failed (hasVamp={playerEffMgr.HasVampirism()}): {detail}");

            CustomSkillTestHarness.Assert(ok, $"12N.2: Vampire ('Undead') transformation matrix failed (hasVamp={playerEffMgr.HasVampirism()}, {detail})", ref passed, ref total, failures);

            playerEffMgr.EndVampirism();
            playerEffMgr.ClearSpellBundles();
        }

        private static void VerifyLycanthropeAndCureRestoration(PlayerEntity player, EntityEffectManager playerEffMgr, TransformationLoadout loadout, ref int passed, ref int total, List<string> failures)
        {
            var lycanBundle = new EntityEffectBundle(new EffectBundleSettings
            {
                Version = EntityEffectBroker.CurrentSpellVersion,
                Name = "CSF_LycanthropyTest",
                BundleType = BundleTypes.Spell,
                TargetType = TargetTypes.CasterOnly,
                ElementType = ElementTypes.Magic,
                Effects = new EffectEntry[] { new EffectEntry(LycanthropyEffect.LycanthropyCurseKey, new EffectSettings()) }
            }, player.EntityBehaviour);
            playerEffMgr.AssignBundle(lycanBundle, AssignBundleFlags.BypassSavingThrows);
            LiveCombatAssertionHelpers.FlushEffectManager(playerEffMgr, rounds: 1, secondsPerRound: 5);

            string humanDetail = string.Empty;
            bool humanFormOk = playerEffMgr.HasLycanthropy() && VerifyFullStateMatrix(player, loadout, expectPlayerUndead: false, out humanDetail);

            IEntityEffect rawRacial = playerEffMgr.GetRacialOverrideEffect();
            var lycanRacial = rawRacial as LycanthropyEffect;
            lycanRacial?.MorphSelf(forceMorph: true);

            string beastDetail = string.Empty;
            bool beastFormOk = lycanRacial != null &&
                               lycanRacial.IsTransformed &&
                               VerifyFullStateMatrix(player, loadout, expectPlayerUndead: false, out beastDetail);
            if (!beastFormOk)
                Debug.LogWarning($"[12N.3-BeastDiag] hasLycan={playerEffMgr.HasLycanthropy()}, rawRacial={rawRacial?.GetType().Name ?? "null"}, isTransformed={lycanRacial?.IsTransformed}, inBeastForm={player.IsInBeastForm}, detail={beastDetail}");

            playerEffMgr.EndLycanthropy();
            LiveCombatAssertionHelpers.FlushEffectManager(playerEffMgr, rounds: 2, secondsPerRound: 60);
            playerEffMgr.ClearSpellBundles();
            player.IsInBeastForm = false;
            player.MinMetalToHit = WeaponMaterialTypes.Iron;
            player.IsImmuneToDisease = false;

            string curedDetail = string.Empty;
            bool curedOk = !playerEffMgr.HasLycanthropy() &&
                           !playerEffMgr.HasVampirism() &&
                           VerifyFullStateMatrix(player, loadout, expectPlayerUndead: false, out curedDetail);

            bool allOk = humanFormOk && beastFormOk && curedOk;
            if (!allOk)
                Debug.LogWarning($"[12N.3-Diag] Lycanthrope/Cure failed: human={humanFormOk} ({humanDetail}), beast={beastFormOk} ({beastDetail}), cured={curedOk} ({curedDetail})");

            CustomSkillTestHarness.Assert(
                allOk,
                $"12N.3: Lycanthrope (human/beast) & cure restoration failed (human={humanFormOk}, beast={beastFormOk}, cured={curedOk})",
                ref passed, ref total, failures);
        }

        private static bool VerifyFullStateMatrix(PlayerEntity player, TransformationLoadout loadout, bool expectPlayerUndead, out string detail)
        {
            detail = "OK";
            string expectedGroup = expectPlayerUndead ? MonsterGroupNames.UNDEAD : CombatDomainKeys.TARGET_HUMANOID;
            string actualGroup = EntityTargetClassificationHelper.ResolvePlayerTargetGroupKey();
            if (!string.Equals(actualGroup, expectedGroup, StringComparison.OrdinalIgnoreCase))
            {
                detail = $"ResolvePlayerTargetGroupKey='{actualGroup}' (expected '{expectedGroup}')";
                return false;
            }

            return VerifyEnemySlayerOffenseOnPlayer(player, loadout, expectPlayerUndead, out detail) &&
                   VerifyEnemyWardDefenseVsPlayer(player, loadout, expectPlayerUndead, out detail) &&
                   VerifyCrossGearAndLiveSwings(player, loadout, expectPlayerUndead, out detail);
        }

        private static bool VerifyEnemySlayerOffenseOnPlayer(PlayerEntity player, TransformationLoadout loadout, bool expectPlayerUndead, out string detail)
        {
            detail = "OK";
            CustomMaterialDefinition humWepDef = CustomMaterialRegistry.GetMaterialForItem(loadout.HumSlayerWep);
            CustomMaterialDefinition undWepDef = CustomMaterialRegistry.GetMaterialForItem(loadout.UndSlayerWep);
            CustomMaterialDefinition dualWepDef = CustomMaterialRegistry.GetMaterialForItem(loadout.DualSlayerWep);

            int humDmgOnPlayer = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(humWepDef?.DamageVsTarget, player);
            int humHitOnPlayer = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(humWepDef?.ToHitVsTarget, player);
            int undDmgOnPlayer = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(undWepDef?.DamageVsTarget, player);
            int undHitOnPlayer = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(undWepDef?.ToHitVsTarget, player);
            int dualDmgOnPlayer = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(dualWepDef?.DamageVsTarget, player);
            int dualHitOnPlayer = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(dualWepDef?.ToHitVsTarget, player);

            int expHumDmg = expectPlayerUndead ? 0 : 25;
            int expUndDmg = expectPlayerUndead ? 25 : 0;
            int expHumHit = expectPlayerUndead ? 0 : 45;
            int expUndHit = expectPlayerUndead ? 45 : 0;
            if (humDmgOnPlayer != expHumDmg || undDmgOnPlayer != expUndDmg || dualDmgOnPlayer != 25 ||
                humHitOnPlayer != expHumHit || undHitOnPlayer != expUndHit || dualHitOnPlayer != 45)
            {
                detail = $"E->P Slayer mismatch (hum={humDmgOnPlayer}/{expHumDmg}, und={undDmgOnPlayer}/{expUndDmg}, dual={dualDmgOnPlayer}/25)";
                return false;
            }
            return true;
        }

        private static bool VerifyEnemyWardDefenseVsPlayer(PlayerEntity player, TransformationLoadout loadout, bool expectPlayerUndead, out string detail)
        {
            detail = "OK";
            int drEnemyHum = ProbeEnemyArmorDrVsPlayer(player, loadout.Knight, loadout.EnemyHumWardCuirass);
            int hitEnemyHum = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(loadout.Knight, player, (int)BodyParts.Chest);
            int drEnemyUnd = ProbeEnemyArmorDrVsPlayer(player, loadout.Knight, loadout.EnemyUndWardHelm);
            int hitEnemyUnd = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(loadout.Knight, player, (int)BodyParts.Head);
            int drEnemyDual = ProbeEnemyArmorDrVsPlayer(player, loadout.Knight, loadout.EnemyDualWardCuirass);
            int drEnemyMixed = ProbeEnemyArmorTwoPieceDrVsPlayer(player, loadout.Knight, loadout.EnemyHumWardCuirass, loadout.EnemyUndWardHelm);

            int expEnemyHumDr = expectPlayerUndead ? 0 : 15;
            int expEnemyUndDr = expectPlayerUndead ? 15 : 0;
            int expEnemyHumHit = expectPlayerUndead ? 0 : -45;
            int expEnemyUndHit = expectPlayerUndead ? -45 : 0;
            if (drEnemyHum != expEnemyHumDr || drEnemyUnd != expEnemyUndDr || drEnemyDual != 15 || drEnemyMixed != 15 ||
                hitEnemyHum != expEnemyHumHit || hitEnemyUnd != expEnemyUndHit)
            {
                detail = $"P->E EnemyWard mismatch (humDr={drEnemyHum}/{expEnemyHumDr}, undDr={drEnemyUnd}/{expEnemyUndDr}, dualDr={drEnemyDual}/15, mixDr={drEnemyMixed}/15)";
                return false;
            }
            return true;
        }

        private static bool VerifyCrossGearAndLiveSwings(PlayerEntity player, TransformationLoadout loadout, bool expectPlayerUndead, out string detail)
        {
            detail = "OK";
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            player.ItemEquipTable.EquipItem(loadout.HumWardCuirass, alwaysEquip: true, playEquipSounds: false);
            player.ItemEquipTable.EquipItem(loadout.UndWardHelm, alwaysEquip: true, playEquipSounds: false);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            int playerDrVsKnight = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, loadout.Knight, (int)BodyParts.Chest);
            int playerDrVsSkel = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, loadout.Skeleton, (int)BodyParts.Chest);
            int playerEvadeVsKnight = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, loadout.Knight, (int)BodyParts.Chest);
            int playerEvadeVsSkel = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, loadout.Skeleton, (int)BodyParts.Chest);

            loadout.Knight.ItemEquipTable.Clear();
            loadout.Knight.ItemEquipTable.EquipItem(loadout.EnemyDualWardCuirass, alwaysEquip: true, playEquipSounds: false);
            loadout.Knight.ItemEquipTable.EquipItem(loadout.DualSlayerWep, alwaysEquip: true, playEquipSounds: false);
            LiveCombatTestFixtures.SetEnemyAwareOfAttacker(loadout.KnightBeh?.gameObject, player.EntityBehaviour);
            LiveCombatTestFixtures.SetPermissiveHitAc(loadout.Knight);
            LiveCombatTestFixtures.SetPermissiveHitAc(player);

            int liveP2EDmg = LiveCombatTestFixtures.ExecuteLiveSwing(player, loadout.KnightBeh, loadout.DualSlayerWep);
            int liveE2PDmg = LiveCombatTestFixtures.ExecuteLiveSwing(loadout.Knight, player.EntityBehaviour, loadout.DualSlayerWep);

            LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            loadout.Knight.ItemEquipTable.Clear();

            if (playerDrVsKnight != 15 || playerDrVsSkel != 15 || playerEvadeVsKnight != -45 || playerEvadeVsSkel != -45 || liveP2EDmg <= 0 || liveE2PDmg <= 0)
            {
                Debug.LogWarning($"[12N-CrossDiag] expectUndead={expectPlayerUndead}, playerMinMetal={player.MinMetalToHit}, wepNativeMat={loadout.DualSlayerWep.NativeMaterialValue}, playerAgi={player.Stats.LiveAgility}, playerLck={player.Stats.LiveLuck}, chestAc={player.ArmorValues[(int)BodyParts.Chest]}, p2e={liveP2EDmg}, e2p={liveE2PDmg}");
                detail = $"Cross-gear live check failed (pDrK={playerDrVsKnight}/15, pDrS={playerDrVsSkel}/15, p2e={liveP2EDmg}, e2p={liveE2PDmg})";
                return false;
            }
            return true;
        }

        private static int ProbeEnemyArmorDrVsPlayer(PlayerEntity player, EnemyEntity enemy, DaggerfallUnityItem piece)
        {
            enemy.ItemEquipTable.Clear();
            enemy.ItemEquipTable.EquipItem(piece, alwaysEquip: true, playEquipSounds: false);
            int slot = piece.TemplateIndex == (int)Armor.Helm ? (int)BodyParts.Head : (int)BodyParts.Chest;
            return CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(enemy, player, slot);
        }

        private static int ProbeEnemyArmorTwoPieceDrVsPlayer(PlayerEntity player, EnemyEntity enemy, DaggerfallUnityItem cuirass, DaggerfallUnityItem helm)
        {
            enemy.ItemEquipTable.Clear();
            enemy.ItemEquipTable.EquipItem(cuirass, alwaysEquip: true, playEquipSounds: false);
            enemy.ItemEquipTable.EquipItem(helm, alwaysEquip: true, playEquipSounds: false);
            return CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(enemy, player, (int)BodyParts.Chest);
        }
    }
}

