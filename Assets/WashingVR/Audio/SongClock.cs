using UnityEngine;

namespace WashingVR.Audio
{
    public sealed class SongClock
    {
        readonly AudioSource source;
        double start;
        double? frozen;
        int scheduledSample;
        public double Seconds => frozen ?? (AudioSettings.dspTime - start);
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

        bool Seek(double position, float speed)
        {
            Stop();
            if (source.clip.loadState != AudioDataLoadState.Loaded) return false;
            source.pitch = speed;
            source.timeSamples = (int)(position * source.clip.frequency);
            return true;
        }

        public bool Preview(double position, float speed, bool browsing = false)
        {
            if (!Seek(position, speed)) return false;
            source.Play();
            source.SetScheduledEndTime(AudioSettings.dspTime + (browsing ? 12.0 : 3.0));
            return true;
        }

        public bool TryStart(double position = 0, float speed = 1)
        {
            // Cancel both a pending schedule and an already playing tail before retry.
            if (!Seek(position, speed)) return false;
            scheduledSample = source.timeSamples;
            start = AudioSettings.dspTime + 1.0;
            source.PlayScheduled(start);
            return true;
        }

        public void Pause()
        {
            if (frozen.HasValue) return;
            frozen = Seconds;
            // A scheduled clip has no playing voice to unpause yet.
            if (frozen.Value < 0) source.Stop();
            else source.Pause();
        }

        public void Resume()
        {
            if (!frozen.HasValue) return;
            start = AudioSettings.dspTime - frozen.Value;
            if (frozen.Value < 0)
            {
                source.timeSamples = scheduledSample;
                source.PlayScheduled(start);
            }
            else source.UnPause();
            frozen = null;
        }

        public void Stop()
        {
            frozen = null;
            source.Stop();
        }

        // Input actions use the realtime clock. Sample the offset at delivery,
        // preserving the event's age even when several arrive in one frame.
        public double AtInput(double eventTime) =>
            Seconds - (Time.realtimeSinceStartupAsDouble - eventTime);
    }
}
