#nullable enable
using System;
using WashingVR.Core;

namespace WashingVR.Gameplay
{
    // All times here are relative to the scheduled start of the current clip.
    public sealed class PulsePlayback
    {
        readonly TapNote[] chart;
        readonly double duration;
        readonly int bpm;
        double latency, start, runDuration;
        float speed;
        public TapNote[] Notes { get; private set; }
        public double SongPosition(double elapsed) => start + elapsed * speed;
        public double LastStart => chart[chart.Length - 1].Seconds;
        public StrikeInput Input { get; } = new StrikeInput();
        public int FirstPending { get; private set; }
        public int BeatsLeft { get; private set; }
        public bool Active => Input.Session != null;
        public bool Playing => Active && !Input.Paused;

        public PulsePlayback(TapNote[] chart, double duration, bool bundled, int bpm = 120)
        {
            this.chart = Notes = chart;
            this.duration = duration;
            this.bpm = bundled ? bpm : 0;
        }

        public void Begin(double perfect, double good, double latencySeconds, TapMode mode = TapMode.Hit,
            double start = 0, float speed = 1)
        {
            if (!(start >= 0 && start < duration && start <= LastStart))
                throw new ArgumentOutOfRangeException(nameof(start));
            if (!(speed >= .5f && speed <= 1.5f)) throw new ArgumentOutOfRangeException(nameof(speed));
            this.start = start;
            this.speed = speed;
            runDuration = (duration - start) / speed;
            // Keep input, calibration and hit windows in real seconds. Only
            // heads at or after the seek point belong to this run.
            Notes = chart;
            if (start != 0 || speed != 1)
            {
                // Chart subdivision sums can fall just below an exact seek point.
                int first = Array.FindIndex(chart, note => note.Seconds >= start - .0000005);
                Notes = new TapNote[chart.Length - first];
                for (int i = first; i < chart.Length; ++i)
                    Notes[i - first] = chart[i].Retime(start, speed);
            }
            latency = latencySeconds;
            FirstPending = BeatsLeft = 0;
            Input.Reset(new TapSession(Notes, perfect, good), mode);
        }

        public void Stop()
        {
            Input.Reset(null);
            FirstPending = BeatsLeft = 0;
        }

        public double Calibrated(double seconds) => seconds - latency;

        // Return the final scorecard only on the frame that closes the run.
        public TapSession? Advance(double seconds)
        {
            var session = Input.Session;
            if (session == null || Input.Paused) return null;
            Input.Advance(Calibrated(seconds));
            while (FirstPending < Notes.Length && session.GetJudgment(FirstPending) != Judgment.Pending)
                ++FirstPending;

            // All bundled tracks open with four audible beats after the scheduling lead-in.
            double beats = seconds < 0 ? -1 : SongPosition(seconds) * bpm / 60;
            BeatsLeft = bpm > 0 && beats >= 0 && beats < 4 && FirstPending == 0 ? 4 - (int)beats : 0;
            if (seconds < runDuration || !session.Complete) return null;
            Stop();
            return session;
        }
    }
}
