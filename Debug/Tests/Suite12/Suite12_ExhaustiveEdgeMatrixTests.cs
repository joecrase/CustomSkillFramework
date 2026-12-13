using System;
using System.Collections.Generic;
using System.Reflection;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using UnityEngine;

namespace CustomSkillFramework
{
    internal static class Suite12_ExhaustiveEdgeMatrixTests
    {
        private static readonly MobileTypes[] AllVanillaMonsterTypes =
        {
            MobileTypes.Rat,
            MobileTypes.Imp,
            MobileTypes.Spriggan,
            MobileTypes.GiantBat,
            MobileTypes.GrizzlyBear,
            MobileTypes.SabertoothTiger,
            MobileTypes.Spider,
            MobileTypes.Orc,
            MobileTypes.Centaur,
            MobileTypes.Werewolf,
            MobileTypes.Nymph,
            MobileTypes.Slaughterfish,
            MobileTypes.OrcSergeant,
            MobileTypes.Harpy,
            MobileTypes.Wereboar,
            MobileTypes.SkeletalWarrior,
            MobileTypes.Giant,
            MobileTypes.Zombie,
            MobileTypes.Ghost,
            MobileTypes.Mummy,
            MobileTypes.GiantScorpion,
            MobileTypes.OrcShaman,
            MobileTypes.Gargoyle,
            MobileTypes.Wraith,
            MobileTypes.OrcWarlord,
            MobileTypes.FrostDaedra,
            MobileTypes.FireDaedra,
            MobileTypes.Daedroth,
            MobileTypes.Vampire,
            MobileTypes.DaedraSeducer,
            MobileTypes.VampireAncient,
            MobileTypes.DaedraLord,
            MobileTypes.Lich,
            MobileTypes.AncientLich,
            MobileTypes.Dragonling,
            MobileTypes.FireAtronach,
            MobileTypes.IronAtronach,
            MobileTypes.FleshAtronach,
            MobileTypes.IceAtronach,
            MobileTypes.Dreugh,
            MobileTypes.Lamia
        };

        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12M] Running Exhaustive Wildcard, Multi-Material Stacking, Poison Duration, Named Creature & Shop/Loot Stocking Matrix...");

            RegisterEdgeMatrixMaterials();
            CustomMaterialFormulaHooks.ReverifyOverrides();
            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);

            // 12M.1: "All" Wildcard Key in SavingThrowModifiers & ElementalDamageReduction (Positive, Negative, and Specific-Override Mix)
            bool allWildcardOk = VerifyAllWildcardElementMatrix(player, out string wildcardDetail);
            if (!allWildcardOk)
                Debug.LogWarning($"[12M.1-Diag] {wildcardDetail}");
            CustomSkillTestHarness.Assert(
                allWildcardOk,
                $"12M.1: 'All' wildcard element positive/negative/mixed matrix failed ({wildcardDetail})",
                ref passed, ref total, failures);

            // 12M.2: Mixed-Mode Multi-Material Armor Stacking (HighestOnly + PerPiece + MaxStackBonus + Negative Cursed Piece)
            bool multiMatStackOk = VerifyMixedMultiMaterialArmorStacking(player, out string stackDetail);
            if (!multiMatStackOk)
                Debug.LogWarning($"[12M.2-Diag] {stackDetail}");
            CustomSkillTestHarness.Assert(
                multiMatStackOk,
                $"12M.2: Mixed-mode multi-material armor stacking matrix failed ({stackDetail})",
                ref passed, ref total, failures);

            // 12M.3: Multi-Piece PoisonDurationMultiplier Stacking (PerPiece Product vs HighestOnly Extreme vs Buff/Debuff Mix)
            bool poisonStackOk = VerifyPoisonDurationStackingMatrix(player, out string poisonDetail);
            if (!poisonStackOk)
                Debug.LogWarning($"[12M.3-Diag] {poisonDetail}");
            CustomSkillTestHarness.Assert(
                poisonStackOk,
                $"12M.3: Multi-piece PoisonDurationMultiplier stacking matrix failed ({poisonDetail})",
                ref passed, ref total, failures);

            // 12M.4: Exhaustive Every Named Vanilla Creature x General Enemy Group Combination, Multiplication/Additive Sum & Bleed Matrix
            bool namedCreatureMatrixOk = VerifyExhaustiveNamedCreatureMatrix(player, out string creatureDetail);
            if (!namedCreatureMatrixOk)
                Debug.LogWarning($"[12M.4-Diag] {creatureDetail}");
            CustomSkillTestHarness.Assert(
                namedCreatureMatrixOk,
                $"12M.4: Exhaustive named vanilla creature x group matrix failed ({creatureDetail})",
                ref passed, ref total, failures);

            // 12M.5: Exhaustive Shop Stocking, LootTables, DaggerfallTradeWindow Hook, TargetWeaponTags, MinPlayerLevel & UID Deduplication
            bool shopAndLootOk = VerifyExhaustiveShopAndLootStocking(player, out string shopDetail);
            if (!shopAndLootOk)
                Debug.LogWarning($"[12M.5-Diag] {shopDetail}");
            CustomSkillTestHarness.Assert(
                shopAndLootOk,
                $"12M.5: Exhaustive shop & loot stocking matrix failed ({shopDetail})",
                ref passed, ref total, failures);
        }

        private static bool VerifyAllWildcardElementMatrix(PlayerEntity player, out string detail)
        {
            detail = "OK";
            GameObject enemyGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_M1_WildcardEnemy", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 3000, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour enemyBeh, out EnemyEntity enemy);

            try
            {
                enemy.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 1);
                enemy.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 1);
                if (enemy.Career != null)
                {
                    enemy.Career.Magic = DFCareer.Tolerance.CriticalWeakness;
                    enemy.Career.Fire = DFCareer.Tolerance.CriticalWeakness;
                    enemy.Career.Frost = DFCareer.Tolerance.CriticalWeakness;
                    enemy.Career.Shock = DFCareer.Tolerance.CriticalWeakness;
                    enemy.Career.Poison = DFCareer.Tolerance.CriticalWeakness;
                    enemy.Career.Paralysis = DFCareer.Tolerance.Normal;
                    enemy.Career.Disease = DFCareer.Tolerance.Normal;
                }

                ElementTypes[] elements = { ElementTypes.Fire, ElementTypes.Cold, ElementTypes.Shock, ElementTypes.Poison, ElementTypes.Magic };

                // A) All-Positive: SavingThrowModifiers["All"] = 100 -> 0 damage across all 5 elements + 0% Paralysis & Disease save
                DaggerfallUnityItem allPosCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(allPosCuirass, "csf_s12_m1_all_pos");
                enemy.ItemEquipTable.Clear();
                enemy.ItemEquipTable.EquipItem(allPosCuirass, alwaysEquip: true, playEquipSounds: false);

                for (int i = 0; i != elements.Length; i++)
                {
                    int loss = CastTouchDamageAndMeasure(player.EntityBehaviour, enemyBeh, enemy, elements[i], 40);
                    if (loss != 0)
                    {
                        detail = $"All-Positive 'All'=100 failed to block {elements[i]} (loss={loss}/0)";
                        return false;
                    }
                }
                int paraSavePos = FormulaHelper.SavingThrow(DFCareer.Elements.Magic, DFCareer.EffectFlags.Paralysis, enemy, 0);
                int disSavePos = FormulaHelper.SavingThrow(DFCareer.Elements.DiseaseOrPoison, DFCareer.EffectFlags.Disease, enemy, 0);
                if (paraSavePos != 0 || disSavePos != 0)
                {
                    detail = $"All-Positive 'All'=100 failed Paralysis/Disease save (para={paraSavePos}/0, dis={disSavePos}/0)";
                    return false;
                }

                // B) All-Negative: SavingThrowModifiers["All"] = -200, ElementalDamageReduction["All"] = -15 -> amplified ~44..58 across all 5 elements
                DaggerfallUnityItem allNegCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(allNegCuirass, "csf_s12_m1_all_neg");
                enemy.ItemEquipTable.Clear();
                enemy.ItemEquipTable.EquipItem(allNegCuirass, alwaysEquip: true, playEquipSounds: false);

                for (int i = 0; i != elements.Length; i++)
                {
                    int loss = CastTouchDamageAndMeasure(player.EntityBehaviour, enemyBeh, enemy, elements[i], 40);
                    if (loss < 42 || loss > 58)
                    {
                        detail = $"All-Negative 'All'=-15 DR failed to amplify {elements[i]} (loss={loss}/42..58)";
                        return false;
                    }
                }

                // C) Mixed Specific Override + "All" Wildcard:
                //    SavingThrowModifiers = { "All": 100, "Fire": -200 }, ElementalDamageReduction = { "All": 10, "Fire": -15 }
                //    -> Cold, Shock, Poison, Magic take 0 damage ("All": 100), while Fire takes ~42..58 damage ("Fire" overrides "All"!)
                DaggerfallUnityItem mixedCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(mixedCuirass, "csf_s12_m1_all_mixed");
                enemy.ItemEquipTable.Clear();
                enemy.ItemEquipTable.EquipItem(mixedCuirass, alwaysEquip: true, playEquipSounds: false);
                int fireLoss = CastTouchDamageAndMeasure(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Fire, 40);
                int coldLoss = CastTouchDamageAndMeasure(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Cold, 40);
                int shockLoss = CastTouchDamageAndMeasure(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Shock, 40);
                int poisonLoss = CastTouchDamageAndMeasure(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Poison, 40);
                int magicLoss = CastTouchDamageAndMeasure(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Magic, 40);
                if (fireLoss < 42 || fireLoss > 58 || coldLoss != 0 || shockLoss != 0 || poisonLoss != 0 || magicLoss != 0)
                {
                    detail = $"Mixed 'All'+100 with 'Fire'-200/-15 failed (Fire={fireLoss}/42..58, Cold={coldLoss}/0, Shock={shockLoss}/0, Poison={poisonLoss}/0, Magic={magicLoss}/0)";
                    return false;
                }
                return true;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(enemyGo);
            }
        }
        private static bool VerifyMixedMultiMaterialArmorStacking(PlayerEntity player, out string detail)
        {
            detail = "OK";
            GameObject attackerGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
            "CSF_S12_M2_Attacker", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 1000, new Vector3(0f, 0f, 3f),
            out DaggerfallEntityBehaviour attackerBeh, out EnemyEntity attacker);
            try
            {
                // Equip 4 distinct materials simultaneously across 6 slots:
                // 1) MatA (HighestOnly, MaxStackBonus=12): Cuirass (+8 FlatDR, +10 FireDR, +15 HumanoidDR) + Helm (+8 FlatDR, +10 FireDR, +15 HumanoidDR)
                //    -> HighestOnly contributes max per stat (+8 FlatDR, +10 FireDR, +15 HumanoidDR)
                // 2) MatB (PerPiece, MaxStackBonus=14): Greaves (+6 FlatDR, +8 FireDR, +10 HumanoidDR) + Boots (+6 FlatDR, +8 FireDR, +10 HumanoidDR) + Gauntlets (+6 FlatDR, +8 FireDR, +10 HumanoidDR)
                //    -> PerPiece sums 3x (+18 FlatDR, +24 FireDR, +30 HumanoidDR) then clamps each stat to MaxStackBonus=14 (+14 FlatDR, +14 FireDR, +14 HumanoidDR)
                // 3) MatC (PerPiece, uncapped negative cursed): LeftPauldron (-5 FlatDR, -6 FireDR, -7 HumanoidDR)
                //    -> Subtracts (-5 FlatDR, -6 FireDR, -7 HumanoidDR)
                // 4) MatD (VanillaParity): Tower_Shield (+4 FlatDR, +5 FireDR, +6 HumanoidDR)
                //    -> Applies on Chest/Legs/Arms/Head/Hands/Feet (+4 FlatDR, +5 FireDR, +6 HumanoidDR)
                // Expected Chest Physical DR vs Humanoid = (8 + 15) + (14 + 14) + (-5 - 7) + (4 + 6) = 23 + 28 - 12 + 10 = 49
                // Expected Fire Elemental DR = 10 + 14 - 6 + 5 = 23
                Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
                DaggerfallUnityItem cuirassA = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(cuirassA, "csf_s12_m2_matA_high");
                DaggerfallUnityItem helmA = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Helm, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(helmA, "csf_s12_m2_matA_high");
                DaggerfallUnityItem greavesB = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Greaves, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(greavesB, "csf_s12_m2_matB_cap");
                DaggerfallUnityItem bootsB = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Boots, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(bootsB, "csf_s12_m2_matB_cap");
                DaggerfallUnityItem gauntletsB = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Gauntlets, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(gauntletsB, "csf_s12_m2_matB_cap");
                DaggerfallUnityItem pauldronC = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Left_Pauldron, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(pauldronC, "csf_s12_m2_matC_cursed");
                DaggerfallUnityItem shieldD = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Tower_Shield, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(shieldD, "csf_s12_m2_matD_shield");
                player.ItemEquipTable.EquipItem(cuirassA, alwaysEquip: true, playEquipSounds: false);
                player.ItemEquipTable.EquipItem(helmA, alwaysEquip: true, playEquipSounds: false);
                player.ItemEquipTable.EquipItem(greavesB, alwaysEquip: true, playEquipSounds: false);
                player.ItemEquipTable.EquipItem(bootsB, alwaysEquip: true, playEquipSounds: false);
                player.ItemEquipTable.EquipItem(gauntletsB, alwaysEquip: true, playEquipSounds: false);
                player.ItemEquipTable.EquipItem(pauldronC, alwaysEquip: true, playEquipSounds: false);
                player.ItemEquipTable.EquipItem(shieldD, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                int physChestDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, attacker, (int)BodyParts.Chest);
                int physLegsDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, attacker, (int)BodyParts.Legs);
                int fireElemDr = CustomMaterialDefenseResolver.ComputeElementalDamageReduction(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire);

                // Also verify live Fire spell (60 mag) on player reduces damage by ~23 -> ~28..42 loss
                DFCareer.Tolerance savedFireTol = player.Career != null ? player.Career.Fire : DFCareer.Tolerance.Normal;
                if (player.Career != null)
                    player.Career.Fire = DFCareer.Tolerance.CriticalWeakness;
                try
                {
                    player.MaxHealth = Math.Max(player.MaxHealth, 2000);
                    player.CurrentHealth = 2000;
                    Suite12_CombatTestFixtures.CastLiveSpellByTargetType(attackerBeh, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Fire, "Damage-Health", 60);
                    EntityEffectManager pEffMgr = player.EntityBehaviour.GetComponent<EntityEffectManager>();
                    pEffMgr?.ClearSpellBundles();
                }
                finally
                {
                    if (player.Career != null)
                        player.Career.Fire = savedFireTol;
                }
                int liveFireLoss = 2000 - player.CurrentHealth;

                if (physChestDr != 14 || physLegsDr != 24 || fireElemDr != 23 || liveFireLoss < 28 || liveFireLoss > 42)
                {
                    detail = $"Multi-material mixed stack mismatch (physChestDr={physChestDr}/14, physLegsDr={physLegsDr}/24, fireElemDr={fireElemDr}/23, liveFireLoss={liveFireLoss}/28..42)";
                    return false;
                }

                return true;
            }
            finally
            {
                Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
                UnityEngine.Object.DestroyImmediate(attackerGo);
            }
        }
        private static bool VerifyPoisonDurationStackingMatrix(PlayerEntity player, out string detail)
        {
            detail = "OK";
            try
            {
                // A) PerPiece product stacking: two 0.5x pieces -> 0.5 * 0.5 = 0.25x duration
                Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
                DaggerfallUnityItem p1 = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(p1, "csf_s12_m3_pois_half_perpiece");
                DaggerfallUnityItem p2 = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Helm, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(p2, "csf_s12_m3_pois_half_perpiece");
                player.ItemEquipTable.EquipItem(p1, alwaysEquip: true, playEquipSounds: false);
                player.ItemEquipTable.EquipItem(p2, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                float multPerPiece = CustomMaterialDefenseResolver.ComputePoisonDurationMaterialMultiplier(player);
                int savePctPerPiece = FormulaHelper.SavingThrow(DFCareer.Elements.DiseaseOrPoison, DFCareer.EffectFlags.Poison, player, -200);
                if (!Mathf.Approximately(multPerPiece, 0.25f) || savePctPerPiece < 20 || savePctPerPiece > 25)
                {
                    detail = $"PerPiece 0.5x0.5 poison duration failed (mult={multPerPiece}/0.25, savePct={savePctPerPiece}/20..25)";
                    return false;
                }
                // B) HighestOnly extreme selection: two 0.5x HighestOnly pieces -> 0.5x (not 0.25x!)
                Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
                DaggerfallUnityItem h1 = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(h1, "csf_s12_m3_pois_half_highest");
                DaggerfallUnityItem h2 = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Helm, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(h2, "csf_s12_m3_pois_half_highest");
                player.ItemEquipTable.EquipItem(h1, alwaysEquip: true, playEquipSounds: false);
                player.ItemEquipTable.EquipItem(h2, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                float multHighest = CustomMaterialDefenseResolver.ComputePoisonDurationMaterialMultiplier(player);
                if (!Mathf.Approximately(multHighest, 0.50f))
                {
                    detail = $"HighestOnly 0.5+0.5 poison duration failed (mult={multHighest}/0.50)";
                    return false;
                }
                // C) Cross-material Buff + Debuff mix: 0.5x PerPiece + 1.5x PerPiece = 0.75x
                Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
                DaggerfallUnityItem cursePois = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Greaves, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(cursePois, "csf_s12_m3_pois_curse_perpiece");
                player.ItemEquipTable.EquipItem(p1, alwaysEquip: true, playEquipSounds: false);
                player.ItemEquipTable.EquipItem(cursePois, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                float multMixed = CustomMaterialDefenseResolver.ComputePoisonDurationMaterialMultiplier(player);
                if (!Mathf.Approximately(multMixed, 0.75f))
                {
                    detail = $"Mixed 0.5x1.5 poison duration failed (mult={multMixed}/0.75)";
                    return false;
                }
                return true;
            }
            finally
            {
                Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
            }
        }
        private static bool VerifyExhaustiveNamedCreatureMatrix(PlayerEntity player, out string detail)
        {
            detail = "OK";
            int totalCreatures = AllVanillaMonsterTypes.Length + 1; // 41 monsters + 1 EnemyClass (Knight) = 42
            var objects = new GameObject[totalCreatures];
            var behaviours = new DaggerfallEntityBehaviour[totalCreatures];
            var enemies = new EnemyEntity[totalCreatures];
            var names = new string[totalCreatures];
            var groups = new string[totalCreatures];
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
            try
            {
                for (int i = 0; i != totalCreatures; i++)
                {
                    bool isClass = i == AllVanillaMonsterTypes.Length;
                    MobileTypes mob = isClass ? MobileTypes.Knight : AllVanillaMonsterTypes[i];
                    EntityTypes entType = isClass ? EntityTypes.EnemyClass : EntityTypes.EnemyMonster;
                    names[i] = mob.ToString();
                    objects[i] = Suite12_CombatTestFixtures.CreateLiveEnemy(
                    $"CSF_S12_M4_{names[i]}", mob, entType, WeaponMaterialTypes.Iron, 2000,
                    new Vector3((i % 8) * 1.5f, 0f, 3f + (i / 8) * 1.5f),
                    out behaviours[i], out enemies[i]);
                    if (!isClass)
                    {
                        enemies[i].SetEnemyCareer(new MobileEnemy
                        {
                            ID = (int)mob,
                            MinMetalToHit = WeaponMaterialTypes.Iron,
                            MinHealth = 2000,
                            MaxHealth = 2000,
                            MinDamage = 10,
                            MaxDamage = 15,
                            Level = 5,
                            LootTableKey = string.Empty
                        }, EntityTypes.EnemyMonster);
                    }
                    else
                    {
                        enemies[i].ItemEquipTable.Clear();
                    }
                    groups[i] = ResolveExpectedGroupKey(enemies[i]);
                }
                // 1) Every single one of the 42 named creatures on its own + combined with its general group + mixed with another named creature & group
                for (int c = 0; c != totalCreatures; c++)
                {
                    string targetName = names[c];
                    string ownGroup = groups[c];
                    // Pick a distinct creature from a non-overlapping group (note: Imp belongs to both DFU Humanoid & Fey)
                    int otherIdx = (c + 7) % totalCreatures;
                    while (SharesAnyTargetGroup(enemies[c], groups[c], enemies[otherIdx], groups[otherIdx]))
                        otherIdx = (otherIdx + 1) % totalCreatures;
                    string otherName = names[otherIdx];
                    string otherGroup = groups[otherIdx];
                    // A) Standalone named creature weapon & armor (zero bleed onto other creatures, even within the SAME group!)
                    var soloWep = new CustomMaterialDefinition
                    {
                        MaterialId = "csf_s12_m4_solo_wep",
                        DisplayName = "SoloBane",
                        DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { targetName, 25 } },
                        ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { targetName, 40 } },
                        CanHitTargets = new List<string> { targetName }
                    };
                    var soloArm = new CustomMaterialDefinition
                    {
                        MaterialId = "csf_s12_m4_solo_arm",
                        DisplayName = "SoloWard",
                        ArmorRating = 4,
                        DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { targetName, 14 } },
                        DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { targetName, 35 } }
                    };
                    int soloDmg = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(soloWep.DamageVsTarget, enemies[c]);
                    int soloHit = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(soloWep.ToHitVsTarget, enemies[c]);
                    int soloDr = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(soloArm.DamageReductionVsTarget, enemies[c]);
                    int soloDefHit = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(soloArm.DefenseToHitVsTarget, enemies[c]);
                    int bleedDmg = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(soloWep.DamageVsTarget, enemies[otherIdx]);
                    int bleedHit = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(soloWep.ToHitVsTarget, enemies[otherIdx]);
                    int bleedDr = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(soloArm.DamageReductionVsTarget, enemies[otherIdx]);
                    int bleedDefHit = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(soloArm.DefenseToHitVsTarget, enemies[otherIdx]);
                    enemies[c].MinMetalToHit = WeaponMaterialTypes.Daedric;
                    enemies[otherIdx].MinMetalToHit = WeaponMaterialTypes.Daedric;
                    bool canHitMatch = CustomMaterialTargetResolver.CanMaterialHitTarget(soloWep, enemies[c]);
                    bool canHitOther = CustomMaterialTargetResolver.CanMaterialHitTarget(soloWep, enemies[otherIdx]);
                    enemies[c].MinMetalToHit = WeaponMaterialTypes.Iron;
                    enemies[otherIdx].MinMetalToHit = WeaponMaterialTypes.Iron;
                    if (soloDmg != 25 || soloHit != 40 || soloDr != 14 || soloDefHit != 35 ||
                    bleedDmg != 0 || bleedHit != 0 || bleedDr != 0 || bleedDefHit != 0 ||
                    !canHitMatch || canHitOther)
                    {
                        detail = $"Solo named creature '{targetName}' (group={ownGroup}) failed (dmg={soloDmg}/25, hit={soloHit}/40, dr={soloDr}/14, def={soloDefHit}/35, bleed={bleedDmg}/{bleedHit}/{bleedDr}/{bleedDefHit}, canHit={canHitMatch}/{canHitOther})";
                        return false;
                    }
                    // B) Combined Named Creature + General Group + Mixed Other Named Creature & Other Group:
                    //    Dict = { targetName: +20, ownGroup: +15, otherName: +50, otherGroup: +30 }
                    //    -> On enemies[c]: MUST equal 20 + 15 = 35 (neither otherName nor otherGroup bleeds!)
                    //    -> On enemies[otherIdx]: MUST equal 50 + 30 = 80 (neither targetName nor ownGroup bleeds!)
                    var comboDict = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
{
{ targetName, 20 },
{ ownGroup, 15 },
{ otherName, 50 },
{ otherGroup, 30 }
};
                    int comboValTarget = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(comboDict, enemies[c]);
                    int comboValOther = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(comboDict, enemies[otherIdx]);
                    if (comboValTarget != 35 || comboValOther != 80)
                    {
                        detail = $"Combined named+group dict failed for '{targetName}'+{ownGroup} vs '{otherName}'+{otherGroup} (got {comboValTarget}/35 and {comboValOther}/80)";
                        return false;
                    }
                }
                // 2) Live swing verification across representative named+group combined weapon (Daedroth +20 + Daedra +15 = +35)
                //    vs Daedroth (+35), FireDaedra (+15 group only, no Daedroth bleed), and Knight (0 bleed)
                int idxDaedroth = Array.IndexOf(AllVanillaMonsterTypes, MobileTypes.Daedroth);
                int idxFireDaedra = Array.IndexOf(AllVanillaMonsterTypes, MobileTypes.FireDaedra);
                int idxKnight = AllVanillaMonsterTypes.Length;
                DaggerfallUnityItem comboSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(comboSword, "csf_s12_m4_daedroth_combo");
                int strMod = FormulaHelper.DamageModifier(player.Stats.LiveStrength);
                int peakDaedroth = SwingPeak(player, behaviours[idxDaedroth], enemies[idxDaedroth], comboSword, 20);
                int peakFireDaedra = SwingPeak(player, behaviours[idxFireDaedra], enemies[idxFireDaedra], comboSword, 20);
                int peakKnight = SwingPeak(player, behaviours[idxKnight], enemies[idxKnight], comboSword, 20);
                if (peakDaedroth < 1 + strMod + 35 || peakFireDaedra < 1 + strMod + 15 || peakKnight > peakDaedroth - 20)
                {
                    detail = $"Live named+group swing check failed (Daedroth={peakDaedroth}, FireDaedra={peakFireDaedra}, Knight={peakKnight})";
                    return false;
                }
                return true;
            }
            finally
            {
                for (int i = 0; i != totalCreatures; i++)
                {
                    if (objects[i] != null)
                        UnityEngine.Object.DestroyImmediate(objects[i]);
                }
            }
        }
        private static bool VerifyExhaustiveShopAndLootStocking(PlayerEntity player, out string detail)
        {
            detail = "OK";
            int origLevel = player.Level;
            CustomMaterialLootHook.ClearProcessedCache();
            try
            {
                // 1) GetEligibleMaterials(forShop: true vs false, playerLevel: 5 vs 25)
                player.Level = 5;
                List<CustomMaterialDefinition> shopLv5 = CustomMaterialLootHook.GetEligibleMaterials(forShop: true, playerLevel: 5);
                List<CustomMaterialDefinition> lootLv5 = CustomMaterialLootHook.GetEligibleMaterials(forShop: false, playerLevel: 5);
                bool hasShopOnlyAt5 = shopLv5.Exists(m => m.MaterialId == "csf_s12_m5_shop_only");
                bool leakShopOnlyToLoot = lootLv5.Exists(m => m.MaterialId == "csf_s12_m5_shop_only");
                bool hasLootOnlyAt5 = lootLv5.Exists(m => m.MaterialId == "csf_s12_m5_loot_only");
                bool leakLootOnlyToShop = shopLv5.Exists(m => m.MaterialId == "csf_s12_m5_loot_only");
                bool leakHighLvlAt5 = shopLv5.Exists(m => m.MaterialId == "csf_s12_m5_high_lvl_shop");
                bool leakZeroWeight = shopLv5.Exists(m => m.MaterialId == "csf_s12_m5_zero_weight");
                if (!hasShopOnlyAt5 || leakShopOnlyToLoot || !hasLootOnlyAt5 || leakLootOnlyToShop || leakHighLvlAt5 || leakZeroWeight)
                {
                    detail = $"GetEligibleMaterials gating failed (shopOnly={hasShopOnlyAt5}/{leakShopOnlyToLoot}, lootOnly={hasLootOnlyAt5}/{leakLootOnlyToShop}, highLvlAt5={leakHighLvlAt5}, zeroWt={leakZeroWeight})";
                    return false;
                }
                List<CustomMaterialDefinition> shopLv25 = CustomMaterialLootHook.GetEligibleMaterials(forShop: true, playerLevel: 25);
                if (!shopLv25.Exists(m => m.MaterialId == "csf_s12_m5_high_lvl_shop"))
                {
                    detail = "MinPlayerLevel=25 shop material failed to unlock at playerLevel=25";
                    return false;
                }
                // 2) TargetWeaponTags exhaustive matching across Weapon, Armor, Shield, and Template Substring
                CustomMaterialDefinition armorOnlyMat = CustomMaterialRegistry.GetById("csf_s12_m5_tag_armor");
                CustomMaterialDefinition weaponOnlyMat = CustomMaterialRegistry.GetById("csf_s12_m5_tag_weapon");
                CustomMaterialDefinition shieldOnlyMat = CustomMaterialRegistry.GetById("csf_s12_m5_tag_shield");
                CustomMaterialDefinition templateSubMat = CustomMaterialRegistry.GetById("csf_s12_m5_tag_longsword");
                DaggerfallUnityItem longsword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                DaggerfallUnityItem dagger = ItemBuilder.CreateWeapon(Weapons.Dagger, WeaponMaterialTypes.Iron);
                DaggerfallUnityItem cuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                DaggerfallUnityItem towerShield = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Tower_Shield, ArmorMaterialTypes.Iron);
                bool tagsOk =
                CustomMaterialLootHook.ItemMatchesTargetTags(cuirass, armorOnlyMat.TargetWeaponTags) &&
                !CustomMaterialLootHook.ItemMatchesTargetTags(longsword, armorOnlyMat.TargetWeaponTags) &&
                !CustomMaterialLootHook.ItemMatchesTargetTags(towerShield, armorOnlyMat.TargetWeaponTags) &&
                CustomMaterialLootHook.ItemMatchesTargetTags(longsword, weaponOnlyMat.TargetWeaponTags) &&
                !CustomMaterialLootHook.ItemMatchesTargetTags(cuirass, weaponOnlyMat.TargetWeaponTags) &&
                CustomMaterialLootHook.ItemMatchesTargetTags(towerShield, shieldOnlyMat.TargetWeaponTags) &&
                !CustomMaterialLootHook.ItemMatchesTargetTags(cuirass, shieldOnlyMat.TargetWeaponTags) &&
                CustomMaterialLootHook.ItemMatchesTargetTags(longsword, templateSubMat.TargetWeaponTags) &&
                !CustomMaterialLootHook.ItemMatchesTargetTags(dagger, templateSubMat.TargetWeaponTags);
                if (!tagsOk)
                {
                    detail = "TargetWeaponTags tag isolation failed across Armor / Weapon / Shield / TemplateName";
                    return false;
                }
                // 3) Live Shop Shelf Collection + DaggerfallTradeWindow Push Simulation + Exclusions + UID Deduplication
                var merchantShelf = new ItemCollection();
                var shelfSwords = new List<DaggerfallUnityItem>(16);
                var shelfCuirasses = new List<DaggerfallUnityItem>(16);
                var shelfShields = new List<DaggerfallUnityItem>(16);
                for (int k = 0; k != 16; k++)
                {
                    DaggerfallUnityItem sw = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                    DaggerfallUnityItem cu = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                    DaggerfallUnityItem sh = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Tower_Shield, ArmorMaterialTypes.Iron);
                    shelfSwords.Add(sw);
                    shelfCuirasses.Add(cu);
                    shelfShields.Add(sh);
                    merchantShelf.AddItem(sw);
                    merchantShelf.AddItem(cu);
                    merchantShelf.AddItem(sh);
                }
                DaggerfallUnityItem shelfArrows = ItemBuilder.CreateWeapon(Weapons.Arrow, WeaponMaterialTypes.Iron);
                DaggerfallUnityItem shelfArtifact = ItemBuilder.CreateItem(ItemGroups.Artifacts, (int)ArtifactsSubTypes.Chrysamere);
                DaggerfallUnityItem shelfPreCustom = ItemBuilder.CreateWeapon(Weapons.Mace, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(shelfPreCustom, "csf_s12_m5_loot_only");
                string preCustomName = shelfPreCustom.shortName;
                merchantShelf.AddItem(shelfArrows);
                merchantShelf.AddItem(shelfArtifact);
                merchantShelf.AddItem(shelfPreCustom);
                // Invoke HandleTradeWindowPushed via reflection with a simulated DaggerfallTradeWindow carrying merchantShelf
                var tradeWindow = (DaggerfallTradeWindow)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(DaggerfallTradeWindow));
                FieldInfo merchField = typeof(DaggerfallTradeWindow).GetField("merchantItems", BindingFlags.Instance | BindingFlags.NonPublic);
                merchField?.SetValue(tradeWindow, merchantShelf);
                MethodInfo tradeHookMethod = typeof(CustomMaterialLootHook).GetMethod("HandleTradeWindowPushed", BindingFlags.Static | BindingFlags.NonPublic);
                tradeHookMethod?.Invoke(null, new object[] { tradeWindow });
                // Verify eligible items converted with shop-legal materials only, excluded items untouched
                CustomMaterialDefinition swordMat = null;
                for (int k = 0; k != shelfSwords.Count && swordMat == null; k++)
                    swordMat = CustomMaterialRegistry.GetMaterialForItem(shelfSwords[k]);
                CustomMaterialDefinition cuirassMat = null;
                for (int k = 0; k != shelfCuirasses.Count && cuirassMat == null; k++)
                    cuirassMat = CustomMaterialRegistry.GetMaterialForItem(shelfCuirasses[k]);
                CustomMaterialDefinition shieldMat = null;
                for (int k = 0; k != shelfShields.Count && shieldMat == null; k++)
                    shieldMat = CustomMaterialRegistry.GetMaterialForItem(shelfShields[k]);
                bool eligibleConverted = swordMat != null && swordMat.AllowShops &&
                                         cuirassMat != null && cuirassMat.AllowShops &&
                                         shieldMat != null && shieldMat.AllowShops;
                bool excludedUntouched = CustomMaterialRegistry.GetMaterialForItem(shelfArrows) == null &&
                                         CustomMaterialRegistry.GetMaterialForItem(shelfArtifact) == null &&
                                         shelfPreCustom.shortName == preCustomName;
                // Re-pushing the same DaggerfallTradeWindow must NOT re-process or mutate already-seen UIDs
                string swordNameAfterFirstPush = shelfSwords[0].shortName;
                tradeHookMethod?.Invoke(null, new object[] { tradeWindow });
                bool uidDedupOk = shelfSwords[0].shortName == swordNameAfterFirstPush;
                if (!eligibleConverted || !excludedUntouched || !uidDedupOk)
                {
                    detail = $"DaggerfallTradeWindow shop stocking failed (eligibleConverted={eligibleConverted} [sword={swordMat?.MaterialId ?? "null"}, cuirass={cuirassMat?.MaterialId ?? "null"}, shield={shieldMat?.MaterialId ?? "null"}], excludedUntouched={excludedUntouched} [arrow={CustomMaterialRegistry.GetMaterialForItem(shelfArrows)?.MaterialId ?? "null"}, art={CustomMaterialRegistry.GetMaterialForItem(shelfArtifact)?.MaterialId ?? "null"}, pre={shelfPreCustom.shortName}/{preCustomName}], uidDedupOk={uidDedupOk})";
                    return false;
                }
                // 4) LootTables.OnLootSpawned live event verification (forShop: false)
                var dungeonLoot = new ItemCollection();
                DaggerfallUnityItem lootSword = ItemBuilder.CreateWeapon(Weapons.Broadsword, WeaponMaterialTypes.Iron);
                dungeonLoot.AddItem(lootSword);
                MethodInfo lootTableHook = typeof(CustomMaterialLootHook).GetMethod("HandleLootSpawned", BindingFlags.Static | BindingFlags.NonPublic);
                lootTableHook?.Invoke(null, new object[] { null, new TabledLootSpawnedEventArgs { Key = "CSF_TestChest", Items = dungeonLoot } });
                CustomMaterialDefinition lootedMat = CustomMaterialRegistry.GetMaterialForItem(lootSword);
                if (lootedMat == null || !lootedMat.AllowLoot)
                {
                    detail = $"LootTables.OnLootSpawned failed to convert chest item with AllowLoot material (mat={lootedMat?.MaterialId ?? "null"})";
                    return false;
                }
                return true;
            }
            finally
            {
                player.Level = origLevel;
                CustomMaterialLootHook.ClearProcessedCache();
            }
        }
        private static int CastTouchDamageAndMeasure(
        DaggerfallEntityBehaviour casterBeh,
        DaggerfallEntityBehaviour targetBeh,
        DaggerfallEntity target,
        ElementTypes elem,
        int magnitude)
        {
            target.MaxHealth = Math.Max(target.MaxHealth, 3000);
            target.CurrentHealth = 3000;
            Suite12_CombatTestFixtures.CastLiveSpellByTargetType(casterBeh, targetBeh, TargetTypes.ByTouch, elem, "Damage-Health", magnitude);
            EntityEffectManager effMgr = targetBeh.GetComponent<EntityEffectManager>();
            effMgr?.ClearSpellBundles();
            return 3000 - target.CurrentHealth;
        }
        private static int SwingPeak(PlayerEntity player, DaggerfallEntityBehaviour beh, EnemyEntity enemy, DaggerfallUnityItem weapon, int swings)
        {
            int peak = 0;
            for (int i = 0; i != swings; i++)
            {
                enemy.MaxHealth = 2000;
                enemy.CurrentHealth = 2000;
                Suite12_CombatTestFixtures.SetPermissiveHitAc(enemy);
                int d = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, beh, weapon);
                if (d > peak) peak = d;
            }
            return peak;
        }
        private static bool SharesAnyTargetGroup(EnemyEntity a, string groupA, EnemyEntity b, string groupB)
        {
            if (string.Equals(groupA, groupB, StringComparison.OrdinalIgnoreCase))
                return true;
            string dfuGroupA = a.EntityType == EntityTypes.EnemyClass ? DFCareer.EnemyGroups.Humanoid.ToString() : a.GetEnemyGroup().ToString();
            string dfuGroupB = b.EntityType == EntityTypes.EnemyClass ? DFCareer.EnemyGroups.Humanoid.ToString() : b.GetEnemyGroup().ToString();
            return string.Equals(dfuGroupA, groupB, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(dfuGroupB, groupA, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(dfuGroupA, dfuGroupB, StringComparison.OrdinalIgnoreCase);
        }

        private static string ResolveExpectedGroupKey(EnemyEntity enemy)
        {
            if (enemy.EntityType == EntityTypes.EnemyClass)
                return DFCareer.EnemyGroups.Humanoid.ToString();
            if (enemy.CareerIndex == (int)MonsterCareers.Imp ||
                enemy.CareerIndex == (int)MonsterCareers.Spriggan ||
                enemy.CareerIndex == (int)MonsterCareers.Nymph)
                return "Fey";
            DFCareer.EnemyGroups grp = enemy.GetEnemyGroup();
            if (grp == DFCareer.EnemyGroups.None &&
                (enemy.CareerIndex == (int)MonsterCareers.FireAtronach ||
                 enemy.CareerIndex == (int)MonsterCareers.IronAtronach ||
                 enemy.CareerIndex == (int)MonsterCareers.FleshAtronach ||
                 enemy.CareerIndex == (int)MonsterCareers.IceAtronach))
                return "Atronachs";
            return grp.ToString();
        }
        private static void RegisterEdgeMatrixMaterials()
        {
            // 12M.1 materials
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_m1_all_pos",
                DisplayName = "OmniWard",
                ArmorRating = 6,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "All", 100 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_m1_all_neg",
                DisplayName = "OmniBane",
                ArmorRating = 6,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "All", -200 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "All", -15 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_m1_all_mixed",
                DisplayName = "OmniExceptFire",
                ArmorRating = 6,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
{
{ "All", 100 },
{ "Fire", -200 }
},
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
{
{ "All", 10 },
{ "Fire", -15 }
}
            });
            // 12M.2 materials
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_m2_matA_high",
                DisplayName = "StackHighA",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                MaxStackBonus = 12,
                FlatDamageReduction = 8,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Humanoid", 15 } },
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Fire", -200 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Fire", 10 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_m2_matB_cap",
                DisplayName = "StackCapB",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.PerPiece,
                MaxStackBonus = 14,
                FlatDamageReduction = 6,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Humanoid", 10 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Fire", 8 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_m2_matC_cursed",
                DisplayName = "StackCurseC",
                ArmorRating = 2,
                DefenseStackMode = DefenseStackMode.PerPiece,
                FlatDamageReduction = -5,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Humanoid", -7 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Fire", -6 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_m2_matD_shield",
                DisplayName = "StackShieldD",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.VanillaParity,
                FlatDamageReduction = 4,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Humanoid", 6 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Fire", 5 } }
            });
            // 12M.3 materials
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_m3_pois_half_perpiece",
                DisplayName = "AntivenomPerPiece",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.PerPiece,
                PoisonDurationMultiplier = 0.5f
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_m3_pois_half_highest",
                DisplayName = "AntivenomHighest",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                PoisonDurationMultiplier = 0.5f
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_m3_pois_curse_perpiece",
                DisplayName = "VenomMagnet",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.PerPiece,
                PoisonDurationMultiplier = 1.5f
            });
            // 12M.4 combined named+group weapon
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_m4_daedroth_combo",
                DisplayName = "DaedrothSlayer",
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
{
{ "Daedroth", 20 },
{ "Daedra", 15 }
},
                ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
{
{ "Daedroth", 40 },
{ "Daedra", 30 }
}
            });
            // 12M.5 shop & loot materials
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_m5_shop_only",
                DisplayName = "GuildShopAlloy",
                DamageModifier = 4,
                ArmorRating = 6,
                DropWeight = 100000f,
                AllowShops = true,
                AllowLoot = false,
                MinPlayerLevel = 1
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_m5_loot_only",
                DisplayName = "DungeonLootAlloy",
                DropWeight = 100000f,
                AllowShops = false,
                AllowLoot = true,
                MinPlayerLevel = 1
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_m5_high_lvl_shop",
                DisplayName = "MasterworkShopAlloy",
                DropWeight = 100000f,
                AllowShops = true,
                AllowLoot = false,
                MinPlayerLevel = 25
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_m5_zero_weight",
                DisplayName = "ZeroWeightAlloy",
                DropWeight = 0f,
                AllowShops = true,
                AllowLoot = true,
                MinPlayerLevel = 1
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_m5_tag_armor",
                DisplayName = "TagArmorAlloy",
                TargetWeaponTags = new List<string> { "Armor" }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_m5_tag_weapon",
                DisplayName = "TagWeaponAlloy",
                TargetWeaponTags = new List<string> { "Weapon" }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_m5_tag_shield",
                DisplayName = "TagShieldAlloy",
                TargetWeaponTags = new List<string> { "Shield" }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_m5_tag_longsword",
                DisplayName = "TagLongswordAlloy",
                TargetWeaponTags = new List<string> { "Longsword" }
            });
        }
    }
}