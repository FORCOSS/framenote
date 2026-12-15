using System;
using System.Collections.Generic;
using UnityEngine;

namespace Forcoss.FrameNote
{
    internal sealed class FeedbackDrawing : IDisposable
    {
        public Color32 Ink { get; set; } = new Color32(255, 223, 43, 255);
        private sealed class Stroke : List<Vector2>
        {
            public readonly Color32 Color;
            public Stroke(Color32 color) => Color = color;
        }
        private static readonly Color32 Outline = new Color32(12, 12, 14, 255);
        private readonly List<Stroke> _strokes = new();
        private readonly Stack<Stroke> _undone = new();
        public bool CanRedo => _undone.Count > 0;
        private readonly Color32[] _pixels;
        private readonly float _radius;
        private bool _drawing;

        private readonly Texture2D _overlay;
        private bool _dirty;

        public Texture2D Overlay
        {
            get
            {
                // Multiple pointer events can arrive between two editor repaints.
                if (_dirty)
                {
                    _overlay.SetPixels32(_pixels);
                    _overlay.Apply(false);
                    _dirty = false;
                }
                return _overlay;
            }
        }
        public bool HasStrokes => _strokes.Count > 0;
        private int Width => _overlay.width;
        private int Height => _overlay.height;

        public FeedbackDrawing(int width, int height)
        {
            _overlay = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp
            };
            _pixels = new Color32[width * height];
            _radius = Mathf.Max(2, Mathf.Min(width, height) * 0.0035f);
            _dirty = true;
        }

        public static Rect Fit(Rect bounds, int width, int height)
        {
            float scale = Mathf.Min(bounds.width / width, bounds.height / height);
            var size = new Vector2(width * scale, height * scale);
            return new Rect(bounds.center - size / 2, size);
        }

        public static Vector2 PointInImage(Rect image, Vector2 point)
        {
            return new Vector2(
                Mathf.InverseLerp(image.xMin, image.xMax, point.x),
                Mathf.InverseLerp(image.yMax, image.yMin, point.y));
        }

        public void BeginStroke(Vector2 point)
        {
            _undone.Clear();
            _strokes.Add(new Stroke(Ink) { point });
            _drawing = true;
            PaintSegment(point, point, Ink);
            _dirty = true;
        }

        public void AddPoint(Vector2 point)
        {
            if (!_drawing)
                return;
            var stroke = _strokes[_strokes.Count - 1];
            var previous = stroke[stroke.Count - 1];
            if (previous == point)
                return;
            stroke.Add(point);
            PaintSegment(previous, point, stroke.Color);
            _dirty = true;
        }

        public void EndStroke() => _drawing = false;

        public void Undo()
        {
            EndStroke();
            if (!HasStrokes)
                return;
            _undone.Push(_strokes[_strokes.Count - 1]);
            _strokes.RemoveAt(_strokes.Count - 1);
            Array.Clear(_pixels, 0, _pixels.Length);
            foreach (var stroke in _strokes)
                Replay(stroke);
            _dirty = true;
        }

        public void Redo()
        {
            EndStroke();
            if (!CanRedo)
                return;
            var stroke = _undone.Pop();
            _strokes.Add(stroke);
            Replay(stroke);
            _dirty = true;
        }

        private void Replay(Stroke stroke)
        {
            PaintSegment(stroke[0], stroke[0], stroke.Color);
            for (int i = 1; i < stroke.Count; i++)
                PaintSegment(stroke[i - 1], stroke[i], stroke.Color);
        }

        public void Clear()
        {
            EndStroke();
            _strokes.Clear();
            _undone.Clear();
            Array.Clear(_pixels, 0, _pixels.Length);
            _dirty = true;
        }

        public byte[] EncodePng(Texture2D frame)
        {
            if (!HasStrokes && frame.format == TextureFormat.RGB24)
                return frame.EncodeToPNG();

            var source = frame.GetPixels32();
            for (int i = 0; i < source.Length; i++)
            {
                if (_pixels[i].a != 0)
                    source[i] = _pixels[i];
            }

            var annotated = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            try
            {
                annotated.SetPixels32(source);
                annotated.Apply(updateMipmaps: false);
                return annotated.EncodeToPNG();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(annotated);
            }
        }

        public void Dispose()
        {
            UnityEngine.Object.DestroyImmediate(_overlay);
        }

        private void PaintSegment(Vector2 from, Vector2 to, Color32 color)
        {
            var scale = new Vector2(Width - 1, Height - 1);
            from = Vector2.Scale(from, scale);
            to = Vector2.Scale(to, scale);
            float outlineRadius = _radius + Mathf.Max(1f, _radius * 0.38f);
            int steps = Mathf.CeilToInt(Vector2.Distance(from, to) / Mathf.Max(1f, _radius * 0.4f));
            for (int i = 0; i <= steps; i++)
                Stamp(Vector2.Lerp(from, to, steps == 0 ? 0f : (float)i / steps), outlineRadius, color);
        }

        private void Stamp(Vector2 centre, float outlineRadius, Color32 color)
        {
            float inkSquared = _radius * _radius;
            float outlineSquared = outlineRadius * outlineRadius;
            int left = Mathf.Max(0, Mathf.FloorToInt(centre.x - outlineRadius));
            int right = Mathf.Min(Width - 1, Mathf.CeilToInt(centre.x + outlineRadius));
            int bottom = Mathf.Max(0, Mathf.FloorToInt(centre.y - outlineRadius));
            int top = Mathf.Min(Height - 1, Mathf.CeilToInt(centre.y + outlineRadius));
            for (int y = bottom; y <= top; y++)
            {
                for (int x = left; x <= right; x++)
                {
                    float distance = (new Vector2(x, y) - centre).sqrMagnitude;
                    int index = y * Width + x;
                    if (distance <= inkSquared)
                        _pixels[index] = color;
                    else if (distance <= outlineSquared && _pixels[index].a == 0)
                        _pixels[index] = Outline;
                }
            }
        }

    }
}
