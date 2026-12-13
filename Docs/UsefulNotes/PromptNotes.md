We are continuing our audit and enhancement of **CustomSkillFramework (CSF)** in Daggerfall Unity (`560/560` synchronous checks + `41/41` UI coroutine checks currently passing in both Editor and standalone builds, plus `GlassMaterialMod` standalone companion mod).

Follow these strict rules throughout our session:
1. **EXHAUSTIVE Test Coverage & Mandatory Regression Tests for Every Bug, Issue, and Feature (CRITICAL):**
   * **EVERY SINGLE BUG, ISSUE, OR FEATURE** we uncover, fix, or implement **MUST** have a dedicated automated regression test added to the corresponding test suite (`Suite01`–`Suite11+`, wired into `CustomSkillTestRunner.cs` and `CustomSkillFramework.dfmod.json`, and documented in `TEST_GUIDE.md`) so the exact bug/scenario can never silently regress.
   * Every new API we implement (Projectile API, Custom Weapon Skill API, Custom Magic School API, etc.) **MUST** be paralleled by a dedicated, exhaustive automated regression test suite in `Debug/Tests/` matching the rigor of Suites 01–11.
   * Every test suite must test minimums, maximums, zero/negative/invalid inputs, every enum/branch, UI/visual state transitions, and save/load round-trips—never just happy paths.
   * Ensure all test suites report failures accurately (`CustomSkillTestRunner` verifies both `Passed == Total` and `Failures.Count == 0`, and `catch` blocks log full exception type + target site).
2. **Discuss Expected Behavior First & Hold Code Until Approved:** Before writing any code, inspect the relevant CSF and DFU files, discuss expected behavior, edge cases, and design trade-offs, and do not output implementation code until I explicitly give the go-ahead.
3. **Never Guess & Always Request Current Files:** Do NOT guess on DFU vanilla behavior, enum member names (e.g. `FactionFile.GuildGroups`, `MobileTypes`), or on files you don't have in memory. Always ask for the exact current version of any CSF or DFU source files first before suggesting edits, and never output `Before` / `After` blocks for files whose exact current contents aren't loaded in context.
4. **Separation of Concerns & Single-Source-of-Truth Architecture (Mandatory Rules):**
   * Create and modify files by separation of concerns as a high priority; large files with multiple purposes or functions (~300+ lines or multiple distinct jobs) are not acceptable. Split distinct responsibilities into focused, single-purpose files (`Models/`, `Serialization/`, `State/`, `Combat/`, `Hooks/`, `Debug/Console/`, `Debug/UI/`, `Debug/Tests/`).
   * **Single Source of Truth for Registered Models:** Design every new registrable definition class (`CustomProjectileDefinition`, `CustomWeaponSkillDefinition`, `CustomMagicSchoolDefinition`, etc.) early on using `[DefinitionField(...)]` attributes + `DefinitionFieldMapper<T>` (`API/Serialization/`) so dictionary parsing, partial updates, dictionary export, and save-file fallback serialization (`SerializedDefinitionFieldEntry`) never duplicate field lists across multiple files.
5. **Never Delete Existing Functions:** Do not delete or omit any existing functions or members unless explicitly asked, and if a removal is ever needed, explain the exact justification first.
6. **Logging Standard:**
   * Never log inside unconditional per-frame `Update()` / `FixedUpdate()` loops unless a meaningful state transition, event trigger, or gate decision actually happens (otherwise `csf_debug` would flood the console at 60+ lines/sec).
   * Log **entry**, **every early-exit reason**, and **normal exit** on event-driven and API calls (e.g., `RegisterSkill`, `RegisterAutoPacify`, `TallySkill`, `UnlockSkill`, `RollSkillCheck`, `EnchantItem`, `ReadCustomSkillBook`, `EvaluateNewlyAlertedEnemy`, `ShowSkillsDialog`, `ExecuteCustomSkillTraining`, `RestoreSaveData`, `RegisterMaterial`, `ApplyMaterial`, `RegisterProjectile`, `RegisterWeaponSkill`) formatted as `[CustomSkillFramework][TRACE] ClassName.MethodName: ...` via `CustomSkillFrameworkMod.LogTrace(...)`.
   * Guard interpolated `LogTrace($"...")` strings in high-frequency paths (`FireEvent`, `TallySkill`, `TallyVanillaSkill`, etc.) with `if (CustomSkillFrameworkMod.VerboseLogging)` to avoid string/boxing allocations when `csf_debug` is off.
   * Keep `Debug.LogWarning` for invalid external inputs / recoverable reflection or save issues.
7. **Code Snippet Format:** Always provide code edits broken up **by individual function** with explicit **Before** and **After** blocks (including sufficient surrounding lines so unique locations are unmistakable) so changes can be placed accurately without guesswork. Never output full-file dumps for edits to existing files.
8. **Diagnose Test Failures Root-First:** Whenever a test fails, always verify whether the failure stems from a real bug in the production code under test versus an inaccurate expectation or setup in the test itself before proposing a fix.
9. **Test State Isolation & Side-Effect Safety:**
   * Never mutate `GameManager.Instance.PlayerEntity` in unit/math tests when an isolated disposable `new PlayerEntity(null)` (with `Level = 1`, `Reflexes = PlayerReflexes.Average`, `Stats.SetDefaults()`, and `AdvancementMultiplier = 1.0f`) can be used instead.
   * When constructing dummy `EnemyEntity` instances in tests, attach a temporary disabled `GameObject` with `DaggerfallEntityBehaviour` (and `LootTableKey = string.Empty`) before calling `SetEnemyCareer(...)` so third-party `EnemyEntity.OnLootSpawned` listeners (such as The Penwick Papers) do not hit `NullReferenceException`.
   * In guild tests, instantiate concrete guild templates (`new MagesGuild()`, `new FightersGuild()`) rather than `GuildManager.GetGuild(...)` (which returns `NonMemberGuild` on fresh non-member test characters).
   * Any test touching live player skills, gold, world time, `CustomSkillSaveData`, `PlaceholderCareerSkills`, `CustomSkillAutoPacifySystem` rules, `CustomMaterialRegistry`, `CustomProjectileRegistry`, `CustomWeaponSkillRegistry`, or UI windows must capture pre-test snapshots **before** mutating state, close/pop all UI windows **first** in `finally`, and restore all state in `finally`.
10. **DFU & Third-Party Mod Invariants & Vanilla Math Protection:**
    * Ensure all new framework systems leave pure vanilla combat/formulas untouched and introduce zero unintended deltas when custom features are unused (including when attackers wield vanilla weapons or unarmed attacks against custom armor, and vice versa).
    * Never write `DFCareer.Skills.None` (`-1`) into `player.Career` slots—keep neutralized placeholder vanilla skills (`player.Skills == 0`) in `player.Career` so external mods (such as Viewable Skill Progress) never hit `IndexOutOfRangeException` on `SkillUses[-1]`.
    * Always return deep clones from `ExportActiveStates()` so save snapshots never alias live `CustomSkillState` references.
    * When registering `FormulaHelper` overrides, chain onto any existing override delegate (preserving its `Provider` if a higher-`LoadPriority` mod already registered the formula) so CSF and third-party mods cooperate cleanly.
    * In DFU, armor rating updates on `ArmorValues` scale by `effectiveRating * 5` (matching `DaggerfallEntity.UpdateEquippedArmorValues` and `PaperDoll.RefreshArmourValues`), and armor visual creation must sync `PlayerTextureArchive` to the active `PlayerEntity.Gender` and `PlayerEntity.Race`.
11. **Workflow:** Discuss expected behavior -> wait for explicit go-ahead -> apply per-function Before/After code updates -> add/run exhaustive automated regression test suite & confirm all checklist gaps are closed -> provide updated Markdown documentation (`TEST_GUIDE.md`, `MaterialAPI.md`, `CONSOLE_COMMANDS.md`, `README.md`, etc.).

### Current Queue
1. **Test Suite Failure & Exception Reporting Audit (`CustomSkillTestRunner` & `Suite01`–`Suite11`):**
   * Audit all test suites and `CustomSkillTestRunner` so unhandled exceptions increment `Total` (or mark the suite outcome failed in the final summary line) and log full exception details, preventing `560/560 synchronous checks passed` summaries when a suite catches an exception.
2. **End-to-End Live Combat Verification (Vulnerabilities, Saving Throws, Damage Resistances & Damage Bonuses):**
   * Verify in actual end-to-end combat (player vs. enemy, enemy vs. player, and spell/elemental saving throws) that weapon-type vulnerabilities/resistances (`Blunt`, `Slashing`, `Piercing`), material vulnerabilities, saving throws (`Shock`, etc.), elemental DR, and damage bonuses alter final HP/damage dealt in-game, and expand automated combat tests if any gap is found.
2. **Combat Hud** crosshair target should keep the last target up and not disappear right away, enemy ac value should have negative sign to reflect how it actually affects the attack chance, need a general section for special effects (both in damage and accuracy) like silver weapons / blunt weapons with skeletons. Some of these numbers also just don't make sense.
3. **Third-Party Mod Vanilla Item Variant Support (Extra Variants Added to Vanilla Items):**
   * Investigate and support third-party mods that register or inject additional visual variants onto vanilla armor/weapon templates so `CustomMaterialArmorVisualHelper` (`ArmorVariant`, `ArmorVariants`, `IsVariantValidForArmorFamily`) and `CustomMaterialItemTintHelper` handle custom/extended variant ranges gracefully without clamping or missing textures.
4. **Armor Types & Colors (Custom Armor Visuals / Dye & Tint Refinements):**
   * Explore additional armor types/silhouettes (e.g., future `"Scale"` support) and custom armor/item color tinting refinements.
5. **Material Loot/Shop Blacklist & Whitelist Tags (`ExcludeWeaponTags` alongside `TargetWeaponTags`):**
   * Support excluding specific weapon/armor categories or item substrings in loot and shops, plus `Suite11` regression tests and docs.
6. **Debug UI Source-of-Truth Alignment (`CustomMaterialDebugPanel` & `CustomEquippedGearDebugPanel`):**
   * Explore metadata-driven formatting from `CustomMaterialDefinition` `[DefinitionField]` metadata so new material properties automatically surface in both debug panels without manual UI drift.
7. **Projectile API + `Suite12_ProjectileApiTests.cs` (Before Custom Weapon Skill API):**
   * Covers custom **ammunition** (arrows, bolts, sling stones, etc.: damage bonus/dice, recovery chance on hit/miss, elemental/enchanted arrowheads, quiver/stack consumption, custom missile visuals/prefabs, and seamless inheritance of `NativeMaterialValue` properties).
   * Covers **thrown weapons** (consumable/stack-based thrown projectiles that bridge weapon skills and projectile flight/recovery).
   * Built from day one on `DefinitionFieldMapper<CustomProjectileDefinition>`, layered under `Projectiles/` (`Models/`, `Serialization/`, `State/`, `Combat/`, `Hooks/`), paralleled by `Suite12_ProjectileApiTests.cs`, `Debug/Console/CustomProjectileConsoleCommands.cs`, debug panel integration, and documentation.
8. **Custom Weapon Skill API + `Suite13_WeaponSkillApiTests.cs`:**
   * Implements `WeaponAPI.md` spec on `DefinitionFieldMapper<CustomWeaponSkillDefinition>`, plugging into both melee weapons and ranged/thrown weapons backed by the **Projectile API**, plus `Suite13`, console commands, and debug inspector integration.
9. **Custom Magic School / Spell Creation API + `Suite14_MagicSchoolApiTests.cs`:**
   * Implements Custom Magic School API on `DefinitionFieldMapper<CustomMagicSchoolDefinition>` + exhaustive regression test suite (`Suite14`).
10. **Standalone Suite 08 Assembly Verification (Deferred):**
    * Revisit `Suite08` reflection/manifest checks in standalone builds when requested.
11. Refactor Debug menu scripts

To kick off **Queue Item #1 (Test Suite Failure & Exception Reporting Audit)**, ask me to upload **`CustomSkillTestRunner.cs`** (and any suite files you want audited) so we can inspect how suite failures and caught exceptions are aggregated before writing any code!
