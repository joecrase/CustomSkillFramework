using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    public class CombatToHitHudOverlay : MonoBehaviour
    {
        private static readonly FieldInfo formulaOverridesField =
            typeof(FormulaHelper).GetField("overrides", BindingFlags.Static | BindingFlags.NonPublic);

        private static CombatToHitHudOverlay instance;
        private static LastPlayerAttackSnapshot lastAttack;

        private static readonly List<string> cachedFormulaLines = new List<string>(12);
        private static float nextFormulaRefreshTime = 0f;
        private static bool lastKnownHasAnyMaterials = false;

        private bool showOutgoing = false;
        private bool showFormulas = false;
        private int playerLayerMask = ~0;
        private EnemyEntity cachedCrosshairEnemy = null;
        private float cachedCrosshairDistance = 0f;
        private float nextCrosshairScanTime = 0f;

        public static bool IsVisible => instance != null && instance.showOutgoing;
        public static bool IsOutgoingVisible => instance != null && instance.showOutgoing;
        public static bool IsFormulasVisible => instance != null && instance.showFormulas;
        public static bool IsAnyHudVisible =>
            (instance != null && (instance.showOutgoing || instance.showFormulas)) || CombatIncomingHudOverlay.IsVisible;

        public static void InvalidateFormulaCache()
        {
            nextFormulaRefreshTime = 0f;
        }
        public static void Initialize(GameObject hostObject)
        {
            if (instance != null || hostObject == null)
                return;

            instance = hostObject.AddComponent<CombatToHitHudOverlay>();
        }

        public static void SetPanelsVisible(bool outgoing, bool formulas)
        {
            if (instance == null)
                return;

            instance.showOutgoing = outgoing;
            instance.showFormulas = formulas;
            if (outgoing || formulas)
                CustomMaterialFormulaHooks.EnsureOverridesInstalledForHud();
        }

        public static bool Toggle()
        {
            if (instance == null)
                return false;

            bool targetState = !IsAnyHudVisible;
            SetPanelsVisible(outgoing: targetState, formulas: targetState);
            CombatIncomingHudOverlay.SetVisible(targetState);
            CustomSkillFrameworkMod.LogTrace($"CombatToHitHudOverlay toggled: allVisible={targetState}.");
            return targetState;
        }

        public static void RecordLastPlayerAttack(LastPlayerAttackSnapshot snapshot)
        {
            snapshot.HasAttack = true;
            lastAttack = snapshot;
        }

        internal static int LastAttackBodyPart => lastAttack.HasAttack ? lastAttack.BodyPart : (int)BodyParts.Chest;

        internal static LastPlayerAttackSnapshot GetLastAttackSnapshotForTest() => lastAttack;

        internal static void ResetLastAttackForTest()
        {
            lastAttack = default(LastPlayerAttackSnapshot);
        }

        internal static string GetFormulaOverrideProviderTitle(string formulaKey)
        {
            if (formulaOverridesField == null || string.IsNullOrEmpty(formulaKey))
                return null;

            if (formulaOverridesField.GetValue(null) is IDictionary dict && dict.Contains(formulaKey))
            {
                object entry = dict[formulaKey];
                if (entry != null)
                {
                    FieldInfo providerField = entry.GetType().GetField("Provider", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    var provider = providerField?.GetValue(entry) as DaggerfallWorkshop.Game.Utility.ModSupport.Mod;
                    if (provider != null && !string.IsNullOrEmpty(provider.Title) &&
                        !string.Equals(provider.Title, CustomSkillFrameworkMod.ModTitle, StringComparison.OrdinalIgnoreCase))
                    {
                        return provider.Title;
                    }
                }
            }
            return null;
        }

        internal static string DescribeDefenderArmorMaterials(DaggerfallEntity target, int struckBodyPart)
        {
            if (target == null || !CustomMaterialRegistry.HasAnyMaterials)
                return null;

            List<DaggerfallUnityItem> items = CustomMaterialDefenseResolver.GetPhysicalDefenseItemsForBodyPart(target, struckBodyPart);
            if (items == null || items.Count == 0)
                items = CustomMaterialDefenseResolver.GetDistinctEquippedItems(target);
            if (items == null || items.Count == 0)
                return null;

            var names = new List<string>(2);
            for (int i = 0; i < items.Count; i++)
            {
                CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(items[i]);
                if (mat != null && !string.IsNullOrEmpty(mat.DisplayName) && !names.Contains(mat.DisplayName))
                    names.Add(mat.DisplayName);
            }
            return names.Count > 0 ? string.Join("/", names) : null;
        }

        internal static void UpdateLastPlayerDamage(
            int damage,
            string weaponName,
            int strDmg,
            int matDmg,
            int swingDmg,
            int profRaceDmg,
            int careerEnemyDmg,
            int customMatVsDmg,
            string customMatName,
            CustomMaterialDefenseResolver.PhysicalDefenseBreakdown defBreakdown,
            bool isSkeletonEdgedHalf,
            bool isSkeletonSilverDouble,
            int externalDamageDelta,
            string externalDamageProvider,
            int backstabMod = 0,
            bool backstabTriggered = false)
        {
            if (!lastAttack.HasAttack)
                return;

            lastAttack.DamageDealt = damage;
            if (!string.IsNullOrEmpty(weaponName))
                lastAttack.WeaponName = weaponName;
            lastAttack.StrengthDamageMod = strDmg;
            lastAttack.MaterialDamageMod = matDmg;
            lastAttack.SwingDamageMod = swingDmg;
            lastAttack.ProfAndRaceDamageMod = profRaceDmg;
            lastAttack.TargetBonusDamageMod = careerEnemyDmg;
            lastAttack.CustomMaterialVsDamage = customMatVsDmg;
            lastAttack.CustomMaterialName = customMatName;
            lastAttack.ApplyDamageDefenseBreakdown(defBreakdown);
            lastAttack.IsSkeletonEdgedHalf = isSkeletonEdgedHalf;
            lastAttack.IsSkeletonSilverDouble = isSkeletonSilverDouble;
            lastAttack.ExternalDamageDelta = externalDamageDelta;
            lastAttack.ExternalDamageProvider = externalDamageProvider;
            if (backstabMod != 0)
                lastAttack.BackstabMod = backstabMod;
            if (backstabTriggered)
                lastAttack.BackstabTriggered = true;
        }


        private void Start()
        {
            int playerLayer = LayerMask.NameToLayer("Player");
            playerLayerMask = playerLayer >= 0 ? ~(1 << playerLayer) : ~0;
        }

        private void OnGUI()
        {
            if (!showOutgoing && !showFormulas)
                return;

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return;

            if (!showOutgoing)
            {
                DrawRightMiddleFormulaPanel();
                return;
            }

            float hudWidth = Mathf.Min(980f, Screen.width * 0.72f);
            float hudHeight = 186f;
            float x = (Screen.width - hudWidth) * 0.5f;
            float y = Screen.height - (hudHeight * 1.38f) - 16f;

            GUI.Box(new Rect(x - 6f, y - 4f, hudWidth + 12f, hudHeight + 8f), GUIContent.none);
            GUILayout.BeginArea(new Rect(x, y, hudWidth, hudHeight));

            // Line 1: Base Hit Chance Calculation + Top-Right Formula Provider
            DaggerfallUnityItem activeWeapon = GetActivePlayerWeapon(player);
            short weaponSkillId = activeWeapon != null
                ? activeWeapon.GetWeaponSkillIDAsShort()
                : (short)DFCareer.Skills.HandToHand;

            string skillName = DaggerfallUnity.Instance.TextProvider.GetSkillName((DFCareer.Skills)weaponSkillId);
            int liveSkill = player.Skills.GetLiveSkillValue(weaponSkillId);

            CustomMaterialDefinition weaponCustomMat = activeWeapon != null
                ? CustomMaterialRegistry.GetMaterialForItem(activeWeapon)
                : null;

            int matToHit = 0;
            if (activeWeapon != null)
            {
                matToHit = weaponCustomMat != null
                    ? weaponCustomMat.EffectiveToHitModifier
                    : FormulaHelper.CalculateWeaponToHit(activeWeapon);
            }

            var profMods = FormulaHelper.CalculateProficiencyModifiers(player, activeWeapon);
            var racialMods = FormulaHelper.CalculateRacialModifiers(player, activeWeapon, player);
            int enchantToHit = player.ChanceToHitModifier;
            int baseToHit = liveSkill + matToHit + profMods.toHitMod + racialMods.toHitMod + enchantToHit;

            string matTag = weaponCustomMat != null ? $" <color=#77CCFF>[{weaponCustomMat.DisplayName}]</color>" : string.Empty;
            GUILayout.Label(
                $"<b>Base:</b> {skillName} {liveSkill}% | Mat {matToHit:+#;-#;0}%{matTag} | Prof {profMods.toHitMod:+#;-#;0}% | " +
                $"Race {racialMods.toHitMod:+#;-#;0}% | Ench {enchantToHit:+#;-#;0}% => " +
                $"<color=#88FF88><b>{baseToHit:+#;-#;0}%</b></color>",
                CreateRichStyle(13)
            );

            // Line 2: Crosshair Target Matchup Modifier (sums strictly the displayed target terms)
            EnemyEntity crosshairEnemy = FindCrosshairEnemy(out float targetDist);
            if (crosshairEnemy != null)
            {
                int targetMod = ComputeLiveCrosshairHitChance(
                    player, crosshairEnemy, activeWeapon, weaponCustomMat,
                    liveSkill, matToHit, profMods.toHitMod, racialMods.toHitMod, enchantToHit,
                    out string targetBreakdown);

                float reach = GameManager.Instance?.WeaponManager?.ScreenWeapon != null
                    ? GameManager.Instance.WeaponManager.ScreenWeapon.Reach
                    : WeaponManager.defaultWeaponReach;
                string reachTag = crosshairEnemy.CurrentHealth <= 0
                    ? "<color=#FF7777>[DEAD]</color>"
                    : (targetDist <= reach
                        ? "<color=#88FF88>[In Reach]</color>"
                        : $"<color=#FFAA66>[{targetDist:F1}m]</color>");

                GUILayout.Label(
                    $"<b>Crosshair ({crosshairEnemy.Name}) {reachTag}:</b> {targetBreakdown} => " +
                    $"<color=#77CCFF><b>Target Mod: {targetMod:+#;-#;0}%</b></color>",
                    CreateRichStyle(13)
                );
            }
            else
            {
                GUILayout.Label("<b>Crosshair Target:</b> <color=#AAAAAA>None</color>", CreateRichStyle(13));
            }

            // Line 3: Last Attack Mid-Swing Roll & Chance vs Roll
            if (lastAttack.HasAttack)
            {
                if (lastAttack.IsIneffectiveMaterial)
                {
                    GUILayout.Label(
                        $"<b>Last Swing vs {lastAttack.TargetName}:</b> <color=#FF7777><b>[INEFFECTIVE MATERIAL — Requires {lastAttack.RequiredMaterialTier}]</b></color>",
                        CreateRichStyle(13)
                    );
                    GUILayout.Label("<b>Accuracy Special Effects:</b> <color=#AAAAAA>Blocked by material tier</color>", CreateRichStyle(13));
                }
                else
                {
                    string outcomeColor = lastAttack.IsHit ? "#88FF88" : "#FF7777";
                    string outcomeText = lastAttack.IsHit ? "HIT" : "MISS";

                    string partName = lastAttack.BodyPart >= 0 && lastAttack.BodyPart <= (int)BodyParts.Feet
                        ? ((BodyParts)lastAttack.BodyPart).ToString()
                        : "Body";
                    string armorSrc = !string.IsNullOrEmpty(lastAttack.ArmorFormulaProvider)
                        ? $" <color=#FFD27F>[{lastAttack.ArmorFormulaProvider}]</color>"
                        : string.Empty;
                    string hitResolverTag = !string.IsNullOrEmpty(lastAttack.SuccessfulHitProvider)
                        ? $" <color=#FFD27F>[{lastAttack.SuccessfulHitProvider}]</color>"
                        : string.Empty;

                    int specialAccTotal = lastAttack.WeaponVsTargetHitMod + lastAttack.DefenderEvadeHitMod +
                                          lastAttack.WeaponAdjHitDelta + lastAttack.BackstabMod +
                                          lastAttack.AdrenalineMod + lastAttack.CritStrikeMod;
                    int rawSum = lastAttack.PreSwingPreAcChance + lastAttack.TargetArmorMod +
                                 lastAttack.SwingToHitMod + specialAccTotal;
                    string clampNote = rawSum != lastAttack.FinalClampedChance ? $" (Raw {rawSum}%->Clamp)" : string.Empty;

                    string swingLabel = !string.IsNullOrEmpty(lastAttack.SwingDirection) ? lastAttack.SwingDirection : "None";

                    GUILayout.Label(
                        $"<b>Last Swing vs {lastAttack.TargetName}:</b> Pre-Armor {lastAttack.PreSwingPreAcChance}% | " +
                        $"{partName} Armor {lastAttack.TargetArmorMod:+#;-#;0}%{armorSrc} | " +
                        $"Swing {swingLabel} ({lastAttack.SwingToHitMod:+#;-#;0}%) | " +
                        $"Special {specialAccTotal:+#;-#;0}% => " +
                        $"<b>Chance {lastAttack.FinalClampedChance}%{clampNote} vs Rolled {lastAttack.RolledValue}</b>{hitResolverTag} " +
                        $"<color={outcomeColor}><b>[{outcomeText}]</b></color>",
                        CreateRichStyle(13)
                    );

                    // Line 4: Dedicated Accuracy Special Effects & Source Attribution
                    string accSpecials = CombatHudFormatter.BuildAccuracySpecialEffectsText(lastAttack);
                    GUILayout.Label($"<b>Accuracy Special Effects:</b> {accSpecials}", CreateRichStyle(13));
                }

                // Line 5: Last Attack Weapon & Damage Breakdown
                string wepLabel = !string.IsNullOrEmpty(lastAttack.WeaponName) ? lastAttack.WeaponName : "Unarmed";
                if (lastAttack.IsHit && lastAttack.DamageDealt > 0)
                {
                    int impliedRoll = CombatHudFormatter.ReconstructWeaponBaseRoll(lastAttack);
                    string dmgSpecials = CombatHudFormatter.BuildDamageSpecialEffectsText(lastAttack);
                    string dmgSwingLabel = !string.IsNullOrEmpty(lastAttack.SwingDirection) ? lastAttack.SwingDirection : "None";
                    int flatSpecialDmg = lastAttack.TargetBonusDamageMod + lastAttack.CustomMaterialVsDamage +
                                         lastAttack.ExternalDamageDelta - lastAttack.DefenderDamageReduction;

                    GUILayout.Label(
                        $"<b>Weapon & Damage ({wepLabel}):</b> Roll ~{impliedRoll} | STR {lastAttack.StrengthDamageMod:+#;-#;0} | " +
                        $"Mat {lastAttack.MaterialDamageMod:+#;-#;0} | Swing {dmgSwingLabel} ({lastAttack.SwingDamageMod:+#;-#;0}) | " +
                        $"Prof/Race {lastAttack.ProfAndRaceDamageMod:+#;-#;0} | Special {flatSpecialDmg:+#;-#;0} => " +
                        $"<color=#88FF88><b>Total Damage: {lastAttack.DamageDealt}</b></color>",
                        CreateRichStyle(13)
                    );

                    // Line 6: Dedicated Damage & On-Hit Special Effects
                    GUILayout.Label($"<b>Damage Special Effects:</b> {dmgSpecials}", CreateRichStyle(13));
                }
                else
                {
                    string reason = lastAttack.IsIneffectiveMaterial ? "Ineffective material" : "No damage dealt";
                    GUILayout.Label(
                        $"<b>Weapon & Damage ({wepLabel}):</b> <color=#AAAAAA>{reason} (0)</color>",
                        CreateRichStyle(13)
                    );
                    GUILayout.Label("<b>Damage Special Effects:</b> <color=#AAAAAA>None</color>", CreateRichStyle(13));
                }
            }
            else
            {
                GUILayout.Label("<b>Last Swing:</b> <color=#AAAAAA>No attacks recorded yet</color>", CreateRichStyle(13));
                GUILayout.Label("<b>Accuracy Special Effects:</b> <color=#AAAAAA>—</color>", CreateRichStyle(13));
                GUILayout.Label("<b>Weapon & Damage:</b> <color=#AAAAAA>—</color>", CreateRichStyle(13));
                GUILayout.Label("<b>Damage Special Effects:</b> <color=#AAAAAA>—</color>", CreateRichStyle(13));
            }

            GUILayout.EndArea();

            if (showFormulas)
                DrawRightMiddleFormulaPanel();
        }

        private static DaggerfallUnityItem GetActivePlayerWeapon(PlayerEntity player)
        {
            WeaponManager wm = GameManager.Instance?.WeaponManager;
            if (wm != null && !wm.UsingRightHand)
            {
                DaggerfallUnityItem left = player.ItemEquipTable?.GetItem(EquipSlots.LeftHand);
                if (left != null && !left.IsShield)
                    return left;
            }
            return player.ItemEquipTable?.GetItem(EquipSlots.RightHand);
        }

        internal static void ResetCrosshairTargetForTest()
        {
            if (instance != null)
            {
                instance.cachedCrosshairEnemy = null;
                instance.cachedCrosshairDistance = 0f;
                instance.nextCrosshairScanTime = 0f;
            }
        }

        internal static EnemyEntity EvaluateCrosshairPersistenceStep(
            EnemyEntity previousEnemy,
            EnemyEntity newlyScannedEnemy,
            float newlyScannedDistance,
            Vector3 cameraPos,
            out float resolvedDistance)
        {
            if (newlyScannedEnemy != null && newlyScannedEnemy.CurrentHealth > 0)
            {
                resolvedDistance = newlyScannedDistance;
                return newlyScannedEnemy;
            }

            if (previousEnemy != null)
            {
                DaggerfallEntityBehaviour prevBeh = previousEnemy.EntityBehaviour;
                if (prevBeh != null)
                {
                    resolvedDistance = Vector3.Distance(cameraPos, prevBeh.transform.position);
                    return previousEnemy;
                }
            }

            resolvedDistance = 0f;
            return null;
        }

        private EnemyEntity FindCrosshairEnemy(out float distance)
        {
            Camera cam = Camera.main;
            Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;

            // Clear cached target only if its underlying Unity behaviour was destroyed/unloaded
            if (cachedCrosshairEnemy != null && cachedCrosshairEnemy.EntityBehaviour == null)
            {
                cachedCrosshairEnemy = null;
                cachedCrosshairDistance = 0f;
            }

            float now = Time.unscaledTime;
            if (now >= nextCrosshairScanTime)
            {
                nextCrosshairScanTime = now + 0.08f;
                EnemyEntity scannedEnemy = null;
                float scannedDist = 0f;

                if (cam != null)
                {
                    float radius = GameManager.Instance?.WeaponManager != null
                        ? GameManager.Instance.WeaponManager.SphereCastRadius
                        : 0.25f;

                    Ray ray = new Ray(cam.transform.position, cam.transform.forward);
                    if (Physics.SphereCast(ray, radius, out RaycastHit hit, 50f, playerLayerMask))
                    {
                        DaggerfallEntityBehaviour beh = hit.transform.GetComponent<DaggerfallEntityBehaviour>();
                        if (beh != null && (beh.EntityType == EntityTypes.EnemyMonster || beh.EntityType == EntityTypes.EnemyClass))
                        {
                            EnemyEntity candidate = beh.Entity as EnemyEntity;
                            if (candidate != null && candidate.CurrentHealth > 0)
                            {
                                scannedEnemy = candidate;
                                scannedDist = hit.distance;
                            }
                        }
                    }
                }

                cachedCrosshairEnemy = EvaluateCrosshairPersistenceStep(
                    cachedCrosshairEnemy, scannedEnemy, scannedDist, camPos, out cachedCrosshairDistance);
            }
            else if (cachedCrosshairEnemy != null && cachedCrosshairEnemy.EntityBehaviour != null && cam != null)
            {
                cachedCrosshairDistance = Vector3.Distance(camPos, cachedCrosshairEnemy.EntityBehaviour.transform.position);
            }

            distance = cachedCrosshairDistance;
            return cachedCrosshairEnemy;
        }

        internal static int ComputeLiveCrosshairHitChance(
            PlayerEntity player,
            EnemyEntity target,
            DaggerfallUnityItem weapon,
            CustomMaterialDefinition weaponMat,
            int liveSkill,
            int matToHit,
            int profToHit,
            int racialToHit,
            int enchantToHit,
            out string breakdown)
        {
            int agiDiff = (player.Stats.LiveAgility - target.Stats.LiveAgility) / 10;
            int luckDiff = (player.Stats.LiveLuck - target.Stats.LiveLuck) / 10;
            int dodgePenalty = -(target.Skills.GetLiveSkillValue(DFCareer.Skills.Dodging) / 4);
            int monsterAdj = (target.EntityType == EntityTypes.EnemyMonster ? 40 : 0) - 50;

            int weaponVsTarget = 0;
            if (weapon != null && weaponMat != null)
                weaponVsTarget = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(weaponMat.ToHitVsTarget, target);

            int adrenaline = FormulaHelper.CalculateAdrenalineRushToHit(player, target);

            int playerBaseSum = liveSkill + matToHit + profToHit + racialToHit + enchantToHit;
            int targetOnlyPreAdj = agiDiff + luckDiff + dodgePenalty + monsterAdj + weaponVsTarget + adrenaline;

            int postAdjFull = weapon != null
                ? FormulaHelper.AdjustWeaponHitChanceMod(player, target, playerBaseSum + targetOnlyPreAdj, 0, weapon)
                : (playerBaseSum + targetOnlyPreAdj);
            int wepAdjDelta = postAdjFull - (playerBaseSum + targetOnlyPreAdj);
            string wepAdjProvider = wepAdjDelta != 0
                ? GetFormulaOverrideProviderTitle(FormulaHookNames.ADJUST_WEAPON_HIT_CHANCE_MOD)
                : null;

            int targetModSum = targetOnlyPreAdj + wepAdjDelta;

            var parts = new List<string>(9)
            {
                $"AgiDiff {agiDiff:+#;-#;0}%",
                $"LuckDiff {luckDiff:+#;-#;0}%",
                $"Dodge {dodgePenalty:+#;-#;0}%",
                $"Base/Monster {monsterAdj:+#;-#;0}%"
            };
            if (adrenaline != 0)
                parts.Add($"Adren {adrenaline:+#;-#;0}%");
            if (weaponVsTarget != 0)
            {
                string src = !string.IsNullOrEmpty(weaponMat?.DisplayName) ? $" [{weaponMat.DisplayName}]" : string.Empty;
                parts.Add($"MatVs {weaponVsTarget:+#;-#;0}%{src}");
            }
            if (wepAdjDelta != 0)
            {
                string src = !string.IsNullOrEmpty(wepAdjProvider) ? $" [{wepAdjProvider}]" : string.Empty;
                parts.Add($"WepAdj {wepAdjDelta:+#;-#;0}%{src}");
            }

            breakdown = string.Join(", ", parts);
            return targetModSum;
        }

        internal static string BuildAccuracySpecialEffectsText(LastPlayerAttackSnapshot snap)
        {
            var effects = new List<string>(8);
            if (snap.WeaponVsTargetHitMod != 0)
            {
                string src = !string.IsNullOrEmpty(snap.WeaponMatSource) ? $" <color=#77CCFF>[{snap.WeaponMatSource}]</color>" : string.Empty;
                effects.Add($"MatVs {snap.WeaponVsTargetHitMod:+#;-#;0}%{src}");
            }
            if (snap.DefenderEvadeHitMod != 0)
            {
                string src = !string.IsNullOrEmpty(snap.DefenderArmorSource) ? $" <color=#77CCFF>[{snap.DefenderArmorSource}]</color>" : string.Empty;
                bool hasSubBreakdown = snap.DefenderTargetEvadeHitMod != 0 || snap.DefenderWeaponTypeEvadeHitMod != 0 || snap.DefenderWeaponMatEvadeHitMod != 0;
                if (hasSubBreakdown)
                {
                    if (snap.DefenderTargetEvadeHitMod != 0)
                        effects.Add($"ArmorVsTarget {snap.DefenderTargetEvadeHitMod:+#;-#;0}%{src}");
                    if (snap.DefenderWeaponTypeEvadeHitMod != 0)
                        effects.Add($"ArmorVsWepType {snap.DefenderWeaponTypeEvadeHitMod:+#;-#;0}%{src}");
                    if (snap.DefenderWeaponMatEvadeHitMod != 0)
                        effects.Add($"ArmorVsMat {snap.DefenderWeaponMatEvadeHitMod:+#;-#;0}%{src}");
                }
                else
                {
                    effects.Add($"TargetArmorEvade {snap.DefenderEvadeHitMod:+#;-#;0}%{src}");
                }
            }
            if (snap.WeaponAdjHitDelta != 0)
            {
                string src = !string.IsNullOrEmpty(snap.WeaponAdjHitProvider) ? $" <color=#FFD27F>[{snap.WeaponAdjHitProvider}]</color>" : string.Empty;
                effects.Add($"WeaponHitAdj {snap.WeaponAdjHitDelta:+#;-#;0}%{src}");
            }
            if (snap.BackstabMod != 0)
                effects.Add($"Backstab {snap.BackstabMod:+#;-#;0}%");
            if (snap.CritStrikeMod != 0)
                effects.Add($"CritStrike {snap.CritStrikeMod:+#;-#;0}%");

            return effects.Count > 0 ? string.Join(" | ", effects) : "<color=#AAAAAA>None</color>";
        }

        internal static int ReconstructWeaponBaseRoll(LastPlayerAttackSnapshot snap)
        {
            // Reverse post-roll operations in exact DFU + CSF order:
            // Final -> (+ DefenderDR) -> (/3 if Backstab) -> (- CustomMatDmg - CustomMatVsDmg - CareerEnemyDmg - MatDmg - StrDmg)
            // -> (/2 if Silver vs Skeleton) -> (*2 if Edged vs Skeleton) -> (- SwingDmg - Prof/RaceDmg)
            int working = snap.DamageDealt + snap.DefenderDamageReduction;
            if (snap.BackstabTriggered)
                working /= 3;

            int postMultFlats = snap.StrengthDamageMod + snap.MaterialDamageMod +
                                snap.CustomMaterialVsDamage + snap.TargetBonusDamageMod;
            working -= postMultFlats;

            if (snap.IsSkeletonSilverDouble)
                working /= 2;
            if (snap.IsSkeletonEdgedHalf)
                working *= 2;
            int preMultFlats = snap.SwingDamageMod + snap.ProfAndRaceDamageMod;
            return Mathf.Max(0, working - preMultFlats);
        }

        internal static string BuildDamageSpecialEffectsText(LastPlayerAttackSnapshot snap)
        {
            var effects = new List<string>(9);
            if (snap.IsSkeletonEdgedHalf)
                effects.Add("Edged vs Skeleton (÷2)");
            if (snap.IsSkeletonSilverDouble)
                effects.Add("Silver vs Skeleton (×2)");
            if (snap.TargetBonusDamageMod != 0)
                effects.Add($"CareerVs {snap.TargetBonusDamageMod:+#;-#;0}");
            if (snap.CustomMaterialVsDamage != 0)
            {
                string src = !string.IsNullOrEmpty(snap.CustomMaterialName) ? $" <color=#77CCFF>[{snap.CustomMaterialName}]</color>" : string.Empty;
                effects.Add($"MatVs {snap.CustomMaterialVsDamage:+#;-#;0}{src}");
            }
            if (snap.BackstabTriggered)
                effects.Add("Backstab (×3)");
            if (snap.DefenderDamageReduction != 0)
            {
                string src = !string.IsNullOrEmpty(snap.DefenderArmorSourceDamage) ? $" <color=#77CCFF>[{snap.DefenderArmorSourceDamage}]</color>" : string.Empty;
                bool hasSubBreakdown = snap.DefenderFlatDamageReduction != 0 || snap.DefenderTargetDamageReduction != 0 ||
                                       snap.DefenderWeaponTypeDamageReduction != 0 || snap.DefenderWeaponMatDamageReduction != 0;
                if (hasSubBreakdown)
                {
                    if (snap.DefenderFlatDamageReduction != 0)
                        effects.Add($"FlatDR {-snap.DefenderFlatDamageReduction:+#;-#;0}{src}");
                    if (snap.DefenderTargetDamageReduction != 0)
                        effects.Add($"ArmorVsTarget {-snap.DefenderTargetDamageReduction:+#;-#;0}{src}");
                    if (snap.DefenderWeaponTypeDamageReduction != 0)
                        effects.Add($"ArmorVsWepType {-snap.DefenderWeaponTypeDamageReduction:+#;-#;0}{src}");
                    if (snap.DefenderWeaponMatDamageReduction != 0)
                        effects.Add($"ArmorVsMat {-snap.DefenderWeaponMatDamageReduction:+#;-#;0}{src}");
                }
                else
                {
                    effects.Add($"TargetDR {-snap.DefenderDamageReduction:+#;-#;0}{src}");
                }
            }
            if (!string.IsNullOrEmpty(snap.ExternalDamageProvider))
                effects.Add($"DmgHook <color=#FFD27F>[{snap.ExternalDamageProvider}]</color>");

            return effects.Count > 0 ? string.Join(", ", effects) : "<color=#AAAAAA>None</color>";
        }
        private static readonly string[] CombatFormulaKeys =
        {
            FormulaHookNames.CALCULATE_ATTACK_DAMAGE,
            FormulaHookNames.CALCULATE_SUCCESSFUL_HIT,
            FormulaHookNames.CALCULATE_WEAPON_TO_HIT,
            FormulaHookNames.ADJUST_WEAPON_HIT_CHANCE_MOD,
            FormulaHookNames.CALCULATE_ARMOR_TO_HIT,
            FormulaHookNames.CALCULATE_STAT_DIFFS_TO_HIT,
            FormulaHookNames.CALCULATE_SKILLS_TO_HIT,
            FormulaHookNames.CALCULATE_ADJUSTMENTS_TO_HIT,
            FormulaHookNames.CALCULATE_SWING_MODIFIERS,
            FormulaHookNames.CALCULATE_PROFICIENCY_MODIFIERS,
            FormulaHookNames.CALCULATE_RACIAL_MODIFIERS,
            FormulaHookNames.CALCULATE_ADRENALINE_RUSH_TO_HIT
        };

        private static void RefreshFormulaPanelCache()
        {
            cachedFormulaLines.Clear();
            IDictionary dict = formulaOverridesField?.GetValue(null) as IDictionary;
            FieldInfo cachedProviderField = null;

            for (int i = 0; i < CombatFormulaKeys.Length; i++)
            {
                string key = CombatFormulaKeys[i];
                string title = null;

                if (dict != null && dict.Contains(key))
                {
                    object entry = dict[key];
                    if (entry != null)
                    {
                        if (cachedProviderField == null)
                            cachedProviderField = entry.GetType().GetField("Provider", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        var provider = cachedProviderField?.GetValue(entry) as DaggerfallWorkshop.Game.Utility.ModSupport.Mod;
                        title = provider != null && !string.IsNullOrEmpty(provider.Title) ? provider.Title : "Unknown";
                    }
                }

                if (string.IsNullOrEmpty(title))
                {
                    cachedFormulaLines.Add($"<color=#B8DBFF>{key}:</color> <color=#CCCCCC>Vanilla (DFU)</color>");
                    continue;
                }

                if ((key == FormulaHookNames.CALCULATE_ATTACK_DAMAGE || key == FormulaHookNames.CALCULATE_SUCCESSFUL_HIT || key == FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE) &&
                    string.Equals(title, CustomSkillFrameworkMod.ModTitle, StringComparison.OrdinalIgnoreCase))
                {
                    string underlying = key == FormulaHookNames.CALCULATE_ATTACK_DAMAGE
                        ? CustomMaterialCombatHooks.chainedAttackDamageProviderTitle
                        : (key == FormulaHookNames.CALCULATE_SUCCESSFUL_HIT
                            ? CustomMaterialCombatHooks.chainedSuccessfulHitProviderTitle
                            : CustomMaterialCombatHooks.chainedAdjustWeaponAttackDamageProviderTitle);
                    string baseOwner = !string.IsNullOrEmpty(underlying) ? underlying : "Vanilla (DFU)";

                    if (key == FormulaHookNames.CALCULATE_SUCCESSFUL_HIT || key == FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE || !CustomMaterialRegistry.HasAnyMaterials)
                    {
                        cachedFormulaLines.Add($"<color=#B8DBFF>{key}:</color> <color=#CCCCCC>{baseOwner}</color> <color=#88FF88>[HUD spy]</color>");
                        continue;
                    }

                    cachedFormulaLines.Add($"<color=#FFD27F>{key}:</color> {title} -> {baseOwner}");
                    continue;
                }

                cachedFormulaLines.Add($"<color=#FFD27F>{key}:</color> {title}");
            }
        }

        private static void DrawRightMiddleFormulaPanel()
        {
            float now = Time.unscaledTime;
            bool hasAnyMats = CustomMaterialRegistry.HasAnyMaterials;
            if (cachedFormulaLines.Count == 0 || now >= nextFormulaRefreshTime || hasAnyMats != lastKnownHasAnyMaterials)
            {
                lastKnownHasAnyMaterials = hasAnyMats;
                nextFormulaRefreshTime = now + 1.0f;
                RefreshFormulaPanelCache();
            }

            float topHudBottom = CombatIncomingHudOverlay.IsVisible ? 210f : 12f;
            float bottomHudTop = IsOutgoingVisible ? (Screen.height - (186f * 1.38f) - 26f) : (Screen.height - 12f);
            float availableBandHeight = Mathf.Max(200f, bottomHudTop - topHudBottom - 16f);

            float panelWidth = 365f;
            float panelHeight = Mathf.Min(availableBandHeight, 44f + cachedFormulaLines.Count * 24f);
            float panelX = Screen.width - panelWidth - 10f;
            float panelY = topHudBottom + Mathf.Max(8f, (availableBandHeight - panelHeight) * 0.5f);

            GUI.Box(new Rect(panelX - 6f, panelY - 4f, panelWidth + 12f, panelHeight + 8f), GUIContent.none);
            GUILayout.BeginArea(new Rect(panelX, panelY, panelWidth, panelHeight));
            GUILayout.Label("<b>Active Combat Formulas (All 12)</b>", CreateRichStyle(13));
            for (int i = 0; i < cachedFormulaLines.Count; i++)
            {
                GUILayout.Label(cachedFormulaLines[i], CreateRichStyle(12));
            }
            GUILayout.EndArea();
        }

        private static GUIStyle CreateRichStyle(int fontSize)
        {
            return DebugGuiStyleCache.GetRichLabel(fontSize, wordWrap: true);
        }
    }
}