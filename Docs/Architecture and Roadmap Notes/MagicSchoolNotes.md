What about alternate cost spell / ability support?
1. Core Cost & Casting Integration (Zero Harmony)
• Native FormulaHelper.CalculateEffectCosts Override with Chaining & Proxy Fallback:
• Lazily registers an override via Daggerfall Unity's built-in FormulaHelper.RegisterOverride("CalculateEffectCosts", ...) only when at least one custom magic effect is registered.
• Routes custom-school effects through CustomSkillModifierSystem.GetLiveSkillLevel(skillId) using DFU's exact cost formula (goldCost * (110 - skillValue) / 400), ensuring live magicka discounts appear across the Spell Maker, Spellbook, Spell Absorption, and actual spell casting.
• Load-Order & Mod-Conflict Safety:
• Delegate Chaining: Captures any earlier CalculateEffectCosts override before registering CSF's delegate so earlier spell-cost mods continue governing vanilla effects (and custom effects via proxy scaling).
• Proxy Skill Fallback: If a later-loaded mod overwrites CalculateEffectCosts, temporarily applies the custom skill's live level to a proxy skill (DFCareer.Skills.Mysticism) inside a try/finally block so custom schools still inherit the other mod's discount curve.
• Automatic Cast XP & Event Bus (OnCustomMagicCast):
• Hooks into EntityEffectManager.OnCastReadySpell (via SkillEventTicker) to inspect every cast EntityEffectBundle.
• Automatically awards TallyOnCast uses to any bound custom magic skill and fires OnCustomMagicCast and OnCustomMagicCast:<SkillId> into SkillEventTriggerSystem.

2. Zero-Boilerplate Magic School & Effect Registration
• One-Call RegisterMagicSchool ModMessage:
• Registers a complete magic school in a single dictionary payload—combining RegisterSkill (automatically setting IsMagicSkill = true and defaulting GoverningStat = "Intelligence"), RegisterMagicEffect (EffectKeys, EffectKeyPrefixes, GroupNames, TallyOnCast, EnableCostDiscount), Skill Book metadata (BasicBookTitle, AdvancedBookTitle), and optional guild bindings (Guilds).
• Also provides a standalone RegisterMagicEffect ModMessage so addon mods can bind new EffectKeys, EffectKeyPrefixes, or GroupNames to an existing custom school at any time.
• Data-Driven Effect Factory (RegisterDeclarativeMagicEffect):
• Eliminates writing boilerplate BaseEntityEffect subclasses by registering configurable CustomDataDrivenMagicEffect templates directly into GameManager.Instance.EntityEffectBroker (which automatically populates the school's GroupName inside DaggerfallSpellMakerWindow).
• Easy Cost & Template Setup:
• CostPreset: Built-in cost curves ("Low", "Standard", "High", "Ultimate", "Utility") so modders don't have to hand-tune EffectCosts structs.
• BaseEffectKey Cloning: Copies MagnitudeCosts, DurationCosts, ChanceCosts, AllowedTargets, and AllowedElements from any existing vanilla IEntityEffect template (e.g., "Damage-Health", "Heal-Health", "Levitate") and rebinds it to the custom school.
• Built-In Archetype Library:
• Vitals: DamageHealth, HealHealth, DrainHealth (damages target and heals caster for a percentage of damage), DamageFatigue, RestoreFatigue, DamageMagicka, RestoreMagicka.
• Attributes & Skills: FortifyStat, DrainStat, FortifySkill, DrainSkill, FortifyCustomSkill, DrainCustomSkill.
• Control & Utility: PacifyTarget, DispelCustomEffects, TeleportRecall.
• "Custom" Callback Archetype: Invokes a modder-supplied Action<Dictionary<string, object>> on each MagicRound() with pre-resolved context (Caster, Target, EffectKey, SkillId, LiveSkill, PowerMultiplier, RolledMagnitude, RoundsRemaining, IsFirstRound, ElementType, TargetType), while CSF handles Spell Maker UI, saving throws, cost math, and XP.

3. Spellbook, Starting Spells & Guild Spell Merchant Helpers
• AutoCreateSpell & RegisterSchoolSpell / GrantSchoolSpells:
• Setting "AutoCreateSpell": true on RegisterDeclarativeMagicEffect (or calling "RegisterSchoolSpell") registers ready-to-cast EffectBundleSettings spell presets for the custom school.
• Starting Spells (GrantOnNewGame = true): Automatically adds a school's starter spells to PlayerEntity.AddSpell(...) during StartGameBehaviour.OnStartGame whenever the player selects that custom magic school as a Primary, Major, or Minor skill in Custom Class Creation.
• On-Demand & Level-Threshold Unlocking: Supports MinSkillToGrant automatic unlocks and a "GrantSchoolSpells" ModMessage for quests, trainers, or spell tomes.
• Guild Spell Merchant Integration (AddToGuildSpellMerchants):
• Optionally injects registered custom school spells into the Buy Spells picker at matching guilds (e.g., Mages Guild or Temples) so players can purchase custom school spells naturally in-game.

4. Runtime Scaling, Discovery & Console Testing
• Power & Cost Scaling Query (GetMagicSchoolScaling):
• Accepts SkillId (plus optional MinScale / MaxScale, default 0.5f to 1.5f) and returns LiveSkill, BaseSkill, PowerMultiplier, and CostMultiplier ((110 - LiveSkill) / 100f) for modders writing bespoke C# BaseEntityEffect subclasses.
• Runtime Discovery Queries (GetRegisteredMagicSchools & GetSchoolEffects):
• Lets third-party spell packs, UI mods, or quest generators query all registered custom magic schools and their bound EffectKeys dynamically.
• Standalone Console Test Command (csf_test_magic):
• Registers a self-contained test magic school (Chronomancy) with ready-to-cast spells (Temporal Bolt and Chrono Haste) in both the player's Spellbook and the Mages Guild Spell Maker so you can verify live cost discounts, Spell Maker sliders, casting XP, and skill scaling without needing any external mods.
Whenever you're ready to move from planning to implementation, I can:
• Generate the complete C# files (CustomMagicSchoolRegistry.cs, CustomDataDrivenMagicEffect.cs, CustomMagicSchoolSystem.cs, and updates to SendModMessage.cs, SkillEventTicker.cs, CustomSkillConsoleCommands.cs, CustomSkillFrameworkMod.cs, and CustomSkillFramework.dfmod.json)
• Update your Markdown documentation (README.md, FEATURES.md, RegisteringSkillsGuide.md, CONSOLE_COMMANDS.md, REGRESSION_TESTS.md) to cover all new magic school APIs




• stom Magic School Helper APIs: Add optional helper support for custom magic schools (such as automatic magicka cost discount/refund scaling based on GetLiveSkillLevel, custom BaseEntityEffect cast tracking, and optional Spell Maker school integration).
	1. A built-in OnCustomEffectCast / spell-school magicka refund helper (or FormulaHelper.CalculateCasterSpellCost integration) so custom BaseEntityEffect spells automatically get vanilla-style magicka cost discounts as GetLiveSkillLevel increases.
	2. A CustomSchoolSpellMaker hook if modders want custom schools to appear as selectable school filters in the Mages Guild Spell Maker without piggybacking one of the 6 vanilla DFCareer.MagicSkills categories.
	Summary Checklist Before Implementation
	Component	Planned File / Location
	Registry & Models	Magic/CustomMagicSchoolRegistry.cs (stores school bindings, declarative effect configs, and preset spells)
	Data-Driven Effect Template	Magic/CustomDataDrivenMagicEffect.cs (BaseEntityEffect subclass for declarative archetypes)
	Cost Override & Cast Hook	Magic/CustomMagicSchoolSystem.cs (lazy FormulaHelper override with delegate chaining + proxy fallback, StartGame starting spells, and OnCastReadySpell XP hook)
	ModMessage & Console Wiring	Core/SendModMessage.cs, Events/SkillEventTicker.cs, Debug/CustomSkillConsoleCommands.cs (csf_test_magic), CustomSkillFrameworkMod.cs, CustomSkillFramework.dfmod.json
	
Summary of the 3 Spells in csf_test_magic (Chronomancy)
Spell Name	EffectKey	Archetype	Target Type	What It Tests
Temporal Bolt	TestMod.Chronomancy.TemporalBolt	DamageHealth	SingleTargetAtRange	Ranged projectile casting, spell point cost discount scaling, and on-cast XP tally.
Chrono Haste	TestMod.Chronomancy.ChronoHaste	FortifyStat (Speed)	CasterOnly	Self-cast duration buff, HUD active spell icon, and Spell Maker magnitude/duration sliders.
Time Stop	TestMod.Chronomancy.TimeStop	"Custom" callback	AreaAroundCaster	Custom callback archetype, GetMagicSchoolScaling power/radius scaling, AoE targeting, and round-by-round enemy stasis/cleanup.



1. Custom Magic School Framework (CustomMagicSchoolFramework / Magic School Helper APIs) (From last night's session)
• One-Call Registration: Register custom magic schools via a single ModMessage call without boilerplate repetition across multiple schools.
• Custom Magic Effects & Archetypes: Allow modders to register custom magic effects outside the vanilla set using declarative archetypes (Damage, Heal, Fortify, Drain), cost preset templates, and callback delegates for custom logic (such as a Chronomancy time-freeze test effect).
• Spell Creation & Binding: Enable adding custom spells bound to either a vanilla or custom school (with a fallback default).
• Automatic Integration: Auto-register spells into the Spell Maker, generate spellbooks, and wire into guild merchants.
• Standalone Test API: Provide a standalone magic school API/test setup to verify base features without conflicts (e.g., separate from Necromancy).
