#nullable enable
using WashingVR.Core;

namespace WashingVR.Gameplay
{
    // All times here are relative to the scheduled start of the current clip.
    public sealed class PulsePlayback
    {
        readonly TapNote[] chart;
        readonly double duration;
        readonly bool bundled;
        double latency;
        public StrikeInput Input { get; } = new StrikeInput();
        public int FirstPending { get; private set; }
        public int BeatsLeft { get; private set; }
        public bool Active => Input.Session != null;

        public PulsePlayback(TapNote[] chart, double duration, bool bundled)
        {
            this.chart = chart;
            this.duration = duration;
            this.bundled = bundled;
        }

        public void Begin(double perfect, double good, double latencySeconds, TapMode mode = TapMode.Hit)
        {
            latency = latencySeconds;
            FirstPending = BeatsLeft = 0;
            Input.Reset(new TapSession(chart, perfect, good), mode);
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
            if (session == null) return null;
            Input.Advance(Calibrated(seconds));
            while (FirstPending < chart.Length && session.GetJudgment(FirstPending) != Judgment.Pending)
                ++FirstPending;

            // The four half-second bells are part of Pulse's PCM, not the scheduling lead-in.
            BeatsLeft = bundled && seconds >= 0 && seconds < 2 && FirstPending == 0
                ? 4 - (int)(seconds * 2) : 0;
            if (seconds < duration || !session.Complete) return null;
            Stop();
            return session;
        }
    }
}
