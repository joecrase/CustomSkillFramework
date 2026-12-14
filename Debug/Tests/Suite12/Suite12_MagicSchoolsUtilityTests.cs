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
using DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    internal static class Suite12_MagicSchoolsUtilityTests
    {
        private const string MAT_UTIL_WARD = "csf_s12_util_ward";

        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12G-SchoolsUtility] Running Alteration, Illusion, Mysticism, Thaumaturgy & Disease live tests...");

            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
            EntityEffectManager playerEffMgr = player.EntityBehaviour.GetComponent<EntityEffectManager>();
            int savedLevel = player.Level;

            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_UTIL_WARD,
                DisplayName = "Nullward",
                ArmorRating = 10,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_PARALYSIS, 100 },
                    { CombatDomainKeys.ELEMENT_DISEASE, 100 }
                }
            });

            try
            {
                // 1) Alteration: Paralyze, Shield, Slowfall, WaterBreathing, Climbing, Jumping, ElementalResistance x5
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.HIT_EFFECT_PARALYZE, 10, durationRounds: 2);
                playerEffMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS, SendMessageOptions.DontRequireReceiver);
                playerEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
                bool paralyzeOk = player.IsParalyzed;
                playerEffMgr.ClearSpellBundles();
                player.IsParalyzed = false;

                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_SHIELD, 30, durationRounds: 2);
                bool shieldOk = playerEffMgr.FindIncumbentEffect<Shield>() != null;
                playerEffMgr.ClearSpellBundles();

                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_SLOWFALL, 10, durationRounds: 2);
                playerEffMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS, SendMessageOptions.DontRequireReceiver);
                playerEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
                bool slowfallOk = player.IsSlowFalling;
                playerEffMgr.ClearSpellBundles();
                player.IsSlowFalling = false;

                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_WATER_BREATHING, 10, durationRounds: 2);
                playerEffMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS, SendMessageOptions.DontRequireReceiver);
                playerEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
                bool waterBreathOk = player.IsWaterBreathing;
                playerEffMgr.ClearSpellBundles();
                player.IsWaterBreathing = false;

                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_CLIMBING, 10, durationRounds: 2);
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, "Jumping", 10, durationRounds: 2);
                bool climbJumpOk = playerEffMgr.FindIncumbentEffect<Climbing>() != null && playerEffMgr.FindIncumbentEffect<Jumping>() != null;
                playerEffMgr.ClearSpellBundles();

                int elemResVerified = 0;
                for (int i = 0; i != CombatDomainKeys.ALL_ELEMENTAL_RESIST_KEYS.Length; i++)
                {
                    Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.ALL_ELEMENTAL_RESIST_KEYS[i], 20, durationRounds: 2);
                    if (playerEffMgr.FindIncumbentEffect<ElementalResistance>() != null)
                        elemResVerified++;
                    playerEffMgr.ClearSpellBundles();
                }

                bool alterationOk = paralyzeOk && shieldOk && slowfallOk && waterBreathOk && climbJumpOk && elemResVerified == 5;
                if (!alterationOk)
                    Debug.LogWarning($"[12G-AltDiag] para={paralyzeOk}, shield={shieldOk}, slowfall={slowfallOk}, waterBreath={waterBreathOk}, climbJump={climbJumpOk}, elemRes={elemResVerified}/5");

                // 2) Illusion: Chameleon (Normal/True), Invisibility (Normal/True), Shadow (Normal/True)
                bool illusionOk =
                    VerifyConcealmentFlag(player, playerEffMgr, CombatDomainKeys.SPELL_EFFECT_CHAMELEON_NORMAL, MagicalConcealmentFlags.BlendingNormal) &&
                    VerifyConcealmentFlag(player, playerEffMgr, CombatDomainKeys.SPELL_EFFECT_CHAMELEON_TRUE, MagicalConcealmentFlags.BlendingTrue) &&
                    VerifyConcealmentFlag(player, playerEffMgr, CombatDomainKeys.SPELL_EFFECT_INVISIBILITY_NORMAL, MagicalConcealmentFlags.InvisibleNormal) &&
                    VerifyConcealmentFlag(player, playerEffMgr, CombatDomainKeys.SPELL_EFFECT_INVISIBILITY_TRUE, MagicalConcealmentFlags.InvisibleTrue) &&
                    VerifyConcealmentFlag(player, playerEffMgr, CombatDomainKeys.SPELL_EFFECT_SHADOW_NORMAL, MagicalConcealmentFlags.ShadeNormal) &&
                    VerifyConcealmentFlag(player, playerEffMgr, CombatDomainKeys.SPELL_EFFECT_SHADOW_TRUE, MagicalConcealmentFlags.ShadeTrue);

                // 3) Mysticism: Silence, ComprehendLanguages, SoulTrap
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.HIT_EFFECT_SILENCE, 10, durationRounds: 2);
                playerEffMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS, SendMessageOptions.DontRequireReceiver);
                playerEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
                bool silenceOk = player.IsSilenced;
                playerEffMgr.ClearSpellBundles();
                player.IsSilenced = false;

                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_COMPREHEND_LANGUAGES, 10, durationRounds: 2);
                bool comprehendOk = playerEffMgr.FindIncumbentEffect<ComprehendLanguages>() != null;
                playerEffMgr.ClearSpellBundles();

                GameObject soulTargetGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                    "CSF_S12_SoulTarget", MobileTypes.SkeletalWarrior, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 200, new Vector3(0f, 0f, 3f),
                    out DaggerfallEntityBehaviour soulTargetBeh, out EnemyEntity soulTarget);
                bool soulTrapOk = false;
                try
                {
                    EntityEffectManager soulEffMgr = soulTargetGo.GetComponent<EntityEffectManager>();
                    Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, soulTargetBeh, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_SOUL_TRAP, 10, durationRounds: 2);
                    soulEffMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS, SendMessageOptions.DontRequireReceiver);
                    soulEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
                    soulTrapOk = soulTarget.SoulTrapActive;
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(soulTargetGo);
                }

                bool mysticismOk = silenceOk && comprehendOk && soulTrapOk;
                if (!mysticismOk)
                    Debug.LogWarning($"[12G-MysDiag] silence={silenceOk}, comprehend={comprehendOk}, soulTrap={soulTrapOk}");

                // 4) Thaumaturgy: WaterWalking, SpellReflection, SpellResistance, Charm, Pacify (Animal/Undead/Humanoid/Daedra)
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_WATER_WALKING, 10, durationRounds: 2);
                playerEffMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS, SendMessageOptions.DontRequireReceiver);
                playerEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
                bool waterWalkOk = player.IsWaterWalking;
                playerEffMgr.ClearSpellBundles();
                player.IsWaterWalking = false;

                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_SPELL_REFLECTION, 10, durationRounds: 2);
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_SPELL_RESISTANCE, 10, durationRounds: 2);
                bool reflectAndResistOk = playerEffMgr.FindIncumbentEffect<SpellReflection>() != null &&
                                          playerEffMgr.FindIncumbentEffect<SpellResistance>() != null;
                playerEffMgr.ClearSpellBundles();

                bool charmPacifyOk =
                    VerifyPacifyOrCharm(player.EntityBehaviour, MobileTypes.Knight, EntityTypes.EnemyClass, CombatDomainKeys.SPELL_EFFECT_CHARM) &&
                    VerifyPacifyOrCharm(player.EntityBehaviour, MobileTypes.Rat, EntityTypes.EnemyMonster, CombatDomainKeys.SPELL_EFFECT_PACIFY_ANIMAL) &&
                    VerifyPacifyOrCharm(player.EntityBehaviour, MobileTypes.SkeletalWarrior, EntityTypes.EnemyMonster, CombatDomainKeys.SPELL_EFFECT_PACIFY_UNDEAD) &&
                    VerifyPacifyOrCharm(player.EntityBehaviour, MobileTypes.OrcWarlord, EntityTypes.EnemyMonster, CombatDomainKeys.SPELL_EFFECT_PACIFY_HUMANOID) &&
                    VerifyPacifyOrCharm(player.EntityBehaviour, MobileTypes.Daedroth, EntityTypes.EnemyMonster, CombatDomainKeys.SPELL_EFFECT_PACIFY_DAEDRA);
                bool thaumaturgyOk = waterWalkOk && reflectAndResistOk && charmPacifyOk;
                if (!thaumaturgyOk)
                    Debug.LogWarning($"[12G-ThaumDiag] waterWalk={waterWalkOk}, reflectAndResist={reflectAndResistOk}, charmPacify={charmPacifyOk}");

                // 5) Classic Diseases (all 17 templates via BundleTypes.Disease + Disease SavingThrowModifier + Cure-Disease)
                player.Level = Math.Max(player.Level, 2);
                int diseasesVerified = 0;
                for (int i = 0; i != CombatDomainKeys.ALL_CLASSIC_DISEASE_KEYS.Length; i++)
                {
                    Diseases diseaseType = (Diseases)i;
                    EntityEffectBundle diseaseBundle = playerEffMgr.CreateDisease(diseaseType);
                    playerEffMgr.AssignBundle(diseaseBundle, AssignBundleFlags.BypassSavingThrows);
                    if (playerEffMgr.DiseaseCount == 1)
                        diseasesVerified++;
                    else
                        Debug.LogWarning($"[12G-DisDiag] {CombatDomainKeys.ALL_CLASSIC_DISEASE_KEYS[i]} ({diseaseType}) failed: diseaseCount={playerEffMgr.DiseaseCount}");
                    playerEffMgr.CureAllDiseases();
                    playerEffMgr.ClearSpellBundles();
                }
                // Verify +100 Disease & Paralysis SavingThrowModifier immunity from custom armor
                DaggerfallUnityItem nullCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(nullCuirass, MAT_UTIL_WARD);
                player.ItemEquipTable.EquipItem(nullCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                int diseaseSavePct = FormulaHelper.SavingThrow(DFCareer.Elements.DiseaseOrPoison, DFCareer.EffectFlags.Disease, player, 0);
                int paralyzeSavePct = FormulaHelper.SavingThrow(DFCareer.Elements.Magic, DFCareer.EffectFlags.Paralysis, player, 0);
                Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
                bool diseaseOk = diseasesVerified == CombatDomainKeys.ALL_CLASSIC_DISEASE_KEYS.Length && diseaseSavePct == 0 && paralyzeSavePct == 0;
                CustomSkillTestHarness.Assert(
                alterationOk && illusionOk && mysticismOk && thaumaturgyOk && diseaseOk,
                $"12G-SchoolsUtility failed (alt={alterationOk}, ill={illusionOk}, mys={mysticismOk}, thaum={thaumaturgyOk}, dis={diseaseOk} [{diseasesVerified}/{CombatDomainKeys.ALL_CLASSIC_DISEASE_KEYS.Length}, dPct={diseaseSavePct}, pPct={paralyzeSavePct}])",
                ref passed, ref total, failures);
            }
            finally
            {
                player.Level = savedLevel;
                player.IsParalyzed = false;
                player.IsSlowFalling = false;
                player.IsWaterBreathing = false;
                player.IsWaterWalking = false;
                player.IsSilenced = false;
                player.MagicalConcealmentFlags = MagicalConcealmentFlags.None;
                playerEffMgr?.CureAllDiseases();
                playerEffMgr?.ClearSpellBundles();
                Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
            }
        }
        private static bool VerifyConcealmentFlag(PlayerEntity player, EntityEffectManager effMgr, string effectKey, MagicalConcealmentFlags expectedFlag)
        {
            player.MagicalConcealmentFlags = MagicalConcealmentFlags.None;
            Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, effectKey, 10, durationRounds: 2);
            effMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
            bool hasFlag = (player.MagicalConcealmentFlags & expectedFlag) == expectedFlag;
            effMgr.ClearSpellBundles();
            player.MagicalConcealmentFlags = MagicalConcealmentFlags.None;
            return hasFlag;
        }
        private static bool VerifyPacifyOrCharm(DaggerfallEntityBehaviour caster, MobileTypes mobileType, EntityTypes entityType, string effectKey)
        {
            GameObject go = Suite12_CombatTestFixtures.CreateLiveEnemy(
                $"CSF_S12_Pacify_{effectKey}", mobileType, entityType, WeaponMaterialTypes.Iron, 200, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour targetBeh, out EnemyEntity _);
            try
            {
                EnemyMotor motor = go.GetComponent<EnemyMotor>() ?? go.AddComponent<EnemyMotor>();
                motor.IsHostile = true;
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(caster, targetBeh, TargetTypes.ByTouch, ElementTypes.Magic, effectKey, 10);
                if (motor.IsHostile)
                    Debug.LogWarning($"[12G-PacifyDiag] {effectKey} on {mobileType} left motor.IsHostile=True");
                return !motor.IsHostile;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}