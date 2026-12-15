using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Forcoss.FrameNote;
using NUnit.Framework;
using UnityEngine;

namespace Forcoss.FrameNote.Tests
{
    public sealed class FeedbackTests
    {
        [Test]
        public void ScreenshotExportContainsStrokesAndPreservesUnmarkedPixels()
        {
            var frame = new Texture2D(96, 48, TextureFormat.RGB24, false);
            var decoded = new Texture2D(2, 2);
            var background = new Color32(20, 40, 100, 255);
            try
            {
                frame.SetPixels32(Enumerable.Repeat(background, 96 * 48).ToArray());
                frame.Apply();
                using var drawing = new FeedbackDrawing(frame.width, frame.height);
                var fit = FeedbackDrawing.Fit(new Rect(10, 20, 160, 160), frame.width, frame.height);
                Assert.That(fit, Is.EqualTo(new Rect(10, 60, 160, 80)));
                drawing.BeginStroke(FeedbackDrawing.PointInImage(fit, new Vector2(30, 80)));
                drawing.AddPoint(FeedbackDrawing.PointInImage(fit, new Vector2(150, 80)));
                drawing.EndStroke();
                drawing.BeginStroke(FeedbackDrawing.PointInImage(fit, new Vector2(90, 120)));
                drawing.EndStroke();

                Assert.That(decoded.LoadImage(drawing.EncodePng(frame)), Is.True);
                Assert.That((decoded.width, decoded.height), Is.EqualTo((frame.width, frame.height)));
                Assert.That((Color32)decoded.GetPixel(48, 35), Is.EqualTo(new Color32(255, 223, 43, 255)));
                Assert.That((Color32)decoded.GetPixel(48, 12), Is.EqualTo(new Color32(255, 223, 43, 255)));
                Assert.That((Color32)decoded.GetPixel(48, 0), Is.EqualTo(background));

                drawing.Undo();
                Assert.That(decoded.LoadImage(drawing.EncodePng(frame)), Is.True);
                Assert.That((Color32)decoded.GetPixel(48, 35), Is.EqualTo(new Color32(255, 223, 43, 255)));
                Assert.That((Color32)decoded.GetPixel(48, 12), Is.EqualTo(background));

                drawing.Clear();
                Assert.That(decoded.LoadImage(drawing.EncodePng(frame)), Is.True);
                Assert.That(decoded.GetPixels32(), Is.All.EqualTo(background));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(frame);
                UnityEngine.Object.DestroyImmediate(decoded);
            }
        }

        [Test]
        public void RedoKeepsOriginalInkAndNewStrokeClearsHistory()
        {
            using var drawing = new FeedbackDrawing(48, 48);
            drawing.Ink = Color.red;
            drawing.BeginStroke(Vector2.one * 0.5f);
            drawing.EndStroke();
            drawing.Undo();
            drawing.Ink = Color.green;
            drawing.Redo();
            Assert.That(drawing.Overlay.GetPixel(24, 24), Is.EqualTo(Color.red));
            drawing.Undo();
            drawing.BeginStroke(Vector2.one);
            Assert.That(drawing.CanRedo, Is.False);
            drawing.Clear();
            Assert.That(drawing.Overlay.GetPixel(47, 47).a, Is.Zero);
        }

        [Test]
        public void VoicePreviewReadsPcmAndSkipsPadding()
        {
            Assert.That(FeedbackWave.Envelope(MakeWave(800), 16), Is.All.EqualTo(1000f / 32768));
        }

        [Test]
        public void ExistingSessionArchiveKeepsScreenshotAudioAndTextTogether()
        {
            string directory = Path.Combine(Path.GetTempPath(), "playtest-test-" + Guid.NewGuid());
            try
            {
                var session = new FeedbackSession(directory, "test-one");
                var voice = MakeWave(800);
                Assert.That(session.Add(new FeedbackNote { scene = "Signal", text = "First note — café" }, new byte[] { 1, 2 }, voice, new byte[] { 5, 6 }), Is.EqualTo(1));
                var reopened = new FeedbackSession(directory, "test-one");
                Assert.That(reopened.Add(new FeedbackNote { text = "Second note" }, new byte[] { 3, 4 }, null), Is.EqualTo(2));
                Assert.That(reopened.Count, Is.EqualTo(2));
                Assert.That(new FeedbackSession(directory, "test-two").Count, Is.Zero);
                Assert.That(Directory.GetFiles(directory).Length, Is.EqualTo(1));

                using var file = File.OpenRead(reopened.ArchivePath);
                using var archive = new ZipArchive(file, ZipArchiveMode.Read);
                Assert.That(archive.Entries.Select(entry => entry.FullName),
                    Is.EquivalentTo(new[] { "001.png", "001.wav", "001.mp4", "002.png", "index.json" }));
                Assert.That(Read(archive, "001.png"), Is.EqualTo(new byte[] { 1, 2 }));
                Assert.That(Read(archive, "002.png"), Is.EqualTo(new byte[] { 3, 4 }));
                Assert.That(Read(archive, "001.wav"), Is.EqualTo(voice));
                Assert.That(Read(archive, "001.mp4"), Is.EqualTo(new byte[] { 5, 6 }));
                var index = JsonUtility.FromJson<FeedbackIndex>(Encoding.UTF8.GetString(Read(archive, "index.json")));
                Assert.That(index.notes[0].screenshot, Is.EqualTo("001.png"));
                Assert.That(index.notes[0].voice, Is.EqualTo("001.wav"));
                Assert.That(index.notes[0].video, Is.EqualTo("001.mp4"));
                Assert.That(index.notes[0].voiceSeconds, Is.EqualTo(0.1).Within(1e-6));
                Assert.That(index.notes[0].scene, Is.EqualTo("Signal"));
                Assert.That(index.notes[0].text, Is.EqualTo("First note — café"));
                Assert.That(index.notes[1].number, Is.EqualTo(2));
                Assert.That(index.notes[1].text, Is.EqualTo("Second note"));
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, recursive: true);
            }
        }

        [Test]
        public void WaveDurationSkipsPaddingAndRejectsAnEmptyOrTruncatedRecording()
        {
            byte[] wave = MakeWave(400);
            Assert.That(FeedbackWave.Duration(wave), Is.EqualTo(0.05).Within(1e-6));
            Assert.Throws<InvalidDataException>(() => FeedbackWave.Duration(MakeWave(0)));
            Assert.Throws<InvalidDataException>(() => FeedbackWave.Duration(wave.Take(wave.Length - 1).ToArray()));
        }

        [Test]
        public void MacRecorderCanQueryPermissionWithoutRecording()
        {
            if (!MacFeedbackRecorder.IsSupported)
                Assert.Ignore("The recording backend is available in the macOS editor.");
            Assert.That(Enum.IsDefined(typeof(MacFeedbackRecorder.Permission), MacFeedbackRecorder.GetPermission()), Is.True);
        }

        private static byte[] Read(ZipArchive archive, string name)
        {
            using var entry = archive.GetEntry(name).Open();
            using var bytes = new MemoryStream();
            entry.CopyTo(bytes);
            return bytes.ToArray();
        }

        private static byte[] MakeWave(int sampleCount)
        {
            using var buffer = new MemoryStream();
            using var writer = new BinaryWriter(buffer, Encoding.ASCII);
            writer.Write(new[] { 'R', 'I', 'F', 'F' });
            writer.Write(46 + sampleCount * 2);
            writer.Write(new[] { 'W', 'A', 'V', 'E' });
            writer.Write(new[] { 'J', 'U', 'N', 'K' });
            writer.Write(1);
            writer.Write((ushort)0);
            writer.Write(new[] { 'f', 'm', 't', ' ' });
            writer.Write(16);
            writer.Write((ushort)1);
            writer.Write((ushort)1);
            writer.Write(8000);
            writer.Write(16000);
            writer.Write((ushort)2);
            writer.Write((ushort)16);
            writer.Write(new[] { 'd', 'a', 't', 'a' });
            writer.Write(sampleCount * 2);
            for (int i = 0; i < sampleCount; i++)
                writer.Write((short)1000);
            return buffer.ToArray();
        }
    }
}
