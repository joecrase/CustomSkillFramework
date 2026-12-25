# Custom Material API — Granular Multipliers & Conditional Durability Design Document

## 1. Executive Summary & Schema Symmetry

**Goal:**
Extend `CustomMaterialDefinition` (and its combat, magic, and durability hooks) with granular `float` multipliers across physical weapon types, creature targets, elemental/magical effects, and equipment condition loss. This complements CSF's existing flat `int` modifiers and global `float` scalars (`ConditionLossMultiplier`, `PoisonDurationMultiplier`) so modders can author materials with proportional strengths, vulnerabilities, and damage-type-specific wear (e.g., chitin taking `2.5x` durability wear from `"Fire"` and `0.25x` from `"Poison"`, or volcanic Glass taking `2.25x` armor wear from `"Blunt"` blows).

### Complete Symmetry Matrix

| Channel | Existing Flat / Global Field | New Damage Multiplier (`float`) | New Condition Loss Multiplier (`float`) |
| :--- | :--- | :--- | :--- |
| **Physical Weapon / Damage Type** | `DamageReductionVsWeaponType` (`Dictionary<string, int>`) | **`DamageMultiplierVsWeaponType`** (`Dictionary<string, float>`) | **`ConditionLossMultiplierVsWeaponType`** (`Dictionary<string, float>`) |
| **Target Creature / Group** | `DamageVsTarget` (`Dictionary<string, int>`) | **`DamageMultiplierVsTarget`** (`Dictionary<string, float>`) | *(Governed by weapon/element channel)* |
| **Elemental & Magic Effects** | `ElementalDamageReduction` (`Dictionary<string, int>`) | **`ElementalDamageMultiplier`** (`Dictionary<string, float>`) | **`ConditionLossMultiplierVsElement`** (`Dictionary<string, float>`) |

---

## 2. `RegisterMaterial` Schema Additions

All five fields are optional `Dictionary<string, float>` properties on `CustomMaterialDefinition` (`[DefinitionField(SaveFallback = true)]`), defaulting to `null` (neutral `1.0f` multiplier):

| Key | Type | Default | Description |
| :--- | :--- | :--- | :--- |
| **`DamageMultiplierVsWeaponType`** | `Dictionary<string, float>` | `null` (`1.0f`) | Scales incoming physical damage after flat `DamageReductionVsWeaponType` (`< 1.0f` = resistance, `> 1.0f` = vulnerability, `0.0f` = physical immunity to that type). |
| **`ConditionLossMultiplierVsWeaponType`** | `Dictionary<string, float>` | `null` (`1.0f`) | Scales armor/shield (or weapon) condition wear on physical hits matching the weapon/damage tag (`ConditionLossMultiplier * weaponTypeMult`). |
| **`DamageMultiplierVsTarget`** | `Dictionary<string, float>` | `null` (`1.0f`) | Scales outgoing weapon damage against matching target creatures/groups after flat `DamageVsTarget` (`< 1.0f` = weak against target, `> 1.0f` = bane multiplier). |
| **`ElementalDamageMultiplier`** | `Dictionary<string, float>` | `null` (`1.0f`) | Scales incoming elemental/magic effect damage/potency after flat `ElementalDamageReduction`, matching specific `EffectKey` first and `ElementType` second. |
| **`ConditionLossMultiplierVsElement`** | `Dictionary<string, float>` | `null` (`1.0f`) | Scales equipped armor/shield condition wear caused by elemental/magical attacks, matching specific `EffectKey` first and `ElementType` second (`ConditionLossMultiplier * elementMult`). |

---

## 3. Mathematical Composition & Resolution Rules

### 3.1 Flat-First, Multiplier-Second Composition
To ensure predictable interaction between flat `int` modifiers and `float` multipliers:
1. **Physical Defense (`DamageReductionVsWeaponType` -> `DamageMultiplierVsWeaponType`):**
   ```text
   afterFlat = incomingDamage - flatWeaponTypeDr
   finalDamage = Mathf.Max(0, Mathf.RoundToInt(afterFlat * weaponTypeMultiplier))
   ```
   *(If `weaponTypeMultiplier == 0.0f`, `finalDamage` clamps cleanly to `0`.)*
2. **Target Offense (`DamageVsTarget` -> `DamageMultiplierVsTarget`):**
   ```text
   afterFlat = baseDamage + flatTargetBonus
   finalDamage = Mathf.Max(0, Mathf.RoundToInt(afterFlat * targetMultiplier))
   ```
3. **Elemental / Magical Defense (`ElementalDamageReduction` -> `ElementalDamageMultiplier`):**
   ```text
   afterFlat = incomingMagnitude - flatElementalDr
   finalMagnitude = Mathf.Max(0, Mathf.RoundToInt(afterFlat * elementalMultiplier))
   ```
4. **Equipment Condition Wear (`ConditionLossMultiplier` × Type/Element Multiplier):**
   ```text
   combinedWearMult = def.ConditionLossMultiplier * channelWearMultiplier
   finalWear = Mathf.RoundToInt(baseWear * combinedWearMult)
   ```
   *(If `def.ConditionLossMultiplier == 0.0f`, `combinedWearMult == 0.0f` so indestructible Eternal items always take `0` wear.)*

### 3.2 Key Resolution & Multi-Piece Stacking (`DefenseStackMode`)
* **Weapon-Type Keys (`DamageMultiplierVsWeaponType`, `ConditionLossMultiplierVsWeaponType`):**
  Reuse CSF's 3-tier Specific -> General First-Match-Wins hierarchy:
  1. Weapon template/enum name (`"Warhammer"`, `"Battle_Axe"`) or custom `DamageTags`/`Tags` (`"Polearm"`).
  2. Martial damage type (`"Blunt"`/`"Crushing"`, `"Piercing"`, `"Slashing"`, `"Unarmed"`).
  3. Broad delivery (`"Ranged"`, `"Melee"`, `"Edged"`).
* **Elemental & Magic Keys (`ElementalDamageMultiplier`, `ConditionLossMultiplierVsElement`):**
  Resolve Specific -> General First-Match-Wins:
  1. Specific DFU `IEntityEffect.Key` (e.g., `"Damage-Health"`, `"Drain-Health"`, `"Drain-Fatigue"`, `"Disintegrate"`).
  2. `DFCareer.Elements` name (`"Fire"`, `"Frost"`, `"Shock"`, `"Magic"`, `"Poison"`, `"Disease"`).
* **Multi-Piece Stacking Rules:**
  * **Physical Weapon-Type Multipliers (`DamageMultiplierVsWeaponType`, `ConditionLossMultiplierVsWeaponType`):**
    * **`"VanillaParity"` *(Default)*:** Evaluates on the struck armor piece (plus covering shield).
    * **`"PerPiece"`:** Composes multiplicatively across all equipped pieces of that material.
    * **`"HighestOnly"`:** Applies only the single strongest deviation from `1.0f`.
  * **Whole-Body Elemental Damage Multiplier (`ElementalDamageMultiplier`):**
    * **`"VanillaParity"` *(Default — Slot-Weighted Full-Set Scaling)*:** Because spells affect the whole character rather than a single struck body part, the configured multiplier represents a **complete 7-piece suit (`100%` coverage)** weighted by DFU's armor coverage distribution (`Cuirass = 25%`, `Greaves = 20%`, `Helm = 11%`, `Gauntlets = 11%`, `Boots = 11%`, `Left Pauldron = 11%`, `Right Pauldron = 11%`; optional covering `Shield = 15%` clamped at `100%` total coverage):
      ```text
      effectiveMultiplier = Max(0.0f, 1.0f + Sum(slotWeight_i * (pieceMultiplier_i - 1.0f)))
      ```
      *(Example: `Fire = 0.8f` yields `0.95x` with Cuirass only, `0.888x` with Cuirass + Greaves + Helm, and `0.80x` with a full 7-piece suit—preventing exponential compounding across 7 slots.)*
    * **`"HighestOnly"`:** Applies the single strongest equipped piece's full multiplier (`0.80x` whether wearing 1 piece or 7).
    * **`"PerPiece"`:** Applies raw per-piece multiplicative compounding for modders who explicitly opt into per-slot stacking.
  * **Elemental Equipment Condition Wear (`ConditionLossMultiplierVsElement` — Per-Item Independent):**
    * Evaluates **per equipped item** using `baseWear = Max(1, finalMagnitude / 10)` and `finalWear = Round(baseWear * item.ConditionLossMultiplier * item.ElementWearMultiplier)`. Each equipped piece degrades independently according to its own material's elemental wear sensitivity without cross-slot exponential compounding.

---

## 4. Magical / Elemental Armor Durability Routing

### 4.1 How Spell & Elemental Hits Trigger Armor Wear
In vanilla Daggerfall Unity, `FormulaHelper.ApplyConditionDamageThroughPhysicalHit` is invoked on physical melee/missile hits and `OnMonsterHit`, whereas pure spell/elemental effects (`ModifyEffectAmount` / `Damage-Health` / `Drain-Health`) do not always call `ApplyConditionDamageThroughPhysicalHit` unless a combat overhaul (such as SVA) or CSF's magic hook triggers equipment wear.
* **Active Elemental Attack Context:** When CSF's `ModifyEffectAmount` / spell impact hook evaluates an incoming hostile elemental or magical damage effect against a defender wearing custom-material armor/shields:
  1. Record a short-lived, thread-safe `ActiveDamageContext` (`ElementType`, `EffectKey`) for the current hit/tick.
  2. If `ConditionLossMultiplierVsElement` is configured on any equipped custom armor/shield piece and the effect deals hostile damage (`finalMagnitude > 0`), apply proportional durability wear scaled by `ConditionLossMultiplier * elementWearMultiplier` (or scale any wear routed through `ApplyConditionDamageThroughPhysicalHit` while `ActiveDamageContext` is active).
  3. Clear `ActiveDamageContext` immediately in `finally` so subsequent physical swings never inherit stale elemental tags.
* **SVA Compatibility Forward-Readiness:** `SvaAttackPipeline.ApplySvaEquipmentDurability` will call the exact same `CustomMaterialDefenseResolver.ResolveConditionLossMultiplier(item, weapon, elementalContext)` helper so both vanilla DFU and SVA share one single source of truth.


## 5. File & Constant Organization (Rules 4, 13 & 16)

| File Path | Responsibility |
| :--- | :--- |
| `Const/MaterialDefinitionKeys.cs` | Adds `DAMAGE_MULTIPLIER_VS_WEAPON_TYPE`, `CONDITION_LOSS_MULTIPLIER_VS_WEAPON_TYPE`, `DAMAGE_MULTIPLIER_VS_TARGET`, `ELEMENTAL_DAMAGE_MULTIPLIER`, and `CONDITION_LOSS_MULTIPLIER_VS_ELEMENT`. |
| `Materials/Models/CustomMaterialDefinition.cs` | Adds the 5 `[DefinitionField(SaveFallback = true)]` `Dictionary<string, float>` properties (`DamageMultiplierVsWeaponType`, `ConditionLossMultiplierVsWeaponType`, `DamageMultiplierVsTarget`, `ElementalDamageMultiplier`, `ConditionLossMultiplierVsElement`). |
| `Materials/Combat/CustomMaterialDefenseResolver.cs` | Adds `ResolveWeaponTypeDamageMultiplier`, `ResolveWeaponTypeConditionLossMultiplier`, `ResolveTargetDamageMultiplier`, `ResolveElementalDamageMultiplier`, and `ResolveElementalConditionLossMultiplier` using the existing 3-tier weapon-type, target, and element/effect hierarchies. |
| `Materials/Hooks/Combat/CustomMaterialFormulaHooks.cs` & `Materials/Hooks/MagicAndUi/CustomMaterialMagicHooks.cs` | Applies `DamageMultiplierVsTarget` and `DamageMultiplierVsWeaponType` in `CalculateAttackDamage`, `ElementalDamageMultiplier` in `ModifyEffectAmount`, and `ConditionLossMultiplierVsWeaponType` / `ConditionLossMultiplierVsElement` during durability wear. |
| `Docs/MaterialAPI.md` | Documents all 5 new fields in Section 2 & Section 4 tables and adds them to the exhaustive example. |

---

## 6. Exhaustive Regression Test Plan (`Suite 11` & `Suite 12`)

| Test ID | Scenario / Input | Expected Behavior |
| :--- | :--- | :--- |
| **11P.1** | `DamageMultiplierVsWeaponType` (`Blunt = 2.0f`, `Piercing = 0.5f`) + flat DR | Flat `DamageReductionVsWeaponType` applies first, then `2.0x` Blunt doubles damage and `0.5x` Piercing halves damage. |
| **11P.2** | `DamageMultiplierVsTarget` (`Undead = 1.5f`, `Animals = 0.5f`) + `DamageVsTarget` | Outgoing weapon damage adds flat `DamageVsTarget` first, then multiplies by `1.5x` vs Undead and `0.5x` vs Animals. |
| **11P.3** | `ElementalDamageMultiplier` (`Fire = 1.5f`, `Shock = 0.5f`, `Drain-Health = 0.0f`) | Specific `EffectKey` (`Drain-Health` -> `0`) takes precedence over `ElementType`; `Fire` scales `1.5x` and `Shock` scales `0.5x` after flat `ElementalDamageReduction`. |
| **12Q.1** | Live combat `ConditionLossMultiplierVsWeaponType` (`Blunt = 2.5f` vs `Slashing = 0.5f`) & breakage | Glass-like armor takes `2.5x` durability wear from Mace hits (breaking to `0` condition mid-combat) and `0.5x` wear from Longsword hits. |
| **12Q.2** | Live `ConditionLossMultiplierVsElement` (`Fire = 2.5f`, `Poison = 0.25f`) | Equipped custom armor takes `2.5x` condition wear from incoming Fire damage effects and `0.25x` wear from Poison effects. |
