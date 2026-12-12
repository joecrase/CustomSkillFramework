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
    public struct LastPlayerAttackSnapshot
    {
        public bool HasAttack;
        public bool IsIneffectiveMaterial;
        public string RequiredMaterialTier;
        public string TargetName;
        public string WeaponName;
        public string SwingDirection;
        public int SwingToHitMod;
        public int SwingDamageMod;
        public int BodyPart;
        public int TargetArmorMod;
        public int MaterialTargetToHitMod;
        public int BackstabMod;
        public int AdrenalineMod;
        public int CritStrikeMod;
        public int FinalClampedChance;
        public int RolledValue;
        public bool IsHit;
        public int StrengthDamageMod;
        public int MaterialDamageMod;
        public int ProfAndRaceDamageMod;
        public int TargetBonusDamageMod;
        public int DamageDealt;
    }


    public class CombatToHitHudOverlay : MonoBehaviour
    {
        private static readonly FieldInfo formulaOverridesField =
            typeof(FormulaHelper).GetField("overrides", BindingFlags.Static | BindingFlags.NonPublic);

        private static CombatToHitHudOverlay instance;
        private static LastPlayerAttackSnapshot lastAttack;

        private static readonly List<string> cachedFormulaLines = new List<string>(12);
        private static float nextFormulaRefreshTime = 0f;
        private static bool lastKnownHasAnyMaterials = false;

        private bool isVisible = false;
        private int playerLayerMask = ~0;
        private EnemyEntity cachedCrosshairEnemy = null;
        private float cachedCrosshairDistance = 0f;
        private float nextCrosshairScanTime = 0f;

        public static bool IsVisible => instance != null && instance.isVisible;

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

        public static bool Toggle()
        {
            if (instance == null)
                return false;

            instance.isVisible = !instance.isVisible;
            if (instance.isVisible)
                CustomMaterialFormulaHooks.EnsureOverridesInstalledForHud();

            CustomSkillFrameworkMod.LogTrace($"CombatToHitHudOverlay toggled: isVisible={instance.isVisible}.");
            return instance.isVisible;
        }

        public static void RecordLastPlayerAttack(LastPlayerAttackSnapshot snapshot)
        {
            snapshot.HasAttack = true;
            lastAttack = snapshot;
        }

        public static void UpdateLastPlayerDamage(
            int damage,
            string weaponName = null,
            int strDmg = 0,
            int matDmg = 0,
            int swingDmg = 0,
            int profRaceDmg = 0,
            int targetVsDmg = 0)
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
            lastAttack.TargetBonusDamageMod = targetVsDmg;
        }


        private void Start()
        {
            int playerLayer = LayerMask.NameToLayer("Player");
            playerLayerMask = playerLayer >= 0 ? ~(1 << playerLayer) : ~0;
        }

        private void OnGUI()
        {
            if (!isVisible)
                return;

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return;

            float hudWidth = Mathf.Min(700f, Screen.width * 0.52f);
            float hudHeight = 136f;
            float x = (Screen.width - hudWidth) * 0.5f;
            float y = Screen.height - (hudHeight * 1.75f) - 22f;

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
            int agilityStandAlone = FormulaHelper.ToHitModifier(player.Stats.LiveAgility);
            int enchantToHit = player.ChanceToHitModifier;
            int baseToHit = liveSkill + matToHit + profMods.toHitMod + racialMods.toHitMod + agilityStandAlone + enchantToHit;

            GUILayout.Label(
                $"<b>Base:</b> {skillName} {liveSkill}% | Mat {matToHit:+#;-#;0}% | Prof {profMods.toHitMod:+#;-#;0}% | " +
                $"Race {racialMods.toHitMod:+#;-#;0}% | Agi {agilityStandAlone:+#;-#;0}% | Ench {enchantToHit:+#;-#;0}% => " +
                $"<color=#88FF88><b>{baseToHit}%</b></color>",
                CreateRichStyle(13)
            );



            // Line 2: Crosshair Target Hit Chance
            EnemyEntity crosshairEnemy = FindCrosshairEnemy(out float targetDist);
            if (crosshairEnemy != null)
            {
                int targetChance = ComputeLiveCrosshairHitChance(
                    player, crosshairEnemy, activeWeapon, weaponCustomMat,
                    liveSkill, matToHit, profMods.toHitMod, racialMods.toHitMod, enchantToHit,
                    out string targetBreakdown);

                float reach = GameManager.Instance?.WeaponManager?.ScreenWeapon != null
                    ? GameManager.Instance.WeaponManager.ScreenWeapon.Reach
                    : WeaponManager.defaultWeaponReach;
                string reachTag = targetDist <= reach
                    ? "<color=#88FF88>[In Reach]</color>"
                    : $"<color=#FFAA66>[{targetDist:F1}m]</color>";

                GUILayout.Label(
                    $"<b>Crosshair ({crosshairEnemy.Name}) {reachTag}:</b> {targetBreakdown} => " +
                    $"<color=#77CCFF><b>Est. Hit: {targetChance}%</b></color>",
                    CreateRichStyle(13)
                );
            }
            else
            {
                GUILayout.Label("<b>Crosshair Target:</b> <color=#AAAAAA>None</color>", CreateRichStyle(13));
            }

            // Line 3: Last Attack Mid-Swing Buffs, Situational Rolls & Chance vs Roll
            if (lastAttack.HasAttack)
            {
                if (lastAttack.IsIneffectiveMaterial)
                {
                    GUILayout.Label(
                        $"<b>Last Swing vs {lastAttack.TargetName}:</b> <color=#FF7777><b>[INEFFECTIVE MATERIAL — Requires {lastAttack.RequiredMaterialTier}]</b></color>",
                        CreateRichStyle(13)
                    );
                }
                else
                {
                    string outcomeColor = lastAttack.IsHit ? "#88FF88" : "#FF7777";
                    string outcomeText = lastAttack.IsHit ? "HIT" : "MISS";

                    string matVsStr = lastAttack.MaterialTargetToHitMod != 0
                        ? $"MatVs {lastAttack.MaterialTargetToHitMod:+#;-#;0}%"
                        : "MatVs +0% <color=#AAAAAA>[NONE]</color>";
                    string backstabStr = lastAttack.BackstabMod != 0
                        ? $"Backstab {lastAttack.BackstabMod:+#;-#;0}%"
                        : "Backstab +0% <color=#AAAAAA>[NONE]</color>";
                    string adrenStr = lastAttack.AdrenalineMod != 0
                        ? $"Adren {lastAttack.AdrenalineMod:+#;-#;0}%"
                        : "Adren +0% <color=#AAAAAA>[NONE]</color>";
                    string critStr = lastAttack.CritStrikeMod != 0
                        ? $"Crit {lastAttack.CritStrikeMod:+#;-#;0}%"
                        : "Crit +0% <color=#AAAAAA>[NONE]</color>";

                    string partName = lastAttack.BodyPart >= 0 && lastAttack.BodyPart <= (int)BodyParts.Feet
                        ? ((BodyParts)lastAttack.BodyPart).ToString()
                        : "Body";

                    GUILayout.Label(
                        $"<b>Last Swing vs {lastAttack.TargetName}:</b> {lastAttack.SwingDirection} ({lastAttack.SwingToHitMod:+#;-#;0}%) | " +
                        $"{partName} AC {lastAttack.TargetArmorMod:+#;-#;0}% | {matVsStr} | {backstabStr} | {adrenStr} | {critStr} => " +
                        $"<b>Chance {lastAttack.FinalClampedChance}% vs Rolled {lastAttack.RolledValue}</b> " +
                        $"<color={outcomeColor}><b>[{outcomeText}]</b></color>",
                        CreateRichStyle(13)
                    );
                }

                // Line 4: Last Attack Weapon & Damage Breakdown (persists until next swing)
                string wepLabel = !string.IsNullOrEmpty(lastAttack.WeaponName) ? lastAttack.WeaponName : "Unarmed";
                if (lastAttack.IsHit && lastAttack.DamageDealt > 0)
                {
                    int knownFlatMods = lastAttack.StrengthDamageMod + lastAttack.MaterialDamageMod +
                                        lastAttack.SwingDamageMod + lastAttack.ProfAndRaceDamageMod +
                                        lastAttack.TargetBonusDamageMod;
                    int impliedRoll = Mathf.Max(0, lastAttack.DamageDealt - knownFlatMods);

                    GUILayout.Label(
                        $"<b>Weapon & Damage ({wepLabel}):</b> Roll ~{impliedRoll} | STR {lastAttack.StrengthDamageMod:+#;-#;0} | " +
                        $"Mat {lastAttack.MaterialDamageMod:+#;-#;0} | Swing {lastAttack.SwingDamageMod:+#;-#;0} | " +
                        $"Prof/Race {lastAttack.ProfAndRaceDamageMod:+#;-#;0} | TargetVs {lastAttack.TargetBonusDamageMod:+#;-#;0} => " +
                        $"<color=#88FF88><b>Total Damage: {lastAttack.DamageDealt}</b></color>",
                        CreateRichStyle(13)
                    );
                }
                else
                {
                    string reason = lastAttack.IsIneffectiveMaterial ? "Ineffective material" : "No damage dealt";
                    GUILayout.Label(
                        $"<b>Weapon & Damage ({wepLabel}):</b> <color=#AAAAAA>{reason} (0)</color>",
                        CreateRichStyle(13)
                    );
                }
            }
            else
            {
                GUILayout.Label("<b>Last Swing:</b> <color=#AAAAAA>No attacks recorded yet</color>", CreateRichStyle(13));
                GUILayout.Label("<b>Weapon & Damage:</b> <color=#AAAAAA>—</color>", CreateRichStyle(13));
            }

            GUILayout.EndArea();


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

        private EnemyEntity FindCrosshairEnemy(out float distance)
        {
            float now = Time.unscaledTime;
            if (now < nextCrosshairScanTime)
            {
                if (cachedCrosshairEnemy != null && cachedCrosshairEnemy.CurrentHealth > 0)
                {
                    distance = cachedCrosshairDistance;
                    return cachedCrosshairEnemy;
                }
                distance = 0f;
                return null;
            }

            nextCrosshairScanTime = now + 0.08f;
            cachedCrosshairEnemy = null;
            cachedCrosshairDistance = 0f;

            Camera cam = Camera.main;
            if (cam == null)
            {
                distance = 0f;
                return null;
            }

            float radius = GameManager.Instance?.WeaponManager != null
                ? GameManager.Instance.WeaponManager.SphereCastRadius
                : 0.25f;

            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            if (Physics.SphereCast(ray, radius, out RaycastHit hit, 50f, playerLayerMask))
            {
                DaggerfallEntityBehaviour beh = hit.transform.GetComponent<DaggerfallEntityBehaviour>();
                if (beh != null && (beh.EntityType == EntityTypes.EnemyMonster || beh.EntityType == EntityTypes.EnemyClass))
                {
                    cachedCrosshairEnemy = beh.Entity as EnemyEntity;
                    cachedCrosshairDistance = hit.distance;
                }
            }

            distance = cachedCrosshairDistance;
            return cachedCrosshairEnemy;
        }

        private static int ComputeLiveCrosshairHitChance(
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
            // Chest (index 2) is representative of average target body-part armor
            int chestArmor = FormulaHelper.CalculateArmorToHit(target, (int)BodyParts.Chest);
            int customVsTarget = 0;
            if (weapon != null && weaponMat != null)
                customVsTarget += CustomMaterialTargetResolver.ResolveTargetDictionaryValue(weaponMat.ToHitVsTarget, target);
            customVsTarget += CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(target, player, (int)BodyParts.Chest, weapon);
            int adrenaline = FormulaHelper.CalculateAdrenalineRushToHit(player, target);
            int rawChance = liveSkill + matToHit + profToHit + racialToHit + enchantToHit +
            agiDiff + luckDiff + chestArmor + dodgePenalty + monsterAdj + customVsTarget + adrenaline;
            int clamped = Mathf.Clamp(rawChance, 3, 97);
            breakdown =
            $"AgiDiff {agiDiff:+#;-#;0}%, LuckDiff {luckDiff:+#;-#;0}%, ChestAC {chestArmor:+#;-#;0}%, " +
            $"Dodge {dodgePenalty:+#;-#;0}%, Base/Monster {monsterAdj:+#;-#;0}%" +
            (customVsTarget != 0 ? $", MatVs {customVsTarget:+#;-#;0}%" : string.Empty) +
            (adrenaline != 0 ? $", Adren {adrenaline:+#;-#;0}%" : string.Empty);
            return clamped;
        }
        private static readonly string[] CombatFormulaKeys =
        {
            "CalculateAttackDamage",
            "CalculateSuccessfulHit",
            "CalculateWeaponToHit",
            "AdjustWeaponHitChanceMod",
            "CalculateArmorToHit",
            "CalculateStatDiffsToHit",
            "CalculateSkillsToHit",
            "CalculateAdjustmentsToHit",
            "CalculateSwingModifiers",
            "CalculateProficiencyModifiers",
            "CalculateRacialModifiers",
            "CalculateAdrenalineRushToHit"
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

                if ((key == "CalculateAttackDamage" || key == "CalculateSuccessfulHit") &&
                    string.Equals(title, CustomSkillFrameworkMod.ModTitle, StringComparison.OrdinalIgnoreCase))
                {
                    string underlying = key == "CalculateAttackDamage"
                        ? CustomMaterialCombatHooks.chainedAttackDamageProviderTitle
                        : CustomMaterialCombatHooks.chainedSuccessfulHitProviderTitle;
                    string baseOwner = !string.IsNullOrEmpty(underlying) ? underlying : "Vanilla (DFU)";

                    if (key == "CalculateSuccessfulHit" || !CustomMaterialRegistry.HasAnyMaterials)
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

            float panelWidth = 365f;
            float panelHeight = Mathf.Min(Screen.height * 0.78f, 44f + cachedFormulaLines.Count * 24f);
            float panelX = Screen.width - panelWidth - 10f;
            float panelY = (Screen.height - panelHeight) * 0.5f;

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