using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Forcoss.FrameNote
{
    internal sealed class SessionBrowserWindow : EditorWindow
    {
        private sealed class SessionEntry
        {
            public string ArchivePath;
            public string FileName;
            public DateTime LastWriteUtc;
            public long SizeBytes;
            public string SessionId;
            public int NoteCount;
            public string Error;
        }

        private static readonly string[] FilterCategories = { "All", "Bug", "Visual", "Feel", "Audio", "Idea" };

        private readonly List<SessionEntry> _sessions = new();
        private readonly Dictionary<int, Texture2D> _thumbnails = new();
        private readonly Dictionary<int, string> _draftTexts = new();
        private readonly Dictionary<int, string> _draftCategories = new();
        private readonly HashSet<int> _expandedLogs = new();
        private readonly AudioPreview _preview = new();

        private string _selectedPath;
        private FeedbackSession _selectedSession;
        private FeedbackIndex _index;
        private string _loadError;
        private string _search = "";
        private string _categoryFilter = "";
        private int _playingNote = -1;
        private Vector2 _sessionListScroll;
        private Vector2 _notesScroll;

        [MenuItem("Tools/FrameNote/Browse Sessions")]
        internal static void Open()
        {
            var window = GetWindow<SessionBrowserWindow>("FrameNote Sessions");
            window.minSize = new Vector2(860, 520);
            window.RefreshSessions();
        }

        private void OnEnable()
        {
            EditorApplication.update += TickPreview;
            RefreshSessions();
        }

        private void OnFocus()
        {
            RefreshSessions(preserveEdits: true);
        }

        private void OnDisable()
        {
            EditorApplication.update -= TickPreview;
            _preview.Dispose();
            _playingNote = -1;
            ClearThumbnails();
        }

        private void TickPreview()
        {
            if (_playingNote != -1 && !_preview.IsPlaying)
            {
                _playingNote = -1;
                Repaint();
            }
        }

        private void RefreshSessions(bool preserveEdits = false)
        {
            _sessions.Clear();
            string dir = FeedbackCapture.DirectoryPath;
            if (Directory.Exists(dir))
            {
                var files = new DirectoryInfo(dir).GetFiles("feedback-*.zip")
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .ThenByDescending(f => f.Name, StringComparer.OrdinalIgnoreCase);
                foreach (var file in files)
                {
                    var item = new SessionEntry
                    {
                        ArchivePath = file.FullName,
                        FileName = file.Name,
                        LastWriteUtc = file.LastWriteTimeUtc,
                        SizeBytes = file.Length
                    };
                    try
                    {
                        var session = FeedbackSession.Open(file.FullName);
                        var index = session.ReadIndex();
                        item.SessionId = index.session;
                        item.NoteCount = index.notes?.Length ?? 0;
                    }
                    catch (Exception ex)
                    {
                        item.Error = ex.Message;
                    }
                    _sessions.Add(item);
                }
            }

            if (_sessions.Count == 0)
            {
                ClearSelection();
                return;
            }

            if (string.IsNullOrEmpty(_selectedPath) || !_sessions.Any(s => string.Equals(s.ArchivePath, _selectedPath, StringComparison.Ordinal)))
                SelectSession(_sessions[0].ArchivePath);
            else if (!preserveEdits)
                SelectSession(_selectedPath);
        }

        private void ClearSelection()
        {
            _preview.Stop();
            _playingNote = -1;
            _selectedPath = null;
            _selectedSession = null;
            _index = null;
            _loadError = null;
            _draftTexts.Clear();
            _draftCategories.Clear();
            _expandedLogs.Clear();
            ClearThumbnails();
        }

        private void SelectSession(string archivePath)
        {
            _preview.Stop();
            _playingNote = -1;
            _selectedPath = archivePath;
            _selectedSession = null;
            _index = null;
            _loadError = null;
            _draftTexts.Clear();
            _draftCategories.Clear();
            _expandedLogs.Clear();
            ClearThumbnails();

            if (string.IsNullOrEmpty(archivePath) || !File.Exists(archivePath))
                return;

            try
            {
                _selectedSession = FeedbackSession.Open(archivePath);
                _index = _selectedSession.ReadIndex();
                if (_index?.notes != null)
                {
                    foreach (var note in _index.notes)
                    {
                        if (note == null)
                            continue;
                        _draftTexts[note.number] = note.text ?? "";
                        _draftCategories[note.number] = FeedbackCategories.Normalize(note.category);
                    }
                }
            }
            catch (Exception ex)
            {
                _loadError = ex.Message;
            }
        }

        private void ClearThumbnails()
        {
            foreach (var tex in _thumbnails.Values)
            {
                if (tex)
                    DestroyImmediate(tex);
            }
            _thumbnails.Clear();
        }

        private Texture2D GetThumbnail(FeedbackNote note)
        {
            if (note == null || string.IsNullOrEmpty(note.screenshot) || _selectedSession == null)
                return null;
            if (_thumbnails.TryGetValue(note.number, out var cached))
                return cached;

            Texture2D tex = null;
            try
            {
                byte[] bytes = _selectedSession.ReadEntry(note.screenshot);
                if (bytes != null && bytes.Length > 0)
                {
                    tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                    {
                        hideFlags = HideFlags.HideAndDontSave
                    };
                    if (!tex.LoadImage(bytes, true))
                    {
                        DestroyImmediate(tex);
                        tex = null;
                    }
                }
            }
            catch
            {
                if (tex)
                    DestroyImmediate(tex);
                tex = null;
            }
            _thumbnails[note.number] = tex;
            return tex;
        }

        private void OnGUI()
        {
            DrawTopBar();
            using (new EditorGUILayout.HorizontalScope())
            {
                DrawSessionSidebar();
                DrawSessionDetail();
            }
        }

        private void DrawTopBar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(64)))
                    RefreshSessions();

                GUILayout.Space(8);
                GUILayout.Label("Filter:", GUILayout.Width(40));
                _search = EditorGUILayout.TextField(_search, EditorStyles.toolbarSearchField, GUILayout.Width(220));
                if (!string.IsNullOrEmpty(_search) && GUILayout.Button("Clear", EditorStyles.toolbarButton, GUILayout.Width(44)))
                {
                    _search = "";
                    GUI.FocusControl(null);
                }

                GUILayout.Space(8);
                foreach (string cat in FilterCategories)
                {
                    string filterValue = cat == "All" ? "" : cat;
                    bool active = string.Equals(_categoryFilter, filterValue, StringComparison.OrdinalIgnoreCase);
                    if (GUILayout.Toggle(active, cat, EditorStyles.toolbarButton, GUILayout.ExpandWidth(false)))
                        _categoryFilter = filterValue;
                }

                GUILayout.FlexibleSpace();

                using (new EditorGUI.DisabledScope(_selectedSession == null || _index == null))
                {
                    if (GUILayout.Button("Open report.html", EditorStyles.toolbarButton))
                        ExtractAndOpenReport();
                    if (GUILayout.Button("Copy Markdown", EditorStyles.toolbarButton))
                    {
                        EditorGUIUtility.systemCopyBuffer = SessionReport.ToMarkdown(_index);
                        ShowNotification(new GUIContent("Copied Markdown"));
                    }
                    if (GUILayout.Button("Save report.md", EditorStyles.toolbarButton))
                        SaveMarkdownFile();
                    if (GUILayout.Button("Reveal ZIP", EditorStyles.toolbarButton))
                        EditorUtility.RevealInFinder(_selectedSession.ArchivePath);
                }
            }
        }

        private void DrawSessionSidebar()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(250), GUILayout.ExpandHeight(true)))
            {
                GUILayout.Space(4);
                EditorGUILayout.LabelField($"Sessions ({_sessions.Count})", EditorStyles.boldLabel);
                _sessionListScroll = EditorGUILayout.BeginScrollView(_sessionListScroll);
                if (_sessions.Count == 0)
                {
                    EditorGUILayout.HelpBox("No session ZIPs found under FrameNotes/.", MessageType.Info);
                }
                else
                {
                    foreach (var item in _sessions)
                    {
                        bool selected = string.Equals(item.ArchivePath, _selectedPath, StringComparison.Ordinal);
                        GUIStyle style = selected ? (GUIStyle)"SelectionRect" : EditorStyles.helpBox;
                        using (new EditorGUILayout.VerticalScope(style))
                        {
                            string title = string.IsNullOrEmpty(item.SessionId) ? item.FileName : item.SessionId;
                            if (GUILayout.Button(title, EditorStyles.boldLabel))
                                SelectSession(item.ArchivePath);
                            string subtitle = item.Error != null
                                ? "Invalid archive"
                                : $"{item.NoteCount} {(item.NoteCount == 1 ? "note" : "notes")}  ·  {FormatBytes(item.SizeBytes)}";
                            EditorGUILayout.LabelField(subtitle, EditorStyles.miniLabel);
                        }
                        GUILayout.Space(2);
                    }
                }
                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawSessionDetail()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true)))
            {
                if (_sessions.Count == 0)
                {
                    GUILayout.FlexibleSpace();
                    EditorGUILayout.LabelField("Capture notes in Play Mode with Shift+F8 or Shift+F9.", EditorStyles.centeredGreyMiniLabel);
                    GUILayout.FlexibleSpace();
                    return;
                }
                if (_loadError != null)
                {
                    EditorGUILayout.HelpBox("Could not open session ZIP: " + _loadError, MessageType.Error);
                    return;
                }
                if (_index?.notes == null)
                    return;

                var filtered = _index.notes.Where(MatchesFilter).ToList();
                EditorGUILayout.LabelField(
                    $"Session {_index.session}  —  Showing {filtered.Count} of {_index.notes.Length} notes",
                    EditorStyles.miniBoldLabel);

                _notesScroll = EditorGUILayout.BeginScrollView(_notesScroll);
                if (filtered.Count == 0)
                {
                    EditorGUILayout.HelpBox("No notes match the current filter.", MessageType.Info);
                }
                else
                {
                    foreach (var note in filtered)
                        DrawNoteCard(note);
                }
                EditorGUILayout.EndScrollView();
            }
        }

        private bool MatchesFilter(FeedbackNote note)
        {
            if (note == null)
                return false;
            string noteCategory = FeedbackCategories.Normalize(note.category);
            if (!string.IsNullOrEmpty(_categoryFilter)
                && !string.Equals(noteCategory, _categoryFilter, StringComparison.OrdinalIgnoreCase))
                return false;

            if (string.IsNullOrWhiteSpace(_search))
                return true;

            string q = _search.Trim();
            if (ContainsIgnoreCase(note.text, q)
                || ContainsIgnoreCase(note.scene, q)
                || ContainsIgnoreCase(note.scenePath, q)
                || ContainsIgnoreCase(noteCategory, q)
                || ContainsIgnoreCase(note.cameraPosition, q))
                return true;

            if (note.recentLogs != null)
            {
                foreach (string line in note.recentLogs)
                {
                    if (ContainsIgnoreCase(line, q))
                        return true;
                }
            }
            return false;
        }

        private void DrawNoteCard(FeedbackNote note)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    string cat = FeedbackCategories.Normalize(note.category);
                    string badge = string.IsNullOrEmpty(cat) ? "" : $"  [{cat}]";
                    string scene = string.IsNullOrEmpty(note.scene) ? "Untitled scene" : note.scene;
                    EditorGUILayout.LabelField($"Note {note.number:00}{badge}  ·  {scene}", EditorStyles.boldLabel);
                    GUILayout.FlexibleSpace();
                    EditorGUILayout.LabelField(
                        $"{FormatClock(note.playSeconds)}  ·  Frame {note.frame:N0}  ·  {note.width}×{note.height}",
                        EditorStyles.miniLabel, GUILayout.Width(250));
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    Texture2D thumb = GetThumbnail(note);
                    Rect thumbRect = GUILayoutUtility.GetRect(220, 124, GUILayout.Width(220), GUILayout.Height(124));
                    EditorGUI.DrawRect(thumbRect, NoteTheme.Canvas);
                    if (thumb)
                    {
                        GUI.DrawTexture(thumbRect, thumb, ScaleMode.ScaleToFit);
                        if (GUI.Button(thumbRect, GUIContent.none, GUIStyle.none))
                            OpenEntryExternally(note.screenshot);
                        EditorGUIUtility.AddCursorRect(thumbRect, MouseCursor.Link);
                    }
                    else
                    {
                        GUI.Label(thumbRect, "No preview", EditorStyles.centeredGreyMiniLabel);
                    }

                    GUILayout.Space(8);
                    using (new EditorGUILayout.VerticalScope())
                    {
                        if (!string.IsNullOrEmpty(note.capturedUtc) || !string.IsNullOrEmpty(note.cameraPosition))
                        {
                            string meta = string.IsNullOrEmpty(note.cameraPosition)
                                ? $"Captured: {note.capturedUtc}"
                                : $"Camera: {note.cameraPosition}  rot {note.cameraRotation}";
                            EditorGUILayout.LabelField(meta, EditorStyles.miniLabel);
                        }

                        string draftText = _draftTexts.TryGetValue(note.number, out var t) ? t : (note.text ?? "");
                        string draftCat = _draftCategories.TryGetValue(note.number, out var c) ? c : FeedbackCategories.Normalize(note.category);

                        int catIdx = Array.FindIndex(FeedbackCategories.All, item =>
                            string.Equals(item == "None" ? "" : item, draftCat, StringComparison.OrdinalIgnoreCase));
                        if (catIdx < 0)
                            catIdx = 0;

                        using (new EditorGUILayout.HorizontalScope())
                        {
                            EditorGUILayout.LabelField("Category", GUILayout.Width(60));
                            int nextCatIdx = EditorGUILayout.Popup(catIdx, FeedbackCategories.All, GUILayout.Width(110));
                            if (nextCatIdx != catIdx)
                                _draftCategories[note.number] = FeedbackCategories.All[nextCatIdx] == "None" ? "" : FeedbackCategories.All[nextCatIdx];
                        }

                        EditorGUI.BeginChangeCheck();
                        string edited = EditorGUILayout.TextArea(draftText, GUILayout.MinHeight(56));
                        if (EditorGUI.EndChangeCheck())
                            _draftTexts[note.number] = edited;

                        draftText = _draftTexts.TryGetValue(note.number, out t) ? t : "";
                        draftCat = _draftCategories.TryGetValue(note.number, out c) ? c : "";
                        bool dirty = !string.Equals(draftText.Trim(), (note.text ?? "").Trim(), StringComparison.Ordinal)
                            || !string.Equals(draftCat, FeedbackCategories.Normalize(note.category), StringComparison.OrdinalIgnoreCase);

                        GUILayout.Space(4);
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            using (new EditorGUI.DisabledScope(!dirty))
                            {
                                if (GUILayout.Button("Save changes", GUILayout.Width(100)))
                                    SaveNoteEdits(note.number, draftText, draftCat);
                            }

                            if (!string.IsNullOrEmpty(note.voice) && AudioPreview.IsSupported)
                            {
                                bool playing = _playingNote == note.number && _preview.IsPlaying;
                                string voiceLabel = playing ? "Stop WAV" : $"Play ({FormatClock(note.voiceSeconds)})";
                                if (GUILayout.Button(voiceLabel, GUILayout.Width(96)))
                                {
                                    if (playing)
                                    {
                                        _preview.Stop();
                                        _playingNote = -1;
                                    }
                                    else
                                        PlayNoteVoice(note);
                                }
                            }

                            if (!string.IsNullOrEmpty(note.video))
                            {
                                if (GUILayout.Button("Open MP4", GUILayout.Width(82)))
                                    OpenEntryExternally(note.video);
                            }

                            GUILayout.FlexibleSpace();
                            if (GUILayout.Button("Delete", GUILayout.Width(68)))
                                ConfirmAndDelete(note.number);
                        }
                    }
                }

                if (note.recentLogs != null && note.recentLogs.Length > 0)
                {
                    bool open = _expandedLogs.Contains(note.number);
                    bool nextOpen = EditorGUILayout.Foldout(open, $"Recent console warnings/errors ({note.recentLogs.Length})", true);
                    if (nextOpen != open)
                    {
                        if (nextOpen) _expandedLogs.Add(note.number);
                        else _expandedLogs.Remove(note.number);
                    }
                    if (nextOpen)
                        EditorGUILayout.HelpBox(string.Join("\n", note.recentLogs), MessageType.None);
                }
            }
            GUILayout.Space(4);
        }

        private void SaveNoteEdits(int number, string text, string category)
        {
            try
            {
                _selectedSession.UpdateNote(number, text, category);
                string path = _selectedSession.ArchivePath;
                RefreshSessions();
                SelectSession(path);
                ShowNotification(new GUIContent($"Saved Note {number:00}"));
            }
            catch (Exception ex)
            {
                EditorUtility.DisplayDialog("Save Failed", ex.Message, "OK");
            }
        }

        private void ConfirmAndDelete(int number)
        {
            if (!EditorUtility.DisplayDialog(
                "Delete Note?",
                $"Delete Note {number:00} from this session? Remaining notes will be renumbered and the ZIP will be rewritten.",
                "Delete",
                "Cancel"))
                return;

            try
            {
                _preview.Stop();
                _playingNote = -1;
                string path = _selectedSession.ArchivePath;
                _selectedSession.DeleteNote(number);
                RefreshSessions();
                SelectSession(path);
                ShowNotification(new GUIContent($"Deleted Note {number:00}"));
            }
            catch (Exception ex)
            {
                EditorUtility.DisplayDialog("Delete Failed", ex.Message, "OK");
            }
        }

        private void PlayNoteVoice(FeedbackNote note)
        {
            try
            {
                byte[] wav = _selectedSession.ReadEntry(note.voice);
                if (wav != null && _preview.Play(wav))
                    _playingNote = note.number;
            }
            catch (Exception ex)
            {
                ShowNotification(new GUIContent("Audio failed: " + ex.Message));
            }
        }

        private void OpenEntryExternally(string entryName)
        {
            if (_selectedSession == null || string.IsNullOrEmpty(entryName))
                return;
            try
            {
                byte[] data = _selectedSession.ReadEntry(entryName);
                if (data == null)
                    return;
                string outDir = GetPreviewTempDir(_index?.session);
                Directory.CreateDirectory(outDir);
                string safeName = Path.GetFileName(entryName);
                string dest = Path.Combine(outDir, safeName);
                File.WriteAllBytes(dest, data);
                EditorUtility.OpenWithDefaultApp(dest);
            }
            catch (Exception ex)
            {
                EditorUtility.DisplayDialog("Open Failed", ex.Message, "OK");
            }
        }

        private void ExtractAndOpenReport()
        {
            if (_selectedSession == null || _index == null)
                return;
            try
            {
                string outDir = GetPreviewTempDir(_index.session);
                if (Directory.Exists(outDir))
                    Directory.Delete(outDir, true);
                Directory.CreateDirectory(outDir);
                string fullOutDir = Path.GetFullPath(outDir) + Path.DirectorySeparatorChar;

                using (var stream = File.OpenRead(_selectedSession.ArchivePath))
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    foreach (var entry in archive.Entries)
                    {
                        if (string.IsNullOrEmpty(entry.Name))
                            continue;
                        string dest = Path.GetFullPath(Path.Combine(outDir, entry.FullName));
                        if (!dest.StartsWith(fullOutDir, StringComparison.Ordinal))
                            continue;
                        Directory.CreateDirectory(Path.GetDirectoryName(dest));
                        using var src = entry.Open();
                        using var dst = File.Create(dest);
                        src.CopyTo(dst);
                    }
                }

                string reportPath = Path.Combine(outDir, "report.html");
                if (!File.Exists(reportPath))
                    File.WriteAllText(reportPath, SessionReport.ToHtml(_index), new UTF8Encoding(false));

                EditorUtility.OpenWithDefaultApp(reportPath);
            }
            catch (Exception ex)
            {
                EditorUtility.DisplayDialog("Open Report Failed", ex.Message, "OK");
            }
        }

        private void SaveMarkdownFile()
        {
            if (_index == null || _selectedSession == null)
                return;
            string dir = Path.GetDirectoryName(_selectedSession.ArchivePath);
            string dest = EditorUtility.SaveFilePanel("Save Session Markdown", dir, "report.md", "md");
            if (string.IsNullOrEmpty(dest))
                return;
            File.WriteAllText(dest, SessionReport.ToMarkdown(_index), new UTF8Encoding(false));
            ShowNotification(new GUIContent("Saved " + Path.GetFileName(dest)));
        }

        private static string GetPreviewTempDir(string sessionId)
        {
            string safe = string.IsNullOrEmpty(sessionId)
                ? "session"
                : string.Concat(sessionId.Select(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' ? ch : '_'));
            return Path.Combine(Path.GetTempPath(), "framenote-report-" + safe);
        }

        private static bool ContainsIgnoreCase(string haystack, string needle) =>
            !string.IsNullOrEmpty(haystack) && haystack.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;

        private static string FormatClock(double seconds) =>
            TimeSpan.FromSeconds(Math.Max(0, seconds)).ToString(@"mm\:ss", CultureInfo.InvariantCulture);

        private static string FormatBytes(long bytes) =>
            bytes >= 1024 * 1024 ? $"{bytes / (1024.0 * 1024.0):F1} MB"
            : bytes >= 1024 ? $"{bytes / 1024.0:F0} KB"
            : $"{bytes} B";
    }
}
