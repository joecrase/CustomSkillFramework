# Custom Material API — Design Specification

## 1. Architecture Overview & Core Principles

* **Independent Subsystem (`CustomMaterialRegistry`):** Designed as a standalone material registry so both the **Custom Weapon Skill API** and future **Custom Armor Skill API** share the exact same material definitions, scaling curves, defensive/elemental modifiers, and `ApplyMaterial` helpers.
* **Zero `.dll` & Zero Harmony Dependencies:** All registration, partial updates, item formatting, and queries use `ModManager.Instance.SendModMessage("CustomSkillFramework", ...)`, built on Daggerfall Unity's native `DaggerfallUnityItem` fields (`nativeMaterialValue`, `shortName`, `dyeColor`, `value`, `weightInKg`, `currentCondition`, `maxCondition`) and `FormulaHelper.RegisterOverride`.
* **Positive-Only `MaterialValue` (`>= 10`):**
  * Vanilla `WeaponMaterialTypes` and `ArmorMaterialTypes` (`0..9`) remain untouched.
  * Mods can specify an explicit `MaterialValue >= 10` (values `< 10` are rejected with a warning) or omit `MaterialValue` to have CSF assign a deterministic FNV-1a hash `>= 1000` from `MaterialId` so two material mods never collide.
* **Explicit Opt-In (No Implicit Global Side Effects):**
  * Registering a custom material never alters vanilla items or other mods' items unless `ApplyMaterial` is called on an item or a weapon/armor binding explicitly opts into that material via `AllowedMaterials`.
  * Re-registering an existing `MaterialId` or `MaterialValue` updates the definition in place and logs a `[CustomSkillFramework]` warning.
* **Lazy Formula Overrides with Delegate Chaining:**
  * CSF registers `FormulaHelper` overrides (`CalculateAttackDamage`, `GetItemEnchantmentPower`, `DamageEquipment`, `SavingThrow`, `ModifyEffectAmount`, `CalculateItemRepairCost`) **only after** at least one custom material is registered, chaining to any earlier-loaded mod's override when no custom material applies.

## 2. `RegisterMaterial` Payload Schema (Vanilla Weapon & Armor Parity)

Send a `Dictionary<string, object>` (or `CustomMaterialDefinition`) to `"CustomSkillFramework"` with message **`"RegisterMaterial"`**:

| Key | Type | Required? | Default | Description |
| :--- | :--- | :--- | :--- | :--- |
| **`MaterialId`** | `string` | **Yes** | — | Unique identifier (e.g., `"BronzeMod.Bronze"`, `"LoreMod.ColdIron"`). Case-insensitive. |
| **`MaterialValue`** | `int` | Optional | Auto-hash `>= 1000` | Numeric `nativeMaterialValue` (`>= 10` required if specified; `< 10` rejected). |
| **`DisplayName`** | `string` | Recommended | `MaterialId` | Material prefix used when formatting item names (e.g., `"Bronze"` -> `"Bronze Longsword"`). |
| **`TooltipDescription`** | `string` | Optional | Auto-summary | Summary line(s) injected into inventory **Item Info** popups (`CustomSkillItemTooltipHook`). Set to `""` to suppress. |
| **`EquivalentTier`** | `WeaponMaterialTypes` / `string` / `int` | Optional | `Iron` (`0`) | Baseline vanilla tier used for `target.MinMetalToHit` checks so custom materials (`>= 10`) do not accidentally bypass Daedric/Silver immunity gates. |
| **`VisualMetalType`** | `MetalTypes` / `string` / `int` | Optional | `MetalTypes.None` | Vanilla metal palette used to tint first-person HUD weapon sprites (`FPSWeapon` atlas) when `MaterialValue >= 10` (e.g., `Dwarven` for gold-bronze, `Ebony` for obsidian, `Mithril` for bone/silver). |
| **`DamageModifier`** | `int` | Optional | `0` | Flat weapon damage bonus/penalty (vanilla range: `-1` Iron to `+6` Daedric). |
| **`ToHitModifier`** | `int` | Optional | `DamageModifier * 10` | Flat weapon to-hit percentage bonus/penalty (defaults to `DamageModifier * 10` for vanilla parity). |
| **`ArmorRating`** | `int` | Optional | `0` | Base armor rating for armor items (vanilla: `3` Leather, `6` Chain, `7` Iron .. `21` Daedric; halved automatically for armor artifacts). |
| **`WeaponEnchantmentMultiplier`** | `float` | Optional | `0f` | Weapon enchantment capacity scaling (`basePower + Floor(basePower * mult)`, vanilla: `-0.25f` Iron to `+2.0f` Daedric). |
| **`ArmorEnchantmentMultiplier`** | `float` | Optional | `WeaponEnchantmentMultiplier` | Armor enchantment capacity scaling (`basePower + Floor(basePower * mult)`). |
| **`CanBeEnchanted`** | `bool` | Optional | `true` | If `false`, items of this material have `0` enchantment capacity and are skipped by random magic loot (`CustomSkillLootHook`). |
| **`AllowPoison`** | `bool` | Optional | `true` | If `false`, blocks player weapon poisoning (`weapon.poisonType = Poisons.None`) on items of this material. |
| **`ApplyPoisonOnHit`** | `Poisons` / `string` / `int` | Optional | `Poisons.None` | Innate poison inflicted on damaging hits (`Nux_Vomica`, `Arsenic`, `Serpent_Venom`, etc., without consuming the weapon). |
| **`PoisonChance`** | `int` | Optional | `0` | Percentage chance (`0–100`) per damaging hit to inflict `ApplyPoisonOnHit`. |
| **`BypassPoisonResistance`** | `bool` | Optional | `false` | If `true`, innate `ApplyPoisonOnHit` bypasses the target's poison saving throw. |
| **`ApplyEffectOnHit`** | `string` | Optional | `null` | Optional DFU `IEntityEffect` key (e.g., `"Paralyze-Paralyze"`, `"Drain-Health"`, `"Silence"`, or a custom effect key) triggered on damaging hits. |
| **`EffectChance`** | `int` | Optional | `0` | Percentage chance (`0–100`) per damaging hit to inflict `ApplyEffectOnHit`. |
| **`EffectMagnitude`** | `int` | Optional | `5` | Base magnitude/potency passed to `ApplyEffectOnHit`. |
| **`EffectDuration`** | `int` | Optional | `1` | Base duration (in magic rounds) passed to `ApplyEffectOnHit`. |
| **`ValueMultiplier`** | `float` | Optional | `1.0f` | Gold value multiplier applied by `ApplyMaterial`. |
| **`WeightMultiplier`** | `float` | Optional | `1.0f` | Weight multiplier applied by `ApplyMaterial`. |
| **`ConditionMultiplier`** | `float` | Optional | `1.0f` | Max/current hit-point condition multiplier applied by `ApplyMaterial`. |
| **`ConditionLossMultiplier`** | `float` | Optional | `1.0f` | Wear-rate multiplier during physical combat (`> 1.0f` = brittle like Obsidian/Glass; `< 1.0f` = durable like Adamantium). |
| **`RepairCostMultiplier`** | `float` | Optional | `1.0f` | Gold repair cost multiplier at Smiths/Temples (`CalculateItemRepairCost`). |
| **`CanBeRepaired`** | `bool` | Optional | `true` | If `false`, blocks Smiths/Temples from repairing items of this material and displays `UnrepairableMessage`. |
| **`UnrepairableMessage`** | `string` | Optional | `"This item cannot be repaired."` | Custom feedback message shown when a player attempts to repair an item with `CanBeRepaired = false`. |
| **`MinPlayerLevel`** | `int` | Optional | `1` | Minimum player level for random loot/shop material rolls. |
| **`DropWeight`** | `float` | Optional | `1.0f` | Relative selection weight when rolling among eligible materials (`<= 0` disables automatic loot/shop selection). |
| **`AllowLoot`** | `bool` | Optional | `true` | Controls whether `CustomMaterialLootHook` can roll this material onto dungeon and enemy loot drops. |
| **`AllowShops`** | `bool` | Optional | `true` | Controls whether `CustomMaterialLootHook` can roll this material into merchant inventories (`DaggerfallTradeWindow`). |
| **`DyeColor`** | `DyeColors` / `string` / `int` | Optional | `DyeColors.Unchanged` | Inventory/world sprite dye tint applied by `ApplyMaterial`. |
| **`OnEquipCallback`** | `Action<Dictionary<string, object>>` | Optional | `null` | Invoked when an item of this material is equipped (`Player`, `Item`, `MaterialId`, `MaterialValue`). |
| **`OnUnequipCallback`** | `Action<Dictionary<string, object>>` | Optional | `null` | Invoked when an item of this material is unequipped or breaks (`Player`, `Item`, `MaterialId`, `MaterialValue`). |
| **`Tags`** | `List<string>` | Optional | `null` | Case-insensitive material tags (e.g., `["Metallic", "Conductive", "AntiMagic"]`) exposed to other mods. |
| **`TargetWeaponTags`** | `List<string>` | Optional | `null` | Optional item/weapon tags that filter automatic loot/shop conversion (`"Weapon"`, `"Armor"`, `"Shield"`, `ItemGroups` names, or `ItemTemplate.name` substrings) and opt into tag-based weapon bindings (`AllowedMaterialTags`). |
| **`CustomProperties`** | `Dictionary<string, object>` | Optional | `null` | Open-ended arbitrary key-value metadata exposed via `GetMaterial` and callbacks so third-party mods can inspect custom material traits. |

## 3. Offensive Tier Penetration & Target-Specific Modifiers

Custom materials support both baseline tier penetration (`EquivalentTier`) and exclusive overrides so a material can act as a specialized bane or weak material against specific tiers or creatures (e.g., *Daedra-bane Iron* that hits Daedra despite having `EquivalentTier = Iron`).

### Tier Penetration Resolution (`MinMetalToHit`)
When evaluating whether a weapon made of a custom material can damage `target`:
1. **`IgnoreMaterialCheck`** (`bool`, default `false`): If `true`, always bypasses `target.MinMetalToHit` (for ethereal/arcane materials).
2. **`CanHitTargets`** (`List<string>` / `List<int>`, optional): Exclusive target whitelist (resolved by Enemy ID, `MobileTypes` enum, normalized enemy name, or `DFCareer.EnemyGroups`, e.g., `["Daedra"]` or `["VampireAncient", "Lich"]`) that bypasses `MinMetalToHit` even when `EquivalentTier` is below the target's requirement.
3. **`CanHitTiers`** (`List<WeaponMaterialTypes>` / `List<string>` / `List<int>`, optional): Exclusive whitelist of `MinMetalToHit` tiers this material can bypass above its `EquivalentTier` (e.g., `EquivalentTier = Iron` + `CanHitTiers = ["Silver", "Daedric"]` hits Silver and Daedric gates while still failing against Mithril/Ebony gates).
4. **`EquivalentTier`** (`WeaponMaterialTypes`, default `Iron`): Baseline check (`target.MinMetalToHit <= EquivalentTier`).

### Offensive Target Dictionaries (Positive & Negative Values)
* **`DamageVsTarget`** (`Dictionary<string, int>`, alias `DamageVsGroup`): Flat damage bonus or penalty against matching targets (e.g., `{ "Daedra": 6, "Undead": -2 }`).
* **`ToHitVsTarget`** (`Dictionary<string, int>`, alias `ToHitVsGroup`): Flat to-hit % bonus or penalty against matching targets (e.g., `{ "Daedra": 15, "Animals": -10 }`).

## 4. Defensive Modifiers, Elemental/Poison Resistances & Multi-Piece Stacking

Custom materials support symmetric defensive bonuses and vulnerabilities for equipped armor and shields:

### Defensive, Elemental & Poison Properties

| Key | Type | Default | Description |
| :--- | :--- | :--- | :--- |
| **`DefenseToHitVsTarget`** | `Dictionary<string, int>` | Optional | Empty | Evasion/deflection bonus (`> 0` = harder to hit) or penalty (`< 0` = easier to hit) against matching attacker (`DefenseToHitVsGroup` accepted as alias). |
| **`DamageReductionVsTarget`** | `Dictionary<string, int>` | Optional | Empty | Flat physical damage reduction (`> 0`) or vulnerability (`< 0`) against matching attacker (`DamageReductionVsGroup` accepted as alias). |
| **`DefenseToHitVsWeaponType`** | `Dictionary<string, int>` | Optional | Empty | Evasion/deflection (`> 0`) or vulnerability (`< 0`) resolved via 3-tier Specific -> General First-Match-Wins: (1) weapon template name or custom `DamageTags`/`Tags`, (2) `"Blunt"`/`"Crushing"`, `"Slashing"`, `"Piercing"`, `"Unarmed"`, (3) `"Ranged"`/`"Melee"` or `"Edged"` (`DefenseToHitVsDamageType` accepted as alias). |
| **`DamageReductionVsWeaponType`** | `Dictionary<string, int>` | Optional | Empty | Flat physical damage reduction (`> 0`) or vulnerability (`< 0`) resolved via the same 3-tier Specific -> General First-Match-Wins weapon/damage-type hierarchy (`DamageReductionVsDamageType` accepted as alias). |
| **`DefenseToHitVsMaterial`** | `Dictionary<string, int>` | Optional | Empty | Evasion/deflection (`> 0`) or vulnerability (`< 0`) matched against the attacker weapon's exact custom `MaterialId`, `DisplayName`, or vanilla `WeaponMaterialTypes` name (no `EquivalentTier` fallback). |
| **`DamageReductionVsMaterial`** | `Dictionary<string, int>` | Optional | Empty | Flat physical damage reduction (`> 0`) or vulnerability (`< 0`) matched against the attacker weapon's exact custom `MaterialId`, `DisplayName`, or vanilla `WeaponMaterialTypes` name (no `EquivalentTier` fallback). |
| **`FlatDamageReduction`** | `int` | Optional | `0` | Unconditional flat physical damage reduction (`> 0`) or vulnerability (`< 0`) per equipped armor/shield piece. |
| **`SavingThrowModifiers`** | `Dictionary<string, int>` | `null` | Adds directly to DFU's `SavingThrow` d100 probability roll (`Fire`, `Frost`, `Shock`, `Magic`, `Poison`, `Disease`, `Paralysis`; supports positive and negative values). |
| **`ElementalDamageReduction`** | `Dictionary<string, int>` | `null` | Subtracts (`> 0`) or adds (`< 0`) **flat damage** directly on incoming elemental/magic/poison effects (`Fire`, `Frost`, `Shock`, `Magic`, `Poison`, `Disease`), independent of whether the saving throw succeeded. |
| **`PoisonDurationMultiplier`** | `float` | `1.0f` | Scales duration/ticks of incoming poison effects on the wearer (`< 1.0f` = faster poison clearance; `> 1.0f` = prolonged poison). |
| **`DefenseStackMode`** | `string` | `"VanillaParity"` | Controls multi-piece armor stacking (`"VanillaParity"`, `"PerPiece"`, or `"HighestOnly"`). |
| **`MaxStackBonus`** | `int` | `-1` (`unlimited`) | Optional cap on total stacked bonus when multiple pieces of this material are worn. |

### Multi-Piece Armor Stacking Modes (`DefenseStackMode`)
* **`"VanillaParity"` *(Default)*:**
  * Physical hit/damage defense (`DefenseToHitVsTarget`, `DamageReductionVsTarget`, `FlatDamageReduction`) checks the armor piece covering `struckBodyPart` (plus an equipped shield if it covers that body part).
  * Elemental, spell & poison properties (`SavingThrowModifiers`, `ElementalDamageReduction`, `PoisonDurationMultiplier`) apply across equipped pieces of that material (clamped by `MaxStackBonus` if `>= 0`).
* **`"PerPiece"`:** All equipped pieces of that material sum additively for both physical and elemental/poison defense (clamped by `MaxStackBonus` if `>= 0`).
* **`"HighestOnly"`:** Only the single strongest equipped piece of that material applies (no multi-slot stacking).

### Unified Target Key Resolution Order
All offensive and defensive target dictionaries (`DamageVsTarget`, `ToHitVsTarget`, `DamageReductionVsTarget`, `DefenseToHitVsTarget`, `CanHitTargets`) resolve keys in priority order:
1. **Enemy ID / `MobileTypes`:** Numeric ID (e.g., `"15"` or `15`) or `MobileTypes` enum name (`"Daedroth"`, `"Skeleton"`, `"VampireAncient"`).
2. **Normalized Enemy Name:** Case-insensitive trimmed match against `TextManager.Instance.GetLocalizedEnemyName(id)` and `enemy.Name` (supporting custom/modded monsters).
3. **Enemy Group (`DFCareer.EnemyGroups`):** `"Animals"`, `"Undead"`, `"Daedra"`, `"Humanoid"`, `"None"` (plus `"Fey"` / `"Atronachs"` helpers).

## 5. ModMessage Endpoints, Events & Console Testing

Target mod title: **`"CustomSkillFramework"`**

| Message | Payload Type | Callback Data | Description |
| :--- | :--- | :--- | :--- |
| **`RegisterMaterial`** | `Dictionary<string, object>` or `CustomMaterialDefinition` | `bool` (success) | Registers or updates a custom material definition (logs warning on replacement; rejects `MaterialValue < 10`). |
| **`UpdateMaterial`** | `Dictionary<string, object>` (`MaterialId` or `MaterialValue` + fields to patch) | `bool` (success) | Partially updates properties on an existing custom material in place. |
| **`UnregisterMaterial`** | `string` (`MaterialId`), `int` (`MaterialValue`), or `Dictionary<string, object>` | `bool` (removed) | Removes a registered custom material definition. |
| **`ApplyMaterial`** | `Dictionary<string, object>` (`Item` (`DaggerfallUnityItem`), `MaterialId` or `MaterialValue`) or `object[]` (`{ item, materialIdOrValue }`) | `bool` (success) | Applies `nativeMaterialValue`, formatted `"{DisplayName} {ItemName}"` name, `DyeColor`, and value/weight/condition multipliers to an item. |
| **`GetMaterial`** | `string` (`MaterialId`), `int` (`MaterialValue`), or `Dictionary<string, object>` | `Dictionary<string, object>` or `null` | Queries a registered material's properties, `Tags`, and `CustomProperties`. |
| **`GetRegisteredMaterials`** | *(null / ignored)* | `List<Dictionary<string, object>>` | Exports all currently registered custom materials. |
| **`GetEquippedCustomMaterials`** | *(null / ignored)* | `Dictionary<string, int>` | Returns active `MaterialId`s and equipped piece counts currently worn by the player. |
| **`RollCustomMaterialLoot`** | `ItemCollection` or `Dictionary<string, object>` (`Items`, optional `ForShop`, `ConversionChance`, `PlayerLevel`) | `int` (converted count) | Runs CSF's weighted loot/shop material conversion on an `ItemCollection` (deduplicated by `item.UID`; skips artifacts and arrows). |
| **`GetItemMaterial`** | `DaggerfallUnityItem` or `Dictionary<string, object>` (`Item`) | `Dictionary<string, object>` or `null` | Exports the registered custom material definition applied to `Item`, or `null` if vanilla/unregistered. |
| **`GetMaterialsByTag`** | `string` (`Tag`) or `Dictionary<string, object>` (`Tag`) | `List<Dictionary<string, object>>` | Returns all registered materials whose `Tags` list contains the specified tag (case-insensitive). |
| **`HasMaterial`** | `string` (`MaterialId`), `int` (`MaterialValue`), `DaggerfallUnityItem`, or `Dictionary<string, object>` | `bool` (exists) | Checks whether a material ID/value is registered or whether an item has a registered custom material. |
| **`CanMaterialHitTarget`** | `Dictionary<string, object>` (`Target` (`DaggerfallEntity`), plus `Item`, `MaterialId`, or `MaterialValue`) | `bool` (can hit) | Evaluates `MinMetalToHit`, `IgnoreMaterialCheck`, `CanHitTiers`, `CanHitTargets`, and `EquivalentTier` against `Target`. |
| **`CreateCustomMaterialItem`** | `Dictionary<string, object>` (`ItemGroup`, `TemplateIndex`, `MaterialId` or `MaterialValue`, optional `Count`) | `DaggerfallUnityItem` or `null` | Creates a new `DaggerfallUnityItem` (with optional stack `Count` if stackable) and applies the custom material in one call. |

### Emitted Gameplay Events
* **`OnMaterialHit`** & **`OnMaterialHit:<MaterialId>`** — Fired into `SkillEventTriggerSystem` whenever the player strikes an enemy with a custom-material weapon.
* **`OnMaterialKill`** & **`OnMaterialKill:<MaterialId>`** — Fired when a player-attributed enemy kill is dealt with a custom-material weapon.

### Console Command (`csf_test_material`)
* **`csf_test_material [optionalMaterialName] [optionalMaterialValue]`** (defaults to `"Bronze"` at `100`):
  * Registers a test material (`EquivalentTier = Iron`, `DamageModifier = 2`, `CanHitTargets = ["Daedra"]`, `DamageVsTarget = { "Daedra": 5 }`, `SavingThrowModifiers = { "Fire": 20 }`, `ElementalDamageReduction = { "Fire": 3 }`) and applies it to your currently equipped right-hand weapon (or spawns a new `"Bronze Longsword"` in your inventory if no weapon is equipped).

## 6. Third-Party Mod Compatibility & Load Order Notes

* **Combat Overhauls (`Roleplay Realism`, `Physical Combat & Armor Overhaul`, `Meaner Monsters`):**
  * CSF registers `FormulaHelper` overrides (`CalculateAttackDamage`, `SavingThrow`, `DamageEquipment`, `CalculateItemRepairCost`, `GetItemEnchantmentPower`) lazily and re-verifies override wrapping in `Start()`, chaining to any earlier-loaded combat mod when no custom material applies.
  * **Load Order:** Place **CustomSkillFramework** below global combat/formula overhaul mods so CSF wraps their `FormulaHelper` delegates cleanly.
* **Alchemy & Weapon Poison Mods (`Weapon Poisoning`, `Potion Overhaul`):**
  * Uses DFU's native `DaggerfallUnityItem.poisonType` and `FormulaHelper.InflictPoison`. Mods that allow applying poison bottles to weapons automatically respect `AllowPoison = false`, while innate `ApplyPoisonOnHit` works standalone without requiring a poison bottle mod.
* **Enchanting, Loot & Economy Mods (`Skill Books`, `Enchantment Overhaul`, `Repair Tools`):**
  * `ApplyMaterial` mutates standard `DaggerfallUnityItem` fields (`nativeMaterialValue`, `shortName`, `value`, `weightInKg`, `currentCondition`, `maxCondition`), so DFU's native save serializer, shops, banks, encumbrance, and repair windows handle custom-material items automatically.
  * Materials with `CanBeEnchanted = false` return `0` enchantment power in the Item Maker and are excluded from random magic loot generation.
* **First-Person Weapon & HUD Mods (`Weapon Widget`, custom weapon sprites):**
  * Setting `VisualMetalType` maps `MaterialValue >= 10` onto DFU's `FPSWeapon` metal tinting palette so first-person sprites tint properly without custom `.cif` atlases.
* **Loot & Merchant Mods:**
  * `CustomMaterialLootHook` automatically converts eligible weapons, armor, and shields (`IsArtifact == false`, excluding `Weapons.Arrow`) in `LootTables.OnLootSpawned`, `EnemyEntity.OnLootSpawned`, and `DaggerfallTradeWindow` using `MinPlayerLevel`, `DropWeight`, `AllowLoot`, `AllowShops`, and `TargetWeaponTags`. Mods generating custom containers can also invoke `RollCustomMaterialLoot` directly.
* **Crafting & Smithing Mods:**
  * Third-party crafting/smithing mods can discover all registered custom materials at runtime via `GetMaterial`, `GetRegisteredMaterials`, and `GetMaterialsByTag` (including `Tags` and `CustomProperties`) and create or format forged items with `CreateCustomMaterialItem` and `ApplyMaterial`.

### Complete Exhaustive Example (`RegisterMaterial` + Item Creation + Runtime Queries)

```csharp
var daedrabanePayload = new Dictionary<string, object>
{
    // Identity & Visuals
    { "MaterialId", "ExoticMaterials.Daedrabane" },
    { "MaterialValue", 105 }, // Or omit for deterministic auto-hash >= 1000
    { "DisplayName", "Daedrabane" },
    { "TooltipDescription", "Forged to pierce Daedric hides and resist hellfire." },
    { "EquivalentTier", "Iron" }, // Baseline MinMetalToHit tier
    { "VisualMetalType", "Silver" }, // First-person FPSWeapon sprite tint
    { "DyeColor", "Silver" },

    // Core Weapon, Armor, Repair & Loot/Shop Scaling
    { "DamageModifier", 2 },
    { "ToHitModifier", 15 },
    { "ArmorRating", 14 },
    { "WeaponEnchantmentMultiplier", 0.75f },
    { "ArmorEnchantmentMultiplier", 0.75f },
    { "CanBeEnchanted", true },
    { "ValueMultiplier", 2.5f },
    { "WeightMultiplier", 0.9f },
    { "ConditionMultiplier", 1.25f },
    { "ConditionLossMultiplier", 0.8f },
    { "RepairCostMultiplier", 1.5f },
    { "CanBeRepaired", true },
    { "UnrepairableMessage", "Only a master smith can reforge Daedrabane." },
    { "MinPlayerLevel", 8 },
    { "DropWeight", 0.75f },
    { "AllowLoot", true },
    { "AllowShops", true },

    // Offensive Tier Penetration & Target Modifiers (+ and -)
    { "IgnoreMaterialCheck", false },
    { "CanHitTiers", new List<string> { "Silver" } },
    { "CanHitTargets", new List<string> { "Daedra", "VampireAncient" } },
    { "DamageVsTarget", new Dictionary<string, int> { { "Daedra", 6 }, { "Animals", -2 } } },
    { "ToHitVsTarget", new Dictionary<string, int> { { "Daedra", 15 }, { "Animals", -5 } } },

    // Innate Poison & On-Hit Spell Effect
    { "AllowPoison", true },
    { "ApplyPoisonOnHit", "Serpent_Venom" },
    { "PoisonChance", 20 },
    { "BypassPoisonResistance", false },
    { "ApplyEffectOnHit", "Drain-Health" },
    { "EffectChance", 15 },
    { "EffectMagnitude", 5 },
    { "EffectDuration", 1 },

    // Defensive, Elemental & Poison Resistances
    { "DefenseToHitVsTarget", new Dictionary<string, int> { { "Daedra", 12 }, { "Undead", -5 } } },
    { "DamageReductionVsTarget", new Dictionary<string, int> { { "Daedra", 4 }, { "Undead", -2 } } },
    { "FlatDamageReduction", 1 },
    { "SavingThrowModifiers", new Dictionary<string, int> { { "Fire", 25 }, { "Frost", -15 }, { "Poison", 15 } } },
    { "ElementalDamageReduction", new Dictionary<string, int> { { "Fire", 4 }, { "Frost", -2 } } },
    { "PoisonDurationMultiplier", 0.75f },
    { "DefenseStackMode", "VanillaParity" }, // "VanillaParity", "PerPiece", or "HighestOnly"
    { "MaxStackBonus", 50 },

    // Cross-Mod Tagging, Callbacks & Open Metadata
    { "Tags", new List<string> { "Metallic", "Blessed", "AntiDaedra" } },
    { "TargetWeaponTags", new List<string> { "Polearm", "Blade" } },
    { "CustomProperties", new Dictionary<string, object>
        {
            { "Conductive", true },
            { "Consecrated", true },
            { "ForgeTier", 3 }
        }
    },
    { "OnEquipCallback", (Action<Dictionary<string, object>>)(ctx =>
        {
            DaggerfallUI.AddHUDText("Your Daedrabane gear hums with warded warmth.");
        })
    }
};

// 1. Register the material
ModManager.Instance.SendModMessage("CustomSkillFramework", "RegisterMaterial", daedrabanePayload);

// 2. Apply it to an existing weapon or armor item
DaggerfallUnityItem longsword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Steel);
ModManager.Instance.SendModMessage("CustomSkillFramework", "ApplyMaterial", new Dictionary<string, object>
{
    { "Item", longsword },
    { "MaterialId", "ExoticMaterials.Daedrabane" }
});
GameManager.Instance.PlayerEntity.Items.AddItem(longsword);

// 3. Or create a formatted custom-material item directly in one call
ModManager.Instance.SendModMessage("CustomSkillFramework", "CreateCustomMaterialItem", new Dictionary<string, object>
{
    { "ItemGroup", ItemGroups.Armor },
    { "TemplateIndex", (int)Armor.Cuirass },
    { "MaterialId", "ExoticMaterials.Daedrabane" }
}, (msg, data) =>
{
    if (data is DaggerfallUnityItem cuirass)
        GameManager.Instance.PlayerEntity.Items.AddItem(cuirass);
});

// 4. Query materials by tag or inspect an item's material
ModManager.Instance.SendModMessage("CustomSkillFramework", "GetMaterialsByTag", "AntiDaedra", (msg, data) =>
{
    var matches = data as List<Dictionary<string, object>>;
});

// 5. Dynamically patch a property later at runtime
ModManager.Instance.SendModMessage("CustomSkillFramework", "UpdateMaterial", new Dictionary<string, object>
{
    { "MaterialId", "ExoticMaterials.Daedrabane" },
    { "DamageModifier", 3 }
});
```

