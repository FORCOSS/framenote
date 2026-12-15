using UnityEditor;
using UnityEngine;
using static Forcoss.FrameNote.NoteTheme;

namespace Forcoss.FrameNote
{
    internal sealed partial class FeedbackWindow
    {
        private readonly Color32[] _colors =
        {
            new(255, 223, 43, 255), new(255, 104, 96, 255), new(79, 227, 216, 255), new(252, 251, 247, 255)
        };
        private int _selected;
        private string _metadata;
        private string _resolution;
        private string _number;

        private void DrawContent(Vector2 size)
        {
            _theme ??= new NoteTheme();
            _metadata ??= $"{Clock(_note.playSeconds)}    /    Frame {_note.frame:N0}";
            _resolution ??= $"{_note.width} × {_note.height}";
            _number ??= $"Note {_savedCount + 1:00}";
            float split = size.x - Mathf.Clamp(size.x * 0.32f, 268, 370);
            float margin = size.x < 850 ? 16 : 24;
            EditorGUI.DrawRect(new Rect(0, 0, split, size.y), NoteTheme.Canvas);
            EditorGUI.DrawRect(new Rect(split, 0, size.x - split, size.y), Paper);

            DrawHeader(split, margin);
            DrawCanvas(new Rect(margin, 58, split - 2 * margin, size.y - 164));
            DrawTools(split, size.y, margin);
            DrawPaper(split + margin, size.x - split - 2 * margin, size.y);
        }

        private void DrawHeader(float width, float x)
        {
            // Three offset frames form the mark.
            for (int i = 0; i < 3; i++)
            {
                Box(new Rect(x + i * 4, 22 - i * 3, 18, 19), NoteTheme.Canvas, 4);
                Box(new Rect(x + i * 4, 22 - i * 3, 18, 19), i == 2 ? Accent : new Color(1, 0.5f, 0.3f, 0.35f), 4);
            }
            Box(new Rect(x + 13, 22, 9, 2), NoteTheme.Canvas);
            Box(new Rect(x + 13, 26, 6, 2), NoteTheme.Canvas);
            GUI.Label(new Rect(x + 36, 0, 107, 57), "FrameNote", _theme.Brand);
            EditorGUI.DrawRect(new Rect(x + 147, 21, 1, 16), Slate);
            GUI.Label(new Rect(x + 163, 0, width - x * 2 - 260, 58),
                string.IsNullOrEmpty(_note.scene) ? "Untitled scene" : _note.scene, _theme.Light);
            float right = width - x - 68;
            if (!_leavingPlay)
            {
                Box(new Rect(right, 24, 3, 11), Accent);
                Box(new Rect(right + 6, 24, 3, 11), Accent);
            }
            GUI.Label(new Rect(right + 18, 0, 52, 58), _leavingPlay ? "Ended" : "Paused", _theme.Light);
        }

        private void DrawTools(float width, float height, float margin)
        {
            float y = height - 101;
            GUI.Label(new Rect(margin, y, 215, 30), _video == null ? "Screenshot" : "Video clip    /    Mark the cover", _theme.Light);
            GUI.Label(new Rect(width - margin - 88, y, 88, 30), _resolution, _theme.Light);
            EditorGUI.DrawRect(new Rect(margin, y + 34, width - 2 * margin, 1), Slate);
            y += 50;
            float x = margin;
            if (width > 490)
            {
                GUI.Label(new Rect(x, y, 55, 30), "Ink", _theme.Light);
                x += 32;
            }
            for (int i = 0; i < _colors.Length; i++)
            {
                var cell = new Rect(x, y, 31, 31);
                if (GUI.Button(cell, GUIContent.none, GUIStyle.none))
                {
                    _selected = i;
                    _drawing.Ink = _colors[i];
                }
                if (_selected == i)
                {
                    Box(new Rect(x + 2, y + 2, 27, 27), _colors[i], 14);
                    Box(new Rect(x + 4, y + 4, 23, 23), NoteTheme.Canvas, 12);
                }
                Box(new Rect(x + 7, y + 7, 17, 17), _colors[i], 9);
                x += 32;
            }
            float end = width - margin;
            using (new EditorGUI.DisabledScope(!_drawing.HasStrokes))
            {
                if (_theme.Button(new Rect(end - 185, y, 56, 31), "Undo", Slate, _theme.Tool))
                    _drawing.Undo();
                if (_theme.Button(new Rect(end - 56, y, 56, 31), "Clear", NoteTheme.Canvas, _theme.Tool))
                    _drawing.Clear();
            }
            using (new EditorGUI.DisabledScope(!_drawing.CanRedo))
                if (_theme.Button(new Rect(end - 123, y, 56, 31), "Redo", Slate, _theme.Tool))
                    _drawing.Redo();
        }

        private void DrawPaper(float x, float width, float height)
        {
            // Folded page marker, aligned to the outer text inset.
            EditorGUI.DrawRect(new Rect(x + width - 19, 0, 19, 34), Accent);
            for (int i = 0; i < 7; i++)
            {
                EditorGUI.DrawRect(new Rect(x + width - 19, 34 + i, 9 - i, 1), Accent);
                EditorGUI.DrawRect(new Rect(x + width - 9 + i, 34 + i, 9 - i, 1), Accent);
            }
            GUI.Label(new Rect(x, 18, width, 34), _number, _theme.Heading);
            GUI.Label(new Rect(x, 54, width, 21), _metadata, _theme.Muted);
            EditorGUI.DrawRect(new Rect(x, 88, width, 1), Rule);
            float voice = height - 157;
            float extra = _voice == null ? 0 : 44;
            string message = _error ?? _voiceMessage;
            float reserve = string.IsNullOrEmpty(message) ? 0 : Mathf.Min(70, _theme.Message.CalcHeight(new GUIContent(message), width) + 10);
            DrawText(new Rect(x, 99, width, voice - 110 - reserve - extra));
            if (reserve > 0)
                GUI.Label(new Rect(x, voice - reserve - extra, width, reserve), new GUIContent(message, message), _theme.Message);
            DrawVoiceControls(new Rect(x, voice, width, 38));

            EditorGUI.DrawRect(new Rect(x, height - 104, width, 1), Rule);
            GUI.Label(new Rect(x, height - 99, width, 28), _savedCount == 0 ? "Local ZIP    /    FrameNotes" : $"{_savedCount} saved this session", _theme.Muted);
            if (_savedCount > 0 && _theme.Button(new Rect(x + width - 88, height - 99, 88, 28), "Reveal ZIP", Paper))
                EditorUtility.RevealInFinder(_session.ArchivePath);
            if (_theme.Button(new Rect(x, height - 61, 68, 40), "Cancel", Paper, _theme.Ghost))
                CloseDraft();
            string save = _leavingPlay || _state?.WasPaused == true ? "Save note" : "Save & resume";
            using (new EditorGUI.DisabledScope(_job != null))
            {
                if (_theme.Button(new Rect(x + 78, height - 61, width - 78, 40), save, Ink, _theme.Primary))
                    SaveDraft();
            }
        }

        private void DrawText(Rect rect)
        {
            bool focused = GUI.GetNameOfFocusedControl() == "observation";
            if (focused)
                EditorGUI.DrawRect(new Rect(rect.x, 88, rect.width, 2), Accent);
            var view = new Rect(0, 0, rect.width - 16, Mathf.Max(rect.height, _theme.Text.CalcHeight(new GUIContent(_text), rect.width - 16)));
            _noteScroll = GUI.BeginScrollView(rect, _noteScroll, view, GUIStyle.none, GUIStyle.none);
            GUI.SetNextControlName("observation");
            var oldCursor = GUI.skin.settings.cursorColor;
            GUI.skin.settings.cursorColor = Ink;
            _text = GUI.TextArea(view, _text, _theme.Text);
            GUI.skin.settings.cursorColor = oldCursor;
            if (!focused && string.IsNullOrEmpty(_text))
                GUI.Label(new Rect(2, 5, view.width, 24), "What happened?", _theme.Muted);
            GUI.EndScrollView();
            if (view.height > rect.height)
            {
                float fraction = rect.height / view.height;
                float marker = Mathf.Max(12, rect.height * fraction);
                float y = Mathf.Clamp01(_noteScroll.y / (view.height - rect.height)) * (rect.height - marker);
                Box(new Rect(rect.xMax - 3, rect.y + y, 3, marker), Grey);
            }
        }
    }
}
