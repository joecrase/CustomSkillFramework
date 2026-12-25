# Configurable Armor Progression (`CAP`) — Compatibility Design Document

## 1. Overview & Core Design Goals
* **Target Mod:** `Configurable Armor Progression` (`ModTitle`: `"Configurable Armor Progression"`, folder `VanillaArmorReplacer`, v1.3.2 by `RedRoryOTheGlen`, plus any future community armor add-on packs).
* **Future-Proof Detection:** Detect CAP and add-on packs dynamically via namespace/type hierarchy (`VanillaArmorReplacer`), custom archive range (`112350..112357`), and `item.message` (`type * 10 + variant`) structure without hardcoding template IDs or fixed variant counts.
* **Modder-Controlled & Default Variant Selection:** Support `:CAP` qualifiers in `VisualArmorTypes` (`"Plate:CAP"`, `"Plate:CAP,4"`, `"CAP"`), while including matching CAP armor types (`Leather`, `Chain`, `Plate`) and all available variants by default when unqualified tokens (`"Plate"`, `"Chain"`, `"Leather"`) are used.
* **Author-Restricted Runtime Cycling:** Enforce material-author tier and variant boundaries on both `UniversalArmorTypes` (`LeftShift + Use` tier cycling) and `CycleVariantOnUse` (`Use` variant cycling).
* **Two-Tone Surface Dyeing:** Support independent `MetalTintColor` / `MetalDyeColor` and `LeatherTintColor` / `LeatherDyeColor` tinting across both vanilla archives (`245..252`) and CAP custom archives (`112350..112357`).
* **Non-Exclusive Loot & Shop Coexistence:** Ensure CAP and CSF never overwrite or push each other out of dungeon chests, enemy drops, vanilla merchant shelves, or `UCCShopWindow` catalogs.
* **Cross-Overhaul Parity:** Propagate CAP's active armor class (`Leather` / `Chain` / `Plate`) and raw `nativeMaterialValue` (`512..521`) cleanly into **SVA**, **PCAO**, **MightyMagick**, and CSF incoming armor hit events.

## 2. File & Component Breakdown (`Compat/Items/` & `Const/`)

| File | Responsibility |
| :--- | :--- |
| **`Compat/Items/CustomMaterialCapCompat.cs`** | Public facade for CAP detection (`ModTitle: "Configurable Armor Progression"`), dynamic CAP item/add-on recognition, `item.message` (`type * 10 + variant`) encoding/decoding, and allowed-tier/variant boundary enforcement. |
| **`Compat/Items/CustomMaterialCapVisualBridge.cs`** | Resolves CAP `TextureArchive` modes (`0..3`), dynamically discovers available variants (`ItemTemplate.variants` + add-on PNGs), applies two-tone RGB tinting (`MetalTintColor` + `LeatherTintColor`), and seeds `ItemHelper` custom dye slots (`26..31`). |
| **`Compat/Items/CustomMaterialCapLootSync.cs`** | Handles bidirectional loot/shop eligibility, post-replacement custom material preservation when CAP converts `102..108` items to `1300..1306`, and `UCCShopWindow` shelf integration. |
| **`Const/ModCompatKeys.cs`** *(constants addition)* | Centralizes CAP mod title, namespace (`"VanillaArmorReplacer"`), archive range (`112350..112357`), and reflection member names in `UPPER_SNAKE_CASE`. |

## 3. Dynamic Detection, Armor Types & Cycling Rules

### 3.1 Dynamic CAP & Add-On Recognition (`IsCapItem`)
An item is classified as a CAP-managed armor item when **any** of the following hold (and `IsCapActive` is `true` or the item's type belongs to CAP):
1. **Namespace / Type Hierarchy:** `item.GetType().Namespace` equals `"VanillaArmorReplacer"` (or inherits from CAP's base armor classes).
2. **Custom Archive Signature:** `item.ItemGroup == ItemGroups.Armor && !item.IsShield` and `item.InventoryTextureArchive` falls within CAP's custom archive band (`112350..112357`).
3. **Add-On Template Range + `item.message` Convention:** `item.ItemGroup == ItemGroups.Armor && !item.IsShield` and `item.TemplateIndex >= 1300` (excluding known non-CAP templates such as TOBA weapons) when CAP is active and the item's `ItemTemplate.playerTextureArchive` is `245` or `112350..112357`.

### 3.2 `item.message` Decoding & Active Type Resolution
* **Layout:** `typeIndex = (item.message / 10) % 10` (`0` = Leather, `1` = Chain, `2` = Plate) and `variant = item.message % 10`.
* **Type Resolution (`TryResolveActiveCapArmorType`):**
  * Reads `(item.message / 10) % 10` when `UniversalArmorTypes` is active or when inspecting an already-configured CAP piece.
  * For custom-material items, initializes the default CAP type from `VisualArmorTypes` (or `ArmorRating`: `<= 3` Leather, `4..6` Chain, `>= 7` Plate).

### 3.3 Material-Author Restrictions on Runtime Cycling
* **Tier Cycling (`LeftShift + Use` when `UniversalArmorTypes` is on):**
  * `ResolveAllowedCapArmorTypes(def)` returns the subset of `{ Leather, Chain, Plate }` permitted by `VisualArmorTypes` minus `ExcludeArmorTags` (or the single `ArmorRating` tier if `VisualArmorTypes` is omitted).
  * If only one tier is allowed (e.g., Glass -> `Plate` only), cycling snaps `typeIndex` back to `Plate` and displays a HUD notice (`"Glass armor cannot be refitted as Leather or Chain."`).
  * If multiple tiers are allowed (e.g., `Chain` and `Plate`), cycling skips disallowed tiers (`Leather`), scales custom `ArmorRating` and `WeightMultiplier` proportionally (`1.0x` Plate, `0.85x` Chain, `0.70x` Leather), and updates the piece name (`"Glass Hauberk"` / `"Glass Cuirass"`).
* **Variant Cycling (`Use` when `CycleVariantOnUse` is on):**
  * Defaults to **all available variants** (`0 .. maxVariants - 1`) in the active tier unless the material author pinned specific variant index(es) via `VisualArmorTypes` (e.g., `"Plate:2"`), `ArmorVariants`, or `ArmorVariant`.
  * Enforces the allowed variant pool on inventory click / equip sync so right-clicking never lands on an excluded silhouette.

## 4. Visuals, `:CAP` Qualifiers & Two-Tone Surface Tinting

### 4.1 `VisualArmorTokenParser` `:CAP` Qualifiers
Extend `VisualArmorScope` in `Materials/State/Visuals/VisualArmorTokenParser.cs` with `CapOnly` (`:CAP`):

| Token Example | Behavior on Vanilla (`102..108`) | Behavior on CAP (`1300..1306` & Add-Ons) |
| :--- | :--- | :--- |
| `"Plate"` *(unqualified)* | Uses vanilla Plate variants (`1..3`). | **Included by default:** Sets CAP armor type to `Plate` (`2`) and picks from all valid CAP Plate variants (`0..variants-1`). |
| `"Chain"` *(unqualified)* | Uses vanilla Chain variants (`4`). | **Included by default:** Sets CAP armor type to `Chain` (`1`) and picks from all valid CAP Chain variants (`0..variants-1`). |
| `"Leather"` *(unqualified)* | Uses vanilla Leather variants (`0`). | **Included by default:** Sets CAP armor type to `Leather` (`0`) and picks from all valid CAP Leather variants (`0..variants-1`). |
| `"Plate:CAP"` | Ignored (falls back to `ArmorRating`). | Forces CAP armor type `Plate` (`2`) on CAP items. |
| `"Plate:CAP,4"` | Ignored. | Forces CAP armor type `Plate` (`2`) and pins variant index `4` (supporting user-added custom CAP variants). |
| `"CAP"` | Ignored. | Enables all CAP armor types/variants matching the material's `ArmorRating` tier (`<=3` Leather, `4..6` Chain, `>=7` Plate). |
| `"Plate:Vanilla"` | Uses vanilla Plate variants (`1..3`). | Skipped on CAP items (falls back to `ArmorRating` tier). |

### 4.2 Dynamic Variant Discovery & Two-Tone Tinting
* **Variant Discovery:** Combines `item.ItemTemplate.variants` with runtime texture probes (`112350_{baseRecord + typeOffset + silverOffset + 1000 * v}-0`) so user-added PNG variants are picked up automatically.
* **Vanilla Archives (`TextureArchive` `0` / `1` -> `245..252`):** Tints metallic indices (`0x70..0x7F`) with `MetalTintColor` and warm leather/fur/strap ramps (`0x20..0x5F`, `0x90..0x9F`, `0xB0..0xBF`) with `LeatherTintColor` via `CustomMaterialItemTintTextureBuilder`.
* **CAP Custom Archives (`TextureArchive` `2` / `3` -> `112350..112357`):** Loads CAP's neutral/silver PNG sprite, applies `CustomMaterialRriTintProcessor.ApplySurfaceTints` (metallic `spread <= 28` -> `MetalTintColor`; warm leather/fur `spread > 28` -> `LeatherTintColor`), and seeds custom dye slots `26..31` with paperdoll `DFPosition` offsets and `_Mask` cutouts.

## 5. Non-Exclusive Loot, Shop & Overhaul Integration

### 5.1 Loot & Shop Coexistence (`CustomMaterialCapLootSync`)
* **Bidirectional Rolling:** `CustomMaterialLootHook.IsEligibleBaseItem` treats CAP items (`IsCapItem(item) == true`) as eligible base armors alongside `102..108`.
* **Post-Replacement Preservation:** When CAP replaces a `102..108` item with `1300..1306` on loot spawn or window open, CAP copies `nativeMaterialValue` (`>= 10`); CSF detects the custom `MaterialValue` on `InventoryWindow` / `TradeWindow` push and re-applies `CustomMaterialItemApplier.ApplyDefinitionToItem` in place so neither mod overwrites the other.
* **`UCCShopWindow` Support:** `UccShopShelfClassifier` and `UccShopTargetedShelfBuilder` recognize CAP items as armor entries and spawn CAP pieces when CAP's `ConvertInventory` is active.

### 5.2 Cross-Overhaul Alignment (`SVA`, `PCAO`, `MightyMagick`, & CSF Events)
* **SVA (`SvaDefenseAndSkillHelper`):** Reads `TryResolveActiveCapArmorType` (`Leather -> 1`, `Chain -> 2`, `Plate -> 3`) for hit thresholds (`85`/`70`/`55`) and dodge scaling (`93.75%`/`81.25%`/`50%`), while reading raw `armor.nativeMaterialValue` for `Silver` (`+6` vs Undead/Werebeasts).
* **PCAO (`PcaoArmorTierTable`):** Reads raw `item.nativeMaterialValue` (`512..521`) in `ResolveArmorHardnessMod` and `ResolveEqualizeConditionTier` so CAP's `-256`/`-512` getter spoofing never drops Ebony (`519 -> 7`) to hardness tier `1`.
* **MightyMagick (`MightyMagickEquipmentPenaltyBridge`):** Reads `TryResolveActiveCapArmorType` (`Leather -> 20%`, `Chain -> 45%`, `Plate -> 80%`) for spell-cost penalties.
* **CSF Events (`PlayerArmorHitEventEmitter`):** Emits `OnArmorHitType:Leather` / `Chain` / `Plate` and `OnArmorMitigatedType:*` from CAP's active armor type.

## 6. Regression Test Plan (`Suite 09` Section `9P` & `Suite 11`)
* **`9P.1`:** Dynamic CAP (`1300..1306`) and synthetic add-on (`>= 1310`) detection, equip slot mapping, and `item.message` decoding.
* **`9P.2`:** `:CAP` qualifiers, unqualified default inclusion, and `UniversalArmorTypes` / `CycleVariantOnUse` boundary enforcement.
* **`9P.3`:** Two-tone `MetalTintColor` + `LeatherTintColor` seeding across `245..252` and `112350..112357` archives.
* **`9P.4`:** Loot/shop coexistence and post-replacement custom material preservation.
* **`9P.5`:** SVA, PCAO, MightyMagick, and `OnArmorHitType` parity on spoofed CAP items.
