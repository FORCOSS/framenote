using UnityEditor;
using UnityEngine;

namespace Forcoss.FrameNote
{
    internal sealed class NoteTheme
    {
        internal static readonly Color Canvas = new Color32(24, 25, 28, 255);
        internal static readonly Color Slate = new Color32(48, 49, 53, 255);
        internal static readonly Color Paper = new Color32(249, 248, 244, 255);
        internal static readonly Color Rule = new Color32(222, 220, 213, 255);
        internal static readonly Color Ink = new Color32(35, 35, 33, 255);
        internal static readonly Color Grey = new Color32(102, 102, 98, 255);
        internal static readonly Color Mist = new Color32(187, 187, 191, 255);
        internal static readonly Color Accent = new Color32(255, 122, 74, 255);
        internal static readonly Color Rust = new Color32(171, 57, 15, 255);
        internal static readonly Color Peach = new Color32(255, 232, 214, 255);

        internal readonly GUIStyle Body = Label(14, Ink);
        internal readonly GUIStyle Heading = Label(24, Ink, true);
        internal readonly GUIStyle Brand = Label(17, Paper, true);
        internal readonly GUIStyle Light = Label(12, Mist);
        internal readonly GUIStyle Muted = Label(12, Grey);
        internal readonly GUIStyle Small = Label(12, Ink, true);
        internal readonly GUIStyle Ghost = Label(13, Grey, true, true);
        internal readonly GUIStyle Message = Label(12, Rust);
        internal readonly GUIStyle Text = Label(15, Ink);
        internal readonly GUIStyle Primary = Label(14, Paper, true, true);
        internal readonly GUIStyle Center = Label(12, Ink, true, true);
        internal readonly GUIStyle Tool = Label(12, Paper, true, true);

        internal NoteTheme()
        {
            Message.wordWrap = true;
            Text.wordWrap = true;
            Text.alignment = TextAnchor.UpperLeft;
            Text.padding = new RectOffset(2, 2, 6, 8);
        }

        private static GUIStyle Label(int size, Color color, bool bold = false, bool center = false)
        {
            var style = new GUIStyle
            {
                font = GUI.skin.label.font,
                fontSize = size,
                fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                alignment = center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };
            style.normal.textColor = style.focused.textColor = style.active.textColor = style.hover.textColor = color;
            return style;
        }

        internal bool Button(Rect rect, string label, Color fill, GUIStyle style = null)
        {
            if (GUI.enabled && rect.Contains(Event.current.mousePosition))
                fill = Color.Lerp(fill, fill.grayscale > 0.5f ? Color.black : Color.white, 0.1f);
            Box(rect, fill, 8);
            if (GUI.enabled && !Application.isBatchMode)
                EditorGUIUtility.AddCursorRect(rect, MouseCursor.Link);
            return GUI.Button(rect, label, style ?? Center);
        }

        internal static void Box(Rect rect, Color color, int radius = 5)
        {
            if (Event.current.type == EventType.Repaint)
                GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, radius);
        }
    }
}
