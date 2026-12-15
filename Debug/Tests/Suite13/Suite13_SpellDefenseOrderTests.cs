using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 13K (Part 1): Exhaustive verification of Daggerfall Unity's 4-stage spell defense
    /// resolution order (<c>SpellAbsorption</c> -&gt; <c>SpellReflection</c> -&gt; <c>SpellResistance</c>
    /// -&gt; <c>SavingThrow</c> / Custom Material Wards) across all 5 elemental types
    /// (<c>Fire</c>, <c>Cold</c>, <c>Shock</c>, <c>Poison</c>, <c>Magic</c>).
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 13K.1   | Declarative 5-element layer permutation matrix        | Every L1-L4 &amp; Potion row resolves in strict order
    /// 13K.2   | All 5 absorption variants x Day/Night x L1/L2/L4      | Buff/Always/Dark/Light/Flag gate L1 &amp; L2 properly
    /// 13K.3   | Layer 2 reflection onto +100 Save &amp; single-bounce     | Caster saves &gt;=30/40 per elem; bounce stops at 1
    /// 13K.4   | Non-Destruction L1 skip, CasterOnly, PerPiece, broken | Silence/CasterOnly/Drain/Para/PerPiece/broken=0
    /// </code>
    /// </remarks>
    internal static class Suite13_SpellDefenseOrderTests
    {
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite13][13K-SpellDefenseOrder] Running spell defense priority order tests...");
            Suite13_MaterialCatalog.RegisterSpellDefenseOrderMaterials();

            GameObject atkGo = null;
            GameObject defGo = null;
            try
            {
                Vector3 basePos = player.EntityBehaviour.transform.position;
                atkGo = LiveCombatTestFixtures.CreateLiveEnemy(
                    "CSF_S13_SdoAttacker", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 2000,
                    basePos + Vector3.forward * 2.5f, out DaggerfallEntityBehaviour atkBeh, out EnemyEntity atkEnt);
                defGo = LiveCombatTestFixtures.CreateLiveEnemy(
                    "CSF_S13_SdoDefender", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 2000,
                    basePos + Vector3.forward * 4.5f, out DaggerfallEntityBehaviour defBeh, out EnemyEntity defEnt);

                EntityEffectManager atkMgr = atkBeh.GetComponent<EntityEffectManager>();
                EntityEffectManager defMgr = defBeh.GetComponent<EntityEffectManager>();
                LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(atkEnt, includeElements: true);
                LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(defEnt, includeElements: true);

                VerifyDeclarativeLayerMatrix(atkBeh, atkEnt, atkMgr, defBeh, defEnt, defMgr, ref passed, ref total, failures);
                VerifyAllAbsorptionVariantsAcrossLayers(atkBeh, atkEnt, atkMgr, defBeh, defEnt, defMgr, ref passed, ref total, failures);
                VerifyLayer2ReflectionSaveAndBounce(atkBeh, atkEnt, atkMgr, defBeh, defEnt, defMgr, ref passed, ref total, failures);
                VerifyLayer3And4SpecialCases(atkBeh, defBeh, defEnt, defMgr, ref passed, ref total, failures);
                Suite13_SpellDefenseCascadeTests.Run(player, atkBeh, atkEnt, atkMgr, defBeh, defEnt, defMgr, ref passed, ref total, failures);
            }
            finally
            {
                if (atkGo != null) UnityEngine.Object.DestroyImmediate(atkGo);
                if (defGo != null) UnityEngine.Object.DestroyImmediate(defGo);
            }
        }

        private static void VerifyDeclarativeLayerMatrix(
            DaggerfallEntityBehaviour atkBeh, EnemyEntity atkEnt, EntityEffectManager atkMgr,
            DaggerfallEntityBehaviour defBeh, EnemyEntity defEnt, EntityEffectManager defMgr,
            ref int passed, ref int total, List<string> failures)
        {
            var failed = new List<string>();
            DFCareer.SpellAbsorptionFlags savedCareerAbsorb = defEnt.Career.SpellAbsorption;
            uint savedTime = DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.ToClassicDaggerfallTime();
            try
            {
                DefenseScenarioCase[] cases = Suite13_SpellDefenseScenarioMatrix.CoreLayerPermutations;
                for (int c = 0; c != cases.Length; c++)
                    EvaluateDefenseScenarioCase(cases[c], atkBeh, atkEnt, atkMgr, defBeh, defEnt, defMgr, failed);
            }
            finally
            {
                DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.FromClassicDaggerfallTime(savedTime);
                defEnt.Career.SpellAbsorption = savedCareerAbsorb;
                defEnt.IsAbsorbingSpells = false;
                atkEnt.ItemEquipTable.Clear();
                defEnt.ItemEquipTable.Clear();
            }

            if (failed.Count != 0)
                UnityEngine.Debug.LogWarning($"[13K.1-Diag] Declarative 5-element layer permutation matrix failed: [{string.Join(", ", failed)}]");
            CustomSkillTestHarness.Assert(failed.Count == 0, $"13K.1: Declarative 5-element layer permutation matrix failed: [{string.Join(", ", failed)}]", ref passed, ref total, failures);
        }

        private static void VerifyAllAbsorptionVariantsAcrossLayers(
            DaggerfallEntityBehaviour atkBeh, EnemyEntity atkEnt, EntityEffectManager atkMgr,
            DaggerfallEntityBehaviour defBeh, EnemyEntity defEnt, EntityEffectManager defMgr,
            ref int passed, ref int total, List<string> failures)
        {
            var failed = new List<string>();
            DFCareer.SpellAbsorptionFlags savedCareerAbsorb = defEnt.Career.SpellAbsorption;
            uint savedTime = DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.ToClassicDaggerfallTime();
            bool isInside = GameManager.Instance.PlayerEnterExit != null && GameManager.Instance.PlayerEnterExit.IsPlayerInside;
            try
            {
                AbsorptionVariant[] variants = Suite13_SpellDefenseScenarioMatrix.AllActiveAbsorptionVariants;
                bool[] timesOfDay = { false, true }; // false = Noon (Hour 12), true = Midnight (Hour 0)
                for (int v = 0; v != variants.Length; v++)
                {
                    AbsorptionVariant variant = variants[v];
                    for (int td = 0; td != timesOfDay.Length; td++)
                    {
                        bool isNight = timesOfDay[td];
                        bool shouldAbsorb = IsAbsorptionExpectedActive(variant, isNight, isInside);

                        // Pass 1: Solo L1 vs L4 vulnerability (-15 DR)
                        EvaluateDefenseScenarioCase(new DefenseScenarioCase
                        {
                            Name = $"SoloL1_{variant}_Night{isNight}",
                            Absorption = variant,
                            CustomCurMp = 100,
                            IsNight = isNight,
                            DefenderArmorMat = Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_VULN,
                            TargetType = TargetTypes.ByTouch,
                            EffectKey = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH,
                            BundleType = BundleTypes.Spell,
                            SweepAllFiveElements = false,
                            ExpectedOutcome = shouldAbsorb ? LayerOutcome.AbsorbedByL1 : LayerOutcome.EvaluatedByL4,
                            MinExpectedLoss = 45,
                            MaxExpectedLoss = 60
                        }, atkBeh, atkEnt, atkMgr, defBeh, defEnt, defMgr, failed);

                        // Pass 2: Stacked L1 + L2 (Reflection 100%) -> L1 pre-empts L2 when active, falls to L2 when inactive
                        EvaluateDefenseScenarioCase(new DefenseScenarioCase
                        {
                            Name = $"CascadeL1ToL2_{variant}_Night{isNight}",
                            Absorption = variant,
                            CustomCurMp = 100,
                            IsNight = isNight,
                            ReflectChance = 100,
                            DefenderArmorMat = Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_VULN,
                            TargetType = TargetTypes.SingleTargetAtRange,
                            EffectKey = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH,
                            BundleType = BundleTypes.Spell,
                            SweepAllFiveElements = false,
                            ExpectedOutcome = shouldAbsorb ? LayerOutcome.AbsorbedByL1 : LayerOutcome.ReflectedByL2,
                            MinExpectedLoss = 30,
                            MaxExpectedLoss = 40
                        }, atkBeh, atkEnt, atkMgr, defBeh, defEnt, defMgr, failed);

                        // Pass 3: Full MP (500/500) + L2 -> Every variant skips L1 and falls through to L2
                        EvaluateDefenseScenarioCase(new DefenseScenarioCase
                        {
                            Name = $"FullMpL1ToL2_{variant}_Night{isNight}",
                            Absorption = variant,
                            CustomCurMp = 500,
                            IsNight = isNight,
                            ReflectChance = 100,
                            DefenderArmorMat = Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_VULN,
                            TargetType = TargetTypes.SingleTargetAtRange,
                            EffectKey = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH,
                            BundleType = BundleTypes.Spell,
                            SweepAllFiveElements = false,
                            ExpectedOutcome = LayerOutcome.ReflectedByL2,
                            MinExpectedLoss = 30,
                            MaxExpectedLoss = 40
                        }, atkBeh, atkEnt, atkMgr, defBeh, defEnt, defMgr, failed);
                    }
                }
            }
            finally
            {
                DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.FromClassicDaggerfallTime(savedTime);
                defEnt.Career.SpellAbsorption = savedCareerAbsorb;
                defEnt.IsAbsorbingSpells = false;
                atkEnt.ItemEquipTable.Clear();
                defEnt.ItemEquipTable.Clear();
            }

            if (failed.Count != 0)
                UnityEngine.Debug.LogWarning($"[13K.2-Diag] All absorption variants across L1/L2/L4 failed: [{string.Join(", ", failed)}]");
            CustomSkillTestHarness.Assert(failed.Count == 0, $"13K.2: All absorption variants across L1/L2/L4 failed: [{string.Join(", ", failed)}]", ref passed, ref total, failures);
        }

        private static bool IsAbsorptionExpectedActive(AbsorptionVariant variant, bool isNight, bool isInside)
        {
            switch (variant)
            {
                case AbsorptionVariant.EffectBuff:
                case AbsorptionVariant.CareerAlways:
                case AbsorptionVariant.PersistentFlag:
                    return true;
                case AbsorptionVariant.CareerInDarkness:
                    return isNight || isInside;
                case AbsorptionVariant.CareerInLight:
                    return !isNight && !isInside;
                default:
                    return false;
            }
        }

        private static void EvaluateDefenseScenarioCase(
            DefenseScenarioCase c,
            DaggerfallEntityBehaviour atkBeh, EnemyEntity atkEnt, EntityEffectManager atkMgr,
            DaggerfallEntityBehaviour defBeh, EnemyEntity defEnt, EntityEffectManager defMgr,
            List<string> failed)
        {
            DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.Hour = c.IsNight ? 0 : 12;
            if (!string.IsNullOrEmpty(c.DefenderArmorMat)) EquipEnemyArmor(defEnt, c.DefenderArmorMat);
            else defEnt.ItemEquipTable.Clear();
            if (!string.IsNullOrEmpty(c.AttackerArmorMat)) EquipEnemyArmor(atkEnt, c.AttackerArmorMat);
            else atkEnt.ItemEquipTable.Clear();

            ElementTypes[] elements = c.SweepAllFiveElements ? CombatDomainKeys.ALL_FIVE_SPELL_ELEMENTS : new[] { ElementTypes.Shock };
            int startMp = c.CustomCurMp > 0 ? c.CustomCurMp : 100;
            for (int i = 0; i != elements.Length; i++)
            {
                ElementTypes elem = elements[i];
                LiveCombatAssertionHelpers.ResetCombatantForOnHit(atkEnt, atkMgr, 1000);
                int buffAbsorb = c.Absorption == AbsorptionVariant.EffectBuff ? 100 : 0;
                ResetDefenderWithBuffs(defEnt, defMgr, 500, startMp, absorbChance: buffAbsorb, reflectChance: c.ReflectChance, resistChance: c.ResistChance);
                defEnt.Career.SpellAbsorption = c.Absorption == AbsorptionVariant.CareerAlways ? DFCareer.SpellAbsorptionFlags.Always
                    : c.Absorption == AbsorptionVariant.CareerInDarkness ? DFCareer.SpellAbsorptionFlags.InDarkness
                    : c.Absorption == AbsorptionVariant.CareerInLight ? DFCareer.SpellAbsorptionFlags.InLight
                    : DFCareer.SpellAbsorptionFlags.None;
                defEnt.IsAbsorbingSpells = c.Absorption == AbsorptionVariant.PersistentFlag;

                CastSpellForDefenseOrder(atkBeh, defBeh, c.TargetType, elem, c.EffectKey, 40, bundleType: c.BundleType);
                int defLoss = 1000 - defEnt.CurrentHealth;
                int atkLoss = 1000 - atkEnt.CurrentHealth;

                if (c.ExpectedOutcome == LayerOutcome.AbsorbedByL1 && (defLoss != 0 || atkLoss != 0 || defEnt.CurrentMagicka <= startMp))
                    failed.Add($"{c.Name}({elem}):defLoss={defLoss},atkLoss={atkLoss},mp={defEnt.CurrentMagicka}/{startMp}");
                else if (c.ExpectedOutcome == LayerOutcome.ReflectedByL2 && (defLoss != 0 || atkLoss < c.MinExpectedLoss || atkLoss > c.MaxExpectedLoss))
                    failed.Add($"{c.Name}({elem}):defLoss={defLoss},atkLoss={atkLoss}/{c.MinExpectedLoss}..{c.MaxExpectedLoss}");
                else if (c.ExpectedOutcome == LayerOutcome.ResistedByL3 && (defLoss != 0 || atkLoss != 0))
                    failed.Add($"{c.Name}({elem}):defLoss={defLoss},atkLoss={atkLoss}");
                else if (c.ExpectedOutcome == LayerOutcome.EvaluatedByL4 && (defLoss < c.MinExpectedLoss || defLoss > c.MaxExpectedLoss))
                    failed.Add($"{c.Name}({elem}):defLoss={defLoss}/{c.MinExpectedLoss}..{c.MaxExpectedLoss}");
                defEnt.IsAbsorbingSpells = false;
            }
        }
        private static void VerifyLayer2ReflectionSaveAndBounce(
            DaggerfallEntityBehaviour atkBeh, EnemyEntity atkEnt, EntityEffectManager atkMgr,
            DaggerfallEntityBehaviour defBeh, EnemyEntity defEnt, EntityEffectManager defMgr,
            ref int passed, ref int total, List<string> failures)
        {
            var failed = new List<string>();
            try
            {
                EquipEnemyArmor(defEnt, Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_VULN);
                EquipEnemyArmor(atkEnt, Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_SAVE_IMM);
                for (int i = 0; i != CombatDomainKeys.ALL_FIVE_SPELL_ELEMENTS.Length; i++)
                {
                    ElementTypes elem = CombatDomainKeys.ALL_FIVE_SPELL_ELEMENTS[i];
                    int fullBlocks = 0;
                    for (int t = 0; t != 40; t++)
                    {
                        LiveCombatAssertionHelpers.ResetCombatantForOnHit(atkEnt, atkMgr, 1000);
                        ResetDefenderWithBuffs(defEnt, defMgr, 500, 100, reflectChance: 100);
                        CastSpellForDefenseOrder(atkBeh, defBeh, TargetTypes.SingleTargetAtRange, elem, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                        if (defEnt.CurrentHealth == 1000 && atkEnt.CurrentHealth == 1000) fullBlocks++;
                    }
                    if (fullBlocks < 30) failed.Add($"reflectSaveImm({elem}):blocks={fullBlocks}/40");
                }

                atkEnt.ItemEquipTable.Clear();
                LiveCombatAssertionHelpers.ResetCombatantForOnHit(atkEnt, atkMgr, 1000);
                GrantDefenseBuff(atkBeh, CombatDomainKeys.SPELL_EFFECT_SPELL_REFLECTION, 100);
                ResetDefenderWithBuffs(defEnt, defMgr, 500, 100, reflectChance: 100);
                CastSpellForDefenseOrder(atkBeh, defBeh, TargetTypes.SingleTargetAtRange, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                int bounceAtkLoss = 1000 - atkEnt.CurrentHealth;
                if (defEnt.CurrentHealth != 1000 || bounceAtkLoss < 30 || bounceAtkLoss > 40)
                    failed.Add($"singleBounceGuard:defHp={defEnt.CurrentHealth}/1000,atkLoss={bounceAtkLoss}/30..40");
            }
            finally
            {
                atkEnt.ItemEquipTable.Clear();
                defEnt.ItemEquipTable.Clear();
            }

            if (failed.Count != 0)
                UnityEngine.Debug.LogWarning($"[13K.3-Diag] Layer 2 reflection save & single-bounce failed: [{string.Join(", ", failed)}]");
            CustomSkillTestHarness.Assert(failed.Count == 0, $"13K.3: Layer 2 reflection save & single-bounce failed: [{string.Join(", ", failed)}]", ref passed, ref total, failures);
        }

        private static void VerifyLayer3And4SpecialCases(
            DaggerfallEntityBehaviour atkBeh, DaggerfallEntityBehaviour defBeh, EnemyEntity defEnt, EntityEffectManager defMgr,
            ref int passed, ref int total, List<string> failures)
        {
            var failed = new List<string>();
            try
            {
                ResetDefenderWithBuffs(defEnt, defMgr, 500, 100, absorbChance: 100);
                CastSpellForDefenseOrder(atkBeh, defBeh, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.HIT_EFFECT_SILENCE, 20, durationRounds: 2);
                defMgr.SendMessage("DoConstantEffects");
                if (!defEnt.IsSilenced || defEnt.CurrentMagicka != 100)
                    failed.Add($"nonDestructionSilence:silenced={defEnt.IsSilenced},mp={defEnt.CurrentMagicka}/100");

                ResetDefenderWithBuffs(defEnt, defMgr, 500, 100, resistChance: 100);
                defEnt.CurrentHealth = 400;
                CastSpellForDefenseOrder(defBeh, defBeh, TargetTypes.CasterOnly, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_HEAL_HEALTH, 40);
                if (defEnt.CurrentHealth != 440) failed.Add($"casterOnlyBypass:hp={defEnt.CurrentHealth}/440");

                EquipEnemyArmor(defEnt, Suite13_MaterialCatalog.MAT_SDO_MIXED_POS_NEG);
                int fireBlocks = 0;
                for (int t = 0; t != 40; t++)
                {
                    ResetDefenderWithBuffs(defEnt, defMgr, 500, 100);
                    CastSpellForDefenseOrder(atkBeh, defBeh, TargetTypes.ByTouch, ElementTypes.Fire, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                    if (defEnt.CurrentHealth == 1000) fireBlocks++;
                }
                if (fireBlocks < 30) failed.Add($"mixedFireSave:blocks={fireBlocks}/40");

                ResetDefenderWithBuffs(defEnt, defMgr, 500, 100);
                CastSpellForDefenseOrder(atkBeh, defBeh, TargetTypes.ByTouch, ElementTypes.Cold, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                int coldLoss = 1000 - defEnt.CurrentHealth;
                if (coldLoss < 15 || coldLoss > 30) failed.Add($"mixedColdDr:loss={coldLoss}/15..30");

                EquipTwoPieceEnemyArmor(defEnt, Suite13_MaterialCatalog.MAT_SDO_PER_PIECE_WARD);
                ResetDefenderWithBuffs(defEnt, defMgr, 500, 100);
                CastSpellForDefenseOrder(atkBeh, defBeh, TargetTypes.ByTouch, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                int twoPieceWardLoss = 1000 - defEnt.CurrentHealth;
                if (twoPieceWardLoss < 10 || twoPieceWardLoss > 20) failed.Add($"perPieceWard2x:loss={twoPieceWardLoss}/10..20");

                EquipTwoPieceEnemyArmor(defEnt, Suite13_MaterialCatalog.MAT_SDO_PER_PIECE_VULN);
                ResetDefenderWithBuffs(defEnt, defMgr, 500, 100);
                CastSpellForDefenseOrder(atkBeh, defBeh, TargetTypes.ByTouch, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                int twoPieceVulnLoss = 1000 - defEnt.CurrentHealth;
                if (twoPieceVulnLoss < 50 || twoPieceVulnLoss > 65) failed.Add($"perPieceVuln2x:loss={twoPieceVulnLoss}/50..65");

                EquipEnemyArmor(defEnt, Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_SAVE_IMM);
                ResetDefenderWithBuffs(defEnt, defMgr, 500, 100, absorbChance: 100);
                CastSpellForDefenseOrder(atkBeh, defBeh, TargetTypes.ByTouch, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DRAIN_STRENGTH, 5, durationRounds: 2);
                if (defEnt.Stats.LiveStrength != 50 || defEnt.CurrentMagicka <= 100)
                    failed.Add($"drainStrL1Absorb:str={defEnt.Stats.LiveStrength},mp={defEnt.CurrentMagicka}/{defEnt.MaxMagicka}");

                int paraBlocks = 0;
                for (int t = 0; t != 40; t++)
                {
                    ResetDefenderWithBuffs(defEnt, defMgr, 500, 100);
                    CastSpellForDefenseOrder(atkBeh, defBeh, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.HIT_EFFECT_PARALYZE, 20, durationRounds: 2);
                    if (!defEnt.IsParalyzed) paraBlocks++;
                }
                if (paraBlocks < 30) failed.Add($"paralyzeL4Save:blocks={paraBlocks}/40");

                DaggerfallUnityItem brokenWard = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_DR_WARD);
                brokenWard.currentCondition = 0;
                defEnt.ItemEquipTable.Clear();
                defEnt.ItemEquipTable.EquipItem(brokenWard, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(defEnt);
                ResetDefenderWithBuffs(defEnt, defMgr, 500, 100);
                CastSpellForDefenseOrder(atkBeh, defBeh, TargetTypes.ByTouch, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                int brokenLoss = 1000 - defEnt.CurrentHealth;
                if (brokenLoss < 30 || brokenLoss > 40) failed.Add($"brokenArmorIgnored:loss={brokenLoss}/30..40");
            }
            finally
            {
                defEnt.ItemEquipTable.Clear();
            }

            if (failed.Count != 0)
                UnityEngine.Debug.LogWarning($"[13K.4-Diag] Layer 3 & 4 special cases failed: [{string.Join(", ", failed)}]");
            CustomSkillTestHarness.Assert(failed.Count == 0, $"13K.4: Layer 3 & 4 special cases failed: [{string.Join(", ", failed)}]", ref passed, ref total, failures);
        }
        internal static void EquipEnemyArmor(EnemyEntity enemy, string materialId)
        {
            DaggerfallUnityItem cuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, materialId);
            enemy.ItemEquipTable.Clear();
            enemy.ItemEquipTable.EquipItem(cuirass, alwaysEquip: true, playEquipSounds: false);
            CustomMaterialEntityArmorSync.SyncEnemyArmorValues(enemy);
        }
        internal static void EquipTwoPieceEnemyArmor(EnemyEntity enemy, string materialId)
        {
            DaggerfallUnityItem cuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, materialId);
            DaggerfallUnityItem greaves = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Greaves, materialId);
            enemy.ItemEquipTable.Clear();
            enemy.ItemEquipTable.EquipItem(cuirass, alwaysEquip: true, playEquipSounds: false);
            enemy.ItemEquipTable.EquipItem(greaves, alwaysEquip: true, playEquipSounds: false);
            CustomMaterialEntityArmorSync.SyncEnemyArmorValues(enemy);
        }
        internal static void ResetDefenderWithBuffs(
        DaggerfallEntity entity, EntityEffectManager effMgr, int maxMp, int curMp,
        int absorbChance = 0, int reflectChance = 0, int resistChance = 0)
        {
            LiveCombatAssertionHelpers.ResetCombatantForOnHit(entity, effMgr, 1000);
            entity.MaxMagicka = maxMp;
            entity.CurrentMagicka = curMp;
            if (absorbChance > 0) GrantDefenseBuff(entity.EntityBehaviour, CombatDomainKeys.SPELL_EFFECT_SPELL_ABSORPTION, absorbChance);
            if (reflectChance > 0) GrantDefenseBuff(entity.EntityBehaviour, CombatDomainKeys.SPELL_EFFECT_SPELL_REFLECTION, reflectChance);
            if (resistChance > 0) GrantDefenseBuff(entity.EntityBehaviour, CombatDomainKeys.SPELL_EFFECT_SPELL_RESISTANCE, resistChance);
        }
        internal static void GrantDefenseBuff(DaggerfallEntityBehaviour targetBeh, string effectKey, int chanceBase, int durationRounds = 5)
        {
            var settings = new EffectSettings
            {
                MagnitudeBaseMin = 10,
                MagnitudeBaseMax = 10,
                MagnitudePerLevel = 1,
                DurationBase = durationRounds,
                DurationPerLevel = 1,
                ChanceBase = chanceBase,
                ChancePerLevel = 1
            };
            var bundleSettings = new EffectBundleSettings
            {
                Version = EntityEffectBroker.CurrentSpellVersion,
                Name = CustomSkillTestConstants.LIVE_TEST_SPELL_NAME,
                BundleType = BundleTypes.Spell,
                TargetType = TargetTypes.CasterOnly,
                ElementType = ElementTypes.Magic,
                Effects = new EffectEntry[] { new EffectEntry(effectKey, settings) }
            };
            EntityEffectManager effMgr = targetBeh.GetComponent<EntityEffectManager>();
            effMgr?.AssignBundle(new EntityEffectBundle(bundleSettings, targetBeh), AssignBundleFlags.BypassChance | AssignBundleFlags.BypassSavingThrows);
        }

        internal static void CastSpellForDefenseOrder(
            DaggerfallEntityBehaviour casterBeh, DaggerfallEntityBehaviour targetBeh,
            TargetTypes targetType, ElementTypes element, string effectKey, int magnitude,
            int durationRounds = 1, BundleTypes bundleType = BundleTypes.Spell)
        {
            var settings = new EffectSettings
            {
                MagnitudeBaseMin = magnitude,
                MagnitudeBaseMax = magnitude,
                MagnitudePerLevel = 1,
                DurationBase = durationRounds,
                DurationPerLevel = 1,
                ChanceBase = 100,
                ChancePerLevel = 1
            };
            var bundleSettings = new EffectBundleSettings
            {
                Version = EntityEffectBroker.CurrentSpellVersion,
                Name = CustomSkillTestConstants.LIVE_TEST_SPELL_NAME,
                BundleType = bundleType,
                TargetType = targetType,
                ElementType = element,
                Effects = new EffectEntry[] { new EffectEntry(effectKey, settings) }
            };
            EntityEffectManager effMgr = targetBeh.GetComponent<EntityEffectManager>();
            effMgr?.AssignBundle(new EntityEffectBundle(bundleSettings, casterBeh), AssignBundleFlags.BypassChance);
        }
    }
}