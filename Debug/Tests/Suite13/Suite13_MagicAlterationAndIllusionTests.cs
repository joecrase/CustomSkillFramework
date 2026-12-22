using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 13F: Live Alteration and Illusion magic verification covering movement/utility
    /// incumbents (<c>Paralyze</c>, <c>Shield</c>, <c>Slowfall</c>, <c>WaterBreathing</c>,
    /// <c>Climbing</c>, <c>Jumping</c>, all 5 <c>ElementalResistance</c> variants) and all 6
    /// Illusion <see cref="MagicalConcealmentFlags"/> modes.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 13F.1   | Alteration: Paralyze, Shield, Slowfall, Swim, Jump, Res| All flags &amp; 5 ElementalResistance incumbents attach
    /// 13F.2   | Illusion: Chameleon, Invisibility &amp; Shadow (Norm/True) | All 6 MagicalConcealmentFlags activate cleanly
    /// </code>
    /// </remarks>
    internal static class Suite13_MagicAlterationAndIllusionTests
    {
        /// <summary>
        /// Executes all Section 13F live Alteration and Illusion checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite13][13F] Running Alteration & Illusion live tests...");

            LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            EntityEffectManager playerEffMgr = player.EntityBehaviour.GetComponent<EntityEffectManager>();

            try
            {
                VerifyAlterationEffects(player, playerEffMgr, ref passed, ref total, failures);
                VerifyIllusionEffects(player, playerEffMgr, ref passed, ref total, failures);
            }
            finally
            {
                player.IsParalyzed = false;
                player.IsSlowFalling = false;
                player.IsWaterBreathing = false;
                player.MagicalConcealmentFlags = MagicalConcealmentFlags.None;
                playerEffMgr?.ClearSpellBundles();
            }
        }

        private static void VerifyAlterationEffects(PlayerEntity player, EntityEffectManager playerEffMgr, ref int passed, ref int total, List<string> failures)
        {
            LiveCombatTestFixtures.CastTouchSpell(player.EntityBehaviour, player.EntityBehaviour, ElementTypes.Magic, CombatDomainKeys.HIT_EFFECT_PARALYZE, 10, durationRounds: 2);
            playerEffMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS, SendMessageOptions.DontRequireReceiver);
            playerEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
            bool paralyzeOk = player.IsParalyzed;
            playerEffMgr.ClearSpellBundles();
            player.IsParalyzed = false;

            LiveCombatTestFixtures.CastTouchSpell(player.EntityBehaviour, player.EntityBehaviour, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_SHIELD, 30, durationRounds: 2);
            bool shieldOk = playerEffMgr.FindIncumbentEffect<Shield>() != null;
            playerEffMgr.ClearSpellBundles();

            LiveCombatTestFixtures.CastTouchSpell(player.EntityBehaviour, player.EntityBehaviour, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_SLOWFALL, 10, durationRounds: 2);
            playerEffMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS, SendMessageOptions.DontRequireReceiver);
            playerEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
            bool slowfallOk = player.IsSlowFalling;
            playerEffMgr.ClearSpellBundles();
            player.IsSlowFalling = false;

            LiveCombatTestFixtures.CastTouchSpell(player.EntityBehaviour, player.EntityBehaviour, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_WATER_BREATHING, 10, durationRounds: 2);
            playerEffMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS, SendMessageOptions.DontRequireReceiver);
            playerEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
            bool waterBreathOk = player.IsWaterBreathing;
            playerEffMgr.ClearSpellBundles();
            player.IsWaterBreathing = false;

            LiveCombatTestFixtures.CastTouchSpell(player.EntityBehaviour, player.EntityBehaviour, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_CLIMBING, 10, durationRounds: 2);
            LiveCombatTestFixtures.CastTouchSpell(player.EntityBehaviour, player.EntityBehaviour, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_JUMPING, 10, durationRounds: 2);
            playerEffMgr.SendMessage(DfuReflectionKeys.MSG_DO_CONSTANT_EFFECTS, SendMessageOptions.DontRequireReceiver);
            playerEffMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
            bool climbJumpOk = playerEffMgr.FindIncumbentEffect<Climbing>() != null &&
                               (playerEffMgr.FindIncumbentEffect<Jumping>() != null || player.IsEnhancedJumping);
            playerEffMgr.ClearSpellBundles();
            player.IsEnhancedJumping = false;

            int elemResVerified = 0;
            var failedElemRes = new List<string>();
            for (int i = 0; i != CombatDomainKeys.ALL_ELEMENTAL_RESIST_KEYS.Length; i++)
            {
                string key = CombatDomainKeys.ALL_ELEMENTAL_RESIST_KEYS[i];
                LiveCombatTestFixtures.CastTouchSpell(player.EntityBehaviour, player.EntityBehaviour, ElementTypes.Magic, key, 20, durationRounds: 2);
                if (playerEffMgr.FindIncumbentEffect<ElementalResistance>() != null)
                    elemResVerified++;
                else
                    failedElemRes.Add(key);
                playerEffMgr.ClearSpellBundles();
            }

            bool alterationOk = paralyzeOk && shieldOk && slowfallOk && waterBreathOk && climbJumpOk && elemResVerified == 5;
            if (!alterationOk)
                Debug.LogWarning($"[13F.1-Diag] Alteration failed: para={paralyzeOk}, shield={shieldOk}, slowfall={slowfallOk}, waterBreath={waterBreathOk}, climbJump={climbJumpOk}, elemRes={elemResVerified}/5 [{string.Join(", ", failedElemRes)}]");

            CustomSkillTestHarness.Assert(
                alterationOk,
                $"13F.1: Alteration effects failed (para={paralyzeOk}, shield={shieldOk}, slowfall={slowfallOk}, waterBreath={waterBreathOk}, climbJump={climbJumpOk}, elemRes={elemResVerified}/5 [{string.Join(", ", failedElemRes)}])",
                ref passed, ref total, failures);
        }

        private static void VerifyIllusionEffects(PlayerEntity player, EntityEffectManager playerEffMgr, ref int passed, ref int total, List<string> failures)
        {
            var failedConcealments = new List<string>();
            if (!VerifyConcealmentFlag(player, playerEffMgr, CombatDomainKeys.SPELL_EFFECT_CHAMELEON_NORMAL, MagicalConcealmentFlags.BlendingNormal))
                failedConcealments.Add(CombatDomainKeys.SPELL_EFFECT_CHAMELEON_NORMAL);
            if (!VerifyConcealmentFlag(player, playerEffMgr, CombatDomainKeys.SPELL_EFFECT_CHAMELEON_TRUE, MagicalConcealmentFlags.BlendingTrue))
                failedConcealments.Add(CombatDomainKeys.SPELL_EFFECT_CHAMELEON_TRUE);
            if (!VerifyConcealmentFlag(player, playerEffMgr, CombatDomainKeys.SPELL_EFFECT_INVISIBILITY_NORMAL, MagicalConcealmentFlags.InvisibleNormal))
                failedConcealments.Add(CombatDomainKeys.SPELL_EFFECT_INVISIBILITY_NORMAL);
            if (!VerifyConcealmentFlag(player, playerEffMgr, CombatDomainKeys.SPELL_EFFECT_INVISIBILITY_TRUE, MagicalConcealmentFlags.InvisibleTrue))
                failedConcealments.Add(CombatDomainKeys.SPELL_EFFECT_INVISIBILITY_TRUE);
            if (!VerifyConcealmentFlag(player, playerEffMgr, CombatDomainKeys.SPELL_EFFECT_SHADOW_NORMAL, MagicalConcealmentFlags.ShadeNormal))
                failedConcealments.Add(CombatDomainKeys.SPELL_EFFECT_SHADOW_NORMAL);
            if (!VerifyConcealmentFlag(player, playerEffMgr, CombatDomainKeys.SPELL_EFFECT_SHADOW_TRUE, MagicalConcealmentFlags.ShadeTrue))
                failedConcealments.Add(CombatDomainKeys.SPELL_EFFECT_SHADOW_TRUE);

            bool illusionOk = failedConcealments.Count == 0;
            if (!illusionOk)
                Debug.LogWarning($"[13F.2-Diag] Illusion concealment flags failed: [{string.Join(", ", failedConcealments)}]");

            CustomSkillTestHarness.Assert(
                illusionOk,
                $"13F.2: Illusion concealment flags failed: [{string.Join(", ", failedConcealments)}]",
                ref passed, ref total, failures);
        }

        private static bool VerifyConcealmentFlag(PlayerEntity player, EntityEffectManager effMgr, string effectKey, MagicalConcealmentFlags expectedFlag)
        {
            player.MagicalConcealmentFlags = MagicalConcealmentFlags.None;
            LiveCombatTestFixtures.CastTouchSpell(player.EntityBehaviour, player.EntityBehaviour, ElementTypes.Magic, effectKey, 10, durationRounds: 2);
            effMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
            bool hasFlag = (player.MagicalConcealmentFlags & expectedFlag) == expectedFlag;
            effMgr.ClearSpellBundles();
            player.MagicalConcealmentFlags = MagicalConcealmentFlags.None;
            return hasFlag;
        }
    }
}
