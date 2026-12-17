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
        public string category;
        public string cameraPosition;
        public string cameraRotation;
        public string[] recentLogs;
    }

    internal sealed class FeedbackSession
    {
        private const string IndexFile = "index.json";
        private const string ReportFile = "report.html";
        private readonly string _session;
        public string SessionId => _session;
        public string ArchivePath { get; }
        public int Count => File.Exists(ArchivePath) ? ReadIndex().notes.Length : 0;

        public FeedbackSession(string directory, string session)
        {
            _session = session;
            ArchivePath = Path.Combine(directory, "feedback-" + session + ".zip");
        }

        private FeedbackSession(string archivePath, string session, bool _)
        {
            ArchivePath = archivePath;
            _session = session;
        }

        public static FeedbackSession Open(string archivePath)
        {
            var index = ReadIndexFromPath(archivePath, null);
            return new FeedbackSession(archivePath, index.session, true);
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
            int nextNumber = notes.Count + 1;
            string stem = nextNumber.ToString("D3", CultureInfo.InvariantCulture);
            note.number = nextNumber;
            note.screenshot = stem + ".png";
            note.video = video == null ? null : stem + ".mp4";
            note.voice = wave == null ? null : stem + ".wav";
            note.voiceSeconds = wave == null ? 0 : FeedbackWave.Duration(wave);
            note.category = FeedbackCategories.Normalize(note.category);
            notes.Add(note);

            var index = new FeedbackIndex { session = _session, notes = notes.ToArray() };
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
                    WriteMetadata(archive, index);
                }

                CommitTemp(temporary, exists);
                return note.number;
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }

        public FeedbackIndex ReadIndex() => ReadIndexFromPath(ArchivePath, _session);

        public byte[] ReadEntry(string name)
        {
            if (string.IsNullOrEmpty(name))
                return null;
            using var stream = File.OpenRead(ArchivePath);
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
            var entry = archive.GetEntry(name);
            if (entry == null)
                return null;
            return ReadEntryBytes(entry);
        }

        public void SaveIndex(FeedbackIndex index)
        {
            if (index?.notes == null || index.formatVersion != 1)
                throw new InvalidDataException("Feedback index is invalid.");
            if (!File.Exists(ArchivePath))
                throw new FileNotFoundException("Session archive not found.", ArchivePath);
            index.session = _session;

            string temporary = ArchivePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.Copy(ArchivePath, temporary);
                using (var stream = new FileStream(temporary, FileMode.Open))
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Update))
                {
                    WriteMetadata(archive, index);
                }
                CommitTemp(temporary, true);
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }

        public void UpdateNote(int number, string text, string category)
        {
            var index = ReadIndex();
            FeedbackNote target = null;
            foreach (var note in index.notes)
            {
                if (note != null && note.number == number)
                {
                    target = note;
                    break;
                }
            }
            if (target == null)
                throw new InvalidOperationException($"Note {number} was not found.");

            target.text = text?.Trim() ?? "";
            target.category = FeedbackCategories.Normalize(category);
            SaveIndex(index);
        }

        public void DeleteNote(int number)
        {
            var index = ReadIndex();
            var remaining = new List<FeedbackNote>(index.notes.Length);
            bool removed = false;
            foreach (var note in index.notes)
            {
                if (note != null && note.number == number)
                {
                    removed = true;
                    continue;
                }
                if (note != null)
                    remaining.Add(note);
            }
            if (!removed)
                throw new InvalidOperationException($"Note {number} was not found.");

            string temporary = ArchivePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var sourceStream = File.OpenRead(ArchivePath))
                using (var sourceArchive = new ZipArchive(sourceStream, ZipArchiveMode.Read))
                using (var destStream = new FileStream(temporary, FileMode.CreateNew))
                using (var destArchive = new ZipArchive(destStream, ZipArchiveMode.Create))
                {
                    for (int i = 0; i < remaining.Count; i++)
                    {
                        var note = remaining[i];
                        int newNumber = i + 1;
                        string stem = newNumber.ToString("D3", CultureInfo.InvariantCulture);

                        note.screenshot = CopyRenumberedEntry(sourceArchive, destArchive, note.screenshot, stem + ".png", CompressionLevel.NoCompression);
                        note.video = CopyRenumberedEntry(sourceArchive, destArchive, note.video, stem + ".mp4", CompressionLevel.NoCompression);
                        note.voice = CopyRenumberedEntry(sourceArchive, destArchive, note.voice, stem + ".wav", CompressionLevel.Fastest);
                        note.number = newNumber;
                    }

                    var updated = new FeedbackIndex { session = _session, notes = remaining.ToArray() };
                    WriteMetadata(destArchive, updated);
                }

                CommitTemp(temporary, true);
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }

        private void CommitTemp(string temporary, bool exists)
        {
            if (exists)
                File.Replace(temporary, ArchivePath, null);
            else
                File.Move(temporary, ArchivePath);
        }

        private static FeedbackIndex ReadIndexFromPath(string archivePath, string expectedSession)
        {
            using var stream = File.OpenRead(archivePath);
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
            var entry = archive.GetEntry(IndexFile) ?? throw new InvalidDataException("Feedback index is missing.");
            using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
            var index = JsonUtility.FromJson<FeedbackIndex>(reader.ReadToEnd());
            if (index?.notes == null || index.formatVersion != 1 || string.IsNullOrEmpty(index.session))
                throw new InvalidDataException("Feedback index is invalid.");
            if (!string.IsNullOrEmpty(expectedSession) && index.session != expectedSession)
                throw new InvalidDataException("Feedback index is invalid.");
            return index;
        }

        private static string CopyRenumberedEntry(
            ZipArchive source, ZipArchive destination, string oldName, string newName, CompressionLevel compression)
        {
            if (string.IsNullOrEmpty(oldName))
                return null;
            var entry = source.GetEntry(oldName);
            if (entry == null)
                return null;
            byte[] data = ReadEntryBytes(entry);
            WriteEntry(destination, newName, data, compression);
            return newName;
        }

        private static void WriteMetadata(ZipArchive archive, FeedbackIndex index)
        {
            byte[] json = Encoding.UTF8.GetBytes(JsonUtility.ToJson(index, true) + "\n");
            byte[] html = Encoding.UTF8.GetBytes(SessionReport.ToHtml(index));
            if (archive.Mode == ZipArchiveMode.Update)
            {
                archive.GetEntry(IndexFile)?.Delete();
                archive.GetEntry(ReportFile)?.Delete();
            }
            WriteEntry(archive, IndexFile, json, CompressionLevel.Fastest);
            WriteEntry(archive, ReportFile, html, CompressionLevel.Fastest);
        }

        private static byte[] ReadEntryBytes(ZipArchiveEntry entry)
        {
            using var stream = entry.Open();
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            return buffer.ToArray();
        }

        private static void WriteEntry(ZipArchive archive, string name, byte[] data, CompressionLevel compression)
        {
            using var stream = archive.CreateEntry(name, compression).Open();
            stream.Write(data, 0, data.Length);
        }
    }
}
