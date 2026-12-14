using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using System.Collections;

namespace CustomSkillFramework
{
    internal static class Suite01_RegistryCreationAndSaveTests
    {
        private const string EVENT_INLINE_TRIG = "CSF.SelfTest.InlineTrig";
        private const string EVENT_SHOULD_NOT_EXIST = "CSF.SelfTest.ShouldNotExist";
        private const string SOURCE_API_MOD = "CSF.SelfTest.ApiMod";

        internal static SuiteOutcome Run()
        {
            int passed = 0, total = 0;
            var failures = new List<string>();
            CustomSkillFrameworkMod.LogTrace("[Suite01] Starting exhaustive Registry, Creation & Save tests...");
            CustomSkillTestHarness.CleanupTestArtifacts();

            List<DFCareer.Skills> origPlaceholders = CharacterCreationStaging.ExportPlaceholderCareerSkills();
            PlayerEntity livePlayer = GameManager.Instance?.PlayerEntity;
            short[] origAllSkills = null;
            if (livePlayer?.Skills != null)
            {
                origAllSkills = new short[DaggerfallSkills.Count];
                for (int sIdx = 0; sIdx < DaggerfallSkills.Count; sIdx++)
                    origAllSkills[sIdx] = livePlayer.Skills.GetPermanentSkillValue(sIdx);
            }
            ulong testItemUid = 0;
            CustomSkillSaveData saveInterface = null;
            object exportedBlob = null;

            try


            {
                // -----------------------------------------------------------------
                // 1A. Rejection Guards & GoverningStat Fallback to Intelligence
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite01][1A] Testing registration rejection guards and default GoverningStat behavior...");

                CustomSkillTestHarness.Assert(!CustomSkillRegistry.Register(null),
                    "1A: Register(null) should fail", ref passed, ref total, failures);

                CustomSkillTestHarness.Assert(!CustomSkillRegistry.Register(new CustomSkillDefinition { SkillId = "", DisplayName = "EmptyId" }),
                    "1A: Register with empty SkillId should fail", ref passed, ref total, failures);

                CustomSkillTestHarness.Assert(!CustomSkillRegistry.Register(new CustomSkillDefinition { SkillId = "   ", DisplayName = "WhitespaceId" }),
                    "1A: Register with whitespace SkillId should fail", ref passed, ref total, failures);

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, 12345, out bool badPayloadOk);
                CustomSkillTestHarness.Assert(!badPayloadOk,
                    "1A: RegisterSkill with non-dictionary/non-definition payload should fail", ref passed, ref total, failures);

                // GoverningStat.None in C# should warn, default to Intelligence, and succeed
                bool noneStatCsOk = CustomSkillRegistry.Register(new CustomSkillDefinition
                {
                    SkillId = CustomSkillTestHarness.TestSkillA,
                    DisplayName = "None Stat CS Skill",
                    GoverningStat = DFCareer.Stats.None
                });
                CustomSkillTestHarness.Assert(noneStatCsOk &&
                    CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillA].GoverningStat == DFCareer.Stats.Intelligence,
                    "1A: Register with GoverningStat.None should warn, default to Intelligence, and succeed", ref passed, ref total, failures);
                CustomSkillRegistry.Unregister(CustomSkillTestHarness.TestSkillA);

                // Invalid GoverningStat string in dict should warn, default to Intelligence, and succeed
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                    { SkillDefinitionKeys.DISPLAY_NAME, "Bogus Stat Skill" },
                    { SkillDefinitionKeys.GOVERNING_STAT, "NotARealStat" }
                }, out bool bogusStatOk);
                CustomSkillTestHarness.Assert(bogusStatOk &&
                    CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillA].GoverningStat == DFCareer.Stats.Intelligence,
                    "1A: RegisterSkill with invalid GoverningStat string should warn, default to Intelligence, and succeed", ref passed, ref total, failures);
                CustomSkillRegistry.Unregister(CustomSkillTestHarness.TestSkillA);

                // Omitting GoverningStat in dict should warn, default to Intelligence, and succeed
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                    { SkillDefinitionKeys.DISPLAY_NAME, "Default Stat Skill" }
                }, out bool omittedStatOk);
                CustomSkillTestHarness.Assert(omittedStatOk &&
                    CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillA].GoverningStat == DFCareer.Stats.Intelligence,
                    "1A: RegisterSkill without GoverningStat should warn, default to Intelligence, and succeed", ref passed, ref total, failures);
                CustomSkillRegistry.Unregister(CustomSkillTestHarness.TestSkillA);


                // -----------------------------------------------------------------
                // 1B. Payload Coercion (Enum, String, Int), DisplayName Fallback & Inline Triggers/Guilds
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite01][1B] Testing payload coercion, DisplayName fallback, and atomic inline Triggers/Guilds...");

                var fullPayloadA = new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                    { SkillDefinitionKeys.DISPLAY_NAME, "CSF SelfTest Skill A" },
                    { SkillDefinitionKeys.GOVERNING_STAT, "agility" },
                    { SkillDefinitionKeys.ADVANCEMENT_MULTIPLIER, 1.5f },
                    { SkillDefinitionKeys.STARTING_VALUE_MISC, (short)7 },
                    { SkillDefinitionKeys.STARTING_VALUE_MINOR, (short)16 },
                    { SkillDefinitionKeys.STARTING_VALUE_MAJOR, (short)24 },
                    { SkillDefinitionKeys.STARTING_VALUE_PRIMARY, (short)33 },
                    {
                        SkillDefinitionKeys.TRIGGERS, new List<Dictionary<string, object>>
                        {
                            new Dictionary<string, object>
                            {
                                { SkillDefinitionKeys.EVENT_KEY, EVENT_INLINE_TRIG },
                                { SkillDefinitionKeys.FLAT_AMOUNT, (short)3 }
                            }
                        }
                    },
                    {
                        SkillDefinitionKeys.GUILDS, new List<Dictionary<string, object>>
                        {
                            new Dictionary<string, object>
                            {
                                { SkillDefinitionKeys.GUILD_GROUP, FactionFile.GuildGroups.MagesGuild },
                                { SkillDefinitionKeys.AVAILABLE_FOR_TRAINING, true },
                                { SkillDefinitionKeys.COUNTS_FOR_RANK, true }
                            }
                        }
                    }
                };

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, fullPayloadA, out bool regOkA);
                CustomSkillTestHarness.Assert(regOkA,
                    "1B: RegisterSkill ModMessage failed for valid full payload", ref passed, ref total, failures);
                CustomSkillTestHarness.Assert(CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillA].GoverningStat == DFCareer.Stats.Agility,
                    "1B: String GoverningStat ('agility') did not parse to DFCareer.Stats.Agility", ref passed, ref total, failures);

                SkillEventTriggerSystem.FireEvent(EVENT_INLINE_TRIG, 1);
                CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 3,
                    $"1B: Inline trigger did not fire (+3 uses expected, got {CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses})", ref passed, ref total, failures);
                CustomSkillTestHarness.Assert(CustomGuildRegistry.Bindings.Count > 0 && CustomGuildRegistry.UnregisterAllForSkill(CustomSkillTestHarness.TestSkillA) == 1,
                    "1B: Inline guild binding was not registered", ref passed, ref total, failures);

                // Integer GoverningStat coercion + omitted DisplayName fallback to SkillId + string list Guilds
                var payloadB = new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillB },
                    { SkillDefinitionKeys.GOVERNING_STAT, (int)DFCareer.Stats.Endurance },
                    { SkillDefinitionKeys.GUILDS, new List<string> { "Fighters Guild" } }
                };
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, payloadB, out bool regOkB);
                CustomSkillTestHarness.Assert(regOkB &&
                    CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillB].GoverningStat == DFCareer.Stats.Endurance &&
                    CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillB].DisplayName == CustomSkillTestHarness.TestSkillB,
                    "1B: Int GoverningStat or DisplayName fallback to SkillId failed", ref passed, ref total, failures);
                CustomSkillTestHarness.Assert(CustomGuildRegistry.UnregisterAllForSkill(CustomSkillTestHarness.TestSkillB) == 1,
                    "1B: Inline string list Guilds did not register Fighters Guild binding", ref passed, ref total, failures);

                // Duplicate SkillId (case-insensitive) & Duplicate DisplayName rejection + atomic non-registration of child triggers/guilds
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA.ToLowerInvariant() },
                    { SkillDefinitionKeys.DISPLAY_NAME, "Unique Name But Dup Id" },
                    { SkillDefinitionKeys.GOVERNING_STAT, DFCareer.Stats.Luck },
                    {
                        SkillDefinitionKeys.TRIGGERS, new List<Dictionary<string, object>>
                        {
                            new Dictionary<string, object> { { SkillDefinitionKeys.EVENT_KEY, EVENT_SHOULD_NOT_EXIST }, { SkillDefinitionKeys.FLAT_AMOUNT, (short)99 } }
                        }
                    },
                    { SkillDefinitionKeys.GUILDS, new List<string> { "Mages Guild" } }
                }, out bool dupIdOk);
                CustomSkillTestHarness.Assert(!dupIdOk,
"1B: Duplicate SkillId (case-insensitive) should fail", ref passed, ref total, failures);
                short usesBeforeRejectedFire = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
                SkillEventTriggerSystem.FireEvent(EVENT_SHOULD_NOT_EXIST, 1);
                CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == usesBeforeRejectedFire &&
                CustomGuildRegistry.UnregisterAllForSkill(CustomSkillTestHarness.TestSkillA) == 0,
                "1B: Failed RegisterSkill must not register nested Triggers or Guilds", ref passed, ref total, failures);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
{
{ SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestHiddenSkill },
{ SkillDefinitionKeys.DISPLAY_NAME, "csf selftest skill a" },
{ SkillDefinitionKeys.GOVERNING_STAT, DFCareer.Stats.Personality }
}, out bool dupNameOk);
                CustomSkillTestHarness.Assert(!dupNameOk,
                "1B: Duplicate DisplayName (case-insensitive) across different SkillId should fail", ref passed, ref total, failures);
                CustomSkillTestHarness.Assert(CustomSkillRegistry.FindDefinition(CustomSkillTestHarness.TestSkillA) != null &&
                CustomSkillRegistry.FindDefinition("CSF SELFTEST SKILL A") != null &&
                CustomSkillRegistry.FindDefinition("NonExistentSkillXYZ") == null,
                "1B: FindDefinition lookup by ID/DisplayName failed", ref passed, ref total, failures);
                // -----------------------------------------------------------------
                // 1C. All 4 Skill Tiers & TallySkill Boundaries (0, Negative, Overflow Clamp)
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite01][1C] Testing all 4 skill tiers and TallySkill boundaries...");
                CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillA, CustomSkillTier.Miscellaneous);
                CustomSkillTestHarness.Assert(CustomSkillRegistry.GetSkillTier(CustomSkillTestHarness.TestSkillA) == CustomSkillTier.Miscellaneous &&
                CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA) == 7,
                "1C: Miscellaneous tier starting value expected 7", ref passed, ref total, failures);
                CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillA, CustomSkillTier.Minor);
                CustomSkillTestHarness.Assert(CustomSkillRegistry.GetSkillTier(CustomSkillTestHarness.TestSkillA) == CustomSkillTier.Minor &&
                CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA) == 16,
                "1C: Minor tier starting value expected 16", ref passed, ref total, failures);
                CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillA, CustomSkillTier.Major);
                CustomSkillTestHarness.Assert(CustomSkillRegistry.GetSkillTier(CustomSkillTestHarness.TestSkillA) == CustomSkillTier.Major &&
                CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA) == 24,
                "1C: Major tier starting value expected 24", ref passed, ref total, failures);
                CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillA, CustomSkillTier.Primary);
                CustomSkillTestHarness.Assert(CustomSkillRegistry.GetSkillTier(CustomSkillTestHarness.TestSkillA) == CustomSkillTier.Primary &&
                CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA) == 33 &&
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 0,
                "1C: Primary tier starting value expected 33 and Uses reset to 0", ref passed, ref total, failures);
                ModManager.Instance.SendModMessage(CustomSkillFrameworkMod.ModTitle, ModMessageNames.TALLY_SKILL, new object[] { CustomSkillTestHarness.TestSkillA, (short)0 });
                ModManager.Instance.SendModMessage(CustomSkillFrameworkMod.ModTitle, ModMessageNames.TALLY_SKILL, new object[] { CustomSkillTestHarness.TestSkillA, (short)-10 });
                CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 0,
                "1C: TallySkill with 0 or negative amount should be ignored", ref passed, ref total, failures);
                ModManager.Instance.SendModMessage(CustomSkillFrameworkMod.ModTitle, ModMessageNames.TALLY_SKILL, new object[] { CustomSkillTestHarness.TestSkillA, (short)12 });
                CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 12,
                "1C: TallySkill(+12) did not set Uses to 12", ref passed, ref total, failures);
                ModManager.Instance.SendModMessage(CustomSkillFrameworkMod.ModTitle, ModMessageNames.TALLY_SKILL, new object[] { CustomSkillTestHarness.TestSkillA, short.MaxValue });
                CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == short.MaxValue,
                $"1C: TallySkill overflow expected clamped to {short.MaxValue}, got {CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses}", ref passed, ref total, failures);
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 12;
                // -----------------------------------------------------------------
                // 1D. Character Creation Staging, Bonus Clamping (1..100) & Biography Delta
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite01][1D] Testing Character Creation staging, bonus clamping (1..100), and biography delta...");
                CharacterCreationStaging.SetPendingCreationSkill(CustomSkillTestHarness.TestSkillA, CustomSkillTier.Primary, DFCareer.Skills.None);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.APPLY_CREATION_SKILL_BONUS, new Dictionary<string, object>
{
{ SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
{ ModPayloadKeys.AMOUNT, (short)4 }
}, out bool bonusDictOk);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_PENDING_CREATION_SKILLS, null, out Dictionary<string, int> pendingTiers);
                CustomSkillTestHarness.Assert(bonusDictOk && pendingTiers != null && pendingTiers.TryGetValue(CustomSkillTestHarness.TestSkillA, out int tVal) && tVal == (int)CustomSkillTier.Primary,
                "1D: ApplyCreationSkillBonus (dict) / GetPendingCreationSkills failed", ref passed, ref total, failures);
                CharacterCreationStaging.ApplyPendingCreationTiers();
                CustomSkillTestHarness.Assert(CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA) == 37,
                $"1D: Expected Primary(33) + CreationBonus(4) = 37, got {CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA)}", ref passed, ref total, failures);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.APPLY_CREATION_SKILL_BONUS, new object[] { CustomSkillTestHarness.TestSkillA, (short)500 }, out bool highClampOk);
                CustomSkillTestHarness.Assert(highClampOk && CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA) == 100,
                $"1D: Creation bonus +500 expected clamped to 100, got {CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA)}", ref passed, ref total, failures);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.APPLY_CREATION_SKILL_BONUS, new object[] { CustomSkillTestHarness.TestSkillA, (short)-500 }, out bool lowClampOk);
                CustomSkillTestHarness.Assert(lowClampOk && CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA) == 1,
                $"1D: Creation bonus -500 expected clamped to 1, got {CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA)}", ref passed, ref total, failures);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.APPLY_CREATION_SKILL_BONUS, new object[] { "CSF.NonExistent", (short)5 }, out bool unregBonusOk);
                CustomSkillTestHarness.Assert(!unregBonusOk,
                "1D: ApplyCreationSkillBonus for unregistered skill should fail", ref passed, ref total, failures);
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Level = 37;
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 12;
                CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillB].StartingValuePrimary = 32;
                CharacterCreationStaging.SetPendingCreationSkill(CustomSkillTestHarness.TestSkillB, CustomSkillTier.Primary, DFCareer.Skills.ShortBlade);
                var doc = new CharacterDocument { career = new DFCareer { PrimarySkill1 = DFCareer.Skills.ShortBlade } };
                doc.startingSkills.SetPermanentSkillValue(DFCareer.Skills.ShortBlade, 28);
                doc.workingSkills.SetPermanentSkillValue(DFCareer.Skills.ShortBlade, 34);
                int bioDelta = 32 - doc.startingSkills.GetPermanentSkillValue(DFCareer.Skills.ShortBlade);
                short finalWithBio = (short)Mathf.Clamp(doc.workingSkills.GetPermanentSkillValue(DFCareer.Skills.ShortBlade) + bioDelta, 1, 100);
                CharacterCreationStaging.SetPendingCreationFinalLevel(CustomSkillTestHarness.TestSkillB, finalWithBio);
                CharacterCreationStaging.ApplyPendingCreationTiers();
                CustomSkillTestHarness.Assert(CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillB) == 38 && CustomSkillRegistry.GetSkillTier(CustomSkillTestHarness.TestSkillB) == CustomSkillTier.Primary,
                $"1D: Biography bonus preservation failed: expected Primary level 38, got {CustomSkillRegistry.GetSkillTier(CustomSkillTestHarness.TestSkillB)} level {CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillB)}",
                ref passed, ref total, failures);
                // -----------------------------------------------------------------
                // 1E. Full Save JSON Round-Trip, Legacy Migration & Null/NewSave Reset
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite01][1E] Testing Save JSON round-trip, RestoreSaveData(null) reset, and legacy unlock migration...");
                DaggerfallUnityItem amulet = ItemBuilder.CreateItem(ItemGroups.Jewellery, (int)Jewellery.Amulet);
                testItemUid = amulet.UID;
                CustomSkillEnchantmentRegistry.EnchantItem(amulet, CustomSkillTestHarness.TestSkillA, 9);
                saveInterface = new CustomSkillSaveData();


                exportedBlob = saveInterface.GetSaveData();
                CharacterCreationStaging.SetPlaceholderCareerSkills(new List<DFCareer.Skills> { DFCareer.Skills.Etiquette });
                object testSnapshotBlob = saveInterface.GetSaveData();

                string serializedJson = SaveLoadManager.Serialize(typeof(CustomSkillSaveDataBlob), testSnapshotBlob);
                saveInterface.RestoreSaveData(null);
                CustomSkillTestHarness.Assert(CustomSkillRegistry.GetSkillTier(CustomSkillTestHarness.TestSkillA) == CustomSkillTier.Miscellaneous &&
                CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA) == 7 &&
                !CharacterCreationStaging.IsPlaceholderSkill(DFCareer.Skills.Etiquette) &&
                CustomSkillEnchantmentRegistry.GetEnchantmentsForItem(amulet).Count == 0,
                "1E: RestoreSaveData(null) did not reset active states, placeholders, and enchantments to defaults", ref passed, ref total, failures);
                // Verify NewSaveData() resets active state cleanly as well
                CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillA, CustomSkillTier.Major);
                saveInterface.NewSaveData();
                CustomSkillTestHarness.Assert(CustomSkillRegistry.GetSkillTier(CustomSkillTestHarness.TestSkillA) == CustomSkillTier.Miscellaneous &&
                    CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA) == 7,
                    "1E: NewSaveData() did not reset active states to defaults", ref passed, ref total, failures);
                object deserializedBlob = SaveLoadManager.Deserialize(typeof(CustomSkillSaveDataBlob), serializedJson);
                saveInterface.RestoreSaveData(deserializedBlob);
                CustomSkillTestHarness.Assert(CustomSkillRegistry.GetSkillTier(CustomSkillTestHarness.TestSkillA) == CustomSkillTier.Primary &&
                CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA) == 37 &&
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 12,
                "1E: Save JSON round-trip failed to preserve Tier=Primary, Level=37, Uses=12", ref passed, ref total, failures);
                CustomSkillTestHarness.Assert(CharacterCreationStaging.IsPlaceholderSkill(DFCareer.Skills.Etiquette),
                "1E: Save JSON round-trip failed to preserve PlaceholderCareerSkills", ref passed, ref total, failures);
                CustomSkillTestHarness.Assert(CustomSkillEnchantmentRegistry.GetEnchantmentsForItem(amulet).Count == 1,
                "1E: Save JSON round-trip failed to preserve ItemEnchantments", ref passed, ref total, failures);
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
                CustomSkillTestHarness.Assert(!migratedState.IsUnlocked && migratedState.UnlockStateInitialized && migratedState.CompletedUnlockEvents != null,
                "1E: Legacy save migration failed to initialize IsUnlocked=false and CompletedUnlockEvents for StartHidden skill", ref passed, ref total, failures);

                // -----------------------------------------------------------------
                // 1F. Regression: Single-Source-of-Truth DefinitionFieldMapper for Skills, Guilds & Triggers
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite01][1F] Testing DefinitionFieldMapper mapping for CustomSkillDefinition, GuildCustomSkillBinding, and SkillTriggerBinding...");
                CustomSkillRegistry.Unregister(CustomSkillTestHarness.TestSkillA);

                var schemaSkillPayload = new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                    { SkillDefinitionKeys.DISPLAY_NAME, "Schema Skill A" },
                    { SkillDefinitionKeys.DESCRIPTION, "Mapped via DefinitionFieldMapper" },
                    { SkillDefinitionKeys.GOVERNING_STAT, "Willpower" },
                    { SkillDefinitionKeys.ADVANCEMENT_MULTIPLIER, 1.75f },
                    { SkillDefinitionKeys.STARTING_VALUE_MISC, (short)6 },
                    { SkillDefinitionKeys.STARTING_VALUE_MINOR, (short)14 },
                    { SkillDefinitionKeys.STARTING_VALUE_MAJOR, (short)22 },
                    { SkillDefinitionKeys.STARTING_VALUE_PRIMARY, (short)31 },
                    { SkillDefinitionKeys.ALLOW_LOOT_ENCHANTMENTS, false },
                    { SkillDefinitionKeys.ALLOW_SKILL_BOOK, false },
                    { SkillDefinitionKeys.BASIC_BOOK_TITLE, "Schema Primer" },
                    { SkillDefinitionKeys.ADVANCED_BOOK_TITLE, "Schema Codex" },
                    { SkillDefinitionKeys.IS_MAGIC_SKILL, true },
                    { SkillDefinitionKeys.START_HIDDEN, true },
                    { SkillDefinitionKeys.UNLOCK_EVENT_KEY, "CSF.SelfTest.PrimaryUnlock" },
                    { SkillDefinitionKeys.UNLOCK_EVENT_KEYS, new List<string> { "CSF.SelfTest.SecondaryUnlock" } },
                    { SkillDefinitionKeys.UNLOCK_MESSAGE, "Unlocked %s via schema!" },
                    { SkillDefinitionKeys.LOCKED_GUILD_TRAINING_MESSAGE, "Schema locked training!" },
                    { SkillDefinitionKeys.ALLOW_LOOT_WHILE_HIDDEN, true },
                    { SkillDefinitionKeys.ALLOW_BOOK_WHILE_HIDDEN, true },
                    { SkillDefinitionKeys.SHOW_IN_GUILD_TRAINING_WHILE_HIDDEN, true },
                    {
                        SkillDefinitionKeys.GUILDS, new List<Dictionary<string, object>>
                        {
                            new Dictionary<string, object>
                            {
                                { SkillDefinitionKeys.GUILD_GROUP, FactionFile.GuildGroups.MagesGuild },
                                { SkillDefinitionKeys.AVAILABLE_FOR_TRAINING, true },
                                { SkillDefinitionKeys.COUNTS_FOR_RANK, false },
                                { SkillDefinitionKeys.MAX_TRAINING_SKILL, 65 },
                                { SkillDefinitionKeys.TRAINING_PRICE_OVERRIDE, 250 },
                                { SkillDefinitionKeys.TRAINING_MAX_OVERRIDE, 70 },
                                { SkillDefinitionKeys.HOURS_PASSED_OVERRIDE, 2.5f },
                                { SkillDefinitionKeys.FATIGUE_COST_OVERRIDE, 15 }
                            }
                        }
                    },
                    {
                        SkillDefinitionKeys.TRIGGERS, new List<Dictionary<string, object>>
                        {
                            new Dictionary<string, object>
                            {
                                { SkillDefinitionKeys.EVENT_KEY, "CSF.SelfTest.SchemaTrig" },
                                { SkillDefinitionKeys.FLAT_AMOUNT, (short)2 },
                                { SkillDefinitionKeys.MULTIPLIER, 1.5f }
                            }
                        }
                    }
                };

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, schemaSkillPayload, out bool schemaSkillOk);
                CustomSkillDefinition mappedSkill = schemaSkillOk ? CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillA] : null;
                GuildCustomSkillBinding mappedGuild = null;
                for (int bIdx = 0; bIdx < CustomGuildRegistry.Bindings.Count; bIdx++)
                {
                    if (string.Equals(CustomGuildRegistry.Bindings[bIdx].SkillId, CustomSkillTestHarness.TestSkillA, StringComparison.OrdinalIgnoreCase))
                    {
                        mappedGuild = CustomGuildRegistry.Bindings[bIdx];
                        break;
                    }
                }

                SkillUnlockManager.UnlockSkill(CustomSkillTestHarness.TestSkillA, showNotification: false);
                SkillEventTriggerSystem.FireEvent("CSF.SelfTest.SchemaTrig", 4); // Flat 2 + Round(4 * 1.5 = 6) = 8 uses

                CustomSkillTestHarness.Assert(
                    schemaSkillOk && mappedSkill != null &&
                    mappedSkill.GoverningStat == DFCareer.Stats.Willpower &&
                    Mathf.Approximately(mappedSkill.AdvancementMultiplier, 1.75f) &&
                    mappedSkill.StartingValueMisc == 6 &&
                    mappedSkill.StartingValueMinor == 14 &&
                    mappedSkill.StartingValueMajor == 22 &&
                    mappedSkill.StartingValuePrimary == 31 &&
                    !mappedSkill.AllowLootEnchantments &&
                    !mappedSkill.AllowSkillBook &&
                    mappedSkill.BasicBookTitle == "Schema Primer" &&
                    mappedSkill.AdvancedBookTitle == "Schema Codex" &&
                    mappedSkill.IsMagicSkill &&
                    mappedSkill.StartHidden &&
                    mappedSkill.UnlockEventKey == "CSF.SelfTest.PrimaryUnlock" &&
                    mappedSkill.UnlockEventKeys.Contains("CSF.SelfTest.SecondaryUnlock") &&
                    mappedSkill.AllowLootWhileHidden &&
                    mappedSkill.AllowBookWhileHidden &&
                    mappedSkill.ShowInGuildTrainingWhileHidden &&
                    mappedGuild != null &&
                    !mappedGuild.CountsForRank &&
                    mappedGuild.MaxTrainingSkill == 65 &&
                    mappedGuild.TrainingPriceOverride == 250 &&
                    mappedGuild.TrainingMaxOverride == 70 &&
                    Mathf.Approximately(mappedGuild.HoursPassedOverride, 2.5f) &&
                    mappedGuild.FatigueCostOverride == 15 &&
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 8,
                    $"1F: DefinitionFieldMapper mapping mismatch for Skill/Guild/Trigger (ok={schemaSkillOk}, uses={CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA]?.Uses ?? -1})",
                    ref passed, ref total, failures);

                // Verify ModMessage query & modifier endpoints (GetSkillLevel, ModifySkill, GetLiveSkillLevel, GetSkillTier, RemoveSkillModifier, RollSkillCheck)
                CustomSkillRegistry.SetSkillTier(CustomSkillTestHarness.TestSkillA, CustomSkillTier.Major);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_SKILL_LEVEL, CustomSkillTestHarness.TestSkillA, out short baseLvlMsg);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_SKILL_TIER, CustomSkillTestHarness.TestSkillA, out int tierMsg);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.MODIFY_SKILL, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                    { ModPayloadKeys.SOURCE_ID, SOURCE_API_MOD },
                    { ModPayloadKeys.AMOUNT, 10 }
                }, out bool modAddMsgOk);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_LIVE_SKILL_LEVEL, CustomSkillTestHarness.TestSkillA, out short liveLvlMsg);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ROLL_SKILL_CHECK, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA },
                    { ModPayloadKeys.DIFFICULTY, -100 },
                    { ModPayloadKeys.INCLUDE_STATS, false }
                }, out Dictionary<string, object> checkMsgRes);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REMOVE_SKILL_MODIFIER, new object[] { CustomSkillTestHarness.TestSkillA, SOURCE_API_MOD }, out bool modRemMsgOk);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_LIVE_SKILL_LEVEL, CustomSkillTestHarness.TestSkillA, out short restoredLiveLvlMsg);

                CustomSkillTestHarness.Assert(
                    baseLvlMsg == 22 &&
                    tierMsg == (int)CustomSkillTier.Major &&
                    modAddMsgOk && liveLvlMsg == 32 &&
                    checkMsgRes != null && checkMsgRes.TryGetValue(ModPayloadKeys.SUCCESS, out object chkSuccess) && chkSuccess is bool &&
                    modRemMsgOk && restoredLiveLvlMsg == 22,
                    $"1F: Skill ModMessage query/modifier round-trip failed (base={baseLvlMsg}/22, tier={tierMsg}, live={liveLvlMsg}/32, restored={restoredLiveLvlMsg}/22)",
                    ref passed, ref total, failures);

                CustomGuildRegistry.UnregisterAllForSkill(CustomSkillTestHarness.TestSkillA);
                SkillEventTriggerSystem.UnregisterAllTriggersForSkill(CustomSkillTestHarness.TestSkillA);
                CustomSkillRegistry.Unregister(CustomSkillTestHarness.TestSkillA);

                // -----------------------------------------------------------------
                // 1G. Regression: DefinitionCollectionHelpers Edge Cases & Malformed Payload Resilience
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite01][1G] Testing DefinitionCollectionHelpers edge cases (strings, enumerables, arrays, int dicts, enums)...");

                string foundAlias = DefinitionCollectionHelpers.FindFirstPresentAlias(
                    new Dictionary<string, object> { { "b", 1 }, { "c", 2 } },
                    new[] { "a", "b", "c" });
                string missingAlias = DefinitionCollectionHelpers.FindFirstPresentAlias(
                    new Dictionary<string, object> { { "x", 1 } },
                    new[] { "a", "b" });
                string nullAlias = DefinitionCollectionHelpers.FindFirstPresentAlias(
                    new Dictionary<string, object>(),
                    null);

                var helperPayload = new Dictionary<string, object>
                {
                    { "csv_strings", " alpha , , beta , gamma " },
                    { "csv_ints", "10, invalid, 25, 999999999999, -4" },
                    { "enum_mixed_ints", new ArrayList { "42", 7, null, "not_an_int", long.MaxValue } },
                    { "enum_strings", new object[] { "  one ", "", null, "two" } },
                    { "empty_array", new int[0] },
                    { "scalar_not_array", "not_an_enumerable_array" },
                    { "typed_int_dict", new Dictionary<string, int> { { " Fire ", 15 }, { "   ", 99 } } },
                    {
                        "raw_int_dict", new Hashtable
                        {
                            { " Frost ", "20" },
                            { "Shock", 12 },
                            { "BadVal", "NaN" },
                            { "OverflowVal", long.MaxValue },
                            { "   ", 50 }
                        }
                    }
                };

                var parsedCsvStrings = new List<string>();
                DefinitionCollectionHelpers.PopulateList(helperPayload, "csv_strings", parsedCsvStrings, typeof(string));

                var parsedCsvInts = new List<int>();
                DefinitionCollectionHelpers.PopulateList(helperPayload, "csv_ints", parsedCsvInts, typeof(int));

                var parsedMixedInts = new List<int>();
                DefinitionCollectionHelpers.PopulateList(helperPayload, "enum_mixed_ints", parsedMixedInts, typeof(int));

                var parsedEnumStrings = new List<string>();
                DefinitionCollectionHelpers.PopulateList(helperPayload, "enum_strings", parsedEnumStrings, typeof(string));

                Array absentArr = DefinitionCollectionHelpers.BuildArrayFromDictionary(helperPayload, "missing_key", typeof(int));
                Array scalarArr = DefinitionCollectionHelpers.BuildArrayFromDictionary(helperPayload, "scalar_not_array", typeof(int));
                Array emptyArr = DefinitionCollectionHelpers.BuildArrayFromDictionary(helperPayload, "empty_array", typeof(int));
                Array validArr = DefinitionCollectionHelpers.BuildArrayFromDictionary(helperPayload, "enum_strings", typeof(string));

                var parsedIntDict = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                DefinitionCollectionHelpers.PopulateIntDict(helperPayload, "typed_int_dict", parsedIntDict);
                DefinitionCollectionHelpers.PopulateIntDict(helperPayload, "raw_int_dict", parsedIntDict);

                object enumCompact = DefinitionCollectionHelpers.ParseEnumUntyped("  Short Blade ", typeof(DFCareer.Skills), DFCareer.Skills.None);
                object enumByInt = DefinitionCollectionHelpers.ParseEnumUntyped((int)DFCareer.Skills.LongBlade, typeof(DFCareer.Skills), DFCareer.Skills.None);
                object enumOutOfRange = DefinitionCollectionHelpers.ParseEnumUntyped(999999, typeof(DFCareer.Skills), DFCareer.Skills.None);
                object enumBogus = DefinitionCollectionHelpers.ParseEnumUntyped("TotallyFakeSkill", typeof(DFCareer.Skills), DFCareer.Skills.None);

                bool helpersOk =
                    foundAlias == "b" &&
                    missingAlias == null &&
                    nullAlias == null &&
                    parsedCsvStrings.Count == 3 && parsedCsvStrings[0] == "alpha" && parsedCsvStrings[2] == "gamma" &&
                    parsedCsvInts.Count == 3 && parsedCsvInts[0] == 10 && parsedCsvInts[1] == 25 && parsedCsvInts[2] == -4 &&
                    parsedMixedInts.Count == 2 && parsedMixedInts[0] == 42 && parsedMixedInts[1] == 7 &&
                    parsedEnumStrings.Count == 2 && parsedEnumStrings[0] == "one" && parsedEnumStrings[1] == "two" &&
                    absentArr == null &&
                    scalarArr == null &&
                    emptyArr != null && emptyArr.Length == 0 &&
                    validArr != null && validArr.Length == 2 && (string)validArr.GetValue(1) == "two" &&
                    parsedIntDict.Count == 3 && parsedIntDict["Fire"] == 15 && parsedIntDict["Frost"] == 20 && parsedIntDict["Shock"] == 12 &&
                    Equals(enumCompact, DFCareer.Skills.ShortBlade) &&
                    Equals(enumByInt, DFCareer.Skills.LongBlade) &&
                    Equals(enumOutOfRange, DFCareer.Skills.None) &&
                    Equals(enumBogus, DFCareer.Skills.None);

                if (!helpersOk)
                {
                    Debug.LogWarning($"[1G-Diag] DefinitionCollectionHelpers edge-case mismatch: alias='{foundAlias ?? "null"}', csvStr={parsedCsvStrings.Count}, csvInt={parsedCsvInts.Count}, mixInt={parsedMixedInts.Count}, enumStr={parsedEnumStrings.Count}, emptyArrLen={emptyArr?.Length ?? -1}, validArrLen={validArr?.Length ?? -1}, intDictCount={parsedIntDict.Count}, enumCompact={enumCompact}, enumInt={enumByInt}, enumOor={enumOutOfRange}, enumBogus={enumBogus}");
                }

                CustomSkillTestHarness.Assert(
                    helpersOk,
                    "1G: DefinitionCollectionHelpers edge cases (strings, enumerables, null vs empty arrays, int dicts, enums) failed",
                    ref passed, ref total, failures);

                // Restore the player's real pre-test save state and vanilla skill values so active mod skills/placeholders are untouched
                saveInterface.RestoreSaveData(exportedBlob);
                if (livePlayer?.Skills != null && origAllSkills != null)
                {
                    for (int sIdx = 0; sIdx < DaggerfallSkills.Count; sIdx++)
                        livePlayer.Skills.SetPermanentSkillValue(sIdx, origAllSkills[sIdx]);
                }
            }



            catch (Exception ex)
            {
                CustomSkillTestHarness.RecordException("Suite01", ex, ref total, failures);
            }
            finally
            {
                if (saveInterface != null && exportedBlob != null)
                    saveInterface.RestoreSaveData(exportedBlob);
                if (livePlayer?.Skills != null && origAllSkills != null)
                {
                    for (int sIdx = 0; sIdx < DaggerfallSkills.Count; sIdx++)
                        livePlayer.Skills.SetPermanentSkillValue(sIdx, origAllSkills[sIdx]);
                }
                if (testItemUid != 0)
                    CustomSkillEnchantmentRegistry.RemoveItemEnchantments(testItemUid);
                CharacterCreationStaging.SetPlaceholderCareerSkills(origPlaceholders);
                CustomSkillTestHarness.CleanupTestArtifacts();
                CustomSkillFrameworkMod.LogTrace($"[Suite01] Completed ({passed}/{total} checks passed).");
            }


            return new SuiteOutcome { Name = "1. Registry, Creation Bonuses & Save Round-Trip", Passed = passed, Total = total, Failures = failures };
        }
    }
}