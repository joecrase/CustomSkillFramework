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

            // Register 2 rank-eligible skills (75 & 42) and 1 non-rank skill (95)
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillA,
                DisplayName = "CSF SelfTest RankHigh",
                GoverningStat = DFCareer.Stats.Intelligence,
                StartingValueMisc = 75
            });
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestConstants.TEST_EXTRA_GUILD_SKILL,
                DisplayName = "CSF SelfTest RankLow",
                GoverningStat = DFCareer.Stats.Willpower,
                StartingValueMisc = 42
            });
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillB,
                DisplayName = "CSF SelfTest NonRank",
                GoverningStat = DFCareer.Stats.Intelligence,
                StartingValueMisc = 95
            });

            CustomGuildRegistry.RegisterGuildSkill(new GuildCustomSkillBinding
            {
                SkillId = CustomSkillTestHarness.TestSkillA,
                GuildGroup = FactionFile.GuildGroups.MagesGuild,
                CountsForRank = true
            });
            CustomGuildRegistry.RegisterGuildSkill(new GuildCustomSkillBinding
            {
                SkillId = CustomSkillTestConstants.TEST_EXTRA_GUILD_SKILL,
                GuildGroup = FactionFile.GuildGroups.MagesGuild,
                CountsForRank = true
            });
            CustomGuildRegistry.RegisterGuildSkill(new GuildCustomSkillBinding
            {
                SkillId = CustomSkillTestHarness.TestSkillB,
                GuildGroup = FactionFile.GuildGroups.MagesGuild,
                CountsForRank = false
            });

            RunPromotionOverrideChecks(player, magesGuild, ref passed, ref total, failures);
        }
        /// <summary>
        /// Executes checks 6D.1 through 6D.4 against a snapshot of vanilla Mages Guild skill slots.
        /// </summary>
        private static void RunPromotionOverrideChecks(PlayerEntity player, IGuild magesGuild, ref int passed, ref int total, List<string> failures)
        {
            var origVanillaSkills = new Dictionary<DFCareer.Skills, short>();
            DFCareer.Skills strongVanillaSkill = DFCareer.Skills.None;
            for (int i = 0; i < magesGuild.GuildSkills.Count; i++)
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

            try
            {
                var popup = (DaggerfallGuildServicePopupWindow)FormatterServices.GetUninitializedObject(typeof(DaggerfallGuildServicePopupWindow));
                FieldInfo guildField = typeof(DaggerfallGuildServicePopupWindow).GetField("guild", BindingFlags.Instance | BindingFlags.NonPublic);
                guildField?.SetValue(popup, magesGuild);
                MethodInfo applyMethod = typeof(CustomGuildProgressionHook).GetMethod("ApplyCustomGuildSkillOverrides", BindingFlags.Static | BindingFlags.NonPublic);
                MethodInfo restoreMethod = typeof(CustomGuildProgressionHook).GetMethod("RestoreTemporarySkillOverrides", BindingFlags.Static | BindingFlags.NonPublic);

                try
                {
                    // 6D.1: Multi-slot guild skill elevation (75 & 42 elevated; non-rank 95 ignored; strong 85 preserved)
                    applyMethod?.Invoke(null, new object[] { popup });
                    int countAt75 = 0;
                    int countAt42 = 0;
                    int countAt95 = 0;
                    foreach (DFCareer.Skills gs in origVanillaSkills.Keys)
                    {
                        short v = player.Skills.GetPermanentSkillValue(gs);
                        if (v == 75) countAt75++;
                        else if (v == 42) countAt42++;
                        else if (v == 95) countAt95++;
                    }
                    short strongValAfter = player.Skills.GetPermanentSkillValue(strongVanillaSkill);
                    bool slotElevationOk = countAt75 == 1 && countAt42 == 1 && countAt95 == 0 && strongValAfter == 85;
                    if (!slotElevationOk)
                        Debug.LogWarning($"[6D.1-Diag] Multi-slot guild progression mismatch: 75={countAt75}, 42={countAt42}, 95={countAt95}, strong={strongValAfter}/85.");
                    CustomSkillTestHarness.Assert(slotElevationOk,
                        $"6D.1: Multi-slot guild progression expected 1 slot=75, 1 slot=42, 0 slots=95, strong=85 (got 75:{countAt75}, 42:{countAt42}, 95:{countAt95}, strong:{strongValAfter})",
                        ref passed, ref total, failures);

                    // 6D.2: Elevated custom rank skills satisfy Mages Guild IsEligibleToJoin
                    int origRep = player.FactionData.GetReputation(magesGuild.GetFactionId());
                    if (origRep >= 0)
                    {
                        bool eligible = magesGuild.IsEligibleToJoin(player);
                        if (!eligible)
                            Debug.LogWarning("[6D.2-Diag] Mages Guild IsEligibleToJoin returned false with elevated custom skills (75 & 42).");
                        CustomSkillTestHarness.Assert(eligible,
                            "6D.2: Elevated custom rank skills (75 & 42) should satisfy Mages Guild IsEligibleToJoin", ref passed, ref total, failures);
                    }
                }
                finally
                {
                    restoreMethod?.Invoke(null, null);
                }

                // 6D.3: RestoreTemporarySkillOverrides restores all elevated vanilla guild skills
                bool allRestored = true;
                foreach (DFCareer.Skills gs in origVanillaSkills.Keys)
                {
                    short expectedPrePopup = (gs == strongVanillaSkill) ? (short)85 : (short)10;
                    if (player.Skills.GetPermanentSkillValue(gs) != expectedPrePopup)
                    {
                        allRestored = false;
                        break;
                    }
                }
                if (!allRestored)
                    Debug.LogWarning("[6D.3-Diag] RestoreTemporarySkillOverrides left one or more vanilla guild skills altered.");
                CustomSkillTestHarness.Assert(allRestored,
                    "6D.3: RestoreTemporarySkillOverrides failed to restore all elevated vanilla guild skills", ref passed, ref total, failures);

                // 6D.4: NonMemberGuild.GuildSkills NotImplementedException safety
                IGuild liveMaybeNonMember = GameManager.Instance?.GuildManager?.GetGuild(FactionFile.GuildGroups.MagesGuild);
                if (liveMaybeNonMember != null)
                {
                    guildField?.SetValue(popup, liveMaybeNonMember);
                    bool nonMemberSafe = true;
                    try
                    {
                        applyMethod?.Invoke(null, new object[] { popup });
                    }
                    catch
                    {
                        nonMemberSafe = false;
                    }
                    finally
                    {
                        restoreMethod?.Invoke(null, null);
                    }
                    if (!nonMemberSafe)
                        Debug.LogWarning("[6D.4-Diag] ApplyCustomGuildSkillOverrides threw on NonMemberGuild.");
                    CustomSkillTestHarness.Assert(nonMemberSafe,
                        "6D.4: ApplyCustomGuildSkillOverrides should not throw NotImplementedException when guild is NonMemberGuild",
                        ref passed, ref total, failures);
                }
            }
            finally
            {
                foreach (var kvp in origVanillaSkills)
                    player.Skills.SetPermanentSkillValue(kvp.Key, kvp.Value);
                Suite06_GuildRegistryAndPromotionTests.CleanupAllSuite06Artifacts();
            }
        }
    }
}
