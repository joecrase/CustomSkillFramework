using System;
using System.Collections.Generic;
using System.Reflection;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 12L: Exhaustive edge-case and creature/stocking matrix verifying the <c>"All"</c>
    /// elemental wildcard key, mixed-mode multi-material armor stacking, multi-piece
    /// <c>PoisonDurationMultiplier</c> stacking, all 42 named vanilla creatures x enemy groups,
    /// shop/loot stocking hooks (<see cref="DaggerfallTradeWindow"/> &amp; <c>OnLootSpawned</c>),
    /// and overlapping intra-group named-creature combat math.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 12L.1   | "All" wildcard element (+100, -15 &amp; Fire override)    | Blocks all 5 elements or lets specific Fire override
    /// 12L.2   | 4 materials across 7 slots (HighestOnly+PerPiece+Shield)| Chest DR=14, Legs DR=24, Fire DR=23 &amp; live spell match
    /// 12L.3   | PoisonDurationMult PerPiece (0.5x0.5), Highest &amp; Mixed| Products stack to 0.25x / 0.75x; HighestOnly picks 0.5x
    /// 12L.4   | All 42 named vanilla creatures x parent group combos  | Standalone &amp; combined named+group math with 0 bleed
    /// 12L.5   | Shop vs Loot gating, TargetWeaponTags &amp; UID dedup     | AllowShops/AllowLoot/MinLevel/Tags &amp; UID dedup hold
    /// 12L.6   | Intra-group multiple named creatures + parent group   | Daedroth/FireDaedra/FrostDaedra resolve distinct sums
    /// </code>
    /// </remarks>
    internal static class Suite12_ExhaustiveEdgeMatrixTests
    {
        private const string MAT_M1_ALL_POS = "csf_s12_m1_all_pos";
        private const string MAT_M1_ALL_NEG = "csf_s12_m1_all_neg";
        private const string MAT_M1_ALL_MIXED = "csf_s12_m1_all_mixed";

        private const string MAT_M2_MAT_A_HIGH = "csf_s12_m2_matA_high";
        private const string MAT_M2_MAT_B_CAP = "csf_s12_m2_matB_cap";
        private const string MAT_M2_MAT_C_CURSED = "csf_s12_m2_matC_cursed";
        private const string MAT_M2_MAT_D_SHIELD = "csf_s12_m2_matD_shield";

        private const string MAT_M3_POIS_HALF_PERPIECE = "csf_s12_m3_pois_half_perpiece";
        private const string MAT_M3_POIS_HALF_HIGHEST = "csf_s12_m3_pois_half_highest";
        private const string MAT_M3_POIS_CURSE_PERPIECE = "csf_s12_m3_pois_curse_perpiece";

        private const string MAT_M4_DAEDROTH_COMBO = "csf_s12_m4_daedroth_combo";

        private const string MAT_M5_SHOP_ONLY = "csf_s12_m5_shop_only";
        private const string MAT_M5_LOOT_ONLY = "csf_s12_m5_loot_only";
        private const string MAT_M5_HIGH_LVL_SHOP = "csf_s12_m5_high_lvl_shop";
        private const string MAT_M5_ZERO_WEIGHT = "csf_s12_m5_zero_weight";
        private const string MAT_M5_TAG_ARMOR = "csf_s12_m5_tag_armor";
        private const string MAT_M5_TAG_WEAPON = "csf_s12_m5_tag_weapon";
        private const string MAT_M5_TAG_SHIELD = "csf_s12_m5_tag_shield";
        private const string MAT_M5_TAG_LONGSWORD = "csf_s12_m5_tag_longsword";

        private const string MAT_M6_INTRA_OFF_WEP = "csf_s12_m6_intra_off_wep";
        private const string MAT_M6_OPPOSING_DEF = "csf_s12_m6_opposing_def";
        private const string MAT_M6_STACK_PIECE = "csf_s12_m6_stack_piece";
        private const string MAT_M6_HUM_COMBO_WEP = "csf_s12_m6_hum_combo_wep";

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

        /// <summary>
        /// Executes all Section 12L exhaustive wildcard, stacking, creature, and stocking checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12L] Running Exhaustive Wildcard, Multi-Material Stacking, Poison Duration, Named Creature & Shop/Loot Stocking Matrix...");

            RegisterEdgeMatrixMaterials();
            CustomMaterialFormulaHooks.ReverifyOverrides();
            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);

            // 12L.1: "All" Wildcard Key in SavingThrowModifiers & ElementalDamageReduction (Positive, Negative, and Specific-Override Mix)
            bool allWildcardOk = VerifyAllWildcardElementMatrix(player, out string wildcardDetail);
            if (!allWildcardOk)
                Debug.LogWarning($"[12L.1-Diag] {wildcardDetail}");
            CustomSkillTestHarness.Assert(
                allWildcardOk,
                $"12L.1: 'All' wildcard element positive/negative/mixed matrix failed ({wildcardDetail})",
                ref passed, ref total, failures);

            // 12L.2: Mixed-Mode Multi-Material Armor Stacking (HighestOnly + PerPiece + MaxStackBonus + Negative Cursed Piece)
            bool multiMatStackOk = VerifyMixedMultiMaterialArmorStacking(player, out string stackDetail);
            if (!multiMatStackOk)
                Debug.LogWarning($"[12L.2-Diag] {stackDetail}");
            CustomSkillTestHarness.Assert(
                multiMatStackOk,
                $"12L.2: Mixed-mode multi-material armor stacking matrix failed ({stackDetail})",
                ref passed, ref total, failures);

            // 12L.3: Multi-Piece PoisonDurationMultiplier Stacking (PerPiece Product vs HighestOnly Extreme vs Buff/Debuff Mix)
            bool poisonStackOk = VerifyPoisonDurationStackingMatrix(player, out string poisonDetail);
            if (!poisonStackOk)
                Debug.LogWarning($"[12L.3-Diag] {poisonDetail}");
            CustomSkillTestHarness.Assert(
                poisonStackOk,
                $"12L.3: Multi-piece PoisonDurationMultiplier stacking matrix failed ({poisonDetail})",
                ref passed, ref total, failures);

            // 12L.4: Exhaustive Every Named Vanilla Creature x General Enemy Group Combination, Multiplication/Additive Sum & Bleed Matrix
            bool namedCreatureMatrixOk = VerifyExhaustiveNamedCreatureMatrix(player, out string creatureDetail);
            if (!namedCreatureMatrixOk)
                Debug.LogWarning($"[12L.4-Diag] {creatureDetail}");
            CustomSkillTestHarness.Assert(
                namedCreatureMatrixOk,
                $"12L.4: Exhaustive named vanilla creature x group matrix failed ({creatureDetail})",
                ref passed, ref total, failures);

            // 12L.5: Exhaustive Shop Stocking, LootTables, DaggerfallTradeWindow Hook, TargetWeaponTags, MinPlayerLevel & UID Deduplication
            bool shopAndLootOk = VerifyExhaustiveShopAndLootStocking(player, out string shopDetail);
            if (!shopAndLootOk)
                Debug.LogWarning($"[12L.5-Diag] {shopDetail}");
            CustomSkillTestHarness.Assert(
                shopAndLootOk,
                $"12L.5: Exhaustive shop & loot stocking matrix failed ({shopDetail})",
                ref passed, ref total, failures);

            // 12L.6: Intra-Group Multiple Named Creatures + Parent Group Overlapping Resistances, Vulnerabilities & Live P->E / E->P / E->E Stacking
            bool overlapGroupNamedOk = VerifyOverlappingGroupAndNamedCombatMath(player, out string overlapDetail);
            if (!overlapGroupNamedOk)
                Debug.LogWarning($"[12L.6-Diag] {overlapDetail}");
            CustomSkillTestHarness.Assert(
                overlapGroupNamedOk,
                $"12L.6: Overlapping group + multiple named creatures resistance/vulnerability math failed ({overlapDetail})",
                ref passed, ref total, failures);
        }

        /// <summary>
        /// Test 12L.1: Verifies the <c>"All"</c> elemental wildcard key across positive immunity (+100 Save),
        /// negative vulnerability (-15 DR), and specific-element override (<c>"Fire"</c> overriding <c>"All"</c>).
        /// </summary>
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
                CustomMaterialRegistry.ApplyMaterial(allPosCuirass, MAT_M1_ALL_POS);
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
                CustomMaterialRegistry.ApplyMaterial(allNegCuirass, MAT_M1_ALL_NEG);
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
                CustomMaterialRegistry.ApplyMaterial(mixedCuirass, MAT_M1_ALL_MIXED);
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

        /// <summary>
        /// Test 12L.2: Verifies simultaneous multi-material armor stacking across 7 slots combining
        /// <see cref="DefenseStackMode.HighestOnly"/>, <see cref="DefenseStackMode.PerPiece"/> with
        /// <c>MaxStackBonus</c>, an uncapped negative piece, and a <see cref="DefenseStackMode.VanillaParity"/> shield.
        /// </summary>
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
                CustomMaterialRegistry.ApplyMaterial(cuirassA, MAT_M2_MAT_A_HIGH);
                DaggerfallUnityItem helmA = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Helm, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(helmA, MAT_M2_MAT_A_HIGH);
                DaggerfallUnityItem greavesB = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Greaves, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(greavesB, MAT_M2_MAT_B_CAP);
                DaggerfallUnityItem bootsB = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Boots, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(bootsB, MAT_M2_MAT_B_CAP);
                DaggerfallUnityItem gauntletsB = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Gauntlets, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(gauntletsB, MAT_M2_MAT_B_CAP);
                DaggerfallUnityItem pauldronC = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Left_Pauldron, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(pauldronC, MAT_M2_MAT_C_CURSED);
                DaggerfallUnityItem shieldD = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Tower_Shield, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(shieldD, MAT_M2_MAT_D_SHIELD);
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
                    Suite12_CombatTestFixtures.CastLiveSpellByTargetType(attackerBeh, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Fire, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 60);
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

        /// <summary>
        /// Test 12L.3: Verifies <c>PoisonDurationMultiplier</c> stacking across <see cref="DefenseStackMode.PerPiece"/>
        /// multiplicative products (<c>0.5 * 0.5 = 0.25</c>), <see cref="DefenseStackMode.HighestOnly"/> selection,
        /// and cross-material buff/debuff mixes (<c>0.5 * 1.5 = 0.75</c>).
        /// </summary>
        private static bool VerifyPoisonDurationStackingMatrix(PlayerEntity player, out string detail)
        {
            detail = "OK";
            try
            {
                // A) PerPiece product stacking: two 0.5x pieces -> 0.5 * 0.5 = 0.25x duration
                Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
                DaggerfallUnityItem p1 = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(p1, MAT_M3_POIS_HALF_PERPIECE);
                DaggerfallUnityItem p2 = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Helm, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(p2, MAT_M3_POIS_HALF_PERPIECE);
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
                CustomMaterialRegistry.ApplyMaterial(h1, MAT_M3_POIS_HALF_HIGHEST);
                DaggerfallUnityItem h2 = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Helm, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(h2, MAT_M3_POIS_HALF_HIGHEST);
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
                CustomMaterialRegistry.ApplyMaterial(cursePois, MAT_M3_POIS_CURSE_PERPIECE);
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

        /// <summary>
        /// Test 12L.4: Spawns all 41 vanilla monster types plus <see cref="MobileTypes.Knight"/> (42 total)
        /// and verifies standalone named-creature targeting, combined named+group sums, and zero cross-group bleed.
        /// </summary>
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
                SpawnAllVanillaCreatures(objects, behaviours, enemies, names, groups);
                // 1) Every single one of the 42 named creatures on its own + combined with its general group + mixed with another named creature & group
                for (int c = 0; c != totalCreatures; c++)
                {
                    int otherIdx = (c + 7) % totalCreatures;
                    while (SharesAnyTargetGroup(enemies[c], groups[c], enemies[otherIdx], groups[otherIdx]))
                        otherIdx = (otherIdx + 1) % totalCreatures;

                    if (!VerifySingleNamedCreaturePair(enemies[c], names[c], groups[c], enemies[otherIdx], names[otherIdx], groups[otherIdx], out detail))
                        return false;
                }
                // 2) Live swing verification across representative named+group combined weapon (Daedroth +20 + Daedra +15 = +35)
                //    vs Daedroth (+35), FireDaedra (+15 group only, no Daedroth bleed), and Knight (0 bleed)
                int idxDaedroth = Array.IndexOf(AllVanillaMonsterTypes, MobileTypes.Daedroth);
                int idxFireDaedra = Array.IndexOf(AllVanillaMonsterTypes, MobileTypes.FireDaedra);
                int idxKnight = AllVanillaMonsterTypes.Length;
                DaggerfallUnityItem comboSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(comboSword, MAT_M4_DAEDROTH_COMBO);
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

        /// <summary>
        /// Spawns all 41 vanilla monster archetypes plus <see cref="MobileTypes.Knight"/> (42 total)
        /// and populates their names, behaviours, entities, and canonical target group keys.
        /// </summary>
        private static void SpawnAllVanillaCreatures(
            GameObject[] objects,
            DaggerfallEntityBehaviour[] behaviours,
            EnemyEntity[] enemies,
            string[] names,
            string[] groups)
        {
            for (int i = 0; i != objects.Length; i++)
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
        }

        /// <summary>
        /// Verifies standalone named-creature targeting, Daedric tier bypass, and combined
        /// named+group resolution without cross-group bleed for a single creature pair.
        /// </summary>
        private static bool VerifySingleNamedCreaturePair(
            EnemyEntity targetEnemy,
            string targetName,
            string ownGroup,
            EnemyEntity otherEnemy,
            string otherName,
            string otherGroup,
            out string detail)
        {
            detail = "OK";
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

            int soloDmg = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(soloWep.DamageVsTarget, targetEnemy);
            int soloHit = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(soloWep.ToHitVsTarget, targetEnemy);
            int soloDr = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(soloArm.DamageReductionVsTarget, targetEnemy);
            int soloDefHit = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(soloArm.DefenseToHitVsTarget, targetEnemy);
            int bleedDmg = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(soloWep.DamageVsTarget, otherEnemy);
            int bleedHit = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(soloWep.ToHitVsTarget, otherEnemy);
            int bleedDr = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(soloArm.DamageReductionVsTarget, otherEnemy);
            int bleedDefHit = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(soloArm.DefenseToHitVsTarget, otherEnemy);

            targetEnemy.MinMetalToHit = WeaponMaterialTypes.Daedric;
            otherEnemy.MinMetalToHit = WeaponMaterialTypes.Daedric;
            bool canHitMatch = CustomMaterialTargetResolver.CanMaterialHitTarget(soloWep, targetEnemy);
            bool canHitOther = CustomMaterialTargetResolver.CanMaterialHitTarget(soloWep, otherEnemy);
            targetEnemy.MinMetalToHit = WeaponMaterialTypes.Iron;
            otherEnemy.MinMetalToHit = WeaponMaterialTypes.Iron;

            if (soloDmg != 25 || soloHit != 40 || soloDr != 14 || soloDefHit != 35 ||
                bleedDmg != 0 || bleedHit != 0 || bleedDr != 0 || bleedDefHit != 0 ||
                !canHitMatch || canHitOther)
            {
                detail = $"Solo named creature '{targetName}' (group={ownGroup}) failed (dmg={soloDmg}/25, hit={soloHit}/40, dr={soloDr}/14, def={soloDefHit}/35, bleed={bleedDmg}/{bleedHit}/{bleedDr}/{bleedDefHit}, canHit={canHitMatch}/{canHitOther})";
                return false;
            }

            var comboDict = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                { targetName, 20 },
                { ownGroup, 15 },
                { otherName, 50 },
                { otherGroup, 30 }
            };
            int comboValTarget = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(comboDict, targetEnemy);
            int comboValOther = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(comboDict, otherEnemy);
            if (comboValTarget != 35 || comboValOther != 80)
            {
                detail = $"Combined named+group dict failed for '{targetName}'+{ownGroup} vs '{otherName}'+{otherGroup} (got {comboValTarget}/35 and {comboValOther}/80)";
                return false;
            }
            return true;
        }

        /// <summary>
        /// Test 12L.5: Verifies shop vs. loot material eligibility, <c>MinPlayerLevel</c> gating,
        /// <c>TargetWeaponTags</c> matching, <see cref="DaggerfallTradeWindow"/> stocking, UID deduplication,
        /// and <c>LootTables.OnLootSpawned</c> conversion.
        /// </summary>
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
                bool hasShopOnlyAt5 = shopLv5.Exists(m => m.MaterialId == MAT_M5_SHOP_ONLY);
                bool leakShopOnlyToLoot = lootLv5.Exists(m => m.MaterialId == MAT_M5_SHOP_ONLY);
                bool hasLootOnlyAt5 = lootLv5.Exists(m => m.MaterialId == MAT_M5_LOOT_ONLY);
                bool leakLootOnlyToShop = shopLv5.Exists(m => m.MaterialId == MAT_M5_LOOT_ONLY);
                bool leakHighLvlAt5 = shopLv5.Exists(m => m.MaterialId == MAT_M5_HIGH_LVL_SHOP);
                bool leakZeroWeight = shopLv5.Exists(m => m.MaterialId == MAT_M5_ZERO_WEIGHT);
                if (!hasShopOnlyAt5 || leakShopOnlyToLoot || !hasLootOnlyAt5 || leakLootOnlyToShop || leakHighLvlAt5 || leakZeroWeight)
                {
                    detail = $"GetEligibleMaterials gating failed (shopOnly={hasShopOnlyAt5}/{leakShopOnlyToLoot}, lootOnly={hasLootOnlyAt5}/{leakLootOnlyToShop}, highLvlAt5={leakHighLvlAt5}, zeroWt={leakZeroWeight})";
                    return false;
                }
                List<CustomMaterialDefinition> shopLv25 = CustomMaterialLootHook.GetEligibleMaterials(forShop: true, playerLevel: 25);
                if (!shopLv25.Exists(m => m.MaterialId == MAT_M5_HIGH_LVL_SHOP))
                {
                    detail = "MinPlayerLevel=25 shop material failed to unlock at playerLevel=25";
                    return false;
                }
                // 2) TargetWeaponTags exhaustive matching across Weapon, Armor, Shield, and Template Substring
                CustomMaterialDefinition armorOnlyMat = CustomMaterialRegistry.GetById(MAT_M5_TAG_ARMOR);
                CustomMaterialDefinition weaponOnlyMat = CustomMaterialRegistry.GetById(MAT_M5_TAG_WEAPON);
                CustomMaterialDefinition shieldOnlyMat = CustomMaterialRegistry.GetById(MAT_M5_TAG_SHIELD);
                CustomMaterialDefinition templateSubMat = CustomMaterialRegistry.GetById(MAT_M5_TAG_LONGSWORD);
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
                if (!VerifyTradeWindowShelfStocking(out detail))
                    return false;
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

        /// <summary>
        /// Simulates <see cref="DaggerfallTradeWindow"/> stocking on a mixed merchant shelf,
        /// verifying shop-legal material conversion, artifact/arrow/pre-custom exclusions, and UID deduplication.
        /// </summary>
        private static bool VerifyTradeWindowShelfStocking(out string detail)
        {
            detail = "OK";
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
            CustomMaterialRegistry.ApplyMaterial(shelfPreCustom, MAT_M5_LOOT_ONLY);
            string preCustomName = shelfPreCustom.shortName;
            merchantShelf.AddItem(shelfArrows);
            merchantShelf.AddItem(shelfArtifact);
            merchantShelf.AddItem(shelfPreCustom);

            var tradeWindow = (DaggerfallTradeWindow)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(DaggerfallTradeWindow));
            FieldInfo merchField = typeof(DaggerfallTradeWindow).GetField("merchantItems", BindingFlags.Instance | BindingFlags.NonPublic);
            merchField?.SetValue(tradeWindow, merchantShelf);
            MethodInfo tradeHookMethod = typeof(CustomMaterialLootHook).GetMethod("HandleTradeWindowPushed", BindingFlags.Static | BindingFlags.NonPublic);
            tradeHookMethod?.Invoke(null, new object[] { tradeWindow });

            CustomMaterialDefinition swordMat = FindFirstCustomMaterial(shelfSwords);
            CustomMaterialDefinition cuirassMat = FindFirstCustomMaterial(shelfCuirasses);
            CustomMaterialDefinition shieldMat = FindFirstCustomMaterial(shelfShields);

            bool eligibleConverted = swordMat != null && swordMat.AllowShops &&
                                     cuirassMat != null && cuirassMat.AllowShops &&
                                     shieldMat != null && shieldMat.AllowShops;
            bool excludedUntouched = CustomMaterialRegistry.GetMaterialForItem(shelfArrows) == null &&
                                     CustomMaterialRegistry.GetMaterialForItem(shelfArtifact) == null &&
                                     shelfPreCustom.shortName == preCustomName;

            string swordNameAfterFirstPush = shelfSwords[0].shortName;
            tradeHookMethod?.Invoke(null, new object[] { tradeWindow });
            bool uidDedupOk = shelfSwords[0].shortName == swordNameAfterFirstPush;

            if (!eligibleConverted || !excludedUntouched || !uidDedupOk)
            {
                detail = $"DaggerfallTradeWindow shop stocking failed (eligibleConverted={eligibleConverted}, excludedUntouched={excludedUntouched}, uidDedupOk={uidDedupOk})";
                return false;
            }
            return true;
        }

        /// <summary>
        /// Returns the first <see cref="CustomMaterialDefinition"/> found among <paramref name="items"/>, or <c>null</c>.
        /// </summary>
        private static CustomMaterialDefinition FindFirstCustomMaterial(List<DaggerfallUnityItem> items)
        {
            for (int i = 0; i != items.Count; i++)
            {
                CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(items[i]);
                if (mat != null)
                    return mat;
            }
            return null;
        }

        /// <summary>
        /// Test 12L.6: Verifies overlapping parent-group and multiple named-creature bonuses/penalties
        /// (<c>Daedra</c> + <c>Daedroth</c> + <c>FireDaedra</c>) across <c>P-&gt;E</c>, <c>E-&gt;P</c>, and <c>E-&gt;E</c>.
        /// </summary>
        private static bool VerifyOverlappingGroupAndNamedCombatMath(PlayerEntity player, out string detail)
        {
            detail = "OK";
            GameObject daedrothGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_M6_Daedroth", MobileTypes.Daedroth, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 2000, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour daedrothBeh, out EnemyEntity daedroth);
            GameObject fireDaedraGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_M6_FireDaedra", MobileTypes.FireDaedra, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 2000, new Vector3(2f, 0f, 3f),
                out DaggerfallEntityBehaviour fireDaedraBeh, out EnemyEntity fireDaedra);
            GameObject frostDaedraGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_M6_FrostDaedra", MobileTypes.FrostDaedra, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 2000, new Vector3(4f, 0f, 3f),
                out DaggerfallEntityBehaviour frostDaedraBeh, out EnemyEntity frostDaedra);

            try
            {
                EnemyEntity[] siblings = { daedroth, fireDaedra, frostDaedra };
                MobileTypes[] siblingTypes = { MobileTypes.Daedroth, MobileTypes.FireDaedra, MobileTypes.FrostDaedra };
                for (int i = 0; i != siblings.Length; i++)
                {
                    siblings[i].SetEnemyCareer(new MobileEnemy
                    {
                        ID = (int)siblingTypes[i],
                        MinMetalToHit = WeaponMaterialTypes.Iron,
                        MinHealth = 2000,
                        MaxHealth = 2000,
                        MinDamage = 30,
                        MaxDamage = 30,
                        Level = 5,
                        LootTableKey = string.Empty
                    }, EntityTypes.EnemyMonster);
                    siblings[i].Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, 100);
                }

                // 1) Offensive Intra-Group Multiple Named Creatures + Parent Group (Player -> Enemy):
                //    { "Daedra": +12, "Daedroth": +20, "FireDaedra": -18 }
                //    -> Daedroth = +32, FireDaedra = -6, unlisted sibling FrostDaedra = +12 (zero intra-group bleed!)
                CustomMaterialDefinition intraOffWep = CustomMaterialRegistry.GetById(MAT_M6_INTRA_OFF_WEP);
                int offDaedroth = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(intraOffWep.DamageVsTarget, daedroth);
                int offFireDaedra = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(intraOffWep.DamageVsTarget, fireDaedra);
                int offFrostDaedra = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(intraOffWep.DamageVsTarget, frostDaedra);
                if (offDaedroth != 32 || offFireDaedra != -6 || offFrostDaedra != 12)
                {
                    detail = $"Intra-group offensive overlap mismatch (Daedroth={offDaedroth}/32, FireDaedra={offFireDaedra}/-6, FrostDaedra={offFrostDaedra}/12)";
                    return false;
                }

                player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
                DaggerfallUnityItem intraSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(intraSword, MAT_M6_INTRA_OFF_WEP);
                int peakDaedroth = SwingPeak(player, daedrothBeh, daedroth, intraSword, 20);
                int peakFrostDaedra = SwingPeak(player, frostDaedraBeh, frostDaedra, intraSword, 20);
                int peakFireDaedra = SwingPeak(player, fireDaedraBeh, fireDaedra, intraSword, 20);
                if (peakDaedroth <= peakFrostDaedra || peakFrostDaedra <= peakFireDaedra)
                {
                    detail = $"Live P->E intra-group swing ordering failed (Daedroth={peakDaedroth} > FrostDaedra={peakFrostDaedra} > FireDaedra={peakFireDaedra})";
                    return false;
                }

                // 2) Defensive Opposing Signs Across Same Group & Multiple Named Creatures:
                //    { "Daedra": +15, "Daedroth": -22, "FireDaedra": +10 }
                //    -> Daedroth = -7 (net vulnerability), FireDaedra = +25 (net resistance), FrostDaedra = +15 (group only)
                CustomMaterialDefinition opposingDefArm = CustomMaterialRegistry.GetById(MAT_M6_OPPOSING_DEF);
                int drOpDaedroth = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(opposingDefArm.DamageReductionVsTarget, daedroth);
                int drOpFireDaedra = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(opposingDefArm.DamageReductionVsTarget, fireDaedra);
                int drOpFrostDaedra = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(opposingDefArm.DamageReductionVsTarget, frostDaedra);
                int hitOpDaedroth = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(opposingDefArm.DefenseToHitVsTarget, daedroth);
                int hitOpFireDaedra = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(opposingDefArm.DefenseToHitVsTarget, fireDaedra);
                int hitOpFrostDaedra = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(opposingDefArm.DefenseToHitVsTarget, frostDaedra);
                if (drOpDaedroth != -7 || drOpFireDaedra != 25 || drOpFrostDaedra != 15 ||
                    hitOpDaedroth != -7 || hitOpFireDaedra != 25 || hitOpFrostDaedra != 15)
                {
                    detail = $"Opposing-sign defensive overlap failed (DR={drOpDaedroth}/{drOpFireDaedra}/{drOpFrostDaedra} vs -7/25/15, Hit={hitOpDaedroth}/{hitOpFireDaedra}/{hitOpFrostDaedra})";
                    return false;
                }

                if (!VerifyEnemyVsPlayerGroupNamedStacking(player, daedroth, fireDaedra, frostDaedra, out detail))
                    return false;
                var sibCtx = new DaedraSiblingContext
                {
                    Daedroth = daedroth,
                    DaedrothBeh = daedrothBeh,
                    FireDaedra = fireDaedra,
                    FireDaedraBeh = fireDaedraBeh,
                    FrostDaedra = frostDaedra,
                    FrostDaedraBeh = frostDaedraBeh
                };
                return VerifyEnemyVsEnemyGroupNamedMatrix(sibCtx, out detail);
            }
            finally
            {
                Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
                UnityEngine.Object.DestroyImmediate(daedrothGo);
                UnityEngine.Object.DestroyImmediate(fireDaedraGo);
                UnityEngine.Object.DestroyImmediate(frostDaedraGo);
            }
        }

        /// <summary>
        /// Verifies multi-piece <c>PerPiece</c> vs. <c>HighestOnly</c> group+named stacking and
        /// live <c>Enemy -&gt; Player</c> incoming swings across <c>Daedroth</c>, <c>FireDaedra</c>, and <c>FrostDaedra</c>.
        /// </summary>
        private static bool VerifyEnemyVsPlayerGroupNamedStacking(
            PlayerEntity player,
            EnemyEntity daedroth,
            EnemyEntity fireDaedra,
            EnemyEntity frostDaedra,
            out string detail)
        {
            detail = "OK";
            CustomMaterialDefinition stackPieceDef = CustomMaterialRegistry.GetById(MAT_M6_STACK_PIECE);
            DaggerfallUnityItem cuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(cuirass, MAT_M6_STACK_PIECE);
            DaggerfallUnityItem helm = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Helm, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(helm, MAT_M6_STACK_PIECE);

            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
            player.ItemEquipTable.EquipItem(cuirass, alwaysEquip: true, playEquipSounds: false);
            player.ItemEquipTable.EquipItem(helm, alwaysEquip: true, playEquipSounds: false);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            stackPieceDef.DefenseStackMode = DefenseStackMode.PerPiece;
            int ppDaedroth = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, daedroth, (int)BodyParts.Chest);
            int ppFireDaedra = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, fireDaedra, (int)BodyParts.Chest);
            int ppFrostDaedra = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, frostDaedra, (int)BodyParts.Chest);

            stackPieceDef.DefenseStackMode = DefenseStackMode.HighestOnly;
            int hoDaedroth = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, daedroth, (int)BodyParts.Chest);
            int hoFireDaedra = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, fireDaedra, (int)BodyParts.Chest);
            int hoFrostDaedra = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, frostDaedra, (int)BodyParts.Chest);

            if (ppDaedroth != 44 || ppFireDaedra != -12 || ppFrostDaedra != 20 ||
                hoDaedroth != 22 || hoFireDaedra != -6 || hoFrostDaedra != 10)
            {
                detail = $"Multi-piece E->P group+named stacking failed (PerPiece={ppDaedroth}/{ppFireDaedra}/{ppFrostDaedra} vs 44/-12/20, HighestOnly={hoDaedroth}/{hoFireDaedra}/{hoFrostDaedra} vs 22/-6/10)";
                return false;
            }

            stackPieceDef.DefenseStackMode = DefenseStackMode.PerPiece;
            Suite12_CombatTestFixtures.SetPermissiveHitAc(player);
            int maxIncomingFromDaedroth = 0;
            int maxIncomingFromFireDaedra = 0;
            for (int s = 0; s != 25; s++)
            {
                player.MaxHealth = 2000;
                player.CurrentHealth = 2000;
                int d1 = Suite12_CombatTestFixtures.ExecuteLiveSwing(daedroth, player.EntityBehaviour, null);
                if (d1 > maxIncomingFromDaedroth) maxIncomingFromDaedroth = d1;

                player.MaxHealth = 2000;
                player.CurrentHealth = 2000;
                int d2 = Suite12_CombatTestFixtures.ExecuteLiveSwing(fireDaedra, player.EntityBehaviour, null);
                if (d2 > maxIncomingFromFireDaedra) maxIncomingFromFireDaedra = d2;
            }

            if (maxIncomingFromFireDaedra <= maxIncomingFromDaedroth + 20)
            {
                detail = $"Live E->P swings under PerPiece group+named armor failed (FireDaedraMax={maxIncomingFromFireDaedra} vs DaedrothMax={maxIncomingFromDaedroth})";
                return false;
            }
            return true;
        }

        private struct DaedraSiblingContext
        {
            public EnemyEntity Daedroth;
            public DaggerfallEntityBehaviour DaedrothBeh;
            public EnemyEntity FireDaedra;
            public DaggerfallEntityBehaviour FireDaedraBeh;
            public EnemyEntity FrostDaedra;
            public DaggerfallEntityBehaviour FrostDaedraBeh;
        }

        /// <summary>
        /// Verifies <c>Enemy -&gt; Enemy</c> overlapping parent-group and named-creature defense
        /// and offense across <c>Knight</c>, <c>OrcWarlord</c>, and the three <c>Daedra</c> siblings.
        /// </summary>
        private static bool VerifyEnemyVsEnemyGroupNamedMatrix(DaedraSiblingContext sib, out string detail)
        {
            detail = "OK";
            CustomMaterialDefinition stackPieceDef = CustomMaterialRegistry.GetById(MAT_M6_STACK_PIECE);

            GameObject knightAttGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_M6_KnightAtt", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 2000, new Vector3(-2f, 0f, 3f),
                out DaggerfallEntityBehaviour _, out EnemyEntity knightAtt);
            GameObject knightDefGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_M6_KnightDef", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 2000, new Vector3(-4f, 0f, 3f),
                out DaggerfallEntityBehaviour knightDefBeh, out EnemyEntity knightDef);
            GameObject orcDefGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_M6_OrcDef", MobileTypes.OrcWarlord, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 2000, new Vector3(-6f, 0f, 3f),
                out DaggerfallEntityBehaviour _, out EnemyEntity orcDef);
            try
            {
                orcDef.SetEnemyCareer(new MobileEnemy
                {
                    ID = (int)MobileTypes.OrcWarlord,
                    MinMetalToHit = WeaponMaterialTypes.Iron,
                    MinHealth = 2000,
                    MaxHealth = 2000,
                    MinDamage = 15,
                    MaxDamage = 20,
                    Level = 5,
                    LootTableKey = string.Empty
                }, EntityTypes.EnemyMonster);

                DaggerfallUnityItem kCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(kCuirass, MAT_M6_STACK_PIECE);
                DaggerfallUnityItem kHelm = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Helm, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(kHelm, MAT_M6_STACK_PIECE);
                knightDef.ItemEquipTable.Clear();
                knightDef.ItemEquipTable.EquipItem(kCuirass, alwaysEquip: true, playEquipSounds: false);
                knightDef.ItemEquipTable.EquipItem(kHelm, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(knightDef);

                stackPieceDef.DefenseStackMode = DefenseStackMode.PerPiece;
                int kPpDaedroth = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(knightDef, sib.Daedroth, (int)BodyParts.Chest);
                int kPpFireDaedra = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(knightDef, sib.FireDaedra, (int)BodyParts.Chest);
                int kPpFrostDaedra = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(knightDef, sib.FrostDaedra, (int)BodyParts.Chest);

                stackPieceDef.DefenseStackMode = DefenseStackMode.HighestOnly;
                int kHoDaedroth = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(knightDef, sib.Daedroth, (int)BodyParts.Chest);
                int kHoFireDaedra = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(knightDef, sib.FireDaedra, (int)BodyParts.Chest);
                int kHoFrostDaedra = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(knightDef, sib.FrostDaedra, (int)BodyParts.Chest);

                if (kPpDaedroth != 44 || kPpFireDaedra != -12 || kPpFrostDaedra != 20 ||
                    kHoDaedroth != 22 || kHoFireDaedra != -6 || kHoFrostDaedra != 10)
                {
                    detail = $"E->E Knight defender stacking failed (PerPiece={kPpDaedroth}/{kPpFireDaedra}/{kPpFrostDaedra}, HighestOnly={kHoDaedroth}/{kHoFireDaedra}/{kHoFrostDaedra})";
                    return false;
                }

                stackPieceDef.DefenseStackMode = DefenseStackMode.PerPiece;
                int eeMaxFromDaedroth = SwingEnemyVsEnemyPeak(sib.Daedroth, knightDefBeh, knightDef, null, 25);
                int eeMaxFromFrostDaedra = SwingEnemyVsEnemyPeak(sib.FrostDaedra, knightDefBeh, knightDef, null, 25);
                int eeMaxFromFireDaedra = SwingEnemyVsEnemyPeak(sib.FireDaedra, knightDefBeh, knightDef, null, 25);
                if (eeMaxFromFireDaedra <= eeMaxFromFrostDaedra || eeMaxFromFrostDaedra <= eeMaxFromDaedroth)
                {
                    detail = $"Live E->E swings vs armored Knight failed ordering (FireDaedra={eeMaxFromFireDaedra} > FrostDaedra={eeMaxFromFrostDaedra} > Daedroth={eeMaxFromDaedroth})";
                    return false;
                }

                knightAtt.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
                DaggerfallUnityItem enemyIntraSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(enemyIntraSword, MAT_M6_INTRA_OFF_WEP);
                knightAtt.ItemEquipTable.Clear();
                knightAtt.ItemEquipTable.EquipItem(enemyIntraSword, alwaysEquip: true, playEquipSounds: false);

                int eeOffDaedroth = SwingEnemyVsEnemyPeak(knightAtt, sib.DaedrothBeh, sib.Daedroth, enemyIntraSword, 25);
                int eeOffFrostDaedra = SwingEnemyVsEnemyPeak(knightAtt, sib.FrostDaedraBeh, sib.FrostDaedra, enemyIntraSword, 25);
                int eeOffFireDaedra = SwingEnemyVsEnemyPeak(knightAtt, sib.FireDaedraBeh, sib.FireDaedra, enemyIntraSword, 25);
                if (eeOffDaedroth <= eeOffFrostDaedra || eeOffFrostDaedra <= eeOffFireDaedra)
                {
                    detail = $"Live E->E Knight offensive overlap failed (Daedroth={eeOffDaedroth} > FrostDaedra={eeOffFrostDaedra} > FireDaedra={eeOffFireDaedra})";
                    return false;
                }

                CustomMaterialDefinition humComboDef = CustomMaterialRegistry.GetById(MAT_M6_HUM_COMBO_WEP);
                int humOffKnight = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(humComboDef.DamageVsTarget, knightDef);
                int humOffOrc = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(humComboDef.DamageVsTarget, orcDef);
                int humOffDaedroth = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(humComboDef.DamageVsTarget, sib.Daedroth);
                if (humOffKnight != 30 || humOffOrc != 15 || humOffDaedroth != 0)
                {
                    detail = $"Humanoid+Knight combo dict failed (Knight={humOffKnight}/30, OrcWarlord={humOffOrc}/15, Daedroth={humOffDaedroth}/0)";
                    return false;
                }
                return true;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(knightAttGo);
                UnityEngine.Object.DestroyImmediate(knightDefGo);
                UnityEngine.Object.DestroyImmediate(orcDefGo);
            }
        }

        /// <summary>
        /// Executes <paramref name="swings"/> live enemy-versus-enemy swings against <paramref name="defender"/>
        /// (resetting HP and permissive AC before each swing) and returns the highest single-hit damage dealt.
        /// </summary>
        private static int SwingEnemyVsEnemyPeak(
            EnemyEntity attacker,
            DaggerfallEntityBehaviour defenderBeh,
            EnemyEntity defender,
            DaggerfallUnityItem weapon,
            int swings)
        {
            int peak = 0;
            for (int i = 0; i != swings; i++)
            {
                defender.MaxHealth = 2000;
                defender.CurrentHealth = 2000;
                Suite12_CombatTestFixtures.SetPermissiveHitAc(defender);
                int dmg = Suite12_CombatTestFixtures.ExecuteLiveSwing(attacker, defenderBeh, weapon);
                if (dmg > peak) peak = dmg;
            }
            return peak;
        }

        /// <summary>
        /// Sets <paramref name="target"/> to 3,000 HP, casts a touch <c>Damage-Health</c> spell,
        /// clears spell bundles, and returns the exact HP lost.
        /// </summary>
        private static int CastTouchDamageAndMeasure(
                            DaggerfallEntityBehaviour casterBeh,
        DaggerfallEntityBehaviour targetBeh,
        DaggerfallEntity target,
        ElementTypes elem,
        int magnitude)
        {
            target.MaxHealth = Math.Max(target.MaxHealth, 3000);
            target.CurrentHealth = 3000;
            Suite12_CombatTestFixtures.CastLiveSpellByTargetType(casterBeh, targetBeh, TargetTypes.ByTouch, elem, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, magnitude);
            EntityEffectManager effMgr = targetBeh.GetComponent<EntityEffectManager>();
            effMgr?.ClearSpellBundles();
            return 3000 - target.CurrentHealth;
        }

        /// <summary>
        /// Executes <paramref name="swings"/> live swings against <paramref name="enemy"/> (resetting HP
        /// and permissive AC before each swing) and returns the highest single-hit damage dealt.
        /// </summary>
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

        /// <summary>
        /// Returns whether two enemies share either their expected test group key or their underlying DFU <see cref="DFCareer.EnemyGroups"/> category.
        /// </summary>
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

        /// <summary>
        /// Resolves the canonical CSF target group key (<c>Humanoid</c>, <c>Fey</c>, <c>Atronachs</c>, or DFU group name) for <paramref name="enemy"/>.
        /// </summary>
        private static string ResolveExpectedGroupKey(EnemyEntity enemy)
        {
            if (enemy.EntityType == EntityTypes.EnemyClass)
                return DFCareer.EnemyGroups.Humanoid.ToString();
            if (enemy.CareerIndex == (int)MonsterCareers.Imp ||
                enemy.CareerIndex == (int)MonsterCareers.Spriggan ||
                enemy.CareerIndex == (int)MonsterCareers.Nymph)
                return MonsterGroupNames.FEY;
            DFCareer.EnemyGroups grp = enemy.GetEnemyGroup();
            if (grp == DFCareer.EnemyGroups.None &&
                (enemy.CareerIndex == (int)MonsterCareers.FireAtronach ||
                 enemy.CareerIndex == (int)MonsterCareers.IronAtronach ||
                 enemy.CareerIndex == (int)MonsterCareers.FleshAtronach ||
                 enemy.CareerIndex == (int)MonsterCareers.IceAtronach))
                return MonsterGroupNames.ATRONACHS;
            return grp.ToString();
        }

        /// <summary>
        /// Registers all temporary materials exercised across Tests <c>12L.1</c> through <c>12L.6</c>.
        /// </summary>
        private static void RegisterEdgeMatrixMaterials()
        {
            // 12M.1 materials
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M1_ALL_POS,
                DisplayName = "OmniWard",
                ArmorRating = 6,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_ALL, 100 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M1_ALL_NEG,
                DisplayName = "OmniBane",
                ArmorRating = 6,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_ALL, -200 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_ALL, -15 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M1_ALL_MIXED,
                DisplayName = "OmniExceptFire",
                ArmorRating = 6,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_ALL, 100 },
                    { CombatDomainKeys.ELEMENT_FIRE, -200 }
                },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_ALL, 10 },
                    { CombatDomainKeys.ELEMENT_FIRE, -15 }
                }
            });
            // 12M.2 materials
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M2_MAT_A_HIGH,
                DisplayName = "StackHighA",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                MaxStackBonus = 12,
                FlatDamageReduction = 8,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 15 } },
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, -200 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 10 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M2_MAT_B_CAP,
                DisplayName = "StackCapB",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.PerPiece,
                MaxStackBonus = 14,
                FlatDamageReduction = 6,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 10 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 8 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M2_MAT_C_CURSED,
                DisplayName = "StackCurseC",
                ArmorRating = 2,
                DefenseStackMode = DefenseStackMode.PerPiece,
                FlatDamageReduction = -5,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, -7 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, -6 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M2_MAT_D_SHIELD,
                DisplayName = "StackShieldD",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.VanillaParity,
                FlatDamageReduction = 4,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 6 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 5 } }
            });
            // 12M.3 materials
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M3_POIS_HALF_PERPIECE,
                DisplayName = "AntivenomPerPiece",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.PerPiece,
                PoisonDurationMultiplier = 0.5f
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M3_POIS_HALF_HIGHEST,
                DisplayName = "AntivenomHighest",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                PoisonDurationMultiplier = 0.5f
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M3_POIS_CURSE_PERPIECE,
                DisplayName = "VenomMagnet",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.PerPiece,
                PoisonDurationMultiplier = 1.5f
            });
            // 12M.4 combined named+group weapon
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M4_DAEDROTH_COMBO,
                DisplayName = "DaedrothSlayer",
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { MonsterGroupNames.MONSTER_DAEDROTH, 20 },
                    { MonsterGroupNames.DAEDRA, 15 }
                },
                ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { MonsterGroupNames.MONSTER_DAEDROTH, 40 },
                    { MonsterGroupNames.DAEDRA, 30 }
                }
            });
            // 12M.5 shop & loot materials
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M5_SHOP_ONLY,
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
                MaterialId = MAT_M5_LOOT_ONLY,
                DisplayName = "DungeonLootAlloy",
                DropWeight = 100000f,
                AllowShops = false,
                AllowLoot = true,
                MinPlayerLevel = 1
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M5_HIGH_LVL_SHOP,
                DisplayName = "MasterworkShopAlloy",
                DropWeight = 100000f,
                AllowShops = true,
                AllowLoot = false,
                MinPlayerLevel = 25
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M5_ZERO_WEIGHT,
                DisplayName = "ZeroWeightAlloy",
                DropWeight = 0f,
                AllowShops = true,
                AllowLoot = true,
                MinPlayerLevel = 1
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M5_TAG_ARMOR,
                DisplayName = "TagArmorAlloy",
                TargetWeaponTags = new List<string> { "Armor" }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M5_TAG_WEAPON,
                DisplayName = "TagWeaponAlloy",
                TargetWeaponTags = new List<string> { "Weapon" }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M5_TAG_SHIELD,
                DisplayName = "TagShieldAlloy",
                TargetWeaponTags = new List<string> { "Shield" }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M5_TAG_LONGSWORD,
                DisplayName = "TagLongswordAlloy",
                TargetWeaponTags = new List<string> { CombatDomainKeys.WEAPON_LONGSWORD }
            });

            // 12M.6 intra-group multiple named creatures + parent group materials
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M6_INTRA_OFF_WEP,
                DisplayName = "IntraDaedraBlade",
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { MonsterGroupNames.DAEDRA, 12 },
                    { MonsterGroupNames.MONSTER_DAEDROTH, 20 },
                    { MonsterGroupNames.MONSTER_FIRE_DAEDRA, -18 }
                },
                ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { MonsterGroupNames.DAEDRA, 30 },
{ MonsterGroupNames.MONSTER_DAEDROTH, 40 },
{ MonsterGroupNames.MONSTER_FIRE_DAEDRA, -10 }
}
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M6_OPPOSING_DEF,
                DisplayName = "OpposingDaedraWard",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
{
{ MonsterGroupNames.DAEDRA, 15 },
{ MonsterGroupNames.MONSTER_DAEDROTH, -22 },
{ MonsterGroupNames.MONSTER_FIRE_DAEDRA, 10 }
},
                DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
{
{ MonsterGroupNames.DAEDRA, 15 },
{ MonsterGroupNames.MONSTER_DAEDROTH, -22 },
{ MonsterGroupNames.MONSTER_FIRE_DAEDRA, 10 }
}
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M6_STACK_PIECE,
                DisplayName = "StackDaedraPlate",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.PerPiece,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
{
{ MonsterGroupNames.DAEDRA, 10 },
{ MonsterGroupNames.MONSTER_DAEDROTH, 12 },
{ MonsterGroupNames.MONSTER_FIRE_DAEDRA, -16 }
}
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M6_HUM_COMBO_WEP,
                DisplayName = "KnightSlayerBlade",
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
{
{ CombatDomainKeys.TARGET_HUMANOID, 15 },
{ MonsterGroupNames.CLASS_KNIGHT, 15 }
},
                ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
{
{ CombatDomainKeys.TARGET_HUMANOID, 25 },
{ MonsterGroupNames.CLASS_KNIGHT, 25 }
}
            });
        }
    }
}