# CustomSkillFramework — Performance Audit & Optimization Backlog

## Overview
This document captures performance audit findings for the **Custom Material API**, **Combat Formula Hooks**, and **Debug UI / HUD** subsystems (`CustomMaterialRegistry`, `CustomMaterialFormulaHooks`, `CombatToHitHudOverlay`, `CustomMaterialDebugPanel`, `CustomEquippedGearDebugPanel`, and `CustomSkillEnchantmentSyncBehaviour`).

---

## Priority 1: Hot Combat Paths (Per-Swing & Per-Hit Execution)

### 1.1 `CustomMaterialFormulaHooks.OnCalculateAttackDamage` — Repeated `EntityHasEquippedCustomMaterialArmor` Scan
* **Current Behavior:** Every physical attack (including AI-vs-player and player-vs-AI using purely vanilla gear) iterates through all 27 slots of `target.ItemEquipTable.EquipTable` and executes dictionary lookups in `CustomMaterialRegistry.GetMaterialForItem(item)` to check `defenderHasCustomArmor`.
* **Optimization:**
  * Short-circuit immediately at the top of `OnCalculateAttackDamage` when `!CustomMaterialRegistry.HasAnyMaterials && !CombatToHitHudOverlay.IsVisible`.
  * Track a cached `CustomMaterialRegistry.PlayerHasEquippedCustomArmor` boolean updated inside `ForceSyncEquippedMaterials()` so player-defender checks are an $O(1)$ boolean read instead of a 27-slot loop.

### 1.2 `CustomMaterialRegistry.EvaluateStackedDefenseBonus` & `EvaluatePoisonDurationMultiplier` — Per-Hit Collection Allocations
* **Current Behavior:** Every physical or elemental hit on a custom-armored defender allocates `new List<DaggerfallUnityItem>()`, `new HashSet<ulong>()`, `new List<DaggerfallUnityItem>()`, and `new Dictionary<string, ...>()` inside `GetDistinctEquippedItems`, `GetPhysicalDefenseItemsForBodyPart`, and `EvaluateStackedDefenseBonus`.
* **Optimization:**
  * Reuse static scratch collections (`reusableItemList`, `reusableUidSet`, `reusableBodyPartList`, `reusableMatAccDict`) cleared at the start of each call (safe on Unity's single-threaded main loop).
  * Fast-path single-piece `VanillaParity` hits without allocating or populating multi-material accumulation dictionaries when only 1 piece covers `struckBodyPart`.

### 1.3 `CustomMaterialRegistry.ResolveTargetDictionaryValue` & `MatchesTargetKey` — Localized Enemy Name Lookup & String Allocation
* **Current Behavior:** Calls `TextManager.Instance?.GetLocalizedEnemyName(mobileId)` and `.Trim()` on every hit whenever `DamageVsTarget`, `ToHitVsTarget`, `DamageReductionVsTarget`, or `DefenseToHitVsTarget` is non-empty.
* **Optimization:**
  * Cache `mobileId -> trimmedLocalizedName` in a static `Dictionary<int, string>` so `GetLocalizedEnemyName` and `.Trim()` only execute once per enemy type per session.

---

## Priority 2: Debug UI & HUD Paths (`OnGUI()` Frame Budget)

### 2.1 `CombatToHitHudOverlay` — Per-Pass `GUIStyle` Allocations & Duplicate `Physics.SphereCast`
* **Current Behavior:**
  * When `csf_hit_hud` is hidden (`isVisible == false`), `OnGUI()` exits immediately with **0 allocations** and **0 raycasts**.
  * When `csf_hit_hud` is visible, `OnGUI()` runs multiple times per frame (`Layout` and `Repaint` events), allocating `new GUIStyle(GUI.skin.label)` 4+ times per pass and executing `Physics.SphereCast` twice per frame instead of once.
* **Optimization:**
  * Cache `GUIStyle` instances lazily in static fields (`cachedRichStyle11`, `cachedRichStyle12`, `cachedRichStyle13`) instead of constructing `new GUIStyle` inside `OnGUI()`.
  * Move `FindCrosshairEnemy` (`Physics.SphereCast`) from `OnGUI()` into `Update()` (or throttle to every 2–3 frames) and store `cachedCrosshairEnemy` + `cachedCrosshairDistance` for `OnGUI()` to read.

### 2.2 `CustomMaterialDebugPanel` & `CustomEquippedGearDebugPanel` — `GUIStyle` & LINQ Allocations While Open
* **Current Behavior:**
  * Zero overhead when `CustomSkillDebugOverlay` is closed.
  * When open on the **Materials** or **Equipped Gear** tab, `CreateColoredLabelStyle`, `CreateRichLabelStyle`, and `DrawSortHeader` allocate `new GUIStyle` objects per cell/header on every `OnGUI` pass, alongside LINQ `.Select()` / `.Concat()` chains.
* **Optimization:**
  * Cache `GUIStyle` instances by `(fontSize, color, wrap)` key in a static dictionary inside each panel.
  * Cache formatted `BuildEffectsColumnText` strings per `CustomMaterialDefinition` (invalidated on `RegisterMaterial` / `UpdateMaterial`) rather than rebuilding `string.Join` + LINQ projections every frame.

---

## Priority 3: Low-Impact / Already Optimal Paths (No Action Needed)

* **`CustomSkillEnchantmentSyncBehaviour.Update()` (`ComputeEquipSignature`):** Performs pure integer/hash arithmetic over the 27-slot `EquipTable` with **0 bytes/frame** heap allocation; already optimal.
* **`CustomMaterialFormulaHooks` Lazy Installation:** Zero `FormulaHelper` overrides are installed until at least one custom material is registered (or `csf_hit_hud` is toggled on), ensuring zero baseline overhead when unused.
