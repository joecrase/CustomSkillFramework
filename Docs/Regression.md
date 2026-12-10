# CustomSkillFramework (v1.2) — Regression Test Checklist

Run this regression suite after code changes, refactoring, or DFU/mod updates to verify core functionality, UI rendering, save/load integrity, and third-party mod compatibility.

---

## 1. Startup, Console & Diagnostic Tools
- [ ] **Clean Boot:** Load DFU with `CustomSkillFramework` enabled; confirm `[CustomSkillFramework] Initialized and ready.` appears in `Player.log` with zero exceptions.
- [ ] **Console Help & Trace Logging:** Run `csf_help` and `csf_debug on`; verify command list outputs cleanly and `[TRACE]` logs appear on events.
- [ ] **Skill Registration (`csf_test_register`):** Register a test skill (`TestMod.Foraging` / `Foraging`); confirm `csf_status` lists it at `5%` (`Miscellaneous`) with `0` uses.
- [ ] **Live Inspector (`csf_debug_ui`):** Open inspector, toggle `Show Vanilla Skills`, type in `Filter:`, and click every column header (`Skill Name`, `Category`, `Level`, `Current Uses`, `Uses Needed`, `Progress`) to confirm ascending/descending sorting and `Reset Sort` work without errors.

---

## 2. Event Triggers, Vanilla Triggers, Composite Events & Advancement
- [ ] **Direct Tally (`csf_tally`):** Run `csf_tally Foraging 5` and verify `Uses` increments by `5` in `csf_status` and `csf_debug_ui`.
- [ ] **Trigger Binding & Unbinding (`csf_test_trigger`, `csf_unbind_trigger`, `csf_unbind_all_triggers`):** Bind `OnVanillaSkill:Running` -> `TestMod.Foraging` (`+3`); sprint/run in-game and confirm `Uses` increments when Running tallies. Unbind via `csf_unbind_trigger` / `csf_unbind_all_triggers` and confirm tallies stop.
- [ ] **Vanilla Skill Triggers (`csf_test_vanilla_trigger` & `csf_unbind_vanilla_trigger`):** Bind `OnJournalOpened` -> `Stealth` (`+3`), open the Quest Journal (`L`), and verify vanilla `Stealth` uses increment; unbind via `csf_unbind_vanilla_trigger` and verify it stops.
- [ ] **Active Minute Buckets & Composite Events:** Move in the wilderness for 1+ in-game minute and verify `OnWildernessTravelMinute` (and contextual keys like `OnNightWildernessTravelMinute` or `OnHarshWeatherTravelMinute`) fires in `[TRACE]` logs while pausing during rest/loiter/fast travel.
- [ ] **6-Hour & Rest Advancement:** Add enough uses to exceed `Uses Needed`, rest or advance time 6+ hours, and confirm the skill levels up (`+1%`), resets `Uses` to `0`, and displays the skill improvement HUD message.
- [ ] **Mastery Cap (95% / 100%):** Set a `Miscellaneous` custom skill to `95%` via `csf_set_skill` with no 100% Primary skill; confirm it cannot pass `95%`. Set a `Primary` custom skill to `99%`, advance it to `100%`, and verify the Master popup + fanfare play and the 95% cap unlocks for other skills.

---

## 3. Hidden / Locked Skills & Unlock Conditions
- [ ] **Hidden Registration (`csf_test_hidden`):** Run `csf_test_hidden TestMod.Runecrafting Runecrafting "OnJournalOpened + OnAutomapOpened" true`; verify `csf_status` and `csf_debug_ui` show `[LOCKED]` and the skill is hidden from the `F5` Character Sheet and Item Maker.
- [ ] **Tally Suppression While Locked:** Run `csf_tally Runecrafting 10` while locked and confirm `Uses` remains `0`.
- [ ] **Locked Guild Training Preview:** Bind `Runecrafting` to `Mages Guild` (`csf_test_guild Runecrafting "Mages Guild"`), talk to a Mages Guild trainer while still locked (`ShowInGuildTrainingWhileHidden = true`), and verify selecting it displays `LockedGuildTrainingMessage` without advancing time or charging gold.
- [ ] **Multi-Step AND/OR Unlock Execution:** Open the Quest Journal (`OnJournalOpened`) and verify the skill stays locked (`1/2` steps met); open the Automap (`OnAutomapOpened`) and verify the unlock HUD alert triggers, `OnSkillUnlocked` / `OnSkillUnlocked:TestMod.Runecrafting` fire, and the skill immediately appears on the Character Sheet and accepts tallies.

---

## 4. Modifiers, Enchanting & Random Loot
- [ ] **Temporary & Permanent Buffs (`csf_buff`):** Apply `+15` for `60` seconds and `-10` permanent; confirm `GetLiveSkillLevel` reflects net modifier, Character Sheet highlights buffed/drained values in green/red, and timed buff expires after 60 in-game seconds.
- [ ] **Skill Checks (`csf_roll`):** Run `csf_roll Foraging 10` multiple times; verify roll, chance, stat/fatigue modifiers, success/failure result, and automatic tally awards.
- [ ] **Item Maker & Equip Sync (`csf_enchant` & Item Maker UI):**
  - Open a Mages Guild Item Maker, select `Enhance Skill`, and verify unlocked custom skills appear alphabetically and can be enchanted onto an item.
  - Hover over the enchanted item in inventory (`Info` mode) and confirm `Enhances skill [Name]` appears in the powers popup.
  - Equip and unequip the item; confirm `Live` skill level updates immediately and removes the bonus on unequip or breakage (`currentCondition <= 0`).
- [ ] **Custom Magic Loot (`csf_test_loot`):** Run `csf_test_loot sim 500` to verify vanilla-parity drop rate math, and `csf_test_loot` to spawn a loot pile containing a valid `"[Item] of [Custom Skill]"` item.

---

## 5. Character Creation & Character Sheet
- [ ] **Custom Class Creation:** Start a new game -> `Custom` class -> click skill slots; confirm unlocked custom skills (and NOT `StartHidden` skills) appear alphabetically in the unified picker across Primary, Major, and Minor slots.
- [ ] **Bonus Points & Summary Rollout:** Advance to `Add Bonus Skills` and `Summary`; verify custom skill names display properly (not vanilla placeholder names) and bonus points carry over into the newly started game.
- [ ] **Placeholder Restoration:** On the newly created character, open `F5` Character Sheet and verify the underlying vanilla placeholder skills were restored to `Miscellaneous` and do not appear in Primary/Major/Minor lists.

---

## 6. Guild Training & Rank Progression
- [ ] **Alphabetized Trainer List (`csf_test_guild`):** Bind `Foraging` to `Mages Guild`, talk to a Mages Guild trainer, and verify `Foraging` appears in strict alphabetical order among vanilla trainable skills.
- [ ] **Training Execution:** Train the custom skill; verify gold deduction, time/fatigue passage, tally increase, and training cap enforcement (`TrainingTooSkilledId`).
- [ ] **Guild Join & Promotion (`csf_test_guild_promo`):** Raise a custom rank skill to `50%+`, set guild reputation via `csf_test_guild_promo`, and verify joining eligibility and 28-day rank promotion succeed without false demotion popups.

---

## 7. Third-Party Mod Compatibility
- [ ] **Viewable Skill Progress (VSP):**
  - Open `F5` Character Sheet with VSP enabled; verify progress bars, `X / Y` text, `READY`/`MASTERED`/`MAXED` states, and two-column `Miscellaneous` alignment (including `MiscBarOffsetX`/`MiscBarOffsetY` mod settings) render cleanly without overlap or `IndexOutOfRangeException`.
  - Enable VSP's `SkillReadyNotifications` and confirm HUD/sound alerts fire once when an unlocked custom skill reaches its threshold.
- [ ] **The Penwick Papers (`GoverningAttributes` & `SkillPerLevel`):**
  - Toggle `GoverningAttributes` **ON** in Penwick Papers (`SkillPerLevel = 15` or custom value); verify custom skill `Uses Needed` scales with its `GoverningStat`, doubles (`2.0x`) when `Skill >= Stat`, and `csf_debug_ui` reflects `SkillPerLevel` in the character level-up banner.
  - Toggle `GoverningAttributes` **OFF**; confirm custom skills revert cleanly to standard DFU advancement math.
- [ ] **Training Service Overhaul (TSO) & RoleplayRealism (R&R) Refined Training:**
  - Train a custom guild skill with TSO active; verify TSO's confirmation dialog, hall quality cap, gold cost, and HP/Magicka/Fatigue costs execute cleanly.
  - Without TSO active, train a custom guild skill with RoleplayRealism's `RefinedTraining` enabled; verify `variableTrainingPrice` scaling and `"Train for a week"` (`intensiveTraining`) work on custom guild skills.
- [ ] **Skill Books:**
  - **Without Skill Books Active:** Disable **Skill Books** and run `csf_test_book`; confirm it logs a warning and spawns nothing with zero missing-texture errors.
  - **With Skill Books Active (`csf_test_book`):** Enable **Skill Books** and run `csf_test_book` with no args; verify 1 Basic and 1 Advanced book spawn for every eligible custom skill with proper sprites.
  - **Study Gates & Rank Caps:** Verify Intelligence thresholds (`20` Basic non-magic, `50` Advanced non-magic / Basic magic, `70` Advanced magic), Stamina (`> 990`), Magicka (`> MaxMagicka / 4` when `IsMagicSkill = true`), rank caps (`70/60/50/40`, `+20` and `min 40` for Advanced), 1-hour time advance, and condition degradation.
  - **Bookseller Shelves & Arcane Books:** Enter a Bookseller shop (`DFLocation.BuildingTypes.Bookseller`) to verify custom books spawn proportionally alongside vanilla books, and read a `553`/`554` Arcane Tome/Tablet to verify `IsMagicSkill` bonus insight messages.

---

## 8. Save & Load Integrity
- [ ] **Save/Reload Cycle:** Save a game with custom skill levels, partial uses, locked/unlocked skills (including partial AND unlock progress), custom class tiers, equipped custom-enchanted items, and custom skill books in inventory/wagon; reload the save and verify all states, modifiers, book titles/skills, and Character Sheet displays match pre-save values.
- [ ] **Missing Skill Mod Resilience:** Load a save containing a custom skill book after removing the skill mod that registered that `SkillId`; verify the book retains its saved title and displays `"The text is written in an unfamiliar dialect you cannot decipher."` when used.
- [ ] **New Game After Loaded Save:** Start a brand-new character after loading an existing save; confirm no stale custom skill levels, unlock states, modifiers, or `startingLevelUpSkillSum` offsets leak into the new character.
