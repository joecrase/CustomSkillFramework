# CustomSkillFramework (v1.3) — Console Commands Reference

Open the Daggerfall Unity console (`~` / backtick key by default) to run any of the commands below.

> **Multi-Word Names & Quoting:** All `CustomSkillFramework` commands support multi-word skill names and guild names **both with and without quotes** (e.g., `csf_set_skill Mounted Combat 35` and `csf_set_skill "Mounted Combat" 35` both work). Most commands also accept either a skill's **Display Name** (e.g., `Mounted Combat`) or its internal **SkillId** (e.g., `MountedCombatMod.MountedCombat`).

---

## 1. Inspection & Diagnostics

### `csf_help [optionalFilter]`
Lists all `CustomSkillFramework` console commands and their usage descriptions, or filters the list by keyword.
* **Arguments:**
  * `optionalFilter` *(optional)* — Keyword to filter command names or descriptions (case-insensitive).
* **Examples:**
  ```text
  csf_help
  csf_help guild
  csf_help loot
  csf_help book
  ```

### `csf_status`
Prints a summary of all currently registered custom skills, including their `SkillId`, lock status (`[LOCKED]` if still hidden/locked), career tier (`Primary`, `Major`, `Minor`, `Miscellaneous`), base level, live modified level (if buffed/drained), accumulated uses, and current cycle level-up gains.
* **Example:**
  ```text
  csf_status
  ```

### `csf_debug_ui`
Toggles the interactive **Live Skill & Advancement Inspector** GUI overlay.
* Shows character level-up progress (`Qualifying Skill-Ups Gained` and `Progress to Next Level`, respecting Penwick Papers' `SkillPerLevel` if active).
* Displays every custom and vanilla skill with clickable sortable headers (`Skill Name`, `Category`, `Level`, `Current Uses`, `Uses Needed`, `Progress`), a text filter, and a `Show Vanilla Skills` toggle. Locked custom skills appear with a `[LOCKED]` suffix.
* **Example:**
  ```text
  csf_debug_ui
  ```

### `csf_debug [optional on|off]`
Toggles verbose `[TRACE]` diagnostic logging in `Player.log` and the Unity Console (logs all fired event keys, trigger matches, unlock condition progress, advancement checks, guild hooks, and compatibility checks).
* **Arguments:**
  * `on` / `1` / `true` — Enables trace logging.
  * `off` / `0` / `false` — Disables trace logging.
  * *(Omitted)* — Toggles the current state.
* **Examples:**
  ```text
  csf_debug
  csf_debug on
  csf_debug off
  ```

---

## 2. Skill Levels, Uses & Advancement

### `csf_set_skill [displayName...] [level]`
**Alias:** `setcustomskill [displayName...] [level]`  
Manually sets a custom skill's base level (`1–100`) and resets its accumulated uses to `0`.
* **Arguments:**
  * `displayName...` — Registered custom skill's Display Name or `SkillId`.
  * `level` — Target skill level (`1` to `100`).
* **Examples:**
  ```text
  csf_set_skill Foraging 45
  csf_set_skill "Mounted Combat" 60
  setcustomskill Necromancy 75
  ```

### `csf_raise_skills [optionalDisplayName...]`
**Alias:** `raiseskill [optionalDisplayName...]`  
Forces an immediate custom skill advancement evaluation—or immediately levels up one specific custom skill by `1%` (if below cap).
* **Arguments:**
  * `optionalDisplayName...` *(optional)* — If specified, fills that skill's uses and triggers an immediate advancement check for it; if omitted, evaluates all unlocked custom skills whose accumulated uses already meet their threshold.
* **Examples:**
  ```text
  csf_raise_skills
  csf_raise_skills Horsemanship
  raiseskill "Animal Taming"
  ```

### `csf_tally [skillIdOrDisplayName...] [amount]`
Sends a `TallySkill` `ModMessage` to add raw skill uses to a custom skill without immediately forcing an advancement check (note: tallies are suppressed while a skill is locked/hidden).
* **Arguments:**
  * `skillIdOrDisplayName...` — Registered custom skill's `SkillId` or Display Name.
  * `amount` — Number of raw uses to add (`short`).
* **Examples:**
  ```text
  csf_tally TestMod.Foraging 5
  csf_tally "Mounted Combat" 10
  ```

---

## 3. Modifiers & Skill Checks

### `csf_buff [displayName...] [amount] [optionalDurationSeconds] [optionalSourceId]`
Applies, updates, or clears a live fortify/drain modifier on a custom skill.
* **Arguments:**
  * `displayName...` — Registered custom skill's Display Name or `SkillId`.
  * `amount` — Integer modifier (`+15` to fortify, `-10` to drain, `0` to clear the modifier).
  * `optionalDurationSeconds` *(optional)* — Duration in **in-game world seconds** before the modifier expires automatically (`0` or omitted = persistent until cleared).
  * `optionalSourceId` *(optional)* — Custom source identifier for stacking separate buffs (defaults to `"ConsoleDebugBuff"`).
* **Examples:**
  ```text
  csf_buff Foraging 15
  csf_buff "Mounted Combat" -10 3600
  csf_buff Foraging 20 0 PotionOfForaging
  csf_buff Foraging 0
  ```

### `csf_roll [displayName...] [optionalDifficulty]`
Executes a one-call vanilla-parity `RollSkillCheck` (`d100`) on a custom skill and prints the roll, calculated success chance, live/base skill levels, and automatic tally award (`+3` on success, `+1` on failure).
* **Arguments:**
  * `displayName...` *(optional, defaults to `"Foraging"`)* — Registered custom skill's Display Name or `SkillId`.
  * `optionalDifficulty` *(optional, defaults to `0`)* — Integer difficulty penalty subtracted from success chance.
* **Examples:**
  ```text
  csf_roll
  csf_roll Foraging 15
  csf_roll "Animal Taming" -10
  ```

---

## 4. Enchanting, Random Magic Loot & Skill Books

### `csf_enchant [displayName...] [optionalAmount]`
Enchants your **first currently equipped item** with `Fortify [Custom Skill]` (and immediately syncs the live fortify modifier). If no item is equipped, spawns a new enchanted **Amulet** in your inventory.
* **Arguments:**
  * `displayName...` *(optional, defaults to `"Foraging"`)* — Registered custom skill's Display Name or `SkillId`.
  * `optionalAmount` *(optional, defaults to `15`)* — Integer fortify/drain magnitude.
* **Examples:**
  ```text
  csf_enchant
  csf_enchant Necromancy 20
  csf_enchant "Mounted Combat" 10
  ```

### `csf_test_loot [optionalSkillName | sim] [optionalCount]`
Spawns a physical loot pile at your feet containing vanilla-parity `"[Item] of [Custom Skill]"` magic items, or simulates magic loot drop rates.
* **Modes & Arguments:**
  * **Spawn Loot Pile:** `csf_test_loot [optionalSkillName] [optionalCount]` — Spawns `1–20` custom-skill magic items (`default = 1`) at your feet for a specific skill (or random loot-eligible custom skills if omitted).
  * **Simulate Odds:** `csf_test_loot sim [optionalRolls]` — Simulates `1–10000` magic item drops (`default = 500`) using exact vanilla template parity (`K / (N + K)`) and reports per-skill hit counts.
* **Examples:**
  ```text
  csf_test_loot
  csf_test_loot 5
  csf_test_loot Necromancy 3
  csf_test_loot "Mounted Combat"
  csf_test_loot sim 1000
  ```

### `csf_test_book [optionalSkillName...] [optional basic|adv]`
Adds custom skill books directly to your inventory when Ralzar's **Skill Books** mod is active (logs a warning and spawns nothing if **Skill Books** is not installed/enabled).
* **Arguments:**
  * *(No arguments)* — Generates **1 Basic + 1 Advanced** skill book for **every** registered custom skill eligible for books (`AllowSkillBook = true`, and either unlocked or `AllowBookWhileHidden = true`).
  * `optionalSkillName...` *(optional)* — Target registered custom skill's Display Name or `SkillId` (defaults to random book-eligible skill if only `basic` or `adv` is passed).
  * `optional basic|adv` *(optional)* — Pass `basic` for only the Basic book, or `adv` / `advanced` for only the Advanced book (defaults to both).
* **Examples:**
  ```text
  csf_test_book
  csf_test_book Horsemanship
  csf_test_book "Mounted Combat" adv
  csf_test_book Necromancy basic
  ```

---

## 5. Sandbox Registration, Hidden Skills, Triggers & Guild Testing

### `csf_test_register [skillId] [displayName...]`
Registers a test custom skill via the `RegisterSkill` `ModMessage` API (`GoverningStat = Intelligence`, `AdvancementMultiplier = 1.0`).
* **Arguments:**
  * `skillId` *(optional, defaults to `"TestMod.Foraging"`)* — Unique skill identifier.
  * `displayName...` *(optional, defaults to `"Foraging"`)* — UI display name.
* **Examples:**
  ```text
  csf_test_register
  csf_test_register MyMod.Alchemy "Herb Lore"
  ```

### `csf_test_hidden [skillId] [displayName] [optionalUnlockEventKey] [optionalShowInGuild:true|false]`
Registers a locked/hidden test custom skill (`StartHidden = true`) via `RegisterSkill` so you can test unlock conditions and locked guild training messages.
* **Arguments:**
  * `skillId` *(optional, defaults to `"TestMod.Runecrafting"`)* — Unique skill identifier.
  * `displayName` *(optional, defaults to `"Runecrafting"`)* — UI display name (quote if multi-word).
  * `optionalUnlockEventKey` *(optional, defaults to `"OnJournalOpened,OnSpellbookOpened"`)* — Comma-separated list of unlock event keys or `+` AND-expressions (e.g., `"OnJournalOpened + OnAutomapOpened,OnSpellbookOpened"`).
  * `optionalShowInGuild` *(optional, defaults to `true`)* — `true` or `false` for `ShowInGuildTrainingWhileHidden`.
* **Examples:**
  ```text
  csf_test_hidden
  csf_test_hidden MyMod.Astrology Astrology "OnSpellbookOpened" true
  csf_test_hidden MyMod.VoidMagic "Void Magic" "OnEnterDungeon + OnMidnight" false
  ```

### `csf_test_trigger [skillId] [eventKey] [flatAmount]`
Binds a built-in or custom gameplay `EventKey` to a custom skill via `RegisterTrigger`.
* **Arguments:**
  * `skillId` *(optional, defaults to `"TestMod.Foraging"`)* — Target custom skill's `SkillId`.
  * `eventKey` *(optional, defaults to `"OnVanillaSkill:Running"`)* — Event key to listen for.
  * `flatAmount` *(optional, defaults to `3`)* — Flat skill uses granted per trigger.
* **Examples:**
  ```text
  csf_test_trigger
  csf_test_trigger TestMod.Foraging OnIngredientCollected 2
  csf_test_trigger TestMod.Foraging OnWildernessTravelMinute 4
  ```

### `csf_unbind_trigger [skillIdOrDisplayName] [eventKey]`
Unbinds a specific gameplay event trigger from a custom skill via the `UnregisterTrigger` `ModMessage` API.
* **Arguments:**
  * `skillIdOrDisplayName` — Target custom skill's `SkillId` or Display Name.
  * `eventKey` — Exact event key to remove (e.g., `OnEnemyPacified`, `OnWildernessTravelMinute`).
* **Examples:**
  ```text
  csf_unbind_trigger TestMod.Foraging OnIngredientCollected
  csf_unbind_trigger "Mounted Combat" OnRidingMinute
  ```

### `csf_unbind_all_triggers [skillIdOrDisplayName...]`
Unbinds **all** gameplay event triggers from a custom skill via the `UnregisterAllTriggersForSkill` `ModMessage` API.
* **Arguments:**
  * `skillIdOrDisplayName...` — Target custom skill's `SkillId` or Display Name.
* **Examples:**
  ```text
  csf_unbind_all_triggers TestMod.Foraging
  csf_unbind_all_triggers "Mounted Combat"
  ```

### `csf_test_vanilla_trigger [vanillaSkill] [eventKey] [flatAmount]`
Binds a gameplay event trigger to a **vanilla Daggerfall skill** via the `RegisterVanillaTrigger` `ModMessage` API.
* **Arguments:**
  * `vanillaSkill` *(optional, defaults to `"Stealth"`)* — Vanilla `DFCareer.Skills` enum name (e.g., `Stealth`, `Running`, `Medical`, `ShortBlade`).
  * `eventKey` *(optional, defaults to `"OnJournalOpened"`)* — Event key to listen for.
  * `flatAmount` *(optional, defaults to `3`)* — Flat skill uses granted per trigger.
* **Examples:**
  ```text
  csf_test_vanilla_trigger
  csf_test_vanilla_trigger Stealth OnTownNightSneakMinute 2
  csf_test_vanilla_trigger Medical OnDiseaseCured 5
  ```

### `csf_unbind_vanilla_trigger [vanillaSkill] [eventKey]`
Unbinds a specific gameplay event trigger from a **vanilla Daggerfall skill** via the `UnregisterVanillaTrigger` `ModMessage` API.
* **Arguments:**
  * `vanillaSkill` — Vanilla `DFCareer.Skills` enum name (e.g., `Stealth`, `Running`, `Medical`).
  * `eventKey` — Exact event key to remove.
* **Examples:**
  ```text
  csf_unbind_vanilla_trigger Stealth OnTownNightSneakMinute
  csf_unbind_vanilla_trigger Medical OnDiseaseCured
  ```

### `csf_test_guild [displayName] [guildName...]`
Binds a registered custom skill to a guild with both `AvailableForTraining = true` and `CountsForRank = true`.
* **Arguments:**
  * `displayName` *(optional, defaults to `"Foraging"`)* — Registered custom skill's Display Name or `SkillId`.
  * `guildName...` *(optional, defaults to `"Mages Guild"`)* — Target guild name (e.g., `Mages Guild`, `Fighters Guild`, `Thieves Guild`, `Dark Brotherhood`).
* **Examples:**
  ```text
  csf_test_guild
  csf_test_guild Foraging "Mages Guild"
  csf_test_guild "Mounted Combat" Fighters Guild
  ```

### `csf_test_guild_promo [reputation] [guildName...]`
Sets your guild reputation (plus minimum social faction reputations for Scholars, Commoners, and Underworld) and rewinds the 28-day rank cooldown so you can immediately test guild joining or rank promotion at a guild NPC.
* **Arguments:**
  * `reputation` *(optional, defaults to `50`)* — Target guild reputation.
  * `guildName...` *(optional, defaults to `"Mages Guild"`)* — Target guild (`Mages Guild`, `Fighters Guild`, `Thieves Guild`, `Dark Brotherhood`).
* **Examples:**
  ```text
  csf_test_guild_promo
  csf_test_guild_promo 60 "Mages Guild"
  csf_test_guild_promo 40 Fighters Guild
  ```
---

## 6. Automated Regression Testing

### `csf_run_all_tests [optionalFilter]`
Executes the built-in automated regression test runner (`CustomSkillTestRunner`) sequentially across Unity frames against live framework APIs, math formulas, triggers, hidden skill unlocks, guild hooks, enchantments, custom materials, live 3D combat, magic schools, poisons/diseases, DFU reflection bindings, third-party mod compatibilities, and optional coroutine flows—cleaning up all temporary `CSF.SelfTest.*` artifacts automatically afterward.
* **Arguments:**
  * *(Omitted)* — Runs all **14 default synchronous suites** (`1`–`9`, `11`–`13`, `15`–`16`) plus **Suite 14** (live 3D physics coroutine) without opening UI windows (excludes opt-in **Suite 17**).
  * `all` — Runs all **14 default synchronous suites**, then chains **Suite 14** (3D physics coroutine) and **Suite 10** (UI coroutine) sequentially across frames.
  * `ui` — Runs all **14 default synchronous suites** plus **Suite 10** (opens, tests, and closes Character Sheet, Guild Training, Item Maker, Inventory Tooltip, Custom Class Creation, and Add Bonus Skills windows).
  * `1`..`17` or `<keyword>` — Runs a single targeted suite by number or keyword (`registry`, `advancement`, `modifiers`, `triggers`, `hidden`, `guild`, `enchant`, `reflection`, `compat`, `ui`, `material`, `combat`, `magic`, `physics`, `sva`, `pcao`, `vampire`). **Suite 17** (`vampire`) is `OptInOnly` and runs only when explicitly requested.
* **Examples:**
  ```text
  csf_run_all_tests
  csf_run_all_tests all
  csf_run_all_tests ui
  csf_run_all_tests 12
  csf_run_all_tests magic
  csf_run_all_tests 17
  ```

## 7. Custom Material Testing & Inspection

### `csf_test_material [optionalMaterialId] [optionalDisplayName...] [optional hybrid|weapon|armor|poison]`
Registers a pre-configured test custom material via the `RegisterMaterial` `ModMessage` API so you can immediately test material formulas, tinting, tooltips, and equipment stacking in-game.
* **Presets (`optional hybrid|weapon|armor|poison` as final argument; `both` aliases to `hybrid`):**
  * `hybrid` *(default)* — Registers **`TestMod.AstralSteel`** (`"Astral Steel"`): Ebony-equivalent hybrid alloy with `DamageModifier = +4`, `ToHitModifier = +20%`, `CanHitTargets = ["Daedra"]`, `+6` damage vs. `Daedra` / `+4` vs. `Undead`, `ArmorRating = +14`, `FlatDamageReduction = 3`, `+25` Fire / `+15` Magic saves, `8` flat Fire DR, `0.75x` poison duration, `PerPiece` stacking (`MaxStackBonus = 15`), `0.85x` enchantment multipliers, `2.25x` value, `0.85x` weight, `1.4x` condition, and aquamarine dye/Mithril visual metal tint.
  * `weapon` — Registers **`TestMod.Daedrabane`** (`"Daedrabane"`): Silver-equivalent tier with `CanHitTargets = ["Daedra"]`, `DamageModifier = +4`, `ToHitModifier = +20%`, `+8` damage and `+15%` to-hit vs. `Daedra`, `WeaponEnchantmentMultiplier = 0.75`, `ValueMultiplier = 2.0x`, `WeightMultiplier = 0.9x`, `ConditionMultiplier = 1.25x`, and red dye/silver visual metal tint.
  * `armor` — Registers **`TestMod.Wardplate`** (`"Wardplate"`): Ebony-equivalent tier with `ArmorRating = +12`, `FlatDamageReduction = 3`, `+4` damage reduction and `+10%` evasion vs. `Undead`, `+30` Fire save, `+20` Poison save, `10` flat Fire damage reduction, `0.5x` poison duration, `DefenseStackMode = "PerPiece"`, `MaxStackBonus = 15`, `ArmorEnchantmentMultiplier = 1.0`, `ValueMultiplier = 2.5x`, `WeightMultiplier = 0.85x`, `ConditionMultiplier = 1.5x`, and blue dye/silver visual metal tint.
  * `poison` — Registers **`TestMod.Venomsteel`** (`"Venomsteel"`): Elven-equivalent tier with `DamageModifier = +2`, `ToHitModifier = +15%`, `50%` chance to inflict poison on hit, `ValueMultiplier = 1.8x`, `ConditionLossMultiplier = 1.25x`, and green dye/Orcish visual metal tint.
* **Custom ID & Display Name:**
  * You can override the preset's `MaterialId` and `DisplayName` by passing `[materialId] [displayName...]` before the optional preset keyword.
* **Examples:**
  ```text
  csf_test_material
  csf_test_material weapon
  csf_test_material armor
  csf_test_material poison
  csf_test_material MyMod.Starsteel "Star Steel" weapon
  ```


### `csf_apply_material [materialIdOrName...] [optionalItemType]`
Applies a registered custom material via the `ApplyMaterial` `ModMessage` API to an equipped item or spawns a new item in your inventory with that material applied.
* **Arguments:**
  * `materialIdOrName...` *(optional, defaults to the first registered custom material)* — Registered custom material's `MaterialId`, numeric `MaterialValue`, or `DisplayName` (supports multi-word names with or without quotes).
  * `optionalItemType` *(optional)* — If specified, spawns a new item of that type in your inventory with the material applied. Supported keywords:
    * **Vanilla:** `sword` (`longsword`), `dagger`, `axe` (`battleaxe`), `mace`, `bow` (`longbow`), `cuirass` (`armor`), `helm` (`helmet`), `shield` (`kiteshield`), `boots`, `gauntlets` (`gloves`), `greaves` (`legs`), `pauldrons`.
    * **`RoleplayRealism-Items` (when active):** `archersaxe` (`archeraxe`), `lightflail`, `hauberk`, `chausses`, `leftspaulder`, `rightspaulder`, `sollerets`, `jerkin`, `cuisse`, `brighelmet`, `brigboots`, `briggloves`, `leftvambrace`, `rightvambrace`.
    * **`Roleplay and Realism Items Armor Adds` (when active):** `coif`, `mitts`.
  * *(Omitted `optionalItemType`)* — Applies the material to your **currently equipped right-hand weapon** (or your **first equipped armor/shield piece** if the material is armor-only), or spawns a fresh Longsword / Cuirass in your inventory if nothing suitable is equipped.
* **Examples:**
  ```text
  csf_apply_material
  csf_apply_material Daedrabane
  csf_apply_material Wardplate cuirass
  csf_apply_material "Star Steel" dagger
  csf_apply_material "Astral Steel" archersaxe
  ```

### `csf_test_rri_armor [leather|fur|materialIdOrName...] [all]`
Spawns `RoleplayRealism-Items` armor sets into your inventory when the **RoleplayRealism-Items** mod is active.
* **Arguments:**
  * *(Omitted)* — Spawns all **12 custom-material R&R armors** (`515`–`526` with a zero-dye test material) plus the **7 R&R Leather armors** (`520`–`526`, `CurrentVariant = 0`) and **7 R&R Fur armors** (`520`–`526`, `CurrentVariant = 1`).
  * `leather` — Spawns only the **7 R&R Leather armors** (`520`–`526`).
  * `fur` — Spawns only the **7 R&R Fur armors** (`520`–`526`).
  * `materialIdOrName...` *(optional, followed by `all`)* — Spawns the **12 custom-material R&R armors** (`515`–`526`) using that registered custom material (and includes the Leather + Fur sets when `all` is appended).
* **Examples:**
  ```text
  csf_test_rri_armor
  csf_test_rri_armor leather
  csf_test_rri_armor fur
  csf_test_rri_armor Wardplate
  csf_test_rri_armor "Astral Steel" all
  ```

### `csf_test_leather_dye`
Registers 5 distinctly dyed test materials and spawns full armor sets into your inventory for **Vanilla Leather** (6 pieces in Emerald Green) plus all 4 **RoleplayRealism-Items** base armor sets (**Mail** in Cobalt Blue + Hot Pink leather, **Brigandine** in Crimson + Gold studs, **R&R Leather** in Amethyst, and **R&R Fur** in Glacier Cyan) so you can inspect metal-only, leather-only, and two-tone dyeing side by side.
* **Example:**
  ```text
  csf_test_leather_dye
  ```

### `csf_materials`

Prints a summary of all currently registered custom materials in the console, including each material's `DisplayName`, `MaterialId`, deterministic or explicit `MaterialValue`, `EquivalentTier`, active equipped piece count (`[EQUIPPED xN]`), weapon damage/to-hit modifiers, armor rating/flat damage reduction, and value/weight/enchantment multipliers.
* **Example:**
  ```text
  csf_materials
  ```

### `csf_remove_material [materialIdOrName...]`
Unregisters a custom material by `MaterialId`, numeric `MaterialValue`, or `DisplayName` via the `UnregisterMaterial` `ModMessage` API.
* **Arguments:**
  * `materialIdOrName...` — Registered custom material's `MaterialId`, `MaterialValue`, or `DisplayName`.
* **Examples:**
  ```text
  csf_remove_material Daedrabane
  csf_remove_material TestMod.Wardplate
  ```

### `csf_material_ui`
Opens the interactive **Debug Inspector** (`CustomSkillDebugOverlay`) directly onto the **Materials** tab.
* Displays all registered custom materials alongside DFU's vanilla weapon and armor materials (toggleable via `Show Vanilla Materials`), with clickable sortable headers (`Material Name`, `Tier`, `Dmg / Hit`, `Armor / DR`, `Ench (W/A)`, `Val / Wt`), a text filter, equipped piece badges (`[xN]`), and a click-to-inspect detail drawer with one-click **`Spawn Sword`**, **`Spawn Cuirass`**, and **`Apply to Right-Hand`** buttons.
* **Example:**
  ```text
  csf_material_ui
  ```

### `csf_equipped_ui`
Opens the interactive **Debug Inspector** (`CustomSkillDebugOverlay`) directly onto the **Equipped Gear & Combat Modifiers** tab.
* Displays a live breakdown of every currently equipped weapon, shield, and armor slot, active custom material and custom skill modifiers, aggregated physical/elemental damage reductions, saving throw bonuses, and target-specific combat multipliers.
* **Example:**
  ```text
  csf_equipped_ui
  ```

### `csf_combat_hud [all|outgoing|incoming|formulas|off]`
**Alias:** `csf_hit_hud [all|outgoing|incoming|formulas|off]`  
Controls the live **Combat HUD Overlays** (`CombatToHitHudOverlay` and `CombatIncomingHudOverlay`), showing real-time outgoing player attack rolls, incoming enemy attack/damage breakdowns, and active formula override providers.
* **Arguments:**
  * *(Omitted)* — Toggles all three panels (`Outgoing + Incoming + Formulas`) on or off.
  * `all` / `on` — Shows Outgoing, Incoming, and Formulas panels.
  * `outgoing` / `out` / `player` — Shows Outgoing (`Player -> Enemy`) panel only.
  * `incoming` / `in` / `enemy` — Shows Incoming (`Enemy -> Player`) panel only.
  * `formulas` / `formula` — Shows active formula provider overrides only.
  * `off` / `close` / `hide` — Hides all Combat HUD panels.
* **Examples:**
  ```text
  csf_combat_hud
  csf_combat_hud all
  csf_combat_hud incoming
  csf_combat_hud off
  csf_hit_hud
  ```

