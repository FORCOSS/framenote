using System;
using System.IO;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.ShortcutManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace Forcoss.FrameNote
{
    [InitializeOnLoad]
    [NoAutoStaticsCleanup] // Editor subscriptions outlive Play Mode; pending requests are cleared on exit.
    internal static partial class FeedbackCapture
    {
        private const string NewNoteMenu = "Tools/FrameNote/New Note";
        private const string RevealMenu = "Tools/FrameNote/Reveal Latest ZIP";
        private const string SessionKey = "Forcoss.FrameNote.Session";
        private static PlayState _pendingRestore;
        private static EditorWindow _gameInputRequest;
        private static EditorWindow _queuedGame;
        private static bool _inputClip;
        private static bool _queuedClip;
        private static FeedbackWindow _window;

        private static string DirectoryPath => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "FrameNotes"));
        private static bool CanCapture => EditorApplication.isPlaying && EditorApplication.isPlayingOrWillChangePlaymode
            && !EditorApplication.isCompiling && _window == null && _pendingRestore == null && _clip == null;

        static FeedbackCapture()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            InputSystem.onEvent += ObserveGameKeys;
            InputSystem.onAfterUpdate += QueueGameInputRequest;
            AssemblyReloadEvents.beforeAssemblyReload += BeforeReload;
        }

        [MenuItem(NewNoteMenu, true)]
        private static bool CanCreateNote() => CanCapture;

        [MenuItem(NewNoteMenu)]
        private static void CreateNote() => OpenNote(null);

        [MenuItem(RevealMenu, true)]
        private static bool CanRevealLatest() => Directory.Exists(DirectoryPath);

        [MenuItem(RevealMenu)]
        private static void RevealLatest()
        {
            try
            {
                var latest = new DirectoryInfo(DirectoryPath).GetFiles("feedback-*.zip")
                    .OrderByDescending(file => file.LastWriteTimeUtc).FirstOrDefault();
                if (latest != null)
                    EditorUtility.RevealInFinder(latest.FullName);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("FrameNote could not reveal the latest ZIP. " + ex.Message);
            }
        }

        [Shortcut("FrameNote/New Note", KeyCode.F8, ShortcutModifiers.Shift)]
        private static void GameShortcut()
        {
            QueueGameCapture(EditorWindow.focusedWindow);
        }

        private static void ObserveGameKeys(InputEventPtr input, InputDevice device)
        {
            if (!IsPlayerInputUpdate() || device is not Keyboard keyboard
                || !(input.IsA<StateEvent>() || input.IsA<DeltaStateEvent>()))
                return;

            // Before the event is applied, controls still report the preceding state. Read the
            // press here so a release in the same update cannot erase this shortcut.
            if (!TryShortcut(keyboard, input, out bool clip))
                return;
            var game = EditorWindow.focusedWindow;
            if ((CanCapture || (clip && _clip != null)) && GameFrame.IsGameView(game))
            {
                _gameInputRequest = game;
                _inputClip = clip;
            }
        }

        internal static bool TryShortcut(Keyboard keyboard, InputEventPtr input, out bool clip)
        {
            clip = PressStarted(keyboard.f9Key, input);
            return (clip || PressStarted(keyboard.f8Key, input))
                && (PressedInEvent(keyboard.leftShiftKey, input) || PressedInEvent(keyboard.rightShiftKey, input))
                && !HasCommandModifier(keyboard, input);
        }

        private static bool PressStarted(KeyControl key, InputEventPtr input) =>
            !key.isPressed && PressedInEvent(key, input);

        private static bool HasCommandModifier(Keyboard keyboard, InputEventPtr input) =>
            PressedInEvent(keyboard.leftMetaKey, input) || PressedInEvent(keyboard.rightMetaKey, input)
            || PressedInEvent(keyboard.leftCtrlKey, input) || PressedInEvent(keyboard.rightCtrlKey, input)
            || PressedInEvent(keyboard.leftAltKey, input) || PressedInEvent(keyboard.rightAltKey, input);

        private static bool PressedInEvent(KeyControl key, InputEventPtr input)
        {
            return key.ReadValueFromEvent(input, out float value) ? value > 0.5f : key.isPressed;
        }

        private static bool IsPlayerInputUpdate() =>
            InputState.currentUpdateType is InputUpdateType.Dynamic or InputUpdateType.Fixed or InputUpdateType.Manual;

        private static void QueueGameInputRequest()
        {
            if (!_gameInputRequest || !IsPlayerInputUpdate())
                return;
            var game = _gameInputRequest;
            _gameInputRequest = null;
            QueueGameCapture(game, _inputClip);
        }

        private static void QueueGameCapture(EditorWindow game, bool clip = false)
        {
            if ((!CanCapture && !(clip && _clip != null)) || _queuedGame || !GameFrame.IsGameView(game))
                return;
            _queuedClip = clip;
            _queuedGame = game;
            EditorApplication.delayCall += OpenQueuedNote;
        }

        private static void OpenQueuedNote()
        {
            var game = _queuedGame;
            _queuedGame = null;
            if (!game || game != EditorWindow.focusedWindow)
                return;
            if (_queuedClip)
                ToggleClip(game);
            else
                OpenNote(game);
        }

        private static void CancelPendingCapture()
        {
            _gameInputRequest = null;
            _queuedGame = null;
            EditorApplication.delayCall -= OpenQueuedNote;
        }

        private static void BeforeReload()
        {
            CancelPendingCapture();
            DiscardClip();
            InputSystem.onEvent -= ObserveGameKeys;
            InputSystem.onAfterUpdate -= QueueGameInputRequest;
            if (_window)
                _window.CloseForAssemblyReload();
            FinishRestore(false);
        }

        private static void OpenNote(EditorWindow game, Texture2D frame = null, byte[] video = null)
        {
            if (!CanCapture)
            {
                if (frame)
                    UnityEngine.Object.DestroyImmediate(frame);
                return;
            }

            FeedbackWindow window = null;
            bool shown = false;
            try
            {
                if (!frame)
                {
                    if (!game)
                        game = GameFrame.Find();
                    frame = GameFrame.Capture(game);
                }
                var scene = SceneManager.GetActiveScene();
                var note = new FeedbackNote
                {
                    capturedUtc = DateTime.UtcNow.ToString("O"),
                    scene = scene.name,
                    scenePath = scene.path,
                    gameVersion = Application.version,
                    unityVersion = Application.unityVersion,
                    playSeconds = Time.timeSinceLevelLoadAsDouble,
                    frame = Time.frameCount,
                    width = frame.width,
                    height = frame.height
                };
                string session = SessionState.GetString(SessionKey, "");
                if (string.IsNullOrEmpty(session))
                    SessionState.SetString(SessionKey, session = FeedbackSession.NewId());

                window = ScriptableObject.CreateInstance<FeedbackWindow>();
                window.SetDraft(game, frame, note, new FeedbackSession(DirectoryPath, session), video);
                frame = null;
                _window = window;
                window.ShowUtility();
                shown = true;
                window.PositionOverEditor();
                window.Focus();
            }
            catch (Exception ex)
            {
                if (window && shown)
                    window.Close();
                else if (window)
                    UnityEngine.Object.DestroyImmediate(window);
                if (frame)
                    UnityEngine.Object.DestroyImmediate(frame);
                Debug.LogWarning("FrameNote could not open a note. " + ex.Message);
                if (game)
                    game.ShowNotification(new GUIContent("No game frame captured. See the Console."));
            }
        }

        public static void ForgetWindow(FeedbackWindow window)
        {
            if (_window == window)
                _window = null;
        }

        internal static void RestoreGame(PlayState state)
        {
            // Let the utility window release native focus first on macOS.
            _pendingRestore = state;
            EditorApplication.delayCall += RestoreAfterClose;
        }

        private static void RestoreAfterClose() => FinishRestore(true);

        private static void FinishRestore(bool focus)
        {
            EditorApplication.delayCall -= RestoreAfterClose;
            var state = _pendingRestore;
            _pendingRestore = null;
            if (EditorApplication.isPlaying)
                state?.Restore(focus && EditorApplication.isPlayingOrWillChangePlaymode);
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode)
                SessionState.SetString(SessionKey, FeedbackSession.NewId());
            if (change == PlayModeStateChange.ExitingPlayMode)
            {
                CancelPendingCapture();
                DiscardClip();
                FinishRestore(false);
                if (_window)
                    _window.OnPlayExit();
                SessionState.EraseString(SessionKey);
            }
        }
    }
}
