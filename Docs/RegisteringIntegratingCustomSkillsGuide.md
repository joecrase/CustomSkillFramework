# CustomSkillFramework (v1.3) — Registering & Integrating Custom Skills Guide

Third-party Daggerfall Unity mods register custom skills via `ModManager.Instance.SendModMessage(...)` with **zero `.dll` dependencies**. A single `"RegisterSkill"` message defines your skill's stats, starting values, hidden/unlockable rules, loot eligibility, Skill Books configuration, event triggers, and guild training/rank bindings in one call—and additional `ModMessage` endpoints allow runtime unlocks, creation bonuses, modifiers, skill checks, custom enchanting, magic loot rolling, standalone Skill Book configuration, vanilla skill triggers, and declarative auto-pacification.

---

## 1. Timing & Lifecycle

* Call `"RegisterSkill"` inside your mod's `[Invoke(StateManager.StateTypes.Start, 0)]` initialization method (or any time before the player starts a New Game or loads a save).
* Make sure `CustomSkillFramework` is loaded **before** your mod in the Daggerfall Unity mod load order (or declare `"customskillframework"` as a dependency in your `.dfmod.json`).
* Registered skills automatically integrate into:
  * **Custom Class Creation** (Primary, Major, and Minor slots when unlocked, with automatic Miscellaneous restoration for placeholder vanilla skills and support for `ApplyCreationSkillBonus`)
  * **Character Sheet (`F5`)** (with Viewable Skill Progress & The Penwick Papers compatibility)
  * **6-Hour & Rest Advancement** (including Reflexes scaling, 95% mastery cap, 100% Primary Master popup/fanfare, and character level-up contribution)
  * **Hidden / Unlockable Progression** (optional `StartHidden` skills unlocked dynamically via single events, OR lists, or multi-step AND condition groups)
  * **Guild Training, Admission & Rank Advancement** (including Training Service Overhaul & RoleplayRealism Refined Training compatibility, plus optional locked training messages)
  * **Mages Guild Item Maker & Random Magic Loot** (when unlocked or `AllowLootWhileHidden = true`, unless `AllowLootEnchantments = false`)
  * **Skill Books** (when Ralzar's **Skill Books** mod is active and unlocked or `AllowBookWhileHidden = true`, unless `AllowSkillBook = false`)
  * **Save/Load Persistence** (automatic per-save serialization of levels, uses, tiers, unlock states, partial unlock progress, enchantments, and custom books)

---

## 2. Complete `RegisterSkill` Payload Schema

Send a `Dictionary<string, object>` to target mod **`"CustomSkillFramework"`** with message **`"RegisterSkill"`**:

| Key | Type | Required? | Default | Description |
| :--- | :--- | :--- | :--- | :--- |
| **`SkillId`** | `string` | **Yes** | — | Unique internal ID (e.g. `"MyMod.Foraging"`). Case-insensitive; must be unique across all loaded mods. |
| **`DisplayName`** | `string` | Recommended | `SkillId` | Player-facing name shown on the Character Sheet, class creation, HUD alerts, Guild Trainers, and Item Maker. Must be unique across loaded mods. |
| **`Description`** | `string` | Optional | `""` | Short summary shown when clicking the skill on the Character Sheet. |
| **`GoverningStat`** | `string` or `DFCareer.Stats` or `int` | Optional | `"Intelligence"` | Governing attribute (`Strength`, `Intelligence`, `Willpower`, `Agility`, `Endurance`, `Personality`, `Speed`, `Luck`). Used for Character Sheet display, `RollSkillCheck` bonuses, and Penwick Papers' Governing Attributes curve. |
| **`AdvancementMultiplier`** | `float` | Optional | `1.0f` | Difficulty multiplier (`1.0f` = standard, `1.5f`–`3.0f` = slower to level, `0.5f` = faster to level). |
| **`StartingValueMisc`** | `short` | Optional | `5` | Starting level (`1–100`) if the skill is not chosen during Custom Class Creation. |
| **`StartingValueMinor`** | `short` | Optional | `15` | Starting level (`1–100`) if chosen as a **Minor** skill. |
| **`StartingValueMajor`** | `short` | Optional | `20` | Starting level (`1–100`) if chosen as a **Major** skill. |
| **`StartingValuePrimary`** | `short` | Optional | `30` | Starting level (`1–100`) if chosen as a **Primary** skill. |
| **`AllowLootEnchantments`** | `bool` | Optional | `true` | Whether `"[Item] of [DisplayName]"` magic items can appear in random tabled loot and enemy corpses (`false` excludes the skill from random loot while keeping manual Item Maker enchanting enabled). |
| **`AllowSkillBook`** | `bool` | Optional | `true` | Whether Basic and Advanced skill books can be generated for this skill when the **Skill Books** mod is active. |
| **`BasicBookTitle`** | `string` | Optional | `"Fundamentals of [DisplayName]"` | Custom title for this skill's Basic Skill Book. |
| **`AdvancedBookTitle`** | `string` | Optional | `"Advanced Treatise on [DisplayName]"` | Custom title for this skill's Advanced Skill Book. |
| **`IsMagicSkill`** | `bool` | Optional | `false` | If `true`, skill books enforce magic study gates (`INT >= 50` Basic / `>= 70` Advanced, `Magicka > MaxMagicka / 4`, drains `MaxMagicka / 4` on read) and the skill can gain bonus XP when reading vanilla *Tomes/Tablets of Arcane Knowledge*. |
| **`StartHidden`** | `bool` | Optional | `false` | If `true`, the skill starts locked/hidden (hidden from Character Creation, Character Sheet, Item Maker, Loot, and Books until unlocked). |
| **`UnlockEventKey`** | `string` | Optional | `null` | Shorthand unlock condition: single event key (`"OnDaedraSummoned"`), OR comma-separated list (`"EventA,EventB"`), or `+` AND expression (`"EventA + EventB"`). |
| **`UnlockEventKeys`** | `List<string>` | Optional | `null` | List of alternative unlock conditions (OR across entries; each entry may also contain `+` AND steps). |
| **`UnlockConditionGroups`** | `List<List<string>>` | Optional | `null` | Explicit OR-of-AND condition groups: unlocks as soon as **any** inner list has had **all** of its event keys satisfied. |
| **`UnlockMessage`** | `string` | Optional | `"You have unlocked a new skill: %s!"` | HUD text displayed when unlocked (`%s` is replaced with `DisplayName`; set to `""` to suppress). |
| **`ShowInGuildTrainingWhileHidden`** | `bool` | Optional | `false` | If `true`, the skill still appears in bound guild training lists while locked, showing `LockedGuildTrainingMessage` instead of training. |
| **`LockedGuildTrainingMessage`** | `string` | Optional | `"You haven't even learned the basics of %s to begin serious training."` | Message shown if a player selects a locked skill in guild training when `ShowInGuildTrainingWhileHidden = true` (`%s` = `DisplayName`). |
| **`AllowLootWhileHidden`** | `bool` | Optional | `false` | If `true`, magic items for this skill can drop in random loot even before the skill is unlocked. |
| **`AllowBookWhileHidden`** | `bool` | Optional | `false` | If `true`, Skill Books for this skill can spawn/generate even before the skill is unlocked (useful for unlocking a skill by reading its book!). |
| **`Triggers`** | `List<Dictionary<string, object>>` | Optional | `null` | Inline list of event trigger bindings (`EventKey`, `FlatAmount`, `Multiplier`). See **`EventKeysReference.md`**. |
| **`Guilds`** | `List<string>` or `List<Dictionary<string, object>>` | Optional | `null` | Inline list of guild names (both training and rank enabled) or detailed guild binding dictionaries (see Section 6). |

---

## 3. Minimal Registration Example

If you only want to register a skill and drive its progression manually via `TallySkill` or `RollSkillCheck`:

```csharp
var minimalPayload = new Dictionary<string, object>
{
    { "SkillId", "MyMod.Lockcraft" },
    { "DisplayName", "Lockcraft" },
    { "GoverningStat", "Agility" }
};

ModManager.Instance.SendModMessage(
    "CustomSkillFramework",
    "RegisterSkill",
    minimalPayload,
    (message, data) =>
    {
        bool success = data is bool b && b;
        Debug.Log($"[MyMod] Lockcraft registered: {success}");
    }
);
```

---

## 4. Full-Featured Registration Example (Triggers, Guilds, Loot & Skill Books)

You can configure starting values, loot eligibility, custom Skill Book titles, multiple built-in/custom event triggers, and granular guild training/rank rules in a single dictionary:

```csharp
var fullPayload = new Dictionary<string, object>
{
    { "SkillId", "SurvivalMod.Bushcraft" },
    { "DisplayName", "Bushcraft" },
    { "Description", "Wilderness survival, shelter building, and foraging in harsh climates." },
    { "GoverningStat", "Endurance" },
    { "AdvancementMultiplier", 1.2f },
    { "StartingValueMisc", (short)5 },
    { "StartingValueMinor", (short)15 },
    { "StartingValueMajor", (short)22 },
    { "StartingValuePrimary", (short)32 },
    { "AllowLootEnchantments", true },

    // Optional Skill Books customization (defaults to AllowSkillBook = true with auto-generated titles)
    { "AllowSkillBook", true },
    { "BasicBookTitle", "The Woodsman's Field Primer" },
    { "AdvancedBookTitle", "Mastering the Untamed Wilds" },
    { "IsMagicSkill", false },

    // Inline Event Triggers (built-in keys + your mod's custom event keys)
    {
        "Triggers", new List<Dictionary<string, object>>
        {
            new Dictionary<string, object>
            {
                { "EventKey", "OnWildernessTravelMinute" },
                { "FlatAmount", 1 },
                { "Multiplier", 0.0f } // Awards 1 flat use per active wilderness travel minute
            },
            new Dictionary<string, object>
            {
                { "EventKey", "OnIngredientCollected" },
                { "FlatAmount", 2 }
            },
            new Dictionary<string, object>
            {
                { "EventKey", "SurvivalMod.CampfireLit" },
                { "FlatAmount", 4 }
            }
        }
    },

    // Inline Guild Bindings (supports List<string> shorthand OR List<Dictionary<string, object>>)
    {
        "Guilds", new List<Dictionary<string, object>>
        {
            // Both trainable AND counts toward Fighters Guild admission & rank promotions
            new Dictionary<string, object>
            {
                { "GuildName", "Fighters Guild" },
                { "AvailableForTraining", true },
                { "CountsForRank", true },
                { "TrainingMaxOverride", 65 },     // Optional cap override (-1 = guild/global default)
                { "TrainingPriceOverride", -1 },   // -1 = use vanilla/TSO/R&R guild pricing
                { "HoursPassedOverride", 3 }       // -1 = use global TrainingHours default
            },
            // Trainable at Mages Guild, but does NOT count toward Mages Guild rank or joining
            new Dictionary<string, object>
            {
                { "GuildName", "Mages Guild" },
                { "AvailableForTraining", true },
                { "CountsForRank", false }
            },
            // Counts toward Temple of Kynareth rank, even though temple NPCs do not train it
            new Dictionary<string, object>
            {
                { "GuildName", "Kynareth" },
                { "AvailableForTraining", false },
                { "CountsForRank", true }
            }
        }
    }
};

ModManager.Instance.SendModMessage("CustomSkillFramework", "RegisterSkill", fullPayload);
```

---

## 5. Hidden / Locked Skills & Event-Driven Unlocks (`StartHidden`, `UnlockSkill`, `IsSkillUnlocked`)

Setting `"StartHidden", true` registers a skill in a locked state:
* **While Locked:** The skill is hidden from Custom Class Creation, Character Sheet dialogs, Item Maker, random magic loot (unless `AllowLootWhileHidden = true`), and Skill Books (unless `AllowBookWhileHidden = true`). `TallySkill` and event triggers will not award uses until unlocked.
* **Guild Training Preview (Optional):** If `ShowInGuildTrainingWhileHidden = true`, the skill still appears in bound guild trainer lists; clicking it displays `LockedGuildTrainingMessage` instead of training.
* **How Unlock Conditions Work:**
  * Provide `"UnlockEventKey"`, `"UnlockEventKeys"`, and/or `"UnlockConditionGroups"`.
  * Each group is a list of event keys that must **all** fire at least once during the save (`AND`). Providing multiple groups creates alternative unlock paths (`OR`).
  * When unlocked, CSF persists the unlocked state in save data, displays `UnlockMessage`, and emits `OnSkillUnlocked` and `OnSkillUnlocked:<SkillId>` (allowing chained skill unlocks!).
  * If a hidden skill is registered with **no** unlock event keys (`UnlockConditionGroups` empty), it can still be unlocked programmatically at any time via **`"UnlockSkill"`**.

```csharp
// Example: Hidden skill unlocked either by (Witches Coven + Daedra Summoned) OR reading a forbidden tome
ModManager.Instance.SendModMessage("CustomSkillFramework", "RegisterSkill", new Dictionary<string, object>
{
    { "SkillId", "NecromancyMod.Necromancy" },
    { "DisplayName", "Necromancy" },
    { "GoverningStat", "Intelligence" },
    { "IsMagicSkill", true },
    { "StartHidden", true },
    {
        "UnlockConditionGroups", new List<List<string>>
        {
            new List<string> { "OnWitchesCovenVisited", "OnDaedraSummoned" },
            new List<string> { "NecromancyMod.ForbiddenTomeRead" }
        }
    },
    { "UnlockMessage", "Dark knowledge awakens within you: %s unlocked!" },
    { "ShowInGuildTrainingWhileHidden", true },
    { "LockedGuildTrainingMessage", "You haven't even learned the basics of %s to begin serious training." },
    { "Guilds", new List<string> { "Mages Guild" } }
});

// Query lock state or unlock programmatically via ModMessage
ModManager.Instance.SendModMessage("CustomSkillFramework", "IsSkillUnlocked", "NecromancyMod.Necromancy", (msg, data) =>
{
    bool unlocked = data is bool b && b;
    if (!unlocked)
    {
        ModManager.Instance.SendModMessage("CustomSkillFramework", "UnlockSkill", new Dictionary<string, object>
        {
            { "SkillId", "NecromancyMod.Necromancy" },
            { "ShowNotification", true }
        });
    }
});
```

---

## 6. Guild Training vs. Rank Eligibility (`RegisterGuildSkill` & `SetTrainingConfig`)

### Training-Only vs. Rank-Only Bindings
* Passing a shorthand `List<string>` inside `RegisterSkill`'s `"Guilds"` field sets **both** `AvailableForTraining = true` and `CountsForRank = true`.
* When you want a skill to be **trainable at a guild without counting toward guild admission or rank promotions** (or vice versa), pass a `Dictionary<string, object>` either inside `RegisterSkill`'s `"Guilds"` list or directly to **`"RegisterGuildSkill"`**:

| Key | Type | Required? | Default | Description |
| :--- | :--- | :--- | :--- | :--- |
| **`SkillId`** | `string` | **Yes** *(for `RegisterGuildSkill`)* | — | Target custom skill's `SkillId`. |
| **`GuildGroup`** | `FactionFile.GuildGroups` / `string` / `int` | Optional* | `None` | Vanilla guild group enum/name (*either `GuildGroup` or `GuildName` is required). |
| **`GuildName`** | `string` | Optional* | `null` | Guild, knightly order, or temple name (e.g. `"Mages Guild"`, `"Fighters Guild"`, `"Thieves Guild"`, `"Dark Brotherhood"`, `"Kynareth"`, `"Julianus"`, `"Archaeologists"`). |
| **`AvailableForTraining`** | `bool` | Optional | `true` | If `true`, appears in that guild's NPC trainer list. Set to `false` for rank-only skills. |
| **`CountsForRank`** | `bool` | Optional | `true` | If `true`, counts toward joining that guild and qualifying for 28-day rank promotions. Set to `false` for training-only skills. |
| **`MaxTrainingSkill`** | `int` | Optional | `-1` | Baseline max skill level trainable at this guild (`-1` = use guild/global default, typically `50`). |
| **`TrainingMaxOverride`** | `int` | Optional | `-1` | Explicit max skill level override for this binding (`-1` = defer to `MaxTrainingSkill` / guild default). |
| **`TrainingPriceOverride`** | `int` | Optional | `-1` | Flat gold cost override (`-1` = use vanilla/TSO/R&R guild pricing). |
| **`HoursPassedOverride`** | `int` | Optional | `-1` | In-game hours elapsed per training session (`-1` = use global `TrainingHours` default of `3`). |
| **`FatigueCostOverride`** | `int` | Optional | `-1` | Fatigue drained per training session (`-1` = use global default). |

```csharp
// Example: Bind an existing custom skill as training-only at the Thieves Guild
ModManager.Instance.SendModMessage("CustomSkillFramework", "RegisterGuildSkill", new Dictionary<string, object>
{
    { "SkillId", "SurvivalMod.Bushcraft" },
    { "GuildName", "Thieves Guild" },
    { "AvailableForTraining", true },
    { "CountsForRank", false },
    { "TrainingMaxOverride", 60 }
});

// Optional: Set global training defaults across all custom guild skills
ModManager.Instance.SendModMessage("CustomSkillFramework", "SetTrainingConfig", new Dictionary<string, object>
{
    { "GlobalTrainingMax", null },      // null = defer to guild's GetTrainingMax (default 50)
    { "GlobalPriceMultiplier", 1.0f },
    { "TrainingHours", 3 },
    { "BaseGoldCostPerLevel", 10 },
    { "MinTallyAmount", 10 },
    { "MaxTallyAmount", 20 }
});
```

---

## 7. Adding & Removing Triggers (`RegisterTrigger`, `RegisterVanillaTrigger`, `Unregister*`, `FireEvent`)

If your mod modularizes registration or needs to attach or remove triggers dynamically at runtime:

```csharp
// Bind an additional built-in weather event trigger to a custom skill
ModManager.Instance.SendModMessage("CustomSkillFramework", "RegisterTrigger", new Dictionary<string, object>
{
    { "SkillId", "SurvivalMod.Bushcraft" },
    { "EventKey", "OnWeather:Snow" },
    { "FlatAmount", 3 },
    { "Multiplier", 0.0f }
});

// Bind an event trigger directly to a VANILLA Daggerfall skill (DFCareer.Skills)
ModManager.Instance.SendModMessage("CustomSkillFramework", "RegisterVanillaTrigger", new Dictionary<string, object>
{
    { "VanillaSkill", "Medical" }, // Accepts DFCareer.Skills enum, string name, or int
    { "EventKey", "OnWildernessIngredientCollected" },
    { "FlatAmount", 1 },
    { "Multiplier", 0.0f }
});

// Remove a single trigger or all triggers for a custom or vanilla skill later
ModManager.Instance.SendModMessage("CustomSkillFramework", "UnregisterTrigger", new object[] { "SurvivalMod.Bushcraft", "OnWeather:Snow" });
ModManager.Instance.SendModMessage("CustomSkillFramework", "UnregisterAllTriggersForSkill", "SurvivalMod.Bushcraft");
ModManager.Instance.SendModMessage("CustomSkillFramework", "UnregisterVanillaTrigger", new object[] { "Medical", "OnWildernessIngredientCollected" });
ModManager.Instance.SendModMessage("CustomSkillFramework", "UnregisterAllTriggersForVanillaSkill", "Medical");

// Fire a custom mod event key at runtime
ModManager.Instance.SendModMessage(
    "CustomSkillFramework",
    "FireEvent",
    new object[] { "SurvivalMod.CampfireLit", (short)1 }
);
```

---

## 8. Skill Books Integration (`RegisterSkillBook` & `CreateCustomSkillBook`)

When Ralzar's **Skill Books** mod is installed and enabled:
* All registered custom skills default to `AllowSkillBook = true` with automatic titles (`"Fundamentals of [DisplayName]"` and `"Advanced Treatise on [DisplayName]"`).
* Custom skill books spawn proportionally (`N_custom / (13 + N_custom)`) on Bookseller shop shelves and enemy corpses, and respect all vanilla Skill Books study gates (Intelligence thresholds, Stamina, Magicka for `IsMagicSkill`, and Primary `70` / Major `60` / Minor `50` / Misc `40` caps, `+20` and `min 40` for Advanced).
* Reading a custom skill book also emits `OnSkillBookRead` and `OnSkillBookRead:<SkillId>`, which can be used as an unlock condition when paired with `AllowBookWhileHidden = true`.
* Custom skills with `IsMagicSkill = true` also have a proportional chance to gain bonus XP when reading vanilla *Tomes of Arcane Knowledge* or *Tablets of Arcane Knowledge*.
* You can configure or override Skill Book metadata after `RegisterSkill`, or generate a concrete book item for quest rewards/loot via `SendModMessage`:

```csharp
// Configure or override Skill Book settings on an already-registered skill
ModManager.Instance.SendModMessage("CustomSkillFramework", "RegisterSkillBook", new Dictionary<string, object>
{
    { "SkillId", "NecromancyMod.Necromancy" },
    { "AllowSkillBook", true },
    { "BasicBookTitle", "Grimoire of the Restless Dead" },
    { "AdvancedBookTitle", "Forbidden Rites of Worm Cults" },
    { "IsMagicSkill", true },
    { "AllowBookWhileHidden", true }
});

// Spawn a concrete Advanced Skill Book item (returns null with a warning if Skill Books mod is inactive)
ModManager.Instance.SendModMessage(
    "CustomSkillFramework",
    "CreateCustomSkillBook",
    new Dictionary<string, object>
    {
        { "SkillId", "NecromancyMod.Necromancy" },
        { "IsAdvanced", true }
    },
    (message, data) =>
    {
        if (data is DaggerfallUnityItem bookItem)
        {
            GameManager.Instance.PlayerEntity.Items.AddItem(bookItem);
        }
    }
);
```

---

## 9. Runtime Gameplay APIs (Modifiers, Creation Bonuses, Skill Checks, Loot & Auto-Pacify)

Once your skill is registered, you can interact with it anywhere in your mod via `SendModMessage`:

* **Direct XP, Level Queries & Creation Bonuses:**
  * `"TallySkill"` (`object[] { string skillId, short amount }`) — Adds raw skill uses directly (suppressed while locked).
  * `"GetSkillLevel"` (`string skillId`, callback `short`) — Returns permanent base skill level (`1–100`).
  * `"GetLiveSkillLevel"` (`string skillId`, callback `short`) — Returns live skill level including active fortify/drain modifiers.
  * `"GetSkillTier"` (`string skillId`, callback `int`) — Returns career tier (`0=Misc`, `1=Minor`, `2=Major`, `3=Primary`).
  * `"ApplyCreationSkillBonus"` (`Dictionary<string, object>` with `SkillId`, `Amount` or `object[] { string skillId, short amount }`) — Applies a starting skill level delta (`+/-`) during or after character creation (for race/background mods).
  * `"GetPendingCreationSkills"` (callback `List<Dictionary<string, object>>`) — Exports staged custom skill selections and pending creation bonuses during Custom Class Creation.
* **Timed & Permanent Buffs/Debuffs:**
  * `"ModifySkill"` (`Dictionary<string, object>` with `SkillId`, `SourceId`, `Amount`, `DurationSeconds`) — Applies or updates a named modifier (`DurationSeconds = 0` for persistent).
  * `"RemoveSkillModifier"` (`object[] { string skillId, string sourceId }`) — Removes a named modifier.
* **Vanilla-Parity D100 Skill Checks:**
  * `"RollSkillCheck"` (`Dictionary<string, object>` with `SkillId`, `Difficulty`, `TallyOnSuccess`, `TallyOnFail`, `IncludeStats`, callback `Dictionary<string, object>`) — Rolls `1..100` against `Clamp(EffectiveSkill - Difficulty + StatBonus + LuckBonus - FatiguePenalty, 5, 95)` and automatically awards XP uses.
* **Custom Enchanting & Magic Loot:**
  * `"EnchantItem"` (`Dictionary<string, object>` with `Item`, `SkillId`, `Amount`) — Attaches `"Enhances skill [DisplayName]"` (`+Amount`) to a `DaggerfallUnityItem`.
  * `"GetItemEnchantments"` (`DaggerfallUnityItem`, callback `List<Dictionary<string, object>>`) — Queries active custom skill enchantments on an item.
  * `"CreateCustomSkillMagicItem"` (`string skillId` or `Dictionary<string, object>` with `SkillId`, `Amount`, callback `DaggerfallUnityItem`) — Generates a random magic item enchanted with `Fortify [DisplayName]`.
  * `"RollCustomSkillLoot"` (`ItemCollection` or `Dictionary<string, object>` with `Items`, `ConversionChance`, callback `int`) — Converts regular magic items in a loot container into custom-skill magic items at vanilla probability parity.
* **Declarative Passive Auto-Pacify:**
  * `"RegisterAutoPacify"` (`Dictionary<string, object>` with `RuleId`, `SkillId` or `VanillaSkill`, `TargetKind` [`Any`, `EnemyId`, `MonsterGroup`, `HumanEnemy`], `MonsterGroupName`, `EnemyId`, `CareerIndices`, `EntityTypes`, `MinSkillLevel`, `BaseChance`, `ChancePerSkillPoint`, `Difficulty`, `UseSkillCheckRoll`, `TallyOnSuccess`, `TallyOnFail`, `RequirePlayerNotAttacked`, `SuccessMessage`, `EnabledPredicate`, `CanPacifyPredicate`, `CustomRollFormula`) — Evaluates passive pacification once per alert cycle when enemies first become hostile (supports both vanilla monsters and **Daggerfall Enemy Expansion** custom monsters `256..290`).
  * `"UnregisterAutoPacify"` (`string ruleId`) — Removes a registered auto-pacify rule.

---

## 10. Validation Rules & Troubleshooting

* **Duplicate `SkillId` or `DisplayName`:** `RegisterSkill` rejects duplicate `SkillId` or `DisplayName` values (case-insensitive) and logs a `[CustomSkillFramework]` warning so two skills never collide in the Character Sheet, Item Maker, or Guild Training pickers.
* **Duplicate Guild Skill Names:** `RegisterGuildSkill` rejects binding two different custom skills that share the same `DisplayName` to the same guild, while updating an existing binding if the same `SkillId` is registered to that guild again.
* **Verifying Registration In-Game:**
  1. Open the console (`~`) and run **`csf_status`** to verify your skill's `DisplayName`, `SkillId`, lock status, `Tier`, starting `Level%`, and `Uses`.
  2. Run **`csf_debug_ui`** to open the live Skill & Advancement Inspector overlay.
  3. Run **`csf_debug on`** to view detailed `[TRACE]` registration, unlock progress, trigger, guild, Skill Books, and compatibility logs in `Player.log` and the Unity Console.
