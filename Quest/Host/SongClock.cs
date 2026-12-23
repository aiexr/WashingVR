using System;
using System.Diagnostics;
using WashingVR.ChartImport;

namespace WashingVR.Quest;

static class Time
{
    static readonly Stopwatch clock = Stopwatch.StartNew();
    public static double realtimeSinceStartupAsDouble => clock.Elapsed.TotalSeconds;
    public static float unscaledTime { get; private set; }
    public static float unscaledDeltaTime { get; private set; }
    public static void Tick()
    {
        float next = (float)realtimeSinceStartupAsDouble;
        unscaledDeltaTime = Math.Min(.05f, next - unscaledTime);
        unscaledTime = next;
    }
}

sealed class SongClock(LocalSong song) : IDisposable
{
    nint stream;
    double position, elapsed;
    float speed;
    bool playing;
    public double Duration => (double)song.Samples.Length / song.Channels / song.Rate;
    public bool Failed => playing && stream != 0 && double.IsNaN(Platform.music_time(stream));
    public double Seconds
    {
        get
        {
            if (playing)
            {
                double t = Platform.music_time(stream);
                if (double.IsFinite(t)) elapsed = t;
            }
            return elapsed;
        }
    }
    public double AtInput(double time) => Seconds - (Time.realtimeSinceStartupAsDouble - time);
    public bool Preview(double start, float rate, bool browsing = false) => Play(start,rate,0,!browsing);
    public bool TryStart(double start,float rate) => Play(start,rate,-1,false);

    bool Play(double start,float rate,double offset,bool preview)
    {
        if (stream != 0 && double.IsNaN(Platform.music_time(stream))) Dispose();
        if (stream == 0) stream = Platform.Audio(song);
        if (stream == 0) return false;
        position = start;
        speed = rate;
        elapsed = offset;
        Platform.music_seek(stream,start,rate,offset,preview ? 1 : 0);
        return playing = true;
    }
    public void Stop()
    {
        if (playing) Platform.music_stop(stream);
        playing = false;
    }
    public void Pause() { elapsed = Seconds; Stop(); }
    public bool Resume() => Play(position,speed,elapsed,false);
    public void Dispose()
    {
        Stop();
        if (stream != 0) Platform.music_destroy(stream);
        stream = 0;
    }
}
