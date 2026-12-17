using System;
using System.IO;
using System.Runtime.InteropServices;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace Forcoss.FrameNote
{
    // Unity's Microphone writes silence while Play Mode is paused. The editor's signed
    // macOS app has audio-input entitlement and carries the microphone usage description.
    internal sealed class MacFeedbackRecorder : IVoiceRecorder
    {
        public const int LimitSeconds = 120;
        public enum Permission { NotDetermined, Restricted, Denied, Authorized }
        public static bool IsSupported => RuntimeInformation.IsOSPlatform(OSPlatform.OSX);
        private readonly string _path = Path.Combine(Path.GetTempPath(), "framenote-" + Guid.NewGuid().ToString("N") + ".wav");
        private IntPtr _recorder;

        public static Permission GetPermission()
        {
            using var pool = new AutoreleasePool();
            LoadAudioFramework();
            return (Permission)(long)Send(Class("AVCaptureDevice"), Sel("authorizationStatusForMediaType:"), Text("soun"));
        }

        public static void PromptForPermission()
        {
            using var pool = new AutoreleasePool();
            LoadAudioFramework();
            var purpose = Send(
                Send(Class("NSBundle"), Sel("mainBundle")), Sel("objectForInfoDictionaryKey:"), Text("NSMicrophoneUsageDescription"));
            if (purpose == IntPtr.Zero)
                throw new InvalidOperationException("This Unity editor has no microphone usage description.");

            var device = Send(Class("AVCaptureDevice"), Sel("defaultDeviceWithMediaType:"), Text("soun"));
            if (device == IntPtr.Zero)
                throw new InvalidOperationException("No microphone is available.");

            // The first creation of a device input asks macOS for permission. Poll the authorization
            // state in the editor afterward so no managed callbacks survive an assembly reload.
            SendWithError(Class("AVCaptureDeviceInput"), Sel("deviceInputWithDevice:error:"), device, IntPtr.Zero);
        }

        public void Start()
        {
            using var pool = new AutoreleasePool();
            var settings = Send(Class("NSMutableDictionary"), Sel("dictionary"));
            Set(settings, "AVFormatIDKey", 1819304813); // kAudioFormatLinearPCM ('lpcm')
            Set(settings, "AVSampleRateKey", 16000);
            Set(settings, "AVNumberOfChannelsKey", 1);
            Set(settings, "AVLinearPCMBitDepthKey", 16);
            var url = Send(Class("NSURL"), Sel("fileURLWithPath:"), Text(_path));
            _recorder = InitRecorder(Send(Class("AVAudioRecorder"), Sel("alloc")), Sel("initWithURL:settings:error:"), url, settings, IntPtr.Zero);
            if (_recorder == IntPtr.Zero || !SendBool(_recorder, Sel("recordForDuration:"), LimitSeconds))
                throw new InvalidOperationException("The microphone could not start. Check the selected input in macOS Sound settings.");
        }

        public byte[] Finish()
        {
            Release();
            if (!File.Exists(_path))
                throw new InvalidDataException("The microphone did not capture any audio.");
            return File.ReadAllBytes(_path);
        }

        public void Dispose()
        {
            Release();
            File.Delete(_path);
        }

        private void Release()
        {
            if (_recorder == IntPtr.Zero)
                return;
            using var pool = new AutoreleasePool();
            SendVoid(_recorder, Sel("stop"));
            SendVoid(_recorder, Sel("release"));
            _recorder = IntPtr.Zero;
        }

        private static void Set(IntPtr settings, string key, int value)
        {
            var number = Number(Class("NSNumber"), Sel("numberWithInt:"), value);
            SendPair(settings, Sel("setObject:forKey:"), number, Text(key));
        }

#if UNITY_6000_7_OR_NEWER
        [NoAutoStaticsCleanup] // The framework handle is shared across Play sessions.
#endif
        private static IntPtr _framework;
        private static void LoadAudioFramework()
        {
            const int lazyBinding = 1;
            if (_framework == IntPtr.Zero)
                _framework = OpenLibrary("/System/Library/Frameworks/AVFoundation.framework/AVFoundation", lazyBinding);
            if (_framework == IntPtr.Zero || Class("AVCaptureDevice") == IntPtr.Zero || Class("AVAudioRecorder") == IntPtr.Zero)
                throw new InvalidOperationException("macOS audio recording is unavailable.");
        }

        private const string ObjC = "/usr/lib/libobjc.A.dylib";
        private const string SystemLibrary = "/usr/lib/libSystem.B.dylib";

        private static IntPtr Text(string value) => SendText(Class("NSString"), Sel("stringWithUTF8String:"), value);

        [DllImport(SystemLibrary, EntryPoint = "dlopen")]
        private static extern IntPtr OpenLibrary(string path, int flags);
        [DllImport(ObjC, EntryPoint = "objc_getClass")]
        private static extern IntPtr Class(string name);
        [DllImport(ObjC, EntryPoint = "sel_registerName")]
        private static extern IntPtr Sel(string name);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")]
        private static extern IntPtr Send(IntPtr receiver, IntPtr selector);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")]
        private static extern IntPtr Send(IntPtr receiver, IntPtr selector, IntPtr argument);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")]
        private static extern IntPtr SendWithError(IntPtr receiver, IntPtr selector, IntPtr device, IntPtr error);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")]
        private static extern IntPtr SendText(IntPtr receiver, IntPtr selector, [MarshalAs(UnmanagedType.LPUTF8Str)] string argument);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")]
        private static extern IntPtr Number(IntPtr receiver, IntPtr selector, int number);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")]
        private static extern IntPtr InitRecorder(IntPtr receiver, IntPtr selector, IntPtr url, IntPtr settings, IntPtr error);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern bool SendBool(IntPtr receiver, IntPtr selector, double duration);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")]
        private static extern void SendPair(IntPtr receiver, IntPtr selector, IntPtr first, IntPtr second);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")]
        private static extern void SendVoid(IntPtr receiver, IntPtr selector);
        [DllImport(ObjC, EntryPoint = "objc_autoreleasePoolPush")]
        private static extern IntPtr PushPool();
        [DllImport(ObjC, EntryPoint = "objc_autoreleasePoolPop")]
        private static extern void PopPool(IntPtr pool);

        private sealed class AutoreleasePool : IDisposable
        {
            private readonly IntPtr _pool = PushPool();
            public void Dispose() => PopPool(_pool);
        }
    }
}
