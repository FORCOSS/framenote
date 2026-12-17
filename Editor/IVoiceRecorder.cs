using System;

namespace Forcoss.FrameNote
{
    internal interface IVoiceRecorder : IDisposable
    {
        void Start();
        byte[] Finish();
    }
}
