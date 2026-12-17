using UnityEngine;

namespace WashingVR.Audio
{
    public sealed class SongClock
    {
        readonly AudioSource source;
        double start;
        public double Seconds => AudioSettings.dspTime - start;
        public double Duration => (double)source.clip.samples / source.clip.frequency;

        public SongClock(AudioSource source, AudioClip song)
        {
            this.source = source;
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.loop = false;
            source.clip = song;
            if (song.loadState == AudioDataLoadState.Unloaded) song.LoadAudioData();
        }

        public bool TryStart()
        {
            // Cancel both a pending schedule and an already playing tail before retry.
            source.Stop();
            if (source.clip.loadState != AudioDataLoadState.Loaded) return false;
            source.timeSamples = 0;
            start = AudioSettings.dspTime + 1.0;
            source.PlayScheduled(start);
            return true;
        }

        public void Stop() => source.Stop();

        // Input actions use the realtime clock. Sample the offset at delivery,
        // preserving the event's age even when several arrive in one frame.
        public double AtInput(double eventTime) =>
            Seconds - (Time.realtimeSinceStartupAsDouble - eventTime);
    }
}
