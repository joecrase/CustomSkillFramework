using System;
using System.Collections;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Declarative test case for Combat HUD console mode toggling (<c>all</c>, <c>outgoing</c>,
    /// <c>incoming</c>, <c>formulas</c>, <c>off</c>, Section 11AA.1).
    /// </summary>
    internal struct HudConsoleModeCase
    {
        public string CommandArg;
        public bool ExpectOutgoing;
        public bool ExpectFormulas;
        public bool ExpectIncoming;

        public HudConsoleModeCase(string commandArg, bool expectOutgoing, bool expectFormulas, bool expectIncoming)
        {
            CommandArg = commandArg;
            ExpectOutgoing = expectOutgoing;
            ExpectFormulas = expectFormulas;
            ExpectIncoming = expectIncoming;
        }
    }

    /// <summary>
    /// Context object bundling player equipment snapshots and test monsters for
    /// <see cref="Suite11_MaterialCombatDefenseTests"/> so helper signatures stay below 7 parameters (<c>S107</c>).
    /// </summary>
    internal sealed class MaterialLoadoutContext
    {
        public PlayerEntity Player;
        public DaggerfallUnityItem OrigChest;
        public DaggerfallUnityItem OrigLegs;
        public EnemyEntity DummyDaedra;
        public EnemyEntity Skeleton;
    }

    /// <summary>
    /// Context struct for comparing a single custom armor variant against all vanilla armor materials
    /// in <see cref="Suite11_MaterialVisualsAndShopTests"/> (<c>S107 &lt;= 7</c>).
    /// </summary>
    internal struct ArmorVariantComparisonSpec
    {
        public Genders Gender;
        public Races Race;
        public Armor ArmorSlot;
        public int Variant;
        public UnityEngine.Texture2D CustomInvTex;
        public UnityEngine.Texture2D CustomDollTex;
    }

    /// <summary>
    /// Snapshot of <c>FormulaHelper.overrides</c> entries captured before Section 11AB mock overhaul
    /// spy checks and restored in <c>finally</c>.
    /// </summary>
    internal sealed class FormulaOverrideSnapshot
    {
        public IDictionary OverridesDict;
        public bool HadPrevHit;
        public object PrevHit;
        public bool HadPrevDmg;
        public object PrevDmg;
        public Func<DaggerfallEntity, DaggerfallEntity, int, int, DaggerfallUnityItem, int> SavedPrevDmgDel;
        public string SavedPrevDmgProv;
    }

    /// <summary>
    /// Centralized data-driven test tables and constants for Suite 11.
    /// </summary>
    internal static class Suite11_MaterialTablesAndContexts
    {
        internal const string HEX_TINT_SAVE_GLASS = "#38E0B8";

        internal static readonly Genders[] AllGenders =
        {
            Genders.Male,
            Genders.Female
        };

        internal static readonly Races[] AllRaces =
        {
            Races.Breton,
            Races.Redguard,
            Races.Nord,
            Races.DarkElf,
            Races.HighElf,
            Races.WoodElf,
            Races.Khajiit,
            Races.Argonian
        };

        internal static readonly HudConsoleModeCase[] HudConsoleModes =
        {
            new HudConsoleModeCase(CombatDomainKeys.ELEMENT_ALL, expectOutgoing: true, expectFormulas: true, expectIncoming: true),
            new HudConsoleModeCase("outgoing", expectOutgoing: true, expectFormulas: false, expectIncoming: false),
            new HudConsoleModeCase("incoming", expectOutgoing: false, expectFormulas: false, expectIncoming: true),
            new HudConsoleModeCase("formulas", expectOutgoing: false, expectFormulas: true, expectIncoming: false),
            new HudConsoleModeCase("off", expectOutgoing: false, expectFormulas: false, expectIncoming: false)
        };
    }
}
