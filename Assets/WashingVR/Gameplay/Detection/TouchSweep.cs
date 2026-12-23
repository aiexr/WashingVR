#nullable enable
using System;
using System.Numerics;
using WashingVR.Core;

namespace WashingVR.Gameplay
{
    public sealed partial class StrikeInput
    {
        struct Contact
        {
            public bool Active;
            public Vector2 Point;
            public double Seconds;
            public int Zone;

            public void Seed(Vector2 point, double seconds)
            {
                Active = true;
                Point = point;
                Seconds = seconds;
                Zone = CabinetSize.TouchZone(point);
            }
        }

        public ulong GlassZones
        {
            get
            {
                ulong mask = (surfaces[0].Occupied | surfaces[1].Occupied) & ~255UL;
                foreach (var contact in contacts)
                    if (contact.Active && contact.Zone >= 0) mask |= 1UL << contact.Zone;
                return mask;
            }
        }

        void SampleContact(int hand, Vector2 point, double seconds, int lane, double hitTime)
        {
            positions[hand] = point;
            ulong crossed = 0;
            Sweep(ref contacts[hand], point, seconds, lane, hitTime, hand, ref crossed);
        }

        // Sample the path, not just the two endpoints. All pads on one hand
        // share a mask so overlapping fingers cannot repeat the same strike.
        bool Sweep(ref Contact contact, Vector2 point, double seconds, int lane, double hitTime,
            int hand, ref ulong crossed)
        {
            float distance = contact.Active ? Vector2.Distance(contact.Point, point) : 0;
            double dt = seconds - contact.Seconds;
            if (contact.Active && (dt < 0 || dt > .08 || distance * CabinetSize.DotRadius > .35f))
            {
                contact.Seed(point, seconds);
                return false;
            }

            int steps = Math.Max(1, (int)Math.Ceiling(distance / .055f));
            int previous = contact.Active ? contact.Zone : -1;
            bool struck = false;
            int screen = -1;
            for (int i = 1; i <= steps; ++i)
            {
                float t = (float)i / steps;
                var sample = i == steps ? point : Vector2.Lerp(contact.Point, point, t);
                int zone = CabinetSize.TouchZone(sample);
                if (zone == previous) continue;
                int from = previous;
                previous = zone;
                if (zone < 0) continue;
                double when = seconds - (1 - t) * dt;
                int target = Session!.ScreenNote(zone, when);
                // An inner pad can already occupy the broad finger lane.
                // Moving out onto its dot is a fresh press in that same lane.
                bool outward = zone < 16 && from == zone + 8 && lane < 0 && hand < 2 && fingertips[hand];
                if (target < 0 && !outward) continue;
                if (target >= 0) screen = zone;
                ulong bit = 1UL << zone;
                if ((crossed & bit) != 0) continue;
                crossed |= bit;
                Queue(target >= 0 ? target : zone - 8, when, hand);
                struck = true;
            }
            contact.Seed(point, seconds);
            if (lane < 0 || (screen >= 0 && screen == previous) || (crossed & (1UL << lane)) != 0) return struck;
            crossed |= 1UL << lane;
            Queue(lane, hitTime, hand);
            return true;
        }
    }
}
