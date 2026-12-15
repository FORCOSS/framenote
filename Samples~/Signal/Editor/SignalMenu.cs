using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Forcoss.FrameNote.Sample
{
    internal static class SignalMenu
    {
        private const string Menu = "Tools/FrameNote/Run Signal Sample";

        [MenuItem(Menu, true)]
        private static bool Available() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(Menu)]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "Signal";
            var camera = new GameObject("Signal", typeof(Camera), typeof(SignalView)).GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.cullingMask = 0;
            EditorApplication.EnterPlaymode();
        }
    }
}
