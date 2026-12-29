# Useful Console Commands (UCC) — Complete Command Reference

> **Note on Case Sensitivity:** Most UCC arguments are matched lowercase internally (e.g., `strength`, `daedric`, `female`, `highelf`), whereas `openshop` custom-material queries added by **CustomSkillFramework (CSF)** are case-insensitive.

---

## 1. `openshop` — Magical Shop Shelf Generator
Opens a free shop window (`UCCShopWindow`) populated with items based on up to 4 modifier arguments.

```text
openshop [category/shop] [modifier2] [gender] [race]
```

### A. Shop Type Modes (Randomized Loot Table Shelves)
Pass a shop type alone or with a quality level (`1`–`20`):

| Command | Shop Loot Table | Optional Quality (`1`–`20`) |
|---|---|---|
| `openshop` | Random shop type, random quality (`1`–`20`) | — |
| `openshop alchemist` / `alch` | Alchemist (ingredients, gems, potion recipes) | `openshop alchemist 15` |
| `openshop armorer` / `armorsmith` | Armorer (armor & weapons) | `openshop armorer 15` |
| `openshop bookseller` / `bookshop` | Bookseller (random books) | `openshop bookseller 10` |
| `openshop clothingstore` / `clothier` / `tailor` | Clothing Store (gender-matched clothing) | `openshop tailor 12` |
| `openshop furniturestore` | Furniture Store (empty in vanilla loot table) | `openshop furniturestore 10` |
| `openshop gemstore` / `jeweler` | Gem Store (gems & jewelry) | `openshop jeweler 18` |
| `openshop generalstore` / `general` | General Store (books, clothing, horses/carts, jewelry, weapons, misc) | `openshop general 10` |
| `openshop pawnshop` / `pawn` | Pawn Shop (broad mixed inventory & paintings) | `openshop pawn 20` |
| `openshop weaponsmith` | Weapon Smith (weapons & armor) | `openshop weaponsmith 20` |

### B. Full Category & Material Catalogs

#### Armor (`openshop armor [material] [gender] [race]`)
* **`openshop armor`**: Spawns **every armor piece** across **all 12 vanilla materials** (`Leather` through `Daedric`) and all valid silhouettes, **plus** full sets of every shop-eligible **CustomSkillFramework (CSF)** custom material (e.g., `Glass`).
* **`openshop armor <material>`**: Filters to a single material:
  * **Vanilla Materials:** `leather`, `chain` (`chainmail`), `iron`, `steel`, `silver`, `elven`, `dwarven` (`dwarf`), `mithril` (`mith`), `adamantium` (`adam`), `ebony`, `orcish` (`orc`), `daedric` (`dae`).
  * **Custom CSF Materials** *(via `CustomMaterialUccShopCompat`)*: Any registered CSF material ID or display name (e.g., `openshop armor glass`, `openshop armor GlassMaterialMod.Glass`).
* **Optional `[gender]` & `[race]` Overrides** *(vanilla materials)*:
  * **Gender:** `male`, `man`, `m`, `0` | `female`, `woman`, `f`, `w`, `1` (defaults to current player gender).
  * **Race:** `breton` (`bret`, `manmeri`), `redguard` (`red-guard`, `rg`, `yokudans`), `nord`, `darkelf` (`dark-elf`, `de`, `dunmer`), `highelf` (`high-elf`, `he`, `altmer`), `woodelf` (`wood-elf`, `we`, `bosmer`), `khajiit` (`kha`, `cat`, `cats`), `argonian` (`saxhleel`, `arg`, `lizard`, `lizards`, `reptilian`, `reptile`).
  * **Example:** `openshop armor mithril female highelf`

#### Weapons (`openshop weapons [material]`)
* **`openshop weapons`**: Spawns **every non-arrow weapon** across **all 10 vanilla materials** (`Iron` through `Daedric`), **plus** full sets of every shop-eligible **CSF** custom material.
* **`openshop weapons <material>`**: Filters to a single vanilla material (`iron`..`daedric` / `dae`) or registered **CSF** material (`openshop weapons glass`).

#### Shorthand Custom Material Query *(CSF Extension)*
* **`openshop <custom_material>`** (e.g., `openshop glass`): Spawns **both** the complete armor set and complete weapon set for that custom material.

#### Clothing (`openshop clothing [dye] [gender] [race]`)
* **`openshop clothing`**: All clothing for your current gender & race across all 10 vanilla clothing dyes.
* **`openshop clothing <dye> [gender] [race]`**:
  * **Dyes:** `blue` (`b`), `grey` (`gray`), `red` (`r`), `darkbrown` (`db`), `purple` (`purp`, `p`), `lightbrown` (`brown`, `lb`), `white` (`w`), `aquamarine` (`teal`, `aqua`, `a`), `yellow` (`yell`, `y`), `green` (`gre`, `g`).
  * **Example:** `openshop clothing purple female darkelf`

#### Other Specialized Catalogs
* **`openshop artifacts`**: All **23 vanilla Daedric & legendary artifacts** (`Masque_of_Clavicus` through `Ebony_Blade`).
* **`openshop religious`**: All religious items.
* **`openshop gems`**: All gems.
* **`openshop jewelry`**: All jewelry items.
* **`openshop ingredients [count]`**: All alchemy ingredients (`count` defaults to `1`; e.g., `openshop ingredients 8` gives 8 of each).
* **`openshop consumables`** *(aliases: `consume`, `consumes`, `consumable`)*: 500 arrows, empty soul trap, torches/oil (if enabled), 500 bandages (if RoleplayRealism bandaging is enabled), repair tools (if RepairTools is active), wagon parts (if Realistic Wagon is active), rations/waterskins (if Climates & Calories is active), and stacks of 500 of every potion recipe.
* **`openshop modded`** *(aliases: `mod`, `mods`, `moddeditems`, `moditems`)*: All custom items registered via `ItemHelper` by third-party mods.
---

## 2. Character Stats, Skills & Appearance Commands

### `setattrib` — Set Permanent Attribute (`1`–`1000`)
```text
setattrib [attribute] [value]
```
* **Attributes:**
  * `0`: `strength`, `str`
  * `1`: `intelligence`, `int`
  * `2`: `willpower`, `wil`, `will`
  * `3`: `agility`, `agi`
  * `4`: `endurance`, `end`
  * `5`: `personality`, `per`
  * `6`: `speed`, `spe`
  * `7`: `luck`, `luc`
  * `all`: Sets all 8 attributes simultaneously
* **Examples:** `setattrib strength 75`, `setattrib 4 95`, `setattrib all 60`

### `setskill` — Set Permanent Skill (`1`–`1000`) or Add XP Tallies
```text
setskill [skill] [value] [xp]
```
* Without `xp`, sets the skill's permanent value (`1`–`1000`). With `xp`, adds `[value]` skill usage tallies (`TallySkill`).
* **Skills (`0`–`34` or `all`):**
  * `0`: `medical`, `med`, `medic`, `doctor`, `first-aid`
  * `1`: `etiquette`, `eti`, `posh`
  * `2`: `streetwise`, `str`, `sw`
  * `3`: `jumping`, `jum`, `jump`
  * `4`: `orcish`, `orc`
  * `5`: `harpy`, `har`, `harp`
  * `6`: `giantish`, `gia`, `giant`
  * `7`: `dragonish`, `dra`, `dragon`
  * `8`: `nymph`, `nym`
  * `9`: `daedric`, `dae`, `demon`
  * `10`: `spriggan`, `spr`, `tree`
  * `11`: `centaurian`, `cen`, `cent`
  * `12`: `impish`, `imp`
  * `13`: `lockpicking`, `loc`, `lockpick`, `lp`, `lock-picking`, `lock-pick`, `pick-lock`
  * `14`: `mercantile`, `mer`, `merchant`, `haggle`, `barter`
  * `15`: `pickpocket`, `pic`, `pick-pocket`, `pp`, `pocket`, `pocket-pick`, `pickpocketing`, `pick-pocketing`
  * `16`: `stealth`, `ste`, `sneak`, `sneaking`
  * `17`: `swimming`, `swi`, `swim`
  * `18`: `climbing`, `cli`, `climb`
  * `19`: `backstabbing`, `bac`, `bs`, `back`, `backstab`, `back-stab`, `back-stabbing`, `ambush`
  * `20`: `dodging`, `dod`, `dodge`, `avoid`, `avoidance`
  * `21`: `running`, `run`, `sprint`, `sprinting`, `runner`, `sonic`
  * `22`: `destruction`, `des`, `destro`, `destruct`, `black`
  * `23`: `restoration`, `res`, `resto`, `restro`, `restore`, `healing`, `white`
  * `24`: `illusion`, `ill`, `trickery`, `mesmer`
  * `25`: `alteration`, `alt`, `alter`
  * `26`: `thaumaturgy`, `tha`, `thaum`
  * `27`: `mysticism`, `mys`, `myst`, `mystic`
  * `28`: `shortblade`, `sho`, `short`, `sb`, `short-blade`, `daggers`, `knives`, `knifefighting`, `knife-fighting`
  * `29`: `longblade`, `lon`, `long`, `lb`, `long-blade`, `longsword`, `long-sword`
  * `30`: `handtohand`, `han`, `h2h`, `hand-to-hand`, `htoh`, `fist`, `fistfighting`, `fist-fighting`, `martialarts`, `martial-arts`, `pugilism`, `brawl`, `boxer`, `boxing`
  * `31`: `axe`, `axes`
  * `32`: `bluntweapon`, `blu`, `blunt`, `mace`, `maces`, `staves`, `maul`, `flail`, `bluntweapons`, `blunt-weapon`, `blunt-weapons`
  * `33`: `archery`, `arc`, `archer`, `arrow`, `arrows`, `marks`, `marksman`, `marksmanship`, `bow`, `bows`
  * `34`: `criticalstrike`, `cri`, `crit`, `crits`, `cs`, `critical-strike`, `criticalstrikes`, `critical-strikes`, `critical`, `criticalhit`, `critical-hit`, `criticalhits`, `critical-hits`, `critstrike`, `crithit`
  * `all`: Sets all 35 vanilla skills to `[value]`
* **Examples:** `setskill bluntweapon 75`, `setskill swimming 200 xp`, `setskill all 60`

### `changegender` — Switch Character Gender
```text
changegender [male|female]
```
* **Male aliases:** `male`, `man`, `m`, `0`
* **Female aliases:** `female`, `woman`, `f`, `w`, `1`

### `changerace` — Switch Character Race
```text
changerace [race]
```
* **Races:** `breton` (`bret`, `manmeri`), `redguard` (`red-guard`, `rg`, `yokudans`), `nord`, `darkelf` (`dark-elf`, `de`, `dunmer`), `highelf` (`high-elf`, `he`, `altmer`), `woodelf` (`wood-elf`, `we`, `bosmer`), `khajiit` (`kha`, `cat`, `cats`), `argonian` (`saxhleel`, `arg`, `lizard`, `lizards`, `reptilian`, `reptile`)

### `changeface` — Switch Portrait Face Index (`0`–`9`)
```text
changeface [0-9]
```
---

## 3. Inventory, World, Movement & Quest Utilities

| Command | Syntax | Description |
|---|---|---|
| **`emptyinventory`** | `emptyinventory [modifier]` | **No args:** Removes non-essential items while keeping quest items, light sources, horse, wagon, letters of credit, and spellbook. **`all` / `clear` / `everything` / `completely`:** Clears everything including gold and light source. **`wagon` / `cart`:** Clears wagon inventory. **`gear` / `equip` / `keepgear` / `keepequip`:** Removes all unequipped items while preserving equipped gear and spellbook. |
| **`infinitetorch`** | `infinitetorch` | Adds a custom `"Infinite Torch"` (`999,999` condition) to your inventory. |
| **`clearcorpses`** | `clearcorpses [all]` | **No args:** Destroys all enemy corpses (`CorpseMarker`) in the scene. **`all` / `everything`:** Also destroys random treasure piles and dropped loot piles. |
| **`letmesleep`** | `letmesleep` | Kills nearby hostile enemies (`<= 12m` or spotting the player) that block resting. |
| **`fastflying`** | `fastflying [speed]` | Toggles noclip + levitation (`speed >= 4.0`, defaults to `100.0`; resets to `4.0` when toggled off). |
| **`clearmagic`** | `clearmagic` | Removes all active spell effect bundles from the player. |
| **`viewnpcrep`** | `viewnpcrep` | Displays your current faction reputation with the last-clicked NPC. |
| **`questtasks`** | `questtasks` | Opens a UI picker of active quests and lets you toggle individual quest task flags (`Headless`, `Standard`, `PersistUntil`, `Variable`, `GlobalVarLink`) on/off. |
