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
        private static readonly string[] ElementalResistKeys =
        {
            "ElementalResistance-Fire",
            "ElementalResistance-Frost",
            "ElementalResistance-Poison",
            "ElementalResistance-Shock",
            "ElementalResistance-Magicka"
        };

        private static readonly string[] ClassicDiseaseKeys =
        {
            "Disease-BloodRot", "Disease-BrainFever", "Disease-CalironsCurse", "Disease-Cholera",
            "Disease-Chrondiasis", "Disease-Consumption", "Disease-Dementia", "Disease-Leprosy",
            "Disease-Plague", "Disease-RedDeath", "Disease-StomachRot", "Disease-SwampRot",
            "Disease-TyphoidFever", "Disease-WitchesPox", "Disease-WizardFever", "Disease-WoundRot",
            "Disease-YellowFever"
        };

        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12G-SchoolsUtility] Running Alteration, Illusion, Mysticism, Thaumaturgy & Disease live tests...");

            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
            EntityEffectManager playerEffMgr = player.EntityBehaviour.GetComponent<EntityEffectManager>();
            int savedLevel = player.Level;

            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_util_ward",
                DisplayName = "Nullward",
                ArmorRating = 10,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { "Paralysis", 100 },
                    { "Disease", 100 }
                }
            });

            try
            {
                // 1) Alteration: Paralyze, Shield, Slowfall, WaterBreathing, Climbing, Jumping, ElementalResistance x5
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, "Paralyze", 10, durationRounds: 2);
                playerEffMgr.SendMessage("DoConstantEffects", SendMessageOptions.DontRequireReceiver);
                playerEffMgr.SendMessage("UpdateEntityMods", SendMessageOptions.DontRequireReceiver);
                bool paralyzeOk = player.IsParalyzed;
                playerEffMgr.ClearSpellBundles();
                player.IsParalyzed = false;

                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, "Shield", 30, durationRounds: 2);
                bool shieldOk = playerEffMgr.FindIncumbentEffect<Shield>() != null;
                playerEffMgr.ClearSpellBundles();

                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, "Slowfall", 10, durationRounds: 2);
                playerEffMgr.SendMessage("DoConstantEffects", SendMessageOptions.DontRequireReceiver);
                playerEffMgr.SendMessage("UpdateEntityMods", SendMessageOptions.DontRequireReceiver);
                bool slowfallOk = player.IsSlowFalling;
                playerEffMgr.ClearSpellBundles();
                player.IsSlowFalling = false;

                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, "WaterBreathing", 10, durationRounds: 2);
                playerEffMgr.SendMessage("DoConstantEffects", SendMessageOptions.DontRequireReceiver);
                playerEffMgr.SendMessage("UpdateEntityMods", SendMessageOptions.DontRequireReceiver);
                bool waterBreathOk = player.IsWaterBreathing;
                playerEffMgr.ClearSpellBundles();
                player.IsWaterBreathing = false;

                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, "Climbing", 10, durationRounds: 2);
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, "Jumping", 10, durationRounds: 2);
                bool climbJumpOk = playerEffMgr.FindIncumbentEffect<Climbing>() != null && playerEffMgr.FindIncumbentEffect<Jumping>() != null;
                playerEffMgr.ClearSpellBundles();

                int elemResVerified = 0;
                for (int i = 0; i != ElementalResistKeys.Length; i++)
                {
                    Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, ElementalResistKeys[i], 20, durationRounds: 2);
                    if (playerEffMgr.FindIncumbentEffect<ElementalResistance>() != null)
                        elemResVerified++;
                    playerEffMgr.ClearSpellBundles();
                }

                bool alterationOk = paralyzeOk && shieldOk && slowfallOk && waterBreathOk && climbJumpOk && elemResVerified == 5;
                if (!alterationOk)
                    Debug.LogWarning($"[12G-AltDiag] para={paralyzeOk}, shield={shieldOk}, slowfall={slowfallOk}, waterBreath={waterBreathOk}, climbJump={climbJumpOk}, elemRes={elemResVerified}/5");

                // 2) Illusion: Chameleon (Normal/True), Invisibility (Normal/True), Shadow (Normal/True)
                bool illusionOk =
                    VerifyConcealmentFlag(player, playerEffMgr, "Chameleon-Normal", MagicalConcealmentFlags.BlendingNormal) &&
                    VerifyConcealmentFlag(player, playerEffMgr, "Chameleon-True", MagicalConcealmentFlags.BlendingTrue) &&
                    VerifyConcealmentFlag(player, playerEffMgr, "Invisibility-Normal", MagicalConcealmentFlags.InvisibleNormal) &&
                    VerifyConcealmentFlag(player, playerEffMgr, "Invisibility-True", MagicalConcealmentFlags.InvisibleTrue) &&
                    VerifyConcealmentFlag(player, playerEffMgr, "Shadow-Normal", MagicalConcealmentFlags.ShadeNormal) &&
                    VerifyConcealmentFlag(player, playerEffMgr, "Shadow-True", MagicalConcealmentFlags.ShadeTrue);

                // 3) Mysticism: Silence, ComprehendLanguages, SoulTrap
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, "Silence", 10, durationRounds: 2);
                playerEffMgr.SendMessage("DoConstantEffects", SendMessageOptions.DontRequireReceiver);
                playerEffMgr.SendMessage("UpdateEntityMods", SendMessageOptions.DontRequireReceiver);
                bool silenceOk = player.IsSilenced;
                playerEffMgr.ClearSpellBundles();
                player.IsSilenced = false;

                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, "ComprehendLanguages", 10, durationRounds: 2);
                bool comprehendOk = playerEffMgr.FindIncumbentEffect<ComprehendLanguages>() != null;
                playerEffMgr.ClearSpellBundles();

                GameObject soulTargetGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                    "CSF_S12_SoulTarget", MobileTypes.SkeletalWarrior, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 200, new Vector3(0f, 0f, 3f),
                    out DaggerfallEntityBehaviour soulTargetBeh, out EnemyEntity soulTarget);
                bool soulTrapOk = false;
                try
                {
                    EntityEffectManager soulEffMgr = soulTargetGo.GetComponent<EntityEffectManager>();
                    Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, soulTargetBeh, TargetTypes.ByTouch, ElementTypes.Magic, "SoulTrap", 10, durationRounds: 2);
                    soulEffMgr.SendMessage("DoConstantEffects", SendMessageOptions.DontRequireReceiver);
                    soulEffMgr.SendMessage("UpdateEntityMods", SendMessageOptions.DontRequireReceiver);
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
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, "WaterWalking", 10, durationRounds: 2);
                playerEffMgr.SendMessage("DoConstantEffects", SendMessageOptions.DontRequireReceiver);
                playerEffMgr.SendMessage("UpdateEntityMods", SendMessageOptions.DontRequireReceiver);
                bool waterWalkOk = player.IsWaterWalking;
                playerEffMgr.ClearSpellBundles();
                player.IsWaterWalking = false;

                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, "SpellReflection", 10, durationRounds: 2);
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, "SpellResistance", 10, durationRounds: 2);
                bool reflectAndResistOk = playerEffMgr.FindIncumbentEffect<SpellReflection>() != null &&
                                          playerEffMgr.FindIncumbentEffect<SpellResistance>() != null;
                playerEffMgr.ClearSpellBundles();

                bool charmPacifyOk =
                    VerifyPacifyOrCharm(player.EntityBehaviour, MobileTypes.Knight, EntityTypes.EnemyClass, "Charm") &&
                    VerifyPacifyOrCharm(player.EntityBehaviour, MobileTypes.Rat, EntityTypes.EnemyMonster, "Pacify-Animal") &&
                    VerifyPacifyOrCharm(player.EntityBehaviour, MobileTypes.SkeletalWarrior, EntityTypes.EnemyMonster, "Pacify-Undead") &&
                    VerifyPacifyOrCharm(player.EntityBehaviour, MobileTypes.OrcWarlord, EntityTypes.EnemyMonster, "Pacify-Humanoid") &&
                    VerifyPacifyOrCharm(player.EntityBehaviour, MobileTypes.Daedroth, EntityTypes.EnemyMonster, "Pacify-Daedra");
                bool thaumaturgyOk = waterWalkOk && reflectAndResistOk && charmPacifyOk;
                if (!thaumaturgyOk)
                    Debug.LogWarning($"[12G-ThaumDiag] waterWalk={waterWalkOk}, reflectAndResist={reflectAndResistOk}, charmPacify={charmPacifyOk}");

                // 5) Classic Diseases (all 17 templates via BundleTypes.Disease + Disease SavingThrowModifier + Cure-Disease)
                player.Level = Math.Max(player.Level, 2);
                int diseasesVerified = 0;
                for (int i = 0; i != ClassicDiseaseKeys.Length; i++)
                {
                    Diseases diseaseType = (Diseases)i;
                    EntityEffectBundle diseaseBundle = playerEffMgr.CreateDisease(diseaseType);
                    playerEffMgr.AssignBundle(diseaseBundle, AssignBundleFlags.BypassSavingThrows);
                    if (playerEffMgr.DiseaseCount == 1)
                        diseasesVerified++;
                    else
                        Debug.LogWarning($"[12G-DisDiag] {ClassicDiseaseKeys[i]} ({diseaseType}) failed: diseaseCount={playerEffMgr.DiseaseCount}");
                    playerEffMgr.CureAllDiseases();
                    playerEffMgr.ClearSpellBundles();
                }
                // Verify +100 Disease & Paralysis SavingThrowModifier immunity from custom armor
                DaggerfallUnityItem nullCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(nullCuirass, "csf_s12_util_ward");
                player.ItemEquipTable.EquipItem(nullCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                int diseaseSavePct = FormulaHelper.SavingThrow(DFCareer.Elements.DiseaseOrPoison, DFCareer.EffectFlags.Disease, player, 0);
                int paralyzeSavePct = FormulaHelper.SavingThrow(DFCareer.Elements.Magic, DFCareer.EffectFlags.Paralysis, player, 0);
                Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
                bool diseaseOk = diseasesVerified == ClassicDiseaseKeys.Length && diseaseSavePct == 0 && paralyzeSavePct == 0;
                CustomSkillTestHarness.Assert(
                alterationOk && illusionOk && mysticismOk && thaumaturgyOk && diseaseOk,
                $"12G-SchoolsUtility failed (alt={alterationOk}, ill={illusionOk}, mys={mysticismOk}, thaum={thaumaturgyOk}, dis={diseaseOk} [{diseasesVerified}/{ClassicDiseaseKeys.Length}, dPct={diseaseSavePct}, pPct={paralyzeSavePct}])",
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
            effMgr.SendMessage("UpdateEntityMods", SendMessageOptions.DontRequireReceiver);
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