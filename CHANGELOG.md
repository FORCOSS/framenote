# Changelog

## 0.2.0

- Support Unity 6.0 LTS (`6000.0`), 6.3 LTS (`6000.3`), and `6000.7` with Input System `1.11.0+` and conditional lifecycle attributes.
- Write a self-contained offline `report.html` viewer (with embedded session index, lightbox zoom, inline video/audio controls, category pills, and text search) into every session ZIP, plus Markdown export (`SessionReport.ToMarkdown`).
- Add `Tools → FrameNote → Browse Sessions` to inspect session archives, edit note text and categories, delete notes cleanly, preview WAV audio, open MP4 clips, copy/save Markdown, and launch `report.html`.
- Add `Arrow`, `Rect`, and `Circle` drawing tools with live drag previews, `S` / `M` / `L` brush sizes, and keyboard hotkeys (`Cmd/Ctrl+Enter`, `Escape`, `Cmd/Ctrl+Z`/`Y`, `1`–`4`, `P`/`A`/`R`/`O`, `[`/`]`).
- Add inline WAV playback preview (`Play` / `Stop` via Unity's `AudioUtil`), post-Play-Mode voice recording, `IVoiceRecorder`, and a Windows `winmm.dll` recorder fallback (`WinFeedbackRecorder`).
- Capture up to 16 clip cover keyframes with a scrubber and `Open MP4` preview in the note window, and refresh the Game view recording timer every ~1.8 seconds.
- Add category pills (`None`, `Bug`, `Visual`, `Feel`, `Audio`, `Idea`), automatic `Camera.main` pose snapshots, and an 8-entry thread-safe ring buffer for recent console warnings and errors.

## 0.1.0-rc.2

- Launch Apple Speech as a signed macOS application so it can request its own speech recognition permission. Rebuild the helper when upgrading from RC1.
- Ignore a pending capture update after an unfinished clip has been discarded on Play Mode exit.

## 0.1.0-rc.1

- Capture and annotate Game view frames with four ink colors, undo, redo and clear.
- Toggle short MP4 clips and package each cover, clip, text and optional WAV together.
- Add macOS voice comments with optional whisper.cpp, Apple Speech or OpenAI transcription.
- Include the Signal sample and EditMode tests.
