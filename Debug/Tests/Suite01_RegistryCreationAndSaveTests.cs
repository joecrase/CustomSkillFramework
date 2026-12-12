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

namespace CustomSkillFramework
{
    internal static class Suite01_RegistryCreationAndSaveTests
    {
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

                CustomSkillTestHarness.SendModMessageSync("RegisterSkill", 12345, out bool badPayloadOk);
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
                CustomSkillTestHarness.SendModMessageSync("RegisterSkill", new Dictionary<string, object>
                {
                    { "SkillId", CustomSkillTestHarness.TestSkillA },
                    { "DisplayName", "Bogus Stat Skill" },
                    { "GoverningStat", "NotARealStat" }
                }, out bool bogusStatOk);
                CustomSkillTestHarness.Assert(bogusStatOk &&
                    CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillA].GoverningStat == DFCareer.Stats.Intelligence,
                    "1A: RegisterSkill with invalid GoverningStat string should warn, default to Intelligence, and succeed", ref passed, ref total, failures);
                CustomSkillRegistry.Unregister(CustomSkillTestHarness.TestSkillA);

                // Omitting GoverningStat in dict should warn, default to Intelligence, and succeed
                CustomSkillTestHarness.SendModMessageSync("RegisterSkill", new Dictionary<string, object>
                {
                    { "SkillId", CustomSkillTestHarness.TestSkillA },
                    { "DisplayName", "Default Stat Skill" }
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
                    { "SkillId", CustomSkillTestHarness.TestSkillA },
                    { "DisplayName", "CSF SelfTest Skill A" },
                    { "GoverningStat", "agility" },
                    { "AdvancementMultiplier", 1.5f },
                    { "StartingValueMisc", (short)7 },
                    { "StartingValueMinor", (short)16 },
                    { "StartingValueMajor", (short)24 },
                    { "StartingValuePrimary", (short)33 },
                    {
                        "Triggers", new List<Dictionary<string, object>>
                        {
                            new Dictionary<string, object>
                            {
                                { "EventKey", "CSF.SelfTest.InlineTrig" },
                                { "FlatAmount", (short)3 }
                            }
                        }
                    },
                    {
                        "Guilds", new List<Dictionary<string, object>>
                        {
                            new Dictionary<string, object>
                            {
                                { "GuildGroup", FactionFile.GuildGroups.MagesGuild },
                                { "AvailableForTraining", true },
                                { "CountsForRank", true }
                            }
                        }
                    }
                };

                CustomSkillTestHarness.SendModMessageSync("RegisterSkill", fullPayloadA, out bool regOkA);
                CustomSkillTestHarness.Assert(regOkA,
                    "1B: RegisterSkill ModMessage failed for valid full payload", ref passed, ref total, failures);
                CustomSkillTestHarness.Assert(CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillA].GoverningStat == DFCareer.Stats.Agility,
                    "1B: String GoverningStat ('agility') did not parse to DFCareer.Stats.Agility", ref passed, ref total, failures);

                SkillEventTriggerSystem.FireEvent("CSF.SelfTest.InlineTrig", 1);
                CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 3,
                    $"1B: Inline trigger did not fire (+3 uses expected, got {CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses})", ref passed, ref total, failures);
                CustomSkillTestHarness.Assert(CustomGuildRegistry.Bindings.Count > 0 && CustomGuildRegistry.UnregisterAllForSkill(CustomSkillTestHarness.TestSkillA) == 1,
                    "1B: Inline guild binding was not registered", ref passed, ref total, failures);

                // Integer GoverningStat coercion + omitted DisplayName fallback to SkillId + string list Guilds
                var payloadB = new Dictionary<string, object>
                {
                    { "SkillId", CustomSkillTestHarness.TestSkillB },
                    { "GoverningStat", (int)DFCareer.Stats.Endurance },
                    { "Guilds", new List<string> { "Fighters Guild" } }
                };
                CustomSkillTestHarness.SendModMessageSync("RegisterSkill", payloadB, out bool regOkB);
                CustomSkillTestHarness.Assert(regOkB &&
                    CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillB].GoverningStat == DFCareer.Stats.Endurance &&
                    CustomSkillRegistry.Definitions[CustomSkillTestHarness.TestSkillB].DisplayName == CustomSkillTestHarness.TestSkillB,
                    "1B: Int GoverningStat or DisplayName fallback to SkillId failed", ref passed, ref total, failures);
                CustomSkillTestHarness.Assert(CustomGuildRegistry.UnregisterAllForSkill(CustomSkillTestHarness.TestSkillB) == 1,
                    "1B: Inline string list Guilds did not register Fighters Guild binding", ref passed, ref total, failures);

                // Duplicate SkillId (case-insensitive) & Duplicate DisplayName rejection + atomic non-registration of child triggers/guilds
                CustomSkillTestHarness.SendModMessageSync("RegisterSkill", new Dictionary<string, object>
                {
                    { "SkillId", CustomSkillTestHarness.TestSkillA.ToLowerInvariant() },
                    { "DisplayName", "Unique Name But Dup Id" },
                    { "GoverningStat", DFCareer.Stats.Luck },
                    {
                        "Triggers", new List<Dictionary<string, object>>
                        {
                            new Dictionary<string, object> { { "EventKey", "CSF.SelfTest.ShouldNotExist" }, { "FlatAmount", (short)99 } }
                        }
                    },
                    { "Guilds", new List<string> { "Mages Guild" } }
                }, out bool dupIdOk);
                CustomSkillTestHarness.Assert(!dupIdOk,
"1B: Duplicate SkillId (case-insensitive) should fail", ref passed, ref total, failures);
                short usesBeforeRejectedFire = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
                SkillEventTriggerSystem.FireEvent("CSF.SelfTest.ShouldNotExist", 1);
                CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == usesBeforeRejectedFire &&
                CustomGuildRegistry.UnregisterAllForSkill(CustomSkillTestHarness.TestSkillA) == 0,
                "1B: Failed RegisterSkill must not register nested Triggers or Guilds", ref passed, ref total, failures);
                CustomSkillTestHarness.SendModMessageSync("RegisterSkill", new Dictionary<string, object>
{
{ "SkillId", CustomSkillTestHarness.TestHiddenSkill },
{ "DisplayName", "csf selftest skill a" },
{ "GoverningStat", DFCareer.Stats.Personality }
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
                ModManager.Instance.SendModMessage(CustomSkillFrameworkMod.ModTitle, "TallySkill", new object[] { CustomSkillTestHarness.TestSkillA, (short)0 });
                ModManager.Instance.SendModMessage(CustomSkillFrameworkMod.ModTitle, "TallySkill", new object[] { CustomSkillTestHarness.TestSkillA, (short)-10 });
                CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 0,
                "1C: TallySkill with 0 or negative amount should be ignored", ref passed, ref total, failures);
                ModManager.Instance.SendModMessage(CustomSkillFrameworkMod.ModTitle, "TallySkill", new object[] { CustomSkillTestHarness.TestSkillA, (short)12 });
                CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == 12,
                "1C: TallySkill(+12) did not set Uses to 12", ref passed, ref total, failures);
                ModManager.Instance.SendModMessage(CustomSkillFrameworkMod.ModTitle, "TallySkill", new object[] { CustomSkillTestHarness.TestSkillA, short.MaxValue });
                CustomSkillTestHarness.Assert(CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses == short.MaxValue,
                $"1C: TallySkill overflow expected clamped to {short.MaxValue}, got {CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses}", ref passed, ref total, failures);
                CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 12;
                // -----------------------------------------------------------------
                // 1D. Character Creation Staging, Bonus Clamping (1..100) & Biography Delta
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite01][1D] Testing Character Creation staging, bonus clamping (1..100), and biography delta...");
                CharacterCreationStaging.SetPendingCreationSkill(CustomSkillTestHarness.TestSkillA, CustomSkillTier.Primary, DFCareer.Skills.None);
                CustomSkillTestHarness.SendModMessageSync("ApplyCreationSkillBonus", new Dictionary<string, object>
{
{ "SkillId", CustomSkillTestHarness.TestSkillA },
{ "Amount", (short)4 }
}, out bool bonusDictOk);
                CustomSkillTestHarness.SendModMessageSync("GetPendingCreationSkills", null, out Dictionary<string, int> pendingTiers);
                CustomSkillTestHarness.Assert(bonusDictOk && pendingTiers != null && pendingTiers.TryGetValue(CustomSkillTestHarness.TestSkillA, out int tVal) && tVal == (int)CustomSkillTier.Primary,
                "1D: ApplyCreationSkillBonus (dict) / GetPendingCreationSkills failed", ref passed, ref total, failures);
                CharacterCreationStaging.ApplyPendingCreationTiers();
                CustomSkillTestHarness.Assert(CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA) == 37,
                $"1D: Expected Primary(33) + CreationBonus(4) = 37, got {CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA)}", ref passed, ref total, failures);
                CustomSkillTestHarness.SendModMessageSync("ApplyCreationSkillBonus", new object[] { CustomSkillTestHarness.TestSkillA, (short)500 }, out bool highClampOk);
                CustomSkillTestHarness.Assert(highClampOk && CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA) == 100,
                $"1D: Creation bonus +500 expected clamped to 100, got {CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA)}", ref passed, ref total, failures);
                CustomSkillTestHarness.SendModMessageSync("ApplyCreationSkillBonus", new object[] { CustomSkillTestHarness.TestSkillA, (short)-500 }, out bool lowClampOk);
                CustomSkillTestHarness.Assert(lowClampOk && CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA) == 1,
                $"1D: Creation bonus -500 expected clamped to 1, got {CustomSkillRegistry.GetSkillLevel(CustomSkillTestHarness.TestSkillA)}", ref passed, ref total, failures);
                CustomSkillTestHarness.SendModMessageSync("ApplyCreationSkillBonus", new object[] { "CSF.NonExistent", (short)5 }, out bool unregBonusOk);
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
                    { "SkillId", CustomSkillTestHarness.TestSkillA },
                    { "DisplayName", "Schema Skill A" },
                    { "Description", "Mapped via DefinitionFieldMapper" },
                    { "GoverningStat", "Willpower" },
                    { "AdvancementMultiplier", 1.75f },
                    { "StartingValueMisc", (short)6 },
                    { "StartingValueMinor", (short)14 },
                    { "StartingValueMajor", (short)22 },
                    { "StartingValuePrimary", (short)31 },
                    { "AllowLootEnchantments", false },
                    { "AllowSkillBook", false },
                    { "BasicBookTitle", "Schema Primer" },
                    { "AdvancedBookTitle", "Schema Codex" },
                    { "IsMagicSkill", true },
                    { "StartHidden", true },
                    { "UnlockEventKey", "CSF.SelfTest.PrimaryUnlock" },
                    { "UnlockEventKeys", new List<string> { "CSF.SelfTest.SecondaryUnlock" } },
                    { "UnlockMessage", "Unlocked %s via schema!" },
                    { "LockedGuildTrainingMessage", "Schema locked training!" },
                    { "AllowLootWhileHidden", true },
                    { "AllowBookWhileHidden", true },
                    { "ShowInGuildTrainingWhileHidden", true },
                    {
                        "Guilds", new List<Dictionary<string, object>>
                        {
                            new Dictionary<string, object>
                            {
                                { "GuildGroup", FactionFile.GuildGroups.MagesGuild },
                                { "AvailableForTraining", true },
                                { "CountsForRank", false },
                                { "MaxTrainingSkill", 65 },
                                { "TrainingPriceOverride", 250 },
                                { "TrainingMaxOverride", 70 },
                                { "HoursPassedOverride", 2.5f },
                                { "FatigueCostOverride", 15 }
                            }
                        }
                    },
                    {
                        "Triggers", new List<Dictionary<string, object>>
                        {
                            new Dictionary<string, object>
                            {
                                { "EventKey", "CSF.SelfTest.SchemaTrig" },
                                { "FlatAmount", (short)2 },
                                { "Multiplier", 1.5f }
                            }
                        }
                    }
                };

                CustomSkillTestHarness.SendModMessageSync("RegisterSkill", schemaSkillPayload, out bool schemaSkillOk);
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
                CustomSkillTestHarness.SendModMessageSync("GetSkillLevel", CustomSkillTestHarness.TestSkillA, out short baseLvlMsg);
                CustomSkillTestHarness.SendModMessageSync("GetSkillTier", CustomSkillTestHarness.TestSkillA, out int tierMsg);
                CustomSkillTestHarness.SendModMessageSync("ModifySkill", new Dictionary<string, object>
                {
                    { "SkillId", CustomSkillTestHarness.TestSkillA },
                    { "SourceId", "CSF.SelfTest.ApiMod" },
                    { "Amount", 10 }
                }, out bool modAddMsgOk);
                CustomSkillTestHarness.SendModMessageSync("GetLiveSkillLevel", CustomSkillTestHarness.TestSkillA, out short liveLvlMsg);
                CustomSkillTestHarness.SendModMessageSync("RollSkillCheck", new Dictionary<string, object>
                {
                    { "SkillId", CustomSkillTestHarness.TestSkillA },
                    { "Difficulty", -100 },
                    { "IncludeStats", false }
                }, out Dictionary<string, object> checkMsgRes);
                CustomSkillTestHarness.SendModMessageSync("RemoveSkillModifier", new object[] { CustomSkillTestHarness.TestSkillA, "CSF.SelfTest.ApiMod" }, out bool modRemMsgOk);
                CustomSkillTestHarness.SendModMessageSync("GetLiveSkillLevel", CustomSkillTestHarness.TestSkillA, out short restoredLiveLvlMsg);

                CustomSkillTestHarness.Assert(
                    baseLvlMsg == 22 &&
                    tierMsg == (int)CustomSkillTier.Major &&
                    modAddMsgOk && liveLvlMsg == 32 &&
                    checkMsgRes != null && checkMsgRes.TryGetValue("Success", out object chkSuccess) && chkSuccess is bool &&
                    modRemMsgOk && restoredLiveLvlMsg == 22,
                    $"1F: Skill ModMessage query/modifier round-trip failed (base={baseLvlMsg}/22, tier={tierMsg}, live={liveLvlMsg}/32, restored={restoredLiveLvlMsg}/22)",
                    ref passed, ref total, failures);

                CustomGuildRegistry.UnregisterAllForSkill(CustomSkillTestHarness.TestSkillA);
                SkillEventTriggerSystem.UnregisterAllTriggersForSkill(CustomSkillTestHarness.TestSkillA);
                CustomSkillRegistry.Unregister(CustomSkillTestHarness.TestSkillA);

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
                Debug.LogWarning("[CustomSkillFramework][Suite01] Unexpected exception during test execution: " + ex);
                failures.Add("Exception: " + ex.Message);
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