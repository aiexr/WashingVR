using System.Numerics;

namespace WashingVR.Gameplay
{
    // Board-local m/s. Track one stroke from its approach through the last
    // contact sample. Projected gestures start at the trigger press.
    public struct GestureVelocity
    {
        public Vector3 Initial { get; private set; }
        public Vector3 Final { get; private set; }
        public bool HasVelocity => interval > 0;

        Vector3 position, previousMean;
        double time, interval;
        bool started, refined;

        internal void Begin(Vector3 point, double timestamp)
        {
            this = default;
            position = point;
            time = timestamp;
            started = true;
        }

        internal void Sample(Vector3 point, double timestamp)
        {
            double dt = timestamp - time;
            if (started && dt == 0) return;
            Vector3 delta = point - position;
            if (!started || dt < 0 || dt > .08 || delta.LengthSquared() > .35f * .35f)
            {
                Begin(point, timestamp);
                return;
            }

            Vector3 mean = delta / (float)dt;
            if (interval == 0) Initial = Final = mean;
            else
            {
                // Segment means lie at their midpoints under constant acceleration.
                // Estimate each endpoint even when sample intervals differ.
                Vector3 acceleration = (mean - previousMean) * (float)(2 / (interval + dt));
                if (!refined) Initial = previousMean - acceleration * (float)(interval * .5);
                refined = true;
                Final = mean + acceleration * (float)(dt * .5);
            }
            interval = dt;
            previousMean = mean;
            position = point;
            time = timestamp;
        }
    }
}
