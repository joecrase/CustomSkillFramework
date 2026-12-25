using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Parameter-grouping context structs shared across live combat and magic test suites
    /// (<c>Suites 12–14</c>) so helper methods remain concise and compliant with parameter-count limits.
    /// </summary>
    internal struct EvpTestLoadout
    {
        public EnemyEntity Knight;
        public EnemyEntity Skeleton;
        public DaggerfallUnityItem PlayerCuirass;
        public DaggerfallUnityItem PlayerGreaves;
        public DaggerfallUnityItem PlayerShield;
        public DaggerfallUnityItem VanillaPlayerHelm;
        public DaggerfallUnityItem EnemyCustomSword;
        public DaggerfallUnityItem EnemyVanillaSword;
        public DaggerfallUnityItem EnemyVanillaHammer;
        public DaggerfallUnityItem EnemyVanillaBow;
    }

    internal struct DestructionArena
    {
        public GameObject NearAGo;
        public DaggerfallEntityBehaviour NearABeh;
        public EnemyEntity NearA;
        public GameObject NearBGo;
        public DaggerfallEntityBehaviour NearBBeh;
        public EnemyEntity NearB;
        public GameObject FarGo;
        public EnemyEntity Far;
    }

    internal struct EnemyGroupArena
    {
        public string[] GroupNames;
        public MobileTypes[] GroupMobiles;
        public EntityTypes[] GroupEntityTypes;
        public GameObject[] Objects;
        public DaggerfallEntityBehaviour[] Behaviours;
        public EnemyEntity[] Enemies;
    }

    internal struct OnHitDefenderTarget
    {
        public DaggerfallEntityBehaviour Behaviour;
        public DaggerfallEntity Entity;
        public EntityEffectManager EffectMgr;
    }

    internal struct OnHitSpellRunContext
    {
        public PlayerEntity Player;
        public EntityEffectManager PlayerEffMgr;
        public EnemyEntity EnemyAttacker;
        public DaggerfallEntityBehaviour DefBeh;
        public EnemyEntity DefEnt;
        public EntityEffectManager DefMgr;
        public DaggerfallUnityItem Weapon;
    }

    internal struct ElementTrialCase
    {
        public ElementTypes Element;
        public string ElementName;
        public ElementTypes OtherElement;
    }

    internal struct DaedraSiblingContext
    {
        public EnemyEntity Daedroth;
        public DaggerfallEntityBehaviour DaedrothBeh;
        public EnemyEntity FireDaedra;
        public DaggerfallEntityBehaviour FireDaedraBeh;
        public EnemyEntity FrostDaedra;
        public DaggerfallEntityBehaviour FrostDaedraBeh;
    }
}

