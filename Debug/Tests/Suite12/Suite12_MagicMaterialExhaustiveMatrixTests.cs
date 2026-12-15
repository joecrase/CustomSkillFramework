using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 12K: Exhaustive magic-and-material interaction matrix verifying all 15
    /// <c>ApplyEffectOnHit</c> weapon spells across combat directions, defender armor loadouts
    /// (Pure Vanilla, Pure Custom, Mixed), all 5 elements across immunity/DR/vulnerability wards,
    /// and multi-piece elemental stacking and broken-gear suspension.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 12K.1   | 15 ApplyEffectOnHit spells across P-&gt;E, E-&gt;E, E-&gt;P    | Every spell activates on defender (SoulTrap on undead)
    /// 12K.2   | On-hit weapon vs Vanilla, Custom Immune, DR/Vuln &amp; Mix| Vanilla takes full effect; immune/DR/vuln scale damage
    /// 12K.3   | All 5 elements x Vanilla, Mixed Imm, +15 DR, -15 Vuln | Immunity blocks own element; DR/Vuln &amp; Elemental match
    /// 12K.4   | 2-piece Fire ward in PerPiece, HighestOnly &amp; Broken   | PerPiece stacks 20 DR, HighestOnly 10 DR, Broken 0 DR
    /// </code>
    /// </remarks>
    internal static class Suite12_MagicMaterialExhaustiveMatrixTests
    {
        private const string MAT_ONHIT_WEP = "csf_s12_mat_onhit_wep";
        private const string MAT_MAGIC_IMMUNE = "csf_s12_mat_magic_immune";
        private const string MAT_MAGIC_DR15 = "csf_s12_mat_magic_dr15";
        private const string MAT_MAGIC_VULN15 = "csf_s12_mat_magic_vuln15";
        private const string MAT_ELEM_CATCHALL = "csf_s12_mat_elem_catchall";
        private const string MAT_FIRE_STACK_PIECE = "csf_s12_mat_fire_stack_piece";

        private static readonly string[] AllOnHitSpellKeys =
        {
            CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH,
            CombatDomainKeys.SPELL_EFFECT_CONTINUOUS_DAMAGE_HEALTH,
            CombatDomainKeys.HIT_EFFECT_PARALYZE,
            CombatDomainKeys.HIT_EFFECT_SILENCE,
            CombatDomainKeys.SPELL_EFFECT_SOUL_TRAP,
            CombatDomainKeys.SPELL_EFFECT_DRAIN_STRENGTH,
            CombatDomainKeys.SPELL_EFFECT_TRANSFER_HEALTH,
            CombatDomainKeys.SPELL_EFFECT_DAMAGE_FATIGUE,
            CombatDomainKeys.SPELL_EFFECT_DAMAGE_SPELL_POINTS,
            CombatDomainKeys.SPELL_EFFECT_CHAMELEON_TRUE,
            CombatDomainKeys.SPELL_EFFECT_INVISIBILITY_TRUE,
            CombatDomainKeys.SPELL_EFFECT_SHADOW_TRUE,
            CombatDomainKeys.SPELL_EFFECT_SHIELD,
            CombatDomainKeys.SPELL_EFFECT_SPELL_REFLECTION,
            CombatDomainKeys.HIT_EFFECT_DISINTEGRATE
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
            CombatDomainKeys.ELEMENT_FIRE,
            CombatDomainKeys.ELEMENT_COLD,
            CombatDomainKeys.ELEMENT_SHOCK,
            CombatDomainKeys.ELEMENT_POISON,
            CombatDomainKeys.ELEMENT_MAGIC
        };

        /// <summary>
        /// Executes all Section 12K exhaustive magic-and-material interaction matrix checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12K] Running Exhaustive Weapon-OnHit Spell Matrix & Element x Resistance/SavingThrow/Vulnerability Matrix...");

            RegisterMatrixMaterials();
            CustomMaterialFormulaHooks.ReverifyOverrides();
            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);

            player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
            player.MaxHealth = Math.Max(player.MaxHealth, 2000);
            player.CurrentHealth = 2000;
            player.MaxMagicka = Math.Max(player.MaxMagicka, 1000);
            player.CurrentMagicka = 500;

            // 12K.1: Exhaustive 15-spell ApplyEffectOnHit Weapon Matrix (P->E, E->E, E->P + SoulTrap on EnemyMonster)
            bool onHitMatrixOk = VerifyExhaustiveOnHitSpellMatrix(player, out string onHitDetail);
            if (!onHitMatrixOk)
                Debug.LogWarning($"[12K.1-Diag] {onHitDetail}");
            CustomSkillTestHarness.Assert(
                onHitMatrixOk,
                $"12K.1: Exhaustive 15-spell ApplyEffectOnHit weapon matrix failed ({onHitDetail})",
                ref passed, ref total, failures);

            // 12K.2: ApplyEffectOnHit Weapons vs Defender Loadout Mixes (Pure Vanilla, Pure Custom, Mixed Custom + Vanilla)
            bool onHitLoadoutsOk = VerifyOnHitWeaponsVsArmorLoadouts(player, out string loadoutDetail);
            if (!onHitLoadoutsOk)
                Debug.LogWarning($"[12K.2-Diag] {loadoutDetail}");
            CustomSkillTestHarness.Assert(
                onHitLoadoutsOk,
                $"12K.2: ApplyEffectOnHit weapons vs Vanilla/Custom/Mixed armor loadouts failed ({loadoutDetail})",
                ref passed, ref total, failures);

            // 12K.3: Exhaustive Element x Resistance / SavingThrow / Vulnerability Spell Matrix (Vanilla, Custom, Mixed)
            bool elementMatrixOk = VerifyExhaustiveElementResistanceMatrix(player, out string elemDetail);
            if (!elementMatrixOk)
                Debug.LogWarning($"[12K.3-Diag] {elemDetail}");
            CustomSkillTestHarness.Assert(
                elementMatrixOk,
                $"12K.3: Exhaustive Element x Resistance/SavingThrow/Vulnerability spell matrix failed ({elemDetail})",
                ref passed, ref total, failures);

            // 12K.4: Multi-Piece Custom + Vanilla Elemental Stacking (PerPiece vs HighestOnly) & Broken Gear Suspension
            bool stackAndBreakOk = VerifyElementalStackingAndBreakage(player, out string stackDetail);
            if (!stackAndBreakOk)
                Debug.LogWarning($"[12K.4-Diag] {stackDetail}");
            CustomSkillTestHarness.Assert(
                stackAndBreakOk,
                $"12K.4: Multi-piece custom+vanilla elemental stacking / breakage under live spells failed ({stackDetail})",
                ref passed, ref total, failures);
        }

        /// <summary>
        /// Test 12K.1: Verifies all 15 <c>ApplyEffectOnHit</c> weapon spell keys activate across
        /// <c>Player -&gt; Enemy</c>, <c>Enemy -&gt; Enemy</c>, and <c>Enemy -&gt; Player</c>.
        /// </summary>
        private static bool VerifyExhaustiveOnHitSpellMatrix(PlayerEntity player, out string detail)
        {
            detail = "OK";
            CustomMaterialDefinition wepDef = CustomMaterialRegistry.GetById(MAT_ONHIT_WEP);
            DaggerfallUnityItem spellBlade = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(spellBlade, MAT_ONHIT_WEP);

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
                ConfigureMagicWeaknessTarget(enemyDef);
                ConfigureMagicWeaknessTarget(skelDef);

                EntityEffectManager enemyDefEffMgr = enemyDefGo.GetComponent<EntityEffectManager>();
                EntityEffectManager skelDefEffMgr = skelDefGo.GetComponent<EntityEffectManager>();

                for (int i = 0; i != AllOnHitSpellKeys.Length; i++)
                {
                    string key = AllOnHitSpellKeys[i];
                    wepDef.ApplyEffectOnHit = key;
                    wepDef.EffectMagnitude = key == CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH ? 40 : 100;
                    wepDef.EffectDuration = 5;

                    bool isSoulTrap = key == CombatDomainKeys.SPELL_EFFECT_SOUL_TRAP;
                    var context = new OnHitSpellRunContext
                    {
                        Player = player,
                        PlayerEffMgr = playerEffMgr,
                        EnemyAttacker = enemyAtt,
                        DefBeh = isSoulTrap ? skelDefBeh : enemyDefBeh,
                        DefEnt = isSoulTrap ? skelDef : enemyDef,
                        DefMgr = isSoulTrap ? skelDefEffMgr : enemyDefEffMgr,
                        Weapon = spellBlade
                    };

                    if (!VerifyAllDirectionsForOnHitSpell(key, context, out detail))
                        return false;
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

        private struct OnHitSpellRunContext
        {
            public PlayerEntity Player;
            public EntityEffectManager PlayerEffMgr;
            public EnemyEntity EnemyAttacker;
            public DaggerfallEntityBehaviour DefBeh;
            public EnemyEntity DefEnt;
            public EntityEffectManager DefMgr;
            public DaggerfallUnityItem Weapon;
        }

        /// <summary>
        /// Configures <paramref name="target"/> with <see cref="DFCareer.Tolerance.CriticalWeakness"/>
        /// to Magic and normal Paralysis tolerance for deterministic on-hit effect verification.
        /// </summary>
        private static void ConfigureMagicWeaknessTarget(EnemyEntity target)
        {
            if (target.Career == null)
                return;
            target.Career.Paralysis = DFCareer.Tolerance.Normal;
            target.Career.Magic = DFCareer.Tolerance.CriticalWeakness;
        }

        /// <summary>
        /// Verifies a single <c>ApplyEffectOnHit</c> spell across <c>P-&gt;E</c>, <c>E-&gt;E</c>, and <c>E-&gt;P</c>.
        /// </summary>
        private static bool VerifyAllDirectionsForOnHitSpell(string key, OnHitSpellRunContext ctx, out string detail)
        {
            if (!VerifySingleOnHitSpellSwing("P->E", ctx.Player, ctx.DefBeh, ctx.DefEnt, ctx.DefMgr, ctx.Weapon, out detail) ||
                !VerifySingleOnHitSpellSwing("E->E", ctx.EnemyAttacker, ctx.DefBeh, ctx.DefEnt, ctx.DefMgr, ctx.Weapon, out detail))
            {
                return false;
            }

            if (key == CombatDomainKeys.SPELL_EFFECT_SOUL_TRAP || key == CombatDomainKeys.HIT_EFFECT_DISINTEGRATE)
                return true;

            return VerifySingleOnHitSpellSwing("E->P", ctx.EnemyAttacker, ctx.Player.EntityBehaviour, ctx.Player, ctx.PlayerEffMgr, ctx.Weapon, out detail);
        }

        /// <summary>
        /// Resets <paramref name="defEnt"/>, executes one live swing with <paramref name="weapon"/>,
        /// flushes <paramref name="defMgr"/>, and verifies the active <c>ApplyEffectOnHit</c> outcome.
        /// </summary>
        private static bool VerifySingleOnHitSpellSwing(
            string directionLabel,
            DaggerfallEntity attacker,
            DaggerfallEntityBehaviour defBeh,
            DaggerfallEntity defEnt,
            EntityEffectManager defMgr,
            DaggerfallUnityItem weapon,
            out string detail)
        {
            detail = "OK";
            string key = CustomMaterialRegistry.GetMaterialForItem(weapon)?.ApplyEffectOnHit ?? string.Empty;
            ResetTargetForOnHit(defEnt, defMgr);
            int hpBefore = defEnt.CurrentHealth;
            int dmg = Suite12_CombatTestFixtures.ExecuteLiveSwing(attacker, defBeh, weapon);
            FlushEffectManager(defMgr);

            if (!CheckOnHitOutcome(key, defEnt, defMgr, hpBefore, dmg))
            {
                string itemMatId = CustomMaterialRegistry.GetMaterialForItem(weapon)?.MaterialId ?? "null";
                detail = $"{directionLabel} failed for {key} (dmg={dmg}, hp={defEnt.CurrentHealth}/{hpBefore}, effCount={defMgr.EffectCount}, rolledFx={CustomMaterialHitEffects.lastRolledEffectName ?? "null"}:{CustomMaterialHitEffects.lastRolledEffectSucceeded}, itemMat={itemMatId})";
                return false;
            }

            defMgr.CureAllAttributes();
            defMgr.ClearSpellBundles();
            return true;
        }

        /// <summary>
        /// Test 12K.2: Verifies <c>ApplyEffectOnHit</c> weapons against Pure Vanilla, Pure Custom
        /// Magic-Immune, Custom Magic DR/Vulnerability, and Mixed Custom + Vanilla armor loadouts.
        /// </summary>
        private static bool VerifyOnHitWeaponsVsArmorLoadouts(PlayerEntity player, out string detail)
        {
            detail = "OK";
            CustomMaterialDefinition wepDef = CustomMaterialRegistry.GetById(MAT_ONHIT_WEP);
            DaggerfallUnityItem spellBlade = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(spellBlade, MAT_ONHIT_WEP);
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
                CustomMaterialRegistry.ApplyMaterial(customMagicImmuneCuirass, MAT_MAGIC_IMMUNE);
                DaggerfallUnityItem customMagicDrCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(customMagicDrCuirass, MAT_MAGIC_DR15);
                DaggerfallUnityItem customMagicVulnCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(customMagicVulnCuirass, MAT_MAGIC_VULN15);
                // A) Pure Vanilla Armor: Damage-Health(50) on-hit deals physical + ~50 spell damage (>= 51 total) and Paralyze lands
                enemy.ItemEquipTable.Clear();
                enemy.ItemEquipTable.EquipItem(vanillaCuirass, alwaysEquip: true, playEquipSounds: false);
                enemy.ItemEquipTable.EquipItem(vanillaGreaves, alwaysEquip: true, playEquipSounds: false);
                wepDef.EffectChance = 100;
                wepDef.EffectDuration = 5;
                wepDef.ApplyEffectOnHit = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH;
                wepDef.EffectMagnitude = 50;
                ResetTargetForOnHit(enemy, enemyEffMgr);
                int dmgVsVanilla = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, enemyBeh, spellBlade);
                enemyEffMgr.ClearSpellBundles();
                wepDef.ApplyEffectOnHit = CombatDomainKeys.HIT_EFFECT_PARALYZE;
                ResetTargetForOnHit(enemy, enemyEffMgr);
                Suite12_CombatTestFixtures.ExecuteLiveSwing(player, enemyBeh, spellBlade);
                FlushEffectManager(enemyEffMgr);
                bool paraVsVanilla = enemy.IsParalyzed;
                enemyEffMgr.ClearSpellBundles();
                if (dmgVsVanilla < 60 || !paraVsVanilla)
                {
                    string itemMatId = CustomMaterialRegistry.GetMaterialForItem(spellBlade)?.MaterialId ?? "null";
                    detail = $"Pure vanilla armor check failed (dmg={dmgVsVanilla}/60+, para={paraVsVanilla}, effCount={enemyEffMgr.EffectCount}, rolledFx={CustomMaterialHitEffects.lastRolledEffectName ?? "null"}:{CustomMaterialHitEffects.lastRolledEffectSucceeded}, itemMat={itemMatId}, chance={wepDef.EffectChance}, cond={spellBlade.currentCondition})";
                    return false;
                }
                // B) Pure Custom Magic-Immune Armor (+100 Magic Save): Damage-Health(50) spell bonus is negated (0 spell dmg -> total <= 58)
                enemy.ItemEquipTable.Clear();
                enemy.ItemEquipTable.EquipItem(customMagicImmuneCuirass, alwaysEquip: true, playEquipSounds: false);
                wepDef.ApplyEffectOnHit = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH;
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
                wepDef.ApplyEffectOnHit = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH;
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

        /// <summary>
        /// Test 12K.3: Verifies all 5 elements (<c>Fire</c>, <c>Cold</c>, <c>Shock</c>,
        /// <c>Poison</c>, and <c>Magic</c>) across Pure Vanilla, Mixed Immunity, +15 Flat DR,
        /// -15 Vulnerability, and the <c>Elemental</c> catch-all key.
        /// </summary>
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

                for (int e = 0; e != AllFiveElements.Length; e++)
                {
                    var trial = new ElementTrialCase
                    {
                        Element = AllFiveElements[e],
                        ElementName = AllFiveElementNames[e],
                        OtherElement = AllFiveElements[(e + 1) % AllFiveElements.Length]
                    };
                    if (!VerifySingleElementFourModes(player.EntityBehaviour, enemyBeh, enemy, vanillaGreaves, trial, out detail))
                        return false;
                }

                DaggerfallUnityItem elemAllCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(elemAllCuirass, MAT_ELEM_CATCHALL);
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

        private struct ElementTrialCase
        {
            public ElementTypes Element;
            public string ElementName;
            public ElementTypes OtherElement;
        }

        /// <summary>
        /// Verifies Pure Vanilla baseline, Mixed Immunity (+100 Save), +15 Flat DR, and
        /// -15 Flat Vulnerability for a single <paramref name="trial"/> element.
        /// </summary>
        private static bool VerifySingleElementFourModes(
            DaggerfallEntityBehaviour casterBeh,
            DaggerfallEntityBehaviour enemyBeh,
            EnemyEntity enemy,
            DaggerfallUnityItem vanillaGreaves,
            ElementTrialCase trial,
            out string detail)
        {
            detail = "OK";
            ElementTypes elem = trial.Element;
            string elemName = trial.ElementName;
            ElementTypes otherElem = trial.OtherElement;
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

            enemy.ItemEquipTable.Clear();
            enemy.ItemEquipTable.EquipItem(vanillaGreaves, alwaysEquip: true, playEquipSounds: false);
            int vanLoss = CastSpellAndMeasureLoss(casterBeh, enemyBeh, enemy, elem, 40);
            if (vanLoss < 30 || vanLoss > 40)
            {
                detail = $"Pure vanilla armor failed baseline for {elemName} (loss={vanLoss}/30..40)";
                return false;
            }

            DaggerfallUnityItem immCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(immCuirass, immId);
            enemy.ItemEquipTable.Clear();
            enemy.ItemEquipTable.EquipItem(immCuirass, alwaysEquip: true, playEquipSounds: false);
            enemy.ItemEquipTable.EquipItem(vanillaGreaves, alwaysEquip: true, playEquipSounds: false);
            int immLoss = CastSpellAndMeasureLoss(casterBeh, enemyBeh, enemy, elem, 40);
            int otherLoss = CastSpellAndMeasureLoss(casterBeh, enemyBeh, enemy, otherElem, 40);
            if (immLoss != 0 || otherLoss < 30 || otherLoss > 40)
            {
                detail = $"Mixed custom immunity failed for {elemName} (immLoss={immLoss}/0, other[{otherElem}]={otherLoss}/30..40)";
                return false;
            }

            DaggerfallUnityItem drCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(drCuirass, drId);
            enemy.ItemEquipTable.Clear();
            enemy.ItemEquipTable.EquipItem(drCuirass, alwaysEquip: true, playEquipSounds: false);
            int drLoss = CastSpellAndMeasureLoss(casterBeh, enemyBeh, enemy, elem, 40);
            if (drLoss < 15 || drLoss > 28)
            {
                detail = $"Custom +15 DR failed for {elemName} (drLoss={drLoss}/15..28)";
                return false;
            }

            DaggerfallUnityItem vulnCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(vulnCuirass, vulnId);
            enemy.ItemEquipTable.Clear();
            enemy.ItemEquipTable.EquipItem(vulnCuirass, alwaysEquip: true, playEquipSounds: false);
            int vulnLoss = CastSpellAndMeasureLoss(casterBeh, enemyBeh, enemy, elem, 40);
            if (vulnLoss < 42 || vulnLoss > 58)
            {
                detail = $"Custom -15 vulnerability failed for {elemName} (vulnLoss={vulnLoss}/42..58)";
                return false;
            }

            return true;
        }

        /// <summary>
        /// Test 12K.4: Verifies 2-piece Fire ward stacking across <see cref="DefenseStackMode.PerPiece"/>,
        /// <see cref="DefenseStackMode.HighestOnly"/>, and broken gear (<c>currentCondition == 0</c>).
        /// </summary>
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
                CustomMaterialDefinition pieceDef = CustomMaterialRegistry.GetById(MAT_FIRE_STACK_PIECE);
                DaggerfallUnityItem fireCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(fireCuirass, MAT_FIRE_STACK_PIECE);
                DaggerfallUnityItem fireHelm = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Helm, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(fireHelm, MAT_FIRE_STACK_PIECE);
                DaggerfallUnityItem vanillaGreaves = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Greaves, ArmorMaterialTypes.Steel);
                enemy.ItemEquipTable.Clear();
                enemy.ItemEquipTable.EquipItem(fireCuirass, alwaysEquip: true, playEquipSounds: false);
                enemy.ItemEquipTable.EquipItem(fireHelm, alwaysEquip: true, playEquipSounds: false);
                enemy.ItemEquipTable.EquipItem(vanillaGreaves, alwaysEquip: true, playEquipSounds: false);
                // PerPiece: 2 pieces x 10 Fire DR = 20 DR -> 40 - 20 = 20 (or 32 - 20 = 12 on 5% saving throw floor) -> 10..24 loss
                pieceDef.DefenseStackMode = DefenseStackMode.PerPiece;
                int perPieceLoss = CastSpellAndMeasureLoss(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Fire, 40);
                // HighestOnly: max 10 Fire DR -> 40 - 10 = 30 (or 32 - 10 = 22 on 5% saving throw floor) -> 20..34 loss
                pieceDef.DefenseStackMode = DefenseStackMode.HighestOnly;
                int highestLoss = CastSpellAndMeasureLoss(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Fire, 40);
                // Broken gear (currentCondition = 0): 0 custom DR -> full ~32..40 loss
                fireCuirass.currentCondition = 0;
                fireHelm.currentCondition = 0;
                int brokenLoss = CastSpellAndMeasureLoss(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Fire, 40);
                if (perPieceLoss < 10 || perPieceLoss > 24 ||
                    highestLoss < 20 || highestLoss > 34 ||
                    brokenLoss < 32 || brokenLoss > 40)
                {
                    detail = $"Stacking/breakage loss mismatch (perPiece={perPieceLoss}/10..24, highest={highestLoss}/20..34, broken={brokenLoss}/32..40)";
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
        /// Sets <paramref name="target"/> to 3,000 HP, casts a touch <c>Damage-Health</c> spell
        /// of <paramref name="elem"/> and <paramref name="magnitude"/>, clears active bundles,
        /// and returns the exact HP lost.
        /// </summary>
        private static int CastSpellAndMeasureLoss(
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
        /// Resets active spell bundles, attribute drains, status flags, and vitals on
        ///  prior to each on-hit weapon swing check.
        /// </summary>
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

        /// <summary>
        /// Advances world time slightly and invokes <c>DoConstantEffects</c> and <c>UpdateEntityMods</c>
        /// on <paramref name="effMgr"/> so newly attached on-hit effects evaluate immediately.
        /// </summary>
        private static void FlushEffectManager(EntityEffectManager effMgr)
        {
            uint beforeTime = DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.ToClassicDaggerfallTime();
            try
            {
                effMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS, SendMessageOptions.DontRequireReceiver);
                for (int round = 0; round < 3; round++)
                {
                    DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.RaiseTime(5);
                }
                effMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
            }
            finally
            {
                DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.FromClassicDaggerfallTime(beforeTime);
            }
        }

        /// <summary>
        /// Evaluates whether <paramref name="effectKey"/> produced its expected live physiological
        /// or incumbent effect outcome on <paramref name="target"/>.
        /// </summary>
        private static bool CheckOnHitOutcome(
        string effectKey,
        DaggerfallEntity target,
        EntityEffectManager targetEffMgr,
        int hpBefore,
        int physicalDmgDealt)
        {
            switch (effectKey)
            {
                case CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH:
                    return physicalDmgDealt > 0 && target.CurrentHealth <= hpBefore - physicalDmgDealt;
                case CombatDomainKeys.SPELL_EFFECT_CONTINUOUS_DAMAGE_HEALTH:
                    return physicalDmgDealt > 0 && targetEffMgr.FindIncumbentEffect<ContinuousDamageHealth>() != null;
                case CombatDomainKeys.HIT_EFFECT_PARALYZE:
                    return target.IsParalyzed;
                case CombatDomainKeys.HIT_EFFECT_SILENCE:
                    return target.IsSilenced;
                case CombatDomainKeys.SPELL_EFFECT_SOUL_TRAP:
                    return target is EnemyEntity enemy && enemy.SoulTrapActive;
                case CombatDomainKeys.SPELL_EFFECT_DRAIN_STRENGTH:
                    return target.Stats.GetLiveStatValue(DFCareer.Stats.Strength) != 50 ||
                           (targetEffMgr != null && targetEffMgr.EffectCount > 0);
                case CombatDomainKeys.SPELL_EFFECT_TRANSFER_HEALTH:
                    return target.CurrentHealth < hpBefore;
                case CombatDomainKeys.SPELL_EFFECT_DAMAGE_FATIGUE:
                    return target.CurrentFatigue != 300;
                case CombatDomainKeys.SPELL_EFFECT_DAMAGE_SPELL_POINTS:
                    return target.CurrentMagicka != 300;
                case CombatDomainKeys.HIT_EFFECT_DISINTEGRATE:
                    return target.CurrentHealth <= 0;
                case CombatDomainKeys.SPELL_EFFECT_CHAMELEON_TRUE:
                    return (target.MagicalConcealmentFlags & MagicalConcealmentFlags.BlendingTrue) == MagicalConcealmentFlags.BlendingTrue ||
                    (targetEffMgr.EffectBundles != null && targetEffMgr.EffectBundles.Length != 0);
                case CombatDomainKeys.SPELL_EFFECT_INVISIBILITY_TRUE:
                    return (target.MagicalConcealmentFlags & MagicalConcealmentFlags.InvisibleTrue) == MagicalConcealmentFlags.InvisibleTrue ||
                    (targetEffMgr.EffectBundles != null && targetEffMgr.EffectBundles.Length != 0);
                case CombatDomainKeys.SPELL_EFFECT_SHADOW_TRUE:
                    return (target.MagicalConcealmentFlags & MagicalConcealmentFlags.ShadeTrue) == MagicalConcealmentFlags.ShadeTrue ||
                    (targetEffMgr.EffectBundles != null && targetEffMgr.EffectBundles.Length != 0);
                case CombatDomainKeys.SPELL_EFFECT_SHIELD:
                    return targetEffMgr.FindIncumbentEffect<Shield>() != null;
                case CombatDomainKeys.SPELL_EFFECT_SPELL_REFLECTION:
                    return targetEffMgr.FindIncumbentEffect<SpellReflection>() != null;
                default:
                    return false;
            }
        }
        /// <summary>
        /// Registers the six temporary on-hit and elemental-ward materials exercised across Section 12K.
        /// </summary>
        private static void RegisterMatrixMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_ONHIT_WEP,
                DisplayName = "Arcaneblade",
                DamageModifier = 4,
                ToHitModifier = 100,
                ApplyEffectOnHit = CombatDomainKeys.HIT_EFFECT_PARALYZE,
                EffectChance = 100,
                EffectMagnitude = 60,
                EffectDuration = 3
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_MAGIC_IMMUNE,
                DisplayName = "Nullplate",
                ArmorRating = 6,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_MAGIC, 100 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_MAGIC_DR15,
                DisplayName = "Spellward",
                ArmorRating = 6,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_MAGIC, -200 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_MAGIC, 15 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_MAGIC_VULN15,
                DisplayName = "Hexplate",
                ArmorRating = 6,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_MAGIC, -200 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_MAGIC, -15 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_ELEM_CATCHALL,
                DisplayName = "Prismward",
                ArmorRating = 6,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
{
{ CombatDomainKeys.ELEMENT_FIRE, -200 },
{ CombatDomainKeys.ELEMENT_COLD, -200 },
{ CombatDomainKeys.ELEMENT_SHOCK, -200 },
{ CombatDomainKeys.ELEMENT_POISON, -200 },
{ CombatDomainKeys.ELEMENT_MAGIC, -200 }
},
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_ELEMENTAL, 12 }
                }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_FIRE_STACK_PIECE,
                DisplayName = "Pyroscale",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.PerPiece,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, -200 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 10 } }
            });
        }
    }
}