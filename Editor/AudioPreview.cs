using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Forcoss.FrameNote
{
    internal sealed class AudioPreview : IDisposable
    {
        private static readonly Type AudioUtilType = typeof(EditorWindow).Assembly.GetType("UnityEditor.AudioUtil");
        private static readonly MethodInfo PlayThreeArgs = AudioUtilType?.GetMethod(
            "PlayPreviewClip",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
            null,
            new[] { typeof(AudioClip), typeof(int), typeof(bool) },
            null);
        private static readonly MethodInfo PlayOneArg = AudioUtilType?.GetMethod(
            "PlayPreviewClip",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
            null,
            new[] { typeof(AudioClip) },
            null);
        private static readonly MethodInfo StopAllMethod = AudioUtilType?.GetMethod(
            "StopAllPreviewClips",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
            null,
            Type.EmptyTypes,
            null);
        private static readonly MethodInfo IsPlayingMethod = AudioUtilType?.GetMethod(
            "IsPreviewClipPlaying",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
            null,
            Type.EmptyTypes,
            null);

        private AudioClip _clip;
        private double _startedAt;
        private double _endsAt;
        private bool _playing;

        internal static bool IsSupported => (PlayThreeArgs != null || PlayOneArg != null) && StopAllMethod != null;

        public bool IsPlaying
        {
            get
            {
                if (!_playing || !_clip)
                    return false;
                double now = EditorApplication.timeSinceStartup;
                if (now >= _endsAt)
                {
                    Stop();
                    return false;
                }
                if (IsPlayingMethod != null && now - _startedAt > 0.15)
                {
                    try
                    {
                        if (IsPlayingMethod.Invoke(null, null) is bool active && !active)
                        {
                            Stop();
                            return false;
                        }
                    }
                    catch
                    {
                        // Fall back to duration tracking if AudioUtil signature differs.
                    }
                }
                return true;
            }
        }

        public bool Play(byte[] wave)
        {
            Stop();
            if (wave == null || wave.Length == 0)
                return false;
            float[] samples = FeedbackWave.DecodePcm16(wave, out int channels, out int sampleRate);
            int sampleFrames = samples.Length / channels;
            if (sampleFrames <= 0)
                return false;

            _clip = AudioClip.Create("FrameNotePreview", sampleFrames, channels, sampleRate, false);
            _clip.hideFlags = HideFlags.HideAndDontSave;
            _clip.SetData(samples, 0);

            if (!InvokePlay(_clip))
            {
                UnityEngine.Object.DestroyImmediate(_clip);
                _clip = null;
                return false;
            }

            _startedAt = EditorApplication.timeSinceStartup;
            _endsAt = _startedAt + _clip.length;
            _playing = true;
            return true;
        }

        public void Stop()
        {
            if (_playing && StopAllMethod != null)
            {
                try { StopAllMethod.Invoke(null, null); }
                catch (Exception ex) { Debug.LogWarning("FrameNote could not stop audio preview. " + ex.Message); }
            }
            _playing = false;
            if (_clip)
            {
                UnityEngine.Object.DestroyImmediate(_clip);
                _clip = null;
            }
        }

        public void Dispose() => Stop();

        private static bool InvokePlay(AudioClip clip)
        {
            try
            {
                if (PlayThreeArgs != null)
                {
                    PlayThreeArgs.Invoke(null, new object[] { clip, 0, false });
                    return true;
                }
                if (PlayOneArg != null)
                {
                    PlayOneArg.Invoke(null, new object[] { clip });
                    return true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("FrameNote could not play audio preview. " + ex.Message);
            }
            return false;
        }
    }
}
