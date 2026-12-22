#nullable enable
using System;
using System.IO;
using System.Text;
using WashingVR.Core;

namespace WashingVR.ChartImport
{
    // One song per directory. No chart-provided paths, executable content or URLs.
    public sealed class LocalSong
    {
        public readonly TapNote[] Notes;
        public readonly string ChartBody;
        public readonly int Rate, Channels;
        public readonly float[] Samples = Array.Empty<float>();

        public static LocalSong? Load(string directory)
        {
            string chart = Path.Combine(directory, "chart.txt");
            string audio = Path.Combine(directory, "audio.wav");
            if (!File.Exists(chart) && !File.Exists(audio)) return null;
            if (new FileInfo(chart).Length > 131072) throw new FormatException("Chart exceeds 128 KiB.");
            string text = File.ReadAllText(chart, new UTF8Encoding(false, true));
            using var file = File.OpenRead(audio);
            return new LocalSong(text, file);
        }

        public LocalSong(string body, float[] mono, int rate) : this(body)
        {
            if (rate < 8000 || rate > 48000 || mono.Length == 0 ||
                Array.Exists(Notes, n => n.End >= (double)mono.Length / rate))
                throw new FormatException("Invalid audio or note outside song.");
            Channels = 1;
            Rate = rate;
            Samples = mono;
        }

        LocalSong(string body)
        {
            Notes = body.StartsWith("osu file format v", StringComparison.Ordinal)
                ? new OsuMap(body).Notes : AstroLevel.ReadChart(body);
            ChartBody = body;
        }

        public LocalSong(string body, Stream wav) : this(body)
        {
            using var reader = new BinaryReader(wav, Encoding.ASCII, true);
            if (wav.Length > 24 * 1024 * 1024 || reader.ReadUInt32() != 0x46464952 ||
                reader.ReadUInt32() + 8L != wav.Length || reader.ReadUInt32() != 0x45564157)
                throw new FormatException("Expected RIFF/WAVE up to 24 MiB.");
            while (wav.Position + 8 <= wav.Length)
            {
                uint id = reader.ReadUInt32();
                uint size = reader.ReadUInt32();
                long end = wav.Position + size;
                if (end > wav.Length) throw new FormatException("Truncated WAV chunk.");
                if (id == 0x20746d66) // fmt
                {
                    if (size < 16 || reader.ReadUInt16() != 1) throw new FormatException("Expected PCM audio.");
                    Channels = reader.ReadUInt16();
                    Rate = reader.ReadInt32();
                    if ((Channels != 1 && Channels != 2) || Rate < 8000 || Rate > 48000 ||
                        reader.ReadInt32() != Rate * Channels * 2 || reader.ReadUInt16() != Channels * 2 ||
                        reader.ReadUInt16() != 16) throw new FormatException("Expected mono or stereo 16-bit PCM.");
                }
                else if (id == 0x61746164) // data
                {
                    if (Channels == 0 || size == 0 || size % (Channels * 2) != 0)
                        throw new FormatException("Invalid WAV sample block.");
                    if (Array.Exists(Notes, n => n.End >= size / (2.0 * Rate * Channels)))
                        throw new FormatException("Note extends outside the song.");
                    Samples = new float[size / 2];
                    byte[] block = new byte[8192];
                    for (int offset = 0; offset < Samples.Length;)
                    {
                        int count = Math.Min(block.Length, (Samples.Length-offset) * 2);
                        for (int read = 0; read < count;)
                        {
                            int n = wav.Read(block, read, count-read);
                            if (n == 0) throw new EndOfStreamException();
                            read += n;
                        }
                        for (int i = 0; i < count; i += 2)
                            Samples[offset++] = (short)(block[i] | block[i+1] << 8) / 32768f;
                    }
                    return;
                }
                wav.Position = end + (size & 1);
            }
            throw new FormatException("WAV audio data missing.");
        }
    }
}
