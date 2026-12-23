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


## Session Overview (Updated)
We are continuing our audit, SonarQube cleanup, documentation, and enhancement of **CustomSkillFramework (CSF)** in Daggerfall Unity, with **16 automated regression suites (`Suites 01–16`)** covering core skills, advancement, modifiers, triggers, hidden unlocks, guild progression, enchantments/books, DFU & optional reflection bindings, third-party compatibilities (`Penwick`, `RoleplayRealism`, `VSP`, `TSO`, `Skill Books`, `UCC Shop`, `VCEH`, `Tome of Battle`, `Weapon Widget`, `Tome of Battle Addendum`, `Notice Boards`), end-to-end UI coroutines (`Suite 10`), Custom Material API & RRI/Armor Adds (`Suite 11`), Live Physical Combat (`Suite 12`), Live Magic/Poisons/Diseases (`Suite 13`), Live 3D Physics & Projectile Coroutines (`Suite 14`), **SphincterVision Attacks! (`SVA` v2.9)** (`Suite 15`), and **Physical Combat and Armor Overhaul (`PCAO` v1.44)** (`Suite 16`).

Recent completed milestones:
* **Completed Queue Items 1 & 2 + PCAO & Notice Boards Compatibility:**
  * Implemented `ArmorEnchantmentMultiplier` and all 5 granular multiplier dictionaries (`DamageMultiplierVsWeaponType`, `ConditionLossMultiplierVsWeaponType`, `DamageMultiplierVsTarget`, `ElementalDamageMultiplier`, `ConditionLossMultiplierVsElement`).
  * Implemented direct-pipeline compatibility for **SphincterVision Attacks! (`SVA` v2.9 + Short Bow + Improved Shields)** (`Suite 15`) and **Physical Combat and Armor Overhaul (`PCAO` v1.44)** (`Suite 16`).
  * Added **`NoticeBoardsCompat`** (`Compat/Combat/NoticeBoardsCompat.cs`) + `Suite09_NoticeBoardsCompatTests.cs` (`Section 9L`) for zero-dependency pre-armor `EliteFoe` boss damage scaling (`1.2x`–`2.5x`) and Incoming/Formula Combat HUD attribution, plus full runtime delegate-chain walking in `CombatFormulaPanelRenderer.cs`.
* **Test Suite Performance & Itemized Diagnostics (`Suites 01–16`):** Added per-suite millisecond `Stopwatch` reporting, suppressed redundant `LogType.Log` stack-trace serialization during `Suite 13` `AssignBundle` sweeps, and itemized `[XX.Y-Diag]` failure logs across all suites.
* **Architecture & SonarQube Cleanup:** Split `CustomCharacterSheetVspCompat`, `SkillUnlockManager`, `CombatAndEnemyEventTracker`, and `Suite09` / `Suite11` / `Suite12` / `Suite13` into focused single-purpose modules, unified monster group taxonomy in `EntityTargetClassificationHelper`, and updated `ExampleCustomSkillMod.cs` and `ExampleCustomMaterialMod.cs` to v1.3 parity.

## Investigation Queue: Third-Party Mod Compatibility Bridges

- [ ] **1. SphincterVision Battle of Wills**
  - **Formula Hooks:** `FormulaHelper.MagicResist`
  - **Suspected Interaction:** Dynamically computes `MagicResist` (likely from Willpower/skills), shifting `SavingThrow` and `SavingThrowSpellEffect` percentages and affecting custom material saving-throw bonuses / elemental damage reduction (`12P.4`, `13I.1`, `13J.1`–`13J.5`).
  - **Action:** Inspect mod source code -> design & implement `BattleOfWillsCompat` bridge + telemetry + regression tests.

- [ ] **2. Unleveled Spells**
  - **Formula Hooks:** `FormulaHelper.CalculateEffectCosts`, `FormulaHelper.CalculateSpellPointRecoveryRate`
  - **Suspected Interaction:** Alters spell effect cost, duration, and magnitude scaling (`13I.1`, `13I.5`), potentially interacting with `CustomMaterialMagicHooks.OnCalculateTotalEffectCosts` and `OnSavingThrowSpellEffect`.
  - **Action:** Inspect mod source code -> design & implement `UnleveledSpellsCompat` bridge + telemetry + regression tests.

- [ ] **3. Daggerfall Enemy Expansion**
  - **Formula Hooks:** `FormulaHelper.CalculateWeaponAttackDamage`, `FormulaHelper.OnMonsterHit`, `FormulaHelper.GetEnemyEntityEnemyGroup`
  - **Suspected Interaction:** Modifies weapon attack damage, monster on-hit hooks, and custom enemy group classification (`GetEnemyEntityEnemyGroup`), potentially affecting `EntityTargetClassificationHelper`, `DamageVsTarget`, `DamageMultiplierVsTarget`, and `AutoPacify` group matching.
  - **Action:** Inspect mod source code -> design & implement `EnemyExpansionCompat` bridge + telemetry + regression tests.


## Current Queue (Updated)
1. **Special Cloth & Robe Armor Materials (`AllowClothing`, `TargetClothingTags` & `ExcludeClothingTags`):**
   * Extend custom materials to support `ItemGroups.MensClothing` and `ItemGroups.WomensClothing` templates (Robes, Tunics, Cloaks, Hoods, Shoes, Gloves)—allowing modders to create enchanted silks, mage vestments, and shadow-weave garments that grant optional `ArmorRating`, `EquippedEffects`, and paperdoll tinting without violating class `ForbiddenArmors` restrictions (and retaining `100%` Dodging effectiveness under SVA).
2. **Third-Party Mod Vanilla Item Variant Support (Extra Variants Added to Vanilla Items):**
   * Support third-party mods that register or inject additional visual variants onto vanilla armor/weapon templates so `CustomMaterialArmorVisualHelper` and `CustomMaterialItemTintHelper` handle custom/extended variant ranges gracefully.
3. **Materials API Native Custom Texture Override Fields:**
   * Add `CustomInventoryTextures`, `CustomPaperdollTextures`, and `CustomFpsWeaponTextures` (plus optional `SourceModTitle` for `.dfmod` asset loading) to `CustomMaterialDefinition` so modders can supply bespoke sprites for inventory icons, paperdoll armor layers, and first-person `FPSWeapon` animations with graceful fallback to procedural tinting.
4. **Regional / Location-Based Loot, Enemy Drop & Shop Stock API (`RegionalLootAPI.md` + `Suite 17`):**
   * Unified `ModMessage` API (`RegisterLootRule`, `UpdateLootRule`, `UnregisterLootRule`, `GetLootRules`, `EvaluateLootPool`) built on `DefinitionFieldMapper<CustomRegionalLootRule>` allowing mods to inject, filter, or weight custom materials, custom weapons, custom projectiles, custom skill books, or vanilla items into **shop shelves**, **dungeon/interior loot piles**, and **enemy drops** based on Regions, Climates, LocationTypes, BuildingTypes, ShopQuality, Factions/Guilds, EnemyGroups/Levels, PlayerLevel, and Quest `GlobalVars`.
5. **Projectile API + Regression Suite (Before Custom Weapon Skill API):**
   * Custom **ammunition** and **thrown weapons** built on `DefinitionFieldMapper<CustomProjectileDefinition>`, layered under `Projectiles/`, paralleled by an exhaustive regression suite, console commands, debug panel integration, and `ProjectileAPI.md`.
6. **Custom Weapon Skill API + Regression Suite:**
   * Implements `WeaponAPI.md` spec on `DefinitionFieldMapper<CustomWeaponSkillDefinition>` (cleanly decoupled from material-owned poison/on-hit-spell fields), plugging into both melee weapons and ranged/thrown weapons (`AmmoTypeId` / `ProjectileId`) backed by the **Projectile API**, plus exhaustive regression suite.
7. **Custom Magic School / Spell Creation API + Regression Suite:**
   * Implements Custom Magic School API on `DefinitionFieldMapper<CustomMagicSchoolDefinition>` + exhaustive regression test suite, and revisits Materials API equipped/on-hit effects to support custom spells/schools.
8. **Custom Enemy Group Registry (`RegisterEnemyGroup`) & Custom Monster Creation API:**
   * Extensible `RegisterEnemyGroup` `ModMessage` / `CustomEnemyGroupRegistry` shared across `CustomMaterialTargetResolver`, Auto-Pacify, and Combat HUD, with exhaustive regression tests.
9. **Code Hygiene, Tech Debt & Tooling Backlog:**
   * **Project-Wide Magic Number Constants Pass:** Replace opaque magic integer comparisons (`CareerIndex`, `TemplateIndex`, skill IDs, item flags) with descriptive `UPPER_SNAKE_CASE` constants or enum values in `Const/`.
   * **Centralized RRI Template Lookup Table:** Replace the `513..526` integer range constants in `CustomMaterialRriClassifier.cs` with a centralized template lookup table mapping exact RRI template IDs to `ItemGroups`, `RriArmorCategory`, and canonical names (and reuse it in `SpawnRriTestArmorSetCommand`).
   * **SonarQube S107 Parameter-Count Struct Migrations:** Migrate `CombatHudTelemetryRecorder` callers and `LiveCombatActionFixtures.CreateLiveEnemy` / `CastLiveSpellByTargetType` callers across Suites 12–14 to parameter-grouping request structs.
   * **Incoming Attack & Damage HUD Full Outgoing-HUD Parity:**
     * Replace the reverse-engineered `Raw ~X` estimate in `CombatIncomingHudFormatter` with actual recorded base dice rolls, itemized SVA/PCAO `DamageModifier` (Strength/skill bonus) breakdowns, and populated `ActiveAttackCount` / `HitsLanded` slot counts (`Hits X/Y`) for SVA monster multi-attacks.
   * **Combat HUD & FormulaWatchdog Polish:**
     * Fix `CombatFormulaPanelRenderer.RefreshFormulaPanelCache` refreshing every few frames while `csf_combat_hud` is open so it caches until `InvalidateFormulaCache()` is explicitly triggered.
     * Polish `FormulaOverrideWatchdog.cs` to strip `.dll` suffixes, resolve `DynamicAssembly_*` names back to their `Mod.Title` (e.g., `Just Skyrim`), and avoid falling back to `providerHint` (`CustomSkillFramework`) on external formula delegates.
   * **Payload Key & Misc Polish:** Consolidate `CustomSkillPayloadKeys` / `ModPayloadKeys`, audit mid-save load events & Skill Book template indices, build a paperdoll item placement/scale adjustment utility, audit vanilla DFU unique/artifact effects, and extract standalone DFU interaction tests into a separate regression mod.
10. * **Incoming Attack & Damage HUD Full Outgoing-HUD Parity:**
  * Replace the reverse-engineered `Raw ~X` estimate in `CombatIncomingHudFormatter` with actual recorded base dice rolls, itemized SVA/PCAO `DamageModifier` (Strength/skill bonus) breakdowns, and populated `ActiveAttackCount` / `HitsLanded` slot counts (`Hits X/Y`) for SVA monster multi-attacks.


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

Follow the prompt rules closely, and mention that you are following which ones always