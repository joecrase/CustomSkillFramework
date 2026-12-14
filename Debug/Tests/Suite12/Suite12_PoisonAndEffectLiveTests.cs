using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    internal static class Suite12_PoisonAndEffectLiveTests
    {
        private const string MAT_POISON_WEP = "csf_s12_poison_wep";
        private const string MAT_NOPOISON_WEP = "csf_s12_nopoison_wep";
        private const string MAT_ANTIVENOM_ARMOR = "csf_s12_antivenom_armor";
        private const string MAT_SPELLBLADE_WEP = "csf_s12_spellblade_wep";

        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12D] Running exhaustive Poison (all 12 vanilla poisons + live physiological effects) & On-Hit Spell Effect live tests...");

            player.Skills.SetPermanentSkillValue(DFCareer.Skills.ShortBlade, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);

            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_POISON_WEP,
                DisplayName = "Viperfang",
                DamageModifier = 4,
                ToHitModifier = 100,
                ApplyPoisonOnHit = Poisons.Nux_Vomica,
                PoisonChance = 100,
                BypassPoisonResistance = true,
                ApplyEffectOnHit = CombatDomainKeys.SPELL_EFFECT_CONTINUOUS_DAMAGE_HEALTH,
                EffectChance = 100,
                EffectMagnitude = 10,
                EffectDuration = 3
            });

            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_NOPOISON_WEP,
                DisplayName = "Purelight",
                DamageModifier = 4,
                AllowPoison = false
            });

            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_ANTIVENOM_ARMOR,
                DisplayName = "Venomward",
                ArmorRating = 10,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_POISON, -100 }
                },
                PoisonDurationMultiplier = 0.5f
            });

            // 1) Exhaustive loop over ALL 12 vanilla Poisons: verify both infection AND exact physiological effect after advancing 15 game minutes
            int poisonsVerified = 0;
            var failedPoisons = new List<string>();
            CustomMaterialDefinition poisonWepDef = CustomMaterialRegistry.GetById(MAT_POISON_WEP);
            DaggerfallUnityItem viperDagger = ItemBuilder.CreateWeapon(Weapons.Dagger, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(viperDagger, MAT_POISON_WEP);

            uint savedClassicTime = DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.ToClassicDaggerfallTime();
            try
            {
                for (int pIdx = 0; pIdx != CombatDomainKeys.ALL_VANILLA_POISONS.Length; pIdx++)
                {
                    Poisons poison = CombatDomainKeys.ALL_VANILLA_POISONS[pIdx];
                    poisonWepDef.ApplyPoisonOnHit = poison;

                    GameObject targetGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                        $"CSF_S12_PoisonTarget_{poison}", MobileTypes.OrcWarlord, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 500, new Vector3(0f, 0f, 3f),
                        out DaggerfallEntityBehaviour targetBeh, out EnemyEntity target);
                    try
                    {
                        Suite12_CombatTestFixtures.SetPermissiveHitAc(target);
                        for (int s = 0; s != DaggerfallStats.Count; s++)
                            target.Stats.SetPermanentStatValue(s, 50);

                        target.MaxHealth = 500;
                        target.CurrentHealth = 500;
                        target.CurrentFatigue = 250;
                        target.MaxMagicka = 500;
                        target.CurrentMagicka = 250;

                        EntityEffectManager effMgr = targetGo.GetComponent<EntityEffectManager>();
                        int dmg = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, targetBeh, viperDagger);
                        int hpAfterHit = target.CurrentHealth;

                        // Advance 15 game minutes so minutesToStart (max 12) elapses and poison ticks active rounds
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
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(targetGo);
                    }
                }
            }
            finally
            {
                DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.FromClassicDaggerfallTime(savedClassicTime);
            }

            // 2) AllowPoison = false strips pre-coated vanilla poison on ApplyMaterial and prevents poison infliction
            DaggerfallUnityItem pureSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            pureSword.poisonType = Poisons.Nux_Vomica;
            CustomMaterialRegistry.ApplyMaterial(pureSword, MAT_NOPOISON_WEP);
            bool allowPoisonBlocked = pureSword.poisonType == Poisons.None;

            // 3) Live ContinuousDamage-Health magic-round HP tick & PoisonDurationMultiplier (0.5x)
            GameObject dotTargetGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_DotTarget", MobileTypes.OrcWarlord, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 400, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour dotTargetBeh, out EnemyEntity dotTarget);
            try
            {
                Suite12_CombatTestFixtures.SetPermissiveHitAc(dotTarget);
                dotTarget.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 1);
                dotTarget.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 1);
                if (dotTarget.Career != null)
                    dotTarget.Career.Magic = DFCareer.Tolerance.CriticalWeakness;
                EntityEffectManager dotEffMgr = dotTargetGo.GetComponent<EntityEffectManager>();
                int hitDmg = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, dotTargetBeh, viperDagger);
                int hpAfterImpact = dotTarget.CurrentHealth;

                uint beforeDotTime = DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.ToClassicDaggerfallTime();
                try
                {
                    // Round 1 flushes pendingBundles into active instancedBundles; Round 2 executes ContinuousDamage-Health MagicRound tick
                    DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.RaiseTime(60);
                    dotEffMgr.SendMessage(DfuReflectionKeys.MSG_ON_NEW_MAGIC_ROUND, SendMessageOptions.DontRequireReceiver);
                    DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.RaiseTime(60);
                    dotEffMgr.SendMessage(DfuReflectionKeys.MSG_ON_NEW_MAGIC_ROUND, SendMessageOptions.DontRequireReceiver);
                }
                finally
                {
                    DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.FromClassicDaggerfallTime(beforeDotTime);
                }
                int hpAfterRound = dotTarget.CurrentHealth;
                bool dotTickedHp = hitDmg > 0 && hpAfterImpact == 400 - hitDmg && hpAfterRound != hpAfterImpact;
                if (!dotTickedHp)
                    Debug.LogWarning($"[12D-DotDiag] hitDmg={hitDmg}, hpAfterImpact={hpAfterImpact} (expected {400 - hitDmg}), hpAfterRound={hpAfterRound}, effectCount={dotEffMgr?.EffectCount}, magicTol={dotTarget.Career?.Magic}");

                // Verify PoisonDurationMultiplier = 0.5f halves saving-throw duration percentage on Player wearing Venomward
                Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
                DaggerfallUnityItem venomCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(venomCuirass, MAT_ANTIVENOM_ARMOR);
                player.ItemEquipTable.EquipItem(venomCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

                int savedWil = player.Stats.GetPermanentStatValue(DFCareer.Stats.Willpower);
                int savedLck = player.Stats.GetPermanentStatValue(DFCareer.Stats.Luck);
                DFCareer.Tolerance savedPoisonTol = player.Career != null ? player.Career.Poison : DFCareer.Tolerance.Normal;
                DFCareer.Tolerance savedMagicTol = player.Career != null ? player.Career.Magic : DFCareer.Tolerance.Normal;
                int poisonPctWithHalfMult;
                try
                {
                    player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 1);
                    player.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 1);
                    if (player.Career != null)
                    {
                        player.Career.Poison = DFCareer.Tolerance.CriticalWeakness;
                        player.Career.Magic = DFCareer.Tolerance.CriticalWeakness;
                    }
                    poisonPctWithHalfMult = FormulaHelper.SavingThrow(DFCareer.Elements.DiseaseOrPoison, DFCareer.EffectFlags.Poison, player, -500);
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
                }
                // 100% * 0.5 = 50 (or 90% * 0.5 = 45 if player race grants a -10 racial partial save)
                bool poisonDurationHalved = poisonPctWithHalfMult == 50 || poisonPctWithHalfMult == 45;

                Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);

                // 4) Exhaustive Multi-School ApplyEffectOnHit Weapon Matrix across Player -> Enemy, Enemy -> Player, and Enemy -> Enemy
                bool onHitSchoolsOk = VerifyMultiSchoolOnHitWeaponMatrix(player, out string onHitDetail);

                bool section12DOk = poisonsVerified == CombatDomainKeys.ALL_VANILLA_POISONS.Length &&
                                    allowPoisonBlocked &&
                                    dotTickedHp &&
                                    poisonDurationHalved &&
                                    onHitSchoolsOk;
                if (!section12DOk)
                {
                    Debug.LogWarning($"[12D-Diag] poisons={poisonsVerified}/{CombatDomainKeys.ALL_VANILLA_POISONS.Length} [{string.Join(", ", failedPoisons)}], allowPoison={allowPoisonBlocked}, dotTick={dotTickedHp} [{hpAfterImpact}->{hpAfterRound}], durationPct={poisonPctWithHalfMult}/50, onHitSchools={onHitSchoolsOk} [{onHitDetail}]");
                }

                CustomSkillTestHarness.Assert(
                    section12DOk,
                    $"12D: Exhaustive poison/effect live check failed (poisons={poisonsVerified}/{CombatDomainKeys.ALL_VANILLA_POISONS.Length} [{string.Join(", ", failedPoisons)}], allowPoison={allowPoisonBlocked}, dotTick={dotTickedHp} [{hpAfterImpact}->{hpAfterRound}], durationPct={poisonPctWithHalfMult}/50, onHitSchools={onHitSchoolsOk} [{onHitDetail}])",
                    ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(dotTargetGo);
            }
        }

        private static bool VerifyMultiSchoolOnHitWeaponMatrix(PlayerEntity player, out string detail)
        {
            detail = "OK";
            string[] schoolEffectKeys =
            {
                CombatDomainKeys.HIT_EFFECT_PARALYZE,
                CombatDomainKeys.HIT_EFFECT_SILENCE,
                CombatDomainKeys.SPELL_EFFECT_SOUL_TRAP,
                CombatDomainKeys.SPELL_EFFECT_DRAIN_STRENGTH,
                CombatDomainKeys.SPELL_EFFECT_DAMAGE_FATIGUE,
                CombatDomainKeys.SPELL_EFFECT_DAMAGE_SPELL_POINTS,
                CombatDomainKeys.SPELL_EFFECT_CHAMELEON_TRUE,
                CombatDomainKeys.SPELL_EFFECT_SHIELD
            };

            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_SPELLBLADE_WEP,
                DisplayName = "Spellblade",
                DamageModifier = 4,
                ToHitModifier = 100,
                ApplyEffectOnHit = CombatDomainKeys.HIT_EFFECT_PARALYZE,
                EffectChance = 100,
                EffectMagnitude = 100,
                EffectDuration = 3
            });

            CustomMaterialDefinition def = CustomMaterialRegistry.GetById(MAT_SPELLBLADE_WEP);
            DaggerfallUnityItem spellSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(spellSword, MAT_SPELLBLADE_WEP);

            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
            EntityEffectManager playerEffMgr = player.EntityBehaviour.GetComponent<EntityEffectManager>();
            int savedPlayerStr = player.Stats.GetPermanentStatValue(DFCareer.Stats.Strength);
            int savedPlayerWil = player.Stats.GetPermanentStatValue(DFCareer.Stats.Willpower);
            int savedPlayerLck = player.Stats.GetPermanentStatValue(DFCareer.Stats.Luck);
            DFCareer.Tolerance savedPlayerMagicTol = player.Career != null ? player.Career.Magic : DFCareer.Tolerance.Normal;
            if (player.Career != null)
                player.Career.Magic = DFCareer.Tolerance.CriticalWeakness;
            player.Stats.SetPermanentStatValue(DFCareer.Stats.Strength, 50);
            player.MaxHealth = Math.Max(player.MaxHealth, 1000);
            player.MaxMagicka = Math.Max(player.MaxMagicka, 1000);

            GameObject enemyAttGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_OnHitAttacker", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 500, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour enemyAttBeh, out EnemyEntity enemyAtt);

            GameObject enemyDefGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_OnHitDefender", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 1000, new Vector3(0f, 0f, 4f),
                out DaggerfallEntityBehaviour enemyDefBeh, out EnemyEntity enemyDef);

            try
            {
                enemyAtt.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
                if (enemyDef.Career != null)
                {
                    enemyDef.Career.Paralysis = DFCareer.Tolerance.Normal;
                    enemyDef.Career.Magic = DFCareer.Tolerance.CriticalWeakness;
                }
                EntityEffectManager enemyDefEffMgr = enemyDefGo.GetComponent<EntityEffectManager>();

                for (int i = 0; i != schoolEffectKeys.Length; i++)
                {
                    string key = schoolEffectKeys[i];
                    if (key == CombatDomainKeys.SPELL_EFFECT_SOUL_TRAP)
                        continue;

                    def.ApplyEffectOnHit = key;

                    bool requiresHpLoss = key != CombatDomainKeys.SPELL_EFFECT_SHIELD;

                    // Case A: Player -> Enemy
                    ResetCombatantForOnHitCheck(enemyDef, enemyDefEffMgr);
                    int dmgPe = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, enemyDefBeh, spellSword);
                    enemyDefEffMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS, SendMessageOptions.DontRequireReceiver);
                    enemyDefEffMgr.SendMessage(DfuReflectionKeys.MSG_ON_NEW_MAGIC_ROUND, SendMessageOptions.DontRequireReceiver);
                    enemyDefEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
                    if ((requiresHpLoss && dmgPe <= 0) || !VerifyOnHitApplied(key, enemyDef, enemyDefEffMgr))
                    {
                        detail = $"P->E failed for {key} (dmg={dmgPe})";
                        Debug.LogWarning($"[12D-OnHitDiag] {detail}, effectCount={enemyDefEffMgr?.EffectCount}, isParalyzed={enemyDef.IsParalyzed}, isSilenced={enemyDef.IsSilenced}, liveStr={enemyDef.Stats.GetLiveStatValue(DFCareer.Stats.Strength)}");
                        return false;
                    }
                    enemyDefEffMgr.CureAllAttributes();
                    enemyDefEffMgr.ClearSpellBundles();

                    // Case B: Enemy -> Enemy
                    ResetCombatantForOnHitCheck(enemyDef, enemyDefEffMgr);
                    int dmgEe = Suite12_CombatTestFixtures.ExecuteLiveSwing(enemyAtt, enemyDefBeh, spellSword);
                    enemyDefEffMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS, SendMessageOptions.DontRequireReceiver);
                    enemyDefEffMgr.SendMessage(DfuReflectionKeys.MSG_ON_NEW_MAGIC_ROUND, SendMessageOptions.DontRequireReceiver);
                    enemyDefEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
                    if ((requiresHpLoss && dmgEe <= 0) || !VerifyOnHitApplied(key, enemyDef, enemyDefEffMgr))
                    {
                        detail = $"E->E failed for {key} (dmg={dmgEe})";
                        Debug.LogWarning($"[12D-OnHitDiag] {detail}, effectCount={enemyDefEffMgr?.EffectCount}, isParalyzed={enemyDef.IsParalyzed}, isSilenced={enemyDef.IsSilenced}, liveStr={enemyDef.Stats.GetLiveStatValue(DFCareer.Stats.Strength)}");
                        return false;
                    }
                    enemyDefEffMgr.CureAllAttributes();
                    enemyDefEffMgr.ClearSpellBundles();

                    // Case C: Enemy -> Player (skip SoulTrap which DFU restricts to EnemyMonster only)
                    if (key != CombatDomainKeys.SPELL_EFFECT_SOUL_TRAP)
                    {
                        ResetCombatantForOnHitCheck(player, playerEffMgr);
                        int dmgEp = Suite12_CombatTestFixtures.ExecuteLiveSwing(enemyAtt, player.EntityBehaviour, spellSword);
                        playerEffMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS, SendMessageOptions.DontRequireReceiver);
                        playerEffMgr.SendMessage(DfuReflectionKeys.MSG_ON_NEW_MAGIC_ROUND, SendMessageOptions.DontRequireReceiver);
                        playerEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
                        if ((requiresHpLoss && dmgEp <= 0) || !VerifyOnHitApplied(key, player, playerEffMgr))
                        {
                            detail = $"E->P failed for {key} (dmg={dmgEp})";
                            Debug.LogWarning($"[12D-OnHitDiag] {detail}, effectCount={playerEffMgr?.EffectCount}, isParalyzed={player.IsParalyzed}, isSilenced={player.IsSilenced}, liveStr={player.Stats.GetLiveStatValue(DFCareer.Stats.Strength)}");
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
                    player.Career.Magic = savedPlayerMagicTol;
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Strength, savedPlayerStr);
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, savedPlayerWil);
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, savedPlayerLck);
                player.IsParalyzed = false;
                player.IsSilenced = false;
                player.MagicalConcealmentFlags = MagicalConcealmentFlags.None;
                playerEffMgr?.CureAllAttributes();
                playerEffMgr?.ClearSpellBundles();
                UnityEngine.Object.DestroyImmediate(enemyAttGo);
                UnityEngine.Object.DestroyImmediate(enemyDefGo);
            }
        }

        private static void ResetCombatantForOnHitCheck(DaggerfallEntity entity, EntityEffectManager effMgr)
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
            entity.CurrentHealth = Math.Max(entity.CurrentHealth, 500);
            entity.CurrentFatigue = 300;
            entity.CurrentMagicka = 300;
            Suite12_CombatTestFixtures.SetPermissiveHitAc(entity);
        }

        private static bool VerifyOnHitApplied(string effectKey, DaggerfallEntity target, EntityEffectManager targetEffMgr)
        {
            switch (effectKey)
            {
                case CombatDomainKeys.HIT_EFFECT_PARALYZE:
                    return target.IsParalyzed;
                case CombatDomainKeys.HIT_EFFECT_SILENCE:
                    return target.IsSilenced;
                case CombatDomainKeys.SPELL_EFFECT_SOUL_TRAP:
                    return target is EnemyEntity enemy && enemy.SoulTrapActive;
                case CombatDomainKeys.SPELL_EFFECT_DRAIN_STRENGTH:
                    return target.Stats.GetLiveStatValue(DFCareer.Stats.Strength) != 50;
                case CombatDomainKeys.SPELL_EFFECT_DAMAGE_FATIGUE:
                    return target.CurrentFatigue != 300;
                case CombatDomainKeys.SPELL_EFFECT_DAMAGE_SPELL_POINTS:
                    return target.CurrentMagicka != 300;
                case CombatDomainKeys.SPELL_EFFECT_CHAMELEON_TRUE:
                case CombatDomainKeys.SPELL_EFFECT_SHIELD:
                    return targetEffMgr.EffectBundles != null && targetEffMgr.EffectBundles.Length != 0;
                default:
                    return false;
            }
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
                    return target.CurrentHealth != hpBeforeTick &&
                           target.Stats.GetLiveStatValue(DFCareer.Stats.Endurance) != 50;

                case Poisons.Drothweed:
                    return target.Stats.GetLiveStatValue(DFCareer.Stats.Strength) != 50 &&
                    target.Stats.GetLiveStatValue(DFCareer.Stats.Agility) != 50 &&
                    target.Stats.GetLiveStatValue(DFCareer.Stats.Speed) != 50;
                case Poisons.Somnalius:
                    return target.CurrentFatigue != baseFatigue;
                case Poisons.Magebane:
                    return target.Stats.GetLiveStatValue(DFCareer.Stats.Willpower) != 50 &&
                    target.CurrentMagicka != baseMagicka;
                case Poisons.Thyrwort:
                    return target.Stats.GetLiveStatValue(DFCareer.Stats.Willpower) != 50 &&
                    target.Stats.GetLiveStatValue(DFCareer.Stats.Personality) != 50;
                case Poisons.Indulcet:
                    return target.CurrentFatigue != baseFatigue &&
                    target.Stats.GetLiveStatValue(DFCareer.Stats.Luck) > 50;
                case Poisons.Sursum:
                    return target.Stats.GetLiveStatValue(DFCareer.Stats.Intelligence) != 50 &&
                    target.Stats.GetLiveStatValue(DFCareer.Stats.Strength) > 50;
                case Poisons.Quaesto_Vil:
                    return target.Stats.GetLiveStatValue(DFCareer.Stats.Willpower) != 50 &&
                    target.CurrentFatigue > baseFatigue;
                case Poisons.Aegrotat:
                    return target.Stats.GetLiveStatValue(DFCareer.Stats.Endurance) != 50 &&
                    target.CurrentMagicka > baseMagicka;
                default:
                    return false;
            }
        }
    }
}