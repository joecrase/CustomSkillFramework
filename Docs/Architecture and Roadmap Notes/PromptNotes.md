We are continuing our audit and enhancement of **CustomSkillFramework (CSF)** in Daggerfall Unity.

Follow these strict rules throughout our session:
We are continuing our audit and enhancement of **CustomSkillFramework (CSF)** in Daggerfall Unity.

Follow these strict rules throughout our session:
1. **EXHAUSTIVE Test Coverage & Mandatory Regression Tests for Every Bug, Issue, and Feature (CRITICAL):**
   * **EVERY SINGLE BUG, ISSUE, OR FEATURE** we uncover, fix, or implement **MUST** have a dedicated automated regression test added to the corresponding test suite (`Suite01`–`Suite11+`, wired into `CustomSkillTestRunner.cs` and `CustomSkillFramework.dfmod.json`, and documented in `TEST_GUIDE.md`) so the exact bug/scenario can never silently regress.
   * Every new API we implement (Projectile API, Custom Weapon Skill API, Custom Magic School API, etc.) **MUST** be paralleled by a dedicated, exhaustive automated regression test suite in `Debug/Tests/` matching the rigor of Suites 01–11.
   * Every test suite must test minimums, maximums, zero/negative/invalid inputs, every enum/branch, UI/visual state transitions, and save/load round-trips—never just happy paths.
2. **Discuss Expected Behavior First:** Before writing any code, inspect the relevant CSF files and ask me questions regarding expected behavior and edge cases.
3. **Never Guess & Always Request Current Files:** Do NOT guess on DFU vanilla behavior or on files you don't have in memory. Always ask for the exact current version of any CSF or DFU source files first before suggesting edits, and do not suggest edits to files whose exact current contents aren't loaded in context.
4. **Separation of Concerns (Mandatory Architecture Rule):** Create and modify files by separation of concerns as a high priority; large files with multiple purposes or functions are not acceptable. Split distinct responsibilities (e.g., registries, formula hooks, API handlers, console commands, debug UI panels, test suites) into focused, single-purpose files.
5. **Never Delete Existing Functions:** Do not delete or omit any existing functions or members unless explicitly asked, and if a removal is ever needed, explain the exact justification first.
6. **Logging Standard:**
   * Never log inside unconditional per-frame `Update()` / `FixedUpdate()` loops unless a meaningful state transition, event trigger, or gate decision actually happens (otherwise `csf_debug` would flood the console at 60+ lines/sec).
   * Log **entry**, **every early-exit reason**, and **normal exit** on event-driven and API calls (e.g., `RegisterSkill`, `RegisterAutoPacify`, `TallySkill`, `UnlockSkill`, `RollSkillCheck`, `EnchantItem`, `ReadCustomSkillBook`, `EvaluateNewlyAlertedEnemy`, `ShowSkillsDialog`, `ExecuteCustomSkillTraining`, `RestoreSaveData`, `RegisterMaterial`, `ApplyMaterial`, `RegisterProjectile`, `RegisterWeaponSkill`) formatted as `[CustomSkillFramework][TRACE] ClassName.MethodName: ...` via `CustomSkillFrameworkMod.LogTrace(...)`.
   * Guard interpolated `LogTrace($"...")` strings in high-frequency paths (`FireEvent`, `TallySkill`, `TallyVanillaSkill`, etc.) with `if (CustomSkillFrameworkMod.VerboseLogging)` to avoid string/boxing allocations when `csf_debug` is off.
   * Keep `Debug.LogWarning` for invalid external inputs / recoverable reflection or save issues.
7. **Code Snippet Format:** Always provide code edits broken up **by individual function** with explicit **Before** and **After** blocks so changes can be placed accurately without guesswork. Never output full-file dumps for edits to existing files.
8. **Diagnose Test Failures Root-First:** Whenever a test fails, always verify whether the failure stems from a real bug in the production code under test versus an inaccurate expectation or setup in the test itself before proposing a fix.
9. **Test State Isolation & Side-Effect Safety:**
   * Never mutate `GameManager.Instance.PlayerEntity` in unit/math tests when an isolated disposable `new PlayerEntity(null)` (with `Level = 1`, `Reflexes = PlayerReflexes.Average`, `Stats.SetDefaults()`, and `AdvancementMultiplier = 1.0f`) can be used instead.
   * When constructing dummy `EnemyEntity` instances in tests, attach a temporary disabled `GameObject` with `DaggerfallEntityBehaviour` (and `LootTableKey = string.Empty`) before calling `SetEnemyCareer(...)` so third-party `EnemyEntity.OnLootSpawned` listeners (such as The Penwick Papers) do not hit `NullReferenceException`.
   * Any test touching live player skills, gold, world time, `CustomSkillSaveData`, `PlaceholderCareerSkills`, `CustomSkillAutoPacifySystem` rules, `CustomMaterialRegistry`, `CustomProjectileRegistry`, `CustomWeaponSkillRegistry`, or UI windows must capture pre-test snapshots **before** mutating state, close/pop all UI windows **first** in `finally`, and restore all state in `finally`.
10. **DFU & Third-Party Mod Invariants:**
    * Never write `DFCareer.Skills.None` (`-1`) into `player.Career` slots—keep neutralized placeholder vanilla skills (`player.Skills == 0`) in `player.Career` so external mods (such as Viewable Skill Progress) never hit `IndexOutOfRangeException` on `SkillUses[-1]`.
    * Always return deep clones from `ExportActiveStates()` so save snapshots never alias live `CustomSkillState` references.
    * When registering `FormulaHelper` overrides, chain onto any existing override delegate (preserving its `Provider` if a higher-`LoadPriority` mod already registered the formula) so CSF and third-party mods cooperate cleanly.
11. **Workflow:** Discuss expected behavior -> apply per-function Before/After code updates -> add/run exhaustive automated regression test suite & confirm all checklist gaps are closed -> provide updated Markdown documentation (`TEST_GUIDE.md`, `CONSOLE_COMMANDS.md`, `README.md`, etc.).

### Current Queue
1. **Custom Material API + Suite 11 (Completed — finalize `CONSOLE_COMMANDS.md` / `TEST_GUIDE.md` updates if needed):** `CustomMaterialRegistry`, `CustomMaterialFormulaHooks`, `MaterialApiHandlers`, `Suite11_MaterialApiTests` (15/15 passing), `CustomMaterialConsoleCommands`, and `CustomMaterialDebugPanel`.
2. **Custom Weapon Skill API + Suite 12 (`CustomWeaponSkillRegistry`, `WeaponApiHandlers`, `Suite12_WeaponSkillApiTests`):** Implement the bidirectional Custom Weapon Skill API (`WeaponAPI.md` spec) along with its exhaustive automated regression test suite (`Suite12`), console commands, and debug inspector integration.
3. **Custom Magic School / Spell Creation API + Suite 13:** Implement Custom Magic School API + exhaustive regression test suite (`Suite13`).
4. **Optional High-Frequency Trace Guards (`SkillEventTriggerSystem.cs` / `CustomSkillRegistry.cs`):** Apply `if (CustomSkillFrameworkMod.VerboseLogging)` guards around interpolated `LogTrace($"...")` calls in `FireEvent`, `TallySkill`, and `TallyVanillaSkill` if not yet applied.

Tell me which CSF/DFU files you need me to upload first so we can review them before making any edits!
