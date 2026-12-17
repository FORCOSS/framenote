using System;
using System.IO;

namespace Forcoss.FrameNote
{
    internal static class FeedbackWave
    {
        private struct WavInfo
        {
            public ushort AudioFormat;
            public ushort Channels;
            public uint SampleRate;
            public uint BytesPerSecond;
            public ushort BitsPerSample;
            public int DataStart;
            public int DataLength;
        }

        public static double Duration(byte[] wave)
        {
            var info = Parse(wave);
            return (double)info.DataLength / info.BytesPerSecond;
        }

        internal static float[] Envelope(byte[] wave, int bars)
        {
            var info = Parse(wave);
            var peaks = new float[bars];
            // Our recorder emits little-endian 16-bit mono PCM. Sample at most
            // about 16k points once per attachment, independent of repaint rate.
            int samples = info.DataLength / 2;
            int step = Math.Max(1, samples / 16384);
            for (int i = 0; i < samples; i += step)
            {
                int bin = (int)((long)i * peaks.Length / samples);
                float amplitude = Math.Abs(ReadInt16(wave, info.DataStart + i * 2) / 32768f);
                peaks[bin] = Math.Max(peaks[bin], amplitude);
            }
            return peaks;
        }

        public static float[] DecodePcm16(byte[] wave) => DecodePcm16(wave, out _, out _);

        internal static float[] DecodePcm16(byte[] wave, out int channels, out int sampleRate)
        {
            var info = Parse(wave);
            if (info.AudioFormat != 1 || info.BitsPerSample != 16 || info.Channels == 0 || info.SampleRate == 0)
                throw new InvalidDataException("Unsupported WAV format; expected 16-bit PCM.");
            int sampleCount = info.DataLength / 2;
            if (sampleCount == 0)
                throw new InvalidDataException("The microphone did not capture any audio.");
            channels = info.Channels;
            sampleRate = (int)info.SampleRate;
            var samples = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
                samples[i] = ReadInt16(wave, info.DataStart + i * 2) / 32768f;
            return samples;
        }

        private static WavInfo Parse(byte[] wave)
        {
            if (wave == null || wave.Length < 12)
                throw new InvalidDataException("The recording did not produce a WAV file.");
            using var reader = new BinaryReader(new MemoryStream(wave, writable: false));
            if (ReadTag(reader) != "RIFF")
                throw new InvalidDataException("The recording did not produce a WAV file.");
            reader.ReadUInt32();
            if (ReadTag(reader) != "WAVE")
                throw new InvalidDataException("The recording did not produce a WAV file.");

            var info = default(WavInfo);
            while (reader.BaseStream.Position + 8 <= wave.Length)
            {
                string tag = ReadTag(reader);
                uint size = reader.ReadUInt32();
                long start = reader.BaseStream.Position;
                long end = start + size;
                if (end > wave.Length)
                    throw new InvalidDataException("The WAV file is incomplete.");

                switch (tag)
                {
                    case "fmt " when size >= 16:
                        info.AudioFormat = reader.ReadUInt16();
                        info.Channels = reader.ReadUInt16();
                        info.SampleRate = reader.ReadUInt32();
                        info.BytesPerSecond = reader.ReadUInt32();
                        reader.ReadUInt16(); // blockAlign
                        info.BitsPerSample = reader.ReadUInt16();
                        break;
                    case "data":
                        info.DataStart = (int)start;
                        info.DataLength = (int)size;
                        break;
                }
                reader.BaseStream.Position = end + (size & 1);
            }

            if (info.BytesPerSecond == 0 || info.DataLength == 0)
                throw new InvalidDataException("The microphone did not capture any audio.");
            return info;
        }

        private static short ReadInt16(byte[] wave, int offset) =>
            (short)(wave[offset] | (wave[offset + 1] << 8));

        private static string ReadTag(BinaryReader reader) => new string(reader.ReadChars(4));
    }
}
