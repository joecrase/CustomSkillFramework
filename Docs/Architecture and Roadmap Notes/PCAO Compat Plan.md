# Physical Combat and Armor Overhaul (`PCAO v1.44`) — Compatibility Design & Architecture

## 1. Mod Overview & Detection Details
* **Mod Title:** `PhysicalCombatAndArmorOverhaul`
* **GUID:** `5a0317fc-6006-44f3-b269-09c77398ca70`
* **Entry Class:** `PhysicalCombatAndArmorOverhaul.PhysicalCombatAndArmorOverhaul`
* **Dependencies:** `Vanilla Combat Event Handler` (`fb086c76-38e7-4d83-91dc-f29e6f1bb17e`, required), `RoleplayRealism` (optional), `Meaner Monsters` (optional).
* **Configurable Module Flags (`modsettings.json` -> `[Modules]`):**
  * `equipmentDamageEnhanced`: Overrides `DamageEquipment`.
  * `fadingEnchantedItems`: Destroys enchanted player items broken in physical combat (requires `equipmentDamageEnhanced`).
  * `fixedStrengthDamageModifier`: Overrides `DamageModifier` to `Floor((Strength - 50) / 10)`.
  * `armorHitFormulaRedone`: Overrides `CalculateAttackDamage` and 14 combat sub-formulas.
  * `criticalStrikesIncreaseDamage`: Multiplies damage on Critical Strike (requires `armorHitFormulaRedone`).
  * `conditionBasedEffectiveness`: Scales weapon/armor performance by `ConditionPercentage` (requires `armorHitFormulaRedone`).
  * `softMaterialRequirements`: Scales damage smoothly below `MinMetalToHit` instead of `0` damage (requires `armorHitFormulaRedone`).
  * `archeryModuleCheck`: Auto-enabled when `RoleplayRealism` has `advancedArchery` active; overrides `AdjustWeaponHitChanceMod` & `AdjustWeaponAttackDamage`.

---

## 2. PCAO Hit-Chance Formula (Direct-Pipe Parity)
When `armorHitFormulaRedone` is active, `PcaoAttackPipeline` executes PCAO's exact 7-term hit formula clamped to **`[3, 97]`**, delegating directly to PCAO's own sub-functions:

`HitChance = SkillTerm + WeaponToHit + ArmorToHit + StatsDiff + SkillsDiff + Adjustments + AttackerMods`

| Formula Component | PCAO Calculation | Direct-Pipe Handling (`PcaoAttackPipeline`) |
| :--- | :--- | :--- |
| **1. Skill & Stance Term** | `Ceil(Skill * 1.5)` (player) or `Skill` (enemy) + `SwingToHit` + `ProficiencyToHit` + `RacialToHit` + `Backstab` + `CritHit` | Calls PCAO's `CalculateSwingModifiers`, `CalculateProficiencyModifiers`, `CalculateRacialModifiers`, `CalculateBackstabChance`, and `CriticalStrikeHandler` directly (preserving neutralized placeholder career skill multipliers). |
| **2. Weapon To-Hit** | `weapon.GetWeaponMaterialModifier() * 2 + 2` (`+2..+14`) + `AdjustWeaponHitChanceMod` | Calls PCAO's `CalculateWeaponToHit` for vanilla weapons; substitutes `weaponMat.SvaToHitModifier ?? (weaponMat.DamageModifier * 2 + 2)` + `ToHitVsTarget` for custom weapons, then runs `AdjustWeaponHitChanceMod`. |
| **3. Defender Armor / Evade** | **Player:** `100 - IncreasedArmorValueModifier - DecreasedArmorValueModifier`<br>**EnemyClass:** `60`<br>**Monster:** `target.ArmorValues[struckBodyPart]` | Calls PCAO's `CalculateArmorToHit` directly, then adds `CustomDef.TotalToHitMod` (`DefenseToHitVsTarget`). |
| **4. Stat Diffs** | `(AtkLuck - DefLuck)/10 + (AtkAgi - DefAgi)/4 + (AtkSpd - DefSpd)/8 - Round((DefLuck - 50)/10)` | Calls PCAO's `CalculateStatDiffsToHit` directly (`100%` identical). |
| **5. Skills Diff** | `-(DefDodging / 2)` + legacy CS roll if `criticalStrikesIncreaseDamage = false` | Calls PCAO's `CalculateSkillsToHit` directly (`100%` identical). |
| **6. Adjustments & Adrenaline** | `-50` (player/class) or `0` (monster) `- BiographyAvoidHitMod` + `AdrenalineRush` | Calls PCAO's `CalculateAdjustmentsToHit` and `CalculateAdrenalineRushToHit` directly (`100%` identical). |

---

## 3. PCAO Damage, Mitigation & Durability Stages (Direct-Pipe Parity)

| Stage | PCAO Formula | Direct-Pipe Handling (`PcaoAttackPipeline` / `PcaoAttackPostProcessor`) |
| :--- | :--- | :--- |
| **1. Base Roll & Strength** | `Random(MinDmg, MaxDmg + 1)` + `SwingDmg` + `ProfDmg` + `RacialDmg` + `2× STR` (2H non-bow) / `1× STR` (1H/bow) + `MaterialDmgMod` + `EnemyTypeBonus` + `AdjustWeaponAttackDamage` | Executes PCAO's exact roll, substituting `weaponMat.DamageModifier + DamageVsTarget`, `DamageMultiplierVsTarget`, and `IsSilverTierOrTag` (`2×` vs. Skeleton `15` & Undead `9, 14, 18, 19, 23, 28`). |
| **2. Backstab & Crit Multipliers** | `CalculateBackstabDamage` (`3×`) + `Round(dmg × (1 + (CS / 5) × 0.05 or 0.025))` | Calls PCAO's `CalculateBackstabDamage` and exact `criticalStrikesIncreaseDamage` multiplier (`100%` identical). |
| **3. Soft Material Requirements** | If `MinMetalToHit > weaponTier`: `Round(dmg × (1 - Min((reqTier - wepTier) × 0.2, 0.9)))` (`softMaterialRequirements = true`) or `0` (`false`) | Evaluates `CanHitTargets` first; otherwise feeds `(int)weaponMat.EquivalentTier` into PCAO's exact soft-requirement formula. |
| **4. Weapon Condition** | `AlterDamageBasedOnWepCondition(damage, bluntWep, weapon)` (`1.3×..0.25×` bladed, `1.1×..0.50×` blunt) | Calls PCAO's `AlterDamageBasedOnWepCondition` directly (`100%` identical). |
| **5. Equipment Wear (`DamageEquipment`)** | `DamageEquipment` (`EqualizeMaterialConditions`, `ArmorMaterialModifierFinder`, blunt weight, `fadingEnchantedItems`) | Uses PCAO's exact hardness/weight wear formulas, substituting custom material tier (`1..8`), scaling by `ConditionLossMultiplier`, and running `ForceSyncEquippedMaterials` if broken (`<= 0`). |
| **6. Armor / Shield % Mitigation** | `ShieldBlockChanceCalculation` -> `CompareShieldToUnderArmor` -> `PercentageReductionCalculation*` + `AlterArmorReducBasedOnItemCondition` + `natRes` (`±20%`) | Calls PCAO's `ShieldBlockChanceCalculation` and `PercentageReductionCalculation*` directly using mapped custom armor/shield tier (`1..10`), then applies CSF flat `DamageReduction`, `DamageMultiplier`, and `DamageMultiplierVsWeaponType`. |
| **7. Post-Hit & Events** | Ring of Namira reflection (`enchantment 7` on slots `4..5`) + `OnAttackDamageCalculated` | Runs PCAO's Ring of Namira check, honors `AllowPoison` / `ApplyPoisonOnHit`, records `[PCAO Inlined]` HUD telemetry, and emits one VCEH event. |


## 4. Vanilla Material Tiers vs. Custom Glass Comparison Table
PCAO maps every armor piece and shield to an internal tier **`1..10`** (`ArmorMaterialIdentifier`), where **lower damage-taken percentages mean stronger mitigation**.

| Material | Vanilla Base AR | PCAO Tier (`1..10`) | Armor Damage Taken (Slashing / Piercing) | Armor Damage Taken (Blunt) | Shield Damage Taken (Slashing / Piercing) | PCAO Weapon Hit Bonus (`MatMod * 2 + 2`) |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **Leather** | `2` | `1` | `88%` (`-12%` DR) | `72%` (`-28%` DR) | `70%` (`-30%` DR) | — |
| **Chain** | `6` | `3` | `86%` (`-14%` DR) | `92%` (`-8%` DR) | `60%` (`-40%` DR) | — |
| **Iron** | `8` | `4` | `78%` (`-22%` DR) | `84%` (`-16%` DR) | `54%` (`-46%` DR) | `+2%` (`0 * 2 + 2`) |
| **Steel** | `10` | `5` | `74%` (`-26%` DR) | `80%` (`-20%` DR) | `50%` (`-50%` DR) | `+4%` (`1 * 2 + 2`) |
| **Silver / Elven** | `12` | `6` | `66%` (`-34%` DR) | `72%` (`-28%` DR) | `46%` (`-54%` DR) | `+6%` (`2 * 2 + 2`) |
| **Dwarven** | `14` | `7` | `58%` (`-42%` DR) | `64%` (`-36%` DR) | `42%` (`-58%` DR) | `+8%` (`3 * 2 + 2`) |
| **Mithril / Adamantium** | `16` | `8` | `50%` (`-50%` DR) | `56%` (`-44%` DR) | `38%` (`-62%` DR) | `+10%` (`4 * 2 + 2`) |
| **Ebony** | `18` | `9` | `42%` (`-58%` DR) | `48%` (`-52%` DR) | `34%` (`-66%` DR) | `+12%` (`5 * 2 + 2`) |
| **Glass (Custom)** | **`18`** (`18 / 2 = 9`) | **`9`** (Armor) / **`10`** (Shield) | **`42%` minus `2` flat DR** | **`48%` plus `3` flat dmg** | **`30%` (`-70%` DR)** | **`+12%`** (`5 * 2 + 2`) |
| **Orcish** | `20` | `10` | `34%` (`-66%` DR) | `40%` (`-60%` DR) | `30%` (`-70%` DR) | `+14%` (`6 * 2 + 2`) |
| **Daedric** | `22` | `10` | `34%` (`-66%` DR) | `40%` (`-60%` DR) | `30%` (`-70%` DR) | `+14%` (`6 * 2 + 2`) |

### Key Design Decisions From This Table
1. **Weapon Accuracy Curve (`DamageModifier * 2 + 2`):** Mapping custom weapon hit bonus via `weaponMat.SvaToHitModifier ?? (weaponMat.DamageModifier * 2 + 2)` places Glass (`+5` damage -> **`+12%`** hit) right alongside Ebony (`+12%`) and Daedric (`+14%`) instead of injecting vanilla's `+50` accuracy scale into PCAO's `+2..+14` system.
2. **Shield `EquivalentTier` Mapping (`1..10`) & `CompareShieldToUnderArmor`:** Mapping custom shields via `EquivalentTier` (`Iron -> 3`, `Steel -> 4`, `Silver -> 5`, `Elven -> 6`, `Dwarven -> 7`, `Mithril -> 8`, `Adamantium -> 9`, `Ebony -> 9`, `Orcish -> 10`, `Daedric -> 10`) plus `ShieldArmorRating / 2` (clamped `1..10`) prevents custom shields from falling into PCAO's `default -> 1` (Leather) tier—which would otherwise cause `CompareShieldToUnderArmor` (`68% > 42%`) to suppress shield blocks when wearing high-tier armor.
3. **Preventing Double-Dipping on `PlayerEntity.ArmorValues`:** When `PcaoCompatBridge.IsArmorHitFormulaActive` is `true`, `CustomMaterialEntityArmorSync` skips writing `ArmorRating` / `ShieldArmorRating` AC deltas onto `player.ArmorValues` so custom armor behaves identically to vanilla armor in PCAO (100% percentage DR, zero phantom Character Sheet AC changes), while automatically restoring `ArmorValues` AC sync whenever `armorHitFormulaRedone` is toggled off.

---

## 5. Planned File Architecture & Implementation Batches (Direct-Pipe Parity)
All PCAO integration logic will be isolated inside **`Compat/PCAO/`** and **`Const/ModCompatKeys.cs`** with zero mod-specific logic leaking into core `Materials/` or `Debug/UI/` classes.

Because PCAO replaces `FormulaHelper.CalculateAttackDamage` as a single monolithic method, pure vanilla combat passes directly to PCAO's `CalculateAttackDamage` at `0` overhead, while any combat involving a custom material or neutralized placeholder career skill routes through **`PcaoAttackPipeline`**. Rather than duplicating PCAO's non-material math, `PcaoAttackPipeline` invokes **PCAO's own helper methods directly** via cached delegates (`PcaoReflectionCache`) and substitutes custom-material lookups **only** at the 5 material-dependent points (weapon to-hit, weapon damage/silver/skeleton, `softMaterialRequirements`, armor/shield `1..10` mitigation tier, and equipment durability hardness).

### Batch 1: Constants, Reflection Cache & Bridge
* **`Const/ModCompatKeys.cs`:** Add `MOD_PCAO`, `GUID_PCAO`, `PCAO_TYPE_MAIN`, and all PCAO module flag, delegate method, and popup string constants.
* **`Compat/PCAO/PcaoReflectionCache.cs`:** Detect PCAO, cache static module flags (`armorHitFormulaModuleCheck`, `critStrikeModuleCheck`, `condBasedEffectModuleCheck`, `softMatRequireModuleCheck`, `fadingEnchantedItemsModuleCheck`, `archeryModuleCheck`, `shieldBlockSuccess`), bind cached delegates to PCAO's own helper methods (`CalculateWeaponToHit`, `CalculateArmorToHit`, `CalculateAdrenalineRushToHit`, `CalculateStatDiffsToHit`, `CalculateSkillsToHit`, `CalculateAdjustmentsToHit`, `CalculateStruckBodyPart`, `CalculateBackstabChance`, `CalculateBackstabDamage`, `CriticalStrikeHandler`, `AlterDamageBasedOnWepCondition`, `PercentageReductionCalculationWithWeapon`, `PercentageReductionCalculationWithUnarmed`, `PercentageReductionCalculationForMonsters`, `ShieldBlockChanceCalculation`, `SpecialWeaponCheckForMonsters`, `MonsterWeaponAssign`, `GetBonusOrPenaltyByEnemyType`), adapt PCAO's `ToHitAndDamageMods` struct for `CalculateProficiencyModifiers` / `CalculateRacialModifiers`, and expose nullable test overrides (`TestOverrideActive`, `TestArmorHitFormulaRedone`, etc.).
* **`Compat/PCAO/PcaoCompatBridge.cs`:** Expose `IsActive`, `IsArmorHitFormulaActive`, `ReverifyWrappers()`, `HasCustomInvolvement(...)`, and `CalculateAttackDamage(...)` (routing pure vanilla combat directly to PCAO and custom-involvement combat to `PcaoAttackPipeline`).

### Batch 2: Defense, Mitigation & Durability Helpers
* **`Compat/PCAO/PcaoDefenseAndArmorHelper.cs`:**
  * Map custom armor AR (`Clamp(effectiveArmorAr / 2, 1, 10)`) and custom shield `EquivalentTier` + `ShieldArmorRating / 2` (`1..10`) to PCAO's `1..10` tier system.
  * Honor `SvaImprovedShieldsHelper.ResolveEffectiveShieldBodyParts(shield)` for `shieldStrongSpot`, delegate block rolls to PCAO's `ShieldBlockChanceCalculation`, perform under-armor comparison (`CompareShieldToUnderArmor` with mapped tiers), delegate mitigation to PCAO's `PercentageReductionCalculationWithWeapon` / `Unarmed` / `ForMonsters` delegates, and apply CSF flat `DamageReduction`, `DamageMultiplier`, and `DamageMultiplierVsWeaponType`.
* **`Materials/State/Equipment/CustomMaterialEntityArmorSync.cs`:** Skip `player.ArmorValues` AC delta application when `PcaoCompatBridge.IsArmorHitFormulaActive` is `true` to prevent double-dipping AC evasion alongside percentage DR.

### Batch 3: Direct-Pipe Attack Pipeline, Post-Processor & HUD Telemetry
* **`Compat/PCAO/PcaoAttackPipeline.cs` & `Compat/PCAO/PcaoAttackPostProcessor.cs`:**
  * Mirror PCAO's `CalculateAttackDamage` orchestration line-for-line, calling PCAO's cached delegates for stance/proficiency/racial/stat/skill/crit/backstab/condition math while substituting custom material stats at the 5 material-dependent points (`weaponMat.SvaToHitModifier ?? (weaponMat.DamageModifier * 2 + 2)`, `weaponMat.DamageModifier + DamageVsTarget` + `IsSilverTierOrTag`, `CanHitTargets` + `(int)weaponMat.EquivalentTier` in `softMaterialRequirements`, mapped `1..10` armor/shield tiers, and `ConditionLossMultiplier` + `ForceSyncEquippedMaterials` in `DamageEquipment`).
  * Honor `AllowPoison` / `ApplyPoisonOnHit`, Ring of Namira reflection, and single VCEH `OnAttackDamageCalculated` broadcast.
* **`Compat/PCAO/PcaoCombatHudTelemetry.cs` & Core Hook Wiring:** Wire `PcaoCompatBridge` into `CustomMaterialCombatHooks.cs`, `CustomMaterialFormulaHooks.cs`, `CustomSkillFrameworkMod.cs`, `CombatFormulaPanelRenderer.cs` (`[PCAO Inlined]`), and `CombatCrosshairHitEvaluator.cs` (`ApplyCrosshairTargetModifiers`).

### Batch 4: Automated Regression Tests (`Suite 16`) & Documentation
* **`Compat/PCAO/PcaoLiveSettingsSnapshot.cs` & `Debug/Tests/Suite16/Suite16_PcaoCompatTests.cs`:** Add `csf_run_all_tests 16` (`pcao`) testing vanilla passthrough, custom armor/shield tier `1..10` percentage mitigation, shield block vs. under-armor comparison, `softMaterialRequirements`, `conditionBasedEffectiveness`, `criticalStrikesIncreaseDamage`, `fadingEnchantedItems`, `fixedStrengthDamageModifier`, and Combat HUD / Crosshair parity.
* **`CustomSkillFramework.dfmod.json`, `Docs/Custom Material API.md`, `Docs/Automated & Player Regression Test Guide.md`, & `README.md`:** Register all new `.cs` files and document PCAO compatibility, load order (`VCEH` -> `RoleplayRealism` -> `Meaner Monsters` -> `PCAO` -> `RRI` -> `TOB` -> `CSF`), and `Suite 16`.
