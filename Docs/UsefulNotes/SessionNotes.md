# CustomSkillFramework (v1.3) — Session Summary & Next-Session Todo

## 1. Completed Today

### A. Documentation & Repository Parity
* **`README.md` Updated to v1.3:** Merged all subsystem details from `Features.md`, added the Custom Material API overview and all 13 `ModMessage` endpoints, updated `csf_*` console commands (`Suites 1`–`14`), removed the dead `REGRESSION_TESTS.md` link, and updated all documentation links to match the `Docs/` folder structure.

### B. RoleplayRealism-Items Compatibility (`Compat/Items/`)
* **Split into 3 Single-Purpose Compat Files:**
  * `Compat/Items/CustomMaterialRriClassifier.cs` — Detects `RoleplayRealism-Items` and classifies Mail (`515..519`) vs. Brigandine/Leather (`520..526`) armors and custom weapons (`513..514`).
  * `Compat/Items/CustomMaterialRriArmorScaler.cs` — Scales custom material `ArmorRating` proportionally (`0.85x` for Mail, `0.70x` for Brigandine/Light, `1.0x` for standard Plate) across both Player and Enemy `ArmorValues`.
  * `Compat/Items/CustomMaterialRriVisualBridge.cs` — Protects R&R-Items custom armors from vanilla variant-family clamping, `Chain -> Leather` resets, and `CurrentVariant` `"mail "` / `"brig "` prefix duplication while keeping `PlayerTextureArchive` morphology synced.
* **Core Material Hook Fixes:**
  * Switched material resolution from the overridden `item.NativeMaterialValue` property to the raw backing field `item.nativeMaterialValue` across `CustomMaterialRegistry`, `CustomMaterialItemApplier`, and `CustomMaterialLootHook`.
  * Registered and chained `FormulaHelper.GetArmorEnchantmentMultiplier` and `FormulaHelper.GetWeaponEnchantmentMultiplier` in `CustomMaterialFormulaHooks` and `CustomMaterialItemHooks`.
  * Added mod `.png` texture tinting support (`TextureReplacement.TryImportTexture` + readable `RenderTexture` copy) in `CustomMaterialItemTintTextureBuilder` for R&R-Items custom archives (`520..526`), and allowed `invRecord >= 0` paperdoll seeding in `CustomMaterialItemTintHelper`.

### C. Regression Tests & Developer Console Tools
* **Dedicated Suite 11 Section (`11AG`):** Created `Debug/Tests/Suite11/Suite11_MaterialRriCompatTests.cs` covering raw `nativeMaterialValue` lookup, proportional `0.85x` / `0.70x` AC scaling, clean naming/variant handling, enchantment multipliers, and loot deduplication.
* **R&R Armor Test Command:** Added `csf_test_rri_armor` in `CustomMaterialConsoleCommands.cs` to spawn all 12 R&R-Items armors (`515..526`) with a custom material applied and no dye override.

---

## 2. Next-Session Todo List

### Priority 1 — Explicit R&R-Items Template Lookup Table
* Replace the `513..526` integer range constants in `Compat/Items/CustomMaterialRriClassifier.cs` with a centralized, explicit `IReadOnlyDictionary<int, RriTemplateSpec>` lookup table mapping each exact R&R-Items template ID (`513`–`526`) to its `ItemGroups`, `RriArmorCategory`, and canonical item name.
* Update `SpawnRriTestArmorSetCommand` in `Debug/Console/CustomMaterialConsoleCommands.cs` to iterate directly over `CustomMaterialRriClassifier.RriTemplateTable` when spawning all 12 R&R armors.

### Priority 2 — In-Game Verification & Final Doc Cleanup
* Verify `csf_test_rri_armor` in-game (checking all 12 R&R armors' inventory icons, paperdoll visuals, un-dyed material application, and scaled AC values).
* Run `csf_run_all_tests 11` and confirm all `11AG` assertions pass.
* Once verified, update `Docs/Custom Material API.md` (documenting R&R-Items `0.85x` Mail / `0.70x` Brigandine `ArmorRating` scaling) and `Docs/Automated & Player Regression Test Guide.md` (adding `11AG`), and delete `Features.md` from `CustomSkillFramework.dfmod.json`.

### Priority 3 — Suite 12 Refactoring & Remaining SonarQube S107 Cleanup
* Migrate remaining callers of `LiveCombatActionFixtures` (`CreateLiveEnemy`, `CastLiveSpellByTargetType`) and `CombatHudTelemetryRecorder` to their parameter-grouping request structs to resolve the remaining SonarQube `S107` findings.
* Organize Suite 12/13 into focused single-responsibility files with a unified master runner (`Suite 11` style).
