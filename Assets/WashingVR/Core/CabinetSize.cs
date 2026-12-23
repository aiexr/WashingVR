using System;
using System.Numerics;

namespace WashingVR.Core
{
    // Fixed playfield dimensions in metres. Each lane has a glass dot and a bezel button.
    public static class CabinetSize
    {
        public const float DotRadius = .235f;
        public const float GlassRadius = .26f;
        public const float ButtonRadius = .305f;
        public const float ButtonWidth = .124f;
        public const float ButtonHeight = .062f;
        public const float ButtonFace = .040f; // Height above the glass in mesh units.
        public const float RimRadius = .35f;

        // All eight caps face the center. Positions passed to the hit test are in dot radii.
        public static float LaneDegrees(int lane) => (lane + .5f) * 45;

        // Coordinates are in dot radii. A and B line up with the dots,
        // D and E straddle their seams. C covers the center of the glass.
        public const float CenterEdge = .21f, InnerEdge = .50f, OuterEdge = .74f;
        public static int TouchZone(Vector2 point)
        {
            float r = point.LengthSquared();
            if (r > GlassRadius * GlassRadius / (DotRadius * DotRadius)) return -1;
            if (r < CenterEdge * CenterEdge) return 24;
            double sector = Math.Atan2(point.X, point.Y) * 4 / Math.PI;
            int lane = ((int)Math.Floor(sector) + 8) % 8;
            if (r < InnerEdge * InnerEdge) return 16 + lane;
            int slice = ((int)Math.Floor(sector * 2 + .5) + 16) % 16;
            bool outer = r >= OuterEdge * OuterEdge;
            return (slice & 1) == 0 ? (outer ? 32 : 40) + slice / 2 : (outer ? 8 : 16) + lane;
        }

        public static int ButtonZone(Vector2 point)
        {
            float distance = point.LengthSquared() * DotRadius * DotRadius;
            if (distance < GlassRadius * GlassRadius || distance > RimRadius * RimRadius) return -1;
            int lane = ((int)Math.Floor(Math.Atan2(point.X, point.Y) * 4 / Math.PI) + 8) % 8;
            double angle = LaneDegrees(lane) * Math.PI / 180;
            var axis = new Vector2((float)Math.Sin(angle), (float)Math.Cos(angle));
            var offset = point * DotRadius - axis * ButtonRadius;
            // Distance to the center segment of the capsule, with 4 mm of tracking tolerance.
            float half = (ButtonWidth - ButtonHeight) / 2;
            float along = Math.Abs(offset.X * axis.Y - offset.Y * axis.X);
            float end = Math.Max(0, along - half);
            float across = Vector2.Dot(offset, axis);
            const float edge = ButtonHeight / 2 + .004f;
            return end * end + across * across <= edge * edge ? lane : -1;
        }

        // Mesh units at the outer edge of the bezel and the edge of the menu canvas.
        public const float RimUnits = 1.34f;
        public const float GlassUnits = 1.22f;
        public const float FrameScale = RimRadius / RimUnits;
        public const float MenuRadius = GlassRadius / GlassUnits;
    }
}
