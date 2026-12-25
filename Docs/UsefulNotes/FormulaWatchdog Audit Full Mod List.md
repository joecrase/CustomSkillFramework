# Active `FormulaHelper` Override Audit Map (336-Mod Load Order)

Generated from `Player.log` via `[CSF] [FormulaWatchdog]`.  
All delegate chains read from **innermost (base)** to **outermost (top wrapper)**.

---

## 1. CSF-Managed Formula Overrides (9 Active Chains)

| Formula Name | Active Delegate Chain (`Innermost -> Outermost`) | Status & Notes |
| :--- | :--- | :--- |
| **`CalculateAttackDamage`** | `SphincterVision Attacks! -> CustomSkillFramework` *(+ `Notice Boards` via `NoticeBoardsCompat`)* | **Clean.** SVA executes inside CSF; `NoticeBoardsCompat` scales `EliteFoe` boss damage pre-armor (`1.2x`–`2.5x`). |
| **`CalculateSuccessfulHit`** | `CustomSkillFramework` *(inlines SVA sub-formulas)* | **Clean.** Evaluates custom material/skill hit modifiers and SVA inlined hit sub-formulas. |
| **`AdjustWeaponAttackDamage`** | `CustomSkillFramework` | **Clean.** Active telemetry spy wrapper for Combat HUD breakdown capture. |
| **`GetItemEnchantmentPower`** | `CustomSkillFramework` | **Clean.** Applies `ArmorEnchantmentMultiplier` and custom material enchantment scaling. |
| **`ApplyConditionDamageThroughPhysicalHit`** | `RoleplayRealism -> CustomSkillFramework` | **Clean.** CSF wraps `RoleplayRealism` and applies `ConditionLossMultiplier` / element & weapon-type wear rules. |
| **`DamageEquipment`** | `CustomSkillFramework` | **Clean.** Applies custom material durability multipliers and `Indestructible` checks. |
| **`CalculateItemRepairCost`** | `RoleplayRealism-Items -> CustomSkillFramework` | **Clean.** CSF wraps `RoleplayRealism-Items` and applies custom repair cost multipliers. |
| **`SavingThrow`** | `Vanilla Combat Event Handler -> CustomSkillFramework` | **Clean.** CSF wraps VCEH and applies custom material saving throw / resistance modifiers. |
| **`SavingThrowSpellEffect`** | `MightyMagick -> CustomSkillFramework` | **Caught & Self-Healed.** `MightyMagick` overwrote CSF during `Init()`; `FormulaOverrideWatchdog` detected the overwrite in `Start()` and re-wrapped CSF around `MightyMagick`. |

---

## 2. Multi-Mod Chains & Collisions in External Formulas

| Formula Name | Initial Registration (`Init`) | Later Registration (`Start` / Post-`Init`) | Final Outcome & Impact |
| :--- | :--- | :--- | :--- |
| **`CalculateProficiencyModifiers`** | `SphincterVision Attacks!` | *(Watchdog logged `CustomSkillFramework` due to `providerHint` fallback)* | **SVA Active.** SVA's delegate remains active; Watchdog label fallback quirk only. |
| **`CalculateRacialModifiers`** | `SphincterVision Attacks!` | *(Watchdog logged `CustomSkillFramework` due to `providerHint` fallback)* | **SVA Active.** SVA's delegate remains active; Watchdog label fallback quirk only. |
| **`IsItemStackable`** | `RoleplayRealism-Items` | `LockedLootContainers` | **Overwritten.** `LockedLootContainers` replaced `RoleplayRealism-Items`'s item stacking rule. |
| **`CalculateStealthChance`** | *(None)* | `Skulduggery - A Thief Overhaul` -> `Monster-University` | **Overwritten.** `Monster-University` replaced `Skulduggery`'s stealth calculation because it loads later. |
| **`CalculateEnemyPacification`** | `DynamicAssembly_25 (Just Skyrim) -> Archaeologists` | `LSO_CustomSkillsPatch` | **Intentional Override.** `LSO_CustomSkillsPatch` replaced `Archaeologists`' formula and delegates to it via settings. |
| **`GetEnemyEntityLanguageSkill`** | `Arena in Daggerfall` | `Daggerfall Enemy Expansion -> DynamicAssembly_48 (Just Skyrim) -> Arena in Daggerfall` | **Clean 3-Mod Chain.** All three mods execute in sequence. |
| **`GetEnemyEntityEnemyGroup`** | `Daggerfall Enemy Expansion` | `Daggerfall Enemy Expansion -> DynamicAssembly_48 (Just Skyrim)` | **Clean 2-Mod Chain.** Both DEX and `Just Skyrim` execute in sequence. |

---

## 3. Single-Owner External Formulas (No Collisions)

### 3.1 Combat & Hit Rolls

| Formula Name | Owning Mod |
| :--- | :--- |
| **`CalculateWeaponToHit`** | `RoleplayRealism` |
| **`AdjustWeaponHitChanceMod`** | `Tome of Battle` |
| **`DamageModifier`** | `SphincterVision Attacks!` |
| **`ToHitModifier`** | `SphincterVision Attacks!` |
| **`GetBonusOrPenaltyByEnemyType`** | `SphincterVision Attacks!` |
| **`CalculateHandToHandMinDamage`** | `SphincterVision Attacks!` |
| **`CalculateHandToHandMaxDamage`** | `SphincterVision Attacks!` |
| **`GetBowCooldownTime`** | `SphincterVision Attacks!` |
| **`GetMeleeWeaponAnimTime`** | `RoleplayRealism-Items` |
| **`CalculateWeaponMinDamage`** | `RoleplayRealism-Items` |
| **`CalculateWeaponMaxDamage`** | `RoleplayRealism-Items` |
| **`OnMonsterHit`** | `Daggerfall Enemy Expansion` |
| **`CalculateWeaponAttackDamage`** | `Daggerfall Enemy Expansion` |

### 3.2 Magic & Recovery

| Formula Name | Owning Mod |
| :--- | :--- |
| **`MagicResist`** | `SphincterVision Battle of Wills` |
| **`CalculateHealthRecoveryRate`** | `SphincterVision Give It a Rest` |
| **`CalculateFatigueRecoveryRate`** | `SphincterVision Give It a Rest` |
| **`CalculateSpellPointRecoveryRate`** | `MightyMagick` |
| **`SpellPoints`** | `MightyMagick` |
| **`CalculateEffectCosts`** | `Unleveled Spells` |

### 3.3 Thievery & Traversal

| Formula Name | Owning Mod |
| :--- | :--- |
| **`CalculateClimbingChance`** | `Climbing Overhaul` |
| **`CalculateInteriorLockpickingChance`** | `Skulduggery - A Thief Overhaul` |
| **`CalculateExteriorLockpickingChance`** | `Skulduggery - A Thief Overhaul` |
| **`CalculatePickpocketingChance`** | `Skulduggery - A Thief Overhaul` |
| **`CalculateShopliftingChance`** | `Skulduggery - A Thief Overhaul` |

### 3.4 Progression & Character Stats

| Formula Name | Owning Mod |
| :--- | :--- |
| **`RollEnemyClassMaxHealth`** | `SphincterVision Attacks!` |
| **`CalculateHitPointsPerLevelUp`** | `SphincterVision Attacks!` |
| **`CalculateSkillUsesForAdvancement`** | `The-Penwick-Papers` |
| **`CalculatePlayerLevel`** | `The-Penwick-Papers` |

### 3.5 Economy, Loot & World Generation

| Formula Name | Owning Mod |
| :--- | :--- |
| **`CalculateMaxBankLoan`** | `Banks Overhaul` |
| **`CalculateCost`** | `RoleplayRealism-Items` |
| **`CalculateTradePrice`** | `Tougher haggling` |
| **`ModifyFoundLootItems`** | `Unleveled Loot` |
| **`RandomMaterial`** | `Unleveled Loot` |
| **`RandomArmorMaterial`** | `Unleveled Loot` |
| **`GenerateBuildingName`** | `Just Skyrim` |
