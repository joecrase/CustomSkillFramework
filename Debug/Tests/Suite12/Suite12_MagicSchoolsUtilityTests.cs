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
    /// <summary>
    /// Section 12G: Live Alteration, Illusion, Mysticism, Thaumaturgy, and classic Disease
    /// verification covering movement/utility incumbents, all 6 concealment flags, soul-trapping,
    /// creature pacification, all 17 classic disease templates, and ward saving-throw immunity.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 12G.1   | Alteration: Paralyze, Shield, Slowfall, Swim, Jump, Res| All flags &amp; 5 ElementalResistance incumbents attach
    /// 12G.2   | Illusion: Chameleon, Invisibility &amp; Shadow (Norm/True) | All 6 MagicalConcealmentFlags activate cleanly
    /// 12G.3   | Mysticism: Silence, ComprehendLanguages &amp; SoulTrap     | Player flags/incumbents set; enemy SoulTrapActive
    /// 12G.4   | Thaumaturgy: WaterWalk, Reflect, Resist, Charm &amp; Pacify| Flags/incumbents attach; all 5 enemy types pacify
    /// 12G.5   | All 17 classic Diseases &amp; +100 Disease/Paralysis ward  | All 17 infect (DiseaseCount==1); ward save pct == 0
    /// </code>
    /// </remarks>
    internal static class Suite12_MagicSchoolsUtilityTests
    {
        private const string MAT_UTIL_WARD = "csf_s12_util_ward";

        /// <summary>
        /// Executes all Section 12G live utility magic school and disease checks.
        /// </summary>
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
                VerifyAlterationEffects(player, playerEffMgr, ref passed, ref total, failures);
                VerifyIllusionEffects(player, playerEffMgr, ref passed, ref total, failures);
                VerifyMysticismEffects(player, playerEffMgr, ref passed, ref total, failures);
                VerifyThaumaturgyEffects(player, playerEffMgr, ref passed, ref total, failures);
                VerifyClassicDiseasesAndWardImmunity(player, playerEffMgr, ref passed, ref total, failures);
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
        /// <summary>
        /// Test 12G.1: Verifies Alteration effects (<c>Paralyze</c>, <c>Shield</c>, <c>Slowfall</c>,
        /// <c>WaterBreathing</c>, <c>Climbing</c>, <c>Jumping</c>, and all 5 <c>ElementalResistance</c> variants).
        /// </summary>
        private static void VerifyAlterationEffects(
            PlayerEntity player,
            EntityEffectManager playerEffMgr,
            ref int passed,
            ref int total,
            List<string> failures)
        {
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
            Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_JUMPING, 10, durationRounds: 2);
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
                Debug.LogWarning($"[12G.1-Diag] Alteration failed: para={paralyzeOk}, shield={shieldOk}, slowfall={slowfallOk}, waterBreath={waterBreathOk}, climbJump={climbJumpOk}, elemRes={elemResVerified}/5");

            CustomSkillTestHarness.Assert(
                alterationOk,
                $"12G.1: Alteration effects failed (para={paralyzeOk}, shield={shieldOk}, slowfall={slowfallOk}, waterBreath={waterBreathOk}, climbJump={climbJumpOk}, elemRes={elemResVerified}/5)",
                ref passed, ref total, failures);
        }

        /// <summary>
        /// Test 12G.2: Verifies all 6 Illusion concealment effects (<c>Chameleon</c>, <c>Invisibility</c>,
        /// and <c>Shadow</c> in both Normal and True forms) set their expected <see cref="MagicalConcealmentFlags"/>.
        /// </summary>
        private static void VerifyIllusionEffects(
            PlayerEntity player,
            EntityEffectManager playerEffMgr,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            bool illusionOk =
                VerifyConcealmentFlag(player, playerEffMgr, CombatDomainKeys.SPELL_EFFECT_CHAMELEON_NORMAL, MagicalConcealmentFlags.BlendingNormal) &&
                VerifyConcealmentFlag(player, playerEffMgr, CombatDomainKeys.SPELL_EFFECT_CHAMELEON_TRUE, MagicalConcealmentFlags.BlendingTrue) &&
                VerifyConcealmentFlag(player, playerEffMgr, CombatDomainKeys.SPELL_EFFECT_INVISIBILITY_NORMAL, MagicalConcealmentFlags.InvisibleNormal) &&
                VerifyConcealmentFlag(player, playerEffMgr, CombatDomainKeys.SPELL_EFFECT_INVISIBILITY_TRUE, MagicalConcealmentFlags.InvisibleTrue) &&
                VerifyConcealmentFlag(player, playerEffMgr, CombatDomainKeys.SPELL_EFFECT_SHADOW_NORMAL, MagicalConcealmentFlags.ShadeNormal) &&
                VerifyConcealmentFlag(player, playerEffMgr, CombatDomainKeys.SPELL_EFFECT_SHADOW_TRUE, MagicalConcealmentFlags.ShadeTrue);

            if (!illusionOk)
                Debug.LogWarning("[12G.2-Diag] Illusion concealment flags check failed.");

            CustomSkillTestHarness.Assert(
                illusionOk,
                "12G.2: Illusion concealment flags (Chameleon/Invisibility/Shadow Normal & True) failed",
                ref passed, ref total, failures);
        }

        /// <summary>
        /// Test 12G.3: Verifies Mysticism effects (<c>Silence</c>, <c>ComprehendLanguages</c>, and <c>SoulTrap</c>).
        /// </summary>
        private static void VerifyMysticismEffects(
            PlayerEntity player,
            EntityEffectManager playerEffMgr,
            ref int passed,
            ref int total,
            List<string> failures)
        {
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
                Debug.LogWarning($"[12G.3-Diag] Mysticism failed: silence={silenceOk}, comprehend={comprehendOk}, soulTrap={soulTrapOk}");

            CustomSkillTestHarness.Assert(
                mysticismOk,
                $"12G.3: Mysticism effects failed (silence={silenceOk}, comprehend={comprehendOk}, soulTrap={soulTrapOk})",
                ref passed, ref total, failures);
        }

        /// <summary>
        /// Test 12G.4: Verifies Thaumaturgy effects (<c>WaterWalking</c>, <c>SpellReflection</c>,
        /// <c>SpellResistance</c>, <c>Charm</c>, and all 4 <c>Pacify-*</c> creature-group spells).
        /// </summary>
        private static void VerifyThaumaturgyEffects(
            PlayerEntity player,
            EntityEffectManager playerEffMgr,
            ref int passed,
            ref int total,
            List<string> failures)
        {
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
                Debug.LogWarning($"[12G.4-Diag] Thaumaturgy failed: waterWalk={waterWalkOk}, reflectAndResist={reflectAndResistOk}, charmPacify={charmPacifyOk}");

            CustomSkillTestHarness.Assert(
                thaumaturgyOk,
                $"12G.4: Thaumaturgy effects failed (waterWalk={waterWalkOk}, reflectAndResist={reflectAndResistOk}, charmPacify={charmPacifyOk})",
                ref passed, ref total, failures);
        }

        /// <summary>
        /// Test 12G.5: Verifies all 17 classic disease templates via <see cref="EntityEffectManager.CreateDisease"/>
        /// and validates +100 Disease and Paralysis <c>SavingThrowModifiers</c> ward immunity.
        /// </summary>
        private static void VerifyClassicDiseasesAndWardImmunity(
            PlayerEntity player,
            EntityEffectManager playerEffMgr,
            ref int passed,
            ref int total,
            List<string> failures)
        {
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

            DaggerfallUnityItem nullCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(nullCuirass, MAT_UTIL_WARD);
            player.ItemEquipTable.EquipItem(nullCuirass, alwaysEquip: true, playEquipSounds: false);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            int diseaseSavePct = FormulaHelper.SavingThrow(DFCareer.Elements.DiseaseOrPoison, DFCareer.EffectFlags.Disease, player, 0);
            int paralyzeSavePct = FormulaHelper.SavingThrow(DFCareer.Elements.Magic, DFCareer.EffectFlags.Paralysis, player, 0);
            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);

            bool diseaseOk = diseasesVerified == CombatDomainKeys.ALL_CLASSIC_DISEASE_KEYS.Length && diseaseSavePct == 0 && paralyzeSavePct == 0;
            if (!diseaseOk)
                Debug.LogWarning($"[12G.5-Diag] Classic diseases/ward check failed: verified={diseasesVerified}/{CombatDomainKeys.ALL_CLASSIC_DISEASE_KEYS.Length}, dPct={diseaseSavePct}, pPct={paralyzeSavePct}");

            CustomSkillTestHarness.Assert(
                diseaseOk,
                $"12G.5: Classic diseases & ward saving-throw immunity failed ({diseasesVerified}/{CombatDomainKeys.ALL_CLASSIC_DISEASE_KEYS.Length}, dPct={diseaseSavePct}, pPct={paralyzeSavePct})",
                ref passed, ref total, failures);
        }

        /// <summary>
        /// Casts an Illusion concealment effect onto the player and verifies that <paramref name="expectedFlag"/>
        /// is set on <see cref="PlayerEntity.MagicalConcealmentFlags"/>.
        /// </summary>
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

        /// <summary>
        /// Spawns a hostile enemy of <paramref name="mobileType"/>, casts <paramref name="effectKey"/>,
        /// and verifies that <see cref="EnemyMotor.IsHostile"/> transitions to <c>false</c>.
        /// </summary>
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