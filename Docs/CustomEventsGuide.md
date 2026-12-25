# CustomSkillFramework (v1.3) — Custom Mod Events & Extensibility Guide

While `CustomSkillFramework` provides **over 190 built-in gameplay event keys** out-of-the-box, its event engine is designed as an **open pub/sub bus**.
 Any third-party Daggerfall Unity mod can emit its own custom event keys via `ModManager.Instance.SendModMessage(...)` with **zero `.dll` dependencies**—allowing custom skills, **vanilla Daggerfall skills**, and **hidden skill unlock conditions** to react to mechanics that do not exist in vanilla Daggerfall.

---

## 1. How Custom Events Work

1. **Subscribe:** A custom skill or vanilla Daggerfall skill binds to one or more `EventKey` strings via `RegisterSkill` (`Triggers`), `RegisterTrigger`, or `RegisterVanillaTrigger`—or a hidden skill listens for them via `UnlockEventKey`, `UnlockEventKeys`, or `UnlockConditionGroups`.
2. **Emit:** Whenever your mod's mechanic occurs, call `SendModMessage("CustomSkillFramework", "FireEvent", ...)`.
3. **Evaluate & Award:** `CustomSkillFramework` evaluates every custom skill and vanilla skill subscribed to that `EventKey` using:

$$\text{Uses Awarded} = \text{FlatAmount} + \text{Round}(\text{incomingAmount} \times \text{Multiplier})$$

   It also checks whether any locked/hidden skills (`StartHidden = true`) use that `EventKey` as an unlock condition and unlocks them automatically once satisfied.

---

## 2. Naming Conventions & Cross-Mod Interoperability

* **Namespace Your Custom Keys:** Prefix custom event keys with your mod's name (e.g., `"SmithingMod.ItemForged"`, `"CampfireMod.TentPitched"`, `"BardMod.SongPerformed"`) so they never collide with built-in keys (`On...`) or other mods.
* **Cross-Mod Synergy:** Because event keys are plain strings, **Mod B** can subscribe its custom skill (or a vanilla skill) to **Mod A's** custom event key without either mod referencing the other's assembly! For example, a *Survival* skill mod can listen for `"CampfireMod.CampfireLit"` if the player has a campfire mod installed, and simply ignore it if not.
* **Vanilla Skill Hooks (`RegisterVanillaTrigger`):** Mods can also bind custom event keys directly to vanilla `DFCareer.Skills` (such as `Stealth`, `Medical`, or `Mercantile`) using `RegisterVanillaTrigger`—and remove triggers dynamically at runtime with `UnregisterTrigger`, `UnregisterAllTriggersForSkill`, `UnregisterVanillaTrigger`, or `UnregisterAllTriggersForVanillaSkill`.
* **Hidden Skill Unlocks:** Custom event keys work seamlessly as unlock triggers for hidden skills (`StartHidden = true`), supporting single keys, OR lists (`UnlockEventKeys`), and multi-step AND condition groups (`UnlockConditionGroups` or `"EventA + EventB"`).

---

## 3. Code Examples by Gameplay Archetype

### A. Crafting, Gathering & Resource Nodes
Vanilla Daggerfall only includes potion mixing and item enchanting. Mods adding anvils, workbenches, mining nodes, or skinning can pass **item tier, gold value, or yield count** as `incomingAmount`:

```csharp
// 1. Register a Smithing skill listening for both custom forging and built-in repairs
var smithingPayload = new Dictionary<string, object>
{
    { "SkillId", "SmithingMod.Smithing" },
    { "DisplayName", "Smithing" },
    { "Description", "Ability to smelt ore and forge weapons and armor." },
    { "GoverningStat", "Strength" },
    {
        "Triggers", new List<Dictionary<string, object>>
        {
            // Scales XP by material tier (e.g., Iron=1, Steel=2, Mithril=5, Daedric=10)
            new Dictionary<string, object>
            {
                { "EventKey", "SmithingMod.ItemForged" },
                { "FlatAmount", 2 },
                { "Multiplier", 1.0f }
            },
            // Also gains passive XP from vanilla armorer repairs
            new Dictionary<string, object>
            {
                { "EventKey", "OnItemRepaired" },
                { "FlatAmount", 1 }
            }
        }
    }
};
ModManager.Instance.SendModMessage("CustomSkillFramework", "RegisterSkill", smithingPayload);

// 2. Fire the custom event when the player finishes forging an item
public static void OnItemForgedAtAnvil(short materialTier)
{
    ModManager.Instance.SendModMessage(
        "CustomSkillFramework",
        "FireEvent",
        new object[] { "SmithingMod.ItemForged", materialTier }
    );
}
```

---

### B. Granular Combat Overhauls (Blocks, Parries & Backstabs)
Built-in events cover weapon swings (`OnWeaponAttack`), hits (`OnWeaponHit`), and kills (`OnEnemyKilled*`). Combat mods can add tactical triggers:

```csharp
// Bind a Shield Mastery skill to a custom timed-block event
ModManager.Instance.SendModMessage("CustomSkillFramework", "RegisterTrigger", new Dictionary<string, object>
{
    { "SkillId", "CombatOverhaul.ShieldMastery" },
    { "EventKey", "CombatOverhaul.TimedBlock" },
    { "FlatAmount", 3 },
    { "Multiplier", 0.25f } // Optional: scale by blocked damage
});

// Emit when the player successfully parries or blocks a melee blow
public static void OnPlayerBlockedAttack(short damageBlocked)
{
    ModManager.Instance.SendModMessage(
        "CustomSkillFramework",
        "FireEvent",
        new object[] { "CombatOverhaul.TimedBlock", damageBlocked }
    );
}
```

---

### C. Survival, Needs & Campcraft
Survival mods (such as hunger/thirst/temperature systems) can award XP for pitching tents, lighting campfires, cooking meals, or purifying water:

```csharp
// Fire a simple flat event (defaults incomingAmount to 1)
ModManager.Instance.SendModMessage(
    "CustomSkillFramework",
    "FireEvent",
    "SurvivalMod.CampfireLit"
);

// Or pass nourishment/warmth restored as incomingAmount
ModManager.Instance.SendModMessage(
    "CustomSkillFramework",
    "FireEvent",
    new object[] { "SurvivalMod.MealCooked", (short)nutritionValue }
);
```

---

### D. Bardic Performance, Music & Tavern Games
Social and tavern mini-game mods can pass **gold tips earned** or **pot winnings** as `incomingAmount`:

```csharp
// Scale Bard XP by tips received from tavern patrons
ModManager.Instance.SendModMessage("CustomSkillFramework", "RegisterTrigger", new Dictionary<string, object>
{
    { "SkillId", "BardMod.Performance" },
    { "EventKey", "BardMod.TavernSongFinished" },
    { "FlatAmount", 2 },
    { "Multiplier", 0.1f } // +1 extra use per 10 gold tipped
});

public static void OnTavernPerformanceComplete(short goldTipsEarned)
{
    ModManager.Instance.SendModMessage(
        "CustomSkillFramework",
        "FireEvent",
        new object[] { "BardMod.TavernSongFinished", goldTipsEarned }
    );
}
```

---

### E. Necromancy, Wards & Specialized Magic (With Hidden Skill Unlocks)
Arcane mods can emit custom events for corpse raising, soul trapping, or rune placement—and even use them to unlock a hidden skill (`StartHidden = true`) upon first discovery:

```csharp
// Register Necromancy as a hidden skill unlocked by raising a corpse OR reading a forbidden tome
ModManager.Instance.SendModMessage("CustomSkillFramework", "RegisterSkill", new Dictionary<string, object>
{
    { "SkillId", "NecromancyMod.Necromancy" },
    { "DisplayName", "Necromancy" },
    { "GoverningStat", "Intelligence" },
    { "IsMagicSkill", true },
    { "StartHidden", true },
    { "UnlockEventKeys", new List<string> { "NecromancyMod.CorpseRaised", "NecromancyMod.GrimoireRead" } },
    { "UnlockMessage", "Dark knowledge awakens within you: %s unlocked!" },
    {
        "Triggers", new List<Dictionary<string, object>>
        {
            new Dictionary<string, object>
            {
                { "EventKey", "NecromancyMod.CorpseRaised" },
                { "FlatAmount", 3 },
                { "Multiplier", 0.5f }
            }
        }
    }
});

// Emit when the player raises a corpse (automatically unlocks Necromancy on first cast!)
ModManager.Instance.SendModMessage(
    "CustomSkillFramework",
    "FireEvent",
    new object[] { "NecromancyMod.CorpseRaised", (short)corpseLevel }
);
```

---

### F. Awarding XP to Vanilla Skills & Managing Dynamic Triggers
Mods can also route custom events to vanilla Daggerfall skills via `RegisterVanillaTrigger`, or bind/unbind triggers conditionally at runtime:

```csharp
// Award vanilla Stealth XP when a stealth mod detects a silent takedown
ModManager.Instance.SendModMessage("CustomSkillFramework", "RegisterVanillaTrigger", new Dictionary<string, object>
{
    { "VanillaSkill", "Stealth" }, // Accepts DFCareer.Skills enum, string name, or int
    { "EventKey", "StealthMod.SilentTakedown" },
    { "FlatAmount", 4 },
    { "Multiplier", 0.0f }
});

// Dynamically unbind a trigger later (e.g., when a stance or buff ends)
ModManager.Instance.SendModMessage(
    "CustomSkillFramework",
    "UnregisterTrigger",
    new object[] { "CombatOverhaul.ShieldMastery", "CombatOverhaul.TimedBlock" }
);

// Or unbind a vanilla skill trigger
ModManager.Instance.SendModMessage(
    "CustomSkillFramework",
    "UnregisterVanillaTrigger",
    new object[] { "Stealth", "StealthMod.SilentTakedown" }
);
```

---

## 4. Debugging Custom Events Live

To verify that your custom event keys are firing and matching your skill triggers in real time:

1. Open the Daggerfall Unity console (`~`).
2. Run **`csf_debug`** to turn on verbose `[TRACE]` logging.
3. Trigger your custom mechanic in-game and check the console / `Player.log` for:
   ```text
   [CustomSkillFramework][TRACE] Event fired: 'SmithingMod.ItemForged' (incomingAmount=3)
   [CustomSkillFramework][TRACE]   -> Trigger matched: SkillId='SmithingMod.Smithing' +5 uses
   ```
   *(If a vanilla skill trigger matched, it logs `-> Vanilla trigger matched: VanillaSkill='...' +N uses`; if a locked skill matched an unlock step, it logs `Unlock progress recorded...` or `Unlocked custom skill: '...'`.)*
4. Run **`csf_debug_ui`** to inspect your skill's live `Current Uses` and `Uses Needed` progress bar.
