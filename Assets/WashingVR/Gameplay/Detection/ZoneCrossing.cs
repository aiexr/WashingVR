using System;
using System.Numerics;
using WashingVR.Core;

namespace WashingVR.Gameplay
{
    // Local +Z is away from the player. Require a withdrawal before the
    // next tap and discard long gaps or discontinuities in the pose stream.
    public struct ZoneCrossing
    {
        // Twelve o'clock is the seam between dots 8 and 1.
        public const float SectorDegrees = 45;
        public const float FingerPad = .014f;
        static float ContactDepth(float x, float y, float z, float radius, bool finger, bool sliding = false)
        {
            // OpenXR reports the center of the fingertip. Use the pad and the
            // actual raised face of each cap, keeping the glass at zero.
            if (finger) z += FingerPad;
            // A swipe along raised caps crosses recessed gaps. Keep the
            // stroke alive there without treating the gap itself as a press.
            var point = new Vector2(x, y) / radius;
            const float glass = CabinetSize.GlassRadius / CabinetSize.DotRadius;
            const float rim = CabinetSize.RimRadius / CabinetSize.DotRadius;
            float r2 = point.LengthSquared();
            if ((sliding && r2 > glass * glass && r2 <= rim * rim) || CabinetSize.ButtonZone(point) >= 0)
                z += CabinetSize.ButtonFace * CabinetSize.FrameScale;
            return z;
        }

        // There is no physical stop behind the virtual surface. Follow through
        // without losing contact, and let a small withdrawal rearm the next tap.
        static bool OnScreen(float z, bool finger) =>
            z >= (finger ? -.014f : -.012f) && z <= .20f;
        public static float CenterDegrees(int zone) => CabinetSize.LaneDegrees(zone);

        // Keep screen contact through the middle of the ring, where no zone is active.
        bool touching, approaching;
        public bool Touching => touching;
        GestureVelocity velocity;
        public GestureVelocity Velocity => velocity;
        int contact;
        public int ContactZone => contact - 1;
        float lastX, lastY, lastZ;
        double previousTime;
        bool armed, armedDuringCountIn;
        float previousSpeed;
        double previousInterval, braking;

        public int Sample(float x, float y, float z, double time, float radius, float sensitivity,
            out double when, bool inCountIn = false, bool finger = false)
        {
            z = ContactDepth(x, y, z, radius, finger, touching);
            when = time;
            // Compare the endpoints directly: dz can round to z when lastZ is just below zero.
            bool crossed = lastZ < 0 && z >= 0;
            float dx = x - lastX, dy = y - lastY, dz = z - lastZ;
            double dt = time - previousTime;
            bool continuous = dt > 0 && dt <= .08 && dx * dx + dy * dy + dz * dz <= .35f * .35f;
            if (!continuous)
            {
                armed = touching = approaching = false;
                contact = 0;
                velocity = default;
            }
            // Start at the last withdrawal before forward motion. Keep the final
            // estimate on lift until another stroke starts.
            if (armed && dz > 0 && !approaching)
            {
                velocity.Begin(new Vector3(lastX, lastY, lastZ), previousTime);
                approaching = true;
            }
            bool withdrawn = z < (finger ? -.015f : -.028f) / sensitivity;
            bool onScreen = OnScreen(z, finger);
            if (withdrawn && dz <= 0) approaching = false;
            if (approaching && (!touching || onScreen))
                velocity.Sample(new Vector3(x, y, z), time);
            lastX = x;
            lastY = y;
            lastZ = z;
            previousTime = time;
            if (touching)
            {
                if (onScreen)
                    return Slide(x, y, radius, sensitivity, dx, dy, finger);
                touching = approaching = false;
                contact = 0;
            }
            if (withdrawn)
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
                        armed = approaching = false;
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
            when = time - dt * back;
            int zone = ZoneAt(x, y, radius, sensitivity, finger);
            touching = onScreen && Math.Sqrt(x * x + y * y) <= radius * CabinetSize.RimRadius / CabinetSize.DotRadius;
            if (touching) contact = zone + 1;
            else approaching = false;
            return zone;
        }

        // Restore a held trace without sweeping through the pause menu.
        public void ResumeContact(float x, float y, float z, double time, float radius, float sensitivity, bool finger = false)
        {
            this = default;
            z = ContactDepth(x, y, z, radius, finger);
            if (!OnScreen(z, finger)) return;
            touching = true;
            contact = ZoneAt(x, y, radius, sensitivity, finger) + 1;
            previousTime = time;
            lastX = x;
            lastY = y;
            lastZ = z;
        }

        // A held trigger projects straight onto the ring at any reach.
        public int Project(float x, float y, float z, double time, float radius, float sensitivity)
        {
            velocity.Sample(new Vector3(x, y, z), time);
            float dx = x - lastX, dy = y - lastY;
            bool discontinuity = touching && (time < previousTime || time - previousTime > .08 ||
                dx * dx + dy * dy > .35f * .35f);
            if (!touching) dx = dy = 0;
            touching = true;
            previousTime = time;
            lastX = x;
            lastY = y;
            if (discontinuity)
            {
                // Rebase without creating a new hit on the next stationary sample.
                contact = ZoneAt(x, y, radius, sensitivity) + 1;
                return -1;
            }
            return Slide(x, y, radius, sensitivity, dx, dy);
        }

        public void Release(float x, float y, float z, double time)
        {
            velocity.Sample(new Vector3(x, y, z), time);
            touching = false;
            contact = 0;
        }

        int Slide(float x, float y, float radius, float sensitivity, float dx, float dy, bool finger = false)
        {
            int zone = ZoneAt(x, y, radius, sensitivity, finger);
            // Two samples can land in successive gaps with a whole cap
            // between them. Test that chord against the actual cap faces.
            if (zone < 0 && x * x + y * y > radius * radius)
            {
                int steps = (int)Math.Ceiling(Math.Sqrt(dx * dx + dy * dy) / .015);
                for (int i = 1; i < steps; ++i)
                {
                    float t = (float)i / steps;
                    int button = CabinetSize.ButtonZone(new Vector2(x - t * dx, y - t * dy) / radius);
                    if (button >= 0 && button != ContactZone)
                    {
                        contact = button + 1;
                        return button;
                    }
                }
            }
            if (zone == ContactZone) return -1;
            if (zone < 0)
            {
                // Retain the lane while crossing a narrow bezel gap, so
                // sliding back onto the same button cannot retrigger it.
                if (x * x + y * y < radius * radius || x * x + y * y > radius * radius * 2.25f)
                    contact = 0;
                return -1;
            }
            // Keep a small dead band at seams to reject tracking jitter.
            if (contact != 0)
            {
                double offset = Math.Atan2(x, y) * (180 / Math.PI) - CenterDegrees(ContactZone);
                if (Math.Abs(Math.IEEERemainder(offset, 360)) < SectorDegrees / 2 + 4) return -1;
            }
            contact = zone + 1;
            return zone;
        }

        internal static int ZoneAt(float x, float y, float radius, float sensitivity, bool finger = false)
        {
            double distance = Math.Sqrt(x * x + y * y);
            const float buttonEdge = (CabinetSize.ButtonRadius - CabinetSize.ButtonHeight / 2) / CabinetSize.DotRadius;
            // Both input sources use the physical caps. On the glass a
            // finger can also reach its lane from inside the ring.
            if (distance >= radius * buttonEdge)
                return CabinetSize.ButtonZone(new Vector2(x, y) / radius);
            if (finger && distance >= radius * .32f) return Sector(x, y);
            if (Math.Abs(distance - radius) > radius * .24f * sensitivity) return -1;
            return Sector(x, y);
        }

        static int Sector(float x, float y)
        {
            int sector = (int)Math.Floor(Math.Atan2(x, y) * (180 / Math.PI) / SectorDegrees);
            return (sector + 8) % 8;
        }
    }
}
