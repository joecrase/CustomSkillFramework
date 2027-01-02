# Battle-Scarred Gear (BSG) & Custom Skill Framework (CSF) Compatibility Analysis

## 1. Summary & The `SVA -> BSG -> CSF -> BSG` Re-Entry Bug

### Why BSG Appears Twice in `CalculateAttackDamage`
In the Active Formula Overrides HUD, `CalculateAttackDamage` displays:
`SVA -> Battle-Scarred Gear -> CustomSkillFramework -> Battle-Scarred Gear`

This happens because `BattleScarredGearMain.Update()` polls `EnsureFormulaHooks()` every `2.0s`. When BSG loads before CSF:
1. BSG wraps `SVA` with `RunAttackDamageWrapper` (`SVA -> BSG`).
2. CSF initializes (or registers its first custom material) and wraps BSG (`SVA -> BSG -> CSF`).
3. Two seconds later, BSG's `EnsureAttackDamageHook()` sees CSF's delegate instead of its own, assumes its hook was overwritten, and wraps a **second** `RunAttackDamageWrapper` around CSF (`SVA -> BSG -> CSF -> BSG`).

### Exact Execution Impact (SVA Bypassed, Awakened Damage Applied Once)
* **Awakened damage is NOT doubled:** The outer `RunAttackDamageWrapper` increments `attackDepth` from `0` to `1` before calling `previous` (CSF). When CSF delegates down to the inner `RunAttackDamageWrapper`, `attackDepth` is `1` (`> 0`), so the inner wrapper skips adding awakened damage (and `AdjustWeaponAttackDamage` also skips when `attackDepth > 0`).
* **CRITICAL BUG — SVA is completely bypassed:** Because the inner `RunAttackDamageWrapper` sees `attackDepth > 0`, it triggers `NoteFormulaReentry("CalculateAttackDamage")` and calls `InvokeVanillaAttackDamage(...)` directly—**skipping SVA's `CalculateAttackDamage` override at the base of the chain and falling back to Vanilla DFU damage calculation**.
* **Formula Panel Attribution:** When BSG loads first with no prior `CalculateAttackDamage` override, BSG registers `materialBypassShim` under an unnamed `new Mod()` (`Title == null`), which displays as `Unknown` in the formula panel.

## 2. Awakened Damage Bonus Bypassing Armor DR & Multipliers

### Current Behavior
* In `BattleScarredGearMain.RunAttackDamageWrapper`, BSG executes `previous(...)` first and adds `+GetAwakenedDamageBonus(...)` at the very end (`return num + GetAwakenedDamageBonus(...)`).
* Because it is added after the entire `CalculateAttackDamage` pipeline finishes:
  * It is **not** reduced by defender custom armor DR (`FlatDR`, `ArmorVsTarget`, `ArmorVsWepType`, `ArmorVsMat`).
  * It is **not** reduced by SVA armor absorption or PCAO damage reduction.
  * It is **not** scaled by Backstab (`×3`) or SVA material/swing multipliers.
  * Conversely, during the brief window before BSG's 2-second timer re-wraps on top of CSF, BSG sits inside CSF (`attackDepth == 0`), where `AdjustWeaponAttackDamage` applies the bonus *before* Backstab and armor DR—causing inconsistent damage math before vs. after `t = 2.0s`.

### Target Compatibility Behavior
* Fold BSG's awakened damage bonus into pre-multiplier / pre-DR weapon damage inside CSF's attack pipelines (`MaterialAttackPipeline`, `SvaAttackPipeline`, `PcaoAttackPipeline`) so it respects Backstab multipliers, armor DR, SVA absorption, and PCAO mitigation—while preventing BSG's outer wrapper from double-adding it afterward.

## 3. Awakened Hit Bonus & Unmitigated Fallback Hits Under SVA / PCAO

### Current Behavior
* **Under Vanilla & PCAO:** `FormulaHelper.AdjustWeaponHitChanceMod` is called during `CalculateSuccessfulHit`, so BSG adds `+HitBonusTotal%` directly into the primary hit roll.
* **Under SVA:** SVA inlines `CalculateSuccessfulHit` and never calls `FormulaHelper.AdjustWeaponHitChanceMod`.
  * In `RunAttackDamageWrapper`, BSG detects `hitSeamUsedInAttack == false` and runs `TryConvertMissWithAwakenedAccuracy(...)` whenever SVA rolls a miss.
  * BSG rolls a **second independent hit check** (`rng.Next(100) < awakenedHitBonus`) and calls `FormulaHelper.CalculateWeaponAttackDamage(attacker, target, 0, weaponAnimTime, weapon)` directly.
  * **CRITICAL BUG — Bypasses All Armor Mitigation:** Calling `FormulaHelper.CalculateWeaponAttackDamage` directly bypasses SVA armor absorption, PCAO damage reduction, and CSF custom armor DR on every BSG fallback hit.

### Target Compatibility Behavior
* Fold BSG's `HitBonusTotal` directly into the single primary hit roll (and surface `+X% [BSG]` on the Outgoing Combat HUD) when SVA is active, and prevent BSG's unmitigated fallback hit path from bypassing SVA/PCAO/CSF armor DR.

## 4. Material Tier Bypass (`MinMetalToHit`) Distortion Across SVA, PCAO & CSF

### Current Behavior
* When a weapon reaches `awakeningTier >= magicalAwakeningTier` (default Tier 3) and `enemy.MinMetalToHit > weapon.NativeMaterialValue`, BSG temporarily mutates `enemy.MinMetalToHit = (WeaponMaterialTypes)weapon.NativeMaterialValue` before invoking `previous(...)`.

### Side Effects on SVA & CSF
1. **SVA Material Mitigation Math:** SVA compares the weapon's metal tier against `enemy.MinMetalToHit` to compute material mitigation/bonus. Lowering `enemy.MinMetalToHit` to `Iron` before entering SVA distorts SVA's material damage calculation.
2. **CSF Custom Material Tier Bypass & HUD:** If a weapon has a CSF custom material whose `EffectiveMaterialTier` already satisfies `enemy.MinMetalToHit` (or `IgnoreMaterialRequirement == true`), BSG's pre-overwriting of `enemy.MinMetalToHit` hides the enemy's true tier requirement and suppresses CSF's `TierBypass` HUD badge.

### Target Compatibility Behavior
* Preserve the enemy's true `MinMetalToHit` for SVA material math and CSF `TierBypass` detection while still honoring BSG's awakening tier bypass whenever the weapon's CSF custom material tier does not already bypass it.

## 5. First-Person Weapon Tint Thrashing (`LateUpdate()`) & Compatible Systems

### First-Person Weapon Tint Conflict (`SyncFirstPersonWeaponTint`)
* **Current Behavior:** `BattleScarredGearMain.LateUpdate()` runs `SyncFirstPersonWeaponTint()` every frame and assigns `screenWeapon.MetalType` whenever a weapon has an awakened title (`appliedDyeColor >= 0`).
* **Performance & Visual Impact:** On standalone weapons, BSG's check is lightweight (`TryGetValue` + equality check). However, when a weapon has **both** a CSF custom material visual tint/texture **and** a BSG title, CSF sets its custom material appearance and BSG overwrites `screenWeapon.MetalType` on the same frame—causing **every-frame `FPSWeapon.UpdateWeapon()` mesh/atlas rebuilds and visible color flickering**.
* **Target Compatibility Behavior:** Give CSF's custom material visual tint/texture priority on weapons that have a registered CSF custom material, and prevent BSG's `LateUpdate()` from fighting `screenWeapon.MetalType` every frame.

### Compatible Systems (No Changes Required)
* **`ITextProvider` Chain (`BattleScarredTextProvider` + `CustomMaterialTextProviderWrapper`):** Both wrap `DaggerfallUnity.Instance.TextProvider` via composition and preserve `%bsg` info macros alongside custom material names/descriptions in any load order.
* **Item Naming (`ApplyNameAndTint`):** BSG's `IsNameOurs` and `IsDyeOurs` guards respect existing custom material display names (`"Dreadplate Longsword 'Crypt-Breaker'"`) and will not overwrite custom materials applied afterward.
## 6. Enemy Category Classification (`EnemyCategory` vs. CSF Target Groups)

### Current Behavior
Battle-Scarred Gear classifies enemies into 5 combat mastery categories (`Undead`, `Ghost`, `Daedra`, `Animal`, `Humanoid`) via `BattleScarredGearMain.ClassifyEnemy(...)` with three notable distinctions from vanilla `DFCareer.EnemyGroups`:
1. **Spectral Undead Split (`Ghost` vs. `Undead`):** Enemies with `MobileAffinity.Undead` (or `DFCareer.EnemyGroups.Undead`) and `MobileBehaviour.Spectral` (Ghosts, Wraiths) are classified as `EnemyCategory.Ghost` rather than `Undead`.
2. **Golems Grouped with Daedra:** Enemies with `MobileAffinity.Golem` (Iron, Stone, Flesh Golems) are classified as `EnemyCategory.Daedra`.
3. **Fallback Rules:** `MobileAffinity.Water` maps to `EnemyCategory.Animal`, and `MobileBehaviour.General` defaults to `EnemyCategory.Humanoid`.

### Compatibility Considerations for CSF
* **HUD & Pipeline Attribution:** When CSF queries BSG's awakened hit/damage bonuses for the Outgoing Combat HUD and attack pipelines, CSF must check `ClassifyEnemy(target) == (EnemyCategory)provenance.masteredCategory` (rather than `DFCareer.EnemyGroups`) so Ghosts, Wraiths, and Golems match BSG's exact mastery category.
* **Custom Enemy / Modded Mobs:** Verify how `ClassifyEnemy` behaves with third-party enemy mods (e.g., Enemy Expansion / Dynamic Enemies) where `MobileAffinity` or `EnemyGroups` may be `None` and fall back to `MobileBehaviour.General` (`Humanoid`).
