using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallConnect.Arena2;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests guild rank promotion integration in Section 6D: verifying that custom guild skills
    /// with <c>CountsForRank = true</c> temporarily elevate lower vanilla guild skill slots during
    /// promotion checks without overwriting stronger vanilla skills, satisfy guild join eligibility,
    /// restore vanilla skills cleanly afterward, and handle <c>NonMemberGuild</c> safely.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Section 6D):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 6D.1    | Opening guild popup with 2 rank skills     | Elevates 75 &amp; 42 into weak slots; ignores 95     |
    /// |         | (75 &amp; 42) + 1 non-rank skill (95)          | non-rank skill and keeps stronger 85 vanilla slot|
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 6D.2    | Checking Mages Guild join eligibility      | IsEligibleToJoin returns true with elevated skills|
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 6D.3    | Closing guild popup (Restore overrides)    | Restores all vanilla guild skills back to 85 &amp; 10|
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 6D.4    | Running promotion hook on NonMemberGuild   | Exits cleanly without throwing NotImplementedEx  |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite06_GuildProgressionPromotionTests
    {
        private struct GuildPromotionContext
        {
            public PlayerEntity Player;
            public IGuild Guild;
            public DaggerfallGuildServicePopupWindow Popup;
            public FieldInfo GuildField;
            public MethodInfo ApplyMethod;
            public MethodInfo RestoreMethod;
            public Dictionary<DFCareer.Skills, short> OrigVanillaSkills;
            public DFCareer.Skills StrongVanillaSkill;
        }

        /// <summary>
        /// Runs Section 6D checks sequentially while snapshotting and restoring vanilla Mages Guild skills.
        /// </summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite06][6D] Testing multi-slot guild progression, promotion eligibility, and NonMemberGuild safety...");
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            IGuild magesGuild = new MagesGuild();
            if (player == null || magesGuild.GuildSkills == null || magesGuild.GuildSkills.Count < 2)
                return;

            // Register 2 rank-eligible skills (75 & 42) and 1 non-rank skill (95) via declarative table
            GuildRankSkillCase[] rankCases = Suite06_GuildTables.BuildGuildRankSkillCases();
            for (int i = 0; i != rankCases.Length; i++)
            {
                GuildRankSkillCase rc = rankCases[i];
                CustomSkillRegistry.Register(new CustomSkillDefinition
                {
                    SkillId = rc.SkillId,
                    DisplayName = rc.DisplayName,
                    GoverningStat = rc.GoverningStat,
                    StartingValueMisc = rc.StartingValue
                });
                CustomGuildRegistry.RegisterGuildSkill(new GuildCustomSkillBinding
                {
                    SkillId = rc.SkillId,
                    GuildGroup = FactionFile.GuildGroups.MagesGuild,
                    CountsForRank = rc.CountsForRank
                });
            }

            RunPromotionOverrideChecks(player, magesGuild, ref passed, ref total, failures);
        }

        /// <summary>
        /// Executes checks 6D.1 through 6D.4 against a snapshot of vanilla Mages Guild skill slots.
        /// </summary>
        private static void RunPromotionOverrideChecks(PlayerEntity player, IGuild magesGuild, ref int passed, ref int total, List<string> failures)
        {
            var origVanillaSkills = new Dictionary<DFCareer.Skills, short>();
            DFCareer.Skills strongVanillaSkill = StageGuildSkillSlots(player, magesGuild, origVanillaSkills);

            try
            {
                var popup = (DaggerfallGuildServicePopupWindow)FormatterServices.GetUninitializedObject(typeof(DaggerfallGuildServicePopupWindow));
                FieldInfo guildField = typeof(DaggerfallGuildServicePopupWindow).GetField("guild", BindingFlags.Instance | BindingFlags.NonPublic);
                guildField?.SetValue(popup, magesGuild);
                var ctx = new GuildPromotionContext
                {
                    Player = player,
                    Guild = magesGuild,
                    Popup = popup,
                    GuildField = guildField,
                    ApplyMethod = typeof(CustomGuildProgressionHook).GetMethod("ApplyCustomGuildSkillOverrides", BindingFlags.Static | BindingFlags.NonPublic),
                    RestoreMethod = typeof(CustomGuildProgressionHook).GetMethod("RestoreTemporarySkillOverrides", BindingFlags.Static | BindingFlags.NonPublic),
                    OrigVanillaSkills = origVanillaSkills,
                    StrongVanillaSkill = strongVanillaSkill
                };

                VerifySlotElevationAndEligibility(ctx, ref passed, ref total, failures);
                VerifySlotRestorationAndNonMemberSafety(ctx, ref passed, ref total, failures);
            }
            finally
            {
                foreach (var kvp in origVanillaSkills)
                    player.Skills.SetPermanentSkillValue(kvp.Key, kvp.Value);
                Suite06_GuildRegistryAndPromotionTests.CleanupAllSuite06Artifacts();
            }
        }

        private static DFCareer.Skills StageGuildSkillSlots(PlayerEntity player, IGuild magesGuild, Dictionary<DFCareer.Skills, short> origVanillaSkills)
        {
            DFCareer.Skills strongVanillaSkill = DFCareer.Skills.None;
            for (int i = 0; i != magesGuild.GuildSkills.Count; i++)
            {
                DFCareer.Skills gs = magesGuild.GuildSkills[i];
                if (gs == DFCareer.Skills.None || gs == DFCareer.Skills.Count)
                    continue;
                origVanillaSkills[gs] = player.Skills.GetPermanentSkillValue(gs);
                if (strongVanillaSkill == DFCareer.Skills.None)
                {
                    strongVanillaSkill = gs;
                    player.Skills.SetPermanentSkillValue(gs, 85);
                }
                else
                {
                    player.Skills.SetPermanentSkillValue(gs, 10);
                }
            }
            return strongVanillaSkill;
        }

        private static void VerifySlotElevationAndEligibility(
            GuildPromotionContext ctx,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            try
            {
                ctx.ApplyMethod?.Invoke(null, new object[] { ctx.Popup });
                int countAt75 = 0;
                int countAt42 = 0;
                int countAt95 = 0;
                foreach (DFCareer.Skills gs in ctx.OrigVanillaSkills.Keys)
                {
                    short v = ctx.Player.Skills.GetPermanentSkillValue(gs);
                    if (v == 75) countAt75++;
                    else if (v == 42) countAt42++;
                    else if (v == 95) countAt95++;
                }
                short strongValAfter = ctx.Player.Skills.GetPermanentSkillValue(ctx.StrongVanillaSkill);
                bool slotElevationOk = countAt75 == 1 && countAt42 == 1 && countAt95 == 0 && strongValAfter == 85;
                if (!slotElevationOk)
                    Debug.LogWarning($"[6D.1-Diag] Multi-slot guild progression mismatch: 75={countAt75}, 42={countAt42}, 95={countAt95}, strong={strongValAfter}/85.");
                CustomSkillTestHarness.Assert(slotElevationOk,
                    $"6D.1: Multi-slot guild progression expected 1 slot=75, 1 slot=42, 0 slots=95, strong=85 (got 75:{countAt75}, 42:{countAt42}, 95:{countAt95}, strong:{strongValAfter})",
                    ref passed, ref total, failures);

                int origRep = ctx.Player.FactionData.GetReputation(ctx.Guild.GetFactionId());
                if (origRep >= 0)
                {
                    bool eligible = ctx.Guild.IsEligibleToJoin(ctx.Player);
                    if (!eligible)
                        Debug.LogWarning("[6D.2-Diag] Mages Guild IsEligibleToJoin returned false with elevated custom skills (75 & 42).");
                    CustomSkillTestHarness.Assert(eligible,
                        "6D.2: Elevated custom rank skills (75 & 42) should satisfy Mages Guild IsEligibleToJoin", ref passed, ref total, failures);
                }
            }
            finally
            {
                ctx.RestoreMethod?.Invoke(null, null);
            }
        }

        private static void VerifySlotRestorationAndNonMemberSafety(
            GuildPromotionContext ctx,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            bool allRestored = true;
            foreach (DFCareer.Skills gs in ctx.OrigVanillaSkills.Keys)
            {
                short expectedPrePopup = gs == ctx.StrongVanillaSkill ? (short)85 : (short)10;
                if (ctx.Player.Skills.GetPermanentSkillValue(gs) != expectedPrePopup)
                {
                    allRestored = false;
                    break;
                }
            }
            if (!allRestored)
                Debug.LogWarning("[6D.3-Diag] RestoreTemporarySkillOverrides left one or more vanilla guild skills altered.");
            CustomSkillTestHarness.Assert(allRestored,
                "6D.3: RestoreTemporarySkillOverrides failed to restore all elevated vanilla guild skills", ref passed, ref total, failures);

            IGuild liveMaybeNonMember = GameManager.Instance?.GuildManager?.GetGuild(FactionFile.GuildGroups.MagesGuild);
            if (liveMaybeNonMember == null)
                return;

            ctx.GuildField?.SetValue(ctx.Popup, liveMaybeNonMember);
            bool nonMemberSafe = true;
            try
            {
                ctx.ApplyMethod?.Invoke(null, new object[] { ctx.Popup });
            }
            catch (System.Exception)
            {
                // Intentionally caught: verifies NonMemberGuild.GuildSkills NotImplementedException is handled safely
                nonMemberSafe = false;
            }
            finally
            {
                ctx.RestoreMethod?.Invoke(null, null);
            }
            if (!nonMemberSafe)
                Debug.LogWarning("[6D.4-Diag] ApplyCustomGuildSkillOverrides threw on NonMemberGuild.");
            CustomSkillTestHarness.Assert(nonMemberSafe,
                "6D.4: ApplyCustomGuildSkillOverrides should not throw NotImplementedException when guild is NonMemberGuild",
                ref passed, ref total, failures);
        }
    }
}
