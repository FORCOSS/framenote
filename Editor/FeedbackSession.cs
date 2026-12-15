using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;
using CompressionLevel = System.IO.Compression.CompressionLevel;

namespace Forcoss.FrameNote
{
    [Serializable]
    internal sealed class FeedbackIndex
    {
        public int formatVersion = 1;
        public string session;
        public FeedbackNote[] notes;
    }

    [Serializable]
    internal sealed class FeedbackNote
    {
        public int number;
        public string capturedUtc;
        public string scene;
        public string scenePath;
        public string gameVersion;
        public string unityVersion;
        public double playSeconds;
        public int frame;
        public int width;
        public int height;
        public string screenshot;
        public string video;
        public string voice;
        public double voiceSeconds;
        public string text;
    }

    internal sealed class FeedbackSession
    {
        private const string IndexFile = "index.json";
        private readonly string _session;
        public string ArchivePath { get; }
        public int Count => File.Exists(ArchivePath) ? ReadIndex().notes.Length : 0;

        public FeedbackSession(string directory, string session)
        {
            _session = session;
            ArchivePath = Path.Combine(directory, "feedback-" + session + ".zip");
        }

        public static string NewId()
        {
            string timestamp = DateTime.UtcNow.ToString("yyyy-MM-dd_HH-mm-ss'Z'", CultureInfo.InvariantCulture);
            return timestamp + "-" + Guid.NewGuid().ToString("N").Substring(0, 8);
        }

        public int Add(FeedbackNote note, byte[] screenshot, byte[] wave, byte[] video = null)
        {
            if (screenshot == null || screenshot.Length == 0 || video?.Length == 0)
                throw new InvalidDataException("A capture is empty.");
            bool exists = File.Exists(ArchivePath);
            var notes = exists ? new List<FeedbackNote>(ReadIndex().notes) : new List<FeedbackNote>();
            string stem = (notes.Count + 1).ToString("D3", CultureInfo.InvariantCulture);
            note.number = notes.Count + 1;
            note.screenshot = stem + ".png";
            note.video = video == null ? null : stem + ".mp4";
            note.voice = wave == null ? null : stem + ".wav";
            note.voiceSeconds = wave == null ? 0 : FeedbackWave.Duration(wave);
            notes.Add(note);

            var index = new FeedbackIndex { session = _session, notes = notes.ToArray() };
            byte[] json = Encoding.UTF8.GetBytes(JsonUtility.ToJson(index, true) + "\n");

            Directory.CreateDirectory(Path.GetDirectoryName(ArchivePath));
            string temporary = ArchivePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                if (exists)
                    File.Copy(ArchivePath, temporary);

                using (var stream = new FileStream(temporary, FileMode.OpenOrCreate))
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Update))
                {
                    WriteEntry(archive, note.screenshot, screenshot, CompressionLevel.NoCompression);
                    if (video != null)
                        WriteEntry(archive, note.video, video, CompressionLevel.NoCompression);
                    if (wave != null)
                        WriteEntry(archive, note.voice, wave, CompressionLevel.Fastest);
                    archive.GetEntry(IndexFile)?.Delete();
                    WriteEntry(archive, IndexFile, json, CompressionLevel.Fastest);
                }

                if (exists)
                    File.Replace(temporary, ArchivePath, null);
                else
                    File.Move(temporary, ArchivePath);

                return note.number;
            }
            finally
            {
                File.Delete(temporary);
            }
        }

        private FeedbackIndex ReadIndex()
        {
            using (var stream = File.OpenRead(ArchivePath))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                var entry = archive.GetEntry(IndexFile) ?? throw new InvalidDataException("Feedback index is missing.");
                using (var reader = new StreamReader(entry.Open(), Encoding.UTF8))
                {
                    var index = JsonUtility.FromJson<FeedbackIndex>(reader.ReadToEnd());
                    if (index?.notes == null || index.formatVersion != 1 || index.session != _session)
                        throw new InvalidDataException("Feedback index is invalid.");
                    return index;
                }
            }
        }

        private static void WriteEntry(ZipArchive archive, string name, byte[] data, CompressionLevel compression)
        {
            using var stream = archive.CreateEntry(name, compression).Open();
            stream.Write(data, 0, data.Length);
        }
    }
}
