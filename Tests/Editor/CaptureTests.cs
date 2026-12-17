using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Forcoss.FrameNote.Tests
{
    public sealed class CaptureTests
    {
        [Test]
        public void TranscriptPreservesNotesAndRejectsEmptyOutput()
        {
            Assert.That(Transcription.Append("Observation", "  Voice  "), Is.EqualTo("Observation\n\nVoice"));
            Assert.Throws<InvalidDataException>(() => Transcription.Append("Keep", " "));
            Assert.Throws<FileNotFoundException>(() => new LocalTranscript(Array.Empty<byte>(), "", "", null));
        }

        [TestCase(1f)]
        [TestCase(1.5f)]
        [TestCase(2f)]
        public void ZoomAndDpiPreservePoint(float scale)
        {
            var bounds = new Rect(11, 24, 400 * scale, 400 * scale);
            var image = FeedbackDrawing.Fit(bounds, 2560, 1440);
            var mark = FeedbackDrawing.PointInImage(image, bounds.center + new Vector2(100, -56.25f) * scale);
            Assert.That(mark, Is.EqualTo(new Vector2(0.75f, 0.75f)));
            Assert.That(FeedbackDrawing.PointInImage(image, bounds.min), Is.EqualTo(Vector2.up));
        }

        [Test]
        public void InternalFieldExistsAndAbsentFramesFailBeforeReadback()
        {
            Assert.That(GameFrame.Supported, Is.True, "Unity changed the Game view API.");
            Assert.Throws<InvalidOperationException>(() => GameFrame.Capture(null));
            var source = new RenderTexture(32, 32, 0);
            try { Assert.Throws<InvalidOperationException>(() => GameFrame.ReadFrame(source)); }
            finally { Object.DestroyImmediate(source); }
        }

        [TestCase(false, CursorLockMode.Locked, false)]
        [TestCase(true, CursorLockMode.Confined, true)]
        [TestCase(true, CursorLockMode.None, false)]
        public void RestoreIsIdempotent(bool paused, CursorLockMode mode, bool visible)
        {
            var input = new Input { Paused = paused, Lock = mode, Visible = visible };
            var state = new PlayState(input);
            state.Freeze();
            Assert.That((input.Paused, input.Lock, input.Visible), Is.EqualTo((true, CursorLockMode.None, true)));
            state.Restore(true);
            state.Restore(true);
            Assert.That(input.FocusCount, Is.EqualTo(1));
            Assert.That((input.Paused, input.Lock, input.Visible), Is.EqualTo((paused, mode, visible)));
        }

        [Test]
        public void RestoreWithoutFocusReleasesPauseOnExit()
        {
            var input = new Input();
            var state = new PlayState(input);
            state.Freeze();
            state.Restore(false);
            Assert.That(input.Paused, Is.False);
            Assert.That(input.FocusCount, Is.Zero);
        }

        private sealed class Input : IGameInput
        {
            public bool Paused { get; set; }
            public bool Visible { get; set; }
            public CursorLockMode Lock { get; set; }
            public int FocusCount { get; private set; }
            public void Focus() => FocusCount++;
        }

        [TestCase(Key.F8, Key.LeftShift, true, false)]
        [TestCase(Key.F9, Key.RightShift, true, true)]
        [TestCase(Key.F8, Key.LeftAlt, false, false)]
        [TestCase(Key.N, Key.LeftShift, false, false)]
        public void ReadsKeysBeforeEventApplication(Key key, Key modifier, bool expected, bool video)
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                using (StateEvent.From(keyboard, out var input))
                {
                    keyboard[modifier].WriteValueIntoEvent(1f, input);
                    keyboard[key].WriteValueIntoEvent(1f, input);
                    Assert.That(FeedbackCapture.TryShortcut(keyboard, input, out bool clip), Is.EqualTo(expected));
                    Assert.That(clip, Is.EqualTo(video));
                }
            }
            finally { InputSystem.RemoveDevice(keyboard); }
        }

        [Test]
        public void StaleVideoUpdateAfterExitIsSilent()
        {
            FeedbackCapture.RecordFrame();
            UnityEngine.TestTools.LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void AppleSpeechRejectsStandaloneBinaryBeforeStarting()
        {
            Assert.Throws<FileNotFoundException>(() =>
                new LocalTranscript(Array.Empty<byte>(), "/usr/bin/true", null, "en-US"));
        }

        [Test]
        public void VideoUsesBoundedEvenDimensions()
        {
            Assert.That(ClipRecorder.Size(3840, 2160), Is.EqualTo(new Vector2Int(1280, 720)));
            Assert.That(ClipRecorder.Size(601, 479), Is.EqualTo(new Vector2Int(600, 478)));
            Assert.Throws<InvalidOperationException>(() => ClipRecorder.Size(1, 100));
        }

        [Test]
        public void SyntheticMovieHasPosterAndRestoresGraphicsState()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("Requires a graphics device.");
            var initial = RenderTexture.active;
            bool srgb = GL.sRGBWrite;
            var source = RenderTexture.GetTemporary(320, 180);
            Texture2D poster = null;
            try
            {
                RenderTexture.active = source;
                GL.Clear(true, true, Color.red);
                using var recorder = new ClipRecorder();
                recorder.Sample(source, 0);
                GL.Clear(true, true, Color.green);
                recorder.Sample(source, 0.6);
                byte[] video = recorder.Finish(out poster);
                Assert.That(System.Text.Encoding.ASCII.GetString(video, 4, 4), Is.EqualTo("ftyp"));
                Assert.That(poster.GetPixel(2, 2).g, Is.GreaterThan(0.9f));
                Assert.That(RenderTexture.active, Is.EqualTo(source));
                Assert.That(GL.sRGBWrite, Is.EqualTo(srgb));
            }
            finally
            {
                if (poster)
                    Object.DestroyImmediate(poster);
                RenderTexture.active = initial;
                RenderTexture.ReleaseTemporary(source);
            }
        }

        [Test]
        public void ClipRecorderCapturesKeyframesAcrossIntervalsAndFinalFrame()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("Requires a graphics device.");
            var initial = RenderTexture.active;
            var source = RenderTexture.GetTemporary(160, 90);
            Texture2D poster = null;
            Texture2D[] frames = null;
            try
            {
                using var recorder = new ClipRecorder();
                RenderTexture.active = source;
                GL.Clear(true, true, Color.red);
                recorder.Sample(source, 0);
                GL.Clear(true, true, Color.green);
                recorder.Sample(source, 1.1);
                GL.Clear(true, true, Color.blue);
                recorder.Sample(source, 2.2);
                GL.Clear(true, true, Color.white);
                recorder.Sample(source, 2.5);

                byte[] video = recorder.Finish(out poster, out frames);
                Assert.That(video.Length, Is.GreaterThan(0));
                Assert.That(frames, Is.Not.Null);
                Assert.That(frames.Length, Is.EqualTo(4));
                Assert.That(frames[0].GetPixel(2, 2).r, Is.GreaterThan(0.9f));
                Assert.That(frames[1].GetPixel(2, 2).g, Is.GreaterThan(0.9f));
                Assert.That(frames[2].GetPixel(2, 2).b, Is.GreaterThan(0.9f));
                Assert.That(frames[3].GetPixel(2, 2).r, Is.GreaterThan(0.9f));
                Assert.That(frames[3].GetPixel(2, 2).b, Is.GreaterThan(0.9f));
                Assert.That(poster.GetPixel(2, 2).r, Is.GreaterThan(0.9f));
            }
            finally
            {
                if (poster)
                    Object.DestroyImmediate(poster);
                if (frames != null)
                {
                    foreach (var frame in frames)
                    {
                        if (frame)
                            Object.DestroyImmediate(frame);
                    }
                }
                RenderTexture.active = initial;
                RenderTexture.ReleaseTemporary(source);
            }
        }

        [Test]
        public void ClipRecorderCapsKeyframesAtSixteen()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("Requires a graphics device.");
            var initial = RenderTexture.active;
            var source = RenderTexture.GetTemporary(160, 90);
            Texture2D poster = null;
            Texture2D[] frames = null;
            try
            {
                using var recorder = new ClipRecorder();
                RenderTexture.active = source;
                GL.Clear(true, true, Color.cyan);
                for (int sec = 0; sec <= 14; sec++)
                    recorder.Sample(source, sec);
                recorder.Sample(source, 14.8);

                recorder.Finish(out poster, out frames);
                Assert.That(frames.Length, Is.EqualTo(ClipRecorder.MaxKeyframes));
            }
            finally
            {
                if (poster)
                    Object.DestroyImmediate(poster);
                if (frames != null)
                {
                    foreach (var frame in frames)
                    {
                        if (frame)
                            Object.DestroyImmediate(frame);
                    }
                }
                RenderTexture.active = initial;
                RenderTexture.ReleaseTemporary(source);
            }
        }

        [Test]
        public void LogBufferKeepsLatestEightWarningsAndErrors()
        {
            FeedbackCapture.ClearLogs();
            try
            {
                FeedbackCapture.RecordLog("Normal info log", "", LogType.Log);
                Assert.That(FeedbackCapture.SnapshotLogs(), Is.Empty);

                for (int i = 1; i <= 10; i++)
                    FeedbackCapture.RecordLog($"Issue {i}", "", i % 2 == 0 ? LogType.Error : LogType.Warning);

                string[] logs = FeedbackCapture.SnapshotLogs();
                Assert.That(logs.Length, Is.EqualTo(FeedbackCapture.MaxRecentLogs));
                Assert.That(logs[0], Is.EqualTo("[Warning] Issue 3"));
                Assert.That(logs[7], Is.EqualTo("[Error] Issue 10"));

                FeedbackCapture.ClearLogs();
                Assert.That(FeedbackCapture.SnapshotLogs(), Is.Empty);
            }
            finally
            {
                FeedbackCapture.ClearLogs();
            }
        }

        [Test]
        public void RecordingIndicatorFormatsElapsedAndLimit()
        {
            Assert.That(FeedbackCapture.FormatRecordingIndicator(4.2),
                Is.EqualTo("Recording 00:04 / 00:15  •  Shift+F9 to stop"));
        }

        [Test]
        public void CorruptArchiveIsPreserved()
        {
            var directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()));
            try
            {
                var session = new FeedbackSession(directory.FullName, "broken");
                var corrupt = new byte[] { 1, 2, 3 };
                File.WriteAllBytes(session.ArchivePath, corrupt);
                Assert.Throws<InvalidDataException>(() => session.Add(new FeedbackNote(), corrupt, null));
                Assert.That(File.ReadAllBytes(session.ArchivePath), Is.EqualTo(corrupt));
                Assert.That(directory.GetFiles().Length, Is.EqualTo(1));
            }
            finally { directory.Delete(true); }
        }
    }
}
