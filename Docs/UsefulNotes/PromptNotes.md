## Session Overview
We are continuing our audit, SonarQube cleanup, and enhancement of **CustomSkillFramework (CSF)** in Daggerfall Unity (`670/670` synchronous checks + `41/41` UI coroutine checks + `5/5` 3D physics coroutine checks = `716/716` total checks passing across `Suites 01–12`, plus `GlassMaterialMod` standalone companion mod).

## Strict Session Rules
1. **EXHAUSTIVE Test Coverage & Mandatory Regression Tests for Every Bug, Issue, and Feature (CRITICAL):**
   * **EVERY SINGLE BUG, ISSUE, OR FEATURE** we uncover, fix, or implement **MUST** have a dedicated automated regression test added to the corresponding test suite (`Suite01`–`Suite12+`, wired into `CustomSkillTestRunner.cs` and `CustomSkillFramework.dfmod.json`, and documented in `TEST_GUIDE.md`) so the exact bug/scenario can never silently regress.
   * **Extensive Section-Tagged Failure Diagnostics:** Every regression test section MUST emit a permanent, section-tagged `Debug.LogWarning` failure log (e.g., `[1G-Diag]`, `[11P-Diag]`, `[12D-Diag]`, `[12M.6-Diag]`, `[13A.1-Diag]`) printing exact state values whenever a check fails so any regression immediately surfaces rich diagnostics in the console/log without needing verbose trace mode.
   * Every new API we implement (Material Equipped/Constant Effects, Projectile API, Custom Weapon Skill API, Custom Magic School API, Custom Enemy Group / Monster Creation API, etc.) **MUST** be paralleled by a dedicated, exhaustive automated regression test suite in `Debug/Tests/` matching the rigor of Suites 01–12.
   * Every test suite must test minimums, maximums, zero/negative/invalid inputs, every enum/branch, UI/visual state transitions, and save/load round-trips—never just happy paths.
   * Ensure all test suites report failures accurately (`CustomSkillTestRunner` verifies both `Passed == Total` and `Failures.Count == 0`, and `catch` blocks log full exception type + target site).
2. **Discuss Expected Behavior First & Hold Code Until Approved:** Before writing any code, inspect the relevant CSF and DFU files, discuss expected behavior, edge cases, and design trade-offs, and do not output implementation code until I explicitly give the go-ahead.
3. **Never Guess & Always Request Current Files:** Do NOT guess on DFU vanilla behavior, enum member names (e.g. `FactionFile.GuildGroups`, `MobileTypes`, `Poisons`), or on files you don't have in memory. Always ask for the exact current version of any CSF or DFU source files first before suggesting edits, and never output `Before` / `After` blocks for files whose exact current contents aren't loaded in context.
4. **Separation of Concerns, File Splitting & Single-Source-of-Truth Architecture (Mandatory Rules):**
   * Create and modify files by separation of concerns as a high priority; large files with multiple purposes or functions (~300+ lines or multiple distinct jobs) are not acceptable. Split distinct responsibilities into focused, single-purpose files (`Models/`, `Serialization/`, `State/`, `Combat/`, `Hooks/`, `Debug/Console/`, `Debug/UI/`, `Debug/Tests/`), and always update `CustomSkillFramework.dfmod.json` when adding new `.cs` files.
   * **Evaluate Splitting When Reducing Complexity:** Whenever refactoring functions to reduce cognitive complexity (`S3776`), actively look into and consider breaking up the file into smaller, single-purpose files if it makes architectural sense to do so.
   * Follow the `Debug/Tests/Suite12/` modular folder baseline for all future test suites (and when refactoring earlier suites).
   * **Single Source of Truth for Registered Models:** Design every new registrable definition class (`CustomProjectileDefinition`, `CustomWeaponSkillDefinition`, `CustomMagicSchoolDefinition`, etc.) early on using `[DefinitionField(...)]` attributes + `DefinitionFieldMapper<T>` (`API/Serialization/`) so dictionary parsing, partial updates, dictionary export, and save-file fallback serialization (`SerializedDefinitionFieldEntry`) never duplicate field lists across multiple files.
5. **Rich XML Documentation Comments & Inline Comments on Refactored/Modified Code:**
   * Whenever refactoring or modifying functions, add exhaustive C# XML documentation comments (`/// <summary>`, `<remarks>`, `<typeparam>`, `<param>`, `<returns>`, `<exception>`, `<example>`, `<seealso>`) so VS Code / IntelliSense renders rich hover tooltips.
   * Also retain and add concise inline `//` comments inside method bodies wherever logic is complex, non-obvious, or represents an important invariant/edge case.
6. **Never Delete Existing Functions:** Do not delete or omit any existing functions or members unless explicitly asked, and if a removal is ever needed, explain the exact justification first.
7. **Logging Standard (`Debug.LogWarning` vs. `CustomSkillFrameworkMod.LogTrace`):**
   * Never log inside unconditional per-frame `Update()` / `FixedUpdate()` loops unless a meaningful state transition, event trigger, or gate decision actually happens (otherwise `csf_debug` would flood the console at 60+ lines/sec).
   * Log **entry**, **every meaningful early-exit reason**, and **normal exit** on event-driven and API calls formatted as `[CustomSkillFramework][TRACE] ClassName.MethodName: ...` via `CustomSkillFrameworkMod.LogTrace(...)` (keeping high-frequency non-matching event/window filters silent).
   * Guard interpolated `LogTrace($"...")` strings in high-frequency paths (`FireEvent`, `TallySkill`, `TallyVanillaSkill`, etc.) with `if (CustomSkillFrameworkMod.VerboseLogging)` to avoid string/boxing allocations when `csf_debug` is off.
   * Use `Debug.LogWarning` for unconditional user/modder-facing warnings on unexpected failures, invalid external inputs, missing Unity/DFU dependencies, recoverable reflection/save issues, and permanent section-tagged test failure diagnostics (`[XX-Diag]`), paired with `LogTrace` where appropriate to keep verbose trace flows contiguous.
8. **Code Snippet Format:** Always provide code edits broken up **by individual function** with explicit **Before** and **After** blocks (including sufficient surrounding lines so unique locations are unmistakable) so changes can be placed accurately without guesswork. Never output full-file dumps for edits to existing files.
14. **SonarQube Unity C# Rule Triage Standard:**
   * Deactivate SonarQube rules that conflict with Unity/DFU architecture or GC-free performance (`S3267` LINQ allocations in loops, `S1168` null vs. empty collection payload semantics, `S1104` public fields on MonoBehaviours/save models, `S1450` `[SerializeField]` fields, `S2223`/`S2696` singleton static fields, `S1118`/`S3442` public constructors on Unity classes, `S1144`/`S1172`/`S2325` Unity magic methods & dynamic `ModMessage` handlers, `S2743` per-closed-generic reflection cache fields, `S3011` internal DFU/CSF reflection).
   * Fix genuine code quality findings (`S3776` cognitive complexity, `S107` parameter count via context objects, `S1481`/`S1854` unused variables/assignments, `S1066` collapsible `if` statements, `S1125` redundant boolean literals, `S108`/`S2486` empty/undocumented catch blocks).
15. **Small, Bite-Sized Output Batches (Prevent Snippet Truncation & Tag Stripping):**
   * Always output code edits in small, bite-sized batches (1 compact file or 1–2 methods per message, ~120–170 lines max) so responses never hit output length limits or strip XML documentation tags (`<summary>`, `<param>`), rich-text closing tags (`</color>`), or generic type arguments (`List<T>`).
   * When presenting raw Markdown for prompt notes or docs, wrap sections inside fenced ```` ```markdown ```` code blocks so formatting symbols copy cleanly without rendering issues.
16. **Domain Subfolder Organization & Shared Helper Consolidation:**
   * Group refactored UI, console, combat, and test scripts into clean domain subfolders (e.g., `Debug/UI/Shared/`, `Debug/UI/Inspector/Skills/`, `Debug/UI/Inspector/Materials/`, `Debug/UI/Inspector/EquippedGear/`, `Debug/UI/CombatHud/`) rather than leaving flat root folders with 15+ files, keeping the `CustomSkillFramework` namespace intact and updating `CustomSkillFramework.dfmod.json`.
   * Proactively consolidate repeated UI drawing calls, table headers/toolbars, and modifier-formatting helpers into shared utilities (`DebugGuiStyleCache`, `DebugTableGuiHelper`, shared material-effect summary formatters) whenever multiple panels share identical patterns.
9. **Diagnose Test Failures Root-First:** Whenever a test fails, always verify whether the failure stems from a real bug in the production code under test versus an inaccurate expectation or setup in the test itself before proposing a fix. Fix one failing test at a time for fast turnaround.
10. **Test State Isolation & Side-Effect Safety:**
    * Never mutate `GameManager.Instance.PlayerEntity` in unit/math tests when an isolated disposable `new PlayerEntity(null)` can be used instead.
    * When constructing dummy `EnemyEntity` instances in tests, attach a temporary disabled `GameObject` with `DaggerfallEntityBehaviour` (and `LootTableKey = string.Empty`) before calling `SetEnemyCareer(...)` so third-party `EnemyEntity.OnLootSpawned` listeners (such as The Penwick Papers) do not hit `NullReferenceException`.
    * In live `Suite12` combat tests on the active player, keep `player.MaxHealth` / `player.CurrentHealth` cushioned during tests so the player never hits `<= 0` HP or triggers DFU's death screen, and always assign a non-null `Name` on `EffectBundleSettings` and `ChancePerLevel >= 1` on `EffectSettings` so `HUDActiveSpells.UpdateIcons()` never hits a `NullReferenceException`.
    * Any test touching live player skills, gold, world time, `CustomSkillSaveData`, `PlaceholderCareerSkills`, `CustomSkillAutoPacifySystem` rules, `CustomMaterialRegistry`, `CustomProjectileRegistry`, `CustomWeaponSkillRegistry`, or UI windows must capture pre-test snapshots **before** mutating state, close/pop all UI windows **first** in `finally`, and restore all state in `finally`.
11. **DFU & Third-Party Mod Invariants & Vanilla Math Protection:**
    * Ensure all new framework systems leave pure vanilla combat/formulas untouched and introduce zero unintended deltas when custom features are unused.
    * Never write `DFCareer.Skills.None` (`-1`) into `player.Career` slots—keep neutralized placeholder vanilla skills (`player.Skills == 0`) in `player.Career` so external mods (such as Viewable Skill Progress) never hit `IndexOutOfRangeException` on `SkillUses[-1]`.
    * Always return deep clones from `ExportActiveStates()` so save snapshots never alias live `CustomSkillState` references.
    * When registering `FormulaHelper` overrides, chain onto any existing override delegate (preserving its `Provider` if a higher-`LoadPriority` mod already registered the formula) so CSF and third-party mods cooperate cleanly.
    * In DFU, armor rating updates on `ArmorValues` scale by `effectiveRating * 5` (matching `DaggerfallEntity.UpdateEquippedArmorValues` and `PaperDoll.RefreshArmourValues`), and armor visual creation must sync `PlayerTextureArchive` to the active `PlayerEntity.Gender` and `PlayerEntity.Race`.
12. **Workflow:** Discuss expected behavior -> wait for explicit go-ahead -> apply per-function Before/After code updates -> add/run exhaustive automated regression test suite & confirm all checklist gaps are closed -> provide updated Markdown documentation (`TEST_GUIDE.md`, `MaterialAPI.md`, `CONSOLE_COMMANDS.md`, `README.md`, etc.).
13. **Centralized Constants & Zero Magic Strings (`Const/`):**
    * Never duplicate string literals (3+ occurrences) or hardcode ModMessage names, payload keys, schema field names, combat elements/weapons/poisons/diseases/spell keys, monster groups/careers, event trigger keys/conditions, DFU reflection field/method names, console commands, or third-party mod titles/GUIDs.
    * Always reuse `UPPER_SNAKE_CASE` constants from the central `Const/` folder (`ModMessageNames`, `ModPayloadKeys`, `SkillDefinitionKeys`, `MaterialDefinitionKeys`, `FormulaHookNames`, `CombatDomainKeys`, `MonsterGroupNames`, `EventTriggerKeys`, `DfuReflectionKeys`, `ConsoleCommandNames`, `ModCompatKeys`) or file-local `private const string` constants for test-specific IDs.


## Current Queue
1. **Finish SonarQube Codebase Audit & Cleanup:**
   * Continue auditing remaining CSF `.cs` files with SonarQube findings, deactivating Unity-hostile rules where appropriate and refactoring genuine complexity/quality issues with full `///` XML docs, inline comments, and early-exit logging.
2. **Third-Party Mod Vanilla Item Variant Support (Extra Variants Added to Vanilla Items):**
   * Investigate and support third-party mods that register or inject additional visual variants onto vanilla armor/weapon templates so `CustomMaterialArmorVisualHelper` (`ArmorVariant`, `ArmorVariants`, `IsVariantValidForArmorFamily`) and `CustomMaterialItemTintHelper` handle custom/extended variant ranges gracefully without clamping or missing textures.
3. **Armor Types & Colors (Custom Armor Visuals / Dye & Tint Refinements):**
   * Explore additional armor types/silhouettes (e.g., future `"Scale"` support) and custom armor/item color tinting refinements.
4. **Material Loot/Shop Blacklist & Whitelist Tags (`ExcludeWeaponTags` alongside `TargetWeaponTags`):**
   * Support excluding specific weapon/armor categories or item substrings in loot and shops, plus `Suite 11` / `Suite 12` regression tests and docs.
5. **Materials API Equipped/Constant & Multi-Effect Support (Vanilla Effects First, Extensible for Custom Magic Schools Later):**
   * Extend `CustomMaterialDefinition` (and runtime sync/hit hooks) so custom materials can grant constant/equipped/held magic effects when worn or wielded (e.g., `Fortify-*`, `Regenerate`, `WaterBreathing`, `Shield`, `SpellAbsorption`, `Invisibility-*`, `ElementalResistance-*`, etc.) as well as multiple on-hit effects—supporting all vanilla DFU effects now, and designed cleanly to integrate with custom magic schools and spells later.
6. **Debug UI Source-of-Truth Alignment (`CustomMaterialDebugPanel` & `CustomEquippedGearDebugPanel`):**
   * Explore metadata-driven formatting from `CustomMaterialDefinition` `[DefinitionField]` metadata so new material properties automatically surface in both debug panels without manual UI drift.
7. **Projectile API + `Suite13_ProjectileApiTests.cs` (Before Custom Weapon Skill API):**
   * Covers custom **ammunition** (arrows, bolts, sling stones, etc.) and **thrown weapons**, built from day one on `DefinitionFieldMapper<CustomProjectileDefinition>`, layered under `Projectiles/` (`Models/`, `Serialization/`, `State/`, `Combat/`, `Hooks/`), paralleled by `Suite13_ProjectileApiTests.cs`, console commands, debug panel integration, and documentation.
8. **Custom Weapon Skill API + `Suite14_WeaponSkillApiTests.cs`:**
   * Implements `WeaponAPI.md` spec on `DefinitionFieldMapper<CustomWeaponSkillDefinition>`, plugging into both melee weapons and ranged/thrown weapons backed by the **Projectile API**, plus `Suite14`, console commands, and debug inspector integration.
9. **Custom Magic School / Spell Creation API + `Suite15_MagicSchoolApiTests.cs`:**
   * Implements Custom Magic School API on `DefinitionFieldMapper<CustomMagicSchoolDefinition>` + exhaustive regression test suite (`Suite15`), and revisits Materials API equipped/on-hit effects to support custom spells/schools.
10. **Custom Enemy Group Registry (`RegisterEnemyGroup`) & Custom Monster Creation API:**
    * Add extensible `RegisterEnemyGroup` `ModMessage` / `CustomEnemyGroupRegistry` so third-party mods (and our future Custom Monster Creation API) can map custom `MobileEnemy.ID`s or monster names to new or existing group tags shared across `CustomMaterialTargetResolver`, Auto-Pacify, and Combat HUD, with exhaustive regression tests.
11. **Standalone Suite 08 Assembly Verification (Deferred):**
    * Revisit `Suite08` reflection/manifest checks in standalone builds when requested.
12. **Refactor Debug Menu Scripts & Earlier Test Suites (`Suite01`–`Suite11`):**
    * Refactor oversized debug menu scripts and organize earlier test suites into focused `Debug/Tests/SuiteXX/` subfolders matching the `Suite12/` baseline.

## Session Overview
We are continuing our audit, SonarQube cleanup, and enhancement of **CustomSkillFramework (CSF)** in Daggerfall Unity (`671/671` synchronous checks + `41/41` UI coroutine checks + `5/5` 3D physics coroutine checks = `717/717` total checks passing across `Suites 01–12`, plus `GlassMaterialMod` standalone companion mod).

## Next Action
We just organized all 24 `Debug/UI/` scripts into clean domain subfolders (`Debug/UI/Shared/`, `Debug/UI/Inspector/`, `Debug/UI/Inspector/Skills/`, `Debug/UI/Inspector/Materials/`, `Debug/UI/Inspector/EquippedGear/`, `Debug/UI/CombatHud/`), consolidated repeated IMGUI toolbars/headers into `DebugTableGuiHelper` and material modifier formatting into `MaterialModifierFormatter`, updated `CustomSkillFramework.dfmod.json` and `TEST_GUIDE.md`, and verified all `717/717` automated tests pass.

To move forward on **Queue Item #1 (Finish SonarQube Codebase Audit & Cleanup)** and **Queue Item #2 (Third-Party Mod Vanilla Item Variant Support)**, upload:
1. **`Materials/State/CustomMaterialArmorVisualHelper.cs`**
2. **`Materials/State/CustomMaterialItemTintHelper.cs`**
`