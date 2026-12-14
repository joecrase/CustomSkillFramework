# CustomSkillFramework (v1.3) — Automated & Player Regression Test Guide

This guide documents all **12 test suites** in `Debug/Tests/CustomSkillTestRunner.cs` (`csf_run_all_tests`), covering both:
1. **Technical Verification:** What internal APIs, `ModMessage` endpoints, reflection bindings, live combat/magic engines, and state assertions each suite runs programmatically.
2. **Player-Focused In-Game Testing:** Step-by-step instructions to manually verify each part and sub-part during live gameplay.

---

## Running the Automated Test Runner (`csf_run_all_tests`)

Open the Daggerfall Unity console (`~` / backtick) while loaded into any active save:

| Command | Behavior |
| :--- | :--- |
| **`csf_run_all_tests`** | Runs all **11 synchronous suites** (`1`–`9`, `11`, and `12A`–`12H`/`12J`–`12L`) plus the **12I** 3D physics coroutine without opening any UI windows. |
| **`csf_run_all_tests ui`** *(or `all`)* | Runs all synchronous suites, launches **Suite 10** (multi-frame UI coroutine), and runs the **12I** 3D physics coroutine. |
| **`csf_run_all_tests [1..12 \| keyword]`** | Runs a single targeted suite by number or keyword (`registry`, `advancement`, `modifiers`, `triggers`, `hidden`, `guild`, `enchant`, `reflection`, `compat`, `ui`, `material`, `live`). |


> **Zero-Pollution Guarantee:** Every automated test uses isolated `CSF.SelfTest.*` identifiers, snapshots modified player fields (`SkillUses`, `ItemEquipTable`, `CurrentLevelUpSkillSum`, `ReadyToLevelUp`), and scrubs all test skills, triggers, modifiers, enchantments, and guild bindings inside a `finally` block.

## Suite 1: Registry, Creation Bonuses & Save Round-Trip (`registry`)

### Technical Implementation
* **Registration Guards & GoverningStat Fallbacks:** Verifies `CustomSkillRegistry.Register` rejects `null`, empty, or whitespace `SkillId`s and unsupported `ModMessage` payloads, while gracefully warning and defaulting to `DFCareer.Stats.Intelligence` whenever `GoverningStat` is omitted, passed as `DFCareer.Stats.None`, or given an unrecognized string.
* **Payload Coercion, Fallbacks & Atomic Rollback:** Tests `RegisterSkill` dictionary coercion for `GoverningStat` across enum, case-insensitive string (`"agility"`), and integer values, verifies `DisplayName` defaults to `SkillId` when omitted, validates `BasicBookTitle` and `AdvancedBookTitle` schema mapping, confirms inline `Triggers` and `Guilds` (`List<string>` and `List<Dictionary<string, object>>`) bind on valid registrations, and proves duplicate `SkillId` or duplicate `DisplayName` (case-insensitive) rejections perform an atomic rollback without registering nested triggers or guilds.
* **Skill Query & Modifier `ModMessage` Round-Trips:** Verifies `GetSkillLevel`, `GetSkillTier`, `ModifySkill`, `GetLiveSkillLevel`, `RollSkillCheck`, and `RemoveSkillModifier` through `SendModMessage` end to end.
* **All 4 Tiers & `TallySkill` Boundaries:** Cycles a skill across `Miscellaneous` (`7%`), `Minor` (`16%`), `Major` (`24%`), and `Primary` (`33%`), verifying `SetSkillTier` sets each tier's configured starting value and resets `Uses` to `0`. Tests `TallySkill` boundary behavior (`0` and `-10` ignored, `+12` applied, `short.MaxValue` overflow clamped at `32767`).
* **Creation Skill Bonuses & Clamping:** Stages a skill via `CharacterCreationStaging.SetPendingCreationSkill`, sends `ApplyCreationSkillBonus` (`+4`), queries `GetPendingCreationSkills` (`Dictionary<string, int>`), and verifies `ApplyPendingCreationTiers()` resolves final level `37%` (`33 + 4`). Also verifies `object[]` bonus clamping (`+500 -> 100%`, `-500 -> 1%`) and rejection on unregistered skills.
* **Biography Delta Preservation:** Simulates `CharacterDocument.startingSkills` vs. `workingSkills` (`+6` biography bonus) and verifies `ApplyPendingCreationTiers()` preserves the exact delta (`32 + 6 = 38%`).
* **JSON Save/Load Round-Trip, Reset & Legacy Migration:** Exports `CustomSkillSaveData.GetSaveData()`, serializes via `SaveLoadManager.Serialize(typeof(CustomSkillSaveDataBlob), ...)`, verifies both `RestoreSaveData(null)` and `NewSaveData()` reset live states, placeholder career skills, and item enchantments to defaults, deserializes via `SaveLoadManager.Deserialize`, and calls `RestoreSaveData`—verifying `Primary` tier, `Level = 37`, `Uses = 12`, `PlaceholderCareerSkills`, and `ItemEnchantments` all survive intact, plus legacy save migration (`UnlockStateInitialized == false` on `StartHidden` skills).

### How a Player Can Test Each Part In-Game
1. **Skill Registration & Status:**
   * Run `csf_test_register TestMod.Foraging Foraging` and `csf_status`.
   * Confirm **Foraging** appears at `5%` (`Miscellaneous`, `0` uses).
2. **Direct XP & Level Setting:**
   * Run `csf_set_skill Foraging 35` and `csf_tally TestMod.Foraging 12`.
   * Run `csf_status` and confirm `Level: 35% | Uses: 12`.
3. **Save & Reload Persistence:**
   * Press **F9** (QuickSave), run `csf_set_skill Foraging 10` to alter the live state, then press **F12** (QuickLoad).
   * Run `csf_status` and open the Character Sheet (**F5**) to verify `Level: 35%`, `Uses: 12`, equipped custom enchantments, and skill tiers all return to their saved values.
4. **Biography Bonus Preservation:**
   * Start a **New Game -> Custom Class**, pick a custom skill in **Primary** (`30%`), answer biography questions that grant bonuses to your class skills, and confirm on the **Summary** screen and in-game **F5** Character Sheet that the bonus points are added on top of `30%`.

## Suite 2: Advancement Math, Mastery Cap & Level-Up Sync (`advancement`)

### Technical Implementation
* **Multiplier Validation Guards:** Verifies `CustomSkillRegistry.Register` and `CustomSkillPenwickCompat.TryCalculateTalliesNeeded` catch invalid or non-positive `AdvancementMultiplier` values (`0f`, `-2.5f`, `NaN`/`Infinity`), log a warning on registration, and default them to `1.0f`.
* **Vanilla Formula & Reflexes Parity:** Asserts `GetTalliesNeededForAdvancement` matches `FormulaHelper.CalculateSkillUsesForAdvancement` (respecting any active third-party `FormulaHelper` override on whole-integer multipliers and Penwick Papers' governing-attribute formula when active), scales upward for higher multipliers (`2.5f`), returns `0` for `<= 0` raw uses, and replicates vanilla DFU's fixed-point bitshift (`(rawUses * (0x10000 - (((int)reflexes - 2) << 13))) >> 16`) across all **5 `PlayerReflexes` settings** (`VeryHigh`, `High`, `Average`, `Low`, `VeryLow`).
* **Exhaustive 5-Point Stat/Skill/Level/Multiplier Matrix & Reflexes Thresholds:** Evaluates **1,500 standard combinations** and **1,500 Penwick Governing Attributes combinations** (`5` skill levels `[1, 30, 59, 80, 100]` × `5` governing stat levels `[10, 35, 59, 80, 100]` × `4` player levels `[1, 10, 25, 50]` × `5` skill multipliers `[0f, 0.5f, 1.0f, 1.5f, 3.0f]` × `3` career multipliers `[0.5f, 1.0f, 2.5f]`) on an isolated `PlayerEntity`, verifies the exact `statValue - 1` vs. `statValue` `2.0x` exceeding-governing-attribute penalty boundary and `DFCareer.Stats.None` parity, and proves `EvaluateAllSkills` holds at `minRawToAdvance - 1` and advances `+1` (resetting `Uses = 0`) at `minRawToAdvance` across all **5 `PlayerReflexes` tiers**.
* **Advancement Threshold Boundaries:** Verifies `Uses = 0` and `Uses = needed - 1` do not level up, exact `Uses = needed` increments `Level` by `+1` and resets `Uses = 0`, and excess uses (`needed + 50`) still advance by only `+1` per evaluation cycle while resetting `Uses = 0`.
* **Locked Skill Advancement Suppression:** Confirms a `StartHidden` skill with `Uses = short.MaxValue` does not advance while locked, resets stale pre-unlock uses to `0` upon `UnlockSkill`, and advances normally once unlocked and tallied.
* **Vanilla 95 / 100 Mastery Cap:** Verifies non-Primary skills can advance `95 -> 96` before any Primary skill reaches `100`, confirms `HasMasteredPrimarySkill` flips `true` when a Primary skill reaches `100`, proves other skills cap at `95` once a Primary skill is mastered (while resetting `Uses` to `0`), and ensures a `100` skill never advances to `101`.
* **6-Skill Career Pooling & Level-Up Sync:** Evaluates advancement across all **4 tiers** (`Primary`, `Major`, `Minor`, `Miscellaneous`), confirms `CountsTowardCharacterLevel` returns `true` only for `Primary`/`Major`/`Minor`, pools **4 Primary**, **3 Major**, **2 Minor**, and **Miscellaneous** skills across vanilla and custom slots to verify only the **top 3 Primary + top 2 Major + top 1 Minor** count toward `CurrentLevelUpSkillSum`, and proves normal skill advancement increments `CurrentLevelUpSkillSum` by `+1` without shifting `StartingLevelUpSkillSum`, whereas mid-save skill registration shifts `StartingLevelUpSkillSum` with `CurrentLevelUpSkillSum` so unearned character levels are not granted.

### How a Player Can Test Each Part In-Game
1. **6-Hour & Rest Advancement:**
   * Run `csf_tally TestMod.Foraging 50` (enough to exceed `Uses Needed` in `csf_debug_ui`), then rest for **6+ hours**.
   * Confirm the HUD banner `"Your Foraging skill has improved."` appears, the skill increments by `+1%`, and `Uses` resets to `0`.
2. **Character Level-Up Progress:**
   * Open `csf_debug_ui` on a character with a `Primary`, `Major`, or `Minor` custom skill.
   * Run `raiseskill <SkillName>` until `Qualifying Skill-Ups Gained` reaches `15` (or Penwick Papers' `SkillPerLevel`), then rest—confirm the Character Sheet opens in **Level-Up Mode** with attribute points to spend.
3. **95% Mastery Cap & 100% Master Popup:**
   * On a character with no Primary skill at `100%`, set a `Major` or `Miscellaneous` custom skill to `95%` (`csf_set_skill Foraging 95`), add uses (`csf_tally TestMod.Foraging 200`), and rest—confirm it advances to `96%`.
   * Set a `Primary` custom skill to `99%`, advance it to `100%`, and confirm the classic Master fanfare/popup triggers and caps other skills at `95%`.

## Suite 3: Modifiers & RollSkillCheck (`modifiers`)

### Technical Implementation
* **Validation Guards & Unregistered Skill Bounds:** Verifies `GetLiveSkillLevel` returns `0` and `AddOrUpdateModifier`/`RemoveModifier` return `false` for unregistered or empty `SkillId`s, and confirms `null`/whitespace `SourceId`s normalize cleanly to `"GenericMod"`.
* **Same-`SourceId` Replacement, Multi-`SourceId` Stacking & `Amount = 0` Removal:** Confirms updating an existing `(SkillId, SourceId)` replaces its delta rather than double-stacking, distinct `SourceId`s sum additively, `ModifySkill` with `Amount = 0` deletes only that `SourceId`, `RemoveSkillModifier` (`object[]`) clears individual modifiers, and `ClearAll()` wipes all active modifiers.
* **Live Skill Clamping (`1..200`):** Verifies severe drains clamp `GetLiveSkillLevel` to a minimum floor of `1%` and large fortifies clamp to a maximum ceiling of `200%` without mutating the underlying permanent skill level.
* **Timed Modifier Expiration & Refresh:** Advances `DaggerfallUnity.Instance.WorldTime.Now` to confirm timed modifiers remain active prior to expiration, extend cleanly when refreshed with a new duration, and expire automatically once elapsed.
* **`RollSkillCheck` Vanilla Parity, Clamping (`5%..95%`), Defaults, `IncludeStats` & Deterministic Tallies:** Verifies unregistered `SkillId`s safely return `Success = false` with `0` stats, confirms omitted optional parameters default cleanly (`Difficulty = 0`, `TallyOnSuccess = 0`, `TallyOnFail = 0`, `IncludeStats = true`), clamps `Chance` strictly between `5%` (`Difficulty = +500`) and `95%` (`Difficulty = -500`), feeds fortified `EffectiveSkill` into neutral/offset checks, verifies `IncludeStats = false` returns a lean 1-key dictionary (`"Success"`) while `IncludeStats = true` returns all 5 keys (`Success`, `Roll`, `Chance`, `EffectiveSkill`, `BaseSkill`), deterministically verifies both `TallyOnSuccess` and `TallyOnFail` award exact uses on pass/fail outcomes, and proves locked `StartHidden` skills roll against their live skill level (not auto-fail) while suppressing tallies.

### How a Player Can Test Each Part In-Game
1. **Skill Buffs, Debuffs & Clamping:**
   * Equip a custom-enchanted item (`csf_grant_magic_item`) or apply a modifier via a third-party mod (`ModifySkill`).
   * Run `csf_status` and open the **F5** Character Sheet—confirm `Live` skill reflects `Base + Modifier` (clamped between `1%` and `200%`) while `Base` stays unchanged.
2. **Timed Modifier Expiration:**
   * Apply a temporary skill modifier with `DurationSeconds` (e.g., `60`), check `csf_status` to verify the active bonus, wait/rest past `60` in-game seconds, and re-run `csf_status` to confirm the bonus expires cleanly.
3. **Skill Check Resolution (`RollSkillCheck`):**
   * Trigger a mod action that calls `RollSkillCheck` (with `csf_trace` enabled) and inspect the Unity log to verify `Roll`, clamped `Chance` (`5%..95%`), `EffectiveSkill`, and outcome tallying.

## Suite 4: Triggers, Composites & Vanilla Skill Hooks (`triggers`)

### Technical Implementation
* **Validation Guards & Duplicate Trigger Replacement:** Verifies `RegisterTrigger` rejects unregistered `SkillId`s and blank `EventKey`s, and confirms registering the same `(SkillId, EventKey)` or `(VanillaSkill, EventKey)` twice updates/replaces the existing binding in place (logging a notice) rather than double-stacking uses.
* **Formula Combinations & Clamping:** Tests flat-only (`Multiplier = 0`), multiplier-only (`FlatAmount = 0` with `Mathf.RoundToInt`), negative/zero clamping (`<= 0` awards `0` uses without subtracting), and `short.MaxValue` (`32767`) overflow clamping.
* **All 3 `FireEvent` Payload Formats:** Verifies `FireEvent` via plain `string` (`amount = 1`), `object[] { eventKey, amount }`, and `Dictionary<string, object> { EventKey, Amount }`.
* **Composite Predicates, Multiplier Scaling, Aliases, Negations & Unknown-Token Guard:** Verifies `CompositeEventEvaluator.IsKnownConditionToken` across all **16 predicates**, their aliases, and `!` negations; confirms strict `P != !P` logical negation consistency across all 16 predicates; drives live `PlayerEntity.CurrentHealth` to verify `LowHealth` / `IsLowHealth` / `!LowHealth`; tests multi-condition AND expressions (`+ !InCombat + !Crouching`), mixed-case/padded negation expressions (`"  !  iNcOmBaT  "`), and `Multiplier > 0` scaling on composite expressions; confirms unrecognized condition tokens log a warning on registration and never fire; and tests `UnregisterTrigger` and `UnregisterAllTriggersForSkill` (both `object[]`/`string` and `Dictionary` payloads) alongside `HasAnyPacifyTriggers` reference counting.
* **Vanilla Skill Coercion, Multi-Listener Fan-Out, Vanilla Unregister & Hook Re-Registration:** Verifies `ParseVanillaSkillObject` rejects `DFCareer.Skills.None`, unknown strings, and out-of-range integers (`999`), while accepting `int`, spaced strings (`"Short Blade"`), and `DFCareer.Skills` enums; confirms **2 custom skills + 2 vanilla skills** bound to the same `EventKey` all fire independently; verifies `UnregisterVanillaTrigger` and `UnregisterAllTriggersForVanillaSkill` across both `object[]`/`string` and `Dictionary` payloads; and cycles `WorldAndEconomyEventHooks.UnregisterAll()` -> `RegisterAll()` to ensure `WorldTime.OnNewHour` and `WorldTime.OnNewDay` detach cleanly without duplicate subscriptions.

### How a Player Can Test Each Part In-Game
1. **Built-In & Custom Event Triggers:**
   * Enable `csf_trace`, bind a custom or vanilla skill to a built-in event (such as `OnEnemyKilled`, `OnPickpocketSuccess`, `OnItemRepaired`, or `OnSleepHour`), and perform that action in-game.
   * Confirm the Unity console logs `[CustomSkillFramework] Event fired: ...` and `csf_status` shows the scaled `Uses` increase.
2. **Composite Context Predicates:**
   * Bind a trigger with context conditions (e.g., `OnMeleeHit + InCombat + !Crouching` or `OnOutdoorStep + IsNight + IsWilderness`).
   * Trigger the base action both when the conditions are met and when one condition fails—confirm `Uses` only increments when **every** condition in the chain evaluates true.

## Suite 5: Hidden / Locked Skills, Multi-Step Unlocks & Auto-Pacify (`hidden`)

### Technical Implementation
* **API Guards, Idempotency & Message Formatting:** Verifies `IsSkillUnlocked` and `UnlockSkill` safely return `false` (with warning logs) for `null`, whitespace, unregistered `SkillId`s, and invalid `ModMessage` payloads; confirms skills with `StartHidden = false` begin unlocked and return `false` on redundant `UnlockSkill` calls; and validates `%s` substitution, `{0}` positional formatting, and graceful handling of malformed `{...}` braces in `UnlockMessage` without throwing `FormatException`.
* **Locked Suppression, Tier Assignment & Pool Visibility Flags:** Confirms `TallySkill` and `CustomSkillAdvancementSystem.EvaluateAllSkills` suppress progress while a skill is locked; verifies `SetSkillTier` on a locked hidden skill updates its tier and starting level (logging a warning) while keeping it locked and excluded from `ComputeCombinedLevelUpSkillSum` until unlocked; and tests `AllowLootWhileHidden`, `AllowBookWhileHidden`, `ShowInGuildTrainingWhileHidden`, and `GetRankSkillsForGuild` exclusion while hidden.
* **OR-of-ANDs, Repeated-Step Multiset Counting, Chained Unlocks & Save/Load Persistence:** Exercises `UnlockEventKey` (`OR`), `UnlockEventKeys` (`AND` in reverse/out-of-order completion), and `UnlockConditionGroups` (`RepeatStep + RepeatStep`), proving duplicate fires of a single-occurrence step (`StepA` twice on `StepA + StepB`) do not double-count, whereas repeated-step groups require the exact number of occurrences; verifies `ExportActiveStates` / `ImportActiveStates` preserves partial `CompletedUnlockEvents` across save/load round-trips as well as legacy save migration (`UnlockStateInitialized == false`); and confirms multi-hop chained unlocks via `OnSkillUnlocked:<SkillId>` and global `OnSkillUnlocked`.
* **Auto-Pacify Modes, Full Monster Group Matrix, Vanilla Language Skills & Rejection Gates:** Validates `RegisterAutoPacify` / `UnregisterAutoPacify` input guards, verifies rules bound to locked hidden skills stay inactive until unlocked, tests all **4 `AutoPacifyTargetKind` modes** (`Any`, `EnemyId`, `HumanEnemy` vs. monster rejection, and `MonsterGroup` across **all 38 listed creatures** spanning all **6 groups**: `Animals`, `Fey`, `Monsters`, `Atronachs`, `Undead`, `Daedra`), tests all **10 vanilla language skills** (`Dragonish`, `Orcish`, `Daedric`, `Harpy`, `Giantish`, `Spriggan`, `Centaurian`, `Impish`, `Nymph`, `Streetwise`) via `VanillaSkill`, verifies `EnabledPredicate`, `CustomRollFormula`, `TallyOnFail`, `EntityTypes` filtering, and `%s` `SuccessMessage` formatting, confirms `MobileTeams.CityWatch` and `MobileTeams.PlayerAlly` immunity, enforces `MinSkillLevel` (including fortified `Live` skill levels), tests `BaseChance` / `ChancePerSkillPoint` clamping (`0%` guaranteed fail vs. `100%` guaranteed success), exercises `UseSkillCheckRoll = true`, enforces `RequirePlayerNotAttacked = true` via `CombatAttributionTracker` (with cycle deduplication and `ClearCycleCache`), confirms `MarkAutoPacified` awards `TallyOnSuccess` without double-firing `OnEnemyPacified`, and verifies live third-party mod rules remain intact.

### How a Player Can Test Each Part In-Game
1. **Hidden Registration & Character Sheet Exclusion:**
   * Run `csf_test_hidden TestMod.Runecrafting Runecrafting "OnJournalOpened + OnAutomapOpened" true`.
   * Run `csf_status` (`[LOCKED]`) and open **F5** Character Sheet -> Miscellaneous Skills to confirm **Runecrafting** is hidden.
2. **Tally Suppression While Locked:**
   * Run `csf_tally TestMod.Runecrafting 10` and verify `Uses` remains `0` in `csf_status`.
3. **Locked Guild Training Rejection:**
   * Run `csf_test_guild Runecrafting "Mages Guild"`, speak to a Mages Guild trainer, select **Runecrafting**, and confirm the locked rejection message appears without charging gold or advancing time.
4. **Multi-Step Unlock Execution & Persistence:**
   * Open the Quest Journal (**J**) -> verify **Runecrafting** stays `[LOCKED]` (`1/2` steps).
   * QuickSave (**F9**) and QuickLoad (**F12**) to confirm `1/2` unlock progress persists, then open the Automap (**M**) -> confirm the HUD unlock banner fires, **Runecrafting** becomes unlocked in `csf_status`, appears on the **F5** Character Sheet, and now accepts `csf_tally`.
5. **Auto-Pacify Encounter Verification:**
   * Register an Auto-Pacify rule via a mod (or test trigger) for a creature group (e.g., `Animals` or `Fey`), enter a dungeon/wilderness area with that creature while your skill meets `MinSkillLevel` and without attacking first, and confirm the enemy turns friendly (`PlayerAlly`) on alert and awards `TallyOnSuccess` uses.

## Suite 6: Guild Registry, Training & Promotion (`guild`)

### Technical Implementation
* **Validation Guards, In-Place Replacement & Guild Name Normalization:** Verifies `RegisterGuildSkill` rejects `null` payloads, blank or unregistered `SkillId`s, and bindings missing both `GuildGroup` and `GuildName`; confirms duplicate `(SkillId, Guild)` registrations replace the existing entry in place without creating duplicates; and validates `GuildName` string normalization across `"Mages Guild"`, `"The Mages Guild"`, `"MagesGuild"`, and `"The Fighters Guild"`, as well as `AvailableForTraining = false` vs. `CountsForRank = false` filtering.
* **Global Config Clamping & 4-Tier Training Cap Precedence:** Confirms `SetTrainingConfig` rejects `null` payloads and safely clamps negative or inverted values (`TrainingHours`, `BaseGoldCostPerLevel`, `MinTallyAmount`, `MaxTallyAmount`, `GlobalPriceMultiplier`, and non-positive `GlobalTrainingMax`), and verifies `GetEffectiveMaxTrainingSkill` resolves caps in strict precedence order: `TrainingMaxOverride > GlobalTrainingMax > RoleplayRealism Cap (when active) > MaxTrainingSkill`.
* **Vanilla-Parity Training Execution, Cooldowns, Caps & Hidden Skill Blocking:** Exercises `ExecuteCustomSkillTraining` across the `720`-minute (`12`-hour) training cooldown, insufficient gold rejection, vanilla `Guild.GetTrainingPrice() * GlobalPriceMultiplier` cost calculation, exact cap parity (`Level == MaxTrainingSkill` succeeds while `Level > MaxTrainingSkill` rejects), per-binding `TrainingPriceOverride`, `HoursPassedOverride`, and `FatigueCostOverride`, and locked hidden skills with `ShowInGuildTrainingWhileHidden = true` (appearing in the picker while blocking execution on click without deducting gold or advancing time).
* **Multi-Slot Rank Progression & Temporary Override Restoration:** Binds multiple custom rank skills (`CountsForRank = true`) alongside a stronger non-rank skill (`CountsForRank = false`) and a stronger vanilla guild skill, verifies `ApplyCustomGuildSkillOverrides` elevates only the lowest vanilla guild skill slots in descending order without lowering stronger vanilla skills, confirms `Guild.IsEligibleToJoin` succeeds, and verifies `RestoreTemporarySkillOverrides` cleanly restores all elevated vanilla skills.

### How a Player Can Test Each Part In-Game
1. **Alphabetized Guild Trainer List:**
   * Run `csf_test_guild Foraging "Mages Guild"` and `csf_test_guild_promo 50 "Mages Guild"`.
   * Speak to a Mages Guild NPC, join (if not already a member), click **Train**, and verify **Foraging** appears alphabetically alongside vanilla Mages Guild skills.
2. **Training Session Execution & Cap Enforcement:**
   * Train **Foraging** and confirm vanilla guild training gold is deducted, 3 hours pass, and `Foraging` gains `10–20` uses.
   * Set `Foraging` to `51%` (`csf_set_skill Foraging 51`) and try training again—confirm the `"too skilled to train"` message appears (while `50%` can still train once at the default `50` cap).
3. **Guild Admission & 28-Day Rank Promotion:**
   * Set `Foraging` to `60%` (`csf_set_skill Foraging 60`), run `csf_test_guild_promo 60 "Mages Guild"`, speak to a Mages Guild NPC, and confirm admission/promotion succeeds even if your vanilla Mages Guild skills are still at starting values.

## Suite 7: Enchantments, Equip Sync, Loot & Skill Books (`enchant`)

### Technical Implementation
* **API Validation, Multi-Skill Enchantments & Save Persistence:** Verifies `EnchantItem` and `GetItemEnchantments` safely reject `null` payloads, `Amount = 0`, unregistered `SkillId`s, and invalid query types (logging warnings); confirms multiple custom skills (`+25` fortify and `-8` drain) stack on a single item and update in place when re-enchanted; and validates `ExportAll` / `ImportAll` round-trip persistence.
* **Equipped Modifier Sync, Condition Suspension & Item Maker Integration:** Equips sidecar-enchanted items alongside `DaggerfallItemMakerWindow` items (`customMagic` with `CustomParam = "CustomSkill:<SkillId>"`), verifying `ForceSyncEquippedModifiers` applies and stacks both modifiers (`+25` + `+15`) onto `GetLiveSkillLevel`, suspends the buff when `currentCondition == 0` (broken item), and immediately removes the modifier upon `RemoveItemEnchantments` or unequipping.
* **Vanilla-Parity Magic Loot Conversion & Artifact/UID Protection:** Exercises `ComputeVanillaParityConversionProbability`, `CreateCustomSkillMagicItem` (`Dictionary` explicit `SkillId`/`Amount`, `string` `SkillId` with default fortify amount, `null` random eligible selection, and unknown `SkillId` rejection), and `RollCustomSkillLoot` across `ConversionChance = 0.0f` and `1.0f`, confirming pool filtering (`AllowLootEnchantments = false` excluded, `AllowLootWhileHidden = true` included), protection of non-magic items, genuine artifacts (`IsArtifact == true`), and pre-enchanted items, plus `processedItemUids` deduplication across repeated rolls.
* **Skill Book Registration, Tier Caps & Reading Lifecycle:** Validates `RegisterSkillBook`, `GetBookTitle` (custom vs. default titles), `GetSkillCapForTier` across all 4 tiers (`Primary = 70`, `Major = 60`, `Minor = 50`, `Miscellaneous = 40`), case-insensitive `ComputeDeterministicSkillHash` / `ResolveSkillFromBook` lookup, `CreateCustomSkillBook` optionality when **Skill Books** is active vs. inactive, and `ReadCustomSkillBook` state transitions across both `CustomBasicSkillBook` and `CustomAdvancedSkillBook` (rejecting under-leveled readers without time/condition loss, advancing 1 hour + draining magicka + tallying uses when eligible, and wearing condition `1 -> 0` to shatter without awarding uses when over-leveled).

### How a Player Can Test Each Part In-Game
1. **Item Enchanting, Equip Sync & Tooltip Display:**
   * Run `csf_enchant Foraging 15` while holding or equipping a piece of jewelry or armor, open your inventory (**I**), and hover/inspect the item to verify `"Enhances skill Foraging"` appears under **Item powers**.
   * Equip the item and verify `Foraging` shows `+15` (`Live` vs `Base`) in `csf_status` and on the **F5** Character Sheet; unequip or break the item (`currentCondition = 0`) and confirm the bonus disappears.
2. **Item Maker Integration:**
   * Visit a Mages Guild Item Maker, select **Enhances Skill**, confirm your unlocked custom skills appear alphabetically in the picker, enchant an item, equip it, and verify `+15` applies automatically.
3. **Random Loot & Skill Books:**
   * Run `csf_loot_magic Foraging 15` to spawn a custom-enchanted magic item directly, or spawn dungeon/enemy loot to see vanilla-parity conversion into `"<Item> of <Skill>"`.
   * If the **Skill Books** mod is enabled, run `csf_spawn_book Foraging` (and `csf_spawn_book Foraging adv`), read the book in your inventory, and verify time advances 1 hour, uses are tallied within your tier cap, and condition wears down.

## Suite 8: DFU & Third-Party Reflection Bindings Health (`reflection`)

### Technical Implementation
* **DFU Core, UI, Combat & World Reflection Audit:** Verifies every private/non-public field, property, and method CSF reflects across Daggerfall Unity (`PlayerEntity` level-up sums and `skills` array; `CreateCharSummary`, `CreateCharAddBonusSkills`, and `SkillsRollout` primary/major/minor arrays and labels; `CreateCharCustomClass` buttons, labels, `skillsDict`, `skillsList`, `lastSkillButtonId`, `skillPicker`, and `exitButton`; `DaggerfallGuildServicePopupWindow.guild`, `DaggerfallGuildServiceTraining.Guild`, and `Guild.lastRankChange`; `DaggerfallItemMakerWindow` lists, pickers, `AddEnchantmentSettings`, and `Refresh`; `DaggerfallMessageBox.label` and `nextMessageBox`; `ListBox.OnUseSelectedItem`; `BaseScreenComponent.OnMouseClick`; `PlayerGPS.discoveredLocations`; and `DaggerfallMissile.impactDetected` / `impactAssigned`).
* **Conditional Optional Mod Reflection Verification:** Dynamically inspects enabled optional integrations (**Roleplay Realism** cap resolution via exact mod title lookup, **Viewable Skill Progress** `ViewableSkillProgressMain` static settings properties, and **Training Service Overhaul** `TrainingServiceOverhaulWindow` / `TrainingServiceOverhaulMain` properties and calculation methods) without failing when optional mods are absent.
* **Compiled Type Resolution & `.dfmod.json` Manifest Parity:** Confirms core CSF subsystem types resolve cleanly in both source mode (`ModCompatHelper.FindLoadedType`) and standalone `.dfmod` mode (`ModInstance.GetCompiledType`), and verifies two-way parity between `CustomSkillFramework.dfmod.json` and `.cs` source files on disk.

### How a Player Can Test Each Part In-Game
1. **Run Suite 08 via Console:**
   * Open the console (`~`) and run `csf_run_all_tests 8` to verify **197/197 checks pass** in `~10ms` with zero missing DFU or optional mod reflection bindings.
2. **Verify Manifest & Load Order Health:**
   * If you add or rename any `.cs` file in `CustomSkillFramework`, run `csf_run_all_tests 8` to confirm `CustomSkillFramework.dfmod.json` is completely in sync with disk.

## Suite 9: Third-Party Mod Compatibilities (`compat`)

### Technical Implementation
* **Unconditional `ModCompatHelper` Lookups & Safe Guards:** Tests `FindEnabledMod` across missing/null GUIDs and titles (`null`), exact title matches, and substring matches; verifies `TryGetSettings`, `TryGetBool`, `TryGetInt`, and `TryGetFloat` safely return `false` on `null` settings; and confirms `FindLoadedType` cleanly handles valid, `null`, whitespace, and non-existent type names regardless of active mods.
* **The Penwick Papers Governing Attribute Advancement Math:** Validates `ResetCache` / `DetectPenwickPapers` and clean `false` fallback when inactive; when active, tests `TryCalculateTalliesNeeded` across minimum boundaries (`Level = 1`, `Stat = 100` -> `>= 1`), mid-range governing stat scaling (`Stat = 100 < Stat = 50 < Stat = 10` at `Level = 30`), the `2.0x` exceeding-governing-attribute penalty boundary (`Level = 49` vs. `Level = 50` at `Stat = 50`), maximum boundaries (`Level = 100`, `Stat = 10`), and `DFCareer.Stats.None`.
* **Roleplay Realism, Viewable Skill Progress & Training Service Overhaul:** Verifies `CustomGuildRrCompat.TryGetRoleplayRealismCap` returns `false` (`cap = 50`) when base Roleplay Realism is inactive and enforces `intCap <= baseCap` when active; exercises `CustomCharacterSheetVspCompat.TickCustomSkillReadyNotifications` across inactive early-exit, ready skills, and locked hidden skills; and validates `CustomGuildTsoCompat.IsTrainingServiceOverhaulWindow(null)` (`false`) alongside `TrainingServiceOverhaulWindow` / `TrainingServiceOverhaulMain` resolution when TSO is enabled.
* **Skill Books FNV-1a Hashing, Vanilla Magic Book Snapshots & Proportional Loot Swap:** Unconditionally verifies `ComputeDeterministicSkillHash` determinism, case/whitespace normalization, distinct-skill separation, and `null` (`0`) handling; exercises `CustomSkillBookLootHook` vanilla magic book (`553`/`554`) snapshot and condition-drop study detection; and, when **Skill Books** is enabled, tests `CreateCustomSkillBook`, `ResolveSkillFromBook`, and `ReplaceProportionalSkillBooksInCollection`.
* **UsefulConsoleCommands (`UCCShopWindow` / `openshop`) Compatibility:** Exercises `CustomMaterialUccShopCompat.PopulateUccShopShelf` across targeted custom material queries (`"armor <DisplayName>"`, `"weapons <DisplayName>"`, and shorthand `"<DisplayName>"`) and single-template catalog mode, confirming `AllowShops = true` materials populate cleanly while `AllowShops = false` materials are excluded.

### How a Player Can Test Each Part In-Game
1. **Run Suite 09 via Console:**
   * Open the console (`~`) and run `csf_run_all_tests 9` to verify all unconditional compatibility guards and active third-party mod integrations pass.
2. **In-Game Optional Mod Verification:**
   * **Viewable Skill Progress:** Open **F5** Character Sheet -> click Primary/Major/Minor/Miscellaneous skills to confirm custom skills render with VSP progress bars and `READY` / `MASTERED` labels.
   * **Training Service Overhaul / Roleplay Realism:** Open a guild trainer with TSO or Roleplay Realism active and verify custom skills respect hall quality / stat caps and TSO pricing.
   * **Skill Books:** Visit a Bookseller or spawn books via `csf_test_book` and confirm custom skill books spawn and study cleanly.


## Suite 10: End-to-End UI Feature Suite (`ui`)

### Technical Implementation
* **10A — Character Sheet & All 4 Skill Tier Popups + Hidden Visibility:** Opens `CustomCharacterSheetWindow`, clicks all four skill tier buttons (**Primary**, **Major**, **Minor**, and 2-column **Miscellaneous** with active `+10` Fortify modifier), inspects rendered `MultiFormatTextLabel.TextLabels` to verify each tier displays its custom skills while excluding locked `StartHidden = true` skills, and confirms unlocking a hidden skill immediately makes it appear in its tier popup.
* **10B — Guild Training Picker Ordering, Hidden Filtering & Rejection Gates:** Opens the Mages Guild training picker (`DaggerfallListPickerWindow`), verifies alphabetical insertion (`AaaSelfTestUiSkill` before vanilla skills), confirms `ShowInGuildTrainingWhileHidden = false` skills are omitted while `ShowInGuildTrainingWhileHidden = true` skills appear and display `LockedGuildTrainingMessage` on click without charging gold or awarding uses, validates `0` gold rejection, verifies valid training awards `10–20` uses (or advances skill level), and confirms over-cap (`> MaxTrainingSkill`) clicks are rejected.
* **10C — Item Maker Picker Injection, Selection & Duplicate Prevention:** Opens `DaggerfallItemMakerWindow` and pushes `enchantmentSecondaryPicker` for **Enhance Skill**, verifies unlocked custom skills are injected alphabetically while locked hidden skills are excluded, selects the custom skill (`UseSelectedItem`) to confirm `"Enhance Skill - <DisplayName>"` (`CustomSkill:<SkillId>`) is added to `powersList`, and re-opens the picker to verify already-added custom skills are excluded from duplicate selection.
* **10D & 10G — Inventory Item Info Tooltip Ordering & Live PaperDoll / Info Panel Updates:** Triggers `DaggerfallInventoryWindow` hover and `ShowInfoPopup` on an item carrying both `+15` (`Enhances skill`) and `-5` (`Drains skill`) custom enchantments (confirming `powersBox` renders `"Enhances skill"` before `"Drains skill"` while unenchanted items attach no custom powers popup), and equips/unequips custom-material armor and hovers custom-material weapons to verify live `PaperDoll` AC labels and `itemInfoPanelLabel` updates.
* **10E & 10F — Custom Class Creation Stress Matrix, Bonus Rollout & `OnStartGame` Career Finalization:** Drives `CreateCharCustomClass`, `CreateCharSummary`, and `CreateCharAddBonusSkills` across **5 full layout permutations** (**All 12 Slots Custom**, **Primary-Only Custom**, **Major-Only Custom**, **Minor-Only Custom**, and **Interspersed Custom & Vanilla Across All Categories**), verifies locked hidden skill exclusion from the class picker, tests swapping a custom slot back to a vanilla skill, verifies all 12 `SkillsRollout` primary/major/minor labels match across both summary and bonus screens, and executes `FinalizeCustomSkillsOnCreatedCharacter` + idempotent `NeutralizeAndRestorePlaceholderSkills` on an isolated `PlayerEntity` (verifying `<= 0` summary values clamp to `1`, `ApplyCreationSkillBonus` deltas stack cleanly on top of summary levels, placeholder vanilla career slots are cleared to `DFCareer.Skills.None` and zeroed on `player.Skills`, and `ComputeCombinedLevelUpSkillSum` includes the finalized custom career skills before popping all UI windows cleanly back to HUD).

### How a Player Can Test Each Part In-Game
1. **Run Suite 10 via Console:**
   * Open the console (`~`) and run `csf_run_all_tests ui` (or `csf_run_all_tests 10`) to execute all **41 end-to-end UI coroutine checks** (Character Sheet popups, Guild Training picker & execution, Item Maker picker, Inventory tooltips, live PaperDoll custom armor updates, and the 12-slot Custom Class Creation stress matrix).
2. **In-Game UI Spot Checks:**
   * **Character Sheet (`F5`):** Click **Primary**, **Major**, **Minor**, and **Miscellaneous** skills to verify custom skills render alphabetically with live fortified/drained colors.
   * **Guild Trainer & Item Maker:** Visit a Mages Guild trainer and Item Maker to verify custom skills appear alphabetically, respect caps/gold/hidden rules, and apply `"Enhances skill <Name>"` tooltips in inventory (`I`).
   * **New Game -> Custom Class:** Assign custom skills across Primary, Major, and Minor slots, verify they carry through Bonus Skills and Summary screens, and confirm starting the game assigns their exact tiers and starting values while zeroing placeholder vanilla skills.

## Suite 11: Custom Material API, Combat Formulas & Equipment Lifecycle (`material`)

### Technical Implementation
* **Registration Validation, Deterministic Hashing & Default Derivation:** Verifies `RegisterMaterial` rejects `null` payloads, missing/whitespace `MaterialId`s, and explicit `MaterialValue < 10` (preserving vanilla `0..9` tiers); confirms omitted `MaterialValue`s generate deterministic FNV-1a hashes `>= 1000`; and validates default derivation (`ToHitModifier = DamageModifier * 10` and `ArmorEnchantmentMultiplier = WeaponEnchantmentMultiplier`).
* **In-Place Updates, Serialization Queries & Unregistration:** Exercises `UpdateMaterial` partial field patching, `GetMaterial` and `GetRegisteredMaterials` dictionary serialization, and `UnregisterMaterial` cleanup.
* **Idempotent `ApplyMaterial` & Baseline Stat Scaling:** Applies custom materials to `DaggerfallUnityItem` instances twice in succession to verify `shortName` prefixing (`"<DisplayName> <BaseItemName>"`), `ValueMultiplier`, `WeightMultiplier`, `ConditionMultiplier`, `DyeColor`, and `AllowPoison = false` poison stripping apply cleanly without double-prefixing names or compounding multipliers.
* **Material Tier Penetration & Target Immunity Gates:** Tests `EquivalentTier` blocking against high-tier enemies (`Daedroth` requiring `WeaponMaterialTypes.Daedric`) and confirms `CanHitTargets` (`"Daedra"`), `CanHitTiers` (`WeaponMaterialTypes.Daedric`), and `IgnoreMaterialCheck = true` each unlock damage penetration without allowing unrelated custom materials `>= 10` to bypass vanilla immunity checks.
* **Offensive Weapon Modifiers & Target-Specific Bonuses:** Validates `DamageModifier`, `ToHitModifier`, `DamageVsTarget`, and `ToHitVsTarget` resolution across enemy groups and specific creature names (`"Daedra"` + `"Daedroth"`).
* **Armor Rating Sync, Equipped Queries & Equip/Unequip Callbacks:** Equips and unequips custom-material armor on `PlayerEntity`, verifying `ArmorValues` adjusts accurately per body part (lower values = better AC in DFU, restored cleanly on unequip), `GetEquippedCustomMaterials` reports active piece counts, and `OnEquipCallback` / `OnUnequipCallback` fire on state transitions.
* **Multi-Piece Defensive Stacking & Damage Reduction:** Tests `FlatDamageReduction`, `DamageReductionVsTarget`, and `DefenseToHitVsTarget` across multiple equipped custom-material armor pieces under `"PerPiece"`, `"HighestOnly"`, and `MaxStackBonus` capping.
* **Enchantment Power Scaling & Enchantability Gates:** Verifies `FormulaHelper.GetItemEnchantmentPower` scales base `enchantmentPoints` via `WeaponEnchantmentMultiplier` and `ArmorEnchantmentMultiplier` when `CanBeEnchanted = true`, and returns `0` when `CanBeEnchanted = false`.
* **Condition Wear & Repair Cost Multipliers:** Verifies `FormulaHelper.ApplyConditionDamageThroughPhysicalHit` scales durability loss via `ConditionLossMultiplier` (including `0.0f` for indestructible gear) and validates `RepairCostMultiplier` scaling against base repair quotes.
* **Saving Throws, Elemental Damage Reduction & Poison Duration:** Verifies `SavingThrowModifiers`, `ElementalDamageReduction`, and `PoisonDurationMultiplier` aggregate across equipped defensive pieces and apply cleanly during spell and poison resolution.
* **Weapon Defensive Isolation & Formula Override Re-Verification:** Equips a hybrid material weapon (`ArmorRating`, `FlatDamageReduction`, `SavingThrowModifiers`, `ElementalDamageReduction`, and `PoisonDurationMultiplier` defined) in `RightHand` and verifies weapons never leak defensive armor/save/poison bonuses onto the player, while confirming `CustomMaterialFormulaHooks.ReverifyOverrides()` preserves all registered `FormulaHelper` overrides.
* **Re-Entrant Formula Non-Recursion & Reusable Buffer Isolation:** Enables `ComfbatToHitHudOverlay`, cycles `CustomMaterialFormulaHooks.ReverifyOverrides()`, invokes both enemy-vs-player and player-vs-enemy `FormulaHelper.CalculateSuccessfulHit` and `FormulaHelper.CalculateAttackDamage` calls to guarantee zero re-entrant recursion, and verifies reusable combat defense accumulators reset cleanly between consecutive calls.
* **Weapon-Type & Weapon-Material Defense Modifiers (`11U`):** Verifies `DamageReductionVsWeaponType`, `DefenseToHitVsWeaponType`, `DamageReductionVsMaterial`, and `DefenseToHitVsMaterial` across Tier 1 -> Tier 2 -> Tier 3 First-Match-Wins overrides (`Warhammer` overriding `Blunt`), custom `DamageTags` (`"Polearm"`), `Piercing`/`Slashing`/`Edged`/`Ranged`, `Unarmed` isolation from `Blunt`, exact `VsMaterial` matching without `EquivalentTier` leakage, and zero-delta safety on unarmored/vanilla slots.
* **Armor Visual Silhouettes, Blade-Only First-Person Tinting, Metal-Only Item Icons & UCC Shop Compat (`11V`):** Verifies `VisualArmorTypes` multi-value parsing (`"Scale, Plate"` ignoring unknown `"Scale"` without falling back to Leather), vanilla-parity `ArmorRating` auto-defaults (`>= 7` Plate, `4..6` Chain, `< 4` Leather), `ArmorVariant` pinning and `ArmorVariants` list selection/clamping, blade-only (`0x70..0x7F`) `FPSWeapon` atlas tinting (keeping hands/hilts untinted and restoring `Color.white` on unequip), metal-only (`0x70..0x7F`) cached `ItemTintColor` inventory/paperdoll sprites (preserving wooden shield faces and leather straps with zero collision against all 12 vanilla armor materials and all 10 vanilla weapon materials), and `CustomMaterialUccShopCompat` (`openshop armor` / `openshop weapons` full catalogs, single-slot catalogs, and targeted `openshop armor <mat>` / `openshop weapons <mat>` / `openshop <mat>` queries).
* **Exhaustive Gender × Race × Armor Slot × Variant & Weapon Matrix (`11W`):** Iterates over all **2 `Genders` (`Male`, `Female`) × all 8 `Races` (`Breton`..`Argonian`) × all 11 `Armor` slots × every silhouette variant (`0..variants-1`) × all 12 vanilla `ArmorMaterialTypes` + custom tinted materials** (plus all **18 non-arrow `Weapons` × all 10 vanilla `WeaponMaterialTypes` + custom tinted weapons**), confirming `PlayerTextureArchive` (`245..252`) preservation, exact `CurrentVariant` assignment, readable `GetInventoryImage` and `GetItemImage(..., forPaperDoll: true)` textures, and zero vanilla dye-slot collision.
* **On-Hit Poison, On-Hit Spell Effects, Emitted Combat Events & Physical Combat Hook (`11X`):** Verifies damaging custom-weapon hits apply `ApplyPoisonOnHit` (`BypassPoisonResistance = true` infecting `fxEffectMgr.PoisonCount`) and `ApplyEffectOnHit` (`"ContinuousDamage-Health"` attaching active `EffectBundles`), confirms `0%` chance suppresses both effects, and verifies `OnMaterialHit`, `OnMaterialHit:<MaterialId>`, `OnMaterialKill`, and `OnMaterialKill:<MaterialId>` fire and award uses to subscribed skills.
* **Armor Enchantment Scaling, Artifact AC Halving, Live `SavingThrow` Hook, Non-Compounding Re-Apply, Stackable Creation & Schema Aliases (`11Y`):** Verifies `ArmorEnchantmentMultiplier` scaling via `FormulaHelper.GetItemEnchantmentPower`, confirms `ArmorRating` halves on `IsArtifact == true` armor (`flags |= 0x800`), invokes `FormulaHelper.SavingThrow` directly to verify `SavingThrowModifiers` (`+100` Fire -> `0%` damage) and `PoisonDurationMultiplier` (`0.5x`), confirms replacing Material A with Material B strips the previous prefix and scales multipliers cleanly from template base stats without compounding, verifies stackable `CreateCustomMaterialItem` (`Count = 25` on arrows vs. clamped `1` on longswords), and tests all remaining schema `AliasKeys` (`ArmorTintColor`, `ArmorMaterialTypes`, `ArmorVariantList`, `ToHitVsGroup`, `DefenseToHitVsGroup`, `DamageReductionVsGroup`, `DefenseToHitVsDamageType`, `DamageReductionVsDamageType`) plus comma-separated `ArmorVariants` strings.
* **Shared `MaterialModifierFormatter` & Inspector Detail Formatting (`11AF`):** Verifies `MaterialModifierFormatter` and `CustomMaterialDetailDrawer.BuildEffectsColumnText` across `null` and default-empty material edge cases (`"None"`), compact table column summaries (`Hits(...)`, `DmgVs(...)`, `HitVs(...)`, `DRVs(...)`, `EvadeVs(...)`, `DRVsType(...)`, `EvadeVsType(...)`, `DRVsMat(...)`, `EvadeVsMat(...)`, `Saves(...)`, `ElemDR(...)`, on-hit poison/spell triggers, and armor condition/wear multipliers), and expanded detail drawer formatting (`DmgVs: ...`, `OnHit Poison: ...`, `OnHit Effect: ...`).

### How a Player Can Test Each Part In-Game
1. **Run Suite 11 via Console:**
   * Open the console (`~`) and run `csf_run_all_tests 11` (or `csf_run_all_tests material`) to execute all **34 automated checks** (covering registration, schema round-trip mapping, schema aliases, fallbacks, loot/shop generation, UCC shop compatibility, enemy armor sync, unrepairable items, cross-mod ModMessages, weapon-type/material defense modifiers, blade-only first-person weapon tinting, metal-only inventory/paperdoll sprites across every gender/race/variant, on-hit poison/spell effects, emitted material combat events, artifact AC halving, tooltips, shared inspector modifier formatting, and combat formulas) with automatic material and equipment cleanup.
2. **In-Game Weapon & Armor Verification:**
   * Run `csf_test_material` (or `weapon` / `armor` / `poison`) and `csf_apply_material`, inspect the item in your inventory (**I**) to verify its prefixed name, scaled weight/gold value, metal-only tinting, and material tooltip summary, equip it to confirm blade-only first-person weapon tinting (`WeaponTintColor` / `VisualMetalType`) and armor class updates on the **F5** Character Sheet, and open `csf_material_ui`, `csf_equipped_ui`, or `csf_hit_hud` to inspect live combat stats.

## Suite 12: Live Combat, Magic, Physics & Isolation Verification (`live`)

Suite 12 executes **36 synchronous checks** (`12A`–`12H`, `12J`–`12M`, plus the dynamic third-party material probe) followed by a **5-check multi-frame 3D physics coroutine** (`12I`). Each sub-section explicitly separates **Tier A (100% Live End-to-End Gameplay Execution)**—which spawns genuine DFU enemy prefabs (`GameObjectHelper.CreateEnemy`), routes attacks through `WeaponManager.WeaponDamage`, flies 3D `DaggerfallMissile` projectiles, and assigns real `EntityEffectBundle` instances onto `EntityEffectManager`—from **Tier B (Direct Resolver, Formula & Persistence Probes)**.

### 12A: Player vs. Enemy Live Combat & Trigger Attribution (`Suite12_PlayerVsEnemyLiveTests.cs`)

#### Technical Implementation (Tier A — 100% Live E2E)
* **Tier Penetration Gates (`12A.1`):** Spawns a live `Daedroth` (`MinMetalToHit = WeaponMaterialTypes.Daedric`) and executes live `WeaponManager.WeaponDamage` swings proving a vanilla `Iron Longsword` deals `0` damage while an `Iron`-tier custom weapon (`CanHitTargets = ["Daedra"]`) penetrates and reduces `CurrentHealth`.
* **Full Combat Matrix (`12A.2`):** Spawns a live `Knight` wearing `Prismplate` (`Flat 3`, `Humanoid +4`, `Slashing +6`, `Piercing +4`, `Unarmed +5`, `Warhammer -12`, `Blunt -6`, `Silver -5`, `Daedric +30`) and executes live `WeaponManager.WeaponDamage` swings across custom melee (`Longsword`), custom ranged (`Long_Bow`), vanilla `Silver Warhammer` (vulnerabilities), `Daedric Dagger` (resistances), unarmed `HandToHand`, `3x` backstab (verifying `CombatToHitHudOverlay` `BackstabTriggered` snapshot), mid-fight broken armor DR suspension (`currentCondition = 0`), and pure vanilla baselines.
* **Condition Wear & XP Triggers (`12A.3`):** Verifies `ConditionLossMultiplier` (`3.0x` brittle vs `0.0x` eternal) via `FormulaHelper.ApplyConditionDamageThroughPhysicalHit`, then executes a lethal live swing on a `Rat` (`1 HP`) verifying `OnMaterialHit` (`+2`) and `OnMaterialKill` (`+5`) sum to `7` skill uses.

#### How a Player Can Test Each Part In-Game
1. **Material Tier Bypass & Damage Modifiers:**
   * Register/apply a custom `Iron`-tier weapon with `CanHitTargets = ["Daedra"]` and `DamageVsTarget = { "Daedra": 8 }`, find a **Daedroth** or **Frost Daedra**, and strike it—confirm your custom weapon damages it normally while a vanilla `Iron` sword shows `"The material of your weapon cannot harm this creature."`
2. **Backstab & HUD Inspection:**
   * Enable `csf_hit_hud`, sneak behind an enemy, land a backstab with a custom-material weapon, and verify the outgoing combat HUD panel shows the `3x` backstab multiplier alongside your material's `DamageModifier` and `DamageVsTarget` breakdown.
3. **Mid-Fight Armor Breakage & Kill XP:**
   * Subscribe a skill to `OnMaterialHit` and `OnMaterialKill`, defeat an enemy with a custom weapon, and verify `csf_status` increments `Uses` on both the hit and the killing blow.

---

### 12B: Enemy vs. Player Live Combat, Stacking & Durability (`Suite12_EnemyVsPlayerLiveTests.cs`)

#### Technical Implementation (Tier A Live E2E + Tier B Defense Stack Probe)
* **Defense Stack Modes (`12B.1` — Tier B):** Equips mixed custom armor (`Aegisplate` Cuirass + Greaves, `Bulwarkite` `Tower_Shield`, and vanilla `Steel Helm`) on `PlayerEntity` and verifies `CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction` across `PerPiece` (`24` DR), `HighestOnly` (`16` DR), and `VanillaParity` (`16` on `Chest`, `4` on `Head` and `Hands` via DFU's 7-part `Tower_Shield` coverage).
* **Live Enemy Attacks (`12B.2` — Tier A):** Executes live swings from a `Knight` (`LongBlade`, `BluntWeapon` `Warhammer` vulnerability, and `Long_Bow` at `weaponAnimTime = 1000ms` full draw for Roleplay & Realism compatibility) and a 3-slot natural multi-attack `SkeletalWarrior` against the custom-armored player.
* **Broken Armor & Pure Vanilla Baseline (`12B.3` — Tier A + Tier B):** Breaks all player custom armor/shield (`currentCondition = 0`) mid-fight to verify `0` custom DR, then unequips custom gear and verifies pure vanilla player HP loss.

#### How a Player Can Test Each Part In-Game
1. **Stacking Modes & Incoming HUD Breakdown:**
   * Enable `csf_hit_hud` (Incoming panel), equip multiple custom armor pieces plus a custom shield, and let a bandit or knight hit you—confirm the incoming combat HUD lists each piece's DR contribution (`PerPiece` vs `HighestOnly` vs `VanillaParity`).
2. **Weapon-Type Vulnerabilities & Broken Gear:**
   * Equip armor with a `Blunt` vulnerability (negative DR), take a hit from an enemy wielding a **Warhammer** or **Mace**, and verify higher incoming damage; once an armor piece reaches `0` condition, verify its custom DR drops to `0` until repaired.

---

### 12C: Enemy vs. Enemy Combat & Natural DFU Spawn Loot (`Suite12_EnemyVsEnemyAndSpawnLiveTests.cs`)

#### Technical Implementation (Tier A — 100% Live E2E)
* **Enemy vs. Enemy Matrix & Player Leak Guard (`12C.1`):** Spawns two `Knight` entities and a `SkeletalWarrior`, tests All-Custom, Mixed (custom + vanilla), and All-Vanilla enemy armor loadouts (`CustomMaterialEntityArmorSync`) across live melee, bow, and monster attacks, and asserts `CombatAttributionTracker` leaks zero HUD snapshots or `OnMaterialHit` XP onto the player.
* **Natural DFU Spawn Conversion (`12C.2`):** Spawns a live `Knight` via `GameObjectHelper.CreateEnemy` -> `SetEnemyEquipment` -> `LootTables` -> `OnLootSpawned` and verifies `CustomMaterialLootHook` converts spawned enemy equipment in-place.

#### How a Player Can Test Each Part In-Game
1. **Enemy Spawn Equipment & Loot:**
   * Enter a dungeon or tavern/castle encounter at or above a custom material's `MinPlayerLevel` with `AllowLoot = true`—inspect defeated enemies' corpses to confirm spawned weapons and armor appear with custom material prefixes, tinting, and stats.
2. **No Player XP/HUD Bleed from NPC Infighting:**
   * Trigger infighting between two enemies (e.g., via frenzy/pacify or hostile factions) while `csf_hit_hud` is visible and verify NPC-on-NPC hits neither overwrite your HUD panels nor award `OnMaterialHit` XP.

---

### 12D: Live Poisons, Duration Multipliers & Cross-School On-Hit Effects (`Suite12_PoisonAndEffectLiveTests.cs`)

#### Technical Implementation (Tier A — 100% Live E2E)
* **All 12 Classic Poisons (`12D.1`):** Strikes live `OrcWarlord` targets with `Viperfang` (`BypassPoisonResistance = true`) across all 12 vanilla `Poisons` (`Nux_Vomica` through `Aegrotat`), advances `WorldTime` by `15` game minutes (`RaiseTime(15 * 60)`), triggers `EntityEffectBroker_OnNewMagicRound` and `UpdateEntityMods`, and verifies both `PoisonCount == 1` and each poison's exact physiological effect.
* **`AllowPoison = false` Enforcement (`12D.2`):** Verifies `CustomMaterialRegistry.ApplyMaterial` strips pre-coated `Poisons.Nux_Vomica` (`poisonType == Poisons.None`).
* **On-Hit DoT Tick & `PoisonDurationMultiplier` (`12D.3`):** Verifies `ApplyEffectOnHit = "ContinuousDamage-Health"` ticks target HP across magic rounds and `PoisonDurationMultiplier = 0.5f` halves saving-throw poison duration percentage (`50%`).
* **Cross-School On-Hit Matrix (`12D.4`):** Executes live weapon hits applying `Paralyze`, `Silence`, `Drain-Strength`, `Damage-Fatigue`, `Damage-SpellPoints`, `Chameleon-True`, and `Shield` across all 3 combatant directions (`Player -> Enemy`, `Enemy -> Enemy`, and `Enemy -> Player`).

#### How a Player Can Test Each Part In-Game
1. **On-Hit Poison & Spell Effects:**
   * Equip a weapon defined with `ApplyPoisonOnHit` or `ApplyEffectOnHit` (e.g., `Paralyze` or `ContinuousDamage-Health`), strike an enemy, and observe the enemy freeze in place (`Paralyze`) or lose health over subsequent magic rounds (`ContinuousDamage-Health`).
2. **Anti-Poison Enforcement & Poison Duration Armor:**
   * Try applying a poison potion to a weapon with `AllowPoison = false` (confirm it cannot hold poison), and equip armor with `PoisonDurationMultiplier = 0.5f` when poisoned by a spider or scorpion to verify the poison wears off in half the normal time.

### 12E: Destruction Magic, Targeting Modes, Drains & Transfers (`Suite12_MagicDestructionTests.cs`)

#### Technical Implementation (Tier A — 100% Live E2E)
* **All 4 Targeting Types & Elemental Mitigation (`12E.1`):** Casts live `ByTouch` (`Fire`), `SingleTargetAtRange` (`Shock`), `AreaAtRange` (`ContinuousDamage-Health`), and `AreaAroundCaster` (`Damage-Health`) bundles onto custom-warded (`Aetherward`) and custom-vulnerable (`Hexglass`) enemies plus a distant `Rat` (`25m` away), verifying `SavingThrowModifiers`, `ElementalDamageReduction` (chained with Language Skills Overhaul), and AoE radius isolation.
* **Fatigue & SpellPoint Destruction (`12E.2`):** Casts live `Damage-Fatigue`, `ContinuousDamage-Fatigue`, `Damage-SpellPoints`, and `ContinuousDamage-SpellPoints` onto the player and verifies pool depletion.
* **All 8 `Drain-*` & All 11 `Transfer-*` Effects (`12E.3`):** Verifies all 8 attribute drains (`Drain-Strength`..`Drain-Luck`) and all 11 transfer effects (`Transfer-Strength`..`Transfer-Luck`, `Transfer-Health`, `Transfer-Fatigue`, `Transfer-SpellPoints`) modify live player attributes and vitals.
* **`Disintegrate` (`12E.4`):** Casts `Disintegrate` on a live `Rat` and verifies `CurrentHealth` drops immediately to `0`.

#### How a Player Can Test Each Part In-Game
1. **Elemental Wards & Vulnerabilities Against Enemy Casters:**
   * Equip custom armor with `SavingThrowModifiers = { "Fire": 100 }` and `ElementalDamageReduction = { "Shock": 15 }` (or negative values for vulnerabilities), engage an enemy mage or imp/atronach, and confirm `Fire` spells are completely resisted while `Shock` damage is reduced by `15` per hit.
2. **Area-of-Effect & Drain/Transfer Spells:**
   * Cast `AreaAtRange` or `AreaAroundCaster` spells into a group of enemies wearing custom elemental armor—confirm nearby targets take elementally mitigated damage while out-of-range targets remain unharmed, and confirm `Drain`/`Transfer` spells modify attributes and vitals cleanly.

---

### 12F: Restoration Magic, Attribute Healing & Defensive Buffs (`Suite12_MagicRestorationTests.cs`)

#### Technical Implementation (Tier A — 100% Live E2E)
* **All 8 `Fortify-*` Effects (`12F.1`):** Casts self-targeted (`TargetTypes.CasterOnly`) `Fortify-Strength` through `Fortify-Luck` and verifies each raises the player's live stat (`50 -> 65`).
* **All 8 `Heal-<Stat>` Effects (`12F.2`):** Drains each of the 8 attributes (`50 -> 35`) and casts `Heal-Strength` through `Heal-Luck`, verifying each restores the live attribute back to `50`.
* **Core Vitals & `Regenerate` (`12F.3`):** Verifies `Heal-Health` (`400 -> 450`), `Heal-Fatigue` (`400 + 50 * 64 = 3600` in DFU `64x` fatigue units), `Heal-SpellPoints` (`5 -> 20`), and `Regenerate` (`450 -> 470`).
* **Cures & Defensive Incumbents (`12F.4`):** Verifies `FreeAction` sets `IsImmuneToParalysis`, `Cure-Paralyzation` clears active `Paralyze` (`IsParalyzed: true -> false`), `Cure-Poison` clears active `Nux_Vomica` (`PoisonCount: 1 -> 0`), and `SpellAbsorption` attaches an active incumbent effect.

#### How a Player Can Test Each Part In-Game
1. **Attribute Buffs, Restores & Healing Spells:**
   * While wearing custom armor, cast **Fortify**, **Restore Attribute (`Heal-<Stat>`)**, **Heal**, **Stamina (`Heal-Fatigue`)**, **Spell Absorption**, **Free Action**, **Cure Paralyzation**, and **Cure Poison**—confirm custom material hooks never interfere with self-cast Restoration spells or cures.

---

### 12G: Alteration, Illusion, Mysticism, Thaumaturgy & Classic Diseases (`Suite12_MagicSchoolsUtilityTests.cs`)

#### Technical Implementation (Tier A — 100% Live E2E)
* **Alteration (`12G.1`):** Verifies `Paralyze` (`IsParalyzed`), `Shield` incumbent, `Slowfall` (`IsSlowFalling`), `WaterBreathing` (`IsWaterBreathing`), `Climbing` + `Jumping` incumbents, and all 5 `ElementalResistance` effects (`Fire`, `Frost`, `Shock`, `Poison`, `Magic`).
* **Illusion (`12G.2`):** Verifies all 6 concealment effects (`Chameleon-Normal/True`, `Invisibility-Normal/True`, `Shadow-Normal/True`) set their exact `MagicalConcealmentFlags`.
* **Mysticism (`12G.3`):** Verifies `Silence` (`IsSilenced`), `ComprehendLanguages` incumbent, and `SoulTrap` (`SoulTrapActive = true` on a live `SkeletalWarrior`).
* **Thaumaturgy (`12G.4`):** Verifies `WaterWalking` (`IsWaterWalking`), `SpellReflection` + `SpellResistance` incumbents, `Charm`, and all 4 `Pacify-*` effects (`Pacify-Animal`, `Pacify-Undead`, `Pacify-Humanoid`, `Pacify-Daedra` clearing `EnemyMotor.IsHostile`).
* **All 17 Classic Diseases & Save Immunity (`12G.5`):** Infects the player with all 17 DFU `Diseases` (`BloodRot` through `YellowFever`) via `CreateDisease` (`BundleTypes.Disease`), verifying `DiseaseCount == 1` and `CureAllDiseases()`, plus `+100` Disease and Paralysis `SavingThrowModifier` immunity.

#### How a Player Can Test Each Part In-Game
1. **Utility Magic & Disease/Paralysis Immunity Armor:**
   * Equip custom armor with `SavingThrowModifiers = { "Paralysis": 100, "Disease": 100 }`, fight **Spiders/Scorpions** (paralysis) or **Mummies/Rats/Bats** (diseases), and verify paralysis and disease infections are completely blocked while utility spells (`Shield`, `Invisibility`, `Levitate`/`Slowfall`, `Soul Trap`, `Pacify`) function normally.

---

### 12H: Hit Chance Modifiers, Tier Bypass, Item Economy & Archer AI (`Suite12_HitChanceAndRemainingFieldsTests.cs`)

#### Technical Implementation (Tier A Live E2E + Tier B Item Economy Probe)
* **Live Hit-Chance Statistics (`12H.1` — Tier A):** Runs 60 live combat rolls verifying `Truestrike` (`+45 ToHitModifier +45 ToHitVsTarget Humanoid`) increases hit count over vanilla and `Mirageweave` (`+45 DefenseToHitVsTarget Humanoid`, `+45 DefenseToHitVsWeaponType Slashing`, `+45 DefenseToHitVsMaterial Silver`) reduces hit count.
* **`CanHitTiers` & `IgnoreMaterialCheck` (`12H.2` — Tier A):** Verifies iron-tier custom weapons with `CanHitTiers = [WeaponMaterialTypes.Daedric]` or `IgnoreMaterialCheck = true` penetrate a live `Daedroth`'s `Daedric` `MinMetalToHit` gate.
* **Item Stats & Economy Fields (`12H.3` — Tier B):** Verifies `ConditionMultiplier` (`2.0x`), `WeightMultiplier` (`0.5x`), `ValueMultiplier` (`3.0x` against `ItemTemplate.basePrice`), and `DyeColor` (`Blue`).
* **`TargetWeaponTags = ["Armor"]` on Live Spawn (`12H.4` — Tier A):** Spawns a live `Knight` via `GameObjectHelper.CreateEnemy` and verifies `TaggedPlate` (`TargetWeaponTags = ["Armor"]`, `DropWeight = 100000f`) converts only armor pieces (`convertedArmors != 0`) and zero weapons (`convertedWeapons == 0`).
* **Live Enemy Archer Attack (`12H.5` — Tier A):** Spawns a `Centaur` equipped with a custom `Long_Bow` (`weaponAnimTime = 1000ms`) and verifies live ranged damage against `PlayerEntity`.

#### How a Player Can Test Each Part In-Game
1. **Accuracy & Evasion Modifiers:**
   * Enable `csf_hit_hud`, swing a weapon with high `ToHitModifier` / `ToHitVsTarget` or defend wearing armor with `DefenseToHitVsTarget` / `DefenseToHitVsWeaponType`, and verify the exact hit-chance deltas on the HUD.
2. **Shop/Loot Tag Filtering & Stat Scaling:**
   * Inspect a custom-material item in your inventory (**I**) to verify scaled weight, gold value (`basePrice * ValueMultiplier`), durability (`maxCondition * ConditionMultiplier`), and `DyeColor`, and confirm materials tagged `["Armor"]` only appear on armor pieces in shops and enemy drops.

### 12I: Multi-Frame 3D Physics, Projectiles & EnemyAttack Coroutine (`Suite12_LivePhysicsCoroutineTests.cs`)

#### Technical Implementation (Tier A — 100% Live 3D Physics Coroutine)
* **Live 3D Arrow Projectile (`12I.1`):** Instantiates `EnemyAttack.ArrowMissilePrefab` (`IsArrow = true`) in 3D space aimed at `EnemyA`, steps Unity frames (`yield return null`) until collider impact, and verifies `WeaponManager.WeaponDamage` damages `EnemyA`.
* **Live 3D `AreaAtRange` Shock Missile (`12I.2`):** Instantiates a `DaggerfallMissile` Shock projectile, flies it across frames into `EnemyA`, and verifies `DoAreaOfEffect` damages both warded `EnemyA` (`Shock +15 DR`) and nearby unwarded `EnemyB`.
* **Live 3D Enemy Spell Projectile vs. Warded Player (`12I.3`):** Flies an enemy-cast `SingleTargetAtRange` Shock `DaggerfallMissile` into a custom-warded `PlayerEntity` (`Shock +15 DR`) and verifies reduced incoming projectile damage (`~25` vs `40`).
* **Live `EnemyAttack.MeleeDamage()` (`12I.4`):** Positions an adjacent `EnemyA` (`0.2m` in front of player) with active `EnemySenses` and invokes `EnemyAttack.MeleeDamage()` to damage `PlayerEntity`.
* **Live 3D `ByTouch` & `AreaAroundCaster` Missiles (`12I.5`):** Executes both `TargetTypes.ByTouch` and `TargetTypes.AreaAroundCaster` `DaggerfallMissile` instances against nearby `EnemyB`.

#### How a Player Can Test Each Part In-Game
1. **3D Arrow & Spell Projectile Flight:**
   * Fire arrows with a custom-material bow at enemies in 3D space, cast ranged AoE elemental spells into groups of custom-armored foes, and let enemy casters hurl fireballs/shock bolts at you while wearing custom elemental armor—confirm real projectile collisions apply custom damage and elemental DR accurately.

---

### 12J: Anti-Bleed Isolation & Exhaustive 6-Group Vanilla Enemy Matrix (`Suite12_IsolationAndAntiBleedTests.cs`)

#### Technical Implementation (Tier A Live E2E + Tier B Callbacks/Economy/Defense Probe)
* **Multi-Element Non-Bleed & Non-Double-Stacking (`12J.1` — Tier A):** Casts live `Fire`, `Shock`, `Cold`, `Poison`, and `Magic` spells against dual-element (`Fire +10`, `Shock +20`) and `"Elemental"` (`+12` Fire/Cold/Shock only) armor, verifying zero bleed onto `Poison` or `Magic` and zero double-stacking.
* **Target, WeaponType & Material Non-Bleed (`12J.2` — Tier A):** Swings an `Undead`-scoped weapon (`+25 DamageVsTarget Undead`, `CanHitTargets = ["Undead"]`) at `Knight`, `Rat`, and `Daedroth` (`Daedric` tier) verifying zero bonus bleed and `0` damage to `Daedroth`, and strikes `Maceward` (`Blunt +25 DR`, `Silver +25 DR`) with an `Iron Longsword` verifying zero bleed.
* **Enchant/Repair Locks, Callbacks & `MinPlayerLevel` Gate (`12J.3` — Tier B):** Verifies `CanBeEnchanted = false` (`0` enchantment power), `CanBeRepaired = false` (`0` repair cost), `WeaponEnchantmentMultiplier` (`2.0f`), `RepairCostMultiplier` (`2.5f`), `OnEquipCallback`/`OnUnequipCallback` counts (`1`/`1`), and `MinPlayerLevel = 25` loot gating (`level 5 -> 0`, `level 25 -> 1`).
* **Exhaustive 6-Group Vanilla Enemy Matrix (`12J.4` — Tier A + Tier B):** Verifies offensive (`ToHitVsTarget`, `DamageVsTarget`, `CanHitTargets` Daedric-tier isolation) and defensive (`DefenseToHitVsTarget`, `DamageReductionVsTarget`, 250-swing hit-rate reduction) behavior with strict cross-group non-bleed across all 6 vanilla enemy groups:
  1. `Undead` (`MobileTypes.SkeletalWarrior`)
  2. `Daedra` (`MobileTypes.Daedroth`)
  3. `Humanoid` — Class (`MobileTypes.Knight`, `EntityTypes.EnemyClass`)
  4. `Humanoid` — Monster (`MobileTypes.OrcWarlord`, `EntityTypes.EnemyMonster`)
  5. `Animal` & `Animals` (`MobileTypes.Rat` & `MobileTypes.GrizzlyBear`, verifying singular/plural aliasing for `DFCareer.EnemyGroups.Animals`)
  6. `Atronachs` (`MobileTypes.FireAtronach`)
  7. `Fey` (`MobileTypes.Spriggan`)

#### How a Player Can Test Each Part In-Game
1. **Slayer Weapons & Group Wards Across All 6 Creature Types:**
   * Equip a weapon with `DamageVsTarget` / `CanHitTargets` scoped to a specific group (e.g., `Undead`, `Daedra`, `Humanoid`, `Animal`/`Animals`, `Atronachs`, or `Fey`), fight matching vs. non-matching enemies, and confirm bonus damage and tier bypass apply **only** to the matching group.
2. **Unenchantable / Unrepairable & Level-Gated Materials:**
   * Take a `CanBeEnchanted = false` item to an Item Maker (excluded from enchanting) and a `CanBeRepaired = false` item to a Blacksmith (excluded from repair), and verify high-`MinPlayerLevel` materials only appear in loot/shops once your character reaches that level.

---

### 12K: Negative Modifiers, 6-Piece Stacking, Dual-Wield, Extreme Clamping & Save/Load (`Suite12_EdgeCasesAndStackingTests.cs`)

#### Technical Implementation (Tier A Live E2E + Tier B Stacking/Precedence/Persistence Probe)
* **Cursed / Negative Modifiers (`12K.1` — Tier A):** Negative `ToHitModifier`/`ToHitVsTarget` reducing live hit rate, negative `ArmorRating` worsening enemy AC (`+30`), and negative `FlatDamageReduction` + `DamageReductionVsTarget` increasing incoming damage (`+18`).
* **6-Piece Suit + Shield & Mixed `+/-` Stacking (`12K.2` — Tier B):** Full 6-piece armor suit + `Tower_Shield` across `PerPiece` (`34`), per-material `MaxStackBonus` (`22 + 4 = 26`), `HighestOnly` (`9`), `VanillaParity` (`9`), mixed positive/negative pieces (`+12 - 8 - 8 = -4`), and multi-piece `SavingThrowModifiers` (`+30 - 10 - 10 = +10`).
* **Dual-Wield Isolation & Granular Weapon Precedence (`12K.3` — Tier B):** Verifies left-hand custom weapons contribute `0` shield DR, and specific `Warhammer` (`-15` DR) overrides broad `Blunt` (`+20` DR) while `Mace` still receives `+20` DR.
* **`BypassPoisonResistance = false` vs. `true` (`12K.4` — Tier A):** Live dagger strikes against a `Level = 5`, `100%` poison-resistant target (`SavingThrowModifiers["Poison"] = 100`), verifying `BypassPoisonResistance = false` is resisted (`0` poisons) while `BypassPoisonResistance = true` infects (`1` poison).
* **Extreme Clamping & Mid-Combat Save/Load Round-Trip (`12K.5` — Tier A + Tier B):** Verifies `+500` Elemental DR clamps incoming damage at `0` (never heals), `-50` `DamageModifier` clamps weapon damage at `0` (never heals), and `CustomSkillSaveData.GetSaveData()` / `RestoreSaveData()` preserves live combat resistances mid-fight.

#### How a Player Can Test Each Part In-Game
1. **Cursed Gear, Dual-Wielding & Mid-Combat QuickSave/QuickLoad:**
   * Equip cursed negative-stat armor/weapons or dual-wield two custom weapons (`RightHand` + `LeftHand`) and confirm your left-hand weapon does not act as a shield.
   * Press **F9** (QuickSave) and **F12** (QuickLoad) mid-dungeon while wearing custom elemental/physical ward armor and confirm all custom resistances and DR remain active immediately after loading.

---

### 12L: Exhaustive Weapon-OnHit Spell Matrix & Element × Resistance/Vulnerability Matrix (`Suite12_MagicMaterialExhaustiveMatrixTests.cs`)

#### Technical Implementation (Tier A — 100% Live E2E)
* **14-Spell `ApplyEffectOnHit` Weapon Matrix (`12L.1`):** Executes live weapon swings across `Player -> Enemy`, `Enemy -> Enemy`, and `Enemy -> Player` applying `Damage-Health`, `ContinuousDamage-Health`, `Paralyze`, `Silence`, `SoulTrap` (on live `SkeletalWarrior`), `Drain-Strength`, `Transfer-Health`, `Damage-Fatigue`, `Damage-SpellPoints`, `Disintegrate`, `Chameleon-True`, `Invisibility-True`, `Shield`, and `SpellReflection`.
* **`ApplyEffectOnHit` Weapons vs. Defender Loadouts (`12L.2`):** Swings custom on-hit spell weapons (`Damage-Health` and `Paralyze`) against live defenders wearing **Pure Vanilla Steel armor**, **Pure Custom Magic-Immune armor (`+100 Magic` Save)**, **Pure Custom Magic DR (`+15`) vs. Vulnerability (`-15`) armor**, and **Mixed (Custom + Vanilla) armor**.
* **Element × Resistance / SavingThrow / Vulnerability Spell Matrix (`12L.3`):** Casts live spells across all 5 elements (`Fire`, `Cold`/`Frost`, `Shock`, `Poison`, `Magic`) and `"Elemental"` catch-all against **Pure Vanilla**, **Mixed Custom Immunity (`+100` Save) + Vanilla**, **Pure Custom Flat DR (`+15`)**, and **Pure Custom Vulnerability (`-15` DR)** armor loadouts with strict cross-element non-bleed.
* **Multi-Piece Custom + Vanilla Elemental Stacking & Breakage (`12L.4`):** Equips 2 custom `Fire` DR pieces (`+10` each) + 1 vanilla piece on a live defender, verifying `PerPiece` (`20` DR), `HighestOnly` (`10` DR), and `0`-condition breakage (`0` custom DR) under live `Fire` spells.

#### How a Player Can Test Each Part In-Game
1. **On-Hit Spell Weapons Against Armored & Ward-Protected Targets:**
   * Equip a custom weapon with `ApplyEffectOnHit` (`Damage-Health`, `Paralyze`, `SoulTrap`, `Disintegrate`, or `Transfer-Health`) and strike vanilla-armored enemies vs. enemies wearing custom `Magic`-warded armor—confirm physical damage always lands while the on-hit spell component is mitigated or blocked by the defender's custom `Magic` resistances.
2. **All-Element Wards & Vulnerabilities (`Fire`, `Cold`/`Frost`, `Shock`, `Poison`, `Magic`, `Elemental`):**
   * Equip custom armor defining `SavingThrowModifiers` or `ElementalDamageReduction` for any element (`"Cold"` or `"Frost"`, `"Fire"`, `"Shock"`, `"Poison"`, `"Magic"`, or `"Elemental"`), take hits from matching vs. non-matching elemental spells, and confirm exact mitigation/amplification without cross-element bleed.
---
### 12M: Exhaustive Wildcard, Multi-Material Stacking, Poison Duration, Named Creature & Shop/Loot Stocking Matrix (`Suite12_ExhaustiveEdgeMatrixTests.cs`)

#### Technical Implementation (Tier A Live E2E + Tier B Resolver, Tag & TradeWindow Probe)
* **`"All"` Wildcard Element Matrix (`12M.1` — Tier A):** Tests `SavingThrowModifiers["All"]` and `ElementalDamageReduction["All"]` across **All-Positive** (`+100` save -> `0` damage across all 5 elements + `0%` Paralysis & Disease save), **All-Negative** (`-200` save, `-15` DR -> amplified damage across all 5 elements), and **Mixed Specific-Override** (`"All": +100` save / `+10` DR overridden by `"Fire": -200` save / `-15` DR).
* **Mixed-Mode Multi-Material Armor Stacking (`12M.2` — Tier A + Tier B):** Equips 4 distinct custom materials simultaneously across 7 slots (`HighestOnly` with `MaxStackBonus = 12`, `PerPiece` with `MaxStackBonus = 14`, uncapped negative cursed `PerPiece`, and `VanillaParity` `Tower_Shield`), verifying physical DR (`14` Chest, `24` Legs), elemental DR (`23` Fire), and live `Fire` spell mitigation.
* **Multi-Piece `PoisonDurationMultiplier` Stacking (`12M.3` — Tier B):** Verifies `PerPiece` multiplicative stacking (`0.5 * 0.5 = 0.25x`), `HighestOnly` extreme selection (`0.5` + `0.5` -> `0.50x`), and mixed buff/debuff stacking (`0.5 * 1.5 = 0.75x`) through `CustomMaterialDefenseResolver` and `FormulaHelper.SavingThrow`.
* **Exhaustive 42-Creature Named × Group Matrix (`12M.4` — Tier A + Tier B):** Evaluates all **41 vanilla monster `MobileTypes` (`Rat`..`Lamia`) + `Knight` (`EnemyClass`)** on their own (verifying zero cross-creature bleed), combined with their general enemy group (`specific + group`), and mixed with non-overlapping named creatures and groups, followed by live weapon swings verifying `Daedroth` (`+35`), `FireDaedra` (`+15`), and `Knight` (`0` bleed).
* **Exhaustive Shop & Loot Stocking Matrix (`12M.5` — Tier A + Tier B):** Verifies `AllowShops` vs. `AllowLoot` isolation, `MinPlayerLevel` gating (`level 5` vs. `level 25`), `DropWeight = 0f` exclusion, `TargetWeaponTags` (`"Armor"` excluding shields, `"Weapon"`, `"Shield"`, and enum/template names like `"Longsword"`), `IsEligibleBaseItem` support for vanilla plate armor (`ArmorMaterialTypes.Iron`..`Daedric`) while excluding arrows/artifacts/pre-custom items, `DaggerfallTradeWindow` merchant shelf conversion with `UID` deduplication, and `LootTables.OnLootSpawned` chest conversion.
* **Intra-Group Multiple Named Creatures + Parent Group Overlapping Resistances & Vulnerabilities across `P->E`, `E->P`, and `E->E` (`12M.6` — Tier A + Tier B):** Evaluates multiple named creatures within the same enemy group (`Daedroth`, `FireDaedra`, and unlisted sibling `FrostDaedra` inside `Daedra`, plus `Knight` & `OrcWarlord` inside `Humanoid`) across offensive (`DamageVsTarget`, `ToHitVsTarget`), defensive (`DamageReductionVsTarget`, `DefenseToHitVsTarget`), opposing signs (`+15 Daedra` combined with `-22 Daedroth` and `+10 FireDaedra`), multi-piece stacking (`PerPiece` vs. `HighestOnly`), and live `Player -> Enemy`, `Enemy -> Player`, and `Enemy -> Enemy` (`Knight` wearing custom group+named armor attacked by `Daedra` siblings and wielding group+named weapons) swings with strict zero intra-group bleed onto unlisted siblings.

#### How a Player Can Test Each Part In-Game
1. **`"All"` Wildcard & Mixed-Mode Armor Suits:**
   * Equip mixed armor pieces combining `"All"` elemental wards with specific elemental vulnerabilities (e.g., `"All": 100` with `"Fire": -200`) and verify non-Fire spells are blocked while Fire spells deal amplified damage.
2. **Named Creature Slayers vs. Group Slayers:**
   * Equip a weapon with both a named creature bonus (`"Daedroth": 20`) and a group bonus (`"Daedra": 15`), fight a **Daedroth** (`+35` total) vs. a **Fire Daedra** (`+15` group only), and confirm the named bonus never bleeds onto other creatures.
3. **Shop Shelves & Dungeon Chests:**
   * Open weapon/armor merchant trade windows (`DaggerfallTradeWindow`) and dungeon chests at or above a material's `MinPlayerLevel` to verify `AllowShops` / `AllowLoot` materials appear on eligible weapons, plate armor, and shields while leaving arrows and artifacts untouched.

---

### 12F (Dynamic Probe): Runtime Third-Party Registered Material Verification (`Suite12_DynamicMaterialProbeTests.cs`)

#### Technical Implementation (Tier A Live E2E + Tier B Armor Sync & WeaponType DR Probe)
* Dynamically scans `CustomMaterialRegistry.DefinitionsById` at runtime for every non-test third-party custom material registered by active mods in your load order.
* For every weapon-capable third-party material: applies it to a `Longsword`, verifies `AllowPoison = false`, and executes a live swing via `WeaponManager.WeaponDamage` against a spawned `Rat`.
* For every armor-capable third-party material: equips it onto `PlayerEntity`, verifies `ArmorValues` AC improvement, and verifies `Blunt`/`Slashing` `DamageReductionVsWeaponType` deltas.

#### How a Player Can Test Each Part In-Game
1. **Automated Third-Party Material Audit:**
   * Install any third-party mod that registers custom materials via `RegisterMaterial`, open the console (`~`), and run `csf_run_all_tests 12`—Suite 12 automatically discovers and live-tests every registered third-party material against your active load order (including **Roleplay & Realism** and **Language Skills Overhaul**).
