# Tome of Battle & Tome of Battle Addendum — Final Compatibility Design Document

## Section 1: Mod Identities & Recommended Load Order

### 1.1 Target Mods
- **Tome of Battle**
  - **GUID:** `a166c215-0a5a-4582-8bf3-8be8df80d5e5`
  - **Title:** `"Tome of Battle"`
  - **Author:** `RedRoryOTheGlen`
  - **Scope:** Overhauls melee input/cleave, archery trajectories/draw scaling, dual-wielding (`FPSWeaponStandalone`), power attacks (`Damage == 1` scaled, `Damage == 2` deterministic), recoil/knockback feedback, and war magic projectiles (`WeaponFeaturesMissile`).
- **Tome of Battle Addendum**
  - **GUID:** `6822ca28-0f8c-4bcd-9347-50ba0a2419d6`
  - **Title:** `"Tome of Battle Addendum"`
  - **Author:** `RedRoryOTheGlen & SamTheSalmon`
  - **Scope:** Adds three custom two-handed weapon items (`1307` Crossbow, `1308` Spear, `1309` Cesti/Cestus) with gender-specific inventory icon archives (`112391` Female, `112392` Male) and first-person sprite replacements.

### 1.2 Recommended Load Order
1. `Vanilla Combat Event Handler`
2. `Weapon Widget`
3. `Tome of Battle`
4. `Tome of Battle Addendum`
5. `CustomSkillFramework`
6. Custom Skill & Material Add-On Mods

---

## Section 2: Modular File Architecture

All compatibility logic will live in dedicated modules under `Compat/` so core framework pipelines remain clean and decoupled:

- **`Const/ModCompatKeys.cs`**
  - Centralizes GUIDs (`a166c215-0a5a-4582-8bf3-8be8df80d5e5`, `6822ca28-0f8c-4bcd-9347-50ba0a2419d6`), mod titles, `SendModMessage` keys (`"onMissileHit"`, `"onSpellHit"`), scope tag constants (`"TomeOfBattleAddendum"`, `"TOBA"`), and template indices (`1307`, `1308`, `1309`).
- **`Compat/Combat/CustomTomeOfBattleCompat.cs`**
  - Detects `Tome of Battle`, inspects active `PowerAttacks` (`Enable`, `Damage`) and `ImprovedArchery` settings, reads `WeaponFeatures.Instance.LastPower`, subscribes to `"onMissileHit"` / `"onSpellHit"` to fire `EventTriggerKeys.ON_MISSILE_IMPACT`, and exposes self-test hooks.
- **`Compat/Items/CustomTomeOfBattleAddendumCompat.cs`**
  - Detects `Tome of Battle Addendum`, reads per-weapon `Enabled` toggles (`Crossbow`, `Spear`, `Knuckles`), classifies Addendum weapons (`1307`–`1309`), supplies loot/target tag keywords, and bridges modded PNG inventory tinting for archives `112391` and `112392`.

---

## Section 3: Tome of Battle (`WeaponFeatures`) Integration

### 3.1 Power Attacks (`PowerAttacks.Enable`)
- **Mode 2 (`Damage == 2` — Deterministic):**
  - Tome of Battle overrides `FormulaHelper.CalculateWeaponAttackDamage` and `FormulaHelper.CalculateHandToHandAttackDamage` to linearly interpolate between `MinDamage` and `MaxDamage` using `WeaponFeatures.Instance.LastPower`.
  - **CSF Verification (`MaterialWeaponCombatResolver.cs` & `MaterialHandToHandCombatResolver.cs`):** Both resolvers already call `FormulaHelper.CalculateWeaponAttackDamage(...)` and `FormulaHelper.CalculateHandToHandAttackDamage(...)` directly—so when `Tome of Battle` loads before CSF, deterministic Power Attack base damage automatically works for vanilla weapons, custom-material weapons, and Addendum weapons (`GetBaseDamageMin/Max()`).
- **Mode 1 (`Damage == 1` — Random Range with Scaling):**
  - Tome of Battle hooks `FormulaHelper.AdjustWeaponAttackDamage` (called inside `CalculateWeaponAttackDamage`) and scales base damage by `LastPower`.
  - **CSF Action (`MaterialWeaponCombatResolver.ComputeConfirmedWeaponHitDamage`):** When `CustomTomeOfBattleCompat.TryGetScaledPowerMultiplier(attacker, out float powerMult)` is active (`Damage == 1`), scale custom material `DamageModifier + customMatVsDmg` by `powerMult` as well so custom material bonus damage scales proportionally with Power Attack charge.
- **Accuracy Scaling (`PowerAttacks.AccuracyScaling`) & Improved Archery (`ImprovedArchery.Mode`):**
  - Tome of Battle hooks `FormulaHelper.AdjustWeaponHitChanceMod`, which `MaterialHitChanceEvaluator` already chains onto automatically when Tome of Battle loads before CSF.

### 3.2 Custom Missiles & War Magic (`WeaponFeaturesMissile`)
- When `ImprovedArchery.Mode > 0` or `WarMagic.Mode > 0`, Tome of Battle disables DFU's `DaggerfallMissile` (`missile.enabled = false`) and runs `WeaponFeaturesMissile`.
- **CSF Action:** `CustomTomeOfBattleCompat` subscribes to Tome of Battle's `"onMissileHit"` and `"onSpellHit"` `SendModMessage` events at startup and dispatches `SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_MISSILE_IMPACT, 1)` when `GameManager.Instance.PlayerEntityBehaviour` is the caster.

### 3.3 Dual Wielding (`FPSWeaponStandalone`) & VCEH Feedback Loop
- **Off-Hand Combat:** `OnOffHandHitFrame()` invokes `WeaponManager.WeaponDamage(OffHandWeapon, ...)`, passing `OffHandWeapon` directly into `CalculateAttackDamage`. `MaterialWeaponCombatResolver` and `CustomMaterialHitEffects` evaluate the passed `weapon` parameter directly, supporting distinct custom materials in main-hand and off-hand slots.
- **VCEH Feedback Loop:** Tome of Battle subscribes to `Vanilla Combat Event Handler` (`onAttackDamageCalculated` and `onSavingThrow`) for cleave parry aborts, enemy dodge/pause reactions, player knockback, and off-hand recoil. `CustomCombatEventHandlerCompat` forwards these events on custom-material hits so all Tome of Battle feedback mechanics remain active.

---

## Section 4: Tome of Battle Addendum (`WeaponFeaturesAddons`) Integration

### 4.1 Custom Weapon Template Catalog (`ItemTemplates.json`)

| Template Index | Class Name | Item Name | Hands | DFU `GetWeaponType()` | Skill Used | Damage Type & Scope Tags |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `1307` | `ItemCrossbow` | `"Crossbow"` | `Both` | `WeaponTypes.Bow` | `MissileWeapons` (`Archery`) | `Piercing`; tags: `"Crossbow"`, `"Bow"`, `"Ranged"`, `"Missile"`, `"TwoHanded"`, `"TomeOfBattleAddendum"`, `"TOBA"` |
| `1308` | `ItemSpear` | `"Spear"` | `Both` | `WeaponTypes.LongBlade` | `LongBlades` | `Piercing` (overrides `LongBlade` default `Slashing`); tags: `"Spear"`, `"Polearm"`, `"TwoHanded"`, `"TomeOfBattleAddendum"`, `"TOBA"` |
| `1309` | `ItemKnuckles` | `"Cesti"` / `"Cestus"` | `Both` | `WeaponTypes.Warhammer` | `HandToHand` | `Blunt`; tags: `"Cestus"`, `"Knuckles"`, `"Fist"`, `"HandToHand"`, `"Blunt"`, `"TomeOfBattleAddendum"`, `"TOBA"` |

### 4.2 Combat Routing for `ItemKnuckles` (`1309`) & Classification (`WeaponClassificationHelper.cs`)
- **Combat Routing (`MaterialAttackPipeline.cs`):** `ItemKnuckles` overrides `GetWeaponSkillIDAsShort()` to return `DFCareer.Skills.HandToHand` while computing base damage via `GetBaseDamageMin()`/`GetBaseDamageMax()`. Route `weapon != null` (including `ItemKnuckles`) through `MaterialWeaponCombatResolver` rather than unarmed `MaterialHandToHandCombatResolver`, preserving its `HandToHand` skill while applying custom material `DamageModifier`, `ToHitModifier`, `ApplyEffectOnHit`, `ApplyPoisonOnHit`, and `OnMaterialHit*` events.
- **Damage Type Classification (`WeaponClassificationHelper.cs`):**
  - `IsRangedWeapon` & `IsPiercingWeapon`: return `true` for `1307` (`Crossbow`).
  - `IsPiercingWeapon`: return `true` for `1308` (`Spear`), overriding `WeaponTypes.LongBlade`'s default `Slashing` classification.
  - `1309` (`Cestus` / `Knuckles`): remains `Blunt` (`IsPiercingWeapon == false`, `IsRangedWeapon == false`).

### 4.3 Naming, Modded PNG Tinting (`112391`/`112392`) & Loot Filtering
- **Display & LongName Resolution:** `ItemCrossbow`, `ItemSpear`, and `ItemKnuckles` override `LongName` using `GetWeaponMaterialName((WeaponMaterialTypes)NativeMaterialValue)`. `CustomMaterialRegistry.ApplyMaterial` and `CustomMaterialTextProviderWrapper` will resolve `"{DisplayName} Crossbow"`, `"{DisplayName} Spear"`, and `"{DisplayName} Cesti"` cleanly.
- **Modded Inventory Archives (`CustomMaterialItemTintHelper.cs` & `CustomTomeOfBattleAddendumCompat.cs`):**
  - `ResolveInventoryArchiveAndRecord` already reads `InventoryTextureArchive` (`112391` Female / `112392` Male) and `InventoryTextureRecord` (`1..3`).
  - Because `112391` and `112392` are modded PNG texture replacements rather than classic Arena2 CIF archives, `CustomTomeOfBattleAddendumCompat.TryApplyItemVisuals` will load the base modded PNG via `TextureReplacement.TryImportImage` (or `ItemHelper.GetItemImage` with `MetalTypes.Steel`), apply `MetalTintColor` / `WeaponTintColor`, and inject the resulting `ImageData` via `CustomMaterialItemTintHelper.SeedCustomImageDataForItem`.
- **Loot & Target Tag Filtering (`CustomMaterialLootHook.cs`):**
  - `ResolveItemEnumName` will check `CustomTomeOfBattleAddendumCompat.TryGetLootTagKeywords(item, out string tobaKeywords)` alongside `CustomMaterialRriCompat`.
  - `MatchesSingleTargetTag` will match `"TomeOfBattleAddendum"` / `"TOBA"` for Addendum weapons and exclude Addendum weapons from `"Vanilla"` (alongside RRI items).
  - `IsEligibleBaseItem` will verify `CustomTomeOfBattleAddendumCompat.IsAddendumWeaponEnabled(item)` so disabled Addendum weapons (`Crossbow`, `Spear`, or `Knuckles`) are never converted or spawned.


---

## Section 5: Regression Test & Documentation Plan

### 5.1 Standalone Compatibility Suite (`Suite 09 Section 9I` — `Suite09_TomeOfBattleCompatTests.cs`)
- **`9I.1` — Detection, Weapon Toggles & Null Fallback:** Verifies detection of `Tome of Battle` and `Tome of Battle Addendum`, reads `Crossbow`/`Spear`/`Knuckles` enabled flags, and verifies safe no-op fallbacks when absent.
- **`9I.2` — Power Attacks & Missile Impact Forwarding:** Verifies deterministic (`Damage == 2`) and scaled (`Damage == 1`) Power Attack math with custom materials and verifies `"onMissileHit"` / `"onSpellHit"` dispatch `OnMissileImpact`.
- **`9I.3` — Addendum Classification & Target Tag Filtering:** Verifies `1307` (`Piercing` / `Crossbow`), `1308` (`Piercing` / `Spear` overriding `LongBlade` `Slashing`), `1309` (`Blunt` / `Cestus` routed through `MaterialWeaponCombatResolver` with `HandToHand` skill), and `"TomeOfBattleAddendum"` / `"TOBA"` / `"Vanilla"` `TargetWeaponTags` filtering.
- **`9I.4` — Applying Custom Materials to Addendum Weapons (`1307`, `1308`, `1309`):** Applies a registered custom material via `CustomMaterialRegistry.ApplyMaterial` to all three Addendum weapons (using live instances when installed and simulated subclasses matching `TemplateIndex`/`GetWeaponType`/`GetWeaponSkillIDAsShort`/`LongName` when absent) and verifies:
  - `LongName` formatting (`"{DisplayName} Crossbow"` / `"Spear"` / `"Cesti"`)
  - `GetSaveData()` / `ItemData_v1` custom material persistence round-trip
  - Combat damage, `DamageVsWeaponType` (`Piercing` vs. `Slashing`), on-hit effects, and `OnMaterialHit` triggers
  - Modded inventory icon archive tinting (`112391` / `112392`, records `1..3`)

### 5.2 Live Combat Matrix & Documentation
- **Suite 12 (`12P`):** End-to-end live Player-vs-Enemy combat checks with custom-material Addendum weapons (`Crossbow`, `Spear`, `Cestus`).
- **Docs:** Update `README.md` (Recommended Load Order & Built-In Third-Party Mod Compatibility) and `TEST_GUIDE.md` (`9I` and `12P`).
