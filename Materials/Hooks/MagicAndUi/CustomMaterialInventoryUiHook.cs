using System;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Utility;

namespace CustomSkillFramework
{
    internal sealed class CustomMaterialUiSyncBehaviour : MonoBehaviour
    {
        private void Update()
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player != null)
            {
                CustomMaterialInventoryUiHook.TickEquipChangeSync(player);
                CustomMaterialInventoryUiHook.TickInfoPanelSync();
            }
        }

        private void LateUpdate()
        {
            // Run after WeaponManager.Update() so FPSWeapon.MetalType and Tint are not overwritten before OnGUI()
            CustomMaterialWeaponVisualHook.SyncScreenWeaponVisuals();
        }
    }


    internal static class CustomMaterialInventoryUiHook
    {
        private static readonly FieldInfo itemInfoPanelLabelField =
            typeof(DaggerfallInventoryWindow).GetField("itemInfoPanelLabel", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static bool isInitialized = false;
        private static int lastEquipTableSignature = 0;
        private static bool hasEquipTableSignature = false;
        private static DaggerfallUnityItem lastHoveredItem = null;

        public static void Initialize(GameObject hostObject = null)
        {
            if (isInitialized)
                return;

            if (hostObject != null && hostObject.GetComponent<CustomMaterialUiSyncBehaviour>() == null)
                hostObject.AddComponent<CustomMaterialUiSyncBehaviour>();

            CustomMaterialTextProviderWrapper.EnsureInstalled();
            DaggerfallUnity.OnSetTextProvider += CustomMaterialTextProviderWrapper.EnsureInstalled;
            WindowRouter.OnWindowPushed<DaggerfallInventoryWindow>(OnInventoryWindowPushed);
            WindowRouter.OnWindowPushed<DaggerfallTradeWindow>(OnTradeWindowPushed);
            WindowRouter.OnMessageBoxOver<DaggerfallInventoryWindow>(OnItemInfoMessageBoxOpened);
            WindowRouter.OnMessageBoxOver<DaggerfallTradeWindow>(OnItemInfoMessageBoxOpened);
            isInitialized = true;
        }

        public static void ResetEquipTracking()
        {
            hasEquipTableSignature = false;
            lastEquipTableSignature = 0;
        }

        public static void TickEquipChangeSync(PlayerEntity player)
        {
            if (player?.ItemEquipTable?.EquipTable == null)
                return;

            if (!CustomMaterialRegistry.HasAnyMaterials && CustomMaterialEquipmentTracker.GetEquippedCustomMaterials().Count == 0)
                return;

            int sig = ComputeEquipTableSignature(player.ItemEquipTable.EquipTable);
            if (hasEquipTableSignature && sig == lastEquipTableSignature)
                return;

            lastEquipTableSignature = sig;
            hasEquipTableSignature = true;

            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(player);

            if (DaggerfallUI.UIManager?.TopWindow is DaggerfallInventoryWindow invWin)
                invWin.Refresh(refreshPaperDoll: true);
        }

        private static int ComputeEquipTableSignature(DaggerfallUnityItem[] equipTable)
        {
            unchecked
            {
                int hash = 17;
                for (int i = 0; i < equipTable.Length; i++)
                {
                    DaggerfallUnityItem item = equipTable[i];
                    if (item != null)
                    {
                        hash = hash * 31 + item.UID.GetHashCode();
                        hash = hash * 31 + CustomMaterialRriCompat.ResolveRawMaterialValue(item);
                    }
                    else
                    {
                        hash = hash * 31;
                    }
                }
                return hash;
            }
        }

        private static void OnInventoryWindowPushed(DaggerfallInventoryWindow invWin)
        {
            if (invWin == null)
                return;

            invWin.OnItemHover -= OnInventoryItemHover;
            invWin.OnItemHover += OnInventoryItemHover;

            if (invWin.NativePanel != null)
            {
                invWin.NativePanel.OnMouseClick -= OnInventoryPanelClicked;
                invWin.NativePanel.OnMouseClick += OnInventoryPanelClicked;
                invWin.NativePanel.OnRightMouseClick -= OnInventoryPanelClicked;
                invWin.NativePanel.OnRightMouseClick += OnInventoryPanelClicked;
            }

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player != null)
            {
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(player);
                CustomMaterialItemTintHelper.SyncAllPlayerItemTints(player);
                if (invWin.LootTarget?.Items != null)
                    CustomMaterialItemTintHelper.SyncItemCollectionTints(invWin.LootTarget.Items);
                if (player.ItemEquipTable?.EquipTable != null)
                {
                    lastEquipTableSignature = ComputeEquipTableSignature(player.ItemEquipTable.EquipTable);
                    hasEquipTableSignature = true;
                }
                invWin.Refresh(refreshPaperDoll: true);
            }
        }

        private static void OnInventoryPanelClicked(BaseScreenComponent sender, UnityEngine.Vector2 position)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player != null)
                TickEquipChangeSync(player);

            TickInfoPanelSync();
        }
        private static void OnTradeWindowPushed(DaggerfallTradeWindow tradeWin)
        {
            if (tradeWin == null)
                return;

            tradeWin.OnItemHover -= OnInventoryItemHover;
            tradeWin.OnItemHover += OnInventoryItemHover;
        }

        private static void OnInventoryItemHover(DaggerfallUnityItem item, DaggerfallInventoryWindow.ItemHoverLocation loc)
        {
            lastHoveredItem = item;
            if (item == null || !CustomMaterialRegistry.HasAnyMaterials)
                return;

            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (mat == null)
                return;

            IUserInterfaceWindow top = DaggerfallUI.UIManager?.TopWindow;
            DaggerfallInventoryWindow activeInv = top as DaggerfallInventoryWindow
                ?? (top as DaggerfallMessageBox)?.PreviousWindow as DaggerfallInventoryWindow;
            if (activeInv == null || itemInfoPanelLabelField == null)
                return;

            MultiFormatTextLabel label = itemInfoPanelLabelField.GetValue(activeInv) as MultiFormatTextLabel;
            if (label == null)
                return;

            ApplyCustomMaterialInfoPanelTokens(label, item, mat);
        }

        /// <summary>
        /// Patches Info-mode <see cref="DaggerfallMessageBox"/> popups opened over inventory or trade windows
        /// so custom-material armors display their scaled armor rating instead of <c>0 to armor rating</c>.
        /// </summary>
        private static void OnItemInfoMessageBoxOpened(DaggerfallMessageBox msgBox)
        {
            if (msgBox == null || lastHoveredItem == null || !CustomMaterialRegistry.HasAnyMaterials || DaggerfallUnity.Instance == null)
                return;

            if (lastHoveredItem.ItemGroup != ItemGroups.Armor && !lastHoveredItem.IsShield)
                return;

            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(lastHoveredItem);
            if (mat == null)
                return;

            // R&R-Items custom armors return 0 base AR in DFU's Info popup and require proportional Mail/Brigandine scaling.
            int effectiveAr = CustomMaterialRriCompat.ResolveEffectiveArmorRating(lastHoveredItem, mat.ArmorRating);
            if (effectiveAr == 0)
                return;

            TextFile.Token[] tokens = ItemHelper.GetItemInfo(lastHoveredItem, DaggerfallUnity.Instance.TextProvider);
            MacroHelper.ExpandMacros(ref tokens, lastHoveredItem);
            string formattedAr = effectiveAr.ToString("+0;-0;0");
            for (int i = 0; i < tokens.Length; i++)
            {
                if (tokens[i].text != null)
                    tokens[i].text = tokens[i].text.Replace("0 to armor", $"{formattedAr} to armor");
            }
            msgBox.SetTextTokens(tokens, null, false);

            TickInfoPanelSync();
        }

        /// <summary>
        /// Keeps <c>DaggerfallInventoryWindow.itemInfoPanelLabel</c> synced for <see cref="lastHoveredItem"/>
        /// both when <see cref="DaggerfallInventoryWindow"/> is active and when an Info-mode
        /// <see cref="DaggerfallMessageBox"/> is open over it.
        /// </summary>
        internal static void TickInfoPanelSync()
        {
            if (lastHoveredItem == null || !CustomMaterialRegistry.HasAnyMaterials || itemInfoPanelLabelField == null)
                return;

            IUserInterfaceWindow top = DaggerfallUI.UIManager?.TopWindow;
            DaggerfallInventoryWindow invWin = top as DaggerfallInventoryWindow
                ?? (top as DaggerfallMessageBox)?.PreviousWindow as DaggerfallInventoryWindow;
            if (invWin == null)
                return;

            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(lastHoveredItem);
            if (mat == null)
                return;

            MultiFormatTextLabel panelLabel = itemInfoPanelLabelField.GetValue(invWin) as MultiFormatTextLabel;
            if (panelLabel != null && HasUnpatchedZeroArmorLine(panelLabel))
                ApplyCustomMaterialInfoPanelTokens(panelLabel, lastHoveredItem, mat);
        }

        private static bool HasUnpatchedZeroArmorLine(MultiFormatTextLabel panelLabel)
        {
            var labels = panelLabel.TextLabels;
            if (labels == null)
                return false;

            for (int i = 0; i < labels.Count; i++)
            {
                string lineText = labels[i]?.Text;
                if (lineText != null && lineText.IndexOf("0 to armor", StringComparison.Ordinal) >= 0)
                    return true;
            }
            return false;
        }

        internal static void ApplyCustomMaterialInfoPanelTokens(
            MultiFormatTextLabel label,
            DaggerfallUnityItem item,
            CustomMaterialDefinition mat)
        {
            if (label == null || item == null || mat == null || DaggerfallUnity.Instance == null)
                return;

            TextFile.Token[] tokens = ItemHelper.GetItemInfo(item, DaggerfallUnity.Instance.TextProvider);
            MacroHelper.ExpandMacros(ref tokens, item);

            int effectiveAr = CustomMaterialRriCompat.ResolveEffectiveArmorRating(item, mat.ArmorRating);
            string formattedAr = effectiveAr.ToString("+0;-0;0");
            for (int i = 0; i < tokens.Length; i++)
            {
                if (tokens[i].formatting == TextFile.Formatting.JustifyCenter)
                    tokens[i].formatting = TextFile.Formatting.NewLine;

                if (tokens[i].text != null)
                {
                    tokens[i].text = tokens[i].text.TrimStart();
                    if ((item.ItemGroup == ItemGroups.Armor || item.IsShield) && effectiveAr != 0)
                    {
                        tokens[i].text = tokens[i].text.Replace("0 to armor", $"{formattedAr} to armor");
                    }
                }
            }

            label.SetText(tokens);
        }
    }
}
