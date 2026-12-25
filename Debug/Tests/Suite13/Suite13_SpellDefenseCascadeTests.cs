using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.Player;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 13K (Part 2): Multi-effect hybrid bundle cascades, partial 50% roll fall-throughs,
    /// full 4-layer cascades, AoE target types, and <c>E -&gt; P</c> / <c>P -&gt; E</c> symmetry.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 13K.5   | Hybrid bundle [Damage-Health + Silence] on L1+L2      | L1 absorbs Damage-Health; Silence reflects bundle
    /// 13K.6   | Partial 50% L2/L3 rolls falling through to L3/L4      | Reflected/resisted intercept; remainder hits L3/L4
    /// 13K.7   | Full 4-layer cascade (L1 full MP -&gt; L2 50% -&gt; L3 50%) | L1 skips, L2/L3 gate ~50% each, remainder hits L4
    /// 13K.8   | E -&gt; P 5-element symmetry, AoE &amp; self-AoE guard       | Player L1-L4 matches Enemy; self-AoE skips L2 bounce
    /// </code>
    /// </remarks>
    internal static class Suite13_SpellDefenseCascadeTests
    {
        internal static void Run(SpellDefenseArena arena, ref int passed, ref int total, List<string> failures)
        {
            VerifyHybridMultiEffectBundle(arena, ref passed, ref total, failures);
            VerifyPartialRollFallThroughs(arena, ref passed, ref total, failures);
            VerifyFullFourLayerCascade(arena, ref passed, ref total, failures);
            VerifyDirectionSymmetryAndAoe(arena, ref passed, ref total, failures);
        }

        private static void VerifyHybridMultiEffectBundle(SpellDefenseArena arena, ref int passed, ref int total, List<string> failures)
        {
            var failed = new List<string>();
            var dmgSettings = new EffectSettings { MagnitudeBaseMin = 40, MagnitudeBaseMax = 40, MagnitudePerLevel = 1, ChanceBase = 100, ChancePerLevel = 1 };
            var silSettings = new EffectSettings { MagnitudeBaseMin = 20, MagnitudeBaseMax = 20, MagnitudePerLevel = 1, DurationBase = 2, DurationPerLevel = 1, ChanceBase = 100, ChancePerLevel = 1 };
            var bundleSettings = new EffectBundleSettings
            {
                Version = EntityEffectBroker.CurrentSpellVersion,
                Name = CustomSkillTestConstants.LIVE_TEST_SPELL_NAME,
                BundleType = BundleTypes.Spell,
                TargetType = TargetTypes.SingleTargetAtRange,
                ElementType = ElementTypes.Shock,
                Effects = new EffectEntry[]
                {
                    new EffectEntry(CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, dmgSettings),
                    new EffectEntry(CombatDomainKeys.HIT_EFFECT_SILENCE, silSettings)
                }
            };

            bool hybridOk = false;
            int attemptsUsed = 0;
            for (int attempt = 0; attempt != 12 && !hybridOk; attempt++)
            {
                attemptsUsed++;
                LiveCombatAssertionHelpers.ResetCombatantForOnHit(arena.AtkEnt, arena.AtkMgr, 1000);
                Suite13_SpellDefenseOrderTests.ResetDefenderWithBuffs(arena.DefEnt, arena.DefMgr, 500, 100, absorbChance: 100, reflectChance: 100);
                arena.DefMgr.AssignBundle(new EntityEffectBundle(bundleSettings, arena.AtkBeh), AssignBundleFlags.BypassChance);
                arena.DefMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS);
                arena.AtkMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS);

                hybridOk = arena.DefEnt.CurrentMagicka > 100 &&
                           arena.DefEnt.CurrentHealth == 1000 &&
                           arena.AtkEnt.CurrentHealth < 1000 &&
                           arena.AtkEnt.IsSilenced;
            }

            if (!hybridOk)
            {
                if (arena.DefEnt.CurrentMagicka <= 100 || arena.DefEnt.CurrentHealth != 1000)
                    failed.Add($"defenderState(attempts={attemptsUsed}/12):mp={arena.DefEnt.CurrentMagicka}/100,hp={arena.DefEnt.CurrentHealth}/1000");
                if (arena.AtkEnt.CurrentHealth >= 1000 || !arena.AtkEnt.IsSilenced)
                    failed.Add($"reflectedCasterState(attempts={attemptsUsed}/12):hp={arena.AtkEnt.CurrentHealth}/<1000,sil={arena.AtkEnt.IsSilenced},atkWil={arena.AtkEnt.Stats.LiveWillpower}");
            }

            if (failed.Count != 0)
                UnityEngine.Debug.LogWarning($"[13K.5-Diag] Hybrid multi-effect bundle failed: [{string.Join(", ", failed)}]");
            CustomSkillTestHarness.Assert(failed.Count == 0, $"13K.5: Hybrid multi-effect bundle (L1 absorb + L2 reflect) failed: [{string.Join(", ", failed)}]", ref passed, ref total, failures);
        }

        private static void VerifyPartialRollFallThroughs(SpellDefenseArena arena, ref int passed, ref int total, List<string> failures)
        {
            var failed = new List<string>();
            try
            {
                Suite13_SpellDefenseOrderTests.EquipEnemyArmor(arena.DefEnt, Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_DR_WARD);
                RunPartialReflectPass("passA", arena, 15, 30, resistChance: 0, failed);

                Suite13_SpellDefenseOrderTests.EquipEnemyArmor(arena.DefEnt, Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_VULN);
                RunPartialReflectPass("passB", arena, 45, 60, resistChance: 0, failed);
                RunPartialReflectPass("passC", arena, 0, 0, resistChance: 100, failed);
                RunPartialResistPass("passD", arena, 45, 60, failed);
            }
            finally
            {
                arena.DefEnt.ItemEquipTable.Clear();
            }

            if (failed.Count != 0)
                UnityEngine.Debug.LogWarning($"[13K.6-Diag] Partial 50% roll fall-throughs failed: [{string.Join(", ", failed)}]");
            CustomSkillTestHarness.Assert(failed.Count == 0, $"13K.6: Partial 50% roll fall-throughs (L2/L3 -> L3/L4) failed: [{string.Join(", ", failed)}]", ref passed, ref total, failures);
        }

        private static void RunPartialReflectPass(string passName, SpellDefenseArena arena, int minFallthroughLoss, int maxFallthroughLoss, int resistChance, List<string> failed)
        {
            int minLoss = minFallthroughLoss;
            int maxLoss = maxFallthroughLoss;
            if (maxFallthroughLoss > 0)
                Suite13_SpellDefenseOrderTests.ScaleExpectedSpellLossRange(minFallthroughLoss, maxFallthroughLoss, out minLoss, out maxLoss);

            int reflectCount = 0;
            for (int t = 0; t != 20; t++)
            {
                LiveCombatAssertionHelpers.ResetCombatantForOnHit(arena.AtkEnt, arena.AtkMgr, 1000);
                Suite13_SpellDefenseOrderTests.ResetDefenderWithBuffs(arena.DefEnt, arena.DefMgr, 500, 100, reflectChance: 50, resistChance: resistChance);
                Suite13_SpellDefenseOrderTests.CastSpellForDefenseOrder(arena.AtkBeh, arena.DefBeh, TargetTypes.SingleTargetAtRange, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                int atkLoss = 1000 - arena.AtkEnt.CurrentHealth;
                int defLoss = 1000 - arena.DefEnt.CurrentHealth;
                if (atkLoss > 0 && defLoss == 0) reflectCount++;
                else if (atkLoss != 0 || defLoss < minLoss || defLoss > maxLoss)
                    failed.Add($"{passName}_t{t}:atkLoss={atkLoss},defLoss={defLoss}/{minLoss}..{maxLoss}");
            }
            if (reflectCount < 3 || reflectCount > 17)
                failed.Add($"{passName}ReflectCount={reflectCount}/3..17");
        }

        private static void RunPartialResistPass(string passName, SpellDefenseArena arena, int minFallthroughLoss, int maxFallthroughLoss, List<string> failed)
        {
            Suite13_SpellDefenseOrderTests.ScaleExpectedSpellLossRange(minFallthroughLoss, maxFallthroughLoss, out int minLoss, out int maxLoss);
            int resistCount = 0;
            for (int t = 0; t != 20; t++)
            {
                Suite13_SpellDefenseOrderTests.ResetDefenderWithBuffs(arena.DefEnt, arena.DefMgr, 500, 100, resistChance: 50);
                Suite13_SpellDefenseOrderTests.CastSpellForDefenseOrder(arena.AtkBeh, arena.DefBeh, TargetTypes.ByTouch, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                int defLoss = 1000 - arena.DefEnt.CurrentHealth;
                if (defLoss == 0) resistCount++;
                else if (defLoss < minLoss || defLoss > maxLoss)
                    failed.Add($"{passName}_t{t}:defLoss={defLoss}/{minLoss}..{maxLoss}");
            }
            if (resistCount < 3 || resistCount > 17)
                failed.Add($"{passName}ResistCount={resistCount}/3..17");
        }

        private static void VerifyFullFourLayerCascade(SpellDefenseArena arena, ref int passed, ref int total, List<string> failures)
        {
            var failed = new List<string>();
            Suite13_SpellDefenseOrderTests.ScaleExpectedSpellLossRange(45, 60, out int l4Min, out int l4Max);
            int reflectCount = 0;
            int resistCount = 0;
            int layer4HitCount = 0;
            try
            {
                Suite13_SpellDefenseOrderTests.EquipEnemyArmor(arena.DefEnt, Suite13_MaterialCatalog.MAT_SDO_MIXED_POS_NEG);
                for (int t = 0; t != 30; t++)
                {
                    LiveCombatAssertionHelpers.ResetCombatantForOnHit(arena.AtkEnt, arena.AtkMgr, 1000);
                    Suite13_SpellDefenseOrderTests.ResetDefenderWithBuffs(arena.DefEnt, arena.DefMgr, 500, 500, absorbChance: 100, reflectChance: 50, resistChance: 50);
                    Suite13_SpellDefenseOrderTests.CastSpellForDefenseOrder(arena.AtkBeh, arena.DefBeh, TargetTypes.SingleTargetAtRange, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                    int atkLoss = 1000 - arena.AtkEnt.CurrentHealth;
                    int defLoss = 1000 - arena.DefEnt.CurrentHealth;
                    if (arena.DefEnt.CurrentMagicka != 500) failed.Add($"t{t}:mpChanged={arena.DefEnt.CurrentMagicka}");
                    if (atkLoss > 0 && defLoss == 0) reflectCount++;
                    else if (atkLoss == 0 && defLoss == 0) resistCount++;
                    else if (atkLoss == 0 && defLoss >= l4Min && defLoss <= l4Max) layer4HitCount++;
                    else failed.Add($"t{t}:unexpectedOutcome(atkLoss={atkLoss},defLoss={defLoss}/{l4Min}..{l4Max})");
                }
                if (reflectCount < 5 || resistCount < 2 || layer4HitCount < 2)
                    failed.Add($"cascadeDistribution(reflect={reflectCount},resist={resistCount},l4={layer4HitCount}/30)");
            }
            finally
            {
                arena.DefEnt.ItemEquipTable.Clear();
            }

            if (failed.Count != 0)
                UnityEngine.Debug.LogWarning($"[13K.7-Diag] Full 4-layer cascade failed: [{string.Join(", ", failed)}]");
            CustomSkillTestHarness.Assert(failed.Count == 0, $"13K.7: Full 4-layer cascade (L1 full MP -> L2 50% -> L3 50% -> L4) failed: [{string.Join(", ", failed)}]", ref passed, ref total, failures);
        }

        private static void VerifyDirectionSymmetryAndAoe(SpellDefenseArena arena, ref int passed, ref int total, List<string> failures)
        {
            PlayerEntity player = arena.Player;
            var failed = new List<string>();
            DaggerfallEntityBehaviour playerBeh = player.EntityBehaviour;
            EntityEffectManager playerMgr = playerBeh.GetComponent<EntityEffectManager>();
            RaceTemplate savedBirthRace = player.BirthRaceTemplate;
            int savedBioMagic = player.BiographyResistMagicMod;
            int savedInt = player.Stats.GetPermanentStatValue(DFCareer.Stats.Intelligence);
            int savedWill = player.Stats.GetPermanentStatValue(DFCareer.Stats.Willpower);
            int savedLuck = player.Stats.GetPermanentStatValue(DFCareer.Stats.Luck);
            float savedSpMult = player.Career.SpellPointMultiplierValue;
            DFCareer.Tolerance[] savedTolerances = { player.Career.Magic, player.Career.Fire, player.Career.Frost, player.Career.Shock, player.Career.Poison };
            try
            {
                LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(player, includeElements: true);
                if (MightyMagickCompat.IsSavingThrowActive || BattleOfWillsCompat.IsActive)
                {
                    // Redguard has zero racial Fire/Cold/Shock/Magic resistance (Breton has +30% Magic resistance)
                    player.BirthRaceTemplate = CharacterDocument.GetRaceTemplate(Races.Redguard);
                    player.BiographyResistMagicMod = 0;
                    player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 50);
                    player.Stats.SetPermanentStatValue(DFCareer.Stats.Endurance, 50);
                    player.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 50);
                }
                Suite13_SpellDefenseOrderTests.ScaleExpectedSpellLossRange(30, 40, out int reflectMin, out int reflectMax);
                Suite13_SpellDefenseOrderTests.ScaleExpectedSpellLossRange(45, 60, out int vulnMin, out int vulnMax);
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Intelligence, 100);
                player.Career.SpellPointMultiplierValue = 10.0f;
                DaggerfallUnityItem playerVuln = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Cuirass, Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_VULN);
                player.ItemEquipTable.Clear();
                player.ItemEquipTable.EquipItem(playerVuln, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                const int playerSafeHp = 50000;
                for (int i = 0; i != CombatDomainKeys.ALL_FIVE_SPELL_ELEMENTS.Length; i++)
                {
                    ElementTypes elem = CombatDomainKeys.ALL_FIVE_SPELL_ELEMENTS[i];
                    LiveCombatAssertionHelpers.ResetCombatantForOnHit(arena.AtkEnt, arena.AtkMgr, 1000);
                    Suite13_SpellDefenseOrderTests.ResetDefenderWithBuffs(player, playerMgr, 500, 100, absorbChance: 100, reflectChance: 100, resistChance: 100);
                    player.MaxHealth = playerSafeHp;
                    player.CurrentHealth = playerSafeHp;
                    player.CurrentMagicka = 100;
                    Suite13_SpellDefenseOrderTests.CastSpellForDefenseOrder(arena.AtkBeh, playerBeh, TargetTypes.SingleTargetAtRange, elem, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                    if (player.CurrentHealth != playerSafeHp || arena.AtkEnt.CurrentHealth != 1000 || player.CurrentMagicka <= 100)
                        failed.Add($"eToP_L1Wins({elem}):pHp={player.CurrentHealth},eHp={arena.AtkEnt.CurrentHealth},pMp={player.CurrentMagicka}");
                    LiveCombatAssertionHelpers.ResetCombatantForOnHit(arena.AtkEnt, arena.AtkMgr, 1000);
                    Suite13_SpellDefenseOrderTests.ResetDefenderWithBuffs(player, playerMgr, 500, 500, reflectChance: 100);
                    player.MaxHealth = playerSafeHp;
                    player.CurrentHealth = playerSafeHp;
                    player.CurrentMagicka = player.MaxMagicka;
                    Suite13_SpellDefenseOrderTests.CastSpellForDefenseOrder(arena.AtkBeh, playerBeh, TargetTypes.SingleTargetAtRange, elem, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                    int enemyReflectLoss = 1000 - arena.AtkEnt.CurrentHealth;
                    if (player.CurrentHealth != playerSafeHp || enemyReflectLoss < reflectMin || enemyReflectLoss > reflectMax)
                        failed.Add($"eToP_L2Reflect({elem}):pHp={player.CurrentHealth},eLoss={enemyReflectLoss}/{reflectMin}..{reflectMax}");
                    Suite13_SpellDefenseOrderTests.ResetDefenderWithBuffs(player, playerMgr, 500, 100);
                    if (MightyMagickCompat.IsSavingThrowActive || BattleOfWillsCompat.IsActive)
                    {
                        player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 50);
                        player.Stats.SetPermanentStatValue(DFCareer.Stats.Endurance, 50);
                        player.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 50);
                    }
                    player.MaxHealth = playerSafeHp;
                    player.CurrentHealth = playerSafeHp;
                    player.CurrentMagicka = 100;
                    Suite13_SpellDefenseOrderTests.CastSpellForDefenseOrder(arena.AtkBeh, playerBeh, TargetTypes.ByTouch, elem, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                    int playerVulnLoss = playerSafeHp - player.CurrentHealth;
                    if (playerVulnLoss < vulnMin || playerVulnLoss > vulnMax)
                    {
                        int pWil = player.Stats.LiveWillpower;
                        int aWil = arena.AtkEnt.Stats.LiveWillpower;
                        int matSave = CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(player, DFCareer.Elements.Magic, DFCareer.EffectFlags.Magic);
                        int matDr = CustomMaterialDefenseResolver.ComputeElementalDamageReduction(player, DFCareer.Elements.Magic, DFCareer.EffectFlags.Magic);
                        failed.Add($"eToP_L4Vuln({elem}):pLoss={playerVulnLoss}/{vulnMin}..{vulnMax}(pWil={pWil},aWil={aWil},race={player.Race},careerMagic={player.Career.Magic},bioMagic={player.BiographyResistMagicMod},matSave={matSave},matDr={matDr},mmMult={MightyMagickCompat.SavingThrowMultiplier})");
                    }
                }
                Suite13_SpellDefenseOrderTests.EquipEnemyArmor(arena.DefEnt, Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_VULN);
                Suite13_SpellDefenseOrderTests.ResetDefenderWithBuffs(arena.AtkEnt, arena.AtkMgr, 500, 100, absorbChance: 100);
                Suite13_SpellDefenseOrderTests.ResetDefenderWithBuffs(arena.DefEnt, arena.DefMgr, 500, 100);
                Suite13_SpellDefenseOrderTests.CastSpellForDefenseOrder(playerBeh, arena.AtkBeh, TargetTypes.AreaAtRange, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                Suite13_SpellDefenseOrderTests.CastSpellForDefenseOrder(playerBeh, arena.DefBeh, TargetTypes.AreaAtRange, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                int defBShockLoss = 1000 - arena.DefEnt.CurrentHealth;
                if (arena.AtkEnt.CurrentHealth != 1000 || arena.AtkEnt.CurrentMagicka <= 100 || defBShockLoss < vulnMin || defBShockLoss > vulnMax)
                    failed.Add($"aoeSplitTargets:atkHp={arena.AtkEnt.CurrentHealth},atkMp={arena.AtkEnt.CurrentMagicka},defBLoss={defBShockLoss}/{vulnMin}..{vulnMax}");
                Suite13_SpellDefenseOrderTests.ResetDefenderWithBuffs(arena.AtkEnt, arena.AtkMgr, 500, 100, reflectChance: 100, resistChance: 100);
                Suite13_SpellDefenseOrderTests.CastSpellForDefenseOrder(arena.AtkBeh, arena.AtkBeh, TargetTypes.AreaAtRange, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                if (arena.AtkEnt.CurrentHealth != 1000)
                    failed.Add($"selfAoeNoBounce:atkHp={arena.AtkEnt.CurrentHealth}/1000");
            }
            finally
            {
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                arena.DefEnt.ItemEquipTable.Clear();
                player.BirthRaceTemplate = savedBirthRace;
                player.BiographyResistMagicMod = savedBioMagic;
                player.Career.SpellPointMultiplierValue = savedSpMult;
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Intelligence, savedInt);
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, savedWill);
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, savedLuck);
                player.Career.Magic = savedTolerances[0];
                player.Career.Fire = savedTolerances[1];
                player.Career.Frost = savedTolerances[2];
                player.Career.Shock = savedTolerances[3];
                player.Career.Poison = savedTolerances[4];
            }

            if (failed.Count != 0)
                UnityEngine.Debug.LogWarning($"[13K.8-Diag] Direction symmetry & AoE failed: [{string.Join(", ", failed)}]");
            CustomSkillTestHarness.Assert(failed.Count == 0, $"13K.8: E->P 5-element symmetry, AoE & self-AoE guard failed: [{string.Join(", ", failed)}]", ref passed, ref total, failures);
        }
    }
}
