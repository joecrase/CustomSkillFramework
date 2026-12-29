# SphincterVision Attacks! (`SVA` v2.9) Compatibility Design Document

## 1. Executive Summary & Direct Pipeline Architecture

**Target Third-Party Mod:**
* **Mod Title:** `SphincterVision Attacks!` (`Combat Tweaks.dfmod`)
* **GUID:** `28faf48c-9fe1-46a9-b155-fefc71547e26`
* **Primary Assembly / Type:** `CombatTweaksMod.CombatTweaks`

**Architectural Approach — Direct Pipeline Branch (`SvaAttackPipeline`):**
`SphincterVision Attacks!` (SVA) replaces Daggerfall Unity's core `FormulaHelper` delegates in `Awake()` with monolithic, non-chaining overrides—most notably `CombatTweaks.CalculateAttackDamage`, which executes hit rolls, dodge, armor/shield absorption, critical strikes, backstabs, `SkilledPoison`, equipment durability (`svDamageEquipment`), global damage multipliers, and VCEH event firing all inside a single randomized function.

Rather than wrapping SVA from the outside and attempting post-hoc delta patches around already-rolled random numbers, CustomSkillFramework (CSF) mirrors its existing vanilla-vs-custom pipeline split:
1. **Fast Path (`!hasCustomInvolvement`):** When a swing involves **no** CSF custom materials, **no** custom weapon skills, and **no** neutralized placeholder career skills (`CharacterCreationStaging.HasAnyPlaceholderSkills`), CSF delegates **100% directly** to `CombatTweaks.CalculateAttackDamage(...)` untouched.
2. **Custom Pipeline (`SvaAttackPipeline.CalculateAttackDamage`):** Whenever **any** custom material, custom weapon skill, or neutralized placeholder career skill is involved—across **Player -> Enemy**, **Enemy -> Player**, and **Enemy -> Enemy** combat—CSF executes a single-pass `SvaAttackPipeline` that mirrors `CombatTweaks.CalculateAttackDamage` step-by-step, reusing SVA's own `public static` helper delegates (`svCalculateStruckBodyPart`, `svCalculateAdrenalineRushToHit`, `svCalculateStatsToHit`, `svCalculateAdjustmentsToHit`, `CalculateHandToHandMinDamage`, `CalculateHandToHandMaxDamage`, `GetBonusOrPenaltyByEnemyType`, `svCalculateBackstabChance`, `svCalculateBackstabDamage`, `svInflictPoison`, `IsRingOfNamira`) while substituting CSF's custom-material, custom-armor/shield, custom-skill, durability, and poison resolvers natively in place.

**Design Invariants:**
* **Zero Vanilla Impact:** When `SvaCompatBridge.IsActive == false`, zero SVA code runs.
* **Strict Compat Encapsulation:** All SVA-specific reflection, math, durability, poison, skill-baseline, and VCEH logic must be strictly self-contained inside dedicated compatibility files (`Materials/Compat/SvaReflectionCache.cs`, `Materials/Compat/SvaAttackPipeline.cs`, `Materials/Compat/SvaCompatBridge.cs`). Existing core CSF files (`CustomMaterialFormulaHooks.cs`, `CustomMaterialDefenseResolver.cs`, etc.) must **never** contain inline SVA branches or SVA formulas—only a single clean guard/delegation call (`if (SvaCompatBridge.IsActive && SvaCompatBridge.HasCustomInvolvement(...)) return SvaCompatBridge.CalculateAttackDamage(...);`).
* **Zero Per-Swing Reflection Allocation:** All `CombatTweaks` fields and `public static` helper delegates are cached once on startup/load.
* **Single Source of Truth:** All SVA identifiers and reflection field names live in `Const/ModCompatKeys.cs`.


---

## 2. Detection, Reflection Cache & Fast-Path Routing

### 2.1 Cached Settings & Helper Delegates (`Materials/Compat/SvaReflectionCache.cs`)
On `StartGameBehaviour.OnNewGame` and `SaveLoadManager.OnLoad` (and lazily on first combat evaluation):
1. Query `ModManager.Instance.GetModFromGUID(ModCompatKeys.SVA_MOD_GUID)` (`"28faf48c-9fe1-46a9-b155-fefc71547e26"`), with fallback title `"SphincterVision Attacks!"`.
2. Cache `FieldInfo` handles for SVA's live settings (`playerDamage`, `enemyDamage`, `enemySkill`, `materialsAccuracy`, `alwaysHit`, `maxDmgCrit`, `monsterCriticals`, `skilledPoison`, `enemyExpansion`, `combatHandler`, `Instance`, `OnAttackDamageCalculated`) and bind strongly-typed delegates (`Delegate.CreateDelegate`) to SVA's `public static` sub-helpers.

### 2.2 Load-Order Chaining & Involvement Gate (`hasCustomInvolvement`)
* **Load-Order Independence:** CSF re-verifies `FormulaHelper`'s active `CalculateAttackDamage`, `GetMeleeWeaponAnimTime`, and `GetBowCooldownTime` delegates during `OnNewGame` and `OnLoad` (after all mods finish `Awake()`) so CSF's router always wraps SVA regardless of `.dfmod` load order.
* **Fast-Path vs. `SvaAttackPipeline` Gate (`hasCustomInvolvement`):**
  * Returns `true` if **any** of the following hold:
    1. Attacker's `weapon` has a CSF custom material or custom weapon skill.
    2. Defender has any equipped armor or shield with a CSF custom material.
    3. Attacker or defender is `PlayerEntity` and has any neutralized placeholder career skill (`CharacterCreationStaging.IsPlaceholderSkill`) or active custom combat skill.
  * Otherwise returns `false` and invokes SVA's `CombatTweaks.CalculateAttackDamage` directly.

---

## 3. Weapon Offense, Accuracy, `MinMetalToHit`, Silver & Spriggan Parity

### 3.1 Inverted Material Accuracy Curve (`SvaToHitModifier`)
Inside `SvaAttackPipeline`, weapon material to-hit uses SVA's exact formula:
```text
svaToHit = (materialDamageMod - 1) * -2
if (svaToHit == 4) svaToHit = 5;   // Iron (+1 dmg -> +5 to-hit)
if (svaMaterialsAccuracy && svaToHit < 0) svaToHit = 0;
```
* **Vanilla SVA Curve:** Iron `+5`, Steel/Silver `+2`, Elven `0`, Dwarven `-2`, Mithril/Adamantium `-4`, Ebony `-6`, Orcish `-8`, Daedric `-10` (negative values allowed by default; clamped to `0` only when SVA's `MaterialsAccuracy == true`).
* **Schema Override (`SvaToHitModifier`):** Optional `int? SvaToHitModifier = null` (`[DefinitionField(SaveFallback = true)]`) on `CustomMaterialDefinition` overrides the derived value when specified.
* **Custom Material Target Matchers:** Also evaluates CSF's `CustomMaterialTargetMatcher` accuracy/damage modifiers for the target's creature group (`Undead`, `Daedra`, `Humanoid`, `Animals`, etc.).

### 3.2 Weapon Damage Roll, Enemy Weapon Retention, Crit & Backstab
* **Single-Pass Damage Roll:** `def.DamageModifier` is added directly inside the weapon damage roll (matching `svCalculateWeaponAttackDamage` line 811) **before** Backstab (`2x`, or `3x` for Short Blades) and Critical Strike (`Floor(dmg * (critDmgMod / 100 + 1))`), so custom weapon material damage scales natively on backstabs and critical hits.
* **Enemy Weapon Threshold:** Includes `def.DamageModifier` in SVA's enemy weapon check (`(MinDamage + MaxDamage + DamageModifier + attackerLevelSkill / 20) / 2`) so high-level enemies retain strong custom-material weapons instead of discarding them for unarmed attacks.
* **Monster Multi-Attack Branch (`weapon == null`):** When a non-class monster attacks a defender wearing custom-material armor or holding a custom-material shield, `SvaAttackPipeline` executes SVA's exact 3-attack monster loop (`MinDamage`/`MaxDamage` 1–3 with `50 - 10 * (Reflexes - 2)` roll, `FormulaHelper.OnMonsterHit` durability scaling, crit multiplier, and `GetBonusOrPenaltyByEnemyType`) before applying custom armor/shield absorption.


### 3.3 `MinMetalToHit`, Silver Tag & Spriggan Parity
* **`MinMetalToHit` Penalty:** Evaluates `(int)effectiveTier < (int)target.MinMetalToHit` (using `def.EquivalentTier` for custom materials) and applies SVA's exact penalty (`dmg = Max(0, dmg / 2 - ((int)target.MinMetalToHit - (int)effectiveTier) * 3)`) with `materialIneffective` popup for the player.
* **`"Silver"` Tag Parity:** Custom weapons tagged `"Silver"` (or `EquivalentTier == Silver`) deal `+3` bonus damage vs. Undead (`EnemyGroups.Undead`), Werewolves/Wereboars (`CareerIndex == 9 || 14`), and Vampire/Lycanthrope players, and bypass Skeletal Warrior (`CareerIndex == 15`) / Skeletal Soldier (`ID == 266`) half-damage. Custom armor/shields tagged `"Silver"` apply `silverArmorMod = 6` / `silverShieldMod = 3` and `-30` attacker hit penalty vs. Undead/Werebeasts.
* **Spriggan Resistance & Axe Exemption (`CareerIndex == 2`):** Divides weapon damage by `3` against Spriggans unless the weapon is an Axe (`skillID == 31` or `"Axe"` category tag).

---

## 4. Armor Absorption, Dodge Weight Penalties, Shields & Swing Speed

### 4.1 Custom Armor Absorption (`Half AR` to `Full AR`) & Exact Line-386 Math
* `SvaAttackPipeline` rolls `struckBodyPart = svCalculateStruckBodyPart()` once and inspects `target.ItemEquipTable.GetItem(GetEquipSlotForBodyPart((BodyParts)struckBodyPart))`:
  * **Custom Armor:** Resolves slot-scaled AR via `CustomMaterialRriCompat.ResolveEffectiveArmorRating(item, def.ArmorRating)` and adds it to `armorDmgMod` (quartered `armorDmgMod /= 4` if attacker weapon is `BluntWeapons` `skillID == 32`), plus CSF's `FlatDamageReduction` and `DamageReductionVsWeaponType`.
  * **Exact Line-386 Formula:** Applies `armorDmgMod += Clamp(target.Stats.LiveEndurance / 10 - 5, -5, 5); num -= armorDmgMod; num *= 1 - armorTypeMod / 10;` (flooring to `1` if `num < 0` after mitigation).

### 4.2 Armor Weight Class, Base Hit Threshold & Dodge Scaling
* **Forbidden Armor Traits (`Career.ForbiddenArmors`):** Applies SVA's exact dodge divisors (`4.0` none, `2.0` Plate, `1.25` Plate+Chain, `1.0` All).
* **Equipped Armor Class (`armorTypeMod` & Hit Threshold):** Resolves custom armor weight class from `VisualArmorTypes` rather than `NativeMaterialValue >= 512`:
  * **Vanilla / Non-R&RI Custom Armors:**
    * `Leather` / `Fur` / `Hide` -> `armorTypeMod = 1` (`0.9375f` dodge retention, `baseHit = 85`).
    * `Chain` / `Mail` -> `armorTypeMod = 2` (`0.8125f` dodge retention, `baseHit = 70`).
    * `Plate` / `Brigandine` -> `armorTypeMod = 3` (`0.5f` dodge retention, `baseHit = 55`).
  * **Roleplay & Realism Items (`515`–`526`) Rule:** Preserves SVA's documented rule treating metal-backed R&RI armors (`515`–`526`) as `Plate` (`armorTypeMod = 3`, `baseHit = 55`) unless explicitly given a non-metal `Leather` silhouette.

### 4.3 Custom Shields, Swing Speed & Future Optional Add-Ons
* **Shield Absorption:** When `LeftHand` holds a shield covering `struckBodyPart`, maps `def.ShieldArmorRating` (when `!= 0`) or `def.EquivalentTier` (`Iron` -> `+1` .. `Daedric` -> `+10`) into `armorDmgMod` (`Random.Range(armorDmgMod / 2, armorDmgMod + 1)`).
* **Swing Speed (`GetMeleeWeaponAnimTime` / `GetBowCooldownTime`):** Fast-paths directly to SVA unless `player` holds a custom shield outside templates `109..112` or wields a `"Blunt"` custom weapon skill, in which case SVA's exact swing-speed formula runs with that shield/weapon category mapped.
* **Deferred Optional Add-Ons (`Improved Shields` & `Short Bow`):** Support for SVA's optional `Improved Shields` multi-slot coverage/AR file and `Short Bow` (`2–14`) file is explicitly deferred to a follow-up milestone after base SVA v2.9 compatibility is implemented and verified.


## 5. Direct Pipeline Durability (5.1), Poison (5.2), Multipliers & VCEH Sync

### 5.1 Direct Equipment Durability (`ApplySvaEquipmentDurability`)
Rather than snapshotting pre- and post-swing condition around SVA, `SvaAttackPipeline` executes `ApplySvaEquipmentDurability` directly in place of `svDamageEquipment`:
* **Weapon Wear:** Computes SVA's exact base wear (`unmodifiedDmg / 10` for melee, `/ 1.5f` for Short Blades, `1` for Bows, `20%` chance of `1` when `< 1`), **multiplied by the weapon material's `ConditionLossMultiplier`** (`0.0f` = indestructible Eternal item, `1.4f` = brittle Glass wear), and applies `item.LowerCondition(...)` (respecting `IsEnchanted` and `PlayerEntity.Items` breakage).
* **Shield vs. Struck Armor Wear:** Applies SVA's exact priority rule (if `LeftHand` shield covers `struckBodyPart`, shield takes `damage * 4`; otherwise struck armor takes `damage * 2`, or clothing takes `damage`), **multiplied by the shield/armor material's `ConditionLossMultiplier`**.

### 5.2 Direct Poison & On-Hit Effects (`EvaluateSvaAndMaterialPoison`)
`SvaAttackPipeline` executes `EvaluateSvaAndMaterialPoison` directly in place of SVA's poison block:
* **Applied Blade Poison (`weapon.poisonType != Poisons.None`):**
  * When `SvaReflectionCache.SkilledPoison == true`: runs SVA's exact `SkilledPoison` roll (`20% + Backstabbing / 4` using `PlaceholderSkillNeutralizer.GetOriginalPlaceholderBaseValue` if neutralized + `CalculateSkillBonus(19)`, `2x` Short Blade, `0.5x` 2H/Blunt, forbidden shield bonuses, `AGI`/`LUC` bonuses, `50%` chance to `TallySkill(Backstabbing, 1)` on success, or `25%` chance to clear `weapon.poisonType = Poisons.None` on failure) and inflicts via SVA's `svInflictPoison` delegate.
  * When `SvaReflectionCache.SkilledPoison == false`: inflicts `weapon.poisonType` via `svInflictPoison` and clears `weapon.poisonType = Poisons.None`.
* **Material-Innate `OnHitPoison` & `OnHit` Effects:** Evaluates CSF's `CustomMaterialHitEffects` pipeline independently, without clearing `weapon.poisonType` and without gating behind `SkilledPoison`.

### 5.3 Global Damage Multipliers, `AlwaysHit` & VCEH Single-Broadcast Sync
* **Global Multipliers & `AlwaysHit`:** Applies `playerDamage` (if `attacker == playerEntity`) or `enemyDamage` (`0.3x`–`3.0x`) once at the end of `SvaAttackPipeline`, and enforces `if (svaAlwaysHit && dmg < 1) dmg = 1;`.
* **Single VCEH Broadcast:** Fires `CombatTweaks.Instance.OnAttackDamageCalculated(attacker, target, weapon, struckBodyPart, dmg)` **once** at the end of `SvaAttackPipeline` with the exact final damage—so **Vanilla Combat Event Handler (VCEH)** and **SphincterVision Messages for your Eyes** receive the exact damage dealt with zero duplicate events.

---

## 6. Custom Skills & Neutralized Career Slots

### 6.1 Post-Creation Placeholder Lifecycle (`PlaceholderSkillNeutralizer`)
In CSF, when a custom class assigns a custom skill to one of the 12 `DFCareer` slots, `PlaceholderSkillNeutralizer` keeps a safe unused vanilla `DFCareer.Skills` entry in `player.Career` (preventing external mods from indexing `SkillUses[-1]`), caches its pre-neutralization vanilla misc value in `PlaceholderSkillNeutralizer.GetOriginalPlaceholderBaseValue(skill)`, and zeroes `skillsArray[(int)skill] = 0` during gameplay so the player does not receive free Primary/Major/Minor starting points in an unselected vanilla skill.

### 6.2 Three-Rule Parity Guarantee for Replaced Career Slots
Inside `SvaAttackPipeline`, skill resolution enforces complete parity as if CSF were absent:
1. **True Un-Neutralized Vanilla Baseline (Never `0`):**
   * Whenever `CharacterCreationStaging.IsPlaceholderSkill(skill)` is `true` for a vanilla skill (`Dodging`, `CriticalStrike`, `Backstabbing`, or weapon skills `28..33`), `SvaAttackPipeline` reads `PlaceholderSkillNeutralizer.GetOriginalPlaceholderBaseValue(skill)` (never `0`) and treats its career multiplier as **Misc (`1.0x`)** rather than `Primary` (`1.3x`) / `Major` (`1.2x`) / `Minor` (`1.1x`), because the career slot belongs to the custom skill.
2. **Active Custom Weapon Skills (Queue #10):**
   * When the player swings a weapon governed by a CSF **Custom Weapon Skill**, `SvaAttackPipeline` reads `CustomSkillModifierSystem.GetLiveSkillLevel(customSkillId)` with the custom skill's actual career tier (`Primary = 1.3x`, `Major = 1.2x`, `Minor = 1.1x`, `Misc = 1.0x`) and maps its weapon category traits (`ShortBlade`, `Blunt`, `TwoHanded`, `Bow`, `Axe`) onto SVA's `skillID` rules (`28`, `31`, `32`, `33`).
3. **Combat Prowess (`num9`, Top-6 Weapon Skill Cap):**
   * Sums the 6 vanilla weapon skills (`28..33`) using their **true un-neutralized values** (`GetOriginalPlaceholderBaseValue` for placeholders) and real vanilla career tiers, plus any registered **Custom Weapon Skills** with their custom career tiers, **capped at the top 6 weapon skills** so installing extra custom weapon skill mods cannot inflate Combat Prowess beyond a vanilla character's 6-skill ceiling.


## 7. File & Constant Organization (Rules 4, 13 & 16)

### 7.1 Self-Contained Compatibility Boundary
All SVA compatibility logic is isolated inside `Compat/SVA/` so core CSF combat, material, and UI files stay clean, readable, and free of third-party sprawl:
* Core CSF files (`CustomMaterialFormulaHooks.cs`, `CustomSkillFrameworkMod.cs`) only perform a **single-line delegation call** into `SvaCompatBridge` when `SvaCompatBridge.IsActive` is `true`.
* No SVA field names, SVA formulas, or SVA state flags may leak into core CSF resolvers (`MaterialAttackPipeline.cs`, `CustomMaterialDefenseResolver.cs`, `CustomMaterialItemApplier.cs`, etc.).


All new files follow CSF's single-responsibility subfolder structure and `CustomSkillFramework.dfmod.json` manifest rules:

| File Path | Responsibility |
| :--- | :--- |
| `Const/ModCompatKeys.cs` | Adds `SVA_MOD_GUID`, `SVA_MOD_TITLE`, `SVA_COMBAT_TWEAKS_TYPE`, and cached field/method name constants (`SVA_FIELD_PLAYER_DAMAGE`, `SVA_FIELD_ENEMY_DAMAGE`, `SVA_FIELD_MATERIALS_ACCURACY`, `SVA_FIELD_ALWAYS_HIT`, `SVA_FIELD_SKILLED_POISON`, etc.). |
| `Const/MaterialDefinitionKeys.cs` | Adds `SVA_TO_HIT_MODIFIER = "SvaToHitModifier"`. |
| `Materials/Models/CustomMaterialDefinition.cs` | Adds `[DefinitionField(SaveFallback = true)] public int? SvaToHitModifier = null;`. |
| `Materials/Compat/SvaReflectionCache.cs` | Detects SVA (`GUID` / title), caches `FieldInfo` handles and `Delegate.CreateDelegate` bindings to SVA's `public static` sub-helpers once on startup/load. |
| `Materials/Compat/SvaAttackPipeline.cs` | Implements the direct custom-involvement `CalculateAttackDamage` pipeline (`Player -> Enemy`, `Enemy -> Player`, `Enemy -> Enemy`), including inverted accuracy, `MinMetalToHit`, `"Silver"` & Spriggan parity, custom armor/shield absorption & dodge classification, direct durability (`ConditionLossMultiplier`), direct `SkilledPoison` + `OnHitPoison`, `PlayerDamage`/`EnemyDamage` + `AlwaysHit`, neutralized placeholder baseline resolution, and single VCEH event firing. |
| `Materials/Hooks/MagicAndUi/CustomMaterialFormulaHooks.cs` | Routes `CalculateAttackDamage` (and `GetMeleeWeaponAnimTime` / `GetBowCooldownTime` when custom shields/blunt weapon skills are active) through `SvaAttackPipeline` when `SvaReflectionCache.IsActive` and custom involvement holds; fast-paths pure vanilla combat straight to SVA. |
| `Debug/Tests/Suite15/Suite15_SvaCompatTests.cs` | Dedicated automated regression suite (`15A`–`15H`) wired into `CustomSkillTestRunner.cs` and documented in `TEST_GUIDE.md` and `MaterialAPI.md`. |


---

## 8. Exhaustive Regression Test Plan (`Suite 15` — Rule 1 & Rule 5)

Every check in `Suite15_SvaCompatTests.cs` will emit permanent, itemized `[15X.Y-Diag]` warnings on failure and test both live SVA presence (when installed) and simulated SVA state/formulas (so all checks run deterministically in CI/dev even if SVA is toggled off):

| Test ID | Scenario / Input | Expected Behavior |
| :--- | :--- | :--- |
| **15A.1** | SVA absent (`IsActive == false`) & pure-vanilla fast path | Zero SVA pipeline overhead when SVA is absent; pure vanilla gear + no placeholder skills routes directly to SVA's `CalculateAttackDamage`. |
| **15B.1** | Load-order delegate chaining (`OnNewGame` / `OnLoad`) | Even if a third-party `CalculateAttackDamage` override overwrites `Awake()`, `EnsureSvaDelegateChained()` re-wraps it cleanly without duplicate chaining. |
| **15C.1** | Inverted material accuracy (`MaterialsAccuracy = false` vs `true`) & `SvaToHitModifier` | `DamageModifier = 1` -> `+5`; `DamageModifier = 5` -> `-8` when `MaterialsAccuracy = false`, clamped to `0` when `MaterialsAccuracy = true`; explicit `SvaToHitModifier` overrides default curve. |
| **15D.1** | `MinMetalToHit` penalty on low-tier custom material | Custom weapon with `EquivalentTier = Iron` (`1`) vs `MinMetalToHit = Mithril` (`5`) receives SVA's exact material-ineffective damage reduction instead of bypassing via `nativeMaterialValue >= 1001`. |
| **15E.1** | `"Silver"` tag & Spriggan Axe exemption parity | Custom material with `Tags = ["Silver"]` gains `+3` weapon damage vs Undead/Werebeasts, bypasses Skeletal Warrior/Soldier half-damage, and applies `silverArmorMod` / `silverShieldMod`; custom Axes deal full damage to Spriggans (`CareerIndex == 2`) while non-axes divide by `3`. |
| **15F.1** | Custom armor absorption & `Leather`/`Chain`/`Plate` dodge classification | Custom `Leather` armor applies `armorTypeMod = 1` (`90%` dodge, `85` base hit) + AR absorption; custom `Plate` applies `armorTypeMod = 3` (`50%` dodge, `55` base hit); R&RI `515`–`526` preserves SVA's Plate rule. |
| **15F.2** | Custom shield absorption, swing speed & `Improved Shields` detection | Custom shield applies `ShieldArmorRating` / `EquivalentTier` absorption on protected body parts, applies shield swing-time penalty, and auto-scales when `Improved Shields` coverage (`2..5` parts) is active. |
| **15G.1** | Direct `ApplySvaEquipmentDurability` (`ConditionLossMultiplier`) | Custom armor/weapon with `ConditionLossMultiplier = 0.0f` loses `0` condition; `1.4f` loses `1.4x` SVA's durability wear (`damage * 2` armor, `damage * 4` shield, `unmodifiedDmg / 10` melee). |
| **15H.1** | `PlayerDamage`/`EnemyDamage`, `AlwaysHit`, `SkilledPoison` & neutralized placeholder skills | Final damage scales by `PlayerDamage`/`EnemyDamage`; `AlwaysHit` enforces `>= 1` damage; material `OnHitPoison` runs independently of `weapon.poisonType`/`SkilledPoison`; neutralized placeholder skills (`Dodging`, `CriticalStrike`, `Backstabbing`) use `GetOriginalPlaceholderBaseValue` (`!= 0`) with `1.0x` Misc tier; VCEH fires once with final damage. |


## Theoretical Combat Reference Matrix (SVA v2.9 + CSF)

*Baseline assumptions: Level 10 character, `STR = 60` (`+2` dmg mod, `+1` on 1H), `AGI = 60` (`+2` hit mod), `END = 50` (`0` shirk), `Weapon Skill = 60%` Primary (`1.3x` -> `78`), `Dodging = 50%` Misc (`1.0x`), `PlayerDamage = 1.0x`, `MaterialsAccuracy = false`.*

### A. Weapon To-Hit & Damage (Longsword `2d8` (`2–16`), 1-Handed)

| Material | Source | Vanilla DFU To-Hit / Dmg | SVA To-Hit Bonus | SVA Final Damage Range | Special SVA + CSF Rules |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Iron** | Vanilla | `+10` hit / `+1` dmg | **`+5` hit** | `4–18` (`+1` mat, `+1` 1H STR, `+1` skill) | Baseline early-game accuracy tier |
| **Steel / Silver** | Vanilla | `+20` hit / `+2` dmg | **`+2` hit** | `5–19` (`+2` mat) | Silver: `+3` vs Undead/Werebeasts; bypasses Skeleton `1/2` dmg |
| **Custom Low-Tier** (`DamageModifier = 1`, `EquivalentTier = Iron`) | Custom | `+10` hit / `+1` dmg | **`+5` hit** | `4–18` (`+1` mat) | Halved & penalized `-3 * (MinMetal - 1)` vs Silver+ targets |
| **Custom Silver Alloy** (`DamageModifier = 2`, `Tags = ["Silver"]`) | Custom | `+20` hit / `+2` dmg | **`+2` hit** | `5–19` (`+2` mat) | `+3` vs Undead/Werebeasts; bypasses Skeleton `1/2` dmg |
| **Ebony** | Vanilla | `+40` hit / `+4` dmg | **`-6` hit** | `7–21` (`+4` mat) | High damage, accuracy penalty (`0` if `MaterialsAccuracy = true`) |
| **Glass (`GlassMaterialMod`)** (`DamageModifier = 5`, `EquivalentTier = Orcish`, `SvaToHitModifier = null`) | **Standalone Mod** | `+50` hit / `+5` dmg | **`-8` hit** (`0` if `MaterialsAccuracy = true`) | **`8–22`** (`+5` mat, multiplied on Crit & Backstab) | `0.55x` weight, `0.65x` HP, `1.4x` brittle wear (`unmodifiedDmg / 10 * 1.4`) |
| **Daedric** | Vanilla | `+60` hit / `+6` dmg | **`-10` hit** | `9–23` (`+6` mat) | Highest vanilla damage & accuracy penalty |

---

### B. Armor Absorption & Dodge Retention (Chest Hit on Full Suit)

| Armor Type / Material | Source | Paperdoll AC | SVA Base Hit Threshold (`baseHit - 50`) | Dodge Retention (`svCalculateSkillsToHit`) | Damage Absorption (`armorDmgMod` Roll) |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Unarmored** | Vanilla | `0` | `+50` (`100 - 50`) | `100%` (`Dodging / 4`) | `0` |
| **Vanilla Leather** (`AR = 3`) | Vanilla | `3` | `+35` (`85 - 50`) | `93.75%` (`~90%`) | `1–3` (`Random(3/2, 4)`) |
| **Custom Leather Material** (`AR = 6`, `VisualArmorTypes = ["Leather"]`) | Custom | `6` | **`+35`** (`85 - 50`) | **`93.75%`** (`armorTypeMod = 1`) | **`3–6`** (`Random(6/2, 7)`) |
| **Vanilla Chain** (`AR = 6`) | Vanilla | `6` | `+20` (`70 - 50`) | `81.25%` (`~80%`) | `3–6` (`Random(6/2, 7)`) |
| **Custom Chain / Mail Material** (`AR = 10`, `VisualArmorTypes = ["Chain"]`) | Custom | `10` | **`+20`** (`70 - 50`) | **`81.25%`** (`armorTypeMod = 2`) | **`5–10`** (`Random(10/2, 11)`) |
| **Vanilla Ebony Plate** (`AR = 15`) | Vanilla | `15` | `+5` (`55 - 50`) | `50.0%` (`armorTypeMod = 3`) | `7–15` (`Random(15/2, 16)`) |
| **Glass Plate (`GlassMaterialMod`)** (`AR = 18`, `VisualArmorTypes = ["Plate:2", "Brigandine:RRI"]`) | **Standalone Mod** | **`18`** | **`+5`** (`55 - 50`) | **`50.0%`** (`armorTypeMod = 3`) | **`9–18`** (`Random(18/2, 19)`; quartered to `2–4` vs Blunt; `+3` extra dmg taken from Blunt `-3` DR, `-2` vs Slashing/Piercing) |
| **Vanilla Daedric Plate** (`AR = 21`) | Vanilla | `21` | `+5` (`55 - 50`) | `50.0%` (`armorTypeMod = 3`) | `10–21` (`Random(21/2, 22)`) |

---

### C. Shield Absorption & Paperdoll AC (Kite Shield on Covered Slots)

| Shield Material | Source | Paperdoll Covered-Slot AC | SVA Enemy Hit Penalty (`num4`) | Shield Damage Absorption (`num5` Roll) |
| :--- | :--- | :--- | :--- | :--- |
| **Vanilla Iron Kite Shield** | Vanilla | `Body Armor + 3` | `-10` to enemy hit | `+1` (`Iron`) |
| **Vanilla Daedric Kite Shield** | Vanilla | `Body Armor + 3` | `-10` to enemy hit | `+5..+10` (`Random(10/2, 11)`) |
| **Glass Kite Shield (`GlassMaterialMod`)** (`ShieldArmorRating = 0`, `EquivalentTier = Orcish`) | **Standalone Mod** | **`Body Armor + 3`** (`18 + 3 = 21`) | `-10` to enemy hit | **`+4..+8`** (`Orcish` tier `8` -> `Random(8/2, 9)`); `4x` dmg * `1.4x` brittle wear on shield hits |
| **Custom Shield (`ShieldArmorRating = 4`)** | Custom | `Body Armor + 7` (`+3` base `+ 4`) | `-10` to enemy hit | **`+2..+4`** (`Random(4/2, 5)`) |
