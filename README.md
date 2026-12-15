# FrameNote

Capture the moment a playtest goes wrong. Press **Shift+F8** for a screenshot or **Shift+F9** twice for a short clip. Mark the frame, write what happened and save the session as one ZIP.

**[See FrameNote in action ↗](https://forcoss.github.io/framenote/)** · [Watch the demo](https://forcoss.github.io/framenote/demo.mp4) · [Full screenshot](Documentation~/window.png)

<picture>
  <source media="(prefers-reduced-motion: reduce)" srcset="Documentation~/window.png">
  <img src="Documentation~/preview.webp" width="800" alt="The Signal beacon crosses a ring, followed by a FrameNote window with an annotated frame and a written note.">
</picture>

The silent demo pairs a clip from the Signal sample with an example note in the Unity Editor.

Editor-only UPM package for **Unity 6000.7.0f1**. This release candidate was tested on macOS with Metal. No camera component or runtime package is needed in your game.

## Install

In **Window → Package Manager**, choose **Install package from git URL** and paste the pinned release URL.

```text
https://github.com/FORCOSS/framenote.git#v0.1.0-rc.2
```

To install without Git, download the [UPM tarball](https://github.com/FORCOSS/framenote/releases/download/v0.1.0-rc.2/com.forcoss.framenote-0.1.0-rc.2.tgz) and choose **Install package from tarball**. To work from a local checkout, choose **Install package from disk** and select `package.json`.

## Try the Signal sample

1. Start with a clean Unity 6000.7.0f1 project and install FrameNote as described above.
2. FrameNote depends on Input System 6.7.0. Enable the Input System under **Player → Active Input Handling** for shortcuts while the game owns keyboard input. Restart Unity if prompted. The menu commands also work without keyboard shortcuts.
3. In the package's **Samples** section, import **Signal**. Save any open scenes. **Tools → FrameNote → Run Signal Sample** opens a new, unsaved scene and enters Play Mode. Use a standard Game tab with a 16:9 aspect ratio.
4. Focus the Game tab. When the beacon crosses the ring, press **Shift+F8**. Drag to draw, switch ink colors, undo or redo strokes, and type a note. **Save & resume** returns focus to the game. If the editor was already paused, **Save note** keeps it paused.
5. Press **Shift+F9** to start a clip and again to stop. Save the second note. Use **Tools → FrameNote → Reveal Latest ZIP** to inspect both entries.

On keyboards that reserve function keys, hold Fn or use **Tools → FrameNote → New Note** and **Start or Stop Clip**. The Input System fallback listens for the original key combinations even if the Editor shortcuts are rebound.

## What gets saved

Each Play Mode session writes to `FrameNotes/feedback-<UTC>-<id>.zip` at the project root. Add `/FrameNotes/` to your game's ignore file. Review frames, scene paths, text and audio before sharing an archive.

| Entry | Contents |
| --- | --- |
| `index.json` | UTF-8 session index, scene name and path, frame, time, versions, resolution, filenames and editable note text |
| `001.png` | Screenshot or clip cover with marks baked into the image |
| `001.mp4` | Optional silent video. Marks apply to the PNG cover only |
| `001.wav` | Optional spoken comment recorded **after** capture. It shares the note number with the clip |

The editor stays live during video capture. The limit is 15 seconds at 15 fps, scaled to fit 1280 × 720 with even dimensions. Keep the Game tab visible and its resolution fixed. Resizing can end a clip early. A slow editor can repeat frames. Stopping Play Mode during recording discards the unfinished clip. A draft already open can still be saved after Play Mode ends. An assembly reload discards unsaved work.

**Cancel** or closing the window discards the draft and restores the previous pause and cursor settings. FrameNote never disables action maps or swallows keyboard events. A game can still respond to these keys. A failed ZIP write leaves the draft open for retry.

## Optional voice and transcription

Voice capture requires the macOS editor. Click **Record voice** and grant microphone access if prompted. Click again after granting access. **Stop recording** attaches up to two minutes of mono PCM. You can save the audio without transcribing it.

Set a provider under **Tools → FrameNote → Speech Settings** or click the provider name next to **Transcribe**. The transcript is appended to the editable text. Removing the WAV leaves that text intact. Provider settings live in local Editor preferences. No model or executable ships inside this package.

- **whisper.cpp** is the default. Choose a trusted [whisper-cli](https://github.com/ggml-org/whisper.cpp) executable and a multilingual GGML model. Language detection and transcription run locally.
- **Apple Speech** is experimental. On a Mac with the Swift compiler, run `sh Tools~/AppleSpeech/build.sh` from the package root. The script builds `~/Library/Application Support/FrameNote/FrameNoteSpeech.app`. Rebuild if you previously installed the standalone RC1 executable. Keep the application bundle intact. Select a supported locale such as `en-US`. The helper requests Speech Recognition permission and [requires on-device recognition](https://developer.apple.com/documentation/speech/sfspeechrecognitionrequest/requiresondevicerecognition). Unsupported locales fail locally.
- **OpenAI** requires `FRAMENOTE_OPENAI_API_KEY` in the environment that launches Unity. Keep the key out of project files. Each request asks for confirmation before uploading the WAV to [file transcription](https://developers.openai.com/api/docs/guides/speech-to-text) using `gpt-transcribe`. API fees may apply. Images, video, metadata and existing text stay local.

Temporary audio, video and transcript files are removed on normal completion or cancellation. A process crash can leave temporary files behind.

## Compatibility and cost

FrameNote reads the current Game view render texture through a private Unity field. [GameFrame.cs](Editor/GameFrame.cs) isolates this dependency. If the field changes or no frame exists, capture stops with a Console warning before the game is paused. The package never falls back to capturing your desktop.

Screenshots use render pixels. Drawing uses normalized positions inside the fitted image, including letterboxing. Video uses Unity's editor MediaEncoder and synchronous GPU readback, which can affect frame pacing. Export rewrites the session ZIP through a temporary file. Very large sessions need additional disk space. HDR, XR, other graphics APIs and other Unity versions are unverified.

See [verification and manual checks](Documentation~/Validation.md), [provenance](Documentation~/Provenance.md) and the [MIT license](LICENSE.md).
