using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Forcoss.FrameNote
{
    internal sealed class WinFeedbackRecorder : IVoiceRecorder
    {
        public const int LimitSeconds = 120;
        public static bool IsSupported => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

        private readonly string _alias = "framenote_" + Guid.NewGuid().ToString("N");
        private readonly string _path = Path.Combine(Path.GetTempPath(), "framenote-" + Guid.NewGuid().ToString("N") + ".wav");
        private bool _open;
        private bool _recording;

        public void Start()
        {
            Send($"open new type waveaudio alias {_alias}");
            _open = true;
            try
            {
                Send($"set {_alias} time format ms");
                Send($"set {_alias} bitspersample 16 channels 1 samplespersec 16000 alignment 2 bytespersec 32000");
                Send($"record {_alias}");
                _recording = true;
            }
            catch
            {
                CloseSilently();
                throw;
            }
        }

        public byte[] Finish()
        {
            if (!_open)
                throw new InvalidOperationException("Voice recording was not started.");
            try
            {
                if (_recording)
                {
                    Send($"stop {_alias}");
                    _recording = false;
                }
                Send($"save {_alias} \"{_path}\"");
            }
            finally
            {
                CloseSilently();
            }

            if (!File.Exists(_path))
                throw new InvalidDataException("The microphone did not capture any audio.");
            return File.ReadAllBytes(_path);
        }

        public void Dispose()
        {
            CloseSilently();
            try
            {
                if (File.Exists(_path))
                    File.Delete(_path);
            }
            catch
            {
                // Ignore cleanup failure when the temporary file is already gone or locked.
            }
        }

        private void CloseSilently()
        {
            if (!_open)
                return;
            try
            {
                if (_recording)
                    mciSendStringW($"stop {_alias}", null, 0, IntPtr.Zero);
                mciSendStringW($"close {_alias}", null, 0, IntPtr.Zero);
            }
            finally
            {
                _recording = false;
                _open = false;
            }
        }

        private static void Send(string command)
        {
            int error = mciSendStringW(command, null, 0, IntPtr.Zero);
            if (error == 0)
                return;
            var message = new StringBuilder(256);
            string detail = mciGetErrorStringW(error, message, message.Capacity) ? message.ToString() : $"MCI error {error}";
            throw new InvalidOperationException("Windows microphone recording failed: " + detail);
        }

        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        private static extern int mciSendStringW(string command, StringBuilder returnValue, int returnLength, IntPtr callback);

        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        private static extern bool mciGetErrorStringW(int errorCode, StringBuilder errorText, int errorTextSize);
    }
}
