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
    /// Comprehensive, zero-dependency reference template demonstrating every feature of CustomSkillFramework (v1.1).
    ///
    /// Notice this mod requires NO compile-time .dll reference to CustomSkillFramework—all communication
    /// happens through Daggerfall Unity's built-in ModManager.Instance.SendModMessage(...) API.
    ///
    /// Covered Features:
    ///   1. RegisterSkill (inline Triggers, mixed Guilds with AvailableForTraining vs. CountsForRank, AllowLootEnchantments)
    ///   2. RegisterTrigger & FireEvent (built-in event keys + custom mod event keys)
    ///   3. RegisterGuildSkill & SetTrainingConfig (standalone guild bindings, training-only vs. rank-only, per-guild overrides)
    ///   4. TallySkill, GetSkillLevel, GetLiveSkillLevel, GetSkillTier
    ///   5. ModifySkill & RemoveSkillModifier (timed & permanent fortify/drain modifiers)
    ///   6. RollSkillCheck (vanilla-parity D100 checks with stat/Luck/fatigue bonuses and auto-XP)
    ///   7. EnchantItem, GetItemEnchantments, CreateCustomSkillMagicItem, RollCustomSkillLoot
    ///   8. RegisterAutoPacify & UnregisterAutoPacify (rule-based passive pacification with predicates & callbacks)
    /// </summary>
    public class ExampleCustomSkillMod : MonoBehaviour
    {
        public const string FrameworkModTitle = "CustomSkillFramework";

        // Always namespace your SkillIds (e.g., "YourModName.SkillName") to guarantee global uniqueness
        public const string ForagingSkillId = "ExampleMod.Foraging";
        public const string BeastLoreSkillId = "ExampleMod.BeastLore";

        private static Mod mod;

        [Invoke(StateManager.StateTypes.Start, 0)]
        public static void Init(InitParams initParams)
        {
            mod = initParams.Mod;

            var go = new GameObject("ExampleCustomSkillModHost");
            DontDestroyOnLoad(go);
            go.AddComponent<ExampleCustomSkillMod>();

            // 1. Register custom skills (including inline triggers and guild bindings)
            RegisterForagingSkill();
            RegisterBeastLoreSkill();

            // 2. Attach additional standalone guild bindings & global training defaults
            ConfigureGuildBindingsAndTraining();

            // 3. Attach additional standalone event triggers
            RegisterStandaloneTriggers();

            // 4. Register declarative auto-pacify rules
            RegisterAutoPacifyRules();

            mod.IsReady = true;
        }

        // =====================================================================
        // 1. REGISTERING SKILLS (INLINE TRIGGERS, GUILDS & LOOT OPT-IN/OUT)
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

                // Inline Event Triggers (see EventKeysReference.md for all 137 built-in keys)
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
                        // Awards 2 flat uses per hour spent traveling in the wilderness
                        new Dictionary<string, object>
                        {
                            { "EventKey", "OnWildernessTravelHour" },
                            { "FlatAmount", 2 },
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
                            { "TrainingMax", 60 } // Optional cap override (overrides default guild cap of 50)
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

        // =====================================================================
        // 2. STANDALONE GUILD BINDINGS & GLOBAL TRAINING CONFIGURATION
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
                { "TrainingMax", 65 },       // Max trainable skill level at this guild (-1 = guild default)
                { "TrainingPrice", -1 },     // -1 = use vanilla guild training price
                { "HoursPassed", 3.0f },     // Hours elapsed per training session
                { "FatigueCost", 10 },       // Fatigue drained per training session
                { "MinTally", 10 },          // Minimum raw XP uses granted per session
                { "MaxTally", 20 }           // Maximum raw XP uses granted per session
            };

            ModManager.Instance.SendModMessage(FrameworkModTitle, "RegisterGuildSkill", guildBinding);

            // Optional: Configure global fallback defaults across all custom guild skills
            var globalTrainingDefaults = new Dictionary<string, object>
            {
                { "PriceMultiplier", 1.0f },
                { "HoursPassed", 3.0f },
                { "FatigueCost", 10 },
                { "MinTally", 10 },
                { "MaxTally", 20 }
            };
            ModManager.Instance.SendModMessage(FrameworkModTitle, "SetTrainingConfig", globalTrainingDefaults);
        }
        // =====================================================================
        // 3. STANDALONE EVENT TRIGGERS & CUSTOM EVENTS
        // =====================================================================
        private static void RegisterStandaloneTriggers()
        {
            // Award Beast Lore uses whenever the player kills or pacifies an animal-group enemy
            ModManager.Instance.SendModMessage(FrameworkModTitle, "RegisterTrigger", new Dictionary<string, object>
            {
                { "SkillId", BeastLoreSkillId },
                { "EventKey", "OnEnemyKilled:Animal" },
                { "FlatAmount", 2 }
                });
            ModManager.Instance.SendModMessage(FrameworkModTitle, "RegisterTrigger", new Dictionary<string, object>
            {
                { "SkillId", BeastLoreSkillId },
                { "EventKey", "OnEnemyPacified:Animal" },
                { "FlatAmount", 4 }
            });
        }
        /// 
        /// Emit a custom event key whenever your mod's custom gameplay action happens.
        /// Any skill subscribed to "ExampleMod.RareHerbFound" receives FlatAmount + Round(quantityFound * Multiplier) uses.
        /// 
        public static void NotifyRareHerbFound(short quantityFound = 1)
        {
            ModManager.Instance.SendModMessage(
            FrameworkModTitle,
            "FireEvent",
            new object[] { "ExampleMod.RareHerbFound", quantityFound }
            );
        }
        // =====================================================================
        // 4. DIRECT TALLYING & QUERIES (LEVEL, LIVE LEVEL, TIER)
        // =====================================================================
        /// 
        /// Directly adds raw skill uses without needing an event trigger.
        /// 
        public static void AwardDirectForagingUses(short uses)
        {
            ModManager.Instance.SendModMessage(
            FrameworkModTitle,
            "TallySkill",
            new object[] { ForagingSkillId, uses }
            );
        }
        /// 
        /// Queries permanent base level, live modified level, and character creation tier.
        /// 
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
        // =====================================================================
        // 5. LIVE FORTIFY / DRAIN MODIFIERS (TIMED & PERMANENT)
        // =====================================================================
        /// 
        /// Applies a named fortify (+) or drain (-) modifier.
        /// Passing DurationSeconds = 0 makes the modifier persistent until RemoveSkillModifier is called.
        /// 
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
        // =====================================================================
        // 6. VANILLA-PARITY D100 SKILL CHECKS
        // =====================================================================
        /// 
        /// Executes a D100 skill check factoring in live skill, difficulty, governing stat, Luck, and fatigue,
        /// and automatically awards TallyOnSuccess or TallyOnFail uses.
        /// 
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
        // =====================================================================
        // 7. MAGIC ITEM ENCHANTING & RANDOM LOOT GENERATION
        // =====================================================================
        /// 
        /// Attaches "Enhances skill Foraging" (+Amount) to an existing item and queries its custom enchantments.
        /// 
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
        /// 
        /// Generates a standalone magic item ("Amulet of Foraging", etc.) and rolls custom magic items into a loot pile.
        /// 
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
        // =====================================================================
        // 8. DECLARATIVE AUTO-PACIFY RULES
        // =====================================================================
        private static void RegisterAutoPacifyRules()
        {
            // Valid RegisterAutoPacify dictionary keys:
            //   "RuleId"             (string)
            //   "SkillId"            (string — custom skill ID) or "VanillaSkill" (DFCareer.Skills / string)
            //   "EnemyGroups"        (IEnumerable<DFCareer.EnemyGroups | string | int>)
            //   "MobileTypes"        (IEnumerable)
            //   "CareerIndices"      (IEnumerable)
            //   "EntityTypes"        (IEnumerable<EntityTypes | string | int>)
            //   "ExcludeMobileIds"   (IEnumerable)
            //   "TallyOnSuccess"     (short, default: 3)
            //   "TallyOnFail"        (short, default: 1)
            //   "ShowHudMessage"     (bool, default: true)
            //   "EnabledPredicate"   (Func)
            //   "CanPacifyPredicate" (Func<PlayerEntity, EnemyEntity, bool>)
            //   "CustomRollFormula"  (Func<PlayerEntity, EnemyEntity, short, bool>)
            //   "OnPacifiedCallback" (Action<EnemyEntity, string>)
            var pacifyRule = new Dictionary<string, object>
            {
                { "RuleId", "ExampleMod.BeastPacify" },
                { "SkillId", BeastLoreSkillId },
                { "EnemyGroups", new string[] { "Animal" } },
                { "TallyOnSuccess", (short)3 },
                { "TallyOnFail", (short)1 },
                { "ShowHudMessage", true },
                {
                    "CanPacifyPredicate", (Func<PlayerEntity, EnemyEntity, bool>)((player, enemy) =>
                    {
                    // Example condition: require at least 35 live Beast Lore before attempting auto-pacify
                        short liveSkill = 0;
                        ModManager.Instance.SendModMessage(FrameworkModTitle, "GetLiveSkillLevel", BeastLoreSkillId, (m, d) =>
                        {
                            if (d is short s) liveSkill = s;
                        });
                    return liveSkill >= 35;
                    })
                },
                {
                    "OnPacifiedCallback", (Action<EnemyEntity, string>)((enemy, skillId) =>
                    {
                        Debug.Log($"[ExampleCustomSkillMod] Auto-pacified '{enemy.Name}' using '{skillId}'.");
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
