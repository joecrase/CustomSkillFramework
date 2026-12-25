using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;

namespace CustomSkillFramework
{
    internal static class CombatDomainKeys
    {

        // Emitted Material Combat Events
        internal const string EVENT_ON_MATERIAL_HIT = "OnMaterialHit";
        internal const string EVENT_ON_MATERIAL_KILL = "OnMaterialKill";

        // Elements & Resistance Categories
        internal const string ELEMENT_FIRE = "Fire";
        internal const string ELEMENT_FROST = "Frost";
        internal const string ELEMENT_COLD = "Cold";
        internal const string ELEMENT_SHOCK = "Shock";
        internal const string ELEMENT_POISON = "Poison";
        internal const string ELEMENT_DISEASE = "Disease";
        internal const string ELEMENT_PARALYSIS = "Paralysis";
        internal const string ELEMENT_MAGIC = "Magic";
        internal const string ELEMENT_ELEMENTAL = "Elemental";
        internal const string ELEMENT_ALL = "All";

        // Weapon Types, Martial Categories & Damage Tags
        internal const string CUSTOM_PROP_DAMAGE_TAGS = "DamageTags";
        internal const string WEAPON_BLUNT = "Blunt";
        internal const string WEAPON_CRUSHING = "Crushing";
        internal const string WEAPON_PIERCING = "Piercing";
        internal const string WEAPON_SLASHING = "Slashing";
        internal const string WEAPON_MELEE = "Melee";
        internal const string WEAPON_RANGED = "Ranged";
        internal const string WEAPON_EDGED = "Edged";
        internal const string WEAPON_UNARMED = "Unarmed";
        internal const string WEAPON_POLEARM = "Polearm";

        // Vanilla DFU Weapons Enum Names
        internal const string WEAPON_DAGGER = "Dagger";
        internal const string WEAPON_TANTO = "Tanto";
        internal const string WEAPON_STAFF = "Staff";
        internal const string WEAPON_SHORTSWORD = "Shortsword";
        internal const string WEAPON_WAKAZASHI = "Wakazashi";
        internal const string WEAPON_BROADSWORD = "Broadsword";
        internal const string WEAPON_SABER = "Saber";
        internal const string WEAPON_LONGSWORD = "Longsword";
        internal const string WEAPON_KATANA = "Katana";
        internal const string WEAPON_CLAYMORE = "Claymore";
        internal const string WEAPON_DAIKATANA = "DaiKatana";
        internal const string WEAPON_MACE = "Mace";
        internal const string WEAPON_FLAIL = "Flail";
        internal const string WEAPON_WARHAMMER = "Warhammer";
        internal const string WEAPON_BATTLE_AXE = "Battle_Axe";
        internal const string WEAPON_WAR_AXE = "War_Axe";
        internal const string WEAPON_SHORT_BOW = "Short_Bow";
        internal const string WEAPON_LONG_BOW = "Long_Bow";
        internal const string WEAPON_ARROW = "Arrow";

        // Vanilla Material & Target Group Names
        internal const string MATERIAL_IRON = "Iron";
        internal const string MATERIAL_STEEL = "Steel";
        internal const string MATERIAL_SILVER = "Silver";
        internal const string MATERIAL_ELVEN = "Elven";
        internal const string MATERIAL_DWARVEN = "Dwarven";
        internal const string MATERIAL_MITHRIL = "Mithril";
        internal const string MATERIAL_ADAMANTIUM = "Adamantium";
        internal const string MATERIAL_EBONY = "Ebony";
        internal const string MATERIAL_ORCISH = "Orcish";
        internal const string MATERIAL_DAEDRIC = "Daedric";
        internal const string TARGET_HUMANOID = "Humanoid";

        // Armor Visual Tier & Material Names
        internal const string ARMOR_VISUAL_LEATHER = "Leather";
        internal const string ARMOR_VISUAL_CHAIN = "Chain";
        internal const string ARMOR_VISUAL_CHAIN2 = "Chain2";
        internal const string ARMOR_VISUAL_PLATE = "Plate";
        internal const string ARMOR_VISUAL_MAIL = "Mail";
        internal const string ARMOR_VISUAL_BRIGANDINE = "Brigandine";
        internal const string ARMOR_VISUAL_FUR = "Fur";
        internal const string ARMOR_VISUAL_HIDE = "Hide";

        // DefenseStackMode Values
        internal const string STACK_MODE_VANILLA_PARITY = "VanillaParity";
        internal const string STACK_MODE_PER_PIECE = "PerPiece";
        internal const string STACK_MODE_HIGHEST_ONLY = "HighestOnly";

        // Vanilla Poisons (DFU Poisons enum names)
        internal const string POISON_NUX_VOMICA = "Nux_Vomica";
        internal const string POISON_ARSENIC = "Arsenic";
        internal const string POISON_MOONSEED = "Moonseed";
        internal const string POISON_DROTHWEED = "Drothweed";
        internal const string POISON_SOMNALIUS = "Somnalius";
        internal const string POISON_PYRRHIC_ACID = "Pyrrhic_Acid";
        internal const string POISON_MAGEBANE = "Magebane";
        internal const string POISON_THYRWORT = "Thyrwort";
        internal const string POISON_INDULCET = "Indulcet";
        internal const string POISON_SURSUM = "Sursum";
        internal const string POISON_QUAESTO_VIL = "Quaesto_Vil";
        internal const string POISON_AEGROTAT = "Aegrotat";


        // Supported ApplyEffectOnHit Keys
        internal const string HIT_EFFECT_PARALYZE = "Paralyze";
        internal const string HIT_EFFECT_SILENCE = "Silence";
        internal const string HIT_EFFECT_BLIND = "Blind";
        internal const string HIT_EFFECT_DRAIN_HEALTH = "DrainHealth";
        internal const string HIT_EFFECT_DAMAGE_HEALTH = "DamageHealth";
        internal const string HIT_EFFECT_DRAIN_MAGICKA = "DrainMagicka";
        internal const string HIT_EFFECT_DRAIN_FATIGUE = "DrainFatigue";
        internal const string HIT_EFFECT_DAMAGE_FATIGUE = "DamageFatigue";
        internal const string HIT_EFFECT_FIRE_DAMAGE = "FireDamage";
        internal const string HIT_EFFECT_FROST_DAMAGE = "FrostDamage";
        internal const string HIT_EFFECT_SHOCK_DAMAGE = "ShockDamage";
        internal const string HIT_EFFECT_POISON_DAMAGE = "PoisonDamage";
        internal const string HIT_EFFECT_MAGIC_DAMAGE = "MagicDamage";
        internal const string HIT_EFFECT_DISINTEGRATE = "Disintegrate";
        internal const string HIT_EFFECT_DISPEL_MAGIC = "DispelMagic";

        // DFU EntityEffectBroker Spell Template Keys
        internal const string SPELL_EFFECT_DAMAGE_HEALTH = "Damage-Health";
        internal const string SPELL_EFFECT_CONTINUOUS_DAMAGE_HEALTH = "ContinuousDamage-Health";
        internal const string SPELL_EFFECT_DRAIN_HEALTH = "Drain-Health";
        internal const string SPELL_EFFECT_DAMAGE_FATIGUE = "Damage-Fatigue";
        internal const string SPELL_EFFECT_CONTINUOUS_DAMAGE_FATIGUE = "ContinuousDamage-Fatigue";
        internal const string SPELL_EFFECT_DAMAGE_SPELL_POINTS = "Damage-SpellPoints";
        internal const string SPELL_EFFECT_CONTINUOUS_DAMAGE_SPELL_POINTS = "ContinuousDamage-SpellPoints";
        internal const string SPELL_EFFECT_TRANSFER_HEALTH = "Transfer-Health";
        internal const string SPELL_EFFECT_TRANSFER_FATIGUE = "Transfer-Fatigue";
        internal const string SPELL_EFFECT_TRANSFER_SPELL_POINTS = "Transfer-Magicka";
        internal const string SPELL_EFFECT_DRAIN_STRENGTH = "Drain-Strength";
        internal const string SPELL_EFFECT_SOUL_TRAP = "SoulTrap";
        internal const string SPELL_EFFECT_CHAMELEON_NORMAL = "Chameleon-Normal";
        internal const string SPELL_EFFECT_CHAMELEON_TRUE = "Chameleon-True";
        internal const string SPELL_EFFECT_INVISIBILITY_NORMAL = "Invisibility-Normal";
        internal const string SPELL_EFFECT_INVISIBILITY_TRUE = "Invisibility-True";
        internal const string SPELL_EFFECT_SHADOW_NORMAL = "Shadow-Normal";
        internal const string SPELL_EFFECT_SHADOW_TRUE = "Shadow-True";
        internal const string SPELL_EFFECT_SHIELD = "Shield";
        internal const string SPELL_EFFECT_SPELL_REFLECTION = "SpellReflection";
        internal const string SPELL_EFFECT_SPELL_ABSORPTION = "SpellAbsorption";
        internal const string SPELL_EFFECT_SPELL_RESISTANCE = "SpellResistance";
        internal const string SPELL_EFFECT_HEAL_HEALTH = "Heal-Health";
        internal const string SPELL_EFFECT_HEAL_FATIGUE = "Heal-Fatigue";
        internal const string SPELL_EFFECT_HEAL_SPELL_POINTS = "Heal-SpellPoints";
        internal const string SPELL_EFFECT_REGENERATE = "Regenerate";
        internal const string SPELL_EFFECT_FREE_ACTION = "FreeAction";
        internal const string SPELL_EFFECT_CURE_PARALYZATION = "Cure-Paralyzation";
        internal const string SPELL_EFFECT_CURE_POISON = "Cure-Poison";
        internal const string SPELL_EFFECT_SLOWFALL = "Slowfall";
        internal const string SPELL_EFFECT_WATER_BREATHING = "WaterBreathing";
        internal const string SPELL_EFFECT_WATER_WALKING = "WaterWalking";
        internal const string SPELL_EFFECT_CLIMBING = "Climbing";
        internal const string SPELL_EFFECT_JUMPING = "Jumping";
        internal const string SPELL_EFFECT_COMPREHEND_LANGUAGES = "ComprehendLanguages";
        internal const string SPELL_EFFECT_CHARM = "Charm";
        internal const string SPELL_EFFECT_PACIFY_ANIMAL = "Pacify-Animal";
        internal const string SPELL_EFFECT_PACIFY_UNDEAD = "Pacify-Undead";
        internal const string SPELL_EFFECT_PACIFY_HUMANOID = "Pacify-Humanoid";
        internal const string SPELL_EFFECT_PACIFY_DAEDRA = "Pacify-Daedra";
        internal const string SPELL_EFFECT_ELEM_RESIST_FIRE = "ElementalResistance-Fire";
        internal const string SPELL_EFFECT_ELEM_RESIST_FROST = "ElementalResistance-Frost";
        internal const string SPELL_EFFECT_ELEM_RESIST_POISON = "ElementalResistance-Poison";
        internal const string SPELL_EFFECT_ELEM_RESIST_SHOCK = "ElementalResistance-Shock";
        internal const string SPELL_EFFECT_ELEM_RESIST_MAGICKA = "ElementalResistance-Magicka";

        // Attribute Spell Keys (Fortify / Drain / Heal)
        internal const string SPELL_EFFECT_FORTIFY_STRENGTH = "Fortify-Strength";
        internal const string SPELL_EFFECT_FORTIFY_INTELLIGENCE = "Fortify-Intelligence";
        internal const string SPELL_EFFECT_FORTIFY_WILLPOWER = "Fortify-Willpower";
        internal const string SPELL_EFFECT_FORTIFY_AGILITY = "Fortify-Agility";
        internal const string SPELL_EFFECT_FORTIFY_ENDURANCE = "Fortify-Endurance";
        internal const string SPELL_EFFECT_FORTIFY_PERSONALITY = "Fortify-Personality";
        internal const string SPELL_EFFECT_FORTIFY_SPEED = "Fortify-Speed";
        internal const string SPELL_EFFECT_FORTIFY_LUCK = "Fortify-Luck";

        internal const string SPELL_EFFECT_DRAIN_INTELLIGENCE = "Drain-Intelligence";
        internal const string SPELL_EFFECT_DRAIN_WILLPOWER = "Drain-Willpower";
        internal const string SPELL_EFFECT_DRAIN_AGILITY = "Drain-Agility";
        internal const string SPELL_EFFECT_DRAIN_ENDURANCE = "Drain-Endurance";
        internal const string SPELL_EFFECT_DRAIN_PERSONALITY = "Drain-Personality";
        internal const string SPELL_EFFECT_DRAIN_SPEED = "Drain-Speed";
        internal const string SPELL_EFFECT_DRAIN_LUCK = "Drain-Luck";

        internal const string SPELL_EFFECT_HEAL_STRENGTH = "Heal-Strength";
        internal const string SPELL_EFFECT_HEAL_INTELLIGENCE = "Heal-Intelligence";
        internal const string SPELL_EFFECT_HEAL_WILLPOWER = "Heal-Willpower";
        internal const string SPELL_EFFECT_HEAL_AGILITY = "Heal-Agility";
        internal const string SPELL_EFFECT_HEAL_ENDURANCE = "Heal-Endurance";
        internal const string SPELL_EFFECT_HEAL_PERSONALITY = "Heal-Personality";
        internal const string SPELL_EFFECT_HEAL_SPEED = "Heal-Speed";
        internal const string SPELL_EFFECT_HEAL_LUCK = "Heal-Luck";

        internal const string SPELL_EFFECT_TRANSFER_STRENGTH = "Transfer-Strength";
        internal const string SPELL_EFFECT_TRANSFER_INTELLIGENCE = "Transfer-Intelligence";
        internal const string SPELL_EFFECT_TRANSFER_WILLPOWER = "Transfer-Willpower";
        internal const string SPELL_EFFECT_TRANSFER_AGILITY = "Transfer-Agility";
        internal const string SPELL_EFFECT_TRANSFER_ENDURANCE = "Transfer-Endurance";
        internal const string SPELL_EFFECT_TRANSFER_PERSONALITY = "Transfer-Personality";
        internal const string SPELL_EFFECT_TRANSFER_SPEED = "Transfer-Speed";
        internal const string SPELL_EFFECT_TRANSFER_LUCK = "Transfer-Luck";


        // Vanilla DFU Disease Effect Keys (Diseases enum)
        internal const string DISEASE_BLOOD_ROT = "Disease-BloodRot";
        internal const string DISEASE_BRAIN_FEVER = "Disease-BrainFever";
        internal const string DISEASE_CALIRONS_CURSE = "Disease-CalironsCurse";
        internal const string DISEASE_CHOLERA = "Disease-Cholera";
        internal const string DISEASE_CHRONDIASIS = "Disease-Chrondiasis";
        internal const string DISEASE_CONSUMPTION = "Disease-Consumption";
        internal const string DISEASE_DEMENTIA = "Disease-Dementia";
        internal const string DISEASE_LEPROSY = "Disease-Leprosy";
        internal const string DISEASE_PLAGUE = "Disease-Plague";
        internal const string DISEASE_RED_DEATH = "Disease-RedDeath";
        internal const string DISEASE_STOMACH_ROT = "Disease-StomachRot";
        internal const string DISEASE_SWAMP_ROT = "Disease-SwampRot";
        internal const string DISEASE_TYPHOID_FEVER = "Disease-TyphoidFever";
        internal const string DISEASE_WITCHES_POX = "Disease-WitchesPox";
        internal const string DISEASE_WIZARD_FEVER = "Disease-WizardFever";
        internal const string DISEASE_WOUND_ROT = "Disease-WoundRot";
        internal const string DISEASE_YELLOW_FEVER = "Disease-YellowFever";

        // Shared Spell Effect Key Collections
        internal static readonly string[] ALL_FORTIFY_STAT_KEYS =
        {
            SPELL_EFFECT_FORTIFY_STRENGTH,
            SPELL_EFFECT_FORTIFY_INTELLIGENCE,
            SPELL_EFFECT_FORTIFY_WILLPOWER,
            SPELL_EFFECT_FORTIFY_AGILITY,
            SPELL_EFFECT_FORTIFY_ENDURANCE,
            SPELL_EFFECT_FORTIFY_PERSONALITY,
            SPELL_EFFECT_FORTIFY_SPEED,
            SPELL_EFFECT_FORTIFY_LUCK
        };

        internal static readonly string[] ALL_DRAIN_STAT_KEYS =
        {
            SPELL_EFFECT_DRAIN_STRENGTH,
            SPELL_EFFECT_DRAIN_INTELLIGENCE,
            SPELL_EFFECT_DRAIN_WILLPOWER,
            SPELL_EFFECT_DRAIN_AGILITY,
            SPELL_EFFECT_DRAIN_ENDURANCE,
            SPELL_EFFECT_DRAIN_PERSONALITY,
            SPELL_EFFECT_DRAIN_SPEED,
            SPELL_EFFECT_DRAIN_LUCK
        };

        internal static readonly string[] ALL_HEAL_STAT_KEYS =
        {
            SPELL_EFFECT_HEAL_STRENGTH,
            SPELL_EFFECT_HEAL_INTELLIGENCE,
            SPELL_EFFECT_HEAL_WILLPOWER,
            SPELL_EFFECT_HEAL_AGILITY,
            SPELL_EFFECT_HEAL_ENDURANCE,
            SPELL_EFFECT_HEAL_PERSONALITY,
            SPELL_EFFECT_HEAL_SPEED,
            SPELL_EFFECT_HEAL_LUCK
        };

        internal static readonly string[] ALL_TRANSFER_STAT_KEYS =
        {
            SPELL_EFFECT_TRANSFER_STRENGTH,
            SPELL_EFFECT_TRANSFER_INTELLIGENCE,
            SPELL_EFFECT_TRANSFER_WILLPOWER,
            SPELL_EFFECT_TRANSFER_AGILITY,
            SPELL_EFFECT_TRANSFER_ENDURANCE,
            SPELL_EFFECT_TRANSFER_PERSONALITY,
            SPELL_EFFECT_TRANSFER_SPEED,
            SPELL_EFFECT_TRANSFER_LUCK
        };

        internal static readonly MetalTypes[] ALL_VANILLA_METAL_TYPES =
        {
            MetalTypes.Iron,
            MetalTypes.Steel,
            MetalTypes.Silver,
            MetalTypes.Elven,
            MetalTypes.Dwarven,
            MetalTypes.Mithril,
            MetalTypes.Adamantium,
            MetalTypes.Ebony,
            MetalTypes.Orcish,
            MetalTypes.Daedric
        };

        internal static readonly Poisons[] ALL_VANILLA_POISONS =
        {
            Poisons.Nux_Vomica,
            Poisons.Arsenic,
            Poisons.Moonseed,
            Poisons.Drothweed,
            Poisons.Somnalius,
            Poisons.Pyrrhic_Acid,
            Poisons.Magebane,
            Poisons.Thyrwort,
            Poisons.Indulcet,
            Poisons.Sursum,
            Poisons.Quaesto_Vil,
            Poisons.Aegrotat
        };


        internal static readonly ElementTypes[] ALL_FIVE_SPELL_ELEMENTS =
        {
            ElementTypes.Fire,
            ElementTypes.Cold,
            ElementTypes.Shock,
            ElementTypes.Poison,
            ElementTypes.Magic
        };

        internal static readonly string[] ALL_FIVE_ELEMENT_NAMES =
        {
            ELEMENT_FIRE,
            ELEMENT_COLD,
            ELEMENT_SHOCK,
            ELEMENT_POISON,
            ELEMENT_MAGIC
        };

        internal static readonly string[] ALL_ELEMENTAL_RESIST_KEYS =
        {
            SPELL_EFFECT_ELEM_RESIST_FIRE,
            SPELL_EFFECT_ELEM_RESIST_FROST,
            SPELL_EFFECT_ELEM_RESIST_POISON,
            SPELL_EFFECT_ELEM_RESIST_SHOCK,
            SPELL_EFFECT_ELEM_RESIST_MAGICKA
        };

        internal static readonly string[] ALL_ON_HIT_SPELL_EFFECT_KEYS =
        {
            SPELL_EFFECT_DAMAGE_HEALTH,
            SPELL_EFFECT_CONTINUOUS_DAMAGE_HEALTH,
            SPELL_EFFECT_DAMAGE_FATIGUE,
            SPELL_EFFECT_CONTINUOUS_DAMAGE_FATIGUE,
            SPELL_EFFECT_DAMAGE_SPELL_POINTS,
            SPELL_EFFECT_CONTINUOUS_DAMAGE_SPELL_POINTS,
            SPELL_EFFECT_TRANSFER_HEALTH,
            SPELL_EFFECT_TRANSFER_FATIGUE,
            SPELL_EFFECT_TRANSFER_STRENGTH,
            SPELL_EFFECT_TRANSFER_INTELLIGENCE,
            SPELL_EFFECT_TRANSFER_WILLPOWER,
            SPELL_EFFECT_TRANSFER_AGILITY,
            SPELL_EFFECT_TRANSFER_ENDURANCE,
            SPELL_EFFECT_TRANSFER_PERSONALITY,
            SPELL_EFFECT_TRANSFER_SPEED,
            SPELL_EFFECT_TRANSFER_LUCK,
            SPELL_EFFECT_DRAIN_STRENGTH,
            SPELL_EFFECT_DRAIN_INTELLIGENCE,
            SPELL_EFFECT_DRAIN_WILLPOWER,
            SPELL_EFFECT_DRAIN_AGILITY,
            SPELL_EFFECT_DRAIN_ENDURANCE,
            SPELL_EFFECT_DRAIN_PERSONALITY,
            SPELL_EFFECT_DRAIN_SPEED,
            SPELL_EFFECT_DRAIN_LUCK,
            SPELL_EFFECT_FORTIFY_STRENGTH,
            SPELL_EFFECT_FORTIFY_INTELLIGENCE,
            SPELL_EFFECT_FORTIFY_WILLPOWER,
            SPELL_EFFECT_FORTIFY_AGILITY,
            SPELL_EFFECT_FORTIFY_ENDURANCE,
            SPELL_EFFECT_FORTIFY_PERSONALITY,
            SPELL_EFFECT_FORTIFY_SPEED,
            SPELL_EFFECT_FORTIFY_LUCK,
            SPELL_EFFECT_HEAL_STRENGTH,
            SPELL_EFFECT_HEAL_INTELLIGENCE,
            SPELL_EFFECT_HEAL_WILLPOWER,
            SPELL_EFFECT_HEAL_AGILITY,
            SPELL_EFFECT_HEAL_ENDURANCE,
            SPELL_EFFECT_HEAL_PERSONALITY,
            SPELL_EFFECT_HEAL_SPEED,
            SPELL_EFFECT_HEAL_LUCK,
            SPELL_EFFECT_HEAL_HEALTH,
            SPELL_EFFECT_HEAL_FATIGUE,
            SPELL_EFFECT_HEAL_SPELL_POINTS,
            SPELL_EFFECT_REGENERATE,
            HIT_EFFECT_PARALYZE,
            HIT_EFFECT_SILENCE,
            SPELL_EFFECT_SOUL_TRAP,
            HIT_EFFECT_DISINTEGRATE,
            SPELL_EFFECT_CHAMELEON_NORMAL,
            SPELL_EFFECT_CHAMELEON_TRUE,
            SPELL_EFFECT_INVISIBILITY_NORMAL,
            SPELL_EFFECT_INVISIBILITY_TRUE,
            SPELL_EFFECT_SHADOW_NORMAL,
            SPELL_EFFECT_SHADOW_TRUE,
            SPELL_EFFECT_SHIELD,
            SPELL_EFFECT_SPELL_REFLECTION,
            SPELL_EFFECT_SPELL_ABSORPTION,
            SPELL_EFFECT_SPELL_RESISTANCE,
            SPELL_EFFECT_FREE_ACTION,
            SPELL_EFFECT_CURE_PARALYZATION,
            SPELL_EFFECT_CURE_POISON,
            SPELL_EFFECT_SLOWFALL,
            SPELL_EFFECT_WATER_BREATHING,
            SPELL_EFFECT_WATER_WALKING,
            SPELL_EFFECT_CLIMBING,
            SPELL_EFFECT_JUMPING,
            SPELL_EFFECT_COMPREHEND_LANGUAGES,
            SPELL_EFFECT_CHARM,
            SPELL_EFFECT_PACIFY_ANIMAL,
            SPELL_EFFECT_PACIFY_UNDEAD,
            SPELL_EFFECT_PACIFY_HUMANOID,
            SPELL_EFFECT_PACIFY_DAEDRA,
            SPELL_EFFECT_ELEM_RESIST_FIRE,
            SPELL_EFFECT_ELEM_RESIST_FROST,
            SPELL_EFFECT_ELEM_RESIST_POISON,
            SPELL_EFFECT_ELEM_RESIST_SHOCK,
            SPELL_EFFECT_ELEM_RESIST_MAGICKA
        };

        internal static readonly string[] ALL_MAGNITUDE_SCALABLE_EFFECT_KEYS =
        {
            SPELL_EFFECT_DAMAGE_HEALTH,
            SPELL_EFFECT_DAMAGE_FATIGUE,
            SPELL_EFFECT_DAMAGE_SPELL_POINTS,
            SPELL_EFFECT_DRAIN_STRENGTH,
            SPELL_EFFECT_DRAIN_INTELLIGENCE,
            SPELL_EFFECT_DRAIN_WILLPOWER,
            SPELL_EFFECT_DRAIN_AGILITY,
            SPELL_EFFECT_DRAIN_ENDURANCE,
            SPELL_EFFECT_DRAIN_PERSONALITY,
            SPELL_EFFECT_DRAIN_SPEED,
            SPELL_EFFECT_DRAIN_LUCK,
            SPELL_EFFECT_FORTIFY_STRENGTH,
            SPELL_EFFECT_FORTIFY_INTELLIGENCE,
            SPELL_EFFECT_FORTIFY_WILLPOWER,
            SPELL_EFFECT_FORTIFY_AGILITY,
            SPELL_EFFECT_FORTIFY_ENDURANCE,
            SPELL_EFFECT_FORTIFY_PERSONALITY,
            SPELL_EFFECT_FORTIFY_SPEED,
            SPELL_EFFECT_FORTIFY_LUCK
        };

        internal static readonly string[] ALL_DURATION_SCALABLE_EFFECT_KEYS =
        {
            SPELL_EFFECT_CONTINUOUS_DAMAGE_HEALTH,
            SPELL_EFFECT_CONTINUOUS_DAMAGE_FATIGUE,
            SPELL_EFFECT_CONTINUOUS_DAMAGE_SPELL_POINTS,
            HIT_EFFECT_PARALYZE,
            HIT_EFFECT_SILENCE,
            SPELL_EFFECT_FORTIFY_STRENGTH,
            SPELL_EFFECT_FORTIFY_INTELLIGENCE,
            SPELL_EFFECT_FORTIFY_WILLPOWER,
            SPELL_EFFECT_FORTIFY_AGILITY,
            SPELL_EFFECT_FORTIFY_ENDURANCE,
            SPELL_EFFECT_FORTIFY_PERSONALITY,
            SPELL_EFFECT_FORTIFY_SPEED,
            SPELL_EFFECT_FORTIFY_LUCK,
            SPELL_EFFECT_CHAMELEON_NORMAL,
            SPELL_EFFECT_CHAMELEON_TRUE,
            SPELL_EFFECT_INVISIBILITY_NORMAL,
            SPELL_EFFECT_INVISIBILITY_TRUE,
            SPELL_EFFECT_SHADOW_NORMAL,
            SPELL_EFFECT_SHADOW_TRUE,
            SPELL_EFFECT_SPELL_REFLECTION,
            SPELL_EFFECT_SPELL_ABSORPTION,
            SPELL_EFFECT_SPELL_RESISTANCE,
            SPELL_EFFECT_FREE_ACTION,
            SPELL_EFFECT_SLOWFALL,
            SPELL_EFFECT_WATER_BREATHING,
            SPELL_EFFECT_WATER_WALKING,
            SPELL_EFFECT_CLIMBING,
            SPELL_EFFECT_JUMPING,
            SPELL_EFFECT_COMPREHEND_LANGUAGES,
            SPELL_EFFECT_ELEM_RESIST_FIRE,
            SPELL_EFFECT_ELEM_RESIST_FROST,
            SPELL_EFFECT_ELEM_RESIST_POISON,
            SPELL_EFFECT_ELEM_RESIST_SHOCK,
            SPELL_EFFECT_ELEM_RESIST_MAGICKA
        };

        internal static readonly string[] ALL_SAVING_THROW_SPELL_EFFECT_KEYS =
        {
            HIT_EFFECT_PARALYZE,
            HIT_EFFECT_SILENCE,
            SPELL_EFFECT_CHARM,
            SPELL_EFFECT_PACIFY_ANIMAL,
            SPELL_EFFECT_PACIFY_UNDEAD,
            SPELL_EFFECT_PACIFY_HUMANOID,
            SPELL_EFFECT_PACIFY_DAEDRA,
            SPELL_EFFECT_SOUL_TRAP,
            HIT_EFFECT_DISINTEGRATE,
            SPELL_EFFECT_DRAIN_STRENGTH,
            SPELL_EFFECT_DRAIN_INTELLIGENCE,
            SPELL_EFFECT_DRAIN_WILLPOWER,
            SPELL_EFFECT_DRAIN_AGILITY,
            SPELL_EFFECT_DRAIN_ENDURANCE,
            SPELL_EFFECT_DRAIN_PERSONALITY,
            SPELL_EFFECT_DRAIN_SPEED,
            SPELL_EFFECT_DRAIN_LUCK,
            SPELL_EFFECT_TRANSFER_HEALTH,
            SPELL_EFFECT_TRANSFER_FATIGUE,
            SPELL_EFFECT_TRANSFER_STRENGTH,
            SPELL_EFFECT_TRANSFER_INTELLIGENCE,
            SPELL_EFFECT_TRANSFER_WILLPOWER,
            SPELL_EFFECT_TRANSFER_AGILITY,
            SPELL_EFFECT_TRANSFER_ENDURANCE,
            SPELL_EFFECT_TRANSFER_PERSONALITY,
            SPELL_EFFECT_TRANSFER_SPEED,
            SPELL_EFFECT_TRANSFER_LUCK,
            SPELL_EFFECT_DAMAGE_HEALTH,
            SPELL_EFFECT_CONTINUOUS_DAMAGE_HEALTH,
            SPELL_EFFECT_DAMAGE_FATIGUE,
            SPELL_EFFECT_CONTINUOUS_DAMAGE_FATIGUE,
            SPELL_EFFECT_DAMAGE_SPELL_POINTS,
            SPELL_EFFECT_CONTINUOUS_DAMAGE_SPELL_POINTS
        };
        internal static readonly string[] ALL_CLASSIC_DISEASE_KEYS =
        {
            DISEASE_BLOOD_ROT,
            DISEASE_BRAIN_FEVER,
            DISEASE_CALIRONS_CURSE,
            DISEASE_CHOLERA,
            DISEASE_CHRONDIASIS,
            DISEASE_CONSUMPTION,
            DISEASE_DEMENTIA,
            DISEASE_LEPROSY,
            DISEASE_PLAGUE,
            DISEASE_RED_DEATH,
            DISEASE_STOMACH_ROT,
            DISEASE_SWAMP_ROT,
            DISEASE_TYPHOID_FEVER,
            DISEASE_WITCHES_POX,
            DISEASE_WIZARD_FEVER,
            DISEASE_WOUND_ROT,
            DISEASE_YELLOW_FEVER
        };
    }
}




