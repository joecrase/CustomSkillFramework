# CustomSkillFramework (v1.3) for Daggerfall Unity

An extensible, zero-dependency skill and material framework for **Daggerfall Unity** allowing modders to register custom skills and custom weapon/armor materials with full vanilla integration—without Harmony or core file edits:

* **Custom Class Creation:** Unlocked custom skills appear alphabetically in Custom Class Creation as `Primary`, `Major`, or `Minor` skills, preserve biography/bonus adjustments through `CreateCharAddBonusSkills` and `CreateCharSummary`, support starting deltas via `ApplyCreationSkillBonus`, and cleanly neutralize/restore placeholder vanilla slots at game start.
* **Hidden / Locked Skills & Event Unlocks:** Register secret or unlockable skills (`StartHidden = true`) that stay hidden from character creation, the Character Sheet, Item Maker, loot, and Skill Books until unlocked via single events (`UnlockEventKey`), OR lists (`UnlockEventKeys`), multi-step AND condition groups (`UnlockConditionGroups` / `"EventA + EventB"`), or direct `UnlockSkill` messages—with optional `ShowInGuildTrainingWhileHidden`, `LockedGuildTrainingMessage`, `AllowLootWhileHidden`, `AllowBookWhileHidden`, and `UnlockMessage` customization.
* **Character Sheet UI:** Renders unlocked custom skills in their assigned tier dialogs (`Primary`, `Major`, `Minor`, `Miscellaneous`) with exact Daggerfall Unity column formatting (`Name`, `Level%`, `Governing Stat`) and green/red fortified/drained highlighting.
* **Vanilla-Parity Advancement & Character Leveling:** Evaluates skill uses every 6 in-game hours and upon waking from rest using DFU's Reflexes scaling (`0.75x`–`1.25x`), enforces the 95% skill cap until a Primary skill reaches 100% (triggering the classic Master popup/fanfare), and pools all 3 Primary + top 2 Major + top 1 Minor custom/vanilla skills toward true Level-Up mode on the Character Sheet (respecting Penwick Papers' `SkillPerLevel` when active).
* **Declarative Event Triggers (190+ Built-In Keys + Composite Events):** Automatically award skill uses (`FlatAmount + Round(incomingAmount * Multiplier)`) to custom skills **or vanilla Daggerfall skills** (`DFCareer.Skills`) on gameplay events across combat, incoming armor/unarmored hits & mitigation (`OnArmorHit*`, `OnArmorMitigated*`, `OnUnarmoredHit*`), custom materials (`OnMaterialHit*`, `OnMaterialKill*`, `OnArmorMaterial*`), movement/exploration minute buckets, weather/seasons/time, economy, granular quest tasks, crimes, afflictions, 29 auto-evaluated contextual composite events, and custom mod event keys.
* **Custom Material API & Combat Modifiers:** Register standalone weapon/armor materials (`RegisterMaterial`) with deterministic FNV-1a IDs (`>= 1000`) or explicit `MaterialValue >= 10`, offensive/defensive target-group, weapon-type, and material-vs-material modifiers, elemental/poison saving throws and flat DR, multi-piece stacking (`VanillaParity`, `PerPiece`, `HighestOnly`), innate on-hit poison/spell effects, condition wear/repair multipliers, blade-only first-person & metal-only inventory/paperdoll tinting, armor silhouettes/variants, enemy armor syncing, and weighted loot/merchant conversion.
* **Guild Training, Joining & Rank Advancement:** Bind custom skills to guilds, knightly orders, or temples for alphabetized NPC training (`AvailableForTraining`), guild admission, and 28-day rank promotions (`CountsForRank`)—preventing false demotions when vanilla rank checks don't recognize custom skills, with per-binding/global overrides and optional locked guild training messages.
* **Magic Item Enchantments, Item Maker & Random Loot:** Unlocked custom skills appear alphabetically in the Item Maker's **Enhance Skill** picker, sync live modifiers when equipped/unequipped (including timed/permanent `ModifySkill` buffs), display under **Item powers:** in Info mode, and roll into tabled magic loot and enemy corpses at exact vanilla probability parity (`K / (N + K)`, `"[Item] of [Custom Skill]"`).
* **Skill Books Compatibility:** Automatically generates save-safe Basic and Advanced skill books for eligible custom skills when Ralzar's **Skill Books** mod is active, spawns them proportionally (`N_custom / (13 + N_custom)`) on Bookseller shelves and enemy corpses, enforces tier caps (`70/60/50/40`, `+20` and `min 40` for Advanced), and allows `IsMagicSkill` custom skills to gain bonus XP from vanilla *Tomes/Tablets of Arcane Knowledge*.
* **Declarative Auto-Pacify Engine:** Register rule-based passive pacification checks (by mobile type, career index, enemy group, entity type, excluded IDs, or custom predicate) evaluated on first enemy alert using custom or vanilla skills.
* **Built-In Third-Party Mod Compatibility:** Seamless integration with **SphincterVision Attacks! (SVA v2.9)** plus its optional **Short Bow** and **Improved Shields** companion modules (`SvaAttackPipeline` parity, `SvaToHitModifier`, dynamic Short Bow damage bounds, 5-part Tower Shield coverage & `EquivalentTier`-scaled shield AR, placeholder career skill multiplier preservation, Combat HUD `[SVA Inlined]` / `ArmorAbsorb` telemetry, and `ToHitAndDamageMods` signature adaptation), **Physical Combat and Armor Overhaul (PCAO v1.44)**, **SphincterVision Battle of Wills (`BoW`)** (standalone null-caster safety, custom material `SavingThrowModifiers` injection, Magic HUD roll reconstruction, and `Hybrid: BoW + MM` mode combining `MightyMagick` magnitude scaling with `BoW` Endurance/Luck/`Bonus`/`Phobia` traits via `EnableBoWMightyMagickHybrid`), **MightyMagick** (`MightyMagickEquipmentPenaltyBridge` direct `EquipmentPenalty` restoration for JIT-inlined `CalculateTotalEffectCosts` with custom-armor tier scaling, `SavingThrowOverride` additive `TotalResistance` blending, native `SpellAbsorption` equipped-effect support, and non-magic placeholder allocation/migration), **Daggerfall Enemy Expansion (`DEX`)** (all 35 custom monster IDs `256..290` & 15 custom enemy classes `384..398` mapped across target-group modifiers, display names, and Auto-Pacify rules), **Notice Boards** (zero-dependency `EliteFoe` pre-armor boss damage scaling and Combat HUD `[CSF Bridge]` / `DmgHook` telemetry when earlier combat overhauls bypass `Notice Boards`' `FormulaHelper` registration), **Viewable Skill Progress (VSP)** (progress bars, `READY`/`MASTERED`/`MAXED` labels, and HUD/sound alerts), **The Penwick Papers** (`GoverningAttributes` curve & `SkillPerLevel`), **Training Service Overhaul (TSO)** (hall quality caps, pricing, vitals, Mercantile tallies), **RoleplayRealism (Refined Training)** (Refined Training caps, variable pricing, `"Train for a week"`) & **RoleplayRealism-Items** + **Roleplay and Realism Items Armor Adds** (templates `513..526` and `7580..7581` Coif/Mitts, proportional Mail/Brigandine AC scaling, two-tone leather/stud dyeing), **Tome of Battle** & **Tome of Battle Addendum** (Power Attack Mode 1 custom bonus scaling, dual-wield off-hand atlas tinting, 2H Warhammer polearm follow-ups, multi-target cleave cascades, and templates `1307..1309`), **Vanilla Combat Event Handler**, **Skill Books**, and **UsefulConsoleCommands (`openshop`)**.

* **Save/Load Persistence:** Automatically serializes custom skill tiers, levels, accumulated uses, unlock states and partial condition progress, custom class placeholder mappings, custom item enchantments, and custom skill books per save slot.

---

## Documentation & SDK Guides

* **[`Registering & Integrating Custom Skills Guide.md`](Docs/Registering%20&%20Integrating%20Custom%20Skills%20Guide.md)** — Full `RegisterSkill` payload schema, hidden/unlockable skill configuration, starting tier values, advancement multipliers, loot eligibility, Skill Books configuration, and guild setup.
* **[`Custom Material API.md`](Docs/Custom%20Material%20API.md)** — Complete `RegisterMaterial` payload schema, offensive/defensive target, weapon-type, and material modifiers, elemental/poison resistances, visual tinting/silhouettes, and loot/shop integration.
* **[`EventKeysReference.md`](Docs/EventKeysReference.md)** — Complete catalog of all **190+ built-in gameplay event keys** (including all 29 composite contextual events and incoming armor/unarmored hit events) and the XP calculation formula.
* **[`CustomEventsGuide.md`](Docs/CustomEventsGuide.md)** — How to emit your own custom event keys via `FireEvent`, hook vanilla skills with `RegisterVanillaTrigger`, unlock hidden skills, and dynamically unbind triggers at runtime.
* **[`ConsoleCommand.md`](Docs/ConsoleCommand.md)** — Full reference for all `csf_*` developer, material, HUD, and regression runner console commands.
* **[`Automated & Player Regression Test Guide.md`](Docs/Automated%20&%20Player%20Regression%20Test%20Guide.md)** — Technical and player-focused verification guide for all **17 automated test suites** (`csf_run_all_tests`, including opt-in **Suite 17** `vampire`).
* **[`ExampleCustomSkillMod.cs`](Docs/ExampleCustomSkillMod.cs)** — Complete zero-dependency C# custom skill integration template.
* **[`ExampleCustomMaterialMod.cs`](Docs/ExampleCustomMaterialMod.cs)** — Complete zero-dependency C# custom weapon & armor material integration template.

---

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
| **`GetPendingCreationSkills`** | *(null / ignored)* | `List<Dictionary<string, object>>` | Exports staged custom skill selections and pending creation bonuses during Custom Class Creation. |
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
| **`RegisterMaterial`** | `Dictionary<string, object>` or `CustomMaterialDefinition` | `bool` (success) | Registers or updates a custom weapon/armor material definition (`MaterialValue >= 10` or deterministic FNV-1a hash `>= 1000`). |
| **`UpdateMaterial`** | `Dictionary<string, object>` (`MaterialId` or `MaterialValue` + fields to patch) | `bool` (success) | Partially updates properties on an existing custom material in place. |
| **`UnregisterMaterial`** | `string` (`MaterialId`), `int` (`MaterialValue`), or `Dictionary<string, object>` | `bool` (removed) | Removes a registered custom material definition. |
| **`ApplyMaterial`** | `Dictionary<string, object>` (`Item`, `MaterialId` or `MaterialValue`) or `object[]` (`{ item, materialIdOrValue }`) | `bool` (success) | Applies `nativeMaterialValue`, formatted `"{DisplayName} {ItemName}"` name, `DyeColor`, and value/weight/condition multipliers to a `DaggerfallUnityItem`. |
| **`GetMaterial`** | `string` (`MaterialId`), `int` (`MaterialValue`), or `Dictionary<string, object>` | `Dictionary<string, object>` or `null` | Queries a registered material's properties, `Tags`, and `CustomProperties`. |
| **`GetRegisteredMaterials`** | *(null / ignored)* | `List<Dictionary<string, object>>` | Exports all currently registered custom materials. |
| **`GetEquippedCustomMaterials`** | *(null / ignored)* | `Dictionary<string, int>` | Returns active `MaterialId`s and equipped piece counts currently worn by the player. |
| **`RollCustomMaterialLoot`** | `ItemCollection` or `Dictionary<string, object>` (`Items`, optional `ForShop`, `ConversionChance`, `PlayerLevel`) | `int` (items converted) | Runs weighted loot/shop custom material conversion on an `ItemCollection`. |
| **`GetItemMaterial`** | `DaggerfallUnityItem` or `Dictionary<string, object>` (`Item`) | `Dictionary<string, object>` or `null` | Exports the registered custom material definition applied to `Item`, or `null` if vanilla/unregistered. |
| **`GetMaterialsByTag`** | `string` (`Tag`) or `Dictionary<string, object>` (`Tag`) | `List<Dictionary<string, object>>` | Returns all registered materials whose `Tags` list contains the specified tag (case-insensitive). |
| **`HasMaterial`** | `string` (`MaterialId`), `int` (`MaterialValue`), `DaggerfallUnityItem`, or `Dictionary<string, object>` | `bool` (exists) | Checks whether a material ID/value is registered or whether an item has a registered custom material. |
| **`CanMaterialHitTarget`** | `Dictionary<string, object>` (`Target`, plus `Item`, `MaterialId`, or `MaterialValue`) | `bool` (can hit) | Evaluates `MinMetalToHit`, `IgnoreMaterialCheck`, `CanHitTiers`, `CanHitTargets`, and `EquivalentTier` against `Target`. |
| **`CreateCustomMaterialItem`** | `Dictionary<string, object>` (`ItemGroup`, `TemplateIndex`, `MaterialId` or `MaterialValue`, optional `Count`, `Gender`, `Race`) | `DaggerfallUnityItem` or `null` | Creates a new `DaggerfallUnityItem` and applies the custom material in one call. |

---

## Mod Load Order & Compatibility

* **Zero Harmony Dependencies:** Built entirely on Daggerfall Unity's public `UIWindowFactory`, `OnWindowChange`, `IHasModSaveData`, and native gameplay event hooks for maximum cross-platform and mod-list stability.
* **Built-In Compatibility Bridges:** Automatically detects and integrates with **SphincterVision Attacks! (SVA v2.9)** (including **SphincterVision Attacks! Short Bow** and **SphincterVision Improved Shields**), **Physical Combat and Armor Overhaul (PCAO v1.44)**, **SphincterVision Battle of Wills (`BoW` & `Hybrid: BoW + MM`)**, **MightyMagick**, **Daggerfall Enemy Expansion (`DEX`)**, **Notice Boards**, **Viewable Skill Progress**, **The Penwick Papers**, **Training Service Overhaul**, **RoleplayRealism (Refined Training)**, **RoleplayRealism-Items**, **Tome of Battle**, **Tome of Battle Addendum**, **Vanilla Combat Event Handler**, and **Skill Books**.
* **Recommended Load Order:**
  1. **Vanilla Combat Event Handler (VCEH)** (required above PCAO, TOB, and Weapon Widget)
  2. Core gameplay, combat & item expansion mods in dependency order: **RoleplayRealism** -> **Meaner Monsters** / **SphincterVision Attacks!** / **PhysicalCombatAndArmorOverhaul** -> **SphincterVision Attacks! Short Bow** / **SphincterVision Improved Shields** -> **RoleplayRealism-Items** -> **Tome of Battle** -> **Weapon Widget** -> **Tome of Battle Addendum** (SVA/PCAO must load after **RoleplayRealism** and before **RoleplayRealism-Items**; **Weapon Widget** and **Tome of Battle Addendum** must load after **Tome of Battle**)
  3. Magic, UI, progression & book mods (**MightyMagick**, **Skill Books**, **The Penwick Papers**, **Viewable Skill Progress**, **Training Service Overhaul**)
  4. **CustomSkillFramework** (below all combat, item, and weapon-visual mods so CSF wraps their `FormulaHelper` overrides cleanly)
  5. Individual custom skill and custom material mods (e.g., *Mounted Combat & Horsemanship*, *Animal Taming*, *Necromancy*, *Exotic Materials*)
* **Other UI Overhaul Mods:** If you use another mod that replaces the Character Sheet (`UIWindowType.CharacterSheet`) or Custom Class Creation (`CreateCharCustomClass`) windows, place **CustomSkillFramework** below it in the load order so custom skills render properly.

---

## Debug Console Commands (`~`)

See **[`ConsoleCommand.md`](Docs/ConsoleCommand.md)** for complete syntax and examples:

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
* `csf_test_material [optionalMaterialId] [optionalDisplayName...] [optional hybrid|weapon|armor|poison]` — Registers a pre-configured test custom material (`hybrid`, `weapon`, `armor`, or `poison`).
* `csf_apply_material [materialIdOrName...] [optionalItemType]` — Applies a registered custom material to your equipped weapon/armor or spawns a new item with that material applied.
* `csf_materials` — Lists all registered custom materials, stats, multipliers, and active equipped piece counts.
* `csf_remove_material [materialIdOrName...]` — Unregisters a custom material by `MaterialId`, `MaterialValue`, or `DisplayName`.
* `csf_material_ui` — Opens the interactive Debug Inspector directly onto the **Materials** tab.
* `csf_equipped_ui` — Opens the interactive Debug Inspector directly onto the **Equipped Gear & Combat Modifiers** tab.
* `csf_combat_hud [all|outgoing|incoming|formulas|off]` (alias: `csf_hit_hud`) — Toggles the live **Combat HUD Overlays** showing real-time outgoing/incoming hit & damage breakdowns and active formula overrides.
* `csf_run_all_tests [optionalFilter]` — Runs the automated regression test runner sequentially across frames (`1`–`9`, `11`–`13`, `15`, & `16` plus Suite 14 physics by default, `ui` to include Suite 10 UI coroutine tests, `all` to chain both Suite 14 and Suite 10, or `1`..`17` / suite keyword including opt-in Suite 17 `vampire`).