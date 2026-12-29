# Custom Material API (v1.3) — Design Specification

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
  * CSF registers `FormulaHelper` overrides (`CalculateAttackDamage`, `CalculateArmorToHit`, `AdjustWeaponHitChanceMod`, `GetItemEnchantmentPower`, `DamageEquipment`, `SavingThrow`, `SavingThrowSpellEffect`, `CalculateTotalEffectCosts`, `ModifyEffectAmount`, `CalculateItemRepairCost`) **only after** at least one custom material is registered (or during `Start()` re-verification when a supported compatibility bridge is active), chaining to any earlier-loaded mod's override when no custom material applies.

## 2. `RegisterMaterial` Payload Schema (Vanilla Weapon & Armor Parity)

Send a `Dictionary<string, object>` (or `CustomMaterialDefinition`) to `"CustomSkillFramework"` with message **`"RegisterMaterial"`**:

| Key | Type | Required? | Default | Description |
| :--- | :--- | :--- | :--- | :--- |
| **`MaterialId`** | `string` | **Yes** | — | Unique identifier (e.g., `"BronzeMod.Bronze"`, `"LoreMod.ColdIron"`). Case-insensitive. |
| **`MaterialValue`** | `int` | Optional | Auto-hash `>= 1000` | Numeric `nativeMaterialValue` (`>= 10` required if specified; `< 10` rejected). |
| **`DisplayName`** | `string` | Recommended | `MaterialId` | Material prefix used when formatting item names (e.g., `"Bronze"` -> `"Bronze Longsword"`). |
| **`TooltipDescription`** | `string` | Optional | Auto-summary | Default summary line(s) injected into inventory **Item Info** popups (`CustomSkillItemTooltipHook`) when no slot-specific override is set. Set to `""` to suppress. |
| **`WeaponTooltipDescription`** | `string` | Optional | `TooltipDescription` | Optional weapon-specific Info-mode summary line(s) shown when inspecting weapons (`ItemGroups.Weapons`). Set to `""` to suppress specifically on weapons. |
| **`ArmorTooltipDescription`** | `string` | Optional | `TooltipDescription` | Optional armor/shield-specific Info-mode summary line(s) shown when inspecting armor or shields (`ItemGroups.Armor`). Set to `""` to suppress specifically on armor/shields. |
| **`EquivalentTier`** | `WeaponMaterialTypes` / `string` / `int` | Optional | `Iron` | Baseline vanilla metal tier used against `MinMetalToHit` checks (`Iron`, `Steel`, `Silver`, `Elven`, `Dwarven`, `Mithril`, `Adamantium`, `Ebony`, `Orcish`, `Daedric`). |
| **`VisualMetalType`** | `MetalTypes` / `string` / `int` | Optional | `None` | Fallback first-person `FPSWeapon` vanilla metal palette (`MetalTypes`) when `WeaponTintColor` is omitted. Does not alter weapon or armor silhouette shapes. |
| **`WeaponTintColor`** | `string` (HTML/hex color) | Optional | `""` | Optional RGB/hex tint applied strictly to the metal blade palette indices (`0x70..0x7F`) of first-person `FPSWeapon` sprites via a cached atlas, leaving hands, gloves, and hilts untinted (e.g., `"#7CF28E"`). Falls back to `MetalTintColor` if omitted; supersedes `VisualMetalType` and `MetalDyeColor` on first-person weapons. |
| **`MetalTintColor`** | `string` (HTML/hex color) | Optional | `""` | Optional RGB/hex tint applied strictly to metallic surfaces (`0x70..0x7F` on vanilla sprites; neutral metallic studs, rivets, trim, and blades on `RoleplayRealism-Items` `513`–`514`, `520`–`526`) via `ItemHelper`, leaving brown leather/fur bodies and wooden hafts natural (`ItemTintColor` and `ArmorTintColor` accepted as aliases). Supersedes `MetalDyeColor`. |
| **`VanillaArmorTintColor`** | `string` (HTML/hex color) | Optional | `""` | Optional metallic RGB/hex tint override for vanilla `245..252` body armor sprites (both standalone vanilla armor and injected vanilla silhouettes inside CAP), allowing brighter tints to compensate for darker vanilla armor base pixels while falling back to `MetalTintColor` when omitted. |
| **`CapArmorTintColor`** | `string` (HTML/hex color) | Optional | `""` | Optional metallic RGB/hex tint override for native CAP `112350..112357` armor sprites, falling back to `MetalTintColor` when omitted. |
| **`MetalDyeColor`** | `DyeColors` / `string` / `int` | Optional | `DyeColors.Unchanged` | Fallback vanilla palette dye applied to metallic surfaces when `MetalTintColor` is omitted (`DyeColor` accepted as alias; automatically composed with `LeatherTintColor` / `LeatherDyeColor` when both are set). |
| **`LeatherTintColor`** | `string` (HTML/hex color) | Optional | `""` | Optional RGB/hex tint applied to non-metal leather, fur, and shoe surfaces (vanilla brown/tan ramps while preserving paperdoll skin and metallic plates; warm brown leather/fur pixels on `RoleplayRealism-Items` `520`–`526`). Can be combined with `MetalTintColor` or `MetalDyeColor` for two-tone armor. |
| **`LeatherDyeColor`** | `DyeColors` / `string` / `int` | Optional | `DyeColors.Unchanged` | Fallback `DyeColors` preset mapped onto leather/fur surfaces when `LeatherTintColor` is omitted. |
| **`VisualArmorTypes`** | `List<string>` or comma-separated `string` | Optional | Auto from `ArmorRating` | Armor paperdoll silhouette families (`"Plate"`, `"Chain"`, `"Leather"`, `"Fur"`/`"Hide"`, `"Brigandine"`, `"Mail"`, or vanilla `ArmorMaterialTypes` names) with optional inline variant indices and mod-scope qualifiers (`"Leather:0"`, `"Plate:2,3"`, `"Leather:Vanilla"`, `"Leather:RRI"`, `"Plate:CAP"`, `"Plate:CAP,4"`, `"Plate:2:vanilla"`). Inline `:variant` qualifiers take precedence over top-level `ArmorVariants`/`ArmorVariant` for that family; `:Vanilla`, `:RRI`, and `:CAP` scope silhouettes to vanilla DFU, `RoleplayRealism-Items` (`520..526`), or `Configurable Armor Progression` (`1300..1306`). Unrecognized/future types (e.g., `"Scale"`) are ignored rather than falling back to Leather; multiple valid entries roll randomly; falls back to `ArmorRating >= 7` Plate, `>= 4` Chain, `< 4` Leather (`ArmorMaterialTypes`, `VisualArmorType`, `ArmorMaterialType` accepted as aliases). |
| **`ArmorVariant`** | `int` | Optional | `-1` | Pins a single specific paperdoll variant index within the resolved `VisualArmorTypes` family (clamped safely to each armor slot's valid variant count; `-1` = fall back to `ArmorVariants` or random family variant). |
| **`ArmorVariants`** | `List<int>` or comma-separated `string` | Optional | Empty (`[]`) | Optional list of allowed paperdoll variant indices to choose from (e.g., `new List<int> { 1, 2 }` or `"1, 2"`), overriding `ArmorVariant` when non-empty and falling back to random family selection when empty (`ArmorVariantList` accepted as alias). |
| **`DamageModifier`** | `int` | Optional | `0` | Flat weapon damage bonus/penalty (vanilla range: `-1` Iron to `+6` Daedric). |
| **`ToHitModifier`** | `int` | Optional | `DamageModifier * 10` | Flat weapon to-hit percentage bonus/penalty (defaults to `DamageModifier * 10` for vanilla parity). |
| **`SvaToHitModifier`** | `int?` | Optional | `null` (SVA inverted curve) | Optional explicit weapon to-hit modifier used **only** when **SphincterVision Attacks!** is active. When omitted (`null`), SVA's inverted accuracy curve `(DamageModifier - 1) * -2` applies automatically. |
| **`ArmorRating`** | `int` | Optional | `0` | Base armor rating for non-shield armor items (vanilla: `3` Leather, `6` Chain, `7` Iron .. `21` Daedric; halved automatically for armor artifacts). |
| **`ShieldArmorRating`** | `int` | Optional | `0` | Additional armor rating added on top of a shield's vanilla bonus (`+1` Buckler, `+2` Round, `+3` Kite, `+4` Tower; halved for shield artifacts). Defaults to `0` (pure vanilla shield armor values). |
| **`WeaponEnchantmentMultiplier`** | `float` | Optional | `0f` | Weapon enchantment capacity scaling (`basePower + Floor(basePower * mult)`, vanilla: `-0.25f` Iron to `+2.0f` Daedric). |
| **`ArmorEnchantmentMultiplier`** | `float` | Optional | `WeaponEnchantmentMultiplier` | Armor enchantment capacity scaling (`basePower + Floor(basePower * mult)`). |
| **`CanBeEnchanted`** | `bool` | Optional | `true` | If `false`, items of this material have `0` enchantment capacity and are skipped by random magic loot (`CustomSkillLootHook`). |
| **`AllowPoison`** | `bool` | Optional | `true` | If `false`, blocks player weapon poisoning (`weapon.poisonType = Poisons.None`) on items of this material. |
| **`ApplyPoisonOnHit`** | `Poisons` / `string` / `int` | Optional | `Poisons.None` | Innate poison inflicted on damaging hits (`Nux_Vomica`, `Arsenic`, `Serpent_Venom`, etc., without consuming the weapon). |
| **`PoisonChance`** | `int` | Optional | `0` | Percentage chance (`0–100`) per damaging hit to inflict `ApplyPoisonOnHit`. |
| **`BypassPoisonResistance`** | `bool` | Optional | `false` | If `true`, innate `ApplyPoisonOnHit` bypasses the target's poison saving throw. |
| **`ApplyEffectOnHit`** | `string` | Optional | `null` | Optional single DFU `IEntityEffect` key (e.g., `"Paralyze"`, `"Drain-Health"`, `"Silence"`, or custom effect key) triggered on damaging hits (kept for backward compatibility; evaluates alongside `OnHitEffects`). |
| **`EffectChance`** | `int` | Optional | `0` | Percentage chance (`0–100`) per damaging hit to inflict `ApplyEffectOnHit`. |
| **`EffectMagnitude`** | `int` | Optional | `5` | Base magnitude/potency passed to `ApplyEffectOnHit`. |
| **`EffectDuration`** | `int` | Optional | `1` | Base duration (in magic rounds) passed to `ApplyEffectOnHit`. |
| **`OnHitEffects`** | `List<Dictionary<string, object>>` | Optional | `[]` | Declarative list of multi-effect on-hit entries (`EffectKey`, `Chance`, `Magnitude`, `Duration`, `BypassSavingThrows`). Each entry rolls independently on damaging hits. |
| **`EquippedEffects`** | `List<Dictionary<string, object>>` | Optional | `[]` | Declarative list of constant/equipped magic effect entries (`EffectKey`, `Magnitude`, `Duration`, `RequireWielded`, `StackAcrossPieces`). Automatically activated while an unbroken (`currentCondition > 0`) item of this material is equipped or wielded, and automatically removed when unequipped or broken. |
| **`ValueMultiplier`** | `float` | Optional | `1.0f` | Gold value multiplier applied by `ApplyMaterial`. |
| **`WeightMultiplier`** | `float` | Optional | `1.0f` | Weight multiplier applied by `ApplyMaterial`. |
| **`ConditionMultiplier`** | `float` | Optional | `1.0f` | Max/current hit-point condition multiplier applied by `ApplyMaterial`. |
| **`ConditionLossMultiplier`** | `float` | Optional | `1.0f` | Base wear-rate multiplier for armor/shields—and fallback for weapons when `WeaponConditionLossMultiplier` is omitted (`> 1.0f` = brittle like Glass; `< 1.0f` = durable like Adamantium; `0.0f` = indestructible). Negative values log a warning and clamp to `1.0f`. |
| **`WeaponConditionLossMultiplier`** | `float` | Optional | `ConditionLossMultiplier` | Optional base wear-rate multiplier specifically for weapons of this material, allowing weapons and armor of the same material to degrade at different baseline rates. Negative values log a warning and clamp to `1.0f`. |
| **`ConditionLossMultiplierVsWeaponType`** | `Dictionary<string, float>` | Optional | Empty | Granular physical condition-loss multiplier resolved via the 3-tier Specific -> General weapon hierarchy (`ConditionLossMultiplier * typeMult` for armor/shields matching the incoming weapon; `EffectiveWeaponConditionLossMultiplier * typeMult` for weapons matching their own type/tags). Negative entries log a warning and clamp to `1.0f`. |
| **`ConditionLossMultiplierVsElement`** | `Dictionary<string, float>` | Optional | Empty | Granular elemental/magical condition-loss multiplier applied per equipped armor/shield piece on every hostile damage tick (`ConditionLossMultiplier * elementMult`, matched by `EffectKey`, `ElementType`, or `"Elemental"`/`"All"`). Negative entries log a warning and clamp to `1.0f`. |
| **`RepairCostMultiplier`** | `float` | Optional | `1.0f` | Gold repair cost multiplier at Smiths/Temples (`CalculateItemRepairCost`). |
| **`SpellCostPenaltyMultiplier`** | `float` | Optional | `1.0f` | Scales armor/weapon spell-cost penalties (and inverts staff arcane focus discounts) when **MightyMagick**'s `EquipmentPenalty` module is active (`0.0f` = no penalty). |
| **`CanBeRepaired`** | `bool` | Optional | `true` | If `false`, blocks Smiths/Temples from repairing items of this material and displays `UnrepairableMessage`. |
| **`UnrepairableMessage`** | `string` | Optional | `"This item cannot be repaired."` | Custom feedback message shown when a player attempts to repair an item with `CanBeRepaired = false`. |
| **`MinPlayerLevel`** | `int` | Optional | `1` | Minimum player level for random loot/shop material rolls. |
| **`DropWeight`** | `float` | Optional | `1.0f` | Relative selection weight when rolling among eligible materials (`<= 0` disables automatic loot/shop selection). |
| **`AllowLoot`** | `bool` | Optional | `true` | Controls whether `CustomMaterialLootHook` can roll this material onto dungeon and enemy loot drops. |
| **`AllowShops`** | `bool` | Optional | `true` | Controls whether `CustomMaterialLootHook` can roll this material into merchant inventories (`DaggerfallTradeWindow`). |
| **`OnEquipCallback`** | `Action<Dictionary<string, object>>` | Optional | `null` | Invoked when an item of this material is equipped (`Player`, `Item`, `MaterialId`, `MaterialValue`). |
| **`OnUnequipCallback`** | `Action<Dictionary<string, object>>` | Optional | `null` | Invoked when an item of this material is unequipped or breaks (`Player`, `Item`, `MaterialId`, `MaterialValue`). |
| **`Tags`** | `List<string>` | Optional | `null` | Case-insensitive material tags (e.g., `["Metallic", "Conductive", "AntiMagic"]`) exposed to other mods. |
| **`TargetWeaponTags`** | `List<string>` | Optional | `null` | Optional weapon whitelist tags that filter automatic loot/shop conversion on weapons (`"Weapon"`, `"Vanilla"`, `"RRI"`, weapon skill/type names like `"Blade"`, `"Axe"`, `"Blunt"`, `"Flail"`, or `ItemTemplate.name` substrings) and opt into tag-based weapon bindings (`AllowedMaterialTags`). Pass `["None"]` to explicitly exclude all weapons. |
| **`TargetArmorTags`** | `List<string>` | Optional | `null` | Optional armor/shield whitelist tags that filter automatic loot/shop conversion on armor and shields (`"Armor"`, `"Shield"`, `"Vanilla"`, `"RRI"`, `"Leather"`, `"Chain"`, `"Plate"`, `"Mail"`, `"Brigandine"`, or template names like `"Cuirass"`, `"Jerkin"`, `"Hauberk"`). Pass `["None"]` to explicitly exclude all armor and shields. |
| **`ExcludeWeaponTags`** | `List<string>` | Optional | `null` | Optional weapon blacklist tags using the same vocabulary as `TargetWeaponTags` (`"Dagger"`, `"Bow"`, `"Staff"`, `"RRI"`, `"Vanilla"`, template substrings, etc.). Blacklist matches always take precedence over `TargetWeaponTags`. |
| **`ExcludeArmorTags`** | `List<string>` | Optional | `null` | Optional armor/shield blacklist tags using the same vocabulary as `TargetArmorTags` (`"Shield"`, `"Helm"`, `"Boots"`, `"RRI"`, `"Vanilla"`, template substrings, etc.). Blacklist matches always take precedence over `TargetArmorTags`. |
| **`CustomProperties`** | `Dictionary<string, object>` | Optional | `null` | Open-ended arbitrary key-value metadata exposed via `GetMaterial` and callbacks so third-party mods can inspect custom material traits. |

## 3. Offensive Tier Penetration & Target-Specific Modifiers

Custom materials support both baseline tier penetration (`EquivalentTier`) and exclusive overrides so a material can act as a specialized bane or weak material against specific tiers or creatures (e.g., *Daedra-bane Iron* that hits Daedra despite having `EquivalentTier = Iron`).

### Tier Penetration Resolution (`MinMetalToHit`)
When evaluating whether a weapon made of a custom material can damage `target`:
1. **`IgnoreMaterialCheck`** (`bool`, default `false`): If `true`, always bypasses `target.MinMetalToHit` (for ethereal/arcane materials).
2. **`CanHitTargets`** (`List<string>` / `List<int>`, optional): Exclusive target whitelist (resolved by Enemy ID, `MobileTypes` enum, normalized enemy name, or `DFCareer.EnemyGroups`, e.g., `["Daedra"]` or `["VampireAncient", "Lich"]`) that bypasses `MinMetalToHit` even when `EquivalentTier` is below the target's requirement.
3. **`CanHitTiers`** (`List<WeaponMaterialTypes>` / `List<string>` / `List<int>`, optional): Exclusive whitelist of `MinMetalToHit` tiers this material can bypass above its `EquivalentTier` (e.g., `EquivalentTier = Iron` + `CanHitTiers = ["Silver", "Daedric"]` hits Silver and Daedric gates while still failing against Mithril/Ebony gates).
4. **`EquivalentTier`** (`WeaponMaterialTypes`, default `Iron`): Baseline check (`target.MinMetalToHit <= EquivalentTier`).

### Offensive Target Dictionaries (Additive & Multiplicative)
* **`DamageVsTarget`** (`Dictionary<string, int>`, alias `DamageVsGroup`): Flat damage bonus or penalty against matching targets (e.g., `{ "Daedra": 6, "Undead": -2 }`).
* **`DamageMultiplierVsTarget`** (`Dictionary<string, float>`): Multiplicative outgoing weapon damage scaler applied **after** flat `DamageModifier` and `DamageVsTarget` (e.g., `{ "Daedra": 1.5f, "Animals": 0.5f }`; matching creature-specific and group keys multiply together; negative entries clamp to `1.0f`).
* **`ToHitVsTarget`** (`Dictionary<string, int>`, alias `ToHitVsGroup`): Flat to-hit % bonus or penalty against matching targets (e.g., `{ "Daedra": 15, "Animals": -5 }`).

## 4. Defensive Modifiers, Elemental/Poison Resistances & Multi-Piece Stacking

Custom materials support symmetric defensive bonuses and vulnerabilities for equipped armor and shields:

### Defensive, Elemental & Poison Properties

| Key | Type | Default | Description |
| :--- | :--- | :--- | :--- |
| **`DefenseToHitVsTarget`** | `Dictionary<string, int>` | Empty | Evasion/deflection bonus (`> 0` = harder to hit) or penalty (`< 0` = easier to hit) against matching attacker (`DefenseToHitVsGroup` accepted as alias). |
| **`DamageReductionVsTarget`** | `Dictionary<string, int>` | Empty | Flat physical damage reduction (`> 0`) or vulnerability (`< 0`) against matching attacker (`DamageReductionVsGroup` accepted as alias). |
| **`DefenseToHitVsWeaponType`** | `Dictionary<string, int>` | Empty | Evasion/deflection (`> 0`) or vulnerability (`< 0`) resolved via 3-tier Specific -> General First-Match-Wins: (1) weapon template name or custom `DamageTags`/`Tags`, (2) `"Blunt"`/`"Crushing"`, `"Slashing"`, `"Piercing"`, `"Unarmed"`, (3) `"Ranged"`/`"Melee"` or `"Edged"` (`DefenseToHitVsDamageType` accepted as alias). |
| **`DamageReductionVsWeaponType`** | `Dictionary<string, int>` | Empty | Flat physical damage reduction (`> 0`) or vulnerability (`< 0`) resolved via the same 3-tier Specific -> General First-Match-Wins weapon/damage-type hierarchy (`DamageReductionVsDamageType` accepted as alias). |
| **`DamageMultiplierVsWeaponType`** | `Dictionary<string, float>` | Empty | Multiplicative physical damage scaler applied **after** flat `DamageReductionVsWeaponType` (`< 1.0f` = resistance, `> 1.0f` = vulnerability, `0.0f` = physical immunity). Follows `DefenseStackMode` body-part scoping; negative entries clamp to `1.0f`. |
| **`DefenseToHitVsMaterial`** | `Dictionary<string, int>` | Empty | Evasion/deflection (`> 0`) or vulnerability (`< 0`) matched against the attacker weapon's exact custom `MaterialId`, `DisplayName`, or vanilla `WeaponMaterialTypes` name (no `EquivalentTier` fallback). |
| **`DamageReductionVsMaterial`** | `Dictionary<string, int>` | Empty | Flat physical damage reduction (`> 0`) or vulnerability (`< 0`) matched against the attacker weapon's exact custom `MaterialId`, `DisplayName`, or vanilla `WeaponMaterialTypes` name (no `EquivalentTier` fallback). |
| **`FlatDamageReduction`** | `int` | `0` | Unconditional flat physical damage reduction (`> 0`) or vulnerability (`< 0`) per equipped armor/shield piece. |
| **`SavingThrowModifiers`** | `Dictionary<string, int>` | `null` | Adds directly to DFU's `SavingThrow` d100 probability roll (`Fire`, `Frost`, `Shock`, `Magic`, `Poison`, `Disease`, `Paralysis`; supports positive and negative values). |
| **`ElementalDamageReduction`** | `Dictionary<string, int>` | `null` | Subtracts (`> 0`) or adds (`< 0`) **flat damage** directly on incoming elemental/magic/poison effects (`Fire`, `Frost`, `Shock`, `Magic`, `Poison`, `Disease`), independent of whether the saving throw succeeded. |
| **`ElementalDamageMultiplier`** | `Dictionary<string, float>` | Empty | Multiplies incoming elemental/magic effect damage **after** flat `ElementalDamageReduction` (matched by `EffectKey`, `ElementType`, or `"Elemental"`/`"All"`). Under `VanillaParity`, scales proportionally by full-set armor coverage (`Cuirass 25%`, `Greaves 20%`, `Helm/Gauntlets/Boots/Pauldrons 11%`, `Shield 15%`); under `HighestOnly`, uses the single strongest deviation; under `PerPiece`, multiplies per piece. Negative entries clamp to `1.0f`. |
| **`PoisonDurationMultiplier`** | `float` | `1.0f` | Scales duration/ticks of incoming poison effects on the wearer (`< 1.0f` = faster poison clearance; `> 1.0f` = prolonged poison). |
| **`DefenseStackMode`** | `string` | `"VanillaParity"` | Controls multi-piece armor stacking (`"VanillaParity"`, `"PerPiece"`, or `"HighestOnly"`). |
| **`MaxStackBonus`** | `int` | `-1` (`unlimited`) | Optional cap on total stacked bonus when multiple pieces of this material are worn. |

### Multi-Piece Armor Stacking Modes (`DefenseStackMode`)
* **`"VanillaParity"` *(Default)*:**
  * Physical hit/damage defense (`DefenseToHitVsTarget`, `DamageReductionVsTarget`, `FlatDamageReduction`) checks the armor piece covering `struckBodyPart` (plus an equipped shield if it covers that body part).
  * Elemental, spell & poison properties (`SavingThrowModifiers`, `ElementalDamageReduction`, `PoisonDurationMultiplier`) apply across equipped pieces of that material (clamped by `MaxStackBonus` if `>= 0`).
* **`"PerPiece"`:** All equipped pieces of that material sum additively for both physical and elemental/poison defense (clamped by `MaxStackBonus` if `>= 0`).
* **`"HighestOnly"`:** Only the single strongest equipped piece of that material applies (no multi-slot stacking).

### Unified Target Key Resolution Order (Additive Across Matching Traits)
All offensive and defensive target dictionaries (`DamageVsTarget`, `ToHitVsTarget`, `DamageReductionVsTarget`, `DefenseToHitVsTarget`, `CanHitTargets`) resolve keys in priority order and sum additively when an entity belongs to multiple matching categories:
1. **Enemy ID / `MobileTypes`:** Numeric ID (e.g., `"15"` or `15`) or `MobileTypes` enum name (`"Daedroth"`, `"Skeleton"`, `"VampireAncient"`).
2. **Normalized Enemy Name:** Case-insensitive trimmed match against `TextManager.Instance.GetLocalizedEnemyName(id)` and `enemy.Name` (supporting custom/modded monsters).
3. **Enemy Group (`DFCareer.EnemyGroups`):** `"Animals"`, `"Undead"`, `"Daedra"`, `"Humanoid"`, `"None"` (plus `"Fey"` / `"Atronachs"` helpers).

### Weapon-Type & Material Defense Resolution Order
* **`DamageReductionVsWeaponType` & `DefenseToHitVsWeaponType` (3-Tier Specific -> General, First-Match Wins):**
  1. **Tier 1 — Specific Weapon / Custom Tag:** Exact weapon template/enum name (`"Warhammer"`, `"Battle_Axe"`, `"Battle Axe"`) or custom `DamageTags` / `Tags` on the weapon's material (`"Polearm"`, `"Whip"`, etc.).
  2. **Tier 2 — Martial Damage Type:** `"Blunt"` (alias `"Crushing"` via `isBluntWeapon`), `"Piercing"` (`ShortBlade` / `Archery`), `"Slashing"` (`LongBlade` / `Axe`), or `"Unarmed"` (`weapon == null`; does not fall back to `"Blunt"`).
  3. **Tier 3 — Broad Delivery / Vanilla Class:** `"Ranged"` vs. `"Melee"`, or `"Edged"` (`!isBluntWeapon`).
* **`DamageReductionVsMaterial` & `DefenseToHitVsMaterial` (Exact Match):**
  * Matches the attacker weapon's custom `MaterialId` or `DisplayName` (or vanilla `WeaponMaterialTypes` name such as `"Iron"`, `"Silver"`, `"Daedric"`), without falling back to `EquivalentTier`. Composes additively with `VsTarget` and `VsWeaponType`.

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
| **`RollCustomMaterialLoot`** | `ItemCollection` or `Dictionary<string, object>` (`Items`, optional `ForShop` (`bool`), `ConversionChance` (`float`), `PlayerLevel` (`int`)) | `int` (converted count) | Runs CSF's weighted loot/shop material conversion on an `ItemCollection` (deduplicated by `item.UID`; skips artifacts and arrows). |
| **`GetItemMaterial`** | `DaggerfallUnityItem` or `Dictionary<string, object>` (`Item`) | `Dictionary<string, object>` or `null` | Exports the registered custom material definition applied to `Item`, or `null` if vanilla/unregistered. |
| **`GetMaterialsByTag`** | `string` (`Tag`) or `Dictionary<string, object>` (`Tag`) | `List<Dictionary<string, object>>` | Returns all registered materials whose `Tags` list contains the specified tag (case-insensitive). |
| **`HasMaterial`** | `string` (`MaterialId`), `int` (`MaterialValue`), `DaggerfallUnityItem`, or `Dictionary<string, object>` | `bool` (exists) | Checks whether a material ID/value is registered or whether an item has a registered custom material. |
| **`CanMaterialHitTarget`** | `Dictionary<string, object>` (`Target` (`DaggerfallEntity`), plus `Item`, `MaterialId`, or `MaterialValue`) | `bool` (can hit) | Evaluates `MinMetalToHit`, `IgnoreMaterialCheck`, `CanHitTiers`, `CanHitTargets`, and `EquivalentTier` against `Target`. |
| **`CreateCustomMaterialItem`** | `Dictionary<string, object>` (`ItemGroup`, `TemplateIndex`, `MaterialId` or `MaterialValue`, optional `Count`, `Gender`, `Race`) | `DaggerfallUnityItem` or `null` | Creates a new `DaggerfallUnityItem` (with optional stack `Count` if stackable, and `Gender`/`Race` for armor visuals) and applies the custom material in one call. |

### Emitted Gameplay Events
* **`OnMaterialHit`** & **`OnMaterialHit:<MaterialId>`** — Fired into `SkillEventTriggerSystem` whenever the player strikes an enemy with a custom-material weapon.
* **`OnMaterialKill`** & **`OnMaterialKill:<MaterialId>`** — Fired when a player-attributed enemy kill is dealt with a custom-material weapon.

### Console Commands (`csf_test_material`, `csf_apply_material`, `csf_test_rri_armor`, `csf_materials`, `csf_remove_material`)
* **`csf_test_material [optionalMaterialId] [optionalDisplayName...] [optional hybrid|weapon|armor|poison]`**:
  * Registers a sample custom material via `ModMessage` (presets: `hybrid` / `both`, `weapon`, `armor`, `poison`; defaults to Astral Steel hybrid material).
* **`csf_apply_material [materialIdOrName...] [optionalItemType]`**:
  * Applies a registered custom material to your currently equipped weapon/armor or spawns a new item with it in your inventory (vanilla: `sword`, `dagger`, `axe`, `mace`, `bow`, `cuirass`, `helm`, `shield`, `boots`, `gauntlets`, `greaves`, `pauldrons`; `RoleplayRealism-Items`: `archersaxe`, `lightflail`, `hauberk`, `chausses`, `leftspaulder`, `rightspaulder`, `sollerets`, `jerkin`, `cuisse`, `brighelmet`, `brigboots`, `briggloves`, `leftvambrace`, `rightvambrace`; `Roleplay and Realism Items Armor Adds`: `coif`, `mitts`).
* **`csf_test_rri_armor [leather|fur|materialIdOrName...] [all]`**:
  * Spawns `RoleplayRealism-Items` armor sets (`515`–`526` custom-material armors plus `520`–`526` Leather and Fur reference sets) when `RoleplayRealism-Items` is active.
* **`csf_test_leather_dye`**:
  * Spawns 5 distinctly dyed test sets (**Vanilla Leather** in Emerald Green plus all 4 `RoleplayRealism-Items` base armor sets: **Mail** in Cobalt Blue + Hot Pink leather, **Brigandine** in Crimson + Gold studs, **R&R Leather** in Amethyst, and **R&R Fur** in Glacier Cyan).
* **`csf_materials`**:
  * Displays all registered custom materials, stats, multipliers, and equipped piece counts.
* **`csf_remove_material [materialIdOrName...]`**:
  * Unregisters a custom material by `MaterialId` or `DisplayName` via `ModMessage`.

## 6. Third-Party Mod Compatibility & Load Order Notes

* **Combat Overhauls (`SphincterVision Attacks!`, `Roleplay Realism`, `Physical Combat & Armor Overhaul`, `Meaner Monsters`):**
  * CSF registers `FormulaHelper` overrides (`CalculateAttackDamage`, `CalculateArmorToHit`, `AdjustWeaponHitChanceMod`, `SavingThrow`, `SavingThrowSpellEffect`, `ModifyEffectAmount`, `DamageEquipment`, `CalculateItemRepairCost`, `GetItemEnchantmentPower`) lazily and re-verifies override wrapping in `Start()`, chaining to any earlier-loaded combat mod when no custom material applies.
  * **SphincterVision Attacks! (SVA v2.9):** When SVA is active, pure vanilla gear without neutralized placeholder career skills executes SVA's native `CalculateAttackDamage` directly (`0` overhead). Whenever a custom material weapon/armor/shield or neutralized placeholder career skill is involved, `SvaAttackPipeline` executes SVA's full combat pipeline (inverted weapon accuracy or explicit `SvaToHitModifier`, Combat Prowess, 1H/2H Strength scaling, Critical Strike, Backstab, Silver/Spriggan creature rules, `AlwaysHit`, `MaterialsAccuracy`, `MaxDmgCrit`, `MonsterCriticals`, `SkilledPoison`, `PlayerDamage`, `EnemyDamage`, and `EnemySkill`) alongside all CSF material modifiers, Combat HUD telemetry (`ArmorAbsorb -N [SVA]` + `[SVA Inlined]`), and single VCEH event emission, while adapting SVA's `CalculateProficiencyModifiers` / `CalculateRacialModifiers` return tuples automatically.
  * **SVA Optional Companion Modules (`SphincterVision Attacks! Short Bow` & `SphincterVision Improved Shields`):**
    * **Short Bow Module (`GUID: a735f9fc-54de-4a9e-83a7-605298b02b64`):** Detected independently (`SvaCompatBridge.IsShortBowModuleActive`). Custom-material `Short_Bow` weapons dynamically read the module's updated `2–14` (or R&R-Items) base damage bounds across `SvaAttackPipeline`, `MaterialWeaponCombatResolver`, and Combat HUD telemetry.
    * **Improved Shields Module (`GUID: 9244054d-d7d9-4ef9-a61c-ef1967231648`):** Detected independently (`SvaCompatBridge.IsImprovedShieldsActive`). CSF aligns shield body-part coverage (`Buckler`: `LeftArm, Hands`; `Round`: `+Chest`; `Kite`: `+Chest, Legs`; `Tower`: `Head, LeftArm, Chest, Hands, Legs` — excluding `RightArm` and `Feet`) across both vanilla (`109`–`112`) and `ShieldChangeMod.Items` (`877`–`880`) templates, and prevents `ShieldChange`'s `default (-2 + 3 = 1)` AC fallback on converted custom-material shields by scaling base shield AR from `EquivalentTier` (`Iron -1` .. `Daedric +6` plus `+3`, clamped `>= 1`) plus `ShieldArmorRating` (halved for artifacts).
  * **Physical Combat and Armor Overhaul (PCAO v1.44):** When PCAO (`GUID: 5a0317fc-6006-44f3-b269-09c77398ca70`) has `armorHitFormulaRedone` active, pure vanilla combat without neutralized placeholder career skills passes directly to PCAO's `CalculateAttackDamage` (`0` overhead). Whenever a custom material or neutralized placeholder career skill is involved, `PcaoAttackPipeline` delegates stance, proficiency, racial, stat, skill, crit, backstab, and condition math directly to PCAO's own sub-formulas while mapping custom weapon accuracy (`SvaToHitModifier ?? (DamageModifier * 2 + 2)`), Silver/Undead `2x` rules, `softMaterialRequirements` / `CanHitTargets`, custom armor & shield `1..10` percentage mitigation tiers (skipping `PlayerEntity.ArmorValues` AC sync so AC evasion never double-dips), under-armor shield block comparison, `ConditionLossMultiplier` / `fadingEnchantedItems` durability wear, Combat HUD (`[PCAO Inlined]`), and single VCEH event emission.
  * **Load Order (Full Combat / Item / TOB Stack):** Load **Vanilla Combat Event Handler** -> **RoleplayRealism** -> **Meaner Monsters** / **SphincterVision Attacks!** / **PhysicalCombatAndArmorOverhaul** -> **SphincterVision Attacks! Short Bow** / **SphincterVision Improved Shields** -> **RoleplayRealism-Items** -> **Tome of Battle** -> **Weapon Widget** -> **Tome of Battle Addendum** -> **CustomSkillFramework** (below all combat, item, and weapon-visual mods so CSF wraps their `FormulaHelper` delegates and `FPSWeapon` / `FPSWeaponClone` renderers cleanly).
* **Configurable Armor Progression (`CAP` / `VanillaArmorReplacer`) Compatibility:**
  * Dynamically detects CAP-managed armor items (`1300` Cuirass, `1301` Gauntlets, `1302` Greaves, `1303` Left Pauldron, `1304` Right Pauldron, `1305` Helm, `1306` Boots, and community CAP add-ons `>= 1310`), preserving custom materials, enchantments, and stats whenever CAP replaces vanilla armor spawns in loot, enemy drops, or shops (`CustomMaterialCapLootSync`).
  * Supports `:CAP` (e.g., `"Plate:CAP"`, `"Plate:CAP,4"`) and `:vanilla` (`"Plate:2:vanilla"`) qualifiers in `VisualArmorTypes`, enforces author-restricted `LeftShift + Use` armor-tier boundaries (`UniversalArmorTypes`), and scales armor rating and weight proportionally (`1.00x` Plate, `0.85x` Chain, `0.70x` Leather).
  * Uses runtime proxy subclasses (`CustomMaterialCapDynamicSubclassBridge`) and `CustomMaterialCapCyclingFixBridge` to preserve isolated custom dye slots (`26..31`) without polluting `DyeColors.Chain` (`17`) and prevent `UniversalArmorTypes` tier snap-backs when cycling variants.
  * **Optional Vanilla Silhouette Injection (`Compatibility.InjectVanillaCapVariants` in `modsettings.json`, default `false`):** When enabled, appends vanilla Daggerfall `245..252` armor silhouettes onto CAP's variant pool (`4+`) with transparent inventory masks (`removeMask: true`), paperdoll cutouts (`removeMask: false`), and per-material dye isolation (`Iron`..`Daedric`, omitting vanilla Leather silhouettes on `Iron` and above). See the **CAP Variant & Injected Vanilla Slot Reference Tables** at the end of Section 6 below.
* **Equipment Expansion Mods (`RoleplayRealism-Items` & `Roleplay and Realism Items Armor Adds`):**
  * Automatically recognizes all 14 `RoleplayRealism-Items` templates (`513` Archer's Axe, `514` Light Flail, `515`–`519` Mail armors, and `520`–`526` Brigandine/Leather/Fur armors) plus both `Roleplay and Realism Items Armor Adds` (`GUID: 7f966a92-95ed-44ad-b3b9-5fca9a7b6b65`) Mail templates (`7580` Coif and `7581` Mitts) across `ApplyMaterial`, `CreateCustomMaterialItem`, loot/shop generation (`TargetArmorTags` / `ExcludeArmorTags` matching `"Coif"`, `"Mitts"`, `"Mail"`, `"Chain"`), inventory tooltips, Info-mode popups, paperdoll/mask rendering, and live AC calculation.
  * Preserves R&R-Items' overridden `NativeMaterialValue` class restrictions (`-0x0100` / `-0x0200`) by resolving custom materials from raw `nativeMaterialValue`, formats canonical names cleanly without `"Mail "` / `"mail "` or `"brig "` prefix compounding, and scales armor ratings proportionally (**`0.85x`** for Mail `515`–`519` & `7580`–`7581`, and **`0.70x`** for Brigandine `520`–`526` relative to `1.0x` Plate).
  * Supports `VisualMetalType` (`_Iron`..`_Daedric`), sub-variant selection (`"Fur"`, `"Leather"`, `"Brigandine"`, `"Mail"`, scoped `"Leather:RRI"` / `"Leather:Vanilla"`, or `ArmorVariant` `0`/`1`/`2`) across all 8 gender/race archives (`245..252`) and addon archives (`7580..7581`), `CreateCustomMaterialItem` for `513..526` and `7580..7581`, and independent metallic (`MetalTintColor` / `MetalDyeColor`) + leather/fur (`LeatherTintColor` / `LeatherDyeColor`) RGB dyeing.
* **Magic Overhaul Mods (`MightyMagick` & `SphincterVision Battle of Wills`):**
  * **SphincterVision Battle of Wills (`BoW`, `GUID: ae98230f-7085-4f1d-b5cb-86738830d16b`):** When standalone `BoW` is active, CSF routes `SavingThrowSpellEffect` directly through `BoW`'s `svSavingThrow` with null-caster safety and injects custom material `SavingThrowModifiers` into `BoW`'s threshold. When both `BoW` and `MightyMagick`'s Saving Throw module are active and **`EnableBoWMightyMagickHybrid`** (`Compatibility` section in `modsettings.json`, default `true`) is enabled, CSF's `BattleOfWillsHybridEvaluator` combines `MightyMagick`'s magnitude scaling with `BoW`'s Endurance substitution on Poison/Disease, Luck differentials, `Bonus to Hit` (`-25%`) / `Phobia` (`+(20 + Level + 4)%`) career traits, and `BoW` `svSavingThrow` routing for non-magnitude effects.
  * **Spell Cost `EquipmentPenalty` (`MightyMagickEquipmentPenaltyBridge`):** In Release builds of Daggerfall Unity, Mono's JIT inlines `FormulaHelper.CalculateTotalEffectCosts` into `DaggerfallSpellBookWindow` and `EntityEffectManager`, bypassing `MightyMagick`'s Harmony postfix. When `MightyMagick`'s `SpellCostModule.EquipmentPenalty` is enabled, CSF's isolated `MightyMagickEquipmentPenaltyBridge` evaluates equipment spell-cost modifiers directly inside `CalculateTotalEffectCosts` using:
    * **Slot-Weighted Body Armor (`7` slots, total weight `15`):** Cuirass (`4`), Greaves (`3`), Helm (`2`), Pauldrons (`2` each), Gauntlets (`1`), Boots (`1`), scaled by protection tier (`Leather = 20%`, `Chain / RRI Mail / RRI Brigandine = 45%`, `Plate = 80%`) and clamped item weight ratio (`0.50x`–`1.25x`).
    * **Shields:** Scaled by shield size (`Buckler = 3%`, `Round = 6%`, `Kite = 10%`, `Tower = 15%`) and clamped weight ratio.
    * **Weapons & Inverted Staves:** `1H + free off-hand = 6%`, `Dual-wield = 8% per hand`, `2H = 16%` (scaled by clamped weight ratio), while `Staff` grants an inverted tier focus discount (`-5.0%` at `Iron` up to `-20.0%` at `Daedric`).
    * **Optional `SpellCostPenaltyMultiplier`:** Custom materials may optionally set `SpellCostPenaltyMultiplier` (`float`, default `1.0f`; `0.0f` removes armor/weapon spell-cost penalties, `< 1.0f` reduces penalties and boosts staff focus discounts, `> 1.0f` increases anti-magic penalties). See the **MightyMagick Equipment Spell-Cost Reference Tables** at the end of Section 6 below.
  * **Sliding Saving Throws (`SavingThrowOverride`):** Custom material `SavingThrowModifiers` (both resistances and vulnerabilities) are integrated additively into `MightyMagick`'s `TotalResistance` percentage while preserving Willpower differentials, `SavingThrowModule.Multiplier`, and null-caster safety, followed by CSF's `ElementalDamageReduction` and `ElementalDamageMultiplier`.
  * **Spell Absorption (`SpellAbsorb`):** Custom materials granting `SpellAbsorption` via `EquippedEffects` work natively with `MightyMagick`'s `SpellAbsorb` module. However, when `MightyMagick`'s `AbsorbSettings.CalculateWithResistances` is enabled, `MightyMagick`'s Harmony prefix evaluates native entity resistances (career tolerances, racial flags, biography modifiers, and active `ResistElement` magic effects) rather than CSF `SavingThrowModifiers` so resistances are never double-counted during saving throws.
  * **Neutralized Magic-School Placeholders:** Custom classes automatically avoid selecting the 6 vanilla magic schools (`Destruction`, `Restoration`, `Illusion`, `Alteration`, `Thaumaturgy`, `Mysticism`) as placeholder career skills, and any legacy neutralized magic-school placeholders on existing saves are automatically migrated on load while preserving all earned skill progress.
* **Alchemy & Weapon Poison Mods (`Weapon Poisoning`, `Potion Overhaul`):**
  * Uses DFU's native `DaggerfallUnityItem.poisonType` and `FormulaHelper.InflictPoison`. Mods that allow applying poison bottles to weapons automatically respect `AllowPoison = false`, while innate `ApplyPoisonOnHit` works standalone without requiring a poison bottle mod.
* **Enchanting, Loot & Economy Mods (`Skill Books`, `Enchantment Overhaul`, `Repair Tools`):**
  * `ApplyMaterial` mutates standard `DaggerfallUnityItem` fields (`nativeMaterialValue`, `shortName`, `value`, `weightInKg`, `currentCondition`, `maxCondition`), so DFU's native save serializer, shops, banks, encumbrance, and repair windows handle custom-material items automatically.
  * Materials with `CanBeEnchanted = false` return `0` enchantment power in the Item Maker and are excluded from random magic loot generation.
* **First-Person Weapon & Combat Overhaul Mods (`Tome of Battle`, `Tome of Battle Addendum`, `Weapon Widget`, `Vanilla Combat Event Handler`):**
  * Setting `WeaponTintColor` builds and caches a blade-only tinted `WeaponAtlas` from Daggerfall's `0x70..0x7F` metal palette indices so first-person blades recolor cleanly while hands, gloves, and hilts stay untinted; `VisualMetalType` serves as the vanilla palette fallback when `WeaponTintColor` is omitted.
  * When RedRoryOTheGlen's **Tome of Battle** (`GUID: a166c215-0a5a-4582-8bf3-8be8df80d5e5`) or **Tome of Battle Addendum** (`1307` Crossbow, `1308` Spear, `1309` Cesti) is active, CSF automatically scales custom material bonuses during Power Attack Mode 1, syncs blade-tinted `WeaponAtlas` textures onto dual-wield `OffHandRenderer` sprites, seeds matching custom materials and enchantments onto 2H Warhammer `PoleWeapon` follow-ups, evaluates custom material damage/on-hit/poison/kill cascades across multi-target cleave strikes, and forwards `OnMissileImpact` triggers on custom bow arrows and War Magic spells.
* **Creature & Enemy Expansion Mods (`Daggerfall Enemy Expansion` / `DEX`):**
  * Automatically recognizes all 35 custom monster IDs (`256..290`, e.g., `Goblin`, `Troll`, `Minotaur`, `Ghoul`, `Dremora Churl`, `Iron Golem`, `Will-o'-wisp`) and 15 custom enemy class IDs (`384..398`, e.g., `Druid`, `Dark Slayer`, `Royal Knight`) from **Daggerfall Enemy Expansion** (`GUID: 76557441-7025-402e-a145-e3e1a28a093d`), mapping their `DFCareer.EnemyGroups`, `MonsterGroupNames`, and display names cleanly across `DamageVsTarget`, `ToHitVsTarget`, `DamageReductionVsTarget`, `DefenseToHitVsTarget`, and Auto-Pacify rules.
* **Loot & Merchant Mods:**
  * `CustomMaterialLootHook` automatically converts eligible weapons, armor, and shields (`IsArtifact == false`, excluding `Weapons.Arrow`) in `LootTables.OnLootSpawned`, `EnemyEntity.OnLootSpawned`, and `DaggerfallTradeWindow` using `MinPlayerLevel`, `DropWeight`, `AllowLoot`, `AllowShops`, `TargetWeaponTags`, `TargetArmorTags`, `ExcludeWeaponTags`, and `ExcludeArmorTags` (including `"None"`, `"Vanilla"`, and `"RRI"` filters, with blacklist tags taking precedence over whitelist tags). Mods generating custom containers can also invoke `RollCustomMaterialLoot` directly.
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
    { "WeaponTintColor", "#7CF28E" }, // Blade-only first-person FPSWeapon tint (hands/hilts stay untinted)
    { "MetalTintColor", "#7CF28E" }, // Metallic inventory & paperdoll RGB tint ("ItemTintColor" accepted as alias)
    { "LeatherTintColor", "#2E8B57" }, // Optional leather/fur/strap RGB tint (supports two-tone metal + leather)
    { "VisualArmorTypes", new List<string> { "Plate" } }, // Armor silhouette family
    { "ArmorVariant", 2 }, // Optional pinned silhouette variant (or use "ArmorVariants" for a list)
    { "VisualMetalType", "Silver" }, // Fallback FPSWeapon metal palette if WeaponTintColor is omitted
    { "MetalDyeColor", "Silver" }, // Fallback palette dye if MetalTintColor is omitted ("DyeColor" accepted as alias)

    // Core Weapon, Armor, Repair & Loot/Shop Scaling
    { "DamageModifier", 2 },
    { "ToHitModifier", 15 },
    { "ArmorRating", 14 },
    { "ShieldArmorRating", 2 }, // Optional bonus added on top of vanilla +1..+4 shield AC (0 = vanilla shield values)
    { "WeaponEnchantmentMultiplier", 0.75f },
    { "ArmorEnchantmentMultiplier", 0.75f },
    { "CanBeEnchanted", true },
    { "ValueMultiplier", 2.5f },
    { "WeightMultiplier", 0.9f },
    { "ConditionMultiplier", 1.25f },
    { "ConditionLossMultiplier", 0.8f }, // Base armor/shield wear rate
    { "WeaponConditionLossMultiplier", 0.65f }, // Optional separate base weapon wear rate
    { "ConditionLossMultiplierVsWeaponType", new Dictionary<string, float> { { "Blunt", 1.5f }, { "Slashing", 0.85f } } },
    { "ConditionLossMultiplierVsElement", new Dictionary<string, float> { { "Fire", 0.5f }, { "Frost", 2.0f } } },
    { "RepairCostMultiplier", 1.5f },
    { "SpellCostPenaltyMultiplier", 0.85f },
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
    { "DamageMultiplierVsTarget", new Dictionary<string, float> { { "Daedra", 1.25f }, { "Animals", 0.75f } } },
    { "ToHitVsTarget", new Dictionary<string, int> { { "Daedra", 15 }, { "Animals", -5 } } },

    // Innate Poison & On-Hit Spell Effect
    { "AllowPoison", true },
    { "ApplyPoisonOnHit", "Serpent_Venom" },
    { "PoisonChance", 20 },
    { "BypassPoisonResistance", false },
    { "ApplyEffectOnHit", "Drain-Health" },
    { "EffectChance", 25 },
    { "EffectMagnitude", 8 },
    { "EffectDuration", 2 },
    {
        "OnHitEffects", new List<Dictionary<string, object>>
        {
            new Dictionary<string, object> { { "EffectKey", "Silence" }, { "Chance", 35 }, { "Magnitude", 5 }, { "Duration", 2 }, { "BypassSavingThrows", true } },
            new Dictionary<string, object> { { "EffectKey", "Damage-Fatigue" }, { "Chance", 50 }, { "Magnitude", 10 }, { "Duration", 1 } }
        }
    },
    {
        "EquippedEffects", new List<Dictionary<string, object>>
        {
            new Dictionary<string, object> { { "EffectKey", "Fortify-Strength" }, { "Magnitude", 10 }, { "StackAcrossPieces", false } },
            new Dictionary<string, object> { { "EffectKey", "WaterBreathing" }, { "Magnitude", 1 }, { "RequireWielded", false } }
        }
    },

    // Defensive, Weapon-Type, Material, Elemental & Poison Resistances
    { "DefenseToHitVsTarget", new Dictionary<string, int> { { "Daedra", 12 }, { "Undead", -5 } } },
    { "DamageReductionVsTarget", new Dictionary<string, int> { { "Daedra", 4 }, { "Undead", -2 } } },
    { "DefenseToHitVsWeaponType", new Dictionary<string, int> { { "Warhammer", -10 }, { "Blunt", -4 }, { "Unarmed", 5 } } },
    { "DamageReductionVsWeaponType", new Dictionary<string, int> { { "Warhammer", -4 }, { "Blunt", -2 }, { "Edged", 1 } } },
    { "DamageMultiplierVsWeaponType", new Dictionary<string, float> { { "Warhammer", 1.5f }, { "Piercing", 0.8f } } },
    { "DefenseToHitVsMaterial", new Dictionary<string, int> { { "Daedric", 8 } } },
    { "DamageReductionVsMaterial", new Dictionary<string, int> { { "Silver", -2 } } },
    { "FlatDamageReduction", 1 },
    { "SavingThrowModifiers", new Dictionary<string, int> { { "Fire", 25 }, { "Frost", -15 }, { "Poison", 15 } } },
    { "ElementalDamageReduction", new Dictionary<string, int> { { "Fire", 4 }, { "Frost", -2 } } },
    { "ElementalDamageMultiplier", new Dictionary<string, float> { { "Fire", 0.6f }, { "Frost", 1.25f } } },
    { "PoisonDurationMultiplier", 0.75f },
    { "DefenseStackMode", "VanillaParity" }, // "VanillaParity", "PerPiece", or "HighestOnly"
    { "MaxStackBonus", 50 },

    // Cross-Mod Tagging, Callbacks & Open Metadata
    { "Tags", new List<string> { "Metallic", "Blessed", "AntiDaedra" } },
    { "TargetWeaponTags", new List<string> { "Polearm", "Blade" } },
    { "TargetArmorTags", new List<string> { "Plate", "Mail", "Shield" } },
    { "ExcludeWeaponTags", new List<string> { "Dagger" } },
    { "ExcludeArmorTags", new List<string> { "Buckler" } },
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

---

### MightyMagick Equipment Spell-Cost Reference Tables

#### 1. Body Armor Spell-Cost Penalty Table (DFU-Verified Weights + Glass)
* **Slot Coverage Weights (`Total = 15`):** Cuirass (`4`), Greaves (`3`), Helm (`2`), Left Pauldron (`2`), Right Pauldron (`2`), Gauntlets (`1`), Boots (`1`)
* **Protection Tier Base:** Leather (`+20%`), Chain (`+45%`), Plate (`+80%`)
* **Weight Ratio (`weightInKg / ItemTemplate.baseWeight`):** Verified from `ItemBuilder.cs` (`Leather = 0.50x`, `Chain = 1.00x`, `weightMultipliersByMaterial / 4f`, clamped to `[0.50, 1.25]`)
* **Formula:** `PiecePenalty% = TierBase * (SlotWeight / 15) * Clamp(WeightRatio, 0.50, 1.25) * SpellCostPenaltyMultiplier`

| Material Variant | Protection Tier | DFU Weight Ratio | Cuirass (`4/15`) | Greaves (`3/15`) | Helm / Pauldron (`2/15`) | Gauntlets / Boots (`1/15`) | Full 7-Piece Set Total | `24 SP` Spell Cost |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **Unarmored** | None | — | `0.0%` | `0.0%` | `0.0%` | `0.0%` | **`0.0%`** (`1.00x`) | **`24 SP`** |
| **Leather** | Leather (`20%`) | `0.50x` | `+2.7%` | `+2.0%` | `+1.3%` | `+0.7%` | **`+10.0%`** (`1.10x`) | **`26 SP`** |
| **Orcish** *(Plate)* | Plate (`80%`) | `0.50x` | `+10.7%` | `+8.0%` | `+5.3%` | `+2.7%` | **`+40.0%`** (`1.40x`) | **`34 SP`** |
| **Glass (Custom)** *(Plate)* | Plate (`80%`) | **`0.55x`** | **`+11.7%`** | **`+8.8%`** | **`+5.9%`** | **`+2.9%`** | **`+44.0%`** (`1.44x`) | **`35 SP`** |
| **Chain** | Chain (`45%`) | `1.00x` | `+12.0%` | `+9.0%` | `+6.0%` | `+3.0%` | **`+45.0%`** (`1.45x`) | **`35 SP`** |
| **Dwarven** *(Plate)* | Plate (`80%`) | `0.75x` | `+16.0%` | `+12.0%` | `+8.0%` | `+4.0%` | **`+60.0%`** (`1.60x`) | **`38 SP`** |
| **Iron / Silver / Elven / Mithril / Adamantium / Ebony** *(Plate)* | Plate (`80%`) | `1.00x` | `+21.3%` | `+16.0%` | `+10.7%` | `+5.3%` | **`+80.0%`** (`1.80x`) | **`43 SP`** |
| **Steel / Daedric** *(Plate)* | Plate (`80%`) | `1.25x` | `+26.7%` | `+20.0%` | `+13.3%` | `+6.7%` | **`+100.0%`** (`2.00x`) | **`48 SP`** |

---

#### 2. Shield Spell-Cost Penalty Table (DFU-Verified Weights + Glass)
* **Shield Base Sizes:** Buckler (`+3%`), Round Shield (`+6%`), Kite Shield (`+10%`), Tower Shield (`+15%`)
* **Formula:** `ShieldPenalty% = SizeBase * Clamp(WeightRatio, 0.50, 1.25) * SpellCostPenaltyMultiplier`

| Material Variant | DFU Weight Ratio | Buckler (`3%` base) | Round Shield (`6%` base) | Kite Shield (`10%` base) | Tower Shield (`15%` base) |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Leather / Orcish** | `0.50x` | `+1.5%` | `+3.0%` | `+5.0%` | `+7.5%` |
| **Glass (Custom)** | **`0.55x`** | **`+1.7%`** | **`+3.3%`** | **`+5.5%`** | **`+8.3%`** |
| **Dwarven** | `0.75x` | `+2.3%` | `+4.5%` | `+7.5%` | `+11.3%` |
| **Chain / Iron / Silver / Elven / Mithril / Adamantium / Ebony** | `1.00x` | `+3.0%` | `+6.0%` | `+10.0%` | `+15.0%` |
| **Steel / Daedric** | `1.25x` | `+3.8%` | `+7.5%` | `+12.5%` | `+18.8%` |

---

#### 3. Weapon Loadout Spell-Cost Penalty Table (DFU-Verified Weights + Glass)
* **Loadout Bases:**
  * **1H Weapon + Free Off-Hand:** `+6%` base
  * **Dual-Wielding Two 1H Weapons:** `+8%` per hand (`+16%` base combined)
  * **Two-Handed Weapon (2H):** `+16%` base
* **Formula:** `WeaponPenalty% = LoadoutBase * Clamp(WeightRatio, 0.50, 1.25) * SpellCostPenaltyMultiplier`

| Material Variant | DFU Weight Ratio | 1H Weapon + Free Off-Hand (`6%` base) | Dual-Wielding Two 1H (`8% + 8%` base) | Two-Handed Weapon (`16%` base) |
| :--- | :--- | :--- | :--- | :--- |
| **Unarmed (Empty Hands)** | — | `0.0%` | `0.0%` | `0.0%` |
| **Orcish** | `0.50x` | `+3.0%` | `+8.0%` | `+8.0%` |
| **Glass (Custom)** | **`0.55x`** | **`+3.3%`** | **`+8.8%`** | **`+8.8%`** |
| **Dwarven** | `0.75x` | `+4.5%` | `+12.0%` | `+12.0%` |
| **Iron / Silver / Elven / Mithril / Adamantium / Ebony** | `1.00x` | `+6.0%` | `+16.0%` | `+16.0%` |
| **Steel / Daedric** | `1.25x` | `+7.5%` | **`+20.0%`** | **`+20.0%`** |

---

#### 4. Staff Arcane Focus Discount Table (Inverted Tier Progression)
* **Formula:** `StaffBonus% = -(5.0% + Clamp(TierIndex, 0, 9) * (15.0% / 9)) / Clamp(SpellCostPenaltyMultiplier, 0.50, 2.00)`
* Mirrors the 2H weapon penalty range (`-5%` Iron Staff up to `-20%` Daedric Staff).

| Staff Material Variant | `WeaponMaterialTypes` Tier Index | Staff Spell-Cost Bonus | Unarmored `24 SP` Spell Cost |
| :--- | :--- | :--- | :--- |
| **Iron Staff** | `0` (`Iron`) | **`-5.0%`** (`0.95x`) | **`23 SP`** |
| **Steel Staff** | `1` (`Steel`) | **`-6.7%`** (`0.93x`) | **`22 SP`** |
| **Silver Staff** | `2` (`Silver`) | **`-8.3%`** (`0.92x`) | **`22 SP`** |
| **Elven Staff** | `3` (`Elven`) | **`-10.0%`** (`0.90x`) | **`22 SP`** |
| **Dwarven Staff** | `4` (`Dwarven`) | **`-11.7%`** (`0.88x`) | **`21 SP`** |
| **Mithril Staff** | `5` (`Mithril`) | **`-13.3%`** (`0.87x`) | **`21 SP`** |
| **Adamantium Staff** | `6` (`Adamantium`) | **`-15.0%`** (`0.85x`) | **`20 SP`** |
| **Orcish Staff** | `7` (`Orcish`) | **`-16.7%`** (`0.83x`) | **`20 SP`** |
| **Glass Staff (Custom)** | `7` (`Orcish` tier) | **`-16.7%`** (`0.83x`) | **`20 SP`** |
| **Ebony Staff** | `8` (`Ebony`) | **`-18.3%`** (`0.82x`) | **`20 SP`** |
| **Daedric Staff** | `9` (`Daedric`) | **`-20.0%`** (`0.80x`) | **`19 SP`** |

---

### Configurable Armor Progression (`CAP`) Variant & Injected Vanilla Slot Reference Tables

#### 1. Base CAP (`112350..112357`) Built-In Records (`Custom Typed` Mode)
* **Archive Formula:** `record = baseRec + typeOffset + (variant * 1000)` (`typeOffset`: `0` = Leather, `100` = Chain, `200` = Plate; `variant`: `0..9`).
* **Archives:** Body armor (`1300..1304, 1306`) uses `112350` (Male) and `112354` (Female); `ItemHelm` (`1305`) uses all 8 race/gender archives (`112350..112357`).

| Rec Idx | Armor Piece (`TemplateIndex`) | CAP Tier (`Offset`) | Built-In CAP Records (`v = 0..3`) | Open Add-On Slots (`v = 4..9`) |
| :--- | :--- | :--- | :--- | :--- |
| **`0`** | Boots (`1306`) | Leather (`0`) / Chain (`100`) / Plate (`200`) | `0..3000` / `100..3100` / `200..3200` | `4..9` |
| **`1`** | Cuirass (`1300`) | Leather (`0`) / Chain (`100`) / Plate (`200`) | `1..3001` / `101..3101` / `201..3201` | `4..9` |
| **`2`** | Gauntlets (`1301`) | Leather (`0`) / Chain (`100`) / Plate (`200`) | `2..3002` / `102..3102` / `202..3202` | `4..9` |
| **`3`** | Greaves (`1302`) | Leather (`0`) / Chain (`100`) / Plate (`200`) | `3..3003` / `103..3103` / `203..3203` | `4..9` |
| **`4`** | Helm (`1305`) | Leather (`0`) / Chain (`100`) / Plate (`200`) | `4..3004` / `104..3104` / `204..3204` | `4..9` |
| **`5`** | Left Pauldron (`1303`) | Leather (`0`) / Chain (`100`) / Plate (`200`) | `5..3005` / `105..3105` / `205..3205` | `4..9` |
| **`6`** | Right Pauldron (`1304`) | Leather (`0`) / Chain (`100`) / Plate (`200`) | `6..3006` / `106..3106` / `206..3206` | `4..9` |

#### 2. CSF Injected Vanilla `245..252` Silhouettes (`InjectVanillaCapVariants = true`)
* Appended immediately after CAP's discovered native variant count (`baseCapCount`, typically `3` or `4`) so `:vanilla` tokens (e.g., `"Plate:2:vanilla"`) and standard `Use` cycling include classic Daggerfall silhouettes. Vanilla Leather records (`capType = 0`) are injected only for `Leather` (`0`) and `Chain` (`256`) materials, omitting un-dyed leather silhouettes on `Iron` and above (`>= 512`).

| Rec Idx | Armor Piece (`1300..1306`) | Leather (`type = 0`) `245..252` Records | Chain (`type = 1`) `245..252` Records | Plate (`type = 2`) `245..252` Records |
| :--- | :--- | :--- | :--- | :--- |
| **`0`** | Boots (`1306`) | `rec 0` | `rec 1, 2` | `rec 1, 2` |
| **`1`** | Cuirass (`1300`) | `rec 3` | `rec 7` | `rec 4, 5, 6` |
| **`2`** | Gauntlets (`1301`) | `rec 8` | `rec 9` | `rec 9` |
| **`3`** | Greaves (`1302`) | `rec 10, 11` | `rec 16` | `rec 12, 13, 14, 15` |
| **`4`** | Helm (`1305`) | `rec 27, 28` | `rec 29, 30` | `rec 31, 32` |
| **`5`** | Left Pauldron (`1303`) | `rec 17` | `rec 21` | `rec 18, 19, 20` |
| **`6`** | Right Pauldron (`1304`) | `rec 22` | `rec 26` | `rec 23, 24, 25` |
