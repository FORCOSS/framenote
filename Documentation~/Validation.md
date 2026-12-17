# Verification

## Reproduce the EditMode run

Install FrameNote in a disposable Unity project (`6000.0.85f2`, `6000.3.31f1`, or `6000.7.0f1`). Add Unity Test Framework (`1.6.0` on `6000.0` / `6000.3`, `1.9.0` on `6000.7`) to `dependencies` and include `"com.forcoss.framenote"` in the top-level `testables` array of `Packages/manifest.json`.

```json
{
  "dependencies": {
    "com.forcoss.framenote": "file:../../framenote",
    "com.unity.test-framework": "1.6.0"
  },
  "testables": ["com.forcoss.framenote"]
}
```

This example places the package repository beside the test project. Run the tests from the project root with the editor closed. Leave graphics enabled (`-nographics` omitted) so the Metal encoder and keyframe snapshot tests run.

```sh
UNITY=/Applications/Unity/Hub/Editor/6000.0.85f2/Unity.app/Contents/MacOS/Unity
"$UNITY" -batchmode -projectPath "$PWD" -runTests -testPlatform EditMode \
  -assemblyNames Forcoss.FrameNote.Editor.Tests -testResults "$PWD/results.xml" \
  -logFile "$PWD/editmode.log"
```

### Observed 0.2.0 EditMode results (macOS / Metal)

| Unity Version | Test Framework | Input System Resolved | Result |
| --- | --- | --- | --- |
| `6000.0.85f2` | `1.6.0` | `1.20.0` (registry) | **32 / 32 passed** (0 failed, 0 skipped) |
| `6000.3.31f1` | `1.6.0` | `1.20.2` (registry) | **32 / 32 passed** (0 failed, 0 skipped) |
| `6000.7.0f1` | `1.9.0` | `6.7.0` (built-in) | **32 / 32 passed** (0 failed, 0 skipped) |

Note on lifecycle attributes: `Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanupAttribute` is absent in `6000.0.85f2`, `internal` in `6000.3.31f1`, and `public` in `6000.7.0f1`, so FrameNote guards `[NoAutoStaticsCleanup]` with `#if UNITY_6000_7_OR_NEWER`.

Tests cover shortcut events, internal `GameView` field compatibility, missing frames, synthetic GPU readback and H.264 video encoding, bounded 16-keyframe snapshots, recording indicator formatting, point mapping at 1×, 1.5× and 2×, PNG colors, freehand/arrow/rect/circle shapes and brush sizes (`S`/`M`/`L`), undo and redo, cursor and pause restoration with a test double, archive append/update/delete/renumbering and corruption safety, self-contained `report.html` HTML escaping and Markdown export, PCM16 WAV decoding and `AudioPreview` binding, log ring buffer eviction, and transcript merging. No test starts a live microphone or calls a remote transcription provider.

## Interactive checks on macOS (0.1.0 baseline)

An isolated Unity `6000.7.0f1` editor ran Signal on Metal with a Retina display at 2×. The native window tests used the actual Game view render texture. macOS keyboard events were sent to that editor process.

- Shift+F8 opened a paused draft. Shift+F9 started and stopped a clip. A real-time automatic stop produced 225 H.264 frames at 15 fps. A manual stop produced 63 frames. The exported movies decoded successfully.
- Save, Cancel and title-bar close restored Game view focus, cursor visibility, lock and pause in all 12 combinations of action, locked or unlocked cursor, and running or paused editor.
- Both domain reload settings were exercised. An explicit script reload closed the draft and restored play. Stopping Play Mode discarded an unfinished clip. Closing a draft during recognition stopped the local helper and cleared temporary files.
- One generated English speech fixture was recognized by whisper.cpp, `FrameNoteSpeech.app`, and the OpenAI API.

## Remaining hardware checks

- Verify `WinFeedbackRecorder` (`winmm.dll` `mciSendStringW`) with physical microphone hardware on Windows.
- Exercise `Tools → FrameNote → Browse Sessions`, cover-frame scrubbing, and `report.html` interactive playback on Windows and multi-display setups.
- Test first-time microphone consent, input selection and real recording with explicit permission.
- Measure frame pacing with a representative game and compare capture colors on each supported graphics backend. Signal is a light procedural sample.
