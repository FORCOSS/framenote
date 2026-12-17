using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Forcoss.FrameNote
{
    // Private Unity API lives here. Never substitute desktop pixels or a different camera.
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    internal static class GameFrame
    {
        private static readonly Type View = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        private static readonly FieldInfo Texture = View?.GetField("m_RenderTexture",
            BindingFlags.Instance | BindingFlags.NonPublic);

        internal static bool Supported => Texture != null && typeof(RenderTexture).IsAssignableFrom(Texture.FieldType);
        internal static bool IsGameView(EditorWindow view) => view && View?.IsInstanceOfType(view) == true;

        internal static EditorWindow Find()
        {
            if (!Supported)
                throw new NotSupportedException($"FrameNote cannot access the Game view in Unity {Application.unityVersion}.");
            if (IsGameView(EditorWindow.focusedWindow))
                return EditorWindow.focusedWindow;
            return Resources.FindObjectsOfTypeAll(View).OfType<EditorWindow>()
                .FirstOrDefault(view => Texture.GetValue(view) is RenderTexture rt && rt && rt.IsCreated());
        }

        internal static RenderTexture Source(EditorWindow game)
        {
            if (!Supported)
                throw new NotSupportedException($"Unsupported Game view in Unity {Application.unityVersion}.");
            return IsGameView(game) ? Texture.GetValue(game) as RenderTexture : null;
        }

        internal static Texture2D Capture(EditorWindow game) => ReadFrame(Source(game));

        internal static Texture2D ReadFrame(RenderTexture source, Vector2Int size = default, Texture2D reuse = null)
        {
            if (!source || !source.IsCreated())
                throw new InvalidOperationException("No frame is ready. Focus the Game tab and try again.");

            // This is the render resolution, independent of Game view zoom and display DPI.
            if (size == default)
                size = new Vector2Int(source.width, source.height);
            var previous = RenderTexture.active;
            bool previousSrgbWrite = GL.sRGBWrite;
            var target = RenderTexture.GetTemporary(size.x, size.y, 0,
                RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Texture2D frame = reuse;
            try
            {
                frame ??= new Texture2D(size.x, size.y, TextureFormat.RGBA32, false)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp
                };
                GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
                bool flip = SystemInfo.graphicsUVStartsAtTop;
                Graphics.Blit(source, target, flip ? new Vector2(1, -1) : Vector2.one, flip ? Vector2.up : Vector2.zero);
                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                frame.Apply(false);
                return frame;
            }
            catch
            {
                if (frame && !reuse)
                    UnityEngine.Object.DestroyImmediate(frame);
                throw;
            }
            finally
            {
                GL.sRGBWrite = previousSrgbWrite;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }
    }
}
