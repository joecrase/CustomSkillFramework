# Custom Material API — Future Enhancement Proposals / Brainstorming (Backlog)

## 1. Passive Equipped Stat & Skill Modifiers (`StatModifiers` & `SkillModifiers`)

### Concept
Provide lightweight, declarative `Dictionary<string, int>` properties on `CustomMaterialDefinition` that apply flat bonuses or penalties directly to the wearer's stats and skills while an unbroken item (`currentCondition > 0`) is equipped or wielded.

### Proposed Schema
* **`StatModifiers`** (`Dictionary<string, int>`, default `null`): Maps `DFCareer.Stats` names (`"Strength"`, `"Intelligence"`, `"Willpower"`, `"Agility"`, `"Endurance"`, `"Personality"`, `"Speed"`, `"Luck"`) to flat integer deltas (e.g., `{ "Speed": 5, "Strength": -5 }`).
* **`SkillModifiers`** (`Dictionary<string, int>`, default `null`): Maps vanilla `DFCareer.Skills` names or registered CSF custom skill IDs/names (e.g., `{ "Stealth": 10, "Dodging": -10 }`) to flat integer deltas.

### Design Considerations
* **Why over `EquippedEffects`:** Modders currently have to author full `IEntityEffect` spell bundle payloads (`Fortify-Speed`, `Drain-Strength`) just to express mundane physical trade-offs like heavy plate slowing movement or feather-light crystal boosting agility.
* **Stacking:** Respects `DefenseStackMode` (`"VanillaParity"`, `"PerPiece"`, `"HighestOnly"`) and `MaxStackBonus`, and automatically removes modifiers when unequipped or broken (`currentCondition == 0`).

---

## 2. Enchantment School & Effect Filtering (`AllowedEnchantmentSchools` & `BlockedEnchantments`)

### Concept
Extend `CanBeEnchanted` (`bool`) with granular whitelist and blacklist filters controlling which enchantments can be bound to a material in the Item Maker or generated on random magic loot.

### Proposed Schema
* **`AllowedEnchantmentSchools`** (`List<string>`, default `null`): Restricts enchanting to matching DFU magic schools (`"Destruction"`, `"Restoration"`, `"Alteration"`, `"Illusion"`, `"Mysticism"`, `"Thaumaturgy"`) or future CSF custom magic schools.
* **`BlockedEnchantments`** (`List<string>`, default `null`): Blocks specific `IEntityEffect` keys or enchantment names (e.g., `["Fireball", "Fire-Storm"]` on frost-forged crystal).

### Design Considerations
* **Precedence:** `BlockedEnchantments` always takes precedence over `AllowedEnchantmentSchools`.
* **Loot Integration:** `CustomSkillLootHook` checks both lists when rolling random magic items so loot generation never pairs an excluded enchantment with a restricted material.

---

## 3. Reactive & Conditional Triggers (`OnHitReceivedEffects`, `LowHealthEffects` & `BreakMessage`)

### Concept
Complement offensive `OnHitEffects` with defensive reactive triggers on armor/shields when struck, low-HP crisis thresholds, and custom breakage feedback.

### Proposed Schema
* **`OnHitReceivedEffects`** (`List<Dictionary<string, object>>`, default `[]`): Mirror of `OnHitEffects` (`EffectKey`, `Chance`, `Magnitude`, `Duration`, `BypassSavingThrows`) evaluated on equipped armor/shields when the wearer takes a physical hit—enabling thorny bark reflection (`Damage-Health`) or static-charged armor (`Shock` discharge).
* **`LowHealthThreshold`** (`float`, default `0f`): HP fraction (`0.0f`–`1.0f`, e.g., `0.25f` for `25%` HP) below which `LowHealthEffects` activate automatically while equipped.
* **`LowHealthEffects`** (`List<Dictionary<string, object>>`, default `[]`): Constant effects active only while the wearer's HP is at or below `LowHealthThreshold`.
* **`BreakMessage`** (`string`, default `null`): Custom HUD/popup message displayed when an item of this material reaches `0` condition and breaks (e.g., `"Your Glass Longsword shatters into glittering shards!"`).

Additionall - custom break effects, like completely dissapear when fully broken or explode into a fireball?
---

## 4. Audio & Impact Feedback Overrides (`HitSound`, `MissSound` & `EquipSound`)

### Concept
Allow custom materials to specify audio feedback when striking, missing, or equipping items so crystal, bone, wood, and stone gear sound distinct from vanilla steel.

### Proposed Schema
* **`HitSound`** (`string` / `SoundClips`, default `null`): DFU `SoundClips` enum name or custom `.dfmod` `AudioClip` asset name played on weapon impact.
* **`MissSound`** (`string` / `SoundClips`, default `null`): Optional swing/whoosh sound override.
* **`EquipSound`** (`string` / `SoundClips`, default `null`): Optional sound played when equipping the weapon, armor, or shield.

---

## 5. Repair Item Requirements & Smith Skill Gating (`RepairRequiredItems`, `ConsumeRepairItems` & `RepairSkillRequirement`)

### Concept
Extend `RepairCostMultiplier` and `CanBeRepaired` so exotic or fragile materials can require specific reagents/ingots/gems in the player's inventory (and optionally consume them upon repair) or require a minimum shop quality / crafting skill level.

### Proposed Schema
* **`RepairRequiredItems`** (`List<Dictionary<string, object>>`, default `[]`): List of item requirements resolved by:
  * `ItemGroup` + `TemplateIndex` + `Count` (e.g., `ItemGroups.Gems`, `(int)Gems.Emerald`, `Count = 1`)
  * `MaterialId` + `Count` (e.g., requiring salvage/shards of a specific custom material)
  * `ItemName` / `Tag` + `Count`
* **`ConsumeRepairItems`** (`bool`, default `true`): Whether required items are deducted from `player.Items` when the repair completes.
* **`RepairMissingItemMessage`** (`string`, default `null`): Custom message shown when the player lacks the required repair materials (e.g., `"You need an Emerald to re-fuse the fractured Glass."`).
* **`RepairSkillRequirement`** (`int`, default `0`): Minimum smith shop quality (`1..20`) or future crafting/smithing skill level required to repair the item.

### Critical Implementation Safeguard (Hover vs. Confirm)
* In Daggerfall Unity, `FormulaHelper.CalculateItemRepairCost(...)` is invoked repeatedly whenever the player hovers or selects items in the repair UI—**not** only when paying to repair.
* Therefore, `RepairRequiredItems` validation runs during `CalculateItemRepairCost` (blocking the repair with `RepairMissingItemMessage` if absent), whereas **item consumption (`ConsumeRepairItems`) must only execute once when the repair transaction is actually confirmed and `currentCondition` increases**, never during UI hover previews.
## 6. Full-Set Bonuses (`SetBonusThreshold`, `SetBonusEffects` & `SetBonusEquipMessage`)

### Concept
Reward players for equipping multiple pieces of the same custom material by activating threshold-gated constant effects once a minimum piece count is reached.

### Proposed Schema
* **`SetBonusThreshold`** (`int`, default `0`): Minimum number of unbroken (`currentCondition > 0`) equipped pieces of this `MaterialId` required to activate `SetBonusEffects` (e.g., `4`, `5`, or `7`). `0` disables set bonuses.
* **`SetBonusEffects`** (`List<Dictionary<string, object>>`, default `[]`): Constant `IEntityEffect` entries (`EffectKey`, `Magnitude`, `Duration`) activated while `equippedPieceCount >= SetBonusThreshold` and automatically removed as soon as the count drops below the threshold or a piece breaks.
* **`SetBonusEquipMessage`** (`string`, default `null`): Optional HUD notification displayed when the full set bonus activates (e.g., `"Your Volcanic Glass panoply shimmers with refracted light."`).

---

## 7. Environmental, Seasonal, Sunlight / Moonlight / Darkness & Water Sensitivity / Bonuses  (`SunDamagePerRound` & `WaterSubmergedMultiplier`)

### Concept
Allow thematic materials (such as shadow-forged darksteel, sun-blessed gold, or water-soluble salts) to respond dynamically to outdoor sunlight and underwater submersion while equipped. There currently already is a lot of magic enchantment effects for sunlight / moonlight but this could make it easier to add, and / or fill some gaps like with water.

### Proposed Schema
* **`SunDamagePerRound`** (`float`, default `0f`): Health or equipment condition drain applied per magic round when outdoors during daytime (`DaggerfallUnity.Instance.WorldTime.Now.IsDay && !PlayerGPS.IsPlayerInLocationRect` / outdoors). Negative values can represent solar regeneration/reinforcement.
* **`WaterSubmergedMultiplier`** (`float`, default `1.0f`): Scales condition wear or movement/stat penalties while the wearer is swimming or submerged underwater (`PlayerMotor.IsSwimming`).

---

## 8. Equip Prerequisites & Class/Race/Guild Gates (`MinAttributeRequirements`, `AllowedRaces` & `ForbiddenRaces`)

### Concept
Because custom materials sit outside DFU's 10-bit `DFCareer.MaterialFlags` enum, provide declarative equip restrictions so modders can gate heavy, sacred, or cursed materials by attributes, races, or guild membership.

### Proposed Schema
* **`MinAttributeRequirements`** (`Dictionary<string, int>`, default `null`): Minimum base/live stats required to equip the item (e.g., `{ "Strength": 70 }` for ultra-dense gravity metal or `{ "Intelligence": 65 }` for arcane crystal).
* **`AllowedRaces`** (`List<string>`, default `null`): Optional whitelist of `Races` enum names allowed to equip the material.
* **`ForbiddenRaces`** (`List<string>`, default `null`): Optional blacklist of `Races` enum names barred from equipping the material (takes precedence over `AllowedRaces`).
* **`RequiredGuilds`** (`List<int>` / `List<string>`, default `null`): Optional faction/guild IDs or names required to equip faction-forged gear.
* **`UnequippableMessage`** (`string`, default `null`): Custom HUD feedback shown when an equip attempt is blocked (e.g., `"The dense void-iron is too heavy for you to wield."`).

---

## 9. Direct Arcane Properties (`SpellAbsorptionChance`, `SpellReflectionChance` & `SpellCostMultiplier`)

### Concept
Expose first-class declarative percentages for spell absorption, spell reflection, and spellcasting magicka cost scaling alongside `SavingThrowModifiers` and `ElementalDamageReduction` / `ElementalDamageMultiplier`.

### Proposed Schema
* **`SpellAbsorptionChance`** (`int`, default `0`): Percentage chance (`0–100`) per equipped piece (respecting `DefenseStackMode` and `MaxStackBonus`) to absorb incoming hostile spells and restore spell points.
* **`SpellReflectionChance`** (`int`, default `0`): Percentage chance (`0–100`) per equipped piece to reflect incoming hostile spells back at the caster.
* **`SpellCostMultiplier`** (`float`, default `1.0f`): Multiplies magicka casting cost while equipped (`< 1.0f` = mana-conductive reduction, `> 1.0f` = anti-magic casting penalty), using the same slot-weighted full-set scaling as `ElementalDamageMultiplier` under `"VanillaParity"`.

## 10. Worn Encumbrance Multiplier (`EffectiveEncumbranceMultiplier`)

### Concept
Decouple an item's raw inventory carry weight (`WeightMultiplier` / `weightInKg`) from how heavily it burdens the wearer's movement speed, fatigue drain, and jump/climb checks while equipped. *(Stealth bonuses/penalties are handled separately via Section 1's `SkillModifiers`.)*

### Proposed Schema
* **`EffectiveEncumbranceMultiplier`** (`float`, default `1.0f`): Scales the item's effective weight contribution while actively equipped (`0.0f` = weightless when worn, `0.5f` = counts for half its `weightInKg` toward encumbrance, `1.5f` = counts for `1.5x` encumbrance while worn). When unequipped in the backpack or wagon, the item still uses its normal `weightInKg`.

---

## 11. JSON / Data-Driven Material Registration (`CustomMaterials/*.json` Auto-Loader)

### Concept
Provide an optional startup scanner that automatically loads and registers `CustomMaterialDefinition` JSON files from `StreamingAssets/CustomMaterials/*.json` (and bundled `.dfmod` JSON text assets) without requiring modders to write or compile C# scripts.

### Design Details
* **Zero-Code Material Packs:** Enables texture artists and balance modders to ship standalone material packs using declarative JSON definitions alongside custom PNG textures.
* **Single Validation Pipeline:** Parsed JSON objects deserialize directly through `DefinitionFieldMapper<CustomMaterialDefinition>` and `CustomMaterialRegistry.RegisterMaterial(...)`, inheriting all standard schema validation, `ModMessage` queries, save fallback serialization, and debug console inspection (`csf_materials`).

## 12. Transmutation & Degradation on Break (`BreakIntoItems` & `TransformMaterialOnBreak`)

### Concept
Allow broken items (`currentCondition <= 0`) to leave behind salvageable fragments or downgrade into a ruined material state instead of simply vanishing.

### Proposed Schema
* **`BreakIntoItems`** (`List<Dictionary<string, object>>`, default `[]`): Items spawned into the owner's inventory (or dropped at their feet) when the item shatters (e.g., `1–2` Jagged Glass Shards or raw ore fragments).
* **`TransformMaterialOnBreak`** (`string`, default `null`): Target `MaterialId` to convert the item into upon breaking (e.g., an overheated or corrupted blade downgrading into `"SlagIron"` rather than being destroyed).

---

## 13. Kill-Charged & Bloodthirsty Materials (`OnKillEffects` & `ConditionRepairOnKill`)

### Concept
Trigger effects, resource restoration, or self-repair whenever a weapon of this material lands a killing blow.

### Proposed Schema
* **`OnKillEffects`** (`List<Dictionary<string, object>>`, default `[]`): `IEntityEffect` entries (`EffectKey`, `Chance`, `Magnitude`, `Duration`) triggered on the wielder when slaying a target (optionally gated by target `EnemyGroups`, e.g., living vs. undead).
* **`ConditionRepairOnKill`** (`int`, default `0`): Condition points restored to the weapon (or equipped armor pieces) upon landing a killing blow.

---

## 14. Light Emission & Aura Glow (`EquipLightRadius` & `EquipLightColor`)

### Concept
Attach a dynamic Unity point light to the wearer while an unbroken item of this material is equipped, turning luminescent metals or crystals into hands-free dungeon light sources.

### Proposed Schema
* **`EquipLightRadius`** (`float`, default `0f`): Light radius in meters (`0f` = no light emitted).
* **`EquipLightColor`** (`string`, default `"#FFFFFF"`): Hex color tint for the emitted light (e.g., `"#4CE0A8"` malachite shimmer or `"#FFD27D"` warm solar gold).

---

## 15. Self-Repairing & Living Materials (`ConditionRegenPerRound` & `ConditionDecayPerHour`)

### Concept
Allow organic, crystalline, or unstable materials to gradually mend or decay over time (per magic round or rest/travel hour), optionally scaled by sunlight or water exposure.

### Proposed Schema
* **`ConditionRegenPerRound`** (`float`, default `0f`): Fractional condition points regenerated per magic round while equipped or carried (accumulated cleanly across rounds; negative values represent gradual decay/instability).
* **`ConditionRegenEnvironmentMultipliers`** (`Dictionary<string, float>`, default `null`): Multipliers for `"Sunlight"`, `"Darkness"`, `"Water"`, `"Indoors"`, or `"Outdoors"`.

---

## 16. Combat Stance, Draw & Sheathe Triggers (`OnDrawEffects` & `OnSheatheEffects`)

### Concept
Trigger sensory feedback, buffs, or utility spells specifically when the player unsheathes or sheathes a weapon of this material.

### Proposed Schema
* **`OnDrawEffects`** (`List<Dictionary<string, object>>`, default `[]`): Effects triggered when unsheathing the weapon (e.g., `Detect-Enemy` or `Sense-Undead` on an obsidian blade).
* **`OnSheatheEffects`** (`List<Dictionary<string, object>>`, default `[]`): Effects triggered when sheathing the weapon.
* **`DrawSound` / `DrawMessage`** (`string`, default `null`): Optional audio clip or HUD whisper displayed on draw.

---

## 17. Contraband & Merchant/Fence World Reactivity (`Contraband`, `FenceOnly` & `NpcReactionModifiers`)

### Concept
Connect rare, forbidden, or prestigious materials directly to Daggerfall's social, guard, and merchant systems.

### Proposed Schema
* **`Contraband`** (`bool`, default `false`): Standard smiths and merchants refuse to buy the item (or summon guards if offered openly), requiring Thieves Guild / Dark Brotherhood fences or Pawn Shops.
* **`FenceValueMultiplier`** (`float`, default `1.0f`): Payout multiplier when sold to underworld fences or Pawn Shops.
* **`NpcReactionModifiers`** (`Dictionary<string, int>`, default `null`): Social reaction bonuses or penalties toward specific `FactionIds`, `Guilds`, or `SocialGroups` while worn openly (e.g., `+15` with Temple/Nobility for sacred gold, `-25` with Townsfolk for necromantic bone).

## 18. Resonance & Material-vs-Material Interactions (`ResonatesWithMaterials` & `RepelsMaterials`)

### Concept
Allow equipped or wielded materials to create synergy bonuses or conflict penalties when paired with other specific custom or vanilla materials on the same character.

### Proposed Schema
* **`ResonatesWithMaterials`** (`Dictionary<string, float>`, default `null`): Map of paired `MaterialId` (or vanilla material name) to synergy multiplier when worn/wielded together (e.g., pairing `"Glass"` with `"Mithril"` boosts enchantment power or damage/defense scaling by `+0.25x`).
* **`RepelsMaterials`** (`Dictionary<string, float>`, default `null`): Map of conflicting `MaterialId`s that dampen enchantment power or trigger periodic feedback/fatigue drain when worn together (e.g., `"SunCrystal"` worn alongside `"ShadowIron"`).

---

## 19. Swing Fatigue Cost & Hit Magicka Leech (`SwingFatigueCost` & `HitMagickaRestore`)

### Concept
Allow weapons and armor to modify stamina/fatigue exertion on swings and restore magicka or fatigue on melee/ranged strikes.

### Proposed Schema
* **`SwingFatigueCost`** (`int`, default `0`): Additional fatigue drained (`> 0`) or saved (`< 0`) per weapon swing (e.g., `+4` for ultra-dense gravity metal, `-1` for feather-light crystal).
* **`HitMagickaRestore`** (`int`, default `0`): Magicka points restored to the wielder upon landing a successful hit with a weapon of this material (enabling mana-conductive spellsword blades).
* **`HitFatigueRestore`** (`int`, default `0`): Fatigue points restored to the wielder upon landing a successful hit.

---

## 20. Critical Hit & Backstab Specialization (`CritChanceBonus`, `CritDamageMultiplier` & `BackstabDamageMultiplier`)

### Concept
Allow precision materials (such as razor-thin obsidian or volcanic glass) to specialize in critical strikes and backstabs rather than relying solely on flat `DamageModifier`.

### Proposed Schema
* **`CritChanceBonus`** (`int`, default `0`): Flat percentage bonus (`-100` to `+100`) added to critical strike rolls when wielding or wearing the material.
* **`CritDamageMultiplier`** (`float`, default `1.0f`): Multiplier applied to critical hit bonus damage (`1.5f` = `+50%` stronger crits).
* **`BackstabDamageMultiplier`** (`float`, default `1.0f`): Multiplier applied on successful backstabs (`1.5f` = `1.5x` backstab multiplier on top of vanilla/SVA backstab scaling).

---

## 21. Climate & Region Attunement (`ClimateStatMultipliers` & `RegionBonuses`)

### Concept
Allow region-forged materials (such as Wrothgarian frost-iron or volcanic desert glass) to gain bonus performance in matching climates/regions and suffer penalties in opposite environments.

### Proposed Schema
* **`ClimateStatMultipliers`** (`Dictionary<string, float>`, default `null`): Maps DFU `ClimateBases` / climate names (`"Mountain"`, `"Desert"`, `"Swamp"`, `"Temperate"`, `"Subtropical"`, `"Woodlands"`, `"HauntedWoodlands"`) to scaling multipliers on `DamageModifier` and `ArmorRating` (e.g., `{ "Desert": 1.25f, "Mountain": 0.85f }`).
* **`RegionBonuses`** (`Dictionary<string, int>`, default `null`): Maps specific Iliac Bay `Region` names (`"Sentinel"`, `"Wayrest"`, `"Daggerfall"`, `"Wrothgarian Mountains"`, etc.) to flat `DamageModifier` / `ArmorRating` bonuses while adventuring in that region.

## 22. Material Tempering, Honing & Over-Repair (`MaxOverRepairRatio` & `HonedDamageBonus`)

### Concept
Allow precision metals or crystals to be honed beyond `100%` `maxCondition` (e.g. `125%` or `150%`), granting a temporary sharpness bonus while `currentCondition > maxCondition` until that extra edge wears down back to `100%`.

### Proposed Schema
* **`MaxOverRepairRatio`** (`float`, default `1.0f`): Maximum condition ratio permitted via smithing/honing (`1.25f` = up to `125%` condition).
* **`HonedDamageBonus`** (`int`, default `0`): Flat damage bonus active while `currentCondition > maxCondition`.
* **`HonedToHitBonus`** (`int`, default `0`): Flat to-hit accuracy bonus active while `currentCondition > maxCondition`.

---

## 23. Monster-Part & Trophy Materials (`MonsterHarvestGroups` & `KinshipBonuses`)

### Concept
Bind organic or creature-derived materials (such as Dragonbone, Chitin, Daedric Horn, or Werewolf Hide) to enemy creature families so they can drop exclusively from those enemies and grant kinship resistances or rival banes.

### Proposed Schema
* **`MonsterDropOnly`** (`bool`, default `false`): Prevents the material from appearing in general merchant stock unless sold by the player, restricting natural generation to monster loot pools.
* **`MonsterHarvestGroups`** (`List<string>`, default `null`): Creature groups or mobile types (`"Dragon"`, `"Daedra"`, `"Undead"`, `"Animals"`, `"Spriggan"`) that drop items/salvage of this material.
* **`KinshipResistances`** (`Dictionary<string, float>`, default `null`): Bonus elemental or physical damage multipliers when defending against the source creature group (e.g., Dragonbone armor reducing Dragon Fire damage).

---

## 24. Symbiotic / Level-Scaling Parasite Materials (`RoundMaintenanceCost` & `LevelScalingStep`)

### Concept
Create living, sentient, or parasitic materials whose stats grow dynamically with the wearer's character level in exchange for periodic Health, Fatigue, or Magicka upkeep while drawn or equipped.

### Proposed Schema
* **`DamagePerPlayerLevels`** (`int`, default `0`): Number of player levels required per `+1` `DamageModifier` step (e.g., `4` = `+1` damage every 4 levels; `0` disables scaling).
* **`ArmorPerPlayerLevels`** (`int`, default `0`): Number of player levels required per `+1` `ArmorRating` step.
* **`RoundHealthCost` / `RoundMagickaCost` / `RoundFatigueCost`** (`int`, default `0`): Resource points drained per magic round while equipped or unsheathed.

---

## 25. Expanded Backstab Cone Angle (`BackstabAngleBonus`)

### Concept
Allow shadow-forged or precision assassin materials to widen the directional rear-arc angle required to trigger a backstab, making stealth strikes more forgiving without requiring pixel-perfect rear alignment.

### Proposed Schema
* **`BackstabAngleBonus`** (`float`, default `0f`): Additional arc degrees added to DFU's default backstab detection cone while wielding a weapon (or wearing full armor) of this material.

---

## 26. Alchemical Channeling & Extended Blade Poisons (`AppliedPoisonChargesMultiplier` & `AppliedPoisonSavePenalty`)

### Concept
Forge porous or etched channels into a material specifically designed to retain applied alchemical blade poisons longer and increase their potency.

### Proposed Schema
* **`AppliedPoisonChargesMultiplier`** (`float`, default `1.0f`): Multiplies the number of hits/duration a player-applied blade poison (`weapon.poisonType`) lasts before wearing off (`3.0f` = 3x poison strikes per vial; interacts cleanly with SVA's `SkilledPoison` wipe roll).
* **`AppliedPoisonSavePenalty`** (`int`, default `0`): Penalty subtracted from the target's `DiseaseOrPoison` saving throw when struck by an applied poison on this weapon.

---

## 27. Soul-Bound / Cursed Equip Lock (`SoulBound` & `UnequipPenaltyEffects`)

### Concept
Support cursed or pact-bound materials that lock onto the wearer once equipped until cleansed by a Temple blessing or `Remove Curse` effect, or inflict backlash penalties if forcibly removed.

### Proposed Schema
* **`SoulBound`** (`bool`, default `false`): Prevents unequipping the item once equipped unless cleansed/blessed (`UnequipBlockedMessage` shown on attempt).
* **`UnequipPenaltyEffects`** (`List<Dictionary<string, object>>`, default `[]`): Debuff/curse `IEntityEffect` entries applied to the wearer when the item is removed or cleansed.
* **`UnequipBlockedMessage`** (`string`, default `null`): Custom HUD feedback shown when attempting to remove a bound item.

## 28. Reputation & Karma Resonance (`ReputationScalingStep` & `AlignmentPolarity`)

### Concept
Allow honorable or notorious materials (such as Dawn-Silver or Blackguard Iron) to scale their stats dynamically based on the player's regional reputation.

### Proposed Schema
* **`AlignmentPolarity`** (`string`, default `"Neutral"`): `"Honorable"` (scales with positive regional reputation), `"Notorious"` (scales with negative regional reputation), or `"Neutral"`.
* **`ReputationScalingStep`** (`int`, default `0`): Reputation points required per `+1` `DamageModifier` / `ArmorRating` bonus (and per `-1` penalty if polarity is inverted, e.g., committing crimes while wearing honorable gear).

---

## 29. Arcane Focus & Spell-Channeling (`SpellMagnitudeMultiplier` & `SpellDurationMultiplier`)

### Concept
Allow staves, crystal daggers, robes, or runescribed gauntlets to act as arcane catalysts that amplify cast spells while equipped or held.

### Proposed Schema
* **`SpellMagnitudeMultiplier`** (`float`, default `1.0f`): Multiplies the magnitude of spells cast by the wearer (`1.15f` = `+15%` stronger spell damage/healing/buffs).
* **`SpellDurationMultiplier`** (`float`, default `1.0f`): Multiplies the round duration of cast spells (`1.25f` = `+25%` longer spell duration).

---

## 30. Armor Penetration & Ethereal Strike (`ArmorPenetrationPercent` & `StrikeEtherealWithoutTier`)

### Concept
Allow ultra-thin, monomolecular, or phase-aligned weapon materials to bypass a percentage of the target's armor rating/absorption or strike ethereal enemies regardless of `EquivalentTier`.

### Proposed Schema
* **`ArmorPenetrationPercent`** (`float`, default `0f`): Fraction (`0.0f`–`1.0f`) of the defender's `ArmorValues` / SVA armor absorption ignored on physical hits (`0.5f` = ignores `50%` of armor).
* **`StrikeEtherealWithoutTier`** (`bool`, default `false`): Allows the weapon to hit high-`MinMetalToHit` creatures (Ghosts, Wraiths, Daedra) without triggering material-ineffective penalties even if `EquivalentTier` is low.

---

## 31. Tactical Stagger & Disarm on Hit (`StaggerChanceBonus` & `DisarmChanceBonus`)

### Concept
Give heavy, hooked, or unbalanced materials crowd-control utility by adding percentage chances to stagger/interrupt enemy attacks or knock weapons out of an opponent's hand on hit.

### Proposed Schema
* **`StaggerChanceBonus`** (`int`, default `0`): Additional percentage chance (`0–100`) on melee hit to interrupt the target's current attack animation / apply brief stagger.
* **`DisarmChanceBonus`** (`int`, default `0`): Additional percentage chance (`0–100`) on melee hit to disarm an armed human/class enemy (contested against target Strength/Agility).

---

## 32. Prismatic Mirage & Displacement (`IncomingHitPenalty` & `DisplacementChance`)

### Concept
Allow light-bending or mist-woven materials to distort the wearer's silhouette in combat, penalizing incoming enemy accuracy or causing hits to phase through harmlessly.

### Proposed Schema
* **`IncomingHitPenalty`** (`int`, default `0`): Flat to-hit penalty subtracted from incoming attacks against the wearer (e.g., `-10` or `-15`).
* **`DisplacementChance`** (`int`, default `0`): Percentage chance (`0–100`) for an incoming landed hit to miss via optical/dimensional displacement.

---

## 33. Special Cloth & Robe Armor Materials (`AllowClothing` & `TargetClothingTags`)

### Concept
Extend custom materials beyond `Weapons` and `Armor` to support `MensClothing` and `WomensClothing` templates (Robes, Tunics, Cloaks, Hoods, Shoes, Gloves)—allowing modders to create enchanted silks, mage vestments, and shadow-weave garments that grant optional `ArmorRating`, `EquippedEffects`, and `SpellCostMultiplier` without violating class `ForbiddenArmors` restrictions.

### Proposed Schema
* **`AllowClothing`** (`bool`, default `false`): Enables the material to be applied to `ItemGroups.MensClothing` and `ItemGroups.WomensClothing` templates.
* **`TargetClothingTags`** / **`ExcludeClothingTags`** (`List<string>`, default `null`): Whitelists or blacklists specific clothing templates (`"Robe"`, `"Cloak"`, `"Tunic"`, `"Shoes"`, `"Gloves"`, `"Hat"`).
* **Combat & SVA Integration:** Clothing with `ArmorRating > 0` syncs AC to its covered `EquipSlots` (`ChestArmor`, `Cloak1`/`Cloak2`, `Head`, `Feet`, `Hands`) while bypassing `ForbiddenArmors` equip blocks and retaining `100%` Dodging effectiveness under SVA.
