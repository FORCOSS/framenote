using System;
using System.IO;

namespace Forcoss.FrameNote
{
    internal static class FeedbackWave
    {
        public static double Duration(byte[] wave) => Inspect(wave, null);

        internal static float[] Envelope(byte[] wave, int bars)
        {
            var peaks = new float[bars];
            Inspect(wave, peaks);
            return peaks;
        }

        private static double Inspect(byte[] wave, float[] peaks)
        {
            using var reader = new BinaryReader(new MemoryStream(wave, writable: false));
            if (wave.Length < 12 || ReadTag(reader) != "RIFF")
                throw new InvalidDataException("The recording did not produce a WAV file.");
            reader.ReadUInt32();
            if (ReadTag(reader) != "WAVE")
                throw new InvalidDataException("The recording did not produce a WAV file.");

            uint bytesPerSecond = 0;
            uint recordedBytes = 0;
            while (reader.BaseStream.Position + 8 <= wave.Length)
            {
                string tag = ReadTag(reader);
                uint size = reader.ReadUInt32();
                long end = reader.BaseStream.Position + size;
                if (end > wave.Length)
                    throw new InvalidDataException("The WAV file is incomplete.");

                switch (tag)
                {
                    case "fmt " when size >= 16:
                        reader.BaseStream.Position += 8;
                        bytesPerSecond = reader.ReadUInt32();
                        break;
                    case "data":
                        recordedBytes = size;
                        if (peaks == null)
                            break;
                        // Our recorder emits little-endian 16-bit mono PCM. Sample at most
                        // about 16k points once per attachment, independent of repaint rate.
                        int samples = (int)size / 2;
                        int start = (int)reader.BaseStream.Position;
                        for (int i = 0; i < samples; i += Math.Max(1, samples / 16384))
                        {
                            int bin = (int)((long)i * peaks.Length / samples);
                            float amplitude = Math.Abs(BitConverter.ToInt16(wave, start + i * 2) / 32768f);
                            peaks[bin] = Math.Max(peaks[bin], amplitude);
                        }
                        break;
                }
                reader.BaseStream.Position = end + (size & 1);
            }

            if (bytesPerSecond == 0 || recordedBytes == 0)
                throw new InvalidDataException("The microphone did not capture any audio.");
            return (double)recordedBytes / bytesPerSecond;
        }

        private static string ReadTag(BinaryReader reader) => new string(reader.ReadChars(4));
    }
}
