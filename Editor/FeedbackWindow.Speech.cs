using System;
using UnityEditor;
using UnityEngine;

namespace Forcoss.FrameNote
{
    internal sealed partial class FeedbackWindow
    {
        private ITranscription _job;

        private void DrawSpeech(Rect row)
        {
            if (_job != null)
            {
                if (_theme.Button(row, "Cancel transcription", NoteTheme.Rule))
                    CancelSpeech();
                return;
            }

            var provider = SpeechSettings.Provider;
            if (_theme.Button(new Rect(row.x, row.y, row.width - 106, row.height), SpeechSettings.Name(provider), NoteTheme.Rule))
            {
                var menu = new GenericMenu();
                foreach (SpeechProvider option in Enum.GetValues(typeof(SpeechProvider)))
                    menu.AddItem(new GUIContent(SpeechSettings.Name(option)), option == provider, () =>
                    {
                        SpeechSettings.Provider = option;
                        Repaint();
                    });
                menu.AddSeparator("");
                menu.AddItem(new GUIContent("Speech settings..."), false, SpeechSettings.Open);
                menu.ShowAsContext();
            }
            for (int i = -3; i <= 3; i++)
                NoteTheme.Box(new Rect(row.xMax - 121 + i, row.center.y + 1 - Mathf.Abs(i), 1.5f, 1.5f), NoteTheme.Grey);
            if (_theme.Button(new Rect(row.xMax - 100, row.y, 100, row.height), "Transcribe", NoteTheme.Peach))
            {
                try
                {
                    _voiceMessage = null;
                    _job = Transcription.Start(provider, _voice);
                }
                catch (Exception ex) { _voiceMessage = ex.Message; }
            }
        }

        private void TickSpeech()
        {
            if (_job == null)
                return;
            try
            {
                if (!_job.TryRead(out string text))
                    return;
                _text = Transcription.Append(_text, text);
                _noteScroll.y = float.MaxValue;
            }
            catch (Exception ex) { _voiceMessage = ex.Message; }
            CancelSpeech();
        }

        private void CancelSpeech()
        {
            _job?.Dispose();
            _job = null;
            Repaint();
        }
    }
}
