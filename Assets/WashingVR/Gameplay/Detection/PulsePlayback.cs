#nullable enable
using WashingVR.Core;

namespace WashingVR.Gameplay
{
    // All times here are relative to the scheduled start of the current clip.
    public sealed class PulsePlayback
    {
        readonly TapNote[] chart;
        readonly double duration;
        readonly int bpm;
        double latency;
        public StrikeInput Input { get; } = new StrikeInput();
        public int FirstPending { get; private set; }
        public int BeatsLeft { get; private set; }
        public bool Active => Input.Session != null;

        public PulsePlayback(TapNote[] chart, double duration, bool bundled, int bpm = 120)
        {
            this.chart = chart;
            this.duration = duration;
            this.bpm = bundled ? bpm : 0;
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

            // All bundled tracks open with four audible beats after the scheduling lead-in.
            double beats = seconds * bpm / 60;
            BeatsLeft = bpm > 0 && beats >= 0 && beats < 4 && FirstPending == 0 ? 4 - (int)beats : 0;
            if (seconds < duration || !session.Complete) return null;
            Stop();
            return session;
        }
    }
}
