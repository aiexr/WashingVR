using System;

namespace WashingVR.Gameplay
{
    // Local +Z is away from the player. Require a withdrawal before the
    // next tap and discard long gaps or discontinuities in the pose stream.
    public struct ZoneCrossing
    {
        float lastX, lastY, lastZ;
        double previousTime;
        bool armed, armedDuringCountIn;
        float previousSpeed;
        double previousInterval, braking;

        public int Sample(float x, float y, float z, double time, float radius, float sensitivity,
            out double when, bool inCountIn = false)
        {
            when = time;
            // Compare the endpoints directly: dz can round to z when lastZ is just below zero.
            bool crossed = lastZ < 0 && z >= 0;
            float dx = x - lastX, dy = y - lastY, dz = z - lastZ;
            double dt = time - previousTime;
            lastX = x;
            lastY = y;
            lastZ = z;
            previousTime = time;
            if (dt <= 0 || dt > .08 || dx * dx + dy * dy + dz * dz > .35f * .35f) armed = false;
            if (z < -.028f / sensitivity)
            {
                armed = true;
                armedDuringCountIn = inCountIn;
                previousSpeed = 0;
                previousInterval = braking = 0;
            }
            else if (armed && armedDuringCountIn)
            {
                // Segment speeds are averages at the sample midpoints. Allow an
                // established braking trend, but never extrapolate through a stop.
                float speed = (float)(dz / dt);
                double elapsed = (previousInterval + dt) * .5;
                if (speed <= previousSpeed * .5f)
                {
                    double expectedMidpoint = previousSpeed - braking * elapsed;
                    double expectedEnd = expectedMidpoint - braking * dt * .5;
                    if (expectedEnd <= 0 || speed <= expectedMidpoint * .5)
                    {
                        armed = false;
                        return -1;
                    }
                }
                braking = speed < previousSpeed ? (previousSpeed - speed) / elapsed : 0;
                previousInterval = dt;
                previousSpeed = speed;
            }
            if (!armed || !crossed) return -1;

            armed = false;
            float back = z / dz;
            x -= dx * back;
            y -= dy * back;
            if (Math.Abs(Math.Sqrt(x * x + y * y) - radius) > radius * .24f * sensitivity) return -1;
            when = time - dt * back;
            return (int)Math.Floor(Math.Atan2(x, y) * 4 / Math.PI + 8.5) % 8;
        }
    }
}
