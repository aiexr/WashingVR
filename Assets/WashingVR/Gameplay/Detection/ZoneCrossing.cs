using System;

namespace WashingVR.Gameplay
{
    // Local +Z is away from the player. Require a withdrawal before the
    // next tap and discard long gaps or discontinuities in the pose stream.
    public struct ZoneCrossing
    {
        float lastX, lastY, lastZ;
        double previousTime;
        bool armed;

        public int Sample(float x, float y, float z, double time, float radius, float sensitivity, out double when)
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
            if (z < -.028f / sensitivity) armed = true;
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
