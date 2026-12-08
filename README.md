# CustomSkillFramework for Daggerfall Unity

An extensible, zero-dependency skill framework for **Daggerfall Unity** allowing modders to register custom skills with full vanilla integration:

* **Custom Class Creation:** Selectable as `Primary`, `Major`, or `Minor` skills during character creation (with automatic Miscellaneous restoration for placeholder slots).
* **Character Sheet UI:** Renders custom skills in exact Daggerfall Unity column formatting (`Name`, `Level%`, `Governing Stat`) with green/red fortified and drained highlighting.
* **Vanilla-Parity Advancement & Character Leveling:** Evaluates skill uses every 6 in-game hours (and upon resting), displays localized HUD improvement alerts, and contributes `Primary`/`Major`/`Minor` skill-ups toward player character level-ups (respecting Penwick Papers' `SkillPerLevel` when active).
* **Declarative Event Triggers (137 Built-In Keys):** Automatically award skill uses on non-vanilla gameplay events (wilderness exploration, riding, sailing, swimming, climbing, levitating, crouching, potion brewing, spellcrafting, item enchanting, enemy types & pacification, reading, banking, quests, crimes, weather, seasons) as well as all 35 vanilla skills and custom mod event keys.
* **Guild Training, Joining & Rank Advancement:** Bind custom skills to guilds, knightly orders, or temples for alphabetized NPC training, guild admission, and rank promotions.
* **Magic Item Enchantments, Item Maker & Random Loot:** Custom skills appear alphabetically in the Item Maker's **Enhance Skill** picker, sync live modifiers when equipped/unequipped, display under **Item powers:** in Info mode, and roll into tabled magic loot and enemy corpses at exact vanilla probability parity (`"[Item] of [Custom Skill]"`).
* **Skill Books Compatibility:** Automatically generates save-safe Basic and Advanced skill books for registered custom skills when Ralzar's **Skill Books** mod is active, spawns them proportionally on Bookseller shelves and humanoid corpses, and allows `IsMagicSkill` custom skills to gain bonus XP from vanilla *Tomes/Tablets of Arcane Knowledge*.
* **Declarative Auto-Pacify Engine:** Register rule-based passive pacification checks (by mobile type, career index, enemy group, entity type, max range, or custom predicate) driven by custom or vanilla skills.
* **Built-In Third-Party Mod Compatibility:** Seamless integration with **Viewable Skill Progress (VSP)**, **The Penwick Papers** (`GoverningAttributes` & `SkillPerLevel`), **Training Service Overhaul (TSO)**, **RoleplayRealism (R&R) Refined Training**, and **Skill Books**.
* **Save/Load Persistence:** Automatically serializes custom skill tiers, levels, accumulated uses, custom item enchantments, and custom skill books per save slot.

---

## Documentation & SDK Guides

* **[`FEATURES.md`](FEATURES.md)** — Complete architecture and feature breakdown across all subsystems and compatibility bridges.
* **[`RegisteringSkillsGuide.md`](RegisteringSkillsGuide.md)** — Full `RegisterSkill` payload schema, starting tier values, advancement multipliers, loot eligibility, Skill Books configuration, and guild setup.
* **[`EventKeysReference.md`](EventKeysReference.md)** — Complete catalog of all **137 built-in gameplay event keys** and the XP calculation formula.
* **[`CustomEventsGuide.md`](CustomEventsGuide.md)** — How to emit your own custom event keys via `FireEvent` and dynamically bind triggers at runtime.
* **[`CONSOLE_COMMANDS.md`](CONSOLE_COMMANDS.md)** — Full reference for all `csf_*` developer and testing console commands.
* **[`REGRESSION_TESTS.md`](REGRESSION_TESTS.md)** — Pre-release smoke and regression verification checklist.
* **[`ExampleCustomSkillMod.cs`](ExampleCustomSkillMod.cs)** — Complete zero-dependency C# integration template.

---

## Quick Start (Zero `.dll` Dependencies)

Third-party mods communicate with `CustomSkillFramework` exclusively through Daggerfall Unity's built-in `ModManager.Instance.SendModMessage(...)` API—no assembly references required.

```csharp
var skillPayload = new Dictionary<string, object>
{
    { "SkillId", "MyMod.Foraging" },
    { "DisplayName", "Foraging" },
    { "Description", "Ability to locate wild herbs, roots, and alchemical ingredients." },
    { "GoverningStat", "Intelligence" }, // Accepts string name or DFCareer.Stats enum
    { "AdvancementMultiplier", 1.0f },
    { "StartingValueMisc", 5 },
    { "StartingValueMinor", 15 },
    { "StartingValueMajor", 20 },
    { "StartingValuePrimary", 30 },
    { "AllowLootEnchantments", true },
    { "AllowSkillBook", true },
    { "BasicBookTitle", "Fundamentals of Foraging" },
    { "AdvancedBookTitle", "Advanced Treatise on Foraging" },
    { "IsMagicSkill", false },
    {
        "Triggers", new List<Dictionary<string, object>>
        {
            new Dictionary<string, object> { { "EventKey", "OnIngredientCollected" }, { "FlatAmount", 3 }, { "Multiplier", 1.0f } },
            new Dictionary<string, object> { { "EventKey", "OnWildernessTravelHour" }, { "FlatAmount", 2 } }
        }
    },
    {
        "Guilds", new List<string> { "Mages Guild", "Kynareth" }
    }
};

ModManager.Instance.SendModMessage("CustomSkillFramework", "RegisterSkill", skillPayload);
```

---

## Modder API Reference (`ModManager.Instance.SendModMessage`)

Target mod title: **`"CustomSkillFramework"`**

| Message | Payload Type | Callback Data | Description |
| :--- | :--- | :--- | :--- |
| **`RegisterSkill`** | `Dictionary<string, object>` | `bool` (success) | Registers a custom skill definition (plus optional inline `Triggers`, `Guilds`, and Skill Book settings). |
| **`RegisterSkillBook`** | `Dictionary<string, object>` (`SkillId`, `AllowSkillBook`, `BasicBookTitle`, `AdvancedBookTitle`, `IsMagicSkill`) | `bool` (success) | Configures or overrides Skill Books settings on an already-registered custom skill. |
| **`CreateCustomSkillBook`** | `string` (`skillId`) or `Dictionary<string, object>` (`SkillId`, `IsAdvanced`) | `DaggerfallUnityItem` | Creates a Basic or Advanced custom skill book item (`null` with warning if Skill Books is inactive). |
| **`RegisterTrigger`** | `Dictionary<string, object>` | `bool` (success) | Binds or updates an `EventKey` to award `FlatAmount + Round(incomingAmount * Multiplier)` uses. |
| **`FireEvent`** | `string` or `object[] { string eventKey, short amount }` | — | Fires a custom event key to all subscribed skills. |
| **`TallySkill`** | `object[] { string skillId, short amount }` | — | Directly adds `amount` uses to `skillId`. |
| **`GetSkillLevel`** | `string` (`skillId`) | `short` (`1–100`) | Returns the skill's permanent base level. |
| **`GetLiveSkillLevel`** | `string` (`skillId`) | `short` (`1–100`) | Returns the skill's live level including active fortify/drain modifiers. |
| **`GetSkillTier`** | `string` (`skillId`) | `int` (`0=Misc, 1=Minor, 2=Major, 3=Primary`) | Returns the player's tier for `skillId`. |
| **`ModifySkill`** | `Dictionary<string, object>` (`SkillId`, `SourceId`, `Amount`, `DurationSeconds`) | `bool` (success) | Adds/updates a named fortify (`+`) or drain (`-`) modifier (`DurationSeconds = 0` for persistent). |
| **`RemoveSkillModifier`** | `object[] { string skillId, string sourceId }` | `bool` (removed) | Removes a previously applied modifier. |
| **`RollSkillCheck`** | `Dictionary<string, object>` (`SkillId`, `Difficulty`, `TallyOnSuccess`, `TallyOnFail`, `IncludeStats`) | `Dictionary<string, object>` | Executes a vanilla-parity D100 skill check and awards XP uses (`Success`, `Roll`, `Chance`, `EffectiveSkill`, `BaseSkill`). |
| **`RegisterGuildSkill`** | `Dictionary<string, object>` (`SkillId`, `GuildName`, `AvailableForTraining`, `CountsForRank`, plus optional overrides) | `bool` (success) | Binds a skill to a guild for NPC training and/or rank eligibility. |
| **`SetTrainingConfig`** | `Dictionary<string, object>` (`TrainingMax`, `PriceMultiplier`, `HoursPassed`, `FatigueCost`, `MinTally`, `MaxTally`) | `bool` (`true`) | Sets global training defaults across all custom guild skills. |
| **`EnchantItem`** | `Dictionary<string, object>` (`Item`, `SkillId`, `Amount`) | `bool` (success) | Attaches `"Enhances skill [Name]"` (`+Amount`) to a `DaggerfallUnityItem`. |
| **`GetItemEnchantments`** | `DaggerfallUnityItem` | `List<Dictionary<string, object>>` | Returns active custom skill enchantments on an item (`SkillId`, `DisplayName`, `Amount`). |
| **`CreateCustomSkillMagicItem`** | `string` (`skillId`) or `Dictionary<string, object>` (`SkillId`, `Amount`) | `DaggerfallUnityItem` | Generates a random magic item enchanted with `Fortify [Custom Skill]`. |
| **`RollCustomSkillLoot`** | `ItemCollection` or `Dictionary<string, object>` (`Items`, `ConversionChance`) | `int` (items converted) | Converts regular magic items in a loot collection into custom-skill magic items at vanilla parity odds. |
| **`RegisterAutoPacify`** | `Dictionary<string, object>` or `AutoPacifyRule` | `bool` (success) | Registers a passive enemy pacification rule (by mobile type, career index, enemy group, entity type, range, or custom check). |
| **`UnregisterAutoPacify`** | `string` (`ruleId`) | `bool` (removed) | Removes a previously registered auto-pacify rule. |

---

## Mod Load Order & Compatibility

* **Zero Harmony Dependencies:** Built entirely on Daggerfall Unity's public `UIWindowFactory`, `OnWindowChange`, `IHasModSaveData`, and native gameplay event hooks for maximum cross-platform and mod-list stability.
* **Built-In Compatibility Bridges:** Automatically detects and integrates with **Viewable Skill Progress**, **The Penwick Papers**, **Training Service Overhaul**, **RoleplayRealism (Refined Training)**, and **Skill Books**.
* **Recommended Load Order:**
  1. Optional compatibility mods (such as **Skill Books**, **The Penwick Papers**, **Viewable Skill Progress**, **Training Service Overhaul**)
  2. **CustomSkillFramework**
  3. Individual custom skill mods (e.g., *Mounted Combat & Horsemanship*, *Animal Taming*, *Necromancy*)
* **Other UI Overhaul Mods:** If you use another mod that replaces the Character Sheet (`UIWindowType.CharacterSheet`) or Custom Class Creation (`CreateCharCustomClass`) windows, place **CustomSkillFramework** below it in the load order so custom skills render properly.

---

## Debug Console Commands (`~`)

See **[`CONSOLE_COMMANDS.md`](CONSOLE_COMMANDS.md)** for complete syntax and examples:

* `csf_help [optionalFilter]` — Lists all `CustomSkillFramework` console commands and usage descriptions.
* `csf_debug [on|off]` — Toggles verbose `[TRACE]` diagnostic logging (including all fired event keys and skill XP awards) in `Player.log` and the Unity Console.
* `csf_status` — Lists all registered custom skills, tiers, base/live levels, and accumulated uses.
* `csf_debug_ui` — Opens the live Skill & Character Level Advancement Inspector overlay.
* `csf_test_register [skillId] [displayName]` — Registers a test skill (defaults to `TestMod.Foraging` / `Foraging`).
* `csf_tally [skillIdOrName] [amount]` — Adds uses to a custom skill.
* `csf_set_skill [displayName] [1-100]` (alias: `setcustomskill`) — Sets a custom skill's base level.
* `csf_raise_skills [optionalDisplayName]` (alias: `raiseskill`) — Runs 6-hour advancement evaluation or immediately levels up a skill.
* `csf_buff [displayName] [amount] [durationSeconds] [sourceId]` — Applies or clears a fortify or drain modifier.
* `csf_roll [displayName] [difficulty]` — Executes a test `RollSkillCheck`.
* `csf_test_guild [displayName] [guildName]` — Binds a custom skill to a guild for training and rank advancement.
* `csf_test_guild_promo [reputation] [guildName]` — Sets guild reputation and rewinds the 28-day cooldown to test guild joining/promotion.
* `csf_enchant [displayName] [amount]` — Enchants an equipped item (or creates an enchanted Amulet) with `Enhances skill [Skill]`.
* `csf_test_loot [optionalSkillName | sim] [optionalCount]` — Spawns a physical loot pile of custom-skill magic items at your feet or simulates vanilla drop rate odds.
* `csf_test_book [optionalSkillName] [optional basic|adv]` — Adds custom skill books to your inventory when **Skill Books** is active (no arguments = 1 Basic + 1 Advanced book for every eligible custom skill).
