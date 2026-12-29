using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    /// <summary>
    /// Compatibility bridge for <c>Daggerfall Enemy Expansion</c> (<c>DEX</c> /
    /// <c>DaggerfallBestiaryProject</c>, <c>GUID: 76557441-7025-402e-a145-e3e1a28a093d</c>).
    /// Maps DEX's 35 custom monster IDs (<c>256..290</c>) and 15 custom enemy classes (<c>384..398</c>)
    /// to <see cref="DFCareer.EnemyGroups"/>, <see cref="MonsterGroupNames"/> (for Auto-Pacify),
    /// and canonical display names.
    /// </summary>
    /// <remarks>
    /// <code>
    /// +-----+------------------------+------------------+-------------+--------------+-------------------------------------------+
    /// | ID  | Name                   | Career           | EnemyGroup  | PacifyGroup  | Special DEX Mechanics / Notes             |
    /// +-----+------------------------+------------------+-------------+--------------+-------------------------------------------+
    /// | 256 | Goblin                 | Goblin           | Humanoid    | Monsters     | Affinity=Darkness, Language=Orcish        |
    /// | 257 | Homunculus             | Homunculus       | Humanoid    | Fey          | CastsMagic, SeesInvis, MinMetal=Dwarven   |
    /// | 258 | Lizard Man             | Lizardman        | Humanoid    | Monsters     | OnHit=3 (Spider Touch Paralysis)          |
    /// | 259 | Lizard Warrior         | Lizardman        | Humanoid    | Monsters     | OnHit=3 (Spider Touch Paralysis)          |
    /// | 260 | Bat                    | GiantBat         | Animals     | Animals      | OnHit=2 (Disease)                         |
    /// | 261 | Medusa                 | Medusa           | Humanoid    | Monsters     | CastsMagic, MinMetal=Dwarven              |
    /// | 262 | Wolf                   | Wolf             | Animals     | Animals      | SeesInvis                                 |
    /// | 263 | Snow Wolf              | SnowWolf         | Animals     | Animals      | CastsMagic, SeesInvis                     |
    /// | 264 | Hell Hound             | HellHound        | Daedra      | Daedra       | CastsMagic, SeesInvis, MinMetal=Silver    |
    /// | 265 | Grotesque              | Grotesque        | Humanoid    | Monsters     | MinMetal=Silver                           |
    /// | 266 | Skeletal Soldier       | SkeletalWarrior  | Undead      | Undead       | isSkeletal=true (non-edged /2, Silver *2) |
    /// | 267 | Dog                    | Dog              | Animals     | Animals      | SeesInvis                                 |
    /// | 268 | Nymph                  | Nymph            | Humanoid    | Fey          | MinMetal=Silver, OnHit=5 (FatigueDrain)   |
    /// | 269 | Minotaur               | Minotaur         | Humanoid    | Monsters     | Multi-attack                              |
    /// | 270 | Iron Golem             | IronGolem        | None        | Atronachs    | Construct (blank Group in DEX CSV)        |
    /// | 271 | Blood Spider           | BloodSpider      | Animals     | Animals      | OnHit=10 (BloodSpiderSuck spell 500)      |
    /// | 272 | Troll                  | Troll            | Humanoid    | Monsters     | MinMetal=Silver, BestiaryTrollCorpseEntity|
    /// | 273 | Gloom Wraith           | Wraith           | Undead      | Undead       | Spectral, MinMetal=Mithril, OnHit=11      |
    /// | 274 | Faded Ghost            | Ghost            | Undead      | Undead       | Spectral, MinMetal=Silver                 |
    /// | 275 | Vengeful King Lysandus | KingLysandus     | Undead      | Undead       | Spectral Boss (Lvl 26), MinMetal=Ebony    |
    /// | 276 | Fire Daemon            | FireDaemon       | Daedra      | Daedra       | CastsMagic, MinMetal=Mithril, OnHit=12    |
    /// | 277 | Ghoul                  | Ghoul            | Undead      | Undead       | OnHit=7 (Disease)                         |
    /// | 278 | Boar                   | Boar             | Animals     | Animals      | Multi-attack                              |
    /// | 279 | Land Dreugh            | LandDreugh       | Humanoid    | Monsters     | Multi-attack                              |
    /// | 280 | Mountain Lion          | MountainLion     | Animals     | Animals      | Multi-attack                              |
    /// | 281 | Mudcrab                | Mudcrab          | Animals     | Animals      | Aquatic                                   |
    /// | 282 | Ogre                   | Ogre             | Humanoid    | Monsters     | Multi-attack                              |
    /// | 283 | Will-o'-wisp           | Wisp             | None        | Fey          | Spectral, OnHit=13 (WispDrain spell 502)  |
    /// | 284 | Ice Golem              | IceGolem         | None        | Atronachs    | Construct (blank Group in DEX CSV)        |
    /// | 285 | Dremora Churl          | Dremora          | Daedra      | Daedra       | CastsMagic, SeesInvis, MinMetal=Silver    |
    /// | 286 | Stone Golem            | StoneGolem       | None        | Atronachs    | Construct (blank Group in DEX CSV)        |
    /// | 287 | Dire Ghoul             | DireGhoul        | Undead      | Undead       | OnHit=7 (Disease)                         |
    /// | 288 | Scamp                  | Scamp            | Daedra      | Daedra       | CastsMagic, SeesInvis, MinMetal=Silver    |
    /// | 289 | Centurion Sphere       | DwarvenSphere    | None        | Atronachs    | Dwarven Construct (NoBlood)               |
    /// | 290 | Steam Centurion        | DwarvenSteam     | None        | Atronachs    | Dwarven Construct (NoBlood)               |
    /// +-----+------------------------+------------------+-------------+--------------+-------------------------------------------+
    /// | 384..398: Custom Enemy Classes (EntityTypes.EnemyClass -> EnemyGroup=Humanoid, PacifyGroup=None)         |
    /// | 384 Druid, 385 Guard, 386 Knight Rider, 387 Rogue Rider, 388 Necromancer Acolyte, 389 Rogue Druid,      |
    /// | 390 Bounty Hunter, 391 Royal Knight, 392 Thief Rider, 393 Necromancer Glaivier,                         |
    /// | 394 Necromancer Assassin, 395 Dark Slayer, 396 Witch Defender, 397 Spellsword Rider, 398 Archer Rider   |
    /// +---------------------------------------------------------------------------------------------------------+
    /// </code>
    /// </remarks>
    /// <seealso cref="EntityTargetClassificationHelper"/>
    /// <seealso cref="Suite09_DaggerfallEnemyExpansionCompatTests"/>
    internal static class DaggerfallEnemyExpansionCompat
    {
        internal const int DEX_MONSTER_ID_MIN = 256;
        internal const int DEX_MONSTER_ID_MAX = 290;
        internal const int DEX_CLASS_ID_MIN = 384;
        internal const int DEX_CLASS_ID_MAX = 398;
        internal const int DEX_ID_SKELETAL_SOLDIER = 266;
        internal const int DEX_ID_TROLL = 272;

        internal struct DexEnemySpec
        {
            public readonly int MobileId;
            public readonly string DisplayName;
            public readonly DFCareer.EnemyGroups EnemyGroup;
            public readonly string MonsterGroupName;

            public DexEnemySpec(int mobileId, string displayName, DFCareer.EnemyGroups enemyGroup, string monsterGroupName)
            {
                MobileId = mobileId;
                DisplayName = displayName;
                EnemyGroup = enemyGroup;
                MonsterGroupName = monsterGroupName;
            }
        }

        private static readonly Dictionary<int, DexEnemySpec> dexEnemySpecs = BuildDexEnemySpecTable();
        private static bool detectionAttempted;
        private static Mod dexMod;
        private static bool? overrideInstalled;

        /// <summary>Gets whether <c>Daggerfall Enemy Expansion</c> is active (or overridden in tests).</summary>
        internal static bool IsActive
        {
            get
            {
                if (overrideInstalled.HasValue)
                    return overrideInstalled.Value;

                EnsureDetected();
                return dexMod != null && dexMod.Enabled;
            }
        }

        /// <summary>Exposes all registered DEX enemy specifications for validation and test matrices.</summary>
        internal static IReadOnlyDictionary<int, DexEnemySpec> EnemySpecs => dexEnemySpecs;

        /// <summary>Returns whether <paramref name="mobileId"/> is a known DEX custom monster or class ID.</summary>
        internal static bool IsDexCustomEnemyId(int mobileId)
        {
            return dexEnemySpecs.ContainsKey(mobileId);
        }

        /// <summary>Returns whether <paramref name="mobileId"/> is DEX's <c>Skeletal Soldier</c> (<c>266</c>).</summary>
        internal static bool IsSkeletalSoldier(int mobileId)
        {
            return mobileId == DEX_ID_SKELETAL_SOLDIER;
        }

        /// <summary>
        /// Resolves the <see cref="DFCareer.EnemyGroups"/> defined in DEX's <c>MonsterBase.mdb.csv</c>
        /// / <c>ClassBase.mdb.csv</c> for <paramref name="mobileId"/>.
        /// </summary>
        internal static bool TryResolveDexEnemyGroup(int mobileId, out DFCareer.EnemyGroups group)
        {
            if (IsActive && dexEnemySpecs.TryGetValue(mobileId, out DexEnemySpec spec))
            {
                group = spec.EnemyGroup;
                return true;
            }

            group = DFCareer.EnemyGroups.None;
            return false;
        }

        /// <summary>
        /// Resolves the canonical <see cref="MonsterGroupNames"/> string for Auto-Pacify rules
        /// targeting DEX custom monsters (<c>256..290</c>).
        /// </summary>
        internal static bool TryResolveDexMonsterGroupName(int mobileId, out string monsterGroupName)
        {
            if (IsActive && dexEnemySpecs.TryGetValue(mobileId, out DexEnemySpec spec) &&
                !string.IsNullOrEmpty(spec.MonsterGroupName))
            {
                monsterGroupName = spec.MonsterGroupName;
                return true;
            }

            monsterGroupName = string.Empty;
            return false;
        }

        /// <summary>
        /// Resolves the fallback display name for <paramref name="mobileId"/> from DEX's database tables.
        /// </summary>
        internal static bool TryResolveDexEnemyName(int mobileId, out string displayName)
        {
            if (IsActive && dexEnemySpecs.TryGetValue(mobileId, out DexEnemySpec spec) &&
                !string.IsNullOrEmpty(spec.DisplayName))
            {
                displayName = spec.DisplayName;
                return true;
            }

            displayName = null;
            return false;
        }

        /// <summary>Configures deterministic DEX active state for automated regression tests.</summary>
        internal static void SetSelfTestOverrides(bool? installed)
        {
            overrideInstalled = installed;
        }

        /// <summary>Clears all self-test overrides so normal runtime detection resumes.</summary>
        internal static void ClearSelfTestOverrides()
        {
            overrideInstalled = null;
        }

        private static void EnsureDetected()
        {
            if (detectionAttempted)
                return;

            detectionAttempted = true;
            dexMod = ModCompatHelper.FindEnabledMod(
                ModCompatKeys.GUID_DAGGERFALL_ENEMY_EXPANSION,
                ModCompatKeys.MOD_DAGGERFALL_ENEMY_EXPANSION);
        }

        private static Dictionary<int, DexEnemySpec> BuildDexEnemySpecTable()
        {
            var table = new Dictionary<int, DexEnemySpec>(52);
            void Add(int id, string name, DFCareer.EnemyGroups group, string pacifyGroup)
                => table[id] = new DexEnemySpec(id, name, group, pacifyGroup);

            // 35 Custom Monsters (MonsterBase.mdb.csv: 256..290)
            Add(256, "Goblin", DFCareer.EnemyGroups.Humanoid, MonsterGroupNames.MONSTERS);
            Add(257, "Homunculus", DFCareer.EnemyGroups.Humanoid, MonsterGroupNames.FEY);
            Add(258, "Lizard Man", DFCareer.EnemyGroups.Humanoid, MonsterGroupNames.MONSTERS);
            Add(259, "Lizard Warrior", DFCareer.EnemyGroups.Humanoid, MonsterGroupNames.MONSTERS);
            Add(260, "Bat", DFCareer.EnemyGroups.Animals, MonsterGroupNames.ANIMALS);
            Add(261, "Medusa", DFCareer.EnemyGroups.Humanoid, MonsterGroupNames.MONSTERS);
            Add(262, "Wolf", DFCareer.EnemyGroups.Animals, MonsterGroupNames.ANIMALS);
            Add(263, "Snow Wolf", DFCareer.EnemyGroups.Animals, MonsterGroupNames.ANIMALS);
            Add(264, "Hell Hound", DFCareer.EnemyGroups.Daedra, MonsterGroupNames.DAEDRA);
            Add(265, "Grotesque", DFCareer.EnemyGroups.Humanoid, MonsterGroupNames.MONSTERS);
            Add(266, "Skeletal Soldier", DFCareer.EnemyGroups.Undead, MonsterGroupNames.UNDEAD);
            Add(267, "Dog", DFCareer.EnemyGroups.Animals, MonsterGroupNames.ANIMALS);
            Add(268, "Nymph", DFCareer.EnemyGroups.Humanoid, MonsterGroupNames.FEY);
            Add(269, "Minotaur", DFCareer.EnemyGroups.Humanoid, MonsterGroupNames.MONSTERS);
            Add(270, "Iron Golem", DFCareer.EnemyGroups.None, MonsterGroupNames.ATRONACHS);
            Add(271, "Blood Spider", DFCareer.EnemyGroups.Animals, MonsterGroupNames.ANIMALS);
            Add(272, "Troll", DFCareer.EnemyGroups.Humanoid, MonsterGroupNames.MONSTERS);
            Add(273, "Gloom Wraith", DFCareer.EnemyGroups.Undead, MonsterGroupNames.UNDEAD);
            Add(274, "Faded Ghost", DFCareer.EnemyGroups.Undead, MonsterGroupNames.UNDEAD);
            Add(275, "Vengeful King Lysandus", DFCareer.EnemyGroups.Undead, MonsterGroupNames.UNDEAD);
            Add(276, "Fire Daemon", DFCareer.EnemyGroups.Daedra, MonsterGroupNames.DAEDRA);
            Add(277, "Ghoul", DFCareer.EnemyGroups.Undead, MonsterGroupNames.UNDEAD);
            Add(278, "Boar", DFCareer.EnemyGroups.Animals, MonsterGroupNames.ANIMALS);
            Add(279, "Land Dreugh", DFCareer.EnemyGroups.Humanoid, MonsterGroupNames.MONSTERS);
            Add(280, "Mountain Lion", DFCareer.EnemyGroups.Animals, MonsterGroupNames.ANIMALS);
            Add(281, "Mudcrab", DFCareer.EnemyGroups.Animals, MonsterGroupNames.ANIMALS);
            Add(282, "Ogre", DFCareer.EnemyGroups.Humanoid, MonsterGroupNames.MONSTERS);
            Add(283, "Will-o'-wisp", DFCareer.EnemyGroups.None, MonsterGroupNames.FEY);
            Add(284, "Ice Golem", DFCareer.EnemyGroups.None, MonsterGroupNames.ATRONACHS);
            Add(285, "Dremora Churl", DFCareer.EnemyGroups.Daedra, MonsterGroupNames.DAEDRA);
            Add(286, "Stone Golem", DFCareer.EnemyGroups.None, MonsterGroupNames.ATRONACHS);
            Add(287, "Dire Ghoul", DFCareer.EnemyGroups.Undead, MonsterGroupNames.UNDEAD);
            Add(288, "Scamp", DFCareer.EnemyGroups.Daedra, MonsterGroupNames.DAEDRA);
            Add(289, "Centurion Sphere", DFCareer.EnemyGroups.None, MonsterGroupNames.ATRONACHS);
            Add(290, "Steam Centurion", DFCareer.EnemyGroups.None, MonsterGroupNames.ATRONACHS);

            // 15 Custom Classes (ClassBase.mdb.csv: 384..398)
            Add(384, "Druid", DFCareer.EnemyGroups.Humanoid, string.Empty);
            Add(385, "Guard", DFCareer.EnemyGroups.Humanoid, string.Empty);
            Add(386, "Knight Rider", DFCareer.EnemyGroups.Humanoid, string.Empty);
            Add(387, "Rogue Rider", DFCareer.EnemyGroups.Humanoid, string.Empty);
            Add(388, "Necromancer Acolyte", DFCareer.EnemyGroups.Humanoid, string.Empty);
            Add(389, "Rogue Druid", DFCareer.EnemyGroups.Humanoid, string.Empty);
            Add(390, "Bounty Hunter", DFCareer.EnemyGroups.Humanoid, string.Empty);
            Add(391, "Royal Knight", DFCareer.EnemyGroups.Humanoid, string.Empty);
            Add(392, "Thief Rider", DFCareer.EnemyGroups.Humanoid, string.Empty);
            Add(393, "Necromancer Glaivier", DFCareer.EnemyGroups.Humanoid, string.Empty);
            Add(394, "Necromancer Assassin", DFCareer.EnemyGroups.Humanoid, string.Empty);
            Add(395, "Dark Slayer", DFCareer.EnemyGroups.Humanoid, string.Empty);
            Add(396, "Witch Defender", DFCareer.EnemyGroups.Humanoid, string.Empty);
            Add(397, "Spellsword Rider", DFCareer.EnemyGroups.Humanoid, string.Empty);
            Add(398, "Archer Rider", DFCareer.EnemyGroups.Humanoid, string.Empty);
            return table;
        }
    }
}