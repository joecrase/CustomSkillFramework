# CustomSkillFramework (v1.2) — Feature Overview

`CustomSkillFramework` (CSF) is an extensible Daggerfall Unity framework that allows mod authors to register custom skills, bind them to gameplay triggers, integrate them into character creation, guilds, enchanting, random loot, and Skill Books, and maintain compatibility with popular UI and progression mods—all without modifying core DFU files.

---

## 1. Custom Skill Registration, Hidden Skills & Persistence
* **ModMessage API (`RegisterSkill`):** Register skills via `CustomSkillDefinition` or `Dictionary<string, object>` with configurable `SkillId`, `DisplayName`, `Description`, `GoverningStat`, `AdvancementMultiplier`, tier starting values (`Primary`, `Major`, `Minor`, `Miscellaneous`), loot eligibility (`AllowLootEnchantments`), and Skill Books metadata (`AllowSkillBook`, `BasicBookTitle`, `AdvancedBookTitle`, `IsMagicSkill`).
* **Hidden / Locked Skills (`StartHidden`):** Register secret or unlockable skills that stay hidden from Custom Class Creation, Character Sheet dialogs, Item Maker, random loot, and Skill Books until unlocked via single events (`UnlockEventKey`), OR lists (`UnlockEventKeys`), multi-step AND condition groups (`UnlockConditionGroups` / `"EventA + EventB"`), or direct `UnlockSkill` messages—with optional `ShowInGuildTrainingWhileHidden`, `LockedGuildTrainingMessage`, `AllowLootWhileHidden`, `AllowBookWhileHidden`, and `UnlockMessage` customization.
* **Save-Data Persistence (`CustomSkillSaveData`):** Automatically serializes and restores custom skill tiers, levels, accumulated uses, unlock states and partial condition progress, custom class placeholder mappings, and custom item enchantments per save file.
* **Live Modifiers (`ModifySkill` / `RemoveSkillModifier`):** Supports stackable, source-keyed temporary (world-second timed) and permanent fortify/drain modifiers on any custom skill.
* **Vanilla-Parity Skill Checks (`RollSkillCheck`):** One-call d100 skill check helper incorporating live skill level, difficulty, governing stat bonus, Luck bonus, fatigue penalty, and automatic tally awards on success/failure.

---

## 2. Event-Driven Skill Progression Engine
* **Declarative Event Triggers (`RegisterTrigger`, `UnregisterTrigger`, `RegisterVanillaTrigger`, `UnregisterVanillaTrigger` & `FireEvent`):** Bind any built-in or custom `EventKey` to a custom skill—or directly to a **vanilla Daggerfall skill** (`DFCareer.Skills`)—with configurable `FlatAmount` and `Multiplier` scaling.
* **Over 180 Built-In Event Keys Across 8 Categories:**
  * **Combat & Magic:** `OnWeaponAttack`, `OnWeaponHit`, `OnEnemyKilled` (plus `:Group`, `Type:`, `Id:`, `Name:` with player kill attribution), `OnEnemyPacified` (plus `:Group`, `Type:`, `Id:`, `Name:`), `OnSpellCast`, `OnMagicRound`, `OnMissileImpact`, `OnPlayerDamaged`, `OnPlayerHealed`, `OnMagickaDepleted`.
  * **Movement & Exploration (Active Minute Buckets):** `OnWildernessTravelMinute`, `OnRidingMinute`, `OnSailingMinute`, `OnSwimmingMinute`, `OnSubmergedMinute`, `OnClimbingMinute`, `OnLevitatingMinute`, `OnCrouchingMinute`, `OnFastTravel`.
  * **World, Environment & Time:** `OnEnterLocation`, `OnExitLocation`, `OnEnterInterior`, `OnExitInterior`, `OnEnterDungeon`, `OnExitDungeon`, `OnRegionChanged`, `OnClimateChanged`, `OnWeatherChanged` / `OnWeather:<Type>`, `OnSeasonChanged` / `OnSeason:<Season>`, `OnDawn`, `OnDusk`, `OnMidday`, `OnMidnight`, `OnNewHour`, `OnNewDay`.
  * **Economy, Crafting & Social:** `OnItemBought`, `OnItemSold`, `OnItemRepaired`, `OnItemIdentified`, `OnShopStolen`, `OnGoldGained`, `OnTempleDonated`, `OnBankTransaction`, `OnHousePurchased`/`Sold`, `OnShipPurchased`/`Sold`, `OnLoanTaken`/`Repaid`, `OnIngredientCollected`, `OnPotionBrewed`, `OnSpellCrafted`, `OnItemEnchanted`, `OnWagonStored`, `OnTavernEatOrDrink`, `OnRoomRented`, `OnNpcTalked`, `OnBookRead`, `OnSkillBookRead` / `OnSkillBookRead:<SkillId>`.
  * **Quests, Guilds, Crime & Afflictions:** `OnQuestStarted` / `OnQuestCompleted` / `OnQuestFailed` (plus `:<QuestName>`, `Faction*:<FactionId>`, and `OnQuestTask:<QuestName>:<TaskName>`), `OnGuildJoined`, `OnGuildRankUp`, `OnGuildTrained`, `OnCrimeCommitted` / `OnCrime:<Type>`, `OnCourtAppeared`, `OnImprisoned`, `OnReleasedFromPrison`, `OnDiseaseContracted`/`Cured`, `OnPoisoned`/`Cured`, `OnVampirismContracted`/`Cured`, `OnLycanthropyContracted`/`Cured`, `OnBeastFormTransformed`, `OnSkillUnlocked` / `OnSkillUnlocked:<SkillId>`.
  * **29 Auto-Evaluated Composite Contextual Events:** Automatically evaluates player location, time of day, weather, light sources, armor state, and low health when base events fire (e.g., `OnMountedCombatKill`, `OnSneakAttackKill`, `OnDarknessKill`, `OnFullMoonSpellCast`, `OnTownNightSneakMinute`, `OnHarshWeatherTravelMinute`, `OnUnarmoredHitTaken`).

---

## 3. Advancement & Character Level-Up Parity
* **6-Hour Advancement Cycle (`CustomSkillAdvancementSystem`):** Evaluates accumulated uses every 6 in-game hours and upon waking from rest, applying DFU's exact Reflexes scaling (`0.75x` to `1.25x`) and level-up thresholds.
* **Mastery Cap Enforcement:** Enforces DFU's 95% skill cap until at least one Primary skill reaches 100%, triggering the classic Master fanfare and popup upon reaching 100% in a Primary custom skill.
* **Character Level-Up Integration:** Combines Primary, Major, and Minor custom skills with vanilla career skills using DFU's exact qualifying formula (all 3 Primary + top 2 Major + top 1 Minor) to trigger true Level-Up mode on the Character Sheet.

---

## 4. Character Creation & Character Sheet Integration
* **Custom Class Creation (`CustomCreateCharCustomClass` & `CustomClassCreationHook`):** Injects unlocked custom skills alphabetically into the custom class skill picker, tracks bonus skill allocations and biography adjustments through `CreateCharAddBonusSkills` and `CreateCharSummary`, supports starting skill adjustments via `ApplyCreationSkillBonus`, and restores placeholder vanilla skills cleanly at game start.
* **Character Sheet UI (`CustomCharacterSheetWindow`):** Displays unlocked custom skills in their assigned tier dialogs (`Primary`, `Major`, `Minor`, `Miscellaneous`) with live highlight colors for fortified/drained skills and governing stat abbreviations.

---

## 5. Guild Training & Rank Progression
* **Guild Skill Binding (`RegisterGuildSkill`):** Binds custom skills to any guild for trainer availability (`AvailableForTraining`) and/or rank eligibility (`CountsForRank`), with optional per-binding and global overrides (`SetTrainingConfig`) for max training level, price, hours passed, fatigue cost, and tally range.
* **Alphabetized Guild Trainers (`CustomGuildTrainingHook`):** Merges eligible custom guild skills alphabetically alongside vanilla trainable skills, and supports custom rejection popups (`LockedGuildTrainingMessage`) when `ShowInGuildTrainingWhileHidden` is enabled.
* **Rank Advancement & Join Protection (`CustomGuildProgressionHook`):** Evaluates qualifying unlocked custom skills when joining a guild or checking 28-day rank promotions, and prevents false demotions/expulsions when vanilla rank checks don't recognize custom skills.

---

## 6. Enchanting, Loot & Auto-Pacify Systems
* **Item Maker Integration (`CustomSkillItemMakerHook` & `CustomSkillEnchantmentRegistry`):** Adds `Enhance Skill` entries for unlocked custom skills to the Item Maker, displays custom powers in inventory Item Info popups, and automatically syncs fortify modifiers when items are equipped/unequipped.
* **Vanilla-Parity Magic Loot (`CustomSkillLootHook` & `RollCustomSkillLoot` / `CreateCustomSkillMagicItem`):** Converts regular magic items in tabled loot and enemy corpses at exact vanilla probability parity (`K / (N + K)`) into `"[Item] of [Custom Skill]"` magic items.
* **Declarative Auto-Pacify (`RegisterAutoPacify` / `UnregisterAutoPacify`):** Allows mods to register rules (by `MobileTypes`, `CareerIndices`, `EnemyGroups`, `EntityTypes`, `ExcludeMobileIds`, or custom predicates) to automatically attempt pacification on first enemy encounter using custom or vanilla skills.

---

## 7. Third-Party Mod Compatibility
* **Viewable Skill Progress (`CustomCharacterSheetVspCompat`):** Renders VSP progress bars, fill colors (`READY`, `MASTERED`, `MAXED`), text formats, and HUD/sound ready-to-level notifications for custom skills while sanitizing placeholder career slots (with configurable `MiscBarOffsetX`/`MiscBarOffsetY` mod settings).
* **The Penwick Papers (`CustomSkillPenwickCompat`):** Detects when Penwick Papers' `GoverningAttributes` option is enabled and mirrors its permanent governing stat curve (`1 / Sqrt((stat - 9) / 50)`), `2.0x` soft ceiling when `Skill >= Stat`, and `SkillPerLevel` character level-up pacing.
* **Training Service Overhaul (`CustomGuildTsoCompat`):** Integrates custom guild skill training with TSO's hall quality caps, confirmation dialogs, gold pricing, HP/Magicka/Fatigue costs, and Mercantile tallies.
* **RoleplayRealism Refined Training (`CustomGuildRrCompat`):** Supports RoleplayRealism's `GuildServiceTrainingRR` window when TSO is not overriding it, mirroring `variableTrainingPrice` scaling and the `"Train for a week"` (`intensiveTraining`) option for custom guild skills.
* **Skill Books (`CustomSkillBooksCompat` & `CustomSkillBookItem`):**
  * Registers save-safe `CustomBasicSkillBook` and `CustomAdvancedSkillBook` items (bound via deterministic FNV-1a `SkillId` hash + `shortName`) when Ralzar's **Skill Books** mod is enabled, respecting its `ReadingPrompt` setting, intelligence/fatigue/magicka gates, and Primary/Major/Minor/Misc skill caps (`70/60/50/40`, `+20` and `min 40` for Advanced).
  * Proportionally replaces spawned vanilla skill books (`N_custom / (13 + N_custom)`) on Bookseller shelves and enemy corpses so shop stock and drop rates stay balanced.
  * Piggybacks vanilla *Tomes/Tablets of Arcane Knowledge* (`553`/`554`) without Harmony so custom skills flagged with `IsMagicSkill = true` can gain bonus study XP.

---

## 8. Developer & Debugging Tools
* **Live Skill & Advancement Inspector (`csf_debug_ui`):** Sortable, filterable in-game overlay showing character level-up progress alongside every custom and vanilla skill's tier, level, effective uses, uses needed, and completion percentage (marking locked skills with `[LOCKED]`).
* **Console Command Suite (`csf_help`):** Full set of commands (`csf_status`, `csf_debug`, `csf_set_skill`, `csf_raise_skills`, `csf_buff`, `csf_enchant`, `csf_roll`, `csf_tally`, `csf_test_register`, `csf_test_hidden`, `csf_test_trigger`, `csf_unbind_trigger`, `csf_unbind_all_triggers`, `csf_test_vanilla_trigger`, `csf_unbind_vanilla_trigger`, `csf_test_guild`, `csf_test_guild_promo`, `csf_test_loot`, `csf_test_book`).
