#if UNITY_EDITOR
using UnityEngine;

namespace Forcoss.FrameNote.Sample
{
    // A small generated landscape with a moving beacon. No scene assets or render pipeline required.
    public sealed class SignalView : MonoBehaviour
    {
        private Texture2D _sky;
        private const int Width = 480;
        private const int Height = 270;

        private void OnEnable()
        {
            _sky = new Texture2D(Width, Height, TextureFormat.RGB24, false)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color[Width * Height];
            var random = new System.Random(271);
            Color night = new Color32(31, 29, 86, 255);
            Color dusk = new Color32(143, 87, 181, 255);
            Color horizon = new Color32(255, 141, 118, 255);
            Color sun = new Color32(255, 229, 163, 255);
            Color near = new Color32(22, 23, 60, 255);
            for (int x = 0; x < Width; x++)
            {
                float ridge = Mathf.PerlinNoise(x / 68f, 4.7f) * 55 + Mathf.PerlinNoise(x / 14f, 5f) * 9;
                float shore = Mathf.Pow(Mathf.Abs(x - 232) / 242f, 2) * 53;
                for (int y = 0; y < Height; y++)
                {
                    Color c = y < 111 ? Color.Lerp(horizon, dusk, (y - 46) / 65f) : Color.Lerp(dusk, night, (y - 111) / 155f);
                    if (y > 140 && random.NextDouble() < 0.003)
                        c = Color.Lerp(c, Color.white, 0.75f);
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(144, 139));
                    c = Color.Lerp(c, sun, 0.32f * Mathf.Exp(-d * d / 4800));
                    if (d < 36 && (y > 133 || y % 6 > 0))
                        c = sun;
                    if (y < 62 + ridge * 1.7f + shore)
                        c = new Color32(138, 76, 146, 255);
                    if (y < 62 + ridge + shore + Mathf.Sin(x / 24f) * 12)
                        c = new Color32(76, 52, 124, 255);
                    if (y < 65 + shore * 1.3f + Mathf.Cos(x / 31f) * 7)
                        c = new Color32(46, 36, 90, 255);
                    if (y < 62)
                    {
                        float ripple = Mathf.PerlinNoise(x / 9f, y * 1.7f);
                        c = Color.Lerp(near, dusk, y / 75f + ripple * 0.2f);
                        float spread = (62 - y) * 0.9f;
                        if (Mathf.Abs(x - 144 + (ripple - 0.5f) * 90) < 15 + spread && ripple > 0.48f)
                            c = Color.Lerp(c, sun, y / 80f);
                    }
                    if (y < shore + 8 + Mathf.Sin(x / 10f) * 3)
                        c = near;
                    pixels[y * Width + x] = c;
                }
            }

            for (int i = 0; i < 95; i++)
            {
                int x = random.Next(Width);
                float edge = Mathf.Abs(x - 240) / 240f;
                int h = (int)(edge * edge * random.Next(22, 125));
                int floor = (int)(edge * edge * 49);
                for (int y = 0; y < h; y++)
                {
                    int r = (int)((h - y) * (0.1f + (y % 13) * 0.006f));
                    for (int dx = -r; dx <= r; dx++)
                        if (x + dx >= 0 && x + dx < Width)
                            pixels[(floor + y) * Width + x + dx] = near;
                }
            }
            _sky.SetPixels(pixels);
            _sky.Apply(false, true);
        }

        private void OnDisable()
        {
            if (_sky)
                DestroyImmediate(_sky);
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint)
                return;
            var previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Screen.width / (float)Width, Screen.height / (float)Height, 1));
            GUI.DrawTexture(new Rect(0, 0, Width, Height), _sky);
            float t = Time.timeSinceLevelLoad * 0.8f;
            Color mint = new Color32(122, 255, 231, 255);
            for (int i = 32; i >= 0; i--)
            {
                float phase = t - i * 0.013f;
                float x = 328 + 82 * Mathf.Sin(phase);
                float y = 94 - 36 * Mathf.Sin(phase * 2);
                Disc(x, y, 4 - i / 9f, Color.Lerp(mint, Color.clear, i / 35f));
                if (i == 0)
                    Disc(x, y, 2, Color.white);
            }
            for (int i = 0; i < 48; i++)
            {
                float a = i * Mathf.PI / 24;
                Disc(328 + 19 * Mathf.Cos(a), 94 + 19 * Mathf.Sin(a), 0.8f, Color.white);
            }
            GUI.matrix = previous;
        }

        private static void Disc(float x, float y, float radius, Color color) =>
            GUI.DrawTexture(new Rect(x - radius, y - radius, radius * 2, radius * 2),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, radius);
    }
}
#endif
