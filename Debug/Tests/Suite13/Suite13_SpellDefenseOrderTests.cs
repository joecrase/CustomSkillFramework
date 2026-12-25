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
        private const int MM_BASELINE_WILLPOWER = 50;

        internal static void ScaleExpectedSpellLossRange(int baseMin, int baseMax, out int scaledMin, out int scaledMax)
        {
            if (!MightyMagickCompat.IsSavingThrowActive)
            {
                scaledMin = baseMin;
                scaledMax = baseMax;
                return;
            }

            float mult = Mathf.Max(0.1f, MightyMagickCompat.SavingThrowMultiplier);
            scaledMin = Mathf.Max(1, Mathf.FloorToInt(baseMin * mult) - 2);
            scaledMax = Mathf.CeilToInt(baseMax * mult) + 2;
        }

        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite13][13K-SpellDefenseOrder] Running spell defense priority order tests...");
            Suite13_MaterialCatalog.RegisterSpellDefenseOrderMaterials();

            int savedPlayerWil = player.Stats.GetPermanentStatValue(DFCareer.Stats.Willpower);
            int savedPlayerEnd = player.Stats.GetPermanentStatValue(DFCareer.Stats.Endurance);
            int savedPlayerLck = player.Stats.GetPermanentStatValue(DFCareer.Stats.Luck);
            GameObject atkGo = null;
            GameObject defGo = null;
            try
            {
                Vector3 basePos = player.EntityBehaviour.transform.position;
                atkGo = LiveCombatTestFixtures.SpawnEnemyClass(
                    "CSF_S13_SdoAttacker", MobileTypes.Knight, 2000, basePos + Vector3.forward * 2.5f, out DaggerfallEntityBehaviour atkBeh, out EnemyEntity atkEnt);
                defGo = LiveCombatTestFixtures.SpawnEnemyClass(
                    "CSF_S13_SdoDefender", MobileTypes.Knight, 2000, basePos + Vector3.forward * 4.5f, out DaggerfallEntityBehaviour defBeh, out EnemyEntity defEnt);


                EntityEffectManager atkMgr = atkBeh.GetComponent<EntityEffectManager>();
                EntityEffectManager defMgr = defBeh.GetComponent<EntityEffectManager>();
                LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(atkEnt, includeElements: true);
                LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(defEnt, includeElements: true);
                if (MightyMagickCompat.IsSavingThrowActive || BattleOfWillsCompat.IsActive)
                {
                    player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, MM_BASELINE_WILLPOWER);
                    player.Stats.SetPermanentStatValue(DFCareer.Stats.Endurance, MM_BASELINE_WILLPOWER);
                    player.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, MM_BASELINE_WILLPOWER);
                    atkEnt.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, MM_BASELINE_WILLPOWER);
                    atkEnt.Stats.SetPermanentStatValue(DFCareer.Stats.Endurance, MM_BASELINE_WILLPOWER);
                    atkEnt.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, MM_BASELINE_WILLPOWER);
                    defEnt.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, MM_BASELINE_WILLPOWER);
                    defEnt.Stats.SetPermanentStatValue(DFCareer.Stats.Endurance, MM_BASELINE_WILLPOWER);
                    defEnt.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, MM_BASELINE_WILLPOWER);
                }
                if (BattleOfWillsCompat.IsActive && !MightyMagickCompat.IsSavingThrowActive)
                {
                    atkEnt.Career.Poison = DFCareer.Tolerance.CriticalWeakness;
                    defEnt.Career.Poison = DFCareer.Tolerance.CriticalWeakness;
                }

                var arena = new SpellDefenseArena
                {
                    Player = player,
                    AtkBeh = atkBeh,
                    AtkEnt = atkEnt,
                    AtkMgr = atkMgr,
                    DefBeh = defBeh,
                    DefEnt = defEnt,
                    DefMgr = defMgr
                };
                VerifyDeclarativeLayerMatrix(arena, ref passed, ref total, failures);
                VerifyAllAbsorptionVariantsAcrossLayers(arena, ref passed, ref total, failures);
                VerifyLayer2ReflectionSaveAndBounce(arena, ref passed, ref total, failures);
                VerifyLayer3And4SpecialCases(arena, ref passed, ref total, failures);
                Suite13_SpellDefenseCascadeTests.Run(arena, ref passed, ref total, failures);
            }
            finally
            {
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, (short)savedPlayerWil);
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Endurance, (short)savedPlayerEnd);
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, (short)savedPlayerLck);
                if (atkGo != null) UnityEngine.Object.DestroyImmediate(atkGo);
                if (defGo != null) UnityEngine.Object.DestroyImmediate(defGo);
            }
        }

        private static void VerifyDeclarativeLayerMatrix(SpellDefenseArena arena, ref int passed, ref int total, List<string> failures)
        {
            var failed = new List<string>();
            DFCareer.SpellAbsorptionFlags savedCareerAbsorb = arena.DefEnt.Career.SpellAbsorption;
            uint savedTime = DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.ToClassicDaggerfallTime();
            try
            {
                DefenseScenarioCase[] cases = Suite13_SpellDefenseScenarioMatrix.CoreLayerPermutations;
                for (int c = 0; c != cases.Length; c++)
                    EvaluateDefenseScenarioCase(cases[c], arena, failed);
            }
            finally
            {
                DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.FromClassicDaggerfallTime(savedTime);
                arena.DefEnt.Career.SpellAbsorption = savedCareerAbsorb;
                arena.DefEnt.IsAbsorbingSpells = false;
                arena.AtkEnt.ItemEquipTable.Clear();
                arena.DefEnt.ItemEquipTable.Clear();
            }

            if (failed.Count != 0)
                UnityEngine.Debug.LogWarning($"[13K.1-Diag] Declarative 5-element layer permutation matrix failed: [{string.Join(", ", failed)}]");
            CustomSkillTestHarness.Assert(failed.Count == 0, $"13K.1: Declarative 5-element layer permutation matrix failed: [{string.Join(", ", failed)}]", ref passed, ref total, failures);
        }

        private static void VerifyAllAbsorptionVariantsAcrossLayers(SpellDefenseArena arena, ref int passed, ref int total, List<string> failures)
        {
            var failed = new List<string>();
            DFCareer.SpellAbsorptionFlags savedCareerAbsorb = arena.DefEnt.Career.SpellAbsorption;
            uint savedTime = DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.ToClassicDaggerfallTime();
            bool isInside = GameManager.Instance.PlayerEnterExit != null && GameManager.Instance.PlayerEnterExit.IsPlayerInside;
            try
            {
                AbsorptionVariant[] variants = Suite13_SpellDefenseScenarioMatrix.AllActiveAbsorptionVariants;
                bool[] timesOfDay = { false, true };
                for (int v = 0; v != variants.Length; v++)
                {
                    for (int td = 0; td != timesOfDay.Length; td++)
                        EvaluateVariantTimePasses(variants[v], timesOfDay[td], isInside, arena, failed);
                }
            }
            finally
            {
                DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.FromClassicDaggerfallTime(savedTime);
                arena.DefEnt.Career.SpellAbsorption = savedCareerAbsorb;
                arena.DefEnt.IsAbsorbingSpells = false;
                arena.AtkEnt.ItemEquipTable.Clear();
                arena.DefEnt.ItemEquipTable.Clear();
            }

            if (failed.Count != 0)
                UnityEngine.Debug.LogWarning($"[13K.2-Diag] All absorption variants across L1/L2/L4 failed: [{string.Join(", ", failed)}]");
            CustomSkillTestHarness.Assert(failed.Count == 0, $"13K.2: All absorption variants across L1/L2/L4 failed: [{string.Join(", ", failed)}]", ref passed, ref total, failures);
        }

        private static void EvaluateVariantTimePasses(AbsorptionVariant variant, bool isNight, bool isInside, SpellDefenseArena arena, List<string> failed)
        {
            bool shouldAbsorb = IsAbsorptionExpectedActive(variant, isNight, isInside);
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
                ExpectedOutcome = shouldAbsorb ? LayerOutcome.AbsorbedByL1 : LayerOutcome.EvaluatedByL4,
                MinExpectedLoss = 45,
                MaxExpectedLoss = 60
            }, arena, failed);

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
                ExpectedOutcome = shouldAbsorb ? LayerOutcome.AbsorbedByL1 : LayerOutcome.ReflectedByL2,
                MinExpectedLoss = 30,
                MaxExpectedLoss = 40
            }, arena, failed);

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
                ExpectedOutcome = LayerOutcome.ReflectedByL2,
                MinExpectedLoss = 30,
                MaxExpectedLoss = 40
            }, arena, failed);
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

        private static void EvaluateDefenseScenarioCase(DefenseScenarioCase c, SpellDefenseArena arena, List<string> failed)
        {
            DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.Hour = c.IsNight ? 0 : 12;
            ApplyOptionalEnemyArmor(arena.DefEnt, c.DefenderArmorMat);
            ApplyOptionalEnemyArmor(arena.AtkEnt, c.AttackerArmorMat);

            ElementTypes[] elements = c.SweepAllFiveElements ? CombatDomainKeys.ALL_FIVE_SPELL_ELEMENTS : new[] { ElementTypes.Shock };
            int startMp = c.CustomCurMp > 0 ? c.CustomCurMp : 100;
            for (int i = 0; i != elements.Length; i++)
            {
                ElementTypes elem = elements[i];
                LiveCombatAssertionHelpers.ResetCombatantForOnHit(arena.AtkEnt, arena.AtkMgr, 1000);
                int buffAbsorb = c.Absorption == AbsorptionVariant.EffectBuff ? 100 : 0;
                ResetDefenderWithBuffs(arena.DefEnt, arena.DefMgr, 500, startMp, absorbChance: buffAbsorb, reflectChance: c.ReflectChance, resistChance: c.ResistChance);
                arena.DefEnt.Career.SpellAbsorption = ResolveCareerAbsorptionFlags(c.Absorption);
                arena.DefEnt.IsAbsorbingSpells = c.Absorption == AbsorptionVariant.PersistentFlag;

                CastSpellBundleInternal(arena.AtkBeh, arena.DefBeh, c.TargetType, elem, c.EffectKey, (40, 2), c.BundleType);
                VerifyLayerOutcome(c, elem, startMp, arena.DefEnt, arena.AtkEnt, failed);
                arena.DefEnt.IsAbsorbingSpells = false;
            }
        }

        private static void ApplyOptionalEnemyArmor(EnemyEntity enemy, string materialId)
        {
            if (!string.IsNullOrEmpty(materialId))
                EquipEnemyArmor(enemy, materialId);
            else
                enemy.ItemEquipTable.Clear();
        }

        private static DFCareer.SpellAbsorptionFlags ResolveCareerAbsorptionFlags(AbsorptionVariant absorption)
        {
            switch (absorption)
            {
                case AbsorptionVariant.CareerAlways:
                    return DFCareer.SpellAbsorptionFlags.Always;
                case AbsorptionVariant.CareerInDarkness:
                    return DFCareer.SpellAbsorptionFlags.InDarkness;
                case AbsorptionVariant.CareerInLight:
                    return DFCareer.SpellAbsorptionFlags.InLight;
                default:
                    return DFCareer.SpellAbsorptionFlags.None;
            }
        }

        private static void VerifyLayerOutcome(DefenseScenarioCase c, ElementTypes elem, int startMp, EnemyEntity defEnt, EnemyEntity atkEnt, List<string> failed)
        {
            int defLoss = 1000 - defEnt.CurrentHealth;
            int atkLoss = 1000 - atkEnt.CurrentHealth;
            ScaleExpectedSpellLossRange(c.MinExpectedLoss, c.MaxExpectedLoss, out int minLoss, out int maxLoss);
            switch (c.ExpectedOutcome)
            {
                case LayerOutcome.AbsorbedByL1:
                    if (defLoss != 0 || atkLoss != 0 || defEnt.CurrentMagicka <= startMp)
                        failed.Add($"{c.Name}({elem}):defLoss={defLoss},atkLoss={atkLoss},mp={defEnt.CurrentMagicka}/{startMp}");
                    break;
                case LayerOutcome.ReflectedByL2:
                    if (defLoss != 0 || atkLoss < minLoss || atkLoss > maxLoss)
                        failed.Add($"{c.Name}({elem}):defLoss={defLoss},atkLoss={atkLoss}/{minLoss}..{maxLoss}");
                    break;
                case LayerOutcome.ResistedByL3:
                    if (defLoss != 0 || atkLoss != 0)
                        failed.Add($"{c.Name}({elem}):defLoss={defLoss},atkLoss={atkLoss}");
                    break;
                case LayerOutcome.EvaluatedByL4:
                    if (defLoss < minLoss || defLoss > maxLoss)
                        failed.Add($"{c.Name}({elem}):defLoss={defLoss}/{minLoss}..{maxLoss}");
                    break;
            }
        }

        private static void VerifyLayer2ReflectionSaveAndBounce(SpellDefenseArena arena, ref int passed, ref int total, List<string> failures)
        {
            var failed = new List<string>();
            try
            {
                EquipEnemyArmor(arena.DefEnt, Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_VULN);
                EquipEnemyArmor(arena.AtkEnt, Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_SAVE_IMM);
                for (int i = 0; i != CombatDomainKeys.ALL_FIVE_SPELL_ELEMENTS.Length; i++)
                {
                    ElementTypes elem = CombatDomainKeys.ALL_FIVE_SPELL_ELEMENTS[i];
                    int fullBlocks = 0;
                    for (int t = 0; t != 20; t++)
                    {
                        LiveCombatAssertionHelpers.ResetCombatantForOnHit(arena.AtkEnt, arena.AtkMgr, 1000);
                        ResetDefenderWithBuffs(arena.DefEnt, arena.DefMgr, 500, 100, reflectChance: 100);
                        CastSpellForDefenseOrder(arena.AtkBeh, arena.DefBeh, TargetTypes.SingleTargetAtRange, elem, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                        if (arena.DefEnt.CurrentHealth == 1000 && arena.AtkEnt.CurrentHealth == 1000) fullBlocks++;
                    }
                    if (fullBlocks < 14) failed.Add($"reflectSaveImm({elem}):blocks={fullBlocks}/20");
                }

                arena.AtkEnt.ItemEquipTable.Clear();
                LiveCombatAssertionHelpers.ResetCombatantForOnHit(arena.AtkEnt, arena.AtkMgr, 1000);
                GrantDefenseBuff(arena.AtkBeh, CombatDomainKeys.SPELL_EFFECT_SPELL_REFLECTION, 100);
                ResetDefenderWithBuffs(arena.DefEnt, arena.DefMgr, 500, 100, reflectChance: 100);
                CastSpellForDefenseOrder(arena.AtkBeh, arena.DefBeh, TargetTypes.SingleTargetAtRange, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                ScaleExpectedSpellLossRange(30, 40, out int bounceMin, out int bounceMax);
                int bounceAtkLoss = 1000 - arena.AtkEnt.CurrentHealth;
                if (arena.DefEnt.CurrentHealth != 1000 || bounceAtkLoss < bounceMin || bounceAtkLoss > bounceMax)
                    failed.Add($"singleBounceGuard:defHp={arena.DefEnt.CurrentHealth}/1000,atkLoss={bounceAtkLoss}/{bounceMin}..{bounceMax}");
            }
            finally
            {
                arena.AtkEnt.ItemEquipTable.Clear();
                arena.DefEnt.ItemEquipTable.Clear();
            }

            if (failed.Count != 0)
                UnityEngine.Debug.LogWarning($"[13K.3-Diag] Layer 2 reflection save & single-bounce failed: [{string.Join(", ", failed)}]");
            CustomSkillTestHarness.Assert(failed.Count == 0, $"13K.3: Layer 2 reflection save & single-bounce failed: [{string.Join(", ", failed)}]", ref passed, ref total, failures);
        }

        private static void VerifyLayer3And4SpecialCases(SpellDefenseArena arena, ref int passed, ref int total, List<string> failures)
        {
            var failed = new List<string>();
            try
            {
                for (int attempt = 0; attempt != 12 && !arena.DefEnt.IsSilenced; attempt++)
                {
                    ResetDefenderWithBuffs(arena.DefEnt, arena.DefMgr, 500, 100, absorbChance: 100);
                    CastSpellForDefenseOrder(arena.AtkBeh, arena.DefBeh, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.HIT_EFFECT_SILENCE, 20, durationRounds: 2);
                    arena.DefMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS);
                }
                if (!arena.DefEnt.IsSilenced || arena.DefEnt.CurrentMagicka != 100)
                    failed.Add($"nonDestructionSilence:silenced={arena.DefEnt.IsSilenced},mp={arena.DefEnt.CurrentMagicka}/100");

                ResetDefenderWithBuffs(arena.DefEnt, arena.DefMgr, 500, 100, resistChance: 100);
                arena.DefEnt.CurrentHealth = 400;
                CastSpellForDefenseOrder(arena.DefBeh, arena.DefBeh, TargetTypes.CasterOnly, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_HEAL_HEALTH, 40);
                if (arena.DefEnt.CurrentHealth != 440) failed.Add($"casterOnlyBypass:hp={arena.DefEnt.CurrentHealth}/440");

                VerifyLayer4MaterialEdgeCases(arena, failed);
            }
            finally
            {
                arena.DefEnt.ItemEquipTable.Clear();
            }

            if (failed.Count != 0)
                UnityEngine.Debug.LogWarning($"[13K.4-Diag] Layer 3 & 4 special cases failed: [{string.Join(", ", failed)}]");
            CustomSkillTestHarness.Assert(failed.Count == 0, $"13K.4: Layer 3 & 4 special cases failed: [{string.Join(", ", failed)}]", ref passed, ref total, failures);
        }

        private static void VerifyLayer4MaterialEdgeCases(SpellDefenseArena arena, List<string> failed)
        {
            EquipEnemyArmor(arena.DefEnt, Suite13_MaterialCatalog.MAT_SDO_MIXED_POS_NEG);
            int fireBlocks = 0;
            for (int t = 0; t != 20; t++)
            {
                ResetDefenderWithBuffs(arena.DefEnt, arena.DefMgr, 500, 100);
                CastSpellForDefenseOrder(arena.AtkBeh, arena.DefBeh, TargetTypes.ByTouch, ElementTypes.Fire, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                if (arena.DefEnt.CurrentHealth == 1000) fireBlocks++;
            }
            if (fireBlocks < 14) failed.Add($"mixedFireSave:blocks={fireBlocks}/20");

            ScaleExpectedSpellLossRange(15, 30, out int coldMin, out int coldMax);
            ScaleExpectedSpellLossRange(10, 20, out int ward2xMin, out int ward2xMax);
            ScaleExpectedSpellLossRange(50, 65, out int vuln2xMin, out int vuln2xMax);

            ResetDefenderWithBuffs(arena.DefEnt, arena.DefMgr, 500, 100);
            CastSpellForDefenseOrder(arena.AtkBeh, arena.DefBeh, TargetTypes.ByTouch, ElementTypes.Cold, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
            int coldLoss = 1000 - arena.DefEnt.CurrentHealth;
            if (coldLoss < coldMin || coldLoss > coldMax) failed.Add($"mixedColdDr:loss={coldLoss}/{coldMin}..{coldMax}");

            EquipTwoPieceEnemyArmor(arena.DefEnt, Suite13_MaterialCatalog.MAT_SDO_PER_PIECE_WARD);
            ResetDefenderWithBuffs(arena.DefEnt, arena.DefMgr, 500, 100);
            CastSpellForDefenseOrder(arena.AtkBeh, arena.DefBeh, TargetTypes.ByTouch, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
            int twoPieceWardLoss = 1000 - arena.DefEnt.CurrentHealth;
            if (twoPieceWardLoss < ward2xMin || twoPieceWardLoss > ward2xMax) failed.Add($"perPieceWard2x:loss={twoPieceWardLoss}/{ward2xMin}..{ward2xMax}");
            EquipTwoPieceEnemyArmor(arena.DefEnt, Suite13_MaterialCatalog.MAT_SDO_PER_PIECE_VULN);
            ResetDefenderWithBuffs(arena.DefEnt, arena.DefMgr, 500, 100);
            CastSpellForDefenseOrder(arena.AtkBeh, arena.DefBeh, TargetTypes.ByTouch, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
            int twoPieceVulnLoss = 1000 - arena.DefEnt.CurrentHealth;
            if (twoPieceVulnLoss < vuln2xMin || twoPieceVulnLoss > vuln2xMax) failed.Add($"perPieceVuln2x:loss={twoPieceVulnLoss}/{vuln2xMin}..{vuln2xMax}");

            VerifyLayer4DrainParalyzeAndBrokenArmor(arena, failed);
        }

        private static void VerifyLayer4DrainParalyzeAndBrokenArmor(SpellDefenseArena arena, List<string> failed)
        {
            EquipEnemyArmor(arena.DefEnt, Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_SAVE_IMM);
            ResetDefenderWithBuffs(arena.DefEnt, arena.DefMgr, 500, 100, absorbChance: 100);
            CastSpellForDefenseOrder(arena.AtkBeh, arena.DefBeh, TargetTypes.ByTouch, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DRAIN_STRENGTH, 5, durationRounds: 2);
            if (arena.DefEnt.Stats.LiveStrength != 50 || arena.DefEnt.CurrentMagicka <= 100)
                failed.Add($"drainStrL1Absorb:str={arena.DefEnt.Stats.LiveStrength},mp={arena.DefEnt.CurrentMagicka}/{arena.DefEnt.MaxMagicka}");

            int paraBlocks = 0;
            for (int t = 0; t != 20; t++)
            {
                ResetDefenderWithBuffs(arena.DefEnt, arena.DefMgr, 500, 100);
                CastSpellForDefenseOrder(arena.AtkBeh, arena.DefBeh, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.HIT_EFFECT_PARALYZE, 20, durationRounds: 2);
                if (!arena.DefEnt.IsParalyzed) paraBlocks++;
            }
            if (paraBlocks < 14) failed.Add($"paralyzeL4Save:blocks={paraBlocks}/20");

            DaggerfallUnityItem brokenWard = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_DR_WARD);
            brokenWard.currentCondition = 0;
            arena.DefEnt.ItemEquipTable.Clear();
            arena.DefEnt.ItemEquipTable.EquipItem(brokenWard, alwaysEquip: true, playEquipSounds: false);
            CustomMaterialEntityArmorSync.SyncEnemyArmorValues(arena.DefEnt);
            ResetDefenderWithBuffs(arena.DefEnt, arena.DefMgr, 500, 100);
            CastSpellForDefenseOrder(arena.AtkBeh, arena.DefBeh, TargetTypes.ByTouch, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
            ScaleExpectedSpellLossRange(30, 40, out int brkMin, out int brkMax);
            int brokenLoss = 1000 - arena.DefEnt.CurrentHealth;
            if (brokenLoss < brkMin || brokenLoss > brkMax) failed.Add($"brokenArmorIgnored:loss={brokenLoss}/{brkMin}..{brkMax}");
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
            int durationRounds = 2)
        {
            CastSpellBundleInternal(casterBeh, targetBeh, targetType, element, effectKey, (magnitude, durationRounds), BundleTypes.Spell);
        }

        private static void CastSpellBundleInternal(
            DaggerfallEntityBehaviour casterBeh, DaggerfallEntityBehaviour targetBeh,
            TargetTypes targetType, ElementTypes element, string effectKey, (int Magnitude, int DurationRounds) values,
            BundleTypes bundleType)
        {
            var settings = new EffectSettings
            {
                MagnitudeBaseMin = values.Magnitude,
                MagnitudeBaseMax = values.Magnitude,
                MagnitudePerLevel = 1,
                DurationBase = values.DurationRounds,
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