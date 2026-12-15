using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 13G: Live Mysticism and Thaumaturgy verification covering <c>Silence</c>,
    /// <c>ComprehendLanguages</c>, <c>SoulTrap</c>, <c>WaterWalking</c>, <c>SpellReflection</c>,
    /// <c>SpellResistance</c>, <c>Charm</c>, and all 4 <c>Pacify-*</c> creature-group spells.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 13G.1   | Mysticism: Silence, ComprehendLanguages &amp; SoulTrap     | Player flags/incumbents set; enemy SoulTrapActive
    /// 13G.2   | Thaumaturgy: WaterWalk, Reflect, Resist, Charm &amp; Pacify| Flags/incumbents attach; all 5 enemy types pacify
    /// </code>
    /// </remarks>
    internal static class Suite13_MagicMysticismAndThaumaturgyTests
    {
        /// <summary>
        /// Executes all Section 13G live Mysticism and Thaumaturgy checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite13][13G] Running Mysticism & Thaumaturgy live tests...");

            LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            EntityEffectManager playerEffMgr = player.EntityBehaviour.GetComponent<EntityEffectManager>();

            try
            {
                VerifyMysticismEffects(player, playerEffMgr, ref passed, ref total, failures);
                VerifyThaumaturgyEffects(player, playerEffMgr, ref passed, ref total, failures);
            }
            finally
            {
                player.IsSilenced = false;
                player.IsWaterWalking = false;
                playerEffMgr?.ClearSpellBundles();
            }
        }

        private static void VerifyMysticismEffects(PlayerEntity player, EntityEffectManager playerEffMgr, ref int passed, ref int total, List<string> failures)
        {
            LiveCombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.HIT_EFFECT_SILENCE, 10, durationRounds: 2);
            playerEffMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS, SendMessageOptions.DontRequireReceiver);
            playerEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
            bool silenceOk = player.IsSilenced;
            playerEffMgr.ClearSpellBundles();
            player.IsSilenced = false;

            LiveCombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_COMPREHEND_LANGUAGES, 10, durationRounds: 2);
            bool comprehendOk = playerEffMgr.FindIncumbentEffect<ComprehendLanguages>() != null;
            playerEffMgr.ClearSpellBundles();

            GameObject soulTargetGo = LiveCombatTestFixtures.CreateLiveEnemy(
                "CSF_S13_SoulTarget", MobileTypes.SkeletalWarrior, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 200, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour soulTargetBeh, out EnemyEntity soulTarget);
            bool soulTrapOk = false;
            try
            {
                EntityEffectManager soulEffMgr = soulTargetGo.GetComponent<EntityEffectManager>();
                LiveCombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, soulTargetBeh, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_SOUL_TRAP, 10, durationRounds: 2);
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
                Debug.LogWarning($"[13G.1-Diag] Mysticism failed: silence={silenceOk}, comprehend={comprehendOk}, soulTrap={soulTrapOk}");

            CustomSkillTestHarness.Assert(
                mysticismOk,
                $"13G.1: Mysticism effects failed (silence={silenceOk}, comprehend={comprehendOk}, soulTrap={soulTrapOk})",
                ref passed, ref total, failures);
        }

        private static void VerifyThaumaturgyEffects(PlayerEntity player, EntityEffectManager playerEffMgr, ref int passed, ref int total, List<string> failures)
        {
            LiveCombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_WATER_WALKING, 10, durationRounds: 2);
            playerEffMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS, SendMessageOptions.DontRequireReceiver);
            playerEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
            bool waterWalkOk = player.IsWaterWalking;
            playerEffMgr.ClearSpellBundles();
            player.IsWaterWalking = false;

            LiveCombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_SPELL_REFLECTION, 10, durationRounds: 2);
            LiveCombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_SPELL_RESISTANCE, 10, durationRounds: 2);
            bool reflectAndResistOk = playerEffMgr.FindIncumbentEffect<SpellReflection>() != null &&
                                      playerEffMgr.FindIncumbentEffect<SpellResistance>() != null;
            playerEffMgr.ClearSpellBundles();

            var failedPacifyKeys = new List<string>();
            if (!VerifyPacifyOrCharm(player.EntityBehaviour, MobileTypes.Knight, EntityTypes.EnemyClass, CombatDomainKeys.SPELL_EFFECT_CHARM))
                failedPacifyKeys.Add(CombatDomainKeys.SPELL_EFFECT_CHARM);
            if (!VerifyPacifyOrCharm(player.EntityBehaviour, MobileTypes.Rat, EntityTypes.EnemyMonster, CombatDomainKeys.SPELL_EFFECT_PACIFY_ANIMAL))
                failedPacifyKeys.Add(CombatDomainKeys.SPELL_EFFECT_PACIFY_ANIMAL);
            if (!VerifyPacifyOrCharm(player.EntityBehaviour, MobileTypes.SkeletalWarrior, EntityTypes.EnemyMonster, CombatDomainKeys.SPELL_EFFECT_PACIFY_UNDEAD))
                failedPacifyKeys.Add(CombatDomainKeys.SPELL_EFFECT_PACIFY_UNDEAD);
            if (!VerifyPacifyOrCharm(player.EntityBehaviour, MobileTypes.OrcWarlord, EntityTypes.EnemyMonster, CombatDomainKeys.SPELL_EFFECT_PACIFY_HUMANOID))
                failedPacifyKeys.Add(CombatDomainKeys.SPELL_EFFECT_PACIFY_HUMANOID);
            if (!VerifyPacifyOrCharm(player.EntityBehaviour, MobileTypes.Daedroth, EntityTypes.EnemyMonster, CombatDomainKeys.SPELL_EFFECT_PACIFY_DAEDRA))
                failedPacifyKeys.Add(CombatDomainKeys.SPELL_EFFECT_PACIFY_DAEDRA);

            bool charmPacifyOk = failedPacifyKeys.Count == 0;
            bool thaumaturgyOk = waterWalkOk && reflectAndResistOk && charmPacifyOk;
            if (!thaumaturgyOk)
                Debug.LogWarning($"[13G.2-Diag] Thaumaturgy failed: waterWalk={waterWalkOk}, reflectAndResist={reflectAndResistOk}, failedPacify=[{string.Join(", ", failedPacifyKeys)}]");

            CustomSkillTestHarness.Assert(
                thaumaturgyOk,
                $"13G.2: Thaumaturgy effects failed (waterWalk={waterWalkOk}, reflectAndResist={reflectAndResistOk}, failedPacify=[{string.Join(", ", failedPacifyKeys)}])",
                ref passed, ref total, failures);
        }

        private static bool VerifyPacifyOrCharm(DaggerfallEntityBehaviour caster, MobileTypes mobileType, EntityTypes entityType, string effectKey)
        {
            GameObject go = LiveCombatTestFixtures.CreateLiveEnemy(
                $"CSF_S13_Pacify_{effectKey}", mobileType, entityType, WeaponMaterialTypes.Iron, 200, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour targetBeh, out EnemyEntity _);
            try
            {
                EnemyMotor motor = go.GetComponent<EnemyMotor>() ?? go.AddComponent<EnemyMotor>();
                motor.IsHostile = true;
                LiveCombatTestFixtures.CastLiveSpellByTargetType(caster, targetBeh, TargetTypes.ByTouch, ElementTypes.Magic, effectKey, 10);
                if (motor.IsHostile)
                    Debug.LogWarning($"[13G-PacifyDiag] {effectKey} on {mobileType} left motor.IsHostile=True");
                return !motor.IsHostile;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
