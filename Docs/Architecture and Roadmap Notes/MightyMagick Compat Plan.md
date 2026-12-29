# `MightyMagick` (`v0.14.0`) Compatibility Design Document

## 1. Overview & Scope
This document specifies the zero-dependency compatibility bridge (`MightyMagickCompat`) between **CustomSkillFramework (CSF)** and **MightyMagick** (`v0.14.0`, author: `kiskoller`, GUID: `9a015b3a-b249-472b-9a80-1f4c7d0a19f0`), scoped strictly to CSF's **existing** systems (Materials API, Neutralized Career Skills, and `FormulaHelper` override management). Future systems (Special Cloth/Robe Materials and Custom Magic School API) will extend this bridge later.

### Load Order & Lifecycle Context
* **Load Order:** `MightyMagick` loads **below** `CustomSkillFramework` in typical mod lists (e.g., `CSF` at slot 253, `MightyMagick` at slot 279).
* **Startup Behavior:**
  1. During `Init()`, `MightyMagick` registers up to 4 `FormulaHelper` overrides (`CalculateSpellPointRecoveryRate`, `CalculateEffectCosts`, `SpellPoints`, `SavingThrowSpellEffect`) and applies up to 8 Harmony patches via `HarmonyPatcher`.
  2. Because `MightyMagick` loads after `CSF`, `MightyMagick` silently overwrites `SavingThrowSpellEffect` during `Init()`.
  3. During `Start()`, `CustomMaterialFormulaHooks.ReverifyOverrides()` + `FormulaOverrideWatchdog` detects the overwrite and re-wraps CSF around `MightyMagick` (`MightyMagick -> CustomSkillFramework`).
  4. **Lifecycle Activation Gate:** Just like `SvaCompatBridge.IsActive` and `PcaoCompatBridge.IsActive`, `ReverifyOverrides()` must include `MightyMagickCompat.IsActive` in its startup takeover check so CSF always installs and wraps `SavingThrowSpellEffect` (and any cost/progression bridges) even when `MightyMagick` is enabled without custom material mods registered during `Init()`.

---

## 2. Active Collisions & Resolution Design

### 2.1 `EquipmentPenalty` Armor Tier Misclassification (`FormulaPatches.GetItemPenalty`)
* **Root Cause:**
  * When `SpellCostModule.EquipmentPenalty` is enabled, `MightyMagick` runs a Harmony postfix (`PostFix_CalculateTotalEffectCosts`) on `FormulaHelper.CalculateTotalEffectCosts` when `casterEntity == null` (i.e., player spells).
  * `FormulaPatches.GetItemPenalty(item)` inspects `item.NativeMaterialValue`:
    * `0` (Leather) → `+5%` spell cost per piece
    * `256` (Chain) → `+10%` spell cost per piece
    * Any other value (`_`) → **`+20%` spell cost per piece (Plate)**
  * Because CSF custom materials encode a custom material hash (`> 256`) into `item.NativeMaterialValue`, **every CSF custom light/leather or chain armor piece is penalized as heavy Plate (`+20%` per piece)**.
  * Weapons (`ItemGroups.Weapons`, excluding Staff `TemplateIndex == 115`) receive `+30%`, and Shields (`TemplateIndex` `109–112`) receive `+10%`, which already match custom weapons and shields.
* **Design Resolution:**
  * `MightyMagickCompat` inspects `MightyMagickMod.Instance.MightyMagickModSettings.SpellCostSettings.EquipmentPenalty` via cached reflection.
  * When `EquipmentPenalty` is enabled and the player is wearing equipped CSF custom armor (`ItemGroups.Armor`, non-shield), compute the delta between each piece's true `EquivalentTier` penalty (`Leather` → `5%`, `Chain` → `10%`, `Iron` and above → `20%`) and the `20%` Plate penalty `MightyMagick` charged (`deltaPercent = expectedPenalty - 20`).
  * Adjust the resulting total spell-point cost by that net percentage delta (respecting `SpellCostSettings.Multiplier` if `UseCostMultiplier` is also enabled) so custom Leather/Hide/Silk armor gets `+5%` and custom Chain armor gets `+10%` instead of `+20%`.

---

### 2.2 `SavingThrowSpellEffect` & Custom Material Elemental Resistances (`SavingThrowOverride.cs` vs. `CustomMaterialMagicHooks.cs`)
* **Root Cause:**
  * `MightyMagick`'s `SavingThrowOverride.SavingThrow` replaces vanilla save-or-suck checks with a continuous percentage scaler (`(100 - resistance) * (100 + casterWillpower - targetWillpower) * SavingThrowSettings.Multiplier / 100`).
  * Inside `SavingThrowOverride`, `MightyMagick` computes `resistance` via `ResistanceAggregator`, which reads only `target.Career`, `playerEntity.GetLiveRaceTemplate()`, `Biography`, `target.HasResistanceFlag(elementType)`, and `resistanceModifier * 2`—**completely ignoring CSF's custom material elemental/magic resistances (`ElementalResistances` / `ComputeSavingThrowMaterialBonus`)**.
  * Meanwhile, in `CustomMaterialMagicHooks.OnSavingThrowSpellEffect`:
    * Currently, when `prevSavingThrowSpellEffect != null` (`MightyMagick`) AND `matSaveBonus != 0`, CSF discards `upstreamPct` (`MightyMagick`'s Willpower-scaled result) and falls back to `OnSavingThrow(...)` -> `EvaluateVanillaSavingThrow(...)`, **losing `MightyMagick`'s Willpower scaling and `SavingThrowSettings.Multiplier` whenever custom resistance armor is equipped**.
    * Conversely, if `matSaveBonus == 0`, CSF keeps `MightyMagick`'s `upstreamPct` and still applies `FlatDamageReduction` and `ElementalDamageMultiplier` afterward.
* **Design Resolution:**
  * When `MightyMagickCompat.IsSavingThrowActive` is `true` and `prevSavingThrowSpellEffect` points to `MightyMagick`:
    1. Always invoke `prevSavingThrowSpellEffect(sourceEffect, target)` first so `MightyMagick`'s Willpower differential and `SavingThrowSettings.Multiplier` remain active on every spell.
    2. When `matSaveBonus != 0` (equipped custom armor/shield provides elemental or magic resistance/weakness), apply `matSaveBonus` directly as a percentage resistance offset to `MightyMagick`'s returned percentage (`Mathf.Clamp(Mathf.RoundToInt(upstreamPct * (100f - matSaveBonus) / 100f), 0, 100)` or equivalent resistance delta matching `ResistanceAggregator`'s `100 - resistance` scale) **without** discarding `MightyMagick`'s Willpower calculation.
    3. Continue running CSF's post-save `FlatDamageReduction`, slot-weighted `ElementalDamageMultiplier`, and `ConditionLossMultiplierVsElement` wear pipeline on top of that combined percentage.

---

### 2.3 `SpellAbsorb.TryAbsorption` & Custom Material Resistances (`SpellAbsorb.cs`)
* **Root Cause:**
  * When `AbsorbSettings.Enabled` and `AbsorbSettings.CalculateWithResistances` are enabled, `MightyMagick`'s Harmony prefix (`Prefix_TryAbsorbtion`) replaces `EntityEffectManager.TryAbsorption` and scales spell-absorption chance using `ResistanceAggregator`.
  * Because `ResistanceAggregator` checks `target.HasResistanceFlag(elementType)` and `target.GetResistanceChance(elementType)`, any custom material elemental resistance that only lives in CSF's `CustomMaterialDefinition.ElementalResistances` dictionary (without setting native entity resistance flags) will not affect `MightyMagick`'s resistance-scaled absorption chance.
* **Design Resolution:**
  * Verify during `CustomMaterialEquippedEffectSync` / `UpdateEntityMods` whether custom material `ElementalResistances` should populate native entity resistance flags/chances (or expose a helper on `MightyMagickCompat`) while ensuring `CustomMaterialMagicHooks.OnSavingThrowSpellEffect` does not double-count native flags when CSF evaluates its own resistance bonus.

---

### 2.4 Neutralized Placeholder Career Skills (`SkillsPatches.cs` & `SpellCostSkillChecker.cs`)
* **Root Cause:**
  * `MightyMagick`'s `SpellProgressionModule` Harmony patches directly inspect the player's vanilla magic skills (`Alteration`, `Destruction`, `Restoration`, `Illusion`, `Mysticism`, `Thaumaturgy`):
    * `SpellCostSkillChecker.CanSpellBeCast` blocks spell casting (`SetReadySpell`) and spell purchasing (`BuyButton_OnMouseClick`) if `PlayerEntity.Skills.GetLiveSkillValue(magicSkill) < Round(spellPointCost * SpellCostCheckMultiplier)`.
    * `EntityEffectManagerPatches.Prefix_TallyPlayerReadySpellEffectSkills` tallies `TallySkill(magicSkill, spellPointCost)` on cast, and `SkillsPatches.Postfix_GetAdvancementMultiplier` multiplies advancement by `SkillProgressionSettings.Multiplier`.
  * If a custom career/class in CSF neutralizes one of the 6 vanilla magic skills (setting its live value to `0` or `5`) in order to replace it with a custom skill, `SpellCostSkillChecker` will read `0`/`5` and **lock the player out of buying or casting spells** tied to that neutralized slot.
* **Design Resolution:**
  * Include `MightyMagickCompat.IsActive` in `CustomMaterialFormulaHooks.ReverifyOverrides()` takeover checks (alongside `SvaCompatBridge.IsActive` and `PcaoCompatBridge.IsActive`).
  * Ensure any neutralized placeholder magic skill slot resolves to its mapped custom skill's effective live value (or does not falsely gate spells when neutralized), and document the compatibility rule against neutralizing the 6 core magic skills without a custom magic skill mapping.

---

## 3. Diagnostic Monitoring, HUDs & Watchdog Tooling

To make magic calculations, equipment penalties, resistance stacking, and third-party Harmony/Formula overrides transparent in-game without digging through `Player.log`, introduce the following monitoring tools:

### 3.1 Magic & Spellcasting Diagnostic HUD (`csf_magic_hud`)
* **Spell Cost & Equipment Penalty Telemetry:**
  * Displays **Base Spell Cost** (`Vanilla` / `Unleveled Spells` / `MightyMagick`), **Cost Multiplier** (`MightyMagick` `UseCostMultiplier`), and **Equipped Armor Penalty** (`+5%` Leather, `+10%` Chain, `+20%` Plate, `+10%` Shield, plus any `MightyMagickCompat` `EquivalentTier` adjustment).
  * Displays **Skill-Gate Status** (`SpellCostSkillChecker`: required skill threshold vs. player's live skill value, flagging if a neutralized placeholder skill blocked the cast).
* **Incoming Spell Saving Throw & Resistance Breakdown:**
  * Displays **Element / Effect Flags**, **Estimated Raw Magnitude**, **Resistance Sources** (`Career`, `Race`, `Biography`, `Native Flags`, `MightyMagick` Willpower differential, and CSF `matSaveBonus`), **`SavingThrowSpellEffect` % Result**, **Flat `ElementalDamageReduction`**, and **Slot-Weighted `ElementalDamageMultiplier`**.
* **Spell Absorption & Magicka Regen Telemetry:**
  * Displays **Absorption Roll vs. Threshold** (`Career` + `SpellAbsorption` effect + `MightyMagick` resistance scaling), **Magicka Restored**, and **Active Magicka Regen Rate** (`MightyMagick` vs. Vanilla).
* **Magic XP / Skill Tally Feed:**
  * Shows which skill received XP on spell cast (`Vanilla 1-tally` vs. `MightyMagick` cost-scaled tally + `SkillProgressionSettings.Multiplier`, or custom magic school skill routing).

### 3.2 Expanded Formula HUD (`csf_formula_hud` / `csf_combat_hud formulas` Magic & Item Tab)
* Extends `CombatFormulaPanelRenderer`'s chain-walking engine (`BuildFullDelegateChain`) with a second tab or section covering **Magic, Item & Progression Formulas** (`SavingThrow`, `SavingThrowSpellEffect`, `CalculateEffectCosts`, `SpellPoints`, `CalculateSpellPointRecoveryRate`, `MagicResist`, `GetItemEnchantmentPower`, `ApplyConditionDamageThroughPhysicalHit`, `DamageEquipment`, `CalculateItemRepairCost`, `CalculateSkillUsesForAdvancement`) so chains like `MightyMagick -> CustomSkillFramework` and `Unleveled Spells` are visible on screen.

### 3.3 Live Equipped Material & Modifier Inspector (`csf_gear_hud`)
* Displays every equipped slot (`Head`, `Chest`, `Legs`, `Feet`, `Hands`, `RightArm`, `LeftArm`, `Shield`, `RightHand`, `LeftHand`) with its detected **Custom Material ID**, **`EquivalentTier`**, **Effective AR / DR**, **Condition (`current/max`)**, and **Visual Override Status** (`Atlas Tint`, `Paperdoll Override`, `FPSWeapon Override`).
* Summarizes live **Elemental Resistances**, **Flat Elemental DR**, **Saving Throw Bonus**, **Poison Duration Multiplier**, **`MightyMagick` Spell Cost Penalty %**, and **Active `EquippedEffects`**.

### 3.4 Expanded Watchdogs (`FormulaOverrideWatchdog` + `HarmonyPatchWatchdog`)
* **Continuous Lazy-Override Audit (`csf_watchdog_audit`):** Re-audits `FormulaHelper.overrides` on scene/state transitions (and on demand via console) to catch mods that lazily register overrides after `Start()` (e.g., `Unleveled Spells` or `The-Penwick-Papers`).
* **Harmony Patch Collision Scanner (`[CSF] [HarmonyWatchdog]`):** Scans `Harmony.GetAllPatchedMethods()` on critical DFU methods (`CalculateEffectCosts`, `CalculateTotalEffectCosts`, `TryAbsorption`, `SetReadySpell`, `TallyPlayerReadySpellEffectSkills`, `GetAdvancementMultiplier`, `GetWeaponSkillID`) and logs stacked `Prefix`/`Postfix`/`Transpiler` patches across mods.

---

## 4. Verification & Regression Test Plan (`Suite 09 — Section 9M`)
Once implemented, add `Suite09_MightyMagickCompatTests.cs` (`Section 9M`) covering:

1. **`9M.1` Detection & Lifecycle Takeover:** `MightyMagickCompat.IsActive` detection, settings reflection (`EquipmentPenalty`, `SavingThrowSettings.Enabled`, `AbsorbSettings.Enabled`), and `ReverifyOverrides()` takeover verification.
2. **`9M.2` `EquipmentPenalty` Custom Armor Tier Correction:** Verify equipped custom `Leather`-tier armor applies `+5%` (not `+20%` Plate) and custom `Chain`-tier armor applies `+10%` (not `+20%` Plate) to spell cost calculations.
3. **`9M.3` `SavingThrowSpellEffect` Willpower + Custom Resistance Blending:** Verify `OnSavingThrowSpellEffect` preserves `MightyMagick`'s Willpower scaling while applying equipped custom material elemental resistance (`matSaveBonus`) and `FlatDamageReduction` / `ElementalDamageMultiplier` cleanly.
4. **`9M.4` Formula Watchdog Chain Verification:** Verify `FormulaOverrideWatchdog` reports `MightyMagick -> CustomSkillFramework` on `SavingThrowSpellEffect` with zero silent overwrite warnings remaining after `ReverifyOverrides()`.
