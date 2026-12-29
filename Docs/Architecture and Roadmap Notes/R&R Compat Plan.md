# RoleplayRealism & RoleplayRealism-Items Compatibility Plan (Custom Material API)

## 1. Root-Cause Findings from R&R and R&R-Items Source Audit

| # | R&R-Items Behavior (`Templates 513–526`) | Collision with CSF Materials API | Resolution |
| :--- | :--- | :--- | :--- |
| **1** | **Overridden `NativeMaterialValue` Getter:** Mail items (`515..519`) return `nativeMaterialValue - 0x0100` (`>= Iron`); Brigandine/Leather items (`520..526`) return `nativeMaterialValue - 0x0200` (`>= Iron`) to fool DFU class armor restrictions. | `CustomMaterialRegistry.GetMaterialForItem`, `CustomMaterialItemApplier`, and `CustomMaterialLootHook` read `item.NativeMaterialValue` (property) instead of `item.nativeMaterialValue` (raw field), causing lookups to miss registered custom materials completely. | Always resolve registered custom materials from the raw field **`item.nativeMaterialValue`**, preserving R&R's `NativeMaterialValue` getter for DFU class restriction checks. |
| **2** | **`GetMaterialArmorValue()` Hardcoded Switch:** `ItemHauberk` (`515..519`) and `ItemJerkin` (`520..526`) switch on vanilla `ArmorMaterialTypes` and return **`0`** for any custom material value (`>= 10`). | Without custom AC scaling, R&R custom armors fall back to `0` base armor rating instead of matching R&R's medium Mail and light Brigandine progression. | Scale custom `ArmorRating` proportionally in `CustomMaterialRriArmorScaler` (`0.85x` for Mail `515..519`, `0.70x` for Brigandine `520..526`, `1.0x` for standard Plate), shared by Player and Enemy AC sync. |
| **3** | **`CurrentVariant` Setter Hijacking `shortName` & `Chain`:** Setting `CurrentVariant` on `515..526` prepends `"mail "` or `"brig "` when `nativeMaterialValue >= 0x0200` (`512`), or converts `Chain` (`0x0100`) into `Leather` (`0`) + `"fur "`. | Running vanilla silhouette/variant clamping on R&R custom armors corrupts `item.shortName` (e.g., `"brig Daedrabane Jerkin"`) or resets `nativeMaterialValue`. | Guard R&R custom armors in `CustomMaterialRriVisualBridge`: sync `PlayerTextureArchive` for body morphology while skipping vanilla variant clamping and restoring `baseItemName` after explicit variant assignment. |
| **4** | **`GetEnchantmentPower()` Calls `FormulaHelper.GetArmorEnchantmentMultiplier` Directly:** All 12 R&R custom armors bypass `FormulaHelper.GetItemEnchantmentPower` and call `GetArmorEnchantmentMultiplier((ArmorMaterialTypes)nativeMaterialValue)`. | CSF only overrode `GetItemEnchantmentPower`, leaving R&R custom armors at `0f` enchantment multiplier. | Register and chain `GetArmorEnchantmentMultiplier` (and `GetWeaponEnchantmentMultiplier`) in `CustomMaterialFormulaHooks` + `CustomMaterialItemHooks`. |
| **5** | **Custom Archive Record `0` Tinting:** `ItemSollerets` (`519`) and Fur Argonian Female (`520..526`) use `InventoryTextureRecord == 0` alongside `PlayerTextureArchive`. | `CustomMaterialItemTintHelper` checked `invRecord != 0`, skipping paperdoll seeding when `invRecord == 0`. | Change `invRecord != 0` to `invRecord >= 0` in `CustomMaterialItemTintHelper.ApplyCustomItemTintIfConfigured`. |

---

## 2. File-by-File Architecture Plan (`Separation of Concerns`)

### A. Three Dedicated Compat Files in `Compat/Items/`
1. **`Compat/Items/CustomMaterialRriClassifier.cs`** (~85 lines)
   * **Responsibility:** Detects whether `RoleplayRealism-Items` is active (via `ModCompatKeys` or `item.GetType().Namespace == "RoleplayRealism"`), classifies custom armor templates (`515..519` = Mail, `520..526` = Brigandine/Leather, otherwise `None`), and identifies R&R custom weapon templates (`513..514`).
2. **`Compat/Items/CustomMaterialRriArmorScaler.cs`** (~70 lines)
   * **Responsibility:** Scales custom material `ArmorRating` proportionally for R&R-Items custom armors (`0.85x` Mail, `0.70x` Brigandine/Light, minimum `1` when `baseRating > 0`, `1.0x` standard) for both Player and Enemy `ArmorValues`.
3. **`Compat/Items/CustomMaterialRriVisualBridge.cs`** (~90 lines)
   * **Responsibility:** Handles visual/variant/name protection when `ApplyDefinitionToItem` or `ApplyArmorVisualSilhouette` touches an R&R-Items custom armor piece—ensuring valid `PlayerTextureArchive` morphology while preventing vanilla variant clamping, `Chain -> Leather` resets, and `"mail "` / `"brig "` prefix duplication.

### B. Minimal Core Integration Edits
1. **`Const/ModCompatKeys.cs` & `Const/FormulaHookNames.cs`:**
   * Add `MOD_ROLEPLAY_REALISM_ITEMS = "RoleplayRealism-Items"`, `GET_ARMOR_ENCHANTMENT_MULTIPLIER = "GetArmorEnchantmentMultiplier"`, and `GET_WEAPON_ENCHANTMENT_MULTIPLIER = "GetWeaponEnchantmentMultiplier"`.
2. **`Materials/State/Registry/CustomMaterialRegistry.cs`:**
   * Read `item.nativeMaterialValue` (raw field) in `GetMaterialForItem(DaggerfallUnityItem item)`.
3. **`Materials/State/Registry/CustomMaterialItemApplier.cs`:**
   * Read `item.nativeMaterialValue` for `prevDef` lookup and invoke `CustomMaterialRriVisualBridge.PostApplyRriArmorAdjustments(item, def, baseItemName)` after setting `nativeMaterialValue` and `shortName`.
4. **`Materials/State/Visuals/CustomMaterialArmorVisualHelper.cs` & `CustomMaterialItemTintHelper.cs`:**
   * Delegate R&R custom armors to `CustomMaterialRriVisualBridge.TryApplyRriArmorVisuals(item, def)` inside `ApplyArmorVisualSilhouette`, and allow `invRecord >= 0` when seeding `PlayerTextureArchive` paperdoll textures.
5. **`Materials/State/Equipment/CustomMaterialEntityArmorSync.cs`:**
   * Route `mat.ArmorRating` through `CustomMaterialRriArmorScaler.ResolveScaledArmorRating(item, mat.ArmorRating)` inside `TryComputeSlotArmorDelta` (automatically updating both Enemy AC and Player AC via `CustomMaterialEquipmentTracker`).
6. **`Materials/Hooks/ItemsAndLoot/CustomMaterialLootHook.cs`:**
   * Check `CustomMaterialRegistry.GetByValue(item.nativeMaterialValue) != null` in `IsEligibleBaseItem(item)` so R&R custom armors carrying a custom material are never re-rolled.
7. **`Materials/Hooks/MagicAndUi/CustomMaterialFormulaHooks.cs` & `Materials/Hooks/ItemsAndLoot/CustomMaterialItemHooks.cs`:**
   * Register and chain `GetArmorEnchantmentMultiplier` and `GetWeaponEnchantmentMultiplier` so R&R custom armors (and any third-party custom weapons) scale enchantment capacity properly and return `0` power when `CanBeEnchanted = false`.

---

## 3. Automated Regression Test Suite (`Debug/Tests/Suite11/Suite11_MaterialRriCompatTests.cs`)

* **Section `11AG` (`Suite11_MaterialRriCompatTests.cs`):**
  * Uses faithful simulated R&R Mail (`TemplateIndex = 515`, `NativeMaterialValue` `-0x0100`, `"mail "` variant prefix, `GetMaterialArmorValue() == 0`) and R&R Brigandine (`TemplateIndex = 520`, `NativeMaterialValue` `-0x0200`, `"brig "` variant prefix, `GetMaterialArmorValue() == 0`) `DaggerfallUnityItem` subclasses plus R&R custom weapon (`TemplateIndex = 513`) templates:
  * **`11AG.1` — Raw `nativeMaterialValue` Registry Lookup:** Verifies `GetMaterialForItem`, `GetItemMaterial`, and `HasMaterial` resolve custom materials on R&R Mail (`515`) and Brigandine (`520`) subclasses despite their overridden `NativeMaterialValue` getter subtracting `0x0100` / `0x0200`.
  * **`11AG.2` — Proportional Armor Scaling (`0.85x` Mail / `0.70x` Brigandine):** Verifies Player and Enemy `ArmorValues` scale by `0.85x` on R&R Mail (`20 -> 17` AR = `-85` delta), `0.70x` on R&R Brigandine (`20 -> 14` AR = `-70` delta), `1.0x` on vanilla Plate (`20 -> 20` AR = `-100` delta), and halve properly for artifacts.
  * **`11AG.3` — Prefix & Variant Protection on `ApplyMaterial`:** Verifies `ApplyMaterial` (including explicit `ArmorVariant` and idempotent re-application) preserves clean `"{DisplayName} {BaseItemName}"` naming without `"mail "` or `"brig "` double-prefixing or `Chain -> Leather` resets.
  * **`11AG.4` — `GetArmorEnchantmentMultiplier` & `GetWeaponEnchantmentMultiplier`:** Verifies `FormulaHelper.GetArmorEnchantmentMultiplier` and `item.GetEnchantmentPower()` scale on R&R custom armors when `CanBeEnchanted = true` and return `0` when `CanBeEnchanted = false` (plus `GetWeaponEnchantmentMultiplier` parity).
  * **`11AG.5` — Loot & Shop Eligibility on Custom Templates (`513..526`):** Verifies `CustomMaterialLootHook.ProcessItemCollection` converts eligible R&R custom armor (`515`, `520`) and weapon (`513`) templates and never double-converts items whose raw `nativeMaterialValue` is already custom.

---

## 4. Documentation & Manifest Updates

1. **`CustomSkillFramework.dfmod.json`:** Register `CustomMaterialRriClassifier.cs`, `CustomMaterialRriArmorScaler.cs`, `CustomMaterialRriVisualBridge.cs`, and `Suite11_MaterialRriCompatTests.cs`.
2. **`Docs/Custom Material API.md`:** Document RoleplayRealism & RoleplayRealism-Items compatibility under Section 6 (noting proportional `0.85x` Mail and `0.70x` Brigandine `ArmorRating` scaling on R&R custom armor templates `515..526`, enchantment multiplier parity, and Orcish gear conversion behavior).
3. **`Docs/Automated & Player Regression Test Guide.md`:** Add Section `11AG` (`R&R-Items Custom Armor & Weapon Compatibility`) to Suite 11's documentation.
