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
    internal static class Suite12_MagicMaterialExhaustiveMatrixTests
    {
        private static readonly string[] AllOnHitSpellKeys =
        {
            "Damage-Health",
            "ContinuousDamage-Health",
            "Paralyze",
            "Silence",
            "SoulTrap",
            "Drain-Strength",
            "Transfer-Health",
            "Damage-Fatigue",
            "Damage-SpellPoints",
            "Chameleon-True",
            "Invisibility-True",
            "Shield",
            "SpellReflection",
            "Disintegrate"
        };

        private static readonly ElementTypes[] AllFiveElements =
        {
            ElementTypes.Fire,
            ElementTypes.Cold,
            ElementTypes.Shock,
            ElementTypes.Poison,
            ElementTypes.Magic
        };

        private static readonly string[] AllFiveElementNames =
        {
            "Fire",
            "Cold",
            "Shock",
            "Poison",
            "Magic"
        };

        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12L] Running Exhaustive Weapon-OnHit Spell Matrix & Element x Resistance/SavingThrow/Vulnerability Matrix...");

            RegisterMatrixMaterials();
            CustomMaterialFormulaHooks.ReverifyOverrides();
            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);

            player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
            player.MaxHealth = Math.Max(player.MaxHealth, 2000);
            player.CurrentHealth = 2000;
            player.MaxMagicka = Math.Max(player.MaxMagicka, 1000);
            player.CurrentMagicka = 500;

            // 12L.1: Exhaustive 14-spell ApplyEffectOnHit Weapon Matrix (P->E, E->E, E->P + SoulTrap on EnemyMonster)
            bool onHitMatrixOk = VerifyExhaustiveOnHitSpellMatrix(player, out string onHitDetail);
            if (!onHitMatrixOk)
                Debug.LogWarning($"[12L.1-Diag] {onHitDetail}");
            CustomSkillTestHarness.Assert(
                onHitMatrixOk,
                $"12L.1: Exhaustive 14-spell ApplyEffectOnHit weapon matrix failed ({onHitDetail})",
                ref passed, ref total, failures);

            // 12L.2: ApplyEffectOnHit Weapons vs Defender Loadout Mixes (Pure Vanilla, Pure Custom, Mixed Custom + Vanilla)
            bool onHitLoadoutsOk = VerifyOnHitWeaponsVsArmorLoadouts(player, out string loadoutDetail);
            if (!onHitLoadoutsOk)
                Debug.LogWarning($"[12L.2-Diag] {loadoutDetail}");
            CustomSkillTestHarness.Assert(
                onHitLoadoutsOk,
                $"12L.2: ApplyEffectOnHit weapons vs Vanilla/Custom/Mixed armor loadouts failed ({loadoutDetail})",
                ref passed, ref total, failures);

            // 12L.3: Exhaustive Element x Resistance / SavingThrow / Vulnerability Spell Matrix (Vanilla, Custom, Mixed)
            bool elementMatrixOk = VerifyExhaustiveElementResistanceMatrix(player, out string elemDetail);
            if (!elementMatrixOk)
                Debug.LogWarning($"[12L.3-Diag] {elemDetail}");
            CustomSkillTestHarness.Assert(
                elementMatrixOk,
                $"12L.3: Exhaustive Element x Resistance/SavingThrow/Vulnerability spell matrix failed ({elemDetail})",
                ref passed, ref total, failures);

            // 12L.4: Multi-Piece Custom + Vanilla Elemental Stacking (PerPiece vs HighestOnly) & Broken Gear Suspension
            bool stackAndBreakOk = VerifyElementalStackingAndBreakage(player, out string stackDetail);
            if (!stackAndBreakOk)
                Debug.LogWarning($"[12L.4-Diag] {stackDetail}");
            CustomSkillTestHarness.Assert(
                stackAndBreakOk,
                $"12L.4: Multi-piece custom+vanilla elemental stacking / breakage under live spells failed ({stackDetail})",
                ref passed, ref total, failures);
        }

        private static bool VerifyExhaustiveOnHitSpellMatrix(PlayerEntity player, out string detail)
        {
            detail = "OK";
            CustomMaterialDefinition wepDef = CustomMaterialRegistry.GetById("csf_s12_mat_onhit_wep");
            DaggerfallUnityItem spellBlade = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(spellBlade, "csf_s12_mat_onhit_wep");

            EntityEffectManager playerEffMgr = player.EntityBehaviour.GetComponent<EntityEffectManager>();
            int savedStr = player.Stats.GetPermanentStatValue(DFCareer.Stats.Strength);
            int savedWil = player.Stats.GetPermanentStatValue(DFCareer.Stats.Willpower);
            int savedLck = player.Stats.GetPermanentStatValue(DFCareer.Stats.Luck);
            DFCareer.Tolerance savedMagicTol = player.Career != null ? player.Career.Magic : DFCareer.Tolerance.Normal;

            GameObject enemyAttGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_L1_Attacker", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 500, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour _, out EnemyEntity enemyAtt);

            GameObject enemyDefGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_L1_Defender", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 2000, new Vector3(0f, 0f, 4f),
                out DaggerfallEntityBehaviour enemyDefBeh, out EnemyEntity enemyDef);

            GameObject skelDefGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_L1_SkelDefender", MobileTypes.SkeletalWarrior, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 2000, new Vector3(0f, 0f, 5f),
                out DaggerfallEntityBehaviour skelDefBeh, out EnemyEntity skelDef);

            try
            {
                if (player.Career != null)
                    player.Career.Magic = DFCareer.Tolerance.CriticalWeakness;
                enemyAtt.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);

                if (enemyDef.Career != null)
                {
                    enemyDef.Career.Paralysis = DFCareer.Tolerance.Normal;
                    enemyDef.Career.Magic = DFCareer.Tolerance.CriticalWeakness;
                }
                if (skelDef.Career != null)
                {
                    skelDef.Career.Paralysis = DFCareer.Tolerance.Normal;
                    skelDef.Career.Magic = DFCareer.Tolerance.CriticalWeakness;
                }

                EntityEffectManager enemyDefEffMgr = enemyDefGo.GetComponent<EntityEffectManager>();
                EntityEffectManager skelDefEffMgr = skelDefGo.GetComponent<EntityEffectManager>();

                for (int i = 0; i != AllOnHitSpellKeys.Length; i++)
                {
                    string key = AllOnHitSpellKeys[i];
                    wepDef.ApplyEffectOnHit = key;
                    wepDef.EffectMagnitude = key == "Damage-Health" ? 40 : 60;
                    wepDef.EffectDuration = 3;

                    // SoulTrap targets EnemyMonster (SkeletalWarrior) for P->E and E->E
                    DaggerfallEntityBehaviour defBeh = key == "SoulTrap" ? skelDefBeh : enemyDefBeh;
                    EnemyEntity defEnt = key == "SoulTrap" ? skelDef : enemyDef;
                    EntityEffectManager defMgr = key == "SoulTrap" ? skelDefEffMgr : enemyDefEffMgr;

                    // 1) Player -> Enemy
                    ResetTargetForOnHit(defEnt, defMgr);
                    int hpBeforePe = defEnt.CurrentHealth;
                    int dmgPe = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, defBeh, spellBlade);
                    FlushEffectManager(defMgr);
                    if (!CheckOnHitOutcome(key, defEnt, defMgr, hpBeforePe, dmgPe))
                    {
                        detail = $"P->E failed for {key} (dmg={dmgPe}, hp={defEnt.CurrentHealth}/{hpBeforePe}, effCount={defMgr.EffectCount})";
                        return false;
                    }
                    defMgr.CureAllAttributes();
                    defMgr.ClearSpellBundles();

                    // 2) Enemy -> Enemy
                    ResetTargetForOnHit(defEnt, defMgr);
                    int hpBeforeEe = defEnt.CurrentHealth;
                    int dmgEe = Suite12_CombatTestFixtures.ExecuteLiveSwing(enemyAtt, defBeh, spellBlade);
                    FlushEffectManager(defMgr);
                    if (!CheckOnHitOutcome(key, defEnt, defMgr, hpBeforeEe, dmgEe))
                    {
                        detail = $"E->E failed for {key} (dmg={dmgEe}, hp={defEnt.CurrentHealth}/{hpBeforeEe}, effCount={defMgr.EffectCount})";
                        return false;
                    }
                    defMgr.CureAllAttributes();
                    defMgr.ClearSpellBundles();

                    // 3) Enemy -> Player (skip SoulTrap and Disintegrate so player is not killed)
                    if (key != "SoulTrap" && key != "Disintegrate")
                    {
                        ResetTargetForOnHit(player, playerEffMgr);
                        int hpBeforeEp = player.CurrentHealth;
                        int dmgEp = Suite12_CombatTestFixtures.ExecuteLiveSwing(enemyAtt, player.EntityBehaviour, spellBlade);
                        FlushEffectManager(playerEffMgr);
                        if (!CheckOnHitOutcome(key, player, playerEffMgr, hpBeforeEp, dmgEp))
                        {
                            detail = $"E->P failed for {key} (dmg={dmgEp}, hp={player.CurrentHealth}/{hpBeforeEp}, effCount={playerEffMgr.EffectCount})";
                            return false;
                        }
                        playerEffMgr.CureAllAttributes();
                        playerEffMgr.ClearSpellBundles();
                    }
                }
                return true;
            }
            finally
            {
                if (player.Career != null)
                    player.Career.Magic = savedMagicTol;
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Strength, savedStr);
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, savedWil);
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, savedLck);
                player.IsParalyzed = false;
                player.IsSilenced = false;
                player.MagicalConcealmentFlags = MagicalConcealmentFlags.None;
                playerEffMgr?.CureAllAttributes();
                playerEffMgr?.ClearSpellBundles();
                UnityEngine.Object.DestroyImmediate(enemyAttGo);
                UnityEngine.Object.DestroyImmediate(enemyDefGo);
                UnityEngine.Object.DestroyImmediate(skelDefGo);
            }
        }
        private static bool VerifyOnHitWeaponsVsArmorLoadouts(PlayerEntity player, out string detail)
        {
            detail = "OK";
            CustomMaterialDefinition wepDef = CustomMaterialRegistry.GetById("csf_s12_mat_onhit_wep");
            DaggerfallUnityItem spellBlade = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(spellBlade, "csf_s12_mat_onhit_wep");
            GameObject enemyGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
            "CSF_S12_L2_LoadoutEnemy", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 3000, new Vector3(0f, 0f, 3f),
            out DaggerfallEntityBehaviour enemyBeh, out EnemyEntity enemy);
            try
            {
                if (enemy.Career != null)
                {
                    enemy.Career.Paralysis = DFCareer.Tolerance.Normal;
                    enemy.Career.Magic = DFCareer.Tolerance.CriticalWeakness;
                }
                EntityEffectManager enemyEffMgr = enemyGo.GetComponent<EntityEffectManager>();
                DaggerfallUnityItem vanillaCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Steel);
                DaggerfallUnityItem vanillaGreaves = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Greaves, ArmorMaterialTypes.Steel);
                DaggerfallUnityItem customMagicImmuneCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(customMagicImmuneCuirass, "csf_s12_mat_magic_immune");
                DaggerfallUnityItem customMagicDrCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(customMagicDrCuirass, "csf_s12_mat_magic_dr15");
                DaggerfallUnityItem customMagicVulnCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(customMagicVulnCuirass, "csf_s12_mat_magic_vuln15");
                // A) Pure Vanilla Armor: Damage-Health(50) on-hit deals physical + ~50 spell damage (>= 51 total) and Paralyze lands
                enemy.ItemEquipTable.Clear();
                enemy.ItemEquipTable.EquipItem(vanillaCuirass, alwaysEquip: true, playEquipSounds: false);
                enemy.ItemEquipTable.EquipItem(vanillaGreaves, alwaysEquip: true, playEquipSounds: false);
                wepDef.ApplyEffectOnHit = "Damage-Health";
                wepDef.EffectMagnitude = 50;
                ResetTargetForOnHit(enemy, enemyEffMgr);
                int dmgVsVanilla = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, enemyBeh, spellBlade);
                enemyEffMgr.ClearSpellBundles();
                wepDef.ApplyEffectOnHit = "Paralyze";
                ResetTargetForOnHit(enemy, enemyEffMgr);
                Suite12_CombatTestFixtures.ExecuteLiveSwing(player, enemyBeh, spellBlade);
                FlushEffectManager(enemyEffMgr);
                bool paraVsVanilla = enemy.IsParalyzed;
                enemyEffMgr.ClearSpellBundles();
                if (dmgVsVanilla < 60 || !paraVsVanilla)
                {
                    detail = $"Pure vanilla armor check failed (dmg={dmgVsVanilla}/60+, para={paraVsVanilla})";
                    return false;
                }
                // B) Pure Custom Magic-Immune Armor (+100 Magic Save): Damage-Health(50) spell bonus is negated (0 spell dmg -> total <= 58)
                enemy.ItemEquipTable.Clear();
                enemy.ItemEquipTable.EquipItem(customMagicImmuneCuirass, alwaysEquip: true, playEquipSounds: false);
                wepDef.ApplyEffectOnHit = "Damage-Health";
                wepDef.EffectMagnitude = 50;
                ResetTargetForOnHit(enemy, enemyEffMgr);
                int dmgVsCustomImmune = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, enemyBeh, spellBlade);
                enemyEffMgr.ClearSpellBundles();
                if (dmgVsCustomImmune <= 0 || dmgVsCustomImmune > 58)
                {
                    detail = $"Pure custom Magic-immune armor failed to block on-hit spell damage (dmg={dmgVsCustomImmune})";
                    return false;
                }
                // C) Pure Custom Magic DR (+15) vs Vulnerability (-15) on Damage-Health(40) on-hit weapon
                enemy.ItemEquipTable.Clear();
                enemy.ItemEquipTable.EquipItem(customMagicDrCuirass, alwaysEquip: true, playEquipSounds: false);
                wepDef.ApplyEffectOnHit = "Damage-Health";
                wepDef.EffectMagnitude = 40;
                int minDrTotal = int.MaxValue;
                for (int s = 0; s != 6; s++)
                {
                    ResetTargetForOnHit(enemy, enemyEffMgr);
                    int d = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, enemyBeh, spellBlade);
                    if (d < minDrTotal) minDrTotal = d;
                    enemyEffMgr.ClearSpellBundles();
                }
                enemy.ItemEquipTable.Clear();
                enemy.ItemEquipTable.EquipItem(customMagicVulnCuirass, alwaysEquip: true, playEquipSounds: false);
                int maxVulnTotal = 0;
                for (int s = 0; s != 6; s++)
                {
                    ResetTargetForOnHit(enemy, enemyEffMgr);
                    int d = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, enemyBeh, spellBlade);
                    if (d > maxVulnTotal) maxVulnTotal = d;
                    enemyEffMgr.ClearSpellBundles();
                }
                if (maxVulnTotal <= minDrTotal + 15)
                {
                    detail = $"Custom Magic DR vs Vuln on-hit spread failed (minDrTotal={minDrTotal}, maxVulnTotal={maxVulnTotal})";
                    return false;
                }
                // D) Mixed Loadout (Custom Magic-Immune Cuirass + Vanilla Steel Greaves): still blocks on-hit Magic damage cleanly
                enemy.ItemEquipTable.Clear();
                enemy.ItemEquipTable.EquipItem(customMagicImmuneCuirass, alwaysEquip: true, playEquipSounds: false);
                enemy.ItemEquipTable.EquipItem(vanillaGreaves, alwaysEquip: true, playEquipSounds: false);
                ResetTargetForOnHit(enemy, enemyEffMgr);
                int dmgVsMixed = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, enemyBeh, spellBlade);
                enemyEffMgr.ClearSpellBundles();
                if (dmgVsMixed <= 0 || dmgVsMixed > 58)
                {
                    detail = $"Mixed custom+vanilla armor failed to block on-hit spell damage (dmg={dmgVsMixed})";
                    return false;
                }
                return true;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(enemyGo);
            }
        }
        private static bool VerifyExhaustiveElementResistanceMatrix(PlayerEntity player, out string detail)
        {
            detail = "OK";
            GameObject enemyGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
            "CSF_S12_L3_ElemEnemy", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 3000, new Vector3(0f, 0f, 3f),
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
                }
                DaggerfallUnityItem vanillaGreaves = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Greaves, ArmorMaterialTypes.Steel);
                // Test every one of the 5 elements (Fire, Cold, Shock, Poison, Magic) across:
                //   1) Pure Vanilla Armor (unmitigated ~32..40)
                //   2) Mixed Custom Immunity (+100 Save) + Vanilla Greaves (0 damage on target element, ~32..40 on non-matching element)
                //   3) Pure Custom Flat DR (+15 DR, -200 Save) (~20..26 damage)
                //   4) Pure Custom Flat Vulnerability (-15 DR, -200 Save) (~44..56 damage)
                for (int e = 0; e != AllFiveElements.Length; e++)
                {
                    ElementTypes elem = AllFiveElements[e];
                    string elemName = AllFiveElementNames[e];
                    ElementTypes otherElem = AllFiveElements[(e + 1) % AllFiveElements.Length];
                    string immId = $"csf_s12_mat_imm_{elemName}";
                    string drId = $"csf_s12_mat_dr_{elemName}";
                    string vulnId = $"csf_s12_mat_vuln_{elemName}";
                    CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                    {
                        MaterialId = immId,
                        DisplayName = $"{elemName}Imm",
                        ArmorRating = 6,
                        DefenseStackMode = DefenseStackMode.HighestOnly,
                        SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { elemName, 100 } }
                    });
                    CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                    {
                        MaterialId = drId,
                        DisplayName = $"{elemName}Ward",
                        ArmorRating = 6,
                        DefenseStackMode = DefenseStackMode.HighestOnly,
                        SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { elemName, -200 } },
                        ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { elemName, 15 } }
                    });
                    CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                    {
                        MaterialId = vulnId,
                        DisplayName = $"{elemName}Bane",
                        ArmorRating = 6,
                        DefenseStackMode = DefenseStackMode.HighestOnly,
                        SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { elemName, -200 } },
                        ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { elemName, -15 } }
                    });
                    // 1) Pure Vanilla
                    enemy.ItemEquipTable.Clear();
                    enemy.ItemEquipTable.EquipItem(vanillaGreaves, alwaysEquip: true, playEquipSounds: false);
                    int vanLoss = CastSpellAndMeasureLoss(player.EntityBehaviour, enemyBeh, enemy, elem, 40);
                    if (vanLoss < 30 || vanLoss > 40)
                    {
                        detail = $"Pure vanilla armor failed baseline for {elemName} (loss={vanLoss}/30..40)";
                        return false;
                    }
                    // 2) Mixed Custom Immunity + Vanilla Greaves (0 on elem, 30..40 on otherElem)
                    DaggerfallUnityItem immCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(immCuirass, immId);
                    enemy.ItemEquipTable.Clear();
                    enemy.ItemEquipTable.EquipItem(immCuirass, alwaysEquip: true, playEquipSounds: false);
                    enemy.ItemEquipTable.EquipItem(vanillaGreaves, alwaysEquip: true, playEquipSounds: false);
                    int immLoss = CastSpellAndMeasureLoss(player.EntityBehaviour, enemyBeh, enemy, elem, 40);
                    int otherLoss = CastSpellAndMeasureLoss(player.EntityBehaviour, enemyBeh, enemy, otherElem, 40);
                    if (immLoss != 0 || otherLoss < 30 || otherLoss > 40)
                    {
                        detail = $"Mixed custom immunity failed for {elemName} (immLoss={immLoss}/0, other[{otherElem}]={otherLoss}/30..40)";
                        return false;
                    }
                    // 3) Pure Custom Flat DR (+15)
                    DaggerfallUnityItem drCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(drCuirass, drId);
                    enemy.ItemEquipTable.Clear();
                    enemy.ItemEquipTable.EquipItem(drCuirass, alwaysEquip: true, playEquipSounds: false);
                    int drLoss = CastSpellAndMeasureLoss(player.EntityBehaviour, enemyBeh, enemy, elem, 40);
                    if (drLoss < 15 || drLoss > 28)
                    {
                        detail = $"Custom +15 DR failed for {elemName} (drLoss={drLoss}/15..28)";
                        return false;
                    }
                    // 4) Pure Custom Vulnerability (-15 DR)
                    DaggerfallUnityItem vulnCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(vulnCuirass, vulnId);
                    enemy.ItemEquipTable.Clear();
                    enemy.ItemEquipTable.EquipItem(vulnCuirass, alwaysEquip: true, playEquipSounds: false);
                    int vulnLoss = CastSpellAndMeasureLoss(player.EntityBehaviour, enemyBeh, enemy, elem, 40);
                    if (vulnLoss < 42 || vulnLoss > 58)
                    {
                        detail = $"Custom -15 vulnerability failed for {elemName} (vulnLoss={vulnLoss}/42..58)";
                        return false;
                    }
                }
                // 5) "Elemental" catch-all (Save -200, DR +12 for Fire/Cold/Shock; 0 bleed onto Poison & Magic)
                DaggerfallUnityItem elemAllCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(elemAllCuirass, "csf_s12_mat_elem_catchall");
                enemy.ItemEquipTable.Clear();
                enemy.ItemEquipTable.EquipItem(elemAllCuirass, alwaysEquip: true, playEquipSounds: false);
                int fLoss = CastSpellAndMeasureLoss(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Fire, 40);
                int cLoss = CastSpellAndMeasureLoss(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Cold, 40);
                int sLoss = CastSpellAndMeasureLoss(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Shock, 40);
                int pLoss = CastSpellAndMeasureLoss(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Poison, 40);
                int mLoss = CastSpellAndMeasureLoss(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Magic, 40);
                if (fLoss < 20 || fLoss > 32 || cLoss < 20 || cLoss > 32 || sLoss < 20 || sLoss > 32 ||
                pLoss < 32 || pLoss > 40 || mLoss < 32 || mLoss > 40)
                {
                    detail = $"Elemental catch-all failed (F={fLoss}, C={cLoss}, S={sLoss}, P={pLoss}, M={mLoss})";
                    return false;
                }
                return true;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(enemyGo);
            }
        }
        private static bool VerifyElementalStackingAndBreakage(PlayerEntity player, out string detail)
        {
            detail = "OK";
            GameObject enemyGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
            "CSF_S12_L4_StackEnemy", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 3000, new Vector3(0f, 0f, 3f),
            out DaggerfallEntityBehaviour enemyBeh, out EnemyEntity enemy);
            try
            {
                enemy.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 1);
                enemy.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 1);
                if (enemy.Career != null)
                {
                    enemy.Career.Magic = DFCareer.Tolerance.CriticalWeakness;
                    enemy.Career.Fire = DFCareer.Tolerance.CriticalWeakness;
                }
                CustomMaterialDefinition pieceDef = CustomMaterialRegistry.GetById("csf_s12_mat_fire_stack_piece");
                DaggerfallUnityItem fireCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(fireCuirass, "csf_s12_mat_fire_stack_piece");
                DaggerfallUnityItem fireHelm = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Helm, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(fireHelm, "csf_s12_mat_fire_stack_piece");
                DaggerfallUnityItem vanillaGreaves = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Greaves, ArmorMaterialTypes.Steel);
                enemy.ItemEquipTable.Clear();
                enemy.ItemEquipTable.EquipItem(fireCuirass, alwaysEquip: true, playEquipSounds: false);
                enemy.ItemEquipTable.EquipItem(fireHelm, alwaysEquip: true, playEquipSounds: false);
                enemy.ItemEquipTable.EquipItem(vanillaGreaves, alwaysEquip: true, playEquipSounds: false);
                // PerPiece: 2 pieces x 10 Fire DR = 20 DR -> 40 - 20 = ~16..22 loss
                pieceDef.DefenseStackMode = DefenseStackMode.PerPiece;
                int perPieceLoss = CastSpellAndMeasureLoss(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Fire, 40);
                // HighestOnly: max 10 Fire DR -> 40 - 10 = ~24..32 loss
                pieceDef.DefenseStackMode = DefenseStackMode.HighestOnly;
                int highestLoss = CastSpellAndMeasureLoss(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Fire, 40);
                // Broken gear (currentCondition = 0): 0 custom DR -> full ~32..40 loss
                fireCuirass.currentCondition = 0;
                fireHelm.currentCondition = 0;
                int brokenLoss = CastSpellAndMeasureLoss(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Fire, 40);
                if (perPieceLoss < 14 || perPieceLoss > 24 ||
                highestLoss < 24 || highestLoss > 34 ||
                brokenLoss < 32 || brokenLoss > 40)
                {
                    detail = $"Stacking/breakage loss mismatch (perPiece={perPieceLoss}/14..24, highest={highestLoss}/24..34, broken={brokenLoss}/32..40)";
                    return false;
                }
                return true;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(enemyGo);
            }
        }
        private static int CastSpellAndMeasureLoss(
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
        private static void ResetTargetForOnHit(DaggerfallEntity entity, EntityEffectManager effMgr)
        {
            effMgr.CureAllAttributes();
            effMgr.ClearSpellBundles();
            entity.IsParalyzed = false;
            entity.IsSilenced = false;
            entity.MagicalConcealmentFlags = MagicalConcealmentFlags.None;
            if (entity is EnemyEntity enemy)
                enemy.SoulTrapActive = false;
            entity.Stats.SetPermanentStatValue(DFCareer.Stats.Strength, 50);
            entity.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 1);
            entity.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 1);
            entity.MaxHealth = Math.Max(entity.MaxHealth, 2000);
            entity.CurrentHealth = 2000;
            entity.CurrentFatigue = 300;
            entity.CurrentMagicka = 300;
            Suite12_CombatTestFixtures.SetPermissiveHitAc(entity);
        }
        private static void FlushEffectManager(EntityEffectManager effMgr)
        {
            uint beforeTime = DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.ToClassicDaggerfallTime();
            try
            {
                effMgr.SendMessage("DoConstantEffects", SendMessageOptions.DontRequireReceiver);
                DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.RaiseTime(60);
                effMgr.SendMessage("EntityEffectBroker_OnNewMagicRound", SendMessageOptions.DontRequireReceiver);
                DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.RaiseTime(60);
                effMgr.SendMessage("EntityEffectBroker_OnNewMagicRound", SendMessageOptions.DontRequireReceiver);
                effMgr.SendMessage("UpdateEntityMods", SendMessageOptions.DontRequireReceiver);
            }
            finally
            {
                DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.FromClassicDaggerfallTime(beforeTime);
            }
        }
        private static bool CheckOnHitOutcome(
        string effectKey,
        DaggerfallEntity target,
        EntityEffectManager targetEffMgr,
        int hpBefore,
        int physicalDmgDealt)
        {
            switch (effectKey)
            {
                case "Damage-Health":
                    return physicalDmgDealt > 0 && target.CurrentHealth <= hpBefore - physicalDmgDealt;
                case "ContinuousDamage-Health":
                    return target.CurrentHealth < hpBefore - physicalDmgDealt;
                case "Paralyze":
                    return target.IsParalyzed;
                case "Silence":
                    return target.IsSilenced;
                case "SoulTrap":
                    return target is EnemyEntity enemy && enemy.SoulTrapActive;
                case "Drain-Strength":
                    return target.Stats.GetLiveStatValue(DFCareer.Stats.Strength) != 50;
                case "Transfer-Health":
                    return target.CurrentHealth < hpBefore;
                case "Damage-Fatigue":
                    return target.CurrentFatigue != 300;
                case "Damage-SpellPoints":
                    return target.CurrentMagicka != 300;
                case "Disintegrate":
                    return target.CurrentHealth <= 0;
                case "Chameleon-True":
                    return (target.MagicalConcealmentFlags & MagicalConcealmentFlags.BlendingTrue) == MagicalConcealmentFlags.BlendingTrue ||
                    (targetEffMgr.EffectBundles != null && targetEffMgr.EffectBundles.Length != 0);
                case "Invisibility-True":
                    return (target.MagicalConcealmentFlags & MagicalConcealmentFlags.InvisibleTrue) == MagicalConcealmentFlags.InvisibleTrue ||
                    (targetEffMgr.EffectBundles != null && targetEffMgr.EffectBundles.Length != 0);
                case "Shield":
                    return targetEffMgr.FindIncumbentEffect<Shield>() != null;
                case "SpellReflection":
                    return targetEffMgr.FindIncumbentEffect<SpellReflection>() != null;
                default:
                    return false;
            }
        }
        private static void RegisterMatrixMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_mat_onhit_wep",
                DisplayName = "Arcaneblade",
                DamageModifier = 4,
                ToHitModifier = 100,
                ApplyEffectOnHit = "Paralyze",
                EffectChance = 100,
                EffectMagnitude = 60,
                EffectDuration = 3
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_mat_magic_immune",
                DisplayName = "Nullplate",
                ArmorRating = 6,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Magic", 100 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_mat_magic_dr15",
                DisplayName = "Spellward",
                ArmorRating = 6,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Magic", -200 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Magic", 15 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_mat_magic_vuln15",
                DisplayName = "Hexplate",
                ArmorRating = 6,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Magic", -200 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Magic", -15 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_mat_elem_catchall",
                DisplayName = "Prismward",
                ArmorRating = 6,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
{
{ "Fire", -200 },
{ "Cold", -200 },
{ "Shock", -200 },
{ "Poison", -200 },
{ "Magic", -200 }
},
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
{
{ "Elemental", 12 }
}
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_mat_fire_stack_piece",
                DisplayName = "Pyroscale",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.PerPiece,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Fire", -200 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Fire", 10 } }
            });
        }
    }
}