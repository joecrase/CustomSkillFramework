using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace ExampleCustomSkillMod
{
    /// <summary>
    /// Comprehensive, zero-dependency reference template demonstrating every skill, trigger, guild,
    /// enchantment, book, and auto-pacify feature of CustomSkillFramework (v1.3).
    /// (For Custom Materials API examples, see <c>ExampleCustomMaterialMod.cs</c>.)
    ///
    /// Notice this mod requires NO compile-time .dll reference to CustomSkillFramework—all communication
    /// happens through Daggerfall Unity's built-in ModManager.Instance.SendModMessage(...) API.
    ///
    /// Covered Features:
    ///   1. RegisterSkill (inline Triggers, mixed Guilds, QualifyingGuildFactions, AllowLootEnchantments, Skill Books, Hidden/Locked skills)
    ///   2. Hidden / Locked Skills (StartHidden, UnlockEventKey, UnlockEventKeys, UnlockConditionGroups, UnlockSkill, IsSkillUnlocked)
    ///   3. RegisterTrigger, UnregisterTrigger, UnregisterAllTriggersForSkill, RegisterVanillaTrigger, UnregisterVanillaTrigger, UnregisterAllTriggersForVanillaSkill & FireEvent
    ///   4. RegisterGuildSkill & SetTrainingConfig (standalone guild bindings, training-only vs. rank-only, per-guild overrides)
    ///   5. TallySkill, GetSkillLevel, GetLiveSkillLevel, GetSkillTier, ApplyCreationSkillBonus & GetPendingCreationSkills
    ///   6. ModifySkill & RemoveSkillModifier (timed & permanent fortify/drain modifiers)
    ///   7. RollSkillCheck (vanilla-parity D100 checks with stat/Luck/fatigue bonuses and auto-XP)
    ///   8. EnchantItem, GetItemEnchantments, CreateCustomSkillMagicItem & RollCustomSkillLoot
    ///   9. RegisterSkillBook & CreateCustomSkillBook (Ralzar's Skill Books optional integration)
    ///  10. RegisterAutoPacify & UnregisterAutoPacify (rule-based passive pacification with predicates & callbacks)
    /// </summary>
    public class ExampleCustomSkillMod : MonoBehaviour
    {
        public const string FrameworkModTitle = "CustomSkillFramework";

        // Always namespace your SkillIds (e.g., "YourModName.SkillName") to guarantee global uniqueness
        public const string ForagingSkillId = "ExampleMod.Foraging";
        public const string BeastLoreSkillId = "ExampleMod.BeastLore";
        public const string NecromancySkillId = "ExampleMod.Necromancy";

        private static Mod mod;

        [Invoke(StateManager.StateTypes.Start, 0)]
        public static void Init(InitParams initParams)
        {
            mod = initParams.Mod;

            var go = new GameObject("ExampleCustomSkillModHost");
            DontDestroyOnLoad(go);
            go.AddComponent<ExampleCustomSkillMod>();

            // 1. Register custom skills (standard, loot-excluded, and hidden/unlockable)
            RegisterForagingSkill();
            RegisterBeastLoreSkill();
            RegisterHiddenNecromancySkill();

            // 2. Attach additional standalone guild bindings & global training defaults
            ConfigureGuildBindingsAndTraining();

            // 3. Attach standalone custom & vanilla event triggers
            RegisterStandaloneTriggers();

            // 4. Register declarative auto-pacify rules
            RegisterAutoPacifyRules();

            mod.IsReady = true;
        }
        #region Registering Skills
        // =====================================================================
        // 1. REGISTERING SKILLS (INLINE TRIGGERS, GUILDS, BOOKS & LOOT)
        // =====================================================================

        private static void RegisterForagingSkill()
        {
            var skillPayload = new Dictionary<string, object>
            {
                // Required unique ID & player-facing DisplayName
                { "SkillId", ForagingSkillId },
                { "DisplayName", "Foraging" },
                { "Description", "Ability to locate wild herbs, roots, and alchemical ingredients." },

                // Governing attribute ("Intelligence", DFCareer.Stats.Intelligence, or int)
                { "GoverningStat", DFCareer.Stats.Intelligence },

                // Advancement difficulty multiplier (1.0f = standard, >1.0f = slower, <1.0f = faster)
                { "AdvancementMultiplier", 1.0f },

                // Starting levels based on Custom Class Creation tier selection
                { "StartingValueMisc", (short)5 },
                { "StartingValueMinor", (short)15 },
                { "StartingValueMajor", (short)20 },
                { "StartingValuePrimary", (short)30 },

                // Allow "[Item] of Foraging" magic items to spawn in random loot & enemy corpses (default: true)
                { "AllowLootEnchantments", true },

                // Optional Ralzar's Skill Books integration (AllowSkillBook defaults to true)
                { "AllowSkillBook", true },
                { "BasicBookTitle", "Herbalist's Field Primer" },
                { "AdvancedBookTitle", "Compendium of Rare Flora" },
                { "IsMagicSkill", false },

                // Inline Event Triggers (see EventKeysReference.md for all 180+ built-in keys)
                {
                    "Triggers", new List<Dictionary<string, object>>
                    {
                        // Awards 3 + Round(incomingAmount * 1.0f) uses whenever an ingredient is collected
                        new Dictionary<string, object>
                        {
                            { "EventKey", "OnIngredientCollected" },
                            { "FlatAmount", 3 },
                            { "Multiplier", 1.0f }
                        },
                        // Awards 1 flat use per active in-game minute spent traveling in the wilderness
                        new Dictionary<string, object>
                        {
                            { "EventKey", "OnWildernessTravelMinute" },
                            { "FlatAmount", 1 },
                            { "Multiplier", 0.0f }
                        },
                        // Custom event key emitted by this mod via FireEvent("ExampleMod.RareHerbFound", qty)
                        new Dictionary<string, object>
                        {
                            { "EventKey", "ExampleMod.RareHerbFound" },
                            { "FlatAmount", 5 },
                            { "Multiplier", 1.0f }
                        }
                    }
                },

                // Inline Guild Bindings:
                // Use List<Dictionary<string, object>> when you want granular control over
                // AvailableForTraining vs. CountsForRank and per-guild overrides.
                {
                    "Guilds", new List<Dictionary<string, object>>
                    {
                        // Trainable at Mages Guild AND counts toward Mages Guild admission & rank promotions
                        new Dictionary<string, object>
                        {
                            { "GuildName", "Mages Guild" },
                            { "AvailableForTraining", true },
                            { "CountsForRank", true }
                        },
                        // Trainable at Fighters Guild, but does NOT count toward Fighters Guild rank or joining
                        new Dictionary<string, object>
                        {
                            { "GuildName", "Fighters Guild" },
                            { "AvailableForTraining", true },
                            { "CountsForRank", false },
                            { "TrainingMaxOverride", 60 } // Optional cap override (overrides default guild cap of 50)
                        },
                        // Counts toward Temple of Kynareth rank, even though temple NPCs don't train it
                        new Dictionary<string, object>
                        {
                            { "GuildName", "Kynareth" },
                            { "AvailableForTraining", false },
                            { "CountsForRank", true }
                        }
                    }
                }
            };

            ModManager.Instance.SendModMessage(
                FrameworkModTitle,
                "RegisterSkill",
                skillPayload,
                (message, data) =>
                {
                    bool success = data is bool b && b;
                    Debug.Log($"[ExampleCustomSkillMod] Registered '{ForagingSkillId}': {success}");
                }
            );
        }

        private static void RegisterBeastLoreSkill()
        {
            var beastLorePayload = new Dictionary<string, object>
            {
                { "SkillId", BeastLoreSkillId },
                { "DisplayName", "Beast Lore" },
                { "Description", "Knowledge of wild beasts, their behavior, and how to pacify them." },
                { "GoverningStat", "Personality" },
                { "AdvancementMultiplier", 1.2f },

                // Exclude this skill from random magic loot drops (still available at Mages Guild Item Maker)
                { "AllowLootEnchantments", false },

                // Shorthand string list: defaults BOTH AvailableForTraining = true and CountsForRank = true
                { "Guilds", new List<string> { "Julianus" } }
            };

            ModManager.Instance.SendModMessage(FrameworkModTitle, "RegisterSkill", beastLorePayload);
        }
        #endregion
        #region HIDDEN / LOCKED
        // =====================================================================
        // 2. HIDDEN / LOCKED SKILLS & EVENT-DRIVEN UNLOCK CONDITIONS
        // =====================================================================

        private static void RegisterHiddenNecromancySkill()
        {
            var necromancyPayload = new Dictionary<string, object>
            {
                { "SkillId", NecromancySkillId },
                { "DisplayName", "Necromancy" },
                { "Description", "Forbidden arts of binding souls and commanding the dead." },
                { "GoverningStat", DFCareer.Stats.Intelligence },
                { "AdvancementMultiplier", 1.3f },
                { "IsMagicSkill", true },

                // Hidden / Locked configuration:
                // Hidden from Character Creation, Character Sheet, Item Maker, Loot, and Books until unlocked.
                { "StartHidden", true },

                // UnlockConditionGroups: outer list = OR options; inner list = AND steps required together.
                // Here, Necromancy unlocks EITHER when:
                //   Option A: Player visits a witches' coven AND summons a Daedra, OR
                //   Option B: Player casts a spell at midnight (single-step group)
                {
                    "UnlockConditionGroups", new List<List<string>>
                    {
                        new List<string> { "OnWitchesCovenVisited", "OnDaedraSummoned" },
                        new List<string> { "ExampleMod.ForbiddenTomeRead" }
                    }
                },
                // You can also use shorthand UnlockEventKey = "EventA + EventB" or UnlockEventKeys (List<string>)
                { "UnlockMessage", "Forbidden knowledge awakens within you: %s unlocked!" },

                // Optional visibility & rejection behavior while still locked:
                { "ShowInGuildTrainingWhileHidden", true },
                { "LockedGuildTrainingMessage", "You haven't even learned the basics of %s to begin serious training." },
                { "AllowLootWhileHidden", false },
                { "AllowBookWhileHidden", false },

                {
                    "Guilds", new List<Dictionary<string, object>>
                    {
                        new Dictionary<string, object>
                        {
                            { "GuildName", "Mages Guild" },
                            { "AvailableForTraining", true },
                            { "CountsForRank", true }
                        }
                    }
                },
                {
                    "Triggers", new List<Dictionary<string, object>>
                    {
                        new Dictionary<string, object>
                        {
                            { "EventKey", "OnEnemyKilled:Undead" },
                            { "FlatAmount", 2 }
                        }
                    }
                }
            };

            ModManager.Instance.SendModMessage(FrameworkModTitle, "RegisterSkill", necromancyPayload);
        }

        /// <summary>
        /// Programmatically checks lock status or unlocks a hidden skill immediately.
        /// </summary>
        public static void ForceUnlockNecromancy(bool showNotification = true)
        {
            ModManager.Instance.SendModMessage(FrameworkModTitle, "IsSkillUnlocked", NecromancySkillId, (msg, data) =>
            {
                bool alreadyUnlocked = data is bool b && b;
                if (!alreadyUnlocked)
                {
                    ModManager.Instance.SendModMessage(
                        FrameworkModTitle,
                        "UnlockSkill",
                        new Dictionary<string, object>
                        {
                            { "SkillId", NecromancySkillId },
                            { "ShowNotification", showNotification }
                        }
                    );
                }
            });
        }

        #endregion
        #region Guild & Global Configs
        // =====================================================================
        // 3. STANDALONE GUILD BINDINGS & GLOBAL TRAINING CONFIGURATION
        // =====================================================================

        private static void ConfigureGuildBindingsAndTraining()
        {
            // Bind Beast Lore to Thieves Guild as training-only (AvailableForTraining = true, CountsForRank = false)
            var guildBinding = new Dictionary<string, object>
            {
                { "SkillId", BeastLoreSkillId },
                { "GuildName", "Thieves Guild" },
                { "AvailableForTraining", true },
                { "CountsForRank", false },
                { "TrainingMaxOverride", 65 },   // Max trainable skill level at this guild (-1 = guild default)
                { "TrainingPriceOverride", -1 }, // -1 = use vanilla guild training price
                { "HoursPassedOverride", 3.0f }, // Hours elapsed per training session
                { "FatigueCostOverride", 10 }    // Fatigue drained per training session
            };

            ModManager.Instance.SendModMessage(FrameworkModTitle, "RegisterGuildSkill", guildBinding);

            // Optional: Configure global fallback defaults across all custom guild skills
            var globalTrainingDefaults = new Dictionary<string, object>
            {
                { "GlobalPriceMultiplier", 1.0f },
                { "GlobalTrainingMax", 50 },
                { "TrainingHours", 3.0f },
                { "BaseGoldCostPerLevel", 10 },
                { "MinTallyAmount", 10 },
                { "MaxTallyAmount", 20 }
            };
            ModManager.Instance.SendModMessage(FrameworkModTitle, "SetTrainingConfig", globalTrainingDefaults);
        }
        #endregion
        #region Event Triggers
        // =====================================================================
        // 4. STANDALONE EVENT TRIGGERS (CUSTOM & VANILLA) & CUSTOM EVENTS
        // =====================================================================

        private static void RegisterStandaloneTriggers()
        {
            // Award Beast Lore uses whenever the player kills or pacifies an Animals-group enemy
            ModManager.Instance.SendModMessage(FrameworkModTitle, "RegisterTrigger", new Dictionary<string, object>
            {
                { "SkillId", BeastLoreSkillId },
                { "EventKey", "OnEnemyKilled:Animals" },
                { "FlatAmount", 2 }
            });

            ModManager.Instance.SendModMessage(FrameworkModTitle, "RegisterTrigger", new Dictionary<string, object>
            {
                { "SkillId", BeastLoreSkillId },
                { "EventKey", "OnEnemyPacified:Animals" },
                { "FlatAmount", 4 }
            });

            // Custom skills can also subscribe to custom-material combat events ("OnMaterialHit", "OnMaterialHit:<MaterialId>", "OnMaterialKill")
            ModManager.Instance.SendModMessage(FrameworkModTitle, "RegisterTrigger", new Dictionary<string, object>
            {
                { "SkillId", BeastLoreSkillId },
                { "EventKey", "OnMaterialHit:ExoticMaterials.Daedrabane" },
                { "FlatAmount", 1 }
            });

            // You can also bind built-in or custom events to VANILLA Daggerfall skills!
            ModManager.Instance.SendModMessage(FrameworkModTitle, "RegisterVanillaTrigger", new Dictionary<string, object>
            {
                { "VanillaSkill", DFCareer.Skills.Medical },
                { "EventKey", "OnWildernessIngredientCollected" },
                { "FlatAmount", 1 }
            });
        }

        public static void UnregisterExampleTriggers()
        {
            // Unbind a single trigger from a custom skill
            ModManager.Instance.SendModMessage(
                FrameworkModTitle,
                "UnregisterTrigger",
                new object[] { BeastLoreSkillId, "OnEnemyKilled:Animals" }
            );

            // Or unbind ALL triggers for a custom or vanilla skill at once
            ModManager.Instance.SendModMessage(FrameworkModTitle, "UnregisterAllTriggersForSkill", BeastLoreSkillId);
            ModManager.Instance.SendModMessage(FrameworkModTitle, "UnregisterAllTriggersForVanillaSkill", DFCareer.Skills.Medical);
        }

        /// <summary>
        /// Emit a custom event key whenever your mod's custom gameplay action happens.
        /// Any skill subscribed to "ExampleMod.RareHerbFound" receives FlatAmount + Round(quantityFound * Multiplier) uses.
        /// </summary>
        public static void NotifyRareHerbFound(short quantityFound = 1)
        {
            ModManager.Instance.SendModMessage(
                FrameworkModTitle,
                "FireEvent",
                new object[] { "ExampleMod.RareHerbFound", quantityFound }
            );
        }
        #endregion
        #region Tallying Queries & Character Creation
        // =====================================================================
        // 5. DIRECT TALLYING, QUERIES & CHARACTER CREATION BONUSES
        // =====================================================================

        /// <summary>
        /// Directly adds raw skill uses without needing an event trigger (ignored while skill is locked).
        /// </summary>
        public static void AwardDirectForagingUses(short uses)
        {
            ModManager.Instance.SendModMessage(
                FrameworkModTitle,
                "TallySkill",
                new object[] { ForagingSkillId, uses }
            );
        }

        /// <summary>
        /// Applies a starting level delta during or right after character creation (e.g., for race/background mods).
        /// </summary>
        public static void ApplyRacialForagingBonus(short bonusDelta = 5)
        {
            ModManager.Instance.SendModMessage(
                FrameworkModTitle,
                "ApplyCreationSkillBonus",
                new Dictionary<string, object>
                {
                    { "SkillId", ForagingSkillId },
                    { "Amount", bonusDelta }
                }
            );

            // Query any staged custom skill tier selections during character creation
            ModManager.Instance.SendModMessage(FrameworkModTitle, "GetPendingCreationSkills", null, (msg, data) =>
            {
                if (data is Dictionary<string, int> pendingTiers)
                    Debug.Log($"[ExampleCustomSkillMod] Pending creation custom skills: {pendingTiers.Count}");
            });
        }

        /// <summary>
        /// Queries permanent base level, live modified level, and character creation tier.
        /// </summary>
        public static void QueryForagingStats()
        {
            ModManager.Instance.SendModMessage(FrameworkModTitle, "GetSkillLevel", ForagingSkillId, (msg, data) =>
            {
                short baseLevel = data is short s ? s : (short)0;
                Debug.Log($"[ExampleCustomSkillMod] Foraging Base Level: {baseLevel}%");
            });

            ModManager.Instance.SendModMessage(FrameworkModTitle, "GetLiveSkillLevel", ForagingSkillId, (msg, data) =>
            {
                short liveLevel = data is short s ? s : (short)0;
                Debug.Log($"[ExampleCustomSkillMod] Foraging Live Level (with buffs/debuffs): {liveLevel}%");
            });

            ModManager.Instance.SendModMessage(FrameworkModTitle, "GetSkillTier", ForagingSkillId, (msg, data) =>
            {
                // 0 = Miscellaneous, 1 = Minor, 2 = Major, 3 = Primary
                int tier = data is int t ? t : 0;
                Debug.Log($"[ExampleCustomSkillMod] Foraging Tier: {tier}");
            });
        }
        #endregion
        #region Live Fortify / Drains
        // =====================================================================
        // 6. LIVE FORTIFY / DRAIN MODIFIERS (TIMED & PERMANENT)
        // =====================================================================

        /// <summary>
        /// Applies a named fortify (+) or drain (-) modifier.
        /// Passing DurationSeconds = 0 makes the modifier persistent until RemoveSkillModifier is called.
        /// </summary>
        public static void ApplyForagingPotionBuff(int bonusAmount, uint durationWorldSeconds)
        {
            var buffPayload = new Dictionary<string, object>
            {
                { "SkillId", ForagingSkillId },
                { "SourceId", "ExampleMod.ForagingPotion" },
                { "Amount", bonusAmount },
                { "DurationSeconds", durationWorldSeconds }
            };
            ModManager.Instance.SendModMessage(FrameworkModTitle, "ModifySkill", buffPayload);
        }

        public static void ClearForagingPotionBuff()
        {
            ModManager.Instance.SendModMessage(
                FrameworkModTitle,
                "RemoveSkillModifier",
                new object[] { ForagingSkillId, "ExampleMod.ForagingPotion" }
            );
        }
        #endregion
        #region Vanilla-Parity
        // =====================================================================
        // 7. VANILLA-PARITY D100 SKILL CHECKS
        // =====================================================================

        /// <summary>
        /// Executes a D100 skill check factoring in live skill, difficulty, governing stat, Luck, and fatigue,
        /// and automatically awards TallyOnSuccess or TallyOnFail uses.
        /// </summary>
        public static void AttemptHarvestRareHerb(int difficulty)
        {
            var checkPayload = new Dictionary<string, object>
            {
                { "SkillId", ForagingSkillId },
                { "Difficulty", difficulty },
                { "TallyOnSuccess", (short)4 },
                { "TallyOnFail", (short)1 },
                { "IncludeStats", true }
            };

            ModManager.Instance.SendModMessage(
                FrameworkModTitle,
                "RollSkillCheck",
                checkPayload,
                (message, data) =>
                {
                    if (data is Dictionary<string, object> result)
                    {
                        bool success = (bool)result["Success"];
                        int roll = (int)result["Roll"];
                        int chance = (int)result["Chance"];
                        short effectiveSkill = (short)result["EffectiveSkill"];
                        Debug.Log($"[ExampleCustomSkillMod] Harvest check: roll={roll} vs {chance}% (Live={effectiveSkill}%) -> {success}");
                    }
                }
            );
        }

        #endregion
        #region Magic & Skill books
        // =====================================================================
        // 8. MAGIC ITEM ENCHANTING, RANDOM LOOT & SKILL BOOKS
        // =====================================================================

        /// <summary>
        /// Attaches "Enhances skill Foraging" (+Amount) to an existing item and queries its custom enchantments.
        /// </summary>
        public static void EnchantAndInspectItem(DaggerfallUnityItem item, int fortifyAmount = 15)
        {
            if (item == null)
                return;

            ModManager.Instance.SendModMessage(FrameworkModTitle, "EnchantItem", new Dictionary<string, object>
            {
                { "Item", item },
                { "SkillId", ForagingSkillId },
                { "Amount", fortifyAmount }
            });

            ModManager.Instance.SendModMessage(FrameworkModTitle, "GetItemEnchantments", item, (msg, data) =>
            {
                if (data is List<Dictionary<string, object>> enchantments)
                    Debug.Log($"[ExampleCustomSkillMod] Item '{item.LongName}' has {enchantments.Count} custom skill enchantment(s).");
            });
        }

        /// <summary>
        /// Generates a standalone magic item ("Amulet of Foraging", etc.) and rolls custom magic items into a loot pile.
        /// </summary>
        public static void GrantMagicItemAndRollLoot(PlayerEntity player, ItemCollection lootCollection)
        {
            if (player != null)
            {
                ModManager.Instance.SendModMessage(
                    FrameworkModTitle,
                    "CreateCustomSkillMagicItem",
                    new Dictionary<string, object>
                    {
                        { "SkillId", ForagingSkillId },
                        { "Amount", 15 }
                    },
                    (msg, data) =>
                    {
                        if (data is DaggerfallUnityItem magicItem)
                            player.Items.AddItem(magicItem);
                    }
                );
            }

            if (lootCollection != null)
            {
                // Converts regular magic items in lootCollection at vanilla probability parity
                ModManager.Instance.SendModMessage(FrameworkModTitle, "RollCustomSkillLoot", lootCollection);
            }
        }

        /// <summary>
        /// Registers or updates skill book titles and creates a Basic or Advanced Custom Skill Book
        /// when Ralzar's Skill Books mod is active.
        /// </summary>
        public static void GrantCustomSkillBook(PlayerEntity player, bool isAdvanced = false)
        {
            // Optional standalone book title registration (if not already set in RegisterSkill)
            ModManager.Instance.SendModMessage(
                FrameworkModTitle,
                "RegisterSkillBook",
                new Dictionary<string, object>
                {
                    { "SkillId", ForagingSkillId },
                    { "BasicBookTitle", "Herbalist's Field Primer" },
                    { "AdvancedBookTitle", "Compendium of Rare Flora" }
                }
            );

            if (player == null)
                return;

            ModManager.Instance.SendModMessage(
                FrameworkModTitle,
                "CreateCustomSkillBook",
                new Dictionary<string, object>
                {
                    { "SkillId", ForagingSkillId },
                    { "IsAdvanced", isAdvanced }
                },
                (msg, data) =>
                {
                    if (data is DaggerfallUnityItem bookItem)
                        player.Items.AddItem(bookItem);
                }
            );
        }
        #endregion
        #region Auto-Pacify Rules
        // =====================================================================
        // 9. DECLARATIVE AUTO-PACIFY RULES
        // =====================================================================

        private static void RegisterAutoPacifyRules()
        {
            // Valid RegisterAutoPacify dictionary keys:
            //   "RuleId"                  (string)
            //   "SkillId"                 (string — custom skill ID) or "VanillaSkill" (DFCareer.Skills / string / int)
            //   "TargetKind"              ("MonsterGroup", "EnemyId", "CareerIndex", or "EntityType")
            //   "MonsterGroupName"        (string — e.g. "Animals", "Undead", "Daedra", "Humanoid")
            //   "EnemyId"                 (int — MobileTypes value when TargetKind = "EnemyId")
            //   "CareerIndices"           (IEnumerable<int>)
            //   "EntityTypes"             (IEnumerable<EntityTypes | string | int>)
            //   "MinSkillLevel"           (int, default: 0)
            //   "BaseChance"              (int, default: 0)
            //   "ChancePerSkillPoint"     (float, default: 1.0f)
            //   "Difficulty"              (int, default: 0)
            //   "UseSkillCheckRoll"       (bool, default: false)
            //   "TallyOnSuccess"          (short, default: 3)
            //   "TallyOnFail"             (short, default: 1)
            //   "RequirePlayerNotAttacked"(bool, default: true)
            //   "SuccessMessage"          (string — supports %s enemy name placeholder)
            //   "EnabledPredicate"        (Func<bool>)
            //   "CanPacifyPredicate"      (Func<PlayerEntity, EnemyEntity, bool>)
            //   "CustomRollFormula"       (Func<PlayerEntity, EnemyEntity, short, bool>)
            var pacifyRule = new Dictionary<string, object>
            {
                { "RuleId", "ExampleMod.BeastPacify" },
                { "SkillId", BeastLoreSkillId },
                { "TargetKind", "MonsterGroup" },
                { "MonsterGroupName", "Animals" },
                { "MinSkillLevel", 35 },
                { "UseSkillCheckRoll", true },
                { "Difficulty", 0 },
                { "TallyOnSuccess", (short)3 },
                { "TallyOnFail", (short)1 },
                { "RequirePlayerNotAttacked", true },
                { "SuccessMessage", "You calm the %s." },
                {
                    "CanPacifyPredicate", (Func<PlayerEntity, EnemyEntity, bool>)((player, enemy) =>
                    {
                        return enemy != null && enemy.CurrentHealth > 0;
                    })
                }
            };

            ModManager.Instance.SendModMessage(FrameworkModTitle, "RegisterAutoPacify", pacifyRule);
        }

        public static void UnregisterBeastPacifyRule()
        {
            ModManager.Instance.SendModMessage(FrameworkModTitle, "UnregisterAutoPacify", "ExampleMod.BeastPacify");
        }
    }
}
        #endregion