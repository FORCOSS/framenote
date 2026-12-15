using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Forcoss.FrameNote
{
    internal sealed class SpeechSettings : EditorWindow
    {
        private const string Prefix = "Forcoss.FrameNote.Speech.";
        private static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        internal static SpeechProvider Provider
        {
            get => (SpeechProvider)EditorPrefs.GetInt(Prefix + "Provider", 0);
            set => EditorPrefs.SetInt(Prefix + "Provider", (int)value);
        }

        internal static string Whisper => EditorPrefs.GetString(Prefix + "Executable", "/opt/homebrew/bin/whisper-cli");
        internal static string Model => EditorPrefs.GetString(Prefix + "Model", "");
        internal static string Apple => EditorPrefs.GetString(Prefix + "AppleApp",
            Path.Combine(Home, "Library/Application Support/FrameNote/FrameNoteSpeech.app"));
        internal static string Locale => EditorPrefs.GetString(Prefix + "Locale", "en-US");

        internal static string Name(SpeechProvider provider) => provider switch
        {
            SpeechProvider.WhisperCpp => "whisper.cpp",
            SpeechProvider.AppleSpeech => "Apple Speech",
            _ => "OpenAI"
        };

        [MenuItem("Tools/FrameNote/Speech Settings")]
        internal static void Open()
        {
            var window = GetWindow<SpeechSettings>(true, "FrameNote Speech");
            window.minSize = new Vector2(430, 215);
        }

        private void OnGUI()
        {
            GUILayout.Space(10);
            EditorGUILayout.LabelField("Voice transcription", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            int choice = EditorGUILayout.Popup("Provider", (int)Provider, new[] { "whisper.cpp", "Apple Speech", "OpenAI" });
            if (EditorGUI.EndChangeCheck())
                Provider = (SpeechProvider)choice;
            switch (Provider)
            {
                case SpeechProvider.WhisperCpp:
                    Choose("whisper-cli", "Executable", Whisper);
                    Choose("GGML model", "Model", Model);
                    EditorGUILayout.HelpBox("Local processing. Select a trusted executable and a multilingual model.", MessageType.Info);
                    break;
                case SpeechProvider.AppleSpeech:
                    Choose("Speech helper", "AppleApp", Apple);
                    string locale = EditorGUILayout.TextField("Locale", Locale);
                    if (locale != Locale)
                        EditorPrefs.SetString(Prefix + "Locale", locale);
                    EditorGUILayout.HelpBox("Build the helper as described in the README. Requires on-device recognition for the selected locale.", MessageType.Info);
                    break;
                case SpeechProvider.OpenAI:
                    EditorGUILayout.HelpBox("Set FRAMENOTE_OPENAI_API_KEY in Unity's launch environment. Each transcription asks before sending the WAV to OpenAI.", MessageType.Info);
                    break;
            }
        }

        private static void Choose(string label, string key, string path)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.SelectableLabel(label, GUILayout.Width(110), GUILayout.Height(20));
                EditorGUILayout.SelectableLabel(path, GUILayout.Height(20));
                if (!GUILayout.Button("Choose", GUILayout.Width(70)))
                    return;
                string selected = EditorUtility.OpenFilePanel(label, Home, key == "AppleApp" ? "app" : "");
                if (!string.IsNullOrEmpty(selected))
                    EditorPrefs.SetString(Prefix + key, selected);
            }
        }
    }
}
