using Android.Media;
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using WashingVR.ChartImport;

namespace WashingVR.Quest;

static partial class Platform
{
    // Stream an excerpt on a worker, without decoding the entire song or
    // allocating the gameplay PCM buffer for every jacket the player visits.
    public static void PlayExcerpt(string path, CancellationToken stop)
    {
        using var file = new Java.IO.FileInputStream(path);
        using var player = new MediaPlayer();
        try
        {
            player.SetDataSource(file.FD);
            player.Prepare();
            int start = Math.Min(30000, (int)(player.Duration * .3));
            int length = Math.Min(12000, player.Duration - start);
            if (length <= 0) return;
            player.SetVolume(.65f,.65f);
            while (!stop.IsCancellationRequested)
            {
                player.SeekTo(start);
                player.Start();
                if (stop.WaitHandle.WaitOne(length)) break;
            }
        }
        finally { player.Release(); }
    }

    // Decode only the selected song. Never pass a chart string or URL to Android.
    public static LocalSong Decode(string body, string path, CancellationToken stop)
    {
        using var file = new Java.IO.FileInputStream(path);
        using var extractor = new MediaExtractor();
        try
        {
            extractor.SetDataSource(file.FD);
            if (extractor.TrackCount != 1) throw new FormatException("Expected one audio track.");
            using var format = extractor.GetTrackFormat(0);
            string mime = format.GetString(MediaFormat.KeyMime);
            if (mime is not ("audio/mpeg" or "audio/vorbis" or "audio/opus" or "audio/raw"))
                throw new FormatException("Unsupported track.");
            extractor.SelectTrack(0);
            using var codec = MediaCodec.CreateDecoderByType(mime);
            try
            {
                codec.Configure(format,null,null,0);
                codec.Start();
                return ReadAudio(body,extractor,codec,stop);
            }
            finally { codec.Release(); }
        }
        finally { extractor.Release(); }
    }

    static LocalSong ReadAudio(string body, MediaExtractor source, MediaCodec codec, CancellationToken stop)
    {
        using var info = new MediaCodec.BufferInfo();
        using var mono = new MemoryStream();
        byte[] bytes = new byte[65536];
        int rate = 0, channels = 0;
        bool done = false;
        var timer = Stopwatch.StartNew();
        while (true)
        {
            stop.ThrowIfCancellationRequested();
            if (timer.Elapsed.TotalSeconds > 45) throw new InvalidDataException("Decoder timed out.");
            int input = done ? -1 : codec.DequeueInputBuffer(0);
            if (input >= 0)
            {
                using var buffer = codec.GetInputBuffer(input);
                int count = source.ReadSampleData(buffer,0);
                done = count < 0;
                codec.QueueInputBuffer(input,0,Math.Max(0,count),done ? 0 : source.SampleTime,
                    done ? MediaCodecBufferFlags.EndOfStream : 0);
                if (!done) source.Advance();
            }

            int output = codec.DequeueOutputBuffer(info,input >= 0 ? 0 : 2000);
            if (output == (int)MediaCodecInfoState.OutputFormatChanged)
            {
                using var format = codec.OutputFormat;
                int hz = format.GetInteger(MediaFormat.KeySampleRate);
                channels = format.GetInteger(MediaFormat.KeyChannelCount);
                if (hz is < 8000 or > 48000 || (rate != 0 && rate != hz) || channels is < 1 or > 2 ||
                    format.GetInteger("pcm-encoding",2) != 2) throw new FormatException("Expected 16-bit PCM.");
                rate = hz;
            }
            if (output < 0) continue;
            if (info.Size > 0 && (info.Flags & MediaCodecBufferFlags.CodecConfig) == 0)
            {
                if (channels == 0 || info.Size % (2*channels) != 0 || info.Size > 1024*1024 ||
                    mono.Length + info.Size/channels > rate*2*600) throw new FormatException("Invalid PCM block.");
                using var buffer = codec.GetOutputBuffer(output);
                if (bytes.Length < info.Size) bytes = new byte[info.Size];
                buffer.Position(info.Offset);
                buffer.Get(bytes,0,info.Size);
                var samples = MemoryMarshal.Cast<byte,short>(bytes.AsSpan(0,info.Size));
                if (channels == 2)
                    for (int i=0;i<samples.Length;i+=2) samples[i/2]=(short)((samples[i]+samples[i+1])/2);
                mono.Write(bytes,0,info.Size/channels);
            }
            codec.ReleaseOutputBuffer(output,false);
            if ((info.Flags & MediaCodecBufferFlags.EndOfStream) != 0) break;
        }
        var pcm = MemoryMarshal.Cast<byte,short>(mono.GetBuffer().AsSpan(0,(int)mono.Length));
        var floats = new float[pcm.Length];
        for (int i=0;i<pcm.Length;i++) floats[i]=pcm[i]/32768f;
        return new LocalSong(body,floats,rate);
    }
}
