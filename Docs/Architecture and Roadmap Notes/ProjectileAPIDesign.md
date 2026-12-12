# CustomSkillFramework (CSF) — Projectile API Design Notes

## 1. Scope & Positioning in Roadmap
* **Priority Order:** Implemented **before** the Custom Weapon Skill API so vanilla bows/crossbows can immediately fire and test custom ammunition, and so the upcoming Custom Weapon Skill API can seamlessly plug into both melee weapons and ranged/thrown launchers.
* **Unified Domain (`Projectiles/`):** Covers two complementary projectile categories under one cohesive API:
  1. **Custom Ammunition** (arrows, bolts, sling stones, blowgun darts, etc. fired from bows or custom launchers).
  2. **Thrown Weapons** (consumable/stack-based thrown weapons such as throwing knives, darts, shurikens, javelins, and throwing axes that bridge weapon skills and projectile flight/recovery).

---

## 2. Architecture & Single-Source-of-Truth Standards
* **Layered Folder Structure (Mirroring `Materials/`):**
  * `Projectiles/Models/` — `CustomProjectileDefinition` and projectile enums/structs.
  * `Projectiles/Serialization/` — Save-file fallback serialization (via `DefinitionFieldMapper<CustomProjectileDefinition>`).
  * `Projectiles/State/` — `CustomProjectileRegistry`, active/quiver ammo selection, and custom item wrappers (`CustomProjectileItem : DaggerfallUnityItem`).
  * `Projectiles/Combat/` — Projectile damage/to-hit resolution, on-hit elemental/poison/spell effects, target-type bonuses, and hit/miss recovery rolls.
  * `Projectiles/Hooks/` — `WeaponManager` / `DaggerfallMissile` / loot & shop integration hooks.
* **Single Source of Truth (`DefinitionFieldMapper<T>`):**
  * `CustomProjectileDefinition` will use `[DefinitionField(...)]` attributes from day one so dictionary registration (`RegisterProjectile`), partial updates (`UpdateProjectile`), dictionary export (`GetProjectile`), and save-file fallback persistence (`CustomSkillSaveData`) all drive off one class with zero duplicate field lists.

---

## 3. Planned Core Capabilities & Mechanics
* **Ammunition Mechanics:**
  * **Compatibility & Ammo Selection:** Matching projectiles to compatible launchers (`AmmoTypeId` / launcher tags, e.g., `"Arrow"`, `"Bolt"`, or custom launcher IDs), stack/quiver consumption on shot, and fallback behavior when out of custom ammo.
  * **Ballistics & Visuals:** Projectile speed, gravity/arc behavior, custom missile sprites/billboards/prefabs, and elemental trail/impact visuals.
  * **Combat & Material Integration:**
    * Base damage dice/flat damage bonus, to-hit modifier, armor penetration/piercing, and target-specific bonuses (`DamageVsTarget`, `ToHitVsTarget`).
    * Seamless inheritance of `NativeMaterialValue` properties when a custom material (e.g., Silver, Daedric, or a custom CSF material) is applied to ammunition—so custom-material arrows automatically respect `CanHitTargets`, `DamageModifier`, `ApplyPoisonOnHit`, and `ApplyEffectOnHit`.
  * **On-Hit Payloads:** Optional poison (`ApplyPoisonOnHit`, `PoisonChance`), spell/enchantment effects (`ApplyEffectOnHit`, `EffectChance`, `EffectMagnitude`, `EffectDuration`), and area/splash effects.
  * **Recovery & Breakage:** Configurable recovery chance on hit (deposited into target inventory on enemy hit/death, matching DFU arrow recovery) and recovery chance on miss/world impact.
* **Thrown Weapon Bridge:**
  * Equippable in `RightHand` / `LeftHand` like standard weapons (`ItemGroups.Weapons`), governed by a vanilla or custom weapon skill (`CustomWeaponSkillAPI`).
  * Throwing consumes 1 from the equipped stack (or unequipped/thrown item), spawns the configured projectile flight/visuals, resolves hit/damage using the governing weapon skill + projectile stats, and rolls for recovery on hit/miss.
* **Loot, Shops, & Save Safety:**
  * `AllowLoot`, `AllowShops`, `MinPlayerLevel`, and `DropWeight` support for populating dungeon loot and fletcher/weapon shops.
  * Lightweight `SerializedDefinitionFieldEntry` save-file fallback so saved custom ammunition/thrown items survive mod removal cleanly without breaking saves.
* **Events, Tooltips, Console Commands, & Testing:**
  * `SkillEventTriggerSystem` events (`OnProjectileFired`, `OnProjectileHit`, `OnProjectileRecovered`, plus `:<ProjectileId>` variants).
  * Inventory/trade info panel & tooltip integration, `CustomProjectileConsoleCommands`, debug UI visibility, and exhaustive regression coverage in **`Suite12_ProjectileApiTests.cs`**.
