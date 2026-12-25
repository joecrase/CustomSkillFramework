# SphincterVision Battle of Wills (`BoW`) & MightyMagick (`MM`) — Compatibility Design Specification

## 1. Mod Overview & Verified Hook Surface

### A. SphincterVision Battle of Wills (`BoW` v1.7)
* **Mod Identity:** `ModTitle = "SphincterVision Battle of Wills"`, `GUID = "ae98230f-7085-4f1d-b5cb-86738830d16b"`.
* **Formula Overrides Registered (in `Awake`):**
  1. **`FormulaHelper.MagicResist(int willpower)`:**
     * Replaces vanilla `willpower / 10` (`0` to `+10`) with `Floor(willpower / 5f - 10f)` (`-10` to `+10`, centered at `0` when `Willpower = 50`).
     * Because `DaggerfallEntity.MagicResist` calls this hook, any system reading `target.MagicResist` (including vanilla `FormulaHelper.SavingThrow` for weapon poisons/diseases and non-magnitude spells) inherits `BoW`'s `50 = 0` scaling.
  2. **`FormulaHelper.SavingThrowSpellEffect(IEntityEffect sourceEffect, DaggerfallEntity target)`:**
     * **Does NOT override `FormulaHelper.SavingThrow(...)`:** Weapon poison applications (`InflictPoison`) and disease checks (`InflictDisease`) continue to call vanilla `FormulaHelper.SavingThrow(...)`.
     * **Stat Terms:** Uses `Target.LiveEndurance` (`Floor(END / 5 - 10)` and `(Target.END - Caster.WIL) / 2`) for `Poison` and `Disease` effects; uses `target.MagicResist` and `(Target.WIL - Caster.WIL) / 2` for all other elements.
     * **Luck Term:** Adds `Floor((Target.LCK - 50) / 10) - Floor((Caster.LCK - 50) / 10)`.
     * **Career Advantages & Disadvantages (`EnemyEntity` targets):**
       * **Bonus to Hit (`Humanoid`, `Undead`, `Daedra`, `Animals`):** Subtracts `25` from the target's save threshold (harder to resist).
       * **Phobia (`Humanoid`, `Undead`, `Daedra`, `Animals`):** Adds `20 + (Target.Level + 4)` to the target's save threshold (easier to resist).
     * **Continuous 50-Point Partial-Save Curve:** Clamps threshold `num` to `[5, 95]`. Rolls `roll = Dice100.Roll()`. If `roll > num`, returns `100` (full effect); if `roll <= num`, returns `Clamp(100 - 2 * (num - roll), 0, 100)` (`2%` reduction per point below threshold, reaching `0` only at `roll <= num - 50`).
     * **VCEH Integration:** Fires `Vanilla Combat Event Handler`'s `OnSavingThrow` event directly inside `svSavingThrow`.
     * **Null-Caster Edge Case:** Accesses `sourceEffect.Caster.Entity` without a null check (`NullReferenceException` when `sourceEffect.Caster == null`).

### B. MightyMagick (`MM`) Saving Throw Module
* **Formula Overrides Registered:**
  * Overrides `FormulaHelper.SavingThrowSpellEffect` when `SavingThrowModule.Enabled` is `true` (does **not** override `FormulaHelper.MagicResist` or `FormulaHelper.SavingThrow`).
* **Split Behavior by `sourceEffect.Properties.SupportMagnitude`:**
  1. **Magnitude Spells (`SupportMagnitude == true`, e.g., *Damage Health*, *Drain*, *Shield*):**
     * Replaces the d100 save roll with a **deterministic percentage**:
       `((100 - Resistance) * (100 + (Caster.WIL - 50) - (Target.WIL - 50)) * Multiplier) / 100`.
     * Doubles career tolerances (`Immune +100`, `Resistant +50`, `LowTolerance -50`, `CriticalWeakness -100`) and `GetResistanceModifier * 2`.
  2. **Non-Magnitude Spells (`SupportMagnitude == false`, e.g., *Paralyze*, *Silence*, *Sleep*):**
     * Delegates directly to vanilla `FormulaHelper.SavingThrow(...)` (`0% / 50% / 100%` binary/half duration), which reads `target.MagicResist` (`BoW`'s `WIL/5 - 10` if `BoW` is installed) but loses opposed caster stats, Luck, Bonus/Phobia, Endurance on Poison/Disease, and `BoW`'s 50-point partial-save curve.
  3. **Null-Caster Edge Case:** Also accesses `sourceEffect.Caster.Entity` without a null check.


## 2. Out-of-the-Box Load Order Asymmetry

Because both `BoW` and `MM` call `FormulaHelper.RegisterOverride(..., "SavingThrowSpellEffect", ...)` without chaining to prior delegates, physical load order creates an asymmetric collision:

| Load Order | `FormulaHelper.MagicResist` | `SavingThrowSpellEffect` (Magnitude Spells) | `SavingThrowSpellEffect` (Non-Magnitude Spells) | Weapon Poisons & Diseases (`FormulaHelper.SavingThrow`) |
| :--- | :--- | :--- | :--- | :--- |
| **`MM` First -> `BoW` Second** | **BoW** (`WIL/5 - 10`) | **BoW** overwrites `MM` completely (`MM` saving throws never run). | **BoW** overwrites `MM` completely. | Vanilla `SavingThrow` + **BoW `MagicResist`**. |
| **`BoW` First -> `MM` Second** | **BoW stays active** (`WIL/5 - 10`) | **MM** overwrites `BoW` (`BoW` `svSavingThrow` never runs). | **MM -> Vanilla `SavingThrow` + BoW `MagicResist`** (loses opposed WIL/END, Luck, Bonus/Phobia, and 50-pt curve). | Vanilla `SavingThrow` + **BoW `MagicResist`**. |

### Key Problems With Out-of-the-Box Behavior
1. **Dead Mechanics on Non-Magnitude Spells:** When `MM` loads after `BoW`, control spells (*Paralyze*, *Silence*) ignore caster Willpower, Luck, Bonus/Phobia, and `BoW`'s 50-point partial-duration curve—making a high-Willpower Archmage no better at landing *Paralyze* than a level 1 warrior.
2. **Inconsistent Poison & Disease Stats:** Magnitude poison/disease spells check `Willpower`, while non-magnitude spells and weapon poisons check `MagicResist` (`Willpower`), losing `BoW`'s `Endurance` substitution.
3. **Zero Load-Order Flexibility:** Players cannot choose whether `BoW` or `MM` takes precedence without manually reordering `.dfmod` files, and neither mod supports a hybrid combination.
4. **Shared Null-Caster Crash:** Any scripted or environmental effect with `sourceEffect.Caster == null` throws a `NullReferenceException` in both mods.

## 3. Agreed Architecture — Direct Diverting Pipeline & Runtime Selector

Instead of relying on fragile `FormulaHelper` delegate chaining or physical `.dfmod` load order, `CustomSkillFramework` (`CSF`) will use a **Direct / Diverting Pipeline** (matching the `SVA v2.9` compatibility pattern):

1. **Startup Capture, Module State Inspection & Wrapper Ownership (`Start()`):**
   * `CSF` detects `BoW` (`ae98230f-7085-4f1d-b5cb-86738830d16b`) and `MM` after `Awake()`, inspects `MM`'s live `SavingThrowModule.Enabled` state (cached via reflection and refreshed on settings reload), captures both mods' original `SavingThrowSpellEffect` delegates when active, and registers `CSF`'s central dispatcher for `SavingThrowSpellEffect`.
   * **Runtime `MM` Module Gate (`SavingThrowModule.Enabled == false`):**
     * When `MightyMagick` is installed with its **Saving Throw Module unchecked/disabled**, `MM` does not register `SavingThrowOverride` at all—leaving `BoW` in full control regardless of physical load order.
     * `CSF` explicitly checks `MightyMagickSavingThrowBridge.IsMightyMagickSavingThrowActive` (both mod presence **and** `SavingThrowModule.Enabled == true`). If `SavingThrowModule.Enabled` is `false`, `CSF` bypasses the `BoW + MM` selector modes and routes directly through the **Standalone `BoW`** pipeline (or vanilla if `BoW` is also absent), while `MM`'s other enabled modules (spell costs, magicka regen, spell absorption) continue running normally.
   * `FormulaHelper.MagicResist` remains `BoW`'s `Floor(WIL / 5f - 10f)` implementation so `BoW`'s `50 = 0` scaling stays active for non-magnitude spells, weapon poisons/diseases, and external mods.
2. **Standalone `BoW` Support (`BoW` Installed, and `MM` Absent or `SavingThrowModule` Disabled):**
   * Guards `sourceEffect.Caster == null` before invoking `BoW`'s `svSavingThrow` so synthetic/environmental effects never crash.
   * Applies custom material `SavingThrowModifiers` (`Fire`, `Frost`, `Shock`, `Magic`, `Poison`, `Disease`, `Paralysis`) onto `BoW`'s save threshold, followed by `ElementalDamageReduction` and `ElementalDamageMultiplier`.
   * Ensures `Vanilla Combat Event Handler` (`OnSavingThrow`) fires cleanly once per evaluation.
   * Attributes `MagicResist` and `SavingThrowSpellEffect` cleanly to `"SphincterVision Battle of Wills"` in `FormulaOverrideWatchdog` and the Combat HUD.
3. **Player-Configurable Precedence Setting (`MultipleChoice` Selector in CSF `modsettings.json`):**
   * Active whenever **both** `BoW` and `MM` (`SavingThrowModule.Enabled == true`) are active, letting the player switch modes at runtime without changing load order:
     * **Mode `0` (Default) — `Hybrid (BoW + MightyMagick)`**
     * **Mode `1` — `Battle of Wills Priority`**
     * **Mode `2` — `MightyMagick Priority`**



## 4. Detailed Specification of the Three Runtime Modes (When Both `BoW` & `MM` Are Active)

### Mode 0 (Default): `Hybrid (BoW + MightyMagick)`
Combines `MightyMagick`'s deterministic magnitude scaling with `BoW`'s stat depth, career traits, and non-magnitude saving throws:

1. **Non-Magnitude Spells (`sourceEffect.Properties.SupportMagnitude == false`, e.g., *Paralyze*, *Silence*, *Sleep*):**
   * Routed directly through **`BoW`'s `svSavingThrow` pipeline** (with null-caster protection and custom material `SavingThrowModifiers`).
   * Preserves full opposed `Willpower`/`Endurance` + `Luck` differentials, `Bonus to Hit` / `Phobia`, `BoW`'s 50-point partial-duration curve, and `BoW`'s `50 = 0` `MagicResist` (`Floor(WIL / 5f - 10f)`).
2. **Magnitude Spells (`sourceEffect.Properties.SupportMagnitude == true`, e.g., *Damage Health*, *Drain*, *Shield*):**
   * Uses `MightyMagick`'s deterministic percentage formula enriched with `BoW` mechanics:
     * **Additive Resistance Integration (Agreed Design):**
       * `BoW`'s `Bonus to Hit` (`-25%` target resistance) and `Phobia` (`+(20 + Target.Level + 4)%` target resistance) apply **additively** to the target's effective resistance alongside `MM` resistances and `CSF` custom material `SavingThrowModifiers`.
       * *Design Rationale:* Matches `BoW`'s original additive threshold math and creates meaningful build incentives to scale spell magnitude or reduce spell costs via high magic skills when facing high-level enemies matching a character's Phobia.
     * **Endurance Substitution on Poison & Disease:**
       * When `ElementType` is `Poison` or `Disease`, substitutes `Target.LiveEndurance` for `Target.LiveWillpower` in the `50 = 0` stat factor (`100 + (Caster.WIL - 50) - (Target.END - 50)`), without double-counting `MagicResist`.
     * **Luck Differential:**
       * Incorporates `Floor((Caster.LCK - 50) / 10) - Floor((Target.LCK - 50) / 10)` into the stat factor.
     * **Post-Save Material Scaling:**
       * Applies `CSF` custom material `ElementalDamageReduction` and `ElementalDamageMultiplier` cleanly afterward.

### Mode 1: `Battle of Wills Priority`
* Routes **all** `SavingThrowSpellEffect` calls (both magnitude and non-magnitude) through the **Standalone `BoW` pipeline**, ignoring `MM`'s `SavingThrowOverride` regardless of physical `.dfmod` load order while preserving `CSF` custom material modifiers and null-caster safety.

### Mode 2: `MightyMagick Priority`
* Routes **all** `SavingThrowSpellEffect` calls through **`MM`'s `SavingThrowOverride` + `MightyMagickSavingThrowBridge`**, regardless of physical `.dfmod` load order, while adding `CSF`'s null-caster guard so `sourceEffect.Caster == null` never crashes `MM`.

## 5. Next Steps (Before Writing Any Code)

1. **Inspect Current CSF Files:**
   * `CustomMaterialMagicHooks.cs`
   * `MightyMagickSavingThrowBridge.cs`
   * `Const/ModCompatKeys.cs` and `modsettings.json`
2. **Verify Attribution & Telemetry:**
   * Confirm how `FormulaOverrideWatchdog` and the Combat HUD display active saving-throw formulas under Standalone `BoW`, `Hybrid`, `BoW Priority`, and `MM Priority`.
3. **Define Regression Coverage:**
   * Add `Suite 09` compatibility tests covering Standalone `BoW` and all three `BoW + MM` selector modes, and calibrate `Suite 12` (`12P.4`) and `Suite 13` (`13I` / `13J`) baselines when `BoW` is active.




* Table 1: Formula Hook Ownership & Load-Order Matrix

| **Formula / Mechanic** | **Pure Vanilla DFU** | **`BoW` Only** | **`MightyMagick` Only (`SavingThrowModule = true`)** | **`BoW` First -> `MightyMagick` Second** |
| :--- | :--- | :--- | :--- | :--- |
| **`FormulaHelper.MagicResist(willpower)`** | `willpower / 10` (`0` to `+10`) | **BoW:** `Floor(willpower / 5f - 10f)` (`-10` to `+10`) | Vanilla `willpower / 10` (`0` to `+10`) | **BoW stays active!** (`Floor(willpower / 5f - 10f)`) |
| **`FormulaHelper.SavingThrowSpellEffect`** | Vanilla d100 save (`0% / 50% / 100%`) | **BoW:** Opposed stats + Phobia/Bonus + 50-pt curve | **MM:** Sliding % (`(100 - Res) * (100 + WIL_diff) * Mult / 100`) | **MM overwrites BoW** (`BoW`'s `SavingThrowSpellEffect` does not run) |
| **`FormulaHelper.SavingThrow` (Weapon Poisons / Diseases)** | Vanilla d100 save (`0% / 50% / 100%`) | Vanilla `SavingThrow` + **BoW `MagicResist`** | Vanilla `SavingThrow` | Vanilla `SavingThrow` + **BoW `MagicResist`** |
| **Non-Magnitude Spells (`SupportMagnitude == false`, e.g. Paralyze, Silence)** | Vanilla `SavingThrowSpellEffect` (`0% / 50% / 100%`) | **BoW** opposed stats + 50-pt curve | Delegates to `FormulaHelper.SavingThrow(...)` (vanilla d100) | Delegates to `FormulaHelper.SavingThrow(...)` + **BoW `MagicResist`** |
| **VCEH `OnSavingThrow` Event** | Fired by vanilla `SavingThrow` | Fired by **BoW** `svSavingThrow` | Only fired on non-magnitude spells (via vanilla `SavingThrow`) | Only fired on non-magnitude spells |

---

* Table 2: Core Mechanic-by-Mechanic Comparison

| **Mechanic** | **Pure Vanilla DFU** | **`BoW` Only** | **`MightyMagick` Only** | **`BoW` First -> `MightyMagick` Second** |
| :--- | :--- | :--- | :--- | :--- |
| **Save Output Type** | **Stochastic (d100 roll):** Returns `100` (full), `50` (partial within `20`), or `0` (full save). | **Stochastic (d100 roll) + Smooth Curve:** Returns `100` if `roll > num`, else `Clamp(100 - 2 * (num - roll), 0, 100)` across a `50`-pt window. | **Deterministic % (No RNG roll!):** Directly returns effective spell magnitude % (`0%` to `100%+` if `Mult > 1`). | **Deterministic % (No RNG roll!):** Same as MM only (`MagicResist` is not read inside `SavingThrowOverride`). |
| **Willpower Scaling** | Target only: `+(Target.WIL / 10)` (`0` to `+10`). Caster WIL ignored. | Target `MagicResist` (`WIL/5 - 10`) **+** `(Target.WIL - Caster.WIL) / 2` (`1.4x` total WIL swing!). | `(100 + (Caster.WIL - 50) - (Target.WIL - 50))` multiplicative factor (`1%` per WIL point). | Same as MM only (`SavingThrowOverride` computes `LiveWillpower` directly). |
| **Endurance on Poison / Disease** | Uses Willpower (`MagicResist`). | **Substitutes `Target.END`** (`END/5 - 10` + `(Target.END - Caster.WIL) / 2`). | Uses Willpower (`CalculateWithWillPower`). | Uses Willpower (and `MagicResist` on non-magnitude effects). |
| **Luck Differential** | Target only: `+(Target.LCK - 50) / 10`. | `+(Target.LCK - 50) / 10 - (Caster.LCK - 50) / 10`. | **Ignored** (`0` effect). | **Ignored** on magnitude spells. |
| **Career Tolerances & Racials** | `Immune +50`, `Resistant +25`, `LowTol -25`, `CritWeak -50`; Nord/Breton `+30`; High Elf `100` vs Paralyze. | Same as Vanilla (`Immune +50`, `Resistant +25`, Nord/Breton `+30`, High Elf `100`). | **Doubled!** `Immune +100`, `Resistant +50`, `LowTol -50`, `CritWeak -100`, `GetResistanceModifier * 2`; Nord/Breton `+50` (via `ResistanceFlags`). | Same as MM only. |
| **Bonus to Hit / Phobia vs Enemy Group** | Weapon hit/damage only (no spell save effect). | **Bonus:** `-25` to target save; **Phobia:** `+(20 + Target.Level + 4)` to target save. | None. | None. |
| **Null Caster Safety (`sourceEffect.Caster == null`)** | Safe (vanilla ignores caster). | **Crashes (`NullReferenceException`)** on `sourceEffect.Caster.Entity`. | **Crashes (`NullReferenceException`)** on `sourceEffect.Caster.Entity`. | **Crashes (`NullReferenceException`)** on `sourceEffect.Caster.Entity`. |


---

* Table 3: Concrete Numerical Examples (DamageHealth Fireball, Base Damage = 40)

| **Scenario** | **Pure Vanilla DFU** | **`BoW` Only** | **`MightyMagick` Only (`Mult = 1.0`)** | **`BoW` First -> `MightyMagick` Second** |
| :--- | :--- | :--- | :--- | :--- |
| **1. Standard Target (`WIL 50, LCK 50`) vs Caster (`WIL 70, LCK 60`)** | Save threshold = `55%`. `45%` chance: **`40` dmg** / `20%` chance: **`20` dmg** / `35%` chance: **`0` dmg** | Save threshold = `50 + 0 + 0 - 10 - 1 = 39%`. `61%` chance: **`40` dmg** / `39%` chance: **`1`–`39` dmg** (avg ~`20`) / `0%` chance of `0` dmg (`39 < 50`) | Deterministic: `Res = 0`, `WIL factor = 120%` -> **Always `48` dmg** (`120%` of `40`!) | **Always `48` dmg** (identical to MM only) |
| **2. High-Willpower Lich (`WIL 90, LCK 50`) vs Caster (`WIL 70, LCK 60`)** | Save threshold = `59%`. `41%` chance: **`40` dmg** / `20%` chance: **`20` dmg** / `39%` chance: **`0` dmg** | Save threshold = `50 + 8 + 0 + 10 - 1 = 67%`. `33%` chance: **`40` dmg** / `50%` chance: **`1`–`39` dmg** / `17%` chance: **`0` dmg** | Deterministic: `Res = 0`, `WIL factor = 80%` -> **Always `32` dmg** (`80%`) | **Always `32` dmg** |
| **3. Fire-Resistant Target (`Resistant`) + Caster `Undead Bonus` vs Undead (`WIL 50`)** | Save threshold = `80%`. `20%` chance: **`40` dmg** / `20%` chance: **`20` dmg** / `60%` chance: **`0` dmg** | Save threshold = `50 + 25 - 10 - 25 = 40%`. `60%` chance: **`40` dmg** / `40%` chance: **`1`–`39` dmg** / `0%` chance of `0` dmg | Deterministic: `Res = 50%`, `WIL factor = 120%` (`50 * 120 / 100 = 60%`) -> **Always `24` dmg** (`60%`) | **Always `24` dmg** |
| **4. Weapon Poison (`FormulaHelper.InflictPoison`) on `WIL 10` Target** | Save threshold = `51%` (`MagicResist = 1`). | Save threshold = `42%` (`MagicResist = -8` via BoW). | Save threshold = `51%` (`MagicResist = 1`). | Save threshold = `42%` (`MagicResist = -8` via BoW). |

---

 Table 4: Concrete Numerical Examples (Paralyze Non-Magnitude Spell, Base Duration = 10 Rounds)

 
| **Scenario** | **Pure Vanilla DFU** | **`BoW` Only** | **`MightyMagick` Only (`SavingThrowModule = true`)** | **`BoW` First -> `MightyMagick` Second** |
| :--- | :--- | :--- | :--- | :--- |
| **How `SavingThrowSpellEffect` Evaluates `Paralyze`** | Vanilla d100 save (`0%` / `50%` / `100%` duration). | **BoW** `svSavingThrow` (`0%`–`100%` smooth 50-pt curve, opposed WIL/LCK, Bonus/Phobia). | `SupportMagnitude == false` -> delegates to vanilla `FormulaHelper.SavingThrow(...)` (`0%` / `50%` / `100%`). | `SupportMagnitude == false` -> delegates to vanilla `FormulaHelper.SavingThrow(...)` + **BoW `MagicResist`** (`0%` / `50%` / `100%`). |
| **1. Standard Target (`WIL 50, LCK 50`) vs Caster (`WIL 70, LCK 60`)** | Save threshold = `55%`. `45%` chance: **`10` rounds** / `20%` chance: **`5` rounds** / `35%` chance: **`0` rounds** | Save threshold = `50 + 0 + 0 - 10 - 1 = 39%`. `61%` chance: **`10` rounds** / `39%` chance: **`1`–`9` rounds** / `0%` chance of `0` rounds (`39 < 50`) | **Identical to Vanilla DFU:** Save threshold = `55%` (`45%`: **`10` rds** / `20%`: **`5` rds** / `35%`: **`0` rds**) | Save threshold = `50 + 0 (BoW MagicResist) + 0 = 50%`. `50%` chance: **`10` rounds** / `20%` chance: **`5` rounds** / `30%` chance: **`0` rounds** |
| **2. High-Willpower Lich (`WIL 90, LCK 50`) vs Caster (`WIL 70, LCK 60`)** | Save threshold = `59%`. `41%` chance: **`10` rounds** / `20%` chance: **`5` rounds** / `39%` chance: **`0` rounds** | Save threshold = `50 + 8 + 0 + 10 - 1 = 67%`. `33%` chance: **`10` rounds** / `50%` chance: **`1`–`9` rounds** / `17%` chance: **`0` rounds** | **Identical to Vanilla DFU:** Save threshold = `59%` (`41%`: **`10` rds** / `20%`: **`5` rds** / `39%`: **`0` rds**) | Save threshold = `50 + 8 (BoW MagicResist) + 0 = 58%`. `42%` chance: **`10` rounds** / `20%` chance: **`5` rounds** / `38%`: **`0` rounds** |
| **3. Paralysis-Resistant Target (`Resistant`) + Caster `Undead Bonus` vs Undead (`WIL 50`)** | Save threshold = `80%`. `20%` chance: **`10` rounds** / `20%` chance: **`5` rounds** / `60%` chance: **`0` rounds** | Save threshold = `50 + 25 - 10 - 25 = 40%`. `60%` chance: **`10` rounds** / `40%` chance: **`1`–`9` rounds** / `0%` chance of `0` rounds | **Identical to Vanilla DFU:** Save threshold = `80%` (`20%`: **`10` rds** / `20%`: **`5` rds** / `60%`: **`0` rds**) | Save threshold = `50 + 25 + 0 = 75%`. `25%` chance: **`10` rounds** / `20%` chance: **`5` rounds** / `55%` chance: **`0` rounds** |
| **4. Low-Willpower Target (`WIL 10, LCK 50`) vs Caster (`WIL 70, LCK 60`)** | Save threshold = `51%`. `49%` chance: **`10` rounds** / `20%` chance: **`5` rounds** / `31%` chance: **`0` rounds** | Save threshold = `50 - 8 + 0 - 30 - 1 = 11%`. `89%` chance: **`10` rounds** / `11%` chance: **`8`–`9` rounds** / `0%` chance of `0` rounds | **Identical to Vanilla DFU:** Save threshold = `51%` (`49%`: **`10` rds** / `20%`: **`5` rds** / `31%`: **`0` rds**) | Save threshold = `50 - 8 (BoW MagicResist) + 0 = 42%`. `58%` chance: **`10` rounds** / `20%` chance: **`5` rounds** / `22%` chance: **`0` rounds** |
| **5. High Elf Player (`Races.HighElf`) Target** | `threshold = 100` -> `20%` chance: **`5` rounds** (`roll 81..100`) / `80%` chance: **`0` rounds** (`roll 1..80`) | `num = 100` -> early exit `return 0` -> **Always `0` rounds (`100%` immune)** | **Identical to Vanilla DFU:** `80%` chance **`0` rounds**, `20%` chance **`5` rounds** | **Identical to Vanilla DFU:** `80%` chance **`0` rounds**, `20%` chance **`5` rounds** |

---

Side-by-Side Comparison: Pure BoW vs. Pure MM vs. Option B vs. Option C


| **Dimension / System** | **Pure `BoW`** | **Pure `MightyMagick`** | **Option B: True Dual-Mode Split (`MM` Magnitude + `BoW` Non-Magnitude)** | **Option C: Unified Hybrid (`MM` + `BoW` Mechanics)** |
| :--- | :--- | :--- | :--- | :--- |
| **Magnitude Spells (`SupportMagnitude == true`: Fireball, Shock, Drain)** | **Stochastic d100 roll** with 50-pt partial curve, opposed WIL/LCK, Bonus/Phobia. | **Deterministic %:** `(100 - Res) * (100 + WIL_diff) * Mult / 100`. | **Identical to Pure MM:** Deterministic % scaling based on Resistance + Willpower diff. | **Deterministic % + BoW Modifiers:** MM's base formula enriched with Endurance (Poison/Disease), Luck diff, and Bonus/Phobia. |
| **Non-Magnitude Spells (`SupportMagnitude == false`: Paralyze, Silence, Sleep)** | **Stochastic d100 roll** with 50-pt partial curve, opposed WIL/LCK, Bonus/Phobia. | **Vanilla DFU d100** (`0% / 50% / 100%`), ignoring caster WIL/LCK and advantages. | **Identical to Pure BoW:** Full opposed WIL/END + LCK + Bonus/Phobia + 50-pt partial duration curve. | **Full BoW `svSavingThrow`** (or BoW opposed save threshold with binary/partial duration). |
| **Poison & Disease Effects (Spell vs. Weapon)** | **Spell:** Uses `Target.END`.<br>**Weapon:** Uses `Target.WIL` (`MagicResist`). | **Spell (Magnitude):** Uses `Target.WIL`.<br>**Spell (Non-Mag) & Weapon:** Vanilla `SavingThrow` (`Target.WIL`). | **Spell (Magnitude):** Uses `Target.WIL`.<br>**Spell (Non-Mag):** Uses `Target.END` (via BoW).<br>**Weapon:** Vanilla `SavingThrow` + BoW `MagicResist`. | **All Poison/Disease** (both Magnitude & Non-Magnitude spells) use **`Target.END`** instead of `Target.WIL`. |
| **Career Advantages (`Bonus to Hit`) & Disadvantages (`Phobia`)** | Affects **all** spell saving throws (`-25` / `+(20 + Lvl + 4)`). | Weapon attacks only; **zero** effect on spells. | Affects **non-magnitude spells only** (Paralyze, Silence, etc.), not damage spells. | Affects **both** magnitude spells (scaled damage %) and non-magnitude spells (save threshold). |
| **Luck Stat Value for Mages & Targets** | Affects **all** spell saving throws (`±1%` per 10 Luck diff). | Affects **non-magnitude spells only** (via vanilla `SavingThrow`). | High Luck helps land/resist **control spells** (Paralyze/Silence), not Fireball damage. | High Luck boosts/resists **both** control spells and elemental/magic damage spells. |
| **VCEH `OnSavingThrow` Event** | Fires on **every** spell save. | Fires **only** on non-magnitude spells. | Fires on **non-magnitude spells** (via BoW); magnitude spells are deterministic. | Fires on **non-magnitude spells** (via BoW); magnitude spells remain deterministic. |
| **Predictability vs. Drama in Combat** | High variance across all spells (even Fireballs can graze for `1%` or miss completely). | Damage is 100% predictable; control spells feel disconnected from caster skill/willpower. | **Best of both worlds:** Damage spells scale reliably with stats/resistances; control spells stay dramatic d100 contests of will! | **Maximum stat depth:** Every stat (WIL, END, LCK) and career trait (Bonus/Phobia) matters on every spell. |


How Crazy Full BoW Weight vs. Scaled/Additive Weight Looks in Option C (DamageHealth, Base = 40)


| **Scenario (`DamageHealth` Base = `40`, Caster `WIL 70, LCK 60` vs Target `WIL 50, LCK 50`)** | **Pure `MM`** | **Option C: Full `BoW` Weight (Additive to Resistance)** | **Option C: Full `BoW` Weight (Multiplicative)** | **Option C: Half `BoW` Weight (Additive to Resistance)** |
|---|---|---|---|---|
| **1. Neutral Target (`Res = 0%`, No Bonus/Phobia)** | `100% * 121%` = **`48.4` dmg** | `100% * 121%` = **`48.4` dmg** | `100% * 121%` = **`48.4` dmg** | `100% * 121%` = **`48.4` dmg** |
| **2. Caster `Bonus to Hit Undead` vs Neutral Zombie (`Res = 0%`)** | `100% * 121%` = **`48.4` dmg** | `125% * 121%` = **`60.5` dmg** (`+25%`) | `100% * 121% * 1.25` = **`60.5` dmg** (`+25%`) | `112.5% * 121%` = **`54.4` dmg** (`+12.5%`) |
| **3. Caster `Bonus to Hit Undead` vs Fire-Resistant Vampire (`Res = 50%`)** | `50% * 121%` = **`24.2` dmg** | `75% * 121%` = **`36.3` dmg** (`+50%` relative!) | `50% * 121% * 1.25` = **`30.2` dmg** (`+25%` relative) | `62.5% * 121%` = **`30.2` dmg** |
| **4. Caster `Bonus to Hit Daedra` vs Fire-Weak Frost Atronach (`Res = -50%`, `CritWeakness` in MM = `-100%`)** | `200% * 121%` = **`96.8` dmg** | `225% * 121%` = **`108.9` dmg** (`272%` of base!) | `200% * 121% * 1.25` = **`121.0` dmg** (`302%` of base!) | `212.5% * 121%` = **`102.8` dmg** |
| **5. Caster `Phobia of Undead` vs Level 5 Skeleton (`Res = 0%`, Phobia = `29`)** | `100% * 121%` = **`48.4` dmg** | `71% * 121%` = **`34.4` dmg** (`-29%`) | `100% * 121% * 0.71` = **`34.4` dmg** (`-29%`) | `85.5% * 121%` = **`41.4` dmg** (`-14.5%`) |
| **6. Caster `Phobia of Undead` vs Level 20 Lich (`Res = 0%`, Phobia = `44`, Lich `WIL 90`)** | `100% * 81%` = **`32.4` dmg** | `56% * 81%` = **`18.1` dmg** (`-44%`) | `100% * 81% * 0.56` = **`18.1` dmg** (`-44%`) | `78% * 81%` = **`25.3` dmg** (`-22%`) |
| **7. Caster `Phobia of Undead` vs Level 20 Lich WITH Fire Resistance (`Res = 50%`, Phobia = `44`, Lich `WIL 90`)** | `50% * 81%` = **`16.2` dmg** | `6% * 81%` = **`1.9` dmg** (almost total immunity!) | `50% * 81% * 0.56` = **`9.1` dmg** | `28% * 81%` = **`9.1` dmg** |

