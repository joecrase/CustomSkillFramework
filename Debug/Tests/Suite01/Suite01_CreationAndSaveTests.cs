using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests character creation skill setup and save-file persistence (Sections 1D-1E), including
    /// applying starting skill tiers and biography bonuses, clamping extreme bonus values,
    /// resetting state on a new game, and saving/loading custom skill progress in JSON save files.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Sections 1D-1E):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 1D.1    | Staging a Primary skill &amp; +4 bonus         | Pending skills list includes Primary tier        |
    /// | 1D.2    | Finalizing character creation tiers        | Primary base (33) + creation bonus (4) = 37      |
    /// | 1D.3    | Applying extreme bonuses (+500 and -500)   | Skill level clamps safely between 1 and 100      |
    /// | 1D.4    | Applying a creation bonus to unknown skill | Mod message fails safely without errors          |
    /// | 1D.5    | Carrying over a +6 biography skill bonus   | Primary base (32) + biography delta (+6) = 38    |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 1E.1    | Loading a save with null mod data          | Resets skills to Misc (7), clears slots &amp; items  |
    /// | 1E.2    | Starting a brand-new game                  | Resets custom skills back to default Misc (7)    |
    /// | 1E.3    | Saving &amp; loading skill tier, level, uses   | Restores Primary tier, level 37, and 12 uses     |
    /// | 1E.4    | Saving &amp; loading character creation slots  | Restores placeholder vanilla skill (Etiquette)   |
    /// | 1E.5    | Saving &amp; loading enchanted items           | Restores custom skill enchantment on test Amulet |
    /// | 1E.6    | Loading an older save with hidden skills   | Locks hidden skills and initializes event list   |
    /// | 1E.7    | Loading pre-1.3 save with None slots &amp; 100 | Backfills None slots, preserves all 35 skills &amp;  |
    /// |         | Medical + all 35 vanilla skills leveled    | custom tiers on character sheet &amp; level-up sum   |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite01_CreationAndSaveTests
    {
        /// <summary>
        /// Runs sections 1D and 1E sequentially using the pre-captured <paramref name="saveInterface"/>.
        /// </summary>
        /// <param name="saveInterface">The save data interface used for serialization and restoration checks.</param>
        /// <param name="testItemUid">Receives the created test amulet UID so <c>finally</c> can clean up its enchantments.</param>
        /// <param name="passed">Running count of passed assertions.</param>
        /// <param name="total">Running count of total assertions executed.</param>
        /// <param name="failures">Mutable list collecting failure messages.</param>
        internal static void Run(CustomSkillSaveData saveInterface, ref ulong testItemUid, ref int passed, ref int total, List<string> failures)
        {
            RunSection1D(ref passed, ref total, failures);
            RunSection1E(saveInterface, ref testItemUid, ref passed, ref total, failures);
        }

        /// <summary>
        /// Section 1D: Verifies pending creation tier queries, creation bonus application,
        /// upper/lower clamping (<c>[1..100]</c>), unregistered skill rejection, and biography delta math.
        /// </summary>
        /// <param name="passed">Running count of passed assertions.</param>
        /// <param name="total">Running count of total assertions executed.</param>
        /// <param name="failures">Mutable list collecting failure messages.</param>
        private static void RunSection1D(ref int passed, ref int total, List<string> failures)

        {
            CustomSkillFrameworkMod.LogTrace("[Suite01][1D] Testing Character Creation staging, bonus clamping (1..100), and biography delta...");

            // 1D.1: Stage pending Primary tier and apply +4 creation bonus via dictionary payload
            CharacterCreationStaging.SetPendingCreationSkill(CustomSkillTestHarness.TestSkillA, CustomSkillTier.Primary, DFCareer.Skills.None);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.APPLY_CREATION_SKILL_BONUS, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                { ModPayloadKeys.AMOUNT, (short)4 }
            }, out bool bonusDictOk);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_PENDING_CREATION_SKILLS, null, out Dictionary<string, int> pendingTiers);
            bool pendingOk = bonusDictOk && pendingTiers != null &&
                pendingTiers.TryGetValue(CustomSkillTestHarness.TestSkillA, out int tVal) && tVal == (int)CustomSkillTier.Primary;
            if (!pendingOk)
                Debug.LogWarning($"[1D.1-Diag] Pending creation staging mismatch: bonusDictOk={bonusDictOk}, pendingCount={pendingTiers?.Count ?? -1}");
            CustomSkillTestHarness.Assert(pendingOk,
                "1D.1: ApplyCreationSkillBonus (dict) / GetPendingCreationSkills failed", ref passed, ref total, failures);

            // 1D.2: Apply pending tiers and verify Primary (33) + CreationBonus (4) = 37
            CharacterCreationStaging.ApplyPendingCreationTiers();
            short lvlAfterCreation = CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA);
            if (lvlAfterCreation != 37)
                Debug.LogWarning($"[1D.2-Diag] Expected Primary(33) + CreationBonus(4) = 37, got {lvlAfterCreation}.");
            CustomSkillTestHarness.Assert(lvlAfterCreation == 37,
                $"1D.2: Expected Primary(33) + CreationBonus(4) = 37, got {lvlAfterCreation}", ref passed, ref total, failures);

            // 1D.3: Verify extreme creation bonuses clamp cleanly to [1..100] (table-driven)
            CreationBonusClampCase[] clampCases = Suite01_CreationTables.BonusClampCases;
            for (int i = 0; i != clampCases.Length; i++)
            {
                CreationBonusClampCase cc = clampCases[i];
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.APPLY_CREATION_SKILL_BONUS, new object[] { CustomSkillTestHarness.TestSkillA, cc.Delta }, out bool clampOk);
                short actualLvl = CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA);
                if (!clampOk || actualLvl != cc.ExpectedLevel)
                    Debug.LogWarning($"[1D.3-Diag] Creation bonus {cc.Label} mismatch: ok={clampOk}, lvl={actualLvl}/{cc.ExpectedLevel}");
                CustomSkillTestHarness.Assert(clampOk && actualLvl == cc.ExpectedLevel,
                    $"1D.3: Creation bonus {cc.Label} expected clamped to {cc.ExpectedLevel}, got {actualLvl}", ref passed, ref total, failures);
            }

            // 1D.4: Unregistered skill ID must be rejected
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.APPLY_CREATION_SKILL_BONUS, new object[] { CustomSkillTestConstants.NON_EXISTENT_SKILL, (short)5 }, out bool unregBonusOk);
            if (unregBonusOk)
                Debug.LogWarning("[1D.4-Diag] ApplyCreationSkillBonus for 'CSF.NonExistent' unexpectedly succeeded.");
            CustomSkillTestHarness.Assert(!unregBonusOk,
                "1D.4: ApplyCreationSkillBonus for unregistered skill should fail", ref passed, ref total, failures);

            // Restore TestSkillA to Level=37, Uses=12 for Section 1E save round-trip verification
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 37;
            CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 12;

            // 1D.5: Biography bonus delta preservation across placeholder vanilla skill
            CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillB].StartingValuePrimary = 32;
            CharacterCreationStaging.SetPendingCreationSkill(CustomSkillTestHarness.TestSkillB, CustomSkillTier.Primary, DFCareer.Skills.ShortBlade);
            var doc = new CharacterDocument { career = new DFCareer { PrimarySkill1 = DFCareer.Skills.ShortBlade } };
            doc.startingSkills.SetPermanentSkillValue(DFCareer.Skills.ShortBlade, 28);
            doc.workingSkills.SetPermanentSkillValue(DFCareer.Skills.ShortBlade, 34);
            int bioDelta = 32 - doc.startingSkills.GetPermanentSkillValue(DFCareer.Skills.ShortBlade);
            short finalWithBio = (short)Mathf.Clamp(doc.workingSkills.GetPermanentSkillValue(DFCareer.Skills.ShortBlade) + bioDelta, 1, 100);
            CharacterCreationStaging.SetPendingCreationFinalLevel(CustomSkillTestHarness.TestSkillB, finalWithBio);
            CharacterCreationStaging.ApplyPendingCreationTiers();
            short actualBioLvl = CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillB);
            CustomSkillTier actualBioTier = CustomSkillRegistry.GetSkillTier(CustomSkillTestHarness.TestSkillB);
            if (actualBioLvl != 38 || actualBioTier != CustomSkillTier.Primary)
                Debug.LogWarning($"[1D.5-Diag] Biography delta preservation failed: tier={actualBioTier}, level={actualBioLvl} (expected Primary level 38).");
            CustomSkillTestHarness.Assert(actualBioLvl == 38 && actualBioTier == CustomSkillTier.Primary,
            $"1D.5: Biography bonus preservation failed: expected Primary level 38, got {actualBioTier} level {actualBioLvl}",
            ref passed, ref total, failures);
        }
        /// <summary>
        /// Section 1E: Verifies <see cref="CustomSkillSaveData.RestoreSaveData"/> reset on <c>null</c>,
        /// <see cref="CustomSkillSaveData.NewSaveData"/> state reset, full JSON round-trip preservation
        /// of skill states, placeholder career skills, and item enchantments, plus legacy <c>StartHidden</c> save migration.
        /// </summary>
        /// <param name="saveInterface">The save data interface used for serialization and restoration checks.</param>
        /// <param name="testItemUid">Receives the created test amulet UID so <c>finally</c> can clean up its enchantments.</param>
        /// <param name="passed">Running count of passed assertions.</param>
        /// <param name="total">Running count of total assertions executed.</param>
        /// <param name="failures">Mutable list collecting failure messages.</param>
        private static void RunSection1E(CustomSkillSaveData saveInterface, ref ulong testItemUid, ref int passed, ref int total, List<string> failures)

        {
            CustomSkillFrameworkMod.LogTrace("[Suite01][1E] Testing Save JSON round-trip, RestoreSaveData(null) reset, and legacy unlock migration...");

            // Stage an enchanted test amulet and a placeholder career skill prior to snapshotting
            DaggerfallUnityItem amulet = ItemBuilder.CreateItem(ItemGroups.Jewellery, (int)Jewellery.Amulet);
            testItemUid = amulet.UID;
            CustomSkillEnchantmentRegistry.EnchantItem(amulet, CustomSkillTestHarness.TestSkillA, 9);
            CharacterCreationStaging.SetPlaceholderCareerSkills(new List<DFCareer.Skills> { DFCareer.Skills.Etiquette });

            object testSnapshotBlob = saveInterface.GetSaveData();
            string serializedJson = SaveLoadManager.Serialize(typeof(CustomSkillSaveDataBlob), testSnapshotBlob);

            // 1E.1–1E.2: RestoreSaveData(null) & NewSaveData() reset verification (table-driven)
            SaveResetTestCase[] resetCases = Suite01_CreationTables.SaveResetCases;
            for (int i = 0; i != resetCases.Length; i++)
            {
                SaveResetTestCase rc = resetCases[i];
                if (rc.UseNullRestore)
                    saveInterface.RestoreSaveData(null);
                else
                {
                    CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillA, CustomSkillTier.Major);
                    saveInterface.NewSaveData();
                }

                bool resetOk =
                    CustomSkillRegistry.GetSkillTier(CustomSkillTestHarness.TestSkillA) == CustomSkillTier.Miscellaneous &&
                    CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA) == 7 &&
                    (!rc.UseNullRestore || (!CharacterCreationStaging.IsPlaceholderSkill(DFCareer.Skills.Etiquette) && CustomSkillEnchantmentRegistry.GetEnchantmentsForItem(amulet).Count == 0));
                if (!resetOk)
                    Debug.LogWarning($"[{rc.TestId}-Diag] {rc.Label} reset incomplete: tier={CustomSkillRegistry.GetSkillTier(CustomSkillTestHarness.TestSkillA)}, lvl={CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA)}");
                CustomSkillTestHarness.Assert(resetOk,
                    $"{rc.TestId}: {rc.Label} did not reset state cleanly", ref passed, ref total, failures);
            }

            // Deserialize JSON blob and restore full save state
            object deserializedBlob = SaveLoadManager.Deserialize(typeof(CustomSkillSaveDataBlob), serializedJson);
            saveInterface.RestoreSaveData(deserializedBlob);

            // 1E.3–1E.5: Verify skill state, placeholder career skills, and item enchantments survived JSON round-trip (table-driven)
            SaveRoundTripVerificationCase[] roundTripCases = Suite01_CreationTables.RoundTripCases;
            for (int i = 0; i != roundTripCases.Length; i++)
            {
                SaveRoundTripVerificationCase rtc = roundTripCases[i];
                bool rtOk = rtc.Predicate(amulet);
                if (!rtOk)
                    Debug.LogWarning($"[{rtc.TestId}-Diag] {rtc.DiagnosticBuilder(amulet)}");
                CustomSkillTestHarness.Assert(rtOk, $"{rtc.TestId}: {rtc.Label}", ref passed, ref total, failures);
            }

            // 1E.6: Legacy save migration for StartHidden skill (UnlockStateInitialized == false)
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestHiddenSkill,
                DisplayName = "CSF SelfTest LegacyHidden",
                StartHidden = true
            });
            var legacyBlob = new CustomSkillSaveDataBlob
            {
                States = new List<CustomSkillState>
                {
                    new CustomSkillState
                    {
                        SkillId = CustomSkillTestHarness.TestHiddenSkill,
                        Level = 15,
                        IsUnlocked = true,
                        UnlockStateInitialized = false,
                        CompletedUnlockEvents = null
                    }
                }
            };
            saveInterface.RestoreSaveData(legacyBlob);
            CustomSkillState migratedState = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestHiddenSkill];
            bool migrationOk = !migratedState.IsUnlocked && migratedState.UnlockStateInitialized && migratedState.CompletedUnlockEvents != null;
            if (!migrationOk)
                Debug.LogWarning($"[1E.6-Diag] Legacy StartHidden migration failed: unlocked={migratedState.IsUnlocked}, init={migratedState.UnlockStateInitialized}, eventsNull={migratedState.CompletedUnlockEvents == null}");
            CustomSkillTestHarness.Assert(migrationOk,
                "1E.6: Legacy save migration failed to initialize IsUnlocked=false and CompletedUnlockEvents for StartHidden skill", ref passed, ref total, failures);

            RunLegacySaveMaxedSkillsRegressionCheck(saveInterface, ref passed, ref total, failures);
        }

        /// <summary>
        /// Section 1E.7: Verifies that loading a pre-1.3 save whose <see cref="DFCareer"/> has
        /// <see cref="DFCareer.Skills.None"/> slots and an empty <c>PlaceholderCareerSkills</c> list
        /// (with <c>Medical = 100</c> and all 35 vanilla skills leveled/tallied) backfills the empty
        /// career slots without zeroing any vanilla skill, keeps all 35 vanilla skills and custom
        /// skills visible in their proper character-sheet tiers, and leaves level-up sums unskewed.
        /// </summary>
        /// <param name="saveInterface">The save data interface under test.</param>
        /// <param name="passed">Running count of passed assertions.</param>
        /// <param name="total">Running count of total assertions executed.</param>
        /// <param name="failures">Mutable list collecting failure messages.</param>
        private static void RunLegacySaveMaxedSkillsRegressionCheck(
            CustomSkillSaveData saveInterface,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            var dummyPlayer = new DaggerfallWorkshop.Game.Entity.PlayerEntity(null)
            {
                Skills = new DaggerfallSkills(),
                SkillUses = new short[DaggerfallSkills.Count]
            };
            var career = new DFCareer
            {
                PrimarySkill1 = DFCareer.Skills.LongBlade,
                PrimarySkill2 = DFCareer.Skills.None,
                PrimarySkill3 = DFCareer.Skills.CriticalStrike,
                MajorSkill1 = DFCareer.Skills.Dodging,
                MajorSkill2 = DFCareer.Skills.None,
                MajorSkill3 = DFCareer.Skills.Running,
                MinorSkill1 = DFCareer.Skills.Archery,
                MinorSkill2 = DFCareer.Skills.None,
                MinorSkill3 = DFCareer.Skills.Stealth,
                MinorSkill4 = DFCareer.Skills.Swimming,
                MinorSkill5 = DFCareer.Skills.Climbing,
                MinorSkill6 = DFCareer.Skills.Mercantile
            };
            dummyPlayer.Career = career;

            var expectedValues = new short[DaggerfallSkills.Count];
            var expectedUses = new short[DaggerfallSkills.Count];
            for (int v = 0; v < DaggerfallSkills.Count; v++)
            {
                short val = v == (int)DFCareer.Skills.Medical ? (short)100 : (short)(55 + (v % 40));
                short uses = (short)(10 + v);
                dummyPlayer.Skills.SetPermanentSkillValue(v, val);
                dummyPlayer.SkillUses[v] = uses;
                expectedValues[v] = val;
                expectedUses[v] = uses;
            }

            // Simulate pre-1.3 save blob: custom skill in Minor, PlaceholderCareerSkills empty
            CustomSkillRegistry.ImportActiveStates(null);
            CharacterCreationStaging.SetPlaceholderCareerSkills(null);
            CharacterCreationStaging.SetLegacyBackfilledCareerSkills(null);
            PlaceholderSkillNeutralizer.NeutralizeAndRestorePlaceholderSkills(dummyPlayer);

            var failedItems = new List<string>();
            for (int slot = 0; slot < 12; slot++)
            {
                DFCareer.Skills slotSkill = CustomCreateCharCustomClassHook.GetCareerSlotSkill(career, slot);
                if (slotSkill == DFCareer.Skills.None)
                    failedItems.Add($"CareerSlot[{slot}]=None");
            }

            for (int v = 0; v < DaggerfallSkills.Count; v++)
            {
                DFCareer.Skills sk = (DFCareer.Skills)v;
                short actualVal = dummyPlayer.Skills.GetPermanentSkillValue(v);
                short actualUse = dummyPlayer.SkillUses[v];
                if (actualVal != expectedValues[v])
                    failedItems.Add($"{sk}:val={actualVal}/{expectedValues[v]}");
                if (actualUse != expectedUses[v])
                    failedItems.Add($"{sk}:uses={actualUse}/{expectedUses[v]}");
                if (CharacterCreationStaging.IsPlaceholderSkill(sk))
                    failedItems.Add($"{sk}:markedPlaceholder");
            }

            // Verify level-up skill sum excludes legacy-backfilled Miscellaneous slots
            int expectedLevelUpSum =
                expectedValues[(int)DFCareer.Skills.LongBlade] +
                expectedValues[(int)DFCareer.Skills.CriticalStrike] +
                expectedValues[(int)DFCareer.Skills.Dodging] +
                expectedValues[(int)DFCareer.Skills.Running] +
                expectedValues[(int)DFCareer.Skills.Archery];
            int actualLevelUpSum = SkillAdvancementFormulas.ComputeCombinedLevelUpSkillSum(dummyPlayer);
            if (actualLevelUpSum != expectedLevelUpSum)
                failedItems.Add($"LevelUpSum={actualLevelUpSum}/{expectedLevelUpSum}");

            // Verify save/load round-trip preserves LegacyBackfilledCareerSkills and all 35 skill values
            object roundTripBlob = saveInterface.GetSaveData();
            string json = SaveLoadManager.Serialize(typeof(CustomSkillSaveDataBlob), roundTripBlob);
            var restoredBlob = SaveLoadManager.Deserialize(typeof(CustomSkillSaveDataBlob), json) as CustomSkillSaveDataBlob;
            if (restoredBlob == null || restoredBlob.LegacyBackfilledCareerSkills == null || restoredBlob.LegacyBackfilledCareerSkills.Count != 3)
                failedItems.Add($"SerializedLegacyBackfills={restoredBlob?.LegacyBackfilledCareerSkills?.Count ?? -1}/3");

            if (failedItems.Count > 0)
                Debug.LogWarning($"[1E.7-Diag] Legacy maxed-save migration failures: [{string.Join(", ", failedItems)}]");

            CustomSkillTestHarness.Assert(failedItems.Count == 0,
                $"1E.7: Legacy save with empty career slots and maxed vanilla skills altered values or pools: [{string.Join(", ", failedItems)}]",
                ref passed, ref total, failures);
        }
    }
}