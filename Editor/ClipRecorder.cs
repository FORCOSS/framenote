using System;
using System.IO;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;

namespace Forcoss.FrameNote
{
    internal sealed class ClipRecorder : IDisposable
    {
        internal const int Limit = 15;
        internal const int Rate = 15;
        private readonly string _path = Path.Combine(Path.GetTempPath(), $"framenote-{Guid.NewGuid():N}.mp4");
        private MediaEncoder _encoder;
        private Texture2D _last;
        private int _frames;
        private Vector2Int _size;

        internal static Vector2Int Size(int width, int height)
        {
            float scale = Mathf.Min(1, Mathf.Min(1280f / width, 720f / height));
            int w = Mathf.FloorToInt(width * scale) & ~1;
            int h = Mathf.FloorToInt(height * scale) & ~1;
            if (w < 16 || h < 16)
                throw new InvalidOperationException("The Game view is too small to record.");
            return new Vector2Int(w, h);
        }

        // Fill missed ticks with the last image so a slow editor does not speed up the clip.
        internal void Sample(RenderTexture source, double elapsed)
        {
            int tick = Mathf.Clamp((int)(elapsed * Rate), 0, Limit * Rate - 1);
            if (tick < _frames)
                return;
            if (!source || !source.IsCreated())
                throw new InvalidOperationException("The Game view stopped rendering.");
            if (_encoder == null)
            {
                _size = Size(source.width, source.height);
                _encoder = new MediaEncoder(_path, new VideoTrackAttributes
                {
                    width = (uint)_size.x, height = (uint)_size.y,
                    frameRate = new MediaRational(Rate),
                    bitRateMode = VideoBitrateMode.Medium
                });
            }
            if (Size(source.width, source.height) != _size)
                throw new InvalidOperationException("Game view size changed. Keep it fixed during capture.");

            while (_frames < tick && _last)
                Append();
            _last = GameFrame.ReadFrame(source, _size, _last);
            Append();
        }

        private void Append()
        {
            if (!_encoder.AddFrame(_last))
                throw new InvalidOperationException("Unity rejected a video frame.");
            _frames++;
        }

        internal byte[] Finish(out Texture2D poster)
        {
            if (_frames == 0)
                throw new InvalidOperationException("No video frames are ready.");
            var encoder = _encoder;
            _encoder = null;
            encoder.Dispose();
            var bytes = File.ReadAllBytes(_path);
            if (bytes.Length == 0)
                throw new InvalidDataException("Unity produced an empty clip.");
            poster = _last;
            _last = null;
            return bytes;
        }

        public void Dispose()
        {
            try
            {
                _encoder?.Dispose();
            }
            finally
            {
                _encoder = null;
                if (_last)
                    UnityEngine.Object.DestroyImmediate(_last);
                try { File.Delete(_path); }
                catch (Exception ex) { Debug.LogWarning("FrameNote could not remove temporary video. " + ex.Message); }
            }
        }
    }
}
