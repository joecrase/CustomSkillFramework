# CustomSkillFramework (v1.3) — Built-In Event Keys Reference


Custom skills and vanilla Daggerfall skills can subscribe to any of the built-in gameplay event keys below via `RegisterSkill` (`Triggers`), `RegisterTrigger`, or `RegisterVanillaTrigger`, use them as hidden skill unlock triggers (`UnlockEventKey`, `UnlockEventKeys`, `UnlockConditionGroups`), or react to custom mod events fired with `SendModMessage("CustomSkillFramework", "FireEvent", ...)`.

## XP Calculation Formula

$$\text{Uses Awarded} = \text{FlatAmount} + \text{Round}(\text{incomingAmount} \times \text{Multiplier})$$

---

## 1. Magic, Alchemy, Enchanting & Afflictions

| Event Key | When It Fires | `incomingAmount` | Ideal Custom Skills |
| :--- | :--- | :--- | :--- |
| **`OnSpellCast`** | Player releases a cast spell | `1` | Spellcraft, Ritualism, Arcana |
| **`OnSpellCrafted`** | Player creates a new spell in the Spell Maker | Spells crafted (`1`) | Spellcraft, Thaumaturgy, Arcana |
| **`OnSpellbookOpened`** | Player opens their Spellbook window | `1` | Scholarship, Arcana |
| **`OnItemEnchanted`** | Player enchants an item in the Item Maker | Items enchanted (`1`) | Enchanting, Artificer |
| **`OnPotionDrunk`** | Player drinks a potion | `1` | Alchemy, Tolerance, Poison Lore |
| **`OnPotionBrewed`** | Player mixes potions in the Potion Maker | Potions brewed | Alchemy, Apothecary |
| **`OnDiseaseContracted`** | Player contracts a disease | `1` | Pathology, Hardiness |
| **`OnDiseaseCured`** | Player is cured of one or more diseases | Diseases cured | Medicine, Restoration, Cleric |
| **`OnPoisoned`** | Player is afflicted with poison | `1` | Toxicology, Poison Lore |
| **`OnPoisonCured`** | Player is cured of one or more poisons | Poisons cured | Antidotes, Herbalism |
| **`OnVampirismContracted`** | Player becomes a vampire | `1` | Vampiric Lore, Dark Arts |
| **`OnVampirismCured`** | Player is cured of vampirism | `1` | Restoration, Cleric Lore |
| **`OnLycanthropyContracted`** | Player becomes a werewolf or wereboar | `1` | Lycanthropy Lore, Nature |
| **`OnLycanthropyCured`** | Player is cured of lycanthropy | `1` | Restoration, Druidism |
| **`OnMagickaDepleted`** | Player's magicka reaches `0` | `1` | Mana Mastery, Meditation |
| **`OnMagicRound`** | Every active magic tick/round (suppressed during rest/loiter/load) | `1` | Concentration, Channeling |

#### Incoming Armor & Unarmored Hit/Mitigation Events
* `OnArmorHit` — Player was struck by a physical attack while wearing armor or a shield on the struck body part (`rawEventValue` = `damageTaken`).
* `OnArmorHitSlot:<BodyPart>` — Player was struck on a specific armored body part (`Head`, `RightArm`, `LeftArm`, `Chest`, `Hands`, `Legs`, `Feet`; `rawEventValue` = `damageTaken`).
* `OnArmorHitType:<ArmorType>` — Player was struck while protected by an armor family or shield (`Leather`, `Chain`, `Plate`, `Shield`, `Mail`, `Brigandine`, or custom `VisualArmorTypes`; `rawEventValue` = `damageTaken`).
* `OnArmorMitigated` — Equipped armor or shield reduced incoming physical damage (`rawEventValue` = total damage mitigated; fires only when mitigated > 0).
* `OnArmorMitigatedType:<ArmorType>` — Equipped armor of a specific family/type reduced incoming physical damage (`rawEventValue` = damage mitigated by that armor type; fires only when mitigated > 0).
* `OnArmorMaterialHit` — Player was struck while protected by any custom-material armor piece or shield (`rawEventValue` = `damageTaken`).
* `OnArmorMaterialHit:<Material>` — Player was struck while protected by a specific custom `MaterialId` or vanilla armor material (`Leather`, `Chain`, `Iron`, `Steel`, `Silver`, `Elven`, `Dwarven`, `Mithril`, `Adamantium`, `Ebony`, `Orcish`, `Daedric`; `rawEventValue` = `damageTaken`).
* `OnArmorMaterialMitigated` — Any equipped custom-material armor piece or shield reduced incoming physical damage (`rawEventValue` = damage mitigated; fires only when mitigated > 0).
* `OnArmorMaterialMitigated:<Material>` — A specific equipped custom `MaterialId` or vanilla armor material (`Leather`, `Chain`, `Iron`..`Daedric`) reduced incoming physical damage (`rawEventValue` = damage mitigated; fires only when mitigated > 0).
* `OnUnarmoredHit` — Player was struck by a physical attack on an unarmored body part (`rawEventValue` = `damageTaken`).
* `OnUnarmoredHitSlot:<BodyPart>` — Player was struck on a specific unarmored body part (`Head`, `RightArm`, `LeftArm`, `Chest`, `Hands`, `Legs`, `Feet`; `rawEventValue` = `damageTaken`).


---

## 2. Combat, Damage, Enemy Kills & Pacification

> **Player Kill Attribution:** `OnEnemyKilled*` events only fire when the dying enemy is not a `PlayerAlly` and was either hit/targeted by the player within the last 10 seconds or actively had the player detected as its target (`CombatAttributionTracker`).

| Event Key | When It Fires | `incomingAmount` | Ideal Custom Skills |
| :--- | :--- | :--- | :--- |
| **`OnCombatStarted`** | Enemy alert state becomes active | `1` | Tactics, Situational Awareness |
| **`OnCombatEnded`** | Enemy alert state clears | `1` | Survival, Composure |
| **`OnWeaponAttack`** | Player swings a melee weapon or fires a bow | `1` | Weapon Mastery, Martial Arts |
| **`OnWeaponHit`** | Player lands a confirmed weapon or unarmed hit (`CriticalStrike` tally) | `1` | Combat Technique, Precision |
| **`OnMaterialHit`** | Player lands a hit with any registered custom-material weapon | `1` | Metallurgy, Exotic Weapons |
| **`OnMaterialHit:<MaterialId>`** | Player lands a hit with a specific custom material `MaterialId` | `1` | Material Mastery, Rune Lore |
| **`OnMaterialKill`** | Player scores an attributed kill with any registered custom-material weapon | `1` | Relic Hunter, Slayer |
| **`OnMaterialKill:<MaterialId>`** | Player scores an attributed kill with a specific custom material `MaterialId` | `1` | Specialized Bane Mastery |
| **`OnMaterialEquip`** | Player equips any registered custom-material weapon, armor, or shield | `1` | Metallurgy, Attunement |
| **`OnMaterialUnequip`** | Player unequips (or breaks) a registered custom-material item | `1` | Quartermaster |
| **`OnMissileImpact`** | Player-cast spell missile or arrow impacts a target/surface | Player impacts (`1+`) | Marksmanship, Ballistics |
| **`OnPlayerDamaged`** | Player loses health | Damage taken | Toughness, Pain Tolerance, Armor |
| **`OnPlayerHealed`** | Player regains health | Health healed | First Aid, Regeneration |
| **`OnPlayerDeath`** | Player health reaches `0` | `1` | Necromancy, Resurrection |
| **`OnEnemyKilled`** | Any player-attributed enemy dies | `1` | Slayer, Soul Harvest |
| **`OnEnemyKilled:<Group>`** | Specific enemy group dies (`Undead`, `Daedra`, `Humanoid`, `Animals`; supports **Daggerfall Enemy Expansion** custom monsters & classes) | `1` | Turn Undead, Demonology, Hunting |
| **`OnEnemyKilledType:<MobileTypes>`** | Specific `MobileTypes` enum dies (e.g., `Skeleton`, `VampireAncient`, `Daedroth`, `Dragonling`) | `1` | Monster Lore, Vampire Hunter |
| **`OnEnemyKilledId:<MobileId>`** | Specific numeric `MobileEnemy.ID` dies (e.g., `OnEnemyKilledId:15` for Skeleton) | `1` | Monster Lore, Custom Bestiary |
| **`OnEnemyKilledName:<Name>`** | Specific localized or internal enemy name dies (e.g., `Orc Sergeant`, `Fire Atronach`) | `1` | Bounty Hunting, Boss Slayer |
| **`OnEnemyPacified`** | Any hostile enemy becomes pacified (`EnemyMotor.IsHostile` flips `true -> false`) | `1` | Pacifism, Beast Taming, Charm |
| **`OnEnemyPacified:<Group>`** | Specific enemy group is pacified (`Undead`, `Daedra`, `Humanoid`, `Animals`) | `1` | Animal Handling, Diplomacy |
| **`OnEnemyPacifiedType:<MobileTypes>`** | Specific `MobileTypes` enum is pacified (e.g., `Spriggan`, `Dragonling`, `Orc`) | `1` | Nature Lore, Xenolinguistics |
| **`OnEnemyPacifiedId:<MobileId>`** | Specific numeric `MobileEnemy.ID` is pacified (e.g., `OnEnemyPacifiedId:21`) | `1` | Beast Taming, Custom Bestiary |
| **`OnEnemyPacifiedName:<Name>`** | Specific localized or internal enemy name is pacified (e.g., `Orc Shaman`) | `1` | Parley, Peacekeeper |

---

## 3. Equipment, Dungeon Portals, Loot & Reading

| Event Key | When It Fires | `incomingAmount` | Ideal Custom Skills |
| :--- | :--- | :--- | :--- |
| **`OnItemEquipped`** | Any item is equipped into an equipment slot | `1` | Armorer, Quartermaster, Fashion |
| **`OnItemEquipped:<ItemGroup>`** | Specific item group equipped (`Weapons`, `Armor`, `Jewellery`, `Gems`, `MensClothing`, `WomensClothing`) | `1` | Armorer, Quartermaster, Fashion |
| **`OnEquipSlotFilled:<EquipSlots>`** | Specific slot filled (`RightHand`, `LeftHand`, `ChestArmor`, `Head`, `Ring0`, `Amulet0`, etc.) | `1` | Dual Wield, Gear Mastery |
| **`OnShieldEquipped`** | Any shield is equipped to `LeftHand` | `1` | Shield Mastery, Defense |
| **`OnItemUnequipped`** | Any equipped item is removed | `1` | Quartermaster |
| **`OnLightSourceLit`** | Player lights a torch, candle, or lantern | `1` | Spelunking, Nightwatch |
| **`OnActionTeleported`** | Player activates a dungeon teleporter pad/portal | `1` | Mysticism, Portal Lore |
| **`OnLootOpened`** | Player opens a corpse or treasure container | `1` | Looting, Scavenging, Grave Robbing |
| **`OnLootGenerated`** | Dungeon/interior loot table spawns items | `1` | Treasure Hunting, Appraisal |
| **`OnIngredientCollected`** | Ingredients are added to inventory outside a shop | Ingredients gained | Foraging, Herbalism, Skinning |
| **`OnWagonStored`** | Items are placed into the player's wagon | Items stored | Logistics, Caravan, Quartermaster |
| **`OnBookRead`** | Player opens a book, letter, or parchment | `1` | Scholarship, Literacy, Lore |
| **`OnSkillBookRead`** | Player reads any custom skill book (when Ralzar's **Skill Books** mod is active) | `1` | Scholarship, Literacy, Study |
| **`OnSkillBookRead:<SkillId>`** | Player reads a custom skill book for a specific `SkillId` | `1` | Mastery Lore, Unlock Triggers |

---

## 4. Shops, Repairs, Theft & Banking

| Event Key | When It Fires | `incomingAmount` | Ideal Custom Skills |
| :--- | :--- | :--- | :--- |
| **`OnItemBought`** | Player purchases items in a shop | `numItems` | Commerce, Appraisal |
| **`OnItemSold`** | Player sells normal or magic items | `numItems` | Appraisal, Fencing |
| **`OnItemRepaired`** | Player repairs items at a smith/temple | `numItems` | Smithing, Armorer, Tinkering |
| **`OnItemIdentified`** | Player identifies magic items | `numItems` | Arcana, Appraisal, Lore |
| **`OnShopStolen`** | Player successfully shoplifts items | `numItems` | Shoplifting, Larceny |
| **`OnBankTransaction`** | Any bank deposit, withdrawal, loan, or deed transaction | `1` | Finance, Accounting |
| **`OnHousePurchased`** | Player buys a house deed at a bank | `1` | Nobility, Stewardship, Wealth |
| **`OnHouseSold`** | Player sells an owned house | `1` | Commerce, Real Estate |
| **`OnShipPurchased`** | Player buys a ship at a port bank | `1` | Sailing, Seamanship, Wealth |
| **`OnShipSold`** | Player sells an owned ship | `1` | Commerce, Seamanship |
| **`OnLoanTaken`** | Player takes out a bank loan | `1` | Finance, Risk |
| **`OnLoanRepaid`** | Player repays a bank loan | `1` | Finance, Honor |
| **`OnGoldGained`** | Player's carried gold increases | Gold gained | Greed, Mercenary |

---

## 5. Guilds, Temples, Quests, Dialogue, Crime & Court

| Event Key | When It Fires | `incomingAmount` | Ideal Custom Skills |
| :--- | :--- | :--- | :--- |
| **`OnGuildJoined`** | Player joins a guild, temple, or knightly order | `1` | Guild Lore, Politics, Reputation |
| **`OnGuildRankUp`** | Player is promoted in rank within any guild | `1` | Leadership, Advancement |
| **`OnGuildTrained`** | Player opens the guild training service | `1` | Scholarship, Discipline |
| **`OnTempleDonated`** | Player donates gold at a temple | Gold donated | Piety, Charity, Devotion |
| **`OnDaedraSummoned`** | Player summons a Daedric Prince | `1` | Conjuration, Daedric Lore, Occult |
| **`OnWitchesCovenVisited`** | Player interacts with a witches' coven | `1` | Occult, Witchcraft, Alchemy |
| **`OnNpcTalked`** | Player opens dialogue with an NPC | `1` | Persuasion, Diplomacy, Bard |
| **`OnQuestStarted`** | Player accepts/starts a quest | `1` | Adventuring, Investigation |
| **`OnQuestStarted:<QuestName>`** | Specific quest starts (e.g., `OnQuestStarted:S0000999`) | `1` | Quest Lore, Main Story Hooks |
| **`OnQuestFactionStarted:<FactionId>`** | Quest starts for a specific `FactionId` | `1` | Faction Specialization |
| **`OnQuestCompleted`** | Player completes a quest successfully | `1` | Heroism, Renown |
| **`OnQuestCompleted:<QuestName>`** | Specific quest completes successfully | `1` | Unlock Triggers, Milestones |
| **`OnQuestFactionCompleted:<FactionId>`** | Quest completes successfully for a specific `FactionId` | `1` | Guild/Faction Mastery |
| **`OnQuestFailed`** | Player fails a quest | `1` | Infamy, Survival |
| **`OnQuestFailed:<QuestName>`** | Specific quest fails | `1` | Dark Arts, Infamy |
| **`OnQuestFactionFailed:<FactionId>`** | Quest fails for a specific `FactionId` | `1` | Outlaw, Rogue |
| **`OnQuestTask:<QuestName>:<TaskName>`** | Specific quest task/variable transitions to `set` during active quest execution | `1` | Granular Quest Progression |
| **`OnCrimeCommitted`** | Player commits any crime | `1` | Thievery, Banditry |
| **`OnCrime:<Crimes>`** | Specific crime (`Theft`, `Smuggling`, `Breaking_And_Entering`, `Trespassing`, `Murder`, `Assault`, `Pickpocketing`, `Piracy`, `Treason`, `High_Treason`, `Vagrancy`, `Tax_Evasion`) | `1` | Smuggling, Assassination, Burglary |
| **`OnCourtAppeared`** | Player is brought before a regional court | `1` | Law, Rhetoric, Underworld |
| **`OnImprisoned`** | Player is sentenced to prison | `1` | Toughness, Survival, Infamy |
| **`OnReleasedFromPrison`** | Player finishes serving a prison sentence | `1` | Endurance, Redemption |

---

## 6. Exploration, Movement, Weather, Time & Progression

> **Active Minute Buckets:** Movement activity events fire per **in-game minute** during active real-time play (automatically paused while resting, loitering, or fast-traveling).

| Event Key | When It Fires | `incomingAmount` | Ideal Custom Skills |
| :--- | :--- | :--- | :--- |
| **`OnWildernessTravelMinute`** | Each active in-game minute moving outdoors outside towns/dungeons/ships | `1` | Survival, Tracking, Scouting |
| **`OnRidingMinute`** | Each active in-game minute riding a Horse or Cart | `1` | Horsemanship, Caravan |
| **`OnSailingMinute`** | Each active in-game minute aboard a Ship | `1` | Sailing, Seamanship, Navigation |
| **`OnSwimmingMinute`** | Each active in-game minute swimming | `1` | Athletics, Diving, Seamanship |
| **`OnSubmergedMinute`** | Each active in-game minute submerged underwater | `1` | Diving, Aquatic Survival |
| **`OnClimbingMinute`** | Each active in-game minute climbing | `1` | Mountaineering, Acrobatics |
| **`OnLevitatingMinute`** | Each active in-game minute levitating | `1` | Flight Mastery, Thaumaturgy |
| **`OnCrouchingMinute`** | Each active in-game minute moving while crouched | `1` | Subterfuge, Stalking |
| **`OnFastTravel`** | Fast travel completes | `1` | Navigation, Cartography |
| **`OnTravelMapOpened`** | Player opens the world Travel Map | `1` | Navigation, Geography |
| **`OnAutomapOpened`** | Player opens the interior/dungeon Automap | `1` | Cartography, Dungeoneering |
| **`OnExteriorMapOpened`** | Player opens the town/exterior Automap | `1` | Cartography, Navigation |
| **`OnJournalOpened`** | Player opens the Quest Journal / Notebook | `1` | Scholarship, Investigation |
| **`OnInventoryOpened`** | Player opens the Inventory window | `1` | Quartermaster, Appraisal |
| **`OnCharacterSheetOpened`** | Player opens the Character Sheet window | `1` | Self-Reflection, Discipline |
| **`OnBuildingDiscovered`** | Player discovers a named building in a town | `1` | Cartography, Scouting, Urban Lore |
| **`OnBuildingDiscovered:<BuildingTypes>`** | Specific `DFLocation.BuildingTypes` discovered (`Tavern`, `GuildHall`, `Temple`, `GeneralStore`, `Alchemist`, `Armorer`, `WeaponSmith`, `Bank`, `Library`, `Bookseller`, `ClothingStore`, `FurnitureStore`, `GemStore`, `PawnShop`, `Palace`, etc.) | `1` | Urban Exploration, Merchant Lore, Religion |
| **`OnRegionChanged`** | Player crosses into a different province/region | `1` | Geography, Lore, Diplomacy |
| **`OnClimateChanged`** | Player enters a different climate zone | `1` | Survival, Acclimatization |
| **`OnEnterLocation` / `OnExitLocation`** | Entering/exiting a town or dungeon exterior area | `1` | Exploration, Cartography |
| **`OnEnterInterior` / `OnExitInterior`** | Entering/exiting a building interior | `1` | Urban Stealth, Burglary |
| **`OnEnterDungeon` / `OnExitDungeon`** | Entering/exiting a dungeon | `1` | Dungeoneering, Spelunking |
| **`OnRestCompleted`** | Player finishes resting | Hours rested | Camping, Meditation, Field Craft |
| **`OnLoiterCompleted`** | Player finishes loitering | Hours loitered | Observation, Stakeout |
| **`OnRoomRented`** | Player rents or extends a tavern room | `1` | Hospitality, Travel Lore |
| **`OnTavernEatOrDrink`** | Player orders food or drink at a tavern | `1` | Gastronomy, Carousing |
| **`OnExhausted`** | Player collapses from fatigue exhaustion | `1` | Endurance, Hardiness |
| **`OnBeastFormTransformed`** | Player transforms into werewolf/wereboar form | `1` | Lycanthropy Mastery, Bestial Fury |
| **`OnWeatherChanged`** | Weather changes | `1` | Weather Lore, Druidism, Survival |
| **`OnWeather:<WeatherType>`** | Specific weather (`Sunny`, `Cloudy`, `Overcast`, `Fog`, `Rain`, `Thunder`, `Snow`) | `1` | Storm Calling, Frost Survival |
| **`OnSeasonChanged`** | Season changes (`Spring`, `Summer`, `Fall`, `Winter`) | `1` | Druidism, Agriculture, Survival |
| **`OnSeason:<Seasons>`** | Specific season (`OnSeason:Spring`, `OnSeason:Summer`, `OnSeason:Fall`, `OnSeason:Winter`) | `1` | Seasonal Lore, Foraging |
| **`OnDawn` / `OnDusk`** | Sunrise (`6:00`) / Sunset (`18:00`) | `1` | Astromancy, Vampirism, Lycanthropy |
| **`OnMidday` / `OnMidnight`** | Noon (`12:00`) / Midnight (`0:00`) | `1` | Ritualism, Druidism, Nightblade |
| **`OnNewHour` / `OnNewDay`** | Every in-game hour / every in-game day | `1` | Passive Study, Meditation |
| **`OnPlayerLevelUp`** | Player character gains a level | Levels gained | Prestige, Heroism, Veteran Lore |
| **`OnVanillaSkillLevelUp`** | Any vanilla skill gains a permanent point | Levels gained | Polymath, Jack-of-All-Trades |
| **`OnVanillaSkillLevelUp:<Skill>`** | Specific vanilla skill gains a permanent point | Levels gained | Weapon Mastery, Synergy |
| **`OnSkillUnlocked`** | Any locked/hidden custom skill (`StartHidden = true`) is unlocked | `1` | Lore, Discovery, Scholar |
| **`OnSkillUnlocked:<SkillId>`** | Specific hidden custom skill `SkillId` is unlocked | `1` | Chained/Tiered Skill Unlocks |

---

## 7. Composite Contextual Events (Auto-Evaluated)

When any base event above fires, `CompositeEventEvaluator` automatically checks player location, time of day, weather, equipment, and vitals—and emits the matching contextual composite event(s) below with the same `incomingAmount`:

| Composite Event Key | Base Trigger Event | Required Player / World Context | Ideal Custom Skills |
| :--- | :--- | :--- | :--- |
| **`OnMountedCombatKill`** | `OnEnemyKilled` | Player is mounted on a Horse or Cart | Mounted Combat, Cavalry |
| **`OnSneakAttackKill`** | `OnEnemyKilled` | Player is crouching (`IsCrouching`) | Assassination, Backstab |
| **`OnDungeonKill`** | `OnEnemyKilled` | Player is inside a dungeon (`IsPlayerInsideDungeon`) | Dungeoneering, Slayer |
| **`OnDarknessKill`** | `OnEnemyKilled` | Inside a dungeon with no equipped light source or active `LightNormal` spell | Shadowcraft, Nightblade, Blind-Fighting |
| **`OnNightKill`** | `OnEnemyKilled` | Outdoors (not in dungeon) at night (`IsNight`) | Nightblade, Nocturnal Hunter |
| **`OnUnderwaterKill`** | `OnEnemyKilled` | Player is swimming or submerged underwater | Aquatic Combat, Sea Reaver |
| **`OnLowHealthKill`** | `OnEnemyKilled` | Player health is `<= 25%` of `MaxHealth` | Berserker, Last Stand, Desperation |
| **`OnUnarmoredCombatKill`** | `OnEnemyKilled` | Player has no armor equipped (shields allowed) | Martial Arts, Monk, Unarmored |
| **`OnMountedWeaponHit`** | `OnWeaponHit` | Player is mounted on a Horse or Cart | Mounted Combat, Jousting |
| **`OnUnarmoredHitTaken`** | `OnPlayerDamaged` | Player has no armor equipped (shields allowed) | Unarmored Defense, Toughness |
| **`OnDungeonRest`** | `OnRestCompleted` | Player finishes resting inside a dungeon | Dungeoneering, Vigilance |
| **`OnWildernessCampRest`** | `OnRestCompleted` | Player finishes resting outdoors in the wilderness | Camping, Survival |
| **`OnHarshWeatherRest`** | `OnRestCompleted` | Outdoors in the wilderness while raining, storming, or snowing | Extreme Survival, Hardiness |
| **`OnHarshWeatherTravelMinute`** | `OnWildernessTravelMinute` | Traveling in wilderness while raining, storming, or snowing | Weather Survival, Ranger |
| **`OnNightWildernessTravelMinute`** | `OnWildernessTravelMinute` | Traveling in wilderness at night (`IsNight`) | Nightwatch, Scouting |
| **`OnWinterWildernessTravelMinute`** | `OnWildernessTravelMinute` | Traveling in wilderness during `Winter` season | Frost Survival, Arctic Lore |
| **`OnOffRoadWildernessMinute`** | `OnWildernessTravelMinute` | Traveling in wilderness off exterior roads (`!OnExteriorPath`) | Pathfinding, Tracking, Orienteering |
| **`OnStormSailingMinute`** | `OnSailingMinute` | Aboard a ship while raining, storming, or snowing | Storm Sailing, Master Mariner |
| **`OnDungeonSneakMinute`** | `OnCrouchingMinute` | Moving while crouched inside a dungeon | Dungeon Stealth, Infiltration |
| **`OnTownNightSneakMinute`** | `OnCrouchingMinute` | Moving while crouched outdoors in a town at night | Burglary, Prowling, Urban Stealth |
| **`OnDungeonLootOpened`** | `OnLootOpened` | Opening a corpse or container inside a dungeon | Dungeon Looting, Treasure Hunting |
| **`OnNightShopStolen`** | `OnShopStolen` | Shoplifting at night (`IsNight`) | Night Burglary, Larceny |
| **`OnNightCrimeCommitted`** | `OnCrimeCommitted` | Committing any crime at night (`IsNight`) | Nightblade, Shadow Thievery |
| **`OnCombatSpellCast`** | `OnSpellCast` | Casting a spell while `EnemyAlertActive` is true | Battle Magic, War Caster |
| **`OnFullMoonSpellCast`** | `OnSpellCast` | Outdoors at night during a `Full` phase of Massar or Secunda | Lunar Magic, Astromancy, Witchcraft |
| **`OnNightDaedraSummoned`** | `OnDaedraSummoned` | Summoning a Daedric Prince at night (`IsNight`) | Dark Ritualism, Occult |
| **`OnDungeonBookRead`** | `OnBookRead` | Reading a book/scroll inside a dungeon | Arcane Archaeology, Lore |
| **`OnDungeonPotionBrewed`** | `OnPotionBrewed` | Brewing a potion inside a dungeon | Field Alchemy, Apothecary |
| **`OnWildernessIngredientCollected`** | `OnIngredientCollected` | Collecting ingredients outdoors in the wilderness | Foraging, Herbalism, Botany |

---

## 8. Vanilla Skill Uses & Custom Mod Events

| Event Key | When It Fires | `incomingAmount` | Ideal Custom Skills |
| :--- | :--- | :--- | :--- |
| **`OnVanillaSkill`** | Any vanilla skill gains uses | Delta uses | Polymath, Discipline |
| **`OnVanillaSkill:<Skill>`** | Specific vanilla skill gains uses (`ShortBlade`, `LongBlade`, `Destruction`, `Medical`, etc.) | Delta uses | Hybrid / Synergy skills |
| **`<AnyCustomEventKey>`** | Fired by third-party mods via `SendModMessage("CustomSkillFramework", "FireEvent", ...)` | Custom `short` | Mod-specific mechanics |
