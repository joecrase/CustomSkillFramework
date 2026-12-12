# CustomSkillFramework (CSF) — Session Architecture & Roadmap Notes

## 1. Completed in This Session: Materials Architecture & Enhancements (`522/522` Checks Passing)

### A. Materials Folder Separation of Concerns
Split the oversized files in `Assets/Game/Mods/CustomSkillFramework/Materials/` into focused, single-purpose modules while maintaining 100% backward compatibility via thin forwarding facades:

* **Models:**
  * `Materials/Models/CustomMaterialModels.cs` — Defines `CustomMaterialDefinition` (including `AllowLoot`, `AllowShops`, and internal `IsFallback` state) and `DefenseStackMode`.
* **Serialization:**
  * `Materials/Serialization/CustomMaterialParser.cs` — New definition parsing and collection helpers.
  * `Materials/Serialization/CustomMaterialUpdater.cs` — Partial update application (`UpdateMaterial`).
  * `Materials/Serialization/CustomMaterialExporter.cs` — Dictionary serialization, cached poison display names, and tooltip summary builder.
  * `Materials/Serialization/CustomMaterialFallbackSerializer.cs` — Lightweight `SerializedMaterialFallback` export/import for save-file safety.
  * `Materials/Serialization/CustomMaterialSerializer.cs` — Slim forwarding facade.
* **State:**
  * `Materials/State/CustomMaterialItemApplier.cs` — Idempotent item name prefix stripping and baseline stat scaling.
  * `Materials/State/CustomMaterialEquipmentTracker.cs` — Zero-allocation equipped custom material tracking, player armor rating deltas, and equip/unequip callbacks.
  * `Materials/State/CustomMaterialEntityArmorSync.cs` — Enemy custom-material armor rating sync (`ArmorValues` adjustment for active scene enemies).
  * `Materials/State/CustomMaterialRegistry.cs` — Core registry, fallback precedence handling, and public/internal forwarding wrappers.
* **Combat:**
  * `Materials/Combat/CustomMaterialTargetResolver.cs` — Cached enum/localized-name target matching and `CanMaterialHitTarget`.
  * `Materials/Combat/CustomMaterialDefenseResolver.cs` — Slot-scoped vs. full-body defense and poison stacking math.
  * `Materials/Combat/CustomMaterialHitEffects.cs` — On-hit poison, spell bundle application, `OnMaterialHit` events, and kill tracking.
  * `Materials/Combat/CustomMaterialCombatResolver.cs` — Slim forwarding facade.
* **Hooks:**
  * `Materials/Hooks/CustomMaterialCombatHooks.cs` — `CalculateAttackDamage` and `CalculateSuccessfulHit` overrides plus HUD breakdown.
  * `Materials/Hooks/CustomMaterialMagicHooks.cs` — `SavingThrow` and `SavingThrowSpellEffect` overrides.
  * `Materials/Hooks/CustomMaterialItemHooks.cs` — `GetItemEnchantmentPower`, `ApplyConditionDamageThroughPhysicalHit`, `CalculateItemRepairCost`, and trade/inventory hover tracking.
  * `Materials/Hooks/CustomMaterialLootHook.cs` — Loot (`LootTables.OnLootSpawned` + `RollCustomMaterialLoot`) and shop (`DaggerfallTradeWindow`) custom material generation honoring `AllowLoot`, `AllowShops`, `MinPlayerLevel`, `DropWeight`, and `TargetWeaponTags`.
  * `Materials/Hooks/CustomMaterialFormulaHooks.cs` — Override installer/chainer and forwarding wrappers.
* **Manifest & Cross-System Updates:**
  * `Core/State/CustomSkillSaveData.cs` — Persists `MaterialFallbacks` in `CustomSkillSaveDataBlob` so items from disabled/removed material mods keep their name, stats, combat behavior, and tooltips, while live mod re-registrations seamlessly supersede saved fallbacks.
  * `Magic/CustomSkillItemTooltipHook.cs` — Extended info popup injection to `DaggerfallTradeWindow` alongside `DaggerfallInventoryWindow`.
  * `CustomSkillFrameworkMod.cs` & `Events/Tickers/ProgressionAndInventoryTicker.cs` — Wired `CustomMaterialLootHook.Initialize()` and `CustomMaterialEntityArmorSync.SyncActiveSceneEnemies()`.
  * `Debug/Tests/Suite11_MaterialApiTests.cs` — Expanded to **22 automated checks** (`11A`–`11N`), bringing the synchronous test suite to **522/522 passing**.
  * `CustomSkillFramework.dfmod.json` — Removed duplicate `ItemTemplates.json` entry, removed deleted `CustomMaterialItemAndMagicHooks.cs`, and registered all new `Materials/` modules.

---

## 2. Verified DFU Vanilla Mechanics (From Source Inspection)

* **Dual Wielding & Off-Hand (`ItemEquipTable.cs`, `WeaponManager.cs`):**
  * Vanilla DFU permits two one-handed weapons (`ItemHands.Either`) in `RightHand` and `LeftHand`, toggled via `SwitchHand` (`usingRightHand`).
  * Only the **active hand** (`usingRightHand ? currentRightHandWeapon : currentLeftHandWeapon`) swings, deals damage, triggers `Strikes` enchantments, and tallies skills.
  * Equipping a shield (`ItemHands.LeftOnly`) forces `usingRightHand = true` and `holdingShield = true`; the shield protects its `GetShieldProtectedBodyParts()`.
* **Item Naming (`DaggerfallUnityItem.cs`, `ItemHelper.cs`):**
  * `ItemName` returns `item.shortName` (which `CustomMaterialItemApplier` sets to `"<DisplayName> <BaseItemName>"`, e.g., `"Voidsteel Shortsword"`).
  * `ResolveItemLongName` prepends `GetWeaponMaterialName((WeaponMaterialTypes)nativeMaterialValue)`, which returns `""` for `nativeMaterialValue >= 10`.
* **Enemy Equipment (`ItemHelper.AssignEnemyStartingEquipment`, `EnemyEntity.cs`):**
  * Enemies equip spawned weapons and armor via `enemyEntity.ItemEquipTable.EquipItem(...)`, which calls `UpdateEquippedArmorValues(...)` -> `item.GetMaterialArmorValue()`.
  * For `nativeMaterialValue >= 10`, vanilla `GetMaterialArmorValue()` returns `0`, which is now handled by `CustomMaterialEntityArmorSync`.

---

## 3. Performance Audit Summary (Zero-Allocation Steady State)

* **`CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials`:** Replaced per-call `Dictionary<ulong, EquippedMaterialRecord>` and `.ToList()` heap allocations with static reusable scratch buffers and an `O(1)` fast-exit when no custom materials are registered or tracked.
* **`CustomMaterialTargetResolver`:** Cached `MobileTypes.ToString()` and `DFCareer.EnemyGroups.ToString()` in static dictionaries to eliminate per-swing enum string allocations.
* **`CustomMaterialCombatHooks`:** Cached `WeaponStates.ToString()` and added an immediate `CustomMaterialRegistry.HasAnyMaterials` short-circuit in `EntityHasEquippedCustomMaterialArmor`.
* **`CustomMaterialMagicHooks`:** Added `target?.ItemEquipTable?.EquipTable != null` guard before scanning equipped items for elemental damage reduction on non-equipped creatures.
* **`CustomMaterialExporter`:** Cached formatted poison display names (`Poisons.ToString().Replace('_', ' ')`) for UI tooltip generation.

---

## 4. Next Roadmap Queue

1. **Projectile API + `Suite12_ProjectileApiTests.cs`** *(Next up, before Custom Weapon Skill API)*:
   * Covers custom **ammunition** (arrows, bolts, etc.: damage bonus/dice, recovery chance on hit/miss, elemental/enchanted arrowheads, quiver/stack consumption, custom missile visuals/prefabs, and seamless inheritance of `NativeMaterialValue` properties).
   * Covers **thrown weapons** (consumable/stack-based thrown projectiles that bridge weapon skills and projectile flight/recovery).
2. **Custom Weapon Skill API + `Suite13_WeaponSkillApiTests.cs`**:
   * Implements `WeaponAPI.md` spec, plugging directly into both melee weapons and ranged/thrown weapons backed by the **Projectile API**.
3. **Custom Magic School / Spell Creation API + `Suite14_MagicSchoolApiTests.cs`**:
   * Implements custom magic school registration, spell crafting/casting integration, and exhaustive regression tests.
4. **Optional High-Frequency Trace Guards (`SkillEventTriggerSystem.cs` / `CustomSkillRegistry.cs`)**:
   * Guard interpolated `LogTrace($"...")` calls in `FireEvent`, `TallySkill`, and `TallyVanillaSkill` with `if (CustomSkillFrameworkMod.VerboseLogging)`.
