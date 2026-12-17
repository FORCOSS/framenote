using System;
using System.Collections.Generic;
using UnityEngine;

namespace Forcoss.FrameNote
{
    internal enum DrawTool { Pen, Arrow, Rect, Circle }
    internal enum BrushSize { S, M, L }

    internal sealed class FeedbackDrawing : IDisposable
    {
        public Color32 Ink { get; set; } = new Color32(255, 223, 43, 255);
        public DrawTool Tool { get; set; } = DrawTool.Pen;
        public BrushSize Size { get; set; } = BrushSize.M;

        internal static float Multiplier(BrushSize size) => size switch
        {
            BrushSize.S => 0.7f,
            BrushSize.L => 1.6f,
            _ => 1.0f
        };

        private sealed class Shape
        {
            public readonly DrawTool Tool;
            public readonly Color32 Color;
            public readonly float RadiusMultiplier;
            public readonly List<Vector2> Points = new();
            public Vector2 End;

            public Shape(DrawTool tool, Color32 color, float radiusMultiplier, Vector2 start)
            {
                Tool = tool;
                Color = color;
                RadiusMultiplier = radiusMultiplier;
                Points.Add(start);
                End = start;
            }
        }

        private static readonly Color32 Outline = new Color32(12, 12, 14, 255);
        private readonly List<Shape> _shapes = new();
        private readonly Stack<Shape> _undone = new();
        public bool CanRedo => _undone.Count > 0;
        private readonly Color32[] _pixels;
        private Color32[] _previewPixels;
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
                    if (_drawing && _shapes.Count > 0 && _shapes[_shapes.Count - 1].Tool != DrawTool.Pen)
                    {
                        _previewPixels ??= new Color32[_pixels.Length];
                        Array.Copy(_pixels, _previewPixels, _pixels.Length);
                        PaintShape(_previewPixels, _shapes[_shapes.Count - 1]);
                        _overlay.SetPixels32(_previewPixels);
                    }
                    else
                    {
                        _overlay.SetPixels32(_pixels);
                    }
                    _overlay.Apply(false);
                    _dirty = false;
                }
                return _overlay;
            }
        }

        public bool HasStrokes => _shapes.Count > 0;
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
            EndStroke();
            _undone.Clear();
            var shape = new Shape(Tool, Ink, Multiplier(Size), point);
            _shapes.Add(shape);
            _drawing = true;
            if (shape.Tool == DrawTool.Pen)
                PaintSegment(_pixels, point, point, shape.Color, shape.RadiusMultiplier);
            _dirty = true;
        }

        public void AddPoint(Vector2 point)
        {
            if (!_drawing || _shapes.Count == 0)
                return;
            var shape = _shapes[_shapes.Count - 1];
            if (shape.Tool == DrawTool.Pen)
            {
                var previous = shape.Points[shape.Points.Count - 1];
                if (previous == point)
                    return;
                shape.Points.Add(point);
                PaintSegment(_pixels, previous, point, shape.Color, shape.RadiusMultiplier);
                _dirty = true;
                return;
            }
            if (shape.End == point)
                return;
            shape.End = point;
            _dirty = true;
        }

        public void EndStroke()
        {
            if (!_drawing)
                return;
            _drawing = false;
            if (_shapes.Count == 0)
                return;
            var shape = _shapes[_shapes.Count - 1];
            if (shape.Tool == DrawTool.Pen)
                return;

            if (Vector2.Distance(ToPixel(shape.Points[0]), ToPixel(shape.End)) >= 1f)
                PaintShape(_pixels, shape);
            else
                _shapes.RemoveAt(_shapes.Count - 1);
            _dirty = true;
        }

        public void Undo()
        {
            EndStroke();
            if (!HasStrokes)
                return;
            _undone.Push(_shapes[_shapes.Count - 1]);
            _shapes.RemoveAt(_shapes.Count - 1);
            Array.Clear(_pixels, 0, _pixels.Length);
            foreach (var shape in _shapes)
                PaintShape(_pixels, shape);
            _dirty = true;
        }

        public void Redo()
        {
            EndStroke();
            if (!CanRedo)
                return;
            var shape = _undone.Pop();
            _shapes.Add(shape);
            PaintShape(_pixels, shape);
            _dirty = true;
        }

        public void Clear()
        {
            EndStroke();
            _shapes.Clear();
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

        private Vector2 ToPixel(Vector2 normalized) =>
            Vector2.Scale(normalized, new Vector2(Width - 1, Height - 1));

        private void PaintShape(Color32[] target, Shape shape)
        {
            switch (shape.Tool)
            {
                case DrawTool.Pen:
                    PaintSegment(target, shape.Points[0], shape.Points[0], shape.Color, shape.RadiusMultiplier);
                    for (int i = 1; i < shape.Points.Count; i++)
                        PaintSegment(target, shape.Points[i - 1], shape.Points[i], shape.Color, shape.RadiusMultiplier);
                    break;
                case DrawTool.Arrow:
                    PaintArrow(target, ToPixel(shape.Points[0]), ToPixel(shape.End), shape.Color, shape.RadiusMultiplier);
                    break;
                case DrawTool.Rect:
                    PaintRect(target, ToPixel(shape.Points[0]), ToPixel(shape.End), shape.Color, shape.RadiusMultiplier);
                    break;
                case DrawTool.Circle:
                    PaintCircle(target, ToPixel(shape.Points[0]), ToPixel(shape.End), shape.Color, shape.RadiusMultiplier);
                    break;
            }
        }

        private void PaintArrow(Color32[] target, Vector2 from, Vector2 to, Color32 color, float radiusMultiplier)
        {
            PaintSegmentPx(target, from, to, color, radiusMultiplier);
            float len = Vector2.Distance(from, to);
            if (len < 1f)
                return;
            Vector2 dir = (to - from) / len;
            Vector2 perp = new Vector2(-dir.y, dir.x);
            float r = _radius * radiusMultiplier;
            float headLen = Mathf.Min(len * 0.7f, Mathf.Clamp(len * 0.28f, r * 3.5f, Mathf.Max(r * 7f, 28f * radiusMultiplier)));
            float wingSpread = headLen * 0.55f;
            Vector2 back = to - dir * headLen;
            PaintSegmentPx(target, to, back + perp * wingSpread, color, radiusMultiplier);
            PaintSegmentPx(target, to, back - perp * wingSpread, color, radiusMultiplier);
        }

        private void PaintRect(Color32[] target, Vector2 a, Vector2 b, Color32 color, float radiusMultiplier)
        {
            float minX = Mathf.Min(a.x, b.x);
            float maxX = Mathf.Max(a.x, b.x);
            float minY = Mathf.Min(a.y, b.y);
            float maxY = Mathf.Max(a.y, b.y);
            var p00 = new Vector2(minX, minY);
            var p10 = new Vector2(maxX, minY);
            var p11 = new Vector2(maxX, maxY);
            var p01 = new Vector2(minX, maxY);
            PaintSegmentPx(target, p00, p10, color, radiusMultiplier);
            PaintSegmentPx(target, p10, p11, color, radiusMultiplier);
            PaintSegmentPx(target, p11, p01, color, radiusMultiplier);
            PaintSegmentPx(target, p01, p00, color, radiusMultiplier);
        }

        private void PaintCircle(Color32[] target, Vector2 a, Vector2 b, Color32 color, float radiusMultiplier)
        {
            Vector2 center = (a + b) * 0.5f;
            float rx = Mathf.Abs(b.x - a.x) * 0.5f;
            float ry = Mathf.Abs(b.y - a.y) * 0.5f;
            float circumference = Mathf.PI * 2f * Mathf.Max(rx, ry);
            int segments = Mathf.Clamp(Mathf.CeilToInt(circumference / 4f), 24, 256);
            Vector2 prev = center + new Vector2(rx, 0f);
            for (int i = 1; i <= segments; i++)
            {
                float angle = i * (Mathf.PI * 2f / segments);
                Vector2 next = center + new Vector2(Mathf.Cos(angle) * rx, Mathf.Sin(angle) * ry);
                PaintSegmentPx(target, prev, next, color, radiusMultiplier);
                prev = next;
            }
        }

        private void PaintSegment(Color32[] target, Vector2 from, Vector2 to, Color32 color, float radiusMultiplier) =>
            PaintSegmentPx(target, ToPixel(from), ToPixel(to), color, radiusMultiplier);

        private void PaintSegmentPx(Color32[] target, Vector2 from, Vector2 to, Color32 color, float radiusMultiplier)
        {
            float r = _radius * radiusMultiplier;
            float outlineRadius = r + Mathf.Max(1f, r * 0.38f);
            int steps = Mathf.CeilToInt(Vector2.Distance(from, to) / Mathf.Max(1f, r * 0.4f));
            for (int i = 0; i <= steps; i++)
                Stamp(target, Vector2.Lerp(from, to, steps == 0 ? 0f : (float)i / steps), r, outlineRadius, color);
        }

        private void Stamp(Color32[] target, Vector2 centre, float radius, float outlineRadius, Color32 color)
        {
            float inkSquared = radius * radius;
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
                        target[index] = color;
                    else if (distance <= outlineSquared && target[index].a == 0)
                        target[index] = Outline;
                }
            }
        }
    }
}
