using System;
using System.Reflection;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    /// <summary>
    /// Shared UI inspection and label-reading helpers used across Suite 10 coroutine tests
    /// to locate buttons, find list entries, read popup text, and verify 12-slot class rollouts.
    /// </summary>
    internal static class Suite10_UiTestHelpers
    {
        internal static string GetStressSkillId(int idx) => $"CSF.SelfTest.ClassSlot{idx:D2}";
        internal static string GetStressSkillName(int idx) => $"AaaClassSlot{idx:D2}";

        internal static bool VerifyRolloutLabels(SkillsRollout rollout, string[] expectedSlotText, out string mismatchDetail)
        {
            mismatchDetail = string.Empty;
            if (rollout == null)
            {
                mismatchDetail = "SkillsRollout was null";
                return false;
            }

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            TextLabel[] primLabels = typeof(SkillsRollout).GetField("primarySkillLabels", flags)?.GetValue(rollout) as TextLabel[];
            TextLabel[] majLabels = typeof(SkillsRollout).GetField("majorSkillLabels", flags)?.GetValue(rollout) as TextLabel[];
            TextLabel[] minLabels = typeof(SkillsRollout).GetField("minorSkillLabels", flags)?.GetValue(rollout) as TextLabel[];
            if (primLabels == null || majLabels == null || minLabels == null ||
                primLabels.Length < 3 || majLabels.Length < 3 || minLabels.Length < 6)
            {
                mismatchDetail = "Missing primary/major/minor TextLabel arrays";
                return false;
            }

            for (int slot = 0; slot < CustomSkillTestConstants.STRESS_SLOT_COUNT; slot++)
            {
                if (string.IsNullOrEmpty(expectedSlotText[slot]))
                    continue;
                TextLabel lbl = ResolveSlotLabel(slot, primLabels, majLabels, minLabels);
                string actual = lbl?.Text ?? "";
                if (!string.Equals(actual, expectedSlotText[slot], StringComparison.Ordinal))
                {
                    mismatchDetail = $"slot {slot} expected '{expectedSlotText[slot]}', got '{actual}'";
                    return false;
                }
            }
            return true;
        }

        private static TextLabel ResolveSlotLabel(int slot, TextLabel[] primLabels, TextLabel[] majLabels, TextLabel[] minLabels)
        {
            if (slot < 3)
                return primLabels[slot];
            if (slot < 6)
                return majLabels[slot - 3];
            return minLabels[slot - 6];
        }

        internal static Button FindButtonAtY(CustomCharacterSheetWindow sheetWin, float targetX, float targetY)
        {
            if (sheetWin?.NativePanel?.Components == null)
                return null;
            for (int i = 0; i < sheetWin.NativePanel.Components.Count; i++)
            {
                if (sheetWin.NativePanel.Components[i] is Button b &&
                    Mathf.Approximately(b.Position.x, targetX) &&
                    Mathf.Approximately(b.Position.y, targetY))
                {
                    return b;
                }
            }
            return null;
        }

        internal static int FindListBoxItemIndex(ListBox listBox, string exactText)
        {
            if (listBox?.ListItems == null)
                return -1;
            for (int i = 0; i < listBox.ListItems.Count; i++)
            {
                if (string.Equals(listBox.ListItems[i].textLabel?.Text, exactText, StringComparison.Ordinal))
                    return i;
            }
            return -1;
        }

        internal static string ExtractMessageBoxText(DaggerfallMessageBox box)
        {
            if (box == null)
                return string.Empty;

            var sb = new StringBuilder();
            FieldInfo labelField = typeof(DaggerfallMessageBox).GetField("label", BindingFlags.Instance | BindingFlags.NonPublic);
            object rawLabel = labelField?.GetValue(box);
            if (rawLabel is MultiFormatTextLabel mftl && mftl.TextLabels != null)
            {
                for (int i = 0; i < mftl.TextLabels.Count; i++)
                {
                    if (!string.IsNullOrEmpty(mftl.TextLabels[i]?.Text))
                        sb.AppendLine(mftl.TextLabels[i].Text);
                }
            }
            else if (rawLabel is TextLabel lbl && !string.IsNullOrEmpty(lbl.Text))
            {
                sb.AppendLine(lbl.Text);
            }

            if (box.NativePanel?.Components != null)
                CollectPanelLabels(box.NativePanel, sb);
            return sb.ToString();
        }

        private static void CollectPanelLabels(Panel panel, StringBuilder sb)
        {
            if (panel?.Components == null)
                return;
            for (int i = 0; i < panel.Components.Count; i++)
            {
                BaseScreenComponent comp = panel.Components[i];
                if (comp is TextLabel tl && !string.IsNullOrEmpty(tl.Text))
                    sb.AppendLine(tl.Text);
                else if (comp is MultiFormatTextLabel mftl)
                    AppendMultiFormatLabels(mftl, sb);
                else if (comp is Panel subPanel)
                    CollectPanelLabels(subPanel, sb);
            }
        }

        private static void AppendMultiFormatLabels(MultiFormatTextLabel mftl, StringBuilder sb)
        {
            if (mftl?.TextLabels == null)
                return;
            for (int j = 0; j < mftl.TextLabels.Count; j++)
            {
                if (!string.IsNullOrEmpty(mftl.TextLabels[j]?.Text))
                    sb.AppendLine(mftl.TextLabels[j].Text);
            }
        }
    }
}
