#nullable enable
using System;
using System.Numerics;
using WashingVR.Core;

namespace WashingVR.Gameplay
{
    public sealed partial class StrikeInput
    {
        public const int JointCount = 26;
        readonly HandSurface[] surfaces = { new HandSurface(), new HandSurface() };

        sealed class HandSurface
        {
            public readonly ZoneCrossing[] Joints = new ZoneCrossing[JointCount];
            public readonly Contact[] Contacts = new Contact[JointCount];
            public readonly Vector2[] Points = new Vector2[JointCount];
            public ulong Occupied;
            public int Buttons;
            public bool Active;
            // Keep each velocity estimate on a single joint across the stroke.
            public int LastStrike;
            public GestureVelocity Velocity => Joints[LastStrike].Velocity;
            int previous = -1;

            public void Clear()
            {
                if (!Active) return;
                Array.Clear(Joints, 0, Joints.Length);
                Array.Clear(Contacts, 0, Contacts.Length);
                previous = -1;
                Active = false;
                Buttons = 0;
                Occupied = 0;
            }

            public void Follow(TapSession session, int hand, double seconds)
            {
                if (!session.Tracing(hand)) return;
                var target = session.TraceTarget(hand, out int lane);
                int best = -1;
                float nearest = float.PositiveInfinity;
                for (int i = 0; i < Joints.Length; ++i)
                {
                    if (!Joints[i].Touching) continue;
                    float distance = Vector2.DistanceSquared(Points[i], target);
                    if (lane >= 0 && Joints[i].ContactZone == lane) distance = 0;
                    if (distance >= nearest) continue;
                    nearest = distance;
                    best = i;
                }
                if (best < 0) session.Follow(hand, default, false, seconds);
                else session.Follow(hand, Points[best], true, seconds, Joints[best].ContactZone, previous == best);
                previous = best;
            }
        }

        // XYZ in board space, W the contact radius in metres. Keep separate
        // motion histories but treat overlapping pads as one press per lane.
        public void HandMotion(int hand, ReadOnlySpan<Vector4> joints, double time, double seconds,
            float radius, float sensitivity)
        {
            if (Paused || Session == null) return;
            SetFingertip(hand, true);
            var surface = surfaces[hand];
            surface.Active = true;
            surface.Buttons = 0;
            ulong occupied = 0, crossedZones = surface.Occupied;
            bool tracing = Session.Tracing(hand);
            bool countIn = Session.InCountIn(seconds);
            for (int i = 0; i < JointCount; ++i)
            {
                ref var sensor = ref surface.Joints[i];
                var p = joints[i];
                ref var contact = ref surface.Contacts[i];
                if (p.W <= 0) { sensor = default; contact = default; continue; }

                // Preserve the crossing time, then keep following XY for any
                // amount of follow-through behind the virtual glass.
                float z = Math.Min(.15f, p.Z + p.W - ZoneCrossing.FingerPad);
                int strike = sensor.Sample(p.X, p.Y, z, time, radius, sensitivity,
                    out double crossed, countIn, true);
                bool restoring = !sensor.Touching && tracing && z >= -.039f;
                if (restoring) sensor.ResumeContact(p.X, p.Y, z, time, radius, sensitivity, true);
                if (!sensor.Touching) { contact = default; continue; }

                var point = new Vector2(p.X, p.Y) / radius;
                surface.Points[i] = point;
                int button = CabinetSize.ButtonZone(point);
                if (button >= 0) surface.Buttons |= 1 << button;
                if (restoring) contact.Seed(point, seconds);
                else if (Sweep(ref contact, point, seconds, strike, seconds - (time - crossed), hand, ref crossedZones))
                    surface.LastStrike = i;
                if (contact.Zone >= 0) occupied |= 1UL << contact.Zone;
                if (sensor.ContactZone >= 0) occupied |= 1UL << sensor.ContactZone;
            }
            surface.Occupied = occupied;
        }
    }
}
