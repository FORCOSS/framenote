using System;
using UnityEditor;
using UnityEditor.ShortcutManagement;
using UnityEngine;

namespace Forcoss.FrameNote
{
    internal static partial class FeedbackCapture
    {
        private const string ClipMenu = "Tools/FrameNote/Start or Stop Clip";
        private static ClipRecorder _clip;
        private static EditorWindow _clipView;
        private static double _started;
        private static int _progress = -1;

        [MenuItem(ClipMenu, true)]
        private static bool CanToggle() => _clip != null || CanCapture;

        [MenuItem(ClipMenu)]
        private static void ToggleFromMenu() => ToggleClip(null);

        [Shortcut("FrameNote/Start or Stop Clip", KeyCode.F9, ShortcutModifiers.Shift)]
        private static void ClipShortcut() => QueueGameCapture(EditorWindow.focusedWindow, true);

        private static void ToggleClip(EditorWindow game)
        {
            CancelPendingCapture();
            if (_clip != null)
            {
                StopClip();
                return;
            }
            if (!CanCapture)
                return;
            try
            {
                _clipView = game ? game : GameFrame.Find();
                _clip = new ClipRecorder();
                _clip.Sample(GameFrame.Source(_clipView), 0);
                _started = EditorApplication.timeSinceStartup;
                _progress = Progress.Start("FrameNote", "Recording Game view", Progress.Options.None);
                EditorApplication.update += RecordFrame;
                _clipView.ShowNotification(new GUIContent("Recording   •   Shift+F9 to stop   /   15s max"), 2);
            }
            catch (Exception ex)
            {
                DiscardClip();
                Debug.LogWarning("FrameNote could not start a clip. " + ex.Message);
            }
        }

        internal static void RecordFrame()
        {
            // An editor update already in progress can still invoke us after Play Mode exit.
            if (_clip == null)
                return;
            double elapsed = EditorApplication.timeSinceStartup - _started;
            if (elapsed >= ClipRecorder.Limit || !_clipView)
            {
                StopClip();
                return;
            }
            try
            {
                _clip.Sample(GameFrame.Source(_clipView), elapsed);
                Progress.Report(_progress, (float)elapsed / ClipRecorder.Limit);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("FrameNote stopped the clip early. " + ex.Message);
                StopClip();
            }
        }

        private static void StopClip()
        {
            var game = _clipView;
            try
            {
                byte[] video = _clip.Finish(out var poster);
                DiscardClip();
                OpenNote(game, poster, video);
            }
            catch (Exception ex)
            {
                DiscardClip();
                Debug.LogWarning("FrameNote could not finish the clip. " + ex.Message);
            }
        }

        private static void DiscardClip()
        {
            EditorApplication.update -= RecordFrame;
            var clip = _clip;
            _clip = null;
            _clipView = null;
            if (_progress != -1)
                Progress.Remove(_progress);
            _progress = -1;
            try { clip?.Dispose(); }
            catch (Exception ex) { Debug.LogWarning("FrameNote encoder cleanup failed. " + ex.Message); }
        }
    }
}
