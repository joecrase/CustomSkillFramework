# Custom Weapon Skill API — Design Specification

## 1. Architecture Overview & Core Principles

* **Zero `.dll` & Zero Harmony Dependencies:** All registration, partial runtime updates, item creation, and queries use `ModManager.Instance.SendModMessage("CustomSkillFramework", ...)`, built on Daggerfall Unity's `FormulaHelper.RegisterOverride`, `WeaponManager`, `FPSWeapon`, `LootTables.OnLootSpawned`, `EnemyDeath.OnEnemyDeath`, and `WindowRouter` hooks.
* **Lazy Formula Overrides with Delegate Chaining:**
  * CSF registers `CalculateAttackDamage`, `CalculateWeaponMinDamage`, `CalculateWeaponMaxDamage`, and `GetMeleeWeaponAnimTime` **only after** at least one weapon binding is registered (zero overhead when unused).
  * If an earlier-loaded mod already registered an override on any of those formulas, CSF captures the previous delegate and chains to it whenever the attacker/item is not governed by a CSF weapon binding (or custom material).
* **Bidirectional Skill <-> Weapon Binding:** Supports all 3 combinations:
  1. **Custom Weapon -> Custom Skill** (e.g., Whip or Spear template -> `CustomSkill`)
  2. **Custom Weapon -> Vanilla Skill** (e.g., custom Rapier/Longsword template -> `DFCareer.Skills.LongBlade`, preventing DFU's `Skills.None` `-1` `IndexOutOfRangeException` and `0%` hit chance)
  3. **Vanilla Weapon -> Custom Skill** (e.g., vanilla `Weapons.Staff` -> custom `Quarterstaff` skill)
* **Clean Integration with `CustomMaterialRegistry`:** Weapons reference registered custom materials via explicit opt-in (`AllowedMaterials` and `MaterialVariantMode`), keeping material stats/resistances decoupled from weapon class mechanics.

## 2. Weapon Skill Registration & Combat Modifiers (`RegisterWeaponSkill`)

Mods can register weapon bindings via **`RegisterWeaponSkill`** or inline via **`"Weapons"`** inside **`RegisterSkill`**. Re-registering an existing `BindingId` or `(ItemGroup, TemplateIndex)` replaces the entry in place and logs a `[CustomSkillFramework]` warning.

### Matching, Batch Templates & Priority
* **Matching Priority:**
  1. `ItemPredicate` bindings (`Func<DaggerfallUnityItem, bool>`) are evaluated first (most specific).
  2. Exact `(ItemGroup, TemplateIndex)` (plus optional `MaterialFilter`) bindings are evaluated second.
* **Single & Batch Template Support (with Shared Defaults):**
  * `TemplateIndex` (`int`) — single item template.
  * `TemplateIndices` (`IEnumerable<int>`) — list/array of item templates sharing the same defaults.
  * `TemplateRange` (`int[]` of length 2 `[min, max]`) — inclusive range of templates (e.g., `[520, 527]` for all 8 material variants).
  * `ItemGroup` (`ItemGroups` / `string` / `int`, default `ItemGroups.Weapons`).
  * `MaterialFilter` (`int` / `string`, default `-1` = any) — optional filter so a specific material variant (e.g., Silver or a custom `MaterialValue`) can have distinct weapon modifiers.
  * `BindingId` (`string`, optional) — auto-generated as `"{TargetSkill}:{ItemGroup}:{TemplateIndex}"` when omitted; required when using `ItemPredicate`.
  * `Enabled` (`bool`, default `true`) — toggles the binding on/off at runtime without unregistering.

### Skill, Combat & Physical Modifier Schema

| Key | Type | Default | Description |
| :--- | :--- | :--- | :--- |
| **`SkillId`** | `string` | *(or `VanillaSkill`)* | Custom skill governing hit chance and XP. If locked (`StartHidden = true`), hit skill bonus is `0` and XP tallies are suppressed. |
| **`VanillaSkill`** | `DFCareer.Skills` / `string` / `int` | `None` | Optional vanilla skill target when binding custom weapon templates to vanilla skills. |
| **`TooltipDescription`** | `string` | Auto-summary | Summary line(s) injected into inventory **Item Info** popups (`CustomSkillItemTooltipHook`). Set to `""` to suppress. |
| **`ToHitBonus`** | `int` | `0` | Flat to-hit percentage bonus/penalty. |
| **`ArmorPenetration`** | `int` | `0` | Ignores up to `ArmorPenetration` points of the target's armor rating (`CalculateArmorToHit`). |
| **`DamageMultiplier`** | `float` | `1.0f` | Scales calculated weapon damage (`RoundToInt(damage * DamageMultiplier)`). |
| **`BonusDamagePerSkillPoint`** | `float` | `0f` | Adds `FloorToInt(liveSkill * BonusDamagePerSkillPoint)` flat damage. |
| **`MinDamageOverride`** | `int` | `-1` | When `>= 0`, overrides base min damage in both combat and inventory/shop tooltips (`%wdm`). |
| **`MaxDamageOverride`** | `int` | `-1` | When `>= 0`, overrides base max damage in both combat and inventory/shop tooltips (`%wdm`). |
| **`IgnoreMaterialCheck`** | `bool` | `false` | Bypasses `target.MinMetalToHit` regardless of material tier (for whips, wooden staves, or fist weapons). |
| **`Reach`** | `float` | `-1f` | When `> 0`, sets `FPSWeapon.Reach` while readied in the active hand (restores `2.25f` on switch). |
| **`AttackSpeedScale`** | `float` | `-1f` | When `> 0`, scales both `FPSWeapon` animation frame speed (`GetMeleeWeaponAnimTime`) and swing sound pitch while readied in the active hand. |
| **`EquipSound`** | `SoundClips` / `string` / `int` | `SoundClips.None` | Sound played when drawing/unsheathing the weapon (`PlayActivateSound`). |
| **`SwingSound`** | `SoundClips` / `string` / `int` | `SoundClips.None` | Sound played when swinging/missing with the weapon (`PlaySwingSound`). |
| **`KnockbackMultiplier`** | `float` | `1.0f` | Scales enemy knockback impulse on hit. |
| **`CanBackstab`** | `bool` | `true` | If `false`, disables backstab skill bonus and multiplier on this weapon (e.g., heavy pikes/halberds). |
| **`BackstabDamageMultiplier`** | `float` | `3.0f` | Damage multiplier applied on a successful backstab roll (vanilla is `3.0f`). |
| **`IsRangedWeapon`** | `bool` | `false` | Marks the weapon as ranged (applies Wood Elf archery bonus instead of Redguard melee bonus). |
| **`TwoHanded`** | `bool?` | `null` (`template`) | Optional override for hand requirement (`true` = `ItemHands.Both`, `false` = `ItemHands.Either`). |
| **`AllowShield`** | `bool` | `true` | If `false`, prevents wielding a shield in `LeftHand` alongside this weapon. |
| **`CanParry`** | `bool` | `true` | If `false`, `0`-damage hits play swing sound instead of enemy parry clang. |
| **`RequiresAmmo`** | `bool` | `false` | For custom ranged weapons, requires and consumes `AmmoTemplateIndex` from inventory on shot. |
| **`AmmoTemplateIndex`** | `int` | `-1` | Template index of custom ammunition consumed when `RequiresAmmo = true`. |
| **`AllowPoison`** | `bool` | `true` | If `false`, blocks player-applied weapon poison (`weapon.poisonType = Poisons.None`). |
| **`ApplyPoisonOnHit`** | `Poisons` / `string` / `int` | `Poisons.None` | Innate poison inflicted on damaging hits (`Nux_Vomica`, `Arsenic`, `Serpent_Venom`, etc., without consuming the weapon). |
| **`PoisonChance`** | `int` | `0` | Percentage chance (`0–100`) per damaging hit to inflict `ApplyPoisonOnHit`. |
| **`BypassPoisonResistance`** | `bool` | `false` | If `true`, innate `ApplyPoisonOnHit` bypasses the target's poison saving throw. |
| **`ApplyEffectOnHit`** | `string` | `null` | Optional DFU `IEntityEffect` key (e.g., `"Paralyze-Paralyze"`, `"Drain-Health"`, `"Silence"`, or custom effect key) triggered on damaging hits. |
| **`EffectChance`** | `int` | `0` | Percentage chance (`0–100`) per damaging hit to inflict `ApplyEffectOnHit`. |
| **`EffectMagnitude`** | `int` | `5` | Base magnitude/potency passed to `ApplyEffectOnHit`. |
| **`EffectDuration`** | `int` | `1` | Base duration (in magic rounds) passed to `ApplyEffectOnHit`. |
| **`BonusDamageVsTarget`** *(alias `BonusDamageVsGroup`)* | `Dictionary<string, int>` | `null` | Target-specific damage modifiers resolved by Enemy ID / `MobileTypes`, normalized enemy name, or `EnemyGroups` (supports **multiple targets** and **positive or negative** values, e.g., `{ "Animals": 4, "Undead": -3 }`). |
| **`BonusToHitVsTarget`** *(alias `BonusToHitVsGroup`)* | `Dictionary<string, int>` | `null` | Target-specific to-hit % modifiers resolved by Enemy ID / `MobileTypes`, normalized enemy name, or `EnemyGroups` (supports **multiple targets** and **positive or negative** values). |
| **`TallyOnHit`** | `short` | `1` | Raw XP uses awarded on confirmed enemy contact (matches vanilla `0`-damage parry contact behavior; suppressed while skill is locked). |
| **`OnHitCallback`** | `Action<Dictionary<string, object>>` or `Action<PlayerEntity, EnemyEntity, DaggerfallUnityItem, int>` | `null` | Invoked on confirmed enemy hit with `(Player, Target, Weapon, Damage, SkillId, LiveSkill, BindingId)`. |
| **`OnEquipCallback`** | `Action<Dictionary<string, object>>` | `null` | Invoked when this weapon is equipped (`Player`, `Item`, `SkillId`, `BindingId`). |
| **`OnUnequipCallback`** | `Action<Dictionary<string, object>>` | `null` | Invoked when this weapon is unequipped or breaks (`Player`, `Item`, `SkillId`, `BindingId`). |
| **`Tags`** | `List<string>` | `null` | Case-insensitive weapon tags (e.g., `["Polearm", "Reach", "Finesse"]`) exposed to other mods. |
| **`CustomProperties`** | `Dictionary<string, object>` | `null` | Open-ended arbitrary key-value metadata exposed via `GetWeaponSkill` and callbacks so third-party mods can inspect custom weapon traits. |

## 3. Distribution, Material Opt-In, Dynamic Updates & Testing

### Opt-In Loot, Shop Stock & Material Integration
* **`AllowRandomLoot`** (`bool`, default `false`): When `true` (and the bound skill is unlocked, or `AllowLootWhileHidden = true`), proportionally replaces spawned non-arrow weapons in `LootTables.OnLootSpawned` and `EnemyDeath.OnEnemyDeath` using vanilla template parity (`K / (N + K) * LootWeight`).
* **`LootWeight`** (`float`, default `1.0f`): Relative drop weight multiplier for random loot.
* **`AllowShopStock`** (`bool`, default `false`): Injects level-appropriate custom weapons into **Weapon Smith** (`1–3` items) and **Pawn Shop** (`0–2` items) inventories when opening `DaggerfallTradeWindow` (deduplicated per shop visit).
* **`AllowedMaterials`** (`List<string>` / `List<int>` or `"VanillaOnly"` / `"AllCustom"` / `"Any"`, default `"VanillaOnly"`): Explicitly controls which custom materials from `CustomMaterialRegistry` can roll on or apply to this weapon binding.
* **`AllowedMaterialTags`** (`List<string>`, default `null`): Accepts any custom material from `CustomMaterialRegistry` that shares at least one matching tag (via `Tags` or `TargetWeaponTags`), enabling separate material mods and weapon mods to interoperate automatically.
* **`MaterialVariantMode`** (`bool`, default `true` for single `TemplateIndex`, `false` for multi-template ranges): Automatically rolls a level-appropriate material from vanilla `FormulaHelper.RandomMaterial(playerLevel)` plus any eligible `AllowedMaterials` / `AllowedMaterialTags` in `CustomMaterialRegistry` and formats the item via `CustomMaterialRegistry.ApplyMaterial`.

### Dynamic Runtime Updates & Queries
* **`UpdateWeaponSkill`:** Accepts a `Dictionary<string, object>` with `BindingId` (or `TemplateIndex` + optional `ItemGroup`) and patches **only** the provided fields (`Reach`, `AttackSpeedScale`, `ToHitBonus`, `ArmorPenetration`, `DamageMultiplier`, `BonusDamagePerSkillPoint`, `BonusDamageVsTarget`, `BonusToHitVsTarget`, `KnockbackMultiplier`, `TallyOnHit`, `Enabled`, `AllowedMaterials`, `AllowedMaterialTags`, `CustomProperties`, etc.) in place.
* **`UnregisterWeaponSkill`:** Removes a binding by `BindingId`, `TemplateIndex`, or `Dictionary<string, object>`.
* **`UnregisterAllWeaponSkillsForSkill`:** Removes all weapon bindings associated with a `SkillId` (also called automatically on `CustomSkillRegistry.Unregister`).
* **`GetWeaponSkill` / `GetRegisteredWeaponSkills`:** Runtime discovery queries returning resolved binding info (including `Tags` and `CustomProperties`) for an item/template or all active weapon bindings.
* **`CreateCustomWeapon`:** Spawns a `DaggerfallUnityItem` for a bound `TemplateIndex` with optional explicit `MaterialId` or `WeaponMaterialTypes` applied.

### Emitted Gameplay Events & Console Testing
* **Emitted Events:**
  * `OnCustomWeaponHit` & `OnCustomWeaponHit:<SkillId>` (plus `OnCustomWeaponHitBinding:<BindingId>`) on confirmed enemy hits.
  * `OnCustomWeaponKill` & `OnCustomWeaponKill:<SkillId>` (plus `OnCustomWeaponKillBinding:<BindingId>`) on player-attributed enemy kills dealt with a bound weapon.
* **Console Command (`csf_test_weapon`):** Registers a standalone test skill (`TestMod.Whips` / `"Whips"`), registers a custom `"Test Whip"` weapon template (`Reach = 3.25f`, `ToHitBonus = 8`, `MinDamageOverride = 2`, `MaxDamageOverride = 9`, `IgnoreMaterialCheck = true`, `BonusDamageVsTarget = { Animals: +4, Undead: -3 }`, `AllowRandomLoot = true`, `AllowShopStock = true`), and adds one directly to your inventory for immediate live testing.

## 4. Third-Party Mod Compatibility & Load Order Notes

* **Order-Independent Multi-Mod Composition:**
  * `CustomSkillRegistry`, `CustomMaterialRegistry`, and `CustomWeaponSkillRegistry` resolve cross-references (`SkillId`, `AllowedMaterials`, `AllowedMaterialTags`) lazily at runtime. Separate mods providing **Materials** (Mod A), **Weapons** (Mod B), and **Custom Skills** (Mod C) can load in any order and work together seamlessly through CSF.
* **Shared Formula Hub Across Multiple Weapon Mods:**
  * Because Daggerfall Unity's `FormulaHelper.RegisterOverride` only stores a single delegate per formula, multiple weapon mods overriding `CalculateAttackDamage` directly would overwrite one another. Routing weapon mods through **CustomSkillFramework** lets any number of weapon mods coexist peacefully while chaining to earlier-loaded combat overhauls (`Roleplay Realism`, `Physical Combat & Armor Overhaul`, etc.).
  * **Load Order:** Place **CustomSkillFramework** below global combat overhauls, and place individual weapon/skill mods below **CustomSkillFramework**.
* **Character Sheet & Progression Mods (`Viewable Skill Progress`, `The Penwick Papers`, `Training Service Overhaul`):**
  * Custom weapon skills are standard `CustomSkillDefinition` entries—VSP progress bars, Penwick `GoverningAttributes` / `SkillPerLevel`, and TSO / Roleplay Realism guild training work out of the box.
* **HUD & First-Person Weapon Mods (`Weapon Widget`, `Custom Weapon Animations`):**
  * `Reach` and `AttackSpeedScale` update `WeaponManager.ScreenWeapon` (`FPSWeapon`) directly when the bound weapon is readied in the active hand and restore vanilla defaults (`2.25f` / `1.0f`) when switching to another weapon or unarmed.
* **Runtime Discovery for Loot, Economy & Crafting Mods:**
  * External mods can query `GetWeaponSkill` and `GetRegisteredWeaponSkills` (including `Tags` and `CustomProperties`) to inspect bound weapons dynamically without hardcoding `.dll` references.

### Complete Exhaustive Example (`RegisterSkill` + `RegisterWeaponSkill` + `UpdateWeaponSkill`)

```csharp
// 1. Register the custom Polearms skill (or bind to an existing custom/vanilla skill)
ModManager.Instance.SendModMessage("CustomSkillFramework", "RegisterSkill", new Dictionary<string, object>
{
    { "SkillId", "PolearmMod.Polearms" },
    { "DisplayName", "Polearms" },
    { "Description", "Proficiency with spears, pikes, and halberds." },
    { "GoverningStat", "Agility" },
    { "Guilds", new List<string> { "Fighters Guild", "Knightly Orders" } }
});

// 2. Register a custom Spear weapon template with full combat, poison, material & loot options
var spearWeaponPayload = new Dictionary<string, object>
{
    { "BindingId", "PolearmMod.WarSpear" },
    { "SkillId", "PolearmMod.Polearms" }, // Or use "VanillaSkill": "LongBlade"
    { "TemplateIndex", 520 }, // Or "TemplateIndices" / "TemplateRange": new int[] { 520, 527 }
    { "ItemGroup", "Weapons" },
    { "TooltipDescription", "Long reach thrusting weapon; deadly against beasts, weak against skeletons." },

    // Reach, Speed, Sounds & Handedness
    { "Reach", 3.35f },
    { "AttackSpeedScale", 1.05f },
    { "EquipSound", "EquipLongBlade" },
    { "SwingSound", "SwingMediumPitch" },
    { "TwoHanded", false },
    { "AllowShield", true },
    { "CanParry", true },

    // Combat Math, Armor Penetration & Backstab
    { "ToHitBonus", 6 },
    { "ArmorPenetration", 10 },
    { "DamageMultiplier", 1.05f },
    { "BonusDamagePerSkillPoint", 0.04f }, // +4 flat damage at 100 skill
    { "MinDamageOverride", 3 },
    { "MaxDamageOverride", 14 },
    { "IgnoreMaterialCheck", false },
    { "KnockbackMultiplier", 1.25f },
    { "CanBackstab", true },
    { "BackstabDamageMultiplier", 2.5f },
    { "IsRangedWeapon", false },

    // Target-Specific Bonuses & Penalties (+ and -)
    { "BonusDamageVsTarget", new Dictionary<string, int> { { "Animals", 5 }, { "Undead", -3 } } },
    { "BonusToHitVsTarget", new Dictionary<string, int> { { "Animals", 10 }, { "Daedroth", 5 } } },

    // Poison & On-Hit Effects
    { "AllowPoison", true },
    { "ApplyPoisonOnHit", "None" },
    { "PoisonChance", 0 },

    // Progression & Callbacks
    { "TallyOnHit", (short)1 },
    { "OnHitCallback", (Action<Dictionary<string, object>>)(ctx =>
        {
            int dmg = (int)ctx["Damage"];
            if (dmg > 0)
                CustomSkillFrameworkMod.LogTrace(\$"WarSpear struck target for {dmg} damage!");
        })
    },

    // Loot, Shops & Cross-Mod Material Opt-In
    { "AllowRandomLoot", true },
    { "LootWeight", 1.0f },
    { "AllowShopStock", true },
    { "MaterialVariantMode", true },
    { "AllowedMaterials", "AllCustom" }, // Or specific list / "VanillaOnly"
    { "AllowedMaterialTags", new List<string> { "Metallic", "Polearm" } },
    { "Tags", new List<string> { "Polearm", "Reach", "Thrust" } },
    { "CustomProperties", new Dictionary<string, object> { { "CanBraceVsCharge", true } } }
};

ModManager.Instance.SendModMessage("CustomSkillFramework", "RegisterWeaponSkill", spearWeaponPayload);

// 3. Dynamically switch stance mid-combat (e.g., 2H braced pike stance)
ModManager.Instance.SendModMessage("CustomSkillFramework", "UpdateWeaponSkill", new Dictionary<string, object>
{
    { "BindingId", "PolearmMod.WarSpear" },
    { "Reach", 3.85f },
    { "ToHitBonus", 12 },
    { "AllowShield", false }
});
```
