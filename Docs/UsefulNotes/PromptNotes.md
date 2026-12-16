## Session Overview (Updated)
We are continuing our audit, SonarQube cleanup, documentation, and enhancement of **CustomSkillFramework (CSF)** in Daggerfall Unity, with **14 automated regression suites (`Suites 01–14`)** optimized to run **894/894 checks in ~15.2s synchronous + ~5.4s async** (`Suites 01–11` core/API/UI/material, `Suite 12` Live Physical Combat `12A`–`12N` in ~2.4s, `Suite 13` Live Magic, Poisons & Diseases `13A`–`13J` in ~9.8s, and `Suite 14` Live 3D Physics & Projectile Coroutine `14A` in ~1.2s, backed by `Debug/Tests/Shared/`).

Recent completed milestones:
* **Test Suite Performance & Itemized Diagnostics (`Suites 01–14`):** Added per-suite millisecond `Stopwatch` reporting across all 14 suites (including async `Suite 10` and `Suite 14`), suppressed redundant `LogType.Log` stack-trace serialization during `Suite 13` `AssignBundle` sweeps, reused arena targets safely, expanded `12L.1` live 3D archetype swings across 7 distinct creature archetypes (`Daedroth`, `FireDaedra`, `Knight`, `Imp`, `IronAtronach`, `Lich`, `Dragonling_Alternate`), and itemized all `[XX.Y-Diag]` failure logs across `Suites 10–14`.
* **Architecture & SonarQube Cleanup:** Split `CustomCharacterSheetVspCompat` into `VspReflectionKeys.cs`, `VspReadyNotificationService.cs`, and `VspSkillDialogRenderer.cs`; split `SkillUnlockManager` into `SkillUnlockConditionIndex.cs` + `SkillUnlockManager.cs`; split `CombatAndEnemyEventTracker` into `PlayerCombatAndMissileTracker.cs` + `CombatAndEnemyEventTracker.cs`; unified monster group taxonomy into `EntityTargetClassificationHelper.ResolveMonsterGroupName`; and resolved SonarQube findings in `CustomSkillPenwickCompat.cs`, `SkillAdvancementFormulas.cs`, `CustomSkillFrameworkMod.cs`, and `CustomSkillAutoPacifySystem.cs`.
* **v1.3 Modder Reference Templates:** Updated `ExampleCustomSkillMod.cs` with `v1.3` guild/training/auto-pacify/book/trigger APIs and extracted a dedicated, zero-dependency `ExampleCustomMaterialMod.cs`.

## Strict Session Rules
1. **EXHAUSTIVE Test Coverage & Mandatory Regression Tests for Every Bug, Issue, and Feature (CRITICAL):**
   * **EVERY SINGLE BUG, ISSUE, OR FEATURE** we uncover, fix, or implement **MUST** have a dedicated automated regression test added to the corresponding test suite (`Suite01`–`Suite12+`, wired into `CustomSkillTestRunner.cs` and `CustomSkillFramework.dfmod.json`, and documented in `TEST_GUIDE.md`) so the exact bug/scenario can never silently regress.
   * **Extensive Section-Tagged Failure Diagnostics:** Every regression test section MUST emit a permanent, section-tagged `Debug.LogWarning` failure log (e.g., `[1G.1-Diag]`, `[11P.1-Diag]`, `[12D.1-Diag]`, `[12M.6-Diag]`, `[13A.1-Diag]`) printing exact state values whenever a check fails so any regression immediately surfaces rich diagnostics in the console/log without needing verbose trace mode.
   * Every new API we implement (Material Equipped/Constant Effects, Projectile API, Custom Weapon Skill API, Custom Magic School API, Custom Enemy Group / Monster Creation API, etc.) **MUST** be paralleled by a dedicated, exhaustive automated regression test suite in `Debug/Tests/` matching the rigor of Suites 01–12.
   * Every test suite must test minimums, maximums, zero/negative/invalid inputs, every enum/branch, UI/visual state transitions, and save/load round-trips—never just happy paths.
   * Ensure all test suites report failures accurately (`CustomSkillTestRunner` verifies both `Passed == Total` and `Failures.Count == 0`, and `catch` blocks log full exception type + target site).
   * **Exhaustive, Itemized Failure Logs by Default (CRITICAL):** Every `X/Y` count assertion failure log (`CustomSkillTestHarness.Assert` and `[XX.Y-Diag]` `Debug.LogWarning` messages) MUST exhaustively list the exact failing items, keys, null flags, element/flag values, resolved bonuses, and observed vs. expected values by default (e.g., `[{string.Join(", ", failedItems)}]`)—never generic counts or summary messages alone.
2. **Discuss Expected Behavior First & Hold Code Until Approved:** Before writing any code, inspect the relevant CSF and DFU files, discuss expected behavior, edge cases, and design trade-offs, and do not output implementation code until I explicitly give the go-ahead.
3. **Never Guess & Always Request Current Files:** Do NOT guess on DFU vanilla behavior, enum member names (e.g. `FactionFile.GuildGroups`, `MobileTypes`, `Poisons`), or on files you don't have in memory. Always ask for the exact current version of any CSF or DFU source files first before suggesting edits, and never output `Before` / `After` blocks for files whose exact current contents aren't loaded in context.
4. **Separation of Concerns, File Splitting & Single-Source-of-Truth Architecture (Mandatory Rules):**
   * Create and modify files by separation of concerns as a high priority; large files with multiple purposes or functions (~300+ lines or multiple distinct jobs) are not acceptable. Split distinct responsibilities into focused, single-purpose files (`Models/`, `Serialization/`, `State/`, `Combat/`, `Hooks/`, `Debug/Console/`, `Debug/UI/`, `Debug/Tests/`), and always update `CustomSkillFramework.dfmod.json` when adding new `.cs` files.
   * **Evaluate Splitting When Reducing Complexity:** Whenever refactoring functions to reduce cognitive complexity (`S3776`), actively look into and consider breaking up the file into smaller, single-purpose files if it makes architectural sense to do so.
   * Follow the `Debug/Tests/Suite01/`–`Suite12/` modular folder baseline for all test suites.
   * **Single Source of Truth for Registered Models:** Design every new registrable definition class (`CustomProjectileDefinition`, `CustomWeaponSkillDefinition`, `CustomMagicSchoolDefinition`, etc.) early on using `[DefinitionField(...)]` attributes + `DefinitionFieldMapper<T>` (`API/Serialization/`) so dictionary parsing, partial updates, dictionary export, and save-file fallback serialization (`SerializedDefinitionFieldEntry`) never duplicate field lists across multiple files.
5. **Rich XML Documentation Comments, Plain-English Test Matrix Tables & Inline Comments:**
   * Whenever refactoring or modifying functions, add exhaustive C# XML documentation comments (`/// <summary>`, `<remarks>`, `<typeparam>`, `<param>`, `<returns>`, `<exception>`, `<example>`, `<seealso>`) written in clear, plain English so anyone unfamiliar with the project immediately understands what is being tested or executed.
   * For test suite files (`Suite01`–`Suite12+`), include a plain-English 3-column ASCII Test Matrix (`Test ID | Scenario / Input | Expected Behavior` for test files, or `Section | What Is Tested | Where to Find It` for suite orchestrators) inside `/// <remarks><code>`, alongside method-level XML docs and concise inline `//` comments explaining non-obvious setup/assertions.
6. **Never Delete Existing Functions:** Do not delete or omit any existing functions or members unless explicitly asked, and if a removal is ever needed, explain the exact justification first.
7. **Logging Standard (`Debug.LogWarning` vs. `CustomSkillFrameworkMod.LogTrace`):**
   * Never log inside unconditional per-frame `Update()` / `FixedUpdate()` loops unless a meaningful state transition, event trigger, or gate decision actually happens (otherwise `csf_debug` would flood the console at 60+ lines/sec).
   * Log **entry**, **every meaningful early-exit reason**, and **normal exit** on event-driven and API calls formatted as `[CustomSkillFramework][TRACE] ClassName.MethodName: ...` via `CustomSkillFrameworkMod.LogTrace(...)` (keeping high-frequency non-matching event/window filters silent).
   * Guard interpolated `LogTrace($"...")` strings in high-frequency paths (`FireEvent`, `TallySkill`, `TallyVanillaSkill`, etc.) with `if (CustomSkillFrameworkMod.VerboseLogging)` to avoid string/boxing allocations when `csf_debug` is off.
   * Use `Debug.LogWarning` for unconditional user/modder-facing warnings on unexpected failures, invalid external inputs, missing Unity/DFU dependencies, recoverable reflection/save issues, and permanent section-tagged test failure diagnostics (`[XX.Y-Diag]`), paired with `LogTrace` where appropriate to keep verbose trace flows contiguous.
8. **Code Snippet Format:** Always provide code edits broken up **by individual function** with explicit **Before** and **After** blocks (including sufficient surrounding lines so unique locations are unmistakable) so changes can be placed accurately without guesswork. Never output full-file dumps for edits to existing files.
9. **Diagnose Test Failures Root-First:** Whenever a test fails, always verify whether the failure stems from a real bug in the production code under test versus an inaccurate expectation or setup in the test itself before proposing a fix. Fix one failing test at a time for fast turnaround.
10. **Test State Isolation & Side-Effect Safety:**
    * Never mutate `GameManager.Instance.PlayerEntity` in unit/math tests when an isolated disposable `new PlayerEntity(null)` can be used instead.
    * When constructing dummy `EnemyEntity` instances in tests, attach a temporary disabled `GameObject` with `DaggerfallEntityBehaviour` (and `LootTableKey = string.Empty`) before calling `SetEnemyCareer(...)` so third-party `EnemyEntity.OnLootSpawned` listeners (such as The Penwick Papers) do not hit `NullReferenceException`.
    * In live `Suite12` combat tests on the active player, keep `player.MaxHealth` / `player.CurrentHealth` cushioned during tests so the player never hits `<= 0` HP or triggers DFU's death screen, and always assign a non-null `Name` on `EffectBundleSettings` and `ChancePerLevel >= 1` on `EffectSettings` so `HUDActiveSpells.UpdateIcons()` never hits a `NullReferenceException`.
    * Any test touching live player skills, gold, world time, `CustomSkillSaveData`, `PlaceholderCareerSkills`, `CustomSkillAutoPacifySystem` rules, `CustomMaterialRegistry`, `CustomProjectileRegistry`, `CustomWeaponSkillRegistry`, or UI windows must capture pre-test snapshots **before** mutating state, close/pop all UI windows **first** in `finally`, and restore all state in `finally`.
    * **Never Poison, Disease, or Curse `Level == 1` Entities (and Vice Versa):** Daggerfall Unity's `FormulaHelper.InflictPoison` (`if (target.Level != 1)`) and disease/curse checks skip `Level == 1` targets; always ensure both `EnemyEntity.Level >= 2` and `PlayerEntity.Level >= 2` (restoring `player.Level` in `finally`) before running any poison, disease, or racial curse test.
    * **Enable `EnemySenses` on Non-Backstab Live Combat Targets:** Whenever spawning an `EnemyEntity` via `CreateLiveEnemy` to measure non-backstab physical or on-hit damage, explicitly enable `EnemySenses` (`senses.enabled = true; senses.Target = attackerBehaviour;`) so DFU's `WeaponManager` does not treat the target as unaware and apply a random `3x` backstab multiplier.

11. **DFU & Third-Party Mod Invariants & Vanilla Math Protection:**
    * Ensure all new framework systems leave pure vanilla combat/formulas untouched and introduce zero unintended deltas when custom features are unused.
    * Never write `DFCareer.Skills.None` (`-1`) into `player.Career` slots—keep neutralized placeholder vanilla skills (`player.Skills == 0`) in `player.Career` so external mods (such as Viewable Skill Progress) never hit `IndexOutOfRangeException` on `SkillUses[-1]`.
    * Always return deep clones from `ExportActiveStates()` so save snapshots never alias live `CustomSkillState` references.
    * When registering `FormulaHelper` overrides, chain onto any existing override delegate (preserving its `Provider` if a higher-`LoadPriority` mod already registered the formula) so CSF and third-party mods cooperate cleanly.
    * In DFU, armor rating updates on `ArmorValues` scale by `effectiveRating * 5` (matching `DaggerfallEntity.UpdateEquippedArmorValues` and `PaperDoll.RefreshArmourValues`), and armor visual creation must sync `PlayerTextureArchive` to the active `PlayerEntity.Gender` and `PlayerEntity.Race`.
12. **Workflow:** Discuss expected behavior -> wait for explicit go-ahead -> apply per-function Before/After code updates -> add/run exhaustive automated regression test suite & confirm all checklist gaps are closed -> provide updated Markdown documentation (`TEST_GUIDE.md`, `MaterialAPI.md`, `CONSOLE_COMMANDS.md`, `README.md`, etc.).
13. **Centralized Constants & Zero Magic Strings (`Const/` & `CustomSkillTestConstants.cs`):**
    * Never duplicate string literals (3+ occurrences) or hardcode ModMessage names, payload keys, schema field names, combat elements/weapons/poisons/diseases/spell keys, monster groups/careers, event trigger keys/conditions, DFU reflection field/method names, console commands, or third-party mod titles/GUIDs.
    * Always reuse `UPPER_SNAKE_CASE` constants from the central `Const/` folder (`ModMessageNames`, `ModPayloadKeys`, `SkillDefinitionKeys`, `MaterialDefinitionKeys`, `FormulaHookNames`, `CombatDomainKeys`, `MonsterGroupNames`, `EventTriggerKeys`, `DfuReflectionKeys`, `ConsoleCommandNames`, `ModCompatKeys`) or `CustomSkillTestConstants` for shared test IDs, event names, and lookup/sample arrays.
14. **SonarQube Unity C# Rule Triage Standard:**
    * Deactivate SonarQube rules that conflict with Unity/DFU architecture or GC-free performance (`S3267` LINQ allocations in loops, `S1168` null vs. empty collection payload semantics, `S1104` public fields on MonoBehaviours/save models, `S1450` `[SerializeField]` fields, `S2223`/`S2696` singleton static fields, `S1118`/`S3442` public constructors on Unity classes, `S1144`/`S1172`/`S2325` Unity magic methods & dynamic `ModMessage` handlers, `S2743` per-closed-generic reflection cache fields, `S3011` internal DFU/CSF reflection).
    * Fix genuine code quality findings (`S3776` cognitive complexity, `S107` parameter count via context objects, `S1481`/`S1854` unused variables/assignments, `S1066` collapsible `if` statements, `S1125` redundant boolean literals, `S108`/`S2486` empty/undocumented catch blocks).
15. **Small, Bite-Sized Output Batches (Prevent Snippet Truncation & Tag Stripping):**
    * Always output code edits in small, bite-sized batches (~75–95 lines max per message) so responses never hit output length limits or strip XML documentation tags (`<summary>`, `<param>`), rich-text closing tags (`</color>`), or generic type arguments (`List<T>`, `AddComponent<T>()`).
    * When presenting raw Markdown for prompt notes or docs, wrap sections inside fenced ````markdown```` code blocks so formatting symbols copy cleanly without rendering issues.
16. **Domain Subfolder Organization & Shared Helper Consolidation:**
    * Group refactored UI, console, combat, and test scripts into clean domain subfolders (`Debug/UI/Shared/`, `Debug/UI/Inspector/`, `Materials/Combat/Classification/`, `Materials/Hooks/Combat/`, `Materials/State/Registry/`, `Debug/Tests/Suite01/`–`Suite12/`) rather than leaving flat root folders with 15+ files, keeping the `CustomSkillFramework` namespace intact and updating `CustomSkillFramework.dfmod.json`.
    * Proactively consolidate repeated UI drawing calls, table headers/toolbars, modifier-formatting helpers, and test constants/sample arrays into shared utilities (`DebugGuiStyleCache`, `DebugTableGuiHelper`, `MaterialModifierFormatter`, `CustomSkillTestConstants`, `CustomSkillTestHarness`).


## Current Queue (Updated)
   * Remaining optional live test additions before moving full-time to **Item 2 (SonarQube cleanup)**:
     1. **3D `SpellReflection` Projectile Bounce & Enemy `SingleTargetAtRange` Missile (`Suite 14`):** Live hostile `DaggerfallMissile` reflected back onto its caster (`EnemyA` taking damage from its own reflected spell).
     2. **Armor Durability Wear via `ApplyConditionDamageThroughPhysicalHit` (`Suite 12`):** Live armor condition wear scaling via `ConditionLossMultiplier` leading to natural mid-combat breakage.
     3. **Custom `DamageTags` in Live Combat (`Suite 12`):** Live weapon swing with custom `DamageTags` (`"Polearm"`) against armor with `DamageReductionVsWeaponType` / `DefenseToHitVsWeaponType` keyed to that tag.
     4. **Spell Defense Resolution Order (`Suite 13`):** Verify `SpellAbsorption` -> `SpellReflection` -> `SpellResistance` applies in the proper order at varying amounts and edge cases.
2. **Finish Remaining SonarQube Codebase Audit & Cleanup (`UI/`, `Items/`, `API/`, `Core/`, `Compat/`, `Events/`, `Guilds/`, `Debug/`):**
   * Continue auditing remaining CSF `.cs` files with SonarQube findings, splitting multi-purpose files (`Rule 4`), deactivating Unity-hostile rules where appropriate (`Rule 14`), and refactoring genuine complexity/quality issues with full `///` XML docs (`Rule 5`) and guarded `VerboseLogging` (`Rule 7`).
3. **Audit Clamping & RNG Boundary Checks Across Test Suites (`Suites 01–14`) [New Todo]:**
   * Audit all statistical/RNG swing assertions and saving-throw floor bounds (`5%`–`95%` DFU clamp) across `Suites 01–14` so no test can flake on valid `Random.Range` rolls.
4. **Standalone Vanilla DFU Regression Suite Mod (Pinned Todo):**
   * Extract CSF's generic test harness (`LiveCombatTestFixtures`, `LiveCombatAssertionHelpers`, `CustomSkillTestHarness`) and pure-vanilla regression checks (41 creatures, 12 poisons, 17 diseases, 5 magic schools, 4 targeting types, AC/backstab/3D projectiles) into a standalone `.dfmod` regression suite for DFU modders and maintainers.
5. **Third-Party Mod Vanilla Item Variant Support (Extra Variants Added to Vanilla Items):**
   * Support third-party mods that register or inject additional visual variants onto vanilla armor/weapon templates so `CustomMaterialArmorVisualHelper` and `CustomMaterialItemTintHelper` handle custom/extended variant ranges gracefully.
6. **Armor Types & Colors (Custom Armor Visuals / Dye & Tint Refinements):**
   * Explore additional armor types/silhouettes (e.g., future `"Scale"` support) and custom armor/item color tinting refinements.
7. **Material Loot/Shop Blacklist & Whitelist Tags (`ExcludeWeaponTags` alongside `TargetWeaponTags`):**
   * Support excluding specific weapon/armor categories or item substrings in loot and shops, plus regression tests and docs.
8. **Materials API Equipped/Constant & Multi-Effect Support (Vanilla Effects First, Extensible for Custom Magic Schools Later):**
   * Extend `CustomMaterialDefinition` (and runtime sync/hit hooks) so custom materials can grant constant/equipped/held magic effects when worn or wielded as well as multiple on-hit effects—supporting all vanilla DFU effects now and designed cleanly for custom magic schools later.
9. **Debug UI Source-of-Truth Alignment (`CustomMaterialDebugPanel` & `CustomEquippedGearDebugPanel`):**
   * Metadata-driven formatting from `CustomMaterialDefinition` `[DefinitionField]` metadata so new material properties automatically surface in both debug panels without manual UI drift.
10. **Projectile API + Regression Suite (Before Custom Weapon Skill API):**
    * Custom **ammunition** and **thrown weapons** built on `DefinitionFieldMapper<CustomProjectileDefinition>`, layered under `Projectiles/`, paralleled by an exhaustive regression suite, console commands, debug panel integration, and docs.
11. **Custom Weapon Skill API + Regression Suite:**
    * Implements `WeaponAPI.md` spec on `DefinitionFieldMapper<CustomWeaponSkillDefinition>`, plugging into both melee weapons and ranged/thrown weapons backed by the **Projectile API**.
12. **Custom Magic School / Spell Creation API + Regression Suite:**
    * Implements Custom Magic School API on `DefinitionFieldMapper<CustomMagicSchoolDefinition>` + exhaustive regression test suite, and revisits Materials API equipped/on-hit effects to support custom spells/schools.
13. **Custom Enemy Group Registry (`RegisterEnemyGroup`) & Custom Monster Creation API:**
    * Extensible `RegisterEnemyGroup` `ModMessage` / `CustomEnemyGroupRegistry` shared across `CustomMaterialTargetResolver`, Auto-Pacify, and Combat HUD, with exhaustive regression tests.
14. **Look Into Later — Caster-Aware Target-Group Magic Warding (Optional):**
    * Investigate whether `DamageReductionVsTarget` / `DefenseToHitVsTarget` (or a dedicated magic ward dictionary) should optionally apply to magic/spell attacks by inspecting `sourceEffect.ParentBundle.CasterEntityBehaviour` inside `OnSavingThrowSpellEffect`.
15. **Standalone Suite 08 Assembly Verification (Deferred):**
    * Revisit `Suite08` reflection/manifest checks in standalone builds when requested.

## Next Action
**`Suites 01–11`** have been refactored into modular subfolders (`Debug/Tests/Suite01/`–`Suite11/`) with plain-English 3-column ASCII Test Matrix tables, externalized constants/arrays in `Debug/Tests/CustomSkillTestConstants.cs`, and `[XX.Y-Diag]` failure logs.

# Holistic Architecture & Refactoring Plan: Suite 12

## 1. Suite Scope & Architectural Decision: Split vs. Unified

* **Current State:** Suite 12 spans **15 files** (`12A` through `12N`) covering two distinct domains:
  1. **Physical Combat, Gear, Economy & Spawning (`12A`, `12B`, `12C`, `12H`, `12I`, `12J`, `12L`, `12M`):**
     * Player vs. Enemy, Enemy vs. Player, Enemy vs. Enemy / Natural Spawns, Hit-Chance / Tier Bypass / Item Multipliers, Anti-Bleed Isolation, Negative / Stacking Edge Cases, Exhaustive Creature / Shop / Loot Matrix, and Dynamic Material Probe.
  2. **Magic Schools, Poisons, Diseases & Live 3D Projectiles (`12D`, `12E`, `12F`, `12G`, `12K`, `12N`):**
     * All 12 Vanilla Poisons & On-Hit Spells, Destruction (4 targeting modes, drains, transfers, disintegrate), Restoration (Fortify/Heal x8, Vitals, Cures, SpellAbsorption), Utility Schools (Alteration, Illusion, Mysticism, Thaumaturgy, 17 Diseases), Magic x Material Exhaustive Matrix, and Multi-Frame 3D Projectile/Physics Coroutines.

* **Options to Lock In After Reviewing `Suite 11`:**
  * **Option A — Split into Two Focused Suites (`Suite 12`: Live Physical Combat, Gear & Economy; `Suite 13`: Live Magic, Poisons, Diseases & 3D Projectiles, shifting existing `13+` up):**
    * Keeps each suite cohesive (~6–8 sub-modules each), faster to run independently in the console, and aligned with the single-domain focus of `Suites 1–11`.
  * **Option B — Keep as Unified `Suite 12` with Sub-Domain Grouping:**
    * Keep all sub-modules under `Suite12_LiveCombatAndMagicTests` (renumbered sequentially as `12.1`–`12.N`), backed by shared fixture/factory files so every test file stays lean (<250 lines).

## 2. Core Refactoring Pillars

### A. Centralize Repeated Combat & Magic Helpers (`Suite12_CombatTestFixtures` / `Suite12_LiveActionFixtures`)
Eliminate copy-pasted setup, reset, and execution loops across all test files by moving them into shared helpers:

1. **Combatant Stat & Tolerance Preset Helpers:**
   * `ConfigureMagicWeaknessTarget(DaggerfallEntity target, bool includeElements = false)` — replaces 15+ repeated blocks setting `Willpower = 1`, `Luck = 1`, `Career.Magic = CriticalWeakness`, etc.
   * `ResetCombatantState(DaggerfallEntity entity, EntityEffectManager effMgr, int hp = 1000)` — unifies `ResetCombatantForOnHitCheck` (`12D`) and `ResetTargetForOnHit` (`12K`).

2. **Spell Casting & Measurement Helpers:**
   * `CastTouchDamageAndMeasure(casterBeh, targetBeh, target, element, magnitude)` — unifies `CastSpellAndMeasureLoss` (`12K`) and `CastTouchDamageAndMeasure` (`12L`).
   * `FlushMagicRoundAndMods(EntityEffectManager effMgr, int rounds = 1, int secondsPerRound = 60)` — centralizes `RaiseTime` + `MSG_DO_CONSTANT_EFFECTS` + `MSG_ON_NEW_MAGIC_ROUND` + `MSG_UPDATE_ENTITY_MODS`.

3. **Swing Peak & Hit-Rate Helpers:**
   * `MeasurePeakSwingDamage(attacker, defenderBeh, defender, weapon, int swings)` — unifies `SwingPeak` and `SwingEnemyVsEnemyPeak` (`12L`) and peak loops (`12I`).
   * `CountSimulatedHits(attacker, defender, weapon, int swings)` — unifies 60-swing and 250-swing `FormulaHelper.CalculateAttackDamage` loops (`12H`, `12I`, `12J`).

---

### B. Extract Inline Material Definitions & Context Structs into Dedicated Files
Streamline test readability so test methods read like clean, declarative specifications rather than 150-line inline `new CustomMaterialDefinition { ... }` blocks:

1. **`Suite12_TestMaterialCatalog.cs`:**
   * Moves all `Register*Materials()` methods (`RegisterPlayerVsEnemyMaterials`, `RegisterEnemyVsPlayerMaterials`, `RegisterEnemyVsEnemyMaterials`, `RegisterPoisonAndEffectMaterials`, `RegisterDestructionMaterials`, `RegisterRemainingFieldMaterials`, `RegisterIsolationMaterials`, `RegisterEdgeCaseMaterials`, `RegisterMatrixMaterials`, `RegisterEdgeMatrixMaterials`, `RegisterLivePhysicsMaterials`) into one organized catalog/factory file with builder helpers (e.g., `RegisterWardArmor(...)`, `RegisterTargetBaneWeapon(...)`).

2. **`Suite12_TestContexts.cs`:**
   * Consolidates the parameter-grouping structs (`EvpTestLoadout`, `DestructionArena`, `EnemyGroupArena`, `OnHitDefenderTarget`, `OnHitSpellRunContext`, `ElementTrialCase`, `DaedraSiblingContext`) into one shared file instead of scattering private structs across test files.

### C. Single Master Runner, Top-Level Documentation & Running Number Scheme (`Suite 1–11` Standard)

1. **Single Entry Point & Lifecycle Ownership:**
   * One top-level runner (`Suite12_LiveCombatAndMagicTests.Run(...)` — and/or `Suite 13` if split) owns `CapturePlayerSnapshot`, `CleanupSuite12Materials`, section dispatch, `RestorePlayerSnapshot`, and final summary logging (`[PASS]` / `[FAIL]`).
   * Individual section files (`12.1`, `12.2`, ...) never call `CleanupSuite12Materials()` or `RestorePlayerSnapshot()` directly—the master runner guarantees deterministic setup and `try/finally` teardown.

2. **Unified Top-of-File ASCII Test Matrix & Running Number Scheme:**
   * Match the exact `Suite 1–11` style: a master ASCII table at the top of the orchestrator file listing every section (`12.1`, `12.2`, ...), what it verifies, and its owning file.
   * Pair every section with matching running numbers (`12.1.1`, `12.1.2`, ..., `12.2.1`, ...) across all `CustomSkillTestHarness.Assert(...)` messages, `[12.X.Y-Diag]` logs, and sub-file XML headers.

---

## TODO Queue: Material Targeting, Item Tagging & Variant Selection Overhaul

### Context & Motivation
Now that custom weapons, vanilla armors, and `RoleplayRealism-Items` (`513`–`526`) are all supported under `CustomMaterialRegistry`, the original weapon-centric targeting and shared variant keys have outgrown their initial design:
1. **`TargetWeaponTags` Naming & Scope:** `TargetWeaponTags` currently filters both weapons and armors during loot/shop conversion (`CustomMaterialLootHook.ItemMatchesTargetTags`), which is misleading for armor/hide materials and lacks first-class `"Fur"` / `"Hide"` / `"Mail"` / `"Brigandine"` tag parity.
2. **Vanilla vs. R&R Variant Collisions (`ArmorVariant` / `ArmorVariants`):** A single material that applies to both vanilla armor and `RoleplayRealism-Items` (`520`–`526`) currently shares `ArmorVariant` / `ArmorVariants`, even though vanilla variant indices (`0..N` per slot) and R&R sub-variants (`0 = Fur`, `1 = Brigandine`, `2 = Leather`) have different meanings.
3. **End-to-End Material Targeting & Visual Pipeline Audit:** Revisit how loot eligibility, shop generation, silhouette selection (`VisualArmorTypes`), and per-mod variant overrides compose together so third-party material authors have a unified, intuitive schema.

### Action Items for Next Session
- [ ] **1. Audit & Rename/Alias `TargetWeaponTags`:**
  - Introduce `TargetItemTags` (with `TargetWeaponTags` and `AllowedItemTags` retained as full backwards-compatible aliases in `MaterialDefinitionKeys.AliasKeys`).
  - Ensure `CustomMaterialLootHook.ItemMatchesTargetTags` cleanly supports item-group tags (`"Weapon"`, `"Armor"`, `"Shield"`), vanilla material-family tags (`"Leather"`, `"Chain"`, `"Plate"`), `RoleplayRealism-Items` family tags (`"Mail"`, `"Brigandine"`, `"Fur"`, `"Hide"`, `"Axe"`, `"Flail"`), and specific template names (`"Cuirass"`, `"Jerkin"`, `"Hauberk"`, etc.).
- [ ] **2. Decouple Vanilla Armor Variants from R&R Sub-Variants:**
  - Add dedicated R&R sub-variant keys (e.g., `RriSubVariants` / `RriArmorVariants` supporting `"Fur"`, `"Leather"`, `"Brigandine"`, or `0`/`1`/`2`) that take precedence on `520`–`526` without colliding with vanilla `ArmorVariant` / `ArmorVariants`.
  - Allow a single material definition (such as a hide/pelt material) to pin specific vanilla Leather variants (e.g., `ArmorVariants = [0]`) while independently selecting R&R Fur (`RriSubVariants = ["Fur"]`) on `520`–`526`.
- [ ] **3. Holistic Review of Material Targeting, Spawning & Visual Resolution:**
  - Review `CustomMaterialLootHook`, `CustomMaterialArmorSilhouetteResolver`, `CustomMaterialArmorVisualHelper`, and `CustomMaterialRriVisualBridge` together to eliminate duplicate resolution paths, verify edge cases (mixed vanilla + R&R loot pools, shop restocks, save/load persistence), and document the unified targeting & visual workflow in `Docs/Custom Material API.md`.
- [ ] **4. Regression Coverage:**
  - Add targeted Suite 11 tests covering `TargetItemTags` aliases, `"Fur"`/`"Hide"` loot/shop tag filtering, and simultaneous vanilla `ArmorVariants` + `RriSubVariants` resolution on the same material.


Follow the prompt rules closely, and mention that you are following which ones always