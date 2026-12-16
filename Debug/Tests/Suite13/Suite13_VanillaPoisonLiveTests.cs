using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 13A: Live vanilla poison verification covering all 12 Daggerfall poisons
    /// (infection + physiological stat/vital changes), <c>AllowPoison = false</c> stripping,
    /// and <c>PoisonDurationMultiplier</c> saving-throw duration halving.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 13A.1   | Live strikes applying each of all 12 vanilla poisons  | PoisonCount == 1 &amp; exact vital/stat changes occur
    /// 13A.2   | ApplyMaterial with AllowPoison = false on poisoned item| Pre-coated poisonType strips to Poisons.None
    /// 13A.3   | Armor equipped with PoisonDurationMultiplier = 0.5f   | Poison saving-throw duration pct halves to 38..50%
    /// </code>
    /// </remarks>
    internal static class Suite13_VanillaPoisonLiveTests
    {
        /// <summary>
        /// Executes all Section 13A live poison and anti-venom checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite13][13A] Running All-12 Vanilla Poisons, AllowPoison Stripping & PoisonDurationMultiplier live tests...");

            player.Skills.SetPermanentSkillValue(DFCareer.Skills.ShortBlade, 100);
            Suite13_MaterialCatalog.RegisterPoisonAndEffectMaterials();

            DaggerfallUnityItem viperDagger = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Dagger, Suite13_MaterialCatalog.MAT_POISON_WEP);

            VerifyAllTwelvePoisonsLive(player, viperDagger, ref passed, ref total, failures);
            VerifyAllowPoisonStripping(ref passed, ref total, failures);
            VerifyPoisonDurationMultiplier(player, ref passed, ref total, failures);
        }

        private static void VerifyAllTwelvePoisonsLive(PlayerEntity player, DaggerfallUnityItem viperDagger, ref int passed, ref int total, List<string> failures)
        {
            int poisonsVerified = 0;
            var failedPoisons = new List<string>();
            CustomMaterialDefinition poisonWepDef = CustomMaterialRegistry.GetById(Suite13_MaterialCatalog.MAT_POISON_WEP);

            uint savedClassicTime = DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.ToClassicDaggerfallTime();
            GameObject targetGo = LiveCombatTestFixtures.CreateLiveEnemy(
                "CSF_S13_PoisonTarget", MobileTypes.OrcWarlord, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 500, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour targetBeh, out EnemyEntity target);
            try
            {
                LiveCombatTestFixtures.SetEnemyAwareOfAttacker(targetGo, player.EntityBehaviour);
                EntityEffectManager effMgr = targetGo.GetComponent<EntityEffectManager>();
                for (int pIdx = 0; pIdx != CombatDomainKeys.ALL_VANILLA_POISONS.Length; pIdx++)
                {
                    Poisons poison = CombatDomainKeys.ALL_VANILLA_POISONS[pIdx];
                    poisonWepDef.ApplyPoisonOnHit = poison;

                    effMgr?.CureAllPoisons();
                    effMgr?.CureAllAttributes();
                    effMgr?.ClearSpellBundles();
                    LiveCombatTestFixtures.SetPermissiveHitAc(target);
                    LiveCombatAssertionHelpers.SetUniformPermanentStats(target, 50);
                    effMgr?.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
                    target.MaxHealth = 500;
                    target.CurrentHealth = 500;
                    target.CurrentFatigue = 250;
                    target.MaxMagicka = 500;
                    target.CurrentMagicka = 250;

                    int dmg = LiveCombatTestFixtures.ExecuteLiveSwing(player, targetBeh, viperDagger);
                    int hpAfterHit = target.CurrentHealth;

                    DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.RaiseTime(15 * 60);
                    effMgr.SendMessage(DfuReflectionKeys.MSG_ON_NEW_MAGIC_ROUND, SendMessageOptions.DontRequireReceiver);
                    effMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);

                    bool infected = dmg > 0 && effMgr != null && effMgr.PoisonCount == 1;
                    bool effectApplied = VerifyPoisonPhysiologicalEffect(poison, target, hpAfterHit, 250, 250);
                    if (infected && effectApplied)
                        poisonsVerified++;
                    else
                        failedPoisons.Add($"{poison}(inf={infected},fx={effectApplied})");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(targetGo);
                DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.FromClassicDaggerfallTime(savedClassicTime);
            }


            bool allPoisonsOk = poisonsVerified == CombatDomainKeys.ALL_VANILLA_POISONS.Length;
            if (!allPoisonsOk)
                Debug.LogWarning($"[13A.1-Diag] Vanilla poison matrix failed ({poisonsVerified}/{CombatDomainKeys.ALL_VANILLA_POISONS.Length}): [{string.Join(", ", failedPoisons)}]");

            CustomSkillTestHarness.Assert(
                allPoisonsOk,
                $"13A.1: All-12 vanilla poisons live check failed ({poisonsVerified}/{CombatDomainKeys.ALL_VANILLA_POISONS.Length})",
                ref passed, ref total, failures);
        }

        private static void VerifyAllowPoisonStripping(ref int passed, ref int total, List<string> failures)
        {
            DaggerfallUnityItem pureSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            pureSword.poisonType = Poisons.Nux_Vomica;
            CustomMaterialRegistry.ApplyMaterial(pureSword, Suite13_MaterialCatalog.MAT_NOPOISON_WEP);
            bool allowPoisonBlocked = pureSword.poisonType == Poisons.None;

            if (!allowPoisonBlocked)
                Debug.LogWarning($"[13A.2-Diag] AllowPoison=false failed to strip poison: poisonType={pureSword.poisonType}");

            CustomSkillTestHarness.Assert(
                allowPoisonBlocked,
                $"13A.2: AllowPoison=false failed to strip pre-coated poison (poisonType={pureSword.poisonType})",
                ref passed, ref total, failures);
        }

        private static void VerifyPoisonDurationMultiplier(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            DaggerfallUnityItem venomCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Cuirass, Suite13_MaterialCatalog.MAT_ANTIVENOM_ARMOR);
            player.ItemEquipTable.EquipItem(venomCuirass, alwaysEquip: true, playEquipSounds: false);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            int savedWil = player.Stats.GetPermanentStatValue(DFCareer.Stats.Willpower);
            int savedLck = player.Stats.GetPermanentStatValue(DFCareer.Stats.Luck);
            DFCareer.Tolerance savedPoisonTol = player.Career != null ? player.Career.Poison : DFCareer.Tolerance.Normal;
            DFCareer.Tolerance savedMagicTol = player.Career != null ? player.Career.Magic : DFCareer.Tolerance.Normal;
            int poisonPctWithHalfMult = 0;
            try
            {
                LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(player, includeElements: true);
                // Sample across 40 rolls so DFU's 5% minimum critical save floor (returning 0) cannot mask the 0.5x scale
                for (int r = 0; r != 40; r++)
                {
                    int pct = FormulaHelper.SavingThrow(DFCareer.Elements.DiseaseOrPoison, DFCareer.EffectFlags.Poison, player, -500);
                    if (pct > poisonPctWithHalfMult)
                        poisonPctWithHalfMult = pct;
                }
            }
            finally
            {
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, savedWil);
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, savedLck);
                if (player.Career != null)
                {
                    player.Career.Poison = savedPoisonTol;
                    player.Career.Magic = savedMagicTol;
                }
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            }

            bool poisonDurationHalved = poisonPctWithHalfMult >= 38 && poisonPctWithHalfMult <= 50;
            if (!poisonDurationHalved)
                Debug.LogWarning($"[13A.3-Diag] PoisonDurationMultiplier check failed: durationPct={poisonPctWithHalfMult}/50");

            CustomSkillTestHarness.Assert(
                poisonDurationHalved,
                $"13A.3: PoisonDurationMultiplier failed (durationPct={poisonPctWithHalfMult}/50)",
                ref passed, ref total, failures);
        }

        private static bool VerifyPoisonPhysiologicalEffect(Poisons poison, EnemyEntity target, int hpBeforeTick, int baseFatigue, int baseMagicka)
        {
            switch (poison)
            {
                case Poisons.Nux_Vomica:
                case Poisons.Moonseed:
                case Poisons.Pyrrhic_Acid:
                    return target.CurrentHealth != hpBeforeTick;
                case Poisons.Arsenic:
                    return target.CurrentHealth != hpBeforeTick && target.Stats.GetLiveStatValue(DFCareer.Stats.Endurance) != 50;
                case Poisons.Drothweed:
                    return target.Stats.GetLiveStatValue(DFCareer.Stats.Strength) != 50 && target.Stats.GetLiveStatValue(DFCareer.Stats.Agility) != 50 && target.Stats.GetLiveStatValue(DFCareer.Stats.Speed) != 50;
                case Poisons.Somnalius:
                    return target.CurrentFatigue != baseFatigue;
                case Poisons.Magebane:
                    return target.Stats.GetLiveStatValue(DFCareer.Stats.Willpower) != 50 && target.CurrentMagicka != baseMagicka;
                case Poisons.Thyrwort:
                    return target.Stats.GetLiveStatValue(DFCareer.Stats.Willpower) != 50 && target.Stats.GetLiveStatValue(DFCareer.Stats.Personality) != 50;
                case Poisons.Indulcet:
                    return target.CurrentFatigue != baseFatigue && target.Stats.GetLiveStatValue(DFCareer.Stats.Luck) > 50;
                case Poisons.Sursum:
                    return target.Stats.GetLiveStatValue(DFCareer.Stats.Intelligence) != 50 && target.Stats.GetLiveStatValue(DFCareer.Stats.Strength) > 50;
                case Poisons.Quaesto_Vil:
                    return target.Stats.GetLiveStatValue(DFCareer.Stats.Willpower) != 50 && target.CurrentFatigue > baseFatigue;
                case Poisons.Aegrotat:
                    return target.Stats.GetLiveStatValue(DFCareer.Stats.Endurance) != 50 && target.CurrentMagicka > baseMagicka;
                default:
                    return false;
            }
        }
    }
}