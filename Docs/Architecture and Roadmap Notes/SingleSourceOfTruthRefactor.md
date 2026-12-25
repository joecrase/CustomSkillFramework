# Single-Source-of-Truth Refactor (`DefinitionFieldMapper<T>`) — Overview & Trade-Offs

## 1. In Human Terms (What Changed & Why It Matters)

Previously, whenever you added a new property to a registered item (such as `UnrepairableMessage` on a custom material, or a new setting on a skill, guild binding, trigger, or auto-pacify rule), you had to manually copy-paste that field name across **4 or 5 separate files** (the model, the parser, the partial updater, the dictionary exporter, and the save-file fallback serializer). Missing even one spot caused a modder's dictionary key to silently fail to parse, update, export, or survive a save/load cycle.

Now, **each model class is the single source of truth**:

* You declare a field once on the model class and tag it with `[DefinitionField(...)]`.
* `DefinitionFieldMapper<T>` automatically reads those tags and handles **creation (`Register*`)**, **partial updates (`Update*`)**, **dictionary exports (`Get*`)**, and **save-file fallbacks** in one centralized place.
* The exact same engine is already built and ready to power the upcoming **Projectile API**, **Custom Weapon Skill API**, and **Custom Magic School API** from day one.

---

## 2. In Technical Terms (Architecture & Mechanics)

* **Declarative Schema (`API/Serialization/DefinitionFieldMetadata.cs`):**
  * Introduced the `[DefinitionField]` attribute supporting key aliases (`AliasKeys`), explicit presence tracking (`ExplicitFlagField`), derived export properties (`ExportGetterName`), enum stringification (`ExportAsString`), non-empty string guards (`RequireNonEmptyString`), numeric clamping (`MinInt`/`MaxInt`, `MinFloat`/`MaxFloat`), and save-file persistence (`SaveFallback`).
  * `DefinitionFieldSchemaCache<T>` inspects `typeof(T)` once via lazy static initialization and caches a `List<DefinitionFieldDescriptor>` per definition type.
* **Collection & Coercion Engine (`API/Serialization/DefinitionCollectionHelpers.cs` & `DefinitionFieldMapper.cs`):**
  * Handles `string`, `int`, `short`, `float`, `bool`, `Enum`, `T[]` arrays, `List<T>`, `Dictionary<string, int>`, `Dictionary<string, object>`, and `Delegate` callbacks uniformly across initial registration (`isPartialUpdate: false`) and partial updates (`isPartialUpdate: true`).
  * Replaces rigid, field-by-field fallback structs (`SerializedMaterialFallback`) with generic `List<SerializedDefinitionFieldEntry>` key-value pairs.
* **Consolidated Models (5 Classes Unified):**
  * `CustomMaterialDefinition` — 46 fields unified across `Parser`, `Updater`, `Exporter`, and `FallbackSerializer`.
  * `CustomSkillDefinition` — 21 fields unified in `ModPayloadMapper.RegisterSkillFromDictionary`.
  * `GuildCustomSkillBinding` — 10 fields unified in `CustomGuildRegistry.RegisterGuildSkillFromDictionary`.
  * `SkillTriggerBinding` — 5 fields unified in `SkillEventTriggerSystem.RegisterTriggerFromDictionary`.
  * `AutoPacifyRule` — 20 fields unified in `CustomSkillAutoPacifySystem.RegisterRuleFromDictionary`.

---

## 3. Positives vs. Negatives Overall

### Positives
* **Zero Duplicate Field Lists:** Adding a new API property now requires editing **1 file instead of 5**, eliminating drift between parsing, partial updating, exporting, and save fallbacks.
* **Consistent Coercion & Clamping:** Every API endpoint parses enums, arrays, lists, dictionaries, and clamped bounds using the exact same rules.
* **Ready for Future APIs:** Projectile, Weapon Skill, and Magic School definitions can adopt `[DefinitionField]` immediately with zero custom serializer boilerplate.
* **Zero Gameplay Frame-Rate Cost:** Combat, tickers, UI hover, and frame updates read directly from strongly-typed fields on registered objects—`DefinitionFieldMapper<T>` never executes during gameplay loops.

### Negatives / Trade-Offs
* **One-Time Reflection Startup Cost:** The first time each definition type is registered in a session, `DefinitionFieldSchemaCache<T>` runs reflection (~0.1–0.3 ms once per type) and allocates a small static descriptor list.
* **Compile-Time Safety vs. String-Based Attributes:** Member references like `ExplicitFlagField` and `ExportGetterName` use `nameof(...)` (checked at compile time), while dictionary alias keys (`AliasKeys = new[] { "DamageVsGroup" }`) remain string-based and rely on regression tests (`11T`, `1F`, `Suite05`) to catch typos.
* **Custom Validation Still Needs Explicit Post-Mapping Logic:** Domain-specific rules that require custom warning logs or cross-field defaults (such as `CustomGuildTrainingConfig` warnings or `AutoPacifyRule`'s `CanPacifyPredicate` lowering default `MinSkillLevel` from `50` to `0`) remain as small post-mapping checks right after `ApplyFromDictionary`.
