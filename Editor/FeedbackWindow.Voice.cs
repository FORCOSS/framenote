using System;
using UnityEditor;
using UnityEngine;

namespace Forcoss.FrameNote
{
    internal sealed partial class FeedbackWindow
    {
        private IVoiceRecorder _recording;
        private readonly AudioPreview _preview = new();
        private byte[] _voice;
        private double _voiceSeconds;
        private double _recordingSince;
        private double _nextClock;
        private bool _permissionPending;
        private double _permissionRequestedAt;
        private double _checkPermissionAfter;
        private bool _leavingPlay;
        private bool _wasPreviewPlaying;
        private string _voiceMessage;
        private float[] _waveform;

        private static bool VoiceSupported => MacFeedbackRecorder.IsSupported || WinFeedbackRecorder.IsSupported;

        private void DrawVoiceControls(Rect row)
        {
            if (_recording != null)
            {
                if (_theme.Button(row, "Stop recording   " + Clock(EditorApplication.timeSinceStartup - _recordingSince), NoteTheme.Peach))
                    StopVoice();
                return;
            }
            if (_voice != null)
            {
                DrawSpeech(new Rect(row.x, row.y - 43, row.width, 32));
                bool playing = _preview.IsPlaying;
                if (AudioPreview.IsSupported)
                {
                    if (_theme.Button(new Rect(row.x, row.y, 50, row.height), playing ? "Stop" : "Play",
                        playing ? NoteTheme.Accent : NoteTheme.Peach, playing ? _theme.Tool : _theme.Center))
                    {
                        if (playing)
                            _preview.Stop();
                        else
                        {
                            try { _preview.Play(_voice); }
                            catch (Exception ex) { _voiceMessage = "Could not play audio. " + ex.Message; }
                        }
                    }
                }
                DrawWaveform(row, AudioPreview.IsSupported ? 56f : 0f);
                if (_theme.Button(new Rect(row.xMax - 68, row.y, 68, row.height), "Remove", NoteTheme.Paper))
                {
                    _preview.Stop();
                    CancelSpeech();
                    _voice = null;
                    _waveform = null;
                    _voiceMessage = null;
                }
            }
            else if (VoiceSupported)
            {
                if (_theme.Button(row, "Record voice", NoteTheme.Peach))
                    StartVoice();
                for (int i = -2; i <= 2; i++)
                {
                    float halfBar = 8 - Mathf.Abs(i) * 2.5f;
                    NoteTheme.Box(new Rect(row.center.x - 55 + i * 3, row.center.y - halfBar, 2, 2 * halfBar), NoteTheme.Rust);
                }
            }
            else
                GUI.Label(row, "Text and drawing only", _theme.Muted);
        }

        private void DrawWaveform(Rect row, float leftOffset)
        {
            _waveform ??= FeedbackWave.Envelope(_voice, 32);
            float labelX = row.x + leftOffset;
            GUI.Label(new Rect(labelX, row.y, 44, row.height), Clock(_voiceSeconds), _theme.Small);
            float barsX = labelX + 46f;
            float barsWidth = Mathf.Max(20f, row.xMax - 74f - barsX);
            float step = barsWidth / _waveform.Length;
            for (int i = 0; i < _waveform.Length; i++)
            {
                float height = 3 + 23 * _waveform[i];
                NoteTheme.Box(new Rect(barsX + step * i, row.center.y - height / 2, Mathf.Max(1f, step * 0.62f), height), NoteTheme.Accent);
            }
        }

        private void StartVoice()
        {
            _preview.Stop();
            try
            {
                if (MacFeedbackRecorder.IsSupported)
                {
                    switch (MacFeedbackRecorder.GetPermission())
                    {
                        case MacFeedbackRecorder.Permission.NotDetermined:
                            if (!_permissionPending)
                            {
                                MacFeedbackRecorder.PromptForPermission();
                                _permissionRequestedAt = EditorApplication.timeSinceStartup;
                                _checkPermissionAfter = _permissionRequestedAt;
                                _permissionPending = true;
                            }
                            _voiceMessage = "Allow microphone access in the macOS prompt, then click Record voice again.";
                            return;
                        case MacFeedbackRecorder.Permission.Authorized:
                            _permissionPending = false;
                            _recording = new MacFeedbackRecorder();
                            _recording.Start();
                            _recordingSince = EditorApplication.timeSinceStartup;
                            _voiceMessage = null;
                            return;
                        default:
                            _permissionPending = false;
                            _voiceMessage = "Allow Unity under System Settings > Privacy & Security > Microphone, or type a note below.";
                            return;
                    }
                }
                if (WinFeedbackRecorder.IsSupported)
                {
                    _recording = new WinFeedbackRecorder();
                    _recording.Start();
                    _recordingSince = EditorApplication.timeSinceStartup;
                    _voiceMessage = null;
                }
            }
            catch (Exception ex)
            {
                _voiceMessage = "Voice recording could not start. " + ex.Message;
                DisposeRecording();
            }
        }

        private bool StopVoice()
        {
            try
            {
                var wave = _recording.Finish();
                _voiceSeconds = FeedbackWave.Duration(wave);
                _voice = wave;
                _waveform = null;
                _voiceMessage = null;
                return true;
            }
            catch (Exception ex)
            {
                _voiceMessage = "Voice recording could not be saved. " + ex.Message;
                if (_voice != null)
                    _voiceMessage += " The previous recording is still available.";
                return false;
            }
            finally
            {
                DisposeRecording();
                Repaint();
            }
        }

        private void TickVoice()
        {
            bool playing = _preview.IsPlaying;
            if (playing != _wasPreviewPlaying)
            {
                _wasPreviewPlaying = playing;
                Repaint();
            }
            if (_job == null && !_permissionPending && _recording == null)
                return;
            TickSpeech();
            double now = EditorApplication.timeSinceStartup;
            if (_permissionPending && now >= _checkPermissionAfter)
            {
                _checkPermissionAfter = now + 0.5;
                CheckPermission(now);
            }
            if (_recording == null)
                return;
            int limit = MacFeedbackRecorder.IsSupported ? MacFeedbackRecorder.LimitSeconds : WinFeedbackRecorder.LimitSeconds;
            if (now - _recordingSince >= limit)
                StopVoice();
            else if (now >= _nextClock)
            {
                _nextClock = now + 1;
                Repaint();
            }
        }

        private void CheckPermission(double now)
        {
            try
            {
                switch (MacFeedbackRecorder.GetPermission())
                {
                    case MacFeedbackRecorder.Permission.NotDetermined when now - _permissionRequestedAt < 30:
                        return;
                    case MacFeedbackRecorder.Permission.NotDetermined:
                        _voiceMessage = "Microphone permission is still pending. You can type a note below.";
                        break;
                    case MacFeedbackRecorder.Permission.Authorized:
                        _voiceMessage = "Microphone access granted. Click Record voice to start.";
                        break;
                    default:
                        _voiceMessage = "Allow Unity under System Settings > Privacy & Security > Microphone, or type a note below.";
                        break;
                }
            }
            catch (Exception ex)
            {
                _voiceMessage = "Microphone access could not be checked. " + ex.Message;
            }
            _permissionPending = false;
            Repaint();
        }

        private void DisposeRecording()
        {
            try
            {
                _recording?.Dispose();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("FrameNote could not remove temporary audio. " + ex.Message);
            }
            finally
            {
                _recording = null;
            }
        }

        private static string Clock(double seconds) => TimeSpan.FromSeconds(seconds).ToString(@"mm\:ss");
    }
}
