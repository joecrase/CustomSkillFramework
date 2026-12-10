# CustomSkillFramework for Daggerfall Unity

An extensible, zero-dependency skill framework for **Daggerfall Unity** allowing modders to register custom skills with full vanilla integration:

* **Custom Class Creation:** Unlocked custom skills are selectable as `Primary`, `Major`, or `Minor` skills during character creation (with automatic Miscellaneous restoration for placeholder slots and support for starting skill bonuses via `ApplyCreationSkillBonus`).
* **Hidden / Locked Skills & Event Unlocks:** Register secret or unlockable skills (`StartHidden = true`) that remain hidden until unlocked by single events (`UnlockEventKey`), OR lists (`UnlockEventKeys`), multi-step AND condition groups (`UnlockConditionGroups` / `"EventA + EventB"`), or direct `UnlockSkill` messages—with optional `ShowInGuildTrainingWhileHidden`, `LockedGuildTrainingMessage`, `AllowLootWhileHidden`, `AllowBookWhileHidden`, and `UnlockMessage` customization.
* **Character Sheet UI:** Renders unlocked custom skills in exact Daggerfall Unity column formatting (`Name`, `Level%`, `Governing Stat`) with green/red fortified and drained highlighting.
* **Vanilla-Parity Advancement & Character Leveling:** Evaluates skill uses every 6 in-game hours (and upon resting), displays localized HUD improvement alerts, and contributes `Primary`/`Major`/`Minor` skill-ups toward player character level-ups (respecting Penwick Papers' `SkillPerLevel` when active).
* **Declarative Event Triggers (180+ Built-In Keys + Composite Events):** Automatically award skill uses to custom skills **or vanilla Daggerfall skills** on non-vanilla gameplay events (wilderness exploration, riding, sailing, swimming, climbing, levitating, crouching, potion brewing, spellcrafting, item enchanting, enemy types & pacification, granular quest tasks, reading, banking, crimes, weather, seasons, plus 29 auto-evaluated contextual composite events) and custom mod event keys.
* **Guild Training, Joining & Rank Advancement:** Bind custom skills to guilds, knightly orders, or temples for alphabetized NPC training, guild admission, and rank promotions (including optional locked guild training messages).
* **Magic Item Enchantments, Item Maker & Random Loot:** Unlocked custom skills appear alphabetically in the Item Maker's **Enhance Skill** picker, sync live modifiers when equipped/unequipped, display under **Item powers:** in Info mode, and roll into tabled magic loot and enemy corpses at exact vanilla probability parity (`"[Item] of [Custom Skill]"`).
* **Skill Books Compatibility:** Automatically generates save-safe Basic and Advanced skill books for eligible custom skills when Ralzar's **Skill Books** mod is active, spawns them proportionally on Bookseller shelves and enemy corpses, and allows `IsMagicSkill` custom skills to gain bonus XP from vanilla *Tomes/Tablets of Arcane Knowledge*.
* **Declarative Auto-Pacify Engine:** Register rule-based passive pacification checks (by mobile type, career index, enemy group, entity type, excluded IDs, or custom predicate) driven by custom or vanilla skills.
* **Built-In Third-Party Mod Compatibility:** Seamless integration with **Viewable Skill Progress (VSP)**, **The Penwick Papers** (`GoverningAttributes` & `SkillPerLevel`), **Training Service Overhaul (TSO)**, **RoleplayRealism (R&R) Refined Training**, and **Skill Books**.
* **Save/Load Persistence:** Automatically serializes custom skill tiers, levels, accumulated uses, unlock states and partial condition progress, custom class placeholder mappings, custom item enchantments, and custom skill books per save slot.

---

## Documentation & SDK Guides

* **[`FEATURES.md`](FEATURES.md)** — Complete architecture and feature breakdown across all subsystems and compatibility bridges.
* **[`RegisteringSkillsGuide.md`](RegisteringSkillsGuide.md)** — Full `RegisterSkill` payload schema, hidden/unlockable skill configuration, starting tier values, advancement multipliers, loot eligibility, Skill Books configuration, and guild setup.
* **[`EventKeysReference.md`](EventKeysReference.md)** — Complete catalog of all **180+ built-in gameplay event keys** (including all 29 composite contextual events) and the XP calculation formula.
* **[`CustomEventsGuide.md`](CustomEventsGuide.md)** — How to emit your own custom event keys via `FireEvent`, hook vanilla skills with `RegisterVanillaTrigger`, unlock hidden skills, and dynamically unbind triggers at runtime.
* **[`CONSOLE_COMMANDS.md`](CONSOLE_COMMANDS.md)** — Full reference for all `csf_*` developer, testing, and regression runner console commands.
* **[`REGRESSION_TESTS.md`](REGRESSION_TESTS.md)** — Pre-release manual smoke and regression verification checklist.
* **[`TEST_GUIDE.md`](TEST_GUIDE.md)** — Technical and player-focused verification guide for all 10 automated test suites (`csf_run_all_tests`).
* **[`ExampleCustomSkillMod.cs`](ExampleCustomSkillMod.cs)** — Complete zero-dependency C# integration template.

---

## Quick Start (Zero `.dll` Dependencies)

## Quick Start (Zero `.dll` Dependencies)

Third-party mods communicate with `CustomSkillFramework` exclusively through Daggerfall Unity's built-in `ModManager.Instance.SendModMessage(...)` API—no assembly references required.

```csharp
var skillPayload = new Dictionary<string, object>
{
    { "SkillId", "MyMod.Foraging" },
    { "DisplayName", "Foraging" },
    { "Description", "Ability to locate wild herbs, roots, and alchemical ingredients." },
    { "GoverningStat", "Intelligence" }, // Accepts string name, DFCareer.Stats enum, or int
    { "AdvancementMultiplier", 1.0f },
    { "StartingValueMisc", (short)5 },
    { "StartingValueMinor", (short)15 },
    { "StartingValueMajor", (short)20 },
    { "StartingValuePrimary", (short)30 },
    { "AllowLootEnchantments", true },
    { "AllowSkillBook", true },
    { "BasicBookTitle", "Fundamentals of Foraging" },
    { "AdvancedBookTitle", "Advanced Treatise on Foraging" },
    { "IsMagicSkill", false },
    {
        "Triggers", new List<Dictionary<string, object>>
        {
            new Dictionary<string, object> { { "EventKey", "OnIngredientCollected" }, { "FlatAmount", 3 }, { "Multiplier", 1.0f } },
            new Dictionary<string, object> { { "EventKey", "OnWildernessTravelMinute" }, { "FlatAmount", 1 } }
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
| **`RegisterSkill`** | `Dictionary<string, object>` or `CustomSkillDefinition` | `bool` (success) | Registers a custom skill definition (plus optional inline `Triggers`, `Guilds`, `StartHidden` unlock rules, and Skill Book settings). |
| **`UnlockSkill`** | `string` (`skillId`) or `Dictionary<string, object>` (`SkillId`, `ShowNotification`) | `bool` (newly unlocked) | Unlocks a hidden/locked custom skill immediately and optionally displays its unlock HUD message. |
| **`IsSkillUnlocked`** | `string` (`skillId`) | `bool` (unlocked) | Queries whether a custom skill is currently unlocked (`true` if not `StartHidden` or already unlocked). |
| **`ApplyCreationSkillBonus`** | `Dictionary<string, object>` (`SkillId`, `Amount`) or `object[] { string skillId, short amount }` | `bool` (success) | Applies a starting skill level delta (`+/-`) during or after character creation (for race/background mods). |
| **`GetPendingCreationSkills`** | *(null / ignored)* | `Dictionary<string, int>` | Exports currently staged custom skill starting levels during Custom Class Creation. |
| **`RegisterSkillBook`** | `Dictionary<string, object>` (`SkillId`, `AllowSkillBook`, `BasicBookTitle`, `AdvancedBookTitle`, `IsMagicSkill`, `AllowBookWhileHidden`) | `bool` (success) | Configures or overrides Skill Books settings on an already-registered custom skill. |
| **`CreateCustomSkillBook`** | `string` (`skillId`) or `Dictionary<string, object>` (`SkillId`, `IsAdvanced`) | `DaggerfallUnityItem` | Creates a Basic or Advanced custom skill book item (`null` with warning if Skill Books is inactive). |
| **`RegisterTrigger`** | `Dictionary<string, object>` or `SkillTriggerBinding` | `bool` (success) | Binds or updates an `EventKey` on a custom skill to award `FlatAmount + Round(incomingAmount * Multiplier)` uses. |
| **`UnregisterTrigger`** | `Dictionary<string, object>` (`SkillId`, `EventKey`) or `object[] { string skillId, string eventKey }` | `bool` (removed) | Removes a specific `EventKey` trigger from a custom skill. |
| **`UnregisterAllTriggersForSkill`** | `string` (`skillId`) or `Dictionary<string, object>` (`SkillId`) | `int` (count removed) | Removes all event triggers bound to `skillId`. |
| **`RegisterVanillaTrigger`** | `Dictionary<string, object>` (`VanillaSkill`, `EventKey`, `FlatAmount`, `Multiplier`) or `SkillTriggerBinding` | `bool` (success) | Binds an `EventKey` to award uses to a vanilla Daggerfall skill (`DFCareer.Skills`). |
| **`UnregisterVanillaTrigger`** | `Dictionary<string, object>` (`VanillaSkill`, `EventKey`) or `object[] { DFCareer.Skills/string, string eventKey }` | `bool` (removed) | Removes a specific `EventKey` trigger from a vanilla Daggerfall skill. |
| **`UnregisterAllTriggersForVanillaSkill`** | `DFCareer.Skills`, `string`, `int`, or `Dictionary<string, object>` (`VanillaSkill`) | `int` (count removed) | Removes all event triggers bound to a vanilla Daggerfall skill. |
| **`FireEvent`** | `string`, `object[] { string eventKey, short amount }`, or `Dictionary<string, object>` (`EventKey`, `Amount`) | — | Fires a custom event key to all subscribed custom skills, vanilla skills, and hidden skill unlock listeners. |
| **`TallySkill`** | `object[] { string skillId, short amount }` | — | Directly adds `amount` uses to `skillId` (suppressed while locked). |
| **`GetSkillLevel`** | `string` (`skillId`) | `short` (`1–100`) | Returns the skill's permanent base level. |
| **`GetLiveSkillLevel`** | `string` (`skillId`) | `short` (`1–200`) | Returns the skill's live level including active fortify/drain modifiers. |
| **`GetSkillTier`** | `string` (`skillId`) | `int` (`0=Misc, 1=Minor, 2=Major, 3=Primary`) | Returns the player's tier for `skillId`. |
| **`ModifySkill`** | `Dictionary<string, object>` (`SkillId`, `SourceId`, `Amount`, `DurationSeconds`) | `bool` (success) | Adds/updates a named fortify (`+`) or drain (`-`) modifier (`DurationSeconds = 0` for persistent). |
| **`RemoveSkillModifier`** | `object[] { string skillId, string sourceId }` | `bool` (removed) | Removes a previously applied modifier. |
| **`RollSkillCheck`** | `Dictionary<string, object>` (`SkillId`, `Difficulty`, `TallyOnSuccess`, `TallyOnFail`, `IncludeStats`) | `Dictionary<string, object>` | Executes a vanilla-parity D100 skill check and awards XP uses (`Success`, plus `Roll`, `Chance`, `EffectiveSkill`, `BaseSkill` when `IncludeStats` is true). |
| **`RegisterGuildSkill`** | `Dictionary<string, object>` (`SkillId`, `GuildName`, `AvailableForTraining`, `CountsForRank`, plus optional overrides) | `bool` (success) | Binds a skill to a guild for NPC training and/or rank eligibility. |
| **`SetTrainingConfig`** | `Dictionary<string, object>` (`TrainingMax`, `PriceMultiplier`, `HoursPassed`, `FatigueCost`, `MinTally`, `MaxTally`) | `bool` (`true`) | Sets global training defaults across all custom guild skills. |
| **`EnchantItem`** | `Dictionary<string, object>` (`Item`, `SkillId`, `Amount`) | `bool` (success) | Attaches `"Enhances skill [Name]"` (`+Amount`) to a `DaggerfallUnityItem`. |
| **`GetItemEnchantments`** | `DaggerfallUnityItem` | `List<Dictionary<string, object>>` | Returns active custom skill enchantments on an item (`SkillId`, `DisplayName`, `Amount`). |
| **`CreateCustomSkillMagicItem`** | `string` (`skillId`) or `Dictionary<string, object>` (`SkillId`, `Amount`) | `DaggerfallUnityItem` | Generates a random magic item enchanted with `Fortify [Custom Skill]`. |
| **`RollCustomSkillLoot`** | `ItemCollection` or `Dictionary<string, object>` (`Items`, `ConversionChance`) | `int` (items converted) | Converts regular magic items in a loot collection into custom-skill magic items at vanilla parity odds. |
| **`RegisterAutoPacify`** | `Dictionary<string, object>` or `AutoPacifyRule` | `bool` (success) | Registers a passive enemy pacification rule (by mobile type, career index, enemy group, entity type, excluded IDs, or custom check). |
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
* `csf_debug [on|off]` — Toggles verbose `[TRACE]` diagnostic logging (including entry/exit traces, fired event keys, and skill XP awards) in `Player.log` and the Unity Console.
* `csf_status` — Lists all registered custom skills, lock status, tiers, base/live levels, and accumulated uses.
* `csf_debug_ui` — Opens the live Skill & Character Level Advancement Inspector overlay.
* `csf_test_register [skillId] [displayName]` — Registers a test skill (defaults to `TestMod.Foraging` / `Foraging`).
* `csf_test_hidden [skillId] [displayName] [optionalUnlockEventKey] [optionalShowInGuild]` — Registers a hidden/locked test skill with unlock event conditions.
* `csf_tally [skillIdOrName] [amount]` — Adds uses to a custom skill.
* `csf_set_skill [displayName] [1-100]` (alias: `setcustomskill`) — Sets a custom skill's base level.
* `csf_raise_skills [optionalDisplayName]` (alias: `raiseskill`) — Runs 6-hour advancement evaluation or immediately levels up a skill.
* `csf_buff [displayName] [amount] [durationSeconds] [sourceId]` — Applies or clears a fortify or drain modifier.
* `csf_roll [displayName] [difficulty]` — Executes a test `RollSkillCheck`.
* `csf_test_trigger [skillId] [eventKey] [flatAmount]` — Binds an event trigger to a custom skill.
* `csf_unbind_trigger [skillIdOrName] [eventKey]` — Removes a specific event trigger from a custom skill.
* `csf_unbind_all_triggers [skillIdOrName]` — Removes all event triggers from a custom skill.
* `csf_test_vanilla_trigger [vanillaSkill] [eventKey] [flatAmount]` — Binds an event trigger to a vanilla Daggerfall skill.
* `csf_unbind_vanilla_trigger [vanillaSkill] [eventKey]` — Removes a specific event trigger from a vanilla Daggerfall skill.
* `csf_test_guild [displayName] [guildName]` — Binds a custom skill to a guild for training and rank advancement.
* `csf_test_guild_promo [reputation] [guildName]` — Sets guild reputation and rewinds the 28-day cooldown to test guild joining/promotion.
* `csf_enchant [displayName] [amount]` — Enchants an equipped item (or creates an enchanted Amulet) with `Enhances skill [Skill]`.
* `csf_test_loot [optionalSkillName | sim] [optionalCount]` — Spawns a physical loot pile of custom-skill magic items at your feet or simulates vanilla drop rate odds.
* `csf_test_book [optionalSkillName] [optional basic|adv]` — Adds custom skill books to your inventory when **Skill Books** is active (no arguments = 1 Basic + 1 Advanced book for every eligible custom skill).
* `csf_run_all_tests [optionalFilter]` — Runs the automated regression test runner (`1`–`9` synchronously, `ui`/`all` to include Suite 10 UI coroutine tests, or a suite number/keyword).
