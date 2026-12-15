# Verification

## Reproduce the EditMode run

Install FrameNote in a disposable Unity 6000.7.0f1 project. Add Test Framework 1.9.0 to the dependencies and include the package in the top-level `testables` array of `Packages/manifest.json`.

```json
{
  "dependencies": {
    "com.forcoss.framenote": "file:../../framenote",
    "com.unity.test-framework": "1.9.0"
  },
  "testables": ["com.forcoss.framenote"]
}
```

This example places the package repository beside the test project. Run the tests from the project root with the editor closed. Leave graphics enabled for the encoder test.

```sh
UNITY=/Applications/Unity/Hub/Editor/6000.7.0f1/Unity.app/Contents/MacOS/Unity
"$UNITY" -batchmode -projectPath "$PWD" -runTests -testPlatform EditMode \
  -assemblyNames Forcoss.FrameNote.Editor.Tests -testResults "$PWD/results.xml" \
  -logFile "$PWD/editmode.log"
```

Tests cover shortcut events, internal field compatibility, missing frames, synthetic GPU readback and video, point mapping at 1×, 1.5× and 2×, PNG colors, undo and redo, cursor and pause restoration with a test double, archive append and corruption, PCM handling and transcript merging. No test starts a microphone or calls a remote provider.

## Candidate smoke test

A separate macOS batchmode harness ran Signal in Play Mode with Metal. It rendered game cameras into a texture, assigned that texture to a Game view instance and exercised capture, annotation, ZIP export, pause restoration and the window drawing code offscreen. UI renders used a runtime GUI skin and example metadata. A generated speech fixture went through whisper.cpp. A decoded H.264 clip was checked for direction and dimensions. The Apple helper was compiled and its ad hoc signature checked.

## Before public release

- In a visible editor, test both physical shortcuts, the menu, moving the window between standard and Retina displays, typing long text, and drawing across the canvas edge.
- Repeat save, cancel and title-bar close with the cursor locked and unlocked, with Play Mode running and paused. Check focus after closing. Test Play Mode exit and assembly reload with domain reload both enabled and disabled.
- Verify clip start, manual stop, the time limit, cancellation, resolution changes and a missing Game tab. Compare exported colors and orientation with the Game tab. Check frame pacing in a representative project.
- Verify microphone consent, Apple Speech authorization and optional OpenAI requests only with explicit permission. These integrations were not exercised live.
