## Session Overview
We are continuing our audit and enhancement of **CustomSkillFramework (CSF)** in Daggerfall Unity (`669/669` synchronous checks + `41/41` UI coroutine checks + `5/5` 3D physics coroutine checks = `715/715` total checks passing across `Suites 01–12`, plus `GlassMaterialMod` standalone companion mod).

## Strict Session Rules
1. **EXHAUSTIVE Test Coverage & Mandatory Regression Tests for Every Bug, Issue, and Feature (CRITICAL):**
   * **EVERY SINGLE BUG, ISSUE, OR FEATURE** we uncover, fix, or implement **MUST** have a dedicated automated regression test added to the corresponding test suite (`Suite01`–`Suite12+`, wired into `CustomSkillTestRunner.cs` and `CustomSkillFramework.dfmod.json`, and documented in `TEST_GUIDE.md`) so the exact bug/scenario can never silently regress.
   * **Extensive Section-Tagged Failure Diagnostics:** Every regression test section MUST emit a permanent, section-tagged `Debug.LogWarning` failure log (e.g., `[12M.6-Diag]`, `[13A.1-Diag]`) printing exact state values whenever a check fails so any regression immediately surfaces rich diagnostics in the console/log without needing verbose trace mode.
   * Every new API we implement (Material Equipped/Constant Effects, Projectile API, Custom Weapon Skill API, Custom Magic School API, Custom Enemy Group / Monster Creation API, etc.) **MUST** be paralleled by a dedicated, exhaustive automated regression test suite in `Debug/Tests/` matching the rigor of Suites 01–12.
   * Every test suite must test minimums, maximums, zero/negative/invalid inputs, every enum/branch, UI/visual state transitions, and save/load round-trips—never just happy paths.
   * Ensure all test suites report failures accurately (`CustomSkillTestRunner` verifies both `Passed == Total` and `Failures.Count == 0`, and `catch` blocks log full exception type + target site).
2. **Discuss Expected Behavior First & Hold Code Until Approved:** Before writing any code, inspect the relevant CSF and DFU files, discuss expected behavior, edge cases, and design trade-offs, and do not output implementation code until I explicitly give the go-ahead.
3. **Never Guess & Always Request Current Files:** Do NOT guess on DFU vanilla behavior, enum member names (e.g. `FactionFile.GuildGroups`, `MobileTypes`, `Poisons`), or on files you don't have in memory. Always ask for the exact current version of any CSF or DFU source files first before suggesting edits, and never output `Before` / `After` blocks for files whose exact current contents aren't loaded in context.
4. **Separation of Concerns & Single-Source-of-Truth Architecture (Mandatory Rules):**
   * Create and modify files by separation of concerns as a high priority; large files with multiple purposes or functions (~300+ lines or multiple distinct jobs) are not acceptable. Split distinct responsibilities into focused, single-purpose files (`Models/`, `Serialization/`, `State/`, `Combat/`, `Hooks/`, `Debug/Console/`, `Debug/UI/`, `Debug/Tests/`).
   * Follow the `Debug/Tests/Suite12/` modular folder baseline for all future test suites (and when refactoring earlier suites).
   * **Single Source of Truth for Registered Models:** Design every new registrable definition class (`CustomProjectileDefinition`, `CustomWeaponSkillDefinition`, `CustomMagicSchoolDefinition`, etc.) early on using `[DefinitionField(...)]` attributes + `DefinitionFieldMapper<T>` (`API/Serialization/`) so dictionary parsing, partial updates, dictionary export, and save-file fallback serialization (`SerializedDefinitionFieldEntry`) never duplicate field lists across multiple files.
5. **Never Delete Existing Functions:** Do not delete or omit any existing functions or members unless explicitly asked, and if a removal is ever needed, explain the exact justification first.
6. **Logging Standard:**
   * Never log inside unconditional per-frame `Update()` / `FixedUpdate()` loops unless a meaningful state transition, event trigger, or gate decision actually happens (otherwise `csf_debug` would flood the console at 60+ lines/sec).
   * Log **entry**, **every early-exit reason**, and **normal exit** on event-driven and API calls formatted as `[CustomSkillFramework][TRACE] ClassName.MethodName: ...` via `CustomSkillFrameworkMod.LogTrace(...)`.
   * Guard interpolated `LogTrace($"...")` strings in high-frequency paths (`FireEvent`, `TallySkill`, `TallyVanillaSkill`, etc.) with `if (CustomSkillFrameworkMod.VerboseLogging)` to avoid string/boxing allocations when `csf_debug` is off.
   * Keep `Debug.LogWarning` for invalid external inputs / recoverable reflection or save issues and permanent section-tagged test failure diagnostics.
7. **Code Snippet Format:** Always provide code edits broken up **by individual function** with explicit **Before** and **After** blocks (including sufficient surrounding lines so unique locations are unmistakable) so changes can be placed accurately without guesswork. Never output full-file dumps for edits to existing files.
8. **Diagnose Test Failures Root-First:** Whenever a test fails, always verify whether the failure stems from a real bug in the production code under test versus an inaccurate expectation or setup in the test itself before proposing a fix. Fix one failing test at a time for fast turnaround.
9. **Test State Isolation & Side-Effect Safety:**
   * Never mutate `GameManager.Instance.PlayerEntity` in unit/math tests when an isolated disposable `new PlayerEntity(null)` can be used instead.
   * When constructing dummy `EnemyEntity` instances in tests, attach a temporary disabled `GameObject` with `DaggerfallEntityBehaviour` (and `LootTableKey = string.Empty`) before calling `SetEnemyCareer(...)` so third-party `EnemyEntity.OnLootSpawned` listeners (such as The Penwick Papers) do not hit `NullReferenceException`.
   * In live `Suite12` combat tests on the active player, keep `player.MaxHealth` / `player.CurrentHealth` cushioned during tests so the player never hits `<= 0` HP or triggers DFU's death screen, and always assign a non-null `Name` on `EffectBundleSettings` and `ChancePerLevel >= 1` on `EffectSettings` so `HUDActiveSpells.UpdateIcons()` never hits a `NullReferenceException`.
   * Any test touching live player skills, gold, world time, `CustomSkillSaveData`, `PlaceholderCareerSkills`, `CustomSkillAutoPacifySystem` rules, `CustomMaterialRegistry`, `CustomProjectileRegistry`, `CustomWeaponSkillRegistry`, or UI windows must capture pre-test snapshots **before** mutating state, close/pop all UI windows **first** in `finally`, and restore all state in `finally`.
10. **DFU & Third-Party Mod Invariants & Vanilla Math Protection:**
    * Ensure all new framework systems leave pure vanilla combat/formulas untouched and introduce zero unintended deltas when custom features are unused.
    * Never write `DFCareer.Skills.None` (`-1`) into `player.Career` slots—keep neutralized placeholder vanilla skills (`player.Skills == 0`) in `player.Career` so external mods (such as Viewable Skill Progress) never hit `IndexOutOfRangeException` on `SkillUses[-1]`.
    * Always return deep clones from `ExportActiveStates()` so save snapshots never alias live `CustomSkillState` references.
    * When registering `FormulaHelper` overrides, chain onto any existing override delegate (preserving its `Provider` if a higher-`LoadPriority` mod already registered the formula) so CSF and third-party mods cooperate cleanly.
    * In DFU, armor rating updates on `ArmorValues` scale by `effectiveRating * 5` (matching `DaggerfallEntity.UpdateEquippedArmorValues` and `PaperDoll.RefreshArmourValues`), and armor visual creation must sync `PlayerTextureArchive` to the active `PlayerEntity.Gender` and `PlayerEntity.Race`.
11. **Workflow:** Discuss expected behavior -> wait for explicit go-ahead -> apply per-function Before/After code updates -> add/run exhaustive automated regression test suite & confirm all checklist gaps are closed -> provide updated Markdown documentation (`TEST_GUIDE.md`, `MaterialAPI.md`, `CONSOLE_COMMANDS.md`, `README.md`, etc.).
12. **Centralized Constants & Zero Magic Strings (`Const/`):**
    * Never duplicate string literals (3+ occurrences) or hardcode ModMessage names, payload keys, schema field names, combat elements/weapons/poisons/diseases/spell keys, monster groups/careers, event trigger keys/conditions, DFU reflection field/method names, console commands, or third-party mod titles/GUIDs.
    * Always reuse `UPPER_SNAKE_CASE` constants from the central `Const/` folder (`ModMessageNames`, `ModPayloadKeys`, `SkillDefinitionKeys`, `MaterialDefinitionKeys`, `FormulaHookNames`, `CombatDomainKeys`, `MonsterGroupNames`, `EventTriggerKeys`, `DfuReflectionKeys`, `ConsoleCommandNames`, `ModCompatKeys`) or file-local `private const string` constants for test-specific IDs.

## Completed Recently
* **Centralized `Const/` Refactor & Full Codebase String-Literal Audit (`715/715` Passing):**
  * Consolidated all ModMessage names, payload keys (`ModPayloadKeys` merged with `CustomSkillPayloadKeys`), skill/guild/pacify schema fields (`SkillDefinitionKeys`), material schema fields & aliases (`MaterialDefinitionKeys`), formula hook names (`FormulaHookNames`), combat elements/weapons/poisons/diseases/spells (`CombatDomainKeys`), monster groups & careers (`MonsterGroupNames`), event keys & pre-made composite condition tokens (`EventTriggerKeys`), DFU reflection names (`DfuReflectionKeys`), console commands (`ConsoleCommandNames`), and third-party mod titles/GUIDs (`ModCompatKeys`) into `Const/` using `UPPER_SNAKE_CASE`.
  * Audited and updated every production file (`API/`, `Compat/`, `Core/`, `Events/`, `Guilds/`, `Items/`, `Magic/`, `Materials/`, `UI/`, `Debug/`) and all 12 test suites (`Suite01`–`Suite12`), plus resolved `Suite10` (`10G`), `Suite12` (`12I.1`/`12I.2`, `12L.1`), and `CustomMaterialEquipmentTracker` unequip event sync (`715/715` total checks passing).
* **Suite 12 Live Combat, Magic, Physics, Isolation & Exhaustive Edge Matrices + `TEST_GUIDE.md`:** Completed across `Suites 01–12`.
* **Production Fixes Uncovered During Live Combat/Magic/Loot Testing:**
  * `CustomMaterialTargetResolver.cs`: Added singular `"Animal"` alias alongside DFU's plural `DFCareer.EnemyGroups.Animals` (`"Animals"`).
  * `CustomMaterialDefenseResolver.cs`: Added `"Cold"` alias alongside DFU's `"Frost"`, plus `"Elemental"` (Fire/Frost/Shock) and `"All"` wildcard catch-all dictionary keys.
  * `CustomMaterialLootHook.cs`:
    * Fixed `IsEligibleBaseItem` to check `CustomMaterialRegistry.GetByValue(item.NativeMaterialValue) != null` instead of `>= MinCustomMaterialValue` (`10`), fixing shop & loot conversion for all vanilla plate armor and shields (`ArmorMaterialTypes.Iron` `0x0100 = 256` through `Daedric` `0x0A00 = 2560`).
    * Fixed `ItemMatchesTargetTags` tag ordering so `"Armor"` (`!isShield`) and `"Shield"` (`isShield`) evaluate before `ItemGroups.Armor` (`"Armor"`), preventing `"Armor"`-tagged materials from converting shields, and added `Weapons`/`Armor` enum name matching (`"Longsword"`, `"Tower_Shield"`, etc.).
    * Synced spawned enemy `ArmorValues` immediately inside `HandleEnemyLootSpawned`.
  * `CustomMaterialMagicHooks.cs`: Filtered `IsDamageSpellEffect` strictly to HP damage/drain; added caster-level magnitude scaling; chained `prevSavingThrowSpellEffect`.
  * `CustomMaterialCombatHooks.cs`: Adjusted backstab detection to subtract positive defender custom armor DR; clamped negative-`DamageModifier` hits to minimum `1` damage.
  * `CustomMaterialHitEffects.cs`: Set `Name = effectKey` on `EffectBundleSettings` and passed `AssignBundleFlags.BypassChance | AssignBundleFlags.BypassSavingThrows`.
  * `CustomMaterialItemApplier.cs`: Scaled `ValueMultiplier` cleanly from `template.basePrice` without compounding.

## Current Queue
1. **Third-Party Mod Vanilla Item Variant Support (Extra Variants Added to Vanilla Items):**
   * Investigate and support third-party mods that register or inject additional visual variants onto vanilla armor/weapon templates so `CustomMaterialArmorVisualHelper` (`ArmorVariant`, `ArmorVariants`, `IsVariantValidForArmorFamily`) and `CustomMaterialItemTintHelper` handle custom/extended variant ranges gracefully without clamping or missing textures.
2. **Armor Types & Colors (Custom Armor Visuals / Dye & Tint Refinements):**
   * Explore additional armor types/silhouettes (e.g., future `"Scale"` support) and custom armor/item color tinting refinements.
3. **Material Loot/Shop Blacklist & Whitelist Tags (`ExcludeWeaponTags` alongside `TargetWeaponTags`):**
   * Support excluding specific weapon/armor categories or item substrings in loot and shops, plus `Suite 11` / `Suite 12` regression tests and docs.
4. **Materials API Equipped/Constant & Multi-Effect Support (Vanilla Effects First, Extensible for Custom Magic Schools Later):**
   * Extend `CustomMaterialDefinition` (and runtime sync/hit hooks) so custom materials can grant constant/equipped/held magic effects when worn or wielded (e.g., `Fortify-*`, `Regenerate`, `WaterBreathing`, `Shield`, `SpellAbsorption`, `Invisibility-*`, `ElementalResistance-*`, etc.) as well as multiple on-hit effects—supporting all vanilla DFU effects now, and designed cleanly to integrate with custom magic schools and spells later.
5. **Debug UI Source-of-Truth Alignment (`CustomMaterialDebugPanel` & `CustomEquippedGearDebugPanel`):**
   * Explore metadata-driven formatting from `CustomMaterialDefinition` `[DefinitionField]` metadata so new material properties automatically surface in both debug panels without manual UI drift.
6. **Projectile API + `Suite13_ProjectileApiTests.cs` (Before Custom Weapon Skill API):**
   * Covers custom **ammunition** (arrows, bolts, sling stones, etc.: damage bonus/dice, recovery chance on hit/miss, elemental/enchanted arrowheads, quiver/stack consumption, custom missile visuals/prefabs, and seamless inheritance of `NativeMaterialValue` properties).
   * Covers **thrown weapons** (consumable/stack-based thrown projectiles that bridge weapon skills and projectile flight/recovery).
   * Built from day one on `DefinitionFieldMapper<CustomProjectileDefinition>`, layered under `Projectiles/` (`Models/`, `Serialization/`, `State/`, `Combat/`, `Hooks/`), paralleled by `Suite13_ProjectileApiTests.cs` (in a modular `Debug/Tests/Suite13/` folder), `Debug/Console/CustomProjectileConsoleCommands.cs`, debug panel integration, and documentation.
7. **Custom Weapon Skill API + `Suite14_WeaponSkillApiTests.cs`:**
   * Implements `WeaponAPI.md` spec on `DefinitionFieldMapper<CustomWeaponSkillDefinition>`, plugging into both melee weapons and ranged/thrown weapons backed by the **Projectile API**, plus `Suite14`, console commands, and debug inspector integration.
8. **Custom Magic School / Spell Creation API + `Suite15_MagicSchoolApiTests.cs`:**
   * Implements Custom Magic School API on `DefinitionFieldMapper<CustomMagicSchoolDefinition>` + exhaustive regression test suite (`Suite15`), and revisits Materials API equipped/on-hit effects to support custom spells/schools.
9. **Custom Enemy Group Registry (`RegisterEnemyGroup`) & Custom Monster Creation API:**
   * Add extensible `RegisterEnemyGroup` `ModMessage` / `CustomEnemyGroupRegistry` so third-party mods (and our future Custom Monster Creation API) can map custom `MobileEnemy.ID`s or monster names to new or existing group tags (e.g., `"Constructs"`, `"Lycanthropes"`, `"Goblins"`, `"Fey"`) shared across `CustomMaterialTargetResolver`, Auto-Pacify, and Combat HUD, with exhaustive regression tests.
10. **Standalone Suite 08 Assembly Verification (Deferred):**
    * Revisit `Suite08` reflection/manifest checks in standalone builds when requested.
11. **Refactor Debug Menu Scripts & Earlier Test Suites (`Suite01`–`Suite11`):**
    * Refactor oversized debug menu scripts and organize earlier test suites into focused `Debug/Tests/SuiteXX/` subfolders matching the `Suite12/` baseline.

## Next Action
To kick off **Queue Item #1 (Third-Party Mod Vanilla Item Variant Support)**, upload **`CustomMaterialArmorVisualHelper.cs`** and **`CustomMaterialItemTintHelper.cs`** (or let me know if you want to use the copies from earlier in context) so we can inspect current variant clamping/validation and discuss how third-party mods add extra variants to vanilla items before writing any code!
