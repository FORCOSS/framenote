using System;
using System.Globalization;
using UnityEditor;
using UnityEditor.ShortcutManagement;
using UnityEngine;

namespace Forcoss.FrameNote
{
    internal static partial class FeedbackCapture
    {
        private const string ClipMenu = "Tools/FrameNote/Start or Stop Clip";
        private const double NoticeIntervalSeconds = 1.8;
        private static ClipRecorder _clip;
        private static EditorWindow _clipView;
        private static double _started;
        private static double _nextNotice;
        private static int _progress = -1;

        [MenuItem(ClipMenu, true)]
        private static bool CanToggle() => _clip != null || CanCapture;

        [MenuItem(ClipMenu)]
        private static void ToggleFromMenu() => ToggleClip(null);

        [Shortcut("FrameNote/Start or Stop Clip", KeyCode.F9, ShortcutModifiers.Shift)]
        private static void ClipShortcut() => QueueGameCapture(EditorWindow.focusedWindow, true);

        internal static string FormatRecordingIndicator(double elapsed)
        {
            string current = TimeSpan.FromSeconds(Math.Clamp(elapsed, 0, ClipRecorder.Limit))
                .ToString(@"mm\:ss", CultureInfo.InvariantCulture);
            string limit = TimeSpan.FromSeconds(ClipRecorder.Limit)
                .ToString(@"mm\:ss", CultureInfo.InvariantCulture);
            return $"Recording {current} / {limit}  \u2022  Shift+F9 to stop";
        }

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
                _nextNotice = _started + NoticeIntervalSeconds;
                _progress = Progress.Start("FrameNote", "Recording Game view", Progress.Options.None);
                EditorApplication.update += RecordFrame;
                _clipView.ShowNotification(new GUIContent(FormatRecordingIndicator(0)), 2);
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
            double now = EditorApplication.timeSinceStartup;
            double elapsed = now - _started;
            if (elapsed >= ClipRecorder.Limit || !_clipView)
            {
                StopClip();
                return;
            }
            try
            {
                _clip.Sample(GameFrame.Source(_clipView), elapsed);
                Progress.Report(_progress, (float)elapsed / ClipRecorder.Limit);
                if (now >= _nextNotice)
                {
                    _nextNotice = now + NoticeIntervalSeconds;
                    _clipView.ShowNotification(new GUIContent(FormatRecordingIndicator(elapsed)), 2);
                }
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
                byte[] video = _clip.Finish(out var poster, out var frames);
                DiscardClip();
                OpenNote(game, poster, video, frames);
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
            var view = _clipView;
            _clip = null;
            _clipView = null;
            _nextNotice = 0;
            if (view)
            {
                try { view.RemoveNotification(); }
                catch { /* Window may already be closing. */ }
            }
            if (_progress != -1)
                Progress.Remove(_progress);
            _progress = -1;
            try { clip?.Dispose(); }
            catch (Exception ex) { Debug.LogWarning("FrameNote encoder cleanup failed. " + ex.Message); }
        }
    }
}
