using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Mutable per-strike state and centralized PCAO formula constants shared across
    /// <see cref="PcaoAttackPipeline"/>, <see cref="PcaoAttackHitAndSetupHelper"/>, and
    /// <see cref="PcaoAttackDamageResolver"/>.
    /// </summary>
    /// <seealso cref="PcaoAttackPipeline"/>
    /// <seealso cref="PcaoAttackHitAndSetupHelper"/>
    /// <seealso cref="PcaoAttackDamageResolver"/>
    internal struct PcaoAttackContext
    {
        // Shared PCAO Formula & DFU Item/Career Constants
        internal const int PCAO_MATERIAL_HIT_MULTIPLIER = 2;
        internal const int PCAO_MATERIAL_HIT_BASE_OFFSET = 2;
        internal const float PLAYER_PRIMARY_SKILL_HIT_SCALE = 1.5f;

        internal const int CRIT_SKILL_DIVISOR = 5;
        internal const float PLAYER_CRIT_DAMAGE_STEP = 0.05f;
        internal const float ENEMY_CRIT_DAMAGE_STEP = 0.025f;
        internal const int PLAYER_CRIT_HIT_DIVISOR = 4;
        internal const int ENEMY_CRIT_HIT_DIVISOR = 10;

        internal const float SOFT_MAT_TIER_GAP_STEP = 0.2f;
        internal const float SOFT_MAT_MAX_PENALTY = 0.9f;
        internal const float SOFT_MAT_INEFFECTIVE_HUD_THRESHOLD = 0.45f;
        internal const float SOFT_MAT_HUD_DURATION_SEC = 1.0f;

        internal const int MONSTER_ATTACK_SLOT_COUNT = 3;
        internal const int REFLEX_BASE_THRESHOLD = 50;
        internal const int REFLEX_STEP_MULTIPLIER = 10;
        internal const int REFLEX_AVERAGE_INDEX = (int)PlayerReflexes.Average;
        internal const int D100_MODULO = 100;
        internal const int D100_MIN_ROLL = 1;
        internal const int D100_MAX_EXCLUSIVE = 101;
        internal const int PCAO_MIN_HIT_CHANCE = 3;
        internal const int PCAO_MAX_HIT_CHANCE = 97;

        internal const int STAT_LUCK_DIVISOR = 10;
        internal const int STAT_AGILITY_DIVISOR = 4;
        internal const int STAT_SPEED_DIVISOR = 8;
        internal const int TARGET_LUCK_BASELINE = 50;
        internal const float TARGET_LUCK_DIVISOR = 10f;
        internal const int DODGING_SKILL_DIVISOR = 2;
        internal const int NON_MONSTER_DEFENDER_ADJUSTMENT = -50;

        internal const int CAREER_INDEX_SKELETON = (int)MobileTypes.SkeletalWarrior;
        internal const int CAREER_INDEX_LICH = (int)MobileTypes.Lich;
        internal const int ITEM_FLAG_BLUNT_WEAPON = 0x10;
        internal const int TEMPLATE_SHORT_BOW = (int)Weapons.Short_Bow;
        internal const int TEMPLATE_LONG_BOW = (int)Weapons.Long_Bow;

        internal const int COND_PRISTINE_MIN_PCT = 92;
        internal const int COND_SERVICEABLE_MIN_PCT = 40;
        internal const int COND_WORN_MIN_PCT = 15;
        internal const int COND_DAMAGED_MIN_PCT = 5;
        internal const float COND_PRISTINE_MULT = 1.30f;
        internal const float COND_SERVICEABLE_MULT = 1.00f;
        internal const float COND_WORN_MULT = 0.75f;
        internal const float COND_DAMAGED_MULT = 0.50f;
        internal const float COND_BROKEN_MULT = 0.25f;

        internal const string SWING_DIRECTION_NONE = "None";

        public DaggerfallEntity Attacker;
        public DaggerfallEntity Target;
        public PlayerEntity Player;
        public EnemyEntity EnemyAttacker;
        public EnemyEntity EnemyTarget;
        public DaggerfallUnityItem Weapon;
        public CustomMaterialDefinition WeaponMat;
        public short SkillId;
        public bool BluntWeapon;
        public int DamageMod;
        public int ChanceToHitMod;
        public int BackstabChance;
        public float CritDamageMult;
        public float SoftMatDamageMult;
        public int StruckBodyPart;
        public PcaoCombatHudTelemetry.PcaoTelemetryCapture Telemetry;
    }
}
