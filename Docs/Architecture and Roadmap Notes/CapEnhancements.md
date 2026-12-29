# Design Document: 10+ & Sparse Variant Support for Configurable Armor Progression (`CAP`)

## 1. Problem Statement & Motivation

* **Current 10-Variant Ceiling:** `Configurable Armor Progression` (`CAP` / `VanillaArmorReplacer`) natively encodes `item.message` as `type * 10 + variant` (`0..29`), reserving only the single ones digit (`0..9`) for the variant index.
* **Collision with Expanded CAP Packs + Vanilla Silhouette Injection:** When a user installs an expanded CAP texture pack (e.g., 7–9 native Plate variants per slot) and enables `InjectVanillaCapVariants`, `baseCapCount + vanillaCount` reaches **10–12 variants** (`0..11`).
* **Sparse Gap Blind Spot (`v=6` with missing `v=5`):** Sequential `0..N` probing stops at the first missing variant (`break;`) and assumes contiguous `0..N-1` indices, missing high-numbered add-on variants after a gap or rendering a blank texture if `N` spans a missing index.
* **Observed Limitations:**
  1. Variants `>= 10` wrap or clamp back to `0..9`, making later injected vanilla silhouettes (such as Plate Cuirass `record 5` / `record 6` or Greaves `records 3..5`) unreachable.
  2. CAP's base `InventoryTextureRecord` and `PlayerTextureRecord` getters compute `baseRec + typeOffset + (CurrentVariant * 1000)` using `CurrentVariant` (`0..9`), returning the wrong record whenever `variant >= 10`.
  3. Non-contiguous custom material variant restrictions (e.g., `[1, 10, 11]` or `":vanilla"` slots `[9, 10, 11]`) cannot rely on naive `+1` modulo stepping without snapping back to `allowedVariants[0]`.

---

## 2. Locked-In Design Decisions

1. **One-Pass Folder & Bundle Sparse Variant Indexer:** Scan `TextureReplacement.TexturesPath` and CAP's loaded `AssetBundle` manifest once at startup (`O(F)` files, `< 2 ms`) to build a sorted `List<int>` of every existing variant index per `(archive, capType, recIdx)`—eliminating nested disk probes and automatically supporting sparse gaps (e.g., `[0, 1, 2, 3, 4, 6]`).
2. **Sequential Pool Cycling (`allowedVariants`):** Right-click `Use` steps sequentially through the resolved valid variant list (`[0, 1, 2, 3, 4, 6, 7, 8, 9]`), skipping missing gaps and wrapping cleanly at the end without ever rendering a blank sprite.
3. **Strict Custom Material Restriction Enforcement:** Whenever a custom material defines variant restrictions (`VisualArmorTypes` qualifiers such as `":vanilla"`, `":CAP"`, specific variant indices, or `ArmorVariants`), cycling steps **exclusively** through that material's `ResolveAllowedCapVariants` list (wrapping `allowedVariants[last] -> allowedVariants[0]`) without ever flashing disallowed CAP or vanilla silhouettes.
4. **Inventory & Paperdoll Visual Parity:** Both `InventoryTextureRecord` and `PlayerTextureRecord` on emitted CAP proxy subclasses (`CsfProxy_Item*`) resolve the full multi-digit variant index so inventory icons and equipped paperdoll sprites stay 100% synchronized across `0..9` and `10+` records (`10201`, `11201`, etc.).
5. **Future-Proof Multi-Digit Encoding (`0..2,147,483`):** Variant indices above `9` are stored in the hundreds+ digits (`message / 100`) while keeping the tens digit (`type`) and ones digit (`variant % 10`) intact—supporting up to the `Int32` texture record ceiling (`2,147,483` variants) without changing the wire format or breaking existing `0..29` save files.
6. **Uniform Support for Vanilla & Custom CAP Items:** Both vanilla-material CAP items (`Iron`, `Mithril`, `Daedric`, etc.) and custom-material CAP items (`Glass`, etc.) use the exact same codec, sparse variant index, cycling bridge, and proxy record resolution.

---

## 3. Backward-Compatible `item.message` Wire Format & Technical Ceilings

### Wire Format

| Variant Range | `item.message` Formula | Example (`Plate = 2`) | CAP & Save Compatibility |
| :--- | :--- | :--- | :--- |
| **`0..9`** | `(type * 10) + variant` | `Plate, v=4` → `24` | Identical to vanilla CAP (`0..29`) |
| **`10..99`** | `((variant / 10) * 100) + (type * 10) + (variant % 10)` | `Plate, v=11` → `121` | Tens digit remains `type` (`2`); ones digit remains `variant % 10` (`1`); hundreds digit stores `1` |
| **`100..2,147,483`** | `((variant / 10) * 100) + (type * 10) + (variant % 10)` | `Plate, v=125` → `1225` | `message / 100` reads all digits above the tens place with zero save migration |

### Decoding Formulas & System Ceilings

* **Armor Tier (`type`):** `(message / 10) % 10` → always `0` (Leather), `1` (Chain), or `2` (Plate).
* **Full Variant (`0..2,147,483`):** `((message / 100) * 10) + (message % 10)` → decodes `24` as `4`, `121` as `11`, and `1225` as `125`.
* **System Ceilings:**
  * `item.message` (`Int32`): supports up to `214,748,362` variants (`message = 2,147,483,629`).
  * `InventoryTextureRecord` / `PlayerTextureRecord` (`Int32`): `baseRec + typeOffset + (variant * 1000)` maxes out at **`2,147,483` variants** (`record = 2,147,483,206`) before 32-bit signed integer overflow.
  * `ItemHelper` custom `ImageData` cache: keyed by string (`"{archive}_{record}-{dyeSlot}"`), imposing no numeric bit-packing ceiling.

---

## 4. Runtime Interception & Sparse Indexing Architecture

### A. One-Pass Startup Variant Indexer (`CustomMaterialCapVariantIndex.cs` / `CustomMaterialCapCompat.cs`)

* **Single-Pass Discovery (`BuildIndexIfNeeded`):**
  1. **Loose Textures (`TextureReplacement.TexturesPath`):** Enumerate files matching `11235*_*-0.*` once and parse `{archive}_{record}-0` into `recIdx = record % 10`, `capType = (record / 100) % 10`, and `variant = record / 1000`.
  2. **CAP AssetBundle Manifest (`cachedCapMod.AssetBundle.GetAllAssetNames()`):** Scan all bundled asset names in memory once (no disk I/O) and extract matching `11235*_*-0` variant indices.
  3. **Sorted Pool Construction:** Store a deduplicated, ascending `List<int>` of discovered native CAP variants per `(archive, capType, recIdx)` (e.g., `[0, 1, 2, 3, 4, 6]`), plus `maxNativeVariant` (`6`).
* **Injected Vanilla Slot Placement:**
  * Injected vanilla silhouettes are appended starting at `nextSlot = maxNativeVariant + 1` (e.g., `7, 8, 9` when `maxNativeVariant == 6`, or `9, 10, 11` when `maxNativeVariant == 8`), preventing any collision with sparse high-numbered add-on textures.
  * CAP's `variantsLeather`, `variantsChain`, and `variantsPlate` arrays are primed to `highestSlot + 1` (e.g., `12`).

### B. Codec & Restriction-Aware Cycling (`CustomMaterialCapMessageCodec`, `CustomMaterialCapCyclingFixBridge`, `CustomMaterialCapRuleResolver`)

* **`CustomMaterialCapMessageCodec.cs`:**
  * `GetVariantFromMessage`: `((message / 100) * 10) + (message % 10)`.
  * `SetVariantToMessage`: `((v / 10) * 100) + (type * 10) + (v % 10)` clamped to `[0, 2_147_483]`.
* **Pool-Stepping on `Use` (`BeforeCapCurrentVariantSet` / `AfterCapCurrentVariantSet`):**
  * Both unrestricted items (whose valid pool is the full sparse-aware `[nativeVariants..., injectedVanillaSlots...]`) and restricted custom materials (`ResolveAllowedCapVariants`, e.g., `"Plate:vanilla"` → `[9, 10, 11]` or `"Plate:CAP,1,10"` → `[1, 10]`) step directly to the **next index in their sorted `validPool`** (`validPool[(currentIdx + 1) % validPool.Count]`).
  * Eliminates blank-texture hits on sparse gaps (`v = 5` missing between `v = 4` and `v = 6`) and prevents `EnforceCapCyclingBoundaries` from snapping non-contiguous or `10+`-only pools back to `allowedVariants[0]`.

### C. Inventory & Paperdoll Record Parity (`CustomMaterialCapDynamicSubclassBridge`)

* CAP's base `InventoryTextureRecord` and `PlayerTextureRecord` getters compute `baseRec + typeOffset + ((message % 10) * 1000)`, which wraps at `10`.
* **Proxy Subclass Override (`CsfProxy_Item*`):**
  * Override **both** `InventoryTextureRecord` and `PlayerTextureRecord` (when virtual).
  * When `fullVariant >= 10` and `TextureArchiveMode == 3`, compute `expectedRecord = baseRec + typeOffset + (fullVariant * 1000)` directly (e.g., `1 + 200 + 11 * 1000 = 11201`), then invoke `OnCapInventoryTextureRecordRead` to seed the injected vanilla silhouette or custom material dye into that exact record slot.

### D. Visual Cache & Watchdog Reporting

* **`CustomMaterialCapVisualBridge.cs`:** Track seeded `(archive, record, dyeSlot)` keys in a `HashSet` so `ClearCache()` evicts any `10000+` records in O(k) time rather than relying on a fixed `0..9` nested loop.
* **`CapVariantWatchdog.cs`:** Display uncapped `CAP Arrays`, sparse native variant lists/counts, and `Injected Vanilla` counts (e.g., `12` and `+3` for Plate Cuirass when `InjectVanilla=True`) and list active `10+` variant indices in `Table 2`.


---

## 5. Edge Cases & Verification Plan

### Edge Cases

* **Save-Game Compatibility:** Existing items with `message < 100` (`0..29`) decode identically because `(message / 100) == 0`, requiring zero save migration.
* **Sparse Gaps (`v = 6` without `v = 5`):** Indexer discovers `[0, 1, 2, 3, 4, 6]`; cycling advances `4 -> 6` without ever selecting missing `v = 5`, and injected vanilla slots start at `7`.
* **Single-Variant Lock (`allowedVariants.Count == 1`):** Right-clicking (`Use`) keeps the item pinned to its single permitted variant (including `10+` indices like `[11]`) without flickering.
* **Tier Switching (`LeftShift + Use`):** Switching between Leather (`0`), Chain (`1`), and Plate (`2`) re-evaluates `ResolveAllowedCapVariants` for the new tier and maps onto that tier's valid sparse/extended variant pool.
* **Vanilla Modes (`TextureArchiveMode == 0` or `1`):** Continues delegating directly to `item.CurrentVariant` unchanged.

### Regression Test Coverage (`Suite09`)

* **Codec Round-Trip:** Verify `SetVariantToMessage` / `GetVariantFromMessage` / `GetTypeFromMessage` across `0..9`, `10..15`, and `100+` (`message = 24`, `120`, `121`, `1225`).
* **One-Pass Sparse Indexer:** Verify sparse variant sets (`[0, 1, 2, 3, 4, 6]`) skip missing `v = 5` during cycling and place injected vanilla variants at `7+`.
* **Sequential Cycling Past `9 -> 10 -> 11`:** Verify unrestricted vanilla and custom CAP items cycle smoothly across the single-digit boundary and wrap cleanly at `N - 1 -> 0`.
* **Restricted Pool Cycling:** Verify `"Plate:vanilla"` (`[9, 10, 11]`) and non-contiguous pools (`[1, 10, 11]`) cycle strictly within `allowedVariants` without ever landing on disallowed CAP variants (`0..8`).
* **Inventory & Paperdoll Parity:** Verify `InventoryTextureRecord` and `PlayerTextureRecord` both return `10201` / `11201` and preserve per-material dyes (`Iron`, `Mithril`, `Daedric`, and custom `Glass` slots `26..31`).
