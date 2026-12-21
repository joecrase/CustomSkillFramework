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

        /// <summary>Gets the most recently hovered item across inventory and trade grids.</summary>
        internal static DaggerfallUnityItem LastHoveredItem => lastHoveredItem;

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
        /// so custom-material armors and shields display their resolved armor rating.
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

            TextFile.Token[] tokens = ItemHelper.GetItemInfo(lastHoveredItem, DaggerfallUnity.Instance.TextProvider);
            MacroHelper.ExpandMacros(ref tokens, lastHoveredItem);
            if (!PatchArmorRatingTokens(tokens, lastHoveredItem, mat, trimLeadingWhitespace: false))
                return;

            msgBox.SetTextTokens(tokens, null, false);

            // SetTextTokens resets nextMessageBox in DFU; re-attach the custom material / enchantment powers popup
            CustomSkillItemTooltipHook.InjectCustomEnchantmentsIntoInfoMessageBox(msgBox);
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
            if (panelLabel != null && NeedsArmorLinePatch(panelLabel, lastHoveredItem, mat))
                ApplyCustomMaterialInfoPanelTokens(panelLabel, lastHoveredItem, mat);
        }

        private static bool NeedsArmorLinePatch(MultiFormatTextLabel panelLabel, DaggerfallUnityItem item, CustomMaterialDefinition mat)
        {
            var labels = panelLabel.TextLabels;
            if (labels == null)
                return false;

            int baseShieldAr = item.IsShield ? item.GetShieldArmorValue() : 0;
            int effectiveShieldAr = item.IsShield ? CustomMaterialDefenseResolver.ResolveEffectiveShieldArmorValue(item, mat) : 0;
            string expectedToken = item.IsShield
                ? (effectiveShieldAr != baseShieldAr ? $"{baseShieldAr:+0;-0;0} to armor" : null)
                : "0 to armor";
            if (string.IsNullOrEmpty(expectedToken))
                return false;

            for (int i = 0; i < labels.Count; i++)
            {
                string lineText = labels[i]?.Text;
                if (lineText != null && lineText.IndexOf(expectedToken, StringComparison.Ordinal) >= 0)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Expands <see cref="ItemHelper.GetItemInfo"/> tokens for <paramref name="item"/> and patches
        /// custom armor or shield armor rating lines onto <paramref name="label"/>.
        /// </summary>
        internal static void ApplyCustomMaterialInfoPanelTokens(
            MultiFormatTextLabel label,
            DaggerfallUnityItem item,
            CustomMaterialDefinition mat)
        {
            if (label == null || item == null || mat == null || DaggerfallUnity.Instance == null)
                return;

            TextFile.Token[] tokens = ItemHelper.GetItemInfo(item, DaggerfallUnity.Instance.TextProvider);
            MacroHelper.ExpandMacros(ref tokens, item);
            PatchArmorRatingTokens(tokens, item, mat, trimLeadingWhitespace: true);
            label.SetText(tokens);
        }

        /// <summary>
        /// Replaces DFU's vanilla <c>0 to armor</c> (armor) or <c>+N to armor</c> (shields with non-zero
        /// <see cref="CustomMaterialDefinition.ShieldArmorRating"/>) tokens in place.
        /// </summary>
        private static bool PatchArmorRatingTokens(
            TextFile.Token[] tokens,
            DaggerfallUnityItem item,
            CustomMaterialDefinition mat,
            bool trimLeadingWhitespace)
        {
            bool patched = false;
            int effectiveArmorAr = item.IsShield ? 0 : CustomMaterialRriCompat.ResolveEffectiveArmorRating(item, mat.ArmorRating);
            int baseShieldAr = item.IsShield ? item.GetShieldArmorValue() : 0;
            int effectiveShieldAr = item.IsShield ? CustomMaterialDefenseResolver.ResolveEffectiveShieldArmorValue(item, mat) : 0;

            string oldSegment = null;
            string newSegment = null;
            if (item.IsShield && effectiveShieldAr != baseShieldAr)
            {
                oldSegment = $"{baseShieldAr:+0;-0;0} to armor";
                newSegment = $"{effectiveShieldAr:+0;-0;0} to armor";
            }
            else if (!item.IsShield && item.ItemGroup == ItemGroups.Armor && effectiveArmorAr != 0)
            {
                oldSegment = "0 to armor";
                newSegment = $"{effectiveArmorAr:+0;-0;0} to armor";
            }

            for (int i = 0; i < tokens.Length; i++)
            {
                if (trimLeadingWhitespace && tokens[i].formatting == TextFile.Formatting.JustifyCenter)
                    tokens[i].formatting = TextFile.Formatting.NewLine;

                if (tokens[i].text != null)
                {
                    if (trimLeadingWhitespace)
                        tokens[i].text = tokens[i].text.TrimStart();

                    if (oldSegment != null && tokens[i].text.IndexOf(oldSegment, StringComparison.Ordinal) >= 0)
                    {
                        tokens[i].text = tokens[i].text.Replace(oldSegment, newSegment);
                        patched = true;
                    }
                }
            }
            return patched;
        }
    }
}
