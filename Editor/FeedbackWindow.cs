using System;
using UnityEditor;
using UnityEngine;

namespace Forcoss.FrameNote
{
    internal sealed partial class FeedbackWindow : EditorWindow
    {
        private EditorWindow _game;
        private Texture2D _frame;
        private byte[] _video;
        private FeedbackDrawing _drawing;
        private FeedbackNote _note;
        private FeedbackSession _session;
        private PlayState _state;
        private bool _strokeInProgress;
        private int _savedCount;
        private string _text = "";
        private string _error;
        private Vector2 _noteScroll;
        private NoteTheme _theme;

        public void SetDraft(EditorWindow game, Texture2D frame, FeedbackNote note, FeedbackSession session, byte[] video = null)
        {
            titleContent = new GUIContent("FrameNote");
            minSize = new Vector2(680, 440);
            _game = game;
            _drawing = new FeedbackDrawing(frame.width, frame.height);
            _frame = frame;
            _video = video;
            _note = note;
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

            DrawContent(position.size);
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
            if (_recording != null && !StopVoice())
                return false;
            try
            {
                _note.text = _text.Trim();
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
            DisposeRecording();
            _drawing?.Dispose();
            _drawing = null;
            if (_frame)
                DestroyImmediate(_frame);
            _frame = null;
        }
    }
}
