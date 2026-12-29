# Spell Defense Resolution Order & Custom Material Ward Integration Plan

**Target Suites:** `Suite 13` (Section `13K` — `Suite13_SpellDefenseOrderTests.cs`) & `Suite 14` (`14A.6` — `Suite14_LivePhysicsCoroutineTests.cs`)  
**Status:** Exhaustive 5-Element & All-Layer-Combination Design Complete (Ready for Implementation)

---

## 1. Objective & Scope

Validate Daggerfall Unity's 4-stage spell defense evaluation order across **all 5 elemental types (`Fire`, `Cold`, `Shock`, `Poison`, `Magic`)**, **all active/skipped/failed layer combinations (`2^4 = 16` state permutations)**, and **positive and negative custom material saving throws (`+100` / `-200`) and elemental damage reductions (`+15` / `-15`)** across `Player -> Enemy`, `Enemy -> Enemy`, and `Enemy -> Player` combat directions.

This verification confirms:
1. Vanilla active/enchanted defense layers (`SpellAbsorption`, `SpellReflection`, `SpellResistance`) execute functionally across all 5 elements (`Fire`, `Cold`, `Shock`, `Poison`, `Magic`).
2. Every skip condition and layer combination (`1` alone, `2` alone, `3` alone, `4` alone, `1+2`, `1+3`, `1+4`, `2+3`, `2+4`, `3+4`, `1+2+3`, `1+2+4`, `1+3+4`, `2+3+4`, `1+2+3+4`, and `none`) resolves in strict priority order (`Layer 1 -> Layer 2 -> Layer 3 -> Layer 4`).
3. `CustomSkillFramework`'s `FormulaHelper.SavingThrow` and `FormulaHelper.SavingThrowSpellEffect` hooks never interfere with Layers 1–3 on any of the 5 elements and engage cleanly (both positive mitigation/immunity and negative vulnerability amplification) whenever Layers 1–3 are absent, skipped, or fail their roll.
4. Reflected spells (`Layer 2`) evaluate Layer 3 and Layer 4 against the **original caster's** equipped custom material wards/vulnerabilities (positive `+15` DR, negative `-15` DR, positive `+100` Save, and negative `-200` Save) across all 5 elements rather than the defender's.

---

## 2. Verified Daggerfall Unity Source Invariants

Every rule below is confirmed directly from Daggerfall Unity's source code (`FormulaHelper.cs`, `EntityEffectManager.cs`, and `DaggerfallMissile.cs`):

### 2.1 Binary vs. Scaled Evaluation Model
* **Layers 1, 2, and 3 (`SpellAbsorption`, `SpellReflection`, `SpellResistance`) are strictly binary (all-or-nothing) gates.** None of them ever partially reduce spell damage, magnitude, or duration:
  * If a layer succeeds, **100%** of the incoming effect/bundle is intercepted (`0` damage/effect applied to the defender, and subsequent layers are skipped).
  * If a layer skips or fails its roll, **0%** is intercepted—the full, unreduced effect/bundle proceeds to the next layer.
* **Layer 4 (`SavingThrow` & CSF Custom Material Wards) is the only stage where partial scaling occurs** (via DFU's `0%` / `50%` / `100%` saving-throw brackets and CSF's flat `ElementalDamageReduction` on HP-damaging effects).

### 2.2 Detailed Layer-by-Layer DFU Mechanics

| Order | Defense Layer | DFU Source Entry Point | Activation, Ordering & Bypass Rules | Outcome on Success |
| :--- | :--- | :--- | :--- | :--- |
| **1** | **Spell Absorption** | `EntityEffectManager.AssignBundle` -> `TryAbsorption(...)` | • **Bundle Gate:** Only evaluated when `sourceBundle.Settings.BundleType == BundleTypes.Spell` (non-`Spell` bundles like `Potion` / `HeldMagicItem` skip Layers 1–3).<br>• **Evaluated per effect** inside `AssignBundle`'s `for` loop across all 5 `ElementTypes` (`Fire`, `Cold`, `Shock`, `Poison`, `Magic`).<br>• **School Gate:** Only absorbs `DFCareer.MagicSkills.Destruction` (`if (effect.Properties.MagicSkill != DFCareer.MagicSkills.Destruction) return false;`). Non-Destruction effects (`Silence`, `Paralyze`, `Heal-*`) skip Layer 1.<br>• **Dynamic Cost:** Computes `GetEffectCastingCost(effect, targetType, entityBehaviour.Entity)` using the *target's* skill/stats (min `5` SP; ignores `EffectBundleSettings.castingCost`).<br>• **Magicka Headroom:** Requires `(MaxMagicka - CurrentMagicka) >= effectCastingCost`. Partial headroom (`0 < available < cost`) or full Magicka (`available == 0`) skips Layer 1.<br>• **Two Absorption Paths:** Effect-based (`FindIncumbentEffect<SpellAbsorption>()` rolling `Dice100.SuccessRoll`) and Career-based (`entity.Career.SpellAbsorption == Always/InDarkness/InLight`, deterministic). | Tallies `totalAbsorbed += absorbSpellPoints`, skips Layers 2–4 for that effect (`continue`), and refunds `totalAbsorbed` SP to defender after the loop. |
| **2** | **Spell Reflection** | `EntityEffectManager.AssignBundle` -> `TryReflection(sourceBundle)` | • **Bundle Gate:** Only evaluated when `sourceBundle.Settings.BundleType == BundleTypes.Spell`.<br>• Evaluated second inside `AssignBundle` if Layer 1 did not absorb the current effect.<br>• **Single-Bounce & Self Guards:** Skips if `sourceBundle.ReflectedCount > 0` or `sourceBundle.CasterEntityBehaviour == EntityBehaviour` (prevents infinite reflection loops).<br>• Skips if `AssignBundleFlags.BypassSavingThrows` is set.<br>• **Roll:** `reflectEffect.RollChance()` (`ChanceBase`). | Increments `ReflectedCount`, calls `casterEffectManager.AssignBundle(sourceBundle)` on original `Caster` (where Caster's Layers 3 & 4 run), and skips Layers 3–4 on defender (`continue`). |
| **3** | **Spell Resistance** | `EntityEffectManager.AssignBundle` -> `TryResistance(sourceBundle)` | • **Bundle Gate:** Only evaluated when `sourceBundle.Settings.BundleType == BundleTypes.Spell`.<br>• Evaluated third inside `AssignBundle` if Layers 1 and 2 did not intercept.<br>• Skips `TargetTypes.CasterOnly` bundles (`if (sourceBundle.Settings.TargetType == TargetTypes.CasterOnly) return false;`).<br>• Skips if `AssignBundleFlags.BypassSavingThrows` is set.<br>• **Roll:** `resistEffect.RollChance()` (`ChanceBase`). | Negates 100% of the incoming effect (`continue`) and **short-circuits Layer 4**. |
| **4** | **Elemental Wards, Willpower & Custom Armor** | `FormulaHelper.SavingThrow(...)` & `OnSavingThrowSpellEffect(...)` | • Evaluated last when Layers 1–3 do not intercept.<br>• Skipped if `AssignBundleFlags.BypassSavingThrows` or `TargetTypes.CasterOnly` is set.<br>• DFU clamps `SavingThrow` roll chance to **`5%`–`95%`**. | Applies element/willpower/luck/career tolerances + CSF `SavingThrowModifiers` (`5%`–`95%` clamp) and CSF `ElementalDamageReduction` on HP effects. |

### 2.3 Hybrid Multi-Effect Bundle Nuance (`EntityEffectManager.cs`)
In `EntityEffectManager.AssignBundle`, `TryAbsorption` runs per effect inside the loop, while `TryReflection(sourceBundle)` reflects the **entire `sourceBundle`**:
* If a single bundle contains `[Effect 0: Damage-Health (Destruction), Effect 1: Silence (Mysticism)]` and the defender has **both** `SpellAbsorption` (with Magicka headroom) **and** `SpellReflection`:
  1. `Effect 0` (`Damage-Health`) is absorbed by the defender (`totalAbsorbed` increases, defender takes `0` HP damage).
  2. `Effect 1` (`Silence`) skips `TryAbsorption` (`MagicSkill != Destruction`) and triggers `TryReflection(sourceBundle)`, which redirects the **entire `sourceBundle`** onto the original `Caster` while skipping `Silence` on the defender!

### 2.4 Live 3D `DaggerfallMissile` Reflection Nuance (`DaggerfallMissile.cs`)
* `DaggerfallMissile.Start()` overwrites `Caster` with `payload.CasterEntityBehaviour` and ignores collisions with `Caster`.
* `DaggerfallMissile` does **not** bounce its 3D mesh backward; upon colliding with `EnemyB`, `AssignPayloadToTargets()` calls `effectManager.AssignBundle(payload, AssignBundleFlags.ShowNonPlayerFailures)` on `EnemyB`, which immediately invokes `TryReflection(payload)` and assigns `payload` directly onto `EnemyA` (`Caster`) in the same impact frame.

### 2.5 Test Harness Helper Constraints (`LiveCombatTestFixtures.cs`)
* `CastLiveSpellByTargetType` sets `ChanceBase = 100` automatically on created `EffectSettings`.
* **Crucial Flag Nuance:** When `element == ElementTypes.Magic`, `CastLiveSpellByTargetType` passes `AssignBundleFlags.BypassSavingThrows`, which skips Layer 2 (`TryReflection`), Layer 3 (`TryResistance`), and Layer 4 (`SavingThrow`). Therefore, `13K` uses a dedicated local helper `CastSpellForDefenseOrder(...)` that **always** passes `AssignBundleFlags.BypassChance` (never `BypassSavingThrows`) across all 5 elements (`Fire`, `Cold`, `Shock`, `Poison`, `Magic`) so `ElementTypes.Magic` exercises Layers 1, 2, 3, and 4 identically to the other 4 elements!

---

## 3. Custom Material Fixtures (`Suite13_MaterialCatalog.cs`)

To test positive and negative `SavingThrowModifiers` and `ElementalDamageReduction` across all 5 elements (`Fire`, `Cold`, `Shock`, `Poison`, `Magic`), `RegisterSpellDefenseOrderMaterials()` registers:

| Constant | Material ID | Properties | Role in `13K` Matrix |
| :--- | :--- | :--- | :--- |
| `MAT_SDO_ALL_ELEM_VULN` | `"csf_s13_sdo_all_elem_vuln"` | `ArmorRating = 4`, `DefenseStackMode = HighestOnly`, `SavingThrowModifiers = { "Fire": -200, "Cold": -200, "Shock": -200, "Poison": -200, "Magic": -200 }`, `ElementalDamageReduction = { "Fire": -15, "Cold": -15, "Shock": -15, "Poison": -15, "Magic": -15 }` | **Negative Saves (`-200`) + Negative DR (`-15`) across all 5 elements:** Proves Layer 4 vulnerabilities never trigger when Layers 1–3 intercept any of the 5 elements, and amplify damage (`40 -> 45..60`) on all 5 elements when Layers 1–3 skip or fail. |
| `MAT_SDO_ALL_ELEM_DR_WARD` | `"csf_s13_sdo_all_elem_dr_ward"` | `ArmorRating = 4`, `DefenseStackMode = HighestOnly`, `SavingThrowModifiers = { "Fire": -200, "Cold": -200, "Shock": -200, "Poison": -200, "Magic": -200 }`, `ElementalDamageReduction = { "Fire": 15, "Cold": 15, "Shock": 15, "Poison": 15, "Magic": 15 }` | **Negative Saves (`-200`) + Positive DR (`+15`) across all 5 elements:** Isolates flat `+15` `ElementalDamageReduction` mitigation (`40 -> 15..30`) across all 5 elements (both on Reflected Caster and on Defender fall-through). |
| `MAT_SDO_ALL_ELEM_SAVE_IMM` | `"csf_s13_sdo_all_elem_save_imm"` | `ArmorRating = 4`, `DefenseStackMode = HighestOnly`, `SavingThrowModifiers = { "Fire": 100, "Cold": 100, "Shock": 100, "Poison": 100, "Magic": 100 }` | **Positive Saves (`+100`) across all 5 elements:** Verifies Layer 4 `SavingThrowModifiers` under DFU's `95%` ceiling clamp (`>= 30/40` full blocks per element) both on Reflected Caster and Defender fall-through. |
| `MAT_SDO_MIXED_POS_NEG` | `"csf_s13_sdo_mixed_pos_neg"` | `ArmorRating = 4`, `DefenseStackMode = HighestOnly`, `SavingThrowModifiers = { "Fire": 100, "Cold": -200, "Shock": -200, "Poison": 100, "Magic": -200 }`, `ElementalDamageReduction = { "Cold": 15, "Shock": -15, "Magic": -15 }` | **Mixed Positive & Negative Saves/DR on one armor piece:** Fire & Poison `+100` Save (`95%` clamped save), Cold `+15` DR (`15..30` dmg), Shock & Magic `-15` DR + `-200` Save (`45..60` dmg) — tested both when Layers 1–3 intercept and when Layers 1–3 fall through. |
| `MAT_SDO_PER_PIECE_WARD` | `"csf_s13_sdo_per_piece_ward"` | `ArmorRating = 4`, `DefenseStackMode = PerPiece`, `SavingThrowModifiers = { "Shock": -200, "Magic": -200 }`, `ElementalDamageReduction = { "Shock": 10 }` | **Multi-Piece Positive Stacking (`PerPiece`):** Equipping 2 pieces (`Cuirass + Greaves`) stacks `+20` Shock DR (`40 -> 10..20` dmg) when Layers 1–3 skip or fail. |
| `MAT_SDO_PER_PIECE_VULN` | `"csf_s13_sdo_per_piece_vuln"` | `ArmorRating = 4`, `DefenseStackMode = PerPiece`, `SavingThrowModifiers = { "Shock": -200, "Magic": -200 }`, `ElementalDamageReduction = { "Shock": -10 }` | **Multi-Piece Negative Stacking (`PerPiece`):** Equipping 2 pieces (`Cuirass + Greaves`) stacks `-20` Shock DR (`40 -> 50..65` dmg) when Layers 1–3 skip or fail, while dealing `0` dmg when Layers 1–3 intercept. |
---
## 4. Exhaustive Layer Combination & Skip-State Matrix (`2^4 = 16` Permutations)

To guarantee no interaction, skip condition, or hook interference is missed, `Suite 13` (`13K`) systematically exercises every combination of Layers `1` (`SpellAbsorption`), `2` (`SpellReflection`), `3` (`SpellResistance`), and `4` (`Custom Material Wards / Vulnerabilities`):

| # | L1: Absorb | L2: Reflect | L3: Resist | L4: Custom Armor | Skip / Gate Condition Tested | Winning Layer & Expected Outcome |
| :-: | :-: | :-: | :-: | :-: | :--- | :--- |
| **1** | **ON (MP room)** | OFF | OFF | `-15` DR / `-200` Save | Destruction spell (`Fire`, `Cold`, `Shock`, `Poison`, `Magic`) | **L1 wins:** Defender absorbs SP (`0` dmg); L4 vuln bypassed. |
| **2** | **ON (Partial MP)** | OFF | OFF | `-15` DR / `-200` Save | `0 < FreeSP < Cost` (`496/500` MP) | **L1 skips:** No partial SP top-off; falls through to **L4** (`45..60` dmg). |
| **3** | **ON (Full MP)** | OFF | OFF | `-15` DR / `-200` Save | `FreeSP == 0` (`500/500` MP) | **L1 skips:** Falls through to **L4** (`45..60` dmg). |
| **4** | **ON (Non-Destr.)** | OFF | OFF | `-15` DR / `-200` Save | `Silence` (`MagicSkill != Destruction`) with `100/500` MP | **L1 skips:** `IsSilenced == true` on Defender; SP unchanged. |
| **5** | OFF | **ON (100%)** | OFF | `-15` DR / `-200` Save | Single-target across all 5 elements | **L2 wins:** Defender `0` dmg; Caster takes reflected hit (`L4` evaluated on Caster). |
| **6** | OFF | OFF | **ON (100%)** | `-15` DR / `-200` Save | Hostile all 5 elements vs. `CasterOnly` heal | **L3 wins** on hostile (`0` dmg); **L3 skips** on `CasterOnly` (`+40` heal). |
| **7** | OFF | OFF | OFF | **ON (`+15` / `+100` / `-15` / `-200`)** | All active buffs absent across all 5 elements | **L4 wins:** `+15` DR -> `15..30`; `+100` Save -> `>=30/40` blocks; `-15`/`-200` -> `45..60`. |
| **8** | **ON (MP room)** | **ON (100%)** | OFF | `-15` DR / `-200` Save | Both L1 + L2 active with `100/500` MP | **L1 pre-empts L2:** Defender absorbs SP; **Caster takes `0` dmg** (not reflected). |
| **9** | **ON (Full MP)** | **ON (100%)** | OFF | `-15` DR / `-200` Save | Both L1 + L2 active with `500/500` MP | **L1 skips -> L2 wins:** **Caster takes reflected dmg**; Defender `0` dmg. |
| **10** | **ON (Full MP)** | OFF | **ON (100%)** | `-15` DR / `-200` Save | L1 skipped (full MP) + L3 active | **L1 skips -> L3 wins:** Defender `0` dmg; L4 vuln bypassed. |
| **11** | **ON (MP room)** | **ON (100%)** | **ON (100%)** | `-15` DR / `-200` Save | Hybrid bundle `[Damage-Health + Silence]` | **L1 absorbs `Damage-Health`**, then `Silence` skips L1 -> **L2 reflects bundle onto Caster**. |
| **12** | OFF | **ON (50%)** | OFF | **`+15` DR & `-15` DR** | L2 fails 50% roll -> falls through to L4 | Reflected casts hit Caster; unreflected casts hit Defender's L4 (`15..30` vs `45..60`). |
| **13** | OFF | **ON (50%)** | **ON (100%)** | `-15` DR / `-200` Save | L2 fails 50% roll -> caught by L3 | Reflected casts hit Caster; unreflected casts blocked by **L3** (`0` Defender dmg). |
| **14** | OFF | OFF | **ON (50%)** | **`+15` DR & `-15` DR** | L3 fails 50% roll -> falls through to L4 | Resisted casts deal `0` dmg; unresisted casts scale via L4 (`15..30` vs `45..60`). |
| **15** | **ON (Full MP)** | **ON (50%)** | **ON (50%)** | **`MAT_SDO_MIXED_POS_NEG`** | Full 4-layer cascade with skip + two 50% gates | L1 skips (full MP) -> L2 bounces ~50% -> L3 blocks ~50% of remainder -> L4 resolves remaining casts per element (`+100` save / `+15` DR / `-15` DR). |
| **16** | **ON (MP room)** | **ON (100%)** | **ON (100%)** | **`MAT_SDO_MIXED_POS_NEG`** | All 4 layers active with MP room (`E -> P` & `P -> E`) | **L1 wins** across all 5 elements (`0` Defender dmg, `0` Caster dmg, Defender SP rises). |

---

## 5. Suite 13 — Section `13K` Test Cases (`13K.1`–`13K.4`)

### 5.1 `13K.1` — Layer 1 (`SpellAbsorption`) Across All 5 Elements & Headroom Boundaries
* **Setup:** Defender wears `MAT_SDO_ALL_ELEM_VULN` (`-15` DR and `-200` Save on all 5 elements) + `SpellAbsorption` (`ChanceBase = 100`), `MaxMagicka = 500`.
* **Assertions:**
  1. **All 5 Elements (`Fire`, `Cold`, `Shock`, `Poison`, `Magic`) with `CurrentMagicka = 100`:** Each `ByTouch` `Damage-Health(40)` is absorbed (`0` Defender HP loss, `CurrentMagicka` increases by `GetEffectCastingCost`).
  2. **Partial Headroom (`CurrentMagicka = 496`, `4` SP free < `5` SP min cost):** `ByTouch` `Shock` `Damage-Health(40)` refuses partial absorption (`CurrentMagicka == 496`) and falls through to Layer 4 (`45..60` HP loss).
  3. **Full Magicka (`CurrentMagicka = 500`) Across All 5 Elements:** Every element skips Layer 1 and amplifies via Layer 4 (`45..60` HP loss).
  4. **Non-Destruction (`Silence`) with `CurrentMagicka = 100`:** Skips Layer 1 (`CurrentMagicka == 100`, `IsSilenced == true`).
  5. **Career-Based Absorption (`Career.SpellAbsorption = Always`, No Buff Incumbent):** With `CurrentMagicka = 100`, `ByTouch` `Shock` `Damage-Health(40)` is absorbed deterministically (`0` HP loss, `CurrentMagicka > 100`); with `CurrentMagicka = 500`, skips to Layer 4 (`45..60` HP loss). Restores original `Career.SpellAbsorption` in `finally`.

### 5.2 `13K.2` — Layer 2 (`SpellReflection`) Across All 5 Elements & Caster Positive/Negative Wards
* **Setup:** Defender wears `MAT_SDO_ALL_ELEM_VULN` (`-15` DR, `-200` Save) + `SpellReflection` (`ChanceBase = 100`).
* **Assertions:**
  1. **All 5 Elements vs. Caster Wielding Positive DR (`MAT_SDO_ALL_ELEM_DR_WARD`, `+15` DR):** Defender takes `0` dmg on all 5 elements; Caster takes `15..30` reflected dmg on every element.
  2. **All 5 Elements vs. Caster Wielding Negative DR/Save (`MAT_SDO_ALL_ELEM_VULN`, `-15` DR, `-200` Save):** Defender takes `0` dmg; Caster takes `45..60` amplified reflected dmg on every element.
  3. **All 5 Elements vs. Caster Wielding Positive `+100` Saves (`MAT_SDO_ALL_ELEM_SAVE_IMM`):** Over `40` casts per element (`5 x 40`), Defender takes `0` dmg and Caster saves `>= 30/40` times per element (DFU `95%` clamp).
  4. **Single-Bounce Guard:** Both Attacker and Defender have `SpellReflection` (`100%`) -> `ReflectedCount == 1` stops double-bounce (`0` Defender dmg, single reflected hit on Attacker).

### 5.3 `13K.3` — Layer 3 (`SpellResistance`) Across All 5 Elements & `CasterOnly` Bypass
* **Setup:** Defender wears `MAT_SDO_ALL_ELEM_VULN` (`-15` DR, `-200` Save) + `SpellResistance` (`ChanceBase = 100`).
* **Assertions:**
  1. **All 5 Elements (`Fire`, `Cold`, `Shock`, `Poison`, `Magic`) + `Silence`:** Every hostile spell deals `0` dmg / `IsSilenced == false` (Layer 3 negates before Layer 4 `-200` Save & `-15` DR).
  2. **`TargetTypes.CasterOnly` `Heal-Health(40)`:** Bypasses Layer 3 (`CurrentHealth` rises `400 -> 440`).

### 5.4 `13K.4` — Stacked Layer Combinations & Skip Cascades (`Permutations #8–#11`)
* **Assertions:**
  1. **L1 + L2 + L4 (`100/500` MP) across all 5 elements:** L1 absorbs (`Defender HP unchanged`, `Caster HP unchanged`, `Defender MP rises`).
  2. **L1 + L2 + L4 (`500/500` MP) across all 5 elements:** L1 skips -> L2 reflects onto Caster (`Defender HP unchanged`, `Caster takes 30..40` dmg).
  3. **L1 + L3 + L4 (`500/500` MP) across all 5 elements:** L1 skips -> L3 blocks (`Defender HP unchanged`, L4 vuln bypassed).
  4. **All Layers Cleared -> L4 Mixed Armor (`MAT_SDO_MIXED_POS_NEG`):** Fire & Poison save `>= 30/40`; Cold mitigates to `15..30`; Shock & Magic amplify to `45..60`.
  5. **Multi-Piece `PerPiece` Stacking Under Fall-Through:** Equipping 2 pieces (`Cuirass + Greaves`) of `MAT_SDO_PER_PIECE_WARD` (`+10` Shock DR each) stacks `+20` Shock DR (`10..20` dmg) when Layers 1–3 clear, while 2 pieces of `MAT_SDO_PER_PIECE_VULN` (`-10` Shock DR each) stack `-20` Shock DR (`50..65` dmg).
  6. **Non-HP Saving-Throw Effects (`Drain-Strength` [Destruction] & `Paralyze` [Thaumaturgy]):**
     * `Drain-Strength` is absorbed by Layer 1 when MP headroom exists, negated by Layer 3 when Layer 1 skips, and scales via Layer 4 `OnSavingThrowSpellEffect` when Layers 1–3 clear.
     * `Paralyze` skips Layer 1 (`MagicSkill != Destruction`), reflects at Layer 2, is negated by Layer 3, and saves via Layer 4 `FormulaHelper.SavingThrow` (`>= 30/40` saves with `+100` Paralysis/All save) when Layers 1–3 clear.
  7. **Non-`Spell` Bundle Bypass (`BundleTypes.Potion` / `BundleTypes.HeldMagicItem`):**
     * Assigning a `BundleTypes.Potion` bundle onto a Defender with active `SpellAbsorption`, `SpellReflection`, and `SpellResistance` (`100%`) skips Layers 1–3 (`sourceBundle.Settings.BundleType != BundleTypes.Spell`) and applies directly to Layer 4.
  8. **Broken Armor (`currentCondition == 0`) Ignored on Layer 4 Fall-Through:**
     * When Layers 1–3 skip or fail and fall through to Layer 4 on a Defender wearing broken `MAT_SDO_ALL_ELEM_DR_WARD` (`currentCondition = 0`), Layer 4 ignores the broken piece and deals baseline unmitigated damage (`30..40` HP loss instead of `15..30`).

---
### 5.5 `13K.5` — Hybrid Multi-Effect Bundle (`Damage-Health` + `Silence`) Under Layers 1 & 2 (`Permutation #11`)
* **Setup:**
  * Construct a 2-effect bundle `[Effect 0: Damage-Health(40) (Destruction), Effect 1: Silence(20, 2 rounds) (Mysticism)]` with `ElementTypes.Shock`.
  * **Defender:** Granted `SpellAbsorption` (`ChanceBase = 100`) + `SpellReflection` (`ChanceBase = 100`), `CurrentMagicka = 100 / 500`, `IsSilenced = false`.
  * **Attacker:** `CurrentHealth = 1000`, `IsSilenced = false`.
* **Execution & Assertions:**
  * Assign the 2-effect bundle onto Defender (`AssignBundleFlags.BypassChance`).
  * **Assert:**
    * Defender absorbed Effect 0 (`defender.CurrentMagicka > 100`), took `0` HP damage (`defender.CurrentHealth == 1000`), and was not silenced (`defender.IsSilenced == false`).
    * Effect 1 (`Silence`) skipped `TryAbsorption` (`MagicSkill != Destruction`) and triggered `TryReflection(sourceBundle)`, redirecting the full bundle onto Attacker (`attacker.CurrentHealth < 1000` and `attacker.IsSilenced == true`).

---

### 5.6 `13K.6` — Partial `50%` Roll Fall-Throughs (`Permutations #12–#14`)
* **Sub-Cases & Assertions (`40` casts per sub-case):**
  1. **Pass A (`L2: SpellReflection 50%` -> `L4: MAT_SDO_ALL_ELEM_DR_WARD` `+15` DR):**
     * Over `40` casts of `SingleTargetAtRange` `Shock` `Damage-Health(40)`:
       * Reflected casts (`attackerLoss > 0 && defenderLoss == 0`) occur `8..32 / 40` times.
       * Every unreflected cast falls through cleanly to Defender's `+15` Shock DR (`defenderLoss` in `15..30`).
  2. **Pass B (`L2: SpellReflection 50%` -> `L4: MAT_SDO_ALL_ELEM_VULN` `-15` DR & `-200` Save):**
     * Over `40` casts of `SingleTargetAtRange` `Shock` `Damage-Health(40)`:
       * Reflected casts occur `8..32 / 40` times (`defenderLoss == 0`).
       * Every unreflected cast falls through cleanly to Defender's `-15` Shock DR (`defenderLoss` in `45..60`).
  3. **Pass C (`L2: SpellReflection 50%` -> `L3: SpellResistance 100%` -> `L4: MAT_SDO_ALL_ELEM_VULN`):**
     * Over `40` casts of `SingleTargetAtRange` `Shock` `Damage-Health(40)`:
       * Reflected casts (`attackerLoss > 0`) occur `8..32 / 40` times.
       * **Defender HP loss `== 0` across all `40` casts** (every cast that fails Layer 2's 50% roll is caught by Layer 3 `SpellResistance` before reaching Layer 4's `-15` DR).
  4. **Pass D (`L3: SpellResistance 50%` -> `L4: MAT_SDO_ALL_ELEM_VULN` `-15` DR):**
     * Over `40` casts of `ByTouch` `Shock` `Damage-Health(40)`:
       * Resisted casts (`defenderLoss == 0`) occur `8..32 / 40` times.
       * Every unresisted cast falls through cleanly to Defender's `-15` Shock DR (`defenderLoss` in `45..60`).

---

### 5.7 `13K.7` — Full 4-Layer Cascade (`L1 Full MP` -> `L2 50%` -> `L3 50%` -> `L4 Mixed Pos/Neg Armor`) (`Permutation #15`)
* **Setup:**
  * Defender wears `MAT_SDO_MIXED_POS_NEG` (`Fire`/`Poison` `+100` Save, `Cold` `+15` DR, `Shock`/`Magic` `-15` DR & `-200` Save).
  * Defender has `SpellAbsorption` (`100%`, `CurrentMagicka = 500/500` full pool) + `SpellReflection` (`50%`) + `SpellResistance` (`50%`).
* **Execution & Assertions (`60` casts of `SingleTargetAtRange` `Shock` `Damage-Health(40)`):**
  * Layer 1 skips (`CurrentMagicka` stays `500`), Layer 2 reflects ~50% onto Attacker (`attackerLoss > 0, defenderLoss == 0`), Layer 3 blocks ~50% of the remainder (`attackerLoss == 0, defenderLoss == 0`), and every cast that clears all 3 active gates takes `45..60` amplified Shock damage from Layer 4 (`MAT_SDO_MIXED_POS_NEG`).

---

### 5.8 `13K.8` — AoE Target Types & Combat Direction Symmetry (`E -> P` & `P -> E`) (`Permutation #16`)
* **Sub-Cases & Assertions:**
  1. **Combat Direction Symmetry (`E -> P` — Player as Defender across all 5 elements):**
     * Equip `PlayerEntity` with `MAT_SDO_ALL_ELEM_VULN` (`-15` DR, `-200` Save across all 5 elements) + `CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player)`.
     * **Step 1 (All 4 Layers Active + `100/500` MP):** Enemy casts `Damage-Health(40)` in each of the 5 elements (`Fire`, `Cold`, `Shock`, `Poison`, `Magic`) -> Layer 1 wins on all 5 (`Player HP unchanged`, `Enemy HP unchanged`, `Player Magicka rises`).
     * **Step 2 (`500/500` MP + `SpellReflection 100%`):** Enemy casts `SingleTargetAtRange` `Damage-Health(40)` in all 5 elements -> Layer 1 skips, Layer 2 reflects all 5 onto Enemy (`Player HP unchanged`, `Enemy loses 30..40` HP per element).
     * **Step 3 (All Buffs Cleared -> Layer 4 Negative Armor on Player):** Enemy casts `ByTouch` `Damage-Health(40)` in all 5 elements -> Player takes `45..60` amplified damage per element.
  2. **AoE Target Types (`AreaAtRange` & `AreaAroundCaster`):**
     * Cast `AreaAtRange` `ElementTypes.Shock` `Damage-Health(40)` hitting Defender A (`SpellAbsorption`, `100/500` MP) and Defender B (`MAT_SDO_ALL_ELEM_VULN`, no buffs) simultaneously -> Defender A absorbs (`0` HP loss, MP rises), while Defender B takes `45..60` amplified Shock damage.
  3. **Self-Cast AoE Guard (`CasterEntityBehaviour == EntityBehaviour`):**
     * Caster with `SpellReflection` (`100%`) + `SpellResistance` (`100%`) caught inside their own `AreaAtRange` Shock blast (`TargetType != CasterOnly`): Layer 2 (`TryReflection`) skips self-reflection (`CasterEntityBehaviour == EntityBehaviour`), and Layer 3 (`TryResistance`) intercepts the self-hit (`0` HP loss).

---
## 6. Suite 14 — Test `14A.6` (Live 3D `DaggerfallMissile` `SpellReflection` Bounce)

* **Location:** `Suite14_LivePhysicsCoroutineTests.cs` (`VerifyLiveMissileSpellReflectionBounce`)
* **Material Fixture (`Suite14_LivePhysicsCoroutineTests.cs`):**
  * **`MAT_PHYS_SHOCK_VULN` (`"csf_s14_phys_shock_vuln"`):** `ArmorRating = 4`, `DefenseStackMode = HighestOnly`, `SavingThrowModifiers = { "Shock": -200, "Magic": -200 }`, `ElementalDamageReduction = { "Shock": -15 }`.
* **Setup & Positioning:**
  * `EnemyA` (Caster) equipped with `MAT_PHYS_SHOCK_VULN` (`-15` Shock DR, `-200` Shock/Magic Save), positioned at `playerPos + forward * 3.5f`, `CurrentHealth = 500`.
  * `EnemyB` (Target) positioned at `playerPos + forward * 1.5f` (clear line of sight between `EnemyA` and `EnemyB`, outside `ArmLength = 0.9f`), granted `SpellReflection` (`ChanceBase = 100`, `durationRounds = 5`), `CurrentHealth = 500`.
  * `EntityEffectBundle` built with **`state.EnemyABeh`** as `CasterEntityBehaviour` and `TargetTypes.SingleTargetAtRange`, `ElementTypes.Shock`, `Damage-Health(40)` (important: `DaggerfallMissile.Start()` overwrites `Caster` from `payload.CasterEntityBehaviour` and ignores collisions with `Caster`).
* **Execution & Assertions:**
  * `EnemyA` launches the live 3D `SingleTargetAtRange` Shock `DaggerfallMissile` aimed directly at `EnemyB`'s chest via `LaunchShockMissileAndWait`.
  * Across multi-frame coroutine execution (`<= 90` frames), the 3D projectile collides with `EnemyB`, invokes `AssignPayloadToTargets()` -> `EnemyB.AssignBundle(...)` -> `TryReflection(payload)`, and immediately redirects `payload` onto `EnemyA`.
  * **Assert:**
    * `EnemyB.CurrentHealth == 500` (`0` HP loss).
    * `EnemyA` HP loss is `45..60` (`40` reflected Shock damage amplified by `EnemyA`'s Layer 4 `-15` Shock DR vulnerability).

---

## 7. File Architecture & Manifest Wiring

To adhere strictly to single-responsibility file sizing (`~150–180` lines max per file) and keep the full `13K` suite clean and modular:

1. **`Debug/Tests/Suite13/Suite13_MaterialCatalog.cs`**
   * Add `MAT_SDO_ALL_ELEM_VULN`, `MAT_SDO_ALL_ELEM_DR_WARD`, `MAT_SDO_ALL_ELEM_SAVE_IMM`, and `MAT_SDO_MIXED_POS_NEG` constants plus `RegisterSpellDefenseOrderMaterials()`.
2. **`Debug/Tests/Suite13/Suite13_SpellDefenseOrderTests.cs`** *(New File — ~160 lines)*
   * Orchestrates `Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)`, spawns the `EnemyAttacker` / `EnemyDefender` arena, and executes `13K.1`–`13K.4` (single-layer 5-element checks + stacked combinations).
3. **`Debug/Tests/Suite13/Suite13_SpellDefenseCascadeTests.cs`** *(New File — ~160 lines)*
   * Companion helper file executing `13K.5`–`13K.8` (hybrid multi-effect bundles, `50%` partial roll fall-throughs, full 4-layer cascade, AoE target types, and `E -> P` / `P -> E` combat direction symmetry).
4. **`Debug/Tests/Suite13/Suite13_LiveMagicTests.cs`**
   * Register `Suite13.SpellDefenseOrder` via `RunSectionIsolated(...)` immediately after `Suite13.SavingThrowSpellEffect`, and add `13K` to the class remarks matrix.
5. **`Debug/Tests/Suite14/Suite14_LivePhysicsCoroutineTests.cs`**
   * Add `MAT_PHYS_SHOCK_VULN` and `VerifyLiveMissileSpellReflectionBounce` (`14A.6`), and update the class remarks matrix.
6. **`CustomSkillFramework.dfmod.json`**
   * Register both new `.cs` files (`Suite13_SpellDefenseOrderTests.cs` and `Suite13_SpellDefenseCascadeTests.cs`) in the manifest so `Suite 08` (`8C.3` bidirectional manifest parity) stays green.

---

## 8. RNG, Clamping & Cleanup Safeguards

* **Deterministic PRNG:** Both `Suite 13` (`seed = 10013`) and `Suite 14` (`seed = 10014`) run inside `CustomSkillTestHarness.BeginDeterministicRng` / `RestoreRng`, ensuring 0% run-to-run variance across both `ChanceBase = 100` and `ChanceBase = 50` multi-trial checks.
* **DFU `5%`–`95%` Clamp Compliance:**
  * `SpellAbsorption`, `SpellReflection`, and `SpellResistance` buffs use `Dice100.SuccessRoll(chance)` without a `95%` clamp, so `ChanceBase = 100` fires deterministically (`100%`) while `ChanceBase = 50` in `13K.6` & `13K.7` validates `8..32 / 40` binomial bounds (`> 4.5 sigma`).
  * Layer 4 `+100` `SavingThrowModifiers` across all 5 elements (`13K.2` Pass C & `13K.4`) is evaluated over `40` trials per element (`>= 30/40` full blocks) to respect DFU's `95%` saving-throw ceiling clamp.
  * Layer 4 negative saving throws (`-200`) and negative DR (`-15`) use `ConfigureMagicWeaknessTarget` so damage amplification (`40 -> 45..60`) is verified cleanly across all 5 elements whenever Layers 1–3 skip or fail.
* **Entity & State Isolation:**
  * All spawned `EnemyEntity` arena combatants are destroyed unconditionally in `finally` blocks via `UnityEngine.Object.DestroyImmediate(...)` (or `UnityEngine.Object.Destroy(...)` in coroutine `finally`).
  * All active spell bundles (`ClearSpellBundles()`), `Career.SpellAbsorption` overrides, status flags (`IsSilenced`, `IsParalyzed`, attribute drains), equipped armor, and `csf_s13_*` / `csf_s14_*` temporary materials are cleaned up unconditionally in `finally`.

---

## 9. Future Roadmap Connection (Queue Item 8)

Currently, `SpellAbsorption`, `SpellReflection`, and `SpellResistance` are supported by DFU as active spell/enchantment incumbents (and via CSF's `ApplyEffectOnHit` on weapons), while custom-material armor passively provides Layer 4 defenses (`SavingThrowModifiers`, `ElementalDamageReduction`, `FlatDamageReduction`, `PoisonDurationMultiplier`).

When **Queue Item 8 (*Materials API equipped/constant & multi-effect support*)** is implemented to allow custom materials to grant equipped/constant `SpellAbsorption`, `SpellReflection`, or `SpellResistance` directly:
* This exact `13K.1`–`13K.8` and `14A.6` matrix will serve as the baseline regression template—duplicating or extending it so each layer (`1`, `2`, `3`, and `4`) can be supplied by a custom-material armor piece as well as a vanilla spell buff.
