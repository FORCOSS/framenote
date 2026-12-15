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

## Interactive checks on macOS

An isolated Unity 6000.7.0f1 editor ran Signal on Metal with a Retina display at 2×. The native window tests used the actual Game view render texture. macOS keyboard events were sent to that editor process. The test harness used Unity window events for drawing, text and buttons, and the macOS accessibility close action for title-bar tests.

- Shift+F8 opened a paused draft. Shift+F9 started and stopped a clip. A real-time automatic stop produced 225 H.264 frames at 15 fps. A manual stop produced 63 frames. The exported movies decoded successfully.
- The minimum-size window accepted a 467-character note and an edge-crossing stroke. Undo and redo changed the stroke state. A missing Game tab produced a warning without pausing. Resizing during a clip retained a shorter draft.
- Save, Cancel and title-bar close restored Game view focus, cursor visibility, lock and pause in all 12 combinations of action, locked or unlocked cursor, and running or paused editor.
- Both domain reload settings were exercised. An explicit script reload closed the draft and restored play. Stopping Play Mode discarded an unfinished clip. Closing a draft during recognition stopped the local helper and cleared temporary files.
- One generated English speech fixture was recognized by whisper.cpp, the Apple Speech application and the OpenAI API. The Apple transcript, WAV, annotated PNG and MP4 shared a note number in the verified ZIP. The cloud check used a single authorized request through the provider class. No microphone recording was made.

RC1 exposed a helper authorization crash when launched by the editor and a late video callback after Play Mode exit. Both paths were retested in RC2. The cloud provider code was unchanged and its paid request was not repeated.

## Remaining hardware checks

- Use a physical keyboard with the target function-key configuration. Move an open note between standard and Retina displays. Only one physical display was available.
- Test first-time microphone consent, input selection and real recording with explicit permission.
- Measure frame pacing with a representative game and compare capture colors on each supported graphics backend. Signal is a light procedural sample.
