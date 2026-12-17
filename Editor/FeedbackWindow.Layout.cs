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
        private static readonly (DrawTool Tool, string Label, string Tip)[] Tools =
        {
            (DrawTool.Pen, "Pen", "Freehand pen (P)"),
            (DrawTool.Arrow, "Arrow", "Arrow (A)"),
            (DrawTool.Rect, "Rect", "Rectangle (R)"),
            (DrawTool.Circle, "Circle", "Circle / oval (O)")
        };
        private static readonly (BrushSize Size, string Label, string Tip)[] Sizes =
        {
            (BrushSize.S, "S", "Small brush ([)"),
            (BrushSize.M, "M", "Medium brush ([ / ])"),
            (BrushSize.L, "L", "Large brush (])")
        };

        private int _selected;
        private string _metadata;
        private string _resolution;
        private string _number;

        private void DrawContent(Vector2 size)
        {
            _theme ??= new NoteTheme();
            _metadata ??= $"{Clock(_note.playSeconds)}    /    Frame {_note.frame:N0}";
            _resolution ??= $"{_note.width} \u00d7 {_note.height}";
            _number ??= $"Note {_savedCount + 1:00}";
            float split = size.x - Mathf.Clamp(size.x * 0.32f, 268, 370);
            float margin = size.x < 850 ? 16 : 24;
            EditorGUI.DrawRect(new Rect(0, 0, split, size.y), NoteTheme.Canvas);
            EditorGUI.DrawRect(new Rect(split, 0, size.x - split, size.y), Paper);

            bool hasScrubber = _frames != null && _frames.Length > 1;
            float bottomReserve = hasScrubber ? 136f : 102f;

            DrawHeader(split, margin);
            DrawCanvas(new Rect(margin, 58, split - 2 * margin, size.y - 58 - bottomReserve));
            if (hasScrubber)
                DrawCoverScrubber(new Rect(margin, size.y - 129, split - 2 * margin, 26));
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

        private void DrawCoverScrubber(Rect row)
        {
            float labelW = 40f;
            float stepW = 24f;
            float countW = 46f;
            float openW = 74f;
            float sliderW = Mathf.Max(40f, row.width - (labelW + stepW * 2 + countW + openW + 24f));

            float x = row.x;
            GUI.Label(new Rect(x, row.y, labelW, row.height), "Cover", _theme.Light);
            x += labelW + 4f;

            using (new EditorGUI.DisabledScope(_frameIndex <= 0))
            {
                if (_theme.Button(new Rect(x, row.y + 1, stepW, 24), "<", Slate, _theme.Tool))
                    SelectCoverFrame(_frameIndex - 1);
            }
            x += stepW + 4f;

            float next = GUI.HorizontalSlider(new Rect(x, row.y + 5, sliderW, 18), _frameIndex, 0, _frames.Length - 1);
            int rounded = Mathf.RoundToInt(next);
            if (rounded != _frameIndex)
                SelectCoverFrame(rounded);
            x += sliderW + 4f;

            using (new EditorGUI.DisabledScope(_frameIndex >= _frames.Length - 1))
            {
                if (_theme.Button(new Rect(x, row.y + 1, stepW, 24), ">", Slate, _theme.Tool))
                    SelectCoverFrame(_frameIndex + 1);
            }
            x += stepW + 4f;

            GUI.Label(new Rect(x, row.y, countW, row.height), $"{_frameIndex + 1}/{_frames.Length}", _theme.Light);
            if (_video != null && _theme.Button(new Rect(row.xMax - openW, row.y + 1, openW, 24), "Open MP4", Slate, _theme.Tool))
                OpenClipExternally();
        }

        private void DrawTools(float width, float height, float margin)
        {
            float usable = width - 2 * margin;
            EditorGUI.DrawRect(new Rect(margin, height - 96, usable, 1), Slate);

            // Row 1: Shape tools on the left, mode / resolution (and Open MP4 if single-frame clip) on the right.
            float y = height - 88;
            float x = margin;
            foreach (var item in Tools)
            {
                float w = item.Tool == DrawTool.Pen ? 44f : 50f;
                bool active = _drawing.Tool == item.Tool;
                var rect = new Rect(x, y, w, 28);
                if (active)
                    Box(new Rect(rect.x - 1, rect.y - 1, rect.width + 2, rect.height + 2), Accent, 9);
                if (ButtonWithTip(rect, item.Label, item.Tip, active ? NoteTheme.Canvas : Slate, _theme.Tool))
                    _drawing.Tool = item.Tool;
                x += w + 4f;
            }

            if (_video != null && (_frames == null || _frames.Length <= 1))
            {
                float openW = 72f;
                if (_theme.Button(new Rect(width - margin - openW, y + 1, openW, 26), "Open MP4", Slate, _theme.Tool))
                    OpenClipExternally();
                if (usable > 360)
                    GUI.Label(new Rect(x + 4, y, width - margin - openW - x - 8, 28), _resolution, _theme.Light);
            }
            else
            {
                string rightLabel = _video == null ? _resolution : $"Clip  {_resolution}";
                GUI.Label(new Rect(width - margin - 132, y, 132, 28), rightLabel, _theme.Light);
            }

            // Row 2: Ink swatches + brush size on the left, Undo/Redo/Clear on the right.
            y = height - 48;
            x = margin;
            for (int i = 0; i < _colors.Length; i++)
            {
                var cell = new Rect(x, y, 28, 30);
                if (GUI.Button(cell, GUIContent.none, GUIStyle.none))
                    SelectColor(i);
                if (_selected == i)
                {
                    Box(new Rect(x + 1, y + 2, 26, 26), _colors[i], 13);
                    Box(new Rect(x + 3, y + 4, 22, 22), NoteTheme.Canvas, 11);
                }
                Box(new Rect(x + 6, y + 7, 16, 16), _colors[i], 8);
                x += 28;
            }

            x += 8;
            foreach (var item in Sizes)
            {
                bool active = _drawing.Size == item.Size;
                var rect = new Rect(x, y + 2, 24, 26);
                if (active)
                    Box(new Rect(rect.x - 1, rect.y - 1, rect.width + 2, rect.height + 2), Accent, 8);
                if (ButtonWithTip(rect, item.Label, item.Tip, active ? NoteTheme.Canvas : Slate, _theme.Tool))
                    _drawing.Size = item.Size;
                x += 27;
            }

            float end = width - margin;
            using (new EditorGUI.DisabledScope(!_drawing.HasStrokes))
            {
                if (_theme.Button(new Rect(end - 168, y, 52, 30), "Undo", Slate, _theme.Tool))
                    _drawing.Undo();
                if (_theme.Button(new Rect(end - 52, y, 52, 30), "Clear", NoteTheme.Canvas, _theme.Tool))
                    _drawing.Clear();
            }
            using (new EditorGUI.DisabledScope(!_drawing.CanRedo))
                if (_theme.Button(new Rect(end - 110, y, 52, 30), "Redo", Slate, _theme.Tool))
                    _drawing.Redo();
        }

        private bool ButtonWithTip(Rect rect, string label, string tip, Color fill, GUIStyle style)
        {
            if (GUI.enabled && rect.Contains(Event.current.mousePosition))
                fill = Color.Lerp(fill, fill.grayscale > 0.5f ? Color.black : Color.white, 0.1f);
            Box(rect, fill, 8);
            if (GUI.enabled && !Application.isBatchMode)
                EditorGUIUtility.AddCursorRect(rect, MouseCursor.Link);
            return GUI.Button(rect, new GUIContent(label, tip), style);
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
            GUI.Label(new Rect(x, 52, width, 20), _metadata, _theme.Muted);

            float pillsHeight = DrawCategoryPills(x, 76, width);
            float ruleY = 76 + pillsHeight + 6;
            EditorGUI.DrawRect(new Rect(x, ruleY, width, 1), Rule);

            float voice = height - 157;
            float extra = _voice == null ? 0 : 44;
            string message = _error ?? _voiceMessage;
            float reserve = string.IsNullOrEmpty(message) ? 0 : Mathf.Min(70, _theme.Message.CalcHeight(new GUIContent(message), width) + 10);
            float textY = ruleY + 10;
            DrawText(new Rect(x, textY, width, Mathf.Max(40, voice - textY - 10 - reserve - extra)), ruleY);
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

        private float DrawCategoryPills(float x, float y, float width)
        {
            float cx = x;
            float cy = y;
            const float h = 21f;
            const float gap = 4f;
            foreach (string cat in FeedbackCategories.All)
            {
                string canonical = cat == "None" ? "" : cat;
                float pw = Mathf.Ceil(_theme.Small.CalcSize(new GUIContent(cat)).x) + 14f;
                if (cx > x && cx + pw > x + width)
                {
                    cx = x;
                    cy += h + 4f;
                }
                bool active = string.Equals(_category, canonical, System.StringComparison.OrdinalIgnoreCase);
                var rect = new Rect(cx, cy, pw, h);
                Color fill = active ? Accent : Rule;
                var style = active ? _theme.Tool : _theme.Muted;
                if (_theme.Button(rect, cat, fill, style))
                    _category = canonical;
                cx += pw + gap;
            }
            return cy - y + h;
        }

        private void DrawText(Rect rect, float ruleY)
        {
            bool focused = GUI.GetNameOfFocusedControl() == "observation";
            if (focused)
                EditorGUI.DrawRect(new Rect(rect.x, ruleY, rect.width, 2), Accent);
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
