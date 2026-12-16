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
                CustomMaterialInventoryUiHook.TickEquipChangeSync(player);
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
                        hash = hash * 31 + item.NativeMaterialValue;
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
            if (item == null || !CustomMaterialRegistry.HasAnyMaterials)
                return;

            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (mat == null)
                return;

            DaggerfallInventoryWindow activeInv = DaggerfallUI.UIManager?.TopWindow as DaggerfallInventoryWindow;
            if (activeInv == null || itemInfoPanelLabelField == null)
                return;

            MultiFormatTextLabel label = itemInfoPanelLabelField.GetValue(activeInv) as MultiFormatTextLabel;
            if (label == null)
                return;

            ApplyCustomMaterialInfoPanelTokens(label, item, mat);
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

            string formattedAr = mat.ArmorRating.ToString("+0;-0;0");
            for (int i = 0; i < tokens.Length; i++)
            {
                if (tokens[i].formatting == TextFile.Formatting.JustifyCenter)
                    tokens[i].formatting = TextFile.Formatting.NewLine;

                if (tokens[i].text != null)
                {
                    tokens[i].text = tokens[i].text.TrimStart();
                    if ((item.ItemGroup == ItemGroups.Armor || item.IsShield) && mat.ArmorRating != 0)
                    {
                        tokens[i].text = tokens[i].text.Replace("0 to armor", $"{formattedAr} to armor");
                    }
                }
            }

            label.SetText(tokens);
        }
    }
}
