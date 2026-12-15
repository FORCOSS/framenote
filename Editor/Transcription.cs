using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace Forcoss.FrameNote
{
    internal enum SpeechProvider { WhisperCpp, AppleSpeech, OpenAI }

    internal interface ITranscription : IDisposable
    {
        bool TryRead(out string text);
    }

    internal static class Transcription
    {
        internal static ITranscription Start(SpeechProvider provider, byte[] audio)
        {
            switch (provider)
            {
                case SpeechProvider.WhisperCpp:
                    return new LocalTranscript(audio, SpeechSettings.Whisper, SpeechSettings.Model, null);
                case SpeechProvider.AppleSpeech:
                    return new LocalTranscript(audio, SpeechSettings.Apple, null, SpeechSettings.Locale);
                case SpeechProvider.OpenAI:
                    string key = Environment.GetEnvironmentVariable("FRAMENOTE_OPENAI_API_KEY");
                    if (string.IsNullOrWhiteSpace(key))
                        throw new InvalidOperationException("Set FRAMENOTE_OPENAI_API_KEY before starting Unity.");
                    if (!EditorUtility.DisplayDialog("Send audio to OpenAI?",
                        "This uploads only the attached WAV to api.openai.com for transcription. API charges may apply.",
                        "Send audio", "Cancel"))
                        return null;
                    return new CloudTranscript(audio, key);
                default:
                    throw new ArgumentOutOfRangeException(nameof(provider));
            }
        }

        internal static string Append(string existing, string transcript)
        {
            if (string.IsNullOrWhiteSpace(transcript))
                throw new InvalidDataException("No speech was recognized.");
            return string.IsNullOrWhiteSpace(existing) ? transcript.Trim() : existing.TrimEnd() + "\n\n" + transcript.Trim();
        }
    }

    internal sealed class LocalTranscript : ITranscription
    {
        private readonly string _directory = Path.Combine(Path.GetTempPath(), $"framenote-{Guid.NewGuid():N}");
        private readonly string _output;
        private readonly Process _process;
        private readonly Stopwatch _timer = Stopwatch.StartNew();

        internal LocalTranscript(byte[] audio, string executable, string model, string locale)
        {
            bool apple = model == null;
            if (apple && (!executable.EndsWith(".app", StringComparison.OrdinalIgnoreCase)
                || !Path.IsPathRooted(executable) || !File.Exists(Path.Combine(executable, "Contents", "Info.plist"))))
                throw new FileNotFoundException("Build FrameNoteSpeech.app and choose it in Speech Settings.");
            if (!apple && (!Path.IsPathRooted(executable) || !File.Exists(executable)))
                throw new FileNotFoundException("Choose the executable in Tools > FrameNote > Speech Settings.");
            if (model != null && (!Path.IsPathRooted(model) || !File.Exists(model)))
                throw new FileNotFoundException("Choose a whisper.cpp model in Speech Settings.");

            string input = Path.Combine(_directory, "voice.wav");
            string stem = Path.Combine(_directory, "transcript");
            _output = stem + ".txt";
            // Launch the bundle through macOS so Speech permission belongs to the helper.
            string args = apple
                ? $"-n -W -g {Quote(executable)} --args {Quote(input)} {Quote(_output)} {Quote(locale)}"
                : $"-m {Quote(model)} -f {Quote(input)} -l auto -otxt -of {Quote(stem)} -np";
            try
            {
                Directory.CreateDirectory(_directory);
                File.WriteAllBytes(input, audio);
                _process = Process.Start(new ProcessStartInfo(apple ? "/usr/bin/open" : executable, args)
                {
                    UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true
                }) ?? throw new InvalidOperationException("Could not start the speech provider.");
                // Drain both streams without putting transcripts or file paths in the Unity log.
                _process.BeginOutputReadLine();
                _process.BeginErrorReadLine();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private static string Quote(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.IndexOfAny(new[] { '"', '\r', '\n' }) >= 0)
                throw new ArgumentException("Check the speech provider paths and locale.");
            return "\"" + value + "\"";
        }

        public bool TryRead(out string text)
        {
            text = null;
            if (!_process.HasExited)
            {
                if (_timer.Elapsed.TotalSeconds > 180)
                    throw new TimeoutException("Transcription timed out.");
                return false;
            }
            int code = _process.ExitCode;
            if (File.Exists(_output + ".error") && int.TryParse(File.ReadAllText(_output + ".error"), out int providerCode))
                code = providerCode;
            if (code != 0 || !File.Exists(_output))
                throw new InvalidOperationException(code switch
                {
                    69 => "Apple Speech has no on-device support for this locale.",
                    0 => "The speech provider exited without a transcript.",
                    75 => "Transcription timed out.",
                    77 => "Speech recognition permission was denied.",
                    _ => $"Local transcription failed ({code}). Check Speech Settings."
                });
            text = File.ReadAllText(_output);
            return true;
        }

        public void Dispose()
        {
            try
            {
                if (_process != null && !_process.HasExited)
                {
                    _process.Kill();
                    _process.WaitForExit(1000);
                }
            }
            catch (Exception) { UnityEngine.Debug.LogWarning("FrameNote could not stop the speech helper."); }
            finally
            {
                _process?.Dispose();
                try
                {
                    if (Directory.Exists(_directory))
                        Directory.Delete(_directory, true);
                }
                catch (Exception) { UnityEngine.Debug.LogWarning("FrameNote could not remove temporary speech files."); }
            }
        }
    }

    internal sealed class CloudTranscript : ITranscription
    {
        private readonly UnityWebRequest _request;

        [Serializable]
        private sealed class Response { public string text = null; }

        internal CloudTranscript(byte[] audio, string key)
        {
            var form = new WWWForm();
            form.AddField("model", "gpt-transcribe");
            form.AddBinaryData("file", audio, "voice.wav", "audio/wav");
            _request = UnityWebRequest.Post("https://api.openai.com/v1/audio/transcriptions", form);
            try
            {
                _request.timeout = 120;
                _request.redirectLimit = 0;
                _request.SetRequestHeader("Authorization", "Bearer " + key);
                _request.SendWebRequest();
            }
            catch
            {
                _request.Dispose();
                throw;
            }
        }

        public bool TryRead(out string text)
        {
            text = null;
            if (!_request.isDone)
                return false;
            if (_request.result != UnityWebRequest.Result.Success)
                throw new InvalidOperationException($"OpenAI transcription failed (HTTP {_request.responseCode}).");
            text = JsonUtility.FromJson<Response>(_request.downloadHandler.text)?.text;
            return true;
        }

        public void Dispose()
        {
            if (!_request.isDone)
                _request.Abort();
            _request.Dispose();
        }
    }
}
