using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Forcoss.FrameNote
{
    internal sealed partial class FeedbackWindow : EditorWindow
    {
        private EditorWindow _game;
        private Texture2D _poster;
        private Texture2D[] _frames;
        private int _frameIndex;
        private Texture2D _frame;
        private byte[] _video;
        private string _tempVideoPath;
        private FeedbackDrawing _drawing;
        private FeedbackNote _note;
        private FeedbackSession _session;
        private PlayState _state;
        private bool _strokeInProgress;
        private int _savedCount;
        private string _text = "";
        private string _category = "";
        private string _error;
        private Vector2 _noteScroll;
        private NoteTheme _theme;

        public void SetDraft(
            EditorWindow game,
            Texture2D frame,
            FeedbackNote note,
            FeedbackSession session,
            byte[] video = null,
            Texture2D[] frames = null)
        {
            titleContent = new GUIContent("FrameNote");
            minSize = new Vector2(680, 440);
            _game = game;
            _poster = frame;
            _frames = frames;
            if (_frames != null && _frames.Length > 0)
            {
                _frameIndex = _frames.Length - 1;
                _frame = _frames[_frameIndex];
            }
            else
            {
                _frameIndex = 0;
                _frame = _poster;
            }
            _drawing = new FeedbackDrawing(_frame.width, _frame.height);
            _video = video;
            _note = note;
            _category = FeedbackCategories.Normalize(note?.category);
            _session = session;
            try
            {
                _savedCount = session.Count;
            }
            catch (Exception ex)
            {
                _error = "The session ZIP could not be read. " + ex.Message;
            }
            _state = new PlayState(new GameInput(game));
            _state.Freeze();
            EditorApplication.update += TickVoice;
            EditorApplication.pauseStateChanged += KeepPaused;
        }

        public void PositionOverEditor()
        {
            Rect editor = EditorGUIUtility.GetMainWindowPosition();
            var size = new Vector2(Mathf.Clamp(editor.width - 80, minSize.x, 1100),
                Mathf.Clamp(editor.height - 80, minSize.y, 680));
            position = new Rect(editor.center - size / 2, size);
        }

        public void CloseForAssemblyReload()
        {
            ReleaseInput(false);
            Close();
        }

        private void ReleaseInput(bool deferred)
        {
            EditorApplication.pauseStateChanged -= KeepPaused;
            var state = _state;
            _state = null;
            if (state == null || !EditorApplication.isPlaying)
                return;
            if (deferred)
                FeedbackCapture.RestoreGame(state);
            else
                state.Restore(false);
        }

        public void OnPlayExit()
        {
            ReleaseInput(false);
            // Play Mode is stopping, but an unsaved draft can still be saved or cancelled.
            if (_recording != null)
                StopVoice();
            _permissionPending = false;
            _leavingPlay = true;
            Repaint();
        }

        private void OnGUI()
        {
            if (!_frame || _drawing == null)
            {
                EditorGUILayout.HelpBox("There is no captured frame. Start Play Mode to take a new note.", MessageType.Info);
                return;
            }

            HandleShortcuts();
            DrawContent(position.size);
        }

        private void HandleShortcuts()
        {
            var e = Event.current;
            if (e.type != EventType.KeyDown)
                return;

            bool cmd = e.command || e.control;
            if (cmd && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter))
            {
                e.Use();
                if (_job == null)
                    SaveDraft();
                return;
            }
            if (e.keyCode == KeyCode.Escape && !cmd && !e.shift && !e.alt)
            {
                e.Use();
                CloseDraft();
                return;
            }

            if (GUI.GetNameOfFocusedControl() == "observation")
                return;

            if (cmd && !e.alt)
            {
                if ((e.keyCode == KeyCode.Z && e.shift) || (e.keyCode == KeyCode.Y && !e.shift))
                {
                    _drawing.Redo();
                    e.Use();
                    Repaint();
                    return;
                }
                if (e.keyCode == KeyCode.Z && !e.shift)
                {
                    _drawing.Undo();
                    e.Use();
                    Repaint();
                    return;
                }
            }

            if (cmd || e.alt)
                return;

            switch (e.keyCode)
            {
                case KeyCode.Alpha1:
                case KeyCode.Keypad1:
                    SelectColor(0);
                    e.Use();
                    Repaint();
                    break;
                case KeyCode.Alpha2:
                case KeyCode.Keypad2:
                    SelectColor(1);
                    e.Use();
                    Repaint();
                    break;
                case KeyCode.Alpha3:
                case KeyCode.Keypad3:
                    SelectColor(2);
                    e.Use();
                    Repaint();
                    break;
                case KeyCode.Alpha4:
                case KeyCode.Keypad4:
                    SelectColor(3);
                    e.Use();
                    Repaint();
                    break;
                case KeyCode.P:
                    _drawing.Tool = DrawTool.Pen;
                    e.Use();
                    Repaint();
                    break;
                case KeyCode.A:
                    _drawing.Tool = DrawTool.Arrow;
                    e.Use();
                    Repaint();
                    break;
                case KeyCode.R:
                    _drawing.Tool = DrawTool.Rect;
                    e.Use();
                    Repaint();
                    break;
                case KeyCode.O:
                    _drawing.Tool = DrawTool.Circle;
                    e.Use();
                    Repaint();
                    break;
                case KeyCode.LeftBracket:
                    StepBrushSize(-1);
                    e.Use();
                    Repaint();
                    break;
                case KeyCode.RightBracket:
                    StepBrushSize(1);
                    e.Use();
                    Repaint();
                    break;
            }
        }

        private void SelectColor(int index)
        {
            if (index < 0 || index >= _colors.Length)
                return;
            _selected = index;
            _drawing.Ink = _colors[index];
        }

        private void StepBrushSize(int delta)
        {
            int next = Mathf.Clamp((int)_drawing.Size + delta, 0, (int)BrushSize.L);
            _drawing.Size = (BrushSize)next;
        }

        private void SelectCoverFrame(int index)
        {
            if (_frames == null || _frames.Length == 0)
                return;
            _frameIndex = Mathf.Clamp(index, 0, _frames.Length - 1);
            if (_frames[_frameIndex])
                _frame = _frames[_frameIndex];
            Repaint();
        }

        private void OpenClipExternally()
        {
            if (_video == null || _video.Length == 0)
                return;
            try
            {
                if (string.IsNullOrEmpty(_tempVideoPath))
                    _tempVideoPath = Path.Combine(Path.GetTempPath(), $"framenote-clip-{Guid.NewGuid():N}.mp4");
                if (!File.Exists(_tempVideoPath))
                    File.WriteAllBytes(_tempVideoPath, _video);
                EditorUtility.OpenWithDefaultApp(_tempVideoPath);
            }
            catch (Exception ex)
            {
                _error = "Could not open the MP4 preview. " + ex.Message;
            }
        }

        private void DrawCanvas(Rect bounds)
        {
            int control = GUIUtility.GetControlID(FocusType.Passive, bounds);
            Rect image = FeedbackDrawing.Fit(bounds, _frame.width, _frame.height);
            var input = Event.current;
            if (!_strokeInProgress && GUIUtility.hotControl == control)
                GUIUtility.hotControl = 0;
            switch (input.GetTypeForControl(control))
            {
                case EventType.Repaint:
                    GUI.DrawTexture(image, _frame, ScaleMode.StretchToFill, alphaBlend: false);
                    if (_drawing.HasStrokes)
                        GUI.DrawTexture(image, _drawing.Overlay, ScaleMode.StretchToFill, alphaBlend: true);
                    break;
                case EventType.MouseDown when input.button == 0 && image.Contains(input.mousePosition):
                    GUI.FocusControl(null);
                    GUIUtility.hotControl = control;
                    _strokeInProgress = true;
                    _drawing.BeginStroke(FeedbackDrawing.PointInImage(image, input.mousePosition));
                    input.Use();
                    Repaint();
                    break;
                case EventType.MouseDrag when _strokeInProgress && GUIUtility.hotControl == control:
                    _drawing.AddPoint(FeedbackDrawing.PointInImage(image, input.mousePosition));
                    input.Use();
                    Repaint();
                    break;
                case EventType.MouseUp when _strokeInProgress && GUIUtility.hotControl == control:
                    _drawing.AddPoint(FeedbackDrawing.PointInImage(image, input.mousePosition));
                    EndStroke();
                    GUIUtility.hotControl = 0;
                    input.Use();
                    Repaint();
                    break;
            }
            if (!Application.isBatchMode)
                EditorGUIUtility.AddCursorRect(image, MouseCursor.ArrowPlus);
        }

        private void OnLostFocus() => EndStroke();

        private void EndStroke()
        {
            _strokeInProgress = false;
            _drawing?.EndStroke();
        }

        private bool TrySave()
        {
            EndStroke();
            _preview.Stop();
            if (_recording != null && !StopVoice())
                return false;
            try
            {
                _note.text = _text.Trim();
                _note.category = FeedbackCategories.Normalize(_category);
                _savedCount = _session.Add(_note, _drawing.EncodePng(_frame), _voice, _video);
            }
            catch (Exception ex)
            {
                _error = "The note could not be saved. " + ex.Message;
                Repaint();
                return false;
            }

            return true;
        }

        private void SaveDraft()
        {
            if (!TrySave())
                return;
            if (!_leavingPlay && _game)
                _game.ShowNotification(new GUIContent($"Saved feedback note {_savedCount}"), 1.5);
            CloseDraft();
        }

        private void CloseDraft()
        {
            Close();
            GUIUtility.ExitGUI();
        }

        private void KeepPaused(PauseState state)
        {
            if (_state != null && EditorApplication.isPlaying && state == PauseState.Unpaused)
                EditorApplication.isPaused = true;
        }

        private void OnDisable()
        {
            FeedbackCapture.ForgetWindow(this);
            EditorApplication.update -= TickVoice;
            ReleaseInput(true);
            _job?.Dispose();
            _job = null;
            _preview.Dispose();
            DisposeRecording();
            _drawing?.Dispose();
            _drawing = null;
            if (_poster)
                DestroyImmediate(_poster);
            if (_frames != null)
            {
                foreach (var item in _frames)
                {
                    if (item && item != _poster)
                        DestroyImmediate(item);
                }
            }
            _poster = null;
            _frames = null;
            _frame = null;
            if (!string.IsNullOrEmpty(_tempVideoPath))
            {
                try
                {
                    if (File.Exists(_tempVideoPath))
                        File.Delete(_tempVideoPath);
                }
                catch
                {
                    // External player may still hold a lock on Windows.
                }
                _tempVideoPath = null;
            }
        }
    }
}
