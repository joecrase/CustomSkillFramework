using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Provides zero-allocation cached identity strings and creature-group classification
    /// predicates (<see cref="DFCareer.EnemyGroups"/>, Atronachs, Fey, and player vampirism)
    /// shared across target matching and signed modifier resolution.
    /// </summary>
    /// <seealso cref="CustomMaterialTargetMatcher"/>
    /// <seealso cref="CustomMaterialTargetResolver"/>
    internal static class EntityTargetClassificationHelper
    {
        private static readonly Dictionary<int, string> mobileIdStringCache =
            new Dictionary<int, string>();

        private static readonly Dictionary<int, string> localizedEnemyNameCache =
            new Dictionary<int, string>();

        private static readonly Dictionary<int, string> mobileTypeNameCache =
            new Dictionary<int, string>();

        private static readonly Dictionary<DFCareer.EnemyGroups, string> enemyGroupNameCache =
            new Dictionary<DFCareer.EnemyGroups, string>();

        private static readonly string undeadGroupKey = DFCareer.EnemyGroups.Undead.ToString();
        private static readonly string humanoidGroupKey = DFCareer.EnemyGroups.Humanoid.ToString();

        /// <summary>
        /// Returns the cached decimal string representation of <paramref name="mobileId"/>.
        /// </summary>
        internal static string GetCachedMobileIdString(int mobileId)
        {
            if (!mobileIdStringCache.TryGetValue(mobileId, out string idStr))
            {
                idStr = mobileId.ToString();
                mobileIdStringCache[mobileId] = idStr;
            }
            return idStr;
        }

        /// <summary>
        /// Returns the cached <see cref="MobileTypes"/> enum member name for <paramref name="mobileId"/>.
        /// </summary>
        internal static string GetCachedMobileTypeName(int mobileId)
        {
            if (!mobileTypeNameCache.TryGetValue(mobileId, out string name))
            {
                name = ((MobileTypes)mobileId).ToString();
                mobileTypeNameCache[mobileId] = name;
            }
            return name;
        }

        /// <summary>
        /// Returns the cached string name for <paramref name="group"/> without per-hit enum boxing.
        /// </summary>
        internal static string GetCachedEnemyGroupName(DFCareer.EnemyGroups group)
        {
            if (!enemyGroupNameCache.TryGetValue(group, out string name))
            {
                name = group.ToString();
                enemyGroupNameCache[group] = name;
            }
            return name;
        }

        /// <summary>
        /// Resolves and caches the trimmed localized enemy display name from <see cref="TextManager"/>
        /// for <paramref name="mobileId"/>, returning <see langword="null"/> if unavailable.
        /// </summary>
        internal static string GetCachedLocalizedEnemyName(int mobileId)
        {
            if (localizedEnemyNameCache.TryGetValue(mobileId, out string cached))
                return cached;

            string trimmed = null;
            try
            {
                string raw = TextManager.Instance?.GetLocalizedEnemyName(mobileId);
                if (!string.IsNullOrWhiteSpace(raw))
                    trimmed = raw.Trim();
            }
            catch (Exception ex)
            {
                // TextManager may be uninitialized during early startup or isolated unit tests
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"EntityTargetClassificationHelper.GetCachedLocalizedEnemyName: TextManager unavailable for mobileId={mobileId} ({ex.Message}).");
            }

            if (string.IsNullOrEmpty(trimmed) &&
                DaggerfallEnemyExpansionCompat.TryResolveDexEnemyName(mobileId, out string dexName))
            {
                trimmed = dexName;
            }

            localizedEnemyNameCache[mobileId] = trimmed;
            return trimmed;
        }

        /// <summary>
        /// Resolves the effective <see cref="DFCareer.EnemyGroups"/> for <paramref name="enemy"/>,
        /// classifying <see cref="EntityTypes.EnemyClass"/> NPCs as <see cref="DFCareer.EnemyGroups.Humanoid"/>
        /// and preventing DFU's internal Humanoid tag on Fey monsters (Imp, Spriggan, Nymph) from bleeding.
        /// </summary>
        internal static DFCareer.EnemyGroups GetEffectiveEnemyGroup(EnemyEntity enemy)
        {
            if (enemy.EntityType == EntityTypes.EnemyClass)
                return DFCareer.EnemyGroups.Humanoid;

            if (DaggerfallEnemyExpansionCompat.TryResolveDexEnemyGroup(enemy.MobileEnemy.ID, out DFCareer.EnemyGroups dexGroup))
                return dexGroup;

            if (IsFey(enemy.CareerIndex))
                return DFCareer.EnemyGroups.None;

            return enemy.GetEnemyGroup();
        }

        /// <summary>
        /// Resolves the player's effective target group (<c>"Undead"</c> while vampiric, otherwise <c>"Humanoid"</c>).
        /// </summary>
        internal static string ResolvePlayerTargetGroupKey()
        {
            bool isVampire = false;
            try
            {
                isVampire = GameManager.Instance?.PlayerEffectManager?.HasVampirism() ?? false;
            }
            catch (Exception ex)
            {
                // PlayerEffectManager may be null in isolated PlayerEntity unit tests; default to Humanoid
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"EntityTargetClassificationHelper.ResolvePlayerTargetGroupKey: PlayerEffectManager unavailable ({ex.Message}).");
            }

            return isVampire ? undeadGroupKey : humanoidGroupKey;
        }

        /// <summary>
        /// Returns whether <paramref name="careerIndex"/> corresponds to one of the four DFU Atronach monster careers.
        /// </summary>
        internal static bool IsAtronach(int careerIndex)
        {
            return careerIndex == (int)MonsterCareers.FireAtronach ||
                   careerIndex == (int)MonsterCareers.IronAtronach ||
                   careerIndex == (int)MonsterCareers.FleshAtronach ||
                   careerIndex == (int)MonsterCareers.IceAtronach;
        }

        /// <summary>
        /// Returns whether <paramref name="careerIndex"/> corresponds to a DFU Fey creature (Imp, Spriggan, or Nymph).
        /// </summary>
        internal static bool IsFey(int careerIndex)
        {
            return careerIndex == (int)MonsterCareers.Imp ||
                   careerIndex == (int)MonsterCareers.Spriggan ||
                   careerIndex == (int)MonsterCareers.Nymph;
        }

        /// <summary>
        /// Maps a numeric <see cref="MonsterCareers"/> <paramref name="enemyId"/> to its canonical
        /// <see cref="MonsterGroupNames"/> string (<c>"Animals"</c>, <c>"Fey"</c>, <c>"Monsters"</c>,
        /// <c>"Atronachs"</c>, <c>"Undead"</c>, or <c>"Daedra"</c>) for auto-pacify group matching.
        /// </summary>
        /// <param name="enemyId">Numeric <see cref="MonsterCareers"/> identifier.</param>
        /// <returns>The matching <see cref="MonsterGroupNames"/> constant, or <see cref="string.Empty"/> if unmapped.</returns>
        internal static string ResolveMonsterGroupName(int enemyId)
        {
            if (DaggerfallEnemyExpansionCompat.TryResolveDexMonsterGroupName(enemyId, out string dexPacifyGroup))
                return dexPacifyGroup;

            if (IsAtronach(enemyId))
                return MonsterGroupNames.ATRONACHS;

            switch ((MonsterCareers)enemyId)
            {
                case MonsterCareers.Rat:
                case MonsterCareers.GiantBat:
                case MonsterCareers.GrizzlyBear:
                case MonsterCareers.SabertoothTiger:
                case MonsterCareers.Spider:
                case MonsterCareers.GiantScorpion:
                case MonsterCareers.Slaughterfish:
                    return MonsterGroupNames.ANIMALS;

                case MonsterCareers.Centaur:
                case MonsterCareers.Nymph:
                case MonsterCareers.Spriggan:
                case MonsterCareers.Harpy:
                case MonsterCareers.Dragonling:
                case MonsterCareers.Dragonling_Alternate:
                    return MonsterGroupNames.FEY;

                case MonsterCareers.Imp:
                case MonsterCareers.Gargoyle:
                case MonsterCareers.Giant:
                case MonsterCareers.Orc:
                case MonsterCareers.OrcSergeant:
                case MonsterCareers.OrcShaman:
                case MonsterCareers.OrcWarlord:
                    return MonsterGroupNames.MONSTERS;

                case MonsterCareers.SkeletalWarrior:
                case MonsterCareers.Zombie:
                case MonsterCareers.Ghost:
                case MonsterCareers.Mummy:
                case MonsterCareers.Wraith:
                case MonsterCareers.Vampire:
                case MonsterCareers.VampireAncient:
                case MonsterCareers.Lich:
                case MonsterCareers.AncientLich:
                    return MonsterGroupNames.UNDEAD;

                case MonsterCareers.FireDaedra:
                case MonsterCareers.FrostDaedra:
                case MonsterCareers.Daedroth:
                case MonsterCareers.DaedraSeducer:
                case MonsterCareers.DaedraLord:
                    return MonsterGroupNames.DAEDRA;

                default:
                    return string.Empty;
            }
        }
    }
}
