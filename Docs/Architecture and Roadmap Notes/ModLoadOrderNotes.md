# CustomSkillFramework — Load Order & Mod Compatibility Guide

## Recommended Load Order Pattern ("Sandwich" Rule)

In Daggerfall Unity, **CustomSkillFramework (CSF)** acts as both a **wrapper** around global engine overrides and a **foundation** for custom skill/weapon/material content mods. Place CSF **below** global UI/combat overhauls and **above** all mods that register custom skills, materials, or weapons:

```text
[1] Global Engine, UI & Formula Overhauls (Load FIRST / Top)
    ├── Skill Books
    ├── The Penwick Papers
    ├── Viewable Skill Progress (VSP)
    ├── Training Service Overhaul (TSO)
    └── Combat / Formula Overhauls (e.g., Roleplay Realism, Physical Combat & Armor Overhaul)

[2] CustomSkillFramework (Load MIDDLE)

[3] CSF Content & Compatibility Patches (Load AFTER CSF)
    ├── Custom Material Mods
    ├── Custom Weapon / Armor Mods
    ├── Custom Skill Mods (e.g., Mounted Combat, Animal Taming, Necromancy)
    └── Third-Party Skill Patches (e.g., LSO_Patch)
```

---

## General Load Order Rules

1. **Rule 1 — Global UI Replacements Go Above CSF:**
   * Mods that replace `UIWindowType.CharacterSheet` (such as **Viewable Skill Progress**) or `CreateCharCustomClass` must load **above** CSF. CSF detects them at startup and wraps their dialog rendering so both vanilla/modded UI features and custom skills appear together.
2. **Rule 2 — Global Combat & Formula Overhauls Go Above CSF:**
   * Daggerfall Unity's `FormulaHelper.RegisterOverride` stores a single active delegate per formula (`CalculateAttackDamage`, `SavingThrow`, `DamageEquipment`, `GetMeleeWeaponAnimTime`, `CalculateItemRepairCost`, `GetItemEnchantmentPower`).
   * Loading global combat/formula overhauls **above** CSF allows CSF to capture their delegates and **chain** to them whenever an attack or item does not involve a CSF custom weapon or custom material.
3. **Rule 3 — All Custom Skill, Weapon & Material Mods Go Below CSF:**
   * Mods that communicate with CSF via `ModManager.Instance.SendModMessage("CustomSkillFramework", ...)` should load **below** CSF so CSF's `MessageReceiver` is initialized before they register skills, triggers, materials, or weapons.
4. **Rule 4 — Order Between Multiple CSF Content Mods Does Not Matter:**
   * Separate mods providing **Materials** (Mod A), **Weapons** (Mod B), and **Custom Skills** (Mod C) can be placed in **any order** below CSF. CSF resolves `SkillId`, `AllowedMaterials`, and `AllowedMaterialTags` cross-references lazily at runtime.

---

## Troubleshooting Load Order Issues

| Symptom | Likely Cause | Fix |
| :--- | :--- | :--- |
| Custom skills do not appear on the Character Sheet, or VSP progress bars disappear. | Another Character Sheet mod loaded **below** CSF and overwrote `UIWindowType.CharacterSheet`. | Move **CustomSkillFramework** below the other Character Sheet mod. |
| Custom weapons deal `0` skill hit bonus or fail to award XP when a combat overhaul is installed. | A combat overhaul loaded **below** CSF and replaced `CalculateAttackDamage` without chaining. | Move **CustomSkillFramework** below the combat overhaul mod. |
| `Unknown ModMessage` or skill/weapon registration ignored at startup. | A content mod sent `RegisterSkill` / `RegisterWeaponSkill` in `Awake()` before CSF's `Init` ran. | Move **CustomSkillFramework** above the content mod (and ensure the content mod registers in `Start()` or `StateTypes.Start`). |
