using System.Collections.Generic;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Caches reusable <see cref="GUIStyle"/> instances across <c>OnGUI</c> frames to eliminate
    /// per-frame style allocations in the debug inspector and combat HUD overlays.
    /// </summary>
    /// <seealso cref="DebugTableGuiHelper"/>
    internal static class DebugGuiStyleCache
    {
        private struct ColoredStyleKey : System.IEquatable<ColoredStyleKey>
        {
            public int FontSize;
            public uint Rgba;
            public bool WordWrap;

            public bool Equals(ColoredStyleKey other)
            {
                return FontSize == other.FontSize && Rgba == other.Rgba && WordWrap == other.WordWrap;
            }

            public override bool Equals(object obj)
            {
                return obj is ColoredStyleKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = FontSize * 397 ^ (int)Rgba;
                    return (hash * 397) ^ (WordWrap ? 1 : 0);
                }
            }
        }

        private static readonly Dictionary<ColoredStyleKey, GUIStyle> coloredLabelCache =
            new Dictionary<ColoredStyleKey, GUIStyle>();

        private static readonly Dictionary<int, GUIStyle> richLabelCache =
            new Dictionary<int, GUIStyle>();

        private static GUIStyle boldLeftHeaderButtonStyle;
        private static GUIStyle tabButtonStyle;

        public static GUIStyle GetColoredLabel(int fontSize, Color color, bool wordWrap = false)
        {
            Color32 c32 = color;
            uint rgba = ((uint)c32.r << 24) | ((uint)c32.g << 16) | ((uint)c32.b << 8) | c32.a;
            var key = new ColoredStyleKey { FontSize = fontSize, Rgba = rgba, WordWrap = wordWrap };

            if (!coloredLabelCache.TryGetValue(key, out GUIStyle style))
            {
                style = new GUIStyle(GUI.skin.label)
                {
                    richText = false,
                    fontSize = fontSize,
                    wordWrap = wordWrap
                };
                style.normal.textColor = color;
                coloredLabelCache[key] = style;
            }
            return style;
        }

        public static GUIStyle GetRichLabel(int fontSize, bool wordWrap = false)
        {
            int key = wordWrap ? -fontSize : fontSize;
            if (!richLabelCache.TryGetValue(key, out GUIStyle style))
            {
                style = new GUIStyle(GUI.skin.label)
                {
                    richText = true,
                    fontSize = fontSize,
                    wordWrap = wordWrap
                };
                richLabelCache[key] = style;
            }
            return style;
        }

        public static GUIStyle GetBoldLeftHeaderButton()
        {
            if (boldLeftHeaderButtonStyle == null)
            {
                boldLeftHeaderButtonStyle = new GUIStyle(GUI.skin.button)
                {
                    fontSize = 11,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft
                };
            }
            return boldLeftHeaderButtonStyle;
        }

        public static GUIStyle GetTabButton()
        {
            if (tabButtonStyle == null)
            {
                tabButtonStyle = new GUIStyle(GUI.skin.button)
                {
                    richText = true,
                    fontSize = 11
                };
            }
            return tabButtonStyle;
        }
    }
}
