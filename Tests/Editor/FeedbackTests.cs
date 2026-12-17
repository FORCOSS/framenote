using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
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
        public void DrawingShapesAndBrushSizesSupportPreviewUndoRedoAndExport()
        {
            Assert.That(FeedbackDrawing.Multiplier(BrushSize.S), Is.EqualTo(0.7f));
            Assert.That(FeedbackDrawing.Multiplier(BrushSize.M), Is.EqualTo(1.0f));
            Assert.That(FeedbackDrawing.Multiplier(BrushSize.L), Is.EqualTo(1.6f));

            var frame = new Texture2D(120, 120, TextureFormat.RGB24, false);
            var decoded = new Texture2D(2, 2);
            try
            {
                frame.SetPixels32(Enumerable.Repeat(new Color32(10, 20, 30, 255), 120 * 120).ToArray());
                frame.Apply();

                using var drawing = new FeedbackDrawing(120, 120);
                // Degenerate click with Rect does not leave an empty shape.
                drawing.Tool = DrawTool.Rect;
                drawing.BeginStroke(new Vector2(0.5f, 0.5f));
                drawing.EndStroke();
                Assert.That(drawing.HasStrokes, Is.False);

                // Live preview works before EndStroke().
                drawing.Tool = DrawTool.Rect;
                drawing.Size = BrushSize.S;
                drawing.Ink = new Color32(255, 104, 96, 255);
                drawing.BeginStroke(new Vector2(0.2f, 0.2f));
                drawing.AddPoint(new Vector2(0.8f, 0.8f));
                int previewPixels = drawing.Overlay.GetPixels32().Count(p => p.a != 0);
                Assert.That(previewPixels, Is.GreaterThan(0));
                drawing.EndStroke();
                int smallRectPixels = drawing.Overlay.GetPixels32().Count(p => p.a != 0);
                Assert.That(smallRectPixels, Is.EqualTo(previewPixels));

                // Larger brush produces more painted pixels.
                drawing.Clear();
                drawing.Size = BrushSize.L;
                drawing.BeginStroke(new Vector2(0.2f, 0.2f));
                drawing.AddPoint(new Vector2(0.8f, 0.8f));
                drawing.EndStroke();
                int largeRectPixels = drawing.Overlay.GetPixels32().Count(p => p.a != 0);
                Assert.That(largeRectPixels, Is.GreaterThan(smallRectPixels));

                // Arrow and Circle render and support Undo / Redo.
                drawing.Tool = DrawTool.Arrow;
                drawing.Size = BrushSize.M;
                drawing.Ink = new Color32(79, 227, 216, 255);
                drawing.BeginStroke(new Vector2(0.15f, 0.5f));
                drawing.AddPoint(new Vector2(0.85f, 0.5f));
                drawing.EndStroke();
                int afterArrow = drawing.Overlay.GetPixels32().Count(p => p.a != 0);
                Assert.That(afterArrow, Is.GreaterThan(largeRectPixels));

                drawing.Tool = DrawTool.Circle;
                drawing.BeginStroke(new Vector2(0.3f, 0.3f));
                drawing.AddPoint(new Vector2(0.7f, 0.7f));
                drawing.EndStroke();
                int afterCircle = drawing.Overlay.GetPixels32().Count(p => p.a != 0);
                Assert.That(afterCircle, Is.GreaterThan(afterArrow));

                drawing.Undo();
                Assert.That(drawing.Overlay.GetPixels32().Count(p => p.a != 0), Is.EqualTo(afterArrow));
                drawing.Redo();
                Assert.That(drawing.Overlay.GetPixels32().Count(p => p.a != 0), Is.EqualTo(afterCircle));

                Assert.That(decoded.LoadImage(drawing.EncodePng(frame)), Is.True);
                Assert.That((Color32)decoded.GetPixel(60, 60), Is.EqualTo(new Color32(79, 227, 216, 255)));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(frame);
                UnityEngine.Object.DestroyImmediate(decoded);
            }
        }

        [Test]
        public void VoicePreviewReadsPcmAndSkipsPadding()
        {
            Assert.That(FeedbackWave.Envelope(MakeWave(800), 16), Is.All.EqualTo(1000f / 32768));
        }

        [Test]
        public void WaveDecodePcm16ReadsSamplesAndRejectsInvalidFormat()
        {
            byte[] wave = MakeWave(400);
            float[] samples = FeedbackWave.DecodePcm16(wave, out int channels, out int sampleRate);
            Assert.That(channels, Is.EqualTo(1));
            Assert.That(sampleRate, Is.EqualTo(8000));
            Assert.That(samples.Length, Is.EqualTo(400));
            Assert.That(samples, Is.All.EqualTo(1000f / 32768f).Within(1e-6f));

            byte[] non16Bit = MakeWave(100, bitsPerSample: 8);
            Assert.Throws<InvalidDataException>(() => FeedbackWave.DecodePcm16(non16Bit));
            Assert.Throws<InvalidDataException>(() => FeedbackWave.DecodePcm16(null));

            using var preview = new AudioPreview();
            if (AudioPreview.IsSupported)
            {
                Assert.That(preview.Play(wave), Is.True);
                preview.Stop();
                Assert.That(preview.IsPlaying, Is.False);
            }
        }

        [Test]
        public void ExistingSessionArchiveKeepsScreenshotAudioAndTextTogether()
        {
            string directory = Path.Combine(Path.GetTempPath(), "playtest-test-" + Guid.NewGuid());
            try
            {
                var session = new FeedbackSession(directory, "test-one");
                var voice = MakeWave(800);
                Assert.That(session.Add(new FeedbackNote
                {
                    scene = "Signal",
                    text = "First note — café",
                    category = "Bug",
                    cameraPosition = "(1.00, 2.00, -3.00)",
                    recentLogs = new[] { "[Warning] Beacon missed" }
                }, new byte[] { 1, 2 }, voice, new byte[] { 5, 6 }), Is.EqualTo(1));
                var reopened = new FeedbackSession(directory, "test-one");
                Assert.That(reopened.Add(new FeedbackNote { text = "Second note" }, new byte[] { 3, 4 }, null), Is.EqualTo(2));
                Assert.That(reopened.Count, Is.EqualTo(2));
                Assert.That(new FeedbackSession(directory, "test-two").Count, Is.Zero);
                Assert.That(Directory.GetFiles(directory).Length, Is.EqualTo(1));

                using var file = File.OpenRead(reopened.ArchivePath);
                using var archive = new ZipArchive(file, ZipArchiveMode.Read);
                Assert.That(archive.Entries.Select(entry => entry.FullName),
                    Is.EquivalentTo(new[] { "001.png", "001.wav", "001.mp4", "002.png", "index.json", "report.html" }));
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
                Assert.That(index.notes[0].category, Is.EqualTo("Bug"));
                Assert.That(index.notes[0].cameraPosition, Is.EqualTo("(1.00, 2.00, -3.00)"));
                Assert.That(index.notes[0].recentLogs, Is.EqualTo(new[] { "[Warning] Beacon missed" }));
                Assert.That(index.notes[1].number, Is.EqualTo(2));
                Assert.That(index.notes[1].text, Is.EqualTo("Second note"));

                string html = Encoding.UTF8.GetString(Read(archive, "report.html"));
                Assert.That(html, Does.Contain("First note — café"));
                Assert.That(html, Does.Contain("001.mp4"));
                Assert.That(html, Does.Contain("001.wav"));
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, recursive: true);
            }
        }

        [Test]
        public void SessionUpdateAndDeleteRenumberMediaAndRegenerateReport()
        {
            string directory = Path.Combine(Path.GetTempPath(), "playtest-edit-" + Guid.NewGuid());
            try
            {
                var session = new FeedbackSession(directory, "edit-one");
                var wav = MakeWave(400);
                session.Add(new FeedbackNote { text = "One", category = "Bug" }, new byte[] { 10 }, wav);
                session.Add(new FeedbackNote { text = "Two", category = "Visual" }, new byte[] { 20 }, null, new byte[] { 99 });
                session.Add(new FeedbackNote { text = "Three", category = "Idea" }, new byte[] { 30 }, null);

                session.UpdateNote(2, "Two edited", "Feel");
                var afterUpdate = FeedbackSession.Open(session.ArchivePath).ReadIndex();
                Assert.That(afterUpdate.notes[1].text, Is.EqualTo("Two edited"));
                Assert.That(afterUpdate.notes[1].category, Is.EqualTo("Feel"));
                string htmlUpdated = Encoding.UTF8.GetString(session.ReadEntry("report.html"));
                Assert.That(htmlUpdated, Does.Contain("Two edited"));
                Assert.That(htmlUpdated, Does.Contain("Feel"));

                session.DeleteNote(2);
                Assert.Throws<InvalidOperationException>(() => session.DeleteNote(99));

                using (var file = File.OpenRead(session.ArchivePath))
                using (var archive = new ZipArchive(file, ZipArchiveMode.Read))
                {
                    Assert.That(archive.Entries.Select(e => e.FullName),
                        Is.EquivalentTo(new[] { "001.png", "001.wav", "002.png", "index.json", "report.html" }));
                }
                Assert.That(session.ReadEntry("002.png"), Is.EqualTo(new byte[] { 30 }));
                Assert.That(session.ReadEntry("002.mp4"), Is.Null);
                var afterDelete = session.ReadIndex();
                Assert.That(afterDelete.notes.Length, Is.EqualTo(2));
                Assert.That(afterDelete.notes[1].number, Is.EqualTo(2));
                Assert.That(afterDelete.notes[1].text, Is.EqualTo("Three"));

                Assert.That(session.Add(new FeedbackNote { text = "Four" }, new byte[] { 40 }, null), Is.EqualTo(3));
                Assert.That(session.ReadEntry("003.png"), Is.EqualTo(new byte[] { 40 }));
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, recursive: true);
            }
        }

        [Test]
        public void SessionReportEscapesHtmlAndExportsMarkdown()
        {
            var index = new FeedbackIndex
            {
                session = "sec-1",
                notes = new[]
                {
                    new FeedbackNote
                    {
                        number = 1,
                        capturedUtc = "2026-12-17T20:00:00Z",
                        scene = "Bad<Scene>&\"Title\"",
                        scenePath = "Assets/Scenes/Bad.unity",
                        playSeconds = 12,
                        frame = 420,
                        width = 1280,
                        height = 720,
                        screenshot = "001.png",
                        video = "001.mp4",
                        voice = "001.wav",
                        voiceSeconds = 3,
                        category = "Bug",
                        cameraPosition = "(1.50, 2.00, -4.00)",
                        cameraRotation = "(15.00, 90.00, 0.00)",
                        text = "<script>alert('xss')</script> & </script>",
                        recentLogs = new[] { "[Error] <NullRef> & </script>" }
                    }
                }
            };

            string html = SessionReport.ToHtml(index);
            Assert.That(html, Does.Not.Contain("<script>alert('xss')"));
            Assert.That(html, Does.Not.Contain("Bad<Scene>"));
            Assert.That(html, Does.Contain("&lt;script&gt;alert(&#39;xss&#39;)&lt;/script&gt;"));
            Assert.That(html, Does.Contain("\\u003c/script\\u003e"));
            Assert.That(html, Does.Contain("<video controls"));
            Assert.That(html, Does.Contain("<audio controls"));
            Assert.That(html, Does.Contain("data-shot=\"001.png\""));
            Assert.That(html, Does.Not.Contain("https://cdn"));

            string md = SessionReport.ToMarkdown(index);
            Assert.That(md, Does.Contain("# FrameNote Session `sec-1`"));
            Assert.That(md, Does.Contain("## Note 01 · Bug"));
            Assert.That(md, Does.Contain("![Note 01](001.png)"));
            Assert.That(md, Does.Contain("`001.mp4`"));
            Assert.That(md, Does.Contain("`001.wav`"));
            Assert.That(md, Does.Contain("[Error] <NullRef> & </script>"));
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

        private static byte[] MakeWave(int sampleCount, ushort bitsPerSample = 16)
        {
            using var buffer = new MemoryStream();
            using var writer = new BinaryWriter(buffer, Encoding.ASCII);
            int bytesPerSample = bitsPerSample / 8;
            writer.Write(new[] { 'R', 'I', 'F', 'F' });
            writer.Write(46 + sampleCount * bytesPerSample);
            writer.Write(new[] { 'W', 'A', 'V', 'E' });
            writer.Write(new[] { 'J', 'U', 'N', 'K' });
            writer.Write(1);
            writer.Write((ushort)0);
            writer.Write(new[] { 'f', 'm', 't', ' ' });
            writer.Write(16);
            writer.Write((ushort)1);
            writer.Write((ushort)1);
            writer.Write(8000);
            writer.Write(8000 * bytesPerSample);
            writer.Write((ushort)bytesPerSample);
            writer.Write(bitsPerSample);
            writer.Write(new[] { 'd', 'a', 't', 'a' });
            writer.Write(sampleCount * bytesPerSample);
            for (int i = 0; i < sampleCount; i++)
            {
                if (bitsPerSample == 16)
                    writer.Write((short)1000);
                else
                    writer.Write((byte)128);
            }
            return buffer.ToArray();
        }
    }
}
